using System;
using System.Collections.Generic;
using static System.Math;

namespace SpellBrawl
{
    // All times are in seconds, except the wire's checkpoint age (milliseconds).
    // Only the server can change the roster, award kills or end a match.
    public sealed class Prediction
    {
        sealed class Peer
        {
            public long n;
            public int seq,cursor,index;
            public readonly List<(double at,MatchInput m)> moves=new List<(double,MatchInput)>();
            public readonly List<(double at,MatchInput m)> pending=new List<(double,MatchInput)>();
        }

        sealed class Impact
        {
            public string target,owner,strike;
            public int seq,generation;
            public double time,expires,hp,shield;
            public bool push;
        }

        sealed class Offset
        {
            public double x,y,z,dy;
            public bool impact;
        }

        readonly string id;
        readonly Steering steering;
        readonly List<(double at,MatchInput m)> pending=new List<(double,MatchInput)>();
        readonly Dictionary<string,Peer> peers=new Dictionary<string,Peer>();
        readonly Dictionary<string,int> confirmed=new Dictionary<string,int>();
        readonly Dictionary<string,double> contacts=new Dictionary<string,double>(),played=new Dictionary<string,double>();
        readonly Dictionary<string,Impact> impacts=new Dictionary<string,Impact>();
        readonly Dictionary<string,Offset> offsets=new Dictionary<string,Offset>();
        readonly HashSet<string> fast=new HashSet<string>(),repeated=new HashSet<string>();
        readonly Dictionary<long,double> packets=new Dictionary<long,double>();
        readonly Queue<long> keys=new Queue<long>();
        readonly List<string> purge=new List<string>(),groups=new List<string>();
        readonly List<BattleEvent> output=new List<BattleEvent>();
        readonly MatchInput control=new MatchInput(),motion=new MatchInput();
        Match sim;
        MatchState basis;
        PlayerState[] visible;
        MotionTap lastMotion;
        double at,arrival=double.NaN,horizon,epoch=double.NaN,lastMotionAt;
        int cursor,generation;
        bool rebase;
        public int Pending => pending.Count;
        public int ActiveImpacts => impacts.Count;

        public Prediction(string id,double now=0)
        {
            this.id=id;
            steering=new Steering(now);
        }

        public void Input(MatchInput move,MatchInput action,double now)
        {
            control.ax=move.ax; control.az=move.az; control.d=move.d;
            steering.Record(move.x,move.z,now);
            if (action!=null) pending.Add((now,action));
        }

        public void Remote(string playerId,ControlFrame frame,double now)
        {
            if (frame==null || playerId==null || playerId==id || basis==null ||
                !Array.Exists(basis.players,p=>p.id==playerId && p.alive && !p.bot)) return;
            if (!peers.TryGetValue(playerId,out var p)) peers[playerId]=p=new Peer();
            if (p.n>=frame.n) return;
            p.n=frame.n;
            p.moves.Add((now,frame.Movement()));
            if (p.moves.Count>90) { p.moves.RemoveAt(0); p.index=Max(0,p.index-1); }
            foreach (var action in frame.actions)
            {
                if (action.seq<=Max(p.seq,Ack(playerId))) continue;
                p.seq=action.seq;
                p.pending.Add((now,action));
                if (p.pending.Count>36) { p.pending.RemoveAt(0); p.cursor=Max(0,p.cursor-1); }
            }
        }

        int Ack(string key) => key!=null && confirmed.TryGetValue(key,out int a) ? a : 0;

        public MovementPacket Packet(long serial,double now)
        {
            packets[serial]=now;
            keys.Enqueue(serial);
            if (keys.Count>48) packets.Remove(keys.Dequeue());
            var (x,z)=steering.Packet(now);
            var move=new MovementPacket { x=x,z=z,ax=control.ax,az=control.az,d=control.d };
            if (x!=0 || z!=0)
            {
                lastMotion=new MotionTap { x=x,z=z,cursor=serial };
                lastMotionAt=now;
            }
            else if (lastMotion!=null && now-lastMotionAt<.35) move.tap=lastMotion;
            return move;
        }

