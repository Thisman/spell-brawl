using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.InputSystem.LowLevel;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace SpellBrawl
{
    // One screen-space pointer for menus and galleries. Match controls read all
    // EnhancedTouch fingers separately so moving, aiming and casting can overlap.
#if UNITY_6000_7_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public static class GameInput
    {
        static Keyboard typing;
        static int primary;
        static bool enabled, previousMerging;
        public static string Text { get; private set; } = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void Enable()
        {
            if (enabled || Application.isBatchMode && !Application.isEditor) return;
            enabled=true;
            // Mouse-up and the first move after it have identical button
            // states. Keep them separate so the UI gets the release position.
            previousMerging=InputSystem.settings.disableRedundantEventsMerging;
            InputSystem.settings.disableRedundantEventsMerging=true;
            EnhancedTouchSupport.Enable();
            InputSystem.onBeforeUpdate+=BeforeUpdate;
            Application.quitting+=Disable;
#if UNITY_EDITOR
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload+=Disable;
#endif
            Listen(Keyboard.current);
        }

        public static void Disable()
        {
            if (!enabled) return;
            enabled=false;
            InputSystem.onBeforeUpdate-=BeforeUpdate;
            Application.quitting-=Disable;
#if UNITY_EDITOR
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload-=Disable;
#endif
            InputSystem.settings.disableRedundantEventsMerging=previousMerging;
            Listen(null);
            EnhancedTouchSupport.Disable();
            Text="";
            primary=0;
        }

        static void Listen(Keyboard keyboard)
        {
            if (keyboard==typing) return;
            if (typing!=null) typing.onTextInput-=OnText;
            typing=keyboard;
            if (typing!=null) typing.onTextInput+=OnText;
        }

        static void BeforeUpdate()
        {
            if (InputState.currentUpdateType is InputUpdateType.BeforeRender or InputUpdateType.Editor) return;
            Text="";
            Listen(Keyboard.current);
        }

        static void OnText(char c)
        {
            if (!char.IsControl(c)) Text+=c;
        }

        public static bool Down(Key key) => Keyboard.current?[key].wasPressedThisFrame==true;
        public static bool Held(Key key) => Keyboard.current?[key].isPressed==true;
        public static bool Up(Key key) => Keyboard.current?[key].wasReleasedThisFrame==true;
        public static bool Enter => Down(Key.Enter) || Down(Key.NumpadEnter);
        public static int TouchCount => EnhancedTouchSupport.enabled ? Touch.activeTouches.Count : 0;
        public static bool Touching => TouchCount!=0;
        public static bool Turning => Mouse.current?.rightButton.isPressed==true || Mouse.current?.middleButton.isPressed==true;

        static bool Primary(out Touch touch)
        {
            touch=default;
            if (!Touching) { primary=0; return false; }
            var fingers=Touch.activeTouches;
            for (int i=0;i<fingers.Count;i++)
            {
                if (fingers[i].touchId!=primary) continue;
                touch=fingers[i];
                return true;
            }
            // A second finger must not inherit a menu drag after the first lifts.
            for (int i=0;i<fingers.Count;i++)
            {
                if (!fingers[i].began) continue;
                touch=fingers[i];
                primary=touch.touchId;
                return true;
            }
            primary=0;
            return false;
        }

        public static Vector2 Position => Primary(out var t) ? t.screenPosition : Mouse.current?.position.ReadValue() ?? Vector2.zero;
        public static Vector2 Delta => Primary(out var t) ? t.delta : Mouse.current?.delta.ReadValue() ?? Vector2.zero;
        public static bool Pressed => Primary(out var t) ? t.began : Mouse.current?.leftButton.wasPressedThisFrame==true;
        public static bool Released => Primary(out var t) ? t.ended : Mouse.current?.leftButton.wasReleasedThisFrame==true;
        public static bool Holding => Primary(out var t) ? t.inProgress : Mouse.current?.leftButton.isPressed==true;
        public static float Wheel
        {
            get
            {
                float y=Mouse.current?.scroll.ReadValue().y ?? 0;
                return y==0 ? 0 : Mathf.Sign(y);
            }
        }
    }
}
