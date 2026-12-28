using System;
using UnityEngine;
using UnityEngine.UIElements;
using Icon = SpellBrawl.LocalUi.Icon;

namespace SpellBrawl
{
    public abstract partial class DocumentView
    {
        static readonly string[] skinRu = { "Аметист","Ледоход","Искра","Клевер","Сакура","Сумрак" };
        static readonly string[] skinEn = { "Amethyst","Ice Floe","Spark","Clover","Cherry Blossom","Twilight" };

        (VisualElement root, OutfitEditor editor, int skin, int code, bool english) outfitState;

        protected void ReleaseOutfit() => outfitState = default;

        internal void BindOutfit(VisualElement root, OutfitEditor editor, int skin, int code,
            Action<int> chooseSkin, Action<int,int> choose, Action cancel=null, Action save=null)
        {
            var state = (root, editor, skin, code, english);
            if (state == outfitState) return;
            outfitState = state;
            editor.Preview = root.Q("outfit-preview");
            var form = root.Q("outfit-form");
            Text(form,"outfit-title",T("Облик мага","Mage outfit"));

            var colors = form.Q("palette");
            for (int i=0;i<skinRu.Length;i++)
            {
                int index = i;
                string name = "color"+i;
                colors.Q(name).EnableInClassList("picked",skin==i);
                var swatch = ActionButton(colors,name,"",skin==i ? Icon.Check : null,()=>chooseSkin(index));
                swatch.tooltip = (english ? skinEn : skinRu)[i];
            }

            for (int i = 0; i < 3; i++)
            {
                int slot = i;
                int current = (code >> (slot*2)) & 3;
                var rack = form.Q(slot == 0 ? "hat" : slot == 1 ? "cloak" : "staff");
                Text(rack,"slot",slot == 0 ? T("Шапка","Hat") : slot == 1 ? T("Плащ","Cloak") : T("Посох","Staff"));
                Text(rack,"selected",OutfitEditor.StyleName(english,slot,current));
                void Choose(int value) => choose(slot,value);
                ActionButton(rack,"previous","",Icon.ChevronLeft,() => Choose(current-1));
                ActionButton(rack,"next","",Icon.ChevronRight,() => Choose(current+1));
                for (int j = 0; j < 4; j++)
                {
                    int style = j;
                    var tile = rack.Q("tile-"+style);
                    bool empty = slot == 1 && style == MageModel.NoCloak;
                    tile.EnableInClassList("chosen",style == current);
                    var icon = empty ? Icon.X : (Icon)(40 + 12*skin + slot*4 + style);
                    var button = ActionButton(tile,"choice-"+style,"",icon,() => Choose(style));
                    button.tooltip = OutfitEditor.StyleName(english,slot,style);
                }
            }

            if (cancel != null && save != null)
            {
                ActionButton(form,"outfit-close","",Icon.X,cancel);
                var actions = root.Q("outfit-actions");
                ActionButton(actions,"outfit-cancel",T("Отменить","Cancel"),null,cancel);
                ActionButton(actions,"outfit-save",T("Сохранить","Save"),Icon.Check,save);
            }

            var turns = root.Q("outfit-turns");
            ActionButton(turns,"turn-left","",Icon.ChevronLeft,() => editor.Turn(-Mathf.PI/2));
            ActionButton(turns,"turn-around",T("Повернуть","Turn around"),Icon.RotateCw,() => editor.Turn(Mathf.PI));
            ActionButton(turns,"turn-right","",Icon.ChevronRight,() => editor.Turn(Mathf.PI/2));
        }
    }

    public sealed partial class LocalGame
    {
        void SyncOutfit(VisualElement root) =>
            BindOutfit(root,customization,previewSkin,previewOutfit,value=>previewSkin=value,
                ChooseOutfit,CloseCustomization,SaveOutfit);

        void ChooseOutfit(int slot,int value) => customization?.Choose(ref previewOutfit,slot,value);

        void SaveOutfit()
        {
            if (customization == null) return;
            skin = previewSkin;
            outfit = previewOutfit;
            OutfitEditor.Save(skin,outfit);
            CloseCustomization();
        }
    }
}
