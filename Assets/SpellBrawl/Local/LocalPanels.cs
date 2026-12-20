using System;
using UnityEngine;
using static SpellBrawl.LocalUi;
using static UnityEngine.Mathf;

namespace SpellBrawl
{
    internal readonly struct MainMenuLayout
    {
        public readonly Rect Logo, Name, Dice, Primary, Palette, Customize;
        readonly bool touch;

        public MainMenuLayout(float width, float height, bool touch, bool resume)
        {
            this.touch = touch;
            float x = width*.27f, y = height*.49f;
            float right = width*.73f, bottom = height*.96f;
            if (touch)
            {
                // Fit another full-size row by making the logo shorter.
                Name = new Rect(x-207,y-(resume ? 121 : 65),330,72);
                Logo = new Rect(x-198.5f,y-297,397,Name.y-(y-297)-12);
                Dice = new Rect(Name.xMax+12,Name.y,72,72);
                Primary = new Rect(Name.x,Name.yMax+12,414,80);
                Palette = new Rect(right-207,height-178,414,74);
                Customize = new Rect(right-156,height-92,312,72);
            }
            else
            {
                Logo = new Rect(x-198.5f,y-297,397,264.6f);
                Name = new Rect(x-155,y-27,310,49);
                Dice = new Rect(x+108,y-23,41,41);
                Primary = new Rect(x-155,y+41,310,63);
                Palette = new Rect(right-108,bottom-101,216,46.5f);
                Customize = new Rect(right-123,bottom-45,246,45);
            }
        }

        public Rect Secondary(int row) => new Rect(Primary.x,Primary.yMax+
            (touch ? 12+86*row : 18+65*row),Primary.width,touch ? 74 : 51);

        public Rect Swatch(int index, int skin)
        {
            if (touch) return new Rect(Palette.x+9+index*66,Palette.y,66,Palette.height);
            float x = Palette.x+14+index*31.35f+(index==skin ? 3.7f : index>skin ? 7.4f : 0);
            return new Rect(x,Palette.y+11,24,24);
        }
    }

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
            if (frame == null && customization == null) ui.HomeShade();
            Rect panel = default;
            if (customization != null)
            {
                var result = customization.Draw(english,skin,ref previewOutfit);
                if (result == OutfitEditor.Result.Save) outfit = previewOutfit;
                if (result != OutfitEditor.Result.None) CloseCustomization();
            }
            else if (Room == null) panel = Menu();
            else if (scores != null) panel = Results();
            else if (Room.phase == "lobby") panel = Lobby();
            else if (Room.phase == "draft") Draft();
            else if (frame == null) panel = Connecting();
            else Hud();
            GUI.enabled = !ui.SettingsVisible;
            if (popup != Popup.None) Dialog(out panel);
            RoomMessages(panel);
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
            var language = ui.LanguageRect(small);
            float size = language.width/6.7f, x = language.x, top = language.y;
            if (ui.Language(language,english,RoundToInt(size)))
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

