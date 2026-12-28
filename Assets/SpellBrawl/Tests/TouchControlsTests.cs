using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace SpellBrawl.Tests
{
    public sealed class TouchControlsTests : InputTestFixture
    {
        // Simulate an inset native display. UI points have the opposite Y axis.
        readonly Rect area = new Rect(44,21,844,390);
        TouchControls controls;
        LayoutPreview preview;
        LocalGame.HudBindings hud;
        float scale;

        public override void Setup()
        {
            base.Setup();
            GameInput.Enable();
            InputSystem.AddDevice<Touchscreen>();
            scale = LocalUi.DisplayScale(area.width,area.height);
            preview = new LayoutPreview("Battle/Hud",area.width/scale,area.height/scale);
            hud = new LocalGame.HudBindings(preview.Root);
            hud["touch-input"].style.visibility = Visibility.Visible;
            controls = new TouchControls();
        }

        public override void TearDown()
        {
            preview?.Dispose();
            GameInput.Disable();
            base.TearDown();
        }

        Vector2 ScreenPoint(Vector2 p) => new Vector2(area.x+p.x*scale,area.yMax-p.y*scale);
        void Read() => controls.Read(hud,area,scale,false);
        Vector2 Center(string name) => hud.Bounds(name).center;
        Vector2 Slot(int index) => hud.Bounds(hud.Slots[index].box).center;

        [UnityTest]
        public IEnumerator AimingMovementSpellAndJumpHaveIndependentFingers()
        {
            yield return preview.Layout();
            var stick = ScreenPoint(Center("camera-stick"));
            var up = ScreenPoint(Center("up"));
            var ability = ScreenPoint(Slot(3));
            BeginTouch(5,stick);
            Read();
            Assert.AreEqual(Vector2.zero,controls.Look(.1f));
            MoveTouch(5,stick+Vector2.right*60);
            Read();
            Assert.Greater(controls.Look(.1f).x,0);
            BeginTouch(8,up);
            Read();
            Assert.AreEqual(Vector2.up,controls.Move);
            Assert.IsTrue(controls.MoveChanged);
            var turning = controls.Look(.1f);
            BeginTouch(2,ability);
            Read();
            Assert.AreEqual(3,controls.Cast);
            Assert.IsFalse(controls.Firing);
            Assert.AreEqual(turning,controls.Look(.1f));
            Assert.AreEqual(Vector2.up,controls.Move);
            EndTouch(2,ability);
            Read();
            Assert.AreEqual(-1,controls.Cast);
            BeginTouch(3,ScreenPoint(Center("jump")));
            Read();
            Assert.IsTrue(controls.Jump);
            CancelTouch(5,stick);
            Read();
            Assert.IsFalse(controls.Jump);
            Assert.AreEqual(Vector2.zero,controls.Look(.1f));
            Assert.AreEqual(Vector2.up,controls.Move);
            EndTouch(8,up);
            Read();
            Assert.AreEqual(Vector2.zero,controls.Move);
            Assert.IsTrue(controls.MoveChanged);
        }

        [UnityTest]
        public IEnumerator TapAttacksOnceButSwipingHoldingAndCancellingDoNot()
        {
            yield return preview.Layout();
            Vector2 arena = area.center;
            BeginTouch(1,arena,time:1);
            Read();
            Assert.AreEqual(-1,controls.Cast);
            EndTouch(1,arena,time:1.1);
            Read();
            Assert.AreEqual(0,controls.Cast);
            InputSystem.Update();
            Read();
            Assert.AreEqual(-1,controls.Cast);
            BeginTouch(2,arena,time:2);
            Read();
            EndTouch(2,arena,time:2.6);
            Read();
            Assert.AreEqual(-1,controls.Cast);
            BeginTouch(3,arena);
            Read();
            MoveTouch(3,arena+Vector2.left*80);
            Read();
            EndTouch(3,arena);
            Read();
            Assert.AreEqual(-1,controls.Cast);
            BeginTouch(4,arena);
            Read();
            CancelTouch(4,arena);
            Read();
            Assert.AreEqual(-1,controls.Cast);
        }

        [UnityTest]
        public IEnumerator NavigationBoundsOverrideArenaTaps()
        {
            yield return preview.Layout();
            // The navigation document may be moved independently of the HUD.
            var nav = new Rect(300,215,200,40);
            Vector2 point = ScreenPoint(nav.max-Vector2.one);
            Assert.AreEqual(LocalGame.HudBindings.Arena,hud.Hit(nav.center,true));
            BeginTouch(1,point,time:1);
            controls.Read(hud,area,scale,false,nav);
            EndTouch(1,point,time:1.1);
            controls.Read(hud,area,scale,false,nav);
            Assert.AreEqual(-1,controls.Cast);
            Assert.IsFalse(controls.Firing);
        }

        [UnityTest]
        public IEnumerator TappingUiNeverFiresAndHoldingAButtonDoesNotRepeatSpells()
        {
            yield return preview.Layout();
            int finger = 1;
            foreach (Vector2 p in new[] { Slot(6),Center("health-track"),
                         Center("overview"),Center("camera-stick") })
            {
                var point = ScreenPoint(p);
                BeginTouch(finger,point);
                Read();
                Assert.AreEqual(-1,controls.Cast);
                EndTouch(finger++,point);
                Read();
                Assert.AreEqual(-1,controls.Cast);
            }
            for (int i=1;i<=4;i++)
            {
                var point = ScreenPoint(Slot(i));
                BeginTouch(finger,point);
                Read();
                Assert.AreEqual(i,controls.Cast);
                InputSystem.Update();
                Read();
                Assert.AreEqual(-1,controls.Cast);
                Assert.IsFalse(controls.Firing);
                EndTouch(finger++,point);
                Read();
                Assert.AreEqual(-1,controls.Cast);
            }
        }

        [UnityTest]
        public IEnumerator SlideToDiagonalAndAcrossIconsDoesNotCastOrStickAfterPause()
        {
            yield return preview.Layout();
            BeginTouch(1,ScreenPoint(Center("left")));
            Read();
            Assert.AreEqual(Vector2.left,controls.Move);
            MoveTouch(1,ScreenPoint(Center("jump")));
            Read();
            Assert.IsFalse(controls.Jump,"Sliding through the middle must not jump");
            Assert.AreEqual(Vector2.zero,controls.Move);
            MoveTouch(1,ScreenPoint(Center("jump")+new Vector2(60,-60)));
            Read();
            Assert.AreEqual(Vector2.one.normalized,controls.Move);
            MoveTouch(1,ScreenPoint(Slot(4)));
            Read();
            Assert.AreEqual(-1,controls.Cast);
            BeginTouch(2,ScreenPoint(Slot(0)));
            Read();
            Assert.IsTrue(controls.Firing);
            controls.Clear();
            InputSystem.Update();
            Read();
            Assert.IsFalse(controls.Firing);
            Assert.AreEqual(Vector2.zero,controls.Move);
            Assert.AreEqual(-1,controls.Cast);
        }
    }
}
