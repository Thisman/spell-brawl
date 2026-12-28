using System.Collections.Generic;
using UnityEngine;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;
using static UnityEngine.Mathf;
using Hud = SpellBrawl.LocalGame.HudBindings;

namespace SpellBrawl
{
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

        public void Read(Hud hud,Rect area,float scale,bool spectator,Rect navigation = default)
        {
            // Gesture tolerance follows the rendered size of the attack button.
            float tapRadius = .38f*hud.Bounds("attack").width*scale;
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
                    int hit = hud.Hit(point,true,navigation);
                    if (hit==Hud.Blocked) continue;
                    if (spectator) hit = Hud.Arena;
                    if (hit==Hud.Camera && contacts.ContainsValue(hit)) continue;
                    contacts[id] = hit;
                    if (hit==Hud.Jump) Jump = true;
                    if (hit>=0 && hit<5) Cast = hit;
                }
                if (!contacts.TryGetValue(id,out int control)) continue;
                if (t.ended)
                {
                    contacts.Remove(id);
                    if (control==Hud.Arena && t.phase==TouchPhase.Ended &&
                        t.time-t.startTime <= .35 && (spectator || hud.Hit(point,true,navigation)==Hud.Arena) &&
                        (t.screenPosition-t.startScreenPosition).magnitude <= tapRadius && Cast<0)
                        Cast = 0;
                    continue;
                }
                switch (control)
                {
                    case Hud.Camera:
                        Stick = Vector2.ClampMagnitude((point-hud.Bounds("camera-stick").center)/hud.StickTravel,1);
                        break;
                    case Hud.Walk:
                        Move += hud.Direction(point);
                        break;
                    case 0:
                        Firing = true;
                        break;
                    case Hud.Arena:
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
