using UnityEngine;
using UnityEngine.UIElements;
using static SpellBrawl.LocalUi;

namespace SpellBrawl
{
    public abstract partial class DocumentView
    {
        // All pointer coordinates use the safe area's upper-left corner.
        protected Rect OverlayBounds(VisualElement element)
        {
            var box = element.worldBound;
            box.position -= overlays.Root.worldBound.position;
            return box;
        }

        protected void SyncOrientation(bool play)
        {
            var orientation = PageRoot(overlays.Root,"orientation",!play);
            if (!play)
                Text(orientation,"message",Mode==Viewport.Rotate ?
                    T("Поверните устройство","Rotate your device") :
                    T("Увеличьте окно до 768 × 600","Enlarge the window to 768 × 600"));
        }

        protected void EndScreenFrame()
        {
            var root = overlays.Root;
            var anchor = root.Q("hint-anchor");
            var hit = Mode == Viewport.Play && !ui.TouchMode ?
                root.panel?.Pick(ui.Pointer + root.worldBound.position) : null;
            while (hit != null && string.IsNullOrEmpty(hit.tooltip)) hit = hit.parent;
            Show(anchor,hit != null);
            if (hit != null)
            {
                Text(anchor,"hint",hit.tooltip);
                var size = anchor.worldBound.size;
                float x = Mathf.Clamp(ui.Pointer.x-size.x/2,0,W-size.x);
                float y = ui.Pointer.y >= size.y ? ui.Pointer.y-size.y : ui.Pointer.y;
                anchor.style.translate = new Translate(x,y,0);
            }
            if (Mode == Viewport.Play) Dispatch(root);
        }
    }

    public sealed partial class LocalGame
    {
        bool focusField;

        VisualElement SyncOverlay(bool menu,bool inRoom=false,bool canLeave=false,
            bool hasDialog=false,string message=null,bool home=false,bool loading=false)
        {
            var root = overlays.Root;
            bool play = Mode == Viewport.Play;
            settingsScreen.Require(ui.SettingsVisible);
            loading = ui.SettingsVisible ? settingsScreen.Root == null : loading;
            var curtain = PageRoot(root,"loading",play && loading);
            if (play && loading) Text(curtain,"message",T("Загрузка…","Loading…"));
            bool paused = play && menu && !hasDialog && !ui.SettingsVisible && CanActivate;
            var pause = PageRoot(root,"pause",paused);
            var modal = PageRoot(root,"dialog",play && hasDialog && !ui.SettingsVisible);
            settingsScreen.Layout(play && ui.SettingsVisible,ScreenArea,ui.Scale);
            bool navigation = play && current != wardrobe && !ui.SettingsVisible;
            var bar = PageRoot(root,"nav",navigation && (!menu || !hasDialog));
            bool active = navigation && !menu;
            if (bar.enabledSelf != active) bar.SetEnabled(active);
            SyncOrientation(play);
            Show(Text(root,"notice",message ?? ""),play && message!=null);
            if (!play) return null;

            SyncNavigation(bar,inRoom,CanActivate && !hasDialog,home);
            if (ui.SettingsVisible)
            {
                if (settingsScreen.Root is { } settings) SyncSettings(settings.Q("settings"));
            }
            else if (hasDialog) return modal;
            else if (paused)
            {
                Text(pause,"heading",T("Меню","Menu"));
                ActionButton(pause,"close","",Icon.X,ToggleMenu);
                ActionButton(pause,"continue",T("Продолжить","Continue"),Icon.Play,ToggleMenu);
                ActionButton(pause,"preferences",T("Настройки","Settings"),Icon.Settings,ui.OpenSettings);
                ActionButton(pause,"leave",canLeave ? T("Выйти","Leave") :
                    T("Главное меню","Main menu"),Icon.LogOut,LeaveMenu);
                if (Backdrop(pause,"pause-panel")) ToggleMenu();
            }
            return null;
        }

        Rect NavigationBounds =>
            overlays?.Root is { } root ? OverlayBounds(root.Q("nav")) : Rect.zero;

        void SyncNavigation(VisualElement bar,bool inRoom,bool enabled,bool home)
        {
            bar.EnableInClassList("in-room",inRoom);
            ActionButton(bar,"gear","",Icon.Settings,inRoom ? ToggleMenu : ui.OpenSettings,enabled)
                .tooltip = home ? "" : inRoom ? T("Меню","Menu") : T("Настройки","Settings");
            ActionButton(bar,"sound","",ui.Audio.Muted ? Icon.VolumeX : Icon.Volume2,ui.Audio.Toggle,enabled)
                .tooltip = home ? "" : ui.Audio.Muted ? T("Включить звук","Unmute") : T("Выключить звук","Mute");
            ActionButton(bar,"language",T("RU","EN"),null,ChangeLanguage);
        }

        bool Backdrop(VisualElement root,string panelName,bool exceptLanguage=false)
        {
            var box = OverlayBounds(root.Q(panelName));
            if (box.width <= 0 || !float.IsFinite(box.width)) return false;
            var except = exceptLanguage ? OverlayBounds(overlays.Root.Q("language")) : Rect.zero;
            return ui.ReleasedOutside(box,except);
        }

        void LeaveMenu()
        {
            if (Room?.phase=="connecting") Home();
            else ExitRoom();
        }

        void ChangeLanguage()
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

        void SyncDialog(VisualElement root)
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
#if UNITY_WEBGL && !UNITY_EDITOR
                    var focused = field.focusController?.focusedElement as VisualElement;
                    WatchRoomPaste(focused == field || focused != null && field.Contains(focused));
                    if (watchingPaste && SpellBrawl_TakeRoomPaste() is string text)
                        field.value = text;
#endif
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
            if (Backdrop(root,"dialog-panel",exceptLanguage:true)) DismissDialog();
            else if (GameInput.Enter && field.focusController?.focusedElement is not Button) ConfirmDialog();
        }
    }
}
