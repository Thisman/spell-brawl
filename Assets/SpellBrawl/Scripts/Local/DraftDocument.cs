using System;
using UnityEngine;
using UnityEngine.UIElements;
using static SpellBrawl.LocalUi;

namespace SpellBrawl
{
    public sealed partial class LocalGame
    {
        void SyncDraft(VisualElement root)
        {
            var room = Room;
            bool ready = room.step == DraftRules.PickCount || room.choices == null || room.choices.Length < 3;
            for (int i=0;i<DraftRules.PickCount;i++)
            {
                var cell = root.Q<Label>("pick"+i);
                Card picked = i < room.step ? Cards.Get(room.picks[i]) : null;
                cell.EnableInClassList("current",i==room.step);
                cell.text = picked != null || ShowTouchHud || i>=4 ? "" : KeyLabel(i+1);
                Picture(cell,picked != null ? Icons.Card(picked.id) : cell.text.Length == 0 ?
                    Icons.Menu(i<3 ? Icon.Sparkles : i==3 ? Icon.Star : Icon.Gem) : null);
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
                Color tint = Hex(card.color);
                Text(button,"type",T(card.typeRu,card.typeEn)).style.color = tint;
                Text(button,"title",T(card.nameRu,card.nameEn));
                Text(button,"description",T(card.descRu,card.descEn));
                Text(button,"shortcut",(i+1).ToString());
                Text(button,"cooldown",card.cd>0 ? Seconds(card.cd) : T("Постоянно","Permanent")).style.color = tint;
                button.Q("rim").style.backgroundColor = tint;
                Picture(button.Q("art"),Icons.Card(card.id));
                Picture(button.Q("kind"),Icons.Menu(card.cd>0 ? Icon.Timer : Icon.Sparkles));
            }
            float remaining = Mathf.Max(0,(float)Remaining);
            Text(root,"remaining",Seconds(Mathf.CeilToInt(remaining)));
            root.Q("progress").style.width = Length.Percent(100*Mathf.Clamp01(remaining/20));
        }
    }
}
