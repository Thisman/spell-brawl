using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;


namespace SpellBrawl.Server
{
    sealed class ArenaApi
    {
        readonly Store store;
        readonly string relayCode;

        public ArenaApi(Store store,string relayCode)
        {
            this.store=store;
            this.relayCode=relayCode;
        }

        // The regular server loop owns time. Exchange also catches a room up
        // when a request reaches it before this frame's clock pass. Both paths
        // use the same gate and tickAt, so a tick can never run twice.
        public void Tick(double now)
        {
            store.Transaction(()=>
            {
                foreach (var room in store.Rooms)
                {
                    if (room.touched<now-120 || !room.Due(now)) continue;
                    string owner=room.host;
                    room.Advance(now);
                    if (relayCode!=null) room.host=owner;
                    Publish(room);
                    // Simulation progress is not client activity. An unattended
                    // room must still expire 120 s after the last request.
                    store.MarkDirty(room);
                }
                store.Pump(now);
                return true;
            });
        }

        public string Exchange(JToken m,double now,bool guest)
        {
            try
            {
                string action=m.Str("t");
                if (guest)
                {
                    if (relayCode==null) throw new Rule("error.credentials",true);
                    if (action is "create" or "start" or "lobby" or "settings") throw new Rule("error.hostOnly");
                    if (action is not ("join" or "resume" or "sync" or "pick" or "direct" or "leave"))
                        throw new Rule("error.command");
                }
                if (action=="ping") return Protocol.Serialize(new {online=true});
                if (action=="metrics")
                {
                    var value=m.Field("payload");
                    if (!Statistics.Valid(value)) throw new Rule("error.request");
                    store.AppendMetric(value.ToString(Formatting.None));
                    return Protocol.Serialize(new {ok=true});
                }
                if (action is not ("create" or "join" or "sync" or "resume" or "leave" or "pick" or
                    "start" or "lobby" or "settings" or "direct" or "signal"))
                    throw new Rule("error.command");
                if (m.Field("sim")!=null) throw new Rule("error.request");
                var (id,code)=Protocol.Credentials(m,relayCode);
                // Check retries too, before create can reclaim rooms or an op can be replayed.
                if (action is "create" or "settings" && m.Field("mode")!=null &&
                    m.Str("mode") is not ("" or "ffa")) throw new Rule("error.mode");
                return store.Transaction(()=>Process(id,code,action,m,now,guest));
            }
            catch (Rule e) { return Protocol.Serialize(Messages.Error(e.Message,e.Expired)); }
        }

        string Process(string id,string code,string action,JToken m,double now,bool guest)
        {
            bool create=action=="create", join=action=="join";
            bool entering=create || join || action=="resume";
            if (create) store.Reclaim(now-120);
            // Only a validated sync may touch the committed instance. Commands
            // continue to use an isolated copy until all rules have succeeded.
            var room=store.Read(code,action=="sync");
            if (action=="signal") return Signals(room,id,m,now);
            if (room==null && create)
            {
                room=new Room {code=code,touched=now,rev=1};
                var host=room.Join(id,m,now);
                store.Write(room);
                return Reply(room,host,m,now,true);
            }
            if (room==null || room.touched<now-120)
                throw join ? new Rule("error.roomMissing") : new Rule("error.roomClosed",true);

            // A Relay host owns the allocation for its entire life. A network
            // packet cannot use the local seat, even with its actual credential.
            string owner=relayCode==null ? null : room.host;
            if (owner!=null)
            {
                bool localSeat=owner==id;
                if (guest && localSeat || !guest && !localSeat) throw new Rule("error.credentials",true);
                if (!guest && action=="leave")
                {
                    store.Delete(code);
                    return Protocol.Serialize(new {left=true});
                }
            }
            var p=room.Human(id);
            if (p==null && !join)
            {
                if (create) throw new Rule("error.createRoom");
                if (action=="leave") return Protocol.Serialize(new {left=true});
                throw new Rule("error.roomClosed",true);
            }
            p?.Accept(m,now);
            now=Math.Max(now,room.touched);
            if (action=="sync")
            {
                double period=room.phase switch
                {
                    "draft"=>.36, "countdown"=>.15, "lobby"=>.55, "results"=>.65, _=>.3
                };
                if (!room.Due(now) && (room.phase=="play" || now-room.touched<period))
                {
                    // Commit newer controls even when another caller already advanced
                    // the room. Keep the revision and the displayed state unchanged.
                    if (room.phase=="play") room.touched=now;
                    store.Write(room,true);
                    return Reply(room,p,m,now,false,m.Flag("relay"));
                }
            }

            string op=m.Str("op");
            if (op?.Length>50) op=op.Substring(0,50);
            if (!entering && action!="sync" && !string.IsNullOrEmpty(op) && p?.lastAction==op)
                return Reply(room,p,m,now,false);

            room.Advance(now);
            if (owner!=null && room.Human(owner)==null)
            {
                store.Delete(code);
                throw new Rule("error.roomClosed",true);
            }
            if (!join && room.Human(id)==null) throw new Rule("error.roomClosed",true);
            if (join && p==null) p=room.Join(id,m,now);
            else if (!entering && action!="sync")
            {
                room.Apply(p,action,m,now);
                if (!string.IsNullOrEmpty(op)) p.lastAction=op;
            }

            // Dedicated rooms can elect another owner during a timeout or exit.
            if (owner!=null) room.host=owner;
            if (room.players.All(q=>q.bot))
            {
                store.Delete(code);
                return Protocol.Serialize(new {left=true});
            }
            room.touched=now;
            Publish(room);
            room.mail.RemoveAll(s=>s.sent<now-25);
            store.Write(room,action=="sync");
            return action=="leave" ? Protocol.Serialize(new {left=true}) : Reply(room,p,m,now,entering);
        }

