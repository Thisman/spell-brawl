using System;
using UnityEngine;
using UnityEngine.Networking;
using static SpellBrawl.LocalUi;

namespace SpellBrawl
{
    // Keep the roster on the left and management on the right, so a full
    // ten-player room never pushes the host's actions below a short screen.
    internal readonly struct TouchLobbyLayout
    {
        public readonly Rect Panel, Title, Share, Code, Fill, Direct, Leave, Start;
        readonly float gap, top, seatStep;

        public TouchLobbyLayout(float width,float height,float touchSize,bool teams,bool direct)
        {
            float size = Mathf.Max(82,touchSize);
            gap = Mathf.Min(size/6,(height-30-5*size)/6);
            float pad = Mathf.Min(22,(height-30-5*size-4*gap)/2);
            Panel = new Rect(12,12+size+gap,width-24,height-30-size-gap);
            float left = Panel.x+pad, y = Panel.y+pad;
            float column = ((Panel.width-2*pad-2*gap)*.53f-gap)*.5f;
            Title = new Rect(left,12,310,size);
            Share = new Rect(left,y,column,size);
            Code = new Rect(Share.xMax+gap,y,column,size);
            top = Share.yMax+gap+(teams ? size+gap : 0);
            float bottom = Panel.yMax-pad;
            seatStep = (bottom-top+6)/5;
            float right = Code.xMax+2*gap, available = Panel.xMax-pad-right;
            Leave = new Rect(right,bottom-size,(available-gap)*.38f,size);
            Start = new Rect(Leave.xMax+gap,Leave.y,available-Leave.width-gap,size);
            float options = Leave.y-Share.yMax-(direct ? 3 : 2)*gap;
            float fillHeight = direct ? Mathf.Max(size,options*.42f) : size;
            Fill = new Rect(right,Share.yMax+gap+(direct ? 0 : (options-size)*.5f),available,fillHeight);
            Direct = new Rect(right,Fill.yMax+gap,available,direct ? options-Fill.height : 0);
        }

        public Rect Mode(int index) => new Rect(index==0 ? Leave.x : Leave.x+Start.width+gap,
            Share.y,index==0 ? Start.width : Leave.width,Share.height);
        public Rect Team(int index) => new Rect(index==0 ? Share.x : Code.x,Share.yMax+gap,Share.width,Share.height);
        public Rect Seat(int column,int row) =>
            new Rect(column==0 ? Share.x : Code.x,top+row*seatStep,Share.width,seatStep-6);
    }

    // Server rooms share all in-match controls and visuals with quick play.
    public sealed partial class LocalGame
    {
        enum Popup { None, Join, Server, Exit, Copy }
        Popup popup;
        RoomClient online;
        SoloRoom Room => online?.Room ?? session?.Room;
        double Remaining => online != null ? online.Remaining(Now) : session.Remaining(Now);
        string invitation = "";
        string roomCode = "", server = "", lastPhase, notice;
        double noticeUntil;
        int previousPlayers;
        bool leaving;

        UnityWebRequest check;
        double nextCheck, checkStart;
        int? ping;
        Texture2D vacantBorder;

        void OnDisable()
        {
            EndInvitationCopy();
            if (vacantBorder) Destroy(vacantBorder);
            vacantBorder = null;
        }

        void CheckConnection()
        {
            if (Room != null || Application.isBatchMode || RelayPlay.Enabled) return;
            if (check != null)
            {
                if (!check.isDone) return;
                ping = check.result == UnityWebRequest.Result.Success && check.downloadHandler.text.Contains("\"online\"") ?
                    Mathf.RoundToInt((float)((Now-checkStart)*1000)) : -1;
                check.Dispose();
                check = null;
            }
            if (Now < nextCheck || !Application.isFocused) return;
            nextCheck = Now+15;
            checkStart = Now;
            try
            {
                check = UnityWebRequest.Post(RoomClient.Endpoint,"{\"t\":\"ping\"}","application/json");
                check.timeout = 6;
                check.SendWebRequest();
            }
            catch (Exception)
            {
                check?.Dispose();
                check = null;
                ping = -1;
            }
        }

