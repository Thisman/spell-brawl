#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using MouseButton = UnityEngine.InputSystem.LowLevel.MouseButton;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace SpellBrawl.PlayTests
{
    public sealed class DraftChoiceTests : SceneInputTest
    {
        [UnityTest]
        public IEnumerator NewOffersRevealOnceAndClearFocusUnderAStationaryPointer()
        {
            if (Headless) Assert.Ignore("Requires UI Toolkit panel layout");
            RoomClient.Endpoint = "http://127.0.0.1:1/"+System.Guid.NewGuid().ToString("N");
            yield return Open("Main");
            var game = Camera.main.GetComponent<LocalGame>();
            game.SendMessage("StartRound");
            yield return TestScenes.WaitForScenes("Main","Preparation");
            yield return WaitForLayout("Preparation","choice1");
            var root = ScreenRoot("Preparation");
            var cards = root.Q("cards");
            var middle = cards.Q("choice1").Q<Button>();
            var bounds = middle.worldBound;
            var point = bounds.center * Read<LocalUi>(game,"ui").Scale;
            point.y = Screen.height - point.y;
            var room = Read<SoloSession>(game,"session").Room;
            var previous = Touchscreen.current;
            var touch = InputSystem.AddDevice<Touchscreen>();
            try
            {
                InputSystem.EnableDevice(touch);
                // Click the same slot repeatedly, then tap the ultimate there.
                for (int step=1; step<=4; step++)
                {
                    string selected = room.choices[1];
                    middle.Focus();
                    if (step<4)
                    {
                        InputSystem.QueueStateEvent(mouse,new MouseState {position=point}.WithButton(MouseButton.Left));
                        yield return null;
                        InputSystem.QueueStateEvent(mouse,new MouseState {position=point});
                    }
                    else
                    {
                        InputSystem.QueueStateEvent(touch,new TouchState {touchId=1,position=point,phase=TouchPhase.Began});
                        yield return null;
                        InputSystem.QueueStateEvent(touch,new TouchState {touchId=1,position=point,phase=TouchPhase.Ended});
                    }
                    var slot = root.Q("pick"+step);
                    for (int i=0; i<24 && !slot.ClassListContains("current"); ++i) yield return null;
                    Assert.AreEqual(step,room.step);
                    Assert.AreEqual(selected,room.picks[step-1]);
                    foreach (var button in cards.Query<Button>().ToList())
                    {
                        Assert.Less(button.style.opacity.value,1);
                        Assert.AreEqual(new Translate(0,16,0),button.Q(className:"spell-face").style.translate.value);
                    }
                    Assert.AreEqual(bounds,middle.worldBound);
                    Assert.AreSame(middle,middle.panel.Pick(bounds.center));
                    yield return new WaitForSecondsRealtime(.28f);
                    yield return null;
                    Assert.AreNotSame(middle,middle.focusController.focusedElement);
                    Assert.IsFalse(cards.ClassListContains("can-hover"));
                    Assert.AreEqual(cards.Q("choice0").Q("rim").resolvedStyle.backgroundColor,
                        middle.Q("rim").resolvedStyle.backgroundColor);
                    foreach (var button in cards.Query<Button>().ToList())
                    {
                        Assert.AreEqual(1,button.style.opacity.value);
                        Assert.AreEqual(new Translate(0,0,0),button.Q(className:"spell-face").style.translate.value);
                    }
                }
                InputSystem.QueueStateEvent(mouse,new MouseState {position=point+Vector2.right,delta=Vector2.right});
                yield return null;
                yield return null;
                Assert.IsTrue(cards.ClassListContains("can-hover"));
                Assert.AreEqual(4,room.step);
            }
            finally
            {
                InputSystem.RemoveDevice(touch);
                if (previous != null && previous.added) previous.MakeCurrent();
            }
        }
    }
}
#endif
