using System;
using UnityEngine;

namespace SpellBrawl
{
    // The Editor keeps its local endpoint and the web player uses its launch
    // page. This asset supplies the route for installed desktop/mobile players.
    public sealed class RoomNetworkSettings : ScriptableObject
    {
        public enum Backend { Relay, Dedicated }

        [SerializeField] Backend nativeBackend=Backend.Relay;
        [SerializeField, Tooltip("Dedicated HTTPS origin, for example https://play.example.org")]
        string dedicatedOrigin="";
        [SerializeField, Tooltip("Optional HTTPS address of the hosted Relay web client. Empty shares just the room code.")]
        string relayWebClient="";

        internal static bool Native => !Application.isEditor && Application.platform!=RuntimePlatform.WebGLPlayer;
        internal static RoomNetworkSettings Current => Resources.Load<RoomNetworkSettings>("NetworkSettings");
        public bool UsesRelay => nativeBackend==Backend.Relay;
        public string Endpoint => Api(dedicatedOrigin);
        internal string InvitePage => Page(relayWebClient)?.AbsoluteUri;

        static Uri Page(string address)
        {
            if (!Uri.TryCreate(address?.Trim(),UriKind.Absolute,out var page) ||
                page.Scheme!=Uri.UriSchemeHttps || string.IsNullOrEmpty(page.Host) ||
                page.UserInfo.Length!=0 || page.Fragment.Length!=0 || page.Query.Length!=0)
                return null;
            return page;
        }

        internal static string Api(string origin)
        {
            var page=Page(origin);
            return page!=null && (page.AbsolutePath=="/" || page.AbsolutePath=="/api")
                ? new Uri(page,"/api").AbsoluteUri : "";
        }
    }
}
