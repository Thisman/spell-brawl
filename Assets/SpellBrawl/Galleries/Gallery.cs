using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;

namespace SpellBrawl
{
    [RequireComponent(typeof(Camera))]
    public abstract class Gallery : MonoBehaviour
    {
        protected LocalUi ui;
        protected bool english;
        protected int skin, outfit;
        protected float left, top;
        protected Camera view;
        protected string T(string ru, string en) => english ? en : ru;
        // OnEnable also runs after a script reload. Awake runs only on the
        // first load, and Unity cannot serialize the runtime UI or renderer.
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
#if UNITY_EDITOR
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += Release;
            GameInput.Enable();
#endif
            ui = new LocalUi(gameObject);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            CreateView();
            if(GameEntry.Testing)Debug.Log("SB_TEST gallery");
        }

        protected void Go(string scene) => SceneManager.LoadScene(scene);

        protected void Home() => Go("Main");
        protected void OnDestroy()
        {
#if UNITY_EDITOR
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -= Release;
#endif
            Release();
        }

        void Release()
        {
            if (ui==null) return;
            ReleaseView();
            ui.Dispose();
            ui=null;
        }

        protected abstract void CreateView();
        protected abstract void ReleaseView();
        protected abstract void Draw();
        protected Rect Box(float x, float y, float w, float h) => new Rect(left + x, top + y, w, h);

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

        void OnGUI()
        {
            if(Event.current.type!=EventType.Repaint)return;
            ui.Begin();
            if (ui.ScreenNotice(english)) { ui.End(); return; }
            left = Mathf.Max(22, (ui.Width * .54f - 400) / 2);
            top = (ui.Height - 648) / 2;
            float w = ui.Width;
            GUI.enabled=!menu && !ui.SettingsVisible;
            bool models=this is ModelGallery;
            if (!models)
            {
                if (ui.Button(new Rect(w-160,22,44,46),"",17,sound:null,icon:ui.Audio.Muted ? LocalUi.Icon.VolumeX : LocalUi.Icon.Volume2)) ui.Audio.Toggle();
            }
            Draw();
            float size=Mathf.Clamp(Screen.width*.013f,14,20)/LocalUi.Scale;
            float right=Mathf.Clamp(Screen.width*.03f,16,40)/LocalUi.Scale;
            var language=models?new Rect(w-right-size*6.7f,size*1.65f,size*6.7f,size*2.85f):new Rect(w-106,22,82,46);
            if (models && ui.Button(new Rect(language.x-3.58f*size,language.y,2.86f*size,language.height),
                    "",Mathf.RoundToInt(size),icon:LocalUi.Icon.Menu)) menu=true;
            if (ui.Language(language,english,models?Mathf.RoundToInt(size):14))
            {
                english = !english;
                PlayerPrefs.SetString("spellbrawl.language", T("ru", "en"));
                PlayerPrefs.Save();
            }
            GUI.enabled=true;
            if(menu && !ui.SettingsVisible)
            {
                switch(ui.GameMenu(english,false))
                {
                    case LocalUi.MenuAction.Continue: menu=false; ui.Audio.Play("back"); break;
                    case LocalUi.MenuAction.Leave: Home(); break;
                }
            }
            if(ui.SettingsVisible)ui.DrawSettings(english);
            ui.End();
        }
    }
}
