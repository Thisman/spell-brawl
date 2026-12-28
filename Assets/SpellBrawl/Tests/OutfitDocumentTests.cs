using System.Collections;
using NUnit.Framework;
using UnityEngine.TestTools;
using UnityEditor;
using UnityEngine.UIElements;

namespace SpellBrawl.Tests
{
    public sealed class OutfitDocumentTests
    {
        [UnityTest]
        public IEnumerator WardrobeDocumentHasFourChoicesPerSlotAndUsesSharedTemplates()
        {
            using var preview = new LayoutPreview("Frontend/Outfit",980,720);
            yield return preview.Layout();
            var view = preview.Root;
            var actions = view.Query<Button>().ToList();
            Assert.AreEqual(30,actions.Count);
            Assert.IsNotNull(view.Q("outfit-preview"));
            Assert.AreEqual("Сохранить",view.Q("outfit-save").Q<Label>("caption").text);
            var colors = view.Q("palette");
            for (int i=0;i<6;i++) Assert.IsTrue(colors.Q("color"+i).Q<Button>().ClassListContains("selection-cell"));
            Assert.AreEqual(18,view.Query<Button>(className:"selection-cell").ToList().Count);
            var size = view.Q("outfit-close").worldBound.height;
            Assert.Greater(size,0);
            foreach (var button in actions)
            {
                var template = button.GetFirstAncestorOfType<TemplateContainer>().templateSource;
                bool cell = button.ClassListContains("selection-cell");
                string source = cell ? "SelectionCell" : "Action";
                Assert.AreEqual("Assets/SpellBrawl/UI/Components/"+source+".uxml",AssetDatabase.GetAssetPath(template));
                Assert.AreEqual(size,button.worldBound.height,1,source);
                if (cell) Assert.AreEqual(size,button.worldBound.width,1,source);
                Assert.IsNotNull(button.Q<Label>("caption"));
                Assert.IsNotNull(button.Q("icon"));
            }
            int slot = 0;
            foreach (string key in new[] {"hat","cloak","staff"})
            {
                var rack = view.Q(key);
                Assert.IsNotNull(rack);
                Assert.IsNotNull(rack.Q("previous").Q<Button>());
                Assert.IsNotNull(rack.Q("next").Q<Button>());
                for (int i = 0; i < 4; i++)
                {
                    var tile = rack.Q("tile-"+i);
                    var button = tile.Q("choice-"+i).Q<Button>();
                    Assert.IsNotNull(button);
                    var icon = slot==1 && i==MageModel.NoCloak ? LocalUi.Icon.X : (LocalUi.Icon)(40+slot*4+i);
                    Assert.AreEqual(Icons.Menu(icon),button.Q("icon").style.backgroundImage.value.texture,key+" "+i);
                    Assert.AreEqual(PickingMode.Ignore,tile.Q(className:"cell-frame").pickingMode);
                    Assert.AreEqual(tile.worldBound.size,button.Q("icon").worldBound.size);
                }
                slot++;
            }
        }

        [UnityTest]
        public IEnumerator WardrobeUsesTheStandardCellAndIconSizeForEveryChoice()
        {
            foreach (string screen in new[] {"Wardrobe","Galleries/Customization"})
            {
                using var preview = new LayoutPreview(screen,980,720);
                yield return preview.Layout();
                var root = preview.Root;
                var expected = screen == "Wardrobe" ? DisplayStyle.Flex : DisplayStyle.None;
                Assert.AreEqual(expected,root.Q("outfit-close").resolvedStyle.display,screen);
                Assert.AreEqual(expected,root.Q("outfit-actions").resolvedStyle.display,screen);
                var reference = root.Q("turn-left").Q("icon");
                var art = reference.resolvedStyle.backgroundSize;
                Assert.AreEqual(new Length(28),art.x);
                Assert.AreEqual(new Length(28),art.y);
                var cells = root.Query<Button>(className:"selection-cell").ToList();
                Assert.AreEqual(18,cells.Count);
                foreach (var button in cells)
                {
                    var bounds = button.worldBound;
                    Assert.AreEqual(48,bounds.width,1,screen);
                    Assert.AreEqual(48,bounds.height,1,screen);
                    var icon = button.Q("icon");
                    if (icon.resolvedStyle.display != DisplayStyle.None)
                    {
                        Assert.AreEqual(bounds,icon.worldBound,screen);
                        Assert.AreEqual(art,icon.resolvedStyle.backgroundSize,screen);
                    }
                }
                foreach (var swatch in root.Q("palette").Children())
                {
                    var sample = swatch.Q(className:"cell-frame").worldBound;
                    Assert.AreEqual(art.x.value,sample.width,1,swatch.name);
                    Assert.AreEqual(art.y.value,sample.height,1,swatch.name);
                    Assert.AreEqual(swatch.worldBound.center.x,sample.center.x,1,swatch.name);
                    Assert.AreEqual(swatch.worldBound.center.y,sample.center.y,1,swatch.name);
                }
            }
        }

        [Test]
        public void OutfitNamesAndIconsExistForEverySkinAndEquipmentSlot()
        {
            for (int slot = 0; slot < 3; slot++)
            for (int style = 0; style < 4; style++)
            {
                Assert.IsNotEmpty(OutfitEditor.StyleName(true,slot,style));
                Assert.IsNotEmpty(OutfitEditor.StyleName(false,slot,style));
                for (int skin = 0; skin < 6; skin++)
                    Assert.IsNotNull(Icons.Menu((LocalUi.Icon)(40+12*skin+slot*4+style)));
            }
        }
    }
}
