#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SpellBrawl.Server;

namespace SpellBrawl.Tests
{
    public sealed class UnityServerTests
    {
        static void Check(bool ok,string reason)
        {
            if (!ok) Assert.Fail(reason);
        }

        sealed class Game : IDisposable
        {
            public readonly string dir=Path.Combine(Path.GetTempPath(),"spell-brawl-"+Guid.NewGuid().ToString("N"));
            public UnityArenaServer api;
            public string code;
            public double now=2500;

            readonly bool backgroundSaves;
            public Game(bool backgroundSaves=false)
            {
                this.backgroundSaves=backgroundSaves;
                Restart();
            }
            public void Restart()
            {
                api?.Dispose();
                api=new UnityArenaServer(()=>now,dir,backgroundSaves:backgroundSaves);
            }
            public string PathFor(string room) => Path.Combine(dir,"rooms",room+".json");
            public JToken Call(int i,string t,object fields=null)
            {
                var obj=fields==null ? new JObject() : JObject.FromObject(fields);
                obj["name"] ??= "Игрок "+i;
                obj["key"] ??= (i+1).ToString("x64");
                obj["code"] ??= code;
                obj["t"]=t;
                var reply=JObject.Parse(api.Exchange(obj.ToString(Formatting.None)));
                if (t=="create" && reply.Str("error")==null) code=reply.Field("room").Str("code");
                return reply;
            }
            public void Dispose()
            {
                api.Dispose();
                Directory.Delete(dir,true);
            }

            public JToken FinishDuelInLava()
            {
                // Heart, Potion and Cloak can sustain 185 HP at 7.2 damage/s,
                // plus the time it takes to cross the edge of the arena.
                for (int i=0;i<400;i++)
                {
                    now+=.1;
                    Call(0,"sync",new {move=new {z=1,az=-1}});
                    var reply=Call(1,"sync");
                    if (reply.Field("room").Str("phase")=="results") return reply;
                }
                throw new AssertionException("Duel did not reach results after 40 seconds");
            }

            public void Draft(int humans)
            {
                var started=Call(0,"start");
                Check(started.Field("room").Str("phase")=="draft","host starts draft");
                for (int step=0;step<7;++step)
                {
                    for (int i=0;i<humans;++i)
                    {
                        var r=Call(i,"sync").Field("room");
                        var choices=r.Items("choices").Select(v=>(string)v).ToArray();
                        Check(choices.Distinct().Count()==3,"each offer has three unique cards");
                        Check(choices.All(c=>Cards.Get(c).category switch {
                            "item"=>step>3,"ultimate"=>step==3,_=>step<3
                        }),"correct deck");
                        var pick=new {step,id=choices[0],op=$"pick-{i}-{step}"};
                        var ok=Call(i,"pick",pick);
                        Check(ok.Field("room").Integer("step")==step+1,"accepted pick");
                        var retry=Call(i,"pick",pick);
                        Check(retry.Integer("rev")==ok.Integer("rev"),"pick retry does not mutate room twice");
                    }
                    now+=.22;
                }
                Check(Call(0,"sync").Field("room").Str("phase")=="countdown","all players ready");
                now+=2.6;
                for (int i=0;i<humans;i++) Call(i,"sync");
                now+=.4;
            }
        }

