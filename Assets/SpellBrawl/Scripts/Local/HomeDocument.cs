using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using static SpellBrawl.LocalUi;

namespace SpellBrawl
{
    public sealed partial class LocalGame
    {
        TextField mageName;
        (VisualElement root, float width, float height, float target, int skin, bool touch,
            bool english, bool invited, bool resume, bool message) homeState;

        void SyncHome(VisualElement root,bool allow)
        {
            if (allow && !RelayPlay.Enabled && Application.platform!=RuntimePlatform.WebGLPlayer && GameInput.Down(Key.F8))
            {
                server = RoomClient.Endpoint;
                popup = Popup.Server;
                focusField = true;
            }
            bool invited = !string.IsNullOrEmpty(invitation);
            bool resume = RoomClient.CanResume;
            string status = RelayPlay.Enabled ? "Unity Relay" : !ping.HasValue ? T("Подключение","Connecting")
                : ping < 0 ? T("Без сети","Offline") : T("В сети","Online")+"   ·   "+ping+T(" мс"," ms");
            Text(root,"status",status).style.color = RelayPlay.Enabled || !ping.HasValue ? Pale :
                Hex(ping >= 0 ? "#9deebe" : "#ffd478");

            if (mageName == null || mageName.panel != root.panel)
            {
                mageName = root.Q<TextField>("name");
                mageName.RegisterValueChangedCallback(e => SetName(e.newValue));
                mageName.RegisterCallback<FocusInEvent>(_ => editingName = true);
                mageName.RegisterCallback<FocusOutEvent>(_ => editingName = false);
            }
            if (mageName.value != playerName) mageName.SetValueWithoutNotify(playerName);
            if (editingName && GameInput.Enter) mageName.Blur();
            var state = (root,W,H,ui.TouchSize,skin,ShowTouchHud,english,invited,resume,RoomMessage!=null);
            if (state == homeState) return;
            homeState = state;
            var layout = new MainMenuLayout(W,H,ShowTouchHud,resume,ui.TouchSize,RoomMessage!=null);
            root.Q(className:"home").EnableInClassList("invited",invited);
            void Place(string name, Rect bounds)
            {
                var control = root.Q(name);
                if (ShowTouchHud)
                {
                    control.style.marginLeft = control.style.marginTop = 0;
                    Fit(control,bounds);
                    return;
                }
                control.style.marginLeft = control.style.marginTop = StyleKeyword.Null;
                control.style.position = StyleKeyword.Null;
                control.style.left = control.style.top = StyleKeyword.Null;
                control.style.width = control.style.height = StyleKeyword.Null;
            }
            Place("logo",layout.Logo);
            Place("name",layout.Name);
            Place("dice",layout.Dice);
            Place("invite",layout.Primary);
            Place("play",invited ? layout.Secondary(0) : layout.Primary);
            Place("create",layout.Secondary(invited ? 1 : 0));
            Place("join",layout.Secondary(1));
            Place("resume",layout.Secondary(2));
            Place("palette",layout.Palette);
            Place("customize",layout.Customize);
            Place("footer",layout.Footer);
            Text(root,"version","v"+Application.version);
            Show(root.Q("invite"),invited);
            Show(root.Q("join"),!invited);
            Show(root.Q("resume"),resume);
            root.Q("play").EnableInClassList("primary",!invited);
            ActionButton(root,"dice","",Icon.Dices,() =>
                SetName(RandomEntry(english ? titlesEn : titlesRu)+" "+RandomEntry(english ? wordsEn : wordsRu)));
            ActionButton(root,"invite",T("ВОЙТИ В ","JOIN ")+invitation,Icon.LogIn,() =>
            {
                roomCode = invitation;
                Connect("join");
            });
            ActionButton(root,"play",T("Быстрая игра","Quick Play"),Icon.Play,StartRound);
            ActionButton(root,"create",T("Создать комнату","Create Room"),Icon.Plus,()=>Connect("create"));
            ActionButton(root,"resume",T("Вернуться в комнату","Reconnect"),Icon.RotateCw,()=>Connect("resume"));
            ActionButton(root,"join",T("Войти по коду","Join by Code"),Icon.LogIn,() =>
            {
                roomCode = "";
                popup = Popup.Join;
                focusField = true;
            });
            Show(root.Q("prev"),!ShowTouchHud);
            Show(root.Q("next"),!ShowTouchHud);
            if (!ShowTouchHud)
            {
                ActionButton(root,"prev","",Icon.ChevronLeft,()=>ChangeSkin(skin-1));
                ActionButton(root,"next","",Icon.ChevronRight,()=>ChangeSkin(skin+1));
            }
            for (int i=0;i<palette.Length;i++)
            {
                int index = i;
                string name = "color"+i;
                var cell = layout.Swatch(i,skin);
                Place(name,cell);
                root.Q(name).EnableInClassList("picked",skin==i);
                var swatch = ActionButton(root,name,"",skin==i ? Icon.Check : null,()=>ChangeSkin(index));
                swatch.style.backgroundColor = Hex(palette[i]);
                swatch.tooltip = (english ? skinEn : skinRu)[i];
            }
            ActionButton(root,"customize",T("Изменить облик","Customize"),Icon.Sparkles,OpenCustomization);
        }
    }
}