        static double Clamp(double x,double lo,double hi) => Max(lo,Min(x,hi));

        void Expire(Dictionary<string,double> cache,double now)
        {
            purge.Clear();
            foreach (var entry in cache) if (entry.Value<now) purge.Add(entry.Key);
            foreach (var k in purge) cache.Remove(k);
        }

        bool Waiting(Impact hit)
        {
            if (hit.owner==null) return false;
            var actions=hit.owner==id ? pending : peers.TryGetValue(hit.owner,out var peer) ? peer.pending : null;
            if (actions!=null && hit.seq>Ack(hit.owner) && actions.Exists(a=>a.m.seq==hit.seq)) return true;
            if (sim.time+1e-6<hit.time) return true;
            bool InFlight(Player owner,string origin) => owner.id==hit.owner && origin!=null &&
                hit.strike.StartsWith(origin+".",StringComparison.Ordinal);
            return sim.shots.Exists(s=>InFlight(s.owner,s.origin)) || sim.zones.Exists(z=>InFlight(z.owner,z.origin));
        }

        public MatchState Accept(string checkpoint,double sent,double now,int ack=0,
            Acknowledgment[] acks=null,long acknowledgedCursor=0,double ageMs=0)
        {
            sim=Checkpoint.Decode(checkpoint);
            sim.preview=true;
            sim.continueAfterWin=sim.winner!=null;
            generation++;
            fast.Clear(); repeated.Clear();
            basis=sim.Snapshot();
            confirmed.Clear();
            if (acks!=null) foreach (var a in acks) if (a.id!=null) confirmed[a.id]=a.seq;
            confirmed[id]=ack;
            purge.Clear();
            foreach (var peer in peers)
            {
                var p=peer.Value;
                p.pending.RemoveAll(a=>a.m.seq<=Ack(peer.Key) || now-a.at>=1.1);
                p.cursor=p.index=0;
                p.moves.RemoveAll(a=>now-a.at>=1.5);
                if (p.moves.Count==0 && p.pending.Count==0) purge.Add(peer.Key);
            }
            foreach (var key in purge) peers.Remove(key);
            Expire(contacts,now); Expire(played,now);
            purge.Clear();
            foreach (var pair in impacts)
                if (now>pair.Value.expires || !Waiting(pair.Value)) purge.Add(pair.Key);
            foreach (var key in purge) impacts.Remove(key);

            double gap=double.IsNaN(arrival) ? 0 : now-arrival;
            horizon=Clamp(Max((now-sent)*1.45,Max(gap*1.6,horizon*.91)),.33,.68);
            arrival=now;
            double transit=packets.TryGetValue(acknowledgedCursor,out var stamp)
                ? now-stamp-Min(.35,ageMs*.001) : (now-sent)*.5;
            double guess=now-Clamp(transit,0,.49)-sim.time;
            epoch=double.IsNaN(epoch) || Abs(epoch-guess)>.35 ? guess : epoch+Clamp((guess-epoch)*.18,-.016,.016);
            at=sim.time+epoch;
            if (lastMotion!=null && acknowledgedCursor>=lastMotion.cursor) lastMotion=null;
            pending.RemoveAll(a=>a.m.seq<=ack || now-a.at>=.9);
            cursor=0;
            rebase=true;
            output.Clear();
            return basis;
        }

        static int Sequence(string strike)
        {
            int start=strike.StartsWith("instant",StringComparison.Ordinal) ? 7 : strike[0]=='a' ? 1 : -1;
            if (start<0) return 0;
            int end=start;
            while (end<strike.Length && char.IsDigit(strike[end])) end++;
            return int.TryParse(strike.Substring(start,end-start),out int n) ? n : 0;
        }

