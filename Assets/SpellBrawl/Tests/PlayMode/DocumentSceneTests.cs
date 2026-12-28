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
            var root = TestScenes.Document(sceneName,objectName).rootVisualElement;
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

        Scene loaded;

        [UnityTearDown]
        public IEnumerator Unload() => TestScenes.UnloadSingle(loaded);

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
            foreach (string scene in new[] { "ModelGallery", "EffectGallery", "SpellGallery" })
            {
                yield return TestScenes.Load(scene,LoadSceneMode.Single);
                yield return null;
                yield return null;
                loaded = SceneManager.GetActiveScene();
                var page = Document(scene,"Gallery");
                foreach (var button in page.Query<Button>().ToList())
                {
                    if (button.worldBound.width <= 0 || !button.visible) continue;
                    var slot = button.GetFirstAncestorOfType<PrefabSlot>().parent;
                    string path = scene+"/"+slot.name;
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
                        if (slot.ClassListContains("portrait"))
                        {
                            Assert.AreEqual(DisplayStyle.Flex,icon.resolvedStyle.display,path);
                            Assert.AreEqual(DisplayStyle.None,caption.resolvedStyle.display,path);
                        }
                        continue;
                    }
                    if (caption.text.Length > 1)
                        Assert.AreNotEqual(caption.text.ToUpperInvariant(),caption.text,path);
                }
                if (scene == "ModelGallery") continue;
                var pause = page.Q("pause");
                var replay = page.Q("replay");
                Assert.AreEqual(pause.worldBound.size.x,replay.worldBound.size.x,1);
                Assert.AreEqual(pause.worldBound.size.y,replay.worldBound.size.y,1);
                Assert.AreEqual(pause.Q<Label>("caption").resolvedStyle.fontSize,
                    replay.Q<Label>("caption").resolvedStyle.fontSize);
            }
        }

        [UnityTest]
        public IEnumerator QuickPlayLoadsOnlyTheCurrentScreen()
        {
            const string endpoint = "spellbrawl.api";
            bool hadEndpoint = PlayerPrefs.HasKey(endpoint);
            string previous = PlayerPrefs.GetString(endpoint);
            try
            {
                // A saved seat must not reconnect to a player's real room.
                RoomClient.Endpoint = "http://127.0.0.1:1/"+System.Guid.NewGuid().ToString("N");
                yield return TestScenes.Load("Main",LoadSceneMode.Single);
                loaded = SceneManager.GetActiveScene();
                yield return TestScenes.WaitForScenes("Main");
                Assert.AreEqual("Main",loaded.name);
                var overlay = Document("Main","Overlay");
                Assert.IsNull(overlay.Q("settings"));
                // Simulate the editor rebuilding the UI while the menu is open.
                var document = TestScenes.Document("Main","Main");
                document.enabled = false;
                document.enabled = true;
                yield return null;
                yield return null;
                var frontend = Document("Main","Main");
                Assert.AreSame(overlay.panel,frontend.panel);
                Assert.IsNull(frontend.Q("outfit"));
                Assert.IsNull(frontend.Q("lobby"));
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
                yield return TestScenes.WaitForScenes("Main","Wardrobe");
                Assert.AreEqual(DisplayStyle.None,frontend.resolvedStyle.display);
                var outfit = Visible(Document("Wardrobe","Wardrobe"),"outfit");
                Assert.AreSame(overlay.panel,outfit.panel);
                Assert.Less(Visible(outfit,"characters").worldBound.xMax,Visible(outfit,"outfit-preview").worldBound.xMin);
                for (int i=1; i<=OutfitCode.Count; ++i)
                {
                    var portrait = Visible(outfit,"character-"+i);
                    CheckIcon(Visible(portrait,"icon"),portrait.name);
                }
                int saved = PlayerPrefs.GetInt("spellbrawl.outfit",-1);
                yield return Submit(outfit,"outfit-close");
                yield return TestScenes.WaitForScenes("Main");
                Assert.IsNull(outfit.panel);
                Assert.AreEqual(saved,PlayerPrefs.GetInt("spellbrawl.outfit",-1));
                yield return Submit(Visible(frontend,"home"),"play");
                yield return TestScenes.WaitForScenes("Main","Preparation");
                Assert.AreEqual(DisplayStyle.None,frontend.resolvedStyle.display);
                var draft = Visible(Document("Preparation","Preparation"),"draft");
                Assert.AreSame(overlay.panel,draft.panel);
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
                yield return TestScenes.WaitForScenes("Main","Battle");
                Assert.IsNull(draft.panel);
                var battle = Document("Battle","Battle");
                Assert.AreSame(overlay.panel,battle.panel);
                Assert.IsNull(battle.Q("draft"));
                var hud = Visible(battle,"hud");
                var attack = Visible(hud,"attack");
                CheckPadding(attack.Q<Button>(),"attack");
                CheckIcon(Visible(attack,"icon"),"attack");
                Visible(hud,"spell-one");
                Visible(hud,"health-track");
                var overview = Visible(hud,"overview").worldBound;
                var battleNav = Visible(overlay,"nav");
                foreach (string key in new[] { "sound", "gear", "language" })
                {
                    var button = Visible(battleNav,key).Q<Button>().worldBound;
                    Assert.AreEqual(button.yMin,overview.yMin,1,key);
                    Assert.AreEqual(button.yMax,overview.yMax,1,key);
                    Assert.Less(overview.xMax,button.xMin,key);
                }
                yield return Submit(battleNav,"gear");
                Assert.IsFalse(hud.enabledInHierarchy);
                yield return Submit(Visible(overlay,"pause"),"leave");
                yield return Submit(Visible(overlay,"dialog"),"confirm");
                yield return TestScenes.WaitForScenes("Main");
                Visible(Visible(frontend,"home"),"play");
                Assert.IsNull(battle.panel);
                Assert.AreEqual(DisplayStyle.None,overlay.Q("dialog").resolvedStyle.display);
                Assert.AreSame(frontend,Document("Main","Main"));

                // Unload Main while Settings is still open. A single-mode load
                // would mask a leaked settings scene.
                yield return Submit(Visible(overlay,"nav"),"gear");
                yield return TestScenes.WaitForScenes("Main","Settings");
                var settings = Visible(Document("Settings","Settings"),"settings");
                Assert.AreSame(overlay.panel,settings.panel);
                Assert.IsFalse(home.enabledInHierarchy);
                yield return TestScenes.UnloadSingle(loaded);
                Assert.IsNull(settings.panel);
                Assert.IsNull(frontend.panel);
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
