using NUnit.Framework;

namespace SpellBrawl.Tests
{
    public sealed class StatusEffectTests
    {
        Match match;
        Player Caster => match.players[0];
        Player Target => match.players[1];
        PlayerState Status => match.Snapshot().players[1];

        [SetUp]
        public void Duel()
        {
            match = new Match(new[]
            {
                new Player {id="A", picks=new[] {"blizzard","hook","rootfield","dart"}},
                new Player {id="B", picks=new[] {"rush","dash","blink","juggernaut"}}
            }, random:()=>.5);
            Caster.x = Caster.z = Target.z = 0;
            Target.x = 6;
        }

        void Cast(Player player, int slot, double distance=6)
            => match.Cast(player,slot,new MatchInput { ax=1, d=distance });

        void Advance(int ticks)
        {
            for (int i=0; i<ticks; ++i) match.Step();
        }

        [TestCase("stun",    false, false, false)]
        [TestCase("dance",   false, false, false)]
        [TestCase("sheep",   true,  false, false)]
        [TestCase("root",    false, true,  true)]
        [TestCase("hook",    false, true,  true)]
        [TestCase("silence", true,  true,  false)]
        [TestCase("disarm",  true,  false, true)]
        [TestCase("slow",    true,  true,  true)]
        public void ControlRestrictsOnlyTheIntendedInputs(string effect, bool move, bool attack, bool spells)
        {
            match.Buff(Target,effect,1);
            match.Control(Target,new MatchInput { x=1, jump=true });
            Cast(Target,0);
            Cast(Target,1);
            Cast(Target,4);
            match.Step();
            Assert.AreEqual(move,Target.x>6);
            Assert.AreEqual(move,Target.y>0);
            Assert.AreEqual(attack,Target.cd[0]>0);
            Assert.AreEqual(spells,Target.cd[1]>0);
            Assert.AreEqual(spells,Target.cd[4]>0);
            Assert.AreEqual(effect=="disarm",Status.disarmed);
        }

        [TestCase("dash")]
        [TestCase("blink")]
        [TestCase("leap")]
        public void RootAllowsMovementSpells(string spell)
        {
            Target.picks[0] = spell;
            match.Buff(Target,"root",1);
            Cast(Target,1);
            match.Step();
            Assert.Greater(Target.x,6);
        }

        [Test]
        public void DisarmedCasterCanStillHitWithBothBoomerangPasses()
        {
            Caster.picks[0] = "boomerang";
            match.Buff(Caster,"disarm",3);
            Cast(Caster,1);
            Advance(25);
            Assert.AreEqual(Target.maxHp-12,Target.hp);
            Advance(35);
            Assert.AreEqual(Target.maxHp-24,Target.hp);
            Assert.IsEmpty(match.shots);
        }

        [TestCase(2,10, .48)]
        [TestCase(3, 9,1.70)]
        public void HookAndSnareHaveIndependentTimers(int slot, int damage, double seconds)
        {
            Cast(Caster,slot);
            for (int i=0; i<10 && Target.hp==Target.maxHp; ++i) match.Step();
            Assert.AreEqual(Target.maxHp-damage,Target.hp);
            Assert.AreEqual(slot==3,Status.root);
            Assert.IsFalse(Status.pulled);
            if (slot==2)
            {
                Assert.Less(Target.x,6);
                match = Checkpoint.Decode(Checkpoint.Encode(match));
                Assert.AreEqual(Caster.id,Status.hookOwner);
                Assert.AreEqual(0,Status.pullX);
                Assert.AreEqual(0,Status.pullZ,1e-6);
            }
            Advance((int)(seconds/Match.Tick)-1);
            Assert.AreEqual(slot==3,Status.root);
            Assert.AreEqual(slot==2 ? Caster.id : null,Status.hookOwner);
            Advance(2);
            Assert.IsNull(Status.hookOwner);
            Assert.IsFalse(Status.root);
            Assert.IsFalse(Status.pulled);
            Assert.AreEqual(0,Status.pullX);
            Assert.AreEqual(0,Status.pullZ);
        }

        [Test]
        public void OnlyAnotherHookTransfersTheChainAfterRestore()
        {
            match = new Match(new[] { Caster,Target,new Player { id="C" } },random:()=>.5);
            Caster.x = Caster.z = Target.z = 0;
            Target.x = 6;
            var other=match.players[2];
            other.x=12;
            other.z=0;
            Cast(Caster,2);
            Advance(6);
            match.Hit(other,Target,"ray",1);
            match=Checkpoint.Decode(Checkpoint.Encode(match));
            Assert.AreEqual("A",Status.hookOwner);
            Assert.AreEqual("C",Target.lastHit.id);
            match.Shoot(match.players[2],"hook","hook",-1,0,31,26,.55,10,0);
            Advance(11);
            Assert.AreEqual("C",Status.hookOwner);
            Assert.Greater(Target.pushX,0);
            Assert.IsFalse(Status.root || Status.pulled);
            Advance(16);
            Assert.IsNull(Status.hookOwner);
        }