        void ConnectionStatus(Rect footer,int size)
        {
            bool relay = RelayPlay.Enabled;
            bool active = !relay && ping >= 0;
            float y = footer.center.y, side = size*.64f;
            var dot = new Rect(footer.x,y-side*.5f,side,side);
            ui.Fill(new Rect(dot.x,dot.y+2,side,side),Hex("#241637"));
            ui.Fill(dot,relay ? Hex("#bc9de9") : active ? Hex("#72fa9d") : Hex("#ffbb40"));
            ui.Fill(new Rect(dot.x,dot.y,side,2),Hex("#ffffff55"));
            void Text(float x,string label,Color color)
            {
                var box = new Rect(x,y-size*.65f,footer.xMax-x,size*1.3f);
                box.y+=2;
                ui.Plain(box,label,size,Hex("#140929"),TextAnchor.MiddleLeft);
                box.y-=2;
                ui.Plain(box,label,size,color,TextAnchor.MiddleLeft);
            }
            string status = relay ? "Unity Relay" : !ping.HasValue ? T("Подключение","Connecting") :
                active ? T("В сети","Online") : T("Без сети","Offline");
            float left = dot.xMax+size*.66f;
            Text(left,status,Hex("#e9e3ff"));
            if (!active) return;
            float separator = left+ui.TextWidth(status,size,false)+size;
            ui.Fill(new Rect(separator,y-size*.65f,1,size*1.3f),Hex("#ffffff55"));
            Text(separator+size+1,ping+T(" мс"," ms"),Hex("#d4c7f5"));
        }

        void Submit(MatchInput command)
        {
            if (online != null) online.Input(command);
            else session.Input(command);
        }

        void Connect(string action)
        {
            if (action == "resume" && !RoomClient.CanResume) return;
            if (action != "resume" && string.IsNullOrWhiteSpace(playerName))
            {
                popup = Popup.None;
                Report(T("Введите имя мага", "Enter your mage’s name"));
                return;
            }
            if (action == "join" && !(RelayPlay.Enabled ? RelayPlay.IsCode(roomCode) : roomCode.Length==5))
            {
                ui.Focus("RoomField");
                Report(RelayPlay.Enabled
                    ? T("Код Unity Relay содержит от 6 до 12 латинских букв или цифр.",
                        "A Unity Relay code contains 6 to 12 letters or digits.")
                    : T("В коде должно быть 5 символов", "The code must be 5 characters long"));
                return;
            }
            Home();
            Store();
            online = new RoomClient();
            online.RoomChanged += RoomChanged;
            online.Confirmed += ReportFrame;
            online.Frame += Receive;
            online.Left += Home;
            online.Error += NetworkError;
            if (action == "resume") online.Resume();
            else if (action == "join") online.Join(roomCode, playerName.Trim(), skin, outfit);
            else online.Create(playerName.Trim(), skin, outfit, "ffa");
        }

        void RoomChanged(SoloRoom room)
        {
            ReportRoom(room);
            // The host may start the next draft between two results polls.
            if (room.phase is "lobby" or "draft" && frame != null) ResetView();
            if (lastPhase != room.phase)
            {
                popup = Popup.None;
                overlay = false;
                MouseMode();
            }
            if (room.phase == "lobby")
            {
                if (room.players.Length > previousPlayers) audioFx.Play("join");
            }
            previousPlayers = room.players.Length;
            lastPhase = room.phase;
        }

        void ExitRoom()
        {
            if (scores != null) Leave();
            else popup = Popup.Exit;
        }

        void Leave()
        {
            if (online == null) { Home(); return; }
            if (leaving) return;
            leaving = true;
            popup = Popup.None;
            MouseMode();
            // The client must continue polling until the server confirms.
            online.Leave();
        }

        void Report(string message)
        {
            notice = message;
            noticeUntil = Now + 3.2;
        }

