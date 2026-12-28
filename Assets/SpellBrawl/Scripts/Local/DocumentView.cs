using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using static SpellBrawl.LocalUi;

namespace SpellBrawl
{
    // A session and an editor gallery use the same screen space, input and overlay.
    public abstract partial class DocumentView : MonoBehaviour
    {
        protected LocalUi ui;
        protected bool english;
        protected float W => ui.Width;
        protected float H => ui.Height;
        protected string T(string ru,string en) => english ? en : ru;
        protected virtual bool CanActivate => true;
        protected abstract void ToggleMenu();
        protected abstract void LeaveMenu();
        protected abstract void ChangeLanguage();

        protected sealed class Layer
        {
            readonly string name;
            Scene owned;
            bool released;
            UIDocument document;
            VisualElement root;

            // Live Reload replaces a document's tree even while Play Mode is
            // running. Rebind the controls once the old tree has detached.
            public VisualElement Root
            {
                get
                {
                    if (root?.panel == null && document && document.rootVisualElement != null)
                    {
                        var tree = document.rootVisualElement;
                        tree.pickingMode = PickingMode.Ignore;
                        root = tree.Q(className:"game");
                    }
                    return root;
                }
            }

            public Layer(string name) => this.name = name;

            public void Load(System.Action<Scene> ready = null)
            {
                var scene = SceneManager.GetSceneByName(name);
                void Activate(Scene layer)
                {
#if UNITY_EDITOR
                    // Standalone composition cameras are stripped in players.
                    foreach (var root in layer.GetRootGameObjects())
                        if (root.CompareTag("EditorOnly")) root.SetActive(false);
#endif
                    Attach(layer);
                    ready?.Invoke(layer);
                }
                if (scene.isLoaded) { Activate(scene); return; }
                SceneManager.LoadSceneAsync(name,LoadSceneMode.Additive).completed += _ =>
                {
                    owned = SceneManager.GetSceneByName(name);
                    if (released) Dispose();
                    else Activate(owned);
                };
            }

            public PanelSettings Attach(Scene scene)
            {
                foreach (var go in scene.GetRootGameObjects())
                {
                    if (go.name != name || !go.TryGetComponent<UIDocument>(out var doc)) continue;
                    document = doc;
                    if (Root != null) Show(Root,false);
                    return doc.panelSettings;
                }
                Debug.LogError($"Missing {name} UI document in {scene.path}");
                return null;
            }

            public void Dispose()
            {
                released = true;
                root = null;
                document = null;
                if (owned.IsValid() && owned.isLoaded && SceneManager.loadedSceneCount > 1)
                    SceneManager.UnloadSceneAsync(owned);
            }

            public void Layout(bool visible,Rect area,float scale)
            {
                if (Root == null) return;
                Show(Root,visible);
#if (UNITY_IOS || UNITY_ANDROID) && !UNITY_EDITOR
                if (!visible) return;
                Root.style.left = area.x/scale;
                Root.style.top = (Screen.height-area.yMax)/scale;
                Root.style.right = (Screen.width-area.xMax)/scale;
                Root.style.bottom = area.y/scale;
#endif
            }
        }

        Layer overlays;
        PanelSettings panelSettings;
        float originalScale;

        protected void AttachOverlay()
        {
            overlays = new Layer("Overlay");
            panelSettings = overlays.Attach(gameObject.scene);
            if (panelSettings) originalScale = panelSettings.scale;
        }

        protected void ReleaseOverlay()
        {
            if (panelSettings) panelSettings.scale = originalScale;
            overlays?.Dispose();
            overlays = null;
        }

        protected bool BeginScreenFrame()
        {
            if (ui == null || overlays?.Root == null || ui.Scale <= 0) return false;
            ui.ReadPointer();
            // GamePanel expands to the full window in both Edit and Play Mode.
            // Only a native safe area can require a smaller scale.
            float safeScale = ui.Scale / DisplayScale(Screen.width,Screen.height);
            if (panelSettings.scale != safeScale) panelSettings.scale = safeScale;
            overlays.Layout(true,ScreenArea,ui.Scale);
            return true;
        }

        protected static VisualElement PageRoot(VisualElement parent,string name,bool visible)
        {
            var element = parent.Q(name);
            Show(element,visible);
            return element;
        }
    }
}
