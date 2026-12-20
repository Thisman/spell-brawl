using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace SpellBrawl.Tests
{
    public sealed class MetricsTests
    {
        const string Me="private-key", Other="peer-key";
        static readonly string[] Picks={"ray","dash","heal","meteor","watch","feather","boots"};

        static SoloRoom Room(string phase="play") => new SoloRoom
        {
            code="ABC23",phase=phase,quick=false,mode="ffa",picks=Picks,step=7,
            players=new[] { new Seat{id=Me,name="Private Name"},new Seat{id=Other},new Seat{id="bot-key",bot=true} }
        };
        static MatchState Frame(double time,params BattleEvent[] events) => new MatchState
        {
            time=time,events=events,players=new[] {
                new PlayerState{id=Me},new PlayerState{id=Other},new PlayerState{id="bot-key"}
            }
        };
        static RoundMetrics Begin(bool solo=false,string mode="ffa")
        {
            var metrics=new RoundMetrics();
            var room=Room();
            room.mode=mode;
            metrics.Room(room,Me,solo,0);
            return metrics;
        }

        [Test]
        public void DraftMeasuresOffersOnceAndCapsEachChoiceAtTwentySeconds()
        {
            var m=new RoundMetrics();
            var r=Room("draft");
            double now=1;
            for(int i=0;i<7;i++)
            {
                r.step=i;
                r.left=20;
                r.picks=Picks.Take(i).ToArray();
                r.choices=new[] { Picks[i],i<3?"blink":i==3?"swarm":"glass",i<3?"hook":i==3?"quake":"plate" };
                var choice=m.Room(r,Me,false,now);
                if(i==0) Assert.IsNull(choice);
                else
                {
                    Assert.AreEqual(i,choice.step);
                    Assert.AreEqual(1.6,choice.seconds);
                    Assert.AreEqual(Picks[i-1],choice.card);
                }
                r.left=19;
                Assert.IsNull(m.Room(r,Me,false,now+1));
                now+=i==6?21:1.6;
            }
            Assert.AreEqual(20,m.Room(Room("countdown"),Me,false,now).seconds);
            var report=m.Summary();
            Assert.AreEqual(21,report.offers.Count);
            CollectionAssert.AreEqual(Picks,report.picks);
            Assert.AreEqual(2,report.humans);
            Assert.AreEqual(1,report.bots);
            Assert.AreEqual(3,report.offers.Count(x=>x=="glass"));
            foreach(var value in new[]{Me,Other,"Private Name","ABC23","bot-key"})
                StringAssert.DoesNotContain(value,m.Save());
        }

        [Test]
        public void ReloadDoesNotDoubleCountConfirmedHitsOrIncludePredictedHits()
        {
            var m=Begin();
            BattleEvent Action(string kind,double amount=0) => new BattleEvent { owner=Me,spell="ray",kind=kind,damage=amount,push=true };
            var multi=Action("hit",14);multi.applied=3.5;
            var ghost=Action("hit",14);ghost.predicted=true;
            var first=Frame(1,Action("cast"),Action("beam"),Action("jump"),Action("hit",14),multi,ghost,Action("death"),
                new BattleEvent{owner=Other,kind="hit",damage=36,target=Me},new BattleEvent{kind="hit",damage=3,target=Me},
                new BattleEvent{kind="heal",owner=Me,amount=3,applied=2.5});
            first.players[0].outside=true;
            m.Frame(first);
            m.Frame(first);
            m.Network(100,30,1,1,60);
            m=RoundMetrics.Restore(m.Save());
            Assert.NotNull(m);
            m.Room(Room(),Me,false,1);
            m.Frame(first);
            m.Frame(Frame(.5,first.events));
            m.Frame(Frame(1.5));
            m.Network(200,0,0,1,30);
            var end=Frame(2);
            end.players[0].alive=false;
            end.players[0].kills=1;
            m.Frame(end);
            end.time=4;
            end.winner=new Winner{id=Other};
            Assert.IsTrue(m.Frame(end));
            Assert.IsFalse(m.Frame(end));
            var r=m.Summary();
            Assert.AreEqual(1,r.skills.Count);
            var s=r.skills.Single();
            Assert.AreEqual("ray",s.card);
            CollectionAssert.AreEqual(new[]{1,2,2,1},new[]{s.casts,s.hits,s.pushes,s.kills});
            CollectionAssert.AreEqual(new[]{17.5,39,3,2.5,2,1},new[]{r.damage,r.taken,r.lava,r.healing,r.pushes,r.jumps});
            CollectionAssert.AreEqual(new[]{150,200,100,30,30,45,2,1,50},new[]{r.ping,r.p95,r.jitter,r.directPing,r.directP95,r.fps,r.samples,r.directSamples,r.directPct});
            CollectionAssert.AreEqual(new[]{4d,2,.5,3,1,1},new[]{r.duration,r.survival,r.outside,r.place,r.kills,r.deaths});
            Assert.AreEqual("loss",r.outcome);
            Assert.IsNull(m.Save());
        }

        [Test]
        public void EliminatedTeamMemberCanWinAndSoloFpsExcludesNetwork()
        {
            var m=Begin(true,"teams");
            m.Network(120,30,2,2,55);
            var f=Frame(3);
            f.players[0].alive=false; f.players[0].team=1;
            m.Frame(f);
            f.time=15;f.winner=new Winner{team=1};
            Assert.IsTrue(m.Frame(f));
            var r=m.Summary();
            Assert.AreEqual("win",r.outcome);
            Assert.AreEqual(1,r.place);
            Assert.AreEqual(3,r.survival);
            Assert.AreEqual(0,r.samples+r.directSamples);
            Assert.AreEqual(55,r.fps);
            Assert.IsNull(m.Save());
        }

        [TestCase(true)]
        [TestCase(false)]
        public void AcceptFinalResultBeforeOrAfterRoomNotice(bool noticeFirst)
        {
            var m=Begin();
            var end=Frame(4);
            end.winner=new Winner{id=Me};
            m.Frame(Frame(4));
            if(noticeFirst)m.Room(Room("results"),Me,false,4);
            Assert.IsTrue(m.Frame(end));
            if(!noticeFirst)m.Room(Room("results"),Me,false,4);
            Assert.IsFalse(m.Frame(end));
            Assert.AreEqual("win",m.Summary().outcome);
        }

        [Test]
        public void BasicShotsUseAppliedDamageAndIgnorePassiveAndCosmeticEvents()
        {
            var m=Begin();
            m.Frame(Frame(.1,
                new BattleEvent{kind="shoot",spell="bolt",owner=Me},
                new BattleEvent{kind="burst",spell="bolt",owner=Me},
                new BattleEvent{kind="hit",spell="bolt",owner=Me,damage=6,blocked=6},
                new BattleEvent{kind="hit",spell="bolt",owner=Me,damage=6,applied=1},
                new BattleEvent{kind="cast",spell="boots",owner=Me}));
            var s=m.Summary().skills.Single();
            Assert.AreEqual("bolt",s.card);
            Assert.AreEqual(1,s.casts);
            Assert.AreEqual(2,s.hits);
            Assert.AreEqual(1,s.damage);
        }

        [Test]
        public void MetricsHaveBoundedSamplesAndRejectBrokenResumeData()
        {
            var m=Begin();
            for(int i=0;i<1024;++i)m.Network(i+1,0,0,1,60);
            Assert.AreEqual(512,m.Summary().samples);
            Assert.IsNull(RoundMetrics.Restore("{}"));
            Assert.IsNull(RoundMetrics.Restore(m.Save().Replace("ray","private-name")));
            Assert.NotNull(RoundMetrics.Restore(m.Save()));
        }

        [TestCase("https://example.test/?scene=spells&lang=ru","Spells")]
        [TestCase("https://example.test/?room=ABC23&scene=models","Customization")]
        [TestCase("https://example.test/?scene=other","Main")]
        [TestCase("","Main")]
        public void DirectSceneEntry(string address,string expected) => Assert.AreEqual(expected,GameEntry.SceneFor(address));
    }
}
