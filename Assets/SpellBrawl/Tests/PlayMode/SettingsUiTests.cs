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
            foreach (var key in new[]{"masterVolume","uiVolume","battleVolume","mute","sensitivity","scrollSpeed","invertY",
                "binding.0","binding.1","binding.2","binding.3","binding.4","binding.5"})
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

        VisualElement Document(string name) =>
            System.Array.Find(controller.gameObject.scene.GetRootGameObjects(),go => go.name==name)
                .GetComponent<UIDocument>().rootVisualElement;

        VisualElement Overlay => Document("Overlay");
        VisualElement Home => ScreenRoot("Main").Q("home");
        VisualElement Wardrobe => ScreenRoot("Wardrobe").Q("outfit");
        VisualElement Form => (controller is LocalGame ? ScreenRoot("Settings") : Document("Settings")).Q("settings-form");
        Rect SettingsWindow => Form.Q("settings-body").worldBound;
        Vector2 Gear => Overlay.Q("nav").Q("gear").worldBound.center;

        Vector2 LevelPoint(string name,float ratio)
        {
            var range = Form.Q(name).Q("range").worldBound;
            Assert.Greater(range.width,0,name);
            return new Vector2(range.x+range.width*ratio,range.center.y);
        }

        IEnumerator WaitForSettings(string previous=null)
        {
            for (int i=0;i<24 && !ui.SettingsVisible;i++) yield return null;
            Assert.IsTrue(ui.SettingsVisible);
            if (controller is LocalGame)
            {
                if (previous==null) yield return TestScenes.WaitForScenes("Main","Settings");
                else yield return TestScenes.WaitForScenes("Main",previous,"Settings");
            }
            else yield return TestScenes.WaitForScenes(controller.gameObject.scene.name);
            if (Headless) yield break;
            for (int i=0;i<24 && !(SettingsWindow.width>0);i++) yield return null;
            Assert.Greater(SettingsWindow.width,0);
        }

        IEnumerator ClickSettings(string previous=null)
        {
            var button = Headless ? new Rect(50,50,100,50) : Overlay.Q("preferences").worldBound;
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
            yield return WaitForSettings(previous);
        }

        IEnumerator Tap(Vector2 point)
        {
            yield return Move(point,true);
            yield return Move(point,false);
            // Button dispatch ends LateUpdate. Observe the next screen's bindings.
            yield return null;
        }

        IEnumerator OpenTab(string tab, string firstControl)
        {
            yield return Tap(Form.Q(tab).worldBound.center);
            var target = Form.Q(firstControl);
            // Dispatch runs at the end of the frame. The newly visible page
            // receives its geometry on the next UI Toolkit layout pass.
            for (int i=0;i<24 && !(target.worldBound.width>0);i++) yield return null;
            Assert.IsTrue(Form.Q(tab).ClassListContains("selected"),tab);
            Assert.Greater(target.worldBound.width,0,firstControl);
        }

        IEnumerator ScrollToBottom(string page,string second)
        {
            var window = SettingsWindow;
            float contentHeight = Form.Q(page).worldBound.height;
            if (window.height+1 < contentHeight)
            {
                // The second label can be dragged without grabbing a thumb.
                var from = Form.Q(second).Q("title").worldBound.center;
                var to = from+Vector2.down*(contentHeight-window.height+1);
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
            if (Headless)
            {
                var track = new Rect(50,50,200,40);
                yield return Move(track.center-Vector2.right*50,true);
                CheckHit(ui,track,false);
                yield return Move(track.center+Vector2.right*50,false);
                CheckHit(ui,track,true);
                yield break;
            }
            var from = LevelPoint("master",.25f);
            var to = LevelPoint("master",.75f);
            yield return Move(from,true);
            for (int i=0;i<24 && ui.Settings.MasterVolume!=.25f;i++) yield return null;
            Assert.AreEqual(.25f,ui.Settings.MasterVolume);
            yield return Move(to,true);
            for (int i=0;i<24 && ui.Settings.MasterVolume!=.75f;i++) yield return null;
            // Another device becoming current must not move this slider.
            var other = InputSystem.AddDevice<Mouse>();
            try
            {
                InputSystem.QueueStateEvent(other,new MouseState {position=ScreenPoint(from)});
                yield return null;
                yield return null;
            }
            finally
            {
                InputSystem.RemoveDevice(other);
                mouse.MakeCurrent();
            }
            Assert.AreEqual(.75f,ui.Settings.MasterVolume,"The thumb follows held mouse input");
            yield return Move(to,false);
            Assert.AreEqual(.75f,new GameSettings().MasterVolume);
            Assert.AreEqual(to.x,Form.Q("master").Q("thumb").worldBound.center.x,1);
        }

        IEnumerator OpenMainSettings()
        {
            if (Headless) ui.OpenSettings();
            else yield return Tap(Gear);
            yield return WaitForSettings();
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
            yield return TestScenes.WaitForScenes("Main");
            yield return Press(Key.RightArrow);
            Assert.AreEqual(skin,Read<int>(controller,"skin"));
        }

        IEnumerator LoadHome()
        {
            yield return Load<LocalGame>("Main");
            if (!Headless) yield return WaitForLayout("Main","customize");
        }

        [UnityTest]
        public IEnumerator NicknamesAndLanguageSurviveReloadWithoutStartingAMatch()
        {
            if (Headless) Assert.Ignore("Requires UI Toolkit panel layout");
            const string nickname = "spellbrawl.name", language = "spellbrawl.language";
            string Saved(string key) => PlayerPrefs.HasKey(key) ? PlayerPrefs.GetString(key) : null;
            void Restore(string key,string value)
            {
                if (value==null) PlayerPrefs.DeleteKey(key);
                else PlayerPrefs.SetString(key,value);
            }
            string oldName = Saved(nickname), oldLanguage = Saved(language);
            try
            {
                PlayerPrefs.DeleteKey(nickname);
                PlayerPrefs.SetString(language,"ru");
                yield return LoadHome();
                var name = Home.Q<TextField>("name");
                Assert.AreEqual("Создать игру",Home.Q("create").Q<Label>("caption").text);
                Assert.AreEqual("Выбрать героя",Home.Q("customize").Q<Label>("caption").text);
                name.value = "   ";
                yield return Tap(Home.Q("play").worldBound.center);
                Assert.IsNull(Read<SoloSession>(controller,"session"));
                Assert.IsFalse(string.IsNullOrEmpty(Overlay.Q<Label>("notice").text));
                const string typed = "КоТ 42";
                name.value = typed;
                name.Focus();
                yield return null;
                var selection = name.textSelection;
                var input = name.Q(className:"unity-base-text-field__input");
                var highlight = new CustomStyleProperty<Color>("--unity-selection-color");
                foreach (int start in new[]{4,0})
                {
                    selection.SelectRange(start,typed.Length);
                    yield return null;
                    Assert.AreEqual(typed,name.value);
                    Assert.AreEqual(typed.Length-start,Mathf.Abs(selection.cursorIndex-selection.selectIndex));
                    Assert.IsTrue(input.customStyle.TryGetValue(highlight,out Color color));
                    Assert.That(color.a,Is.InRange(.2f,.4f),
                        "The selection overlay must highlight the nickname without hiding its glyphs.");
                }
                yield return CloseMain();
                yield return LoadHome();
                name = Home.Q<TextField>("name");
                Assert.AreEqual(typed,name.value);
                var toggle = Overlay.Q("nav").Q("language");
                Assert.AreEqual("RU",toggle.Q<Label>("caption").text);
                yield return Tap(toggle.worldBound.center);
                Assert.AreEqual("EN",toggle.Q<Label>("caption").text);
                Assert.AreEqual("Quick Play",Home.Q("play").Q<Label>("caption").text);
                Assert.AreEqual("Choose hero",Home.Q("customize").Q<Label>("caption").text);
                Assert.AreEqual(typed,name.value);
                yield return Tap(Home.Q("dice").worldBound.center);
                string picked = name.value;
                CollectionAssert.Contains(LocalGame.Nicknames(true),picked);
                yield return CloseMain();
                yield return LoadHome();
                name = Home.Q<TextField>("name");
                Assert.AreEqual(picked,name.value);
                toggle = Overlay.Q("nav").Q("language");
                Assert.AreEqual("EN",toggle.Q<Label>("caption").text);
                yield return Tap(toggle.worldBound.center);
                Assert.AreEqual(picked,name.value);
                yield return Tap(Home.Q("dice").worldBound.center);
                CollectionAssert.Contains(LocalGame.Nicknames(false),name.value);
                Assert.AreEqual(name.value,Saved(nickname));
            }
            finally
            {
                Restore(nickname,oldName);
                Restore(language,oldLanguage);
                PlayerPrefs.Save();
            }
        }

        [UnityTest]
        public IEnumerator GuestLobbyLoadsOnlyUntilTheDraft()
        {
            if (Headless) Assert.Ignore("Requires UI Toolkit panel layout");
            yield return LoadHome();
            // Drive the same UI with a guest snapshot without connecting a real
            // seat or changing the saved session. CrossplayTests cover transport.
            var client = new RoomClient();
            typeof(RoomClient).GetProperty(nameof(RoomClient.Id)).SetValue(client,"guest");
            var room = client.Room;
            room.code = "AB234";
            room.host = "host";
            room.players = new[] {
                new Seat {id="host",name="Host",outfit=OutfitCode.ForCharacter(3)},
                new Seat {id="guest",name="Guest",outfit=OutfitCode.ForCharacter(OutfitCode.Count)}
            };
            room.phase = "lobby";
            typeof(LocalGame).GetField("online",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(controller,client);
            yield return TestScenes.WaitForScenes("Main","Lobby");
            var lobby = ScreenRoot("Lobby").Q("lobby");
            Assert.AreEqual(room.code,lobby.Q("code").Q<Label>("caption").text);
            Assert.AreEqual("2 / 10",lobby.Q<Label>("occupancy").text);
            var roster = lobby.Q("roster");
            Assert.AreEqual(10,roster.childCount);
            Assert.AreEqual("Host",roster[0].Q<Label>("mage").text);
            Assert.AreEqual("Guest",roster[1].Q<Label>("mage").text);
            Assert.AreEqual("Grimhay",roster[0].Q("avatar").style.backgroundImage.value.texture.name);
            Assert.AreEqual("Mochi",roster[1].Q("avatar").style.backgroundImage.value.texture.name);
            Assert.IsTrue(roster[1].ClassListContains("mine"));
            for (int i=2;i<roster.childCount;i++) Assert.IsTrue(roster[i].ClassListContains("empty"));
            Assert.IsFalse(lobby.Q("fill").Q<Button>().enabledInHierarchy);
            Assert.AreEqual(DisplayStyle.Flex,lobby.Q("waiting").resolvedStyle.display);
            Assert.AreEqual(DisplayStyle.None,lobby.Q("start").resolvedStyle.display);
            Assert.AreEqual(client.CanDirect,lobby.Q("direct").resolvedStyle.display!=DisplayStyle.None);
            if (client.CanDirect)
            {
                var language = typeof(DocumentView).GetField("english",BindingFlags.NonPublic|BindingFlags.Instance);
                bool initial = (bool)language.GetValue(controller);
                foreach (bool en in new[] { !initial, initial })
                {
                    language.SetValue(controller,en);
                    yield return null;
                    yield return null;
                    Assert.AreEqual(en ? "Direct connection" : "Прямое соединение",
                        lobby.Q("direct").Q<Label>("caption").text);
                    Assert.IsNull(lobby.Q("direct-note"));
                    Assert.Less(lobby.Q("direct").worldBound.yMax,lobby.Q("waiting").worldBound.yMin);
                }
            }
            room.choices = new[] {"fireball","hook","aegis"};
            room.phase = "draft";
            yield return TestScenes.WaitForScenes("Main","Preparation");
            Assert.IsNull(lobby.panel);
            Assert.IsNotNull(ScreenRoot("Preparation").Q("choice0").Q<Button>().userData);
            controller.SendMessage("Home");
            yield return TestScenes.WaitForScenes("Main");
        }

        [UnityTest]
        public IEnumerator InvitationStartsJoinWithoutMenuConfirmation()
        {
            yield return LoadHome();
            var game = (LocalGame)controller;
            game.OpenPage("https://play.example.org/?room=bad",BrowserSession.LoadSeat);
            Assert.IsNull(Read<RoomClient>(game,"online"));

            game.OpenPage("https://play.example.org/?lang=en&room=%20ab234%20",BrowserSession.LoadSeat);
            var client = Read<RoomClient>(game,"online");
            Assert.IsNotNull(client);
            Assert.AreEqual("connecting",client.Room.phase);
            Assert.AreEqual("AB234",Read<string>(game,"roomCode"));
            var packet = Read<object>(client,"command");
            Assert.IsNotNull(packet);
            object Field(string name) => packet.GetType().GetField(name).GetValue(packet);
            Assert.AreEqual("join",Field("t"));
            Assert.AreEqual(Read<string>(game,"playerName").Trim(),Field("name"));
            Assert.AreEqual(Read<int>(game,"skin"),Field("skin"));
            Assert.AreEqual(Read<int>(game,"outfit"),Field("outfit"));

            // Cancel before the first network tick. Returning home must not reuse the link.
            game.SendMessage("Home");
            yield return null;
            Assert.IsNull(Read<RoomClient>(game,"online"));
            if (!Headless) yield return WaitForLayout("Main","join");
        }

        [UnityTest]
        public IEnumerator InvitationWaitsForSeatAndIgnoresCancelledLookup()
        {
            yield return LoadHome();
            var game = (LocalGame)controller;
            const string url = "https://play.example.org/?room=AB234";
            System.Action<string,string> complete = null;
            game.OpenPage(url,callback => complete = callback);
            var pending = Read<RoomClient>(game,"online");
            Assert.IsFalse(pending.Busy);
            if (!Headless)
            {
                yield return WaitForLayout("Main","cancel");
                Assert.AreEqual(DisplayStyle.None,Home.resolvedStyle.display);
                yield return Tap(ScreenRoot("Main").Q("connecting").Q("cancel").worldBound.center);
            }
            else game.SendMessage("Home");
            complete("AB234",new string('a',64));
            Assert.IsFalse(RoomClient.CanResume);
            Assert.IsFalse(pending.Busy);
            Assert.IsNull(Read<RoomClient>(game,"online"));

            var saved = typeof(RoomClient).GetField("saved",BindingFlags.Static|BindingFlags.NonPublic);
            var previous = saved.GetValue(null);
            try
            {
                game.OpenPage(url,callback => callback("AB234",new string('b',64)));
                Assert.AreEqual("AB234",RoomClient.ResumeCode);
                var client = Read<RoomClient>(game,"online");
                Assert.AreSame(saved.GetValue(null),Read<object>(client,"seat"));
                Assert.IsTrue(client.Busy);
            }
            finally
            {
                game.SendMessage("Home");
                saved.SetValue(null,previous);
            }
        }

        [UnityTest]
        public IEnumerator JoinValidatesIncrementalAndWholeCodeInput()
        {
            if (Headless) Assert.Ignore("Requires UI Toolkit panel layout");
            yield return LoadHome();
            yield return Tap(Home.Q("join").worldBound.center);
            yield return null;
            var dialog = Overlay.Q("dialog");
            var field = dialog.Q<TextField>("input");
            Assert.AreEqual(DisplayStyle.Flex,dialog.resolvedStyle.display);
            Assert.IsFalse(Home.enabledInHierarchy);
            Assert.IsFalse(field.isReadOnly);
            Assert.IsEmpty(field.value);
            field.value = "ab";
            yield return Tap(dialog.Q("confirm").worldBound.center);
            Assert.IsNull(Read<RoomClient>(controller,"online"));
            Assert.IsFalse(string.IsNullOrEmpty(Overlay.Q<Label>("notice").text));
            Assert.AreEqual(DisplayStyle.Flex,dialog.resolvedStyle.display);

            var code = RelayPlay.Enabled ? "ab234c" : "ab234";
            field.value = "";
            foreach (char ch in code)
            {
                field.value += ch;
                yield return null;
            }
            Assert.AreEqual(code.ToUpperInvariant(),Read<string>(controller,"roomCode"));
            yield return Tap(dialog.Q("close").worldBound.center);
            yield return Tap(Home.Q("join").worldBound.center);
            yield return null;
            Assert.IsEmpty(field.value);
            // Simulate a paste as one field change, without altering the OS clipboard.
            field.value = code;
            yield return null;
            Assert.AreEqual(code.ToUpperInvariant(),field.value);
            Assert.AreEqual(field.value,Read<string>(controller,"roomCode"));
            yield return Tap(dialog.Q("close").worldBound.center);
            yield return null;
            Assert.AreEqual(DisplayStyle.None,dialog.resolvedStyle.display);
            Assert.IsTrue(Home.enabledInHierarchy);
            Assert.IsNull(Read<RoomClient>(controller,"online"));
        }

        IEnumerator OpenMainCustomization()
        {
            yield return LoadHome();
            if (Headless) controller.SendMessage("OpenCustomization");
            else yield return Tap(Home.Q("customize").worldBound.center);
            Assert.IsNotNull(Read<object>(controller,"customization"));
            yield return TestScenes.WaitForScenes("Main","Wardrobe");
            if (!Headless) yield return WaitForLayout("Wardrobe","character-1");
            Assert.IsFalse(ui.SettingsVisible);
        }

        [UnityTest]
        public IEnumerator CustomizeOpensBelowRoomActionsOnFirstRelease()
        {
            if (Headless) Assert.Ignore("Requires UI Toolkit panel layout");
            yield return LoadHome();
            var home = Home;
            Assert.IsNull(home.Q("palette"));
            Assert.IsNull(home.Q("prev"));
            Assert.IsNull(home.Q("next"));
            var nav = Overlay.Q("nav");
            Assert.AreEqual(DisplayStyle.Flex,nav.resolvedStyle.display);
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
                yield return TestScenes.WaitForScenes("Main");
            }
        }

        [UnityTest]
        public IEnumerator EscapeKeepsTheSelectedCharacterAndStaysOnHome()
        {
            PlayerPrefs.SetInt(Outfit,117);
            yield return OpenMainCustomization();
            var display = Read<DressingRoom>(controller,"display");
            Assert.AreEqual((170,3),(display.Hero.Outfit,display.Hero.Skin));
            var label = Wardrobe.Q<Label>("outfit-name");
            bool english = Read<bool>(controller,"english");
            Assert.AreEqual(OutfitEditor.CharacterName(english,1),label.text);
            yield return Press(Key.UpArrow);
            Assert.AreEqual(OutfitCode.ForCharacter(OutfitCode.Count),display.Hero.Outfit);
            Assert.AreEqual(OutfitEditor.CharacterName(english,OutfitCode.Count),label.text);
            yield return Press(Key.DownArrow);
            Assert.AreEqual(OutfitCode.ForCharacter(1),display.Hero.Outfit);
            yield return Press(Key.RightArrow);
            Assert.AreEqual(OutfitCode.ForCharacter(2),display.Hero.Outfit);
            yield return Press(Key.DownArrow);
            Assert.AreEqual(OutfitCode.ForCharacter(3),display.Hero.Outfit);
            yield return Press(Key.LeftArrow);
            int chosen = OutfitCode.ForCharacter(2);
            Assert.AreEqual(chosen,display.Hero.Outfit);
            Assert.AreEqual(chosen,PlayerPrefs.GetInt(Outfit));
            InputSystem.QueueStateEvent(keys,new KeyboardState(Key.Escape));
            yield return null;
            Assert.IsNull(Read<object>(controller,"customization"));
            Assert.IsFalse(ui.SettingsVisible);
            Assert.IsFalse(Read<bool>(controller,"overlay"));
            Assert.AreEqual(chosen,display.Hero.Outfit);
            Assert.AreEqual(OutfitCode.Palette(chosen),display.Hero.Skin);
            Assert.AreEqual(chosen,PlayerPrefs.GetInt(Outfit));
            yield return null;
            InputSystem.QueueStateEvent(keys,new KeyboardState());
            yield return null;
            Assert.IsFalse(ui.SettingsVisible,"Holding or releasing Escape must not reopen settings");
            yield return Press(Key.Escape);
            Assert.IsFalse(ui.SettingsVisible);
        }

        [UnityTest]
        public IEnumerator CharacterPickerHidesNavigationAndClosesWithCross()
        {
            if (Headless) Assert.Ignore("Requires UI Toolkit panel layout");
            PlayerPrefs.SetInt(Skin,0);
            yield return OpenMainCustomization();
            var nav = Overlay.Q("nav");
            Assert.AreEqual(DisplayStyle.None,nav.resolvedStyle.display);
            Assert.IsFalse(nav.enabledSelf);
            yield return Tap(Wardrobe.Q("character-2").worldBound.center);
            int chosen = OutfitCode.ForCharacter(2);
            Assert.AreEqual(chosen,PlayerPrefs.GetInt(Outfit));
            Assert.IsTrue(Wardrobe.Q("character-2").ClassListContains("chosen"));
            Assert.AreEqual(Read<bool>(controller,"english") ? "Chef Cannoli" : "Шеф Канноли",
                Wardrobe.Q<Label>("outfit-name").text);
            Assert.IsFalse(ui.SettingsVisible);
            Assert.IsNotNull(Read<object>(controller,"customization"));
            Assert.AreEqual(chosen,Read<DressingRoom>(controller,"display").Hero.Outfit);
            Assert.AreEqual(OutfitCode.Palette(chosen),Read<DressingRoom>(controller,"display").Hero.Skin);
            yield return Tap(Wardrobe.Q("outfit-close").worldBound.center);
            yield return TestScenes.WaitForScenes("Main");
            Assert.AreEqual(DisplayStyle.Flex,nav.resolvedStyle.display);
            Assert.IsTrue(nav.enabledSelf);
            Assert.AreEqual(OutfitCode.Palette(chosen),PlayerPrefs.GetInt(Skin));
            Assert.AreEqual(OutfitCode.Palette(chosen),Read<int>(controller,"skin"));
            Assert.IsNull(Read<object>(controller,"customization"));
            Assert.AreEqual(chosen,Read<int>(controller,"outfit"));
            Assert.AreEqual(chosen,PlayerPrefs.GetInt(Outfit));
        }

        [UnityTest]
        public IEnumerator MainCustomizationIgnoresDebugAnimationControls()
        {
            yield return OpenMainCustomization();
            var mage = Read<DressingRoom>(controller,"display").Hero;
            void AssertIdle()
            {
                Assert.IsFalse(Read<bool>(mage,"running"));
                Assert.IsFalse(Read<bool>(mage,"jumping"));
                Assert.AreEqual(-1,Read<int>(mage,"attack"));
                Assert.IsFalse(Read<bool>(mage,"dying"));
            }
            foreach (var key in new[] {Key.W,Key.J,Key.Space,Key.D})
            {
                yield return Press(key);
                AssertIdle();
            }
            if (Headless) yield break;
            Assert.IsNull(Wardrobe.Q("animations"));
            // Clicking where gallery controls used to appear cannot start an animation.
            for (int i=-1; i<=1; ++i)
            {
                yield return Tap(new Vector2(Screen.width*.73f/ui.Scale+i*128,Screen.height*.94f/ui.Scale-78));
                AssertIdle();
            }
        }

        [UnityTest]
        public IEnumerator ModelInspectionKeepsTheAnimationButtons()
        {
            if (Headless) Assert.Ignore("Requires UI Toolkit panel layout");
            yield return Load<ModelGallery>("ModelGallery");
            var mage = Read<DressingRoom>(controller,"display").Hero;
            var animations = Document("Gallery").Q("animations");
            yield return Tap(animations.Q("run").worldBound.center);
            Assert.IsTrue(Read<bool>(controller,"walk"));
            float floor = mage.transform.localPosition.y;
            yield return Tap(animations.Q("jump").worldBound.center);
            Assert.Greater(mage.transform.localPosition.y,floor);
            Assert.IsTrue(Read<bool>(controller,"walk"));
            yield return Tap(animations.Q("attack").worldBound.center);
            Assert.That(Read<int>(mage,"attack"),Is.InRange(0,5));
            yield return Tap(animations.Q("death").worldBound.center);
            Assert.AreEqual(((ModelGallery)controller).MageAnimation.DeathDuration>0,Read<bool>(mage,"dying"));
        }

        [UnityTest]
        public IEnumerator MovedSettingsKeepSliderInputAndIgnoreOutsideClicks()
        {
            if (Headless) Assert.Ignore("Requires UI Toolkit panel layout");
            yield return Load<LocalGame>("Main");
            yield return OpenMainSettings();
            var form = Form;
            var original = form.worldBound;
            Assert.AreEqual(ui.Width*.5f,original.center.x,1);
            Assert.AreEqual(ui.Height*.5f,original.center.y,1);
            form.style.translate = new Translate(-80,0,0);
            form.Q("master").style.marginLeft = 60;
            yield return null;
            yield return null;
            Assert.AreEqual(original.center.x-80,form.worldBound.center.x,1);
            yield return DragMaster();
            var outside = new Vector2(original.xMax-10,original.center.y);
            Assert.IsFalse(form.worldBound.Contains(outside));
            yield return Tap(outside);
            Assert.IsTrue(ui.SettingsVisible);
            Assert.IsFalse(Home.enabledInHierarchy);
            yield return Tap(form.Q("close").worldBound.center);
            Assert.IsFalse(ui.SettingsVisible);
            yield return TestScenes.WaitForScenes("Main");
            Assert.IsTrue(Home.enabledInHierarchy);
        }

        [UnityTest]
        public IEnumerator SoundPageSavesAllThreeVolumesAndMute()
        {
            if (Headless) Assert.Ignore("Requires UI Toolkit panel layout");
            yield return Load<LocalGame>("Main");
            yield return OpenMainSettings();
            var close = Form.Q("close").Q<Button>().worldBound;
            foreach (string name in new[] {"sound","controls","done","mute"})
                Assert.AreEqual(close.height,Form.Q(name).Q<Button>().worldBound.height,1,name);
            Assert.That(Form.Q("done").Q<Label>("caption").text,Is.EqualTo("Готово").Or.EqualTo("Done"));
            var tabs = Form.Q("settings-tabs").worldBound;
            var audioTab = Form.Q("sound").worldBound;
            var controlsTab = Form.Q("controls").worldBound;
            Assert.AreEqual(audioTab.width,controlsTab.width,1);
            Assert.Greater(audioTab.width,tabs.width*.45f);
            Assert.LessOrEqual(audioTab.xMax,controlsTab.xMin);
            yield return DragMaster();
            yield return Tap(LevelPoint("menu",.5f));
            yield return ScrollToBottom("audio-page","menu");
            yield return Tap(LevelPoint("battle",.25f));
            // Exercise both channels from the default, audible state. Only
            // this test needs to mute, never setup for unrelated UI tests.
            var channels = controller.GetComponents<AudioSource>();
            Assert.AreEqual(2,channels.Length);
            Assert.IsFalse(channels[0].mute || channels[1].mute);
            var mute = Form.Q("mute");
            var track = mute.Q(className:"switch-track").worldBound;
            var caption = mute.Q<Label>("caption").worldBound;
            Assert.AreEqual(mute.worldBound.xMin+close.width/2,track.center.x,1);
            Assert.Less(track.xMax,caption.xMin);
            yield return Tap(track.center);
            Assert.IsTrue(channels[0].mute && channels[1].mute);
            Assert.IsTrue(new GameSettings().Muted);
            yield return Tap(caption.center);
            Assert.IsFalse(channels[0].mute || channels[1].mute);
            var saved = new GameSettings();
            Assert.AreEqual(.75f,saved.MasterVolume);
            Assert.AreEqual(.5f,saved.UiVolume);
            Assert.AreEqual(.25f,saved.BattleVolume);
            Assert.IsFalse(saved.Muted);
            yield return Tap(Form.Q("done").worldBound.center);
            Assert.IsFalse(ui.SettingsVisible);
            yield return TestScenes.WaitForScenes("Main");
            var sound = Overlay.Q("nav").Q("sound");
            yield return Tap(sound.worldBound.center);
            Assert.IsTrue(channels[0].mute && channels[1].mute);
            Assert.IsTrue(new GameSettings().Muted);
            yield return Tap(sound.worldBound.center);
            Assert.IsFalse(channels[0].mute || channels[1].mute);
            saved = new GameSettings();
            Assert.AreEqual(.75f,saved.MasterVolume);
            Assert.AreEqual(.5f,saved.UiVolume);
            Assert.AreEqual(.25f,saved.BattleVolume);
        }

        [UnityTest]
        public IEnumerator ScrollAndRebindCombatButtons()
        {
            if (Headless) Assert.Ignore("Requires UI Toolkit panel layout");
            yield return Load<LocalGame>("Main");
            yield return OpenMainSettings();
            yield return OpenTab("controls","camera");
            yield return Tap(Form.Q("bind-0").worldBound.center);
            Assert.AreEqual(0,ui.BindingSlot);
            yield return Press(Key.Space);
            Assert.AreEqual(Key.Space,new GameSettings().Bindings[0]);
            Assert.AreEqual(CombatBindings.Left,ui.Settings.Bindings[5]);
            yield return ScrollToBottom("controls-page","zoom");
            Assert.AreEqual(-1,ui.BindingSlot);
            yield return Tap(Form.Q("bind-1").worldBound.center);
            yield return Press(Key.W);
            Assert.IsTrue(ui.InvalidBinding);
            yield return Press(Key.E);
            Assert.AreEqual(Key.E,new GameSettings().Bindings[1]);
            Assert.AreEqual("Q",Form.Q("bind-2").Q<Label>("caption").text);
            yield return Tap(Form.Q("bind-4").worldBound.center);
            Assert.AreEqual(4,ui.BindingSlot);
            yield return Press(Key.Escape);
            Assert.IsTrue(ui.SettingsVisible);
            Assert.AreEqual(-1,ui.BindingSlot);
            Assert.AreEqual(Key.R,ui.Settings.Bindings[4]);
            yield return Tap(Form.Q("bind-4").worldBound.center);
            yield return Tap(Form.Q("bind-4").worldBound.center);
            Assert.AreEqual(CombatBindings.Left,new GameSettings().Bindings[4]);
            Assert.AreEqual(Key.R,new GameSettings().Bindings[5]);
            yield return OpenTab("sound","master");
            yield return OpenTab("controls","camera");
            yield return Tap(Form.Q("reset-bindings").worldBound.center);
            Assert.AreEqual(Key.Q,new GameSettings().Bindings[1]);
            Assert.AreEqual(Key.Space,new GameSettings().Bindings[5]);
            yield return Press(Key.Escape);
        }

        [UnityTest]
        public IEnumerator CombatLabelsFollowBindingsFromDraftToBattle()
        {
            if (Headless) Assert.Ignore("Requires UI Toolkit panel layout");
            yield return Load<LocalGame>("Main");
            ui.Settings.Bindings.Assign(0,Key.G);
            ui.Settings.Bindings.Assign(1,Key.Digit2);
            controller.SendMessage("StartRound");
            yield return TestScenes.WaitForScenes("Main","Preparation");
            var draft = ScreenRoot("Preparation");
            Assert.AreEqual("2",draft.Q("pick0").Q<Label>("caption").text);
            for (int i=0;i<DraftRules.PickCount;i++)
            {
                if (i>0) yield return new WaitForSecondsRealtime(.18f);
                yield return Press(Key.Digit2);
            }
            yield return TestScenes.WaitForScenes("Main","Battle");
            var battle = ScreenRoot("Battle");
            Assert.AreEqual("G",battle.Q("attack").Q<Label>("key").text);
            Assert.AreEqual("2",battle.Q("spell-one").Q<Label>("key").text);
            controller.SendMessage("Home");
        }

        [UnityTest]
        public IEnumerator ControlsSaveCameraScrollAndInversion()
        {
            if (Headless) Assert.Ignore("Requires UI Toolkit panel layout");
            yield return Load<LocalGame>("Main");
            yield return OpenMainSettings();
            yield return OpenTab("controls","camera");
            yield return Tap(LevelPoint("camera",0));
            yield return Tap(LevelPoint("zoom",1));
            yield return Tap(Form.Q("invert").worldBound.center);
            yield return Tap(Form.Q("done").worldBound.center);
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
            yield return TestScenes.WaitForScenes("Main","Preparation");
            var draft = ScreenRoot("Preparation");
            yield return Press(Key.Escape);
            Assert.IsTrue(Read<bool>(controller,"overlay"));
            Assert.AreEqual(DisplayStyle.Flex,Overlay.Q("pause").Q("leave").resolvedStyle.display);
            yield return ClickSettings("Preparation");
            yield return Press(Key.Escape);
            yield return TestScenes.WaitForScenes("Main","Preparation");
            Assert.AreSame(draft,ScreenRoot("Preparation"));
            Assert.IsFalse(ui.SettingsVisible);
            Assert.IsTrue(Read<bool>(controller,"overlay"));
            yield return Press(Key.Escape);
            Assert.IsFalse(Read<bool>(controller,"overlay"));
            controller.SendMessage("Home");
        }

        IEnumerator CheckGalleryEscape<T>(string scene) where T : Gallery
        {
            yield return Load<T>(scene);
            void CheckGallery()
            {
                var nav = Overlay.Q("nav");
                Assert.AreEqual(DisplayStyle.None,nav.style.display.value,scene);
                Assert.IsFalse(nav.enabledSelf,scene);
                Assert.AreEqual(DisplayStyle.None,Overlay.Q("pause").style.display.value,scene);
                Assert.IsFalse(ui.SettingsVisible,scene);
                Assert.IsTrue(Document("Gallery").Q("content").enabledInHierarchy,scene);
                Assert.AreSame(controller,Camera.main.GetComponent<T>());
            }
            CheckGallery();
            yield return Press(Key.Escape);
            CheckGallery();
            yield return Press(controller is ModelGallery ? Key.W : Key.Space);
            Assert.IsTrue(Read<bool>(controller,controller is ModelGallery ? "walk" : "paused"),scene);
            if (controller is SpellGallery)
                yield return Click(controller,GalleryButton("tabs","ultimates"),"tab",1,true);
        }

        [UnityTest]
        public IEnumerator EffectGalleryIgnoresEscape() => CheckGalleryEscape<EffectGallery>("EffectGallery");

        [UnityTest]
        public IEnumerator SpellGalleryIgnoresEscape() => CheckGalleryEscape<SpellGallery>("SpellGallery");

        [UnityTest]
        public IEnumerator ModelGalleryIgnoresEscape() => CheckGalleryEscape<ModelGallery>("ModelGallery");
    }
}
#endif
