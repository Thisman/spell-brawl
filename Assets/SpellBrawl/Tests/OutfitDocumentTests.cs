using NUnit.Framework;
using UnityEditor;
using UnityEngine.UIElements;

namespace SpellBrawl.Tests
{
    public sealed class OutfitDocumentTests
    {
        [Test]
        public void WardrobeDocumentHasFourChoicesPerSlotAndClonesTheSharedActionPrefab()
        {
            var template = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/SpellBrawl/UI/Frontend/Outfit.uxml");
            Assert.IsNotNull(template);
            var view = template.CloneTree();
            var actions = view.Query<Button>().ToList();
            Assert.AreEqual(30,actions.Count);
            var colors = view.Q("palette");
            for (int i=0;i<6;i++) Assert.IsNotNull(colors.Q("color"+i).Q<Button>());
            foreach (var button in actions)
            {
                Assert.IsNotNull(button.GetFirstAncestorOfType<PrefabSlot>());
                Assert.IsNotNull(button.Q<Label>("caption"));
                Assert.IsNotNull(button.Q("icon"));
            }
            foreach (string key in new[] {"hat","cloak","staff"})
            {
                var rack = view.Q(key);
                Assert.IsNotNull(rack);
                Assert.IsNotNull(rack.Q("previous").Q<Button>());
                Assert.IsNotNull(rack.Q("next").Q<Button>());
                for (int i = 0; i < 4; i++)
                {
                    var tile = rack.Q("tile-"+i);
                    Assert.IsNotNull(tile.Q("choice-"+i).Q<Button>());
                    Assert.AreEqual(PickingMode.Ignore,tile.Q(className:"outfit-check").pickingMode);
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
