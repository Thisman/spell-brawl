using UnityEngine;
using UnityEngine.UIElements;
using Icon = SpellBrawl.LocalUi.Icon;
using Page = SpellBrawl.LocalUi.SettingsPage;
using Level = SpellBrawl.LocalUi.Slider;

namespace SpellBrawl
{
    public abstract partial class DocumentView
    {
        // The layout is also used by the inspector galleries. Fit takes local
        // coordinates, while pointer capture uses the safe area's coordinates.
        protected void SyncSettings(VisualElement root)
        {
            bool mobile=ui.TouchMode;
            var touch=mobile ? new TouchSettingsLayout(W,H,ui.TouchSize) : default;
            var panel=mobile ? touch.Panel : LocalUi.SettingsPanelRect(W,H);
            if (ui.DismissSettings(panel))
            {
                ui.CloseSettings();
                ui.Audio?.Play("back");
                return;
            }

            var form=root.Q("settings-form");
            Fit(form,panel);
            void Place(string name,Rect bounds) => Fit(form.Q(name),new Rect(bounds.position-panel.position,bounds.size));
            var heading=Text(form,"heading",T("Настройки","Settings"));
            heading.style.fontSize=mobile ? ui.TouchFont(34,15) : 26;
            Place("heading",mobile ? touch.Title : new Rect(panel.x+30,panel.y+26,420,39));
            Place("close",mobile ? touch.Close : new Rect(panel.xMax-69,panel.y+26,39,39));
            Place("done",mobile ? touch.Done : new Rect(panel.x+30,panel.yMax-81,480,51));
            int buttonFont=mobile ? ui.TouchFont(27,14) : 16;
            var close=ActionButton(form,"close","",Icon.X,ui.CloseSettings).Q("icon");
            close.style.width=close.style.height=(mobile ? buttonFont : 14)*1.36f;
            ActionButton(form,"done",T("Готово","Done"),null,ui.CloseSettings)
                .Q("caption").style.fontSize=mobile ? buttonFont : 18;
            void Tab(string name,string title,Page page)
            {
                int i=(int)page;
                var tab=mobile ? touch.Tab(i) : new Rect(panel.x+30+i*164,panel.y+84,152,45);
                Place(name,tab);
                int font=buttonFont;
                while (font>12 && ui.TextWidth(title,font)>tab.width-12) font--;
                ActionButton(form,name,title,null,()=>ui.SwitchPage(page)).Q("caption").style.fontSize=font;
                form.Q(name).EnableInClassList("selected",ui.Page==page);
            }
            Tab("sound",T("Звук","Sound"),Page.Sound);
            Tab("graphics",T("Графика","Graphics"),Page.Graphics);
            Tab("controls",T("Управление","Controls"),Page.Controls);

            var window=mobile ? touch.Body : new Rect(panel.x+30,panel.y+149,480,panel.height-248);
            Place("settings-body",window);
            Show(form.Q("audio-page"),ui.Page==Page.Sound);
            Show(form.Q("graphics-page"),ui.Page==Page.Graphics);
            Show(form.Q("controls-page"),ui.Page==Page.Controls);
            if (ui.Page==Page.Graphics)
            {
                Show(form.Q("settings-scroll"),false);
                SyncResolution(form.Q("graphics-page"),window.size);
                return;
            }

            bool sound=ui.Page==Page.Sound;
            var pageRoot=form.Q(sound ? "audio-page" : "controls-page");
            float total=mobile ? window.height : sound ? 272 : 216;
            bool small=window.height<total;
            var scroll=form.Q("settings-scroll");
            Show(scroll,small);
            if (small) window.width-=18;
            float offset=ui.ScrollSettings(window,total);
            if (small) Fit(scroll.Q("settings-scroll-thumb"),
                new Rect(0,offset*window.height/total,6,window.height*window.height/total));
            Rect Row(int index,float y,float height) => mobile ? touch.Row(index,sound ? 4 : 3)
                : new Rect(window.x,window.y+Mathf.Max(0,(window.height-total)*.5f)+y-offset,window.width,height);
            var settings=ui.Settings;
            void Bar(string name,string label,Level level,int i,float y)
            {
                var element=pageRoot.Q(name);
                Rect row=Row(i,y,65);
                Fit(element,new Rect(row.position-window.position,row.size));
                Rect hit=mobile ? row : new Rect(row.x,row.y+25,row.width,40);
                float value=ui.UpdateSettingsSlider(window,hit,level);
                float ratio=level is Level.Sensitivity or Level.Scroll ? Mathf.InverseLerp(.25f,2,value) : value;
                var title=Text(element,"title",label);
                string percent=Mathf.RoundToInt(100*value)+"%";
                var amount=Text(element,"percent",percent);
                int font=mobile ? ui.TouchFont(26,13) : 17;
                while (font>17 && ui.TextWidth(label,font,false)+ui.TextWidth(percent,font)+12>row.width) font--;
                title.style.fontSize=amount.style.fontSize=font;
                element.Q<Slider>("slider").SetValueWithoutNotify(ratio);
                float half=mobile ? 20 : 12;
                float position=Mathf.Lerp(half,row.width-half,ratio);
                element.Q("progress").style.width=position-3;
                element.Q("thumb").style.left=position-half;
                element.EnableInClassList("lit",window.Contains(ui.Pointer) && hit.Contains(ui.Pointer));
            }
            if (sound)
            {
                Bar("master",T("Общая громкость","Master volume"),Level.Master,0,5);
                Bar("menu",T("Звуки интерфейса","Interface sounds"),Level.Interface,1,78);
                Bar("battle",T("Звуки боя","Battle sounds"),Level.Battle,2,151);
            }
            else
            {
                Bar("camera",T("Чувствительность камеры","Camera sensitivity"),Level.Sensitivity,0,0);
                Bar("zoom",T("Скорость прокрутки и зума","Scroll and zoom speed"),Level.Scroll,1,84);
            }

            string option=sound ? "mute" : "invert";
            var control=pageRoot.Q(option);
            Rect toggle=sound ? Row(3,224,46) : Row(2,168,46);
            Fit(control,new Rect(toggle.position-window.position,toggle.size));
            bool on=sound ? settings.Muted : settings.InvertY;
            string caption=sound ? T("Выключить звук","Mute all sounds") : T("Инверсия оси Y","Invert Y axis");
            control.EnableInClassList("checked",on);
            ActionButton(pageRoot,option,caption,null,()=>
            {
                if (sound) settings.Muted=!settings.Muted;
                else settings.InvertY=!settings.InvertY;
                settings.Save();
            }).Q("caption").style.fontSize=mobile ? ui.TouchFont(26,13) : 17;
        }

