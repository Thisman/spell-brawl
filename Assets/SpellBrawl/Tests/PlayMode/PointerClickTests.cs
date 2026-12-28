#if UNITY_EDITOR
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;
using MouseButton = UnityEngine.InputSystem.LowLevel.MouseButton;

namespace SpellBrawl.PlayTests
{
    public abstract class SceneInputTest
    {
        protected const string Skin = "spellbrawl.skin", Outfit = "spellbrawl.outfit", Endpoint = "spellbrawl.api";
        Scene scene, previous;
        GameObject oldCamera;
        protected Mouse mouse;
        Mouse oldMouse;
        InputSettings.EditorInputBehaviorInPlayMode routing;
        InputSettings.BackgroundBehavior previousFocus;
        bool background, visible, hadSkin, hadOutfit, hadEndpoint;
        CursorLockMode cursor;
        int skin, outfit;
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
            hadOutfit = PlayerPrefs.HasKey(Outfit);
            outfit = PlayerPrefs.GetInt(Outfit);
            PlayerPrefs.DeleteKey(Outfit);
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
            bool main = scene.IsValid() && scene.name=="Main";
            if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
            if (scene.IsValid() && scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
            if (mouse != null && mouse.added) InputSystem.RemoveDevice(mouse);
            if (oldMouse != null && oldMouse.added) oldMouse.MakeCurrent();
            InputSystem.settings.editorInputBehaviorInPlayMode = routing;
            InputSystem.settings.backgroundBehavior = previousFocus;
            if (hadSkin) PlayerPrefs.SetInt(Skin,skin); else PlayerPrefs.DeleteKey(Skin);
            if (hadOutfit) PlayerPrefs.SetInt(Outfit,outfit); else PlayerPrefs.DeleteKey(Outfit);
            if (hadEndpoint) PlayerPrefs.SetString(Endpoint,endpoint); else PlayerPrefs.DeleteKey(Endpoint);
            PlayerPrefs.Save();
            Application.runInBackground = background;
            Cursor.lockState = cursor;
            Cursor.visible = visible;
            if (oldCamera) oldCamera.SetActive(true);
            if (main) yield return TestScenes.WaitForScenes();
        }

        protected IEnumerator Open(string name)
        {
            yield return TestScenes.Load(name,LoadSceneMode.Additive);
            scene = SceneManager.GetSceneByName(name);
            Assert.AreEqual(name,scene.name);
            SceneManager.SetActiveScene(scene);
            yield return TestScenes.WaitForScenes(name);
        }

        protected IEnumerator CloseMain()
        {
            Assert.AreEqual("Main",scene.name);
            SceneManager.SetActiveScene(previous);
            yield return SceneManager.UnloadSceneAsync(scene);
            yield return TestScenes.WaitForScenes();
        }

        protected static VisualElement ScreenRoot(string name) =>
            TestScenes.Document(name,name).rootVisualElement;

        protected static IEnumerator WaitForLayout(string screen,string name)
        {
            var root = ScreenRoot(screen);
            for (int i=0;i<120;i++)
            {
                if (root.Q(name)?.Q<Button>() is Button button &&
                    button.userData != null && button.worldBound.width > 0 &&
                    button.panel.Pick(button.worldBound.center) == button) yield break;
                yield return null;
            }
            Assert.Fail(screen+" did not finish layout for "+name);
        }

        protected static T Read<T>(object instance,string field)
        {
            var info = instance.GetType().GetField(field,BindingFlags.NonPublic|BindingFlags.Instance);
            Assert.IsNotNull(info,instance.GetType().Name+"."+field);
            return (T)info.GetValue(instance);
        }

        protected static bool Headless => Application.isBatchMode && SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null;

        protected static Rect GalleryButton(string parent,string name)
        {
            if (Headless) return new Rect(50,50,100,50);
            var root = GameObject.Find("Gallery").GetComponent<UIDocument>().rootVisualElement;
            var bounds = root.Q(parent).Q(name).Q<Button>().worldBound;
            Assert.Greater(bounds.width,0,name);
            return bounds;
        }

