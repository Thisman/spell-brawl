#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace SpellBrawl.PlayTests
{
    public sealed class DocumentSceneTests
    {
        static VisualElement Document(string sceneName, string objectName)
        {
            Scene scene = SceneManager.GetSceneByName(sceneName);
            Assert.IsTrue(scene.isLoaded,sceneName);
            var go = System.Array.Find(scene.GetRootGameObjects(),item => item.name == objectName);
            Assert.IsNotNull(go,objectName);
            var root = go.GetComponent<UIDocument>().rootVisualElement;
            Assert.IsNotNull(root.panel,objectName);
            return root.Q(className:"game");
        }

        static VisualElement Visible(VisualElement parent, string name)
        {
            var element = parent.Q(name);
            Assert.IsNotNull(element,name);
            for (var node = element; node != null; node = node.parent)
            {
                Assert.AreEqual(DisplayStyle.Flex,node.resolvedStyle.display,name+" hidden by "+node.name);
                Assert.AreEqual(Visibility.Visible,node.resolvedStyle.visibility,name);
                Assert.Greater(node.resolvedStyle.opacity,0,name);
            }
            Assert.Greater(element.worldBound.width,0,name);
            Assert.Greater(element.worldBound.height,0,name);
            Assert.IsTrue(element.panel.visualTree.worldBound.Contains(element.worldBound.center),name);
            return element;
        }

        // Exercise the same prefab, hit testing and binding as the player.
        // Submit works without a focused Game view or a physical mouse.
        static IEnumerator Submit(VisualElement page, string name)
        {
            var button = Visible(page,name).Q<Button>();
            Assert.IsNotNull(button,name);
            Assert.IsTrue(button.enabledInHierarchy,name);
            var hit = button.panel.Pick(button.worldBound.center);
            Assert.AreSame(button,hit as Button ?? hit?.GetFirstAncestorOfType<Button>(),name+" is obscured");
            button.Focus();
            using (var submit = NavigationSubmitEvent.GetPooled())
            {
                submit.target = button;
                button.SendEvent(submit);
            }
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator QuickPlayUsesBothDocumentsAndReleasesThemWhenMainUnloads()
        {
            const string endpoint = "spellbrawl.api";
            bool hadEndpoint = PlayerPrefs.HasKey(endpoint);
            string previous = PlayerPrefs.GetString(endpoint);
            try
            {
                // A saved seat must not reconnect to a player's real room.
                RoomClient.Endpoint = "http://127.0.0.1:1/"+System.Guid.NewGuid().ToString("N");
                yield return TestScenes.Load("Main",LoadSceneMode.Single);
                for (int i=0; i<180 && (!SceneManager.GetSceneByName("Frontend").isLoaded ||
                    !SceneManager.GetSceneByName("Battle").isLoaded); i++) yield return null;
                yield return null;
                yield return null;
                var main = SceneManager.GetActiveScene();
                Assert.AreEqual("Main",main.name);
                var frontend = Document("Frontend","Frontend");
                var battle = Document("Battle","Battle");
                var overlay = Document("Main","Overlay");
                Assert.AreSame(frontend.panel,battle.panel);
                Assert.AreSame(frontend.panel,overlay.panel);
                Assert.AreEqual(DisplayStyle.None,battle.resolvedStyle.display);
                // Simulate the editor rebuilding the UI while the menu is open.
                var document = GameObject.Find("Frontend").GetComponent<UIDocument>();
                document.enabled = false;
                document.enabled = true;
                yield return null;
                yield return null;
                frontend = Document("Frontend","Frontend");
                var home = Visible(frontend,"home");
                Visible(home,"name");
                yield return Submit(home,"customize");
                var outfit = Visible(frontend,"outfit");
                Assert.Less(Visible(outfit,"palette").worldBound.yMax,Visible(outfit,"hat").worldBound.y);
                int saved = PlayerPrefs.GetInt("spellbrawl.skin");
                yield return Submit(outfit,"color"+((saved+1)%6));
                yield return Submit(Visible(outfit,"hat"),"next");
                yield return Submit(outfit,"outfit-cancel");
                Assert.AreEqual(saved,PlayerPrefs.GetInt("spellbrawl.skin"));
                yield return Submit(Visible(frontend,"home"),"play");
                Assert.AreEqual(DisplayStyle.None,frontend.resolvedStyle.display);
                var draft = Visible(battle,"draft");
                for (int i=4; i<DraftRules.PickCount; ++i)
                {
                    var item = Visible(draft,"pick"+i);
                    Assert.AreEqual(52,item.resolvedStyle.width,1);
                    Assert.AreEqual(52,item.resolvedStyle.height,1);
                    var icon = item.resolvedStyle.backgroundSize;
                    Assert.AreEqual(Length.Percent(68),icon.x);
                    Assert.AreEqual(Length.Percent(68),icon.y);
                }
                for (int i=0; i<DraftRules.PickCount; ++i)
                {
                    if (i>0) yield return new WaitForSecondsRealtime(.18f); // draft double-tap guard
                    var choice = "choice"+i%3;
                    Assert.IsNotEmpty(((Label)Visible(draft.Q(choice),"title")).text);
                    yield return Submit(draft,choice);
                    if (i+1<DraftRules.PickCount)
                        Assert.IsTrue(draft.Q("pick"+(i+1)).ClassListContains("current"));
                }
                Assert.AreEqual(DisplayStyle.None,draft.resolvedStyle.display);
                var hud = Visible(battle,"hud");
                Visible(hud,"attack");
                Visible(hud,"spell-one");
                Visible(hud,"health-track");
                yield return Submit(Visible(overlay,"nav"),"gear");
                Assert.IsFalse(hud.enabledInHierarchy);
                yield return Submit(Visible(overlay,"pause"),"leave");
                yield return Submit(Visible(overlay,"dialog"),"confirm");
                Visible(Visible(frontend,"home"),"play");
                Assert.AreEqual(DisplayStyle.None,battle.resolvedStyle.display);
                Assert.AreEqual(DisplayStyle.None,overlay.Q("dialog").resolvedStyle.display);
                Assert.AreSame(frontend,Document("Frontend","Frontend"));
                Assert.AreSame(battle,Document("Battle","Battle"));

                // Unload only Main. A single-mode load would hide leaked layers.
                SceneManager.SetActiveScene(SceneManager.CreateScene("AfterMain"));
                yield return SceneManager.UnloadSceneAsync(main);
                for (int i=0; i<180 && (SceneManager.GetSceneByName("Frontend").isLoaded ||
                    SceneManager.GetSceneByName("Battle").isLoaded); i++) yield return null;
                Assert.IsFalse(SceneManager.GetSceneByName("Frontend").isLoaded);
                Assert.IsFalse(SceneManager.GetSceneByName("Battle").isLoaded);
                // Scene.isLoaded becomes false at the start of unloading.
                // UIDocument detaches on the subsequent destruction pass.
                for (int i=0; i<120 && (frontend.panel!=null || battle.panel!=null || overlay.panel!=null); i++)
                    yield return null;
                Assert.IsNull(frontend.panel);
                Assert.IsNull(battle.panel);
                Assert.IsNull(overlay.panel);
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                if (hadEndpoint) PlayerPrefs.SetString(endpoint,previous); else PlayerPrefs.DeleteKey(endpoint);
                PlayerPrefs.Save();
            }
        }
    }
}
#endif
