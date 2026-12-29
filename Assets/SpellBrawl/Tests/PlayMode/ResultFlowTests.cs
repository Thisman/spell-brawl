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
            // Remove equipment modifiers. A defeated mage deals more damage
            // than the winner, but ties all the other eliminated mages on KOs.
            var players = battle.players;
            players[0].picks = players[1].picks = players[2].picks = System.Array.Empty<string>();
            battle.Hit(players[0],players[1],"bolt",6.7);
            battle.Hit(players[2],players[1],"bolt",11.3);
            for (int i = 1; i < battle.players.Length; ++i)
                battle.Kill(battle.players[i],battle.players[0]);
            double decidedAt = now+4.1;
            session.Update(decidedAt);
            Assert.AreEqual("local",session.State.winner.id);
            Assert.AreEqual("play",session.Room.phase);
            yield return TestScenes.WaitForScenes("Main","Battle");
            var results = ScreenRoot("Battle").Q("results");
            session.Update(decidedAt+2.99);
            yield return null;
            Assert.AreEqual("play",session.Room.phase);
            Assert.IsNull(Read<PlayerState[]>(game,"scores"));
            Assert.AreEqual(DisplayStyle.None,results.style.display.value);
            session.Update(decidedAt+3);
            Assert.AreEqual("results",session.Room.phase);
            yield return null;
            yield return null; // Allow LateUpdate to show and populate the new panel.
            Assert.AreEqual(DisplayStyle.Flex,results.style.display.value);
            var scores = Read<PlayerState[]>(game,"scores");
            Assert.IsNotNull(scores);
            Assert.AreEqual("local",scores[0].id);
            Assert.AreEqual(9,scores[0].kills);
            Assert.AreEqual(players[2].id,scores[1].id);
            var panel = ScreenRoot("Battle").Q("score-panel");
            Assert.AreEqual("7",panel.Q("score0").Q<Label>("damage").text);
            Assert.AreEqual("11",panel.Q("score1").Q<Label>("damage").text);
            Assert.AreEqual("0",panel.Q("score2").Q<Label>("damage").text);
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
