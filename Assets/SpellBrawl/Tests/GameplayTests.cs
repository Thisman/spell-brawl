using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpellBrawl.Tests
{
    public sealed class GameplayTests
    {
        static IEnumerable<string> AllCards() => Cards.All.Select(card => card.id);

        [Test]
        public void MineWaitsForAnApproachingTarget()
        {
            var demo = new SpellDemo(Cards.IndexOf("mine"));
            var target = demo.match.players[1];
            while (demo.Steps < 42) demo.Step();
            Assert.AreEqual(target.maxHp, target.hp);
            Assert.AreEqual("mine", demo.match.zones.Single().kind);
            while (demo.Steps < 65) demo.Step();
            Assert.AreEqual(target.maxHp - 22, target.hp);
            Assert.IsEmpty(demo.match.zones);
        }

        [Test]
        public void RewindShowsDisplacementReturnAndHealing()
        {
            var demo = new SpellDemo(Cards.IndexOf("rewind"));
            var caster = demo.match.players[0];
            while (demo.Steps < 120) demo.Step();
            Assert.Greater(caster.x, 3);
            Assert.AreEqual(58, caster.hp);
            while (demo.Steps < 145) demo.Step();
            Assert.AreEqual(0, caster.x, .001);
            Assert.AreEqual(70, caster.hp);
        }

        [Test]
        public void GalleryShowsDelayedAndRepeatedEffects()
        {
            var trail = new SpellDemo(Cards.IndexOf("trail"));
            while (trail.Steps < 70) trail.Step();
            Assert.Less(trail.match.players[1].hp, trail.match.players[1].maxHp);
            var watch = new SpellDemo(Cards.IndexOf("watch"));
            while (watch.Steps < 150) watch.Step();
            Assert.AreEqual(2, watch.match.events.Count(e => e.owner=="p0" && e.spell=="fireball" && e.kind=="cast"));
            var sanctuary = new SpellDemo(Cards.IndexOf("sanctuary"));
            while (sanctuary.Steps < 50) sanctuary.Step();
            Assert.AreEqual(sanctuary.match.players[0].maxHp, sanctuary.match.players[0].hp);
        }

        [TestCaseSource(nameof(AllCards))]
        public void PreviewRunsRealAbilityAndSurvivesSerialization(string key)
        {
            var demo = new SpellDemo(Cards.IndexOf(key), 3, 63);
            var events = new List<BattleEvent>();
            for (int step = 0; step < demo.length * 30; step++)
            {
                demo.Step();
                var state = demo.match.Snapshot();
                events.AddRange(state.events);
                Assert.That(state.players.All(p => !double.IsNaN(p.x+p.z+p.y+p.hp)));
                if (step != 10) continue;
                var parsed = JsonUtility.FromJson<MatchState>(JsonUtility.ToJson(state));
                Assert.AreEqual(4, parsed.players.Length);
                Assert.AreEqual(63, parsed.players[0].outfit);
                Assert.AreEqual(3, parsed.players[0].skin);
                Assert.AreEqual(state.players[0].z, parsed.players[0].z, .00001);
                Assert.AreEqual(state.events.Length, parsed.events.Length);
            }
            if (Cards.Get(key).category == "item")
                CollectionAssert.Contains(demo.match.players[0].picks, key);
            else
                Assert.That(events.Any(e => e.owner=="p0" && e.spell==key && (e.kind=="cast" || e.kind=="shoot")), key);
        }

        [Test]
        public void WebInputBetweenSlowFramesDoesNotErasePreviousMovement()
        {
            var solo = new SoloSession("Mage", 0, 0, "ffa", new System.Random(7));
            solo.Start(0);
            for (int i = 0; i < 7; ++i) solo.Pick(i, solo.Room.choices[0], 0);
            solo.Update(3);
            double start = solo.Battle.players[0].x;
            solo.Input(new MatchInput { x=1 }, 3.005);
            solo.Input(new MatchInput { x=0, cast=0 }, 3.075);
            Assert.AreEqual(2 * Match.Tick, solo.Battle.time, 1e-8);
            Assert.Greater(solo.Battle.players[0].x, start);
            Assert.IsEmpty(solo.Battle.shots);
            solo.Update(3.101);
            Assert.AreEqual(1, solo.Battle.shots.Count);
        }

        [TestCase("ffa")]
        [TestCase("teams")]
        public void SevenDistinctChoicesAndTenSeatsReachBattle(string mode)
        {
            var solo = new SoloSession("Аркан", 5, 37, mode, new System.Random(258));
            var room = solo.Room;
            var order = new List<string>();
            solo.RoomChanged += r => order.Add(r.phase);
            solo.Frame += state => order.Add("frame");
            solo.Start(10);
            Assert.AreEqual(10, room.players.Length);
            Assert.IsTrue(room.players.Skip(1).All(p => p.bot && p.ready == 7));
            Assert.AreEqual(mode == "teams" ? 5 : 0, room.players.Count(p => p.team == 1));
            Assert.AreEqual(mode == "teams" ? 5 : 0, room.players.Count(p => p.team == 2));
            for (int step = 0; step < 7; step++)
            {
                Assert.AreEqual(step, room.step);
                Assert.AreEqual(3, room.choices.Distinct().Count());
                Assert.IsEmpty(room.choices.Intersect(room.picks));
                foreach (string id in room.choices)
                {
                    Assert.AreNotEqual("bolt", id);
                    Assert.AreEqual(step == 3, Cards.Get(id).category == "ultimate");
                    Assert.AreEqual(step > 3, Cards.Get(id).category == "item");
                }
                solo.Pick(step-1, room.choices[1], 11+step);
                solo.Pick(step, "bogus", 11+step);
                Assert.AreEqual(step, room.step);
                solo.Pick(step, room.choices[2], 11+step);
            }
            Assert.AreEqual("countdown",room.phase);
            Assert.AreEqual(3,room.left);
            Assert.AreEqual("frame",order.Last());
            Assert.AreEqual(37,solo.State.players[0].outfit);
            for (int i = 1; i < 10; i++) Assert.AreEqual(i * 23 % 64,solo.State.players[i].outfit);
            solo.Input(new MatchInput { cast=0 });
            solo.Update(19.99);
            Assert.AreEqual(0,solo.Battle.time);
            solo.Update(20);
            Assert.AreEqual("play",room.phase);
            Assert.IsEmpty(solo.Battle.shots);
            solo.Input(new MatchInput { cast=0, az=-1 });
            solo.Update(20.101); // Clear the 3rd tick boundary even after double accumulation.
            Assert.AreEqual(.1,solo.Battle.time,1e-8);
            Assert.AreEqual(1,solo.State.shots.Length);
            solo.Update(200);
            Assert.LessOrEqual(solo.Battle.time,.35+1e-8);
        }

        [Test]
        public void LatePickAndTimeoutUseFirstCardAndFinishWithWinner()
        {
            var solo = new SoloSession("Test", 0, -1, "ffa", new System.Random(12));
            solo.Start(0);
            string first = solo.Room.choices[0];
            solo.Pick(0,solo.Room.choices[2],20);
            Assert.AreEqual(first, solo.Room.picks[0]);
            for (int i = 2; i <= 7; i++) solo.Update(20*i);
            solo.Update(143);
            for (int i = 1; i <= 2400 && solo.Room.phase == "play"; i++) solo.Update(143+i*.1);
            Assert.AreEqual("results",solo.Room.phase);
            Assert.NotNull(solo.State.winner);
            var end = solo.Battle.time;
            solo.Update(500);
            Assert.AreEqual(end,solo.Battle.time);
        }

        [Test]
        public void CompleteCatalogIsLocalizedWithUniqueArt()
        {
            Assert.AreEqual(59, Cards.All.Length);
            var paintings = new HashSet<string>();
            for (int i=0;i<Cards.All.Length;i++)
            {
                var card = Cards.All[i];
                Assert.IsNotEmpty(card.nameRu);
                Assert.IsNotEmpty(card.nameEn);
                Assert.IsNotEmpty(card.descRu);
                Assert.IsNotEmpty(card.descEn);
                var icon = Icons.Card(card.id);
                Assert.AreEqual(48,icon.width);
                Assert.AreEqual(48,icon.height);
                Assert.AreEqual(FilterMode.Point,icon.filterMode);
                Assert.IsTrue(paintings.Add(Convert.ToBase64String(icon.GetRawTextureData())),card.id);
            }
        }

        [Test]
        public void CustomizationRoundTripsAllSixtyFourCodes()
        {
            for (int i = 0; i < 64; i++)
            {
                var code = 0;
                for (int n = 0; n < 3; n++) code = ModelGallery.Change(code, n, i >> (2*n) & 3);
                Assert.AreEqual(i, code);
            }
        }

        [Test]
        public void MainBootsWithTheTwoAdditivePlayerScenes()
        {
            const string main = "Assets/SpellBrawl/Scenes/Main.unity";
            CollectionAssert.AreEqual(new[] { main,"Assets/SpellBrawl/Scenes/Frontend.unity","Assets/SpellBrawl/Scenes/Battle.unity" },
                EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path));
            Assert.AreEqual(0, SceneUtility.GetBuildIndexByScenePath(main));
        }

        [TestCase("Spells")]
        [TestCase("Customization")]
        [TestCase("Effects")]
        public void InspectionSceneExistsOutsideThePlayerBuild(string name)
        {
            string path = "Assets/SpellBrawl/Scenes/" + name + ".unity";
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<SceneAsset>(path), path);
            Assert.AreEqual(-1, SceneUtility.GetBuildIndexByScenePath(path), path);
        }
    }
}