        void NetworkError(string key, string message)
        {
            leaving = false;
            if (!english && key!="error.relay" && key!="error.relayCode" && !string.IsNullOrWhiteSpace(message))
            {
                Report(message);
                return;
            }
            Report(key switch
            {
                "error.relay" => T("Не удалось подключиться к Unity Relay. Попробуйте ещё раз.",
                    "Could not connect to Unity Relay. Please try again."),
                "error.relayCode" => T("Код Unity Relay недействителен. Уточните код у хоста.",
                    "This Unity Relay code is invalid or expired. Check with the host."),
                "error.expired" or "error.rejoin" or "error.roomClosed" =>
                    T("Комната закрыта или время входа истекло.", "The room has closed or your session has expired."),
                "error.roomCode" or "error.roomMissing" => T("Комната не найдена. Проверьте код.", "Room not found. Check the code."),
                "error.battleStarted" => T("Бой уже начался. Дождитесь следующего раунда.", "The battle has started. Wait for the next round."),
                "error.roomFull" => T("В комнате уже 10 игроков", "The room already has 10 players."),
                "error.teamFull" => T("Команда уже полная", "That team is full."),
                "error.needPlayers" => T("Нужен ещё хотя бы один игрок. Можно добавить ботов.", "You need at least one more player. You can add bots."),
                "error.teamsIncomplete" => T("Для 5 на 5 нужно 10 игроков. Можно добавить ботов.", "5v5 requires ten players. You can add bots."),
                "error.hostOnly" => T("Управлять комнатой может только хост", "Only the host can manage the room."),
                "error.pick" => T("Выберите одну из текущих карт", "Choose one of the cards on offer."),
                "error.nameRequired" => T("Введите имя мага", "Enter your mage’s name."),
                "error.roundStarted" => T("Раунд уже начался", "The round has already started."),
                _ => T("Сервер недоступен. Проверьте адрес сервера.", "Server unavailable. Check the server address.")
            });
        }

        internal static Rect NoticeAbove(float width, Rect panel)
        {
            // Leave room for two lines and keep clear of the top-right controls.
            float center = panel.center.x;
            float h = Mathf.Min(46,panel.y-8);
            float top = panel.y-h-6;
            float right = width-(top<80 ? 262 : 16);
            float half = Mathf.Min(345,Mathf.Min(center-16,right-center));
            return new Rect(center-half,top,2*half,h);
        }

        string RoomMessage => leaving ? T("Выход из комнаты…", "Leaving room…") :
            notice != null && Now < noticeUntil ? notice :
            online?.Reconnecting == true ? T("Восстанавливаем соединение…", "Reconnecting…") : null;

        void RoomMessages(Rect panel)
        {
            string text = RoomMessage;
            if (string.IsNullOrEmpty(text)) return;
            // The draft and the battle have no enclosing panel.
            if (panel == default)
                panel = new Rect(0,frame == null ? 41 : Me.alive ? (ShowTouchHud ? 150 : 128) : 174,W,0);
            var rect = NoticeAbove(W,panel);
            int size = 16;
            if (ShowTouchHud && (popup!=Popup.None || Room?.phase=="lobby" || Room==null))
            {
                var nav = ui.NavigationBounds(Room!=null);
                // The title gives way to messages. Never cover navigation or an action.
                float right = popup==Popup.None ? nav.x : ui.LanguageRect(Room!=null).x;
                rect = new Rect(16,2,right-32,Mathf.Max(48,panel.y-6));
                size = Mathf.Min(ui.TouchFont(25,12),Mathf.FloorToInt(rect.height/2.5f));
                while (size>16 && ui.Paragraph(rect,text,size,Cream,line:1.2f,measure:true)*size*1.2f>rect.height) size--;
            }
            else if (ShowTouchHud && ui.TextWidth(text,20,false)<=rect.width) size=20;
            ui.Plain(Shift(rect,0,2),text,size,Ink);
            ui.Plain(rect,text,size,Cream);
        }

