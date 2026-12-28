using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace SpellBrawl.Tests
{
    public sealed class SceneStageTests
    {
        static Scene Open(string name) =>
            EditorSceneManager.OpenPreviewScene("Assets/SpellBrawl/Scenes/"+name+".unity");

        static T[] All<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<T>(true)).ToArray();

        [TestCase("Game/Main",OutfitCode.Count,1)]
        [TestCase("Game/Lobby",0,1)]
        [TestCase("Game/Wardrobe",OutfitCode.Count,1)]
        [TestCase("Game/Preparation",0,1)]
        [TestCase("Game/Settings",0,1)]
        [TestCase("Game/Battle",10,3)]
        [TestCase("Debug/SpellGallery",4,1)]
        [TestCase("Debug/EffectGallery",1,1)]
        [TestCase("Debug/ModelGallery",OutfitCode.Count,1)]
        [TestCase("Server/DedicatedServer",0,0)]
        public void ScenesContainTheirStageBeforePlay(string path, int slots, int arenas)
        {
            var scene = Open(path);
            try
            {
                string name = scene.name;
                var mages = All<MageModel>(scene);
                var terrain = All<ArenaView>(scene);
                Assert.AreEqual(slots,mages.Length);
                Assert.AreEqual(arenas,terrain.Length);
                Assert.AreEqual(name == "DedicatedServer" ? 0 : 1,All<Camera>(scene).Length);
                bool dressing = name is "Main" or "Wardrobe" or "ModelGallery";
                int worlds = slots > 0 && !dressing ? 1 : 0;
                Assert.AreEqual(worlds,All<WorldView>(scene).Length);
                Assert.AreEqual(worlds,All<SpellView>(scene).Length);
                Assert.AreEqual(dressing ? 1 : 0,All<DressingRoom>(scene).Length);
                if (name == "DedicatedServer")
                {
                    Assert.IsEmpty(All<UIDocument>(scene));
                    return;
                }

                var eye = All<Camera>(scene).Single();
                if (path.StartsWith("Debug/",System.StringComparison.Ordinal))
                {
                    Assert.IsTrue(eye.TryGetComponent<Gallery>(out var gallery));
                    Assert.AreEqual(name,gallery.GetType().Name);
                }
                bool preview = name is "Lobby" or "Wardrobe" or "Preparation" or "Settings" or "Battle";
                Assert.AreEqual(preview,eye.transform.root.CompareTag("EditorOnly"));
                Assert.AreEqual(preview ? 0 : 2,eye.GetComponents<AudioSource>().Length);
                Assert.IsTrue(eye.GetComponents<AudioSource>().All(audio => !audio.playOnAwake));
                if (slots == 0)
                {
                    var background = terrain.Single();
                    Assert.AreSame(eye.transform.root,background.transform.root);
                    Assert.IsTrue(background.transform.root.CompareTag("EditorOnly"));
                    Assert.GreaterOrEqual(eye.farClipPlane,background.farClip);
                    return;
                }
                Assert.IsTrue(mages.All(m => PrefabUtility.IsPartOfPrefabInstance(m) && m.Detail == dressing));
                Assert.AreEqual(dressing ? 1 : slots,mages.Count(m => m.gameObject.activeInHierarchy));
                if (dressing)
                {
                    var room = All<DressingRoom>(scene).Single();
                    Assert.AreEqual(preview,room.transform.root.CompareTag("EditorOnly"));
                    using var data = new SerializedObject(room);
                    Assert.IsNull(room.transform.Find("Sundial"));
                    Assert.IsTrue(mages.All(m => m.shadow));
                    Assert.IsNotNull(data.FindProperty("softFocus").objectReferenceValue);
                    var previews = data.FindProperty("previews");
                    Assert.AreEqual(slots,previews.arraySize);
                    CollectionAssert.AreEquivalent(mages,Enumerable.Range(0,slots)
                        .Select(i => previews.GetArrayElementAtIndex(i).objectReferenceValue));
                    Assert.AreSame(terrain.Single(),data.FindProperty("backdrop").objectReferenceValue);
                    Assert.IsTrue(terrain.Single().isActiveAndEnabled);
                    Assert.AreEqual("Assets/SpellBrawl/Prefabs/Environment/Arena.prefab",
                        PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(terrain.Single().gameObject));
                    Assert.AreEqual(CameraClearFlags.SolidColor,eye.clearFlags);
                    Assert.AreEqual(new Color32(24,47,50,255),(Color32)eye.backgroundColor);
                    if (!preview)
                    {
                        using var controller = new SerializedObject(eye.GetComponent<DocumentView>());
                        Assert.AreSame(room,controller.FindProperty("display").objectReferenceValue);
                    }
                    return;
                }
                var world = All<WorldView>(scene).Single();
                Assert.IsTrue(world.MageAnimation);
                Assert.AreEqual(1,terrain.Count(a => a.gameObject.activeInHierarchy));
                Assert.IsTrue(terrain.All(a => PrefabUtility.IsPartOfPrefabInstance(a)));
                using var stage = new SerializedObject(world);
                Assert.AreSame(terrain.Single(a => a.gameObject.activeInHierarchy),stage.FindProperty("standard").objectReferenceValue);
                if (arenas == 3)
                {
                    Assert.AreEqual("Ruins",stage.FindProperty("ruins").objectReferenceValue.name);
                    Assert.AreEqual("Isles",stage.FindProperty("isles").objectReferenceValue.name);
                }
                else
                {
                    using var gallery = new SerializedObject(eye.GetComponent<Gallery>());
                    Assert.AreSame(world,gallery.FindProperty("world").objectReferenceValue);
                }
                var actors = stage.FindProperty("actors");
                CollectionAssert.AreEquivalent(mages,Enumerable.Range(0,actors.arraySize)
                    .Select(i => actors.GetArrayElementAtIndex(i).objectReferenceValue));
                var spells = All<SpellView>(scene).Single();
                Assert.AreSame(spells,stage.FindProperty("spells").objectReferenceValue);
                Assert.AreEqual(5,spells.GetComponentsInChildren<MeshRenderer>(true).Length);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [TestCase("Main","home","connecting")]
        [TestCase("Lobby","lobby")]
        [TestCase("Wardrobe","outfit")]
        [TestCase("Preparation","draft")]
        [TestCase("Battle","hud","results")]
        [TestCase("Settings","settings")]
        public void EachPlayerSceneOwnsItsScreenBeforePlay(string name, params string[] pages)
        {
            var scene = Open("Game/"+name);
            try
            {
                var documents = All<UIDocument>(scene);
                var screen = documents.Single(doc => doc.name == name);
                var overlay = documents.Single(doc => doc.name == "Overlay");
                Assert.AreEqual(2,documents.Length);
                Assert.IsFalse(screen.transform.root.CompareTag("EditorOnly"));
                Assert.AreEqual(name != "Main",overlay.transform.root.CompareTag("EditorOnly"));
                Assert.AreSame(overlay.panelSettings,screen.panelSettings);
                Assert.Less(screen.sortingOrder,overlay.sortingOrder);
                Assert.AreEqual("Assets/SpellBrawl/UI/"+name+".uxml",AssetDatabase.GetAssetPath(screen.visualTreeAsset));
                using var preview = new LayoutPreview(name,1280,720);
                // Inline UXML display rules resolve only on an attached panel.
                preview.Root.panel.Pick(Vector2.zero);
                var root = preview.Root.Q(className:"game");
                CollectionAssert.AreEqual(pages,root.Children().Select(child => child.name));
                foreach (var page in root.Children())
                    Assert.AreEqual(page == root[0] ? DisplayStyle.Flex : DisplayStyle.None,
                        page.resolvedStyle.display,page.name);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void SwitchingMapsReusesTheRosterAndHidesFreeSlots()
        {
            var scene = Open("Game/Battle");
            try
            {
                var world = All<WorldView>(scene).Single();
                var eye = All<Camera>(scene).Single();
                var arenas = All<ArenaView>(scene);
                var slots = All<MageModel>(scene);
                var heroes = MageModelTests.Heroes;
                // Exercise the entire roster in batches that fit the ten-player arena.
                for (int start=0; start<heroes.Length; start+=slots.Length)
                {
                    var batch = heroes.Skip(start).Take(slots.Length).ToArray();
                    var players = batch.Select((hero,i) => new Player { id = "p"+i, outfit = hero.outfit }).ToArray();
                    var frame = Match.CreateSeeded(players,42).Snapshot();
                    foreach (string map in new[] { "arena", "isles", "ruins", "arena" })
                    {
                        frame.map = map;
                        world.Bind(eye,map);
                        world.Render(frame,0,.03f,"p0","p0",eye.transform.position,0,.37f,false,Vector3.zero,false);
                        Assert.AreEqual(map,arenas.Single(a => a.isActiveAndEnabled).name.ToLowerInvariant());
                        var used = slots.Where(m => m.isActiveAndEnabled).ToArray();
                        Assert.AreEqual(frame.players.Length,used.Length);
                        CollectionAssert.AreEquivalent(batch.Select(h => h.outfit),used.Select(m => m.Outfit));
                        CollectionAssert.AreEquivalent(slots,All<MageModel>(scene));
                        foreach (var actor in used)
                        {
                            Assert.AreEqual(heroes[actor.Character-1].palette,actor.Skin);
                            var surface = actor.Current.surface;
                            Assert.AreSame(surface,actor.GetComponentsInChildren<SkinnedMeshRenderer>().Single());
                            Assert.AreEqual(map == "arena" ? 0f : 1f,MageModelTests.Property(surface,"_Stage"));
                        }
                        world.Hide();
                        Assert.IsFalse(arenas.Any(a => a.isActiveAndEnabled));
                        Assert.IsFalse(slots.Any(m => m.isActiveAndEnabled));
                    }
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void PreviewJumpReturnsToAuthoredHeightAfterSwitchingCharacters()
        {
            var scene = Open("Debug/ModelGallery");
            try
            {
                var room = All<DressingRoom>(scene).Single();
                var floor = new Vector3(.1f,.2f,-.3f);
                foreach (var actor in All<MageModel>(scene)) actor.transform.localPosition = floor;
                room.Bind(All<Camera>(scene).Single());
                room.Open();
                var heroes = MageModelTests.Heroes;
                for (int i=0; i<heroes.Length; ++i)
                {
                    float air = i%2==0 ? 1 : .5f;
                    room.Tick(i,.01f,0,heroes[i].outfit,0,air:air);
                    Assert.AreEqual(i+1,room.Hero.Character);
                    Assert.AreEqual(heroes[i].outfit,room.Hero.Outfit);
                    Assert.AreEqual(heroes[i].palette,room.Hero.Skin);
                    Assert.AreEqual(floor + Vector3.up*(.38f*air),room.Hero.transform.localPosition);
                }
                for (int i=0; i<heroes.Length; ++i)
                {
                    room.Tick(heroes.Length+i,.01f,0,heroes[i].outfit,0);
                    Assert.AreEqual(floor,room.Hero.transform.localPosition);
                }
                room.Tick(2*heroes.Length,.01f,1,256,0);
                Assert.AreEqual(170,room.Hero.Outfit);
                Assert.AreEqual(floor,room.Hero.transform.localPosition);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void MenuArenaStaysBehindThePreviewAndHasItsOwnClock()
        {
            var scene = Open("Game/Main");
            try
            {
                var room = All<DressingRoom>(scene).Single();
                var arena = room.GetComponentInChildren<ArenaView>();
                var camera = All<Camera>(scene).Single();
                var ground = arena.transform.Find("Ground").GetComponent<MeshRenderer>();
                var source = ground.sharedMaterial;
                var pipeline = camera.GetComponent<UniversalAdditionalCameraData>();
                var before = pipeline.requiresColorOption;
                room.Bind(camera);
                room.Open();
                room.Tick(1,.01f,0,0,0);
                Assert.AreNotSame(source,ground.sharedMaterial);
                Assert.AreEqual(ground.transform.position.y,room.Hero.transform.position.y,.001f);
                Assert.AreEqual(.032f,room.Hero.shadow.position.y,.001f);
                Assert.IsTrue(pipeline.requiresColorTexture);
                Assert.GreaterOrEqual(camera.farClipPlane,arena.farClip);
                room.SetVisible(false);
                room.Tick(7,.01f,0,0,0);
                Assert.IsTrue(arena.isActiveAndEnabled);
                Assert.IsFalse(room.Hero.gameObject.activeInHierarchy);
                Assert.AreEqual(7,ground.sharedMaterial.GetFloat("_Clock"));
                Assert.AreEqual(24,ground.sharedMaterial.GetFloat("_Radius"));
                Assert.AreEqual(0,source.GetFloat("_Clock"));
                room.Close();
                Assert.AreEqual(before,pipeline.requiresColorOption);
                room.Open();
                Assert.IsTrue(pipeline.requiresColorTexture);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [TestCase(1280,720,.25711884f)]
        [TestCase(1216,840,.30408249f)]
        public void PreviewFramesTheFeetAndRetainsEachSkinsPose(int width,int height,float feetY)
        {
            var scene = Open("Game/Main");
            try
            {
                var eye = All<Camera>(scene).Single();
                var room = All<DressingRoom>(scene).Single();
                eye.aspect = (float)width / height;
                room.Bind(eye);
                room.Open();
                room.Tick(1,.01f,0,0,-.28f);
                var first = room.Hero;
                float phase = first.IdlePhase;
                var point = eye.WorldToViewportPoint(Vector3.zero);
                Assert.AreEqual(.73f,point.x,.00001f);
                Assert.AreEqual(feetY,point.y,.00001f);
                var heroes = MageModelTests.Heroes;
                var slots = new MageModel[heroes.Length];
                var phases = new float[heroes.Length];
                for (int i=0; i<heroes.Length; ++i)
                {
                    room.Tick(i+2,.01f,heroes[i].palette,heroes[i].outfit,-.28f);
                    slots[i] = room.Hero;
                    phases[i] = room.Hero.IdlePhase;
                    var hero = room.GetComponentInChildren<MageCharacter>();
                    Assert.AreEqual(heroes[i].name,hero.name);
                    Assert.AreSame(hero.surface,room.GetComponentsInChildren<SkinnedMeshRenderer>().Single());
                    Assert.AreEqual(2,MageModelTests.Property(hero.surface,"_Stage"));
                    Assert.AreEqual(1,room.GetComponentsInChildren<MageModel>().Length);
                }
                Assert.AreEqual(heroes.Length,slots.Distinct().Count());
                Assert.AreEqual(heroes.Length,room.GetComponentsInChildren<MageCharacter>(true).Length,
                    "Each dressing room slot must have just its own selected rig.");
                for (int i=0; i<heroes.Length; ++i)
                {
                    room.Tick(heroes.Length+i+2,.01f,heroes[i].palette,heroes[i].outfit,-.28f);
                    Assert.AreSame(slots[i],room.Hero);
                    Assert.AreEqual(phases[i],room.Hero.IdlePhase);
                    Assert.IsTrue(room.Hero.gameObject.activeSelf);
                }
                foreach (int retired in new[] {117,144})
                {
                    room.Tick(2*heroes.Length+2,.01f,0,retired,-.28f);
                    Assert.AreSame(first,room.Hero);
                    Assert.AreEqual("Lotti",room.Hero.Current.name);
                }
                room.Tick(2*heroes.Length+3,.01f,0,1,-.28f);
                Assert.AreEqual(170,room.Hero.Outfit);
                Assert.AreSame(first,room.Hero);
                Assert.AreEqual(phase,room.Hero.IdlePhase);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
