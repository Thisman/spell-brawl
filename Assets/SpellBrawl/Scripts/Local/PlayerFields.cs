using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SpellBrawl
{
    // The game and the inspection galleries share the same Input System
    // pointer, keyboard and touch events in WebGL and in the Editor.
    public sealed partial class LocalUi
    {
        public Vector2 Pointer { get; private set; }
        readonly InputAction pointerButton = new InputAction("UI press",InputActionType.PassThrough,"<Pointer>/press");
        readonly Queue<(Pointer device,bool down,Vector2 point)> edges = new();
        Pointer dragPointer;
        Vector2 downAt, upAt;
        bool pressedHere, pressedNow, click, handled;
        internal bool PointerBusy => pressedHere || edges.Count!=0;
        string focus;
        public bool Focused(string id) => focus==id;
        public void Focus(string id) => focus=id;

        // A Game view can repaint less often than Input System updates. Capture
        // coordinates on each edge, before later mouse motion overwrites them.
        void CaptureButton(InputAction.CallbackContext context)
        {
            if(context.control.device is UnityEngine.InputSystem.Pointer device)
                edges.Enqueue((device,context.ReadValueAsButton(),device.position.ReadValue()));
        }

        internal bool ReleasedInside(Rect r) =>
            !handled && click && r.Contains(downAt) && r.Contains(upAt) && (handled = true);

        internal void ReadPointer()
        {
            // The device that began the press owns this drag, even if a
            // different pointer moves over the panel in the meantime.
            if (pressedHere && !dragPointer.added) pressedHere=false;
            Pointer=ScreenToUi(pressedHere ? dragPointer.position.ReadValue() : GameInput.Position);
            handled=click=pressedNow=false;
            while(edges.Count>0)
            {
                var edge=edges.Dequeue();
                if (!edge.device.added || pressedHere && edge.device != dragPointer) continue;
                if(edge.down)
                {
                    dragPointer=edge.device;
                    downAt=ScreenToUi(edge.point);
                    pressedNow=pressedHere=true;
                    Focus(null);
                }
                else if(pressedHere)
                {
                    upAt=ScreenToUi(edge.point);
                    pressedHere=false;
                    click=true;
                    break;
                }
            }
            if(click)Pointer=upAt;
            else if(pressedNow)Pointer=downAt;
        }

        internal bool ReleasedOutside(Rect panel,Rect except) =>
            !panel.Contains(downAt) && !panel.Contains(upAt) && !except.Contains(downAt) &&
            !except.Contains(upAt) && ReleasedInside(new Rect(0,0,Width,Height));

        internal static bool CodeCharacter(char ch) =>
            ch>='A'&&ch<='Z' || ch>='a'&&ch<='z' || ch>='0'&&ch<='9';

    }
}