        [Test]
        public void Session()
        {
            using var g=new Game();
            var host=g.Call(0,"create",new {fill=false});
            Check(System.Text.RegularExpressions.Regex.IsMatch(g.code,@"^[A-Z2-9]{5}$"),"room code");
            Check(g.Call(0,"start").Str("messageKey")=="error.needPlayers","duel needs opponent");
            var guest=g.Call(1,"join");
            Check(guest.Field("room").Items("players").Count()==2,"join");
            Check(g.Call(1,"start").Str("messageKey")=="error.hostOnly","host only");
            Check(g.Call(2,"resume").Flag("expired"),"unknown guest cannot resume");
            Check(g.Call(0,"settings",new {map="ruins"}).Str("messageKey")=="error.map","arena only");
            Check(g.Call(0,"settings",new {mode="unknown"}).Str("messageKey")=="error.mode","invalid mode");
            g.Draft(2);
            var play=g.Call(1,"sync");
            Check(play.Field("room").Str("phase")=="play","countdown transitions to play");
            g.now+=.08;
            var active=g.Call(0,"sync",new {move=new {x=1},actions=new[]{new {seq=1,jump=true,cast=0,az=-1}}});
            Check(active.Integer("ack")==1,"action acknowledged");
            Check(active.Field("frame").Field("players")[0].Number("y")>0,"jump");
            var replay=g.Call(1,"sync",new {since=active.Integer("rev")-1});
            Check(replay.Field("frame").Items("events").Any(e=>e.Str("kind")=="jump"),"unseen events replayed");
            g.Restart();
            g.now+=.4;
            var resumed=g.Call(0,"resume");
            Check(resumed.Str("id")==host.Str("id"),"session survives restart");
            Check(resumed.Field("room").Items("picks").Count()==7,"loadout survives restart");
            Check(!resumed.Field("frame").Items("events").Any(),"no stale events on resume");
            var r=g.FinishDuelInLava();
            Check(r.Field("frame").Field("winner").Str("id")==guest.Str("id"),"guest wins after host walks into lava");
            Assert.IsNull(r.Field("frame").Field("winner").Field("team"));
            Check(g.Call(0,"lobby").Field("room").Items("players").Count()==2,"return to lobby");
            g.Call(0,"leave");
            Check(g.Call(1,"sync").Field("room").Str("host")==guest.Str("id"),"host migrates");
            g.Call(1,"leave");
            Check(g.Call(0,"resume").Flag("expired"),"empty room removed");
        }

        [Test]
        public void WinnerCanMoveAndJumpForThreeSecondsBeforeResults()
        {
            using var g=new Game();
            string host=g.Call(0,"create",new {fill=false}).Str("id");
            string guest=g.Call(1,"join").Str("id");
            g.Draft(2);
            var play=g.Call(0,"sync");
            Assert.AreEqual("play",play.Field("room").Str("phase"));
            double duration=play.Field("frame").Number("time");
            double wonAt=g.now;
            Assert.IsTrue(g.Call(1,"leave").Flag("left"));

            Match Continuing(JToken reply)
            {
                Assert.AreEqual("play",reply.Field("room").Str("phase"));
                Assert.AreEqual(duration,reply.Number("roundTime"),1e-8);
                var match=Checkpoint.Decode(reply.Str("sim"));
                Assert.AreEqual(host,match.winner?.id);
                Assert.IsTrue(match.players.Single(p=>p.id==host).alive);
                Assert.IsFalse(match.players.Single(p=>p.id==guest).alive);
                return match;
            }

            var won=Continuing(g.Call(0,"sync",new {protocol=2}));
            g.now=wonAt+.1;
            var moved=Continuing(g.Call(0,"sync",new {protocol=2,move=new {x=1},actions=new[]{new {seq=1,jump=true}}}));
            var winner=moved.players.Single(p=>p.id==host);
            Assert.Greater(winner.x,won.players.Single(p=>p.id==host).x);
            Assert.Greater(winner.y,0);

            g.Restart();
            g.now=wonAt+1.5;
            var resumed=Continuing(g.Call(0,"resume",new {protocol=2}));
            Assert.Greater(resumed.time,moved.time);
            g.now=wonAt+2.999;
            var last=Continuing(g.Call(0,"sync",new {protocol=2,actions=new[]{new {seq=2,jump=true}}}));
            Assert.Greater(last.players.Single(p=>p.id==host).y,0);

            g.now=wonAt+3;
            var result=g.Call(0,"sync",new {protocol=2});
            Assert.AreEqual("results",result.Field("room").Str("phase"));
            Assert.IsNull(result.Str("sim"));
            var frame=result.Field("frame");
            Assert.AreEqual(host,frame.Field("winner").Str("id"));
            Assert.AreEqual(duration,frame.Number("time"),1e-8);
        }

