#if UNITY_EDITOR
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace SpellBrawl.PlayTests
{
    public sealed class SpellGalleryTests : SceneInputTest
    {
        SpellGallery gallery;
        MatchState Frame => Read<MatchState>(gallery,"frame");

        SpellDemo Select(int index)
        {
            const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
            int tab = index < Cards.UltimateStart ? 0 : index < Cards.ItemStart ? 1 : 2;
            typeof(SpellGallery).GetField("tab",fields).SetValue(gallery,tab);
            gallery.SendMessage("Select",index);
            // Advance real inputs at 30 Hz without depending on the Editor frame rate.
            typeof(SpellGallery).GetField("paused",fields).SetValue(gallery,true);
            var demo = Read<SpellDemo>(gallery,"demo");
            Assert.AreEqual(index,demo.index);
            Assert.AreEqual("ffa",demo.match.mode);
            return demo;
        }

        IEnumerator Show(SpellDemo demo, int step)
        {
            while (demo.Steps < step) demo.Step();
            yield return null;
            Assert.AreEqual(step,demo.Steps);
            Assert.That(Frame.time,Is.EqualTo(demo.match.time).Within(.006));
        }

        [UnityTest]
        public IEnumerator ArrowsRevealTheCurrentCardInEveryTab()
        {
            yield return Open("SpellGallery");
            gallery = Camera.main.GetComponent<SpellGallery>();
            var root = TestScenes.Document("SpellGallery","Gallery").rootVisualElement;
            var scroll = root.Q<ScrollView>("catalog-scroll");
            var tiles = root.Q("tiles");
            // Constrain the list even when the real catalog fits in the Game view.
            scroll.style.maxHeight = 80;
            int[] first = {0,Cards.UltimateStart,Cards.ItemStart,Cards.All.Length};
            for (int tab=0; tab<3; ++tab)
            {
                Select(first[tab]);
                yield return null;
                yield return null;
                foreach (int delta in new[] {-1,1})
                {
                    gallery.SendMessage("Next",delta);
                    yield return null;
                    yield return null;
                    int index = delta<0 ? first[tab+1]-1 : first[tab];
                    Assert.AreEqual(index,Read<SpellDemo>(gallery,"demo").index);
                    var tile = tiles[index-first[tab]];
                    Assert.IsTrue(tile.ClassListContains("primary"));
                    if (Headless) continue;
                    var viewport = scroll.contentViewport.worldBound;
                    Assert.GreaterOrEqual(tile.worldBound.yMin,viewport.yMin-1);
                    Assert.LessOrEqual(tile.worldBound.yMax,viewport.yMax+1);
                    Assert.LessOrEqual(viewport.yMax,root.Q("divider").worldBound.yMin);
                }
            }
        }

        [UnityTest]
        public IEnumerator SpellTabsUseSharedButtonsAndKeepMixedCaseInBothLanguages()
        {
            yield return Open("SpellGallery");
            gallery = Camera.main.GetComponent<SpellGallery>();
            var scene = gallery.gameObject.scene;
            var document = System.Array.Find(scene.GetRootGameObjects(),go => go.name == "Gallery");
            Assert.IsNotNull(document);
            var root = document.GetComponent<UIDocument>().rootVisualElement.Q("content");
            var tabs = root.Q("tabs");
            Assert.AreEqual(3,tabs.childCount);
            const string templates = "Assets/SpellBrawl/UI/Components/";
            var action = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(templates+"Action.uxml");
            Assert.IsNotNull(action);
            var cell = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(templates+"SelectionCell.uxml");
            Assert.IsNotNull(cell);
            foreach (var button in root.Query<Button>().ToList())
            {
                var expected = button.ClassListContains("selection-cell") ? cell : action;
                Assert.AreSame(expected,button.GetFirstAncestorOfType<TemplateContainer>()?.templateSource);
            }

            if (!Headless)
            {
                yield return null;
                var tiles = root.Q("tiles");
                Assert.AreEqual(tiles[0].worldBound.y,tiles[5].worldBound.y,.1f,"Six spells per row");
                Assert.Greater(tiles[6].worldBound.y,tiles[5].worldBound.y);
                Assert.Less(tiles[Cards.UltimateStart-1].worldBound.yMax,root.Q("divider").worldBound.y,
                    "The final row must not cover the description");
            }
            var language = typeof(DocumentView).GetField("english",BindingFlags.NonPublic | BindingFlags.Instance);
            foreach (bool english in new[] { false, true })
            {
                language.SetValue(gallery,english);
                yield return null;
                var captions = english ? new[] { "Spells","Ultimates","Items" } : new[] { "Заклинания","Ульты","Предметы" };
                foreach (int index in new[] { 1, 2, 0 })
                {
                    var button = tabs[index].Q<Button>();
                    using (var submit = NavigationSubmitEvent.GetPooled())
                    {
                        submit.target = button;
                        button.SendEvent(submit);
                    }
                    yield return null;
                    Assert.AreEqual(index,Read<int>(gallery,"tab"));
                    for (int i = 0; i < tabs.childCount; i++)
                    {
                        Assert.AreEqual(i == index,tabs[i].ClassListContains("primary"));
                        var caption = tabs[i].Q<Label>("caption");
                        Assert.AreEqual(captions[i],caption.text);
                        if (!Headless) Assert.LessOrEqual(caption.worldBound.height,29,caption.text);
                    }
                    var card = Cards.All[Read<SpellDemo>(gallery,"demo").index];
                    Assert.AreEqual(english ? card.nameEn : card.nameRu,root.Q<Label>("card-name").text);
                    var selected = root.Q("tiles").Query(className:"primary").ToList();
                    Assert.AreEqual(1,selected.Count);
                    var icon = selected[0].Q("icon").style.backgroundImage.value.texture;
                    Assert.AreEqual("Assets/SpellBrawl/Art/UI/Resources/Icons/Cards/"+card.id+".png",AssetDatabase.GetAssetPath(icon));
                }
            }
        }

        [UnityTest]
        public IEnumerator EveryCardPlaysInSpellsAndRestartsItsDemo()
        {
            yield return Open("SpellGallery");
            gallery = Camera.main.GetComponent<SpellGallery>();
            for (int i=0; i<Cards.All.Length; ++i)
            {
                string id = Cards.All[i].id;
                var demo = Select(i);
                yield return Show(demo,id == "hook" ? 19 : 25);
                var caster = Frame.players[0];
                if (i >= Cards.ItemStart) CollectionAssert.Contains(caster.picks,id);
                else
                {
                    int slot = i == 0 ? 0 : i < Cards.UltimateStart ? 1 : 4;
                    Assert.Greater(caster.cd[slot],0,id);
                    var target = Frame.players[id is "blackhole" or "vortex" ? 2 : 1];
                    Assert.AreEqual(id == "rootfield",target.root,id);
                    Assert.AreEqual(id=="hook" ? caster.id : null,target.hookOwner,id);
                    Assert.AreEqual(id == "shuffle",target.stun,id);
                    Assert.AreEqual(id is "frost" or "blizzard",target.frozen,id);
                    Assert.AreEqual(id == "dart",target.poisoned,id);
                    Assert.AreEqual(id == "mute",target.silence,id);
                    Assert.AreEqual(id == "sheep",target.sheep,id);
                    Assert.AreEqual(id == "dance",caster.dance && target.dance,id);
                    if (id=="slap") Assert.Greater(target.y,6);
                    if (id=="anvil")
                    {
                        Assert.AreEqual(target.id,Frame.zones[0].target);
                        yield return Show(demo,58);
                        Assert.IsTrue(Frame.players[1].stun);
                        Assert.IsEmpty(Frame.zones);
                    }
                    Assert.AreEqual(id is "tether" or "vortex" or "blackhole",target.pulled,id);
                    Assert.IsFalse(target.disarmed,id);
                    if (id == "hook") Assert.Greater(target.z,-1.5);
                    if (id == "frost") Assert.AreEqual(.55,target.freeze,.001);
                    if (id == "dart" || id == "blackhole")
                    {
                        yield return Show(demo,145);
                        var victim = Frame.players[1];
                        Assert.AreEqual(id == "dart" ? 96 : 86,victim.hp,id);
                        Assert.IsFalse(victim.poisoned || victim.pulled,id);
                    }
                }
                while (demo.Steps < demo.length*30) demo.Step();
                yield return null;
                var replay = Read<SpellDemo>(gallery,"demo");
                Assert.AreNotSame(demo,replay,id);
                Assert.AreEqual(i,replay.index,id);
            }
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator BlizzardSlowsToAStopAndBlinkLeavesTheFieldBeforeItMelts()
        {
            yield return Open("SpellGallery");
            gallery = Camera.main.GetComponent<SpellGallery>();
            var demo = Select(Cards.IndexOf("blizzard"));
            yield return Show(demo,11);
            Assert.IsFalse(Frame.players[0].frozen);
            var running = Frame.players[1];
            Assert.IsTrue(running.frozen);
            yield return Show(demo,55);
            var slowing = Frame.players[1];
            Assert.That(slowing.freeze,Is.GreaterThan(running.freeze).And.LessThan(1d));
            Assert.That(slowing.vz,Is.GreaterThan(0d).And.LessThan(running.vz));
            yield return Show(demo,85);
            var stopped = Frame.players[1];
            Assert.AreEqual(1,stopped.freeze);
            Assert.AreEqual(0,stopped.vz);
            Assert.IsFalse(demo.match.CanJump(demo.match.players[1]));
            Assert.AreEqual(1,Frame.players[2].freeze);
            yield return Show(demo,100);
            Assert.IsTrue(Frame.players[1].frozen);
            Assert.IsFalse(Frame.players[2].frozen);
            Assert.Greater(Frame.players[2].cd[1],0);
            yield return Show(demo,278);
            Assert.AreEqual(stopped.z,Frame.players[1].z);
            Assert.IsTrue(Frame.players[1].frozen);
            yield return Show(demo,290);
            Assert.IsEmpty(Frame.zones);
            Assert.IsFalse(Frame.players[1].frozen);
            Assert.Less(Frame.players[1].vz,0);
        }
    }
}
#endif
