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
        const int Shield = 137, Mirror = 138, Silence = 139, Disarm = 140, Ring = 155, Pull = 143;
        const int FirstStar = 106, RootRing = 157;

        [Test]
        public void ConditionsUseTheSharedSpellSheet()
        {
            var material = Batch("Conditions").sharedMaterial;
            var sheet = material.GetTexture("_Sheet");
            Assert.AreSame(effects.sheet,sheet);
            Assert.AreSame(Batch("Sprites").sharedMaterial.GetTexture("_Sheet"),sheet);
            Assert.AreEqual(FilterMode.Point,sheet.filterMode);
            Assert.AreEqual(8*64,sheet.width);
            Assert.AreEqual(26*64,sheet.height);
            Assert.AreEqual(new Vector4(8,26,0,0),material.GetVector("_Cells"));
            var parts = Conditions(new PlayerState {
                silence=true,disarmed=true,root=true,stun=true,pulled=true,pullX=1
            });
            foreach (var uv in parts)
            {
                Assert.That(uv.x,Is.InRange(0f,7f));
                Assert.That(uv.y,Is.InRange(0f,25f));
                Assert.AreEqual(Mathf.Floor(uv.x),uv.x);
                Assert.AreEqual(Mathf.Floor(uv.y),uv.y);
            }
            CollectionAssert.AreEquivalent(new[]{RootRing,Ring,FirstStar,Silence,Disarm,Pull},
                parts.Select(Cell).Distinct());
        }

        [TestCase("mute",1,Silence)]
        [TestCase("rootfield",1,RootRing)]
        [TestCase("blizzard",1,-1)]
        [TestCase("ice",1,-1)]
        [TestCase("frost",1,-1)]
        [TestCase("shuffle",1,FirstStar)]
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
            if (spell=="dart")
            {
                var sprites = Batch("Sprites");
                Assert.IsTrue(sprites.enabled);
                int partsInClip = match.Snapshot().players[seat].poisonAge < .35 ? 2 : 1;
                Assert.AreEqual(partsInClip*6,sprites.GetComponent<MeshFilter>().sharedMesh.GetIndexCount(0));
            }
        }

        [Test]
        public void RootsOutlastTheHookWhenTheTargetIsAlsoSnared()
        {
            var match = Checkpoint.Decode(Checkpoint.Encode(Preview("hook",19)));
            var frame = match.Snapshot();
            Assert.AreEqual(frame.players[0].id,frame.players[1].hookOwner);
            effects.Tick(0,frame);
            var chains=Batch("Spell models");
            Assert.IsTrue(chains.enabled);
            Assert.Greater(chains.GetComponent<MeshFilter>().sharedMesh.vertexCount,80);
            Assert.IsFalse(Batch("Conditions").enabled);
            Assert.IsFalse(Batch("Ribbons").enabled);
            match.Buff(match.players[1],"root",1.7);
            for (int i=0; i<16; i++) match.Step();
            var victim=match.Snapshot().players[1];
            Assert.IsNull(victim.hookOwner);
            var parts=Conditions(victim);
            CollectionAssert.AreEquivalent(new[]{RootRing,Ring},parts.Select(Cell).Distinct());
            Assert.IsFalse(chains.enabled);
            Assert.Greater(Conditions(victim,.15f)[0].w,0);
        }

        [TestCase(false,2)]
        [TestCase(true,4)]
        public void SilenceAndDisarmKeepTheirSizeWithGalleryIcons(bool rage, float height)
        {
            var mage = new PlayerState { y=2, disarmed=true, silence=true, rage=rage };
            float lastY = 0;
            for (int frame=0; frame<6; ++frame)
            {
                var parts = Conditions(mage,.15f);
                CollectionAssert.AreEqual(new[]{Silence,Disarm},parts.Where((_,i)=>i%4==0).Select(Cell));
                var mesh = Batch("Conditions").GetComponent<MeshFilter>().sharedMesh;
                var vertices = mesh.vertices;
                var sizes = new List<Vector4>();
                mesh.GetUVs(0,sizes);
                Assert.AreEqual(.54f*height/2,sizes[0].z*2,.0001f);
                Assert.That(sizes[4].z*2,Is.InRange(.485f*height/2,.535f*height/2));
                Assert.Less(vertices[0].x+sizes[0].z,vertices[4].x-sizes[4].z);
                foreach (int i in new[]{0,4})
                {
                    Assert.Greater(vertices[i].y-sizes[i].w,(float)mage.y+height);
                    Assert.Less(vertices[i].y,(float)mage.y+1.2f*height);
                    Assert.Less(sizes[i].w,.15f*height);
                    Assert.Less(vertices[i].y+sizes[i].w,WorldView.LabelPosition(mage).y);
                }
                Assert.AreNotEqual(lastY,vertices[0].y);
                lastY = vertices[0].y;
            }
        }

        [Test]
        public void StunLoopsTheCompactPairOfStarsBelowBothSigns()
        {
            var mage = new PlayerState { stun=true, silence=true, disarmed=true };
            var mesh = Batch("Conditions").GetComponent<MeshFilter>().sharedMesh;
            var sizes = new List<Vector4>();
            for (int i=0; i<=16; ++i)
            {
                var parts = Conditions(mage,i==0 ? 0 : 1f/15);
                CollectionAssert.AreEqual(new[]{FirstStar+i%16,Silence,Disarm},
                    parts.Where((_,index)=>index%4==0).Select(Cell));
                mesh.GetUVs(0,sizes);
                var v = mesh.vertices;
                Assert.That(v[0].y,Is.InRange(2.2f,2.4f));
                Assert.Less(sizes[0].z*2*24/64,1);
                Assert.Less(v[0].y+sizes[0].w*24/64,v[4].y-sizes[4].w);
                Assert.Less(v[4].y+sizes[4].w,WorldView.LabelPosition(mage).y);
            }
        }

        [TestCase(0f)]
        [TestCase(1f)]
        public void FreezeHasNoBurstOrFallingSparks(float strength)
        {
            Assert.IsEmpty(Conditions(new PlayerState { frozen=true,freeze=strength }));
            Assert.IsFalse(Batch("Sprites").enabled);
            Assert.IsFalse(Batch("Halos").enabled);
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
            CollectionAssert.AreEquivalent(new[]{Disarm,Silence},parts.Select(Cell).Distinct());
            for (int i=0; i<32; i++) match.Step();
            parts = Conditions(match.Snapshot().players[1]);
            CollectionAssert.AreEquivalent(new[]{Silence},parts.Select(Cell).Distinct());
            match.Teleport(target,new Point(16,0),"blink");
            parts = Conditions(match.Snapshot().players[1]);
            CollectionAssert.AreEquivalent(new[]{Silence},parts.Select(Cell).Distinct());
            target.alive = false;
            Assert.IsEmpty(Conditions(match.Snapshot().players[1]));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RootAndArrowStayOnTheFloorWhenTheCameraTurns(bool rage)
        {
            var p = new PlayerState { x=2,y=1,z=3,root=true,pulled=true,pullX=1,rage=rage };
            float scale = rage ? 2 : 1;
            var mesh = Batch("Conditions").GetComponent<MeshFilter>().sharedMesh;
            for (int i=0;i<8;i++)
            {
                float angle = i*Mathf.PI/4;
                p.pullX = Mathf.Cos(angle);
                p.pullZ = -Mathf.Sin(angle);
                camera.transform.rotation = Quaternion.Euler(25,i*70,0);
                var parts = Conditions(p,.15f);
                var v = mesh.vertices;
                Assert.AreEqual(12,parts.Count);
                Assert.AreEqual(Ring,Cell(parts[4]));
                Assert.AreEqual(Pull,Cell(parts[8]));
                for (int j=0;j<12;j+=4)
                {
                    Assert.Less(parts[j].z,0,"XZ projection");
                    Assert.That(v[j].y,Is.InRange(.01f,.06f));
                    if (j==8) continue;
                    Assert.AreEqual(2,v[j].x);
                    Assert.AreEqual(-3,v[j].z);
                }
                Assert.AreEqual(2+1.24*scale*p.pullX,v[8].x,.001);
                Assert.AreEqual(-3-1.24*scale*p.pullZ,v[8].z,.001);
                Assert.AreEqual(p.pullX,Mathf.Cos(parts[8].w),.001);
                Assert.AreEqual(-p.pullZ,Mathf.Sin(parts[8].w),.001);
            }
            p.pullX=p.pullZ=0;
            Assert.IsFalse(Conditions(p).Any(uv=>Cell(uv)==Pull));
            p.root=false;
            Assert.IsEmpty(Conditions(p));
        }

        [Test]
        public void GalleryIconsFormOneCentredRowBelowTheHealthBar()
        {
            var p = new PlayerState { x=3,z=1,stun=true,silence=true,disarmed=true,shield=4,reflect=true };
            var mesh = Batch("Conditions").GetComponent<MeshFilter>().sharedMesh;
            camera.transform.rotation = Quaternion.Euler(25,63,0);
            for (int n=4;n>=0;n--)
            {
                var parts = Conditions(p);
                var cells = parts.Skip(4).Where((_,i)=>i%4==0).Select(Cell);
                CollectionAssert.AreEqual(new[]{Silence,Disarm,Shield,Mirror}.Take(n),cells);
                var v = mesh.vertices;
                for (int i=0;i<n;i++)
                {
                    var delta = v[4+i*4]-WorldView.Position(p);
                    Assert.AreEqual(.62f*(i-(n-1)*.5f),Vector3.Dot(delta,camera.transform.right),.001);
                    Assert.Greater(v[4+i*4].y,v[0].y);
                    Assert.Less(v[4+i*4].y+.27f,WorldView.LabelPosition(p).y);
                }
                if (n==4) p.reflect=false;
                if (n==3) p.shield=0;
                if (n==2) p.disarmed=false;
                if (n==1) p.silence=false;
            }
        }

        [TestCase(false,false)]
        [TestCase(true,false)]
        [TestCase(false,true)]
        [TestCase(true,true)]
        public void PoisonRingIsAnchoredToFeetDuringPulsesAndTheLastHit(bool rage, bool lastHit)
        {
            var p = new PlayerState { id="target", x=3,y=.4,z=2,poisoned=!lastHit,rage=rage };
            if (lastHit)
                effects.Push(new[] { new BattleEvent { kind="hit",spell="dart",target=p.id,x=p.x,y=p.y,z=p.z } });
            var mesh = Batch("Sprites").GetComponent<MeshFilter>().sharedMesh;
            var sizes = new List<Vector4>();
            var parts = new List<Vector4>();
            for (int i=0;i<17;i++)
            {
                camera.transform.rotation=Quaternion.Euler(12+i*2,i*30,0);
                float dt = i==0 ? .025f : .05f;
                p.poisonAge = .025+.05*i-dt;
                p.x += .25;
                Conditions(p,dt);
                mesh.GetUVs(0,sizes);
                mesh.GetUVs(1,parts);
                Assert.AreEqual(i<7 ? 12 : 6,mesh.GetIndexCount(0));
                var v = mesh.vertices;
                int cloud = i<7 ? 4 : 0;
                Assert.AreEqual(i+61,Cell(parts[cloud]));
                Assert.AreEqual(1,parts[cloud].z);
                if (i<7)
                {
                    Assert.AreEqual(i+61,Cell(parts[0]));
                    Assert.AreEqual(-1,parts[0].z);
                    Assert.AreEqual(v[cloud],v[0]);
                }
                Assert.AreEqual(new Vector3((float)p.x,.44f,-2),v[0]);
                Assert.AreEqual(rage ? 2.75f : 1.375f,sizes[0].z);
            }
            p.poisonAge=1;
            Conditions(p,.05f);
            Assert.IsFalse(Batch("Sprites").enabled);
        }

        [TestCase("juggernaut",-1)]
        [TestCase("aegis",Shield)]
        [TestCase("mirror",Mirror)]
        public void ProtectionShowsItsIconWithoutABubble(string spell, int icon)
        {
            var player = Preview(spell,15).Snapshot().players[0];
            Assert.IsTrue(spell=="mirror" ? player.reflect : player.shield>0);
            Assert.AreEqual(spell=="juggernaut",player.rage);
            var cells = Conditions(player).Where((_,i)=>i%4==0).Select(Cell);
            if (icon<0) Assert.IsEmpty(cells);
            else CollectionAssert.AreEqual(new[]{icon},cells);
            Assert.IsFalse(Batch("Sprites").enabled);
            Assert.IsFalse(Batch("Halos").enabled);
        }

        [Test]
        public void SanctuaryDomeStaysOverTheZoneWhenItsOwnerLeaves()
        {
            var frame = Preview("sanctuary",15).Snapshot();
            var player = frame.players[0];
            Assert.IsTrue(player.sanctuary);
            Assert.IsTrue(WorldView.ShieldCoating(player));
            Assert.IsFalse(WorldView.ShowShield(player));
            effects.Tick(0,frame);
            Assert.IsTrue(Batch("Decals").enabled);
            Assert.IsFalse(Batch("Conditions").enabled);
            var zone=frame.zones.Single();
            var sprites=Batch("Sprites");
            Assert.IsTrue(sprites.enabled);
            Assert.IsFalse(Batch("Halos").enabled);
            var mesh=sprites.GetComponent<MeshFilter>().sharedMesh;
            var sizes=new List<Vector4>();
            var patterns=new List<Vector4>();
            Assert.AreEqual(6,mesh.GetIndexCount(0),"One dome for the entire zone");
            mesh.GetUVs(0,sizes);
            mesh.GetUVs(1,patterns);
            Assert.AreEqual(154,Cell(patterns[0]));
            Assert.AreEqual(zone.r,sizes[0].z);
            Assert.AreEqual(zone.r*.75,sizes[0].w);
            var center=new Vector3((float)zone.x,.15f,(float)-zone.z);
            Assert.AreEqual(center,mesh.vertices[0]);
            player.x+=zone.r+3;
            player.sanctuary=false;
            Assert.IsFalse(WorldView.ShieldCoating(player));
            effects.Tick(.03f,frame);
            Assert.AreEqual(center,mesh.vertices[0]);
            frame.zones=null;
            effects.Tick(.03f,frame);
            Assert.IsFalse(sprites.enabled);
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

        [TestCase("hook")]
        [TestCase("tether")]
        public void HookChainStaysGreyAndTetherStaysViolet(string spell)
        {
            var a = new PlayerState {id="a",x=-5};
            var b = new PlayerState {id="b",x=5};
            var frame = new MatchState {players=new[]{a,b}};
            if (spell=="hook")
                frame.shots = new[]{new ShotState {kind="hook",owner=a.id,x=5,y=1,vx=31,r=.55}};
            else
                frame.zones = new[]{new ZoneState {kind="link",owner=a.id,target=b.id}};
            effects.Tick(0,frame);
            var renderer = Batch("Spell models");
            var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
            Assert.IsTrue(renderer.enabled);
            Assert.IsFalse(Batch("Ribbons").enabled);
            Assert.IsFalse(Batch("Halos").enabled);
            Assert.That(mesh.bounds.size.x,Is.InRange(10f,11f));
            bool LinkColor(Color c) => spell=="hook" ? c.r==c.g && c.g==c.b : c.b>c.r && c.r>c.g;
            var colors=mesh.colors;
            var vertices=mesh.vertices;
            for (int i=0;i<vertices.Length;i++)
                if (vertices[i].x<4) Assert.IsTrue(LinkColor(colors[i]));
            // The eye is offset in depth. Measure adjacent links at the
            // midpoint so the chain's slope does not count towards its gauge.
            var links=vertices.Where(v=>Mathf.Abs(v.x)<.7f).ToArray();
            Assert.IsNotEmpty(links);
            Assert.AreEqual(spell=="hook",mesh.bounds.size.y>.9f,"Only the flying hook carries a head");
            Assert.That(links.Max(v=>v.y)-links.Min(v=>v.y),Is.InRange(.22f,.30f));
            Assert.That(links.Max(v=>v.z)-links.Min(v=>v.z),Is.InRange(.22f,.30f));
            int longChain=mesh.vertexCount;
            a.x=2;
            if (spell=="hook")
            {
                b.hookOwner=a.id;
                frame.shots=null;
            }
            effects.Tick(.03f,frame);
            Assert.Less(mesh.vertexCount,longChain);
            Assert.Less(mesh.bounds.size.y,.3f,"A captured mage has no surrounding ring");
            Assert.Less(mesh.bounds.size.z,.3f);
            Assert.IsTrue(mesh.colors.All(LinkColor));
            Assert.IsFalse(Batch("Conditions").enabled);
            Assert.Greater(mesh.bounds.min.x,1.5f);
            Assert.Greater(mesh.bounds.max.x,5);
            effects.Tick(.03f,new MatchState {players=new[]{a}});
            Assert.IsFalse(renderer.enabled);
        }

        [Test]
        public void TetherAndHookKeepSeparateColoursInOneBatch()
        {
            var caster=new PlayerState {id="caster"};
            var tethered=new PlayerState {id="tethered",x=-6};
            var caught=new PlayerState {id="caught",x=6,hookOwner=caster.id};
            var frame=new MatchState {
                players=new[]{caster,tethered,caught},
                zones=new[]{new ZoneState {kind="link",owner=caster.id,target=tethered.id}}
            };
            effects.Tick(0,frame);
            var mesh=Batch("Spell models").GetComponent<MeshFilter>().sharedMesh;
            var vertices=mesh.vertices;
            var colors=mesh.colors;
            Assert.IsTrue(mesh.bounds.min.x<-5 && mesh.bounds.max.x>5);
            for (int i=0;i<vertices.Length;i++)
            {
                var c=colors[i];
                if (vertices[i].x<-1) Assert.IsTrue(c.b>c.r && c.r>c.g);
                if (vertices[i].x>1) Assert.IsTrue(c.r==c.g && c.g==c.b);
            }
        }

        [Test]
        public void AnvilTracksTheLiveTargetAndFallsFromCheckpointTime()
        {
            var match=Checkpoint.Decode(Checkpoint.Encode(Preview("anvil")));
            var frame=match.Snapshot();
            var target=frame.players[1];
            var warning=frame.zones.Single();
            Assert.AreEqual(target.id,warning.target);
            effects.Tick(0,frame);
            var renderer=Batch("Spell models");
            var mesh=renderer.GetComponent<MeshFilter>().sharedMesh;
            Assert.IsTrue(renderer.enabled);
            Assert.Greater(mesh.bounds.size.x,2);
            Assert.Greater(mesh.bounds.size.z,.6f);
            Assert.AreEqual(3.4f,mesh.bounds.min.y,.001f);
            // Every block uses one colour. The stepped silhouette and its
            // highlights stay sharp instead of interpolating across the faces.
            var colors=mesh.colors;
            Assert.GreaterOrEqual(colors.Length,8*12);
            for (int i=0;i<colors.Length;i++) Assert.AreEqual(colors[i-i%8],colors[i]);
            var top=mesh.bounds;
            target.x+=4;
            target.z-=2;
            target.y=1;
            warning.left=.04;
            effects.Tick(0,frame);
            Assert.AreEqual(top.center.x+4,mesh.bounds.center.x,.001f);
            Assert.AreEqual(top.center.z+2,mesh.bounds.center.z,.001f);
            Assert.That(mesh.bounds.min.y-target.y,Is.InRange(2,2.3));
            target.sheep=true;
            effects.Tick(0,frame);
            Assert.That(mesh.bounds.min.y-target.y,Is.InRange(1.3,1.6));
            frame.zones=System.Array.Empty<ZoneState>();
            effects.Tick(0,frame);
            Assert.IsFalse(renderer.enabled);
        }

        [Test]
        public void FlyingHookHasAnOpenBendBarbAndGoldEye()
        {
            var shot = new ShotState {kind="hook",r=.55,vz=31};
            var state = new MatchState {players=new PlayerState[0],shots=new[]{shot}};
            effects.Tick(0,state);
            var mesh=Batch("Spell models").GetComponent<MeshFilter>().sharedMesh;
            var vertices=mesh.vertices;
            var colors=mesh.colors;
            var triangles=mesh.triangles;
            Assert.Greater(mesh.bounds.size.z,.15f);
            Assert.IsTrue(colors.Any(c=>c.r>.8f && c.g>.4f && c.b<.2f));
            // Sample the projected silhouette at landmarks of the 48px card.
            bool Covered(float x,float y)
            {
                var p=new Vector3(x-26,24-y,0)*(.55f/17);
                for (int i=0;i<triangles.Length;i+=3)
                {
                    var a=vertices[triangles[i]];
                    var b=vertices[triangles[i+1]];
                    var c=vertices[triangles[i+2]];
                    if (Mathf.Abs(Vector3.Cross(b-a,c-a).z)<1e-7f) continue;
                    float ab=Vector3.Cross(b-a,p-a).z;
                    float bc=Vector3.Cross(c-b,p-b).z;
                    float ca=Vector3.Cross(a-c,p-c).z;
                    if (ab>=0 && bc>=0 && ca>=0 || ab<=0 && bc<=0 && ca<=0) return true;
                }
                return false;
            }
            Assert.IsFalse(Covered(26,10),"Hole for the chain");
            Assert.IsTrue(Covered(20,10),"Eye rim");
            Assert.IsTrue(Covered(10.5f,16),"Point");
            Assert.IsTrue(Covered(17,24),"Barb");
            Assert.IsTrue(Covered(24,39),"Bend");
            Assert.IsTrue(Covered(36,29),"Shank");
            Assert.IsFalse(Covered(23,28),"Open throat");
            Assert.IsFalse(Covered(15,15),"Gap between barb and eye");
        }

        [Test]
        public void BoulderRollsWithTravelAndKeepsItsPoseWhenStopped()
        {
            var rock = new ShotState {kind="boulder",r=1.28,vx=11,y=1.04};
            var frame = new MatchState {players=new PlayerState[0],shots=new[]{rock}};
            effects.Tick(0,frame);
            var mesh = Batch("Spell models").GetComponent<MeshFilter>().sharedMesh;
            var initial = mesh.vertices;
            Assert.Greater(initial.Length,20);
            Assert.That(mesh.bounds.min.y,Is.InRange(-.1f,.1f));
            effects.Tick(.1f,frame);
            CollectionAssert.AreEqual(initial,mesh.vertices);
            rock.x=rock.r*Mathf.PI/2;
            effects.Tick(0,frame);
            var rolled=mesh.vertices;
            Assert.AreEqual(rock.r,rolled[0].y,.01);
            Assert.AreEqual(rock.x+rock.r,rolled[0].x,.01);
            Assert.AreEqual(2*rock.r,Vector3.Distance(rolled[0],rolled[1]),.01);
        }

        [Test]
        public void IciclePointsAlongVelocityAndSwarmHasFiveTips()
        {
            var shot = new ShotState {kind="frost",r=.45,vx=3,vz=4};
            var frame = new MatchState {players=new PlayerState[0],shots=new[]{shot}};
            effects.Tick(0,frame);
            var mesh = Batch("Spell models").GetComponent<MeshFilter>().sharedMesh;
            var ice=mesh.vertices;
            Assert.Greater(Vector3.Dot((ice[0]-ice[1]).normalized,new Vector3(.6f,0,-.8f)),.999f);
            Assert.AreEqual(1.638f,Vector3.Distance(ice[0],ice[1]),.001f);
            Assert.AreEqual(.45,shot.r,"Visual scale must not change the collision radius");
            shot.kind="swarm";
            shot.r=.25;
            effects.Tick(0,frame);
            var star=mesh.vertices;
            Assert.AreEqual(5,star.Count(v=>v.magnitude>.5f));
            Assert.AreEqual(5,star.Count(v=>v.magnitude>.25f && v.magnitude<.5f));
        }

        [Test]
        public void FireballCoreStaysOnTheShotWhenTheCameraOrDirectionChanges()
        {
            var shot = new ShotState {kind="fireball",r=.54,vx=18,x=1,y=1.04,z=3};
            var frame = new MatchState {players=new PlayerState[0],shots=new[]{shot}};
            var mesh=Batch("Sprites").GetComponent<MeshFilter>().sharedMesh;
            var patterns=new List<Vector4>();
            for (int n=0;n<10;n++)
            {
                camera.transform.rotation=Quaternion.Euler(32,n*37,0);
                shot.vx=n<5 ? 18 : -18;
                effects.Tick(1/15f,frame);
                mesh.GetUVs(1,patterns);
                var p=patterns[0];
                Assert.AreEqual(184+(n+1)%5,Cell(p));
                Assert.AreEqual(2,p.z);
                Assert.AreEqual(WorldView.Position(shot),mesh.vertices[0]);
                var aim=camera.transform.InverseTransformDirection(Vector3.right*(float)shot.vx);
                var projected=new Vector2(aim.x,aim.y).normalized;
                Assert.Greater(Vector2.Dot(projected,new Vector2(Mathf.Sin(p.w),-Mathf.Cos(p.w))),.999f);
            }
        }

        [Test]
        public void BothWormholesOpenOnceStayVisibleAndCloseTogether()
        {
            var portal=new ZoneState {kind="portal",r=1.4,duration=7,x=-4,z=2,x2=5,z2=-3};
            var state=new MatchState {players=new PlayerState[0],zones=new[]{portal}};
            var mesh=Batch("Sprites").GetComponent<MeshFilter>().sharedMesh;
            var patterns=new List<Vector4>();
            for (int n=0;n<105;n++)
            {
                if (n==48) effects.Clear();
                portal.left=7-(n+.5)/15;
                effects.Tick(1/15f,state);
                Assert.AreEqual(12,mesh.GetIndexCount(0));
                mesh.GetUVs(1,patterns);
                int gate=Cell(patterns[0])-144;
                Assert.AreEqual(gate,Cell(patterns[4])-144);
                if (n<3) Assert.AreEqual(n,gate);
                else if (n>=103) Assert.AreEqual(n-97,gate);
                else Assert.That(gate,Is.InRange(3,5));
                var centers=mesh.vertices;
                Assert.AreEqual(new Vector3(-4,1.34f,-2),centers[0]);
                Assert.AreEqual(new Vector3(5,1.34f,3),centers[4]);
                var colors=mesh.colors;
                Assert.Greater(colors[0].r,colors[0].b);
                Assert.Greater(colors[4].b,colors[4].r);
            }
            state.zones=null;
            effects.Tick(.03f,state);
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
        [TestCase("hook", true, false)]
        [TestCase("swap", false, false)]
        [TestCase("tether", false, false)]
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
        [TestCase("frost", true, false)]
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
        [TestCase("slap", false, false)]
        [TestCase("sheep", false, true)]
        [TestCase("anvil", true, true)]
        [TestCase("dance", true, false)]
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
                        if (pass==0 && (tile.z==-1 || tile.z==-4)) continue; // Procedural ice / spiral.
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
        [TestCase("slap")]
        [TestCase("sheep")]
        [TestCase("anvil")]
        [TestCase("dance")]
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