        void SyncResolution(VisualElement page,Vector2 size)
        {
            var settings=ui.Settings;
            bool mobile=ui.TouchMode;
            float side=mobile ? Mathf.Max(84,ui.TouchSize) : 48;
            float top=(size.y-side)*.5f;
            float inset=side+(mobile ? side/6 : 12);
            void Change(int step)
            {
                settings.StepResolution(step);
                settings.Save();
            }
            void Arrow(string name,float x,Icon icon,int step)
            {
                Fit(page.Q(name),new Rect(x,top,side,side));
                var image=ActionButton(page,name,"",icon,()=>Change(step)).Q("icon");
                image.style.width=image.style.height=(mobile ? ui.TouchFont(29,15) : 17)*1.36f;
            }
            Arrow("lower",0,Icon.ChevronLeft,-1);
            Arrow("higher",size.x-side,Icon.ChevronRight,1);
            var heading=Text(page,"resolution",T("Разрешение экрана","Screen resolution"));
            heading.style.fontSize=mobile ? ui.TouchFont(28,14) : 20;
            Fit(heading,new Rect(0,top-(mobile ? 92 : 50),size.x,mobile ? 56 : 32));
            var pixels=settings.ResolutionSize;
            string value=pixels.x+" × "+pixels.y;
            if (settings.ResolutionHeight==0) value=T("Как у экрана","Native")+" · "+value;
            var label=Text(page,"pixels",value);
            Fit(label,new Rect(inset,top,size.x-2*inset,side));
            int font=mobile ? ui.TouchFont(26,13) : 18;
            while (font>14 && ui.TextWidth(value,font)>size.x-2*inset-16) font--;
            label.style.fontSize=font;
        }
    }
}