        Rect Connecting()
        {
            ui.Fill(new Rect(0,0,W,H),shade);
            if (RoomMessage == null)
                ui.Label(new Rect(W*.5f-250,H*.5f-60,500,56),T("Подключение…", "Connecting…"),ShowTouchHud ? 36 : 26,Gold);
            var cancel = ShowTouchHud ? new Rect(W*.5f-210,H*.5f+20,420,Mathf.Max(ui.TouchSize,96)) :
                new Rect(W*.5f-120,H*.5f+20,240,54);
            if (ui.Button(cancel,T("Отменить", "Cancel"),ShowTouchHud ? 27 : 18,sound:"back")) Home();
            return cancel;
        }

        void Dialog(out Rect panel)
        {
            bool join = popup == Popup.Join, edit = popup == Popup.Server, copy = popup == Popup.Copy;
            float w = join && !RelayPlay.Enabled ? 386 : 514;
            float h = join ? 313 : edit ? 292 : copy ? 222 : 246;
            bool mobile = ShowTouchHud;
            var touch = mobile ? new TouchDialogLayout(W,H,ui.TouchSize,join || edit) : default;
            panel = mobile ? touch.Panel : ModalRect(w,h);
            string heading = join ? T("Войти по коду","Join by Code") : edit ? T("Сервер игры", "Game server") :
                copy ? (copyLink ? T("Ссылка на комнату","Room Link") : T("Код комнаты","Room code")) :
                T("Покинуть комнату?", "Leave the room?");
            if (!DialogFrame(panel,heading,touch)) return;
            var description = mobile ? touch.Body : new Rect(panel.x+31,panel.y+88.75f,w-62,25);
            float left = description.x, top = description.y, width = description.width;
            float control = mobile ? touch.Field.height : 49, gap = mobile ? touch.Gap : 22;
            int bodySize = mobile ? ui.TouchFont(25,12) : 16;
            if (focusField)
            {
                if (join || edit) ui.Focus("RoomField");
                focusField = false;
            }
            Color body = DialogText;
            if (join)
            {
                ui.Plain(description,T("Введите код комнаты от хоста","Enter the room code from the host"),bodySize,body);
                roomCode = ui.Field(mobile ? touch.Field : new Rect(left,top+43.5f,width,75),roomCode,
                    RelayPlay.Enabled ? 12 : 5,"RoomField",code:true);
                if (ui.Button(mobile ? touch.Action : new Rect(left,top+137,width,55),
                    T("Войти","Join"),mobile ? ui.TouchFont(28,14) : 18,true) || GameInput.Enter)
                    Connect("join");
                return;
            }
            if (copy)
            {
                ManualCopyField(new Rect(left,top,width,control));
                string hint = mobile ? T("Зажмите текст и выберите «Скопировать».", "Touch and hold the text, then tap Copy.") :
                    T("Для копирования нажмите Ctrl+C или Cmd+C.", "Press Ctrl+C or Cmd+C to copy.");
                ui.Plain(new Rect(left,top+control+gap,width,bodySize*2.7f),hint,bodySize,body,TextAnchor.MiddleLeft);
                return;
            }
            if (edit)
            {
                ui.Plain(description,T("Адрес сайта с сервером игры", "Website hosting the room server"),bodySize,body);
                server = ui.Field(mobile ? touch.Field : new Rect(left,top+40,width,49),server,200,"RoomField");
            }
            else
            {
                string message = online?.IsHost==true && RelayPlay.Enabled ?
                    T("Вы хост. Если вы выйдете, комната закроется для всех.", "You are the host. Leaving will close the room for everyone.") :
                    Room.phase == "lobby" ?
                    T("Вернуться можно будет по коду, пока остальные в комнате.", "You can rejoin with the code as long as someone is still in the room.") :
                    T("Вернуться в этот бой после выхода не получится.", "You won’t be able to rejoin this battle.");
                ui.Paragraph(description,message,bodySize,body,line:mobile ? 1.35f : 1.55f);
            }
            float bottom = mobile ? touch.Action.y : panel.yMax-81;
            float half = (width-gap)*.5f;
            if (ui.Button(new Rect(left,bottom,mobile ? half : 144,control),
                edit ? T("Отменить","Cancel") : T("Остаться","Stay"),bodySize,sound:"back"))
            {
                popup = Popup.None;
                return;
            }
            float confirmWidth = mobile ? half : width*.4f;
            if (!ui.Button(new Rect(left+width-confirmWidth,bottom,confirmWidth,control),edit ? T("Сохранить","Save") : T("Выйти","Leave"),
                bodySize,true,sound:edit ? "click" : "back",icon:edit ? (Icon?)null : Icon.LogOut) && !GameInput.Enter) return;
            if (!edit) { Leave(); return; }
            if (!Uri.TryCreate(server.Trim(), UriKind.Absolute, out var address) ||
                !(address.Scheme == "https" || address.Scheme == "http" && address.IsLoopback) ||
                address.UserInfo.Length != 0 || address.Query.Length != 0 || address.Fragment.Length != 0)
            {
                Report(T("Укажите HTTPS или адрес локального сервера.", "Use HTTPS or a local server address."));
                return;
            }
            RoomClient.Endpoint = address.AbsoluteUri.TrimEnd('/');
            check?.Dispose();
            check = null;
            ping = null;
            nextCheck = 0;
            PlayerPrefs.Save();
            popup = Popup.None;
        }

