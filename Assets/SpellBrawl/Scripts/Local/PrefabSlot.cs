using UnityEngine;
using UnityEngine.UIElements;

namespace SpellBrawl
{
    // The control itself is a child template instance in UXML. The slot only
    // supplies sample data to the existing control in the editor.
    [UxmlElement]
    public partial class PrefabSlot : VisualElement
    {
        string caption, icon, card, shortcut;

        public PrefabSlot()
        {
#if UNITY_EDITOR
            // UXML assigns the overrides before the child template is attached.
            if (!Application.isPlaying) RegisterCallback<AttachToPanelEvent>(_ => Preview());
#endif
        }

        // Template overrides expose sample content in UI Builder and in the
        // scene. Live documents get their data from the game instead.
        [UxmlAttribute] public string Caption { get => caption; set { caption = value; Preview(); } }
        [UxmlAttribute] public string Icon { get => icon; set { icon = value; Preview(); } }
        [UxmlAttribute] public string Card { get => card; set { card = value; Preview(); } }
        [UxmlAttribute] public string Shortcut { get => shortcut; set { shortcut = value; Preview(); } }

        void Preview()
        {
#if UNITY_EDITOR
            if (Application.isPlaying || panel == null || this.Q<Button>() is not Button button) return;
            if (button.Q<Label>("key") is Label key)
                key.text = shortcut ?? "";
            else if (button.Q<Label>("caption") is Label label)
            {
                if (caption == null && icon == null) return;
                label.text = caption ?? "";
                label.style.display = string.IsNullOrEmpty(caption) ? DisplayStyle.None : DisplayStyle.Flex;
                var image = button.Q("icon");
                var texture = System.Enum.TryParse<LocalUi.Icon>(icon,out var glyph) ? Icons.Menu(glyph)
                    : string.IsNullOrEmpty(icon) ? null : Icons.Card(icon);
                image.style.backgroundImage = texture;
                image.style.display = texture ? DisplayStyle.Flex : DisplayStyle.None;
                button.EnableInClassList("icon-only",texture && string.IsNullOrEmpty(caption));
            }
            else if (System.Array.Find(Cards.All,c => c.id == card) is Card sample)
            {
                LocalGame.BindCard(button,sample,shortcut,false);
            }
#endif
        }
    }
}
