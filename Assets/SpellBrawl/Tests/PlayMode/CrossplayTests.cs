#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace SpellBrawl.PlayTests
{
    public sealed class CrossplayTests
    {
        [UnityTest, Category("Crossplay")]
        public IEnumerator TwoPlayersDraftCastAndFinishDuelOverUnityTransport()
        {
            // Game time is deterministic. The actual WebSocket handshake, packets
            // and reliable acknowledgements are handled by Unity Transport.
            double now=1000;
            using var arena=new UnityArenaServer(()=>now,directory:"");
            using var server=new UnityRoomHost(arena.Exchange,port:0);
            using var host=new RoomClient(server.Port);
            using var guest=new RoomClient(server.Port);
            string error=null;
            host.Error+=(key,message)=>error="Host: "+key+" "+message;
            guest.Error+=(key,message)=>error="Guest: "+key+" "+message;
            bool hostLeft=false, guestLeft=false;
            host.Left+=()=>hostLeft=true;
            guest.Left+=()=>guestLeft=true;

            IEnumerator WaitFor(string stage,Func<bool> ready)
            {
                double deadline=Time.realtimeSinceStartupAsDouble+10;
                while (!ready())
                {
                    if (Time.realtimeSinceStartupAsDouble>=deadline)
                        Assert.Fail($"Timed out at {stage}. Host {host.Room.phase}/{host.Room.step}, guest {guest.Room.phase}/{guest.Room.step}.");
                    now+=1d/30;
                    server.Update();
                    arena.Tick();
                    host.Update(now);
                    guest.Update(now);
                    Assert.IsNull(error,stage);
                    Assert.IsFalse(host.Reconnecting || guest.Reconnecting,"Transport lost at "+stage);
                    yield return null;
                }
            }

            host.Create("Host",2,131);
            yield return WaitFor("create",()=>host.Room.phase=="lobby");
            Assert.IsTrue(host.UsingTransport && host.IsHost);
            Assert.AreEqual(5,host.Room.code.Length);
            host.Settings(false);
            yield return WaitFor("disable bots",()=>!host.Room.fill);
            guest.Join(host.Room.code,"Guest",3,155);
            yield return WaitFor("join",()=>guest.Room.phase=="lobby" && host.Room.players.Length==2);
            Assert.IsTrue(guest.UsingTransport);
            Assert.AreNotEqual(host.Id,guest.Id);
            Assert.AreEqual(host.Id,guest.Room.host);
            Assert.AreEqual(host.Room.code,guest.Room.code);
            foreach (var client in new[]{host,guest})
            {
                Assert.AreEqual("ffa",client.Room.mode);
                Assert.IsFalse(client.Room.fill);
                Assert.AreEqual(2,client.Room.players.Length);
                var owner=client.Room.players.Single(p=>p.id==host.Id);
                var visitor=client.Room.players.Single(p=>p.id==guest.Id);
                Assert.AreEqual((131,0),(owner.outfit,owner.skin));
                Assert.AreEqual((155,4),(visitor.outfit,visitor.skin));
            }

            host.Start();
            yield return WaitFor("draft",()=>host.Room.phase=="draft" && guest.Room.phase=="draft");
            for (int step=0;step<7;++step)
            {
                var a=host.Room.choices;
                var b=guest.Room.choices;
                Assert.AreEqual(3,a.Length);
                Assert.AreEqual(3,b.Length);
                host.Pick(step,a[0],now);
                guest.Pick(step,b[1],now);
                yield return WaitFor("pick "+step,()=>host.Room.step==step+1 && guest.Room.step==step+1);
                Assert.AreEqual(a[0],host.Room.picks[step]);
                Assert.AreEqual(b[1],guest.Room.picks[step]);
            }
            yield return WaitFor("countdown",()=>host.Room.phase=="countdown" && guest.Room.phase=="countdown");
            yield return WaitFor("play",()=>host.Predicting && guest.Predicting);
            Assert.AreEqual("play",host.Room.phase);
            Assert.AreEqual("play",guest.Room.phase);

            // Count only authoritative events. A local prediction cannot satisfy
            // the cast assertion, even if it is rendered before the server replies.
            bool Shot(BattleEvent e) => e.owner==guest.Id && e.kind=="shoot" && e.spell=="bolt" && !e.predicted;
            int byHost=0,byGuest=0;
            MatchState confirmed=null;
            host.Confirmed+=frame=>{ byHost+=frame.events.Count(Shot); confirmed=frame; };
            guest.Confirmed+=frame=>byGuest+=frame.events.Count(Shot);
            guest.Input(new MatchInput {az=1,d=24,cast=0});
            yield return WaitFor("confirmed shot",()=>byHost>0 && byGuest>0);
            Assert.IsTrue(host.UsingTransport && guest.UsingTransport);
            guest.Leave();
            yield return WaitFor("confirmed winner",()=>confirmed?.winner!=null);
            Assert.AreEqual("play",host.Room.phase);
            Assert.IsTrue(host.Predicting);
            double duration=confirmed.time;
            Assert.Greater(duration,0);
            host.Input(new MatchInput {x=1,jump=true});
            yield return WaitFor("winner jumping",()=>confirmed.players.Any(p=>p.id==host.Id && p.y>0 && p.x>0));
            Assert.AreEqual(duration,confirmed.time);
            yield return WaitFor("guest exit and results",()=>guestLeft && host.Room.phase=="results");
            Assert.AreEqual(duration,confirmed.time);
            var winner=confirmed.winner;
            Assert.AreEqual(1,byHost);
            Assert.AreEqual(1,byGuest);
            Assert.IsNotNull(winner);
            Assert.AreEqual(host.Id,winner.id);
            Assert.AreEqual("Host",winner.name);
            Assert.IsFalse(hostLeft);

            host.Lobby();
            yield return WaitFor("back to lobby",()=>host.Room.phase=="lobby");
            Assert.AreEqual(host.Id,host.Room.players.Single().id);
            Assert.AreEqual(0,host.Room.step);
            Assert.IsEmpty(host.Room.picks);
            host.Leave();
            yield return WaitFor("host exit",()=>hostLeft);
        }
    }
}
#endif
