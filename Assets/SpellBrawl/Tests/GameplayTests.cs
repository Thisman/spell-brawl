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
                Assert.AreEqual(170, parsed.players[0].outfit);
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
            var solo = new SoloSession("Mage", 0, 0, new System.Random(7));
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

        [Test]
        public void SevenDistinctChoicesAndTenSeatsReachBattle()
        {
            var solo = new SoloSession("Аркан", 5, 37, new System.Random(258));
            var room = solo.Room;
            var order = new List<string>();
            solo.RoomChanged += r => order.Add(r.phase);
            solo.Frame += state => order.Add("frame");
            solo.Start(10);
            Assert.AreEqual("ffa",room.mode);
            Assert.AreEqual(10, room.players.Length);
            Assert.IsFalse(room.players[0].bot);
            Assert.IsTrue(room.players.Skip(1).All(p => p.bot && p.ready == 7));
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
            Assert.AreEqual("ffa",solo.Battle.mode);
            Assert.AreEqual(3,room.left);
            Assert.AreEqual("frame",order.Last());
            Assert.AreEqual(170,solo.State.players[0].outfit);
            Assert.AreEqual(3,solo.State.players[0].skin);
            for (int i = 1; i < 10; i++)
            {
                int code = OutfitCode.ForCharacter(1 + i % OutfitCode.Count);
                Assert.AreEqual(code,solo.State.players[i].outfit);
                Assert.AreEqual(OutfitCode.Palette(code),solo.State.players[i].skin);
            }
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
            var solo = new SoloSession("Test", 0, -1, new System.Random(12));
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
            Assert.AreEqual((36,47,63), (Cards.UltimateStart,Cards.ItemStart,Cards.All.Length));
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
        public void CharacterPresetsKeepLegacyCodesReadable()
        {
            int[] outfits = {170,220,131,132,133,134,135,136,137,138,139,140,141,142,143,
                145,146,147,148,149,150,151,152,153,154,155};
            int[] palettes = {3,2,0,5,0,1,2,3,4,5,0,1,2,3,4,0,1,2,3,4,5,0,1,2,3,4};
            Assert.AreEqual(outfits.Length,OutfitCode.Count);
            for (int code = 0; code <= 255; code++)
            {
                int character = Array.IndexOf(outfits,code)+1;
                if (character == 0) character = code < 192 ? 1 : 2;
                Assert.AreEqual(outfits[character-1],OutfitCode.Normalize(code));
                Assert.AreEqual(character,OutfitCode.Character(code));
                Assert.AreEqual(outfits[character-1],OutfitCode.ForCharacter(character));
                Assert.AreEqual(palettes[character-1],OutfitCode.Palette(code));
            }
            Assert.AreEqual(170,OutfitCode.ForCharacter(-1));
            Assert.AreEqual(170,OutfitCode.ForCharacter(0));
            Assert.AreEqual(170,OutfitCode.ForCharacter(27));
            Assert.AreEqual(155,OutfitCode.ForBot(25));
            Assert.AreEqual(170,OutfitCode.ForBot(26));
            Assert.AreEqual(1,OutfitCode.Character(256));
            Assert.AreEqual(3,OutfitCode.Palette(-1));
        }

        [TestCase(-1,170,3)]
        [TestCase(0,170,3)]
        [TestCase(63,170,3)]
        [TestCase(64,170,3)]
        [TestCase(117,170,3)]
        [TestCase(128,170,3)]
        [TestCase(130,170,3)]
        [TestCase(131,131,0)]
        [TestCase(132,132,5)]
        [TestCase(133,133,0)]
        [TestCase(138,138,5)]
        [TestCase(139,139,0)]
        [TestCase(143,143,4)]
        [TestCase(144,170,3)]
        [TestCase(145,145,0)]
        [TestCase(155,155,4)]
        [TestCase(156,170,3)]
        [TestCase(191,170,3)]
        [TestCase(192,220,2)]
        [TestCase(204,220,2)]
        [TestCase(220,220,2)]
        [TestCase(255,220,2)]
        [TestCase(256,170,3)]
        public void CharacterCodeSurvivesSoloDraftAndCheckpoint(int code, int expected, int palette)
        {
            var solo = new SoloSession("Mage",5,code,new System.Random(258));
            var seat = solo.Room.players[0];
            Assert.AreEqual((expected,palette),(seat.outfit,seat.skin));
            solo.Start(0);
            for (int i=0; i<7; ++i) solo.Pick(i,solo.Room.choices[0],0);
            var player = solo.State.players[0];
            Assert.AreEqual((expected,palette),(player.outfit,player.skin));
            // Simulate an existing checkpoint whose colour was chosen separately.
            solo.Battle.players[0].outfit = code;
            solo.Battle.players[0].skin = 5;
            var restored = Checkpoint.Decode(Checkpoint.Encode(solo.Battle)).players[0];
            Assert.AreEqual((expected,palette),(restored.outfit,restored.skin));
        }

        [Test]
        public void ClientBuildStartsWithMain()
        {
            CollectionAssert.AreEqual(SpellBrawl.Editor.ClientBuild.Profile(BuildTarget.WebGL).scenes,
                EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path));
            Assert.AreEqual(0, SceneUtility.GetBuildIndexByScenePath("Assets/SpellBrawl/Scenes/Game/Main.unity"));
        }

        [TestCase("Debug/SpellGallery")]
        [TestCase("Debug/EffectGallery")]
        [TestCase("Debug/ModelGallery")]
        [TestCase("Server/DedicatedServer")]
        public void NonPlayerScenesStayOutOfClientBuild(string name)
        {
            string path = "Assets/SpellBrawl/Scenes/" + name + ".unity";
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<SceneAsset>(path), path);
            Assert.AreEqual(-1, SceneUtility.GetBuildIndexByScenePath(path), path);
        }
    }
}
