using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Networking.Transport;
using Unity.Networking.Transport.Relay;

namespace SpellBrawl
{
    // The same transport is used in the Editor, native players and Web builds.
    // If the host has no socket route, RoomClient retries over its HTTP endpoint.
    public sealed class UnityRoomTransport : IDisposable
    {
        sealed class Request : RoomClient.IRequest
        {
            public bool Done { get; set; }
            public string Response { get; set; }
            public double deadline;
            public Action cancel;
            public void Dispose() { cancel?.Invoke(); cancel=null; }
        }

        NetworkDriver driver;
        NetworkPipeline pipeline;
        NetworkConnection connection;
        readonly RoomWire wire;
        readonly bool usingRelay;
        readonly Dictionary<int,Request> pending=new Dictionary<int,Request>();
        int nextId;
        public bool Connected { get; private set; }
        public bool Failed { get; private set; }
        public event Action<string> Input;

        public UnityRoomTransport(string host,ushort port=7777,bool secure=false)
        {
            driver=RoomWire.Create(out pipeline,secure ? host : null);
            try
            {
                connection=driver.Connect(new FixedString512Bytes(host),port);
                if (!connection.IsCreated) throw new InvalidOperationException("Failed to connect to the room service.");
                wire=new RoomWire(connection,RoomWire.MaxSnapshot);
            }
            catch { driver.Dispose(); throw; }
        }

        public UnityRoomTransport(ref RelayServerData relay)
        {
            usingRelay=true;
            driver=RoomWire.Create(out pipeline,ref relay);
            try
            {
                connection=driver.Connect();
                if (!connection.IsCreated) throw new InvalidOperationException("Failed to connect to the Unity Relay host.");
                wire=new RoomWire(connection,RoomWire.MaxSnapshot);
            }
            catch { driver.Dispose(); throw; }
        }

        public RoomClient.IRequest Send(string body,double now)
        {
            if (Failed || pending.Count>=8 || body==null || System.Text.Encoding.UTF8.GetByteCount(body)>RoomWire.MaxRequest)
                throw new InvalidOperationException("Room transport unavailable or request too large.");
            int id=nextId=nextId==int.MaxValue ? 1 : nextId+1;
            // The first Relay request also waits for WSS, BIND and peer connection.
            var request=new Request { deadline=now+(usingRelay && !Connected ? 14 : 6),cancel=()=>pending.Remove(id) };
            if (!wire.Queue(id,body)) throw new InvalidOperationException("Room queue full.");
            pending.Add(id,request);
            return request;
        }

        public void Relay(ControlFrame frame)
        {
            if (Connected && frame!=null) wire.Queue(0,UnityEngine.JsonUtility.ToJson(frame));
        }

        void Reply(int id,string body)
        {
            if (id==0) { Input?.Invoke(body); return; }
            if (!pending.TryGetValue(id,out var request)) return;
            pending.Remove(id);
            request.Response=body;
            request.Done=true;
        }

        public void Update(double now)
        {
            Receive(now);
            Flush();
        }

        internal void Receive(double now)
        {
            if (Failed) return;
            driver.ScheduleUpdate().Complete();
            if (usingRelay && driver.GetRelayConnectionStatus()==RelayConnectionStatus.AllocationInvalid)
            { Dispose(); return; }
            NetworkEvent.Type type;
            while ((type=driver.PopEventForConnection(connection,out var reader))!=NetworkEvent.Type.Empty)
            {
                if (type==NetworkEvent.Type.Connect) Connected=true;
                else if (type==NetworkEvent.Type.Disconnect || type==NetworkEvent.Type.Data && !wire.Read(reader,Reply))
                { Dispose(); return; }
            }
            foreach (var request in pending.Values)
                if (now>=request.deadline) { Dispose(); return; }
        }

        internal void Flush()
        {
            if (!Connected) return;
            wire.Flush(ref driver,pipeline);
            driver.ScheduleFlushSend().Complete();
        }

        public void Dispose()
        {
            if (Failed) return;
            Connected=false;
            Failed=true;
            foreach (var request in pending.Values) request.Done=true;
            pending.Clear();
            if (driver.IsCreated) driver.Dispose();
        }
    }
}