        static void Publish(Room room)
        {
            room.rev++;
            if (room.last==null) room.history.Clear();
            else if (room.last.events.Length>0)
            {
                if (room.history.Count>=10) room.history.RemoveAt(0);
                room.history.Add(new EventRow { rev=room.rev, events=room.last.events.TakeLast(80).ToArray() });
                room.last.events=Array.Empty<BattleEvent>();
            }
        }

        static IEnumerable<Member> Pending(Room room,double now) =>
            room.players.Where(q=>!q.bot && now-q.seen<.5 && q.input.cursor>q.cursor);

        static string Reply(Room room,Member p,JToken m,double now,bool entering,bool relay=false)
        {
            int since=m.Integer("since");
            var data=new Dictionary<string,object>
            {
                ["id"]=p.id,["rev"]=room.rev,["room"]=room.View(p,now),["ack"]=p.seq
            };
            var frame=room.last;
            if (frame==null) return Protocol.Serialize(data);
            var rows=room.history.Where(r=>!entering && r.rev>since).ToArray();
            bool predict=m.Integer("protocol")==2;
            if (predict)
            {
                data["eventRows"]=rows;
                data["round"]=room.round;
                data["cursor"]=p.cursor;
                data["age"]=p.packetAt>0 ? Math.Max(0,1000*(room.tickAt-p.packetAt)) : 0;
                if (room.phase=="play")
                {
                    if (frame.winner!=null) data["roundTime"]=frame.time;
                    data["acks"]=room.players.Where(q=>!q.bot).Select(q=>new {q.id,q.seq});
                    if (entering || room.rev>since) data["sim"]=room.checkpoint;
                    if (relay) data["relay"]=Pending(room,now)
                        .Where(q=>q.id!=p.id && q.input.n>0 && q.input.move!=null)
                        .Select(q=>
                        {
                            var move=q.input.move;
                            return new {q.id,frame=new {q.input.n,room.round,move.x,move.z,move.ax,move.az,move.d,
                                actions=q.input.actions.TakeLast(5)}};
                        });
                    return Protocol.Serialize(data);
                }
            }
            data["frame"]=new
            {
                t="state",frame.map,frame.time,frame.radius,frame.players,frame.shots,frame.zones,frame.winner,frame.hasDamageTotals,
                events=predict ? Array.Empty<BattleEvent>() : rows.SelectMany(row=>row.events).ToArray()
            };
            return Protocol.Serialize(data);
        }

        string Signals(Room room,string id,JToken m,double now)
        {
            var sender=room?.Human(id);
            if (sender==null || !sender.direct)
                return Protocol.Serialize(new {inbox=Array.Empty<object>()});
            int read=Math.Max(0,m.Integer("read"));
            room.mail.RemoveAll(s=>s.sent<now-25 || (s.to==id && s.serial<=read));
            var outgoing=room.touched>now-20 && room.phase is "draft" or "countdown" or "play"
                ? m.Items("out").Take(12) : Enumerable.Empty<JToken>();
            foreach (var item in outgoing)
            {
                string to=item.Str("to"),nonce=item.Str("nonce");
                var data=item.Field("data");
                if (to==id || room.Human(to)?.direct!=true || nonce==null || nonce.Length>48) continue;
                if (data is JObject)
                {
                    if (data.Str("t") is not ("offer" or "answer" or "hello" or "ice") ||
                        data.Str("g") is not {Length:<=64}) continue;
                }
                else if (data?.Type!=JTokenType.String) continue;
                if (data.ToString(Formatting.None).Length>12000) continue;
                if (room.mail.Any(s=>s.from==id && s.to==to && s.nonce==nonce) ||
                    room.mail.Count(s=>s.from==id && s.to==to)>=20) continue;
                room.mail.Add(new Signal {serial=++room.signalSerial,from=id,to=to,nonce=nonce,sent=now,data=data.DeepClone()});
            }
            store.Write(room);
            return Protocol.Serialize(new {inbox=room.mail.Where(s=>s.to==id).Take(32)
                .Select(s=>new {n=s.serial,s.from,s.data})});
        }
    }
}
