using System.Linq;
using NUnit.Framework;
using UnityEditor;
using SpellBrawl.Editor;
using UnityEngine;

namespace SpellBrawl.Tests
{
    public sealed class VisualPrefabTests
    {
        static ArenaView ArenaPrefab(string map) =>
            AssetDatabase.LoadAssetAtPath<GameObject>(VisualPrefabBuilder.ArenaPrefabPath(map)).GetComponent<ArenaView>();

        internal static ArenaView ArenaInstance(string map,Camera camera)
        {
            var arena = Object.Instantiate(ArenaPrefab(map));
            arena.Bind(camera);
            return arena;
        }

        static SpellView SpellPrefab =>
            AssetDatabase.LoadAssetAtPath<GameObject>(VisualPrefabBuilder.SpellPrefabPath).GetComponent<SpellView>();

        internal static SpellView SpellInstance(Camera camera)
        {
            var effects = Object.Instantiate(SpellPrefab);
            effects.Bind(camera);
            return effects;
        }

        [TestCase(true)]
        [TestCase(false)]
        public void WardrobeAndBattleShareRiggedHeroPrefabs(bool preview)
        {
            var prefab = MageModelTests.Prefab(preview);
            Assert.IsTrue(PrefabUtility.IsPartOfPrefabAsset(prefab));
            Assert.IsNotNull(prefab.shadow.GetComponent<MeshFilter>().sharedMesh);
            Assert.AreEqual("SpellBrawl/MageGlow",prefab.shadow.GetComponent<MeshRenderer>().sharedMaterial.shader.name);
            Assert.IsEmpty(AssetDatabase.GetDependencies(AssetDatabase.GetAssetPath(prefab))
                .Where(path => path.StartsWith("Assets/SpellBrawl/Art/Textures/Models/")));
            var heroes = MageModelTests.Heroes;
            Assert.AreEqual(heroes.Length,prefab.characters.Length);
            Assert.IsEmpty(prefab.GetComponentsInChildren<MageCharacter>(true));
            Assert.AreEqual(0,prefab.body.childCount);
            Assert.AreEqual(heroes.Length,prefab.characters.Distinct().Count());
            for (int i=0; i<heroes.Length; ++i)
            {
                var actor = prefab.characters[i];
                string path = "Assets/SpellBrawl/Art/OpenGame/"+heroes[i].name;
                Assert.AreEqual(heroes[i].name,actor.name);
                Assert.IsTrue(PrefabUtility.IsPartOfPrefabAsset(actor));
                Assert.IsTrue(actor.gameObject.activeSelf);
                Assert.AreEqual(path+".prefab",AssetDatabase.GetAssetPath(actor));
                Assert.AreSame(actor.surface,actor.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single());
                Assert.AreEqual(path+".asset",AssetDatabase.GetAssetPath(actor.surface.sharedMesh));
                Assert.AreEqual(path+".poses.asset",AssetDatabase.GetAssetPath(actor.motion));
                var material = actor.surface.sharedMaterial;
                Assert.AreEqual(path+".mat",AssetDatabase.GetAssetPath(material));
                Assert.AreEqual(path+".png",AssetDatabase.GetAssetPath(material.mainTexture));
            }
        }

        [Test]
        public void GroundMarksAffectOnlyOneArenaAndClearOnRebind()
        {
            var camera = new GameObject("Test eye").AddComponent<Camera>();
            var one = ArenaInstance("arena",camera);
            var other = ArenaInstance("arena",camera);
            try
            {
                Texture Mask(ArenaView view,string layer) =>
                    view.transform.Find(layer).GetComponent<MeshRenderer>().sharedMaterial.GetTexture("_Scorch");
                var marks = new GroundMarks();
                marks.Apply(new MatchState {
                    events = new[] {new BattleEvent {kind="burst",spell="bomb",r=5,x=-6,z=8}}
                });
                one.Paint(marks);
                var mask = (Texture2D)Mask(one,"Ground");
                Assert.AreEqual(TextureFormat.R8,mask.format);
                Assert.AreEqual(FilterMode.Point,mask.filterMode);
                Assert.AreEqual(1,mask.GetPixelBilinear(.5f-6f/48,.5f+8f/48).r,.001);
                Assert.AreEqual(0,mask.GetPixelBilinear(.5f-6f/48,.5f-8f/48).r,.001);
                Assert.AreSame(mask,Mask(one,"Meadow"));
                Assert.AreSame(mask,Mask(one,"Wildflowers"));
                Assert.AreNotSame(mask,Mask(other,"Ground"));
                Assert.AreNotSame(mask,Mask(ArenaPrefab("arena"),"Ground"));
                one.Bind(camera);
                Assert.AreNotSame(mask,Mask(one,"Ground"));
                one.Paint(marks);
                Assert.AreSame(mask,Mask(one,"Ground"));
                marks.Clear();
                one.Paint(marks);
                Assert.AreNotSame(mask,Mask(one,"Ground"));
            }
            finally
            {
                Object.DestroyImmediate(one.gameObject);
                Object.DestroyImmediate(other.gameObject);
                Object.DestroyImmediate(camera.gameObject);
            }
        }

