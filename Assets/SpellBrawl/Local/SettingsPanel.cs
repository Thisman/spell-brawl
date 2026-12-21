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
        enum SettingsPage { Sound, Graphics, Controls }
        enum Slider { None, Master, Interface, Battle, Sensitivity, Scroll }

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

        internal static Rect SettingsPanelRect(float width,float height)
        {
            float h = Min(height-60,520);
            return new Rect((width-540)*.5f,(height-h)*.5f,540,h);
        }

        public void DrawSettings(bool english)
        {
            if (!SettingsVisible) return;
            string T(string ru,string en) => english ? en : ru;
            var touch = TouchMode ? new TouchSettingsLayout(Width,Height,TouchSize) : default;
            var panel = TouchMode ? touch.Panel : SettingsPanelRect(Width,Height);
            float x = panel.x+30, y = panel.y, width = panel.width-60;
            tooltip = null;
            Fill(new Rect(0,0,Width,Height),Hex("#0e0924c7"));
            Panel(panel);
            int button = TouchMode ? TouchFont(27,14) : 16;
            Heading(TouchMode ? touch.Title : new Rect(x,y+26,width-60,39),T("Настройки","Settings"),TouchMode ? TouchFont(34,15) : 26);
            if (Button(TouchMode ? touch.Close : new Rect(x+width-39,y+26,39,39),"",TouchMode ? button : 14,sound:null,icon:Icon.X) ||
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
                    SettingsPage.Graphics => T("Графика","Graphics"),
                    _ => T("Управление","Controls")
                };
                if (Button(TouchMode ? touch.Tab(i) : new Rect(x+i*164,y+84,152,45),title,button,
                    compact:true,selected:settingsPage==page))
                    SwitchPage(page);
            }

            var window = TouchMode ? touch.Body : new Rect(x,y+149,width,panel.height-248);
            if (settingsPage == SettingsPage.Graphics) DrawResolution(window,english);
            else DrawSliders(window,english,touch);

            if (Button(TouchMode ? touch.Done : new Rect(x,panel.yMax-81,width,51),T("Готово","Done"),
                TouchMode ? button : 18,true,sound:"back"))
                CloseSettings();
        }

        void DrawResolution(Rect window,bool english)
        {
            string T(string ru,string en) => english ? en : ru;
            float center = window.center.y;
            float side = TouchMode ? Max(84,TouchSize) : 48;
            float inset = side+(TouchMode ? side/6 : 12);
            var display = new Rect(window.x+inset,center-side*.5f,window.width-2*inset,side);
            Label(new Rect(window.x,display.y-(TouchMode ? 92 : 50),window.width,TouchMode ? 56 : 32),
                T("Разрешение экрана","Screen resolution"),TouchMode ? TouchFont(28,14) : 20);
            int arrow = TouchMode ? TouchFont(29,15) : 17;
            bool previous = Button(new Rect(window.x,display.y,side,side),"",arrow,icon:Icon.ChevronLeft);
            bool next = Button(new Rect(window.xMax-side,display.y,side,side),"",arrow,icon:Icon.ChevronRight);
            if (previous || next)
            {
                Settings.StepResolution(previous ? -1 : 1);
                Settings.Save();
            }
            var size = Settings.ResolutionSize;
            string value = size.x+" × "+size.y;
            if (Settings.ResolutionHeight==0) value = T("Как у экрана","Native")+" · "+value;
            Panel(display,Purple,Hex("#1b1333"));
            int font = TouchMode ? TouchFont(26,13) : 18;
            while (font>14 && TextWidth(value,font)>display.width-16) font--;
            Label(display,value,font,Gold);
            Paragraph(new Rect(window.x,display.yMax+(TouchMode ? 32 : 19),window.width,48),
                T("Разрешение меняет чёткость картинки. Размер интерфейса сохраняется.",
                  "Resolution changes image sharpness. The interface stays the same size."),TouchMode ? TouchFont(23,12) : 16,Pale,center:true);
        }

        void DrawSliders(Rect window,bool english,TouchSettingsLayout touch)
        {
            string T(string ru,string en) => english ? en : ru;
            bool sound = settingsPage==SettingsPage.Sound;
            float total = TouchMode ? window.height : sound ? 272 : 216;
            bool small = window.height < total;
            if (small) window.width -= 18;
            if (activeSlider==Slider.None)
                settingsOffset = ScrollWindow(window,settingsOffset,total,settingsMotion);
            if (small)
            {
                float extent = window.height*window.height/total;
                Fill(new Rect(window.xMax+12,window.y,6,window.height),Ink);
                Fill(new Rect(window.xMax+12,window.y+settingsOffset*window.height/total,6,extent),Hex("#aa85d3"));
            }
            GUI.BeginGroup(window);
            float offset = Max(0,(window.height-total)*.5f)-settingsOffset;
            Rect Row(int index,float y) => TouchMode ? touch.Row(index,sound ? 4 : 3) :
                new Rect(window.x,window.y+offset+y,window.width,0);
            switch (settingsPage)
            {
                case SettingsPage.Sound:
                    SettingsSlider(window,Row(0,5),Slider.Master,T("Общая громкость","Master volume"));
                    SettingsSlider(window,Row(1,78),Slider.Interface,T("Звуки интерфейса","Interface sounds"));
                    SettingsSlider(window,Row(2,151),Slider.Battle,T("Звуки боя","Battle sounds"));
                    if (SettingsSwitch(window,Row(3,224),Settings.Muted,T("Выключить звук","Mute all sounds")))
                    {
                        Settings.Muted = !Settings.Muted;
                        Settings.Save();
                        Audio?.Play("click");
                    }
                    break;
                case SettingsPage.Controls:
                    SettingsSlider(window,Row(0,0),Slider.Sensitivity,T("Чувствительность камеры","Camera sensitivity"));
                    SettingsSlider(window,Row(1,84),Slider.Scroll,T("Скорость прокрутки и зума","Scroll and zoom speed"));
                    if (SettingsSwitch(window,Row(2,168),Settings.InvertY,T("Инверсия оси Y","Invert Y axis")))
                    {
                        Settings.InvertY = !Settings.InvertY;
                        Settings.Save();
                        Audio?.Play("click");
                    }
                    break;
            }
            GUI.EndGroup();
        }

        bool SettingsSwitch(Rect window,Rect hit,bool on,string label)
        {
            if (!TouchMode) hit.height=46;
            bool over = hit.Contains(Pointer) && window.Contains(Pointer);
            float center=hit.center.y-window.y+(over ? GameInput.Holding ? 2 : -2 : 0);
            SwitchTrack(0,center,on,TouchMode ? 1.65f : 1);
            float left=TouchMode ? 94 : 58;
            Plain(new Rect(left,center-24,window.width-left,48),label,TouchMode ? TouchFont(26,13) : 17,Cream,TextAnchor.MiddleLeft);
            return over && window.Contains(downAt) && (TouchMode || Abs(downAt.y-upAt.y)<10) && Hit(hit);
        }

        internal void SwitchTrack(float left,float center,bool on,float scale)
        {
            Rect Box(float x,float y,float w,float h) =>
                new Rect(left+x*scale,center+(y-12)*scale,w*scale,h*scale);
            Bevel(Box(0,0,44,24),2*scale,Hex(on ? "#bc91ed" : "#9187be"));
            Fill(Box(2,2,40,20),Hex(on ? "#8650c5" : "#160f31"));
            float x = on ? 23 : 3;
            Fill(Box(x,3,18,18),Hex(on ? "#ffda61" : "#e8ddff"));
            Fill(Box(x,3,18,2),Hex(on ? "#fff3ae" : "#ffffff"));
            Fill(Box(x,18,18,3),Hex(on ? "#dd7323" : "#baa6de"));
        }

        internal static float SliderValue(float x, float width, bool speed,float inset=12)
        {
            float ratio = InverseLerp(inset,width-inset,x);
            return speed ? Lerp(.25f,2,ratio) : ratio;
        }

        void SettingsSlider(Rect window,Rect row,Slider slider,string title)
        {
            bool speed = slider is Slider.Sensitivity or Slider.Scroll;
            float y = row.y-window.y;
            var hit = TouchMode ? row : new Rect(row.x,row.y+25,row.width,40);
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

            float value = slider switch
            {
                Slider.Master => Settings.MasterVolume,
                Slider.Interface => Settings.UiVolume,
                Slider.Battle => Settings.BattleVolume,
                Slider.Sensitivity => Settings.Sensitivity,
                Slider.Scroll => Settings.ScrollSpeed,
                _ => throw new System.ArgumentOutOfRangeException(nameof(slider))
            };
            var line = new Rect(0,TouchMode ? y+row.height*.2f-23 : y,window.width,TouchMode ? 46 : 25);
            string percent = RoundToInt(100*value)+"%";
            int font = TouchMode ? TouchFont(26,13) : 17;
            while (font>17 && TextWidth(title,font,false)+TextWidth(percent,font)+12>window.width) font--;
            Plain(line,title,font,Cream,TextAnchor.MiddleLeft);
            Label(line,percent,font,Gold,TextAnchor.MiddleRight);
            float ratio = speed ? InverseLerp(.25f,2,value) : value;
            float cx = Lerp(half,window.width-half,ratio);
            float cy = y+(TouchMode ? row.height*.67f : 45);
            Bevel(new Rect(0,cy-7,window.width,16),3,Ink);
            Fill(new Rect(3,cy-4,window.width-6,10),Hex("#1b1333"));
            Fill(new Rect(3,cy-4,cx-3,10),Hex("#8855c4"));
            Fill(new Rect(3,cy-4,cx-3,4),Hex("#bf8bee"));
            bool hover = activeSlider==slider || window.Contains(Pointer) && hit.Contains(Pointer);
            Bevel(new Rect(cx-half,cy-half-2,2*half,2*half+6),3,Ink);
            var thumb = new Rect(cx-half+3,cy-half+1,2*half-6,2*half);
            Fill(thumb,Hex("#d87324"));
            thumb.height-=5;
            Fill(thumb,hover ? Hex("#ffe983") : Gold);
            thumb.height=4;
            Fill(thumb,Hex("#fff5bb"));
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
