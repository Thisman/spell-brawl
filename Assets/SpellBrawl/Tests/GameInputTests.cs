using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace SpellBrawl.Tests
{
    // InputTestFixture isolates the simulated devices from Editor input.
    public sealed class GameInputTests : InputTestFixture
    {
        public override void Setup()
        {
            base.Setup();
            GameInput.Enable();
        }

        public override void TearDown()
        {
            GameInput.Disable();
            base.TearDown();
        }

        [Test]
        public void KeyboardTracksPressHoldAndReleaseAcrossUpdates()
        {
            Assert.IsFalse(GameInput.Held(Key.Q));
            var keyboard=InputSystem.AddDevice<Keyboard>();
            Press(keyboard.qKey);
            Assert.IsTrue(GameInput.Down(Key.Q));
            Assert.IsTrue(GameInput.Held(Key.Q));
            InputSystem.Update();
            Assert.IsFalse(GameInput.Down(Key.Q));
            Assert.IsTrue(GameInput.Held(Key.Q));
            Release(keyboard.qKey);
            Assert.IsTrue(GameInput.Up(Key.Q));
            Assert.IsFalse(GameInput.Held(Key.Q));
            Press(keyboard.enterKey);
            Assert.IsTrue(GameInput.Enter);
            Release(keyboard.enterKey);
            Assert.IsFalse(GameInput.Enter);
            Press(keyboard.numpadEnterKey);
            Assert.IsTrue(GameInput.Enter);
        }

        [Test]
        public void ReboundAttackRepeatsAndSpellsOnlyTriggerOnPress()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            string prefix = "spellbrawl.test."+System.Guid.NewGuid().ToString("N")+".";
            var map = new CombatBindings(prefix);
            try
            {
                map.Assign(0,Key.Q);
                map.Assign(1,CombatBindings.Right);
                Press(keyboard.qKey);
                Assert.AreEqual(Key.Q,CombatBindings.ReadPress());
                Assert.IsTrue(map.Down(0));
                Assert.IsFalse(map.Down(1));
                Press(mouse.rightButton);
                Assert.AreEqual(CombatBindings.Right,CombatBindings.ReadPress());
                Assert.IsTrue(map.Down(1));
                Assert.IsFalse(map.Turning);
                InputSystem.Update();
                Assert.IsTrue(map.HoldingAttack);
                Assert.IsFalse(map.Down(1));
                Release(keyboard.qKey);
                Assert.IsFalse(map.HoldingAttack);
            }
            finally
            {
                for (int i=0;i<6;i++) PlayerPrefs.DeleteKey(prefix+"binding."+i);
                PlayerPrefs.Save();
            }
        }

        [Test]
        public void TypedCharactersFollowTheCurrentKeyboardForOneUpdate()
        {
            var keyboard=InputSystem.AddDevice<Keyboard>();
            foreach (char c in "Маг 7\r\b") InputSystem.QueueTextEvent(keyboard,c);
            InputSystem.Update();
            Assert.AreEqual("Маг 7",GameInput.Text);
            Assert.AreEqual("Маг 7",GameInput.Text,"Reading a second time must not consume input");
            InputSystem.Update();
            Assert.IsEmpty(GameInput.Text);
            InputSystem.RemoveDevice(keyboard);
            var replacement=InputSystem.AddDevice<Keyboard>();
            InputSystem.QueueTextEvent(replacement,'B');
            InputSystem.Update();
            Assert.AreEqual("B",GameInput.Text);
        }

        [Test]
        public void MouseUsesScreenPixelsAndNormalizesPlatformWheelUnits()
        {
            var mouse=InputSystem.AddDevice<Mouse>();
            var state=new MouseState {position=new Vector2(157,93),delta=new Vector2(12,-5),scroll=new Vector2(0,120)};
            InputSystem.QueueStateEvent(mouse,state.WithButton(MouseButton.Left));
            InputSystem.Update();
            Assert.AreEqual(state.position,GameInput.Position);
            Assert.AreEqual(state.delta,GameInput.Delta);
            Assert.IsTrue(GameInput.Pressed && GameInput.Holding);
            Assert.AreEqual(1,GameInput.Wheel);
            InputSystem.QueueStateEvent(mouse,new MouseState {scroll=new Vector2(0,-1)});
            InputSystem.Update();
            Assert.IsTrue(GameInput.Released);
            Assert.IsFalse(GameInput.Holding);
            Assert.AreEqual(-1,GameInput.Wheel);
            InputSystem.Update();
            Assert.AreEqual(0,GameInput.Wheel);
            Assert.AreEqual(Vector2.zero,GameInput.Delta);
        }

        [Test]
        public void SecondTouchCannotStealAMenuDrag()
        {
            InputSystem.AddDevice<Touchscreen>();
            var start=new Vector2(640,240);
            var move=new Vector2(70,-40);
            BeginTouch(8,start);
            Assert.IsTrue(GameInput.Pressed && GameInput.Holding);
            Assert.AreEqual(start,GameInput.Position);
            BeginTouch(9,new Vector2(110,80));
            Assert.AreEqual(2,GameInput.TouchCount);
            Assert.IsFalse(GameInput.Pressed);
            MoveTouch(8,start+move,move);
            Assert.AreEqual(start+move,GameInput.Position);
            Assert.AreEqual(move,GameInput.Delta);
            EndTouch(8,start+move);
            Assert.IsTrue(GameInput.Released);
            Assert.AreEqual(start+move,GameInput.Position);
            InputSystem.Update();
            Assert.AreEqual(1,GameInput.TouchCount);
            Assert.IsFalse(GameInput.Holding);
            EndTouch(9,new Vector2(110,80));
        }
    }
}
