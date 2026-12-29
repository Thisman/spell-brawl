using System;
using UnityEngine;
using UnityEngine.InputSystem;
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
            Text(button,"type",english ? card.typeEn : card.typeRu);
            Text(button,"title",english ? card.nameEn : card.nameRu);
            Text(button,"description",english ? card.descEn : card.descRu);
            Text(button,"shortcut",shortcut);
            Text(button,"cooldown",card.cd>0 ? Seconds(card.cd,english) :
                english ? "Permanent" : "Постоянно");
            Picture(button.Q("art"),Icons.Card(card.id));
            Picture(button.Q("kind"),Icons.Menu(card.cd>0 ? Icon.Timer : Icon.Sparkles));
        }

        // The three buttons survive every pick. Keep the reveal with their
        // document so a new draft starts fresh, even at the same step.
        sealed class DraftOffer
        {
            public int Step;
            public float Start;
            public Vector2 MousePosition;
        }

        static void RevealChoice(Button button, float age)
        {
            float t = Mathf.Clamp01(age / .18f);
            if (t >= 1 && button.style.opacity.value == 1) return;
            float left = (1-t)*(1-t);
            button.style.opacity = 1 - .9f*left;
            // Only the artwork travels. The button stays under the pointer.
            var offset = new Translate(0,Mathf.Round(16*left),0);
            button.Q(className:"spell-face").style.translate = offset;
            button.Q(className:"panel-shadow").style.translate = offset;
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
            var cards = root.Q("cards");
            Show(cards,!ready);
            Show(root.Q("timer"),!ready);
            if (ready)
            {
                int n = Array.FindAll(room.players,p => p.ready==DraftRules.PickCount).Length;
                Text(root,"step",T("Ждём остальных игроков","Waiting for the others")+"    "+n+" / "+room.players.Length);
                return;
            }
            Text(root,"step",T("Шаг ","Step ")+(room.step+1)+T(" из "," of ")+DraftRules.PickCount);
            var offer = cards.userData as DraftOffer;
            bool changed = offer?.Step != room.step;
            // Touch releases must not count as a mouse move on hybrid devices.
            var mouse = Mouse.current?.position.ReadValue() ?? Vector2.zero;
            if (changed)
            {
                cards.EnableInClassList("can-hover",offer == null);
                cards.userData = offer = new DraftOffer { Step=room.step, Start=Time.unscaledTime, MousePosition=mouse };
            }
            else if (mouse != offer.MousePosition) cards.AddToClassList("can-hover");
            for (int i=0;i<3;i++)
            {
                int index = i;
                var card = Cards.Get(room.choices[i]);
                var button = Bind(cards.Q("choice"+i),()=>UiPick(index),online?.Busy!=true);
                if (changed) button.Blur();
                BindCard(button,card,(i+1).ToString(),english);
                RevealChoice(button,Time.unscaledTime-offer.Start-i*.035f);
            }
            float remaining = Mathf.Max(0,(float)Remaining);
            Text(root,"remaining",Seconds(Mathf.CeilToInt(remaining),english));
            root.Q("progress").style.width = Length.Percent(100*Mathf.Clamp01(remaining/20));
        }
    }
}
