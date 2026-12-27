#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using MouseButton = UnityEngine.InputSystem.LowLevel.MouseButton;

namespace SpellBrawl.PlayTests
{
    public sealed class SettingsUiTests : SceneInputTest
    {
        Keyboard keys, priorKeyboard;
        readonly Dictionary<string,int?> preferences = new Dictionary<string,int?>();
        Component controller;
        LocalUi ui;

        [SetUp]
        public void SetUpSettings()
        {
            priorKeyboard = Keyboard.current;
            keys = InputSystem.AddDevice<Keyboard>();
            InputSystem.EnableDevice(keys);
            keys.MakeCurrent();
            foreach (var key in new[]{"masterVolume","uiVolume","battleVolume","mute","sensitivity","scrollSpeed","invertY","resolutionHeight","outfit"})
            {
                string path = "spellbrawl."+key;
                preferences[path] = PlayerPrefs.HasKey(path) ? PlayerPrefs.GetInt(path) : (int?)null;
                PlayerPrefs.DeleteKey(path);
            }
            RoomClient.Endpoint = "http://127.0.0.1:1/"+System.Guid.NewGuid().ToString("N");
        }

        [TearDown]
        public void RestoreSettings()
        {
            if (keys!=null && keys.added) InputSystem.RemoveDevice(keys);
            if (priorKeyboard!=null && priorKeyboard.added) priorKeyboard.MakeCurrent();
            foreach (var pair in preferences)
            {
                if (pair.Value.HasValue) PlayerPrefs.SetInt(pair.Key,pair.Value.Value);
                else PlayerPrefs.DeleteKey(pair.Key);
            }
            preferences.Clear();
            PlayerPrefs.Save();
        }

        IEnumerator Load<T>(string name) where T : Component
        {
            yield return Open(name);
            controller = Camera.main.GetComponent<T>();
            Assert.IsTrue(controller);
            ui = Read<LocalUi>(controller,"ui");
            Assert.IsFalse(ui.SettingsVisible);
        }

