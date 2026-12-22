using UnityEngine;
using UnityEngine.UIElements;
using static SpellBrawl.LocalUi;

namespace SpellBrawl
{
    public sealed partial class LocalGame
    {
        static void BindTouchIcons(HudBindings hud)
        {
            foreach (string key in new[] { "up", "down", "left", "right", "jump" })
                hud[key].Q("icon").style.backgroundImage = Icons.Menu(key == "jump" ? Icon.ChevronRight : Icon.ArrowRight);
            hud["double-arrow"].style.backgroundImage = Icons.Menu(Icon.ChevronRight);
        }

        void SyncTouchHud(TouchLayout layout, bool visible)
        {
            HudVisible(hud["touch-input"],visible);
            if (!visible) return;

            var nub = layout.Stick+touch.Stick*(.73f*layout.Unit);
            HudPlace(hud["camera-stick"],TouchLayout.Square(layout.Stick,2.36f*layout.Unit));
            HudPlace(hud["camera-knob"],TouchLayout.Square(nub,.96f*layout.Unit));
            hud["camera-knob"].EnableInClassList("engaged",touch.Stick.sqrMagnitude>.02f);

            // Display coordinates point down. Positive movement goes forward.
            void Bind(string name, Rect box, bool active)
            {
                HudPlace(hud[name],box);
                hud[name].EnableInClassList("engaged",active);
            }
            Bind("up",layout.Arrow(Vector2.down),touch.Move.y>0);
            Bind("down",layout.Arrow(Vector2.up),touch.Move.y<0);
            Bind("left",layout.Arrow(Vector2.left),touch.Move.x<0);
            Bind("right",layout.Arrow(Vector2.right),touch.Move.x>0);
            Bind("jump",layout.JumpButton,touch.Jump);
        }
    }
}
