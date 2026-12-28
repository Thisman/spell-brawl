#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace SpellBrawl.PlayTests
{
    internal static class TestScenes
    {
        const string Scenes = "Assets/SpellBrawl/Scenes/";

        static string Path(string name)
        {
            string folder = name switch
            {
                "SpellGallery" or "EffectGallery" or "ModelGallery" => "Debug",
                "DedicatedServer" => "Server",
                _ => "Game"
            };
            return Scenes+folder+"/"+name+".unity";
        }

        // Include pending loads and unloads. A scene can report isLoaded=false
        // before its document detaches or while a cancelled request is in flight.
        internal static IEnumerator WaitForScenes(params string[] names)
        {
            string[] expected = System.Array.ConvertAll(names,Path);
            var actual = new List<string>();
            int stable = 0;
            for (int i=0; i<300; ++i)
            {
                yield return null;
                actual.Clear();
                for (int j=0; j<SceneManager.sceneCount; ++j)
                {
                    var scene = SceneManager.GetSceneAt(j);
                    string path = scene.path;
                    if (path != null && path.StartsWith(Scenes,System.StringComparison.Ordinal))
                        actual.Add(path+(scene.isLoaded ? "" : " (pending)"));
                }
                if (actual.Count != expected.Length || !System.Array.TrueForAll(expected,actual.Contains))
                    stable = 0;
                else if (++stable == 3) yield break; // Let binding and panel layout complete.
            }
            Assert.Fail("Unsettled scenes. Expected "+string.Join(", ",expected)+", found "+string.Join(", ",actual));
        }

        internal static UIDocument Document(string sceneName, string objectName)
        {
            var scene = SceneManager.GetSceneByName(sceneName);
            Assert.IsTrue(scene.isLoaded,sceneName);
            var go = System.Array.Find(scene.GetRootGameObjects(),item => item.name == objectName);
            Assert.IsNotNull(go,objectName);
            var document = go.GetComponent<UIDocument>();
            Assert.IsNotNull(document,objectName);
            return document;
        }

        internal static IEnumerator UnloadSingle(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded) yield break;
            SceneManager.SetActiveScene(SceneManager.CreateScene("After"+scene.name));
            yield return SceneManager.UnloadSceneAsync(scene);
            yield return WaitForScenes();
        }

        public static AsyncOperation Load(string name, LoadSceneMode mode)
        {
            string path = Path(name);
            return path.StartsWith(Scenes+"Game/",System.StringComparison.Ordinal)
                ? SceneManager.LoadSceneAsync(path,mode)
                : EditorSceneManager.LoadSceneAsyncInPlayMode(path,new LoadSceneParameters(mode));
        }
    }

    public sealed class SceneTests
    {
        Scene loaded;
        const string Endpoint = "spellbrawl.api";
        string previousEndpoint;

        [SetUp]
        public void IsolateRoom()
        {
            previousEndpoint = PlayerPrefs.HasKey(Endpoint) ? PlayerPrefs.GetString(Endpoint) : null;
            RoomClient.Endpoint = "http://127.0.0.1:1/"+System.Guid.NewGuid().ToString("N");
        }

        [TearDown]
        public void RestoreRoom()
        {
            if (previousEndpoint == null) PlayerPrefs.DeleteKey(Endpoint);
            else PlayerPrefs.SetString(Endpoint,previousEndpoint);
            PlayerPrefs.Save();
        }

        [UnityTearDown]
        public IEnumerator Unload() => TestScenes.UnloadSingle(loaded);

        IEnumerator Open(string scene)
        {
            yield return TestScenes.Load(scene,LoadSceneMode.Single);
            loaded = SceneManager.GetActiveScene();
            yield return TestScenes.WaitForScenes(scene);
            Assert.AreEqual(scene, SceneManager.GetActiveScene().name);
            Assert.IsNotNull(Camera.main);
        }

        static ArenaView OnlyArena<T>() where T : Component
        {
            var arenas = Object.FindObjectsByType<ArenaView>();
            Assert.AreEqual(1,arenas.Length);
            Assert.IsTrue(arenas[0].isActiveAndEnabled);
            Assert.IsTrue(arenas[0].GetComponentInParent<T>(),typeof(T).Name);
            return arenas[0];
        }

        [UnityTest]
        public IEnumerator MovingBetweenScenesReleasesThePreviousWorld()
        {
            yield return Open("SpellGallery");
            Assert.IsTrue(Camera.main.GetComponent<SpellGallery>());
            var galleryArena = OnlyArena<WorldView>();
            Assert.IsTrue(Object.FindAnyObjectByType<SpellView>());
            Assert.AreEqual(4, Object.FindObjectsByType<MageModel>().Length);
            yield return Open("ModelGallery");
            Assert.IsTrue(Camera.main.GetComponent<ModelGallery>());
            Assert.IsFalse(galleryArena);
            var menuArena = OnlyArena<DressingRoom>();
            Assert.IsNull(Object.FindAnyObjectByType<SpellView>());
            var models = Object.FindObjectsByType<MageModel>();
            Assert.AreEqual(1, models.Length);
            Assert.IsTrue(models[0].Detail);
            yield return Open("SpellGallery");
            Assert.IsFalse(menuArena);
            OnlyArena<WorldView>();
            Assert.AreEqual(4, Object.FindObjectsByType<MageModel>().Length);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator SettingsKeepOnlyTheArenaBehindTheForm()
        {
            void Submit(VisualElement slot)
            {
                var button = slot.Q<Button>();
                Assert.IsTrue(button.enabledInHierarchy);
                using var submit = NavigationSubmitEvent.GetPooled();
                submit.target = button;
                button.SendEvent(submit);
            }

            yield return Open("Main");
            var arena = OnlyArena<DressingRoom>();
            var room = arena.GetComponentInParent<DressingRoom>();
            Assert.IsNull(room.transform.Find("Sundial"));
            var hero = room.Hero;
            var shadow = hero.transform.Find("Shadow").gameObject;
            var page = TestScenes.Document("Main","Main").rootVisualElement.Q("main-screen");
            Submit(TestScenes.Document("Main","Overlay").rootVisualElement.Q("gear"));
            yield return TestScenes.WaitForScenes("Main","Settings");
            Assert.AreSame(arena,OnlyArena<DressingRoom>());
            Assert.AreEqual(DisplayStyle.None,page.style.display.value);
            Assert.IsFalse(shadow.activeInHierarchy);
            Assert.IsFalse(hero.gameObject.activeInHierarchy);

            Submit(TestScenes.Document("Settings","Settings").rootVisualElement.Q("close"));
            yield return TestScenes.WaitForScenes("Main");
            Assert.AreSame(arena,OnlyArena<DressingRoom>());
            Assert.AreEqual(DisplayStyle.Flex,page.style.display.value);
            Assert.IsTrue(shadow.activeInHierarchy);
            Assert.IsTrue(hero.gameObject.activeInHierarchy);
            Assert.AreSame(hero,room.Hero);
        }

        [UnityTest]
        public IEnumerator ReturningHomeDuringLoadingDiscardsThePendingScreen()
        {
            yield return Open("Main");
            var game = Camera.main.GetComponent<LocalGame>();
            var curtain = TestScenes.Document("Main","Overlay").rootVisualElement.Q("loading");
            Assert.AreEqual(DisplayStyle.None,curtain.style.display.value);
            game.SendMessage("OpenCustomization");
            yield return null; // Start loading in LateUpdate, then leave immediately.
            Assert.AreEqual(DisplayStyle.Flex,curtain.style.display.value);
            game.SendMessage("Home");
            yield return TestScenes.WaitForScenes("Main");
            Assert.AreEqual(DisplayStyle.None,curtain.style.display.value);
            game.SendMessage("OpenCustomization");
            yield return TestScenes.WaitForScenes("Main","Wardrobe");
            OnlyArena<DressingRoom>();
            var first = TestScenes.Document("Wardrobe","Wardrobe").rootVisualElement.Q("outfit");
            Assert.IsNotNull(first);
            game.SendMessage("Home");
            yield return null; // Request the same screen again while it is unloading.
            game.SendMessage("OpenCustomization");
            yield return TestScenes.WaitForScenes("Main","Wardrobe");
            Assert.IsNull(first.panel);
            var next = TestScenes.Document("Wardrobe","Wardrobe").rootVisualElement.Q("outfit");
            Assert.IsNotNull(next.panel);
            Assert.AreEqual(DisplayStyle.None,curtain.style.display.value);
            game.SendMessage("Home");
            yield return TestScenes.WaitForScenes("Main");
            game.SendMessage("StartRound");
            yield return null;
            Assert.AreEqual(DisplayStyle.Flex,curtain.style.display.value);
            yield return TestScenes.UnloadSingle(loaded);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator QuickPlayCanDraftAndReturnToMain()
        {
            yield return Open("Main");
            var game = Camera.main.GetComponent<LocalGame>();
            Assert.IsTrue(game);
            var hero = Object.FindAnyObjectByType<MageModel>();
            Assert.IsTrue(hero.Detail);
            var menuArena = OnlyArena<DressingRoom>();
            var menuPosition = Camera.main.transform.position;
            game.SendMessage("StartRound");
            yield return TestScenes.WaitForScenes("Main","Preparation");
            Assert.AreSame(menuArena,OnlyArena<DressingRoom>());
            Assert.IsFalse(hero.gameObject.activeInHierarchy);
            for (int i = 0; i < DraftRules.PickCount; ++i)
            {
                game.SendMessage("Pick", i % 3);
                yield return null;
            }
            yield return TestScenes.WaitForScenes("Main","Battle");
            var battleArena = OnlyArena<WorldView>();
            Assert.IsFalse(menuArena.gameObject.activeInHierarchy);
            Assert.AreEqual(10, Object.FindObjectsByType<MageModel>().Length);
            yield return new WaitForSecondsRealtime(3.2f);
            var spells = Object.FindAnyObjectByType<SpellView>();
            Assert.IsTrue(spells);
            var actors = Object.FindObjectsByType<MageModel>();
            Assert.AreEqual(1,Object.FindObjectsByType<Camera>().Length);
            game.SendMessage("Home");
            yield return TestScenes.WaitForScenes("Main");
            Assert.IsFalse(battleArena);
            Assert.AreSame(menuArena,OnlyArena<DressingRoom>());
            Assert.AreSame(hero,Object.FindAnyObjectByType<MageModel>());
            Assert.AreEqual(menuPosition,Camera.main.transform.position);
            Assert.IsFalse(spells,"The last battle must release its spell renderer");
            foreach (var actor in actors) Assert.IsFalse(actor);
            game.SendMessage("StartRound");
            yield return TestScenes.WaitForScenes("Main","Preparation");
            for (int i = 0; i < DraftRules.PickCount; ++i)
            {
                game.SendMessage("Pick", i % 3);
                yield return null;
            }
            yield return TestScenes.WaitForScenes("Main","Battle");
            OnlyArena<WorldView>();
            Assert.IsTrue(Object.FindAnyObjectByType<SpellView>());
            Assert.AreEqual(10,Object.FindObjectsByType<MageModel>().Length);
            LogAssert.NoUnexpectedReceived();
        }
    }
}
#endif
