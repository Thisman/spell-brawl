using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace SpellBrawl.Tests
{
    public sealed class ScreenDocumentTests
    {
        const string Base = "Assets/SpellBrawl/";

        [Test]
        public void PreviewPanelAndInputUseTheSameScale()
        {
            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(Base+"UI/GamePanel.asset");
            Assert.AreEqual(PanelScaleMode.ScaleWithScreenSize,panel.scaleMode);
            Assert.AreEqual(PanelScreenMatchMode.Expand,panel.screenMatchMode);
            Assert.AreEqual(1,panel.scale);
            var size = panel.referenceResolution;
            Assert.AreEqual(1,LocalUi.DisplayScale(size.x,2*size.y));
            Assert.AreEqual(1,LocalUi.DisplayScale(2*size.x,size.y));
        }

        [TestCase("Frontend","play","Быстрая игра")]
        [TestCase("Battle","choice0","Огненный шар")]
        [TestCase("Overlay","language","RU / EN")]
        [TestCase("Galleries/Spells","spells","Заклинания")]
        [TestCase("Galleries/Effects","stun","Оглушение")]
        [TestCase("Galleries/Customization","attack","Атака")]
        public void DocumentsShowSampleContentBeforePlay(string path,string control,string caption)
        {
            var root = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(Base+"UI/"+path+".uxml").CloneTree();
            var slot = root.Q(control);
            Assert.AreEqual(caption,slot.Q<Label>(path == "Battle" ? "title" : "caption").text);
            for (var item = slot; item != null; item = item.parent)
                Assert.AreNotEqual(DisplayStyle.None,item.style.display.value,item.name);
        }

        [TestCase("Frontend")]
        [TestCase("Battle")]
        [TestCase("Overlay")]
        [TestCase("Galleries/Spells")]
        [TestCase("Galleries/Effects")]
        [TestCase("Galleries/Customization")]
        public void EveryButtonResolvesItsPrefabAndOwnsItsVisualTree(string document)
        {
            var template = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(Base+"UI/"+document+".uxml");
            var root = template.CloneTree();
            var slots = root.Query<PrefabSlot>().ToList();
            Assert.IsNotEmpty(slots);
            var buttons = new HashSet<Button>();
            foreach (var slot in slots)
            {
                Assert.IsTrue(slot.Prefab);
                var button = slot.Q<Button>();
                Assert.IsNotNull(button,slot.Prefab.name);
                string prefab = button.ClassListContains("spell") ? "SpellButton" :
                    button.ClassListContains("selection-cell") ? "SelectionSlot" :
                    button.ClassListContains("gameplay-slot") ? "GameplaySlot" : "ActionButton";
                Assert.AreEqual(Base+"Prefabs/UI/"+prefab+".prefab",AssetDatabase.GetAssetPath(slot.Prefab));
                Assert.IsTrue(slot.Prefab.GetComponent<UIDocument>().visualTreeAsset);
                var instances = slot.Query<Button>().ToList();
                Assert.AreEqual(1,instances.Count,slot.Prefab.name);
                Assert.IsTrue(buttons.Add(instances[0]));
            }
            CollectionAssert.AreEquivalent(buttons,root.Query<Button>().ToList());
        }

        [TestCase("Main")]
        [TestCase("Spells")]
        [TestCase("Effects")]
        [TestCase("Customization")]
        public void ScreensShareTheSameOverlayPrefabAndPanel(string scene)
        {
            const string overlay = Base+"Prefabs/UI/Overlay.prefab";
            string[] assets = AssetDatabase.GetDependencies(Base+"Scenes/"+scene+".unity");
            CollectionAssert.Contains(assets,overlay);
            if (scene!="Main") CollectionAssert.Contains(assets,Base+"UI/Galleries/"+scene+".uxml");
            var document = AssetDatabase.LoadAssetAtPath<GameObject>(overlay).GetComponent<UIDocument>();
            Assert.AreEqual(Base+"UI/Overlay.uxml",AssetDatabase.GetAssetPath(document.visualTreeAsset));
            Assert.AreEqual(Base+"UI/GamePanel.asset",AssetDatabase.GetAssetPath(document.panelSettings));
        }

        [Test]
        public void HomeAndCustomizationShareTheSameOutfitDocument()
        {
            foreach (var path in new[] {"Frontend","Galleries/Customization"})
            {
                var files = AssetDatabase.GetDependencies(Base+"UI/"+path+".uxml");
                CollectionAssert.Contains(files,Base+"UI/Frontend/Outfit.uxml");
                CollectionAssert.Contains(files,Base+"UI/Frontend/OutfitRack.uxml");
            }
        }

        [Test]
        public void CardButtonHasSeparateArtAndLocalizedFields()
        {
            var draft = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(Base+"UI/Battle/Draft.uxml").CloneTree();
            foreach (var path in new[] {"Battle/Draft","Galleries/Spells"})
                CollectionAssert.Contains(AssetDatabase.GetDependencies(Base+"UI/"+path+".uxml"),
                    Base+"UI/Components/CardArt.uxml");
            var choices = draft.Query(className:"choice").ToList();
            Assert.AreEqual(3,choices.Count);
            foreach (var slot in choices)
            {
                Assert.IsNotNull(slot.Q("art"));
                foreach (var field in new[] {"type","title","description","cooldown","shortcut"})
                    Assert.IsNotNull(slot.Q<Label>(field),field);
            }
            foreach (var card in Cards.All)
                Assert.AreEqual(Base+"Art/UI/Resources/Icons/Cards/"+card.id+".png",
                    AssetDatabase.GetAssetPath(Icons.Card(card.id)),card.id);
        }

        [Test]
        public void SettingsCanOverlayBothPlayerScenes()
        {
            var overlay = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(Base+"UI/Overlay.uxml").CloneTree();
            var settings = overlay.Q("settings");
            Assert.IsNotNull(settings);
            var graphics = settings.Q("graphics-page");
            Assert.IsNotNull(graphics.Q<Label>("pixels"));
            Assert.IsNull(graphics.Q("details"));
            Assert.AreEqual(5,settings.Query<Slider>().ToList().Count);
            foreach (var field in new[] {"sound","graphics","controls","close","done","mute","invert"})
                Assert.IsNotNull(settings.Q(field).Q<Button>(),field);
            Assert.IsNotNull(overlay.Q("dialog").Q<TextField>("input"));
            Assert.IsNotNull(overlay.Q("pause").Q("preferences").Q<Button>());
        }
    }
}
