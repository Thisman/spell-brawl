using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SpellBrawl
{
    // IMGUI is only the renderer. The player reads the same Input System
    // pointer, keyboard and touch events in WebGL and in the Editor.
    public sealed partial class LocalUi
    {
        public Vector2 Pointer { get; private set; }
        readonly InputAction pointerButton = new InputAction("UI press",InputActionType.PassThrough,"<Pointer>/press");
        readonly Queue<(bool down,Vector2 point)> edges = new Queue<(bool,Vector2)>();
        Vector2 downAt, upAt;
        bool pressedHere, pressedNow, click, handled;
        internal bool PointerBusy => pressedHere || edges.Count!=0;
        string focus;
        bool selectAll;
        int caret;
        TouchScreenKeyboard softKeyboard;
        public bool Focused(string id) => focus==id;
        public void Focus(string id,bool select=false)
        {
            if (softKeyboard!=null) softKeyboard.active=false;
            softKeyboard=null;
            focus=id;
            selectAll=select;
            caret=int.MaxValue;
        }

        // A Game view can repaint less often than Input System updates. Capture
        // coordinates on each edge, before later mouse motion overwrites them.
        void CaptureButton(InputAction.CallbackContext context)
        {
            if(context.control.device is UnityEngine.InputSystem.Pointer device)
                edges.Enqueue((context.ReadValueAsButton(),device.position.ReadValue()));
        }

        void ReadPointer()
        {
            Pointer=ScreenToUi(GameInput.Position);
            handled=click=pressedNow=false;
            while(edges.Count>0)
            {
                var edge=edges.Dequeue();
                if(edge.down)
                {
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

        public bool Hit(Rect r)
        {
            if(!GUI.enabled || handled || !click || !r.Contains(upAt) || !r.Contains(downAt))return false;
            return handled=true;
        }

        public bool HitBackdrop(Rect panel,Rect language) =>
            !panel.Contains(downAt) && !panel.Contains(upAt) &&
            !language.Contains(downAt) && !language.Contains(upAt) && Hit(new Rect(0,0,Width,Height));

        readonly ScrollMotion motion = new ScrollMotion();
        Rect previousWindow;
        float previousHeight;

        public float Scroll(Rect window,float position,float contentHeight)
        {
            if (window!=previousWindow || contentHeight!=previousHeight)
            {
                previousWindow = window;
                previousHeight = contentHeight;
                motion.Reset();
            }
            return ScrollWindow(window,position,contentHeight,motion);
        }

        float ScrollWindow(Rect window,float position,float contentHeight,ScrollMotion movement)
        {
            float limit = Mathf.Max(0,contentHeight-window.height);
            if (!GUI.enabled || limit<=0) return Mathf.Clamp(position,0,limit);
            bool drag = pressedHere && !pressedNow && GameInput.Holding && window.Contains(downAt);
            float wheel = window.Contains(Pointer) ? GameInput.Wheel*65*Settings.ScrollSpeed : 0;
            return movement.Step(position,limit,wheel,drag ? GameInput.Delta.y/Scale : 0,drag,Time.unscaledDeltaTime);
        }

        static bool CodeCharacter(char ch) =>
            ch>='A'&&ch<='Z' || ch>='a'&&ch<='z' || ch>='0'&&ch<='9';

        internal static int NameTextSize(Rect field) => Mathf.RoundToInt(field.height*.32f);

        public string Field(Rect r, string text, int length, string name, float padding = 0, bool code = false)
        {
            bool isName=name=="MageName";
            if(GUI.enabled && pressedNow && r.Contains(downAt))
            {
                Focus(name);
                if(TouchScreenKeyboard.isSupported && GameInput.TouchCount>0)
                    softKeyboard=TouchScreenKeyboard.Open(text,TouchScreenKeyboardType.Default,false,false,false,false,"",length);
            }
            bool editing=GUI.enabled && Focused(name);
            if(editing)
            {
                caret=Mathf.Clamp(caret,0,text.Length);
                var keyboard=Keyboard.current;
                bool Modifier(Key key) => GameInput.Held(key) || GameInput.Up(key);
                bool command=keyboard!=null && (Modifier(Key.LeftCtrl) || Modifier(Key.RightCtrl) ||
                    Modifier(Key.LeftMeta) || Modifier(Key.RightMeta));
                if(command && GameInput.Down(Key.A))selectAll=true;
                if(command && GameInput.Down(Key.C) && selectAll)GUIUtility.systemCopyBuffer=text;
                if(GameInput.Down(Key.LeftArrow) || GameInput.Down(Key.RightArrow))
                {
                    bool left=GameInput.Down(Key.LeftArrow);
                    caret=selectAll ? (left?0:text.Length) : Mathf.Clamp(caret+(left?-1:1),0,text.Length);
                    selectAll=false;
                }
                bool back=GameInput.Down(Key.Backspace), del=GameInput.Down(Key.Delete);
                string insert=command ? (GameInput.Down(Key.V) ? GUIUtility.systemCopyBuffer : "") : GameInput.Text;
                if (softKeyboard!=null)
                {
                    text=softKeyboard.text;
                    if (code)
                    {
                        string filtered = "";
                        foreach (char ch in text)
                            if (filtered.Length<length && CodeCharacter(ch)) filtered += char.ToUpperInvariant(ch);
                        text = filtered;
                    }
                    caret=text.Length;
                    if(!softKeyboard.active) Focus(null);
                }
                else if(back || del || !string.IsNullOrEmpty(insert))
                {
                    if(selectAll){text="";caret=0;selectAll=false;}
                    else if(back && caret>0) text=text.Remove(--caret,1);
                    else if(del && caret<text.Length)text=text.Remove(caret,1);
                    foreach(char ch in insert??"")
                    {
                        if(text.Length>=length)break;
                        if(char.IsControl(ch) || code && !CodeCharacter(ch))continue;
                        text=text.Insert(caret++,(code ? char.ToUpperInvariant(ch) : ch).ToString());
                    }
                }
                if(GameInput.Enter || (!isName && GameInput.Down(Key.Escape)))Focus(null);
            }
            if(code)
            {
                if(editing)
                {
                    Fill(Inset(r,-6),Hex("#fff9a3"));
                    Fill(Inset(r,-3),Hex("#322353"));
                }
                Fill(r,Hex("#7765b5"));Fill(Inset(r,2),Hex("#1b1436"));
                string letters=String.IsNullOrEmpty(text) ? (length==5 ? "XXXXX" : "XXXXXX") : text;
                int step=TouchMode?Mathf.Min(42,Mathf.FloorToInt((r.width-12)/length)):32;
                for(int i=0;i<letters.Length;i++)
                    Label(new Rect(r.center.x+(i-letters.Length*.5f)*step,r.y,step,r.height),letters[i].ToString(),step,
                        text.Length==0?Hex("#808080"):Cream);
                return text;
            }
            Panel(r,editing?Gold:Hex("#9270ab"),Hex("#201534"));
            // The tall name field places its random-name button outside the text box.
            float leftInset=isName ? padding : 12, rightInset=TouchMode ? 12 : leftInset;
            Rect line=new Rect(r.x+leftInset, r.y+5,r.width-leftInset-rightInset,r.height-10);
            int size=TouchMode ? (isName ? NameTextSize(r) : 26) : 17;
            float width=TextWidth(text,size,false);
            if(TouchMode && isName && !editing && width>line.width)
            {
                size=Mathf.Max(22,Mathf.FloorToInt(size*(line.width-4)/width));
                width=TextWidth(text,size,false);
            }
            float offset=editing ? TextWidth(text.Substring(0,Mathf.Clamp(caret,0,text.Length)),size,false) : 0;
            float shift=Mathf.Max(0,offset-line.width+3);
            GUI.BeginGroup(line);
            if(editing && selectAll)Fill(new Rect(0,5,width,line.height-10),Hex("#735fa2"));
            Plain(new Rect(-shift,0,Mathf.Max(line.width,width+4),line.height),text,size,Cream,TextAnchor.MiddleLeft);
            if(editing && !selectAll && Time.unscaledTime%1<.55f)
                Fill(new Rect(offset-shift,(line.height-size-3)/2,2,size+3),Gold);
            GUI.EndGroup();
            return text;
        }
    }
}
