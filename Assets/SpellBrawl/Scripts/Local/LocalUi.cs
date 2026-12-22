using System;
using UnityEngine;

namespace SpellBrawl
{
    // Viewport, input and preferences shared by the game and inspection scenes.
    public sealed partial class LocalUi : IDisposable
    {
        public static Color Hex(string hex) =>
            ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.white;

        public static readonly Color Ink = Hex("#210f32"), Gold = Hex("#ffd865"),
            Pale = Hex("#e0d2ff"), Purple = Hex("#7655a5");
        public static readonly Color Cream=Hex("#fff6e9");
        readonly Font heavy,regular;

        readonly GUIStyle type;

        public float Width { get; private set; }
        public float Height { get; private set; }
        internal bool TouchMode { get; set; } = Mobile;
        internal float TouchSize { get; private set; }
        internal int TouchFont(int minimum,int pixels) =>
            Mathf.Max(minimum,Mathf.RoundToInt(TouchSize*pixels/48));
        // Fit the same logical layout to every render target, including native
        // resolution. Drawing and pointer input both use this transform.
        // The Web player already insets its canvas with CSS. Native phones
        // report their usable area in bottom-left screen coordinates.
        internal static Rect ScreenArea
        {
            get
            {
#if (UNITY_IOS || UNITY_ANDROID) && !UNITY_EDITOR
                return Screen.safeArea;
#else
                return new Rect(0,0,Screen.width,Screen.height);
#endif
            }
        }
        public float Scale => DisplayScale(ScreenArea.width,ScreenArea.height);
        internal static float DisplayScale(float width,float height) =>
            Mathf.Min(width/980f,height/720f);
        // Convert 48 dp (CSS pixels in the Web player) to layout units. Keep
        // the smallest supported landscape layout below 480 x 270 as well.
        internal static float TouchTarget(float width,float height) =>
            Mathf.Min(128,48 / DisplayScale(width,height));

        static float TouchTarget(Rect area)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            // Screen.width/height describe the selected graphics resolution.
            SpellBrawl_GetViewport(out int width,out int height);
            return TouchTarget(width,height);
#else
            float density = Screen.dpi > 0 ? Screen.dpi/160f : 1;
            return TouchTarget(area.width/density,area.height/density);
#endif
        }
        internal static Vector2 ScreenToUi(Vector2 point,Rect area,float scale) =>
            new Vector2(point.x-area.x,area.yMax-point.y)/scale;
        internal Vector2 ScreenToUi(Vector2 point) => ScreenToUi(point,ScreenArea,Scale);

        internal LocalAudio Audio { get; }
        public GameSettings Settings { get; } = new GameSettings();
        public LocalUi(GameObject camera = null)
        {
            Settings.ApplyResolution();
            if (!camera && Camera.main) camera = Camera.main.gameObject;
            if (camera) Audio = new LocalAudio(camera,Settings);
            heavy=Resources.Load<Font>("SpellBrawl");
            regular=Resources.Load<Font>("SpellBrawlRegular");
            type = new GUIStyle
            {
                font = heavy, wordWrap = true, richText = false
            };
            pointerButton.performed+=CaptureButton;
            pointerButton.Enable();
        }

        internal void UpdateViewport()
        {
            Rect area = ScreenArea;
            Width = area.width / Scale;
            Height = area.height / Scale;
            TouchSize = TouchMode ? TouchTarget(area) : 0;
        }

        public void Dispose()
        {
            Settings.Save();
            pointerButton.Dispose();
            Audio?.Dispose();
            Focus(null);
        }

        public float TextWidth(string text,int size,bool bold=true)
        {
            type.font=bold?heavy:regular;
            type.fontSize=size;
            return Mathf.Ceil(type.CalcSize(new GUIContent(text)).x);
        }

    }
}
