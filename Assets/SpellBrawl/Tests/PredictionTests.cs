using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace SpellBrawl.Tests
{
    // C# versions of the browser prediction, realtime, motion and impact scenarios.
    public sealed class PredictionTests
    {
        const double Dt=1.0/60;
        Match server;
        Prediction client;
        Player A => server.players[0];
        Player B => server.players[1];
        string viewer;

        void Begin(string local="A",string spell="ray",double distance=4,double hp=120,double shield=0)
        {
            viewer=local;
            server=new Match(new[]{"A","B","C"}.Select(id=>new Player
                {id=id,name=id,picks=new[] {spell,"hook","blink","solar"}}).ToArray(),random:()=>.5);
            server.seed=94029;
            A.x=A.z=B.z=0;
            B.x=distance;
            B.hp=hp;
            B.shield=shield;
            if (shield>0) server.Buff(B,"shield",4);
            client=new Prediction(local);
            Sync(0);
            Render(0);
        }

        static MatchInput Action(int slot=1) => new MatchInput { ax=1,d=8,cast=slot,seq=1 };

        void Sync(double ms,int ack=0)
        {
            client.Accept(Checkpoint.Encode(server),ms*.001,ms*.001,viewer=="A" ? ack : 0,
                new[] {new Acknowledgment {id="A",seq=ack}});
        }

        void Send(MatchInput action=null,double ms=1)
        {
            action ??= Action();
            if (viewer=="A") client.Input(action,action,ms*.001);
            else client.Remote("A",ControlFrame.Create(action.seq,1,action,new[]{action}),ms*.001);
        }

        MatchState Render(double ms) => client.Render(ms*.001,Dt);
        void Advance(int ticks) { for (int i=0;i<ticks;i++) server.Step(); }

        [TestCase("A")]
        [TestCase("B")]
        public void ConfirmedWinnerStillMovesAndCastsForPlayersAndSpectators(string local)
        {
            Begin(local);
            server.Remove("B");
            server.Remove("C");
            Sync(10);
            Render(10);
            Send(new MatchInput {seq=1,x=1,ax=1,cast=0},20);
            var display=Render(180);
            Assert.AreEqual("A",display.winner.id);
            Assert.Greater(display.players[0].x,0);
            Assert.IsTrue(display.shots.Any(s=>s.owner=="A" && s.spell=="bolt"));
            Assert.AreEqual(0,A.x);
            Assert.IsEmpty(server.shots);
        }

        [Test]
        public void TapBetweenPollsSurvivesOnlyOnce()
        {
            var steering=new Steering();
            steering.Record(1,0,.02);
            steering.Record(0,0,.08);
            Assert.AreEqual(.2,steering.Packet(.3).x,1e-8);
            Assert.AreEqual((0d,0d),steering.Packet(.6));
            steering.Record(1,1,.62);
            var (x,z)=steering.Packet(.8);
            Assert.AreEqual(1,Maps.Hypot(x,z),1e-8);
            steering.Record(0,0,.9);
            Assert.AreEqual((0d,0d),steering.Packet(.91));
        }

        [Test]
        public void ReleaseCarriesTapUntilConfirmation()
        {
            Begin();
            client.Input(new MatchInput {x=1},null,.255);
            client.Packet(3,.26);
            client.Input(new MatchInput(),null,.288);
            Assert.AreEqual(3,client.Packet(4,.29).tap.cursor);
            client.Accept(Checkpoint.Encode(server),.29,.45,acknowledgedCursor:4);
            Assert.IsNull(client.Packet(5,.46).tap);
        }

        [Test]
        public void PeerMaySendOnlyBoundedControlsForThisRound()
        {
            var frame=JsonUtility.FromJson<ControlFrame>(@"{""n"":1,""round"":4,""x"":999,""health"":-1,""kill"":true,
                ""ax"":-3,""actions"":[{""seq"":1,""jump"":true,""cast"":0,""kill"":true},{""seq"":2,""cast"":9}]}");
            var valid=frame.Validate(4);
            Assert.AreEqual(1,valid.x);
            Assert.AreEqual(-1,valid.ax);
            Assert.AreEqual(1,valid.actions.Length);
            Assert.IsTrue(valid.actions[0].jump);
            StringAssert.DoesNotContain("kill",JsonUtility.ToJson(valid));
            StringAssert.DoesNotContain("health",JsonUtility.ToJson(valid));
            Assert.IsNull(frame.Validate(5));
            frame.n=0;
            Assert.IsNull(frame.Validate(4));
            frame.n=long.MaxValue;
            Assert.IsNull(frame.Validate(4));
        }

        [Test]
        public void CheckpointRejectsUnsupportedModesAndKeepsTheFfaLayout()
        {
            Begin();
            var bytes=Convert.FromBase64String(Checkpoint.Encode(server));
            using var stream=new System.IO.MemoryStream(bytes);
            using var reader=new System.IO.BinaryReader(stream);
            Assert.AreEqual(1,reader.ReadInt32());
            Assert.IsTrue(reader.ReadBoolean());
            Assert.AreEqual("ffa",reader.ReadString());
            bytes[stream.Position-1]=(byte)'x';
            Assert.Throws<System.IO.InvalidDataException>(()=>Checkpoint.Decode(Convert.ToBase64String(bytes)));
        }

        [Test]
        public void CheckpointRestoresBotRngCastsReferencesAndInfiniteHitTimers()
        {
            Begin();
            server.SetBot("B",true);
            server.Input("A",Action());
            A.poison=new Poison {owner=B,left=3,next=1};
            B.lastHit=A;
            var z=server.AddZone(A,"portal","portal",new Point(7,7),2,8);
            z.target=B;
            z.inside=new HashSet<Player> {A,B};
            var s=new Shot {owner=B,kind="bolt",spell="bolt",color="#ffddaa",left=.5};
            s.hits[A]=double.PositiveInfinity;
            server.shots.Add(s);
            var saved=Checkpoint.Encode(server);
            var copy=Checkpoint.Decode(saved);
            Assert.AreSame(copy.players[1],copy.players[0].poison.owner);
            Assert.AreSame(copy.players[0],copy.players[1].lastHit);
            Assert.IsTrue(copy.zones[0].inside.Contains(copy.players[1]));
            Assert.AreEqual(double.PositiveInfinity,copy.shots[0].hits[copy.players[0]]);
            Assert.AreEqual(saved,Checkpoint.Encode(copy));
            for (int i=0;i<200;i++) { server.Step(); copy.Step(); }
            Assert.AreEqual(JsonUtility.ToJson(server.Snapshot()),JsonUtility.ToJson(copy.Snapshot()));
        }

        [Test]
        public void InputsRespondBeforeRoundTripWithoutChangingServerOrBase()
        {
            var world=new Match(new[]{"A","B"}.Select(id=>new Player {id=id,name=id,
                picks=new[]{"dash","ice","ray","swarm","moss","glove","lens"}}).ToArray());
            client=new Prediction("A");
            client.Packet(2,0);
            var basis=client.Accept(Checkpoint.Encode(world),0,.25,acknowledgedCursor:2);
            string original=JsonUtility.ToJson(basis);
            Render(250);
            var move=new MatchInput {x=1,az=-1,d=8};
            void Cast(int seq,int cast,double ms) => client.Input(move,new MatchInput
                {x=1,az=-1,d=8,seq=seq,jump=seq==1,cast=cast},ms*.001);
            Cast(1,0,251);
            var preview=Render(272);
            Assert.Greater(preview.players[0].x,0);
            Assert.Greater(preview.players[0].y,0);
            Assert.AreEqual(1,preview.shots.Length);
            Assert.Greater(preview.players[0].cd[0],0);
            CollectionAssert.AreEqual(new[]{"shoot","jump"},preview.events.Select(e=>e.kind));
            Cast(2,1,273);
            Assert.Less(Render(306).players[0].z,10);
            Cast(3,2,310);
            Assert.AreEqual("ice",Render(346).zones[0].kind);
            Cast(4,4,351);
            Assert.AreEqual(9,Render(384).shots.Count(s=>s.kind=="swarm"));
            Assert.AreEqual(original,JsonUtility.ToJson(basis));
            Assert.AreEqual(0,world.time);
            Assert.IsEmpty(world.shots);
        }

        [Test]
        public void IdenticalSequencesFromTwoPeersRemainIndependentAndPlayOnce()
        {
            Begin();
            var move=new MatchInput {x=1,az=1,d=20,jump=true,cast=0,seq=1};
            client.Input(move,move,.010);
            foreach (int n in new[]{3,2,4})
                client.Remote("B",ControlFrame.Create(n,10,move,new[]{move}),.011);
            var early=Render(23);
            Assert.AreEqual(2,early.events.Count(e=>e.kind=="jump"));
            Assert.AreEqual(2,early.shots.Length);
            Assert.Greater(early.players[1].y,0);
            Assert.IsEmpty(client.Confirm(early.events,.024));
            client.Accept(Checkpoint.Encode(server),.035,.055,1,new[]{new Acknowledgment {id="B",seq=1}});
            client.Remote("B",ControlFrame.Create(5,10,move,new[]{move}),.06);
            Assert.AreEqual(0,Render(78).shots.Length);
            Assert.AreEqual(0,client.Pending);
        }

        [Test]
        public void NewActionsCanPassASlowCheckpointButOutageStopsSimulation()
        {
            Begin();
            Render(439);
            var input=new MatchInput {x=1,jump=true,seq=1};
            client.Input(input,input,.45);
            var frame=Render(462);
            Assert.Greater(frame.players[0].y,0);
            Assert.AreEqual(1,frame.events.Count(e=>e.kind=="jump"));
            var after=Render(2000);
            Assert.AreEqual(after.players[0].x,Render(10000).players[0].x);
        }

        [TestCase("A")]
        [TestCase("B")]
        [TestCase("C")]
        public void AttackerVictimAndSpectatorSeeSameImpact(string local)
        {
            Begin(local);
            Send();
            var frame=Render(12);
            var victim=frame.players[1];
            Assert.AreEqual(106,victim.hp);
            Assert.AreEqual(120,B.hp);
            Assert.Greater(victim.x,4.19);
            Assert.AreEqual(6,victim.vx,.00001);
            Assert.Greater(victim.pushX,5);
            Assert.AreEqual(1,frame.events.Count(e=>e.kind=="contact" && e.target=="B"));
            Assert.IsFalse(frame.events.Any(e=>e.kind=="death"));
        }

        [Test]
        public void ShieldAbsorbsDamageAndAttenuatesImpulseImmediately()
        {
            Begin("B",shield:8);
            Send();
            var frame=Render(10);
            var victim=frame.players[1];
            Assert.AreEqual(114,victim.hp);
            Assert.AreEqual(0,victim.shield);
            Assert.AreEqual(6*.45,victim.vx,.00001);
            var hit=frame.events.Single(e=>e.kind=="contact");
            Assert.AreEqual(8,hit.blocked);
            Assert.AreEqual(6,hit.damage);
        }

        [TestCase(0)]
        [TestCase(20)]
        public void AckOfShotDoesNotRefillDamageBeforeContact(int shield)
        {
            Begin(shield:shield);
            var action=Action(0);
            Send(action);
            var early=Render(210);
            var target=early.players[1];
            Assert.AreEqual(shield>0?120:114,target.hp);
            Assert.AreEqual(shield>0?14:0,target.shield);
            Assert.Greater(target.vx,0);
            Assert.AreEqual(1,early.events.Count(e=>e.kind=="contact"));
            Advance(3);
            server.Input("A",action);
            Advance(1);
            Sync(211,1);
            var stale=Render(213);
            Assert.AreEqual(target.hp,stale.players[1].hp);
            Assert.AreEqual(target.shield,stale.players[1].shield);
            Assert.IsFalse(stale.events.Any(e=>e.kind=="contact"));
            Assert.IsFalse(Render(310).events.Any(e=>e.kind=="contact"));
            Advance(6);
            var confirmed=server.Snapshot();
            Sync(350,1);
            var hit=client.Confirm(confirmed.events,.35).Single(e=>e.kind=="hit");
            Assert.IsTrue(hit.seen);
            var final=Render(355);
            Assert.AreEqual(target.hp,final.players[1].hp);
            Assert.AreEqual(0,client.ActiveImpacts);
            Assert.IsFalse(final.events.Any(e=>e.kind=="contact"));
            Assert.Greater(final.players[1].vx,0);
            Assert.LessOrEqual(final.players[1].vx,B.vx,"Confirmation must not add another impulse");
        }

        [Test]
        public void SpeculationCannotKillOrAwardPoints()
        {
            Begin(hp:4);
            Send();
            var preview=Render(17);
            Assert.AreEqual(1,preview.players[1].hp);
            Assert.IsTrue(preview.players[1].alive);
            Assert.Greater(preview.players[1].x,4);
            Assert.AreEqual(0,preview.players[0].kills);
            Assert.IsNull(preview.winner);
            Assert.IsFalse(preview.events.Any(e=>e.kind=="death"));
            server.Input("A",Action());
            Advance(2);
            Sync(80,1);
            var final=Render(90);
            Assert.IsFalse(final.players[1].alive);
            Assert.AreEqual(1,final.players[0].kills);
        }

        [Test]
        public void RejectedImpactDropsSpeculativeDamage()
        {
            Begin();
            Send();
            Assert.AreEqual(106,Render(16).players[1].hp);
            server.Buff(B,"phase",2);
            server.Input("A",Action());
            Advance(4);
            Sync(135,1);
            Assert.AreEqual(120,Render(138).players[1].hp);
        }

        [Test]
        public void HookLaunchesTowardOwnerWithItsOwnStatus()
        {
            Begin("B",distance:8);
            Send(Action(2));
            var q=Render(270).players[1];
            Assert.AreEqual(110,q.hp);
            Assert.Less(q.x,8);
            Assert.Less(q.vx,0);
            Assert.Less(q.pushX,0);
            Assert.Greater(q.y,0);
            Assert.Greater(q.vy,0);
            Assert.AreEqual("A",q.hookOwner);
            Assert.IsFalse(q.root);
            Assert.IsFalse(q.pulled);
        }

        [Test]
        public void ShortSwapBypassesSmoothingForBothCharacters()
        {
            Begin("B","swap",2);
            Sync(1);
            Send(ms:2);
            var frame=Render(8);
            Assert.AreEqual(2,frame.players[0].x);
            Assert.AreEqual(0,frame.players[1].x);
        }

        [Test]
        public void OverlappingScatterShotsHaveIndependentContactKeys()
        {
            Begin(spell:"scatter",distance:1);
            Send();
            var frame=Render(19);
            var contacts=frame.events.Where(e=>e.kind=="contact").ToArray();
            Assert.AreEqual(7,contacts.Length);
            Assert.AreEqual(7,contacts.Select(e=>e.strike).Distinct().Count());
            Assert.AreEqual(120-7*6,frame.players[1].hp);
            Sync(22);
            var replay=Render(29);
            Assert.AreEqual(120-7*6,replay.players[1].hp);
            Assert.IsFalse(replay.events.Any(e=>e.kind=="contact"));
            server.Input("A",Action());
            Advance(1);
            Sync(35,1);
            Assert.AreEqual(120-7*6,Render(36).players[1].hp);
        }

        [Test]
        public void DelayedCheckpointDoesNotRewindLaunchOrRepeatImpact()
        {
            Begin();
            Send(Action(4));
            double previous=0;
            int contacts=0;
            for (int t=16;t<420;t+=16)
            {
                if (t==240) { Advance(5); Sync(t); }
                var frame=Render(t);
                var victim=frame.players[1];
                contacts+=frame.events.Count(e=>e.kind=="contact");
                Assert.GreaterOrEqual(victim.x,previous-.01);
                Assert.AreEqual(84,victim.hp);
                previous=victim.x;
            }
            Assert.AreEqual(1,contacts);
        }
    }
}
