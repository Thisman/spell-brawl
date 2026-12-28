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
            readonly System.Action<Scene> onLoad;
            Scene owned;
            bool requested, loading;
            AsyncOperation unloading;
            UIDocument document;
            VisualElement root, background;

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
                        background = tree.Q("page-fill");
                    }
                    return root;
                }
            }

            public Layer(string name,System.Action<Scene> onLoad=null)
            {
                this.name = name;
                this.onLoad = onLoad;
            }

            // Unity cannot cancel an additive load. Keep the latest request and
            // never start a second copy while the first is loading or unloading.
            public void Require(bool needed)
            {
                if (!needed && !requested) return;
                requested = needed;
                if (loading || unloading is { isDone:false }) return;
                unloading = null;
                if (!requested)
                {
                    if (owned.IsValid()) Dispose();
                    return;
                }
                if (document) return;
                var existing = SceneManager.GetSceneByName(name);
                if (existing.isLoaded)
                {
                    Activate(existing);
                    return;
                }
                loading = true;
                SceneManager.LoadSceneAsync(name,LoadSceneMode.Additive).completed += _ =>
                {
                    loading = false;
                    owned = SceneManager.GetSceneByName(name);
                    if (!owned.isLoaded) return;
                    if (requested) Activate(owned);
                    else Dispose();
                };
            }

            void Activate(Scene scene)
            {
#if UNITY_EDITOR
                // Standalone composition cameras are stripped in players.
                foreach (var root in scene.GetRootGameObjects())
                    if (root.CompareTag("EditorOnly")) root.SetActive(false);
#endif
                Attach(scene);
                onLoad?.Invoke(scene);
            }

            public PanelSettings Attach(Scene scene)
            {
                foreach (var go in scene.GetRootGameObjects())
                {
                    if (go.name != name || !go.TryGetComponent<UIDocument>(out var doc)) continue;
                    document = doc;
                    if (Root != null) ShowLayer(root,background,false,false);
                    return doc.panelSettings;
                }
                Debug.LogError($"Missing {name} UI document in {scene.path}");
                return null;
            }

            public void Dispose()
            {
                requested = false;
                root = background = null;
                document = null;
                if (owned.IsValid() && owned.isLoaded && SceneManager.loadedSceneCount > 1)
                {
                    // A superseded load may still contain the authored preview.
                    foreach (var go in owned.GetRootGameObjects()) go.SetActive(false);
                    unloading = SceneManager.UnloadSceneAsync(owned);
                }
                owned = default;
            }

            public void Layout(bool visible,Rect area,float scale,bool fill=true)
            {
                if (Root == null) return;
                ShowLayer(root,background,visible,fill);
#if (UNITY_IOS || UNITY_ANDROID) && !UNITY_EDITOR
                if (visible) ApplySafeArea(root,area,Screen.width,Screen.height,scale);
#endif
            }
        }

        // The background is a sibling of the interactive surface. Its edges
        // stay at the full viewport even when a notch moves the controls.
        internal static void ShowLayer(VisualElement root,VisualElement background,bool visible,bool fill)
        {
            Show(root,visible);
            if (background != null) Show(background,visible && fill);
        }

        internal static void ApplySafeArea(VisualElement root,Rect area,float width,float height,float scale)
        {
            root.style.left = area.x/scale;
            root.style.top = (height-area.yMax)/scale;
            root.style.right = (width-area.xMax)/scale;
            root.style.bottom = area.y/scale;
        }

        Layer overlays, settingsScreen;
        PanelSettings panelSettings;
        float originalScale;

        protected void AttachOverlay(bool embeddedSettings=false)
        {
            overlays = new Layer("Overlay");
            panelSettings = overlays.Attach(gameObject.scene);
            if (panelSettings) originalScale = panelSettings.scale;
            settingsScreen = new Layer("Settings");
            if (embeddedSettings) settingsScreen.Attach(gameObject.scene);
        }

        protected void ReleaseOverlay()
        {
            if (panelSettings) panelSettings.scale = originalScale;
            overlays?.Dispose();
            overlays = null;
            settingsScreen?.Dispose();
            settingsScreen = null;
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
