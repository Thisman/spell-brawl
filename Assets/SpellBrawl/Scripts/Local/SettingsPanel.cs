using UnityEngine;
using static UnityEngine.Mathf;

namespace SpellBrawl
{
    internal readonly struct TouchSettingsLayout
    {
        public readonly Rect Panel, Title, Done, Close, Body;
        readonly float gap;

        public TouchSettingsLayout(float width,float height,float touchSize)
        {
            float w = Min(width-24,1480), h = Min(height-30,820);
            Panel = new Rect((width-w)*.5f,(height-h)*.5f-3,w,h);
            float size = Max(78,touchSize);
            gap = Min(size/6,(h-5*size)/6);
            float pad = Min(24,(h-5*size-4*gap)/2);
            float left = Panel.x+pad, top = Panel.y+pad;
            Close = new Rect(Panel.xMax-pad-size,top,size,size);
            Done = new Rect(Close.x-gap-.26f*w,top,.26f*w,size);
            Title = new Rect(left,top,Done.x-left-gap,size);
            float x = left+.31f*w+2*gap;
            Body = new Rect(x,Close.yMax+gap,Close.xMax-x,h-size-gap-2*pad);
        }

        public Rect Tab(int index)
        {
            float h = (Body.height-2*gap)/3;
            return new Rect(Title.x,Body.y+index*(h+gap),Body.x-Title.x-2*gap,h);
        }

        public Rect Row(int index,int count)
        {
            float h = (Body.height-(count-1)*gap)/count;
            return new Rect(Body.x,Body.y+index*(h+gap),Body.width,h);
        }
    }

    public sealed partial class LocalUi
    {
        internal enum SettingsPage { Sound, Graphics, Controls }
        internal enum Slider { None, Master, Interface, Battle, Sensitivity, Scroll }

        public bool SettingsVisible { get; private set; }
        internal SettingsPage Page => settingsPage;
        SettingsPage settingsPage;
        Slider activeSlider;
        float settingsOffset;
        readonly ScrollMotion settingsMotion = new ScrollMotion();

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
            SettingsVisible = false;
            activeSlider = Slider.None;
            pressedHere = pressedNow = click = false;
            edges.Clear();
            Settings.Save();
        }

        internal void SwitchPage(SettingsPage page)
        {
            settingsPage = page;
            settingsOffset = 0;
            settingsMotion.Reset();
            activeSlider = Slider.None;
        }

        internal static Rect SettingsPanelRect(float width,float height)
        {
            float h = Min(height-60,520);
            return new Rect((width-540)*.5f,(height-h)*.5f,540,h);
        }

        internal bool DismissSettings(Rect panel) => !panel.Contains(downAt) && !panel.Contains(upAt) &&
            ReleasedInside(new Rect(0,0,Width,Height));

        internal float ScrollSettings(Rect window,float contentHeight)
        {
            float limit=Max(0,contentHeight-window.height);
            if (limit==0) settingsOffset=0;
            else if (activeSlider==Slider.None)
            {
                bool drag=pressedHere && !pressedNow && GameInput.Holding && window.Contains(downAt);
                float wheel=window.Contains(Pointer) ? GameInput.Wheel*65*Settings.ScrollSpeed : 0;
                settingsOffset=settingsMotion.Step(settingsOffset,limit,wheel,
                    drag ? GameInput.Delta.y/Scale : 0,drag,Time.unscaledDeltaTime);
            }
            return settingsOffset;
        }

        internal static float SliderValue(float x, float width, bool speed,float inset=12)
        {
            float ratio = InverseLerp(inset,width-inset,x);
            return speed ? Lerp(.25f,2,ratio) : ratio;
        }

        // Both the game document and gallery inspector use the same pointer
        // capture, rounding and single save on release.
        internal float UpdateSettingsSlider(Rect window,Rect hit,Slider slider)
        {
            bool speed = slider is Slider.Sensitivity or Slider.Scroll;
            float half = TouchMode ? 20 : 12;
            if (pressedNow && !handled && window.Contains(downAt) && hit.Contains(downAt))
                activeSlider = slider;

            if (activeSlider==slider)
            {
                float next = SliderValue(Pointer.x-window.x,window.width,speed,half);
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
