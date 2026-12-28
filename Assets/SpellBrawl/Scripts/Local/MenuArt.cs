using UnityEngine;

namespace SpellBrawl
{
    public sealed partial class LocalUi
    {
        public enum Icon
        {
            UserRound, Dices, Play, Plus, LogIn, LogOut, ChevronLeft, ChevronRight,
            ArrowRight, Volume2 = 11, VolumeX, Maximize, Minimize,
            X = 16, Check, Swords, Users, Crown, WifiOff, Bot, Link2, Copy, Gem,
            Timer, Sparkles, Trophy, Skull, RotateCw, Flame, Settings,
            // Keep the original portrait indices, including gaps left by retired icons.
            Lotti = 35, Cannoli, Jump, Grimhay, Pixelia,
            Morrow = 112, Pebble, Otto, Pippik, Vulkrel, Kiki,
            Crankbox, Cedric, Nora, Haruto, Kheper, Orin = 124, Pietro, Grubba,
            Tovan, Hamish, Mirell, Buzzy, Pippa, Gaspard, Chamomile, Mochi
        }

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
