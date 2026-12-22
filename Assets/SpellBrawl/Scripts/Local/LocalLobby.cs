using System;
using UnityEngine;
using UnityEngine.UIElements;
using Icon = SpellBrawl.LocalUi.Icon;

namespace SpellBrawl
{
    public sealed partial class LocalGame
    {
        (VisualElement root,SoloRoom room,bool busy,bool canDirect,bool direct,bool english,
            bool touch,float size,float width,float height) lobbyLayout;
        Rect lobbyShare,lobbyCode;

        void SyncLobby(VisualElement root)
        {
            if (online==null || Room?.phase!="lobby") return;
            bool mobile=ui.TouchMode;
            // A toast occupies the title area on small screens. Web clipboard
            // interception also needs the visible regions on every frame.
            bool showTitle=!mobile || RoomMessage==null;
            Show(root.Q("room-title"),showTitle);
            Show(root.Q("occupancy"),showTitle);
            var state=(root,Room,online.Busy,online.CanDirect,online.Direct,english,mobile,ui.TouchSize,W,H);
            if (state==lobbyLayout)
            {
                PrepareInvitationCopy(lobbyShare,lobbyCode);
                return;
            }
            lobbyLayout=state;
            bool host=online.IsHost, editable=host && !online.Busy;
            bool teams=Room.mode=="teams";
            var touch=mobile ? new TouchLobbyLayout(W,H,ui.TouchSize,teams,online.CanDirect) : default;
            var panel=mobile ? touch.Panel : LobbyPanel(W,H,teams,online.CanDirect);
            float left=panel.x+30, top=panel.y, extra=teams ? 34 : 0;
            Fit(root.Q("room-panel"),panel);
            LobbyHeader(root,panel,touch);
            for (int col=0;col<2;col++)
            {
                string mode=col==0 ? "ffa" : "teams";
                string caption=col==0 ? T("Каждый за себя","Free-for-All") : T("5 на 5","5v5");
                var selector=root.Q(mode);
                Fit(selector,mobile ? touch.Mode(col) : new Rect(left+320*col,top+91,310,46));
                selector.EnableInClassList("selected",mode==Room.mode);
                ActionButton(root,mode,caption,col==0 ? Icon.Swords : Icon.Users,
                    ()=>{ if (mode!=Room.mode) online.Settings(mode,Room.fill); },editable);
                int team=col+1;
                float x=left+322*col;
                string key=col==0 ? "blue" : "red";
                Show(root.Q(key),teams);
                if (teams)
                {
                    bool mine=Array.Exists(Room.players,p=>p.id==online.Id && p.team==team);
                    string name=col==0 ? T("Синие","Blue") : T("Красные","Red");
                    string action=mine ? T("Вы здесь","Your team") : T("Перейти","Switch");
                    Fit(root.Q(key),mobile ? touch.Team(col) : new Rect(x,top+148,308,30));
                    ActionButton(root,key,name+(mobile ? "\n" : "  ·  ")+action,mine ? null : Icon.ArrowRight,
                        ()=>online.Team(team),!mine && !online.Busy);
                }

                int row=0,skip=teams ? 0 : col*5;
                void Place(Seat player)
                {
                    var seat=root.Q("seat"+(col*5+row));
                    Fit(seat,mobile ? touch.Seat(col,row) :
                        new Rect(x,top+152.375f+extra+row*54.25f,308,47.5f));
                    LobbySeat(seat,player);
                    row++;
                }
                foreach (var player in Room.players)
                {
                    if (teams && player.team!=team) continue;
                    if (skip>0) { skip--; continue; }
                    if (row==5) break;
                    Place(player);
                }
                while (row<5) Place(null);
            }

            float options=top+433+extra;
            var fill=root.Q("fill");
            Fit(fill,mobile ? touch.Fill : new Rect(left,options,630,22));
            fill.EnableInClassList("checked",Room.fill);
            ActionButton(root,"fill",T("Заполнить свободные места ботами","Fill empty slots with bots"),
                null,()=>online.Settings(Room.mode,!Room.fill),editable);
            var direct=root.Q("direct");
            var note=root.Q("direct-note");
            Show(direct,online.CanDirect);
            Show(note,online.CanDirect);
            if (online.CanDirect)
            {
                var cell=mobile ? touch.Direct : new Rect(left,options+36,630,22);
                var hint=mobile
                    ? new Rect(cell.x+73,cell.center.y,cell.width-73,cell.height*.5f)
                    : new Rect(left+50,cell.yMax+4,580,22);
                if (mobile) cell.height*=.5f;
                Fit(direct,cell);
                Fit(note,hint);
                direct.EnableInClassList("checked",online.Direct);
                ActionButton(root,"direct",T("Быстрая передача команд","Fast input relay"),null,
                    ()=>online.SetDirect(!online.Direct),!online.Busy);
                Text(root,"direct-note",T("Играйте с теми, кому доверяете.","Only play with people you trust."));
            }

            float bottom=panel.yMax-81;
            Fit(root.Q("leave"),mobile ? touch.Leave : new Rect(left,bottom,123,49));
            ActionButton(root,"leave",T("Выйти","Leave"),Icon.LogOut,ExitRoom);
            Show(root.Q("start"),host);
            Show(root.Q("waiting"),!host);
            if (host)
            {
                Fit(root.Q("start"),mobile ? touch.Start : new Rect(left+378,bottom,252,49));
                ActionButton(root,"start",T("Начать бой","Start battle"),Icon.Swords,online.Start,editable);
            }
            else
            {
                var label=Text(root,"waiting",T("Ждём старта от хоста…","Waiting for the host to start…"));
                Fit(label,mobile ? touch.Start : new Rect(left+140,bottom,490,49));
            }
        }