        [Test]
        public void DamageTotalsSurviveRestartAndResumeWithoutEventHistory()
        {
            using var g=new Game();
            string host=g.Call(0,"create",new {fill=false}).Str("id");
            g.Call(1,"join");
            g.Draft(2);
            // Close the distance between the two spawns and land one basic attack.
            for (int i=0;i<16;i++)
            {
                g.now+=.1;
                g.Call(0,"sync",new {move=new {z=-1}});
                g.Call(1,"sync");
            }
            g.now+=.1;
            g.Call(0,"sync",new {actions=new[]{new {seq=1,cast=0,az=-1}}});
            g.now+=1.3;
            var hit=g.Call(0,"sync").Field("frame").Items("events").Single(e=>e.Str("kind")=="hit");
            Assert.AreEqual(host,hit.Str("owner"));
            double damage=hit.Number("applied");
            Assert.Greater(damage,0);

            g.Restart();
            g.FinishDuelInLava();
            for (int i=0;i<2;++i)
            {
                var result=g.Call(i,"resume",new {protocol=2});
                Assert.IsEmpty(result.Items("eventRows"));
                Assert.IsNull(result.Str("sim"));
                var frame=result.Field("frame");
                Assert.IsTrue(frame.Flag("hasDamageTotals"));
                Assert.AreEqual(damage,frame.Items("players").Single(p=>p.Str("id")==host).Number("damageDealt"),1e-8);
                Assert.AreEqual(0,frame.Items("players").Single(p=>p.Str("id")!=host).Number("damageDealt"));
            }
            g.Call(0,"lobby");
            g.Draft(2);
            Assert.IsTrue(g.Call(0,"sync").Field("frame").Items("players").All(p=>p.Number("damageDealt")==0));
        }

        [Test]
        public void TenPlayersCanStartWithoutBots()
        {
            using var g=new Game();
            var host=g.Call(0,"create",new {mode="ffa",fill=false});
            Parallel.For(1,10,i=>Check(g.Call(i,"join").Str("error")==null,"concurrent join"));
            var r=g.Call(0,"sync").Field("room");
            Assert.AreEqual("ffa",r.Str("mode"));
            Assert.AreEqual(10,r.Items("players").Count());
            Assert.IsTrue(r.Items("players").All(p=>!p.Flag("bot") && p.Field("team")==null));
            Check(g.Call(10,"join").Str("messageKey")=="error.roomFull","room full");
            Assert.AreEqual("draft",g.Call(0,"start").Field("room").Str("phase"));
            Check(g.Call(11,"join").Str("messageKey")=="error.battleStarted","late join");
            for (int i=0;i<76;++i)
            {
                g.now+=2;
                Parallel.For(1,10,j=>g.Call(j,"sync"));
            }
            var play=g.Call(1,"sync");
            Check(play.Field("room").Str("phase")=="play","auto-pick, countdown and play");
            Check(play.Field("room").Str("host")!=host.Str("id"),"inactive host replaced");
            Assert.IsTrue(play.Field("frame").Items("players").All(p=>p.Field("team")==null));
            Check(play.Field("frame").Field("players")[0].Flag("bot"),"bot took over");
            var back=g.Call(0,"resume");
            Check(!back.Field("frame").Field("players")[0].Flag("bot"),"host regains controls");
            Check(back.Field("room").Items("picks").Select(p=>(string)p).Distinct().Count()==7,"auto draft unique cards");
        }

        [Test]
        public void OnlyFreeForAllIsAccepted()
        {
            using var g=new Game();
            var invalid=new object[]{"teams","unknown"," ",1,false};
            foreach (var mode in invalid)
                Assert.AreEqual("error.mode",g.Call(0,"create",new {mode}).Str("messageKey"));
            Assert.IsEmpty(Directory.GetFiles(Path.Combine(g.dir,"rooms")));

            var created=g.Call(0,"create",new {mode="",fill=false});
            Assert.AreEqual(1,created.Integer("rev"));
            Assert.AreEqual("ffa",created.Field("room").Str("mode"));
            Assert.IsFalse(created.Field("room").Flag("fill",true));
            Assert.IsTrue(g.Call(0,"settings",new {fill=true}).Field("room").Flag("fill"));
            var updated=g.Call(0,"settings",new {mode="",fill=false,op="bots"});
            Assert.AreEqual("ffa",updated.Field("room").Str("mode"));
            Assert.IsFalse(updated.Field("room").Flag("fill",true));

            var before=File.ReadAllText(g.PathFor(g.code));
            Assert.AreEqual("error.mode",g.Call(0,"create",new {mode="teams"}).Str("messageKey"));
            foreach (var mode in invalid)
                Assert.AreEqual("error.mode",g.Call(0,"settings",new {mode,fill=true}).Str("messageKey"));
            Assert.AreEqual("error.mode",g.Call(0,"settings",new {mode="teams",op="bots"}).Str("messageKey"));
            Assert.AreEqual("error.command",g.Call(0,"team",new {team=2}).Str("messageKey"));
            Assert.AreEqual(before,File.ReadAllText(g.PathFor(g.code)));
            var sync=g.Call(0,"sync");
            Assert.AreEqual(updated.Integer("rev"),sync.Integer("rev"));
            Assert.IsTrue(JToken.DeepEquals(updated.Field("room"),sync.Field("room")));
        }

