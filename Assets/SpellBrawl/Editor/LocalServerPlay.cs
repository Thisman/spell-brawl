using System.Net;
using System.Net.Sockets;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Toolbars;
using UnityEngine;

namespace SpellBrawl.Editor
{
    [InitializeOnLoad]
    public static class LocalServerPlay
    {
        const string Menu = "Spell Brawl/Play with Local Server";
        const string PreviousScene = "SpellBrawl.PreviousPlayScene";

        static LocalServerPlay() => EditorApplication.playModeStateChanged += OnPlayMode;

        [MainToolbarElement(Menu, defaultDockPosition = MainToolbarDockPosition.Middle)]
        static MainToolbarElement Button() => new MainToolbarButton(
            new MainToolbarContent("Play + Server", "Play Main with a local Spell Brawl server"), Play)
            { enabled = CanPlay() };

        [MenuItem(Menu, true)]
        static bool CanPlay() => !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling;

        [MenuItem(Menu)]
        static void Play()
        {
            if (!CanPlay()) return;
            var main = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePaths.Game+"Main.unity");
            if (!main) throw new System.InvalidOperationException("Main scene not found.");
            SessionState.SetString(PreviousScene, AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
            EditorSceneManager.playModeStartScene = main;
            RoomClient.PlayEndpoint = RoomClient.DefaultEndpoint;
            EditorApplication.EnterPlaymode();
        }

        static void OnPlayMode(PlayModeStateChange state)
        {
            MainToolbar.Refresh(Menu);
            if (state != PlayModeStateChange.EnteredEditMode || RoomClient.PlayEndpoint.Length == 0) return;
            var previous = SessionState.GetString(PreviousScene, "");
            EditorSceneManager.playModeStartScene = previous.Length == 0 ? null :
                AssetDatabase.LoadAssetAtPath<SceneAsset>(previous);
            SessionState.EraseString(PreviousScene);
            RoomClient.PlayEndpoint = "";
        }

        // EnteredPlayMode can arrive after the client's first Update and its initial ping.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void StartServer()
        {
            if (RoomClient.PlayEndpoint.Length == 0) return;
            bool http = Available(DedicatedServer.HttpPort);
            bool game = Available(DedicatedServer.GamePort);
            if (http && game)
                new GameObject("Local Spell Brawl Server").AddComponent<DedicatedServer>();
            else if (http != game)
                Debug.LogWarning("Local server not started. Only one of the ports 4174 and 7777 is available.");
            else
                Debug.Log("Using existing local server on ports 4174 and 7777.");
        }

        public static bool Available(int port)
        {
            using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            try
            {
                socket.Bind(new IPEndPoint(IPAddress.Loopback,port));
                return true;
            }
            catch (SocketException) { return false; }
        }
    }
}
