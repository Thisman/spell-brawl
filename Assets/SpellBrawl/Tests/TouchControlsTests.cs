using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SpellBrawl.Tests
{
    public sealed class TouchControlsTests : InputTestFixture
    {
        // Simulate an inset native display. UI points have the opposite Y axis.
        readonly Rect area = new Rect(44,21,844,390);
        TouchControls controls;
        TouchLayout layout;
        float scale;

        public override void Setup()
        {
            base.Setup();
            GameInput.Enable();
            InputSystem.AddDevice<Touchscreen>();
            scale = LocalUi.DisplayScale(area.width,area.height);
            layout = new TouchLayout(area.width/scale,area.height/scale);
            controls = new TouchControls();
        }

        public override void TearDown()
        {
            GameInput.Disable();
            base.TearDown();
        }

        Vector2 ScreenPoint(Vector2 p) => new Vector2(area.x+p.x*scale,area.yMax-p.y*scale);
        void Read() => controls.Read(area,scale,false);

        [Test]
        public void AimingMovementSpellAndJumpHaveIndependentFingers()
        {
            var stick = ScreenPoint(layout.Stick);
            var up = ScreenPoint(layout.Arrow(Vector2.down).center);
            var ability = ScreenPoint(layout.Tile(3).center);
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
            BeginTouch(3,ScreenPoint(layout.JumpButton.center));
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

        [Test]
        public void TapAttacksOnceButSwipingHoldingAndCancellingDoNot()
        {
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

        [Test]
        public void BottomOfTallMenuButtonsDoesNotFireIntoTheArena()
        {
            var nav = new LocalUi.NavigationLayout(area.width/scale,true,LocalUi.TouchTarget(844,390));
            Vector2 point = ScreenPoint(nav.Settings.max-Vector2.one);
            BeginTouch(1,point,time:1);
            controls.Read(area,scale,false,nav.Bounds);
            EndTouch(1,point,time:1.1);
            controls.Read(area,scale,false,nav.Bounds);
            Assert.AreEqual(-1,controls.Cast);
            Assert.IsFalse(controls.Firing);
        }

        [Test]
        public void TappingUiNeverFiresAndHoldingAButtonDoesNotRepeatSpells()
        {
            int finger = 1;
            foreach (Vector2 p in new[] { layout.Tile(6).center,layout.Health.center,
                         new Vector2(area.width/scale-60,40),layout.Stick })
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
                var point = ScreenPoint(layout.Tile(i).center);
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

        [Test]
        public void SlideToDiagonalAndAcrossIconsDoesNotCastOrStickAfterPause()
        {
            BeginTouch(1,ScreenPoint(layout.Arrow(Vector2.left).center));
            Read();
            Assert.AreEqual(Vector2.left,controls.Move);
            MoveTouch(1,ScreenPoint(layout.Pad));
            Read();
            Assert.IsFalse(controls.Jump,"Sliding through the middle must not jump");
            Assert.AreEqual(Vector2.zero,controls.Move);
            MoveTouch(1,ScreenPoint(layout.Pad+new Vector2(60,-60)));
            Read();
            Assert.AreEqual(Vector2.one.normalized,controls.Move);
            MoveTouch(1,ScreenPoint(layout.Tile(4).center));
            Read();
            Assert.AreEqual(-1,controls.Cast);
            BeginTouch(2,ScreenPoint(layout.Tile(0).center));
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
