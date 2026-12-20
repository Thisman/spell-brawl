using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpellBrawl
{
    // All platforms run the same game. Consume the incoming scene link once
    // so that returning to Main from a gallery cannot open it again.
    [RequireComponent(typeof(Camera))]
#if UNITY_6000_7_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public sealed class GameEntry : MonoBehaviour
    {
        static bool started;
        public static bool Testing { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetLaunch() => started = Testing = false;

        public static string Parameter(string address, string name)
        {
            if (!Uri.TryCreate(address, UriKind.Absolute, out var url)) return null;
            foreach (string pair in url.Query.TrimStart('?').Split('&'))
            {
                int i = pair.IndexOf('=');
                if (i > 0 && pair.Substring(0,i) == name)
                    return Uri.UnescapeDataString(pair.Substring(i+1).Replace('+',' '));
            }
            return null;
        }

        public static string SceneFor(string address) => Parameter(address, "scene") switch
        {
            "spells" => "Spells",
            "models" => "Customization",
            _ => "Main"
        };

        void Awake()
        {
            Application.runInBackground = true;
            if (!started)
            {
                started = true;
                string url = Application.absoluteURL;
                Testing = Uri.TryCreate(url,UriKind.Absolute,out var address) && address.IsLoopback && Parameter(url,"testing")=="1";
                string language = Parameter(url, "lang");
                if (!PlayerPrefs.HasKey("spellbrawl.language") && (language == "en" || language == "ru"))
                    PlayerPrefs.SetString("spellbrawl.language", language);
                string scene = SceneFor(url);
                if (scene != "Main")
                {
                    SceneManager.LoadScene(scene);
                    return;
                }
            }
            gameObject.AddComponent<LocalGame>();
        }
    }
}