        [Test]
        public void UnsupportedRoomModesAreNotRestored()
        {
            using var g=new Game();
            g.Call(0,"create");
            string path=g.PathFor(g.code);
            var saved=JObject.Parse(File.ReadAllText(path));
            saved["mode"]="teams";
            File.WriteAllText(path,saved.ToString(Formatting.None));
            g.Restart();
            Assert.AreEqual("error.roomClosed",g.Call(0,"resume").Str("messageKey"));
            Assert.AreEqual("error.roomMissing",g.Call(1,"join").Str("messageKey"));
        }

        [TestCase(117,170,3)]
        [TestCase(144,170,3)]
        [TestCase(204,220,2)]
        [TestCase(131,131,0)]
        [TestCase(132,132,5)]
        [TestCase(133,133,0)]
        [TestCase(155,155,4)]
        [TestCase(156,170,3)]
        public void RestoreLegacyAppearanceInSeatFrameAndCheckpoint(int code,int expected,int palette)
        {
            using var g=new Game();
            g.Call(0,"create",new {fill=false});
            g.Call(1,"join");
            g.Draft(2);
            g.Call(0,"sync");
            g.api.Flush();
            var path=g.PathFor(g.code);
            var saved=JObject.Parse(File.ReadAllText(path));
            var battle=Checkpoint.Decode(saved.Str("checkpoint"));
            foreach (var roster in new[]{saved,saved["last"]})
            {
                roster["players"][0]["outfit"]=code;
                roster["players"][0]["skin"]=4;
            }
            battle.players[0].outfit=code;
            battle.players[0].skin=4;
            saved["checkpoint"]=Checkpoint.Encode(battle);
            File.WriteAllText(path,saved.ToString(Formatting.None));
            g.Restart();

            var restored=g.Call(0,"resume");
            foreach (var roster in new[]{restored["room"],restored["frame"]})
            {
                var host=roster["players"][0];
                Assert.AreEqual((expected,palette),(host.Integer("outfit"),host.Integer("skin")));
            }
            var player=Checkpoint.Decode(g.Call(0,"sync",new {protocol=2}).Str("sim")).players[0];
            Assert.AreEqual((expected,palette),(player.outfit,player.skin));
        }