        void Observe(IEnumerable<BattleEvent> events,bool preview,double now,List<BattleEvent> keep)
        {
            groups.Clear();
            foreach (var e in events)
            {
                if (e.kind=="hit" && !string.IsNullOrEmpty(e.strike))
                {
                    string key=e.owner+":"+e.target+":"+e.spell+":"+e.strike;
                    bool seen=contacts.ContainsKey(key);
                    contacts[key]=now+6;
                    if (preview)
                    {
                        var q=Array.Find(sim.players,p=>p.id==e.target);
                        if (q!=null)
                            impacts[key]=new Impact { target=e.target,owner=e.owner,strike=e.strike,
                                seq=Sequence(e.strike),generation=generation,time=sim.time,expires=now+1.2,
                                hp=e.applied==0 ? double.PositiveInfinity : Max(1,Ceiling(q.hp)),
                                shield=e.blocked>0 ? Ceiling(q.shield) : double.PositiveInfinity,push=e.push };
                        if (!seen) { e.kind="contact"; e.predicted=true; keep.Add(e); }
                    }
                    else { impacts.Remove(key); e.seen=seen; keep.Add(e); }
                    if (e.push) (seen ? repeated : fast).Add(e.target);
                    continue;
                }
                if (preview && (e.kind=="death" || e.kind=="hit")) continue;
                bool hasSequence=!string.IsNullOrEmpty(e.seq);
                if (!hasSequence && e.kind=="blink") fast.Add(e.owner);
                if (preview && (!hasSequence || (e.owner!=id && (e.owner==null || !peers.ContainsKey(e.owner))))) continue;
                if (hasSequence)
                {
                    string key=e.owner+"-"+e.seq+"-"+e.kind;
                    if (played.ContainsKey(key)) continue;
                    groups.Add(key);
                }
                if (e.kind=="blink" || e.kind=="beam" && e.spell=="dash" ||
                    e.kind=="cast" && (e.spell=="leap" || e.spell=="recoil")) fast.Add(e.owner);
                e.predicted=preview;
                keep.Add(e);
            }
            // A chain can contain multiple beams from a single action. Mark the
            // entire sequence only after all segments have reached the renderer.
            foreach (var k in groups) played[k]=now+6;
        }

        public BattleEvent[] Confirm(BattleEvent[] events,double now)
        {
            var keep=new List<BattleEvent>();
            Observe(events,false,now,keep);
            return keep.ToArray();
        }

        void Step()
        {
            double end=at+Match.Tick;
            while (cursor<pending.Count && pending[cursor].at<=end) sim.Input(id,pending[cursor++].m);
            foreach (var row in peers)
            {
                var p=row.Value;
                while (p.cursor<p.pending.Count && p.pending[p.cursor].at<=end) sim.Input(row.Key,p.pending[p.cursor++].m);
                while (p.index+1<p.moves.Count && p.moves[p.index+1].at<=end) p.index++;
                if (p.index>=p.moves.Count) continue;
                var entry=p.moves[p.index];
                if (entry.at<=end && end-entry.at<=.22) sim.Input(row.Key,entry.m);
            }
            var (x,z)=steering.Integral(at,end);
            motion.x=x/Match.Tick; motion.z=z/Match.Tick;
            motion.ax=control.ax; motion.az=control.az;
            sim.Input(id,motion);
            sim.Step();
            at=end;
            Observe(sim.events,true,at,output);
            sim.events.Clear();
        }

