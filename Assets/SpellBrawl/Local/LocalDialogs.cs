using UnityEngine;
using static SpellBrawl.LocalUi;
using static UnityEngine.Mathf;

namespace SpellBrawl
{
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

        bool DialogFrame(Rect r, string heading)
        {
            ui.Fill(new Rect(0,0,W,H),Hex("#0e0924c7"));
            ui.Panel(r);
            ui.Heading(new Rect(r.x+DialogInset,r.y+28.1f,r.width-112,38.9f),heading,26);
            bool close = ui.Button(new Rect(r.xMax-DialogInset-39,r.y+28.1f,39,39),"",14,
                sound:"back",icon:Icon.X);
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
            float scale=TouchMode && inRoom ? 1.45f : 1;
            var panel=new Rect((Width-414*scale)/2,(Height-316*scale)/2,414*scale,316*scale);
            Fill(new Rect(0,0,Width,Height),Hex("#0e0924c7"));
            Panel(panel);
            Rect Box(float x,float y,float width,float height) =>
                new Rect(panel.x+(31+x)*scale,panel.y+(29+y)*scale,width*scale,height*scale);
            Heading(Box(0,0,295,39),english?"Menu":"Меню",RoundToInt(26*scale));
            if(Button(Box(313,0,39,39),"",RoundToInt(14*scale),sound:null,icon:Icon.X) ||
               Button(Box(0,64,352,54),english?"Continue":"Продолжить",RoundToInt(18*scale),true,sound:null,icon:Icon.Play))
                return MenuAction.Continue;
            if(Button(Box(0,135,352,50),english?"Settings":"Настройки",RoundToInt(17*scale),icon:Icon.Settings))
                OpenSettings();
            string leave=inRoom ? (english?"Leave":"Выйти") : (english?"Main menu":"Главное меню");
            if(Button(Box(0,202,352,50),leave,RoundToInt(17*scale),sound:"back",icon:Icon.LogOut))
                return MenuAction.Leave;
            return HitBackdrop(panel,Rect.zero)?MenuAction.Continue:MenuAction.None;
        }
    }
}
