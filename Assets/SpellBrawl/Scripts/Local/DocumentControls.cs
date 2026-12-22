using System;
using UnityEngine;
using UnityEngine.UIElements;
using static SpellBrawl.LocalUi;

namespace SpellBrawl
{
    public abstract partial class DocumentView
    {
        protected static void Show(VisualElement element, bool visible)
        {
            var next = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (element.style.display.keyword != StyleKeyword.Undefined || element.style.display.value != next)
                element.style.display = next;
        }

        protected static Label Text(VisualElement root, string name, string text)
        {
            var label = root.Q<Label>(name);
            if (label.text != text) label.text = text;
            return label;
        }

        protected static void Fit(VisualElement element, Rect bounds)
        {
            element.style.position = Position.Absolute;
            element.style.left = bounds.x;
            element.style.top = bounds.y;
            element.style.width = bounds.width;
            element.style.height = bounds.height;
        }

        protected static void Picture(VisualElement image, Texture2D texture)
        {
            if (image.style.backgroundImage.value.texture != texture)
                image.style.backgroundImage = texture ? new StyleBackground(texture) : new StyleBackground(StyleKeyword.None);
        }

        // All controls are authored in UXML. Keep bindings on the cloned tree
        // so hiding a layer does not register additional event handlers.
        sealed class Command
        {
            public Action Run;
            public Label Caption;
            public VisualElement Image;
            public Icon? Glyph;
        }

        protected Button Bind(VisualElement slot, Action action, bool enabled)
        {
            var button = slot.Q<Button>();
            if (button.userData is not Command command)
            {
                command = new Command { Caption = button.Q<Label>("caption"), Image = button.Q("icon") };
                button.userData = command;
                button.RegisterCallback<NavigationSubmitEvent>(_ => Execute(button), TrickleDown.TrickleDown);
            }
            command.Run = action;
            if (button.enabledSelf != enabled) button.SetEnabled(enabled);
            return button;
        }

        protected Button ActionButton(VisualElement root,string name,string caption,Icon? icon,Action action,bool enabled=true)
        {
            var slot = root.Q(name);
            var button = Bind(slot,action,enabled);
            button.EnableInClassList("icon-only",icon.HasValue && string.IsNullOrEmpty(caption));
            if (slot.ClassListContains("primary") && !slot.ClassListContains("mixed-case"))
                caption = caption.ToUpperInvariant();
            var command = (Command)button.userData;
            if (command.Caption.text != caption) command.Caption.text = caption;
            command.Image.style.marginRight = icon.HasValue && !string.IsNullOrEmpty(caption) ? 9 : 0;
            Show(command.Caption,!string.IsNullOrEmpty(caption));
            Show(command.Image,icon.HasValue);
            if (command.Glyph != icon)
            {
                command.Glyph = icon;
                Picture(command.Image,icon.HasValue ? Icons.Menu(icon.Value) : null);
            }
            return button;
        }

        void Execute(Button button)
        {
            if (button == null || !button.enabledInHierarchy || button.userData is not Command command ||
                command.Run == null || !CanActivate || LocalUi.Mode != Viewport.Play) return;
            if (command.Caption != null) ui.Audio?.Play("click");
            command.Run();
        }

        // Use the Input System's release position, even if a mouse move arrived
        // before the next panel repaint. Pick against the actual, clipped UI.
        protected void Dispatch(VisualElement root)
        {
            if (root.panel == null) return;
            Vector2 origin = root.worldBound.position;
            var hit = root.panel.Pick(ui.Pointer + origin);
            var button = hit as Button ?? hit?.GetFirstAncestorOfType<Button>();
            if (button != null && ui.ReleasedInside(new Rect(button.worldBound.position - origin,button.worldBound.size)))
                Execute(button);
        }
    }
}