        [Test]
        public void SeparateArenasShareStaticMeshesButCanShrinkIndependently()
        {
            var source = ArenaPrefab("isles");
            Assert.IsTrue(PrefabUtility.IsPartOfPrefabAsset(source));
            var camera = new GameObject("Test eye").AddComponent<Camera>();
            var one = ArenaInstance("isles",camera);
            var two = ArenaInstance("isles",camera);
            try
            {
                Mesh MeshOf(ArenaView view,string part) =>
                    view.transform.Find(part).GetComponent<MeshFilter>().sharedMesh;
                Material Ground(ArenaView view) =>
                    view.transform.Find("Ground").GetComponent<Renderer>().sharedMaterial;

                var count = MeshOf(source,"Shore").GetIndexCount(0);
                one.Tick(1,14);
                Assert.AreSame(MeshOf(source,"Meadow"),MeshOf(one,"Meadow"));
                Assert.AreNotSame(MeshOf(source,"Shore"),MeshOf(one,"Shore"));
                Assert.AreNotSame(Ground(one), Ground(two));
                Assert.Less(MeshOf(one,"Shore").GetIndexCount(0),count);
                Assert.AreEqual(count, MeshOf(source,"Shore").GetIndexCount(0));
                Assert.AreEqual(count, MeshOf(two,"Shore").GetIndexCount(0));
                Assert.AreEqual(24, Ground(two).GetFloat("_Radius"));
            }
            finally
            {
                Object.DestroyImmediate(one.gameObject);
                Object.DestroyImmediate(two.gameObject);
                Object.DestroyImmediate(camera.gameObject);
            }
        }

        [Test]
        public void RebindingRestoresIslandsAndReusesTheSceneMeshes()
        {
            var camera = new GameObject("Test eye").AddComponent<Camera>();
            var other = new GameObject("Next eye").AddComponent<Camera>();
            var arena = ArenaInstance("isles",camera);
            try
            {
                var bridge = arena.islands.spans[0];
                var initialScale = bridge.localScale;
                var ground = arena.movingSurfaces[0].sharedMaterial;
                var shore = arena.islands.shores[0].GetComponent<MeshFilter>();
                var mesh = shore.sharedMesh;
                uint indices = mesh.GetIndexCount(0);
                other.transform.position = new Vector3(3,5,7);
                foreach (var eye in new[] { camera,other })
                {
                    arena.Tick(120,0);
                    Assert.IsFalse(bridge.gameObject.activeSelf);
                    arena.Bind(eye);
                    Assert.IsTrue(bridge.gameObject.activeSelf);
                    Assert.AreEqual(initialScale,bridge.localScale);
                    Assert.AreEqual(eye.transform.position,arena.sky.position);
                    Assert.AreSame(ground,arena.movingSurfaces[0].sharedMaterial);
                    Assert.AreEqual(24,ground.GetFloat("_Radius"));
                    Assert.AreSame(mesh,shore.sharedMesh);
                    Assert.AreEqual(indices,mesh.GetIndexCount(0));
                }
            }
            finally
            {
                Object.DestroyImmediate(arena.gameObject);
                Object.DestroyImmediate(camera.gameObject);
                Object.DestroyImmediate(other.gameObject);
            }
        }

