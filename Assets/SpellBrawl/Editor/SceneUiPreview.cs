using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace SpellBrawl.Editor
{
    // Game view uses the UIDocuments saved in the active scene. Only the
    // miniature in the Scene view gets a separate, read-only visual tree.
    [InitializeOnLoad, Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    static class SceneUiPreview
    {
        const string Menu = "Spell Brawl/UI Preview/";
        static string page, modal;
        const string Show = Menu+"Show in Scene View";
        const string Visible = "SpellBrawl.ShowSceneUI";
        const string ShowGame = Menu+"Show in Game View";
        const string GameVisible = "SpellBrawl.ShowGameUI";
        const string Left = "SpellBrawl.SceneUiLeft";
        const string Expanded = "SpellBrawl.SceneUiExpanded";
        const string Frame = "Assets/SpellBrawl/Editor/SceneUiPreview";
        static readonly List<(VisualElement root, StyleEnum<DisplayStyle> display)> hidden = new();
        static VisualElement host, preview;
        static SceneView view;
        static bool touch;
        static UIDocument document;

        static SceneUiPreview()
        {
            EditorApplication.update += Refresh;
            EditorApplication.projectChanged += Invalidate;
            EditorSceneManager.activeSceneChangedInEditMode += (_, _) => Reset();
            EditorApplication.playModeStateChanged += _ => Reset();
            AssemblyReloadEvents.beforeAssemblyReload += Reset;
        }

        [MenuItem(Show)]
        static void ToggleScene()
        {
            SessionState.SetBool(Visible,!SessionState.GetBool(Visible,true));
            Invalidate();
        }

        [MenuItem(Show,true)]
        static bool CheckScene()
        {
            UnityEditor.Menu.SetChecked(Show,SessionState.GetBool(Visible,true));
            return true;
        }

        [MenuItem(ShowGame)]
        static void ToggleGame()
        {
            SessionState.SetBool(GameVisible,!SessionState.GetBool(GameVisible,true));
            Invalidate();
        }

        [MenuItem(ShowGame,true)]
        static bool CheckGame()
        {
            UnityEditor.Menu.SetChecked(ShowGame,SessionState.GetBool(GameVisible,true));
            return !EditorApplication.isPlayingOrWillChangePlaymode;
        }

        [MenuItem(Menu+"Default")] static void Default() => Select(null);
        [MenuItem(Menu+"Home")] static void Home() => Select("home");
        [MenuItem(Menu+"Connecting")] static void Connecting() => Select("connecting");
        [MenuItem(Menu+"HUD")] static void Hud() => Select("hud");
        [MenuItem(Menu+"Touch HUD")] static void Touch() => Select("hud",null,true);
        [MenuItem(Menu+"Results")] static void Results() => Select("results");
        [MenuItem(Menu+"Pause")] static void Pause() => Select(page,"pause",touch);
        [MenuItem(Menu+"Settings")] static void Settings() => Select(page,"settings",touch);
        [MenuItem(Menu+"Dialog")] static void Dialog() => Select(page,"dialog",touch);

        [MenuItem(Menu+"Home",true)]
        [MenuItem(Menu+"Connecting",true)]
        static bool MainView() => SceneManager.GetActiveScene().path == ScenePaths.Game + "Main.unity";

        [MenuItem(Menu+"HUD",true)]
        [MenuItem(Menu+"Touch HUD",true)]
        [MenuItem(Menu+"Results",true)]
        static bool BattleView() => SceneManager.GetActiveScene().path == ScenePaths.Game + "Battle.unity";

        [MenuItem(Menu+"Settings",true)]
        static bool GalleryView() => SceneManager.GetActiveScene().path.StartsWith(ScenePaths.Debug,System.StringComparison.Ordinal);

        static void Select(string next, string popup = null, bool showTouch = false)
        {
            page = next;
            modal = popup;
            touch = showTouch;
            Invalidate();
        }

        static void Reset()
        {
            page = modal = null;
            touch = false;
            document = null;
            Invalidate();
        }

        static void Invalidate()
        {
            foreach (var (root, display) in hidden) root.style.display = display;
            hidden.Clear();
            preview?.RemoveFromHierarchy();
            preview = host = null;
        }

        static void Refresh()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling ||
                EditorApplication.isUpdating) return;
            if (PrefabStageUtility.GetCurrentPrefabStage() != null)
            {
                if (host != null) Invalidate();
                return;
            }
            // A Scene tab behind Game has no panel until it becomes visible.
            // Keep the existing tree attached instead of cloning on each tick.
            if (document && host != null && document.rootVisualElement == host &&
                view == SceneView.lastActiveSceneView && (preview == null || view && preview.parent == view.rootVisualElement)) return;
            var scene = SceneManager.GetActiveScene();
            if (!scene.isLoaded) return;
            bool gallery = GalleryView();
            if (!gallery && scene.path != ScenePaths.Game+scene.name+".unity") return;
            if (!document)
            {
                var target = gallery ? "Gallery" : scene.name;
                foreach (var go in scene.GetRootGameObjects())
                    if (go.name == target && go.TryGetComponent(out document)) break;
            }
            if (!document || document.rootVisualElement == null) return;
            Invalidate();
            host = document.rootVisualElement;
            view = SceneView.lastActiveSceneView;
            if (view && SessionState.GetBool(Visible,true)) ShowInScene(scene.name,gallery);
            bool visible = SessionState.GetBool(GameVisible,true);
            foreach (var go in scene.GetRootGameObjects())
            foreach (var doc in go.GetComponentsInChildren<UIDocument>())
            {
                if (doc.rootVisualElement is not VisualElement root) continue;
                if (!visible || gallery && doc.name == "Settings" && modal != "settings")
                {
                    hidden.Add((root,root.style.display));
                    root.style.display = DisplayStyle.None;
                }
                else Apply(root,scene.name);
            }
            if (visible && !Application.isBatchMode)
                EditorApplication.delayCall += DrawInitialPanel;
            EditorApplication.QueuePlayerLoopUpdate();
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        }

        // A newly opened scene can leave the runtime panel without its first
        // render pass until Play Mode. Render the shared panel once in that case.
        static void DrawInitialPanel()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || host?.panel == null ||
                !SessionState.GetBool(GameVisible,true)) return;
            var screen = host.Q(className:"game");
            if (screen == null || float.IsFinite(screen.worldBound.width)) return;
            var frame = screen.CaptureToRenderTexture();
            frame.Release();
            Object.DestroyImmediate(frame);
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        }

        static VisualTreeAsset Load(string asset) =>
            AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/SpellBrawl/UI/"+asset+".uxml");

        static void ShowPage(VisualElement parent,string name,bool visible) =>
            parent.Q(name).style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;

        static void Apply(VisualElement root, string scene)
        {
            if (root.Q("main-screen") is VisualElement main)
            {
                ShowPage(main,"home",page != "connecting");
                ShowPage(main,"connecting",page == "connecting");
                ShowPage(main,"invite",page == "invite");
                ShowPage(main,"join",page != "invite");
                ShowPage(main,"resume",page == "resume");
                main.Q("play").EnableInClassList("primary",page != "invite");
            }
            if (root.Q("lobby-screen") is VisualElement lobby)
            {
                ShowPage(lobby,"waiting",page == "guest");
                ShowPage(lobby,"start",page != "guest");
            }
            if (root.Q("battle-screen") is VisualElement battle)
            {
                ShowPage(root,"page-fill",page == "results");
                ShowPage(battle,"hud",page != "results");
                ShowPage(battle,"results",page == "results");
                battle.Q("touch-input").EnableInClassList("preview-touch",touch);
            }
            if (root.Q("settings-form") is VisualElement form)
            {
                foreach (var tab in new[] { "sound", "graphics", "controls" })
                {
                    bool selected = (page ?? "sound") == tab;
                    form.Q(tab).EnableInClassList("selected",selected);
                    ShowPage(form,tab == "sound" ? "audio-page" : tab+"-page",selected);
                }
            }
            if (root.Q<Label>("version") is Label version) version.text = "v"+ReleaseVersion.Current;
            var overlay = root.Q("overlay");
            if (overlay == null) return;
            ShowPage(overlay,"nav",scene != "Settings" && modal != "settings");
            overlay.Q("nav").EnableInClassList("in-room",scene is "Battle" or "Lobby" or "Preparation");
            ShowPage(overlay,"pause",modal == "pause");
            bool join = modal == "join";
            ShowPage(overlay,"dialog",join || modal == "dialog");
            var panel = overlay.Q("dialog-panel");
            panel.EnableInClassList("join",join);
            ShowPage(panel,"input",join);
            ShowPage(panel,"cancel",!join);
            panel.Q<Label>("heading").text = join ? "Войти по коду" : "Покинуть комнату?";
            panel.Q<Label>("description").text = join ? "Введите код комнаты от хоста" :
                "Вернуться можно по коду, пока остальные в комнате.";
            var confirm = panel.Q("confirm").Q<PrefabSlot>();
            confirm.Caption = join ? "Войти" : "Выйти";
            confirm.Icon = join ? "LogIn" : "LogOut";
        }

        static void ShowInScene(string scene,bool gallery)
        {
            var frame = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(Frame+".uxml");
            var content = document.visualTreeAsset;
            var overlay = Load("Overlay");
            if (!frame || !content || !overlay) return;
            preview = frame.Instantiate();
            preview.AddToClassList("sb-preview");
            preview.pickingMode = PickingMode.Ignore;
            BindFrame(preview);
            var stage = preview.Q("stage-area");
            var canvas = preview.Q("canvas");
            content.CloneTree(canvas);
            if (modal == "settings") Load("Settings").CloneTree(canvas);
            overlay.CloneTree(canvas);
            Apply(canvas,scene);
            // The preview is read-only. Scene picking still reaches the scene.
            canvas.Query<VisualElement>().ForEach(e =>
            {
                e.pickingMode = PickingMode.Ignore;
                e.focusable = false;
            });
            var reference = document.panelSettings.referenceResolution;
            stage.RegisterCallback<GeometryChangedEvent>(evt =>
            {
                var size = evt.newRect.size;
                if (size.x <= 0 || size.y <= 0) return;
                // Match GamePanel's Expand mode. Let the longer dimension grow
                // instead of letterboxing a fixed 16:9 canvas.
                float zoom = Mathf.Min(size.x/reference.x,size.y/reference.y);
                canvas.style.width = size.x/zoom;
                canvas.style.height = size.y/zoom;
                canvas.style.scale = new Scale(new Vector3(zoom,zoom,1));
            });
            string path = scene switch
            {
                "Main" when page != "connecting" => "Frontend/Home",
                "Lobby" => "Frontend/Lobby",
                "Wardrobe" => "Frontend/Outfit",
                "Preparation" => "Battle/Draft",
                "Battle" => page == "results" ? "Battle/Results" : "Battle/Hud",
                "Settings" => "Overlay/Settings",
                _ => gallery ? "Galleries/"+content.name : content.name
            };
            if (modal == "join") path = "Overlay/Dialog";
            else if (modal != null) path = "Overlay/"+char.ToUpperInvariant(modal[0])+modal.Substring(1);
            var selector = preview.Q<Button>("choose");
            selector.text = path + (touch && modal == null ? " · Touch" : "") + "  ▾";
            selector.tooltip = "Выбрать экран";
            selector.clicked += () =>
            {
                var choices = new GenericMenu();
                void Add(string name,GenericMenu.MenuFunction action) =>
                    choices.AddItem(new GUIContent(name),false,action);
                Add("Default",Default);
                if (scene == "Main")
                {
                    Add("Home",Home);
                    Add("Invitation",()=>Select("invite"));
                    Add("Reconnect",()=>Select("resume"));
                    Add("Enter room code",()=>Select("home","join"));
                    Add("Connecting",Connecting);
                }
                if (scene == "Lobby") Add("Guest",()=>Select("guest"));
                if (scene == "Settings")
                {
                    Add("Sound",()=>Select("sound"));
                    Add("Graphics",()=>Select("graphics"));
                    Add("Controls",()=>Select("controls"));
                }
                if (scene == "Battle")
                {
                    Add("HUD",Hud);
                    Add("Touch HUD",Touch);
                    Add("Results",Results);
                }
                choices.AddSeparator("");
                Add("Pause",Pause);
                if (GalleryView()) Add("Settings",Settings);
                Add("Dialog",Dialog);
                choices.ShowAsContext();
            };
            var edit = preview.Q<Button>("edit");
            edit.tooltip = "UI/" + path + ".uxml";
            edit.clicked += () => AssetDatabase.OpenAsset(Load(path));
            view.rootVisualElement.Add(preview);
        }

        static void BindFrame(VisualElement frame)
        {
            var side = frame.Q<Button>("side");
            var expand = frame.Q<Button>("expand");
            void Layout()
            {
                bool left = SessionState.GetBool(Left,false);
                bool expanded = SessionState.GetBool(Expanded,false);
                frame.EnableInClassList("on-left",left);
                frame.EnableInClassList("expanded",expanded);
                side.tooltip = left ? "Перенести вправо" : "Перенести влево";
                expand.tooltip = expanded ? "Вернуть в угол" : "Развернуть макет";
            }
            void Toggle(string key)
            {
                SessionState.SetBool(key,!SessionState.GetBool(key,false));
                Layout();
            }
            side.clicked += () => Toggle(Left);
            expand.clicked += () => Toggle(Expanded);
            frame.Q<Button>("hide").clicked += ToggleScene;
            Layout();
        }
    }
}
