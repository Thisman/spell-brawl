#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using MouseButton = UnityEngine.InputSystem.LowLevel.MouseButton;

namespace SpellBrawl.PlayTests
{
    public sealed class DeathTests : SceneInputTest
    {
        MageAnimationSettings shared, animation;
        WorldView world;
        LocalGame game;
        SoloSession session;
        double now;

        [SetUp]
        public void BeforeRound()
        {
            RoomClient.Endpoint = "http://127.0.0.1:1/"+System.Guid.NewGuid().ToString("N");
        }

        [TearDown]
        public void ReleaseAnimation()
        {
            if (world != null) world.MageAnimation = shared;
            if (animation) Object.Destroy(animation);
        }

        IEnumerator StartBattle(float seconds)
        {
            yield return Open("Main");
            game = Camera.main.GetComponent<LocalGame>();
            game.SendMessage("StartRound");
            session = Read<SoloSession>(game,"session");
            for (int i=0;i<7;++i) session.Pick(i,session.Room.choices[0],Time.realtimeSinceStartupAsDouble);
            // Advance past countdown. Drive snapshots manually while the
            // independent client-side animation runs on real frame time.
            now = Time.realtimeSinceStartupAsDouble+10;
            session.Update(now);
            // The synthetic first snapshot can arrive before the additive
            // Battle scene. Wait for its actual binding, not a fixed frame.
            for (int i=0;i<180 && !Read<WorldView>(game,"world");++i) yield return null;
            world = Read<WorldView>(game,"world");
            Assert.IsTrue(world && world.gameObject.activeInHierarchy,"Battle did not bind the pending snapshot");
            shared = Resources.Load<MageAnimationSettings>(nameof(MageAnimationSettings));
            Assert.AreSame(shared,world.MageAnimation);
            // Exercise the serialized field without modifying the designer's asset.
            animation = Object.Instantiate(world.MageAnimation);
            using (var inspector = new UnityEditor.SerializedObject(animation))
            {
                inspector.FindProperty("deathDuration").floatValue = seconds;
                inspector.ApplyModifiedPropertiesWithoutUndo();
            }
            world.MageAnimation = animation;
            yield return null;
        }

        [UnityTest]
        public IEnumerator BothDeathsKeepTheirModelsButOnlyLocalDeathDelaysSpectating()
        {
            yield return StartBattle(2);
            var battle = session.Battle;
            var players = battle.players;
            var models = Read<Dictionary<string,MageModel>>(world,"models");
            var mage = models[players[0].id];
            var other = models[players[1].id];
            battle.Kill(players[1],players[0]);
            session.Update(now+=.1);
            yield return null;
            float otherDeadline = Time.realtimeSinceStartup + animation.DeathDuration + .5f;
            Assert.IsTrue(other.gameObject.activeSelf);
            Assert.IsTrue(other.transform.Find("Body").gameObject.activeSelf);
            var otherActor = other.GetComponentInChildren<MageCharacter>();
            Assert.IsNotNull(otherActor);
            Assert.AreSame(other.body,otherActor.transform.parent);
            Assert.IsTrue(otherActor.surface.enabled);
            Assert.AreEqual(0,Read<float>(game,"deathDuration"));

            players[0].y = 2;
            battle.Kill(players[0],null);
            session.Update(now+=.1);
            InputSystem.QueueStateEvent(mouse,new MouseState().WithButton(MouseButton.Left));
            yield return null;
            InputSystem.QueueStateEvent(mouse,new MouseState());
            yield return new WaitForSecondsRealtime(1.05f);
            Assert.AreEqual(0,Read<int>(game,"watch"));
            Assert.IsTrue(mage.gameObject.activeSelf);
            Assert.IsTrue(mage.body.gameObject.activeSelf);
            Assert.IsNotNull(mage.GetComponentInChildren<SkinnedMeshRenderer>());
            Assert.AreEqual(0,mage.body.position.y,.1f);
            Assert.AreEqual(2,mage.transform.position.y,.001f);
            Assert.AreEqual(2,players[0].y);
            battle.Kill(players[2],null);
            session.Update(now+=.1);
            yield return new WaitForSecondsRealtime(1.05f);
            Assert.IsFalse(mage.gameObject.activeSelf);
            Assert.AreEqual(3,Read<int>(game,"watch"));
            Assert.AreEqual("7 / 10",ScreenRoot("Battle").Q<Label>("survivors").text);
            while (other.gameObject.activeSelf && Time.realtimeSinceStartup < otherDeadline)
                yield return null;
            Assert.IsFalse(other.gameObject.activeSelf);
        }

        [UnityTest]
        public IEnumerator LastDeathFinishesBeforeResultsEvenWithoutAnotherSnapshot()
        {
            yield return StartBattle(1);
            var battle = session.Battle;
            foreach (var p in battle.players) if (p!=battle.players[1]) battle.Kill(p,null);
            session.Update(now+.1);
            yield return null;
            Assert.AreEqual("results",session.Room.phase);
            Assert.IsNull(Read<PlayerState[]>(game,"scores"));
            yield return new WaitForSecondsRealtime(1.05f);
            Assert.IsNotNull(Read<PlayerState[]>(game,"scores"));
        }

        [UnityTest]
        public IEnumerator VictoryWaitsForTheLastOpponentToDisappear()
        {
            yield return StartBattle(1);
            var battle = session.Battle;
            var players = battle.players;
            var last = Read<Dictionary<string,MageModel>>(world,"models")[players[1].id];
            for (int i=1;i<players.Length;++i) battle.Kill(players[i],players[0]);
            session.Update(now+.1);
            yield return null;
            Assert.AreEqual("results",session.Room.phase);
            Assert.AreEqual("local",session.State.winner.id);
            Assert.IsTrue(last.gameObject.activeSelf);
            Assert.IsNull(Read<PlayerState[]>(game,"scores"));
            var results = ScreenRoot("Battle").Q("results");
            float deadline = Time.realtimeSinceStartup+2;
            while (last.gameObject.activeSelf && Time.realtimeSinceStartup<deadline)
            {
                Assert.AreEqual(DisplayStyle.None,results.style.display.value);
                yield return null;
            }
            Assert.IsFalse(last.gameObject.activeSelf);
            Assert.IsNotNull(Read<PlayerState[]>(game,"scores"));
            yield return null;
            Assert.AreEqual(DisplayStyle.Flex,results.style.display.value);
        }

        [UnityTest]
        public IEnumerator ZeroDelaySwitchesOnTheFirstFrame()
        {
            yield return StartBattle(0);
            var players = session.Battle.players;
            var models = Read<Dictionary<string,MageModel>>(world,"models");
            session.Battle.Kill(players[1],null);
            session.Battle.Kill(players[0],null);
            session.Update(now+.1);
            yield return null;
            Assert.Greater(Read<int>(game,"watch"),0);
            Assert.IsFalse(models[players[0].id].gameObject.activeSelf);
            Assert.IsFalse(models[players[1].id].gameObject.activeSelf);
            foreach (var p in players) if (p.alive) session.Battle.Kill(p,null);
            session.Update(now+.2);
            yield return null;
            Assert.AreEqual("results",session.Room.phase);
            Assert.IsEmpty(session.State.winner.id ?? "");
            Assert.IsNotNull(Read<PlayerState[]>(game,"scores"));
        }
    }
}
#endif
