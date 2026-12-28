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

        // Mesh patterns use bottom-up row coordinates. Check the actual cell
        // numbers in the shipped atlas, independently of the drawing helpers.
        static int Cell(Vector4 uv) => (25-(int)uv.y)*8+(int)uv.x;
        const int Warning = 139, Failure = 140, Spark = 152, Ring = 155, Pull = 157;
        const int FirstIce = 54, FirstBind = 99;

        [Test]
        public void ConditionsUseTheSharedSpellSheet()
        {
            var material = Batch("Conditions").sharedMaterial;
            var sheet = material.GetTexture("_Sheet");
            Assert.AreSame(effects.sheet,sheet);
            Assert.AreSame(Batch("Sprites").sharedMaterial.GetTexture("_Sheet"),sheet);
            Assert.AreEqual(8*64,sheet.width);
            Assert.AreEqual(26*64,sheet.height);
            Assert.AreEqual(new Vector4(8,26,0,0),material.GetVector("_Cells"));
            var parts = Conditions(new PlayerState {
                silence=true,disarmed=true,root=true,frozen=true,pulled=true,pullX=1
            });
            foreach (var uv in parts)
            {
                Assert.That(uv.x,Is.InRange(0f,7f));
                Assert.That(uv.y,Is.InRange(0f,25f));
                Assert.AreEqual(Mathf.Floor(uv.x),uv.x);
                Assert.AreEqual(Mathf.Floor(uv.y),uv.y);
            }
            CollectionAssert.AreEquivalent(new[]{FirstBind,Ring,FirstIce,Spark,Warning,Failure,Pull},
                parts.Select(Cell).Distinct());
        }

        [TestCase("mute",1,Warning)]
        [TestCase("rootfield",1,FirstBind)]
        [TestCase("blizzard",1,FirstIce)]
        [TestCase("ice",1,-1)]
        [TestCase("frost",1,FirstIce)]
        [TestCase("shuffle",1,-1)]
        [TestCase("dart",1,-1)]
        [TestCase("boomerang",1,-1)]
        [TestCase("vortex",2,Pull)]
        [TestCase("blackhole",2,Pull)]
        [TestCase("tether",1,Pull)]
        public void WorldEffectsFollowTheAffectedMage(string spell, int seat, int expected)
        {
            var match = Checkpoint.Decode(Checkpoint.Encode(Preview(spell)));
            var parts = Conditions(match.Snapshot().players[seat]);
            if (expected < 0) Assert.IsEmpty(parts);
            else CollectionAssert.Contains(parts.Select(Cell),expected);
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
            CollectionAssert.AreEquivalent(new[]{FirstBind,Ring,Pull},parts.Select(Cell).Distinct());
            match.Buff(match.players[1],"root",1.7);
            for (int i=0; i<16; i++) match.Step();
            parts = Conditions(match.Snapshot().players[1],.15f);
            CollectionAssert.AreEquivalent(new[]{FirstBind+2,Ring},parts.Select(Cell).Distinct());
        }

        [TestCase(false,2)]
        [TestCase(true,4)]
        public void SilenceAndDisarmUseDistinctPackSymbolsAboveTheHat(bool rage, float height)
        {
            var mage = new PlayerState { y=2, disarmed=true, silence=true, rage=rage };
            float lastY = 0;
            for (int frame=0; frame<6; ++frame)
            {
                var parts = Conditions(mage,.15f);
                CollectionAssert.AreEqual(new[]{Warning,Failure},parts.Where((_,i)=>i%4==0).Select(Cell));
                var mesh = Batch("Conditions").GetComponent<MeshFilter>().sharedMesh;
                var vertices = mesh.vertices;
                var sizes = new List<Vector4>();
                mesh.GetUVs(0,sizes);
                Assert.Less(vertices[0].x+sizes[0].z,vertices[4].x-sizes[4].z);
                foreach (int i in new[]{0,4})
                {
                    Assert.Greater(vertices[i].y-sizes[i].w,(float)mage.y+height);
                    Assert.Less(vertices[i].y+sizes[i].w,WorldView.LabelPosition(mage).y);
                }
                Assert.AreNotEqual(lastY,vertices[0].y);
                lastY = vertices[0].y;
            }
        }

        [Test]
        public void FreezeStrengthScalesTheIceBurstAndFallingSparks()
        {
            var mage = new PlayerState { frozen=true };
            var parts = Conditions(mage);
            var mesh = Batch("Conditions").GetComponent<MeshFilter>().sharedMesh;
            var sizes = new List<Vector4>();
            mesh.GetUVs(0,sizes);
            float width = sizes[0].z;
            int sparks = parts.Count(uv=>Cell(uv)==Spark);
            CollectionAssert.AreEquivalent(new[]{FirstIce,Spark},parts.Select(Cell).Distinct());
            mage.freeze = 1;
            parts = Conditions(mage,.15f);
            CollectionAssert.AreEquivalent(new[]{FirstIce+2,Spark},parts.Select(Cell).Distinct());
            mesh.GetUVs(0,sizes);
            Assert.Greater(sizes[0].z,width);
            Assert.Greater(parts.Count(uv=>Cell(uv)==Spark),sparks);
            var vertices = mesh.vertices;
            Assert.Less(vertices[0].y,.5f);
            for (int i=4; i<parts.Count; i+=4)
                Assert.That(vertices[i].y,Is.InRange(.2f,1.9f));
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
            CollectionAssert.AreEquivalent(new[]{Failure,Warning,FirstIce,Spark},parts.Select(Cell).Distinct());
            for (int i=0; i<32; i++) match.Step();
            parts = Conditions(match.Snapshot().players[1]);
            CollectionAssert.AreEquivalent(new[]{Warning,FirstIce,Spark},parts.Select(Cell).Distinct());
            match.Teleport(target,new Point(16,0),"blink");
            parts = Conditions(match.Snapshot().players[1]);
            CollectionAssert.AreEquivalent(new[]{Warning},parts.Select(Cell).Distinct());
            target.alive = false;
            Assert.IsEmpty(Conditions(match.Snapshot().players[1]));
        }

        [Test]
        public void ArrowTurnsWithTheCameraAndVanishesWhenForcesCancel()
        {
            var p = new PlayerState { pulled=true, pullX=1 };
            camera.transform.position = new Vector3(0,1,-6);
            var arrow = Conditions(p).First();
            Assert.AreEqual(Pull,Cell(arrow));
            Assert.AreEqual(0,arrow.w,.001);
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

        // Check the whole cast, including short-lived cues and persistent zones.
        [TestCase("bolt", true, false)]
        [TestCase("dash", false, true)]
        [TestCase("blink", false, false)]
        [TestCase("rewind", true, false)]
        [TestCase("leap", true, false)]
        [TestCase("rush", false, false)]
        [TestCase("veil", false, false)]
        [TestCase("recoil", true, true)]
        [TestCase("hook", true, true)]
        [TestCase("swap", false, false)]
        [TestCase("tether", false, true)]
        [TestCase("repulse", true, false)]
        [TestCase("vortex", true, false)]
        [TestCase("rootfield", true, false)]
        [TestCase("mute", true, false)]
        [TestCase("fireball", true, false)]
        [TestCase("scatter", true, false)]
        [TestCase("ray", false, true)]
        [TestCase("chain", false, true)]
        [TestCase("boomerang", true, false)]
        [TestCase("rock", true, false)]
        [TestCase("frost", true, true)]
        [TestCase("dart", true, true)]
        [TestCase("ricochet", true, false)]
        [TestCase("ice", true, false)]
        [TestCase("geyser", true, false)]
        [TestCase("mine", true, false)]
        [TestCase("bomb", true, false)]
        [TestCase("trail", true, false)]
        [TestCase("portal", true, false)]
        [TestCase("aegis", false, false)]
        [TestCase("heal", true, false)]
        [TestCase("mirror", false, false)]
        [TestCase("blackhole", true, false)]
        [TestCase("meteor", true, false)]
        [TestCase("swarm", true, false)]
        [TestCase("tempest", true, false)]
        [TestCase("quake", true, false)]
        [TestCase("sanctuary", true, false)]
        [TestCase("juggernaut", false, false)]
        [TestCase("solar", false, true)]
        [TestCase("shuffle", false, false)]
        [TestCase("blizzard", true, false)]
        public void CastUsesPackFramesAndExpectedPasses(string spell,bool decals,bool ribbons)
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

            var passes = new[] {"Decals","Ribbons","Halos","Sprites","Conditions"}.Select(Batch).ToArray();
            Assert.AreEqual(FilterMode.Point,effects.sheet.filterMode);
            foreach (var renderer in passes)
            {
                Assert.AreSame(effects.sheet,renderer.sharedMaterial.GetTexture("_Sheet"));
                Assert.AreEqual(new Vector4(8,26,0,0),renderer.sharedMaterial.GetVector("_Cells"));
            }
            var uv = new List<Vector4>();
            var meshes = passes.Select(r=>r.GetComponent<MeshFilter>().sharedMesh).ToArray();
            var totals = new int[passes.Length];
            for (int i=0;i<220;i++)
            {
                match.Step();
                var frame = match.Snapshot();
                effects.Push(frame.events);
                effects.Tick((float)Match.Tick,frame);
                for (int pass=0;pass<passes.Length;pass++)
                {
                    if (!passes[pass].enabled) continue;
                    int count=(int)meshes[pass].GetIndexCount(0)/6;
                    totals[pass]+=count;
                    // Ribbons encode their end point, halos a fixed atlas cell.
                    if (pass==1 || pass==2) continue;
                    meshes[pass].GetUVs(1,uv);
                    for (int j=0;j<count*4;j+=4)
                    {
                        var tile=uv[j];
                        if (tile.x<0 || tile.x>=8 || tile.y<0 || tile.y>=26 ||
                            tile.x!=Mathf.Floor(tile.x) || tile.y!=Mathf.Floor(tile.y))
                            Assert.Fail($"{spell} tick {i}, {passes[pass].name} invalid tile {tile}");
                    }
                }
            }
            Assert.AreEqual(decals,totals[0]>0,"ground projection");
            Assert.AreEqual(ribbons,totals[1]>0,"beam or tether");
            Assert.Greater(totals[2],0,"flash");
            Assert.Greater(totals[3],0,"animation");
        }

        [TestCase("meteor")]
        [TestCase("ricochet")]
        [TestCase("juggernaut")]
        [TestCase("plume")]
        public void GalleryReplayWaitsUntilShotsAndCuesHaveFinished(string spell)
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
