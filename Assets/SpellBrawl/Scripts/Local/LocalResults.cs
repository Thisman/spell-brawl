using System;
using UnityEngine;
using UnityEngine.UIElements;
using static SpellBrawl.LocalUi;
using static UnityEngine.Mathf;

namespace SpellBrawl
{
    public sealed partial class LocalGame
    {
        void SyncResults(VisualElement root)
        {
            var winner = frame.winner;
            bool won = winner.id == Me.id || Me.team != 0 && winner.team == Me.team;
            bool draw = winner.team == 0 && string.IsNullOrEmpty(winner.id);
            string name = winner.team == 1 ? T("Синие","Blue") : winner.team == 2 ? T("Красные","Red") :
                draw ? T("Никто не выжил","No survivors") : PlayerName(Array.Find(scores,p=>p.id==winner.id));
            string title = draw ? T("Ничья","Draw") : won ? T("Победа!","Victory!") : T("Бой окончен","Battle over");
            string summary = draw ? name : winner.team != 0 ?
                T("Победила команда «"+name+"»","The "+name+" team wins!") :
                T("Последний маг — ","Last mage standing — ")+name;

            Picture(root.Q("trophy"),Icons.Menu(Icon.Trophy));
            Text(root,"winner",title);
            Text(root,"summary",summary+"    ·    "+Timer(frame.time));
            Text(root,"player",T("Маг","Mage"));
            Text(root,"kills",T("Выбито","KOs"));
            Text(root,"health",T("Здоровье","Health"));

            bool touchMode = ShowTouchHud;
            var layout = touchMode ? new TouchResultsLayout(W,H,ui.TouchSize) : default;
            void Place(string id, Rect bounds)
            {
                var element = root.Q(id);
                if (touchMode) { Fit(element,bounds); return; }
                // Restore desktop style when a mouse takes over on a tablet.
                if (element.style.position.keyword == StyleKeyword.Null) return;
                element.style.position = StyleKeyword.Null;
                element.style.left = element.style.top = StyleKeyword.Null;
                element.style.width = element.style.height = StyleKeyword.Null;
            }
            Place("score-summary",layout.Summary);
            Place("score-table",layout.Scores);
            Place("home",layout.Back);
            Place("again",layout.Action);
            Place("waiting",layout.Action);
            var table = root.Q("score-table");
            float height = touchMode ? Min(66,(layout.Scores.height-40)/(scores.Length+1)) : 35;
            float size = touchMode ? Clamp((layout.Scores.width-38)/30,17,26) : 16;
            var header = table.Q("score-header");
            header.style.height = height;
            header.style.fontSize = size;
            for (int i = 0; i < 10; ++i)
            {
                var row = table.Q("score"+i);
                Show(row,i<scores.Length);
                if (i >= scores.Length) continue;
                var p = scores[i];
                row.style.height = height;
                row.style.fontSize = size;
                row.EnableInClassList("mine",p == Me);
                var tint = p.team == 1 ? Hex("#72dbff") : p.team == 2 ? Hex("#ff7c91") : Color.white;
                var icon = row.Q("state");
                Picture(icon,Icons.Menu(p.alive ? Icon.Crown : Icon.Skull));
                icon.style.unityBackgroundImageTintColor = tint;
                Text(row,"mage",PlayerName(p)+(p == Me ? T(" · Вы"," · You") : "")).style.color = tint;
                Text(row,"kos",p.kills.ToString());
                Text(row,"hp",p.hp.ToString());
            }

            bool solo = online == null, waiting = !solo && !online.IsHost;
            ActionButton(root,"home",T("Главное меню","Main menu"),Icon.LogOut,ExitRoom,!leaving);
            Show(root.Q("again"),!waiting);
            Show(Text(root,"waiting",T("Ждём хоста…","Waiting for the host…")),waiting);
            ActionButton(root,"again",solo ? T("Ещё бой","Play again") : T("В комнату","Back to room"),
                solo ? Icon.RotateCw : Icon.Users,AfterResults,!waiting && !leaving && online?.Busy != true);
        }

        void AfterResults()
        {
            if (scores == null || leaving) return;
            if (online == null) StartRound();
            else if (online.IsHost && !online.Busy) online.Lobby();
        }
    }
}
