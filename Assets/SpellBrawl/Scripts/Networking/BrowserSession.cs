using System;
using System.Security.Cryptography;
using UnityEngine;
using UnityEngine.Networking;

namespace SpellBrawl
{
    // The Unity player persists state through PlayerPrefs on all platforms.
    // Separate invite URLs and an optional seat label can coexist in one save.
    public static class BrowserSession
    {
        internal static string ScopeId(string endpoint, string address)
        {
            string scope=endpoint;
            if (Uri.TryCreate(address,UriKind.Absolute,out var page))
            {
                scope+="|"+RoomClient.InviteCode(page.AbsoluteUri);
                foreach (string part in page.Query.TrimStart('?').Split('&'))
                    if (part.StartsWith("seat=",StringComparison.Ordinal) && part.Length<=69) scope+="|"+part;
            }
            return Hash128.Compute(scope).ToString();
        }

        static string Scope(string key) => (RelayPlay.Enabled ? "relay." : "")+key+"."+
            ScopeId(RoomClient.Endpoint, Application.absoluteURL);

        // PlayerPrefs is a single file per browser profile. A second Unity player
        // can flush an older copy of that file. Keep a second, short-lived
        // seat reference in a cookie scoped to this invite on the same origin.
        [Serializable] sealed class SeatRequest
        {
            public string op,code,key;
        }

        static bool TrySend(SeatRequest packet, Action<string,string> restore=null)
        {
            if (RelayPlay.Enabled || Application.platform!=RuntimePlatform.WebGLPlayer) return false;
            var url = new Uri(new Uri(Application.absoluteURL), "/seat/"+ScopeId(RoomClient.Endpoint, Application.absoluteURL));
            if (url.Scheme!=Uri.UriSchemeHttps && !url.IsLoopback) return false;
            var request=UnityWebRequest.Post(url.AbsoluteUri, JsonUtility.ToJson(packet), "application/json");
            request.timeout=4;
            request.redirectLimit=0;
            try
            {
                request.SendWebRequest().completed += _ =>
                {
                    using (request)
                    {
                        if (restore==null) return;
                        SeatRequest reply=null;
                        if (request.result==UnityWebRequest.Result.Success)
                        {
                            try { reply=JsonUtility.FromJson<SeatRequest>(request.downloadHandler.text); }
                            catch (ArgumentException) { }
                        }
                        restore(reply?.code,reply?.key);
                    }
                };
                return true;
            }
            catch (InvalidOperationException)
            {
                request.Dispose();
                return false;
            }
        }

        internal static void SaveSeat(string code,string key) =>
            TrySend(new SeatRequest {op="save", code=code, key=key});
        internal static void ForgetSeat() => TrySend(new SeatRequest {op="clear"});

        // A missing cookie or unavailable endpoint must also complete a pending invitation.
        internal static void LoadSeat(Action<string,string> complete)
        {
            if (!TrySend(new SeatRequest {op="load"},complete)) complete(null,null);
        }

        public static string Get(string key) => PlayerPrefs.GetString(Scope(key),null);

        public static void Set(string key,string value)
        {
            string name=Scope(key);
            if (value==null) PlayerPrefs.DeleteKey(name);
            else PlayerPrefs.SetString(name,value);
            PlayerPrefs.Save();
        }

        internal static string Secret()
        {
            var bytes=new byte[32];
            using var rng=RandomNumberGenerator.Create();
            rng.GetBytes(bytes);
            return BitConverter.ToString(bytes).Replace("-","").ToLowerInvariant();
        }
    }
}
