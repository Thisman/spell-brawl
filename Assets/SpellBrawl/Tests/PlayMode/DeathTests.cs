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

        IEnumerator ExpectResultsAtThreeSeconds(double decidedAt)
        {
            var results = ScreenRoot("Battle").Q("results");
            session.Update(decidedAt+2.99);
            yield return null;
            Assert.AreEqual("play",session.Room.phase);
            Assert.IsNull(Read<PlayerState[]>(game,"scores"));
            Assert.AreEqual(DisplayStyle.None,results.style.display.value);

            session.Update(decidedAt+3);
            Assert.AreEqual("results",session.Room.phase);
            yield return null;
            Assert.IsNotNull(Read<PlayerState[]>(game,"scores"));
            yield return null; // LateUpdate syncs the scoreboard after the game update.
            Assert.AreEqual(DisplayStyle.Flex,results.style.display.value);
        }

        [UnityTest]
        public IEnumerator DefeatWaitsThreeSecondsAfterTheDecidingSnapshot()
        {
            yield return StartBattle(10);
            var battle = session.Battle;
            foreach (var p in battle.players) if (p!=battle.players[1]) battle.Kill(p,null);
            double decidedAt = now+.1;
            session.Update(decidedAt);
            yield return null;
            Assert.AreEqual("play",session.Room.phase);
            Assert.AreEqual(battle.players[1].id,session.State.winner.id);
            Assert.IsNull(Read<PlayerState[]>(game,"scores"));
            yield return ExpectResultsAtThreeSeconds(decidedAt);
        }

        [UnityTest]
        public IEnumerator WinnerCanMoveAndCastUntilResultsAfterThreeSeconds()
        {
            yield return StartBattle(1);
            var battle = session.Battle;
            var players = battle.players;
            var last = Read<Dictionary<string,MageModel>>(world,"models")[players[1].id];
            for (int i=1;i<players.Length;++i) battle.Kill(players[i],players[0]);
            double decidedAt = now+.1;
            session.Update(decidedAt);
            yield return null;
            Assert.AreEqual("play",session.Room.phase);
            Assert.AreEqual("local",session.State.winner.id);
            Assert.IsTrue(last.gameObject.activeSelf);
            Assert.IsNull(Read<PlayerState[]>(game,"scores"));

            // Start moving and firing near the end of the three-second window.
            // Inspect the snapshots before LocalGame blends positions for display.
            session.Update(decidedAt+2.7);
            double startX = players[0].x;
            var first = session.State;
            session.Input(new MatchInput {x=1, az=-1, d=14, cast=0});
            session.Update(decidedAt+2.8);
            var moving = Read<MatchState>(game,"frame");
            Assert.AreNotSame(first,moving);
            Assert.AreEqual(first.time,moving.time);
            Assert.Greater(players[0].x,startX);
            Assert.Greater(moving.players[0].x,startX);
            Assert.AreEqual(1,moving.shots.Length);
            Assert.AreEqual("local",moving.shots[0].owner);
            Assert.AreEqual("bolt",moving.shots[0].spell);
            session.Update(decidedAt+2.9);
            var next = Read<MatchState>(game,"frame");
            Assert.AreEqual(moving.time,next.time);
            Assert.AreEqual(1,next.shots.Length);
            Assert.AreEqual(moving.shots[0].id,next.shots[0].id);
            Assert.Less(next.shots[0].z,moving.shots[0].z);
            yield return ExpectResultsAtThreeSeconds(decidedAt);
            Assert.AreEqual("local",session.State.winner.id);
        }

        [UnityTest]
        public IEnumerator ZeroDeathDurationStillWaitsThreeSecondsForResults()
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
            double decidedAt = now+.2;
            session.Update(decidedAt);
            yield return null;
            Assert.AreEqual("play",session.Room.phase);
            Assert.IsEmpty(session.State.winner.id ?? "");
            Assert.IsNull(Read<PlayerState[]>(game,"scores"));
            yield return ExpectResultsAtThreeSeconds(decidedAt);
        }
    }
}
#endif
