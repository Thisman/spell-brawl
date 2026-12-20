using System;
using UnityEngine;
using static SpellBrawl.LocalUi;
using static UnityEngine.Mathf;

namespace SpellBrawl
{
    public sealed partial class LocalGame
    {
        readonly string[] palette = { "#915cff", "#418be9", "#ff5353", "#39d390", "#ff80ba", "#4a4661" };
        static readonly Color shade = new Color(.07f,.03f,.16f,.72f);
        float W => ui.Width;
        float H => ui.Height;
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

        void OnGUI()
        {
            if(Event.current.type!=EventType.Repaint)return;
            ui.Begin();
            if (ui.ScreenNotice(english)) { ui.End(); return; }
            GUI.enabled = !overlay && popup == Popup.None && !leaving && !ui.SettingsVisible;
            if(frame==null)ui.HomeShade();
            if (Room == null) Menu();
            else if (scores != null) Results();
            else if (Room.phase == "lobby") Lobby();
            else if (Room.phase == "draft") Draft();
            else if (frame == null) Connecting();
            else Hud();
            GUI.enabled = !ui.SettingsVisible;
            RoomMessages();
            if (!overlay && !ui.SettingsVisible) Navigation();
            if (overlay && popup==Popup.None && !ui.SettingsVisible && !leaving)
            {
                switch (ui.GameMenu(english,Room!=null && scores==null))
                {
                    case MenuAction.Continue: ToggleMenu(); break;
                    case MenuAction.Leave:
                        if(Room?.phase=="connecting") Home();
                        else ExitRoom();
                        break;
                }
            }
            GUI.enabled = true;
            if(ui.SettingsVisible) ui.DrawSettings(english);
            ui.End();
        }

        void Navigation()
        {
            bool small=Room!=null;
            float size=small?Clamp(.01f*Screen.width,12,16)/Scale:Clamp(.013f*Screen.width,14,20)/Scale;
            float right=small?size*1.6f:Clamp(Screen.width*.03f,16,40)/Scale;
            float top=small?size*1.4f:size*1.65f;
            float x=W-right-6.7f*size;
            if (ui.Language(new Rect(x,top,6.7f*size,2.85f*size),english,RoundToInt(size)))
            {
                english = !english;
                if(defaultName)playerName=T("Магистр Бум","Master Boom");
                PlayerPrefs.SetString(Pref+"language",T("ru","en"));
                preferencesDirty = true;
            }
            if(popup!=Popup.None || overlay || leaving)return;
            bool Nav(Icon icon,string label,string sound="click") =>
                ui.Button(new Rect(x-=3.58f*size,top,2.86f*size,2.85f*size),"",RoundToInt(size),sound:sound,icon:icon,hint:label);
            if (small)
            {
                if(Nav(Icon.Menu,T("Меню","Menu"),null))ToggleMenu();
            }
            else if(Nav(Icon.Settings,T("Настройки","Settings")))ui.OpenSettings();
            if (Nav(audioFx.Muted ? Icon.VolumeX : Icon.Volume2,audioFx.Muted ?
                T("Включить звук","Unmute") : T("Выключить звук","Mute"),null)) audioFx.Toggle();
        }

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

