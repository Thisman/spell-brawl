using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace SpellBrawl.Tests
{
    public sealed class GhostFormTests
    {
        static Match Line(string spell, bool withExtraTarget=false)
        {
            var players = new[]
            {
                new Player { id="caster", picks=new[] {spell} },
                new Player { id="ghost", picks=new[] {"veil", "mirror", "sanctuary"} },
                new Player { id="target" },
            };
            if (withExtraTarget) players=players.Append(new Player {id="last"}).ToArray();
            var match = new Match(players,random:() => .5);
            for (int i=0; i<players.Length; ++i)
            {
                match.players[i].x = i*4;
                match.players[i].z = 0;
            }
            return match;
        }

        static void Use(Match match, int player, int slot)
            => match.Cast(match.players[player],slot,new MatchInput { ax=1, d=22 });

        static void Advance(Match match, int steps)
        {
            for (int i=0; i<steps; ++i) match.Step();
        }

        [TestCase(false)]
        [TestCase(true)]
        public void AimLocksBehindTheGhostAndKeepsTheFullFireballRange(bool predicted)
        {
            var match = Line("fireball");
            Use(match,1,1);
            var frame = match.Snapshot();
            if (predicted)
            {
                var client = new Prediction("caster");
                client.Accept(Checkpoint.Encode(match),0,0);
                frame = client.Render(0,Match.Tick);
            }
            var camera = new GameObject("Aim test").AddComponent<Camera>();
            try
            {
                camera.pixelRect = new Rect(0,0,800,400);
                camera.transform.SetPositionAndRotation(new Vector3(-6,2,0),Quaternion.LookRotation(Vector3.right));
                // Both players project onto this cursor, with the ghost in front.
                Vector3 cursor = camera.WorldToScreenPoint(new Vector3(4,1.3f,0));
                var aim = new MatchInput();
                LocalGame.Aim(camera,frame,frame.players[0],cursor,aim,out bool locked);
                Assert.IsTrue(locked);
                Assert.AreEqual(8,aim.d,.001);
                match.Cast(match.players[0],1,aim);
                Advance(match,15);
                Assert.AreEqual(120,match.players[1].hp);
                Assert.AreEqual(102,match.players[2].hp);

                frame.players[2].alive = false;
                LocalGame.Aim(camera,frame,frame.players[0],cursor,aim,out locked);
                Assert.IsFalse(locked);
            }
            finally { Object.DestroyImmediate(camera.gameObject); }
        }

        [Test]
        public void SpellDemoShowsTwoProjectilesPassingThroughTheGhostAndHittingTheNextMage()
        {
            var demo = new SpellDemo(Cards.IndexOf("veil"));
            while (demo.Steps < 63) demo.Step();
            var match = demo.match;
            Assert.IsTrue(match.Active(match.players[0],"phase"));
            Assert.AreEqual(120,match.players[0].hp);
            CollectionAssert.AreEqual(new[] {"fireball","bolt"},
                match.events.Where(e=>e.kind=="hit" && e.target=="p2").Select(e=>e.spell));
        }

        [TestCase("bolt")]
        [TestCase("scatter")]
        [TestCase("swarm")]
        [TestCase("frost")]
        [TestCase("dart")]
        [TestCase("hook")]
        [TestCase("recoil")]
        [TestCase("fireball")]
        [TestCase("boomerang")]
        [TestCase("ricochet")]
        [TestCase("rock")]
        [TestCase("ray")]
        [TestCase("solar")]
        [TestCase("dash")]
        [TestCase("chain")]
        public void AttackReachesTheNextEnemyThroughGhostFormAndMirror(string spell)
        {
            var match = Line(spell);
            var ghost = match.players[1];
            var target = match.players[2];
            Use(match,1,1);
            Use(match,1,2);
            Use(match,0,spell=="bolt" ? 0 : 1);
            var shots = match.shots.ToArray();
            Advance(match,22);

            Assert.AreEqual(ghost.maxHp,ghost.hp);
            Assert.AreEqual(4,ghost.x);
            Assert.IsNull(ghost.poison);
            Assert.IsFalse(match.Active(ghost,"root") || match.Active(ghost,"slow"));
            Assert.IsFalse(match.events.Any(e => e.target==ghost.id || (e.spell=="mirror" && e.kind=="burst")));
            Assert.IsTrue(shots.All(s => s.owner==match.players[0] && !s.hits.ContainsKey(ghost)));
            Assert.IsTrue(match.events.Any(e => e.kind=="hit" && e.target==target.id && e.spell==spell));
            Assert.Less(target.hp,target.maxHp);
        }

        [TestCase("tether")]
        [TestCase("swap")]
        [TestCase("anvil")]
        [TestCase("sheep")]
        public void TargetedSpellsSelectThePlayerBehindTheGhost(string spell)
        {
            var match = Line(spell);
            Use(match,1,1);
            Use(match,0,1);
            if (spell is "tether" or "anvil") Assert.AreSame(match.players[2],match.zones.Single().target);
            else if (spell=="sheep") Assert.IsTrue(match.Snapshot().players[2].sheep);
            else Assert.AreEqual(8,match.players[0].x);
            Assert.AreEqual(4,match.players[1].x);
        }

        [Test]
        public void ChainSkipsTheNearestGhostOnSubsequentJumps()
        {
            var match = Line("chain",withExtraTarget:true);
            match.players[2].x=match.players[3].x=3;
            match.players[3].z=6;
            Use(match,1,1);
            Use(match,0,1);
            CollectionAssert.AreEqual(new[] {"target","last"},
                match.events.Where(e=>e.kind=="hit").Select(e=>e.target));
            Assert.AreEqual(2,match.events.Count(e=>e.kind=="beam"));
        }

        [Test]
        public void SwarmDoesNotSteerTowardsAnOffAxisGhost()
        {
            var match = Line("swarm");
            match.players[1].z=1;
            Use(match,1,1);
            Use(match,0,1);
            var middle = match.shots.Single(s=>s.vz==0);
            match.Step();
            Assert.AreEqual(0,middle.vz);
        }

        [Test]
        public void ReturningBoomerangPassesThroughMirrorWithoutChangingOwner()
        {
            var match = Line("boomerang");
            match.players[1].z=match.players[2].z=6;
            Use(match,0,1);
            Advance(match,28);
            var shot = match.shots.Single();
            Assert.IsTrue(shot.returning);
            match.players[1].z=match.players[2].z=0;
            match.players[1].x=12;
            Use(match,1,2);
            Use(match,1,1);
            Advance(match,18);
            Assert.AreSame(match.players[0],shot.owner);
            Assert.IsFalse(shot.hits.ContainsKey(match.players[1]));
            Assert.IsTrue(shot.hits.ContainsKey(match.players[2]));
        }

        [Test]
        public void SanctuaryKeepsReflectingOnceGhostFormEndsEvenAfterRestore()
        {
            var match = Line("bolt");
            match.players[2].x=10; // Beyond the five-metre Sanctuary radius.
            Use(match,1,3);
            Use(match,1,2);
            Use(match,1,1);
            Use(match,0,0);
            Advance(match,2);
            match = Checkpoint.Decode(Checkpoint.Encode(match));
            Advance(match,51);
            Assert.AreEqual(114,match.players[2].hp);
            Assert.AreEqual(120,match.players[0].hp);
            Assert.IsTrue(match.Active(match.players[1],"phase"));
            Assert.IsTrue(match.Snapshot().players[1].veil);
            match.Step();
            Assert.IsFalse(match.Active(match.players[1],"phase"));
            var protectedPlayer = match.Snapshot().players[1];
            Assert.IsTrue(protectedPlayer.phase);
            Assert.IsFalse(protectedPlayer.veil);
            Use(match,0,0);
            Advance(match,16);
            Assert.AreEqual(114,match.players[0].hp);
            Assert.AreEqual(120,match.players[1].hp);
        }

        [Test]
        public void MineWaitsUntilTheGhostIsTangible()
        {
            var match = Line("mine");
            Use(match,1,1);
            match.AddZone(match.players[0],"mine","mine",match.players[1],1.6,18);
            Advance(match,53);
            Assert.AreEqual(1,match.zones.Count);
            Assert.AreEqual(120,match.players[1].hp);
            match.Step();
            Assert.IsEmpty(match.zones);
            Assert.AreEqual(98,match.players[1].hp);
        }
    }
}
