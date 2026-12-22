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

        void OnDisable() => EndInvitationCopy();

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

        void SaveServer()
        {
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

        internal static Rect LobbyPanel(float width, float height, bool teamMode, bool canDirect)
        {
            float h = 617+(teamMode ? 34 : 0)-(canDirect ? 0 : 60);
            float top = Mathf.Min(height-h-6,Mathf.Max(75,(height-h)*.5f+21.6f));
            return new Rect((width-690)*.5f,top,690,h);
        }
    }
}
