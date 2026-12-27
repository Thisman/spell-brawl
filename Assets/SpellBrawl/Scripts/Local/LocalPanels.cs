using System;
using UnityEngine;
using static SpellBrawl.LocalUi;
using static UnityEngine.Mathf;

namespace SpellBrawl
{
    internal readonly struct MainMenuLayout
    {
        public readonly Rect Logo, Name, Dice, Primary, Customize, Preview, Footer;
        readonly bool paired, pairPrimary;
        readonly float gap;

        public MainMenuLayout(float width, float height, bool touch, bool resume, float touchSize=66, bool notice=false)
        {
            this = default;
            if (!touch)
            {
                float x = width*.27f;
                Footer = new Rect(32,height-50,width-64,18);
                float y = Min(height*.49f,Footer.y-14-(resume ? 368 : 303));
                float top = Max(56,y-297);
                Logo = new Rect(x-198.5f,top,397,y-33-top);
                Name = new Rect(x-155,y-27,310,49);
                Dice = new Rect(x+108,y-23,41,41);
                Primary = new Rect(x-155,y+41,310,63);
                Customize = Secondary(resume ? 3 : 2);
                return;
            }

            float target = Max(66,touchSize);
            gap = Max(12,target/6);
            var nav = new NavigationLayout(width,false,target).Bounds;
            float actions = Min(width*.43f,nav.x-2*gap);
            float left = Clamp((width*.5f-actions)*.5f,gap,nav.x-gap-actions);
            float split = left+actions+gap;
            Footer = new Rect(split,height-42,width-split-gap,30);
            Preview = Rect.MinMaxRect(split,nav.yMax+gap,width-gap,Footer.y-gap);

            // Keep Customize on its own last row. On short phones pair the
            // room actions, including the primary action if a seat is saved.
            int rows = resume ? 6 : 5;
            paired = height < rows*(target+gap)+132;
            pairPrimary = paired && resume;
            if (paired) rows = 4;
            float room = height-rows*gap;
            float row = Max(target,Min(104,(room-156)/rows));
            float extra = pairPrimary ? 0 : Clamp(room-156-rows*row,0,12);
            Name = new Rect(left,room-rows*row-extra,actions-gap-row,row);
            Dice = new Rect(Name.xMax+gap,Name.y,row,row);
            Primary = new Rect(left,Name.yMax+gap,pairPrimary ? (actions-gap)/2 : actions,row+extra);
            float logoTop = notice ? 56 : 12;
            Logo = new Rect(left,logoTop,actions,Name.y-gap-logoTop);
            Customize = paired
                ? new Rect(left+(actions+gap)/4,height-gap-row,(actions-gap)/2,row)
                : Secondary(resume ? 3 : 2);
        }

        public Rect Secondary(int row)
        {
            if (gap==0) return new Rect(Primary.x,Primary.yMax+18+65*row,Primary.width,51);
            if (paired)
            {
                if (pairPrimary && row==0) return new Rect(Primary.xMax+gap,Primary.y,Primary.width,Name.height);
                float half = pairPrimary ? Primary.width : (Primary.width-gap)/2;
                int column = pairPrimary ? row-1 : row;
                return new Rect(Primary.x+column*(half+gap),Primary.yMax+gap,half,Name.height);
            }
            return new Rect(Primary.x,Primary.yMax+gap+(Name.height+gap)*row,Primary.width,Name.height);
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

        static readonly string[] titlesRu = { "Лорд","Маг","Мистер","Сэр","Дед","Граф" };
        static readonly string[] titlesEn = { "Lord","Mage","Mister","Sir","Grandpa","Count" };
        static readonly string[] wordsRu = { "Пузырь","Тыквич","Кабачок","Хлоп","Кекс","Бублик","Сальто","Вжух","Укроп","Шмяк","Сырок" };
        static readonly string[] wordsEn = { "Bubble","Pumpkin","Squash","Pop","Muffin","Bagel","Flip","Whoosh","Dill","Splat","Cheddar" };
        static string RandomEntry(string[] entries) => entries[UnityEngine.Random.Range(0,entries.Length)];
        bool editingName;
    }
}
