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
            if (ui.ScreenNotice(english)) { EndInvitationCopy(); ui.End(); return; }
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
            EndInvitationCopy();
            ui.End();
        }

        void Navigation()
        {
            bool small=Room!=null;
            var nav = ui.TopNavigation(small);
            int size = RoundToInt(nav.Language.width/6.7f);
            if (ui.Language(nav.Language,english,size))
            {
                english = !english;
                if(defaultName)playerName=T("Магистр Бум","Master Boom");
                PlayerPrefs.SetString(Pref+"language",T("ru","en"));
                preferencesDirty = true;
            }
            if(popup!=Popup.None || overlay || leaving)return;
            if (ui.Button(nav.Settings,"",size,sound:small ? null : "click",icon:Icon.Settings,
                hint:small ? T("Меню","Menu") : T("Настройки","Settings")))
            {
                if (small) ToggleMenu();
                else ui.OpenSettings();
            }
            if (ui.Button(nav.Sound,"",size,sound:null,icon:audioFx.Muted ? Icon.VolumeX : Icon.Volume2,
                hint:audioFx.Muted ? T("Включить звук","Unmute") : T("Выключить звук","Mute"))) audioFx.Toggle();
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
            var layout=new MainMenuLayout(W,H,touch,resume,ui.TouchSize,RoomMessage!=null);
            var logo=layout.Logo;
            var shadow=logo;
            shadow.y+=5;
            GUI.color=Hex("#200f4973");
            GUI.DrawTexture(shadow,title,ScaleMode.ScaleToFit);
            GUI.color=Color.white;
            GUI.DrawTexture(logo,title,ScaleMode.ScaleToFit);
            var field=layout.Name;
            float inset=touch?field.height*.7f:50;
            string edited=ui.Field(field,playerName,16,"MageName",inset);
            editingName=ui.Focused("MageName");
            if(edited!=playerName)SetName(edited);
            if(!editingName && playerName.Length==0)
                ui.Plain(new Rect(field.x+inset,field.y,field.width-inset-12,field.height),T("Имя мага","Mage name"),
                    touch?NameTextSize(field):17,Pale,TextAnchor.MiddleLeft);
            float avatar=touch?field.height*.37f:20;
            float offset=touch?(inset-avatar)*.5f:17;
            ui.Stamp(new Rect(field.x+offset,field.center.y-avatar/2,avatar,avatar),Icon.UserRound,Hex("#cfc6fb"));
            var dice=layout.Dice;
            if(!touch)
            {
                ui.Stamp(new Rect(dice.x+10,dice.y+10,21,21),Icon.Dices,Hex("#cfc6fb"));
                ui.Hint(dice,T("Случайное имя","Random name"));
            }
            if(touch ? ui.Button(dice,"",RoundToInt(dice.height*.36f),sound:null,icon:Icon.Dices) : ui.Hit(dice))
            {
                audioFx.Play("click");
                SetName(RandomEntry(english ? titlesEn : titlesRu)+" "+RandomEntry(english ? wordsEn : wordsRu));
            }
            bool invited=!string.IsNullOrEmpty(invitation);
            int titleSize=touch?RoundToInt(layout.Primary.height*.36f):22;
            int buttonSize=touch?RoundToInt(field.height*.32f):18;
            bool wrapCode=invited && touch && layout.Primary.width<titleSize*(invitation.Length+7);
            string inviteLabel=wrapCode ? T("ВОЙТИ В\n","JOIN\n") : T("ВОЙТИ В ","JOIN ");
            if(invited && ui.Button(layout.Primary,inviteLabel+invitation,titleSize,true,icon:Icon.LogIn))
            {
                roomCode=invitation;
                Connect("join");
            }
            string play=invited && layout.Paired?T("Быстрая\nигра","Quick\nPlay"):T("Быстрая игра","Quick Play");
            if(ui.Button(invited?layout.Secondary(0):layout.Primary,play,
                invited?buttonSize:titleSize,!invited,icon:Icon.Play,hint:T("Бой с 9 ботами","Battle 9 bots")))StartRound();
            string create=layout.Paired?T("Создать\nкомнату","Create\nRoom"):T("Создать комнату","Create Room");
            if(ui.Button(layout.Secondary(invited?1:0),create,buttonSize,icon:Icon.Plus))
                Connect("create");
            string join=layout.Paired?T("Войти\nпо коду","Join by\nCode"):T("Войти по коду","Join by Code");
            if(!invited && ui.Button(layout.Secondary(1),join,buttonSize,icon:Icon.LogIn))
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
                var cell=hit;
                if(touch)
                {
                    cell.size=hit.size*.76f;
                    cell.center=hit.center;
                }
                if(skin==i)ui.Frame(new Rect(cell.x-4,cell.y-4,cell.width+8,cell.height+8),Hex("#fff7dc"));
                ui.Fill(Shift(cell,0,2),Ink);
                ui.Fill(cell,Hex(palette[i]));
                ui.Fill(new Rect(cell.x,cell.y,cell.width,3),Hex("#ffffff69"));
                ui.Fill(new Rect(cell.x,cell.yMax-3,cell.width,3),Hex("#16073156"));
                if(skin==i)
                {
                    float side=cell.width*.625f;
                    var mark=new Rect(cell.center.x-side/2,cell.center.y-side/2,side,side);
                    ui.Stamp(Shift(mark,1,2),Icon.Check,Ink);
                    ui.Stamp(mark,Icon.Check);
                }
                ui.Hint(hit,(english ? skinEn : skinRu)[i]);
                if(ui.Hit(hit)){audioFx.Play("click");ChangeSkin(i);}
            }
            if(ui.Button(layout.Customize,T("Кастомизировать","Customize"),touch?buttonSize:16,
                icon:Icon.Sparkles,iconColor:Gold)) OpenCustomization();
            var footer=layout.Footer;
            int size=touch?RoundToInt(Min(26,footer.width*.048f)):14;
            ConnectionStatus(footer,size);
            ui.Plain(footer,"v"+Application.version,size,Hex("#e8dfffde"),TextAnchor.MiddleRight);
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
            var nav=ui.NavigationBounds(true);
            float picksOffset=mobile && !ready ? Min(0,nav.x-232-x) : 0;
            for(int i=0;i<7;i++)
            {
                float dx=picksOffset-216+i*59.6f+(i>=3?12:0)+(i>=4?12:0);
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
            if (mobile && !ready) shift=Max(0,nav.yMax+249-y);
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
            var stepBox=mobile ? Box(-270,-196+shift,540,28) : Box(-270,-188,540,20);
            ui.Plain(Shift(stepBox,0,2),step,Size(mobile?22:15),Ink);
            ui.Plain(stepBox,step,Size(mobile?22:15),Hex("#f4eaff"));
            float cardTop=mobile ? -148+shift : -138;
            float cardHeight=mobile ? 438-shift : 376;
            float gap=mobile ? Max(18,ui.TouchSize/6) : 16.9f;
            float cardWidth=mobile ? Min(555,(W-4*gap)/3) : 281;
            float body=cardWidth-40;
            int caption=Size(mobile?23:15);
            for(int i=0;i<3;i++)
            {
                Card card=Cards.Get(room.choices[i]);
                Color color=Hex(card.color);
                float left=(i-1)*(cardWidth+gap)-cardWidth*.5f;
                float art=left+cardWidth*.5f-65;
                var bounds=Box(left,cardTop,cardWidth,cardHeight);
                bool over=GUI.enabled && bounds.Contains(ui.Pointer);
                float top=cardTop+(over?(GameInput.Holding?2:-6):0);
                ui.Choice(Box(left,top,cardWidth,cardHeight),over?color:Color.Lerp(Hex("#231838"),color,.72f));
                ui.Plain(Box(left+20,top+14,body,22),T(card.typeRu,card.typeEn).ToUpperInvariant(),Size(mobile?21:13),color);
                Color backdrop=Color.Lerp(Hex("#282044"),color,.18f);
                for(int j=0;j<10;j++)
                {
                    float inset=Min(4,4-j>0?4-j:Max(0,j-5))*13;
                    var strip=Box(art+inset,top+42+13*j,130-2*inset,13);
                    ui.Fill(strip,j<2?Color.Lerp(backdrop,Color.white,.13f):j>=8?Color.Lerp(backdrop,Ink,.26f):backdrop);
                }
                ui.Art(Box(art,top+(over?40:42),130,130),card.id);
                string title=T(card.nameRu,card.nameEn);
                int size=Size(mobile?28:17);
                while(size>16 && ui.TextWidth(title,size)>body*unit)size--;
                ui.Label(Box(left+20,top+182,body,30),title,size,Color.white);
                var description=Box(left+20,top+216,body,cardHeight-271);
                string text=T(card.descRu,card.descEn);
                int font=Size(mobile ? RoundToInt(Clamp(body/15,20,26)) : 16);
                const float leading=1.27f;
                while (mobile && font>17 && ui.Paragraph(description,text,font,Cream,measure:true)*font*leading>description.height)
                    font--;
                ui.Paragraph(description,text,font,Hex("#f2ecff"),center:true,line:mobile?leading:1.46f);
                ui.Stamp(Box(left+20,top+cardHeight-41,18,18),card.cd>0?Icon.Timer:Icon.Sparkles,color);
                ui.Plain(Box(left+44,top+cardHeight-47,170,30),card.cd>0?Seconds(card.cd):T("Постоянно","Permanent"),
                    caption,color,TextAnchor.MiddleLeft);
                if(!mobile)ui.Keycap(Box(left+231,top+330,30,28),(i+1).ToString(),Size(15));
                if(ui.Hit(bounds)){UiPick(i);return;}
            }
            float remaining=(float)Remaining;
            float timer=cardTop+cardHeight+(mobile?16:35);
            ui.Stamp(Box(-140,timer+5,20,20),Icon.Timer,Cream);
            ui.Plain(mobile ? Box(-119,timer,50,30) : Box(-115,timer,43,30),Seconds(CeilToInt(remaining)),Size(mobile?21:15));
            ui.Fill(Box(-68,timer+8,210,15),Ink);
            float progress=206*Clamp01(remaining/20);
            ui.Fill(Box(-66,timer+10,progress,10),Hex("#ee7a29"));
            ui.Fill(Box(-66,timer+10,progress,7),Hex("#ffbf3b"));
            ui.Fill(Box(-66,timer+10,progress,3),Hex("#ffeb8e"));
        }

        Rect Results()
        {
            bool mobile=ShowTouchHud;
            var touch=mobile ? new TouchResultsLayout(W,H,ui.TouchSize) : default;
            float height=263.28f+34.6625f*scores.Length;
            var panel=mobile ? touch.Scores : new Rect((W-562)/2,(H-height)*.5f+21.6f,562,height);
            var titleArea=mobile ? touch.Summary : new Rect(panel.x,panel.y,panel.width,126);
            float width=mobile ? panel.width-40 : 501;
            float row=mobile ? Min(66,(panel.height-32)/(scores.Length+1)) : 34.6625f;
            int buttonSize=mobile ? ui.TouchFont(30,14) : 16;
            string leave=T("Главное меню","Main menu");
            var back=mobile ? touch.Back : new Rect(panel.x+30.5f,panel.yMax-81,ui.TextWidth(leave,16)+57,49);
            var action=mobile ? touch.Action : new Rect(back.x+300.6f,back.y,200.4f,49);
            float x=panel.center.x-width*.5f,y=mobile ? titleArea.center.y-88 : titleArea.y;
            ui.Fill(new Rect(0,0,W,H),Hex("#10092998"));
            ui.Panel(panel);
            if (mobile) ui.Panel(titleArea);
            var winner = frame.winner;
            bool won = winner.id == Me.id || (Me.team != 0 && winner.team == Me.team);
            bool draw = winner.team == 0 && string.IsNullOrEmpty(winner.id);
            string name = winner.team == 1 ? T("Синие","Blue") : winner.team == 2 ? T("Красные","Red") :
                draw ? T("Никто не выжил","No survivors") : PlayerName(Array.Find(scores,p=>p.id==winner.id));
            string title=draw?T("Ничья","Draw"):won?T("Победа!","Victory!"):T("Бой окончен","Battle over");
            int titleSize=mobile ? 40 : 34;
            while (titleSize>20 && ui.TextWidth(title,titleSize)>titleArea.width-80) titleSize--;
            float textWidth=ui.TextWidth(title,titleSize);
            var heading=new Rect(titleArea.center.x-textWidth*.5f+24,y+28,textWidth,41.5f);
            var warm=Hex("#ffda64");
            ui.Stamp(new Rect(heading.x-48,y+31,36,36),Icon.Trophy,warm);
            ui.Label(Shift(heading,0,4),title,titleSize,Hex("#241030"));
            ui.Label(Shift(heading,0,2),title,titleSize,Hex("#864732"));
            ui.Label(heading,title,titleSize,warm);
            string summary = draw ? name : winner.team != 0 ?
                T("Победила команда «"+name+"»","The "+name+" team wins!") :
                T("Последний маг — ","Last mage standing — ")+name;
            var line=mobile ? new Rect(titleArea.x+18,y+82,titleArea.width-36,76) : new Rect(x,y+85.7f,width,25);
            ui.Plain(line,summary+"    ·    "+Timer(frame.time),mobile ? 25 : 16,DialogText);

            float top=mobile ? panel.center.y-row*(scores.Length+1)*.5f : y+126.6f;
            float column=width/501;
            int font=mobile ? RoundToInt(Clamp(width/30,21,28)) : 15;
            void Stats(string kills,string hp,Color color)
            {
                ui.Plain(new Rect(x+292*column,top,86*column,row),kills,font,color);
                ui.Plain(new Rect(x+389*column,top,100*column,row),hp,font,color);
            }
            ui.Plain(new Rect(x+12,top,265*column,row),T("Маг","Mage"),font,Pale,TextAnchor.MiddleLeft);
            Stats(T("Выбито","KOs"),T("Здоровье","Health"),Pale);
            for (int i=0;i<scores.Length;i++)
            {
                top+=row;
                var p=scores[i];
                if(p==Me || i%2==0)
                    ui.Bevel(new Rect(x,top,width,row),3,Hex(p==Me?"#604095":"#1612358a"));
                Color tint=p.team==1?Hex("#72dbff"):p.team==2?Hex("#ff7c91"):Color.white;
                float icon=font+1;
                ui.Stamp(new Rect(x+12,top+(row-icon)*.5f,icon,icon),p.alive?Icon.Crown:Icon.Skull,tint);
                string mage=PlayerName(p)+(p==Me?T(" · Вы"," · You"):"");
                float nameWidth=280*column-22-icon;
                while(mage.Length>2 && ui.TextWidth(mage,font,false)>nameWidth)
                    mage=mage.Substring(0,mage.Length-2)+"…";
                ui.Plain(new Rect(x+22+icon,top+3,nameWidth+1,row-6),mage,font,tint,TextAnchor.MiddleLeft);
                Stats(p.kills.ToString(),p.hp.ToString(),Cream);
            }
            if(ui.Button(back,leave,buttonSize,sound:"back",icon:Icon.LogOut))
                ExitRoom();
            else if(online==null)
            {
                if(ui.Button(action,T("Ещё бой","Play again"),buttonSize,true,icon:Icon.RotateCw))StartRound();
            }
            else if(!online.IsHost)ui.Plain(action,T("Ждём хоста…","Waiting for the host…"),buttonSize,Pale,TextAnchor.MiddleRight);
            else if(ui.Button(action,T("В комнату","Back to room"),buttonSize,true,icon:Icon.Users) && !online.Busy)online.Lobby();
            return panel;
        }
    }
}
