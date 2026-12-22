using UnityEngine;

namespace SpellBrawl
{
    public sealed partial class LocalUi
    {
        // Original pixel masks occupy tiles 0–33. The twelve outfit previews
        // for each robe color start at tile 40, followed by the notice wizard.
        public enum Icon
        {
            UserRound, Dices, Play, Plus, LogIn, LogOut, ChevronLeft, ChevronRight,
            ArrowRight, BookOpen, Gamepad2, Volume2, VolumeX, Maximize, Minimize,
            Menu, X, Check, Swords, Users, Crown, WifiOff, Bot, Link2, Copy, Gem,
            Timer, Sparkles, Trophy, Skull, RotateCw, Flame, Settings, Star
        }

        internal readonly struct NavigationLayout
        {
            public readonly Rect Sound, Settings, Language;
            public Rect Bounds => Rect.MinMaxRect(Sound.x,Sound.y,Language.xMax,Language.yMax);
            public NavigationLayout(float width,bool inRoom,float touchSize)
            {
                bool touch = touchSize>0;
                float size = inRoom ? 13 : 17;
                float side = touch ? Mathf.Max(66,touchSize) : 2.85f*size;
                float gap = touch ? side/6 : .72f*size;
                float right = touch ? 12 : inRoom ? 1.6f*size : 38;
                float y = touch ? 12 : (inRoom ? 1.4f : 1.65f)*size;
                float language = touch ? 4.65f*side-2*(side+gap) : 6.7f*size;
                float button = touch ? side : 2.86f*size;
                Language = new Rect(width-right-language,y,language,side);
                Settings = new Rect(Language.x-gap-button,y,button,side);
                Sound = new Rect(Settings.x-gap-button,y,button,side);
            }
        }

        internal NavigationLayout TopNavigation(bool inRoom) =>
            new NavigationLayout(Width,inRoom,TouchMode ? TouchSize : 0);
        internal Rect NavigationBounds(bool inRoom) => TopNavigation(inRoom).Bounds;
        internal Rect LanguageRect(bool inRoom) => TopNavigation(inRoom).Language;

        public enum Viewport { Play, Rotate, Small }
        public static Viewport ScreenMode(int width, int height, bool mobile=false)
        {
            if (!mobile && (Mathf.Min(width,height) < 600 || Mathf.Max(width,height) < 768)) return Viewport.Small;
            return width > height ? Viewport.Play : Viewport.Rotate;
        }

#if UNITY_EDITOR
        public static bool Mobile => false;
#elif UNITY_WEBGL
        [System.Runtime.InteropServices.DllImport("__Internal")]
        static extern void SpellBrawl_GetViewport(out int width,out int height);
        [System.Runtime.InteropServices.DllImport("__Internal")]
        static extern int SpellBrawl_IsMobile();
        public static bool Mobile => SpellBrawl_IsMobile()!=0;
#else
        public static bool Mobile => Application.isMobilePlatform;
#endif

        public static Viewport Mode
        {
            get
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                // Changing the framebuffer must not trigger the small-window notice.
                SpellBrawl_GetViewport(out int width,out int height);
                return ScreenMode(width,height,Mobile);
#else
                return Mobile ? ScreenMode(Screen.width,Screen.height,true) : Viewport.Play;
#endif
            }
        }

    }
}
