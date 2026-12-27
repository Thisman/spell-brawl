using UnityEngine.UIElements;
using static SpellBrawl.LocalUi;

namespace SpellBrawl
{
    public sealed partial class LocalGame
    {
        // Main owns the camera, session and overlay. Preload both lightweight
        // layouts once. No scene IO during a draft, countdown or rematch.
        Layer frontend, battle;
        protected override bool CanActivate => !leaving;

        void LoadScreens()
        {
            AttachOverlay();
            frontend = new Layer("Frontend");
            battle = new Layer("Battle");
            frontend.Load();
            battle.Load();
        }

        void ReleaseScreens()
        {
            ReleaseOverlay();
            frontend?.Dispose();
            battle?.Dispose();
        }

        void LateUpdate()
        {
            online?.EndFrame();
            if (!BeginScreenFrame()) return;
            var area = ScreenArea;
            bool play = Mode == Viewport.Play;
            bool draft = Room?.phase == "draft";
            bool inBattle = draft || frame != null;
            bool allow = !overlay && popup == Popup.None && !ui.SettingsVisible && !leaving;
            frontend.Layout(play && !inBattle,area,ui.Scale,ShowTouchHud);
            battle.Layout(play && inBattle,area,ui.Scale,ShowTouchHud);
            VisualElement active = inBattle ? battle.Root : frontend.Root;
            if (play && active != null)
            {
                if (active.enabledSelf != allow) active.SetEnabled(allow);
                if (inBattle)
                {
                    var choices = PageRoot(active,"draft",draft);
                    var combat = PageRoot(active,"hud",!draft && scores == null);
                    var ranking = PageRoot(active,"results",scores != null);
                    if (draft) SyncDraft(choices);
                    else if (scores != null) SyncResults(ranking);
                    else SyncHud(combat);
                }
                else
                {
                    var home = PageRoot(active,"home",Room == null && customization == null);
                    var outfitPage = PageRoot(active,"outfit",customization != null);
                    var lobby = PageRoot(active,"lobby",Room?.phase == "lobby");
                    var connecting = PageRoot(active,"connecting",Room?.phase == "connecting");
                    if (customization != null) SyncOutfit(outfitPage);
                    else if (Room == null) SyncHome(home,allow);
                    else if (Room.phase == "lobby") SyncLobby(lobby);
                    else
                    {
                        Text(connecting,"heading",T("Подключение…","Connecting…"));
                        ActionButton(connecting,"cancel",T("Отменить","Cancel"),Icon.X,Home);
                    }
                }
            }
            var modal = SyncOverlay(overlay,Room!=null,Room!=null && scores==null,popup!=Popup.None,RoomMessage,
                home:Room==null && customization==null);
            if (modal != null) SyncDialog(modal,ui.LanguageRect(Room!=null));
            EndScreenFrame();
            EndInvitationCopy();
        }
    }
}