        [Test]
        public void Outfits()
        {
            using var g=new Game();
            var host=g.Call(0,"create",new {fill=false,skin=5,outfit=14});
            var guest=g.Call(1,"join",new {skin=3,outfit=255});
            void Verify(JToken state)
            {
                var players=state.Field("players");
                Check(players[0].Str("id")==host.Str("id") && players[0].Integer("outfit")==170 &&
                    players[0].Integer("skin")==3,"legacy host outfit");
                Check(players[1].Str("id")==guest.Str("id") && players[1].Integer("outfit")==220 &&
                    players[1].Integer("skin")==2,"guest outfit");
            }
            Verify(guest.Field("room"));
            Verify(g.Call(0,"start").Field("room"));
            g.now+=70;
            g.Call(0,"sync");
            g.now+=70;
            Verify(g.Call(0,"sync").Field("frame"));
            g.now+=1;
            g.Call(1,"sync");
            g.now+=2.2;
            var live=g.Call(0,"sync",new {protocol=2});
            var sim=Checkpoint.Decode(live.Str("sim"));
            Check(sim.players[0].outfit==170 && sim.players[1].outfit==220,"prediction checkpoint preserves outfit");
            g.now+=1;
            var away=g.Call(0,"sync").Field("frame");
            Verify(away);
            Check(away.Field("players")[1].Flag("bot"),"bot proxy active");
            var back=g.Call(1,"resume",new {outfit=7,protocol=2});
            Verify(back.Field("room"));
            Check(!Checkpoint.Decode(back.Str("sim")).players[1].bot,"rejoin removes proxy");
            Verify(g.FinishDuelInLava().Field("frame"));
            Verify(g.Call(0,"lobby").Field("room"));
            Verify(g.Call(0,"start").Field("room"));

            using var bad=new Game();
            bad.Call(0,"create");
            foreach (var (value,index) in new object[]{256,-1,1.5,"1",new {}}.Select((v,i)=>(v,i)))
                Check(bad.Call(index+1,"join",new {outfit=value}).Field("room").Items("players")
                    .All(p=>p.Integer("outfit")==170 && p.Integer("skin")==3),
                    "bad outfit rejected");
            using var bots=new Game();
            bots.Call(0,"create",new {skin=1,outfit=37});
            var expected=new SoloSession("Mage",1,37).Room.players.Select(p=>(p.outfit,p.skin));
            var actual=bots.Call(0,"start").Field("room").Items("players").Select(p=>(p.Integer("outfit"),p.Integer("skin")));
            Check(expected.SequenceEqual(actual),"same bot outfits and palettes as solo");
            CollectionAssert.AreEqual(new[]{170,220,131,132,133,134,135,136,137,138},actual.Select(p=>p.Item1));
        }

        [Test]
        public void Protocol2()
        {
            using var g=new Game();
            string id=g.Call(0,"create",new {fill=false}).Str("id");
            string guest=g.Call(1,"join").Str("id");
            g.Draft(2);
            const long first=1797750031014000L;
            var play=g.Call(0,"sync",new {protocol=2,cursor=first});
            int since=play.Integer("rev");
            Check(play.Integer("round")==1 && !Checkpoint.Decode(play.Str("sim")).players[1].bot,
                "play starts with both humans and a usable checkpoint");
            Check(play.Field("frame")==null,"prediction avoids duplicate frames");
            g.now+=.1;
            var actions=new[]{new {jump=true,cast=0,seq=1,az=-1}};
            var a=g.Call(0,"sync",new {protocol=2,since,cursor=first+2,move=new {x=1},actions});
            g.now+=.12;
            var b=g.Call(0,"sync",new {protocol=2,since,cursor=first+1,move=new {x=-1}});
            var match=Checkpoint.Decode(b.Str("sim"));
            Check(b.Cursor()==first+2 && match.players[0].moveX==1,"an older request cannot replace newer input");
            Check(b.Integer("ack")==1 && b.Number("age")>0,"ack and input age");
            Check(b.Items("acks").Single(v=>v.Str("id")==id).Integer("seq")==1,"peer acknowledgment");
            int jumps=0;
            foreach (var reply in new[]{a,b})
            {
                jumps+=reply.Items("eventRows").Where(row=>row.Integer("rev")>since)
                    .SelectMany(row=>row.Items("events")).Count(e=>e.Str("kind")=="jump" && e.Str("owner")==id);
                since=reply.Integer("rev");
            }
            Check(jumps==1,"out-of-order polls deliver the jump once");
            Check(!b.ToString(Formatting.None).Contains(1.ToString("x64")) && !b.ToString(Formatting.None).Contains("pick-0-6"),
                "no key or op IDs in game state");
            var idle=g.Call(0,"sync",new {protocol=2,since,cursor=first+3});
            Check(idle.Str("sim")==null && !idle.Items("eventRows").Any(),"empty delta without old events");
            Check(g.Call(0,"sync",new {protocol=2,sim=b.Str("sim")}).Str("messageKey")=="error.request",
                "no client-supplied state accepted");

            // A release can be delivered before the corresponding short press.
            // The carried tap must affect exactly one checkpoint.
            g.now+=.08;
            var release=new {x=0,tap=new {cursor=first+4,x=-1}};
            var moved=g.Call(0,"sync",new {protocol=2,cursor=first+5,move=release});
            Check(Checkpoint.Decode(moved.Str("sim")).players[0].moveX==-1,"unacknowledged movement tap preserved");
            g.now+=.08;
            var still=g.Call(0,"sync",new {protocol=2,cursor=first+6,move=release});
            Check(Checkpoint.Decode(still.Str("sim")).players[0].moveX==0,"tap consumed only once");
            since=still.Integer("rev");
            g.now+=.001;
            g.Call(1,"sync",new {protocol=2,since,n=first,cursor=first,id,actions,
                move=new {x=123,z=-123,d=100,damage=1000,hp=10000,outfit=55}});
            var peer=g.Call(0,"sync",new {protocol=2,since,relay=true,cursor=first+7});
            var row=peer.Items("relay").Single();
            var frame=row.Field("frame");
            Check(row.Str("id")==guest && frame.Cursor("n")==first && frame.Integer("round")==1,"relay sender and round");
            Check(frame.Number("x")==1 && frame.Number("z")==-1 && frame.Number("d")==36,
                "bounded move and aim");
            Check(frame.Items("actions").Single().Flag("jump") && !frame.ToString(Formatting.None).Contains("damage") &&
                !frame.ToString(Formatting.None).Contains("hp") && !frame.ToString(Formatting.None).Contains("outfit"),"only controls reach peers");
            g.now+=.035;
            var priority=g.Call(1,"sync",new {protocol=2,since,n=first+1,cursor=first+1,actions});
            Check(priority.Integer("rev")>since && priority.Items("acks").Count(q=>q.Integer("seq")==1)==2,
                "same sequence on two players remains independent and runs on the next tick");
            Check(priority.Items("eventRows").SelectMany(r=>r.Items("events"))
                .Count(e=>e.Str("kind")=="jump" && e.Str("owner")==guest)==1,"peer jump emitted once");
            g.now+=.001;
            g.Call(1,"sync",new {protocol=2,cursor=first+2,actions=new[] {new {jump=true,seq=2}}});
            g.now+=.65;
            var late=g.Call(0,"sync",new {protocol=2,cursor=first+8,since=priority.Integer("rev")});
            Check(late.Items("acks").Single(q=>q.Str("id")==guest).Integer("seq")==2 &&
                !late.Items("eventRows").SelectMany(r=>r.Items("events")).Any(e=>e.Str("kind")=="jump"),
                "stale actions are consumed without replay");
        }

