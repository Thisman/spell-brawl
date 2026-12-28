using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace SpellBrawl.Tests
{
    // Inspect the actual dynamic mesh stream, not a second effects implementation.
    // These run in headless EditMode without the browser or a graphics device.
    public sealed class ArenaAndEffectsTests
    {
        Camera camera;
        ArenaView arena;
        SpellView effects;
        readonly List<Vector4> patterns = new List<Vector4>();
        readonly List<Vector4> sizes = new List<Vector4>();
        readonly List<Vector3> origins = new List<Vector3>();

        [SetUp]
        public void SetUp() => camera = new GameObject("Test eye").AddComponent<Camera>();

        [TearDown]
        public void TearDown()
        {
            if (arena) Object.DestroyImmediate(arena.gameObject);
            if (effects) Object.DestroyImmediate(effects.gameObject);
            Object.DestroyImmediate(camera.gameObject);
        }

        [TestCase("arena", 4419, 92)]
        [TestCase("ruins", 1482, 90)]
        [TestCase("isles", 1425, 21)]
        public void SeededSurfaceAndHorizonFollowCameraAndRing(string map,int grassVertices,int flowers)
        {
            arena = VisualPrefabTests.ArenaInstance(map,camera);
            var root = arena.transform;
            Mesh Mesh(string name) => root.Find(name).GetComponent<MeshFilter>().sharedMesh;
            Assert.AreEqual(grassVertices,Mesh("Meadow").vertexCount);
            Assert.AreEqual(flowers*4,Mesh("Wildflowers").vertexCount);
            Assert.AreEqual(30735,Mesh("Distant islands").vertexCount);
            Assert.AreEqual(CameraClearFlags.SolidColor,camera.clearFlags);
            Assert.AreEqual(new Color32(24,47,50,255),(Color32)camera.backgroundColor);
            Assert.IsTrue(root.Find("Sky").gameObject.activeSelf);
            Assert.IsTrue(root.Find("Distant islands").gameObject.activeSelf);
            foreach (string layer in new[] {"Peaks","Forest"})
            {
                var part = arena.skyline.Find(layer);
                Assert.IsTrue(part.gameObject.activeInHierarchy);
                Assert.IsTrue(part.GetComponent<MeshRenderer>().enabled);
                Assert.AreSame(arena.skyline.GetComponent<MeshRenderer>().sharedMaterial,
                    part.GetComponent<MeshRenderer>().sharedMaterial);
                Assert.IsNull(part.GetComponent<Collider>());
                var mesh = part.GetComponent<MeshFilter>().sharedMesh;
                Assert.IsTrue(mesh.bounds.Contains(new Vector3(0,1,0)));
                Assert.Greater(mesh.bounds.max.y,layer=="Peaks" ? 16 : 7);
                Assert.Less(mesh.vertexCount,65536);
                foreach (var p in mesh.vertices)
                    if (p.x*p.x + p.z*p.z <= 25*25)
                        Assert.Fail($"{layer} enters the play area at {p}");
            }
            if (map!="isles")
            {
                var embers = root.Find("Embers").GetComponent<Renderer>().sharedMaterial;
                Assert.AreEqual("SpellSheet",embers.GetTexture("_Sheet").name);
            }
            var floor = root.Find("Ground").GetComponent<Renderer>().sharedMaterial;
            Assert.AreEqual(camera.backgroundColor,floor.GetColor("_Horizon"));
            var turf = floor.GetTexture("_Grass");
            Assert.AreEqual(FilterMode.Point,turf.filterMode);
            Assert.AreEqual(576,turf.width);
            Assert.AreEqual(576,turf.height);
            Assert.AreEqual(10,turf.mipmapCount);
            var lava = floor.GetTexture("_Fire");
            Assert.AreEqual(8,lava.mipmapCount);
            Assert.AreEqual(FilterMode.Point,lava.filterMode);
            Assert.AreEqual(TextureWrapMode.Repeat,lava.wrapMode);
            var sky = root.Find("Sky").GetComponent<Renderer>().sharedMaterial.GetTexture("_Sky");
            Assert.AreEqual(1,sky.mipmapCount);
            Assert.AreEqual(TextureWrapMode.Repeat,sky.wrapModeU);
            Assert.AreEqual(TextureWrapMode.Clamp,sky.wrapModeV);
            camera.transform.position = new Vector3(40,5,0);
            arena.Tick(20,7);
            Assert.AreEqual(7,floor.GetFloat("_Radius"));
            Assert.AreEqual(camera.transform.position,root.Find("Sky").position);
            Assert.AreEqual(15,root.Find("Distant islands").position.x,.0001);
        }

        [TestCase(TextureFormat.ARGB32)]
        [TestCase(TextureFormat.RGBA32)]
        public void TerrainMipmapsAverageLightWithoutMixingBlueAndAlpha(TextureFormat format)
        {
            var texture = new Texture2D(2,2,format,true);
            try
            {
                var red = new Color32(255,0,16,255);
                var green = new Color32(0,255,16,255);
                texture.SetPixels32(new[] { red,green,green,green });
                ArenaView.BuildTerrainMips(texture);
                var average = texture.GetPixels32(1)[0];
                Assert.AreEqual(137,average.r,1);
                Assert.AreEqual(225,average.g,1);
                Assert.AreEqual(16,average.b);
                Assert.AreEqual(255,average.a);
            }
            finally { Object.DestroyImmediate(texture); }
        }

        [Test]
        public void RecedingIslandsRetractShoresBridgesThenHub()
        {
            arena = VisualPrefabTests.ArenaInstance("isles",camera);
            var root = arena.transform;
            var bank = root.Find("Bank");
            var bridge = root.Find("Bridge");
            var hub = root.Find("Hub");
            var coast = root.Find("Shore").GetComponent<MeshFilter>().sharedMesh;
            Assert.AreEqual(870,coast.GetIndexCount(0));
            arena.Tick(1,18);
            Assert.Less(coast.GetIndexCount(0),870);
            foreach (var vertex in bank.GetComponent<MeshFilter>().sharedMesh.vertices)
                Assert.LessOrEqual(new Vector2(vertex.x,vertex.z).magnitude,18.001);
            arena.Tick(2,14);
            Assert.IsFalse(bank.gameObject.activeSelf);
            Assert.AreEqual(.6f,bridge.localScale.x,.0001);
            arena.Tick(3,8);
            Assert.IsFalse(bridge.gameObject.activeSelf);
            Assert.AreEqual(8,hub.GetComponent<MeshFilter>().sharedMesh.bounds.extents.x,.001);
            arena.Tick(4,0);
            Assert.IsFalse(hub.gameObject.activeSelf);
            arena.Tick(5,24);
            Assert.IsTrue(hub.gameObject.activeSelf);
            Assert.AreEqual(12,hub.GetComponent<MeshFilter>().sharedMesh.bounds.extents.x,.001);
            Assert.AreEqual(870,coast.GetIndexCount(0));
        }

        [Test]
        public void ArchFadesForABlockedSightlineOnly()
        {
            arena = VisualPrefabTests.ArenaInstance("ruins",camera);
            camera.transform.position = new Vector3(-15,1,0);
            arena.Tick(.2f,24,new Vector3(-5,0,0));
            Transform arch = null;
            foreach (Transform child in arena.transform)
                if (child.name=="Masonry" && (child.position-new Vector3(-10,0,0)).sqrMagnitude<.01f) arch=child;
            Assert.IsNotNull(arch);
            var mat = arch.GetComponent<Renderer>().sharedMaterial;
            Assert.AreEqual(1,mat.GetFloat("_Alpha"));
            camera.transform.position = new Vector3(-15,5.3f,0);
            arena.Tick(.4f,24,new Vector3(-5,4.3f,0));
            Assert.AreEqual(.15f,mat.GetFloat("_Alpha"),.001);
            camera.transform.position = new Vector3(-15,1,0);
            arena.Tick(.6f,24,new Vector3(-5,0,0));
            Assert.AreEqual(1,mat.GetFloat("_Alpha"));
        }

        int Read(string name="Sprites")
        {
            var part = effects.transform.Find(name);
            if (!part.GetComponent<Renderer>().enabled) return 0;
            var mesh = part.GetComponent<MeshFilter>().sharedMesh;
            mesh.GetUVs(1,patterns);
            mesh.GetUVs(0,sizes);
            mesh.GetVertices(origins);
            return (int)mesh.GetIndexCount(0)/6;
        }

        List<int> ClipFrames(int start,int count)
        {
            var indices = new List<int>();
            int quads=Read();
            for (int i=0; i<quads; ++i)
            {
                Vector4 p = patterns[i*4];
                int frame=(25-(int)p.y)*8+(int)p.x-start;
                if (frame>=0 && frame<count) indices.Add(frame);
            }
            return indices;
        }

        static MatchState Empty() => new MatchState {map="arena",radius=24,players=new PlayerState[0]};
        static Match Cast(string spell)
        {
            var picks = new[] {"blink","chain","heal",spell};
            var m = new Match(new [] { new Player {id="a",picks=picks}, new Player {id="b",picks=picks} });
            m.Input("a",new MatchInput {az=-1,cast=4,d=17});
            return m;
        }

        MatchState Step(Match match,int count)
        {
            MatchState frame=null;
            for (int i=0; i<count; i++)
            {
                match.Step();
                frame = match.Snapshot();
                effects.Push(frame.events);
                effects.Tick((float)Match.Tick,frame);
            }
            return frame;
        }

        [Test]
        public void TeleportPlaysReverseThenForwardFramesAtBothWorldPositions()
        {
            effects=VisualPrefabTests.SpellInstance(camera);
            effects.Push(new[] {new BattleEvent {kind="blink",spell="blink",y=1,x2=5,y2=1,z2=2}});
            var state=Empty();
            for (int i=0;i<12;i++)
            {
                effects.Tick((i==0?.5f:1)*.55f/12,state);
                CollectionAssert.AreEqual(new[] {11-i,i},ClipFrames(94,12));
                Assert.AreEqual(new Vector3(5,1.37f,-2),origins[4]);
            }
            effects.Tick(.05f,state);
            Assert.AreEqual(0,Read());
        }

        [Test]
        public void RejoiningResumesStormSkipsExpiredHealAndReconstructsBurnedGround()
        {
            effects=VisualPrefabTests.SpellInstance(camera);
            var marks = new GroundMarks();
            var frame = Empty();
            frame.zones=new[] {
                new ZoneState {id=1,kind="storm",x=-8,z=2,r=6,duration=7,left=3.75},
                new ZoneState {id=2,kind="heal",r=6,duration=7,left=3.75},
                new ZoneState {id=3,kind="fire",x=12,z=-5,r=7,duration=5,left=.5,owner="a",spell="meteor"}
            };
            marks.Apply(frame);
            Assert.IsTrue(marks.Burned(12,-5));
            Assert.IsFalse(marks.Burned(12,5));
            effects.Tick(.03f,frame);
            Assert.Greater(Read("Decals"),0);
            Assert.IsTrue(origins.Exists(p=>p.x==-8 && p.z==-2),"The active storm ring must resume");
            Assert.IsFalse(marks.Burned(-8,2));
            CollectionAssert.IsEmpty(ClipFrames(44,7),"A zone snapshot cannot replay past lightning strikes");
            CollectionAssert.IsEmpty(ClipFrames(78,16));
            frame.zones[0].left=3.5;
            frame.zones[1].left=6.3;
            effects.Tick(.03f,frame);
            CollectionAssert.IsEmpty(ClipFrames(44,7));
            CollectionAssert.AreEqual(new[] {10},ClipFrames(78,16));
            effects.Tick(.03f,Empty());
            Assert.AreEqual(0,Read("Decals"));
            effects.Clear();
            Assert.IsTrue(marks.Burned(12,-5));
            marks.Clear();
            Assert.IsFalse(marks.Burned(12,-5));
        }

        [Test]
        public void MeteorDescendsLeavesFiveSecondsOfFlamesAndBurnedGround()
        {
            effects=VisualPrefabTests.SpellInstance(camera);
            var marks = new GroundMarks();
            var match=Cast("meteor");
            Step(match,1);
            Assert.Greater(Read(),0);
            Assert.AreEqual(1,patterns[0].y);
            float initial=origins[0].y;
            marks.Apply(Step(match,49));
            Assert.IsFalse(marks.Burned(0,0));
            Assert.Greater(Read(),0);
            Assert.Less(origins[0].y,initial);
            marks.Apply(Step(match,1));
            Assert.IsTrue(marks.Burned(0,0));
            CollectionAssert.AreEqual(new[] {0},ClipFrames(21,13));
            Step(match,90);
            CollectionAssert.IsEmpty(ClipFrames(21,13));
            CollectionAssert.IsEmpty(ClipFrames(122,14));
            Assert.Greater(Read("Decals"),0,"The hazard must remain visible after the eruption");
            Step(match,61);
            CollectionAssert.IsEmpty(ClipFrames(122,14));
            Assert.AreEqual(0,Read("Decals"));
            marks.Apply(Step(match,75));
            Assert.AreEqual(0,Read("Decals"));
            Assert.IsTrue(marks.Burned(0,0));
        }

        [TestCase("fireball",3)]
        [TestCase("geyser",3.4)]
        [TestCase("meteor",7)]
        [TestCase("bomb",5)]
        [TestCase("mine",3.8)]
        [TestCase("blackhole",10)]
        public void AreaDamageScorchesGroundUntilHealed(string spell,double radius)
        {
            var marks = new GroundMarks();
            var match = Cast(spell);
            for (int tick=0; tick<150; tick++)
            {
                // Trigger the armed mine only after seeing the warning circle.
                if (spell=="mine" && tick==1) match.players[1].z=7;
                match.Step();
                var frame = match.Snapshot();
                var burst = System.Array.Find(frame.events,e=>e.kind=="burst" && e.spell==spell);
                marks.Apply(frame);
                if (burst==null)
                {
                    Assert.AreEqual(0,marks.Revision,"An action, projectile or warning marked the ground before impact");
                    continue;
                }
                Assert.AreEqual(radius,burst.r);
                float x=(float)burst.x, z=(float)burst.z;
                Assert.IsTrue(marks.Burned(x,z));
                Assert.IsTrue(marks.Burned(x+(float)radius*.6f,z));
                Assert.IsFalse(marks.Burned(x+(float)radius+1,z));
                var later = Empty();
                later.time=60;
                marks.Apply(later);
                Assert.IsTrue(marks.Burned(x,z));
                return;
            }
            Assert.Fail("No area impact from "+spell);
        }

        [TestCase("leap",1)]
        [TestCase("repulse",1)]
        [TestCase("rootfield",1)]
        [TestCase("quake",3)]
        [TestCase("tempest",14)]
        public void NonScorchingBurstsLeaveTheGroundIntact(string spell,int expectedBursts)
        {
            var marks = new GroundMarks();
            var match = Cast(spell);
            int bursts=0;
            for (int tick=0; tick<220; tick++)
            {
                match.Step();
                var frame = match.Snapshot();
                foreach (var e in frame.events)
                    if (e.kind=="burst" && e.spell==spell) bursts++;
                marks.Apply(frame);
            }
            Assert.AreEqual(expectedBursts,bursts);
            Assert.AreEqual(0,marks.Revision);
        }

        [Test]
        public void StormScorchesOnlyConfirmedStrikeLocations()
        {
            effects=VisualPrefabTests.SpellInstance(camera);
            var marks = new GroundMarks();
            var demo = new SpellDemo(Cards.IndexOf("tempest"));
            while (demo.Steps<11) demo.Step();
            var frame = demo.match.Snapshot();
            effects.Push(frame.events);
            effects.Tick((float)Match.Tick,frame);
            CollectionAssert.AreEqual(new[] {0,0,0},ClipFrames(44,7));
            Assert.IsTrue(origins.Exists(p=>p.x==-3 && p.z==-2));
            Assert.IsTrue(origins.Exists(p=>p.x==3 && p.z==-2));
            Assert.IsTrue(origins.Exists(p=>p.x==0 && p.z==0));

            var hits = System.Array.FindAll(frame.events,e=>e.kind=="hit" && e.spell=="tempest");
            Assert.AreEqual(3,hits.Length);
            foreach (var e in hits) e.predicted=true;
            marks.Apply(frame);
            Assert.AreEqual(0,marks.Revision);
            foreach (var e in hits) { e.predicted=false; e.seen=true; }
            marks.Apply(frame);
            Assert.IsTrue(marks.Burned(-3,2));
            Assert.IsTrue(marks.Burned(3,2));
            Assert.IsTrue(marks.Burned(0,0));
            Assert.IsFalse(marks.Burned(0,2),"The gap between strikes must stay clear");
            Assert.IsFalse(marks.Burned(0,4),"The caster's position is not a strike");
            frame.zones=new[] { new ZoneState {kind="heal",x=-3,z=2,r=2} };
            marks.Apply(frame);
            Assert.IsFalse(marks.Burned(-3,2));
            Assert.IsTrue(marks.Burned(3,2));
        }

        [TestCase(1.65f)]
        [TestCase(5f)]
        [TestCase(10f)]
        public void ScorchRimsAreChippedWithinTheirRadius(float radius)
        {
            var marks = new GroundMarks();
            var frame = Empty();
            frame.zones=new[] { new ZoneState {kind="fire",x=-1,r=radius} };
            marks.Apply(frame);
            byte[] original=marks.Pixels;
            marks.Clear();
            marks.Apply(frame);
            CollectionAssert.AreEqual(original,marks.Pixels,"Reconstructed fire must have the same silhouette");

            // A healing circle bisects the mark. Its edge must not inherit the
            // roughness of the burned rim or disturb any pixels beyond it.
            frame.zones=new[] { new ZoneState {kind="heal",x=3.8,r=4.8} };
            marks.Apply(frame);
            int holes=0, band=0, flecks=0, edge=0;
            const float texel = 48f/GroundMarks.Size;
            for (int i=0; i<original.Length; i++)
            {
                float x=(i%GroundMarks.Size+.5f)*texel-24, z=(i/GroundMarks.Size+.5f)*texel-24;
                float d=((x+1)*(x+1)+z*z)/(radius*radius);
                byte value=original[i];
                if (d>1 && value!=0) Assert.Fail($"Fire outside its radius at {x},{z}");
                if (d<.5f*.5f && value!=255) Assert.Fail($"Hole in the core at {x},{z}");
                if (d>.73f*.73f && d<.85f*.85f) { band++; if (value==0) holes++; }
                if (d>.9f*.9f && d<=1) { edge++; if (value>127) flecks++; }
                bool healed=(x-3.8f)*(x-3.8f)+z*z<=4.8f*4.8f;
                if (marks.Pixels[i]!=(healed ? 0 : value)) Assert.Fail($"Wrong healing footprint at {x},{z}");
            }
            Assert.Greater(holes,band/10,"Leave unburned notches inside the rim");
            Assert.Greater(flecks,edge/25,"Keep charred flecks near the outer edge");
        }

        [Test]
        public void HealingRestoresOnlyItsCircleAndIceLeavesNoMark()
        {
            var marks = new GroundMarks();
            var frame = Empty();
            var blast = new BattleEvent {kind="burst",spell="bomb",x=4,z=-6,r=5,predicted=true};
            frame.events=new[] { blast };
            marks.Apply(frame);
            Assert.IsFalse(marks.Burned(4,-6));
            blast.predicted=false;
            marks.Apply(frame);
            Assert.IsTrue(marks.Burned(4,-6));
            Assert.IsTrue(marks.Burned(7,-6));
            int revision = marks.Revision;
            marks.Apply(frame);
            Assert.AreEqual(revision,marks.Revision,"Repeated impacts must not darken existing marks");

            var ice = new ZoneState {kind="ice",spell="blizzard",x=4,z=-6,r=11,duration=9,left=8};
            frame.events=new[] {
                new BattleEvent {kind="burst",spell="frost",x=-4,z=-6,r=.85},
                new BattleEvent {kind="heal",amount=5,x=4,z=-6}
            };
            frame.zones=new[] {ice,new ZoneState {kind="ice",spell="ice",x=-4,z=-6,r=6,duration=8,left=7}};
            marks.Apply(frame);
            Assert.AreEqual(revision,marks.Revision,"Ice and single-target healing leave terrain unchanged");
            Assert.IsFalse(marks.Burned(-4,-6));
            Assert.IsTrue(marks.Burned(4,-6));

            var heal = new ZoneState {kind="heal",spell="heal",x=1,z=-6,r=4.8,duration=5,left=4};
            var trail = new ZoneState {kind="fire",spell="trail",x=1,z=-6,r=1.65,duration=3,left=2};
            frame.events=System.Array.Empty<BattleEvent>();
            frame.zones=new[] {heal,trail};
            marks.Apply(frame);
            Assert.IsFalse(marks.Burned(1,-6),"Healing wins even when listed before a fire zone");
            Assert.IsFalse(marks.Burned(4,-6));
            Assert.IsTrue(marks.Burned(7,-6));
            frame.zones=new[] {trail};
            marks.Apply(frame);
            Assert.IsTrue(marks.Burned(1,-6));
            Assert.IsFalse(marks.Burned(4,-6));
            marks.Apply(Empty());
            Assert.IsTrue(marks.Burned(1,-6));
            Assert.IsTrue(marks.Burned(7,-6));
        }

        [Test]
        public void SingularityContractsBeforeItsAuthoritativeBurst()
        {
            effects=VisualPrefabTests.SpellInstance(camera);
            var match=Cast("blackhole");
            Step(match,30);
            Assert.Greater(Read(),0);
            Assert.AreEqual(0,patterns[0].y);
            float width=sizes[0].z;
            Step(match,89);
            Assert.Greater(Read(),0);
            Assert.Less(sizes[0].z,width);
            var frame=Step(match,1);
            Assert.IsTrue(System.Array.Exists(frame.events,e=>e.kind=="burst" && e.spell=="blackhole" && e.r==10));
            Step(match,30);
            Assert.AreEqual(0,Read());
        }

        [TestCase("meteor")]
        [TestCase("geyser")]
        public void EruptionPlaysOnceWhileTheFloorRemainsDangerous(string spell)
        {
            effects=VisualPrefabTests.SpellInstance(camera);
            var match=Cast(spell);
            var frames=new List<int>();
            for (int tick=0; tick<210; tick++)
            {
                var state=Step(match,1);
                var seen=ClipFrames(21,13);
                Assert.LessOrEqual(seen.Count,1);
                if (seen.Count>0 && (frames.Count==0 || seen[0]!=frames[frames.Count-1])) frames.Add(seen[0]);
                CollectionAssert.IsEmpty(ClipFrames(122,14));
                if (System.Array.Exists(state.zones,z=>z.kind=="fire")) Assert.Greater(Read("Decals"),0);
            }
            CollectionAssert.AreEqual(System.Linq.Enumerable.Range(0,13),frames);
        }

        [Test]
        public void EachTrailStampPlaysOnceStartingAtItsOwnAge()
        {
            effects=VisualPrefabTests.SpellInstance(camera);
            var frame=Empty();
            var first=new ZoneState {kind="fire",spell="trail",duration=3,r=1.65};
            var next=new ZoneState {kind="fire",spell="trail",duration=3,r=1.65,x=2};
            frame.zones=new[]{first,next};
            for (int i=0; i<14; ++i)
            {
                next.left=3-(i+.5)/14;
                first.left=next.left-1;
                effects.Tick(.033f,frame);
                CollectionAssert.AreEqual(new[]{i},ClipFrames(122,14));
                Assert.AreEqual(2,origins[0].x);
            }
            next.left=2;
            effects.Clear();
            effects.Tick(.033f,frame);
            Assert.AreEqual(0,Read());
            Assert.AreEqual(4,Read("Decals"));
        }

        [TestCase("ice",6)]
        [TestCase("blizzard",11)]
        public void IceIsAStationarySurfaceWithoutAClip(string spell,double radius)
        {
            effects=VisualPrefabTests.SpellInstance(camera);
            var frame=Empty();
            var ice=new ZoneState {kind="ice",spell=spell,duration=8,r=radius,color="#91ecff"};
            frame.zones=new[]{ice};
            foreach (double left in new[]{8,4,.1})
            {
                ice.left=left;
                effects.Tick(.12f,frame);
                Assert.AreEqual(0,Read());
                Assert.AreEqual(2,Read("Decals"));
                var colors=effects.decals.GetComponent<MeshFilter>().sharedMesh.colors;
                Assert.AreEqual(1,colors[0].a);
                Assert.AreEqual(.93f,colors[4].a);
                Assert.AreEqual(new Vector4((float)(.17/radius),.89f,-1,0),patterns[4]);
                Assert.AreEqual(radius,sizes[4].z);
                Assert.AreEqual(radius,sizes[4].w);
            }
        }

        [Test]
        public void WhirlpoolKeepsTheBlueFunnelDistinctFromTheBlackHole()
        {
            effects=VisualPrefabTests.SpellInstance(camera);
            var frame=Empty();
            var vortex=new ZoneState {kind="vortex",spell="vortex",duration=3,left=2,r=6};
            frame.zones=new[]{vortex};
            effects.Tick(.03f,frame);
            CollectionAssert.AreEqual(new[]{0},ClipFrames(141,1));
            CollectionAssert.IsEmpty(ClipFrames(200,8));
            var mesh=effects.sprites.GetComponent<MeshFilter>().sharedMesh;
            var colors=mesh.colors;
            Assert.AreEqual(.45f,colors[0].a,.001);
            int vertices=Read()*4;
            for (int i=4;i<vertices;i+=4)
                Assert.That(colors[i].a,Is.InRange(0f,.6f));
            var mote=origins[4];
            vortex.left-=.1;
            effects.Tick(.1f,frame);
            CollectionAssert.AreEqual(new[]{0},ClipFrames(141,1));
            Assert.AreNotEqual(mote,origins[4]);
            vortex.left=.1;
            effects.Tick(.1f,frame);
            Assert.AreEqual(.135f,mesh.colors[0].a,.001);
            vortex.spell="blackhole";
            vortex.left=2;
            effects.Tick(.1f,frame);
            CollectionAssert.IsEmpty(ClipFrames(141,1));
            Assert.AreEqual(1,ClipFrames(200,8).Count);
            Assert.AreEqual(1,mesh.colors[0].a);
            Assert.AreEqual(2,Read("Decals"));
            Assert.AreEqual(-4,patterns[4].z);
        }

        [TestCase("meteor")]
        [TestCase("fire")]
        [TestCase("ice")]
        [TestCase("mine")]
        [TestCase("portal")]
        public void ZoneProjectsPackRingAtSnapshotRadius(string kind)
        {
            effects=VisualPrefabTests.SpellInstance(camera);
            var state=Empty();
            var zone=new ZoneState {kind=kind,x=2,z=4,r=3.25,duration=4,left=2};
            state.zones=new[]{zone};
            foreach (double radius in new[]{3.25,.75})
            {
                zone.r=radius;
                effects.Tick(.03f,state);
                Assert.Greater(Read("Decals"),0);
                Assert.AreEqual(new Vector3(2,.063f,-4),origins[0]);
                Assert.AreEqual(new Vector4(3,6,0,0),patterns[0]);
                Assert.AreEqual(radius,sizes[0].z);
                Assert.AreEqual(radius,sizes[0].w);
            }
        }

        [Test]
        public void MissingPackDoesNotStartProceduralEffects()
        {
            effects=VisualPrefabTests.SpellInstance(camera);
            effects.sheet=null;
            Assert.Throws<System.InvalidOperationException>(()=>effects.Bind(camera));
        }

        [Test]
        public void ShieldUsesTheIconPassAndBeamAndReticleKeepTheirAnchors()
        {
            effects=VisualPrefabTests.SpellInstance(camera);
            var state = Empty();
            state.players=new[] {new PlayerState {id="a",alive=true,shield=8}};
            effects.Tick(.03f,state);
            Assert.AreEqual(0,Read());
            Assert.AreEqual(1,Read("Conditions"));
            Assert.AreEqual(0,Read("Decals"));
            effects.Reticle(true,new Vector3(3,2,-5),true);
            effects.Push(new[] {new BattleEvent {kind="beam",spell="ray",x=-1,z=1,x2=2,z2=-4}});
            effects.Tick(.03f,state);
            Assert.AreEqual(3,Read("Ribbons"));
            Assert.AreEqual(new Vector3(-1,0,-1),origins[0]);
            Assert.AreEqual(new Vector4(2,0,4,1),patterns[0]);
            Assert.AreEqual(3,Read("Decals"));
            Assert.AreEqual(new Vector3(3,.045f,-5),origins[0]);
        }
    }
}
