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
        public IEnumerator WardrobeDocumentHasFourChoicesPerSlotAndClonesTheSharedActionPrefab()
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
                var slotPrefab = button.GetFirstAncestorOfType<PrefabSlot>();
                bool cell = button.ClassListContains("selection-cell");
                string prefab = cell ? "SelectionSlot" : "ActionButton";
                Assert.AreEqual("Assets/SpellBrawl/Prefabs/UI/"+prefab+".prefab",AssetDatabase.GetAssetPath(slotPrefab.Prefab));
                Assert.AreEqual(size,button.worldBound.height,1,slotPrefab.name);
                if (cell) Assert.AreEqual(size,button.worldBound.width,1,slotPrefab.name);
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