        [TestCase(30)]
        [TestCase(60)]
        [TestCase(120)]
        public void ClockRunsThirtyStepsWithoutPollingAndPersistsTheLastRevision(int fps)
        {
            using var g=new Game(backgroundSaves:true);
            g.Call(0,"create",new {fill=false});
            g.Call(1,"join");
            g.Draft(2);
            var start=g.Call(0,"sync",new {protocol=2,cursor=1});
            var begin=g.now;
            double expected=Checkpoint.Decode(start.Str("sim")).time+1;
            var queued=g.Call(0,"sync",new {protocol=2,cursor=2,actions=new[]{new {jump=true,seq=1}}});
            Assert.AreEqual(0,queued.Integer("ack"));
            for (int i=1;i<=fps;i++)
            {
                g.now=begin+(double)i/fps;
                g.api.Tick();
                g.api.Tick(); // two callbacks at a single timestamp
            }
            g.api.Flush();
            var disk=JObject.Parse(File.ReadAllText(g.PathFor(g.code)));
            Assert.AreEqual(begin,disk.Number("touched"),1e-8,"Only clients renew the lease");
            Assert.AreEqual(start.Integer("rev")+30,disk.Integer("rev"));
            Assert.AreEqual(expected,Checkpoint.Decode(disk.Str("checkpoint")).time,1e-8);
            var sync=g.Call(0,"sync",new {protocol=2,since=start.Integer("rev"),cursor=3});
            Assert.AreEqual(1,sync.Integer("ack"));
            Assert.AreEqual(disk.Integer("rev"),sync.Integer("rev"),"Polling did not advance an extra tick");
            Assert.AreEqual(disk.Str("checkpoint"),sync.Str("sim"));
            Assert.AreEqual(1,sync.Items("eventRows").SelectMany(row=>row.Items("events"))
                .Count(e=>e.Str("kind")=="jump"));
            g.Restart();
            var resume=g.Call(0,"resume",new {protocol=2,cursor=4});
            Assert.AreEqual(1,resume.Integer("ack"));
            Assert.AreEqual(expected,Checkpoint.Decode(resume.Str("sim")).time,1e-8);
        }

