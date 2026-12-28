using UnityEngine;
using UnityEngine.UIElements;
using static SpellBrawl.LocalUi;

namespace SpellBrawl
{
    public sealed partial class LocalGame
    {
        // Main keeps the profile, connection, camera and overlay between screens.
        Layer main, lobby, wardrobe, preparation, battle, current;
        protected override bool CanActivate => !leaving;

        void AttachScreens()
        {
            main = new Layer("Main");
            main.Attach(gameObject.scene);
            lobby = new Layer("Lobby");
            wardrobe = new Layer("Wardrobe");
            preparation = new Layer("Preparation");
            battle = new Layer("Battle",scene =>
            {
                foreach (var root in scene.GetRootGameObjects())
                    if (root.TryGetComponent(out world))
                    {
                        if (frame == null) world.Hide();
                        else world.Bind(view,frame.map,ground);
                        return;
                    }
                Debug.LogError($"Missing WorldView in {scene.path}");
            });
            AttachOverlay();
        }

        void SwitchScreen(Layer next)
        {
            if (next != current)
            {
                current?.Layout(false,ScreenArea,ui.Scale);
                if (current == battle)
                {
                    if (world && world.gameObject.activeSelf) world.Hide();
                    world = null;
                    hud = null;
                }
                else if (current == lobby)
                {
                    lobbyState = default;
                    lobbyCode = lobbyShare = null;
                }
                if (current != main) current?.Dispose();
                current = next;
            }
            // A rapid return may have to wait for the previous unload to finish.
            if (current != main) current.Require(true);
        }

        void ReleaseScreens()
        {
            ReleaseOverlay();
            main?.Dispose();
            lobby?.Dispose();
            wardrobe?.Dispose();
            preparation?.Dispose();
            battle?.Dispose();
        }

        Layer CurrentScreen()
        {
            if (Room?.phase == "draft") return preparation;
            if (frame != null) return battle;
            if (Room?.phase == "lobby") return lobby;
            return customization == null ? main : wardrobe;
        }

        void LateUpdate()
        {
            online?.EndFrame();
            if (!BeginScreenFrame()) return;
            var area = ScreenArea;
            SwitchScreen(CurrentScreen());
            var screen = Mode == Viewport.Play ? current : null;
            // Settings have a translucent backdrop. Hide the previous page and
            // its preview together, keeping the arena and the page's state.
            bool visible = screen != null && !ui.SettingsVisible;
            display.SetVisible(visible && (screen == main || screen == wardrobe));
            current.Layout(visible,area,ui.Scale,current != battle || scores != null);
            if (screen?.Root is { } active)
            {
                bool allow = !overlay && popup == Popup.None && !ui.SettingsVisible && !leaving;
                if (active.enabledSelf != allow) active.SetEnabled(allow);
                if (screen == battle)
                {
                    var combat = PageRoot(active,"hud",scores == null);
                    var ranking = PageRoot(active,"results",scores != null);
                    if (scores != null) SyncResults(ranking);
                    else SyncHud(combat);
                }
                else if (screen == preparation) SyncDraft(active.Q("draft"));
                else if (screen == wardrobe) SyncOutfit(active.Q("outfit"));
                else if (screen == lobby) SyncLobby(active.Q("lobby"));
                else
                {
                    var home = PageRoot(active,"home",Room == null);
                    var connecting = PageRoot(active,"connecting",Room?.phase == "connecting");
                    if (Room == null) SyncHome(home,allow);
                    else
                    {
                        Text(connecting,"heading",T("Подключение…","Connecting…"));
                        ActionButton(connecting,"cancel",T("Отменить","Cancel"),Icon.X,Home);
                    }
                }
            }
            var modal = SyncOverlay(overlay,Room!=null,Room!=null && scores==null,popup!=Popup.None,RoomMessage,
                home:Room==null && customization==null,loading:current.Root==null);
            if (modal != null) SyncDialog(modal);
            EndScreenFrame();
            EndInvitationCopy();
        }
    }
}
