using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpellBrawl.Tests
{
    public sealed class SpellVisualTests
    {
        Camera camera;
        SpellView effects;

        [SetUp]
        public void SetUp()
        {
            camera = new GameObject("Spell preview").AddComponent<Camera>();
            effects = VisualPrefabTests.SpellInstance(camera);
        }

        [TearDown]
        public void TearDown()
        {
            if (effects) Object.DestroyImmediate(effects.gameObject);
            if (camera) Object.DestroyImmediate(camera.gameObject);
        }

        MeshRenderer Batch(string name) => effects.transform.Find(name).GetComponent<MeshRenderer>();

        static Match Preview(string spell, int steps = 25)
        {
            var demo = new SpellDemo(Cards.IndexOf(spell));
            while (demo.Steps < steps) demo.Step();
            return demo.match;
        }

        List<Vector4> Conditions(PlayerState player, float dt=0)
        {
            effects.Tick(dt,new MatchState { players=new[]{player} });
            var renderer = Batch("Conditions");
            var pieces = new List<Vector4>();
            if (!renderer.enabled) return pieces;
            var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
            mesh.GetUVs(1,pieces);
            int count = (int)mesh.GetIndexCount(0)/6*4;
            pieces.RemoveRange(count,pieces.Count-count);
            return pieces;
        }

        static StatusSprites.Piece PieceAt(Vector4 uv) =>
            (StatusSprites.Piece)(int)(uv.x+uv.y*StatusSprites.Columns);

        static bool Has(List<Vector4> pieces, StatusSprites.Piece piece) =>
            pieces.Any(uv => PieceAt(uv)==piece);

        [TestCase("mute",1,"Silence")]
        [TestCase("rootfield",1,"Briar")]
        [TestCase("blizzard",1,"Snow")]
        [TestCase("ice",1,null)]
        [TestCase("frost",1,"Snow")]
        [TestCase("shuffle",1,null)]
        [TestCase("dart",1,null)]
        [TestCase("boomerang",1,null)]
        [TestCase("vortex",2,"Pull")]
        [TestCase("blackhole",2,"Pull")]
        [TestCase("tether",1,"Pull")]
        public void WorldEffectsFollowTheAffectedMage(string spell, int seat, string piece)
        {
            var match = Checkpoint.Decode(Checkpoint.Encode(Preview(spell)));
            var parts = Conditions(match.Snapshot().players[seat]);
            if (piece == null) Assert.IsEmpty(parts);
            else Assert.IsTrue(Has(parts,System.Enum.Parse<StatusSprites.Piece>(piece)));
            if (spell=="shuffle" || spell=="dart")
            {
                var sprites = Batch("Sprites");
                Assert.IsTrue(sprites.enabled);
                Assert.AreEqual(6,sprites.GetComponent<MeshFilter>().sharedMesh.GetIndexCount(0));
            }
        }

        [Test]
        public void RootsOutlastTheHookWhenTheTargetIsAlsoSnared()
        {
            var match = Checkpoint.Decode(Checkpoint.Encode(Preview("hook",19)));
            var parts = Conditions(match.Snapshot().players[1]);
            Assert.IsTrue(Has(parts,StatusSprites.Piece.Briar));
            Assert.IsTrue(Has(parts,StatusSprites.Piece.Pull));
            match.Buff(match.players[1],"root",1.7);
            for (int i=0; i<16; i++) match.Step();
            parts = Conditions(match.Snapshot().players[1],.15f);
            Assert.IsTrue(Has(parts,StatusSprites.Piece.Leaf));
            Assert.IsFalse(Has(parts,StatusSprites.Piece.Pull));
        }

        [TestCase(false,2)]
        [TestCase(true,4)]
        public void OneBreakingSwordAndTheSilenceIconStayAboveTheHat(bool rage, float height)
        {
            var mage = new PlayerState { y=2, disarmed=true, silence=true, rage=rage };
            for (int frame=0; frame<6; ++frame)
            {
                var parts = Conditions(mage,.15f);
                var vertices = Batch("Conditions").GetComponent<MeshFilter>().sharedMesh.vertices;
                var centers = Enumerable.Range(0,parts.Count/4).Select(i => i*4).ToList();
                foreach (var piece in new[] { StatusSprites.Piece.Hilt, StatusSprites.Piece.Blade, StatusSprites.Piece.Silence })
                {
                    int index = centers.Single(i => PieceAt(parts[i])==piece);
                    Assert.That(vertices[index].y,Is.InRange((float)mage.y+height,WorldView.LabelPosition(mage).y),piece.ToString());
                }
            }
        }

        [Test]
        public void FullFreezeUsesOnlySnowAtTheFeetAndFallingFlakes()
        {
            var parts = Conditions(new PlayerState { frozen=true, freeze=1 },.15f);
            CollectionAssert.AreEquivalent(new[] { StatusSprites.Piece.Snow, StatusSprites.Piece.Flake, StatusSprites.Piece.Glint },
                parts.Select(PieceAt).Distinct());
        }

        [Test]
        public void OverlappingEffectsExpireIndependently()
        {
            var match = Preview("blizzard");
            var target = match.players[1];
            match.Buff(target,"silence",3);
            match.Buff(target,"slow",1);
            match.Buff(target,"disarm",1);
            var parts = Conditions(match.Snapshot().players[1]);
            Assert.IsTrue(Has(parts,StatusSprites.Piece.Blade));
            Assert.IsTrue(Has(parts,StatusSprites.Piece.Silence));
            Assert.IsTrue(Has(parts,StatusSprites.Piece.Snow));
            for (int i=0; i<32; i++) match.Step();
            parts = Conditions(match.Snapshot().players[1]);
            Assert.IsFalse(Has(parts,StatusSprites.Piece.Blade));
            Assert.IsTrue(Has(parts,StatusSprites.Piece.Snow));
            match.Teleport(target,new Point(16,0),"blink");
            parts = Conditions(match.Snapshot().players[1]);
            Assert.IsFalse(Has(parts,StatusSprites.Piece.Snow));
            Assert.IsTrue(Has(parts,StatusSprites.Piece.Silence));
            target.alive = false;
            Assert.IsEmpty(Conditions(match.Snapshot().players[1]));
        }

        [Test]
        public void ArrowTurnsWithTheCameraAndVanishesWhenForcesCancel()
        {
            var p = new PlayerState { pulled=true, pullX=1 };
            camera.transform.position = new Vector3(0,1,-6);
            Assert.AreEqual(0,Conditions(p)[0].w,.001);
            camera.transform.SetPositionAndRotation(new Vector3(0,1,6),Quaternion.Euler(0,180,0));
            Assert.AreEqual(Mathf.PI,Mathf.Abs(Conditions(p)[0].w),.001);
            p.pullX=0;
            Assert.IsEmpty(Conditions(p));
        }

        [TestCase("juggernaut","#ff3745")]
        [TestCase("sanctuary",null)]
        [TestCase("aegis","#65ffa1")]
        public void ShieldTintMatchesProtection(string spell, string tint)
        {
            var frame = Preview(spell,15).Snapshot();
            var player = frame.players[0];
            var expected = LocalUi.Hex(tint ?? frame.zones.Single().color).linear;
            effects.Tick(0,new MatchState {players = new[] {player}});
            var sprites = Batch("Sprites");
            Assert.IsTrue(sprites.enabled);
            var color = sprites.GetComponent<MeshFilter>().sharedMesh.colors[0];
            Assert.AreEqual(expected.r,color.r,.001);
            Assert.AreEqual(expected.g,color.g,.001);
            Assert.AreEqual(expected.b,color.b,.001);
        }

        [Test]
        public void BerserkOutlastsABrokenShieldWithoutAnExtraSprite()
        {
            var match = Preview("juggernaut",15);
            match.Hit(match.players[1],match.players[0],"ray",35);
            var player = match.Snapshot().players[0];
            Assert.IsTrue(player.rage);
            Assert.IsEmpty(Conditions(player));
            Assert.IsFalse(Batch("Sprites").enabled);
        }

        [TestCase("rush")]
        [TestCase("plume")]
        [TestCase("veil")]
        public void ModelEffectsHaveNoWindRibbonsOrShieldBubble(string id)
        {
            var p = Preview(id,22).Snapshot().players[0];
            Assert.IsTrue(p.boost || p.haste || p.veil);
            Assert.IsEmpty(Conditions(p));
            Assert.IsFalse(Batch("Ribbons").enabled);
            Assert.IsFalse(Batch("Sprites").enabled);
        }

        // World spell passes across 220 ticks at 30 Hz. The character effects
        // use their own mesh and are checked by the tests above.
        [TestCase("bolt", 8, 0, 34, 167)]
        [TestCase("dash", 0, 21, 80, 99)]
        [TestCase("blink", 0, 0, 38, 308)]
        [TestCase("rewind", 119, 0, 38, 546)]
        [TestCase("leap", 17, 0, 59, 639)]
        [TestCase("rush", 0, 0, 6, 36)]
        [TestCase("veil", 0, 0, 6, 36)]
        [TestCase("recoil", 6, 12, 36, 231)]
        [TestCase("hook", 5, 27, 34, 270)]
        [TestCase("swap", 0, 0, 70, 580)]
        [TestCase("tether", 0, 149, 6, 1273)]
        [TestCase("repulse", 17, 0, 41, 405)]
        [TestCase("vortex", 89, 0, 95, 2350)]
        [TestCase("rootfield", 17, 0, 59, 468)]
        [TestCase("mute", 17, 0, 23, 342)]
        [TestCase("fireball", 28, 0, 79, 748)]
        [TestCase("scatter", 88, 0, 236, 1369)]
        [TestCase("ray", 0, 21, 206, 153)]
        [TestCase("chain", 0, 224, 58, 1191)]
        [TestCase("boomerang", 53, 106, 148, 851)]
        [TestCase("rock", 70, 0, 94, 293)]
        [TestCase("frost", 8, 16, 48, 231)]
        [TestCase("dart", 6, 12, 268, 989)]
        [TestCase("ricochet", 177, 0, 465, 3849)]
        [TestCase("ice", 440, 3960, 6, 1356)]
        [TestCase("geyser", 184, 0, 810, 3399)]
        [TestCase("mine", 21, 0, 63, 669)]
        [TestCase("bomb", 162, 47, 157, 763)]
        [TestCase("trail", 1080, 0, 4326, 15153)]
        [TestCase("portal", 836, 0, 456, 3025)]
        [TestCase("aegis", 0, 0, 6, 186)]
        [TestCase("heal", 149, 0, 6, 961)]
        [TestCase("mirror", 0, 0, 6, 186)]
        [TestCase("blackhole", 760, 0, 68, 8797)]
        [TestCase("meteor", 570, 400, 2253, 11291)]
        [TestCase("swarm", 135, 675, 438, 2358)]
        [TestCase("tempest", 614, 0, 638, 4045)]
        [TestCase("quake", 411, 0, 231, 2529)]
        [TestCase("sanctuary", 358, 0, 6, 397)]
        [TestCase("juggernaut", 0, 0, 6, 246)]
        [TestCase("solar", 0, 21, 224, 270)]
        [TestCase("shuffle", 0, 0, 102, 972)]
        [TestCase("blizzard", 440, 3960, 42, 1590)]
        public void CastMatchesReferencePasses(string spell,int decals,int ribbons,int halos,int sprites)
        {
            var picks = new[] {spell,"chain","ray","meteor"};
            var players = new[] {"a","b","c"}.Select(id=>new Player {id=id,name=id,picks=picks}).ToArray();
            var match = new Match(players);
            match.players[0].z=10;
            match.players[1].x=0;
            match.players[1].z=3;
            match.players[2].x=2;
            match.players[2].z=5;
            match.Input("a",new MatchInput {cast=spell=="bolt" ? 0 : 1,az=-1,d=7});

            var passes = new[] {"Decals","Ribbons","Halos","Sprites"}.Select(Batch).ToArray();
            var meshes = passes.Select(r=>r.GetComponent<MeshFilter>().sharedMesh).ToArray();
            var totals = new int[passes.Length];
            for (int i=0;i<220;i++)
            {
                match.Step();
                var frame = match.Snapshot();
                effects.Push(frame.events);
                effects.Tick((float)Match.Tick,frame);
                for (int pass=0;pass<passes.Length;pass++)
                    if (passes[pass].enabled) totals[pass]+=(int)meshes[pass].GetIndexCount(0)/6;
            }
            CollectionAssert.AreEqual(new[] {decals,ribbons,halos,sprites},totals,spell);
        }

        [TestCase("meteor")]
        [TestCase("ricochet")]
        [TestCase("juggernaut")]
        [TestCase("plume")]
        public void GalleryReplayWaitsUntilShotsAndScorchHaveFinished(string spell)
        {
            var demo = new SpellDemo(Cards.IndexOf(spell));
            while (demo.Steps<demo.length*30)
            {
                demo.Step();
                var frame=demo.match.Snapshot();
                effects.Push(frame.events);
                effects.Tick((float)Match.Tick,frame);
            }
            Assert.IsEmpty(demo.match.shots);
            Assert.IsFalse(Batch("Decals").enabled);
            Assert.IsFalse(Batch("Sprites").enabled);
        }

        [Test]
        public void ReticleLeavesAllSpellDecalSlotsAvailable()
        {
            var state = new MatchState {
                map="arena",radius=24,players=new PlayerState[0],
                shots=Enumerable.Range(1,257).Select(i=>new ShotState { id=i,kind="bolt",r=.26,vz=23 }).ToArray()
            };
            var mesh=Batch("Decals").GetComponent<MeshFilter>().sharedMesh;
            effects.Reticle(true,Vector3.zero,false);
            effects.Tick(.02f,state);
            Assert.AreEqual((256+3)*6,mesh.GetIndexCount(0));
            effects.Reticle(false,Vector3.zero,false);
            effects.Tick(.02f,state);
            Assert.AreEqual(256*6,mesh.GetIndexCount(0));
        }

        [Test]
        public void OnlyHalosUseAdditiveBlending()
        {
            foreach (string pass in new[] {"Decals","Ribbons","Halos","Sprites"})
            {
                var material=Batch(pass).sharedMaterial;
                bool additive=pass=="Halos";
                Assert.AreEqual((float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha),material.GetFloat("_Dest"));
                Assert.AreEqual((float)(additive ? BlendMode.SrcAlpha : BlendMode.One),material.GetFloat("_SourceAlpha"));
            }
        }
    }
}