        [Test]
        public void DraftDeadlineRunsWithoutTrafficAndDoesNotRenewLease()
        {
            using var g=new Game(backgroundSaves:true);
            g.Call(0,"create");
            var choice=g.Call(0,"start").Field("room").Items("choices").First().ToString();
            g.now+=20.1;
            g.api.Tick();
            g.api.Flush();
            var disk=JObject.Parse(File.ReadAllText(g.PathFor(g.code)));
            Assert.AreEqual(choice,disk.Items("players").First().Items("picks").Single().ToString());
            g.now+=100;
            g.api.Tick();
            Assert.IsTrue(g.Call(0,"resume").Flag("expired"));
        }

        [Test]
        public void RejectedCommandDoesNotAdvanceOrInjectActionsIntoTheLiveBattle()
        {
            using var g=new Game();
            g.Call(0,"create",new {fill=false});
            g.Call(1,"join");
            g.Draft(2);
            var start=g.Call(0,"sync",new {protocol=2,cursor=1});
            g.now+=Match.Tick;
            var rejected=g.Call(0,"settings",new {fill=true,cursor=9,actions=new[]{new {jump=true,seq=1}}});
            Assert.AreEqual("error.lobbyOnly",rejected.Str("messageKey"));
            g.api.Tick();
            var sync=g.Call(0,"sync",new {protocol=2,cursor=2,since=start.Integer("rev")});
            var battle=Checkpoint.Decode(sync.Str("sim"));
            Assert.AreEqual(Checkpoint.Decode(start.Str("sim")).time+Match.Tick,battle.time,1e-8);
            Assert.AreEqual(0,battle.players[0].y);
            Assert.AreEqual(0,sync.Integer("ack"));
            Assert.IsFalse(sync.Items("eventRows").Any());
        }

        [Test]
        public void BackgroundSaveCannotOvertakeASynchronousCommandOrResurrectADeletedRoom()
        {
            using var g=new Game(backgroundSaves:true);
            g.Call(0,"create");
            string path=g.PathFor(g.code);
            g.now+=.6;
            g.Call(0,"sync");
            g.api.Tick();
            var updated=g.Call(0,"settings",new {fill=false});
            var disk=JObject.Parse(File.ReadAllText(path));
            Assert.AreEqual(updated.Integer("rev"),disk.Integer("rev"));
            Assert.IsFalse(disk.Flag("fill",true));
            g.now+=.6;
            g.Call(0,"sync");
            g.api.Tick();
            Assert.IsTrue(g.Call(0,"leave").Flag("left"));
            g.api.Flush();
            Assert.IsFalse(File.Exists(path) || File.Exists(path+".bak") || File.Exists(path+".new"));
        }

        [Test]
        public void Signals()
        {
            using var g=new Game();
            string host=g.Call(0,"create",new {direct=true}).Str("id");
            string guest=g.Call(1,"join",new {direct=true}).Str("id");
            string off=g.Call(2,"join").Str("id");
            var packet=new {@out=new[]{
                new {to=guest,nonce="x",data="private-offer"},
                new {to=off,nonce="y",data="private-offer"}
            }};
            g.Call(0,"signal",packet);
            Check(!g.Call(1,"signal").Items("inbox").Any(),"no handshake before draft");
            g.Call(0,"start");
            g.Call(0,"signal",packet);
            g.Call(0,"signal",packet);
            g.Call(3,"signal",packet);
            g.Restart();
            Check(!g.Call(2,"signal").Items("inbox").Any(),"peer opt-out");
            var mail=g.Call(1,"signal").Items("inbox").Single();
            Check(mail.Str("from")==host && mail.Str("data")=="private-offer",
                "only one authorized copy reaches recipient");
            Check(!g.Call(1,"sync").ToString(Formatting.None).Contains("private-offer"),"signals are absent from game frames");
            Check(!g.Call(1,"signal",new {read=mail.Integer("n")}).Items("inbox").Any(),"read acknowledgment");
            g.Call(0,"signal",new {@out=new[]{new {to=guest,nonce="z",data=new {t="offer",s="private-sdp",g="012345"}}}});
            g.now+=21;
            Check(g.Call(1,"signal").Items("inbox").Single().Field("data").Str("s")=="private-sdp","signal lifetime");
            g.now+=5;
            Check(!g.Call(1,"signal").Items("inbox").Any(),"signal expired after 25 seconds");
        }

