#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SpellBrawl.PlayTests
{
    internal static class TestScenes
    {
        public static AsyncOperation Load(string name, LoadSceneMode mode)
        {
            if (name == "Main") return SceneManager.LoadSceneAsync(name,mode);
            // Inspection scenes are available as assets only in the Editor.
            string path = "Assets/SpellBrawl/Scenes/"+name+".unity";
            return EditorSceneManager.LoadSceneAsyncInPlayMode(path,new LoadSceneParameters(mode));
        }
    }

    public sealed class SceneTests
    {
        static IEnumerator Open(string scene)
        {
            yield return TestScenes.Load(scene,LoadSceneMode.Single);
            yield return null;
            yield return null;
            Assert.AreEqual(scene, SceneManager.GetActiveScene().name);
            Assert.IsNotNull(Camera.main);
        }

        [UnityTest]
        public IEnumerator MovingBetweenScenesReleasesThePreviousWorld()
        {
            yield return Open("Spells");
            Assert.IsTrue(Camera.main.GetComponent<SpellGallery>());
            Assert.IsTrue(Object.FindAnyObjectByType<ArenaView>());
            Assert.IsTrue(Object.FindAnyObjectByType<SpellView>());
            Assert.AreEqual(4, Object.FindObjectsByType<MageModel>().Length);
            yield return Open("Customization");
            Assert.IsTrue(Camera.main.GetComponent<ModelGallery>());
            Assert.IsNull(Object.FindAnyObjectByType<ArenaView>());
            Assert.IsNull(Object.FindAnyObjectByType<SpellView>());
            var models = Object.FindObjectsByType<MageModel>();
            Assert.AreEqual(1, models.Length);
            Assert.IsTrue(models[0].Detail);
            yield return Open("Spells");
            Assert.AreEqual(4, Object.FindObjectsByType<MageModel>().Length);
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
            var menuPosition = Camera.main.transform.position;
            game.SendMessage("StartRound");
            yield return null;
            for (int i = 0; i < 7; ++i)
            {
                game.SendMessage("Pick", i % 3);
                yield return null;
            }
            Assert.IsTrue(Object.FindAnyObjectByType<ArenaView>());
            Assert.AreEqual(10, Object.FindObjectsByType<MageModel>().Length);
            yield return new WaitForSecondsRealtime(3.2f);
            var spells = Object.FindAnyObjectByType<SpellView>();
            Assert.IsTrue(spells);
            var actors = Object.FindObjectsByType<MageModel>();
            Assert.AreEqual(1,Object.FindObjectsByType<Camera>().Length);
            game.SendMessage("Home");
            yield return null;
            yield return null;
            Assert.IsNull(Object.FindAnyObjectByType<ArenaView>());
            Assert.AreSame(hero,Object.FindAnyObjectByType<MageModel>());
            Assert.AreEqual(menuPosition,Camera.main.transform.position);
            Assert.IsFalse(spells.gameObject.activeInHierarchy);
            game.SendMessage("StartRound");
            yield return null;
            for (int i = 0; i < 7; ++i)
            {
                game.SendMessage("Pick", i % 3);
                yield return null;
            }
            Assert.AreSame(spells,Object.FindAnyObjectByType<SpellView>());
            CollectionAssert.AreEquivalent(actors,Object.FindObjectsByType<MageModel>());
            LogAssert.NoUnexpectedReceived();
        }
    }
}
#endif
