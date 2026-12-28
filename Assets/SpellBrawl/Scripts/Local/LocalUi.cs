using System;
using UnityEngine;

namespace SpellBrawl
{
    // Viewport, input and preferences shared by the game and inspection scenes.
    public sealed partial class LocalUi : IDisposable
    {
        public static Color Hex(string hex) =>
            ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.white;

        public float Width { get; private set; }
        public float Height { get; private set; }
        internal bool TouchMode { get; set; } = Mobile;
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
        internal static Vector2 ScreenToUi(Vector2 point,Rect area,float scale) =>
            new Vector2(point.x-area.x,area.yMax-point.y)/scale;
        internal Vector2 ScreenToUi(Vector2 point) => ScreenToUi(point,ScreenArea,Scale);

        internal LocalAudio Audio { get; }
        public GameSettings Settings { get; } = new GameSettings();
        public LocalUi(GameObject camera = null)
        {
            Settings.ApplyGraphics();
            if (!camera && Camera.main) camera = Camera.main.gameObject;
            if (camera) Audio = new LocalAudio(camera,Settings);
            pointerButton.performed+=CaptureButton;
            pointerButton.Enable();
        }

        internal void UpdateViewport()
        {
            Rect area = ScreenArea;
            Width = area.width / Scale;
            Height = area.height / Scale;
        }

        public void Dispose()
        {
            Settings.Save();
            Settings.ReleaseGraphics();
            pointerButton.Dispose();
            Audio?.Dispose();
            Focus(null);
        }

    }
}
