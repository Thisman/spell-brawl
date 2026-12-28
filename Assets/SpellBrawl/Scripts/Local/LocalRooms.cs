using System;
using UnityEngine;
using UnityEngine.Networking;
using static SpellBrawl.LocalUi;

namespace SpellBrawl
{
    // Server rooms share all in-match controls and visuals with quick play.
    public sealed partial class LocalGame
    {
        enum Popup { None, Join, Server, Exit, Copy }
        Popup popup;
        RoomClient online;
        SoloRoom Room => online?.Room ?? session?.Room;
        double Remaining => online != null ? online.Remaining(Now) : session.Remaining(Now);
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

        void Connect(string action, SeatLoader loadSeat = null)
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
            online.Confirmed += ground.Apply;
            online.Confirmed += ReportFrame;
            online.Frame += Receive;
            online.Left += Home;
            online.Error += NetworkError;
            if (action == "resume") online.Resume();
            else if (action == "join")
            {
                var client = online;
                void JoinOrResume(string code, string key)
                {
                    // Cancellation or a new connection supersedes a pending cookie lookup.
                    if (!this || online != client) return;
                    if (code == roomCode && RoomClient.RestoreSeat(code,key)) client.Resume();
                    else client.Join(roomCode, playerName.Trim(), skin, outfit);
                }
                if (loadSeat != null) loadSeat(JoinOrResume);
                else JoinOrResume(null,null);
            }
            else online.Create(playerName.Trim(), skin, outfit);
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
                "error.mode" => T("Режим комнаты не поддерживается", "This room uses an unsupported game mode."),
                "error.needPlayers" => T("Нужен ещё хотя бы один игрок. Можно добавить ботов.", "You need at least one more player. You can add bots."),
                "error.hostOnly" => T("Управлять комнатой может только хост", "Only the host can manage the room."),
                "error.pick" => T("Выберите одну из текущих карт", "Choose one of the cards on offer."),
                "error.nameRequired" => T("Введите имя мага", "Enter your mage’s name."),
                "error.roundStarted" => T("Раунд уже начался", "The round has already started."),
                _ => T("Сервер недоступен. Проверьте адрес сервера.", "Server unavailable. Check the server address.")
            });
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
    }
}