        protected static void CheckHit(LocalUi ui,Rect button,bool expected)
        {
            var read = typeof(LocalUi).GetMethod("ReadPointer",BindingFlags.Instance|BindingFlags.NonPublic);
            Assert.IsNotNull(read);
            read.Invoke(ui,null);
            var release = typeof(LocalUi).GetMethod("ReleasedInside",BindingFlags.Instance|BindingFlags.NonPublic);
            bool Hit() => (bool)release.Invoke(ui,new object[] {button});
            Assert.AreEqual(expected,Hit());
            Assert.IsFalse(Hit(),"The click must be consumed only once");
        }

        protected IEnumerator Click(Component controller,Rect button,string field,int expected,bool moveAway)
        {
            var ui = Read<LocalUi>(controller,"ui");
            int before = Read<int>(controller,field);
            if (!Headless) Assert.AreNotEqual(before,expected);
            var point = button.center*ui.Scale;
            var position = new Vector2(point.x,Screen.height-point.y);
            var state = new MouseState {position=position};
            InputSystem.QueueStateEvent(mouse,state.WithButton(MouseButton.Left));
            yield return null;
            if (Headless) CheckHit(ui,button,false);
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
            // Controllers dispatch queued releases during LateUpdate.
            for (int i=0; i<24 && Read<int>(controller,field)==before; ++i) yield return null;
            Assert.Greater(ui.Width,0,"Game view did not repaint "+scene.name+" in this Editor session");
            Assert.AreEqual(expected,Read<int>(controller,field),scene.name+(moveAway ? " release + move" : " ordinary click"));
            yield return null;
            Assert.AreEqual(expected,Read<int>(controller,field),"The same click fired twice");
        }

    }

    // Exercise the real scene controllers. A release followed by movement can
    // arrive in one input update, before the next Game view repaint.
    public sealed class PointerClickTests : SceneInputTest
    {
        [UnityTest]
        public IEnumerator WardrobeSavesEachCharacterImmediately()
        {
            // Isolate this scene from a real player's pending reconnect token.
            RoomClient.Endpoint = "http://127.0.0.1:1/"+System.Guid.NewGuid().ToString("N");
            PlayerPrefs.SetInt(Outfit,144);
            PlayerPrefs.SetInt(Skin,5);
            yield return Open("Main");
            var game = Camera.main.GetComponent<LocalGame>();
            Assert.IsTrue(game);
            if (Headless) Assert.Ignore("Requires UI Toolkit panel layout");
            game.SendMessage("OpenCustomization");
            yield return TestScenes.WaitForScenes("Main","Wardrobe");
            yield return WaitForLayout("Wardrobe","character-1");
            var outfit = ScreenRoot("Wardrobe").Q("outfit");
            Assert.IsTrue(outfit.Q("character-1").ClassListContains("chosen"));
            var fallback = Read<DressingRoom>(game,"display").Hero;
            Assert.AreEqual((170,3),(fallback.Outfit,fallback.Skin));
            for (int step=1;step<=OutfitCode.Count;step++)
            {
                int i = 1+step%OutfitCode.Count;
                var cell = outfit.Q("character-"+i);
                int code = OutfitCode.ForCharacter(i);
                yield return Click(game,cell.worldBound,"outfit",code,i%2==1);
                Assert.IsTrue(cell.ClassListContains("chosen"));
                Assert.AreEqual(1,outfit.Query(className:"chosen").ToList().Count);
                Assert.AreEqual(code,Read<DressingRoom>(game,"display").Hero.Outfit);
                Assert.AreEqual(OutfitCode.Palette(code),Read<DressingRoom>(game,"display").Hero.Skin);
                Assert.AreEqual(code,PlayerPrefs.GetInt(Outfit,-1));
                Assert.AreEqual(OutfitCode.Palette(code),PlayerPrefs.GetInt(Skin,-1));
                Assert.IsTrue(string.IsNullOrEmpty(cell.Q<Button>().tooltip));
            }
        }

