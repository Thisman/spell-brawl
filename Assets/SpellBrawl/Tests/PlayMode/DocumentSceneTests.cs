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

        Scene gallery;

        [UnityTearDown]
        public IEnumerator UnloadGallery()
        {
            if (!gallery.IsValid() || !gallery.isLoaded) yield break;
            SceneManager.SetActiveScene(SceneManager.CreateScene("AfterGallery"));
            yield return SceneManager.UnloadSceneAsync(gallery);
        }

        static void CheckPadding(VisualElement element, string path)
        {
            // UI Toolkit rounds safe-area scaled coordinates to display pixels.
            var style = element.resolvedStyle;
            Assert.AreEqual(10,style.paddingTop,1,path);
            Assert.AreEqual(10,style.paddingRight,1,path);
            Assert.AreEqual(10,style.paddingBottom,1,path);
            Assert.AreEqual(10,style.paddingLeft,1,path);
        }

        static void CheckIcon(VisualElement icon, string path)
        {
            CheckPadding(icon,path);
            Assert.AreEqual(48,icon.worldBound.width,1,path);
            Assert.AreEqual(48,icon.worldBound.height,1,path);
            Assert.AreEqual(new Length(28),icon.resolvedStyle.backgroundSize.x,path);
            Assert.AreEqual(new Length(28),icon.resolvedStyle.backgroundSize.y,path);
        }

        [UnityTest]
        public IEnumerator SharedControlsKeepTheirSizeAndTextCase()
        {
            var font = UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/SpellBrawl/Art/Fonts/Resources/SpellBrawl.ttf");
            Assert.IsTrue(font);
            foreach (string scene in new[] { "Customization", "Effects", "Spells" })
            {
                yield return TestScenes.Load(scene,LoadSceneMode.Single);
                yield return null;
                yield return null;
                gallery = SceneManager.GetActiveScene();
                var page = Document(scene,"Gallery");
                foreach (var button in page.Query<Button>().ToList())
                {
                    if (button.worldBound.width <= 0 || !button.visible) continue;
                    string path = scene+"/"+button.parent.parent.name;
                    Assert.AreEqual(48,button.worldBound.height,1,path);
                    CheckPadding(button,path);
                    var icon = button.Q("icon");
                    var caption = button.Q<Label>("caption");
                    Assert.AreSame(font,caption.resolvedStyle.unityFont,path);
                    if (icon.resolvedStyle.display != DisplayStyle.None)
                    {
                        CheckIcon(icon,path);
                        Assert.AreEqual(button.worldBound.height,icon.worldBound.height,1,path);
                        Assert.AreEqual(button.worldBound.center.y,icon.worldBound.center.y,1,path);
                        Assert.AreEqual(24,icon.worldBound.center.x-button.worldBound.x,1,path);
                    }
                    if (button.ClassListContains("selection-cell"))
                    {
                        Assert.AreEqual(48,button.worldBound.width,1,path);
                        continue;
                    }
                    if (caption.text.Length > 1)
                        Assert.AreNotEqual(caption.text.ToUpperInvariant(),caption.text,path);
                }
                if (scene == "Customization") continue;
                var pause = page.Q("pause");
                var replay = page.Q("replay");
                Assert.AreEqual(pause.worldBound.size.x,replay.worldBound.size.x,1);
                Assert.AreEqual(pause.worldBound.size.y,replay.worldBound.size.y,1);
                Assert.AreEqual(pause.Q<Label>("caption").resolvedStyle.fontSize,
                    replay.Q<Label>("caption").resolvedStyle.fontSize);
            }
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
                CheckIcon(Visible(home,"user"),"user");
                foreach (string name in new[] { "play", "customize", "dice" })
                {
                    var action = Visible(home,name).Q<Button>();
                    CheckPadding(action,name);
                    CheckIcon(Visible(action,"icon"),name);
                    Assert.AreEqual(48,action.worldBound.height,1,name);
                    Assert.AreEqual(action.worldBound.x,action.Q("icon").worldBound.x,1,name);
                }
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
                    Assert.AreEqual(48,item.resolvedStyle.width,1);
                    Assert.AreEqual(48,item.resolvedStyle.height,1);
                    CheckIcon(Visible(item,"icon"),item.name);
                }
                for (int i=0; i<DraftRules.PickCount; ++i)
                {
                    if (i>0) yield return new WaitForSecondsRealtime(.18f); // draft double-tap guard
                    var choice = "choice"+i%3;
                    Assert.IsNotEmpty(((Label)Visible(draft.Q(choice),"title")).text);
                    yield return Submit(draft,choice);
                    if (i+1<DraftRules.PickCount)
                    {
                        Assert.IsTrue(draft.Q("pick"+(i+1)).ClassListContains("current"));
                        var chosen = draft.Q("pick"+i);
                        Assert.IsNotNull(Visible(chosen,"icon").resolvedStyle.backgroundImage.texture);
                        Assert.AreEqual(DisplayStyle.None,chosen.Q("caption").resolvedStyle.display);
                    }
                }
                Assert.AreEqual(DisplayStyle.None,draft.resolvedStyle.display);
                var hud = Visible(battle,"hud");
                var attack = Visible(hud,"attack");
                CheckPadding(attack.Q<Button>(),"attack");
                CheckIcon(Visible(attack,"icon"),"attack");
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
