using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace SpellBrawl
{
    // Indices 0..4 match cast slots. Mouse buttons use negative values outside Key.
    internal sealed class CombatBindings
    {
        internal const int Attack = 0, Jump = 5;
        internal const Key Left = (Key)(-1), Right = (Key)(-2), Middle = (Key)(-3),
            Back = (Key)(-4), Forward = (Key)(-5);
        static readonly Key[] defaults = { Left, Key.Q, Key.E, Key.F, Key.R, Key.Space };
        readonly Key[] keys = new Key[defaults.Length];
        readonly string prefix;

        internal CombatBindings(string prefix)
        {
            this.prefix = prefix+"binding.";
            for (int i=0;i<keys.Length;i++)
            {
                var key = (Key)PlayerPrefs.GetInt(this.prefix+i,(int)defaults[i]);
                if (!Allowed(key) || Array.IndexOf(keys,key,0,i)>=0)
                {
                    defaults.CopyTo(keys,0);
                    return;
                }
                keys[i] = key;
            }
        }

        internal Key this[int slot] => keys[slot];
        internal int Slot(Key key) => Array.IndexOf(keys,key);

        static bool Allowed(Key key) => key switch
        {
            Key.W or Key.A or Key.S or Key.D or Key.V or Key.C or Key.M => false,
            >= Key.A and <= Key.Digit0 => true,
            Key.Space or Key.LeftShift or Key.RightShift or Key.LeftCtrl or Key.RightCtrl => true,
            Left or Right or Middle or Back or Forward => true,
            _ => false
        };

        internal bool Assign(int slot,Key key)
        {
            if (!Allowed(key)) return false;
            int other = Slot(key);
            if (other>=0) keys[other] = keys[slot];
            keys[slot] = key;
            Save();
            return true;
        }

        internal void Reset()
        {
            defaults.CopyTo(keys,0);
            Save();
        }

        void Save()
        {
            for (int i=0;i<keys.Length;i++) PlayerPrefs.SetInt(prefix+i,(int)keys[i]);
            PlayerPrefs.Save();
        }

        static ButtonControl Button(Key key) => key switch
        {
            Left => Mouse.current?.leftButton,
            Right => Mouse.current?.rightButton,
            Middle => Mouse.current?.middleButton,
            Back => Mouse.current?.backButton,
            Forward => Mouse.current?.forwardButton,
            _ => Keyboard.current?[key]
        };

        // A left click is routed separately, after hit testing the HUD.
        internal bool Down(int slot) => keys[slot]!=Left && Button(keys[slot])?.wasPressedThisFrame==true;
        internal bool HoldingAttack => keys[Attack]!=Left && Button(keys[Attack])?.isPressed==true;
        internal bool Turning => Slot(Right)<0 && Mouse.current?.rightButton.isPressed==true ||
                                 Slot(Middle)<0 && Mouse.current?.middleButton.isPressed==true;

        internal static Key ReadPress()
        {
            if (Keyboard.current is { } keyboard)
                foreach (var key in keyboard.allKeys)
                    if (key.wasPressedThisFrame) return key.keyCode;
            for (Key key=Right;key>=Forward;key--)
                if (Button(key)?.wasPressedThisFrame==true) return key;
            return Key.None;
        }

        internal string Label(int slot,bool english,bool compact=false) => keys[slot] switch
        {
            Left => english ? "LMB" : "ЛКМ",
            Right => english ? "RMB" : "ПКМ",
            Middle => english ? "MMB" : "СКМ",
            Back => "M4",
            Forward => "M5",
            Key.Space => compact ? "Spc" : english ? "Space" : "Пробел",
            Key.LeftShift => compact ? "LSh" : "L Shift",
            Key.RightShift => compact ? "RSh" : "R Shift",
            Key.LeftCtrl => compact ? "LCtrl" : "L Ctrl",
            Key.RightCtrl => compact ? "RCtrl" : "R Ctrl",
            >= Key.Digit1 and <= Key.Digit0 => ((keys[slot]-Key.Digit1+1)%10).ToString(),
            _ => keys[slot].ToString()
        };
    }
}
