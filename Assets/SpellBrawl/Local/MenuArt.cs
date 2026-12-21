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

        readonly Texture2D menuArt;
        Texture2D noticeLogo;
        string tooltip;
        float? tooltipAbove;

        public void Hint(Rect r, string text, float? above = null)
        {
            if (GUI.enabled && Event.current.type == EventType.Repaint && r.Contains(Pointer))
            {
                tooltip = text;
                tooltipAbove = above;
            }
        }

        public void Stamp(Rect r, Icon icon, Color? color = null)
        {
            if (Event.current.type != EventType.Repaint) return;
            Color saved = GUI.color;
            GUI.color = color ?? Color.white;
            int index = (int)icon;
            GUI.DrawTextureWithTexCoords(r,menuArt,new Rect((index%16)/16f, (9-index/16)/10f, 1/16f, .1f));
            GUI.color = saved;
        }

        public void Gear(Rect r, int skin, int slot, int style)
        {
            if (slot==1 && (style&3)==MageModel.NoCloak)
            {
                Stamp(Inset(r,r.width*.2f),Icon.X,Pale);
                return;
            }
            Stamp(r, (Icon)(40 + 12*Mathf.Clamp(skin,0,5) + slot*4 + (style&3)));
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

        public bool ScreenNotice(bool english)
        {
            var mode = Mode;
            if (mode == Viewport.Play) return false;
            if (Event.current.type != EventType.Repaint) return true;
            if (!noticeLogo) noticeLogo = DressingRoom.LoadImage("Title");
            bool wide = Screen.width > Screen.height*1.25f, small = mode == Viewport.Small;
            float w = wide ? 744 : 390, h = wide ? 396 : 680;
            float scale = Mathf.Min(Screen.width/w,Screen.height/h);
            GUI.matrix = previous;
            Fill(new Rect(0,0,Screen.width,Screen.height),new Color(.14f,.07f,.25f,.89f));
            GUI.matrix = Matrix4x4.TRS(new Vector3(Screen.width*.5f,Screen.height*.5f),Quaternion.identity,
                new Vector3(scale,scale,1));
            float x = wide ? -184 : 0, y = wide ? 134 : 0;
            GUI.DrawTexture(new Rect(x-120,y-310,240,160),noticeLogo);
            GUI.DrawTextureWithTexCoords(new Rect(x-80,y-126,160,160),menuArt,new Rect(0,8/160f,40/256f,40/160f));
            Stamp(new Rect(x-125,y-90,31,31),Icon.Sparkles,Gold);
            Stamp(new Rect(x+92,y-130,24,24),Icon.Star,Gold);
            x = wide ? 162 : 0;
            y = wide ? -126 : 32;
            Panel(new Rect(x-174,y,348,small ? 248 : 206));
            Label(new Rect(x-162,y+27,324,44),small ? english ? "Screen too" : "Экран слишком" :
                english ? "Rotate your" : "Поверните",29);
            Label(new Rect(x-162,y+65,324,44),small ? english ? "small" : "маленький" :
                english ? "device" : "устройство",29,Gold);
            Label(new Rect(x-155,y+130,310,65),small ?
                english ? "Enlarge the window or switch to full screen." : "Увеличьте окно игры или откройте её на весь экран." :
                english ? "The game only works in landscape mode." : "Игра работает только в горизонтальном режиме.",17);
            if (small) Label(new Rect(x-160,y+196,320,36),english ? "Minimum size 768 × 600" : "Минимум 768 × 600",16,Pale);
            return true;
        }
    }
}