        [Test]
        public void RebindingClearsEffectsAndKeepsTheFivePrefabRenderers()
        {
            var camera = new GameObject("Test eye").AddComponent<Camera>();
            var other = new GameObject("Next eye").AddComponent<Camera>();
            var fx = Object.Instantiate(SpellPrefab);
            try
            {
                var renderers = fx.GetComponentsInChildren<MeshRenderer>();
                Assert.AreEqual(5,renderers.Length);
                Assert.IsTrue(renderers.All(r => !r.enabled && r.GetComponent<MeshFilter>()));
                fx.Bind(camera);
                var meshes = renderers.Select(r => r.GetComponent<MeshFilter>().sharedMesh).ToArray();
                var materials = renderers.Select(r => r.sharedMaterial).ToArray();
                var frame = new MatchState { players = new PlayerState[0], radius = 24 };
                foreach (var eye in new[] { camera,other })
                {
                    fx.Push(new[] { new BattleEvent { kind="blink",spell="blink",x2=3 } });
                    fx.Reticle(true,Vector3.zero,true);
                    fx.Tick(.01f,frame);
                    Assert.IsTrue(fx.decals.enabled && fx.sprites.enabled);
                    fx.Bind(eye);
                    Assert.IsTrue(renderers.All(r => !r.enabled));
                    fx.Tick(.01f,frame);
                    Assert.IsTrue(renderers.All(r => !r.enabled));
                    CollectionAssert.AreEqual(renderers,fx.GetComponentsInChildren<MeshRenderer>());
                    CollectionAssert.AreEqual(meshes,renderers.Select(r => r.GetComponent<MeshFilter>().sharedMesh));
                    CollectionAssert.AreEqual(materials,renderers.Select(r => r.sharedMaterial));
                }
            }
            finally
            {
                Object.DestroyImmediate(fx.gameObject);
                Object.DestroyImmediate(camera.gameObject);
                Object.DestroyImmediate(other.gameObject);
            }
        }

        [Test]
        public void HundredsOfShotsShareFiveSpriteBatchesAndOneModelBatch()
        {
            var camera = new GameObject("Test eye").AddComponent<Camera>();
            var fx = SpellInstance(camera);
            try
            {
                var kinds = new[]{"bolt","rocket","hook","fireball","scatter","swarm","boomerang",
                    "boulder","frost","dart","ricochet","orb","ball"};
                CollectionAssert.AreEquivalent(kinds,fx.projectiles.Select(p => p.kind));
                Assert.IsTrue(fx.projectiles.All(p => PrefabUtility.IsPartOfPrefabAsset(p)));

                var state = new MatchState {
                    players = new PlayerState[0], radius = 24,
                    shots = Enumerable.Range(1,220).Select(i =>
                        new ShotState { id=i,kind=kinds[i%kinds.Length],r=.5,vx=18 }).ToArray()
                };
                fx.Tick(.05f,state);
                var renderers = fx.GetComponentsInChildren<MeshRenderer>();
                Assert.AreEqual(6,renderers.Length);
                var solid = renderers.Single(m=>m.name=="Spell models");
                Assert.IsTrue(solid.enabled);
                var mesh = solid.GetComponent<MeshFilter>().sharedMesh;
                Assert.Greater(mesh.vertexCount,1000);
                fx.Bind(camera);
                Assert.IsFalse(solid.enabled);
                fx.Tick(.05f,state);
                Assert.AreSame(mesh,solid.GetComponent<MeshFilter>().sharedMesh);
                CollectionAssert.AreEqual(renderers,fx.GetComponentsInChildren<MeshRenderer>());
                Assert.IsEmpty(fx.GetComponentsInChildren<ProjectileView>());
            }
            finally { Object.DestroyImmediate(fx.gameObject); Object.DestroyImmediate(camera.gameObject); }
        }

        [Test]
        public void EditingProjectileChangesTheRenderedMeshWithoutChangingTheSnapshot()
        {
            var camera = new GameObject("Test eye").AddComponent<Camera>();
            var fx = SpellInstance(camera);
            var style = Object.Instantiate(fx.projectiles.Single(p => p.kind=="bolt"));
            try
            {
                var shot = new ShotState { id=42,kind="bolt",color="#ffdd99",r=.26,vx=23 };
                string source = JsonUtility.ToJson(shot);
                var mesh = fx.transform.Find("Sprites").GetComponent<MeshFilter>().sharedMesh;
                fx.PreviewShot(style,shot,0);
                float size = Width(mesh);
                style.scale *= 2;
                style.glowIntensity = 0;
                style.sparks = style.trailSteps = 0;
                fx.PreviewShot(style,shot,0);
                Assert.Greater(size,0);
                Assert.AreEqual(2*size, Width(mesh),1e-5);
                Assert.AreEqual(6,mesh.GetIndexCount(0));
                Assert.IsFalse(fx.transform.Find("Halos").GetComponent<MeshRenderer>().enabled);
                Assert.AreEqual(source,JsonUtility.ToJson(shot));
            }
            finally
            {
                Object.DestroyImmediate(style.gameObject);
                Object.DestroyImmediate(fx.gameObject);
                Object.DestroyImmediate(camera.gameObject);
            }
        }

        static float Width(Mesh mesh)
        {
            var vertices = new System.Collections.Generic.List<Vector4>();
            mesh.GetUVs(0,vertices);
            return vertices[0].z;
        }
    }
}
