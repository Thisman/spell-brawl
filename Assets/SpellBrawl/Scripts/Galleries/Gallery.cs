#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;

namespace SpellBrawl
{
    [RequireComponent(typeof(Camera))]
    public abstract class Gallery : DocumentView
    {
        Layer gallery;
        protected bool OnStage => gallery?.Root is { } root && root.Q("stage") is { } stage &&
            stage.worldBound.Contains(root.worldBound.position + ui.ScreenToUi(GameInput.Position));
        protected int skin, outfit;
        protected Camera view;
        // OnEnable also runs after a script reload. Awake runs only on the
        // first load, and Unity cannot serialize the runtime UI.
        protected void OnEnable()
        {
            if (ui!=null) return;
            if (!view)
            {
                view = GetComponent<Camera>();
                skin = Mathf.Clamp(PlayerPrefs.GetInt("spellbrawl.skin"), 0, 5);
                outfit = Mathf.Clamp(PlayerPrefs.GetInt("spellbrawl.outfit"), 0, 63);
                english = PlayerPrefs.GetString("spellbrawl.language") == "en";
            }
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += Release;
            GameInput.Enable();
            ui = new LocalUi(gameObject);
            ui.UpdateViewport();
            AttachOverlay(embeddedSettings:true);
            gallery = new Layer("Gallery");
            gallery.Attach(gameObject.scene);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            BindView();
        }

        protected void Home() => SceneManager.LoadScene("Main");
        protected void OnDestroy()
        {
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -= Release;
            Release();
        }

        void Release()
        {
            if (ui==null) return;
            gallery?.Dispose();
            ReleaseOverlay();
            ui.Dispose();
            ui=null;
        }

        protected abstract void BindView();
        protected abstract void Draw(VisualElement root);

        bool menu;
        protected bool MenuActive()
        {
            if (GameInput.Down(Key.Escape))
            {
                if(ui.SettingsVisible) ui.CloseSettings();
                else menu=!menu;
                ui.Audio.Play(menu && !ui.SettingsVisible ? "click" : "back");
                return true;
            }
            return menu || ui.SettingsVisible;
        }

        protected override void ToggleMenu() => menu = !menu;
        protected override void LeaveMenu() => Home();

        protected override void ChangeLanguage()
        {
            english = !english;
            PlayerPrefs.SetString("spellbrawl.language",T("ru","en"));
            PlayerPrefs.Save();
        }

        protected void LateUpdate()
        {
            ui?.UpdateViewport();
            if (!BeginScreenFrame() || gallery.Root == null) return;
            bool play = LocalUi.Mode == LocalUi.Viewport.Play;
            gallery.Layout(play,LocalUi.ScreenArea,ui.Scale);
            if (play)
            {
                bool allow = !menu && !ui.SettingsVisible;
                if (gallery.Root.enabledSelf != allow) gallery.Root.SetEnabled(allow);
                Draw(gallery.Root);
            }
            SyncOverlay(menu);
            EndScreenFrame();
        }
    }
}
#endif