        bool RoomToggle(Rect r, bool value, string label, bool enabled,string detail=null)
        {
            float y = r.center.y-(ShowTouchHud && detail!=null ? 28 : 0);
            if (enabled && GUI.enabled && r.Contains(ui.Pointer)) y += GameInput.Holding ? 2 : -2;
            ui.SwitchTrack(r.x,y,value,ShowTouchHud ? 1.65f : .91f);
            float inset = ShowTouchHud ? 88 : 53;
            float h = ShowTouchHud ? (detail==null ? r.height : 60) : 22;
            int font = ShowTouchHud ? ui.TouchFont(24,12) : 16;
            if (detail!=null)
                while (font>16 && ui.TextWidth(label,font,false)>r.width-inset) font--;
            ui.Plain(new Rect(r.x+inset,y-h/2,r.width-inset,h),label,font,Cream,TextAnchor.MiddleLeft);
            if (detail!=null)
            {
                var info = ShowTouchHud ? new Rect(r.x+inset,y+26,r.width-inset,60) : new Rect(r.x+56,r.y+27,574,19);
                ui.Plain(info,detail,ShowTouchHud ? 20 : 15,Hex("#d9cef3"),TextAnchor.MiddleLeft);
            }
            if (!enabled || !ui.Hit(r)) return false;
            audioFx.Play("click");
            return true;
        }

        // Bake one dashed outline for the two columns instead of drawing a
        // separate GUI rectangle for each three-pixel dash on every frame.
        static Texture2D VacantBorder()
        {
            const int w=308, h=48;
            var pixels = new Color32[w*h];
            Color32 color = Hex("#7e6ea866");
            for (int x=3;x<w-3;x++)
                if (x%5<3) pixels[x] = pixels[(h-1)*w+x] = color;
            for (int y=3;y<h-3;y++)
                if (y%5<3) pixels[w*y] = pixels[w*y+w-1] = color;
            var texture = new Texture2D(w,h,TextureFormat.RGBA32,false)
                { filterMode=FilterMode.Point, wrapMode=TextureWrapMode.Clamp };
            texture.SetPixels32(pixels);
            texture.Apply(false,true);
            return texture;
        }

