using UnityEngine;
using UnityEngine.UIElements;
using static SpellBrawl.LocalUi;

namespace SpellBrawl
{
    public abstract partial class DocumentView
    {
        protected VisualElement SyncOverlay(bool menu,bool inRoom=false,bool canLeave=false,
            bool hasDialog=false,string message=null,bool home=false)
        {
            var root = overlays.Root;
            bool play = Mode == Viewport.Play;
            bool paused = play && menu && !hasDialog && !ui.SettingsVisible && CanActivate;
            var pause = PageRoot(root,"pause",paused);
            var modal = PageRoot(root,"dialog",play && hasDialog && !ui.SettingsVisible);
            var settings = PageRoot(root,"settings",play && ui.SettingsVisible);
            var bar = PageRoot(root,"nav",play && (!menu || !hasDialog));
            bool active = !menu && !ui.SettingsVisible;
            if (bar.enabledSelf != active) bar.SetEnabled(active);
            var orientation = PageRoot(root,"orientation",!play);
            Show(Text(root,"notice",message ?? ""),play && message!=null);
            if (!play)
            {
                Text(orientation,"message",Mode==Viewport.Rotate ?
                    T("Поверните устройство","Rotate your device") :
                    T("Увеличьте окно до 768 × 600","Enlarge the window to 768 × 600"));
                return null;
            }

            SyncNavigation(bar,inRoom,CanActivate && !hasDialog,home);
            if (ui.SettingsVisible) SyncSettings(settings);
            else if (hasDialog) return modal;
            else if (paused)
            {
                Text(pause,"heading",T("Меню","Menu"));
                ActionButton(pause,"close","",Icon.X,ToggleMenu);
                ActionButton(pause,"continue",T("Продолжить","Continue"),Icon.Play,ToggleMenu);
                ActionButton(pause,"preferences",T("Настройки","Settings"),Icon.Settings,ui.OpenSettings);
                ActionButton(pause,"leave",canLeave ? T("Выйти","Leave") :
                    T("Главное меню","Main menu"),Icon.LogOut,LeaveMenu);
                if (Backdrop(pause,"pause-panel",Rect.zero)) ToggleMenu();
            }
            return null;
        }

        void SyncNavigation(VisualElement bar,bool small,bool enabled,bool home)
        {
            var nav = ui.TopNavigation(small);
            Fit(bar.Q("gear"),nav.Settings);
            Fit(bar.Q("sound"),nav.Sound);
            Fit(bar.Q("language"),nav.Language);
            ActionButton(bar,"gear","",Icon.Settings,small ? ToggleMenu : ui.OpenSettings,enabled)
                .tooltip = home ? "" : small ? T("Меню","Menu") : T("Настройки","Settings");
            ActionButton(bar,"sound","",ui.Audio.Muted ? Icon.VolumeX : Icon.Volume2,ui.Audio.Toggle,enabled)
                .tooltip = home ? "" : ui.Audio.Muted ? T("Включить звук","Unmute") : T("Выключить звук","Mute");
            var language = ActionButton(bar,"language",T(
                "<color=#ffd865><u>RU</u></color> / <color=#e0d2ff>EN</color>",
                "<color=#e0d2ff>RU</color> / <color=#ffd865><u>EN</u></color>"),null,ChangeLanguage);
            language.Q<Label>("caption").enableRichText = true;
            language.style.fontSize = ui.TouchMode ? 23 : small ? 13 : 17;
        }

        protected void EndScreenFrame()
        {
            var root = overlays.Root;
            var hint = root.Q<Label>("hint");
            var hit = Mode == Viewport.Play && !ui.TouchMode ?
                root.panel?.Pick(ui.Pointer + root.worldBound.position) : null;
            while (hit != null && string.IsNullOrEmpty(hit.tooltip)) hit = hit.parent;
            Show(hint,hit != null);
            if (hit != null)
            {
                hint.text = hit.tooltip;
                var size = hint.MeasureTextSize(hint.text,316,VisualElement.MeasureMode.AtMost,0,VisualElement.MeasureMode.Undefined);
                float width = Mathf.Min(356,size.x+40), height = size.y+26;
                Fit(hint,new Rect(Mathf.Clamp(ui.Pointer.x-width/2,6,W-width-6),
                    ui.Pointer.y>height+22 ? ui.Pointer.y-height-12 : ui.Pointer.y+20,width,height));
            }
            if (Mode == Viewport.Play) Dispatch(root);
        }

