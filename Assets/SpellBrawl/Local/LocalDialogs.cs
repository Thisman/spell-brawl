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
            bool small = Room != null;
            float size = (small ? Clamp(.01f*Screen.width,12,16) : Clamp(.013f*Screen.width,14,20))/Scale;
            float right = small ? 1.6f*size : Clamp(.03f*Screen.width,16,40)/Scale;
            var language = new Rect(W-right-6.7f*size,(small ? 1.4f : 1.65f)*size,6.7f*size,2.85f*size);
            // Consume the release, so a click on the backdrop cannot activate
            // the menu button underneath on the following frame.
            if (!close && !ui.HitBackdrop(r,language)) return true;
            popup = Popup.None;
            ui.Focus(null);
            return false;
        }

        void Options()
        {
            var panel = ModalRect(30*DialogEm,248.1f);
            if (!DialogFrame(panel,T("Режим игры","Game mode"))) return;
            float x = panel.x+DialogInset, y = panel.y+97.48f, width = panel.width-2*DialogInset;
            string ffa = T("Каждый за себя","Free-for-All"), team = T("5 на 5","5v5");
            const float gap = .65f*DialogEm;
            float first = (width-gap+ui.TextWidth(ffa,15)-ui.TextWidth(team,15))/2;
            bool next = teams;
            if (ui.Button(new Rect(x,y,first,41.95f),ffa,15,icon:Icon.Swords,compact:true,selected:!teams))
                next = false;
            if (ui.Button(new Rect(x+first+gap,y,width-first-gap,41.95f),team,15,icon:Icon.Users,compact:true,selected:teams))
                next = true;
            if (next != teams)
            {
                teams = next;
                PlayerPrefs.SetString(Pref+"mode",teams ? "teams" : "ffa");
                preferencesDirty = true;
            }
            if (ui.Button(new Rect(x,y+63.62f,width,54.84f),T("Готово","Done"),18,true,sound:"back"))
                popup = Popup.None;
        }
    }

    public sealed partial class LocalUi
    {
        public enum MenuAction { None, Continue, Leave }

        public MenuAction GameMenu(bool english, bool inRoom)
        {
            var panel=new Rect((Width-414)/2,(Height-316)/2,414,316);
            Fill(new Rect(0,0,Width,Height),Hex("#0e0924c7"));
            Panel(panel);
            float x=panel.x+31,y=panel.y+29;
            Heading(new Rect(x,y,295,39),english?"Menu":"Меню",26);
            if(Button(new Rect(x+313,y,39,39),"",14,sound:null,icon:Icon.X) ||
               Button(new Rect(x,y+64,352,54),english?"Continue":"Продолжить",18,true,sound:null,icon:Icon.Play))
                return MenuAction.Continue;
            if(Button(new Rect(x,y+135,352,50),english?"Settings":"Настройки",17,icon:Icon.Settings))
                OpenSettings();
            string leave=inRoom ? (english?"Leave":"Выйти") : (english?"Main menu":"Главное меню");
            if(Button(new Rect(x,y+202,352,50),leave,17,sound:"back",icon:Icon.LogOut))
                return MenuAction.Leave;
            return HitBackdrop(panel,Rect.zero)?MenuAction.Continue:MenuAction.None;
        }
    }
}
