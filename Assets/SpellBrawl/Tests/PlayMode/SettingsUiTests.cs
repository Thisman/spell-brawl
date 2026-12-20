#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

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
            foreach (var key in new[]{"masterVolume","uiVolume","battleVolume","mute","sensitivity","scrollSpeed","invertY","deathDuration"})
            {
                string path = "spellbrawl."+key;
                preferences[path] = PlayerPrefs.HasKey(path) ? PlayerPrefs.GetInt(path) : (int?)null;
                PlayerPrefs.DeleteKey(path);
            }
            PlayerPrefs.SetInt("spellbrawl.mute",1);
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
            if (!Headless) BatchRepaint(controller);
        }

        static Vector2 ScreenPoint(Vector2 point)
        {
            var p = point*LocalUi.Scale;
            return new Vector2(p.x,Screen.height-p.y);
        }

        IEnumerator Move(Vector2 point,bool held)
        {
            var state = new MouseState {position=ScreenPoint(point)};
            InputSystem.QueueStateEvent(mouse,held ? state.WithButton(MouseButton.Left) : state);
            yield return null;
            if (!Headless) BatchRepaint(controller);
            yield return null;
        }

        IEnumerator ClickSettings()
        {
            Vector2 middle = new Vector2(Screen.width,Screen.height)/LocalUi.Scale*.5f;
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

        IEnumerator DragMaster()
        {
            float height = Mathf.Clamp(Screen.height-128,350,452);
            float top = (Screen.height/LocalUi.Scale-height)*.5f;
            float left = Screen.width/LocalUi.Scale*.5f-240;
            float width = height < 450 ? 462 : 480;
            var from = new Vector2(left+12+.25f*(width-24),top+206);
            var to = new Vector2(left+12+.75f*(width-24),top+206);
            if (Headless)
            {
                var track = new Rect(left,top+186,width,40);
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

        [UnityTest]
        public IEnumerator EscapeTogglesMainSettingsAndBlocksTheMenuBehindThem()
        {
            yield return Load<LocalGame>("Main");
            int skin = Read<int>(controller,"skin");
            yield return Press(Key.Escape);
            Assert.IsTrue(ui.SettingsVisible);
            Assert.IsFalse(Read<bool>(controller,"overlay"));
            yield return Press(Key.RightArrow);
            Assert.AreEqual(skin,Read<int>(controller,"skin"));
            yield return DragMaster();
            yield return Press(Key.Escape);
            Assert.IsFalse(ui.SettingsVisible);
            yield return Press(Key.RightArrow);
            Assert.AreEqual((skin+1)%6,Read<int>(controller,"skin"));
        }

        [UnityTest]
        public IEnumerator ControlsSaveTheDelayBeforeSpectating()
        {
            if (Headless) Assert.Ignore("Requires IMGUI rendering");
            yield return Load<LocalGame>("Main");
            yield return Press(Key.Escape);
            Assert.AreEqual(3,ui.Settings.DeathDuration);
            float height = Mathf.Clamp(Screen.height-128,350,452);
            var top = new Vector2(Screen.width/LocalUi.Scale,Screen.height/LocalUi.Scale-height)*.5f;
            var tab = top+new Vector2(164,106);
            yield return Move(tab,true);
            yield return Move(tab,false);
            if (height<450)
            {
                // Drag the label above the second slider to expose the last row.
                var from = top+new Vector2(0,235);
                var to = from+Vector2.down*104;
                yield return Move(from,true);
                var drag = new MouseState {position=ScreenPoint(to),delta=ScreenPoint(to)-ScreenPoint(from)};
                InputSystem.QueueStateEvent(mouse,drag.WithButton(MouseButton.Left));
                yield return null;
                BatchRepaint(controller);
                yield return Move(to,false);
                Assert.That(Read<float>(ui,"settingsOffset"),Is.EqualTo(450-height).Within(1));
            }
            var slider = top+new Vector2(height<450 ? 137 : 152,404-Read<float>(ui,"settingsOffset"));
            yield return Move(slider,true);
            yield return Move(slider,false);
            Assert.AreEqual(5,ui.Settings.DeathDuration);
            yield return Press(Key.Escape);
            Assert.AreEqual(5,new GameSettings().DeathDuration);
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
                yield return Click(controller,SpellTab(1),"tab",1,true);
        }

        [UnityTest]
        public IEnumerator SpellsSettingsReturnToTheGalleryMenu() => GallerySettings<SpellGallery>("Spells");

        [UnityTest]
        public IEnumerator CustomizationSettingsReturnToTheGalleryMenu() => GallerySettings<ModelGallery>("Customization");
    }
}
#endif
