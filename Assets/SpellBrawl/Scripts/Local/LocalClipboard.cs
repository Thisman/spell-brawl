using System.Runtime.InteropServices;
using UnityEngine;

namespace SpellBrawl
{
    public sealed partial class LocalGame
    {
        bool copyLink;

        void CopyInvitation(bool link)
        {
            copyLink = link;
            string text = link ? RoomClient.InviteUrl(Room.code) : Room.code;
#if UNITY_WEBGL && !UNITY_EDITOR
            notice = null;
            pendingCopy = text;
#else
            GUIUtility.systemCopyBuffer = text;
            CopyConfirmed();
#endif
        }

        void CopyConfirmed() => Report(copyLink ? T("Ссылка на комнату скопирована","Room link copied") :
            T("Код скопирован","Code copied"));

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        static extern void SpellBrawl_WatchCopy(string code, string link,
            float cx, float cy, float cw, float ch, float lx, float ly, float lw, float lh);
        [DllImport("__Internal")]
        static extern int SpellBrawl_CopyResult(string text);
        [DllImport("__Internal")]
        static extern void SpellBrawl_ManualCopy(string text, float x, float y, float w, float h);
        [DllImport("__Internal")]
        static extern void SpellBrawl_StopCopy();

        // Register only controls drawn in this frame, in fractions of the
        // canvas so changing the render resolution cannot move a hit target.
        (Rect code, Rect share, string text, bool english) activeCopy, visibleCopy;
        string pendingCopy, manualCopy;

        Rect CanvasRect(Rect r) => new Rect(r.x/W,r.y/H,r.width/W,r.height/H);
#endif

        void PrepareInvitationCopy(Rect shareBox, Rect codeBox)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (!ui.SettingsVisible && !overlay && popup == Popup.None) visibleCopy = (CanvasRect(codeBox),CanvasRect(shareBox),Room.code,english);
#endif
        }

        void ManualCopyField(Rect field)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            visibleCopy = (CanvasRect(field),default,manualCopy,english);
#endif
        }

        void EndInvitationCopy()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            var next = visibleCopy;
            visibleCopy = default;
            if (overlay || ui.SettingsVisible || leaving || (popup != Popup.None && popup != Popup.Copy)) next = default;
            if (next != activeCopy)
            {
                if (activeCopy.text != null) SpellBrawl_StopCopy();
                activeCopy = next;
                pendingCopy = null;
                if (next.text == null) return;
                var c = next.code;
                var l = next.share;
                if (l == default) SpellBrawl_ManualCopy(next.text,c.x,c.y,c.width,c.height);
                else SpellBrawl_WatchCopy(next.text,RoomClient.InviteUrl(next.text),
                    c.x,c.y,c.width,c.height,l.x,l.y,l.width,l.height);
            }

            if (pendingCopy == null) return;
            int result = SpellBrawl_CopyResult(pendingCopy);
            if (result == 0) return;
            if (result > 0) CopyConfirmed();
            else
            {
                manualCopy = pendingCopy;
                popup = Popup.Copy;
            }
            pendingCopy = null;
#endif
        }
    }
}
