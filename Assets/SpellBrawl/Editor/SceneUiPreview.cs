using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace SpellBrawl.Editor
{
    // Main streams both screens at runtime. Preview the same assets in its
    // existing panel, without loading scenes or saving preview objects.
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
        static VisualElement host, extra, preview;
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
        [MenuItem(Menu+"Outfit")] static void Outfit() => Select("outfit");
        [MenuItem(Menu+"Lobby")] static void Lobby() => Select("lobby");
        [MenuItem(Menu+"Connecting")] static void Connecting() => Select("connecting");
        [MenuItem(Menu+"Draft")] static void Draft() => Select("draft");
        [MenuItem(Menu+"HUD")] static void Hud() => Select("hud");
        [MenuItem(Menu+"Touch HUD")] static void Touch() => Select("hud",null,true);
        [MenuItem(Menu+"Results")] static void Results() => Select("results");
        [MenuItem(Menu+"Pause")] static void Pause() => Select(page,"pause",touch);
        [MenuItem(Menu+"Settings")] static void Settings() => Select(page,"settings",touch);
        [MenuItem(Menu+"Dialog")] static void Dialog() => Select(page,"dialog",touch);

        static void Select(string next, string popup = null, bool showTouch = false)
        {
            string scene = SceneManager.GetActiveScene().name;
            if (next != null && scene != "Main" && scene != (next is "draft" or "hud" or "results" ? "Battle" : "Frontend"))
                return;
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
            extra?.RemoveFromHierarchy();
            preview?.RemoveFromHierarchy();
            preview = extra = host = null;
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
            if (!scene.isLoaded || scene.path != "Assets/SpellBrawl/Scenes/"+scene.name+".unity" ||
                scene.name == "DedicatedServer") return;
            bool standalone = scene.name is "Battle" or "Frontend";
            if (!document)
            {
                var target = standalone ? scene.name : "Overlay";
                foreach (var go in scene.GetRootGameObjects())
                    if (go.name == target && go.TryGetComponent(out document)) break;
            }
            if (!document || document.rootVisualElement == null) return;
            Invalidate();
            host = document.rootVisualElement;
            bool battle = scene.name == "Battle" || scene.name == "Main" && page is "draft" or "hud" or "results";
            string asset = standalone ? scene.name : scene.name == "Main" ? (battle ? "Battle" : "Frontend")
                : "Galleries/"+scene.name;
            view = SceneView.lastActiveSceneView;
            if (view && SessionState.GetBool(Visible,true)) ShowInScene(scene.name,asset,battle);
            if (!SessionState.GetBool(GameVisible,true))
            {
                // Hide only the temporary visual trees. The cameras, scene
                // objects and serialized UIDocument settings stay untouched.
                foreach (var go in scene.GetRootGameObjects())
                    if (go.TryGetComponent<UIDocument>(out var doc) && doc.rootVisualElement is VisualElement root)
                    {
                        hidden.Add((root,root.style.display));
                        root.style.display = DisplayStyle.None;
                    }
                return;
            }
            if ((standalone || scene.name == "Main") && SceneManager.sceneCount == 1)
            {
                var tree = Load(standalone ? "Overlay" : asset);
                if (!tree) return;
                extra = tree.Instantiate();
                extra.AddToClassList("screen");
                if (battle && scene.name == "Main")
                {
                    // The dressing room belongs to Main. Only the standalone
                    // Battle scene has a real arena behind this interface.
                    extra.styleSheets.Add(AssetDatabase.LoadAssetAtPath<StyleSheet>(Frame+".uss"));
                    extra.AddToClassList("sb-preview-battle");
                }
                if (standalone) host.Add(extra);
                else host.Insert(0,extra);
            }
            Apply(host,battle);
            EditorApplication.QueuePlayerLoopUpdate();
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        }

        static VisualTreeAsset Load(string asset) =>
            AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/SpellBrawl/UI/"+asset+".uxml");

        static void Apply(VisualElement root, bool battle)
        {
            // Settings also has a volume control named "battle".
            var screen = root.Q(battle ? "battle" : "frontend",className:"game");
            if (screen != null)
            {
                string selected = battle ? "hud" : "home";
                foreach (var child in screen.Children())
                    if (child.name == page) selected = page;
                foreach (var child in screen.Children())
                    child.style.display = child.name == selected ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (root.Q<Label>("version") is Label version) version.text = "v"+ReleaseVersion.Current;
            if (root.Q("touch-input") is VisualElement input)
                input.EnableInClassList("preview-touch",touch);
            var overlay = root.Q("overlay");
            if (overlay == null) return;
            overlay.Q("nav").EnableInClassList("in-room",battle || page == "lobby");
            foreach (var name in new[] { "dialog", "pause", "settings" })
                overlay.Q(name).style.display = modal == name ? DisplayStyle.Flex : DisplayStyle.None;
        }

        static void ShowInScene(string scene,string asset,bool battle)
        {
            var frame = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(Frame+".uxml");
            var content = Load(asset);
            var overlay = Load("Overlay");
            if (!frame || !content || !overlay) return;
            preview = frame.Instantiate();
            preview.AddToClassList("sb-preview");
            preview.pickingMode = PickingMode.Ignore;
            BindFrame(preview);
            var stage = preview.Q("stage-area");
            var canvas = preview.Q("canvas");
            content.CloneTree(canvas);
            overlay.CloneTree(canvas);
            Apply(canvas,battle);
            // The preview is read-only. Scene picking still reaches the scene.
            canvas.Query<VisualElement>().ForEach(e =>
            {
                e.pickingMode = PickingMode.Ignore;
                e.focusable = false;
            });
            stage.RegisterCallback<GeometryChangedEvent>(evt =>
            {
                var size = canvas.layout.size;
                if (size.x <= 0 || size.y <= 0) return;
                float zoom = Mathf.Min(evt.newRect.width/size.x,evt.newRect.height/size.y);
                canvas.style.scale = new Scale(new Vector3(zoom,zoom,1));
            });
            string current = page ?? (battle ? "hud" : "home");
            string path = asset.StartsWith("Galleries/") || current == "connecting" ? asset :
                asset+"/"+char.ToUpperInvariant(current[0])+current.Substring(1);
            if (modal != null) path = "Overlay/"+char.ToUpperInvariant(modal[0])+modal.Substring(1);
            var selector = preview.Q<Button>("choose");
            selector.text = path + (touch && modal == null ? " · Touch" : "") + "  ▾";
            selector.tooltip = "Выбрать экран";
            selector.clicked += () =>
            {
                var choices = new GenericMenu();
                void Add(string name,GenericMenu.MenuFunction action) =>
                    choices.AddItem(new GUIContent(name),false,action);
                Add("Default",Default);
                if (scene is "Main" or "Frontend")
                {
                    Add("Home",Home);
                    Add("Outfit",Outfit);
                    Add("Lobby",Lobby);
                    Add("Connecting",Connecting);
                }
                if (scene is "Main" or "Battle")
                {
                    Add("Draft",Draft);
                    Add("HUD",Hud);
                    Add("Touch HUD",Touch);
                    Add("Results",Results);
                }
                choices.AddSeparator("");
                Add("Pause",Pause);
                Add("Settings",Settings);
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