        void Menu()
        {
            float x=W*.27f,y=H*.49f;
            float factor=Mathf.Clamp(Mathf.Min(Screen.width*.0134f,Screen.height*.0222f),12,23)/(16*Scale);
            Rect Box(float dx,float dy,float width,float height) =>
                new Rect(x+dx*factor,y+dy*factor,width*factor,height*factor);
            int Size(float size)=>RoundToInt(size*factor);
            var logo=Box(-198.5f,-297,397,264.6f);
            var shadow=logo;
            shadow.y+=5;
            GUI.color=Hex("#200f4973");
            GUI.DrawTexture(shadow,title,ScaleMode.ScaleToFit);
            GUI.color=Color.white;
            GUI.DrawTexture(logo,title,ScaleMode.ScaleToFit);
            var field=Box(-155,-27,310,49);
            string edited=ui.Field(field,playerName,16,"MageName");
            editingName=ui.Focused("MageName");
            if(edited!=playerName)SetName(edited);
            if(!editingName && playerName.Length==0)
                ui.Plain(Box(-105,-27,200,49),T("Имя мага","Mage name"),Size(17),Pale,TextAnchor.MiddleLeft);
            ui.Stamp(Box(-138,-13,20,20),Icon.UserRound,Hex("#cfc6fb"));
            var dice=Box(108,-23,41,41);
            ui.Stamp(Box(118,-13,21,21),Icon.Dices,Hex("#cfc6fb"));
            ui.Hint(dice,T("Случайное имя","Random name"));
            if(ui.Hit(dice))
            {
                audioFx.Play("click");
                SetName(RandomEntry(english ? titlesEn : titlesRu)+" "+RandomEntry(english ? wordsEn : wordsRu));
            }
            bool invited=!string.IsNullOrEmpty(invitation);
            if(invited && ui.Button(Box(-155,41,310,63),T("ВОЙТИ В ","JOIN ")+invitation,Size(22),true,icon:Icon.LogIn))
            {
                roomCode=invitation;
                Connect("join");
            }
            if(ui.Button(Box(-155,invited?122:41,310,invited?51:63),T("Быстрая игра","Quick Play"),
                Size(invited?18:22),!invited,icon:Icon.Play,hint:T("Бой с 9 ботами","Battle 9 bots")))StartRound();
            if(ui.Button(Box(-155,invited?187:122,310,51),T("Создать комнату","Create Room"),Size(18),icon:Icon.Plus))
                Connect("create");
            if(!invited && ui.Button(Box(-155,187,310,51),T("Войти по коду","Join by Code"),Size(18),icon:Icon.LogIn))
            {
                roomCode="";
                popup=Popup.Join;
                focusField=true;
            }
            string mode=teams?T("5 на 5","5v5"):T("Каждый за себя","Free-for-All");
            float modeWidth=ui.TextWidth(mode,Size(16),false)/factor+60;
            if(ui.Button(Box(-modeWidth/2,254,modeWidth,43),mode,Size(16),icon:teams?Icon.Users:Icon.Swords,
                hint:T("Выбрать режим игры","Choose a game mode"),compact:true,plain:true,iconColor:Hex("#ffd681")))
                popup=Popup.Options;
            if(GUI.enabled && !RelayPlay.Enabled && Application.platform!=RuntimePlatform.WebGLPlayer && GameInput.Down(UnityEngine.InputSystem.Key.F8))
            {
                server=RoomClient.Endpoint;
                popup=Popup.Server;
                focusField=true;
            }
            if(RoomClient.CanResume && ui.Button(Box(-138,304,276,40),T("Вернуться в комнату","Reconnect"),Size(16)))Connect("resume");

            float c=W*.73f,bottom=H*.96f;
            factor=Mathf.Clamp(Mathf.Min(Screen.width*.0125f,Screen.height*.0235f),13,21)/(16*Scale);
            x=c;y=bottom;
            ui.Panel(Box(-108,-101,216,46.5f),Hex("#88669d"),Hex("#241835"));
            if(ui.Arrow(Box(-152,-101,34,46),Icon.ChevronLeft,Size(29)))ChangeSkin(skin-1);
            if(ui.Arrow(Box(118,-101,34,46),Icon.ChevronRight,Size(29)))ChangeSkin(skin+1);
            for(int i=0;i<6;i++)
            {
                float dx=-94+i*31.35f+(i==skin?3.7f:i>skin?7.4f:0);
                var cell=Box(dx,-90,24,24);
                if(skin==i)ui.Frame(Box(dx-4,-94,32,32),Hex("#fff7dc"));
                ui.Fill(Box(dx,-88,24,24),Ink);
                ui.Fill(cell,Hex(palette[i]));
                ui.Fill(Box(dx,-90,24,3),Hex("#ffffff69"));
                ui.Fill(Box(dx,-69,24,3),Hex("#16073156"));
                if(skin==i)
                {
                    ui.Stamp(Box(dx+5,-83,15,15),Icon.Check,Ink);
                    ui.Stamp(Box(dx+4,-85,15,15),Icon.Check);
                }
                ui.Hint(cell,(english ? skinEn : skinRu)[i]);
                if(ui.Hit(cell)){audioFx.Play("click");ChangeSkin(i);}
            }
            if(ui.Button(Box(-123,-45,246,45),T("Кастомизировать","Customize"),Size(16),
                icon:Icon.Sparkles,iconColor:Gold)) Open("Customization");
            ConnectionStatus();
            float gap=Clamp(Screen.width*.03f,16,40)/Scale;
            ui.Plain(new Rect(W-gap-106,H-gap-18,106,18),"v"+Application.version,
                RoundToInt(Clamp(.011f*Screen.width,14,17)/Scale),Hex("#e8dfffde"),TextAnchor.MiddleRight);
        }

