using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace SpellBrawl.Tests
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class MageModelTests
    {
        internal static readonly (string name, int outfit, int palette, float height)[] Heroes =
        {
            ("Lotti",170,3,1.87f),
            ("Cannoli",220,2,2.40f),
            ("Grimhay",131,0,2.63f),
            ("Pixelia",132,5,2.19f),
            ("Morrow",133,0,2.38f),
            ("Pebble",134,1,1.86f),
            ("Otto",135,2,2.05f),
            ("Pippik",136,3,1.99f),
            ("Vulkrel",137,4,2.61f),
            ("Kiki",138,5,2.05f),
            ("Crankbox",139,0,2.14f),
            ("Cedric",140,1,1.98f),
            ("Nora",141,2,2.39f),
            ("Haruto",142,3,2.18f),
            ("Kheper",143,4,2.58f),
            ("Orin",145,0,2.13f),
            ("Pietro",146,1,2.16f),
            ("Grubba",147,2,2.28f),
            ("Tovan",148,3,2.4f),
            ("Hamish",149,4,2.37f),
            ("Mirell",150,5,2.04f),
            ("Buzzy",151,0,2.11f),
            ("Pippa",152,1,2.02f),
            ("Gaspard",153,2,2.44f),
            ("Chamomile",154,3,1.89f),
            ("Mochi",155,4,2.1f)
        };

        static MageCharacter Active(MageModel mage) => mage.Current;

        static Transform Bone(MageCharacter hero, string name) => hero.bones.Single(b => b.name == name);

        internal static float Property(Renderer renderer, string name)
        {
            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            return block.HasFloat(name) ? block.GetFloat(name) : renderer.sharedMaterial.GetFloat(name);
        }

        static IEnumerable<int> Outfits() => Heroes.Select(hero => hero.outfit);

        static IEnumerable<TestCaseData> HeroPrefabs()
        {
            foreach (var hero in Heroes)
            {
                yield return new TestCaseData(hero.outfit,false);
                yield return new TestCaseData(hero.outfit,true);
            }
        }

        internal static MageModel Prefab(bool preview)
        {
            string name = preview ? "Mage Preview" : "Mage";
            return AssetDatabase.LoadAssetAtPath<GameObject>("Assets/SpellBrawl/Prefabs/Models/"+name+".prefab")
                .GetComponent<MageModel>();
        }

        static MageModel Create(int outfit, bool preview)
        {
            var mage = Object.Instantiate(Prefab(preview));
            mage.Configure(OutfitCode.Palette(outfit),outfit,false);
            return mage;
        }

        static MeshRenderer[] Images(MageModel mage) => mage.trailRenderers
            .Where(renderer => renderer.enabled && renderer.gameObject.activeInHierarchy).ToArray();

        [TestCase(false)]
        [TestCase(true)]
        public void ReconfigureRestoresAuthoredMaterialsAndPoseAfterDeath(bool preview)
        {
            var mage = Create(220,preview);
            try
            {
                var scale = mage.transform.localScale;
                var renderers = mage.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                var originals = renderers.Select(r => r.sharedMaterial).ToArray();
                var first = Active(mage);
                mage.Configure(2,220,true);
                mage.Tick(0,.1f,5,accelerated:true,veiled:true,rage:true);
                mage.Cast();
                mage.transform.position = Vector3.right;
                mage.Tick(.1f,.1f,5,accelerated:true,veiled:true,rage:true);
                if (!preview) Assert.IsNotEmpty(Images(mage));
                mage.Tick(.4f,.1f,death:1);
                Assert.IsFalse(mage.body.gameObject.activeSelf);
                var fallen = Bone(first,"Head").position;

                mage.Configure(3,170,true);
                Assert.IsTrue(mage.body.gameObject.activeSelf);
                Assert.AreEqual(scale,mage.transform.localScale);
                Assert.IsFalse(first.gameObject.activeSelf);
                Assert.IsTrue(Active(mage).gameObject.activeInHierarchy);
                Assert.IsEmpty(Images(mage));
                mage.gameObject.SetActive(false);
                mage.Configure(2,220,false);
                Assert.IsFalse(mage.gameObject.activeSelf);
                mage.gameObject.SetActive(true);
                Assert.IsTrue(first.gameObject.activeInHierarchy);
                Assert.AreEqual(Vector3.right,mage.transform.position);
                CollectionAssert.AreEqual(originals,renderers.Select(r => r.sharedMaterial));
                Assert.Greater(Vector3.Distance(fallen,Bone(first,"Head").position),.1f);
                Assert.AreEqual(1,Property(first.surface,"_Opacity"));
                Assert.AreEqual(Vector4.zero,Glow(first.surface));
                Assert.AreEqual(0,Property(first.surface,"_Rage"));
                Assert.AreEqual(preview ? 2 : 0,Property(first.surface,"_Stage"));
            }
            finally { Object.DestroyImmediate(mage.gameObject); }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void BattlePrefabHasFourHeroEchoSlots(bool preview)
        {
            var mage = Prefab(preview);
            if (preview)
            {
                Assert.IsEmpty(mage.trailRenderers);
                return;
            }
            Assert.IsNotNull(mage.shadow.GetComponent<MeshRenderer>().sharedMaterial);
            Assert.AreEqual(4,mage.trailRenderers.Length);
            foreach (var renderer in mage.trailRenderers)
            {
                Assert.AreEqual("SpellBrawl/MageEcho",renderer.sharedMaterial.shader.name);
                Assert.IsTrue(renderer.sharedMaterial.HasProperty("_MainTex"));
                Assert.IsFalse(renderer.sharedMaterial.HasProperty("_Sheet"));
            }
        }

        [Test]
        public void ReconfigureClearsAndReusesTheHeroTrail()
        {
            var mage = Create(220,false);
            try
            {
                void Move()
                {
                    mage.Tick(0,.1f,5,accelerated:true);
                    mage.transform.position += Vector3.right;
                    mage.Tick(.1f,.1f,5,accelerated:true);
                }
                var children = mage.transform.childCount;
                var renderers = mage.trailRenderers.ToArray();
                Assert.AreEqual(4,mage.trailRenderers.Distinct().Count());
                foreach (var renderer in mage.trailRenderers)
                {
                    Assert.IsFalse(renderer.enabled);
                    Assert.IsFalse(renderer.gameObject.activeSelf);
                    Assert.IsNull(renderer.GetComponent<MeshFilter>().sharedMesh);
                    Assert.IsTrue(AssetDatabase.Contains(renderer.sharedMaterial));
                }
                Move();
                var original = Images(mage).Single();
                var poses = renderers.Select(r => r.GetComponent<MeshFilter>().sharedMesh).ToArray();
                Assert.AreEqual(4,poses.Distinct().Count());
                Assert.IsTrue(poses.All(mesh => mesh && !AssetDatabase.Contains(mesh)));
                Assert.AreEqual(mage.Current.surface.sharedMesh.vertexCount,poses[0].vertexCount);
                mage.Configure(3,170,true);
                Assert.IsTrue(poses.All(mesh => !mesh));
                Assert.IsFalse(original.enabled);
                Assert.IsFalse(original.HasPropertyBlock());
                Assert.IsNull(original.GetComponent<MeshFilter>().sharedMesh);
                Move();
                var image = Images(mage).Single();
                Assert.AreSame(original,image);
                Assert.AreEqual(mage.Current.surface.sharedMesh.vertexCount,image.GetComponent<MeshFilter>().sharedMesh.vertexCount);
                Assert.AreEqual(children,mage.transform.childCount);
                CollectionAssert.AreEqual(renderers,mage.trailRenderers);
                Assert.AreEqual(2,mage.body.childCount);
                var block = new MaterialPropertyBlock();
                image.GetPropertyBlock(block);
                Assert.AreEqual(1,block.GetFloat("_Stage"));
                Assert.AreSame(mage.Current.surface.sharedMaterial.mainTexture,block.GetTexture("_MainTex"));
            }
            finally { Object.DestroyImmediate(mage.gameObject); }
        }

        [Test]
        public void ScenePreviewSwitchesHeroesWithoutReplacingMaterials()
        {
            var mage = Object.Instantiate(Prefab(false));
            try
            {
                mage.previewCharacter = OutfitCode.Character(131);
                var material = mage.characters[mage.previewCharacter-1].surface.sharedMaterial;
                mage.previewDaylight = true;
                mage.RefreshPreview();
                var surface = mage.Current.surface;
                Assert.AreEqual("Grimhay",surface.name);
                Assert.AreSame(surface,mage.GetComponentsInChildren<SkinnedMeshRenderer>().Single());
                Assert.AreSame(material,surface.sharedMaterial);
                Assert.AreEqual(1,Property(surface,"_Stage"));
                mage.Configure(3,170,false);
                Assert.AreSame(material,surface.sharedMaterial);
                Assert.IsFalse(surface.gameObject.activeInHierarchy);
                Assert.AreEqual(0,Property(Active(mage).surface,"_Stage"));
            }
            finally { Object.DestroyImmediate(mage.gameObject); }
        }

        [TestCaseSource(nameof(Outfits))]
        public void SpeedTrailPreservesTheHeroPoseInWorldSpace(int outfit)
        {
            var mage = Create(outfit,false);
            try
            {
                var origin = new Vector3(3, 0, -6);
                var facing = Quaternion.Euler(0,37,0);
                mage.transform.SetPositionAndRotation(origin,facing);
                var surface = mage.Current.surface;
                surface.quality = SkinQuality.Bone4;
                mage.Tick(0,0,9,accelerated:true,veiled:true);
                Assert.IsEmpty(Images(mage));
                var image = mage.trailRenderers[0];
                var mesh = image.GetComponent<MeshFilter>().sharedMesh;
                var pose = mesh.vertices;
                var source = surface.sharedMesh;
                Assert.AreEqual(source.vertexCount,pose.Length);
                Assert.IsTrue(mesh.uv.SequenceEqual(source.uv));

                // Independently skin a high vertex to catch missing or doubled
                // parent scale and a snapshot of the bind pose instead of the run.
                var vertices = source.vertices;
                int top = 0;
                for (int i=1; i<vertices.Length; ++i)
                    if (vertices[i].y > vertices[top].y) top = i;
                var bind = source.bindposes;
                var w = source.boneWeights[top];
                Vector3 Skin(int bone) => mage.Current.bones[bone].TransformPoint(bind[bone].MultiplyPoint3x4(vertices[top]));
                var expected = Skin(w.boneIndex0)*w.weight0 + Skin(w.boneIndex1)*w.weight1 +
                    Skin(w.boneIndex2)*w.weight2 + Skin(w.boneIndex3)*w.weight3;
                mage.Cast();
                var block = new MaterialPropertyBlock();
                float alpha = .2f;
                for (int i=1; i<=3; ++i)
                {
                    mage.transform.SetPositionAndRotation(origin+Vector3.right*i,Quaternion.Euler(0,i*54,0));
                    mage.Tick(i*.1f,.1f,9,accelerated:true,rage:i>=2);
                    Assert.IsTrue(image.enabled);
                    image.GetPropertyBlock(block);
                    Assert.AreSame(surface.sharedMaterial.mainTexture,block.GetTexture("_MainTex"));
                    Assert.That(block.GetFloat("_Opacity"),Is.GreaterThan(0f).And.LessThan(alpha));
                    alpha = block.GetFloat("_Opacity");
                    // The oldest pose was captured under Veil. Later poses have
                    // full contrast even while that first one is fading out.
                    Assert.AreEqual(.57f*.2f*(1-i*.1f/.33f),alpha,.0001f);
                    if (i > 1)
                        Assert.AreEqual(.57f*(1-.1f/.33f),Property(mage.trailRenderers[i-1],"_Opacity"),.0001f);
                    Assert.Less(Vector3.Distance(origin,image.transform.position),.0001f);
                    Assert.Less(Quaternion.Angle(facing,image.transform.rotation),.1f);
                    Assert.Less(Vector3.Distance(expected,image.transform.TransformPoint(pose[top])),.001f);
                }
                Assert.IsTrue(pose.SequenceEqual(mesh.vertices));
                Assert.AreEqual(3,Images(mage).Length);
                Assert.IsFalse(pose.SequenceEqual(mage.trailRenderers[1].GetComponent<MeshFilter>().sharedMesh.vertices));
                mage.transform.position += Vector3.right;
                mage.Tick(.4f,.1f,9,accelerated:true);
                Assert.AreSame(mesh,image.GetComponent<MeshFilter>().sharedMesh);
                Assert.IsFalse(image.enabled);
                mage.Tick(.8f,.4f);
                Assert.IsEmpty(Images(mage));
            }
            finally { Object.DestroyImmediate(mage.gameObject); }
        }

        [Test]
        public void TrailSkipsStationaryMagesAndClearsOnBlinkAndDeath()
        {
            var mage = Create(220,false);
            try
            {
                for (int i = 0; i < 10; ++i) mage.Tick(i*.1f, .1f, accelerated:true);
                Assert.IsEmpty(Images(mage));
                mage.transform.position += Vector3.right;
                mage.Tick(1, .1f, 10, accelerated:true);
                Assert.IsNotEmpty(Images(mage));
                mage.transform.position += Vector3.right * 11;
                mage.Tick(1.1f, .1f, accelerated:true);
                Assert.IsEmpty(Images(mage));
                mage.transform.position += Vector3.right;
                mage.Tick(1.2f, .1f, 10, accelerated:true);
                Assert.IsNotEmpty(Images(mage));
                mage.Tick(1.3f, .1f, death:0);
                Assert.IsEmpty(Images(mage));
            }
            finally { Object.DestroyImmediate(mage.gameObject); }
        }

        static Vector4 Glow(Renderer renderer)
        {
            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            return block.GetVector("_StatusGlow");
        }

        [TestCaseSource(nameof(Outfits))]
        public void VeilBlendsTheHeroAndRageAddsARimAndScale(int outfit)
        {
            var mage = Create(outfit,false);
            try
            {
                var surface = Active(mage).surface;
                var solid = surface.sharedMaterial;
                var original = mage.transform.localScale;
                Assert.AreEqual(solid.GetFloat("_Height")*original.y,mage.StandingHeight,.001f);
                mage.Tick(1,.1f,veiled:true);
                Assert.IsEmpty(Images(mage));
                Assert.IsTrue(surface.enabled);
                var ghost = surface.sharedMaterial;
                Assert.AreEqual("SpellBrawl/VeiledHero",ghost.shader.name);
                Assert.Greater(ghost.renderQueue,3000);
                Assert.AreSame(solid.mainTexture,ghost.mainTexture);
                Assert.AreEqual(.2f,Property(surface,"_Opacity"));
                Assert.AreEqual(0,Property(surface,"_Rage"));
                mage.Tick(1.1f,.1f,veiled:true,rage:true);
                Assert.AreEqual(original*2,mage.transform.localScale);
                Assert.AreEqual(1,Property(surface,"_Rage"));
                Assert.AreSame(ghost,surface.sharedMaterial);
                Assert.AreEqual(.2f,Property(surface,"_Opacity"));
                mage.Tick(1.2f,.1f,rage:true);
                Assert.AreSame(solid,surface.sharedMaterial);
                Assert.AreEqual(1,Property(surface,"_Opacity"));
                Assert.AreEqual(1,Property(surface,"_Rage"));
                mage.Tick(1.3f,.1f);
                Assert.AreEqual(original,mage.transform.localScale);
                Assert.AreEqual(0,Property(surface,"_Rage"));
                mage.Tick(1.4f,.1f,veiled:true);
                Assert.AreSame(ghost,surface.sharedMaterial);
                mage.ClearEffects();
                Assert.AreSame(solid,surface.sharedMaterial);
            }
            finally { Object.DestroyImmediate(mage.gameObject); }
        }

        [Test]
        public void ProtectionAndIceRimsExpireIndependently()
        {
            var mage = Create(170,false);
            try
            {
                var surface = Active(mage).surface;
                mage.Tick(0,0,shielded:true);
                Assert.AreEqual(new Vector4(1,0,0,0),Glow(surface));
                mage.Tick(.1f,.1f,shielded:true,rage:true);
                Assert.AreEqual(Vector4.zero,Glow(surface));
                Assert.AreEqual(1,Property(surface,"_Rage"));
                mage.Tick(.2f,.1f,shielded:true,reflecting:true,freeze:0);
                Assert.AreEqual(new Vector4(1,1,.65f,0),Glow(surface));
                mage.Tick(.3f,.1f,reflecting:true,freeze:1);
                Assert.AreEqual(new Vector4(0,1,1,0),Glow(surface));
                mage.Tick(.4f,.1f,reflecting:true);
                Assert.AreEqual(new Vector4(0,1,0,0),Glow(surface));
                mage.Tick(.5f,.1f,death:0);
                Assert.AreEqual(Vector4.zero,Glow(surface));
            }
            finally { Object.DestroyImmediate(mage.gameObject); }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RunningJumpAndStrikeMoveSkinnedLimbs(bool preview)
        {
            var mage = Create(170,preview);
            try
            {
                var point = new Vector3(3,1,-2);
                mage.transform.SetPositionAndRotation(point,Quaternion.Euler(0,137,0));
                foreach (var hero in Heroes)
                {
                    mage.Configure(hero.palette,hero.outfit,false);
                    var actor = Active(mage);
                    var leg = Bone(actor,"LeftUpLeg");
                    var arms = new[] { Bone(actor,"LeftArm"),Bone(actor,"RightArm") };
                    float t = 0;
                    const float dt = 1f/12;
                    void Step(float speed, float air) => mage.Tick(t+=dt,dt,speed,air);

                    var idle = leg.localRotation;
                    float stride = 0;
                    for (int key=0; key<6; key++)
                    {
                        Step(5,0);
                        stride = Mathf.Max(stride,Quaternion.Angle(idle,leg.localRotation));
                    }
                    Assert.Greater(stride,10,hero.name+" run");
                    var run = leg.localRotation;
                    Step(0,.5f);
                    Step(0,1);
                    Assert.Greater(Quaternion.Angle(run,leg.localRotation),5,hero.name+" jump");
                    Step(0,0);
                    var rest = arms.Select(arm => arm.localRotation).ToArray();
                    mage.Cast();
                    float swing = 0;
                    for (int key=0; key<5; key++)
                    {
                        Step(0,0);
                        for (int i=0; i<arms.Length; i++)
                            swing = Mathf.Max(swing,Quaternion.Angle(rest[i],arms[i].localRotation));
                    }
                    Assert.Greater(swing,10,hero.name+" attack");
                    Assert.AreEqual(point,mage.transform.position);
                    if (!preview) Assert.AreEqual(.032f,mage.shadow.position.y,.00001f);
                }
            }
            finally { Object.DestroyImmediate(mage.gameObject); }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void EveryCharacterPresetCanBeSelected(bool preview)
        {
            var mage = Create(170,preview);
            try
            {
                Assert.AreEqual(Heroes.Length,OutfitCode.Count);
                Assert.AreEqual(Heroes.Length,mage.characters.Length);
                void Check(int input, int id)
                {
                    var expected = Heroes[id-1];
                    // Ignore a mismatched client palette and arbitrary legacy bits.
                    mage.Configure((expected.palette+1)%6,input,false);
                    Assert.AreEqual(id,mage.Character);
                    Assert.AreEqual(expected.outfit,mage.Outfit);
                    Assert.AreEqual(expected.palette,mage.Skin);
                    Assert.AreEqual(expected.name,Active(mage).name);
                    Assert.AreSame(Active(mage),mage.GetComponentsInChildren<MageCharacter>().Single());
                    Assert.AreSame(Active(mage).surface,mage.body.GetComponentsInChildren<Renderer>().Single());
                    Assert.IsTrue(Active(mage).surface.enabled);
                }
                for (int id=1; id<=Heroes.Length; ++id)
                {
                    Assert.AreEqual(Heroes[id-1].outfit,OutfitCode.ForCharacter(id));
                    Check(Heroes[id-1].outfit,id);
                }
                Assert.AreEqual(Heroes.Length,mage.body.childCount);
                // Old profiles with a retired preset must reuse Lotti, even at the gap in the new codes.
                Check(117,1);
                Check(143,15);
                Check(144,1);
                Check(145,16);
                Check(130,1);
                Check(133,5);
                Check(155,26);
                Check(156,1);
                Check(255,2);
                Check(128,1);
                Check(64,1);
                Check(0,1);
                Check(63,1);
                Check(-1,1);
                Check(256,1);
            }
            finally { Object.DestroyImmediate(mage.gameObject); }
        }

        [TestCaseSource(nameof(HeroPrefabs))]
        public void HeroesUseWeightedMeshesAndPixelTextures(int outfit, bool preview)
        {
            var hero = Prefab(preview).characters[OutfitCode.Character(outfit)-1];
            var surface = hero.surface;
            var mesh = surface.sharedMesh;
            Assert.AreEqual(1,mesh.subMeshCount);
            Assert.That((int)mesh.GetIndexCount(0)/3,Is.InRange(3000,12000),hero.name);
            Assert.AreEqual(mesh.vertexCount,mesh.uv.Length);
            Assert.AreEqual(hero.name=="Morrow" ? 22 : 52,hero.bones.Length);
            Assert.AreEqual(hero.bones.Length,hero.bones.Select(b => b.name).Distinct().Count());
            Assert.IsTrue(hero.bones.All(b => b.IsChildOf(hero.transform)));
            Assert.AreEqual(hero.bones.Length,mesh.bindposes.Length);
            CollectionAssert.AreEqual(hero.bones,surface.bones);
            var weights = mesh.boneWeights;
            Assert.AreEqual(mesh.vertexCount,weights.Length);
            bool Valid(int index, float weight) => weight == 0 ||
                (weight > 0 && index >= 0 && index < hero.bones.Length);
            Assert.IsTrue(weights.All(w => Valid(w.boneIndex0,w.weight0) && Valid(w.boneIndex1,w.weight1)
                && Valid(w.boneIndex2,w.weight2) && Valid(w.boneIndex3,w.weight3)
                && Mathf.Abs(w.weight0+w.weight1+w.weight2+w.weight3-1) < .001f),hero.name);
            var material = surface.sharedMaterial;
            Assert.AreEqual("SpellBrawl/PixelHero",material.shader.name);
            Assert.AreEqual(120f,material.GetFloat("_PixelHeight"));
            var albedo = material.mainTexture;
            Assert.AreEqual(256,albedo.width);
            Assert.AreEqual(256,albedo.height);
            Assert.AreEqual(FilterMode.Point,albedo.filterMode);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void HeroesKeepAuthoredHeightsAndMotionClips(bool preview)
        {
            var characters = Prefab(preview).characters;
            for (int i=0; i<Heroes.Length; i++)
            {
                var actor = characters[i];
                Assert.AreEqual(Vector3.one,actor.transform.localScale);
                // A renderer's culling bounds can also include the extended attack and fall.
                var vertices = actor.surface.sharedMesh.vertices;
                float height = vertices.Max(v=>v.y)-vertices.Min(v=>v.y);
                Assert.AreEqual(Heroes[i].height,height,.025f,actor.name);
                var clips = actor.motion.clips;
                CollectionAssert.AreEqual(new[]{"Idle","Run","Jump","Attack","Death","Dance"},clips.Select(c=>c.name));
                Assert.AreEqual(46,clips[5].frames.Length,actor.name);
                foreach (var clip in clips)
                {
                    Assert.AreEqual(MageModel.PoseRate,clip.fps,actor.name+" "+clip.name);
                    Assert.Greater(clip.frames.Length,1,actor.name+" "+clip.name);
                }
            }
        }

        [Test]
        public void DanceOverridesStrikesAndMotionUntilTheEffectEnds()
        {
            var mage = Create(170,false);
            try
            {
                const float dt = 1f/MageModel.PoseRate;
                foreach (var hero in Heroes)
                {
                    mage.Configure(hero.palette,hero.outfit,false);
                    var actor = Active(mage);
                    var clips = actor.motion.clips;
                    var dance = clips[5].frames;
                    void CheckPose(HeroMotion.Frame pose)
                    {
                        Assert.AreEqual(pose.root,actor.bones[0].localPosition,hero.name);
                        for (int i=0; i<actor.bones.Length; ++i)
                            Assert.Less(Quaternion.Angle(pose.rotations[i],actor.bones[i].localRotation),.1f,hero.name);
                    }
                    mage.Tick(0,0,5);
                    mage.Cast();
                    // Everyone starts on the same beat, even the caster or a moving target.
                    for (int i=0; i<4*MageModel.PoseRate; ++i)
                    {
                        mage.Tick(i*dt,dt,i%2==0 ? 5 : 0,i%3==0 ? 1 : 0,dance:true);
                        if (i==0 || i==22 || i==dance.Length || i==47) CheckPose(dance[i%dance.Length]);
                    }
                    mage.Tick(4,.001f,5);
                    CheckPose(clips[1].frames[0]);
                    mage.Tick(5,dt,dance:true);
                    CheckPose(dance[0]);
                    mage.Tick(6,dt,death:0,dance:true);
                    CheckPose(clips[4].frames[0]);
                }
            }
            finally { Object.DestroyImmediate(mage.gameObject); }
        }

        [TestCase(true, 0f)]
        [TestCase(false, 2f)]
        public void DeathAnimatesTheRigBeforeFading(bool preview, float height)
        {
            var mage = Create(170,preview);
            try
            {
                mage.transform.position = Vector3.up*height;
                mage.Tick(0,.1f,5);
                mage.Cast();
                mage.Tick(.1f,.1f,5,height > 0 ? 1 : 0);
                var actor = Active(mage);
                var head = Bone(actor,"Head");
                var solid = actor.surface.sharedMaterial;
                mage.Tick(.2f,.1f,death:0);
                var impact = head.position;
                mage.Tick(.21f,.01f,death:.01f);
                Assert.AreEqual(impact,head.position);
                mage.Tick(1.7f,1.49f,death:.5f);
                Assert.IsTrue(actor.surface.gameObject.activeInHierarchy && actor.surface.enabled);
                Assert.Greater(Vector3.Distance(impact,head.position),.1f);
                float mid = Property(actor.surface,"_Opacity");
                Assert.Greater(mid,0);
                mage.Tick(2.9f,1.2f,death:.9f);
                Assert.That(Property(actor.surface,"_Opacity"),Is.GreaterThan(0f).And.LessThan(mid));
                Assert.AreEqual(height,mage.transform.position.y);
                Assert.AreEqual(0,mage.body.position.y,.001f);

                mage.Tick(3,.1f);
                Assert.AreEqual(Vector3.zero,mage.body.localPosition);
                Assert.IsTrue(actor.surface.gameObject.activeInHierarchy);
                Assert.AreSame(solid,actor.surface.sharedMaterial);
                Assert.AreEqual(1,Property(actor.surface,"_Opacity"));
            }
            finally { Object.DestroyImmediate(mage.gameObject); }
        }

        [TestCase(true, 0f)]
        [TestCase(false, 0f)]
        [TestCase(false, 2f)]
        public void DeathHidesTheWholeBodyAndCanBeReplayed(bool preview, float height)
        {
            var mage = Create(170,preview);
            try
            {
                var point = new Vector3(3,height,-6);
                mage.transform.SetPositionAndRotation(point,Quaternion.Euler(0,135,0));
                foreach (var hero in Heroes)
                {
                    mage.Configure(hero.palette,hero.outfit,false);
                    var actor = Active(mage);
                    var head = Bone(actor,"Head");
                    mage.Tick(0,0,death:0);
                    var impact = head.position;
                    mage.Tick(3,0,death:1);
                    Assert.IsFalse(mage.body.gameObject.activeSelf);
                    Assert.IsFalse(actor.surface.gameObject.activeInHierarchy);
                    Assert.AreEqual(point,mage.transform.position);
                    if (!preview) Assert.AreEqual(.032f,mage.shadow.position.y,1e-5f);

                    mage.Tick(4,0,death:0);
                    Assert.IsTrue(actor.surface.gameObject.activeInHierarchy);
                    Assert.Less(Vector3.Distance(impact,head.position),.001f);
                    Assert.AreEqual(1,Property(actor.surface,"_Opacity"));
                    mage.Tick(5,0);
                    Assert.AreEqual(Vector3.one,mage.body.localScale);
                    Assert.IsTrue(actor.surface.gameObject.activeInHierarchy);
                }
            }
            finally { Object.DestroyImmediate(mage.gameObject); }
        }

        [Test]
        public void CharacterSwitchRestoresTheRigAndClearsEffects()
        {
            var mage = Create(170,false);
            try
            {
                var scale = mage.transform.localScale;
                var first = mage.Current;
                Assert.AreEqual(1,mage.body.childCount);
                foreach (int i in Enumerable.Range(1,Heroes.Length).Append(1))
                {
                    int code = OutfitCode.ForCharacter(i);
                    mage.Configure(OutfitCode.Palette(code),code,false);
                    Assert.AreEqual(i,mage.Character);
                    if (i==1) Assert.AreSame(first,mage.Current);
                    var surface = Active(mage).surface;
                    Assert.IsTrue(surface.gameObject.activeInHierarchy);
                    Assert.AreEqual(scale,mage.transform.localScale);
                    Assert.AreEqual(1,Property(surface,"_Opacity"));
                    Assert.AreEqual(Vector4.zero,Glow(surface));
                    Assert.AreEqual(0,Property(surface,"_Rage"));
                    mage.Cast();
                    mage.Tick(.1f,.1f,5,.65f,veiled:true,rage:true);
                    Assert.AreEqual(1,Property(surface,"_Rage"));
                    mage.Tick(3,.1f,death:1);
                    Assert.IsFalse(surface.gameObject.activeInHierarchy);
                }
            }
            finally { Object.DestroyImmediate(mage.gameObject); }
        }

        [TestCase(60,true)]
        [TestCase(24,true)]
        [TestCase(60,false)]
        [TestCase(24,false)]
        public void TwelvePosesPerSecondHoldBetweenKeys(int fps, bool preview)
        {
            var mage = Create(170,preview);
            try
            {
                const int rate = 12;
                int hold = fps/rate;
                foreach (var hero in Heroes)
                foreach (string state in new[]{"idle","run","jump","attack","death","dance"})
                {
                    mage.Configure(hero.palette,hero.outfit,false);
                    if (state=="attack") mage.Cast();
                    var bones = Active(mage).bones;
                    Matrix4x4[] Pose() => bones.Select(b=>b.localToWorldMatrix).ToArray();
                    Matrix4x4[] key = null;
                    bool moved = false;
                    for (int n=0; n<6*hold; n++)
                    {
                        float t = (float)n/fps;
                        mage.Tick(t,n==0 ? 0 : 1f/fps,state=="run" ? 5 : 0,
                            state=="jump" ? .2f+1.5f*t : 0,state=="death" ? t/3 : -1,dance:state=="dance");
                        var pose = Pose();
                        if (n%hold == 0)
                        {
                            moved |= key != null && !key.SequenceEqual(pose);
                            key = pose;
                        }
                        else CollectionAssert.AreEqual(key,pose,hero.name+" "+state+" "+n);
                    }
                    Assert.IsTrue(moved,hero.name+" "+state);
                }
            }
            finally { Object.DestroyImmediate(mage.gameObject); }
        }

        [Test]
        public void CastingCanInterruptDeathPreview()
        {
            var mage = Create(170,true);
            try
            {
                var actor = Active(mage);
                var arm = Bone(actor,"RightArm");
                mage.Tick(0,0,death:.9f);
                var fallen = arm.rotation;
                mage.Cast();
                mage.Tick(.1f,.1f);
                Assert.IsTrue(actor.surface.gameObject.activeInHierarchy);
                Assert.AreEqual(1,Property(actor.surface,"_Opacity"));
                Assert.Greater(Quaternion.Angle(fallen,arm.rotation),5);
            }
            finally { Object.DestroyImmediate(mage.gameObject); }
        }

        [TestCaseSource(nameof(Outfits))]
        public void RepeatedSelectionsShareGeometryAndAlbedo(int outfit)
        {
            var a = Create(outfit,true);
            var b = Create(outfit,false);
            try
            {
                var first = Active(a);
                var second = Active(b);
                Assert.AreSame(first.motion,second.motion);
                Assert.AreSame(first.surface.sharedMesh,second.surface.sharedMesh);
                Assert.AreSame(first.surface.sharedMaterial,second.surface.sharedMaterial);
                Assert.AreSame(first.surface.sharedMaterial.mainTexture,second.surface.sharedMaterial.mainTexture);
                Assert.AreNotSame(Bone(first,"Hips"),Bone(second,"Hips"));
                Assert.AreEqual(2,Property(first.surface,"_Stage"));
                Assert.AreEqual(0,Property(second.surface,"_Stage"));
            }
            finally
            {
                Object.DestroyImmediate(a.gameObject);
                Object.DestroyImmediate(b.gameObject);
            }
        }
    }
}
