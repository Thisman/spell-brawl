using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpellBrawl
{
    // A server-pushed input stream complements authoritative snapshots. Ordinary
    // checkpoint relays remain enabled until each peer actually starts sending.
    internal sealed class PeerNetwork : IDisposable
    {
        readonly UnityRoomTransport transport;
        readonly Action<string,ControlFrame> receive;
        readonly string self;
        readonly HashSet<string> allowed=new HashSet<string>();
        readonly Dictionary<string,double> seen=new Dictionary<string,double>();
        double now;
        int round;

        public PeerNetwork(UnityRoomTransport transport,string self,Action<string,ControlFrame> receive)
        {
            this.transport=transport;
            this.self=self;
            this.receive=receive;
            transport.Input+=Accept;
        }

        public bool Ready(string id) => transport.Connected && id!=null && allowed.Contains(id) &&
            seen.TryGetValue(id,out var last) && now-last<.35;

        public int Count
        {
            get
            {
                int count=0;
                foreach (string id in allowed) if (Ready(id)) count++;
                return count;
            }
        }

        public void Sync(Seat[] roster,int round)
        {
            if (round!=this.round) seen.Clear();
            this.round=round;
            allowed.Clear();
            foreach (var member in roster)
                if (member.id!=self && !member.bot && member.direct) allowed.Add(member.id);
        }

        public void Update(double now) => this.now=now;
        public void Broadcast(ControlFrame frame) => transport.Relay(frame);

        void Accept(string data)
        {
            UnityRoomHost.InputEnvelope packet;
            try { packet=JsonUtility.FromJson<UnityRoomHost.InputEnvelope>(data); }
            catch (ArgumentException) { return; }
            if (packet==null || !allowed.Contains(packet.id)) return;
            var frame=packet.frame?.Validate(round);
            if (frame==null) return;
            seen[packet.id]=now;
            receive(packet.id,frame);
        }

        public void Dispose() => transport.Input-=Accept;
    }
}
