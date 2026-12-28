using System;
using UnityEngine;
using UnityEngine.UIElements;
using static SpellBrawl.LocalUi;

namespace SpellBrawl
{
    public sealed partial class LocalGame
    {
        static string Seconds(double cd,bool english) =>
            cd.ToString("0.##",System.Globalization.CultureInfo.InvariantCulture)
                .Replace('.',english ? '.' : ',') + (english ? " s" : " с");

        internal static void BindCard(Button button,Card card,string shortcut,bool english)
        {
            Color tint = Hex(card.color);
            Text(button,"type",english ? card.typeEn : card.typeRu).style.color = tint;
            Text(button,"title",english ? card.nameEn : card.nameRu);
            Text(button,"description",english ? card.descEn : card.descRu);
            Text(button,"shortcut",shortcut);
            Text(button,"cooldown",card.cd>0 ? Seconds(card.cd,english) :
                english ? "Permanent" : "Постоянно").style.color = tint;
            button.Q("rim").style.backgroundColor = tint;
            Picture(button.Q("art"),Icons.Card(card.id));
            Picture(button.Q("kind"),Icons.Menu(card.cd>0 ? Icon.Timer : Icon.Sparkles));
        }

        void SyncDraft(VisualElement root)
        {
            var room = Room;
            bool ready = room.step == DraftRules.PickCount || room.choices == null || room.choices.Length < 3;
            for (int i=0;i<DraftRules.PickCount;i++)
            {
                var cell = root.Q("pick"+i);
                // The loadout previews prior picks. Only the three offer cards accept input.
                var button = cell.Q<Button>();
                button.focusable = false;
                button.pickingMode = PickingMode.Ignore;
                Card picked = i < room.step ? Cards.Get(room.picks[i]) : null;
                cell.EnableInClassList("current",i==room.step);
                bool emptySkill = picked == null && i<4;
                Show(Text(cell,"caption",emptySkill ? KeyLabel(i+1) : ""),emptySkill);
                var icon = cell.Q("icon");
                Show(icon,!emptySkill);
                if (!emptySkill) Picture(icon,picked != null ? Icons.Card(picked.id) : Icons.Menu(Icon.Gem));
                cell.tooltip = picked == null ? "" : T(picked.nameRu,picked.nameEn)+" — "+T(picked.descRu,picked.descEn);
            }
            Text(root,"prompt",ready ? T("Ваш маг готов!","Your mage is ready!") :
                room.step==3 ? T("Выберите ульту","Choose an ultimate") :
                room.step>3 ? T("Выберите предмет","Choose an item") : T("Выберите заклинание","Choose a spell"));
            Show(root.Q("cards"),!ready);
            Show(root.Q("timer"),!ready);
            if (ready)
            {
                int n = Array.FindAll(room.players,p => p.ready==DraftRules.PickCount).Length;
                Text(root,"step",T("Ждём остальных игроков","Waiting for the others")+"    "+n+" / "+room.players.Length);
                return;
            }
            Text(root,"step",T("Шаг ","Step ")+(room.step+1)+T(" из "," of ")+DraftRules.PickCount);
            for (int i=0;i<3;i++)
            {
                int index = i;
                var card = Cards.Get(room.choices[i]);
                var button = Bind(root.Q("choice"+i),()=>UiPick(index),online?.Busy!=true);
                BindCard(button,card,(i+1).ToString(),english);
            }
            float remaining = Mathf.Max(0,(float)Remaining);
            Text(root,"remaining",Seconds(Mathf.CeilToInt(remaining),english));
            root.Q("progress").style.width = Length.Percent(100*Mathf.Clamp01(remaining/20));
        }
    }
}
