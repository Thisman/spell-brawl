using System;
using UnityEngine;
using UnityEngine.Networking;
using static SpellBrawl.LocalUi;

namespace SpellBrawl
{
    // Server rooms share all in-match controls and visuals with quick play.
    public sealed partial class LocalGame
    {
        enum Popup { None, Join, Server, Exit, Link }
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
        string copied;
        Texture2D vacantBorder;

        void OnDisable()
        {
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

        void ConnectionStatus()
        {
            bool relay = RelayPlay.Enabled;
            bool active = !relay && ping >= 0;
            const float gap = 32;
            const int size = 14;
            float y = H-gap-size*.65f, side = size*.64f;
            var dot = new Rect(gap,y-side*.5f,side,side);
            ui.Fill(new Rect(dot.x,dot.y+2,side,side),Hex("#241637"));
            ui.Fill(dot,relay ? Hex("#bc9de9") : active ? Hex("#72fa9d") : Hex("#ffbb40"));
            ui.Fill(new Rect(dot.x,dot.y,side,2),Hex("#ffffff55"));
            void Text(float x,string label,Color color)
            {
                var box = new Rect(x,y-size*.65f,210,size*1.3f);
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

        void CopyInvitation(bool link)
        {
            copied = link ? RoomClient.InviteUrl(Room.code) : Room.code;
            GUIUtility.systemCopyBuffer = copied;
            // Web browsers can deny programmatic clipboard writes. Leave a
            // selectable copy visible so Ctrl/Cmd+C always remains available.
            if (link && Application.platform == RuntimePlatform.WebGLPlayer)
            {
                popup = Popup.Link;
                focusField = true;
            }
            else Report(link ? T("Ссылка на комнату скопирована","Room link copied") :
                Application.platform == RuntimePlatform.WebGLPlayer ? T("Код комнаты — ","Room code — ")+copied :
                T("Код скопирован","Code copied"));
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
            int size = ShowTouchHud && ui.TextWidth(text,20,false)<=rect.width ? 20 : 16;
            ui.Plain(Shift(rect,0,2),text,size,Ink);
            ui.Plain(rect,text,size,Cream);
        }

        Rect Connecting()
        {
            ui.Fill(new Rect(0,0,W,H),shade);
            if (RoomMessage == null)
                ui.Label(new Rect(W*.5f-250,H*.5f-60,500,56),T("Подключение…", "Connecting…"),26,Gold);
            var cancel = new Rect(W*.5f-120,H*.5f+20,240,54);
            if (ui.Button(cancel,T("Отменить", "Cancel"), sound:"back")) Home();
            return cancel;
        }

        void Dialog(out Rect panel)
        {
            bool join = popup == Popup.Join, edit = popup == Popup.Server, link = popup == Popup.Link;
            float w = join && !RelayPlay.Enabled ? 386 : 514;
            float h = join ? 313 : edit ? 292 : link ? 222 : 246;
            panel = ModalRect(w,h);
            string heading = join ? T("Войти по коду","Join by Code") : edit ? T("Сервер игры", "Game server") :
                link ? T("Ссылка на комнату","Room Link") : T("Покинуть комнату?", "Leave the room?");
            if (!DialogFrame(panel,heading)) return;
            float left = panel.x+31, top = panel.y+88.75f, width = w-62;
            if (focusField)
            {
                if (join || edit || link) ui.Focus("RoomField",link);
                focusField = false;
            }
            Color body = DialogText;
            if (join)
            {
                ui.Plain(new Rect(left,top-1,width,25),T("Введите код комнаты от хоста","Enter the room code from the host"),16,body);
                roomCode = ui.Field(new Rect(left,top+43.5f,width,75),roomCode,
                    RelayPlay.Enabled ? 12 : 5,"RoomField",code:true);
                if (ui.Button(new Rect(left,top+137,width,55),T("Войти","Join"),18,true) || GameInput.Enter)
                    Connect("join");
                return;
            }
            if (link)
            {
                ui.Field(new Rect(left,top,width,49),copied,2048,"RoomField");
                ui.Plain(new Rect(left,top+71,width,25),T("Скопируйте ссылку и отправьте друзьям.",
                    "Copy this link and send it to your friends."),16,body,TextAnchor.MiddleLeft);
                return;
            }
            if (edit)
            {
                ui.Plain(new Rect(left,top,width,25),T("Адрес сайта с сервером игры", "Website hosting the room server"),16,body);
                server = ui.Field(new Rect(left,top+40,width,49),server,200,"RoomField");
            }
            else
            {
                string message = online?.IsHost==true && RelayPlay.Enabled ?
                    T("Вы хост. Если вы выйдете, комната закроется для всех.", "You are the host. Leaving will close the room for everyone.") :
                    Room.phase == "lobby" ?
                    T("Вернуться можно будет по коду, пока остальные в комнате.", "You can rejoin with the code as long as someone is still in the room.") :
                    T("Вернуться в этот бой после выхода не получится.", "You won’t be able to rejoin this battle.");
                ui.Paragraph(new Rect(left,top,width,50),message,16,body,line:1.55f);
            }
            float bottom = panel.yMax-81;
            if (ui.Button(new Rect(left,bottom,144,49),edit ? T("Отменить","Cancel") : T("Остаться","Stay"),16,sound:"back"))
            {
                popup = Popup.None;
                return;
            }
            if (!ui.Button(new Rect(left+width*.6f,bottom,width*.4f,49),edit ? T("Сохранить","Save") : T("Выйти","Leave"),
                16,true,sound:edit ? "click" : "back",icon:edit ? (Icon?)null : Icon.LogOut) && !GameInput.Enter) return;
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

        bool RoomToggle(Rect r, bool value, string label, bool enabled)
        {
            float y = r.y;
            if (ShowTouchHud) { r.y-=7; r.height+=14; }
            if (enabled && GUI.enabled && r.Contains(ui.Pointer)) y += GameInput.Holding ? 2 : -2;
            ui.Bevel(new Rect(r.x,y,40,22),2,Hex(value ? "#bc91ed" : "#9187be"));
            ui.Fill(new Rect(r.x+2,y+2,36,18),Hex(value ? "#8650c5" : "#160f31"));
            float x = r.x+(value ? 21 : 3);
            ui.Fill(new Rect(x,y+3,16,16),Hex(value ? "#ffda61" : "#e8ddff"));
            ui.Fill(new Rect(x,y+3,16,2),Hex(value ? "#fff3ae" : "#ffffff"));
            ui.Fill(new Rect(x,y+16,16,3),Hex(value ? "#dd7323" : "#baa6de"));
            ui.Plain(new Rect(r.x+53,y-1,r.width-53,22),label,ShowTouchHud ? 18 : 16,Cream,TextAnchor.MiddleLeft);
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
            if (player == null)
            {
                ui.Bevel(r,3,Hex("#1a13335c"));
                if (!vacantBorder) vacantBorder = VacantBorder();
                GUI.DrawTexture(r,vacantBorder);
                int icon = Room.fill ? 20 : 18;
                ui.Stamp(new Rect(r.x+13,r.center.y-icon*.5f,icon,icon),Room.fill ? Icon.Bot : Icon.Plus,yellow);
                ui.Plain(new Rect(r.x+22+icon,r.y-1,220,r.height),Room.fill ? T("Бот","Bot") : T("Свободно","Open"),
                    16,Hex("#ada4d4"),TextAnchor.MiddleLeft);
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
            float roleWidth = me ? ui.TextWidth(you,13,false)+10 : 0;
            float max = right-left-roleWidth;
            if (ui.TextWidth(name,16,false)>max)
            {
                while (name.Length>0 && ui.TextWidth(name+"…",16,false)>max) name=name.Substring(0,name.Length-1);
                name+="…";
            }
            ui.Plain(new Rect(left,r.center.y-13,max,24),name,16,Cream,TextAnchor.MiddleLeft);
            if (me)
                ui.Plain(new Rect(right-roleWidth,r.center.y-10,roleWidth,20),you,13,Hex("#d3c7ef"),TextAnchor.MiddleRight);
            else right=left+ui.TextWidth(name,16,false);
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

        Rect Lobby()
        {
            bool host = online.IsHost, editable = !online.Busy && host;
            bool teamMode = Room.mode == "teams";
            float teamsHeight = teamMode ? 34 : 0;
            var panel = LobbyPanel(W,H,teamMode,online.CanDirect);
            float top = panel.y, left = panel.x+30;
            ui.Fill(new Rect(0,0,W,H),Hex("#10092998"));
            ui.Panel(panel);
            string title = T("Комната","Room");
            ui.Heading(new Rect(left,top+35,170,32),title,26);
            string count = Room.players.Length+" / 10";
            float tagWidth = Room.players.Length==10 ? 79 : 69;
            var tag = new Rect(left+ui.TextWidth(title,26)+14,top+40,tagWidth,27);
            ui.Fill(new Rect(tag.x,tag.y+2,tag.width,tag.height),Hex("#100929"));
            ui.Fill(tag,Hex("#1a1338"));
            ui.Frame(tag,Hex("#8663ad"),1);
            ui.Label(tag,count,14,Color.white);

            string share = T("Скопировать ссылку","Copy link");
            float shareWidth = english ? 142 : 232;
            float codeWidth = 119;
            int codeSize = 20;
            bool relay = RelayPlay.Enabled;
            if (relay)
            {
                float available = left+630-tag.xMax-shareWidth-20;
                while (codeSize>12 && ui.TextWidth(Room.code,codeSize)+29>available) codeSize--;
                codeWidth = Mathf.Max(codeWidth,ui.TextWidth(Room.code,codeSize)+29);
            }
            var codeBox = new Rect(left+630-codeWidth,top+48,codeWidth,27);
            float shareLeft = (tag.xMax+codeBox.x-shareWidth)*.5f;
            if (ui.Button(new Rect(shareLeft,top+30,shareWidth,44),share,15,icon:Icon.Link2,
                compact:true,plain:true,iconColor:Hex("#e6dcff"))) CopyInvitation(true);
            ui.Plain(new Rect(left+475,top+27,155,19),T("Код комнаты","Room code"),14,Hex("#d3c7ef"),TextAnchor.MiddleRight);
            Color warm = Hex("#ffda64");
            ui.Hint(codeBox,T("Скопировать код","Copy code"));
            ui.Stamp(new Rect(codeBox.xMax-18,codeBox.center.y-9,18,18),Icon.Copy,warm);
            if (relay)
            {
                ui.Label(new Rect(codeBox.x,codeBox.y,codeBox.width-27,27),Room.code,codeSize,warm,TextAnchor.MiddleRight);
            }
            else
            {
                float codeX = codeBox.xMax-27;
                for (int i=Room.code.Length-1;i>=0;i--)
                {
                    string digit = Room.code[i].ToString();
                    float size = ui.TextWidth(digit,20)+2;
                    codeX-=size;
                    ui.Label(new Rect(codeX,codeBox.y,size,27),digit,20,warm,TextAnchor.MiddleLeft);
                }
            }
            if (ShowTouchHud) codeBox.yMin-=25;
            if (ui.Hit(codeBox)) { audioFx.Play("click"); CopyInvitation(false); }

            for (int col = 0; col < 2; ++col)
            {
                bool active = col==(teamMode ? 1 : 0);
                string mode = col==0 ? "ffa" : "teams";
                string label = col==0 ? T("Каждый за себя","Free-for-All") : T("5 на 5","5v5");
                if (ui.Button(new Rect(left+320*col,top+91,310,46),label,16,sound:editable ? "click" : null,
                    compact:true,selected:active,icon:col==0 ? Icon.Swords : Icon.Users,
                    iconColor:active ? Hex("#fff3ba") : Cream) && editable && !active) online.Settings(mode,Room.fill);

                int team = col+1;
                float x = left+322*col;
                if (teamMode)
                {
                    bool mine = Array.Exists(Room.players,p=>p.id==online.Id && p.team==team);
                    Color color = Hex(col==0 ? "#7edfff" : "#ff8498");
                    ui.Label(new Rect(x,top+152,154,22),col==0 ? T("Синие","Blue") : T("Красные","Red"),17,color,TextAnchor.MiddleLeft);
                    var cell = new Rect(x+154,top+148,154,30);
                    if (ShowTouchHud) { cell.y-=6; cell.height+=12; }
                    var text = cell;
                    if (!mine) text.width-=19;
                    ui.Plain(text,mine ? T("Вы здесь","Your team") : T("Перейти","Switch"),15,
                        Hex(mine ? "#e5ddff85" : "#e5ddff"),TextAnchor.MiddleRight);
                    if (!mine)
                    {
                        ui.Stamp(new Rect(cell.xMax-15,cell.center.y-7,15,15),Icon.ArrowRight,Hex("#e5ddff"));
                        if (!online.Busy && ui.Hit(cell)) { audioFx.Play("click"); online.Team(team); }
                    }
                }
                int row=0,skip=teamMode ? 0 : col*5;
                Rect SeatRect(int index) => new Rect(x,top+152.375f+teamsHeight+index*54.25f,308,47.5f);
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
            if (RoomToggle(new Rect(left,options,630,22),Room.fill,
                T("Заполнить свободные места ботами","Fill empty slots with bots"),editable))
                online.Settings(Room.mode,!Room.fill);
            if (online.CanDirect)
            {
                if (RoomToggle(new Rect(left,options+36,630,22),online.Direct,
                    T("Быстрая передача команд","Fast input relay"),!online.Busy)) online.SetDirect(!online.Direct);
                ui.Plain(new Rect(left+56,options+63,574,19),T("Быстрый обмен командами. Играйте с теми, кому доверяете.",
                    "Send inputs faster. Only play with people you trust."),15,Hex("#d9cef3"),TextAnchor.MiddleLeft);
            }
            float bottom = panel.yMax-81;
            if (ui.Button(new Rect(left,bottom,123,49),T("Выйти","Leave"),16,sound:"back",icon:Icon.LogOut)) ExitRoom();
            if (host)
            {
                if (ui.Button(new Rect(left+378,bottom,252,49),T("Начать бой","Start battle"),16,true,icon:Icon.Swords)
                    && editable) online.Start();
            }
            else ui.Plain(new Rect(left+140,bottom,490,49),T("Ждём старта от хоста…","Waiting for the host to start…"),
                16,Hex("#d3c7ef"),TextAnchor.MiddleRight);
            return panel;
        }
    }
}
