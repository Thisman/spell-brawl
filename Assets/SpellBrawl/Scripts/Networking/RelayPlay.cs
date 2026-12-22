using System;
using UnityEngine;

namespace SpellBrawl
{
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    internal static partial class RelayPlay
    {
        // The Web player keeps its launch URL for the lifetime of the game.
        // Resolve it once, outside the per-frame UI and networking loops.
        static bool? enabled;
        public static bool Enabled => enabled ??= RoomNetworkSettings.Native
            ? RoomNetworkSettings.Current?.UsesRelay ?? true
            : ForPage(Application.absoluteURL);

        internal static bool ForPage(string address)
        {
            if (!Uri.TryCreate(address,UriKind.Absolute,out var page)) return false;
            if (GameEntry.Parameter(address,"network")=="relay") return true;
            var host=page.Host;
            return On("itch.zone") || On("itch.io") || On("itch.ovh") || On("chatgpt.site");

            bool On(string site) => host==site || host.EndsWith("."+site,StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsCode(string code)
        {
            if (code==null || code.Length<6 || code.Length>12) return false;
            foreach (char c in code) if (!(c>='A' && c<='Z' || c>='0' && c<='9')) return false;
            return true;
        }

        // itch.io serves games under a per-upload path. Do not copy the
        // player's tab label, language, test switches or other query values.
        internal static string Invite(string address,string code) =>
            new Uri(address).GetLeftPart(UriPartial.Path)+"?network=relay&room="+Uri.EscapeDataString(code);
    }
}