        [Test]
        public void BlinkBreaksTheChainWithoutRemovingASnare()
        {
            Cast(Caster,2);
            Advance(6);
            Assert.AreEqual(Caster.id,Status.hookOwner);
            match.Buff(Target,"root",1.7);
            Assert.IsFalse(Status.root);
            Cast(Target,3);
            Assert.IsNull(Status.hookOwner);
            Assert.IsTrue(Status.root);
            Assert.AreEqual(0,Target.pushX);
        }

        [Test]
        public void PoisonSurvivesOtherControlAndEndsWithItsFourthTick()
        {
            Caster.picks[0] = "mute";
            Caster.picks[1] = "shuffle";
            Cast(Caster,4);
            Advance(8);
            Assert.AreEqual(Target.maxHp-8,Target.hp);
            Cast(Caster,1);
            Cast(Caster,2);
            var state = Status;
            Assert.IsTrue(state.poisoned && state.stun && state.silence);
            Advance(91);
            state = Status;
            Assert.IsTrue(state.poisoned);
            Assert.IsFalse(state.stun || state.silence);
            Advance(30);
            Assert.IsFalse(Status.poisoned);
            Assert.AreEqual(Target.maxHp-24,Target.hp);
        }

        [Test]
        public void IcicleSlowsEvenAnAcceleratedTarget()
        {
            Caster.picks[0] = "frost";
            Cast(Caster,1);
            Advance(10);
            Cast(Target,1);
            for (int i=0; i<30; ++i)
            {
                match.Control(Target,new MatchInput { x=1 });
                match.Step();
            }
            Assert.AreEqual(.55,Status.freeze,1e-6);
            Assert.AreEqual(6.4*1.75*.45,Target.walkX,.001);
        }

        [TestCase("fang",3)]
        [TestCase("potion",35)]
        [TestCase("moss",1.5)]
        [TestCase("heal",2.5)]
        [TestCase("rewind",12)]
        public void FreezeBlocksAllHealingSources(string source, double expected)
        {
            foreach (bool frozen in new[] {false,true})
            {
                Duel();
                Target.picks[0] = source;
                Target.hp = 31;
                if (frozen) match.Buff(Target,"slow",6);
                switch (source)
                {
                    case "fang": match.Hit(Target,Caster,"rock",20); break;
                    case "potion": match.Hit(Caster,Target,"bolt",6); break;
                    case "moss": Target.lastDamage = -7; Advance(30); break;
                    case "heal": Cast(Target,1,1); match.Step(); break;
                    case "rewind": Cast(Target,1); Advance(121); break;
                }
                double gain = frozen ? 0 : expected;
                Assert.AreEqual(gain,Target.healed,1e-6);
                Assert.AreEqual((source=="potion" ? 25 : 31)+gain,Target.hp,1e-6);
                if (source=="potion") Assert.AreEqual(!frozen,Target.usedPotion);
            }
        }

        [Test]
        public void SupportZonesOnlyAffectTheirCaster()
        {
            Caster.picks[0] = "heal";
            Caster.picks[1] = "sanctuary";
            Target.x = 2;
            Caster.hp = Target.hp = 50;
            Cast(Caster,1,1);
            Cast(Caster,2,1);
            match.Step();
            Assert.AreEqual(52.5,Caster.hp);
            Assert.AreEqual(50,Target.hp);
            Assert.IsTrue(match.Active(Caster,"sanctuary"));
            Assert.IsFalse(match.Active(Target,"sanctuary"));
        }

        [TestCase("frost",12)]
        [TestCase("blizzard",22)]
        public void FreezeBlocksPotionBeforeImpactDamage(string spell, int damage)
        {
            Target.picks[0] = "potion";
            Target.hp = 31;
            Caster.picks[0] = spell;
            Cast(Caster,1);
            Advance(10);
            Assert.IsTrue(Status.frozen);
            Assert.AreEqual(31-damage,Target.hp);
            Assert.IsFalse(Target.usedPotion);
        }

        [Test]
        public void BlizzardProgressSurvivesCheckpointAndAllowsCastingAtZeroSpeed()
        {
            Cast(Caster,1,3);
            Assert.IsFalse(match.Snapshot().players[0].frozen);
            Assert.IsTrue(Status.frozen);
            Assert.IsFalse(Status.stun);
            match.Health(Target,1);
            Assert.AreEqual(Target.maxHp-22,Target.hp);
            Advance(30);
            match = Checkpoint.Decode(Checkpoint.Encode(match));
            Assert.AreEqual(.5,Status.freeze,.02);
            Advance(30);
            Assert.AreEqual(1,Status.freeze,1e-6);
            match.Control(Target,new MatchInput { x=1, jump=true });
            match.Step();
            Assert.AreEqual(6,Target.x,1e-6);
            Assert.AreEqual(0,Target.y);
            Cast(Target,0);
            Assert.Greater(Target.cd[0],0);
            Cast(Target,3,11);
            Assert.AreEqual(17,Target.x);
            Assert.IsFalse(Status.frozen);
            match.Health(Target,1);
            Assert.AreEqual(Target.maxHp-21,Target.hp);
            match.Teleport(Target,new Point(6,0),"blink");
            Advance(15);
            Assert.AreEqual(.25,Status.freeze,.02);
        }

