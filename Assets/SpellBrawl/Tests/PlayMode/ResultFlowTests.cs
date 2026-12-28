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
            yield return TestScenes.WaitForScenes("Main","Battle");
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
            game.SendMessage("StartRound");
            yield return TestScenes.WaitForScenes("Main","Preparation");
            var first = Read<SoloSession>(game,"session");
            yield return FinishRound(game,first);
            var panel = ScreenRoot("Battle").Q("score-panel");
            Assert.IsNotNull(panel);
            Assert.IsTrue(panel.Q("score0").ClassListContains("mine"));
            Assert.AreEqual("9",panel.Q("score0").Q<Label>("kos").text);
            Assert.AreEqual(DisplayStyle.None,panel.Q("waiting").style.display.value);
            Submit(panel,"again");
            yield return TestScenes.WaitForScenes("Main","Preparation");
            Assert.IsNull(panel.panel);
            var second = Read<SoloSession>(game,"session");
            Assert.AreNotSame(first,second);
            Assert.AreEqual("draft",second.Room.phase);
            Assert.IsNull(Read<PlayerState[]>(game,"scores"));
            yield return FinishRound(game,second);
            var rematch = ScreenRoot("Battle").Q("score-panel");
            Assert.AreNotSame(panel,rematch);
            Submit(rematch,"home");
            yield return TestScenes.WaitForScenes("Main");
            Assert.IsNull(rematch.panel);
            Assert.IsNull(Read<SoloSession>(game,"session"));
            Assert.IsNull(Read<PlayerState[]>(game,"scores"));
            Assert.IsNull(Read<MatchState>(game,"frame"));
        }
    }
}
#endif
