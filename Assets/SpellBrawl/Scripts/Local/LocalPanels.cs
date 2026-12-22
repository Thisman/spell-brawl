using System;
using UnityEngine;
using static SpellBrawl.LocalUi;
using static UnityEngine.Mathf;

namespace SpellBrawl
{
    internal readonly struct MainMenuLayout
    {
        public readonly Rect Logo, Name, Dice, Primary, Palette, Customize, Preview, Footer;
        public readonly bool Paired;
        readonly int columns;
        readonly float gap, swatch;

        public MainMenuLayout(float width, float height, bool touch, bool resume, float touchSize=66, bool notice=false)
        {
            this = default;
            float x = width*.27f, y = height*.49f;
            float right = width*.73f, bottom = height*.96f;
            if (!touch)
            {
                Logo = new Rect(x-198.5f,y-297,397,264.6f);
                Name = new Rect(x-155,y-27,310,49);
                Dice = new Rect(x+108,y-23,41,41);
                Primary = new Rect(x-155,y+41,310,63);
                Palette = new Rect(right-108,bottom-101,216,46.5f);
                Customize = new Rect(right-123,bottom-45,246,45);
                Footer = new Rect(32,height-50,width-64,18);
                return;
            }

            // Both columns use the safe viewport. At the minimum target size,
            // a sixth of a button leaves 8 logical pixels between taps.
            float target = Max(66,touchSize);
            gap = Max(12,target/6);
            float preferred = width*.43f;
            swatch = Max(target,Min(106,preferred/6-gap));
            columns = 6*(swatch+gap) <= width*.6f ? 6 : 3;
            float paletteWidth = columns*(swatch+gap);
            float paletteHeight = columns==6 ? swatch : 2*swatch+gap;
            var nav = new NavigationLayout(width,false,target).Bounds;
            float limit = Min(nav.x-gap,width-2*gap-paletteWidth);
            float actions = Min(preferred,limit-gap);
            float left = Clamp((width*.5f-actions)*.5f,gap,limit-actions);
            float paletteX = Clamp(right-paletteWidth*.5f,left+actions+gap,width-gap-paletteWidth);
            float customize = Max(78,target);
            float paletteY = height-2*gap-customize-paletteHeight;
            bool beside = columns==3 && paletteY-nav.yMax < height*.3f;
            if (beside)
            {
                // In the shortest viewports the mage fits beside a 3x2 grid.
                left = gap;
                paletteX = width-gap-paletteWidth;
                float split = left+actions+gap;
                Customize = new Rect(split,height-gap-customize,width-gap-split,customize);
                Preview = Rect.MinMaxRect(split,nav.yMax+gap,paletteX-gap,Customize.y-gap);
                Footer = new Rect(paletteX,(nav.yMax+paletteY)*.5f-15,paletteWidth,30);
            }
            else
            {
                Customize = new Rect(paletteX,height-gap-customize,paletteWidth,customize);
                Preview = Rect.MinMaxRect(paletteX,nav.yMax+6,paletteX+paletteWidth,paletteY);
                Footer = new Rect(left,height-39,actions,30);
            }
            Palette = new Rect(paletteX,paletteY,paletteWidth,paletteHeight);

            // A pending reconnect adds a fifth row. On short screens pair
            // the two ordinary actions so every button remains a full tap high.
            Paired = resume && height < 5*target+4*gap+132;
            int rows = resume && !Paired ? 5 : 4;
            const float preferredHeader = 156;
            float room = height-(beside ? gap : 54)-(rows-1)*gap;
            float row = Max(target,Min(104,(room-preferredHeader)/rows));
            float extra = Clamp(room-preferredHeader-rows*row,0,12);
            Name = new Rect(left,room-rows*row-extra,actions-gap-row,row);
            Dice = new Rect(Name.xMax+gap,Name.y,row,row);
            Primary = new Rect(left,Name.yMax+gap,actions,row+extra);
            float top = notice ? 56 : 12;
            Logo = new Rect(left,top,actions,Name.y-gap-top);
        }

        public Rect Secondary(int row)
        {
            if (columns==0) return new Rect(Primary.x,Primary.yMax+18+65*row,Primary.width,51);
            if (Paired && row<2)
            {
                float half = (Primary.width-gap)*.5f;
                return new Rect(Primary.x+row*(half+gap),Primary.yMax+gap,half,Name.height);
            }
            return new Rect(Primary.x,Primary.yMax+gap+(Name.height+gap)*(Paired ? 1 : row),
                Primary.width,Name.height);
        }

        public Rect Swatch(int index, int skin)
        {
            if (columns>0) return new Rect(Palette.x+gap*.5f+(index%columns)*(swatch+gap),
                Palette.y+(index/columns)*(swatch+gap),swatch,swatch);
            float x = Palette.x+14+index*31.35f+(index==skin ? 3.7f : index>skin ? 7.4f : 0);
            return new Rect(x,Palette.y+11,24,24);
        }
    }

