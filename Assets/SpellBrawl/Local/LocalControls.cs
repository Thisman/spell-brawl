using UnityEngine;
using UnityEngine.InputSystem;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;
using static UnityEngine.Mathf;
using static SpellBrawl.LocalUi;

namespace SpellBrawl
{
    public sealed partial class LocalGame
    {
        bool hadLock, blocked, touchMode, mouseFire;
        int padFinger = -1, cameraFinger = -1, fireFinger = -1, pressedSlot = -1;
        bool pressedJump;
        Vector2 pad, move;
        double nextInput;
        Vector3 contact;
        float hitAt = -1, hurtAt = -1;

        // Desktop WebGL may advertise touch even with only a mouse connected.
        bool ShowTouchHud => touchMode || Application.isMobilePlatform || GameInput.Touching;
        bool CanControl => !Dying && !overlay && !ui.SettingsVisible && scores == null && !leaving && popup == Popup.None && Application.isFocused;
        Vector3 AimCursor => look || touchMode ? new Vector3(Screen.width*.5f, Screen.height*.59f) : (Vector3)GameInput.Position;

        void ClearControls()
        {
            padFinger = cameraFinger = fireFinger = pressedSlot = -1;
            pressedJump = mouseFire = false;
            move = Vector2.zero;
            nextInput = 0;
        }

        void NextSpectator()
        {
            for (int i = 0; i < frame.players.Length; ++i)
            {
                watch = (watch+1)%frame.players.Length;
                if (Actor.alive) break;
            }
        }

        // Navigation uses the menu matrix. The combat overlay and touchscreen
        // use physical pixels, so restore those coordinates for combat taps.
        public static int ControlAt(Vector2 point, float width, float height, bool touch, float scale=1)
        {
            if (point.x > width-285 && point.y < 73) return -2;
            var screen = point*scale;
            if (touch && JumpTile(width*scale,height*scale).Contains(screen)) return 5;
            for (int i = 0; i < 5; i++)
            {
                var tile = SpellTile(i,width*scale,height*scale,touch);
                if (tile.Contains(screen)) return i;
                if (!touch && screen.y >= tile.yMax && screen.y < tile.yMax+14 &&
                    Abs(screen.x-tile.center.x) <= (i == 0 ? 21 : 14)) return i;
            }
            return -1;
        }

        static int Slot(Vector2 screen, bool touch)
        {
            float scale = Scale;
            return ControlAt(new Vector2(screen.x,Screen.height-screen.y)/scale,
                Screen.width/scale,Screen.height/scale,touch,scale);
        }

        void TouchControl()
        {
            touchMode = true;
            var touches = Touch.activeTouches;
            for (int i = 0; i < touches.Count; i++)
            {
                Touch t = touches[i];
                int finger = t.touchId;
                if (t.phase == TouchPhase.Began)
                {
                    int control = Slot(t.screenPosition,true);
                    if (control == -2) continue;
                    if (!Me.alive) { NextSpectator(); continue; }
                    if (control == 5) pressedJump = true;
                    else if (control >= 0)
                    {
                        if (control == 0) fireFinger = finger;
                        pressedSlot = control;
                    }
                    else if (t.screenPosition.x < Screen.width*.42f) { padFinger = finger; pad = t.screenPosition; }
                    else cameraFinger = finger;
                }
                if (t.phase is TouchPhase.Ended or TouchPhase.Canceled)
                {
                    if (finger == fireFinger) fireFinger = -1;
                    if (finger == cameraFinger) cameraFinger = -1;
                    if (finger == padFinger) { padFinger = -1; move = Vector2.zero; }
                    continue;
                }
                if (finger == padFinger)
                {
                    Vector2 delta = (t.screenPosition-pad)/35;
                    move = new Vector2(Clamp(delta.x,-1,1),Clamp(delta.y,-1,1));
                }
                if (finger == cameraFinger && t.phase == TouchPhase.Moved)
                {
                    var movement = ui.Settings.LookDelta(t.delta);
                    yaw += movement.x*.0044f*1.7f;
                    pitch -= movement.y*.0028f*1.7f;
                }
            }
        }