        void Draft()
        {
            var room=Room;
            ui.Fill(new Rect(0,0,W,H),Hex("#1b12365a"));
            float x=W*.5f,y=H*.5f;
            float unit=Min(1,W*.93f/877,H/670);
            Rect Box(float dx,float dy,float width,float height)=>
                new Rect(x+dx*unit,y+dy*unit,width*unit,height*unit);
            int Size(int size)=>RoundToInt(size*unit);
            bool ready=room.step==7 || room.choices==null || room.choices.Length<3;
            float shift=ready?184:0;
            for(int i=0;i<7;i++)
            {
                float dx=-216+i*59.6f+(i>=3?12:0)+(i>=4?12:0);
                var tile=Box(dx,-319+shift,50,50);
                ui.Fill(tile,Hex("#1c153ddb"));
                if(i<room.step)
                {
                    var picked=Cards.Get(room.picks[i]);
                    ui.Frame(tile,Hex(picked.color));
                    ui.Art(Box(dx+4,-315+shift,42,42),picked.id);
                    if(tile.Contains(ui.Pointer))
                        ui.Hint(tile,T(picked.nameRu,picked.nameEn)+" — "+T(picked.descRu,picked.descEn));
                    continue;
                }
                bool active=i==room.step;
                var textColor=active?Gold:Hex("#c2b9e3");
                if(active)
                {
                    ui.Fill(Box(dx-3,-319+shift,56,56),Hex("#ab582b"));
                    ui.Fill(Box(dx-3,-322+shift,56,56),Hex("#311b35"));
                    ui.Fill(tile,Hex("#643742"));
                    ui.Frame(tile,Gold);
                }
                else for(int j=0;j<50;j+=10)
                {
                    var dash=Hex("#9684c399");
                    ui.Fill(Box(dx+j,-319+shift,5,2),dash);ui.Fill(Box(dx+j,-271+shift,5,2),dash);
                    ui.Fill(Box(dx,-319+shift+j,2,5),dash);ui.Fill(Box(dx+48,-319+shift+j,2,5),dash);
                }
                if(i<4)ui.Label(tile,KeyLabel(i+1),Size(15),textColor);
                else ui.Stamp(Box(dx+15,-304+shift,20,20),Icon.Gem,textColor);
            }
            string header=ready?T("Ваш маг готов!","Your mage is ready!"):room.step==3?T("Выберите ульту","Choose an ultimate"):
                room.step>3?T("Выберите предмет","Choose an item"):T("Выберите заклинание","Choose a spell");
            ui.Label(Box(-370,-238+shift,740,40),header,Size(32),Ink);
            ui.Label(Box(-370,-240+shift,740,40),header,Size(32),Hex("#9f5139"));
            ui.Label(Box(-370,-243+shift,740,40),header,Size(32),Cream);
            if(ready)
            {
                int count=Array.FindAll(room.players,p=>p.ready==7).Length;
                ui.Plain(Box(-350,0,700,54),T("Ждём остальных игроков","Waiting for the others")+"    "+count+" / "+room.players.Length,Size(20),Pale);
                return;
            }
            string step=T("Шаг ","Step ")+(room.step+1)+T(" из 7"," of 7");
            ui.Plain(Box(-270,-186,540,20),step,Size(15),Ink);
            ui.Plain(Box(-270,-188,540,20),step,Size(15),Hex("#f4eaff"));
            const float cardTop=-138, cardHeight=376;
            for(int i=0;i<3;i++)
            {
                Card card=Cards.Get(room.choices[i]);
                Color color=Hex(card.color);
                float left=-438.5f+297.9f*i;
                var bounds=Box(left,cardTop,281,cardHeight);
                bool over=GUI.enabled && bounds.Contains(ui.Pointer);
                float top=cardTop+(over?(GameInput.Holding?2:-6):0);
                ui.Choice(Box(left,top,281,cardHeight),over?color:Color.Lerp(Hex("#231838"),color,.72f));
                ui.Plain(Box(left+20,top+14,241,20),T(card.typeRu,card.typeEn).ToUpperInvariant(),Size(13),color);
                Color backdrop=Color.Lerp(Hex("#282044"),color,.18f);
                for(int j=0;j<10;j++)
                {
                    float inset=Min(4,4-j>0?4-j:Max(0,j-5))*13;
                    var strip=Box(left+75.5f+inset,top+42+13*j,130-2*inset,13);
                    ui.Fill(strip,j<2?Color.Lerp(backdrop,Color.white,.13f):j>=8?Color.Lerp(backdrop,Ink,.26f):backdrop);
                }
                ui.Art(Box(left+75.5f,top+(over?40:42),130,130),card.id);
                ui.Label(Box(left+20,top+182,241,30),T(card.nameRu,card.nameEn),Size(17),Color.white);
                ui.Paragraph(Box(left+20,top+216,241,94),T(card.descRu,card.descEn),Size(16),Hex("#f2ecff"),center:true,line:1.46f);
                ui.Stamp(Box(left+20,top+335,18,18),card.cd>0?Icon.Timer:Icon.Sparkles,color);
                ui.Plain(Box(left+44,top+329,170,30),card.cd>0?Seconds(card.cd):T("Постоянно","Permanent"),
                    Size(15),color,TextAnchor.MiddleLeft);
                ui.Keycap(Box(left+231,top+330,30,28),(i+1).ToString(),Size(15));
                if(ui.Hit(bounds)){UiPick(i);return;}
            }
            float remaining=(float)Remaining;
            const float timer=cardTop+cardHeight+35;
            ui.Stamp(Box(-140,timer+5,20,20),Icon.Timer,Cream);
            ui.Plain(Box(-115,timer,43,30),Seconds(CeilToInt(remaining)),Size(15));
            ui.Fill(Box(-68,timer+8,210,15),Ink);
            float progress=206*Clamp01(remaining/20);
            ui.Fill(Box(-66,timer+10,progress,10),Hex("#ee7a29"));
            ui.Fill(Box(-66,timer+10,progress,7),Hex("#ffbf3b"));
            ui.Fill(Box(-66,timer+10,progress,3),Hex("#ffeb8e"));
        }

