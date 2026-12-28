using UnityEngine;
using UnityEngine.UIElements;
using Icon = SpellBrawl.LocalUi.Icon;
using Page = SpellBrawl.LocalUi.SettingsPage;
using Level = SpellBrawl.LocalUi.Slider;

namespace SpellBrawl
{
    public abstract partial class DocumentView
    {
        protected void SyncSettings(VisualElement root)
        {
            if (Backdrop(root,"settings-form"))
            {
                ui.CloseSettings();
                ui.Audio?.Play("back");
                return;
            }

            var form = root.Q("settings-form");
            Text(form,"heading",T("Настройки","Settings"));
            ActionButton(form,"close","",Icon.X,ui.CloseSettings);
            ActionButton(form,"done",T("Готово","Done"),null,ui.CloseSettings);
            void Tab(string name,string title,Page page)
            {
                ActionButton(form,name,title,null,()=>ui.SwitchPage(page));
                form.Q(name).EnableInClassList("selected",ui.Page==page);
            }
            Tab("sound",T("Звук","Sound"),Page.Sound);
            Tab("graphics",T("Графика","Graphics"),Page.Graphics);
            Tab("controls",T("Управление","Controls"),Page.Controls);

            var body = form.Q("settings-body");
            var audio = PageRoot(body,"audio-page",ui.Page==Page.Sound);
            var graphics = PageRoot(body,"graphics-page",ui.Page==Page.Graphics);
            var controls = PageRoot(body,"controls-page",ui.Page==Page.Controls);
            var scroll = body.Q("settings-scroll");
            if (ui.Page==Page.Graphics)
            {
                Show(scroll,false);
                SyncResolution(graphics);
                return;
            }

            bool sound = ui.Page==Page.Sound;
            var page = sound ? audio : controls;
            var window = OverlayBounds(body);
            float total = page.worldBound.height;
            bool overflow = total > window.height && window.height > 0;
            Show(scroll,overflow);
            page.EnableInClassList("scrollable",overflow);
            float offset = window.height > 0 && total > 0 ? ui.ScrollSettings(window,total) : 0;
            page.style.translate = new Translate(0,-offset,0);
            if (overflow)
            {
                var thumb = scroll.Q("settings-scroll-thumb");
                thumb.style.top = Length.Percent(100*offset/total);
                thumb.style.height = Length.Percent(100*window.height/total);
            }

            void Bar(string name,string label,Level level)
            {
                var element = page.Q(name);
                var slider = element.Q<Slider>("slider");
                var hit = OverlayBounds(slider);
                var range = OverlayBounds(element.Q("range"));
                float value = ui.UpdateSettingsSlider(window,hit,range,level);
                float ratio = level is Level.Sensitivity or Level.Scroll ? Mathf.InverseLerp(.25f,2,value) : value;
                Text(element,"title",label);
                Text(element,"percent",Mathf.RoundToInt(100*value)+"%");
                slider.SetValueWithoutNotify(ratio);
                element.Q("progress").style.width = Length.Percent(100*ratio);
                element.EnableInClassList("lit",window.Contains(ui.Pointer) && hit.Contains(ui.Pointer));
            }
            if (sound)
            {
                Bar("master",T("Общая громкость","Master volume"),Level.Master);
                Bar("menu",T("Звуки интерфейса","Interface sounds"),Level.Interface);
                Bar("battle",T("Звуки боя","Battle sounds"),Level.Battle);
            }
            else
            {
                Bar("camera",T("Чувствительность камеры","Camera sensitivity"),Level.Sensitivity);
                Bar("zoom",T("Скорость прокрутки и зума","Scroll and zoom speed"),Level.Scroll);
            }

            var settings = ui.Settings;
            string option = sound ? "mute" : "invert";
            bool on = sound ? settings.Muted : settings.InvertY;
            string caption = sound ? T("Выключить звук","Mute all sounds") : T("Инверсия оси Y","Invert Y axis");
            page.Q(option).EnableInClassList("checked",on);
            ActionButton(page,option,caption,null,()=>
            {
                if (sound) settings.Muted=!settings.Muted;
                else settings.InvertY=!settings.InvertY;
                settings.Save();
            });
        }

        void SyncResolution(VisualElement page)
        {
            var settings = ui.Settings;
            void Change(int step)
            {
                settings.StepResolution(step);
                settings.Save();
            }
            ActionButton(page,"lower","",Icon.ChevronLeft,()=>Change(-1));
            ActionButton(page,"higher","",Icon.ChevronRight,()=>Change(1));
            Text(page,"resolution",T("Разрешение экрана","Screen resolution"));
            var pixels = settings.ResolutionSize;
            string value = pixels.x+" × "+pixels.y;
            if (settings.ResolutionHeight==0) value=T("Как у экрана","Native")+" · "+value;
            Text(page,"pixels",value);
        }
    }
}
