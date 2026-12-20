using UnityEngine;
using static UnityEngine.Mathf;

namespace SpellBrawl
{
    public sealed partial class LocalUi
    {
        enum SettingsPage { Sound, Audio, Controls }
        enum Slider { None, Master, Interface, Battle, Sensitivity, Scroll, DeathDuration }

        public bool SettingsVisible { get; private set; }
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

        void SwitchPage(SettingsPage page)
        {
            settingsPage = page;
            settingsOffset = 0;
            settingsMotion.Reset();
            activeSlider = Slider.None;
        }

        internal static Rect SettingsPanelRect(float width,float height,float screenHeight)
        {
            float h = Min(height-60,Clamp(screenHeight-128,350,452));
            return new Rect((width-540)*.5f,(height-h)*.5f,540,h);
        }

        public void DrawSettings(bool english)
        {
            if (!SettingsVisible) return;
            string T(string ru,string en) => english ? en : ru;
            var panel = SettingsPanelRect(Width,Height,Screen.height);
            // Keep the tabs in place when the controls page needs another row.
            float extra = settingsPage == SettingsPage.Controls ? 74 : 0;
            panel.height += extra;
            float x = panel.x+30, y = panel.y, width = panel.width-60;
            tooltip = null;
            Fill(new Rect(0,0,Width,Height),Hex("#0e0924c7"));
            Panel(panel);
            Heading(new Rect(x,y+26,width-60,39),T("Настройки","Settings"),26);
            if (Button(new Rect(x+width-39,y+26,39,39),"",14,sound:null,icon:Icon.X) ||
                HitBackdrop(panel,Rect.zero))
            {
                CloseSettings();
                Audio?.Play("back");
                return;
            }

            for (int i=0; i<3; ++i)
            {
                var page = (SettingsPage)i;
                string title = page switch
                {
                    SettingsPage.Sound => T("Звук","Sound"),
                    SettingsPage.Audio => T("Аудио","Audio"),
                    _ => T("Управление","Controls")
                };
                if (Button(new Rect(x+i*164,y+84,152,45),title,16,compact:true,selected:settingsPage==page))
                    SwitchPage(page);
            }

            var window = new Rect(x,y+149,width,panel.height-248);
            float total = 202+extra;
            bool small = window.height < total;
            if (small) window.width -= 18;
            if (activeSlider==Slider.None)
                settingsOffset = ScrollWindow(window,settingsOffset,total,settingsMotion);
            if (small)
            {
                float extent = window.height*window.height/total;
                Fill(new Rect(x+width-6,window.y,6,window.height),Ink);
                Fill(new Rect(x+width-6,window.y+settingsOffset*window.height/total,6,extent),Hex("#aa85d3"));
            }
            GUI.BeginGroup(window);
            float offset = -settingsOffset;
            switch (settingsPage)
            {
                case SettingsPage.Sound:
                    SettingsSlider(window,offset+12,Slider.Master,T("Общая громкость","Master volume"));
                    if (SettingsSwitch(window,offset+119,Settings.Muted,T("Выключить звук","Mute all sounds")))
                    {
                        Settings.Muted = !Settings.Muted;
                        Settings.Save();
                        Audio?.Play("click");
                    }
                    break;
                case SettingsPage.Audio:
                    SettingsSlider(window,offset+9,Slider.Interface,T("Звуки интерфейса","Interface sounds"));
                    SettingsSlider(window,offset+108,Slider.Battle,T("Звуки боя","Battle sounds"));
                    break;
                case SettingsPage.Controls:
                    SettingsSlider(window,offset,Slider.Sensitivity,T("Чувствительность камеры","Camera sensitivity"));
                    SettingsSlider(window,offset+74,Slider.Scroll,T("Скорость прокрутки и зума","Scroll and zoom speed"));
                    if (SettingsSwitch(window,offset+153,Settings.InvertY,T("Инверсия оси Y","Invert Y axis")))
                    {
                        Settings.InvertY = !Settings.InvertY;
                        Settings.Save();
                        Audio?.Play("click");
                    }
                    SettingsSlider(window,offset+210,Slider.DeathDuration,
                        T("Пауза после смерти","Delay before spectating"),T(" с"," s"));
                    break;
            }
            GUI.EndGroup();
            if (Button(new Rect(x,panel.yMax-81,width,51),T("Готово","Done"),18,true,sound:"back"))
                CloseSettings();
        }

