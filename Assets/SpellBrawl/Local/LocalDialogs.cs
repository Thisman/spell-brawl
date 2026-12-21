using UnityEngine;
using static SpellBrawl.LocalUi;
using static UnityEngine.Mathf;

namespace SpellBrawl
{
    internal readonly struct TouchDialogLayout
    {
        public readonly Rect Panel, Title, Close, Body, Field, Action;
        public readonly float Gap;

        public TouchDialogLayout(float width,float height,float touchSize,bool input)
        {
            float side = Max(92,touchSize);
            Gap = Max(18,side/6);
            float w = Clamp(width*.6f,780,920);
            float h = input ? 3*side+4*Gap+60 : 2*side+3*Gap+140;
            // Leave a clear row above the modal for notices and the language button.
            Panel = new Rect((width-w)/2,(height-h+12+side)/2,w,h);
            Close = new Rect(Panel.xMax-Gap-side,Panel.y+Gap,side,side);
            Title = new Rect(Panel.x+Gap,Close.y,w-3*Gap-side,side);
            Action = new Rect(Title.x,Panel.yMax-Gap-side,w-2*Gap,side);
            Body = new Rect(Title.x,Close.yMax+Gap,Action.width,input ? 60 : 140);
            Field = new Rect(Title.x,input ? Body.yMax : Body.y,Action.width,side);
        }
    }

    public sealed partial class LocalGame
    {
        bool focusField;
        // Dimensions of the original panels at the 720 px reference height.
        const float DialogEm = 16.056f, DialogInset = 1.9f*DialogEm;
        static readonly Color DialogText = Hex("#ebe5ff");

        Rect ModalRect(float width, float height)
        {
            float top = W <= 1120 ? 75.2f : 32;
            return new Rect((W-width)/2,Max(top,(H-height+top-32)/2),width,height);
        }

        bool DialogFrame(Rect r, string heading,TouchDialogLayout touch)
        {
            ui.Fill(new Rect(0,0,W,H),Hex("#0e0924c7"));
            ui.Panel(r);
            ui.Heading(ShowTouchHud ? touch.Title : new Rect(r.x+DialogInset,r.y+28.1f,r.width-112,38.9f),
                heading,ShowTouchHud ? ui.TouchFont(34,15) : 26);
            bool close = ui.Button(ShowTouchHud ? touch.Close : new Rect(r.xMax-DialogInset-39,r.y+28.1f,39,39),
                "",ShowTouchHud ? ui.TouchFont(29,15) : 14,sound:"back",icon:Icon.X);
            var language = ui.LanguageRect(Room != null);
            // Consume the release, so a click on the backdrop cannot activate
            // the menu button underneath on the following frame.
            if (!close && !ui.HitBackdrop(r,language)) return true;
            popup = Popup.None;
            ui.Focus(null);
            return false;
        }
    }

    public sealed partial class LocalUi
    {
        public enum MenuAction { None, Continue, Leave }

        public MenuAction GameMenu(bool english, bool inRoom)
        {
            float side=Max(102,TouchSize), gap=side/6;
            float width=TouchMode ? Clamp(Width*.55f,640,820) : 414;
            float height=TouchMode ? 4*side+3*gap+48 : 316;
            var panel=new Rect((Width-width)/2,(Height-height)/2,width,height);
            Fill(new Rect(0,0,Width,Height),Hex("#0e0924c7"));
            Panel(panel);
            Rect Row(int index) => new Rect(panel.x+24,panel.y+24+index*(side+gap),width-48,side);
            Rect Box(float x,float y,float w,float h) => new Rect(panel.x+31+x,panel.y+29+y,w,h);
            var close=TouchMode ? new Rect(panel.xMax-24-side,panel.y+24,side,side) : Box(313,0,39,39);
            int button = TouchMode ? TouchFont(28,14) : 17;
            Heading(TouchMode ? Row(0) : Box(0,0,295,39),english?"Menu":"Меню",TouchMode ? TouchFont(36,16) : 26);
            if(Button(close,"",TouchMode ? button : 14,sound:null,icon:Icon.X) ||
               Button(TouchMode ? Row(1) : Box(0,64,352,54),english?"Continue":"Продолжить",TouchMode ? button : 18,
                   true,sound:null,icon:Icon.Play))
                return MenuAction.Continue;
            if(Button(TouchMode ? Row(2) : Box(0,135,352,50),english?"Settings":"Настройки",button,icon:Icon.Settings))
                OpenSettings();
            string leave=inRoom ? (english?"Leave":"Выйти") : (english?"Main menu":"Главное меню");
            if(Button(TouchMode ? Row(3) : Box(0,202,352,50),leave,button,sound:"back",icon:Icon.LogOut))
                return MenuAction.Leave;
            return HitBackdrop(panel,Rect.zero)?MenuAction.Continue:MenuAction.None;
        }
    }
}