        [Test]
        public void StrongestFreezeWinsAndLeavingOnlyRemovesThatZone()
        {
            Cast(Caster,1,3);
            Advance(30);
            Caster.picks[1] = "blizzard";
            Cast(Caster,2,14);
            match.Buff(Target,"slow",1);
            Assert.AreEqual(.55,Status.freeze,1e-6);
            Advance(15);
            Assert.AreEqual(.75,Status.freeze,.02);
            Cast(Target,3,11);
            Assert.AreEqual(.55,Status.freeze,1e-6);
            Advance(15);
            Assert.AreEqual(.5,Status.freeze,.02);
        }

        [Test]
        public void WalkingIntoAndOutOfBlizzardChangesFreezeWithoutDealingDamage()
        {
            Target.x = 14.01;
            Cast(Caster,1,3); // Right edge at x=14.
            Assert.IsFalse(Status.frozen);
            match.Control(Target,new MatchInput { x=-1 });
            match.Step();
            Assert.Less(Target.x,14);
            Assert.IsTrue(Status.frozen);
            for (int i=0; i<60 && Target.x<=14; ++i)
            {
                match.Control(Target,new MatchInput { x=1 });
                match.Step();
            }
            Assert.Greater(Target.x,14);
            Assert.IsFalse(Status.frozen);
            Assert.AreEqual(Target.maxHp,Target.hp);
        }

        [TestCase("vortex")]
        [TestCase("blackhole")]
        [TestCase("tether")]
        public void PullMovesStationaryAndRootedTargets(string spell)
        {
            Caster.picks[0] = spell;
            Cast(Caster,1,2);
            match.Step();
            Assert.IsTrue(Status.pulled);
            Assert.Less(Target.x,6);
            Target.pushX = 0;
            double x = Target.x;
            match.Buff(Target,"root",1);
            match.Step();
            Assert.Less(Target.x,x);
            Assert.IsTrue(Status.pulled && Status.root);
        }

        [TestCase(-1)]
        [TestCase(1)]
        public void PullSpeedsUpApproachAndResistsEscape(int direction)
        {
            Caster.picks[0] = "vortex";
            Cast(Caster,1,2);
            match.Control(Target,new MatchInput { x=direction });
            match.Step();
            Assert.AreEqual(direction,System.Math.Sign(Target.walkX));
            Assert.Less(Target.vx,Target.walkX);
            Assert.AreEqual(direction,System.Math.Sign(Target.vx));
        }

        [Test]
        public void PullDirectionCombinesFieldsAndIgnoresUnrelatedKnockback()
        {
            match.AddZone(Caster,"vortex","vortex",new Point(3,0),6,3);
            match.AddZone(Caster,"blackhole","vortex",new Point(6,3),10,4);
            match.Shove(Caster,Target,"push",9,-9);
            match = Checkpoint.Decode(Checkpoint.Encode(match));
            var state = Status;
            double length = Maps.Hypot(34,62);
            Assert.AreEqual(-34/length,state.pullX,1e-6);
            Assert.AreEqual(62/length,state.pullZ,1e-6);
        }

        [Test]
        public void EqualOppositePullsHaveNoPreferredDirection()
        {
            match.AddZone(Caster,"vortex","vortex",new Point(3,0),6,3);
            match.AddZone(Caster,"vortex","vortex",new Point(9,0),6,3);
            var state = Status;
            Assert.IsTrue(state.pulled);
            Assert.AreEqual(0,state.pullX);
            Assert.AreEqual(0,state.pullZ);
        }

        [Test]
        public void ExistingTetherStopsPullingDuringGhostFormAndTracksItsMovingOwner()
        {
            Caster.picks[0] = "tether";
            Target.picks[0] = "veil";
            Cast(Caster,1);
            Assert.AreEqual(-1,Status.pullX,1e-6);
            Cast(Target,1);
            Advance(53);
            Assert.IsFalse(Status.pulled);
            Assert.AreEqual(6,Target.x);
            Caster.x = Caster.z = 6;
            match.Step();
            Assert.IsTrue(Status.pulled);
            Assert.AreEqual(1,Status.pullZ,1e-6);
            Assert.Greater(Target.z,0);
        }

        [Test]
        public void TetherIsSlackWithinFiveMetres()
        {
            Caster.picks[0] = "tether";
            Target.x = 5;
            Cast(Caster,1);
            match.Step();
            Assert.IsFalse(Status.pulled);
            Assert.AreEqual(5,Target.x);
            Target.x = 5.1;
            match.Step();
            Assert.IsTrue(Status.pulled);
            Assert.Less(Target.x,5.1);
        }
    }
}
