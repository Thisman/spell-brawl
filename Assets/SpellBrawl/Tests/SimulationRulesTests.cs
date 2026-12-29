using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace SpellBrawl.Tests
{
    public sealed class SimulationRulesTests
    {
        static Player[] Roster(int n)
        {
            var random = new Random(86);
            return Enumerable.Range(0,n).Select(i => new Player {
                id = "p" + i, bot = true, picks = DraftRules.BotLoadout(random)
            }).ToArray();
        }

        [Test]
        public void CoreCanRunWithoutUnityAndTransport()
        {
            var assembly = typeof(Match).Assembly;
            Assert.AreSame(assembly, typeof(Cards).Assembly);
            Assert.AreSame(assembly, typeof(SoloSession).Assembly);
            Assert.IsFalse(assembly.GetReferencedAssemblies().Any(a => a.Name.StartsWith("Unity", StringComparison.Ordinal)));
        }

        [Test]
        public void BotAndHumanUseTheSameDraft()
        {
            var human = new Random(412);
            var bot = new Random(412);
            for (int n = 0; n < 64; ++n)
            {
                var picks = new List<string>();
                while (picks.Count < DraftRules.PickCount)
                {
                    var offer = DraftRules.Offer(picks,human);
                    Assert.AreEqual(3, offer.Distinct().Count());
                    Assert.IsFalse(offer.Intersect(picks).Any());
                    foreach (var spell in offer)
                    {
                        int index = Cards.IndexOf(spell);
                        Assert.AreNotEqual(0, index);
                        Assert.AreEqual(picks.Count >= 3, index >= Cards.UltimateStart);
                        Assert.AreEqual(picks.Count >= 4, index >= Cards.ItemStart);
                    }
                    picks.Add(offer[0]);
                }
                Assert.IsEmpty(DraftRules.Offer(picks,human));
                CollectionAssert.AreEqual(picks, DraftRules.BotLoadout(bot));
            }
        }

        [TestCase("teams")]
        [TestCase("other")]
        [TestCase(null)]
        public void OnlyFreeForAllIsAccepted(string mode)
        {
            Assert.Throws<ArgumentException>(() => new Match(Roster(2),mode));
            Assert.Throws<ArgumentException>(() => Match.CreateSeeded(Roster(2),1,mode));
        }

        [Test]
        public void EveryOtherMageIsAnOpponentUntilTheLastSurvivor()
        {
            var match = Match.CreateSeeded(Roster(3),1);
            var caster = match.players[0];
            Assert.IsFalse(match.Hit(caster,caster,"bolt",6));
            foreach (var target in match.players.Skip(1))
                Assert.IsTrue(match.Hit(caster,target,"bolt",6));
            match.Remove("p1");
            Assert.IsNull(match.winner);
            match.Remove("p2");
            Assert.AreEqual(caster.id,match.winner.id);
        }

        [Test]
        public void DamageTotalsCountOnlyAppliedHitsAcrossSnapshots()
        {
            var match = Match.CreateSeeded(new[] {
                new Player { id="a" }, new Player { id="b", bot=true }, new Player { id="c" }
            },42);
            var a = match.players[0];
            var b = match.players[1];
            b.shield = 5;
            match.Hit(a,b,"bolt",2);
            match.Hit(a,b,"bolt",8.25);
            match.Health(b,3,true);
            match.events.Add(new BattleEvent { kind="hit", owner="a", applied=12, predicted=true });
            var first = match.Snapshot();
            Assert.AreEqual(5.25,first.players[0].damageDealt);

            Array.Reverse(first.players);
            match = Checkpoint.Decode(Checkpoint.Encode(match));
            a = match.players[0];
            b = match.players[1];
            match.Hit(b,a,"dart",2.5);
            match.Hit(null,b,null,200); // Lava grants KO credit but no extra damage.
            match.Hit(a,match.players[2],"bolt",200);
            match.CheckWinner();
            var final = match.Snapshot(first);
            Assert.IsTrue(final.hasDamageTotals);
            Assert.AreEqual(2,final.players[0].kills);
            Assert.AreEqual(125.25,final.players[0].damageDealt);
            Assert.AreEqual(2.5,final.players[1].damageDealt);
            Assert.AreEqual(0,final.players[2].damageDealt);
            Assert.IsFalse(match.Snapshot(new MatchState()).hasDamageTotals,"Legacy rooms have no running totals");
        }

        [Test]
        public void LateHitsAndLavaCannotChangeTheWinnerOrRoundStats()
        {
            var match = Match.CreateSeeded(new[] { new Player {id="a"}, new Player {id="b"} },42);
            var a = match.players[0];
            var b = match.players[1];
            a.hp = 1;
            a.x = 30;
            match.Hit(a,b,"bolt",150);
            match.Step();
            var decided = match.Snapshot();
            Assert.AreEqual("a",decided.winner.id);
            match.continueAfterWin = true;
            Assert.IsFalse(match.Hit(b,a,"bolt",20));
            match.Input("b",new MatchInput {cast=0});
            for (int i=0;i<60;i++) match.Step();
            var later = match.Snapshot(decided);
            Assert.Greater(match.time,2);
            Assert.AreEqual(decided.time,later.time);
            Assert.IsTrue(later.players[0].alive && later.players[0].outside);
            Assert.AreEqual(1,later.players[0].hp);
            Assert.AreEqual(1,later.players[0].kills);
            Assert.AreEqual(120,later.players[0].damageDealt);
            Assert.AreEqual(0,later.players[1].damageDealt);
            Assert.AreEqual("a",later.winner.id);
            Assert.IsEmpty(later.events);
        }

        [Test]
        public void NoSurvivorsIsADraw()
        {
            var match = Match.CreateSeeded(Roster(2),1);
            foreach (var player in match.players) player.alive = false;
            match.CheckWinner();
            Assert.IsNull(match.winner.id);
            Assert.AreEqual("Ничья",match.winner.name);
        }

        [TestCase("arena")]
        [TestCase("isles")]
        [TestCase("ruins")]
        public void SeedCoversStartupAndContinuationAfterCheckpoint(string map)
        {
            var roster = Roster(10);
            var first = Match.CreateSeeded(roster, 0, map:map);
            var second = Match.CreateSeeded(roster, 0, map:map);
            Assert.AreEqual(Checkpoint.Encode(first), Checkpoint.Encode(second));
            Assert.AreNotEqual(first.players[0].ai.think, Match.CreateSeeded(roster, 1, map:map).players[0].ai.think);
            for (int i = 0; i < 300; ++i)
            {
                first.Step();
                second.Step();
                if (i == 149) second = Checkpoint.Decode(Checkpoint.Encode(second));
            }
            Assert.AreEqual(Checkpoint.Encode(first), Checkpoint.Encode(second));
        }

        [TestCase(false,6,6)]
        [TestCase(true,12,12)]
        public void BasicBoltPreservesDamageAndRangeWithStrongerKnockback(bool matchstick,int damage,int force)
        {
            var match = new Match(new[] {
                new Player {id="a",picks=matchstick ? new[] {"spark"} : Array.Empty<string>()},
                new Player {id="b",picks=Array.Empty<string>()}
            });
            var attacker = match.players[0];
            var target = match.players[1];
            target.z = attacker.z-4;
            attacker.shotCount = 2;
            match.Cast(attacker,0,new MatchInput {az=-1});
            var shot = match.shots.Single();
            Assert.AreEqual(23,shot.speed);
            Assert.AreEqual(28,shot.left*shot.speed,1e-8);
            Assert.AreEqual(.82,attacker.cd[0]);
            for (int i=0; i<40 && match.shots.Count>0; i++) match.Step();
            Assert.AreEqual(target.maxHp-damage,target.hp);
            Assert.AreEqual(-force,target.vz,1e-8);
        }

        [Test]
        public void TuningIsLocalAndCountsSuccessfulBotShotsOnly()
        {
            var roster = Roster(2);
            foreach (var row in roster) row.picks = Array.Empty<string>();
            var normal = Match.CreateSeeded(roster, 51);
            var changed = Match.CreateSeeded(roster, 51, tuning: new SpellTuning("bolt", 1.5, .5));
            int accepted = 0;
            changed.CastAccepted += (caster, spell) => { if (spell == "bolt") ++accepted; };
            foreach (var match in new[] { normal, changed })
            {
                var attacker = match.players[0];
                var target = match.players[1];
                match.Cast(attacker, 0, new MatchInput { az = -1 });
                match.Cast(attacker, 0, new MatchInput { az = -1 });
                Assert.AreEqual(1, match.shots.Count);
                Assert.IsFalse(match.events.Any(e => e.kind == "shoot"));
                match.Hit(attacker, target, "bolt", 6);
                match.Hit(attacker, target, "ray", 14);
            }
            Assert.AreEqual(1, accepted);
            Assert.AreEqual(.82, Cards.Get("bolt").cd);
            Assert.AreEqual(.82, normal.players[0].cd[0]);
            Assert.AreEqual(.41, changed.players[0].cd[0]);
            Assert.AreEqual(100, normal.players[1].hp);
            Assert.AreEqual(97, changed.players[1].hp);
        }

        [Test]
        public void InvalidTuningCannotEnterBattle()
        {
            Assert.Throws<ArgumentException>(() => new SpellTuning("heart"));
            Assert.Throws<ArgumentException>(() => new SpellTuning("missing"));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SpellTuning("bolt", double.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SpellTuning("bolt", -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SpellTuning("bolt", cooldown: 0));
        }
    }
}
