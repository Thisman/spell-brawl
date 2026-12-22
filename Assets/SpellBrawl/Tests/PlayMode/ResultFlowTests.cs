#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace SpellBrawl.PlayTests
{
    public sealed class ResultFlowTests : SceneInputTest
    {
        static IEnumerator FinishRound(LocalGame game, SoloSession session)
        {
            double now = Time.realtimeSinceStartupAsDouble;
            for (int i = 0; i < DraftRules.PickCount; ++i)
                session.Pick(i,session.Room.choices[0],now);
            session.Update(now+4);
            var battle = session.Battle;
            for (int i = 1; i < battle.players.Length; ++i)
                battle.Kill(battle.players[i],battle.players[0]);
            session.Update(now+4.1);
            yield return null;
            yield return null;
            var scores = Read<PlayerState[]>(game,"scores");
            Assert.IsNotNull(scores);
            Assert.AreEqual("local",scores[0].id);
            Assert.AreEqual(9,scores[0].kills);
        }

        static void Submit(VisualElement panel, string name)
        {
            var button = panel.Q(name).Q<Button>();
            Assert.IsTrue(button.enabledInHierarchy);
            Assert.IsNotNull(button.userData);
            button.Focus();
            using var submit = NavigationSubmitEvent.GetPooled();
            submit.target = button;
            button.SendEvent(submit);
        }

        [UnityTest]
        public IEnumerator QuickPlayCanRestartAndThenLeaveUsingTheScoreboard()
        {
            RoomClient.Endpoint = "http://127.0.0.1:1/"+System.Guid.NewGuid().ToString("N");
            yield return Open("Main");
            var game = Camera.main.GetComponent<LocalGame>();
            VisualElement panel = null;
            for (int i=0; i<120 && panel==null; ++i)
            {
                yield return null;
                foreach (var doc in Object.FindObjectsByType<UIDocument>())
                    if (doc.name == "Battle") panel = doc.rootVisualElement.Q("score-panel");
            }
            Assert.IsNotNull(panel);
            game.SendMessage("StartRound");
            var first = Read<SoloSession>(game,"session");
            yield return FinishRound(game,first);
            Assert.IsTrue(panel.Q("score0").ClassListContains("mine"));
            Assert.AreEqual("9",panel.Q("score0").Q<Label>("kos").text);
            Assert.AreEqual(DisplayStyle.None,panel.Q("waiting").style.display.value);
            Submit(panel,"again");
            yield return null;
            var second = Read<SoloSession>(game,"session");
            Assert.AreNotSame(first,second);
            Assert.AreEqual("draft",second.Room.phase);
            Assert.IsNull(Read<PlayerState[]>(game,"scores"));
            yield return FinishRound(game,second);
            Submit(panel,"home");
            yield return null;
            Assert.IsNull(Read<SoloSession>(game,"session"));
            Assert.IsNull(Read<PlayerState[]>(game,"scores"));
            Assert.IsNull(Read<MatchState>(game,"frame"));
        }
    }
}
#endif