        protected bool Backdrop(VisualElement root,string panelName,Rect except)
        {
            var box = root.Q(panelName).worldBound;
            if (box.width <= 0 || !float.IsFinite(box.width)) return false;
            box.position -= root.worldBound.position;
            return ui.ReleasedOutside(box,except);
        }

    }

    public sealed partial class LocalGame
    {
        protected override void LeaveMenu()
        {
            if (Room?.phase=="connecting") Home();
            else ExitRoom();
        }

        protected override void ChangeLanguage()
        {
            english = !english;
            if (defaultName) playerName = T("Магистр Бум","Master Boom");
            PlayerPrefs.SetString(Pref+"language",T("ru","en"));
            preferencesDirty = true;
        }

        void DismissDialog()
        {
            popup = Popup.None;
            ui.Focus(null);
        }

        void ConfirmDialog()
        {
            switch (popup)
            {
                case Popup.Join: Connect("join"); break;
                case Popup.Server: SaveServer(); break;
                case Popup.Exit: Leave(); break;
                default: DismissDialog(); break;
            }
        }

        void SyncDialog(VisualElement root,Rect language)
        {
            bool join = popup==Popup.Join, edit = popup==Popup.Server, copy = popup==Popup.Copy;
            var panel = root.Q("dialog-panel");
            panel.EnableInClassList("join",join);
            panel.EnableInClassList("edit",edit || copy);
            Text(panel,"heading",join ? T("Войти по коду","Join by Code") : edit ? T("Сервер игры","Game server")
                : copy ? (copyLink ? T("Ссылка на комнату","Room link") : T("Код комнаты","Room code")) :
                T("Покинуть комнату?","Leave the room?"));
            string detail = join ? T("Введите код комнаты от хоста","Enter the room code from the host") :
                edit ? T("Адрес сайта с сервером игры","Website hosting the room server") :
                copy ? (ShowTouchHud ? T("Зажмите текст, чтобы скопировать","Touch and hold to copy") :
                    T("Нажмите Ctrl+C или Cmd+C","Press Ctrl+C or Cmd+C")) :
                online?.IsHost==true && RelayPlay.Enabled ?
                T("Вы хост. Если вы выйдете, комната закроется для всех.","You are the host. Leaving closes the room for everyone.") :
                Room?.phase == "lobby" ?
                T("Вернуться можно по коду, пока остальные в комнате.","You can rejoin with the code while someone is in the room.") :
                T("Вернуться в этот бой после выхода не получится.","You won’t be able to rejoin this battle.");
            Text(panel,"description",detail);
            ActionButton(panel,"close","",Icon.X,DismissDialog);
            Show(panel.Q("cancel"),!join && !copy);
            ActionButton(panel,"cancel",edit ? T("Отменить","Cancel") : T("Остаться","Stay"),null,DismissDialog);
            ActionButton(panel,"confirm",join ? T("Войти","Join") : edit ? T("Сохранить","Save") :
                copy ? T("Готово","Done") : T("Выйти","Leave"),join ? Icon.LogIn : edit || copy ? Icon.Check : Icon.LogOut,ConfirmDialog);
            var field = panel.Q<TextField>("input");
            Show(field,join || edit || copy);
            if (join || edit)
            {
                if (focusField)
                {
                    focusField = false;
                    field.isReadOnly = false;
                    field.maxLength = join ? RelayPlay.Enabled ? 12 : 5 : 200;
                    field.SetValueWithoutNotify(join ? roomCode : server);
                    field.schedule.Execute(field.Focus);
                }
                if (join)
                {
                    roomCode = "";
                    foreach (char ch in field.value)
                        if (CodeCharacter(ch)) roomCode += char.ToUpperInvariant(ch);
                    if (roomCode != field.value) field.SetValueWithoutNotify(roomCode);
                }
                else server = field.value;
            }
            if (copy)
            {
                field.isReadOnly = true;
                field.maxLength = -1;
                field.SetValueWithoutNotify(copyLink ? RoomClient.InviteUrl(Room.code) : Room.code);
                ManualCopyField(field.worldBound);
            }
            if (Backdrop(root,"dialog-panel",language)) DismissDialog();
            else if (GameInput.Enter && field.focusController?.focusedElement is not Button) ConfirmDialog();
        }
    }
}
