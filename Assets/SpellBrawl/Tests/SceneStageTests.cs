using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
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

        [TestCase("Game/Main",6,0)]
        [TestCase("Game/Lobby",0,0)]
        [TestCase("Game/Wardrobe",6,0)]
        [TestCase("Game/Preparation",0,0)]
        [TestCase("Game/Settings",0,0)]
        [TestCase("Game/Battle",10,3)]
        [TestCase("Debug/SpellGallery",4,1)]
        [TestCase("Debug/EffectGallery",1,1)]
        [TestCase("Debug/ModelGallery",6,0)]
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
                Assert.AreEqual(arenas == 0 ? 0 : 1,All<WorldView>(scene).Length);
                Assert.AreEqual(arenas == 0 ? 0 : 1,All<SpellView>(scene).Length);
                Assert.AreEqual(slots > 0 && arenas == 0 ? 1 : 0,All<DressingRoom>(scene).Length);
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
                if (slots == 0) return;
                Assert.IsTrue(mages.All(m => PrefabUtility.IsPartOfPrefabInstance(m) && m.Detail == (arenas == 0)));
                Assert.AreEqual(arenas == 0 ? 1 : slots,mages.Count(m => m.gameObject.activeInHierarchy));
                if (arenas == 0)
                {
                    var room = All<DressingRoom>(scene).Single();
                    Assert.AreEqual(preview,room.transform.root.CompareTag("EditorOnly"));
                    using var data = new SerializedObject(room);
                    Assert.IsNotNull(data.FindProperty("platform").objectReferenceValue);
                    Assert.AreEqual(slots,data.FindProperty("previews").arraySize);
                    Assert.IsNull(room.transform.Find("Evening skyline"));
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
                var frame = new SpellDemo(Cards.IndexOf("fireball")).match.Snapshot();
                foreach (string map in new[] { "arena", "isles", "ruins", "arena" })
                {
                    frame.map = map;
                    world.Bind(eye,map);
                    world.Render(frame,0,.03f,"p0","p0",eye.transform.position,0,.37f,false,Vector3.zero,false);
                    Assert.AreEqual(map,arenas.Single(a => a.isActiveAndEnabled).name.ToLowerInvariant());
                    var used = slots.Where(m => m.isActiveAndEnabled).ToArray();
                    Assert.AreEqual(frame.players.Length,used.Length);
                    CollectionAssert.AreEquivalent(slots,All<MageModel>(scene));
                    foreach (var actor in used)
                    {
                        var face = actor.face.GetComponent<MeshRenderer>().sharedMaterial;
                        Assert.AreEqual(map == "arena" ? 0f : 1f,face.GetFloat("_Stage"));
                    }
                    world.Hide();
                    Assert.IsFalse(arenas.Any(a => a.isActiveAndEnabled));
                    Assert.IsFalse(slots.Any(m => m.isActiveAndEnabled));
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [TestCase(1280,720,.25711884f)]
        [TestCase(1216,840,.30408249f)]
        public void PreviewFramesThePlatformAndRetainsEachSkinsPose(int width,int height,float platformY)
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
                Assert.AreEqual(platformY,point.y,.00001f);
                room.Tick(2,.01f,1,0,-.28f);
                Assert.IsFalse(first.gameObject.activeSelf);
                room.Tick(3,.01f,0,0,-.28f);
                Assert.AreSame(first,room.Hero);
                Assert.AreEqual(phase,first.IdlePhase);
                Assert.IsTrue(first.gameObject.activeSelf);
                room.Tick(4,.01f,0,1,-.28f);
                Assert.AreEqual(1,room.Hero.Outfit);
                Assert.AreSame(first,room.Hero);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
