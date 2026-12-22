using System;
using System.Collections.Generic;
using Unity.Networking.Transport;
using Unity.Networking.Transport.Relay;
using UnityEngine;

namespace SpellBrawl
{
    // The authoritative room service authenticates every request. The transport
    // relays only movement/aim/actions, binding identity to the service's reply.
    public sealed class UnityRoomHost : IDisposable
    {
        [Serializable] sealed class SeatReply
        {
            public string id=null;
            public SoloRoom room=null;
            public int round=0;
        }
        [Serializable] internal sealed class InputEnvelope
        {
            public string id;
            public ControlFrame frame;
        }
        sealed class Client
        {
            public NetworkConnection socket;
            public RoomWire wire;
            public bool closed;
            public SeatReply seat;
            public double window;
            public int count;
            public long previous;

            public bool Active(string id)
            {
                if (seat?.room?.phase!="play" || seat.room.players==null || string.IsNullOrEmpty(id)) return false;
                foreach (var player in seat.room.players)
                    if (player.id==id) return !player.bot && player.direct;
                return false;
            }
        }
        readonly Func<string,string> exchange;
        readonly List<Client> clients=new List<Client>();
        readonly Dictionary<string,HashSet<Client>> byRoom=new Dictionary<string,HashSet<Client>>();
        readonly bool usingRelay;
        NetworkDriver driver;
        NetworkPipeline pipeline;
        public ushort Port { get; }
        public bool Bound { get; private set; }
        public bool Failed { get; private set; }

        public UnityRoomHost(Func<string,string> exchange,ushort port=7777,bool listenAll=false)
        {
            this.exchange=exchange ?? throw new ArgumentNullException(nameof(exchange));
            driver=RoomWire.Create(out pipeline);
            var address=listenAll ? NetworkEndpoint.AnyIpv4 : NetworkEndpoint.LoopbackIpv4;
            Listen(address.WithPort(port),"Cannot listen on Unity Transport port "+port);
            Port=driver.GetLocalEndpoint().Port;
            Bound=true;
        }

        public UnityRoomHost(Func<string,string> exchange,ref RelayServerData relay)
        {
            this.exchange=exchange ?? throw new ArgumentNullException(nameof(exchange));
            usingRelay=true;
            driver=RoomWire.Create(out pipeline,ref relay);
            // Even the host opens an outgoing WSS connection. Listen accepts
            // virtual peers after Relay has acknowledged the allocation.
            Listen(NetworkEndpoint.AnyIpv4,"Cannot bind Unity Relay host.");
        }

        void Listen(NetworkEndpoint address,string error)
        {
            try
            {
                if (driver.Bind(address)!=0 || driver.Listen()!=0)
                    throw new InvalidOperationException(error);
            }
            catch { driver.Dispose(); throw; }
        }

        // The authority's reply is the only source of membership. Keep the
        // per-input fan-out proportional to this room's connected players.
        void SetSeat(Client client,SeatReply seat)
        {
            string before=client.seat?.room?.code,after=seat?.room?.code;
            if (before!=after)
            {
                if (!string.IsNullOrEmpty(before) && byRoom.TryGetValue(before,out var old))
                {
                    old.Remove(client);
                    if (old.Count==0) byRoom.Remove(before);
                }
                if (!string.IsNullOrEmpty(after))
                {
                    if (!byRoom.TryGetValue(after,out var group)) byRoom.Add(after,group=new HashSet<Client>());
                    group.Add(client);
                }
            }
            if (before!=after || client.seat?.id!=seat?.id || client.seat?.round!=seat?.round)
                client.previous=0;
            client.seat=seat;
        }

        void Relay(Client source,string body)
        {
            var sender=source.seat;
            if (sender==null || !source.Active(sender.id) || string.IsNullOrEmpty(sender.room.code) ||
                !byRoom.TryGetValue(sender.room.code,out var group)) return;
            ControlFrame frame;
            try { frame=JsonUtility.FromJson<ControlFrame>(body)?.Validate(sender.round); }
            catch (ArgumentException) { return; }
            if (frame==null || frame.n<=source.previous) return;
            source.previous=frame.n;
            string message=JsonUtility.ToJson(new InputEnvelope {id=sender.id,frame=frame});
            foreach (var target in group)
            {
                var recipient=target.seat;
                if (target.closed || recipient==null || recipient.id==sender.id || recipient.round!=sender.round ||
                    recipient.room?.code!=sender.room.code || !target.Active(recipient.id) ||
                    !source.Active(recipient.id) || !target.Active(sender.id)) continue;
                target.wire.Queue(0,message);
            }
        }

        void Process(Client client,int id,string body)
        {
            double now=Time.realtimeSinceStartupAsDouble;
            if (now-client.window>=1) { client.window=now; client.count=0; }
            if (++client.count>180) { client.closed=true; return; }
            if (id==0) { Relay(client,body); return; }
            string response;
            try { response=exchange(body); }
            catch (Exception ex) { Debug.LogException(ex); response=null; }
            SeatReply seat=null;
            if (!string.IsNullOrEmpty(response) && response[0]=='{')
                try { seat=JsonUtility.FromJson<SeatReply>(response); }
                catch (ArgumentException) { }
            SetSeat(client,seat);
            if (!client.wire.Queue(id,response ?? "{\"retry\":true}")) client.closed=true;
        }

        public void Update()
        {
            if (!driver.IsCreated) return;
            driver.ScheduleUpdate().Complete();
            if (usingRelay)
            {
                var status=driver.GetRelayConnectionStatus();
                if (status==RelayConnectionStatus.AllocationInvalid || status==RelayConnectionStatus.NotUsingRelay)
                {
                    Failed=true;
                    Dispose();
                    return;
                }
                Bound=status==RelayConnectionStatus.Established;
            }
            NetworkConnection socket;
            while ((socket=driver.Accept()).IsCreated)
            {
                if (clients.Count>=256) { driver.Disconnect(socket); continue; }
                clients.Add(new Client {socket=socket,wire=new RoomWire(socket,RoomWire.MaxRequest)});
            }
            for (int i=clients.Count-1;i>=0;i--)
            {
                var client=clients[i];
                NetworkEvent.Type type;
                while ((type=driver.PopEventForConnection(client.socket,out var reader))!=NetworkEvent.Type.Empty)
                {
                    if (type==NetworkEvent.Type.Disconnect) { client.closed=true; break; }
                    if (type==NetworkEvent.Type.Data && !client.wire.Read(reader,(id,body)=>Process(client,id,body)))
                        client.closed=true;
                    if (client.closed) { driver.Disconnect(client.socket); break; }
                }
                if (client.closed)
                {
                    SetSeat(client,null);
                    clients.RemoveAt(i);
                }
            }
            foreach (var client in clients) client.wire.Flush(ref driver,pipeline);
            driver.ScheduleFlushSend().Complete();
        }

        public void Dispose()
        {
            Bound=false;
            byRoom.Clear();
            clients.Clear();
            if (driver.IsCreated) driver.Dispose();
        }
    }
}
