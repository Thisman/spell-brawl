using UnityEngine;
using UnityEngine.InputSystem;
using static UnityEngine.Mathf;
using static SpellBrawl.LocalUi;

namespace SpellBrawl
{
    public sealed partial class LocalGame
    {
        readonly TouchControls touch = new TouchControls();
        bool hadLock, blocked, mouseFire, mouseJump, prefersMouse;
        int pressedSlot = -1;
        double nextInput;
        Vector3 contact;
        float hitAt = -1, hurtAt = -1;

        bool ShowTouchHud => ui.TouchMode;
        bool CanControl => !Dying && !overlay && !ui.SettingsVisible && scores == null && !leaving && popup == Popup.None && Application.isFocused;
        Vector3 AimCursor => look || ShowTouchHud ? new Vector3(Screen.width*.5f, Screen.height*.59f) : (Vector3)GameInput.Position;

        void UpdateInputMode()
        {
            // A hybrid browser may report a coarse pointer even with a mouse.
            // A desktop touch event alone must never turn on the mobile HUD.
            bool mobile = Mobile;
            if (!mobile && !ShowTouchHud) return;
            if (GameInput.Touching) prefersMouse = false;
            else if (GameInput.Pressed || GameInput.Turning || (frame!=null &&
                    (GameInput.Down(Key.W) || GameInput.Down(Key.A) || GameInput.Down(Key.S) || GameInput.Down(Key.D))))
                prefersMouse = true;
            bool useTouch = mobile && !prefersMouse;
            if (useTouch == ShowTouchHud) return;
            // Let the menu finish handling a press before switching input.
            if (ui.PointerBusy && (frame==null || !CanControl ||
                NavigationBounds.Contains(ui.ScreenToUi(GameInput.Position)))) return;
            ui.TouchMode = useTouch;
            ClearControls();
            if (useTouch) MouseMode();
        }

        void ClearControls()
        {
            touch.Clear();
            pressedSlot = -1;
            mouseJump = false;
            mouseFire = false;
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

        void CameraControl(float dt)
        {
            pressedSlot = -1;
            mouseJump = false;
            if (hud?.Root.panel == null) return;
            if (ShowTouchHud)
            {
                touch.Read(hud,ScreenArea,ui.Scale,!Me.alive,NavigationBounds);
                if (!Me.alive)
                {
                    if (touch.Cast==0) NextSpectator();
                    return;
                }
                pressedSlot = touch.Cast;
                var turn = ui.Settings.LookDelta(touch.Look(dt));
                yaw += turn.x;
                pitch = Clamp(pitch+turn.y,.11f,1.10f);
                return;
            }

            if (GameInput.Down(Key.V)) { look = !look; MouseMode(look); }
            bool capture = Cursor.lockState == CursorLockMode.Locked;
            if (hadLock && !capture && look) { ToggleMenu(); return; }
            hadLock = capture;
            int edge = 0;
            if (!GameInput.Holding) mouseFire = false;
            int control = capture ? HudBindings.Arena : hud.Hit(ui.ScreenToUi(GameInput.Position),false,NavigationBounds);
            if (GameInput.Pressed && control != HudBindings.Blocked)
            {
                if (!Me.alive) NextSpectator();
                else
                {
                    int slot = control==HudBindings.Arena ? ui.Settings.Bindings.Slot(CombatBindings.Left) : control;
                    mouseFire = slot==CombatBindings.Attack;
                    mouseJump = slot==CombatBindings.Jump;
                    if (!mouseJump) pressedSlot = slot;
                }
                if (control < 0 && look && !capture) MouseMode(true);
            }
            if ((look && control == HudBindings.Arena) || ui.Settings.Bindings.Turning)
            {
                float sensitivity = look ? 1f : 1.2f;
                var movement = ui.Settings.LookDelta(GameInput.Delta);
                yaw += movement.x*.0044f*sensitivity;
                pitch -= movement.y*.0028f*sensitivity;
                float x = GameInput.Position.x;
                if (!capture && look && Mouse.current != null && x >= 0 && x <= Screen.width)
                    edge = x < 5 ? -1 : x > Screen.width-6 ? 1 : 0;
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
            float right = AxisKey(Key.D)-AxisKey(Key.A)+touch.Move.x, forward = AxisKey(Key.W)-AxisKey(Key.S)+touch.Move.y;
            input.x = right*Cos(yaw) + forward*Sin(yaw);
            input.z = right*Sin(yaw) - forward*Cos(yaw);
            var bindings = ui.Settings.Bindings;
            input.jump = touch.Jump || mouseJump || bindings.Down(CombatBindings.Jump);
            bool attack = bindings.Down(CombatBindings.Attack);
            bool immediate = attack || input.jump || pressedSlot >= 0 || touch.MoveChanged || GameInput.Pressed ||
                GameInput.Down(Key.W) || GameInput.Down(Key.A) || GameInput.Down(Key.S) || GameInput.Down(Key.D) ||
                GameInput.Up(Key.W) || GameInput.Up(Key.A) || GameInput.Up(Key.S) || GameInput.Up(Key.D);
            if (Now >= nextInput || immediate)
            {
                bool firing = mouseFire || touch.Firing || attack || bindings.HoldingAttack;
                Send(pressedSlot >= 0 ? pressedSlot : firing ? CombatBindings.Attack : -1);
                nextInput = Now + Match.Tick;
            }
            for (int i = 1; i <= 4; ++i)
                if (bindings.Down(i)) Send(i);
        }
    }
}
