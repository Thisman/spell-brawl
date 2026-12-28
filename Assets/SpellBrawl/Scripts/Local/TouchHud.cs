using UnityEngine;
using UnityEngine.UIElements;
using static UnityEngine.Mathf;

namespace SpellBrawl
{
    public sealed partial class LocalGame
    {
        internal sealed partial class HudBindings
        {
            public const int Blocked = -2, Arena = -1, Jump = 5, Camera = 6, Walk = 7;

            // Convert actual panel bounds to the same safe-area space as ScreenToUi.
            public Rect Bounds(VisualElement element)
            {
                Rect rect = element.worldBound;
                rect.position -= Root.worldBound.position;
                return rect;
            }

            public Rect Bounds(string id) => Bounds(this[id]);
            public float StickTravel => Max(1,(Bounds("camera-stick").width-Bounds("camera-knob").width)/2);

            public int Hit(Vector2 point, bool touch, Rect navigation = default)
            {
                if (!Bounds(Root).Contains(point) || navigation.Contains(point)) return Blocked;
                for (int i=0; i<Slots.Count; i++)
                {
                    var slot = Slots[i];
                    if (slot.box.resolvedStyle.display == DisplayStyle.None) continue;
                    if (Bounds(slot.box).Contains(point) || i<5 && Bounds(slot.key).Contains(point))
                        return i<5 ? i : Blocked;
                }
                if (!touch) return Arena;
                if (point.y < Bounds("overview-anchor").yMax || Bounds("items").Contains(point)
                    || Bounds("spells").Contains(point) || Bounds("health-track").Contains(point))
                    return Blocked;
                if (Bounds("jump").Contains(point)) return Jump;
                var stick = Bounds("camera-stick");
                if (Vector2.Distance(stick.center,point) <= stick.width/2) return Camera;
                return Bounds("walk-pad").Contains(point) ? Walk : Arena;
            }

            public Vector2 Direction(Vector2 point)
            {
                if (Bounds("jump").Contains(point)) return Vector2.zero;
                if (Bounds("up").Contains(point)) return Vector2.up;
                if (Bounds("down").Contains(point)) return Vector2.down;
                if (Bounds("left").Contains(point)) return Vector2.left;
                if (Bounds("right").Contains(point)) return Vector2.right;
                // Keep tracking an active drag in the gaps and beyond the pad.
                Vector2 d = point-Bounds("jump").center;
                float threshold = Max(Abs(d.x),Abs(d.y))*.46f;
                return new Vector2(Abs(d.x)<threshold ? 0 : Sign(d.x),Abs(d.y)<threshold ? 0 : -Sign(d.y));
            }
        }

        void SyncTouchHud(bool visible)
        {
            // Keep the stick geometry available for the first touch after using a mouse.
            hud["touch-input"].style.visibility = visible ? Visibility.Visible : Visibility.Hidden;
            if (!visible) return;

            HudMove(hud["camera-knob"],touch.Stick*hud.StickTravel);
            hud["camera-knob"].EnableInClassList("engaged",touch.Stick.sqrMagnitude>.02f);
            hud["up"].EnableInClassList("engaged",touch.Move.y>0);
            hud["down"].EnableInClassList("engaged",touch.Move.y<0);
            hud["left"].EnableInClassList("engaged",touch.Move.x<0);
            hud["right"].EnableInClassList("engaged",touch.Move.x>0);
            hud["jump"].EnableInClassList("engaged",touch.Jump);
        }
    }
}
