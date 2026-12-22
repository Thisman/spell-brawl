using NUnit.Framework;
using UnityEditor;
using UnityEngine.UIElements;

namespace SpellBrawl.Tests
{
    public sealed class HudDocumentTests
    {
        static LocalGame.HudBindings Load()
        {
            var template = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/SpellBrawl/UI/Battle/Hud.uxml");
            Assert.IsNotNull(template);
            return new LocalGame.HudBindings(template.CloneTree());
        }

        [Test]
        public void EquipmentAndTouchControlsUseTheSharedButtonPrefab()
        {
            var hud = Load();
            Assert.AreEqual(8, hud.Slots.Count);
            Assert.AreEqual("attack", hud.Slots[0].box.name);
            Assert.AreEqual("ultimate", hud.Slots[4].box.name);
            foreach (var slot in hud.Slots)
            {
                Assert.IsNotNull(slot.rim);
                Assert.IsNotNull(slot.icon);
                Assert.IsNotNull(slot.cd);
                Assert.IsNotNull(slot.key);
            }
            foreach (string key in new[] { "up", "down", "left", "right", "jump" })
                Assert.IsNotNull(hud[key].Q("icon").style.backgroundImage.value.texture);
            var buttons = hud.Root.Query<Button>().ToList();
            Assert.AreEqual(13, buttons.Count);
            foreach (var button in buttons)
            {
                Assert.IsNotNull(button.GetFirstAncestorOfType<PrefabSlot>());
                Assert.IsFalse(button.focusable);
                Assert.AreEqual(PickingMode.Ignore, button.pickingMode);
            }
        }

        [Test]
        public void AllOpponentsAndEliminationsFitWithoutCreatingMoreElements()
        {
            var hud = Load();
            int capacity = new SoloRoom().players.Length;
            Assert.AreEqual(capacity - 1, hud.Plates.Count);
            Assert.AreEqual(capacity, hud.Feed.Count);
            Assert.GreaterOrEqual(hud.Numbers.Count, capacity);
            foreach (var plate in hud.Plates)
            {
                Assert.IsFalse(plate.name.enableRichText);
                Assert.IsNotNull(plate.hp);
            }
            foreach (var row in hud.Feed)
            {
                Assert.IsFalse(row.from.enableRichText);
                Assert.IsFalse(row.to.enableRichText);
            }
            foreach (string name in new[] { "health-text", "countdown", "defeat-text", "condition-text",
                                             "watching", "zone-time", "survivors", "red-team", "kills", "card-tip" })
                Assert.IsNotNull(hud.Text(name));
        }
    }
}