        public MatchState Render(double now,double dt)
        {
            if (sim==null) return null;
            bool direct=false;
            foreach (var peer in peers.Values)
                if (peer.cursor<peer.pending.Count && peer.pending[peer.cursor].at<=now) { direct=true; break; }
            double time=Min(now,arrival+(cursor<pending.Count || direct ? .68 : horizon));
            for (int i=0;i<38 && at+Match.Tick<=time;i++) Step();
            if ((direct || cursor<pending.Count && pending[cursor].at<=time) && at<=time) Step();
            double ahead=Clamp(time-at,0,Match.Tick);
            var display=sim.Snapshot();
            display.time=basis.time;
            display.radius=basis.radius;
            display.winner=basis.winner;
            for (int i=0;i<display.players.Length;i++)
                Project(display.players[i],basis.players[i],sim.players[i],visible?[i],ahead,dt);
            fast.Clear(); repeated.Clear();
            rebase=false;
            visible=(PlayerState[])display.players.Clone();
            foreach (var shot in display.shots) { shot.x+=shot.vx*ahead; shot.z+=shot.vz*ahead; }
            display.events=output.ToArray();
            output.Clear();
            return display;
        }

        void Project(PlayerState view,PlayerState source,Player q,PlayerState prev,double ahead,double dt)
        {
            if (!source.alive) return;
            double x=q.x+q.vx*ahead,z=q.z+q.vz*ahead,y=Max(0,q.y+q.vy*ahead-12*ahead*ahead);
            view.alive=source.alive; view.kills=source.kills;
            view.hp=Max(1,Ceiling(q.hp)); view.shield=Ceiling(q.shield);
            view.x=x; view.y=y; view.z=z;
            view.vx=q.vx; view.vy=q.vy; view.vz=q.vz; view.pushX=q.pushX; view.pushZ=q.pushZ;
            view.ax=q.ax; view.az=q.az;
            bool waiting=false;
            foreach (var hit in impacts.Values)
            {
                if (hit.target!=q.id || hit.generation==generation) continue;
                view.hp=Min(view.hp,hit.hp); view.shield=Min(view.shield,hit.shield);
                waiting|=hit.push;
            }
            double drag=view.ice ? 1.35 : 3.6;
            bool fresh=fast.Contains(q.id);
            if (waiting && prev!=null && !fresh)
            {
                double decay=Exp(-dt*drag);
                view.pushX=prev.pushX*decay; view.pushZ=prev.pushZ*decay;
                view.vx=q.walkX+view.pushX; view.vz=q.walkZ+view.pushZ;
                view.x=prev.x+dt*q.walkX+(prev.pushX-view.pushX)/drag;
                view.z=prev.z+dt*q.walkZ+(prev.pushZ-view.pushZ)/drag;
                view.y=Max(0,prev.y+(prev.vy-12*dt)*dt);
                view.vy=view.y>0 ? prev.vy-24*dt : 0;
                return;
            }
            bool repeat=repeated.Contains(q.id);
            if (fresh) offsets.Remove(q.id);
            else if ((rebase || repeat) && prev!=null)
            {
                bool same=repeat || offsets.TryGetValue(q.id,out var old) && old.impact &&
                    (q.pushX*prev.pushX+q.pushZ*prev.pushZ>0 || q.y>0);
                if (same || Maps.Hypot(prev.x-x,prev.z-z)<3.2)
                    offsets[q.id]=new Offset {x=prev.x+prev.vx*dt-x,y=prev.y-y,z=prev.z+prev.vz*dt-z,
                        impact=same,dy=prev.vy-q.vy};
                else offsets.Remove(q.id);
            }
            if (!offsets.TryGetValue(q.id,out var err)) return;
            double fade=Exp(-dt*(err.impact ? drag : q.id==id ? 15 : 19));
            err.x*=fade; err.z*=fade;
            if (err.impact)
            {
                view.vx-=drag*err.x; view.vz-=drag*err.z;
                view.pushX-=drag*err.x; view.pushZ-=drag*err.z;
                err.y+=err.dy*dt; view.vy+=err.dy;
                if (q.y==0) err.y=view.vy=0;
            }
            else err.y*=fade;
            view.x+=err.x; view.y=Max(0,y+err.y); view.z+=err.z;
        }
    }
}