        bool SettingsSwitch(Rect window,float y,bool on,string label)
        {
            var hit = new Rect(window.x,window.y+y,window.width,46);
            bool over = hit.Contains(Pointer) && window.Contains(Pointer);
            float top = y+11+(over ? GameInput.Holding ? 2 : -2 : 0);
            Bevel(new Rect(0,top,44,24),2,Hex(on ? "#bc91ed" : "#9187be"));
            Fill(new Rect(2,top+2,40,20),Hex(on ? "#8650c5" : "#160f31"));
            float x = on ? 23 : 3;
            Fill(new Rect(x,top+3,18,18),Hex(on ? "#ffda61" : "#e8ddff"));
            Fill(new Rect(x,top+3,18,2),Hex(on ? "#fff3ae" : "#ffffff"));
            Fill(new Rect(x,top+18,18,3),Hex(on ? "#dd7323" : "#baa6de"));
            Plain(new Rect(58,top-1,window.width-58,26),label,17,Cream,TextAnchor.MiddleLeft);
            return over && window.Contains(downAt) && Abs(downAt.y-upAt.y)<10 && Hit(hit);
        }

        internal static float SliderValue(float x, float width, bool speed)
        {
            float ratio = InverseLerp(12,width-12,x);
            return speed ? Lerp(.25f,2,ratio) : ratio;
        }

        void SettingsSlider(Rect window,float y,Slider slider,string title,string unit="%")
        {
            bool speed = slider is Slider.Sensitivity or Slider.Scroll;
            var hit = new Rect(window.x,window.y+y+25,window.width,40);
            if (pressedNow && !handled && window.Contains(downAt) && hit.Contains(downAt))
                activeSlider = slider;

            if (activeSlider==slider)
            {
                float next = SliderValue(Pointer.x-window.x,window.width,speed);
                switch (slider)
                {
                    case Slider.Master: Settings.MasterVolume = next; break;
                    case Slider.Interface: Settings.UiVolume = next; break;
                    case Slider.Battle: Settings.BattleVolume = next; break;
                    case Slider.Sensitivity: Settings.Sensitivity = next; break;
                    case Slider.Scroll: Settings.ScrollSpeed = next; break;
                    case Slider.DeathDuration: Settings.DeathDuration = RoundToInt(next*GameSettings.MaxDeathDuration); break;
                }
                if (click || !pressedHere)
                {
                    activeSlider = Slider.None;
                    handled = true;
                    Settings.Save();
                    Audio?.Play(slider==Slider.Battle ? "cast" : "click");
                }
            }

            float value = slider switch
            {
                Slider.Master => Settings.MasterVolume,
                Slider.Interface => Settings.UiVolume,
                Slider.Battle => Settings.BattleVolume,
                Slider.Sensitivity => Settings.Sensitivity,
                Slider.Scroll => Settings.ScrollSpeed,
                _ => (float)Settings.DeathDuration/GameSettings.MaxDeathDuration
            };
            var line = new Rect(0,y,window.width,25);
            Plain(line,title,17,Cream,TextAnchor.MiddleLeft);
            int amount = slider == Slider.DeathDuration ? Settings.DeathDuration : RoundToInt(100*value);
            Label(line,amount+unit,17,Gold,TextAnchor.MiddleRight);
            float ratio = speed ? InverseLerp(.25f,2,value) : value;
            float cx = Lerp(12,window.width-12,ratio);
            float cy = y+45;
            Bevel(new Rect(0,cy-7,window.width,16),3,Ink);
            Fill(new Rect(3,cy-4,window.width-6,10),Hex("#1b1333"));
            Fill(new Rect(3,cy-4,cx-3,10),Hex("#8855c4"));
            Fill(new Rect(3,cy-4,cx-3,4),Hex("#bf8bee"));
            bool hover = activeSlider==slider || window.Contains(Pointer) && hit.Contains(Pointer);
            Bevel(new Rect(cx-12,cy-14,24,30),3,Ink);
            Fill(new Rect(cx-9,cy-11,18,24),Hex("#d87324"));
            Fill(new Rect(cx-9,cy-11,18,19),hover ? Hex("#ffe983") : Gold);
            Fill(new Rect(cx-9,cy-11,18,4),Hex("#fff5bb"));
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
