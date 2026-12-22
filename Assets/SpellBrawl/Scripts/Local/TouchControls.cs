using System.Collections.Generic;
using UnityEngine;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;
using static UnityEngine.Mathf;

namespace SpellBrawl
{
    // All coordinates are in the same logical, top-left space as the UI Toolkit panel.
    // Leave room for both thumbs even on a 4:3 tablet.
    internal readonly struct TouchLayout
    {
        public const int Blocked = -2, Arena = -1, Jump = 5, Camera = 6, Walk = 7;
        public const float TopBar = 94;
        public readonly float Unit;
        public readonly Vector2 Stick, Pad;
        public readonly Rect JumpButton, Health;
        readonly float width, height;
        readonly Rect items;
        const float IconSize = .96f, Step = 1.07f;

        public TouchLayout(float width,float height)
        {
            this.width = width;
            this.height = height;
            Unit = Min(100,width/12.5f);
            Stick = new Vector2(1.65f*Unit,height-1.65f*Unit);
            Pad = new Vector2(width-1.78f*Unit,height-1.78f*Unit);
            JumpButton = Square(Pad,.91f*Unit);
            float margin = .22f*Unit;
            items = new Rect(margin,margin,IconSize*Unit,(IconSize+2*Step)*Unit);
            float barWidth = (IconSize+4*Step)*Unit;
            Health = new Rect((width-barWidth)*.5f,height-1.76f*Unit,barWidth,.36f*Unit);
        }

        public static Rect Square(Vector2 center,float size) =>
            new Rect(center.x-size*.5f,center.y-size*.5f,size,size);

        public Rect Arrow(Vector2 direction) => Square(Pad+direction*Unit,.91f*Unit);

        public Rect Tile(int slot)
        {
            float size = IconSize*Unit;
            return slot<5
                ? new Rect(Health.x+slot*Step*Unit,Health.yMax+.13f*Unit,size,size)
                : new Rect(items.x,items.y+(slot-5)*Step*Unit,size,size);
        }

        public int Hit(Vector2 point)
        {
            if (point.y < TopBar || point.x < 0 || point.x >= width || point.y >= height) return Blocked;
            if (JumpButton.Contains(point)) return Jump;
            if (items.Contains(point)) return Blocked;
            if (point.y >= Health.y && point.x >= Health.x && point.x < Health.xMax)
            {
                for (int i=0;i<5;i++)
                    if (Tile(i).Contains(point)) return i;
                return Blocked; // Health and gaps between spells.
            }
            if ((point-Stick).sqrMagnitude <= 1.55f*Unit*Unit) return Camera;
            float dx = Abs(point.x-Pad.x), dy = Abs(point.y-Pad.y);
            if (Max(dx,dy) <= 1.54f*Unit && dx+dy <= 1.97f*Unit) return Walk;
            return Arena;
        }

        public Vector2 Direction(Vector2 point)
        {
            if (JumpButton.Contains(point)) return Vector2.zero;
            if (Arrow(Vector2.down).Contains(point)) return Vector2.up;
            if (Arrow(Vector2.up).Contains(point)) return Vector2.down;
            if (Arrow(Vector2.left).Contains(point)) return Vector2.left;
            if (Arrow(Vector2.right).Contains(point)) return Vector2.right;
            Vector2 d = (point-Pad)/Unit;
            // A thumb can slide between buttons to run diagonally.
            float threshold = Max(Abs(d.x),Abs(d.y))*.46f;
            return new Vector2(Abs(d.x)<threshold ? 0 : Sign(d.x),Abs(d.y)<threshold ? 0 : -Sign(d.y));
        }
    }

    internal sealed class TouchControls
    {
        // Bind a finger on contact. Crossing another button during a drag
        // never fires it, and lifting a different finger never ends the drag.
        readonly Dictionary<int,int> contacts = new Dictionary<int,int>(5);
        public Vector2 Move { get; private set; }
        public Vector2 Stick { get; private set; }
        public bool Jump { get; private set; }
        public bool Firing { get; private set; }
        public int Cast { get; private set; } = -1;
        public bool MoveChanged { get; private set; }

        public void Clear()
        {
            contacts.Clear();
            Move = Stick = Vector2.zero;
            Firing = Jump = MoveChanged = false;
            Cast = -1;
        }

        public void Read(Rect area,float scale,bool spectator,Rect navigation = default)
        {
            var layout = new TouchLayout(area.width/scale,area.height/scale);
            float tapRadius = .24f*layout.Unit*scale;
            Vector2 previous = Move;
            Move = Stick = Vector2.zero;
            Firing = Jump = false;
            Cast = -1;
            var touches = Touch.activeTouches;
            if (touches.Count==0) contacts.Clear();
            for (int i=0; i<touches.Count; ++i)
            {
                Touch t = touches[i];
                int id = t.touchId;
                Vector2 point = LocalUi.ScreenToUi(t.screenPosition,area,scale);
                if (t.began)
                {
                    if (navigation.Contains(point)) continue;
                    int hit = layout.Hit(point);
                    if (hit==TouchLayout.Blocked) continue;
                    if (spectator) hit = TouchLayout.Arena;
                    if (hit==TouchLayout.Camera && contacts.ContainsValue(hit)) continue;
                    contacts[id] = hit;
                    if (hit==TouchLayout.Jump) Jump = true;
                    if (hit>=0 && hit<5) Cast = hit;
                }
                if (!contacts.TryGetValue(id,out int control)) continue;
                if (t.ended)
                {
                    contacts.Remove(id);
                    if (control==TouchLayout.Arena && t.phase==TouchPhase.Ended &&
                        t.time-t.startTime <= .35 && (spectator || layout.Hit(point)==TouchLayout.Arena) &&
                        (t.screenPosition-t.startScreenPosition).magnitude <= tapRadius && Cast<0)
                        Cast = 0;
                    continue;
                }
                switch (control)
                {
                    case TouchLayout.Camera:
                        Stick = Vector2.ClampMagnitude((point-layout.Stick)/(.73f*layout.Unit),1);
                        break;
                    case TouchLayout.Walk:
                        Move += layout.Direction(point);
                        break;
                    case 0:
                        Firing = true;
                        break;
                    case TouchLayout.Arena:
                        if ((t.screenPosition-t.startScreenPosition).magnitude > tapRadius)
                            contacts.Remove(id);
                        break;
                }
            }
            Move = Vector2.ClampMagnitude(Move,1);
            MoveChanged = Move!=previous;
        }

        public Vector2 Look(float dt)
        {
            // Fixed stick deflection controls angular speed, independent of
            // device resolution and frame rate. A small dead zone avoids drift.
            float speed = InverseLerp(.13f,1,Stick.magnitude);
            Vector2 axis = Stick.normalized*(speed*speed*dt);
            return new Vector2(axis.x*3.4f,axis.y*1.65f);
        }
    }
}
