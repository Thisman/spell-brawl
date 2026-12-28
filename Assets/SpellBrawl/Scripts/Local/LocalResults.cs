using System;
using UnityEngine.UIElements;
using static SpellBrawl.LocalUi;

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

            Text(root,"winner",title);
            Text(root,"summary",summary+"    ·    "+Timer(frame.time));
            Text(root,"player",T("Маг","Mage"));
            Text(root,"kills",T("Выбито","KOs"));
            Text(root,"health",T("Здоровье","Health"));

            var table = root.Q("score-table");
            for (int i = 0; i < 10; ++i)
            {
                var row = table.Q("score"+i);
                Show(row,i<scores.Length);
                if (i >= scores.Length) continue;
                var p = scores[i];
                row.EnableInClassList("mine",p == Me);
                row.EnableInClassList("team-blue",p.team == 1);
                row.EnableInClassList("team-red",p.team == 2);
                Picture(row.Q("state"),Icons.Menu(p.alive ? Icon.Crown : Icon.Skull));
                Text(row,"mage",PlayerName(p)+(p == Me ? T(" · Вы"," · You") : ""));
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