        Rect Menu()
        {
            bool touch=ShowTouchHud,resume=RoomClient.CanResume;
            var layout=new MainMenuLayout(W,H,touch,resume);
            var logo=layout.Logo;
            var shadow=logo;
            shadow.y+=5;
            GUI.color=Hex("#200f4973");
            GUI.DrawTexture(shadow,title,ScaleMode.ScaleToFit);
            GUI.color=Color.white;
            GUI.DrawTexture(logo,title,ScaleMode.ScaleToFit);
            var field=layout.Name;
            string edited=ui.Field(field,playerName,16,"MageName");
            editingName=ui.Focused("MageName");
            if(edited!=playerName)SetName(edited);
            if(!editingName && playerName.Length==0)
                ui.Plain(new Rect(field.x+50,field.y,200,field.height),T("Имя мага","Mage name"),
                    touch?22:17,Pale,TextAnchor.MiddleLeft);
            float avatar=touch?26:20;
            ui.Stamp(new Rect(field.x+17,field.center.y-avatar/2,avatar,avatar),Icon.UserRound,Hex("#cfc6fb"));
            var dice=layout.Dice;
            if(!touch)
            {
                ui.Stamp(new Rect(dice.x+10,dice.y+10,21,21),Icon.Dices,Hex("#cfc6fb"));
                ui.Hint(dice,T("Случайное имя","Random name"));
            }
            if(touch ? ui.Button(dice,"",24,sound:null,icon:Icon.Dices) : ui.Hit(dice))
            {
                audioFx.Play("click");
                SetName(RandomEntry(english ? titlesEn : titlesRu)+" "+RandomEntry(english ? wordsEn : wordsRu));
            }
            bool invited=!string.IsNullOrEmpty(invitation);
            int titleSize=touch?28:22,buttonSize=touch?24:18;
            if(invited && ui.Button(layout.Primary,T("ВОЙТИ В ","JOIN ")+invitation,titleSize,true,icon:Icon.LogIn))
            {
                roomCode=invitation;
                Connect("join");
            }
            if(ui.Button(invited?layout.Secondary(0):layout.Primary,T("Быстрая игра","Quick Play"),
                invited?buttonSize:titleSize,!invited,icon:Icon.Play,hint:T("Бой с 9 ботами","Battle 9 bots")))StartRound();
            if(ui.Button(layout.Secondary(invited?1:0),T("Создать комнату","Create Room"),buttonSize,icon:Icon.Plus))
                Connect("create");
            if(!invited && ui.Button(layout.Secondary(1),T("Войти по коду","Join by Code"),buttonSize,icon:Icon.LogIn))
            {
                roomCode="";
                popup=Popup.Join;
                focusField=true;
            }
            if(resume && ui.Button(layout.Secondary(2),T("Вернуться в комнату","Reconnect"),buttonSize,icon:Icon.RotateCw))
                Connect("resume");
            if(GUI.enabled && !RelayPlay.Enabled && Application.platform!=RuntimePlatform.WebGLPlayer && GameInput.Down(UnityEngine.InputSystem.Key.F8))
            {
                server=RoomClient.Endpoint;
                popup=Popup.Server;
                focusField=true;
            }

            var colors=layout.Palette;
            ui.Panel(colors,Hex("#88669d"),Hex("#241835"));
            if(!touch)
            {
                if(ui.Arrow(new Rect(colors.x-44,colors.y,34,46),Icon.ChevronLeft,29))ChangeSkin(skin-1);
                if(ui.Arrow(new Rect(colors.xMax+10,colors.y,34,46),Icon.ChevronRight,29))ChangeSkin(skin+1);
            }
            for(int i=0;i<6;i++)
            {
                var hit=layout.Swatch(i,skin);
                var cell=touch?new Rect(hit.x+9,hit.y+13,48,48):hit;
                if(skin==i)ui.Frame(new Rect(cell.x-4,cell.y-4,cell.width+8,cell.height+8),Hex("#fff7dc"));
                ui.Fill(Shift(cell,0,2),Ink);
                ui.Fill(cell,Hex(palette[i]));
                ui.Fill(new Rect(cell.x,cell.y,cell.width,3),Hex("#ffffff69"));
                ui.Fill(new Rect(cell.x,cell.yMax-3,cell.width,3),Hex("#16073156"));
                if(skin==i)
                {
                    float side=touch?30:15;
                    var mark=new Rect(cell.center.x-side/2,cell.center.y-side/2,side,side);
                    ui.Stamp(Shift(mark,1,2),Icon.Check,Ink);
                    ui.Stamp(mark,Icon.Check);
                }
                ui.Hint(hit,(english ? skinEn : skinRu)[i]);
                if(ui.Hit(hit)){audioFx.Play("click");ChangeSkin(i);}
            }
            if(ui.Button(layout.Customize,T("Кастомизировать","Customize"),touch?21:16,
                icon:Icon.Sparkles,iconColor:Gold)) OpenCustomization();
            ConnectionStatus();
            float gap=touch?18:32,versionWidth=touch?78:106;
            ui.Plain(new Rect(W-gap-versionWidth,H-gap-18,versionWidth,18),"v"+Application.version,
                14,Hex("#e8dfffde"),TextAnchor.MiddleRight);
            return logo;
        }

