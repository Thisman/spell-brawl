using System.Collections;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Hud = SpellBrawl.LocalGame.HudBindings;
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

        static void AssertTemplate(VisualElement slot, string path)
        {
            var template = slot.Q<Button>().GetFirstAncestorOfType<TemplateContainer>().templateSource;
            Assert.AreEqual("Assets/SpellBrawl/UI/"+path+".uxml",AssetDatabase.GetAssetPath(template),slot.name);
        }

        [Test]
        public void EquipmentUsesGameplaySlotsAndTouchControlsUseActionButtons()
        {
            var hud = Load();
            Assert.AreEqual(8, hud.Slots.Count);
            Assert.AreEqual("attack", hud.Slots[0].box.name);
            Assert.AreEqual("ultimate", hud.Slots[4].box.name);
            foreach (var slot in hud.Slots)
            {
                AssertTemplate(slot.box,"Battle/GameplaySlot");
                Assert.IsTrue(slot.box.Q<Button>().ClassListContains("gameplay-slot"));
                Assert.IsNull(slot.box.Q("rim"),slot.box.name);
                Assert.IsNotNull(slot.icon);
                Assert.IsNotNull(slot.cd);
                Assert.IsNotNull(slot.key);
            }
            foreach (string key in new[] { "up", "down", "left", "right", "jump" })
            {
                AssertTemplate(hud[key],"Components/Action");
                Assert.IsNotNull(hud[key].Q("icon"));
            }
            var buttons = hud.Root.Query<Button>().ToList();
            Assert.AreEqual(13, buttons.Count);
            foreach (var button in buttons)
            {
                Assert.IsNotNull(button.GetFirstAncestorOfType<PrefabSlot>());
                Assert.IsFalse(button.focusable);
                Assert.AreEqual(PickingMode.Ignore, button.pickingMode);
            }
        }

        static void AssertSquare(VisualElement element)
        {
            Assert.AreEqual(48,element.resolvedStyle.width,1,element.name);
            Assert.AreEqual(48,element.resolvedStyle.height,1,element.name);
        }

        static void AssertSlotIcon(VisualElement icon)
        {
            AssertSquare(icon);
            Assert.AreEqual(new Length(28),icon.resolvedStyle.backgroundSize.x);
            Assert.AreEqual(new Length(28),icon.resolvedStyle.backgroundSize.y);
            Assert.IsNotNull(icon.resolvedStyle.backgroundImage.texture);
        }

        [UnityTest]
        public IEnumerator DraftAndResultsShowTheirDataInEditMode()
        {
            using (var preview = new LayoutPreview("Battle/Draft",980,720))
            {
                yield return preview.Layout();
                var root = preview.Root;
                for (int i=0; i<DraftRules.PickCount; ++i)
                {
                    var pick = root.Q("pick"+i);
                    AssertTemplate(pick,"Components/SelectionCell");
                    AssertSquare(pick);
                    AssertSquare(pick.Q<Button>());
                    if (i<4) Assert.IsNotEmpty(pick.Q<Label>("caption").text);
                    else AssertSlotIcon(pick.Q("icon"));
                }
                var names = new[] { "fireball","hook","aegis" };
                for (int i=0; i<names.Length; i++)
                {
                    var card = root.Q("choice"+i);
                    Assert.IsTrue(root.worldBound.Contains(card.worldBound.center));
                    AssertTemplate(card,"Components/Spell");
                    Assert.Greater(card.Q("preview").worldBound.width,48);
                    Assert.AreEqual(Cards.Get(names[i]).nameRu,card.Q<Label>("title").text);
                    Assert.IsNotEmpty(card.Q<Label>("description").text);
                    Assert.AreEqual((i+1).ToString(),card.Q<Label>("shortcut").text);
                    Assert.IsNotNull(card.Q("art").resolvedStyle.backgroundImage.texture);
                }
            }
            using (var preview = new LayoutPreview("Battle/Results",980,720))
            {
                yield return preview.Layout();
                var root = preview.Root;
                Assert.IsNotEmpty(root.Q<Label>("summary").text);
                Assert.AreEqual("Ещё бой",root.Q("again").Q<Label>("caption").text);
                Assert.IsNotEmpty(root.Q("score0").Q<Label>("mage").text);
                Assert.AreEqual(DisplayStyle.None,root.Q("waiting").resolvedStyle.display);
                foreach (var name in new[] { "home","again" })
                {
                    var button = root.Q(name);
                    Assert.AreEqual(48,button.Q<Button>().resolvedStyle.height,1);
                    AssertSquare(button.Q("icon"));
                    Assert.IsNotEmpty(button.Q<Label>("caption").text);
                    LayoutPreview.AssertCaptionFits(button);
                    Assert.Less(root.Q("score9").worldBound.yMax,button.worldBound.yMin);
                    Assert.Less(button.worldBound.yMax,root.worldBound.yMax);
                }
            }
        }

        [UnityTest]
        public IEnumerator SameSlotsAtEveryInputModeAndAspectRatio()
        {
            foreach (var size in new[] { new Vector2(1024,768),new Vector2(1280,720),new Vector2(844,390) })
            {
                var layout = size/LocalUi.DisplayScale(size.x,size.y);
                using var preview = new LayoutPreview("Battle/Hud",layout.x,layout.y);
                var hud = new Hud(preview.Root);
                yield return preview.Layout();
                var slots = hud.Slots.ConvertAll(s => hud.Bounds(s.box));
                var health = hud.Bounds("health-track");
                Assert.AreEqual(layout.x/2,health.center.x,1);
                Assert.IsNotEmpty(hud.Text("health-text").text);
                var hp = hud["health"];
                foreach (var layer in hp.Query<VisualElement>().ToList())
                {
                    Color color = layer.resolvedStyle.backgroundColor;
                    Assert.Greater(color.r,Mathf.Max(color.g,color.b),layer.name);
                }
                var buttonFrame = hud["up"].Q(className:"button-frame");
                var buttonArt = hud["up"].Q("icon").resolvedStyle.backgroundSize;
                for (int i=0; i<slots.Count; ++i)
                {
                    AssertSquare(hud.Slots[i].box);
                    AssertSquare(hud.Slots[i].box.Q<Button>());
                    Assert.IsFalse(slots[i].Overlaps(health));
                    Assert.AreEqual(i<5 ? i : Hud.Blocked,hud.Hit(slots[i].center,false));
                    var slot = hud.Slots[i];
                    AssertSlotIcon(slot.icon);
                    var frame = slot.box.Q(className:"button-frame");
                    Assert.AreEqual(buttonFrame.worldBound.size,frame.worldBound.size,slot.box.name);
                    Assert.AreEqual(buttonFrame.resolvedStyle.borderTopWidth,frame.resolvedStyle.borderTopWidth);
                    Assert.AreEqual(frame.worldBound,slot.icon.worldBound,slot.box.name);
                    Assert.AreEqual(buttonArt,slot.icon.resolvedStyle.backgroundSize,slot.box.name);
                    if (i<5)
                    {
                        Assert.GreaterOrEqual(slot.key.worldBound.yMin,frame.worldBound.yMax-1,slot.box.name);
                        Assert.AreEqual(i,hud.Hit(hud.Bounds(slot.key).center,false));
                    }
                }

                hud["touch-input"].style.visibility = Visibility.Visible;
                yield return preview.Layout();
                Assert.AreEqual(health,hud.Bounds("health-track"));
                foreach (string key in new[] { "up","down","left","right","jump" })
                {
                    AssertSquare(hud[key].Q<Button>());
                    AssertSquare(hud[key].Q("icon"));
                    Assert.IsNotNull(hud[key].Q("icon").resolvedStyle.backgroundImage.texture);
                    Assert.AreEqual(key=="jump" ? Hud.Jump : Hud.Walk,hud.Hit(hud.Bounds(key).center,true));
                }
                Assert.AreEqual(Hud.Camera,hud.Hit(hud.Bounds("camera-stick").center,true));
                for (int i=0; i<slots.Count; ++i)
                {
                    Assert.AreEqual(slots[i],hud.Bounds(hud.Slots[i].box));
                    Assert.IsFalse(slots[i].Overlaps(hud.Bounds("camera-stick")));
                    Assert.IsFalse(slots[i].Overlaps(hud.Bounds("walk-pad")));
                    Assert.AreEqual(i<5 ? i : Hud.Blocked,hud.Hit(slots[i].center,true));
                }
            }
        }

        [UnityTest]
        public IEnumerator HitAndDangerFeedbackUseTheSpellAtlas()
        {
            using var preview = new LayoutPreview("Battle/Hud",1280,720);
            var root = preview.Root;
            root.Q("danger-edges").style.display = DisplayStyle.Flex;
            root.Q("impact").style.display = DisplayStyle.Flex;
            yield return preview.Layout();
            var sheet = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/SpellBrawl/Art/Textures/Effects/SpellSheet.png");
            Assert.IsNotNull(sheet);
            var flashes = root.Query(className:"warning-flash").ToList();
            Assert.AreEqual(4,flashes.Count);
            flashes.Add(root.Q("impact"));
            foreach (var flash in flashes) Assert.AreSame(sheet,flash.resolvedStyle.backgroundImage.texture);
        }

        [UnityTest]
        public IEnumerator MovingASlotMovesItsHitArea()
        {
            using var preview = new LayoutPreview("Battle/Hud",1280,720);
            var hud = new Hud(preview.Root);
            yield return preview.Layout();
            var before = hud.Bounds("spell-two").center;
            hud["spell-two"].style.translate = new Translate(0,-210,0);
            yield return preview.Layout();
            var after = hud.Bounds("spell-two").center;
            Assert.AreNotEqual(before,after);
            foreach (var touch in new[] { false,true })
            {
                Assert.AreNotEqual(2,hud.Hit(before,touch));
                Assert.AreEqual(2,hud.Hit(after,touch));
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
                                             "watching", "zone-time", "survivors", "kills", "card-tip" })
                Assert.IsNotNull(hud.Text(name));
            Assert.AreEqual(3,hud["overview"].Query<Label>().ToList().Count);
        }
    }
}