        static Rect JumpTile(float width,float height)
        {
            float unit = 1.7f*HudSize(width,height);
            return new Rect(width-3.7f*unit,height-7*unit,2.3f*unit,2.3f*unit);
        }

        void ShowTouchControls(float width,float height)
        {
            Vector2 origin = padFinger >= 0 ? new Vector2(pad.x,height-pad.y) : new Vector2(width*.13f,height*.80f);
            var nub = origin + new Vector2(move.x,-move.y)*30;
            var border = Hex("#ffffff91");
            var body = Hex("#22143463");
            HudPanel(new Rect(origin.x-45,origin.y-45,90,90),border,body);
            ui.Bevel(new Rect(nub.x-20,nub.y-20,40,40),6,Hex("#ffffff87"));
            var jump = JumpTile(width,height);
            HudPanel(jump,border,body);
            ui.Plain(jump,"↑",RoundToInt(1.7f*HudSize(width,height)),Color.white);
        }

        void CameraControl(float dt)
        {
            pressedSlot = -1;
            pressedJump = false;
            if (GameInput.Down(Key.V)) { look = !look; MouseMode(look); }
            bool capture = Cursor.lockState == CursorLockMode.Locked;
            if (hadLock && !capture && look) { ToggleMenu(); return; }
            hadLock = capture;
            int edge = 0;
            if (GameInput.Touching) TouchControl();
            else
            {
                if (touchMode && GameInput.Pressed) touchMode = false;
                if (!GameInput.Holding) mouseFire = false;
                int control = capture ? -1 : Slot(GameInput.Position,ShowTouchHud);
                if (GameInput.Pressed && control != -2)
                {
                    if (!Me.alive) NextSpectator();
                    else if (control == 5) pressedJump = true;
                    else
                    {
                        mouseFire = control <= 0;
                        if (control >= 0) pressedSlot = control;
                    }
                    if (control < 0 && look && !capture) MouseMode(true);
                }
                if ((look && control == -1 && !touchMode) || GameInput.Turning)
                {
                    float sensitivity = look ? 1f : 1.2f;
                    var movement = ui.Settings.LookDelta(GameInput.Delta);
                    yaw += movement.x*.0044f*sensitivity;
                    pitch -= movement.y*.0028f*sensitivity;
                    float x = GameInput.Position.x;
                    if (!capture && look && Mouse.current != null && x >= 0 && x <= Screen.width)
                        edge = x < 5 ? -1 : x > Screen.width-6 ? 1 : 0;
                }
            }
            yaw += dt*2.35f*(AxisKey(Key.RightArrow)-AxisKey(Key.LeftArrow)+edge);
            pitch = Clamp(pitch+dt*(AxisKey(Key.DownArrow)-AxisKey(Key.UpArrow)), .11f, 1.10f);
            float scroll = GameInput.Wheel;
            if (scroll != 0) zoom = Clamp(zoom-Sign(scroll)*.095f*ui.Settings.ScrollSpeed, .7f, 1.48f);
            if (GameInput.Down(Key.C))
            {
                yaw = Atan2((float)-Actor.x, (float)Actor.z);
                pitch = .37f;
            }
        }

        void ReadInput()
        {
            float right = AxisKey(Key.D)-AxisKey(Key.A)+move.x, forward = AxisKey(Key.W)-AxisKey(Key.S)+move.y;
            input.x = right*Cos(yaw) + forward*Sin(yaw);
            input.z = right*Sin(yaw) - forward*Cos(yaw);
            input.jump = pressedJump || GameInput.Down(Key.Space);
            bool immediate = input.jump || pressedSlot >= 0 || GameInput.Pressed ||
                GameInput.Down(Key.W) || GameInput.Down(Key.A) || GameInput.Down(Key.S) || GameInput.Down(Key.D) ||
                GameInput.Up(Key.W) || GameInput.Up(Key.A) || GameInput.Up(Key.S) || GameInput.Up(Key.D);
            if (Now >= nextInput || immediate)
            {
                Send(pressedSlot >= 0 ? pressedSlot : mouseFire || fireFinger >= 0 ? 0 : -1);
                nextInput = Now + Match.Tick;
            }
            for (int i = 0; i < spells.Length; ++i)
                if (GameInput.Down(spells[i])) Send(i+1);
        }
    }
}
