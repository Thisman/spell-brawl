#if UNITY_EDITOR
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SpellBrawl.PlayTests
{
    public abstract class SceneInputTest
    {
        protected const string Skin = "spellbrawl.skin", Endpoint = "spellbrawl.api";
        Scene scene, previous;
        GameObject oldCamera;
        protected Mouse mouse;
        Mouse oldMouse;
        InputSettings.EditorInputBehaviorInPlayMode routing;
        InputSettings.BackgroundBehavior previousFocus;
        bool background, visible, hadSkin, hadEndpoint;
        CursorLockMode cursor;
        int skin;
        string endpoint;

        [SetUp]
        public void SetUp()
        {
            previous = SceneManager.GetActiveScene();
            oldCamera = Camera.main ? Camera.main.gameObject : null;
            background = Application.runInBackground;
            cursor = Cursor.lockState;
            visible = Cursor.visible;
            hadSkin = PlayerPrefs.HasKey(Skin);
            skin = PlayerPrefs.GetInt(Skin);
            hadEndpoint = PlayerPrefs.HasKey(Endpoint);
            endpoint = PlayerPrefs.GetString(Endpoint);
            routing = InputSystem.settings.editorInputBehaviorInPlayMode;
            previousFocus = InputSystem.settings.backgroundBehavior;
            oldMouse = Mouse.current;

            if (oldCamera) oldCamera.SetActive(false);
            // Route the synthetic keyboard and mouse to the test scene even
            // when the user has another Editor tab focused. TearDown restores both.
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            mouse = InputSystem.AddDevice<Mouse>();
            InputSystem.EnableDevice(mouse);
            mouse.MakeCurrent();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (window) window.Close();
            if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
            if (scene.IsValid() && scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
            if (mouse != null && mouse.added) InputSystem.RemoveDevice(mouse);
            if (oldMouse != null && oldMouse.added) oldMouse.MakeCurrent();
            InputSystem.settings.editorInputBehaviorInPlayMode = routing;
            InputSystem.settings.backgroundBehavior = previousFocus;
            if (hadSkin) PlayerPrefs.SetInt(Skin,skin); else PlayerPrefs.DeleteKey(Skin);
            if (hadEndpoint) PlayerPrefs.SetString(Endpoint,endpoint); else PlayerPrefs.DeleteKey(Endpoint);
            PlayerPrefs.Save();
            Application.runInBackground = background;
            Cursor.lockState = cursor;
            Cursor.visible = visible;
            if (oldCamera) oldCamera.SetActive(true);
        }

        protected IEnumerator Open(string name)
        {
            string path = "Assets/SpellBrawl/Scenes/"+name+".unity";
            if (SceneUtility.GetBuildIndexByScenePath(path)<0)
                yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                    path,new LoadSceneParameters(LoadSceneMode.Additive));
            else
                yield return SceneManager.LoadSceneAsync(name,LoadSceneMode.Additive);
            scene = SceneManager.GetSceneAt(SceneManager.sceneCount-1);
            Assert.AreEqual(name,scene.name);
            SceneManager.SetActiveScene(scene);
            yield return null;
            yield return null;
        }

        protected static T Read<T>(object instance,string field)
        {
            var info = instance.GetType().GetField(field,BindingFlags.NonPublic|BindingFlags.Instance);
            Assert.IsNotNull(info,instance.GetType().Name+"."+field);
            return (T)info.GetValue(instance);
        }

        // A batch Editor has no Game view window. Drive the same IMGUI pass
        // inside a temporary Editor window, with the controller unchanged.
        sealed class ClickView : EditorWindow
        {
            public Component controller;
            void OnGUI()
            {
                if (controller && Event.current.type == EventType.Repaint)
                    controller.SendMessage("OnGUI");
            }
        }

        ClickView window;
        protected void BatchRepaint(Component controller)
        {
            if (!Application.isBatchMode) return;
            if (!window)
            {
                window = ScriptableObject.CreateInstance<ClickView>();
                float dpi = EditorGUIUtility.pixelsPerPoint;
                window.position = new Rect(0,0,Screen.width/dpi,Screen.height/dpi);
                window.ShowPopup();
            }
            window.controller = controller;
            window.SendEvent(new Event { type = EventType.Repaint });
        }

        // A null graphics device cannot host an EditorWindow at all. In that
        // configuration exercise the controller's actual input and hit-test path.
        protected static bool Headless => Application.isBatchMode && SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null;

        protected static Rect SpellTab(int index)
        {
            float scale = LocalUi.Scale;
            float left = Mathf.Max(22,(Screen.width/scale*.54f-400)/2);
            float top = (Screen.height/scale-648)/2;
            return new Rect(left+19+index*122,top+63,117,41);
        }

        protected static void CheckHit(LocalUi ui,Rect button,bool expected)
        {
            var read = typeof(LocalUi).GetMethod("ReadPointer",BindingFlags.Instance|BindingFlags.NonPublic);
            Assert.IsNotNull(read);
            read.Invoke(ui,null);
            Assert.AreEqual(expected,ui.Hit(button));
            Assert.IsFalse(ui.Hit(button),"The click must be consumed only once");
        }

        protected IEnumerator Click(Component controller,Rect button,string field,int expected,bool moveAway)
        {
            var ui = Read<LocalUi>(controller,"ui");
            int before = Read<int>(controller,field);
            if (!Headless) Assert.AreNotEqual(before,expected);
            var point = button.center*LocalUi.Scale;
            var position = new Vector2(point.x,Screen.height-point.y);
            var state = new MouseState {position=position};
            InputSystem.QueueStateEvent(mouse,state.WithButton(MouseButton.Left));
            yield return null;
            if (Headless) CheckHit(ui,button,false); else BatchRepaint(controller);
            Assert.AreEqual(before,Read<int>(controller,field),"Press alone should not activate a button");
            InputSystem.QueueStateEvent(mouse,new MouseState {position=position});
            if (moveAway)
            {
                var outside = new Vector2(Screen.width-2,2);
                InputSystem.QueueStateEvent(mouse,new MouseState {position=outside,delta=outside-position});
            }
            yield return null;
            if (Headless)
            {
                CheckHit(ui,button,true);
                yield break;
            }
            BatchRepaint(controller);
            // The test runner resumes before OnGUI, and the Editor can render
            // less frequently than the input loop during a batch test run.
            for (int i=0; i<24 && Read<int>(controller,field)==before; ++i) yield return null;
            Assert.Greater(ui.Width,0,"Game view did not repaint "+scene.name+" in this Editor session");
            Assert.AreEqual(expected,Read<int>(controller,field),scene.name+(moveAway ? " release + move" : " ordinary click"));
            yield return null;
            BatchRepaint(controller);
            Assert.AreEqual(expected,Read<int>(controller,field),"The same click fired twice");
        }

    }

    // Exercise the real scene controllers. A release followed by movement can
    // arrive in one input update, before the next Game view repaint.
    public sealed class PointerClickTests : SceneInputTest
    {
        [UnityTest]
        public IEnumerator MainChangesSkinOnceForEachClick()
        {
            // Isolate this scene from a real player's pending reconnect token.
            RoomClient.Endpoint = "http://127.0.0.1:1/"+System.Guid.NewGuid().ToString("N");
            PlayerPrefs.SetInt(Skin,0);
            yield return Open("Main");
            var game = Camera.main.GetComponent<LocalGame>();
            Assert.IsTrue(game);
            float unit = Mathf.Clamp(Mathf.Min(Screen.width*.0125f,Screen.height*.0235f),13,21)/16;
            float scale = LocalUi.Scale;
            Rect Arrow(float dx) => new Rect((Screen.width*.73f+dx*unit)/scale,
                (Screen.height*.96f-101*unit)/scale,34*unit/scale,46*unit/scale);
            yield return Click(game,Arrow(118),"skin",1,true);
            if (!Headless) Assert.AreEqual(1,PlayerPrefs.GetInt(Skin));
            yield return Click(game,Arrow(-152),"skin",0,false);
            if (!Headless) Assert.AreEqual(0,PlayerPrefs.GetInt(Skin));
        }

        [UnityTest]
        public IEnumerator SpellsSelectsBothGalleryTabs()
        {
            yield return Open("Spells");
            var gallery = Camera.main.GetComponent<SpellGallery>();
            Assert.IsTrue(gallery);
            yield return Click(gallery,SpellTab(1),"tab",1,true);
            yield return Click(gallery,SpellTab(2),"tab",2,false);
        }

        [UnityTest]
        public IEnumerator CustomizationAppliesBothHatSelections()
        {
            yield return Open("Customization");
            var gallery = Camera.main.GetComponent<ModelGallery>();
            Assert.IsTrue(gallery);
            int initial = Read<int>(gallery,"outfit");
            float w = Screen.width/LocalUi.Scale, h = Screen.height/LocalUi.Scale;
            float scale = Mathf.Min(1,w*.44f/449);
            Rect Hat(int i) => new Rect(w*.25f+(-142+i*73.25f)*scale,h*.5f-144*scale,65*scale,65*scale);
            int next = (initial+1)&3;
            yield return Click(gallery,Hat(next),"outfit",ModelGallery.Change(initial,0,next),true);
            yield return Click(gallery,Hat(initial&3),"outfit",initial,false);
        }
    }
}
#endif