        void RoomSeat(Rect r,Seat player)
        {
            Color yellow = Hex("#ffce4d");
            int font = ShowTouchHud ? ui.TouchFont(21,10) : 16;
            if (player == null)
            {
                ui.Bevel(r,3,Hex("#1a13335c"));
                if (!vacantBorder) vacantBorder = VacantBorder();
                GUI.DrawTexture(r,vacantBorder);
                int icon = ShowTouchHud ? 26 : Room.fill ? 20 : 18;
                ui.Stamp(new Rect(r.x+13,r.center.y-icon*.5f,icon,icon),Room.fill ? Icon.Bot : Icon.Plus,yellow);
                ui.Plain(new Rect(r.x+22+icon,r.y-1,r.width-22-icon,r.height),Room.fill ? T("Бот","Bot") : T("Свободно","Open"),
                    font,Hex("#ada4d4"),TextAnchor.MiddleLeft);
                return;
            }

            bool me = player.id == online.Id;
            ui.Bevel(r,3,Hex(me ? "#604095" : "#1713349c"));
            Color dye = Hex(player.skin switch
            {
                1 => "#3675aa", 2 => "#c44151", 3 => "#25876c", 4 => "#e674aa", 5 => "#414155", _ => "#8953cc"
            });
            var avatar = new Rect(r.x+12,r.center.y-15,30,30);
            ui.Bevel(avatar,3,Color.Lerp(Hex("#221433"),dye,.58f));
            ui.Fill(new Rect(avatar.x+3,avatar.y,24,3),Hex("#ffffff44"));
            ui.Fill(new Rect(avatar.x+3,avatar.y+27,24,3),Hex("#22143344"));
            ui.Gear(new Rect(avatar.x+1,avatar.y+1,28,28),player.skin,0,player.outfit);

            bool host = player.id == Room.host;
            float right = r.xMax-12-(host ? 29 : 0)-(player.online ? 0 : 28);
            float left = r.x+52;
            string name = player.name;
            string you = T("Вы","You");
            int roleFont = ShowTouchHud ? ui.TouchFont(17,9) : 13;
            float roleWidth = me ? ui.TextWidth(you,roleFont,false)+10 : 0;
            float max = right-left-roleWidth;
            if (ui.TextWidth(name,font,false)>max)
            {
                while (name.Length>0 && ui.TextWidth(name+"…",font,false)>max) name=name.Substring(0,name.Length-1);
                name+="…";
            }
            ui.Plain(new Rect(left,r.center.y-16,max,30),name,font,Cream,TextAnchor.MiddleLeft);
            if (me)
                ui.Plain(new Rect(right-roleWidth,r.center.y-13,roleWidth,26),you,roleFont,Hex("#d3c7ef"),TextAnchor.MiddleRight);
            else right=left+ui.TextWidth(name,font,false);
            if (host)
            {
                ui.Stamp(new Rect(right+10,r.center.y-9.5f,19,19),Icon.Crown,yellow);
                right+=29;
            }
            if (!player.online) ui.Stamp(new Rect(right+10,r.center.y-9,18,18),Icon.WifiOff,yellow);
        }

        internal static Rect LobbyPanel(float width, float height, bool teamMode, bool canDirect)
        {
            float h = 617+(teamMode ? 34 : 0)-(canDirect ? 0 : 60);
            float top = Mathf.Min(height-h-6,Mathf.Max(75,(height-h)*.5f+21.6f));
            return new Rect((width-690)*.5f,top,690,h);
        }