        [Test]
        public void Expiry()
        {
            using var g=new Game();
            Check(g.Call(0,"create",new {key="bad"}).Flag("expired"),"invalid seat secret");
            Check(g.Call(0,"create",new {name=" <> "}).Str("messageKey")=="error.nameRequired","empty display name");
            var host=g.Call(0,"create",new {name="  <A>   😺\u202e "});
            Check(host.Field("room").Field("players")[0].Str("name")=="A 😺","safe normalized name");
            Check(g.Call(0,"create").Str("id")==host.Str("id"),"create retry");
            string previous=g.code;
            g.Call(1,"join");
            Check(g.Call(1,"join").Field("room").Items("players").Count()==2,"join retry");
            g.now+=91;
            Check(g.Call(0,"sync").Field("room").Items("players").Count()==1,"vacant lobby seat reclaimed");
            g.now+=121;
            var stale=g.Call(0,"resume");
            Check(stale.Flag("expired") && stale.Str("messageKey")=="error.roomClosed","room expires after 120 seconds");
            Check(g.Call(2,"join").Str("messageKey")=="error.roomMissing","localizable join error");
            g.Call(1,"create");
            Check(!File.Exists(g.PathFor(previous)) && g.Call(1,"sync").Field("room").Items("players").Count()==1,"expired room and seats reclaimed");
        }

        [Test]
        public void Metrics()
        {
            using var g=new Game();
            bool Valid(object data)=>g.Call(0,"metrics",new {payload=data}).Flag("ok");
            Check(Valid(new {goal="sb_room",role="host"}),"room metric");
            Assert.IsTrue(Valid(new {goal="sb_round_start",mode="ffa"}));
            Assert.IsFalse(Valid(new {goal="sb_round_start",mode="teams"}));
            Check(Valid(new {goal="sb_pick",card=Cards.All[1].id,step=0}),"known card metric");
            Check(!Valid(new {goal="sb_room",role="arbitrary text"}),"unstructured metric rejected");
            Check(!Valid(new {goal="sb_pick",card="unknown"}) &&
                !Valid(new {goal="sb_pick",offers=new[]{"unknown"}}),"unknown cards rejected");
            foreach (string key in new[]{"id","player","name","key","code","url","ip","text"})
                Check(!Valid(new Dictionary<string,string> {["goal"]="sb_room",[key]="sensitive"}),"private field rejected");
        }


        [Test]
        public void RestoreLastCompleteRoomIfLatestFileIsCorrupt()
        {
            using var g=new Game();
            string host=g.Call(0,"create").Str("id");
            g.Call(1,"join");
            string path=g.PathFor(g.code);
            Assert.IsTrue(File.Exists(path+".bak"));
            File.WriteAllText(path,"{");
            g.Restart();
            var restored=g.Call(0,"resume");
            Assert.AreEqual(host,restored.Str("id"));
            Assert.AreEqual(1,restored.Field("room").Items("players").Count());
            g.Restart();
            Assert.AreEqual(host,g.Call(0,"resume").Str("id"));
        }

        [Test]
        public void InvalidRequestsDoNotChangeCommittedRoom()
        {
            using var g=new Game();
            var host=g.Call(0,"create",new {mode="ffa",fill=false});
            var before=File.ReadAllText(g.PathFor(g.code));
            Check(g.Call(0,"settings",new {mode="ffa",fill="yes"}).Str("messageKey")=="error.bots","bad fill");
            Assert.AreEqual(before,File.ReadAllText(g.PathFor(g.code)));
            Check(g.Call(0,"sync").Integer("rev")==host.Integer("rev"),"unchanged revision");
            Check(JObject.Parse(g.api.Exchange("{")).Str("messageKey")=="error.json","invalid JSON");
            Check(JObject.Parse(g.api.Exchange(new string('a',65537))).Str("messageKey")=="error.requestSize","length cap");
            Check(JObject.Parse(g.api.Exchange("{\"t\":\"ping\"}")).Flag("online"),"ping after malformed data");
        }
    }
}
#endif