        void Draft()
        {
            var room=Room;
            bool mobile=ShowTouchHud;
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
                if(i<4 && !mobile)ui.Label(tile,KeyLabel(i+1),Size(15),textColor);
                else ui.Stamp(Box(dx+15,-304+shift,20,20),i<3?Icon.Sparkles:i==3?Icon.Star:Icon.Gem,textColor);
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
            const float cardTop=-138;
            float cardHeight=mobile?410:376;
            float cardWidth=mobile?Min(408,(W-86)/3):281;
            float body=cardWidth-40;
            int caption=Size(mobile?19:15);
            for(int i=0;i<3;i++)
            {
                Card card=Cards.Get(room.choices[i]);
                Color color=Hex(card.color);
                float left=(i-1)*(cardWidth+16.9f)-cardWidth*.5f;
                float art=left+cardWidth*.5f-65;
                var bounds=Box(left,cardTop,cardWidth,cardHeight);
                bool over=GUI.enabled && bounds.Contains(ui.Pointer);
                float top=cardTop+(over?(GameInput.Holding?2:-6):0);
                ui.Choice(Box(left,top,cardWidth,cardHeight),over?color:Color.Lerp(Hex("#231838"),color,.72f));
                ui.Plain(Box(left+20,top+14,body,20),T(card.typeRu,card.typeEn).ToUpperInvariant(),Size(mobile?17:13),color);
                Color backdrop=Color.Lerp(Hex("#282044"),color,.18f);
                for(int j=0;j<10;j++)
                {
                    float inset=Min(4,4-j>0?4-j:Max(0,j-5))*13;
                    var strip=Box(art+inset,top+42+13*j,130-2*inset,13);
                    ui.Fill(strip,j<2?Color.Lerp(backdrop,Color.white,.13f):j>=8?Color.Lerp(backdrop,Ink,.26f):backdrop);
                }
                ui.Art(Box(art,top+(over?40:42),130,130),card.id);
                string title=T(card.nameRu,card.nameEn);
                int size=Size(mobile?23:17);
                while(size>16 && ui.TextWidth(title,size)>body*unit)size--;
                ui.Label(Box(left+20,top+182,body,30),title,size,Color.white);
                ui.Paragraph(Box(left+20,top+216,body,cardHeight-271),T(card.descRu,card.descEn),
                    Size(mobile?(body>315?21:18):16),Hex("#f2ecff"),center:true,line:mobile?1.32f:1.46f);
                ui.Stamp(Box(left+20,top+cardHeight-41,18,18),card.cd>0?Icon.Timer:Icon.Sparkles,color);
                ui.Plain(Box(left+44,top+cardHeight-47,170,30),card.cd>0?Seconds(card.cd):T("Постоянно","Permanent"),
                    caption,color,TextAnchor.MiddleLeft);
                if(!mobile)ui.Keycap(Box(left+231,top+330,30,28),(i+1).ToString(),Size(15));
                if(ui.Hit(bounds)){UiPick(i);return;}
            }
            float remaining=(float)Remaining;
            float timer=cardTop+cardHeight+(mobile?16:35);
            ui.Stamp(Box(-140,timer+5,20,20),Icon.Timer,Cream);
            ui.Plain(Box(-115,timer,43,30),Seconds(CeilToInt(remaining)),Size(15));
            ui.Fill(Box(-68,timer+8,210,15),Ink);
            float progress=206*Clamp01(remaining/20);
            ui.Fill(Box(-66,timer+10,progress,10),Hex("#ee7a29"));
            ui.Fill(Box(-66,timer+10,progress,7),Hex("#ffbf3b"));
            ui.Fill(Box(-66,timer+10,progress,3),Hex("#ffeb8e"));
        }

        Rect Results()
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
            return panel;
        }
    }
}