        void LobbyHeader(VisualElement root,Rect panel,TouchLobbyLayout touch)
        {
            bool mobile=ui.TouchMode;
            float left=panel.x+30, top=panel.y;
            string title=T("Комната","Room");
            var heading=mobile ? touch.Title : new Rect(left,top+35,170,32);
            Fit(Text(root,"room-title",title),heading);
            float tagX=heading.x+ui.TextWidth(title,mobile ? 35 : 26)+14;
            var tag=mobile ? new Rect(tagX,heading.center.y-20,110,40)
                : new Rect(tagX,top+40,Room.players.Length==10 ? 79 : 69,27);
            Fit(Text(root,"occupancy",Room.players.Length+" / 10"),tag);

            lobbyShare=touch.Share;
            lobbyCode=touch.Code;
            int codeSize=mobile ? ui.TouchFont(30,14) : 20;
            float shareWidth=english ? 142 : 232;
            float available=mobile ? lobbyCode.width-54 : left+630-tag.xMax-shareWidth-49;
            while (codeSize>12 && ui.TextWidth(Room.code,codeSize)>available) codeSize--;
            if (!mobile)
            {
                float width=Mathf.Max(119,ui.TextWidth(Room.code,codeSize)+44);
                lobbyCode=new Rect(left+630-width,top+23,width,52);
                lobbyShare=new Rect((tag.xMax+lobbyCode.x-shareWidth)*.5f,top+30,shareWidth,44);
            }
            PrepareInvitationCopy(lobbyShare,lobbyCode);
            bool link=RoomClient.CanCopyInviteLink;
            Show(root.Q("share"),link);
            Show(root.Q("code-title"),!link);
            if (link)
            {
                Fit(root.Q("share"),lobbyShare);
                ActionButton(root,"share",T("Скопировать ссылку","Copy link"),Icon.Link2,()=>CopyInvitation(true));
            }
            else Fit(Text(root,"code-title",T("Код комнаты","Room code")),lobbyShare);
            Fit(root.Q("code"),lobbyCode);
            var code=ActionButton(root,"code",Room.code,Icon.Copy,()=>CopyInvitation(false));
            code.tooltip=T("Скопировать код","Copy code");
            code.Q("caption").style.fontSize=codeSize;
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
            var name=Text(root,"mage",player?.name ?? (Room.fill ? T("Бот","Bot") : T("Свободно","Open")));
            name.style.fontSize=ui.TouchMode ? ui.TouchFont(21,10) : 16;
        }
    }
}
