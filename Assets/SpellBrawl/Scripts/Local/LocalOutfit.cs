using System;
using UnityEngine;
using UnityEngine.UIElements;
using Icon = SpellBrawl.LocalUi.Icon;

namespace SpellBrawl
{
    public abstract partial class DocumentView
    {
        static readonly string[] palette = { "#915cff", "#418be9", "#ff5353", "#39d390", "#ff80ba", "#4a4661" };
        static readonly string[] skinRu = { "Аметист","Ледоход","Искра","Клевер","Сакура","Сумрак" };
        static readonly string[] skinEn = { "Amethyst","Ice Floe","Spark","Clover","Cherry Blossom","Twilight" };

        (VisualElement root, OutfitEditor editor, int skin, int code, bool english,
            bool touch, float size, float width, float height) outfitLayout;

        internal void BindOutfit(VisualElement root, OutfitEditor editor, int skin, int code,
            Action<int> chooseSkin, Action<int,int> choose, Action cancel, Action save)
        {
            bool touch = ui.TouchMode;
            var state = (root, editor, skin, code, english, touch, ui.TouchSize, W, H);
            if (state == outfitLayout) return;
            outfitLayout = state;

            var layout = new TouchOutfitLayout(W,H,ui.TouchSize);
            root.Q("outfit-screen").EnableInClassList("outfit-touch",touch);
            var form = root.Q("outfit-form");
            var close = layout.Close(ui.NavigationBounds(false));
            // The desktop layout lives in USS. Touch controls and the 3D
            // camera use the same safe-area geometry, including after resize.
            void Bounds(VisualElement element, Rect rect)
            {
                element.style.left = touch ? new StyleLength(rect.x) : StyleKeyword.Null;
                element.style.top = touch ? new StyleLength(rect.y) : StyleKeyword.Null;
                element.style.width = touch ? new StyleLength(rect.width) : StyleKeyword.Null;
                element.style.height = touch ? new StyleLength(rect.height) : StyleKeyword.Null;
            }
            void WidthOf(VisualElement element, float width) =>
                element.style.width = touch ? new StyleLength(width) : StyleKeyword.Null;
            void Font(VisualElement element, int pixels) =>
                element.style.fontSize = touch ? new StyleLength(pixels) : StyleKeyword.Null;
            void IconSize(Button button, int pixels)
            {
                var image = button.Q("icon");
                WidthOf(image,pixels);
                image.style.height = touch ? new StyleLength(pixels) : StyleKeyword.Null;
            }

            float scale = touch ? 1 : Mathf.Min(1,W*.44f/449);
            form.style.scale = new Scale(new Vector3(scale,scale,1));
            Bounds(form,new Rect(0,0,W,H));
            var panel = layout.Panel;
            panel.height += 6; // Frame includes the shadow below the controls.
            Bounds(form.Q("outfit-panel"),panel);
            Bounds(form.Q("outfit-header"),new Rect(24,close.y,close.xMax-24,close.height));
            WidthOf(form.Q("outfit-close"),close.width);
            var title = form.Q<Label>("outfit-title");
            title.text = T("Облик мага","Mage outfit");
            Font(title,ui.TouchFont(34,15));
            int iconSize = Mathf.RoundToInt(ui.TouchFont(28,15)*1.36f);
            IconSize(ActionButton(form,"outfit-close","",Icon.X,cancel),iconSize);

            var colors = form.Q("palette");
            Bounds(colors,layout.Palette);
            for (int i=0;i<palette.Length;i++)
            {
                int index = i;
                string name = "color"+i;
                var cell = colors.Q(name);
                WidthOf(cell,layout.Swatch(i).width);
                cell.EnableInClassList("picked",skin==i);
                var swatch = ActionButton(colors,name,"",skin==i ? Icon.Check : null,()=>chooseSkin(index));
                swatch.style.backgroundColor = LocalUi.Hex(palette[i]);
                swatch.tooltip = (english ? skinEn : skinRu)[i];
            }

            for (int i = 0; i < 3; i++)
            {
                int slot = i;
                int current = (code >> (slot*2)) & 3;
                var rack = form.Q(slot == 0 ? "hat" : slot == 1 ? "cloak" : "staff");
                Rect row = layout.Row(slot);
                Bounds(rack,row);
                var caption = rack.Q<Label>("slot");
                caption.text = slot == 0 ? T("Шапка","Hat") : slot == 1 ? T("Плащ","Cloak") : T("Посох","Staff");
                var selected = rack.Q<Label>("selected");
                selected.text = OutfitEditor.StyleName(english,slot,current);
                Font(caption,ui.TouchFont(24,12));
                Font(selected,ui.TouchFont(24,12));
                var names = rack.Q(className:"outfit-names");
                names.style.height = touch ? new StyleLength(layout.CaptionHeight) : StyleKeyword.Null;
                var items = rack.Q(className:"outfit-options");
                var item = layout.Item(slot,0);
                items.style.height = touch ? new StyleLength(item.height) : StyleKeyword.Null;
                // On short screens the hit area includes the label strip.
                // Keep the illustrated face below the labels.
                float face = row.height-layout.CaptionHeight;
                float side = Mathf.Min(item.width,face);
                float unit = side/65;
                Rect Tile(float x,float y,float width,float height) =>
                    new Rect((item.width-side)/2+x*unit,item.height-(face+side)/2+y*unit,width*unit,height*unit);
                WidthOf(items.Q("previous"),item.width);
                WidthOf(items.Q("next"),item.width);
                void Choose(int value) => choose(slot,value);
                int arrow = ui.TouchFont(42,19);
                IconSize(ActionButton(items,"previous","",Icon.ChevronLeft,() => Choose(current-1)),arrow);
                IconSize(ActionButton(items,"next","",Icon.ChevronRight,() => Choose(current+1)),arrow);
                for (int j = 0; j < 4; j++)
                {
                    int style = j;
                    var tile = items.Q("tile-"+style);
                    WidthOf(tile,item.width);
                    bool empty = slot == 1 && style == MageModel.NoCloak;
                    tile.EnableInClassList("no-cloak",empty);
                    tile.EnableInClassList("chosen",style == current);
                    var icon = empty ? Icon.X : (Icon)(40 + 12*skin + slot*4 + style);
                    var button = ActionButton(tile,"choice-"+style,"",icon,() => Choose(style));
                    Bounds(tile.Q(className:"outfit-frame"),Tile(0,0,65,68));
                    Bounds(tile.Q(className:"outfit-check"),Tile(49,49,18,20));
                    Bounds(button.Q("icon"),empty ? Tile(16.9f,16.9f,31.2f,31.2f) : Tile(6.5f,6.5f,52,52));
                    button.tooltip = OutfitEditor.StyleName(english,slot,style);
                }
            }

            var actions = root.Q("outfit-actions");
            Bounds(actions,new Rect(layout.Cancel.x,layout.Cancel.y,layout.Save.xMax-layout.Cancel.x,layout.Cancel.height));
            WidthOf(actions.Q("outfit-cancel"),layout.Cancel.width);
            WidthOf(actions.Q("outfit-save"),layout.Save.width);
            int actionSize = ui.TouchFont(26,14);
            var cancelButton = ActionButton(actions,"outfit-cancel",T("Отменить","Cancel"),null,cancel);
            var saveButton = ActionButton(actions,"outfit-save",T("Сохранить","Save"),Icon.Check,save);
            Font(cancelButton.Q("caption"),actionSize);
            Font(saveButton.Q("caption"),actionSize);
            IconSize(saveButton,Mathf.RoundToInt(actionSize*1.28f));

            var turns = root.Q("outfit-turns");
            Bounds(turns,new Rect(layout.TurnLeft.x,layout.TurnLeft.y,layout.Preview.width,layout.TurnLeft.height));
            WidthOf(turns.Q("turn-left"),layout.TurnLeft.width);
            WidthOf(turns.Q("turn-around"),layout.Turn.width);
            WidthOf(turns.Q("turn-right"),layout.TurnRight.width);
            string turn = T("Повернуть","Turn around");
            if (touch && ui.TextWidth(turn,actionSize)+2*actionSize+12 > layout.Turn.width) turn = "";
            IconSize(ActionButton(turns,"turn-left","",Icon.ChevronLeft,() => editor.Turn(-Mathf.PI/2)),iconSize);
            var rotate = ActionButton(turns,"turn-around",turn,Icon.RotateCw,() => editor.Turn(Mathf.PI));
            IconSize(ActionButton(turns,"turn-right","",Icon.ChevronRight,() => editor.Turn(Mathf.PI/2)),iconSize);
            turns.Q("turn-around").EnableInClassList("compact",turn == "");
            IconSize(rotate,turn == "" ? iconSize : Mathf.RoundToInt(actionSize*1.28f));
            Font(rotate.Q("caption"),actionSize);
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