        [UnityTest]
        public IEnumerator TouchSelectsAPortraitAndSpinsOnlyThePreview()
        {
            if (Headless) Assert.Ignore("Requires UI Toolkit panel layout");
            RoomClient.Endpoint = "http://127.0.0.1:1/"+System.Guid.NewGuid().ToString("N");
            yield return Open("Main");
            var game = Camera.main.GetComponent<LocalGame>();
            game.SendMessage("OpenCustomization");
            yield return TestScenes.WaitForScenes("Main","Wardrobe");
            string last = "character-"+OutfitCode.Count;
            yield return WaitForLayout("Wardrobe",last);
            var root = ScreenRoot("Wardrobe");
            var ui = Read<LocalUi>(game,"ui");
            var previous = Touchscreen.current;
            var screen = InputSystem.AddDevice<Touchscreen>();
            try
            {
                InputSystem.EnableDevice(screen);
                screen.MakeCurrent();
                void Finger(int id, Vector2 point, UnityEngine.InputSystem.TouchPhase phase)
                {
                    point *= ui.Scale;
                    point.y = Screen.height - point.y;
                    InputSystem.QueueStateEvent(screen,new TouchState {touchId=id,position=point,phase=phase});
                }
                var cell = root.Q(last);
                Finger(1,cell.worldBound.center,UnityEngine.InputSystem.TouchPhase.Began);
                yield return null;
                Finger(1,cell.worldBound.center,UnityEngine.InputSystem.TouchPhase.Ended);
                yield return null;
                yield return null;
                int chosen = OutfitCode.ForCharacter(OutfitCode.Count);
                var hero = Read<DressingRoom>(game,"display").Hero;
                Assert.AreEqual(chosen,hero.Outfit);
                yield return null; // LateUpdate binds the selection frame after the model changes.
                Assert.IsTrue(cell.ClassListContains("chosen"));
                var rotation = hero.transform.rotation;
                var start = root.Q("outfit-preview").worldBound.center;
                var end = start+Vector2.right*120;
                Finger(2,start,UnityEngine.InputSystem.TouchPhase.Began);
                yield return null;
                Finger(2,end,UnityEngine.InputSystem.TouchPhase.Moved);
                yield return null;
                Finger(2,end,UnityEngine.InputSystem.TouchPhase.Ended);
                yield return new WaitForSeconds(.2f);
                Assert.Greater(Quaternion.Angle(rotation,hero.transform.rotation),10);
                Assert.AreEqual(chosen,PlayerPrefs.GetInt(Outfit,-1));
            }
            finally
            {
                InputSystem.RemoveDevice(screen);
                if (previous != null && previous.added) previous.MakeCurrent();
            }
        }

        [UnityTest]
        public IEnumerator SpellsSelectsBothGalleryTabs()
        {
            yield return Open("SpellGallery");
            var gallery = Camera.main.GetComponent<SpellGallery>();
            Assert.IsTrue(gallery);
            yield return Click(gallery,GalleryButton("tabs","ultimates"),"tab",1,true);
            yield return Click(gallery,GalleryButton("tabs","items"),"tab",2,false);
        }

        [UnityTest]
        public IEnumerator GalleryCharacterSelectionDoesNotSave()
        {
            int initial = OutfitCode.ForCharacter(1);
            PlayerPrefs.SetInt(Outfit,initial);
            PlayerPrefs.SetInt(Skin,OutfitCode.Palette(initial));
            yield return Open("ModelGallery");
            var gallery = Camera.main.GetComponent<ModelGallery>();
            Assert.IsTrue(gallery);
            Assert.AreEqual(initial,Read<int>(gallery,"outfit"));
            Rect Portrait(int i) => GalleryButton("characters","character-"+i);
            yield return Click(gallery,Portrait(OutfitCode.Count),"outfit",OutfitCode.ForCharacter(OutfitCode.Count),true);
            yield return Click(gallery,Portrait(6),"outfit",OutfitCode.ForCharacter(6),false);
            Assert.AreEqual(initial,PlayerPrefs.GetInt(Outfit));
            Assert.AreEqual(OutfitCode.Palette(initial),PlayerPrefs.GetInt(Skin));
            yield return Click(gallery,Portrait(1),"outfit",initial,false);
        }
    }
}
#endif