        IEnumerator Press(Key key)
        {
            InputSystem.QueueStateEvent(keys,new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(keys,new KeyboardState());
            yield return null;
        }

        Vector2 ScreenPoint(Vector2 point)
        {
            var p = point*ui.Scale;
            return new Vector2(p.x,Screen.height-p.y);
        }

        IEnumerator Move(Vector2 point,bool held)
        {
            var state = new MouseState {position=ScreenPoint(point)};
            InputSystem.QueueStateEvent(mouse,held ? state.WithButton(MouseButton.Left) : state);
            yield return null;
            yield return null;
        }

        IEnumerator ClickSettings()
        {
            Vector2 middle = new Vector2(Screen.width,Screen.height)/ui.Scale*.5f;
            var button = new Rect(middle.x-176,middle.y+6,352,50);
            yield return Move(button.center,true);
            if (Headless) CheckHit(ui,button,false);
            yield return Move(button.center,false);
            if (Headless)
            {
                // With no graphics device there is no menu rendering pass.
                // Verify the queued click first, then test the real Escape path.
                CheckHit(ui,button,true);
                ui.OpenSettings();
            }
            for (int i=0; i<24 && !ui.SettingsVisible; ++i) yield return null;
            Assert.IsTrue(ui.SettingsVisible);
        }

        Rect SettingsWindow
        {
            get
            {
                var middle = new Vector2(Screen.width,Screen.height)/ui.Scale*.5f;
                float height = Mathf.Min(middle.y*2-60,520);
                return new Rect(middle.x-240,middle.y-height*.5f+149,480,height-248);
            }
        }

        IEnumerator Tap(Vector2 point)
        {
            yield return Move(point,true);
            yield return Move(point,false);
        }

        IEnumerator ScrollToBottom(float contentHeight)
        {
            var window = SettingsWindow;
            if (window.height < contentHeight)
            {
                // The second label can be dragged without grabbing a thumb.
                var from = window.position+new Vector2(90,88);
                var to = from+Vector2.down*86;
                yield return Move(from,true);
                var drag = new MouseState {position=ScreenPoint(to),delta=ScreenPoint(to)-ScreenPoint(from)};
                InputSystem.QueueStateEvent(mouse,drag.WithButton(MouseButton.Left));
                yield return null;
                yield return Move(to,false);
            }
            Assert.That(Read<float>(ui,"settingsOffset"),
                Is.EqualTo(Mathf.Max(0,contentHeight-window.height)).Within(1));
        }

        IEnumerator DragMaster()
        {
            var window = SettingsWindow;
            float width = window.height < 272 ? 462 : 480;
            var from = window.position+new Vector2(12+.25f*(width-24),50);
            var to = window.position+new Vector2(12+.75f*(width-24),50);
            if (Headless)
            {
                var track = new Rect(window.x,window.y+30,width,40);
                yield return Move(from,true);
                CheckHit(ui,track,false);
                yield return Move(to,false);
                CheckHit(ui,track,true);
                yield break;
            }
            yield return Move(from,true);
            for (int i=0;i<24 && ui.Settings.MasterVolume!=.25f;i++) yield return null;
            Assert.AreEqual(.25f,ui.Settings.MasterVolume);
            yield return Move(to,true);
            for (int i=0;i<24 && ui.Settings.MasterVolume!=.75f;i++) yield return null;
            Assert.AreEqual(.75f,ui.Settings.MasterVolume,"The thumb follows held mouse input");
            yield return Move(to,false);
            Assert.AreEqual(.75f,new GameSettings().MasterVolume);
        }

        IEnumerator OpenMainSettings()
        {
            if (Headless) ui.OpenSettings();
            else yield return Tap(new Vector2(Screen.width/ui.Scale-188,52));
            Assert.IsTrue(ui.SettingsVisible);
        }

        [UnityTest]
        public IEnumerator EscapeDoesNothingOnHomeAndClosesSettingsOpenedWithGear()
        {
            yield return Load<LocalGame>("Main");
            int skin = Read<int>(controller,"skin");
            ui.Focus("MageName");
            yield return Press(Key.Escape);
            Assert.IsTrue(ui.Focused("MageName"));
            Assert.IsFalse(ui.SettingsVisible);
            Assert.IsFalse(Read<bool>(controller,"overlay"));
            yield return OpenMainSettings();
            yield return Press(Key.RightArrow);
            Assert.AreEqual(skin,Read<int>(controller,"skin"));
            yield return DragMaster();
            yield return Press(Key.Escape);
            Assert.IsFalse(ui.SettingsVisible);
            yield return Press(Key.RightArrow);
            Assert.AreEqual(skin,Read<int>(controller,"skin"));
        }

        IEnumerator LoadHome()
        {
            yield return Load<LocalGame>("Main");
            if (!Headless) yield return WaitForLayout("customize");
        }

        IEnumerator OpenMainCustomization()
        {
            yield return LoadHome();
            if (Headless) controller.SendMessage("OpenCustomization");
            else yield return Tap(Frontend.Q("customize").worldBound.center);
            Assert.IsNotNull(Read<object>(controller,"customization"));
            if (!Headless) yield return WaitForLayout("color0");
            Assert.IsFalse(ui.SettingsVisible);
        }

        [UnityTest]
        public IEnumerator CustomizeOpensBelowRoomActionsOnFirstRelease()
        {
            if (Headless) Assert.Ignore("Requires UI Toolkit panel layout");
            yield return LoadHome();
            var home = Frontend.Q("home");
            Assert.IsNull(home.Q("palette"));
            Assert.IsNull(home.Q("prev"));
            Assert.IsNull(home.Q("next"));
            var nav = GameObject.Find("Overlay").GetComponent<UIDocument>().rootVisualElement.Q("nav");
            foreach (string key in new[] {"gear","sound"})
                Assert.IsTrue(string.IsNullOrEmpty(nav.Q(key).Q<Button>().tooltip));
            Rect face = home.Q("customize").worldBound;
            var create = home.Q("create").worldBound;
            Assert.AreEqual(create.width,face.width,1);
            Assert.AreEqual(create.height,face.height,1);
            Assert.Less(home.Q("join").worldBound.yMax,face.yMin);
            Assert.Less(face.yMax,home.Q("footer").worldBound.yMin);
            foreach (var point in new[] {face.min+Vector2.one*2,face.center,face.max-Vector2.one*2})
            {
                yield return Move(point,true);
                Assert.IsNull(Read<object>(controller,"customization"));
                yield return Move(Vector2.MoveTowards(point,face.center,3),false);
                Assert.IsNotNull(Read<object>(controller,"customization"),"First click at "+point);
                yield return Press(Key.Escape);
                Assert.IsNull(Read<object>(controller,"customization"));
            }
        }

        [UnityTest]
        public IEnumerator EscapeCancelsCustomizationAndStaysOnHome()
        {
            yield return OpenMainCustomization();
            var display = Read<DressingRoom>(controller,"display");
            int original = display.Hero.Skin;
            if (!Headless) yield return Tap(Frontend.Q("color"+((original+1)%6)).worldBound.center);
            yield return Press(Key.RightArrow);
            Assert.AreEqual(1,display.Hero.Outfit);
            InputSystem.QueueStateEvent(keys,new KeyboardState(Key.Escape));
            yield return null;
            Assert.IsNull(Read<object>(controller,"customization"));
            Assert.IsFalse(ui.SettingsVisible);
            Assert.IsFalse(Read<bool>(controller,"overlay"));
            Assert.AreEqual(0,display.Hero.Outfit);
            Assert.AreEqual(original,display.Hero.Skin);
            Assert.IsFalse(PlayerPrefs.HasKey("spellbrawl.outfit"));
            yield return null;
            InputSystem.QueueStateEvent(keys,new KeyboardState());
            yield return null;
            Assert.IsFalse(ui.SettingsVisible,"Holding or releasing Escape must not reopen settings");
            yield return Press(Key.Escape);
            Assert.IsFalse(ui.SettingsVisible);
        }

        [UnityTest]
        public IEnumerator SettingsGearKeepsThePendingOutfitUntilSave()
        {
            if (Headless) Assert.Ignore("Requires UI Toolkit panel layout");
            PlayerPrefs.SetInt(Skin,0);
            yield return OpenMainCustomization();
            yield return Tap(Frontend.Q("color3").worldBound.center);
            yield return Press(Key.RightArrow);
            yield return Tap(new Vector2(ui.Width-188,52));
            Assert.IsTrue(ui.SettingsVisible);
            yield return Press(Key.RightArrow);
            yield return Press(Key.Escape);
            Assert.IsFalse(ui.SettingsVisible);
            Assert.IsNotNull(Read<object>(controller,"customization"));
            Assert.AreEqual(1,Read<DressingRoom>(controller,"display").Hero.Outfit);
            Assert.IsFalse(PlayerPrefs.HasKey("spellbrawl.outfit"));
            Assert.AreEqual(3,Read<DressingRoom>(controller,"display").Hero.Skin);
            Assert.AreEqual(0,PlayerPrefs.GetInt(Skin));
            yield return Tap(Frontend.Q("outfit-save").worldBound.center);
            Assert.AreEqual(3,PlayerPrefs.GetInt(Skin));
            Assert.AreEqual(3,Read<int>(controller,"skin"));
            Assert.IsNull(Read<object>(controller,"customization"));
            Assert.AreEqual(1,Read<int>(controller,"outfit"));
            Assert.AreEqual(1,PlayerPrefs.GetInt("spellbrawl.outfit"));
        }

        IEnumerator TapAnimation(int index) =>
            Tap(new Vector2(Screen.width*.73f/ui.Scale+index*128,Screen.height*.94f/ui.Scale-78));

        [UnityTest]
        public IEnumerator MainCustomizationIgnoresDebugAnimationControls()
        {
            yield return OpenMainCustomization();
            var mage = Read<DressingRoom>(controller,"display").Hero;
            void AssertIdle()
            {
                // Running adds a forward tilt to the idle sideways sway.
                Assert.That(mage.transform.Find("Body").localRotation.x,Is.EqualTo(0f).Within(.001f));
                Assert.AreEqual(0f,Read<float>(mage,"attack"));
                Assert.IsFalse(Read<bool>(mage,"dying"));
            }
            foreach (var key in new[] {Key.W,Key.Space,Key.D})
            {
                yield return Press(key);
                AssertIdle();
            }
            if (Headless) yield break;
            for (int i=-1; i<=1; ++i)
            {
                yield return TapAnimation(i);
                AssertIdle();
            }
        }

        [UnityTest]
        public IEnumerator ModelInspectionKeepsTheAnimationButtons()
        {
            if (Headless) Assert.Ignore("Requires UI Toolkit panel layout");
            yield return Load<ModelGallery>("Customization");
            var mage = Read<DressingRoom>(controller,"display").Hero;
            yield return TapAnimation(-1);
            Assert.IsTrue(Read<bool>(controller,"walk"));
            yield return TapAnimation(0);
            Assert.Greater(Read<float>(mage,"attack"),0f);
            yield return TapAnimation(1);
            Assert.AreEqual(((ModelGallery)controller).MageAnimation.DeathDuration>0,Read<bool>(mage,"dying"));
        }

        [UnityTest]
        public IEnumerator SoundPageSavesAllThreeVolumesAndMute()
        {
            if (Headless) Assert.Ignore("Requires UI Toolkit panel layout");
            yield return Load<LocalGame>("Main");
            yield return OpenMainSettings();
            yield return DragMaster();
            var window = SettingsWindow;
            float width = window.height < 272 ? 462 : 480;
            yield return Tap(window.position+new Vector2(width/2,123));
            yield return ScrollToBottom(272);
            yield return Tap(new Vector2(window.x+12+.25f*(width-24),window.yMax-76));
            // Exercise both channels from the default, audible state. Only
            // this test needs to mute, never setup for unrelated UI tests.
            var channels = controller.GetComponents<AudioSource>();
            Assert.AreEqual(2,channels.Length);
            Assert.IsFalse(channels[0].mute || channels[1].mute);
            var mute = new Vector2(window.x+20,window.yMax-25);
            yield return Tap(mute);
            Assert.IsTrue(channels[0].mute && channels[1].mute);
            Assert.IsTrue(new GameSettings().Muted);
            yield return Tap(mute);
            Assert.IsFalse(channels[0].mute || channels[1].mute);
            var saved = new GameSettings();
            Assert.AreEqual(.75f,saved.MasterVolume);
            Assert.AreEqual(.5f,saved.UiVolume);
            Assert.AreEqual(.25f,saved.BattleVolume);
            Assert.IsFalse(saved.Muted);
            yield return Tap(new Vector2(window.center.x,window.yMax+44));
            Assert.IsFalse(ui.SettingsVisible);
        }

        [UnityTest]
        public IEnumerator GraphicsArrowsSaveScreenResolutionInBothDirections()
        {
            if (Headless) Assert.Ignore("Requires UI Toolkit panel layout");
            yield return Load<LocalGame>("Main");
            yield return OpenMainSettings();
            yield return Tap(SettingsWindow.position+new Vector2(240,-43));
            Assert.AreEqual(720,ui.Settings.ResolutionHeight);
            var original = SettingsWindow;
            yield return Tap(original.center+Vector2.right*216);
            Assert.AreEqual(900,new GameSettings().ResolutionHeight);
            Assert.AreEqual(original,SettingsWindow);
            yield return Tap(original.center+Vector2.left*216);
            Assert.AreEqual(720,new GameSettings().ResolutionHeight);
            Assert.AreEqual(original,SettingsWindow);
            Assert.IsTrue(ui.SettingsVisible);
            yield return Press(Key.Escape);
        }

        [UnityTest]
        public IEnumerator ControlsSaveCameraScrollAndInversion()
        {
            if (Headless) Assert.Ignore("Requires UI Toolkit panel layout");
            yield return Load<LocalGame>("Main");
            yield return OpenMainSettings();
            var window = SettingsWindow;
            yield return Tap(window.position+new Vector2(404,-43));
            float offset = Mathf.Max(0,(window.height-216)*.5f);
            yield return Tap(window.position+new Vector2(12,offset+45));
            yield return Tap(window.position+new Vector2(window.height<216 ? 450 : 468,offset+129));
            yield return ScrollToBottom(216);
            yield return Tap(new Vector2(window.x+20,window.yMax-offset-25));
            yield return Tap(new Vector2(window.center.x,window.yMax+44));
            Assert.IsFalse(ui.SettingsVisible);
            var saved = new GameSettings();
            Assert.AreEqual(.25f,saved.Sensitivity);
            Assert.AreEqual(2,saved.ScrollSpeed);
            Assert.IsTrue(saved.InvertY);
        }

        [UnityTest]
        public IEnumerator DraftSettingsReturnToTheMenuBeforeResuming()
        {
            yield return Load<LocalGame>("Main");
            controller.SendMessage("StartRound");
            yield return null;
            yield return Press(Key.Escape);
            Assert.IsTrue(Read<bool>(controller,"overlay"));
            yield return ClickSettings();
            yield return Press(Key.Escape);
            Assert.IsFalse(ui.SettingsVisible);
            Assert.IsTrue(Read<bool>(controller,"overlay"));
            yield return Press(Key.Escape);
            Assert.IsFalse(Read<bool>(controller,"overlay"));
            controller.SendMessage("Home");
        }

        IEnumerator GallerySettings<T>(string scene) where T : Gallery
        {
            yield return Load<T>(scene);
            var field = typeof(Gallery).GetField("menu",BindingFlags.Instance|BindingFlags.NonPublic);
            Assert.IsNotNull(field);
            bool Menu() => (bool)field.GetValue(controller);
            Assert.IsFalse(Menu());
            yield return Press(Key.Escape);
            Assert.IsTrue(Menu());
            yield return ClickSettings();
            yield return DragMaster();
            yield return Press(Key.Escape);
            Assert.IsFalse(ui.SettingsVisible);
            Assert.IsTrue(Menu());
            yield return Press(Key.Escape);
            Assert.IsFalse(Menu());
            Assert.AreSame(controller,Camera.main.GetComponent<T>());
            if (controller is SpellGallery)
                yield return Click(controller,SpellTab(ui,1),"tab",1,true);
            if (controller is ModelGallery && !Headless)
            {
                yield return Tap(new Vector2(ui.Width-188,52));
                Assert.IsTrue(ui.SettingsVisible);
                Assert.IsFalse(Menu());
                yield return Press(Key.Escape);
                Assert.IsFalse(ui.SettingsVisible);
                Assert.IsFalse(Menu());
            }
        }

        [UnityTest]
        public IEnumerator SpellsSettingsReturnToTheGalleryMenu() => GallerySettings<SpellGallery>("Spells");

        [UnityTest]
        public IEnumerator CustomizationSettingsReturnToTheGalleryMenu() => GallerySettings<ModelGallery>("Customization");
    }
}
#endif