        void Results()
        {
            const float row=34.6625f, width=501;
            float height=263.28f+row*scores.Length;
            var panel=new Rect((W-562)/2,(H-height)*.5f+21.6f,562,height);
            float x=panel.x+30.5f,y=panel.y;
            ui.Fill(new Rect(0,0,W,H),Hex("#10092998"));
            ui.Panel(panel);
            var winner = frame.winner;
            bool won = winner.id == Me.id || (Me.team != 0 && winner.team == Me.team);
            bool draw = winner.team == 0 && string.IsNullOrEmpty(winner.id);
            string name = winner.team == 1 ? T("Синие","Blue") : winner.team == 2 ? T("Красные","Red") :
                draw ? T("Никто не выжил","No survivors") : PlayerName(Array.Find(scores,p=>p.id==winner.id));
            string title=draw?T("Ничья","Draw"):won?T("Победа!","Victory!"):T("Бой окончен","Battle over");
            float textWidth=ui.TextWidth(title,34);
            var heading=new Rect((W-textWidth)/2+24,y+28,textWidth,41.5f);
            var warm=Hex("#ffda64");
            ui.Stamp(new Rect(heading.x-48,y+31,36,36),Icon.Trophy,warm);
            ui.Label(new Rect(heading.x,heading.y+4,textWidth,41.5f),title,34,Hex("#241030"));
            ui.Label(new Rect(heading.x,heading.y+2,textWidth,41.5f),title,34,Hex("#864732"));
            ui.Label(heading,title,34,warm);
            string summary = draw ? name : winner.team != 0 ?
                T("Победила команда «"+name+"»","The "+name+" team wins!") :
                T("Последний маг — ","Last mage standing — ")+name;
            ui.Plain(new Rect(x,y+85.7f,width,25),summary+"    ·    "+Timer(frame.time),16,DialogText);

            float top=y+126.6f;
            void Stats(string kills,string hp,Color color)
            {
                ui.Plain(new Rect(x+292,top,86,row),kills,15,color);
                ui.Plain(new Rect(x+389,top,100,row),hp,15,color);
            }
            ui.Plain(new Rect(x+12,top,265,row),T("Маг","Mage"),15,Pale,TextAnchor.MiddleLeft);
            Stats(T("Выбито","KOs"),T("Здоровье","Health"),Pale);
            for (int i=0;i<scores.Length;i++)
            {
                top+=row;
                var p=scores[i];
                if(p==Me || i%2==0)
                    ui.Bevel(new Rect(x,top,width,row),3,Hex(p==Me?"#604095":"#1612358a"));
                Color tint=p.team==1?Hex("#72dbff"):p.team==2?Hex("#ff7c91"):Color.white;
                ui.Stamp(new Rect(x+12,top+9,16,16),p.alive?Icon.Crown:Icon.Skull,tint);
                string mage=PlayerName(p)+(p==Me?T(" · Вы"," · You"):"");
                while(mage.Length>2 && ui.TextWidth(mage,15,false)>242)
                    mage=mage.Substring(0,mage.Length-2)+"…";
                ui.Plain(new Rect(x+38,top+3,243,row-6),mage,15,tint,TextAnchor.MiddleLeft);
                Stats(p.kills.ToString(),p.hp.ToString(),Cream);
            }
            float bottom=panel.yMax-81;
            string leave=T("Главное меню","Main menu");
            if(ui.Button(new Rect(x,bottom,ui.TextWidth(leave,16)+57,49),leave,16,sound:"back",icon:Icon.LogOut))
                ExitRoom();
            var action=new Rect(x+300.6f,bottom,200.4f,49);
            if(online==null)
            {
                if(ui.Button(action,T("Ещё бой","Play again"),16,true,icon:Icon.RotateCw))StartRound();
            }
            else if(!online.IsHost)ui.Plain(action,T("Ждём хоста…","Waiting for the host…"),16,Pale,TextAnchor.MiddleRight);
            else if(ui.Button(action,T("В комнату","Back to room"),16,true,icon:Icon.Users) && !online.Busy)online.Lobby();
        }
    }
}
