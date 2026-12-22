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
                id = "p" + i, team = i % 2 + 1, bot = true, picks = DraftRules.BotLoadout(random)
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

        [TestCase("ffa", "arena")]
        [TestCase("teams", "isles")]
        [TestCase("teams", "ruins")]
        public void SeedCoversStartupAndContinuationAfterCheckpoint(string mode, string map)
        {
            var roster = Roster(10);
            var first = Match.CreateSeeded(roster, 0, mode, map);
            var second = Match.CreateSeeded(roster, 0, mode, map);
            Assert.AreEqual(Checkpoint.Encode(first), Checkpoint.Encode(second));
            Assert.AreNotEqual(first.players[0].ai.think, Match.CreateSeeded(roster, 1, mode, map).players[0].ai.think);
            for (int i = 0; i < 300; ++i)
            {
                first.Step();
                second.Step();
                if (i == 149) second = Checkpoint.Decode(Checkpoint.Encode(second));
            }
            Assert.AreEqual(Checkpoint.Encode(first), Checkpoint.Encode(second));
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