        void LobbyHeader(Rect panel,TouchLobbyLayout touch)
        {
            bool mobile = ShowTouchHud;
            float top = panel.y, left = panel.x+30;
            string title = T("Комната","Room");
            var heading = mobile ? touch.Title : new Rect(left,top+35,170,32);
            int font = mobile ? 35 : 26;
            float tagWidth = Room.players.Length==10 ? 79 : 69;
            float tagX = heading.x+ui.TextWidth(title,font)+14;
            var tag = mobile ? new Rect(tagX,heading.center.y-20,110,40) : new Rect(tagX,top+40,tagWidth,27);
            if (!mobile || RoomMessage==null)
            {
                ui.Heading(heading,title,font);
                ui.Fill(new Rect(tag.x,tag.y+2,tag.width,tag.height),Hex("#100929"));
                ui.Fill(tag,Hex("#1a1338"));
                ui.Frame(tag,Hex("#8663ad"),1);
                ui.Label(tag,Room.players.Length+" / 10",mobile ? 21 : 14,Color.white);
            }

            var shareBox = touch.Share;
            var codeHit = touch.Code;
            int codeSize = mobile ? ui.TouchFont(30,14) : 20;
            float shareWidth = english ? 142 : 232;
            float available = mobile ? codeHit.width-54 : left+630-tag.xMax-shareWidth-49;
            while (codeSize>12 && ui.TextWidth(Room.code,codeSize)>available) codeSize--;
            if (!mobile)
            {
                float codeWidth = Mathf.Max(119,ui.TextWidth(Room.code,codeSize)+29);
                codeHit = new Rect(left+630-codeWidth,top+23,codeWidth,52);
                shareBox = new Rect((tag.xMax+codeHit.x-shareWidth)*.5f,top+30,shareWidth,44);
            }
            PrepareInvitationCopy(shareBox,codeHit);
            int shareSize = mobile ? ui.TouchFont(24,12) : 15;
            string shareText = T("Скопировать ссылку","Copy link");
            if (mobile && !english && ui.TextWidth(shareText,shareSize,false)+2*shareSize+12>shareBox.width)
                shareText="Скопировать\nссылку";
            if (ui.Button(shareBox,shareText,shareSize,icon:Icon.Link2,
                compact:true,plain:true,iconColor:Hex("#e6dcff"))) CopyInvitation(true);
            if (mobile) ui.Panel(codeHit,Purple,Hex("#1b1333"));
            var caption = mobile ? new Rect(codeHit.x,codeHit.center.y-codeHit.height*.4f,codeHit.width,codeHit.height*.32f) :
                new Rect(left+475,top+27,155,19);
            ui.Plain(caption,T("Код комнаты","Room code"),mobile ? ui.TouchFont(20,11) : 14,Hex("#d3c7ef"),
                mobile ? TextAnchor.MiddleCenter : TextAnchor.MiddleRight);
            Color warm = Hex("#ffda64");
            ui.Hint(codeHit,T("Скопировать код","Copy code"));
            float icon = mobile ? ui.TouchFont(26,12) : 18;
            float right = mobile ? codeHit.center.x+(ui.TextWidth(Room.code,codeSize)+icon+9)*.5f : codeHit.xMax;
            float center = mobile ? codeHit.center.y+codeHit.height*.15f : codeHit.yMax-13.5f;
            ui.Stamp(new Rect(right-icon,center-icon*.5f,icon,icon),Icon.Copy,warm);
            float codeX = right-icon-9;
            if (mobile || RelayPlay.Enabled)
            {
                ui.Label(new Rect(codeHit.x,center-codeSize*.7f,codeX-codeHit.x,codeSize*1.4f),Room.code,codeSize,warm,TextAnchor.MiddleRight);
            }
            else
            {
                for (int i=Room.code.Length-1;i>=0;i--)
                {
                    string digit = Room.code[i].ToString();
                    float size = ui.TextWidth(digit,20)+2;
                    codeX-=size;
                    ui.Label(new Rect(codeX,center-13.5f,size,27),digit,20,warm,TextAnchor.MiddleLeft);
                }
            }
            if (ui.Hit(codeHit)) { audioFx.Play("click"); CopyInvitation(false); }
        }

