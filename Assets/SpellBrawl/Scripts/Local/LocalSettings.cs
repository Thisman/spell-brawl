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
                SyncGraphics(graphics);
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
            if (!sound) SyncBindings(page);
        }

        void SyncBindings(VisualElement page)
        {
            var bindings = ui.Settings.Bindings;
            if (ui.BindingSlot>=0)
            {
                var key = CombatBindings.ReadPress();
                if (key!=UnityEngine.InputSystem.Key.None) ui.AcceptBinding(key);
            }
            Text(page,"bindings-title",T("Кнопки в бою","Combat controls"));
            Text(page,"binding-hint",ui.BindingSlot>=0
                ? T("Для ЛКМ нажмите на то же поле. Esc — отмена.",
                    "Click the same field for LMB. Esc cancels.")
                : T("Выберите кнопку. Занятые кнопки меняются местами.",
                    "Select a button. Assigned buttons swap places."));
            ActionButton(page,"reset-bindings",T("Сбросить кнопки","Reset bindings"),null,()=>
            {
                ui.CancelBinding();
                bindings.Reset();
            });
            void Row(int slot,string label)
            {
                bool waiting = ui.BindingSlot==slot;
                string name = "bind-"+slot;
                Text(page,"action-"+slot,label);
                string value = bindings.Label(slot,english);
                if (waiting) value = ui.InvalidBinding ? T("Недоступно · Esc","Unavailable · Esc") :
                    T("Нажмите кнопку · Esc","Press a key · Esc");
                page.Q(name).EnableInClassList("selected",waiting);
                ActionButton(page,name,value,null,()=>ui.SelectBinding(slot));
            }
            Row(0,T("Обычный удар","Basic attack"));
            Row(5,T("Прыжок","Jump"));
            for (int i=1;i<=3;i++) Row(i,T("Заклинание ","Spell ")+i);
            Row(4,T("Ульта","Ultimate"));
        }

        void SyncGraphics(VisualElement page)
        {
            var settings = ui.Settings;
            ActionButton(page,"lower","",Icon.ChevronLeft,()=>settings.StepScale(-1));
            ActionButton(page,"higher","",Icon.ChevronRight,()=>settings.StepScale(1));
            ActionButton(page,"less-aa","",Icon.ChevronLeft,()=>settings.StepSamples(-1));
            ActionButton(page,"more-aa","",Icon.ChevronRight,()=>settings.StepSamples(1));
            ActionButton(page,"reset-graphics",T("Сбросить графику","Reset graphics"),null,settings.ResetGraphics);
            Text(page,"display",T("Разрешение экрана","Display resolution"));
            Text(page,"native",T("Авто","Auto")+" · "+Screen.width+" × "+Screen.height);
            Text(page,"resolution",T("Масштаб 3D","Render scale"));
            var pixels = settings.RenderSize(Screen.width,Screen.height);
            Text(page,"pixels",settings.RenderPercent+"% · "+pixels.x+" × "+pixels.y);
            Text(page,"aa",T("Сглаживание","Anti-aliasing"));
            Text(page,"samples",settings.Samples==1 ? T("Выкл.","Off") : "MSAA "+settings.Samples+"×");
            Text(page,"graphics-hint",T("Уменьшите масштаб 3D, чтобы повысить частоту кадров.",
                "Lower the render scale to improve frame rate."));
        }
    }
}