    internal readonly struct TouchResultsLayout
    {
        public readonly Rect Scores, Summary, Action, Back;

        public TouchResultsLayout(float width,float height,float touchSize)
        {
            // Put actions beside the roster so even ten players fit on a short phone.
            var nav = new NavigationLayout(width,true,touchSize).Bounds;
            float side = Max(86,touchSize), gap = side/6;
            float split = Min(width*.56f,nav.x-gap);
            Scores = Rect.MinMaxRect(gap,gap,split,height-gap);
            Back = new Rect(split+gap,height-gap-side,width-split-2*gap,side);
            Action = new Rect(Back.x,Back.y-gap-side,Back.width,side);
            Summary = Rect.MinMaxRect(Back.x,nav.yMax+gap,Back.xMax,Action.y-gap);
        }
    }

    public sealed partial class LocalGame
    {
        readonly string[] palette = { "#915cff", "#418be9", "#ff5353", "#39d390", "#ff80ba", "#4a4661" };
        string KeyLabel(int i) => i == 0 ? T("ЛКМ","LMB") : i > 4 ? "+" : spells[i-1].ToString();
        static string Timer(double value)
        {
            int s = CeilToInt((float)value);
            return (s/60) + ":" + (s%60).ToString("00");
        }
        Color PlayerColor(PlayerState p) => Hex(p.team == 1 ? "#52ceff" : p.team == 2 ? "#ff6485" :
            p == Me ? "#ffee64" : "#ff6c5a");
        string Seconds(double cd) => cd.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)
            .Replace('.', english ? '.' : ',') + T(" с", " s");

        void SetName(string name)
        {
            playerName = name;
            defaultName = false;
            if (string.IsNullOrWhiteSpace(name)) PlayerPrefs.DeleteKey(Pref+"name");
            else PlayerPrefs.SetString(Pref+"name",name.Trim());
            preferencesDirty = true;
        }

        void ChangeSkin(int value)
        {
            int next = (value+palette.Length)%palette.Length;
            if (next == skin) return;
            yaw = -.28f;
            turn = .65f;
            skin = next;
            PlayerPrefs.SetInt(Pref+"skin",skin);
            preferencesDirty = true;
        }

        static readonly string[] skinRu = { "Аметист","Ледоход","Искра","Клевер","Сакура","Сумрак" };
        static readonly string[] skinEn = { "Amethyst","Ice Floe","Spark","Clover","Cherry Blossom","Twilight" };
        static readonly string[] titlesRu = { "Лорд","Маг","Мистер","Сэр","Дед","Граф" };
        static readonly string[] titlesEn = { "Lord","Mage","Mister","Sir","Grandpa","Count" };
        static readonly string[] wordsRu = { "Пузырь","Тыквич","Кабачок","Хлоп","Кекс","Бублик","Сальто","Вжух","Укроп","Шмяк","Сырок" };
        static readonly string[] wordsEn = { "Bubble","Pumpkin","Squash","Pop","Muffin","Bagel","Flip","Whoosh","Dill","Splat","Cheddar" };
        static string RandomEntry(string[] entries) => entries[UnityEngine.Random.Range(0,entries.Length)];
        bool editingName;
    }
}
