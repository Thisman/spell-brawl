using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SpellBrawl.PlayTests
{
    public sealed class SceneTests
    {
        static IEnumerator Open(string scene)
        {
            yield return SceneManager.LoadSceneAsync(scene);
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

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator QuickPlayCanDraftAndReturnToMain()
        {
            yield return Open("Main");
            var game = Camera.main.GetComponent<LocalGame>();
            Assert.IsTrue(game);
            Assert.IsTrue(Object.FindAnyObjectByType<MageModel>().Detail);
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
            Assert.IsTrue(Object.FindAnyObjectByType<SpellView>());
            game.SendMessage("Home");
            yield return null;
            yield return null;
            Assert.IsNull(Object.FindAnyObjectByType<ArenaView>());
            Assert.AreEqual(1, Object.FindObjectsByType<MageModel>().Length);
            LogAssert.NoUnexpectedReceived();
        }
#endif
    }
}
