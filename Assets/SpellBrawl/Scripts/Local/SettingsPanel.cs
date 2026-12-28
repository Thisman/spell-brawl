using UnityEngine;
using static UnityEngine.Mathf;

namespace SpellBrawl
{
    public sealed partial class LocalUi
    {
        internal enum SettingsPage { Sound, Graphics, Controls }
        internal enum Slider { None, Master, Interface, Battle, Sensitivity, Scroll }

        public bool SettingsVisible { get; private set; }
        internal SettingsPage Page => settingsPage;
        SettingsPage settingsPage;
        Slider activeSlider;
        float settingsOffset;
        bool scrolled;
        readonly ScrollMotion settingsMotion = new ScrollMotion();

        internal int BindingSlot { get; private set; } = -1;
        internal bool InvalidBinding { get; private set; }

        internal bool CancelBinding()
        {
            bool waiting = BindingSlot>=0;
            BindingSlot = -1;
            InvalidBinding = false;
            return waiting;
        }

        internal void SelectBinding(int slot)
        {
            if (BindingSlot==slot) AcceptBinding(CombatBindings.Left);
            else
            {
                InvalidBinding = false;
                BindingSlot = slot;
            }
        }

        internal void AcceptBinding(UnityEngine.InputSystem.Key key)
        {
            if (Settings.Bindings.Assign(BindingSlot,key)) CancelBinding();
            else InvalidBinding = true;
        }

        public void OpenSettings()
        {
            if (SettingsVisible) return;
            Focus(null);
            SettingsVisible = true;
            SwitchPage(SettingsPage.Sound);
        }

        public void CloseSettings()
        {
            if (!SettingsVisible) return;
            CancelBinding();
            SettingsVisible = false;
            activeSlider = Slider.None;
            pressedHere = pressedNow = click = false;
            edges.Clear();
            Settings.Save();
        }

        internal void SwitchPage(SettingsPage page)
        {
            CancelBinding();
            settingsPage = page;
            settingsOffset = 0;
            scrolled = false;
            settingsMotion.Reset();
            activeSlider = Slider.None;
        }

        internal float ScrollSettings(Rect window,float contentHeight)
        {
            float limit=Max(0,contentHeight-window.height);
            if (limit==0) settingsOffset=0;
            else if (activeSlider==Slider.None)
            {
                bool drag=pressedHere && !pressedNow && GameInput.Holding && window.Contains(downAt);
                if (drag && Abs(Pointer.y-downAt.y)>6) scrolled = true;
                if (pressedNow) scrolled = false;
                if (click && scrolled) handled = true;
                float wheel=window.Contains(Pointer) ? GameInput.Wheel*65*Settings.ScrollSpeed : 0;
                settingsOffset=settingsMotion.Step(settingsOffset,limit,wheel,
                    drag ? GameInput.Delta.y/Scale : 0,drag,Time.unscaledDeltaTime);
            }
            return settingsOffset;
        }

        internal static float SliderValue(float x, float width, bool speed)
        {
            float ratio = InverseLerp(0,width,x);
            return speed ? Lerp(.25f,2,ratio) : ratio;
        }

        // Both the game document and gallery inspector use the same pointer
        // capture, rounding and single save on release.
        internal float UpdateSettingsSlider(Rect window,Rect hit,Rect range,Slider slider)
        {
            bool speed = slider is Slider.Sensitivity or Slider.Scroll;
            if (pressedNow && !handled && range.width>0 && window.Contains(downAt) && hit.Contains(downAt))
                activeSlider = slider;

            if (activeSlider==slider)
            {
                float next = SliderValue(Pointer.x-range.x,range.width,speed);
                switch (slider)
                {
                    case Slider.Master: Settings.MasterVolume = next; break;
                    case Slider.Interface: Settings.UiVolume = next; break;
                    case Slider.Battle: Settings.BattleVolume = next; break;
                    case Slider.Sensitivity: Settings.Sensitivity = next; break;
                    case Slider.Scroll: Settings.ScrollSpeed = next; break;
                }
                if (click || !pressedHere)
                {
                    activeSlider = Slider.None;
                    handled = true;
                    Settings.Save();
                    Audio?.Play(slider==Slider.Battle ? "cast" : "click");
                }
            }

            return slider switch
            {
                Slider.Master => Settings.MasterVolume,
                Slider.Interface => Settings.UiVolume,
                Slider.Battle => Settings.BattleVolume,
                Slider.Sensitivity => Settings.Sensitivity,
                Slider.Scroll => Settings.ScrollSpeed,
                _ => throw new System.ArgumentOutOfRangeException(nameof(slider))
            };
        }

    }

    // Wheel steps accumulate into a target; dragging stays directly under the finger.
    internal sealed class ScrollMotion
    {
        float target, last;

        public void Reset() => target = last = 0;

        public float Step(float position,float limit,float wheel,float drag,bool dragging,float dt)
        {
            if (position!=last) target = position;
            target = Clamp(dragging ? position+drag : target-wheel,0,limit);
            float result = dragging ? target : Lerp(position,target,1-Exp(-17*dt));
            if (Abs(target-result)<.2f) result = target;
            return last = Clamp(result,0,limit);
        }
    }
}