        Rect Lobby()
        {
            bool host = online.IsHost, editable = !online.Busy && host;
            bool teamMode = Room.mode == "teams", mobile = ShowTouchHud;
            float teamsHeight = teamMode ? 34 : 0;
            var touch = mobile ? new TouchLobbyLayout(W,H,ui.TouchSize,teamMode,online.CanDirect) : default;
            var panel = mobile ? touch.Panel : LobbyPanel(W,H,teamMode,online.CanDirect);
            float top = panel.y, left = panel.x+30;
            ui.Fill(new Rect(0,0,W,H),Hex("#10092998"));
            ui.Panel(panel);
            LobbyHeader(panel,touch);
            int button = mobile ? ui.TouchFont(24,12) : 16;

            for (int col = 0; col < 2; ++col)
            {
                bool active = col==(teamMode ? 1 : 0);
                string mode = col==0 ? "ffa" : "teams";
                string label = col==0 ? T("Каждый за себя","Free-for-All") : T("5 на 5","5v5");
                if (ui.Button(mobile ? touch.Mode(col) : new Rect(left+320*col,top+91,310,46),
                    label,button,sound:editable ? "click" : null,
                    compact:true,selected:active,icon:col==0 ? Icon.Swords : Icon.Users,
                    iconColor:active ? Hex("#fff3ba") : Cream) && editable && !active) online.Settings(mode,Room.fill);

                int team = col+1;
                float x = left+322*col;
                if (teamMode)
                {
                    bool mine = Array.Exists(Room.players,p=>p.id==online.Id && p.team==team);
                    Color color = Hex(col==0 ? "#7edfff" : "#ff8498");
                    var cell = mobile ? touch.Team(col) : new Rect(x+154,top+148,154,30);
                    var heading = mobile ? new Rect(cell.x,cell.y,cell.width,cell.height*.56f) : new Rect(x,top+152,154,22);
                    ui.Label(heading,col==0 ? T("Синие","Blue") : T("Красные","Red"),
                        mobile ? button : 17,color,mobile ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft);
                    string action = mine ? T("Вы здесь","Your team") : T("Перейти","Switch");
                    int font = mobile ? ui.TouchFont(21,11) : 15;
                    float arrow = mobile ? font : 15;
                    float textWidth = ui.TextWidth(action,font,false);
                    var text = mobile ? new Rect(cell.center.x-(textWidth+(mine ? 0 : arrow+4))*.5f,
                        cell.y+cell.height*.43f,textWidth,cell.height*.5f) : new Rect(cell.x,cell.y,cell.width-(mine ? 0 : 19),cell.height);
                    ui.Plain(text,action,font,Hex(mine ? "#e5ddffb0" : "#e5ddff"),TextAnchor.MiddleRight);
                    if (!mine)
                    {
                        ui.Stamp(new Rect(text.xMax+4,text.center.y-arrow*.5f,arrow,arrow),Icon.ArrowRight,Hex("#e5ddff"));
                        if (!online.Busy && ui.Hit(cell)) { audioFx.Play("click"); online.Team(team); }
                    }
                }
                int row=0,skip=teamMode ? 0 : col*5;
                Rect SeatRect(int index) => mobile ? touch.Seat(col,index) :
                    new Rect(x,top+152.375f+teamsHeight+index*54.25f,308,47.5f);
                foreach(var player in Room.players)
                {
                    if (teamMode && player.team!=team) continue;
                    if (skip>0) { skip--; continue; }
                    if (row==5) break;
                    RoomSeat(SeatRect(row++),player);
                }
                while(row<5) RoomSeat(SeatRect(row++),null);
            }

            float options = top+433+teamsHeight;
            if (RoomToggle(mobile ? touch.Fill : new Rect(left,options,630,22),Room.fill,
                T("Заполнить свободные места ботами","Fill empty slots with bots"),editable))
                online.Settings(Room.mode,!Room.fill);
            if (online.CanDirect)
            {
                if (RoomToggle(mobile ? touch.Direct : new Rect(left,options+36,630,22),online.Direct,
                    T("Быстрая передача команд","Fast input relay"),!online.Busy,
                    T("Быстрый обмен командами. Играйте с теми, кому доверяете.",
                      "Send inputs faster. Only play with people you trust."))) online.SetDirect(!online.Direct);
            }
            float bottom = panel.yMax-81;
            if (ui.Button(mobile ? touch.Leave : new Rect(left,bottom,123,49),T("Выйти","Leave"),
                button,sound:"back",icon:Icon.LogOut)) ExitRoom();
            if (host)
            {
                if (ui.Button(mobile ? touch.Start : new Rect(left+378,bottom,252,49),T("Начать бой","Start battle"),
                    button,true,icon:Icon.Swords)
                    && editable) online.Start();
            }
            else ui.Plain(mobile ? touch.Start : new Rect(left+140,bottom,490,49),T("Ждём старта от хоста…","Waiting for the host to start…"),
                mobile ? 23 : 16,Hex("#d3c7ef"),TextAnchor.MiddleRight);
            return panel;
        }
    }
}
