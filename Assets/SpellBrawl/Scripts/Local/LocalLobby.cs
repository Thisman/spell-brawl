using System;
using UnityEngine;
using UnityEngine.UIElements;
using Icon = SpellBrawl.LocalUi.Icon;

namespace SpellBrawl
{
    public sealed partial class LocalGame
    {
        (VisualElement root,SoloRoom room,bool busy,bool canDirect,bool direct,bool english) lobbyState;
        VisualElement lobbyShare, lobbyCode;

        void SyncLobby(VisualElement root)
        {
            if (online==null || Room?.phase!="lobby") return;
            var state=(root,Room,online.Busy,online.CanDirect,online.Direct,english);
            if (state!=lobbyState)
            {
                lobbyState=state;
                BindLobby(root);
            }

            PrepareInvitationCopy(root,lobbyShare,lobbyCode);
        }

        void BindLobby(VisualElement root)
        {
            bool host=online.IsHost, editable=host && !online.Busy;
            bool teams=Room.mode=="teams";
            LobbyHeader(root);
            Show(root.Q("team-actions"),teams);
            for (int col=0;col<2;col++)
            {
                string mode=col==0 ? "ffa" : "teams";
                string caption=col==0 ? T("Каждый за себя","Free-for-All") : T("5 на 5","5v5");
                root.Q(mode).EnableInClassList("selected",mode==Room.mode);
                ActionButton(root,mode,caption,col==0 ? Icon.Swords : Icon.Users,
                    ()=>{ if (mode!=Room.mode) online.Settings(mode,Room.fill); },editable);
                int team=col+1;
                if (teams)
                {
                    bool mine=Array.Exists(Room.players,p=>p.id==online.Id && p.team==team);
                    string name=col==0 ? T("Синие","Blue") : T("Красные","Red");
                    string action=mine ? T("Вы здесь","Your team") : T("Перейти","Switch");
                    ActionButton(root,col==0 ? "blue" : "red",name+"  ·  "+action,mine ? null : Icon.ArrowRight,
                        ()=>online.Team(team),!mine && !online.Busy);
                }

                int row=0,skip=teams ? 0 : col*5;
                void Place(Seat player) => LobbySeat(root.Q("seat"+(col*5+row++)),player);
                foreach (var player in Room.players)
                {
                    if (teams && player.team!=team) continue;
                    if (skip>0) { skip--; continue; }
                    if (row==5) break;
                    Place(player);
                }
                while (row<5) Place(null);
            }

            root.Q("fill").EnableInClassList("checked",Room.fill);
            ActionButton(root,"fill",T("Заполнить свободные места ботами","Fill empty slots with bots"),
                null,()=>online.Settings(Room.mode,!Room.fill),editable);
            Show(root.Q("direct-options"),online.CanDirect);
            if (online.CanDirect)
            {
                root.Q("direct").EnableInClassList("checked",online.Direct);
                ActionButton(root,"direct",T("Быстрая передача команд","Fast input relay"),null,
                    ()=>online.SetDirect(!online.Direct),!online.Busy);
                Text(root,"direct-note",T("Играйте с теми, кому доверяете.","Only play with people you trust."));
            }

            ActionButton(root,"leave",T("Выйти","Leave"),Icon.LogOut,ExitRoom);
            Show(root.Q("start"),host);
            Show(root.Q("waiting"),!host);
            if (host) ActionButton(root,"start",T("Начать бой","Start battle"),Icon.Swords,online.Start,editable);
            else Text(root,"waiting",T("Ждём старта от хоста…","Waiting for the host to start…"));
        }

        void LobbyHeader(VisualElement root)
        {
            Text(root,"room-title",T("Комната","Room"));
            Text(root,"occupancy",Room.players.Length+" / 10");
            bool link=RoomClient.CanCopyInviteLink;
            lobbyShare=root.Q("share");
            lobbyCode=root.Q("code");
            Show(lobbyShare,link);
            Show(root.Q("code-title"),!link);
            if (link)
                ActionButton(root,"share",T("Скопировать ссылку","Copy link"),Icon.Link2,()=>CopyInvitation(true));
            else Text(root,"code-title",T("Код комнаты","Room code"));
            lobbyCode.EnableInClassList("long-code",Room.code.Length>8);
            var code=ActionButton(root,"code",Room.code,Icon.Copy,()=>CopyInvitation(false));
            code.tooltip=T("Скопировать код","Copy code");
        }

        void LobbySeat(VisualElement root,Seat player)
        {
            bool mine=player!=null && player.id==online.Id;
            root.EnableInClassList("mine",mine);
            root.EnableInClassList("empty",player==null);
            Show(root.Q("host"),player!=null && player.id==Room.host);
            Show(root.Q("offline"),player!=null && !player.online);
            Show(Text(root,"you",T("Вы","You")),mine);
            var icon=player==null ? (Room.fill ? Icon.Bot : Icon.Plus)
                : (Icon)(40+12*Mathf.Clamp(player.skin,0,5)+(player.outfit&3));
            Picture(root.Q("avatar"),Icons.Menu(icon));
            Text(root,"mage",player?.name ?? (Room.fill ? T("Бот","Bot") : T("Свободно","Open")));
        }
    }
}
