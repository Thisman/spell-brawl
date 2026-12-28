using System;
using UnityEngine;
using UnityEngine.UIElements;
using Icon = SpellBrawl.LocalUi.Icon;

namespace SpellBrawl
{
    public abstract partial class DocumentView
    {
        protected static Icon CharacterPortrait(int character) => OutfitEditor.Portrait(character);

        (VisualElement root, OutfitEditor editor, int code, bool english) outfitState;

        protected void ReleaseOutfit() => outfitState = default;

        internal void BindOutfit(VisualElement root, OutfitEditor editor, int code, Action close = null)
        {
            var state = (root, editor, code, english);
            if (state == outfitState) return;
            outfitState = state;
            editor.Preview = root.Q("outfit-preview");
            var portraits = root.Q("characters");
            int current = OutfitCode.Character(code);
            for (int i = 1; i <= OutfitEditor.CharacterCount; i++)
            {
                int character = i;
                string name = "character-"+i;
                var cell = portraits.Q(name);
                cell.EnableInClassList("chosen",i == current);
                if (i == current)
                    cell.schedule.Execute(() => root.Q<ScrollView>("portrait-scroll").ScrollTo(cell));
                var button = ActionButton(portraits,name,"",CharacterPortrait(i),() => editor.Choose(character));
                button.tooltip = close == null ? OutfitEditor.CharacterName(english,i) : "";
            }
            if (close != null)
            {
                Text(root,"outfit-name",OutfitEditor.CharacterName(english,current));
                ActionButton(root,"outfit-close","",Icon.X,close).tooltip = T("Назад · Esc","Back · Esc");
            }
        }
    }

    public sealed partial class LocalGame
    {
        void SyncOutfit(VisualElement root) => BindOutfit(root,customization,outfit,CloseCustomization);

        void SelectCharacter(int code)
        {
            if (customization == null) return;
            outfit = code;
            skin = OutfitCode.Palette(outfit);
            PlayerPrefs.SetInt(Pref+"outfit",outfit);
            PlayerPrefs.SetInt(Pref+"skin",skin);
            PlayerPrefs.Save();
        }
    }
}
