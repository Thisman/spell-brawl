using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using static SpellBrawl.LocalUi;

namespace SpellBrawl
{
    public sealed partial class LocalGame
    {
        TextField mageName;
        VisualElement homePreview;
        bool OnHomePreview => homePreview?.panel != null &&
            homePreview.worldBound.Contains(ui.ScreenToUi(GameInput.Position) + homeState.root.worldBound.position);
        (VisualElement root, bool english, string invitation, bool resume) homeState;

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
            var connection = Text(root,"status",status);
            connection.EnableInClassList("online",!RelayPlay.Enabled && ping >= 0);
            connection.EnableInClassList("offline",!RelayPlay.Enabled && ping < 0);

            if (mageName == null || mageName.panel != root.panel)
            {
                mageName = root.Q<TextField>("name");
                mageName.RegisterValueChangedCallback(e => SetName(e.newValue));
                mageName.RegisterCallback<FocusInEvent>(_ => editingName = true);
                mageName.RegisterCallback<FocusOutEvent>(_ => editingName = false);
            }
            if (mageName.value != playerName) mageName.SetValueWithoutNotify(playerName);
            if (editingName && GameInput.Enter) mageName.Blur();
            var state = (root,english,invitation,resume);
            if (state == homeState) return;
            homeState = state;
            homePreview = root.Q("home-preview");
            Text(root,"version","v"+Application.version);
            Show(root.Q("invite"),invited);
            Show(root.Q("join"),!invited);
            Show(root.Q("resume"),resume);
            root.Q("play").EnableInClassList("primary",!invited);
            ActionButton(root,"dice","",Icon.Dices,() =>
                SetName(RandomEntry(english ? titlesEn : titlesRu)+" "+RandomEntry(english ? wordsEn : wordsRu)));
            ActionButton(root,"invite",T("Войти в ","Join ")+invitation,Icon.LogIn,() =>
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
            ActionButton(root,"customize",T("Изменить облик","Customize"),Icon.Sparkles,OpenCustomization);
        }
    }
}
