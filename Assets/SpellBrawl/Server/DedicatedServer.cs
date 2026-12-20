#if UNITY_EDITOR || !UNITY_WEBGL
using System;
using System.IO;
using UnityEngine;
using SpellBrawl.Server;

namespace SpellBrawl
{
    // One instance in the server scene. Transport and the HTTP fallback share
    // the same authority and are pumped on Unity's main thread.
    [DisallowMultipleComponent]
    public sealed class DedicatedServer : MonoBehaviour
    {
        [SerializeField] ushort port=7777;
        [SerializeField] ushort httpPort=4174;
        UnityArenaServer arena;
        UnityRoomHost transport;
        WebHost web;
        double flushAt;

        public static string Argument(string key,string fallback=null)
        {
            string[] args=Environment.GetCommandLineArgs();
            int index=Array.IndexOf(args,key);
            return index>=0 && index<args.Length-1 ? args[index+1] : fallback;
        }

        static string DefaultWebRoot()
        {
            var sibling=Path.GetFullPath(Path.Combine(Application.dataPath,"..","..","Web"));
            if(Directory.Exists(sibling))return sibling;
            return Path.GetFullPath("Builds/Web");
        }

        void Awake()
        {
            Application.runInBackground=true;
            Application.targetFrameRate=60;
            QualitySettings.vSyncCount=0;
            try
            {
                if(ushort.TryParse(Argument("-gamePort"),out ushort game))port=game;
                if(ushort.TryParse(Argument("-httpPort"),out ushort http))httpPort=http;
                string root=Argument("-webRoot",DefaultWebRoot());
                arena=new UnityArenaServer(directory:Argument("-roomData"));
                bool listenAll=Array.IndexOf(Environment.GetCommandLineArgs(),"-listenAll")>=0;
                transport=new UnityRoomHost(arena.Exchange,port,listenAll);
                if(httpPort>0)web=new WebHost(root,httpPort,arena.Exchange,Argument("-publicOrigin"));
                Debug.Log($"Spell Brawl server ready. Unity Transport {transport.Port}/ws, HTTP {httpPort}, web root {root}");
            }
            catch(Exception e)
            {
                Close();
                Debug.LogException(e);
                if(!Application.isEditor)Application.Quit(1);
            }
        }

        void Update()
        {
            transport?.Update();
            web?.Update();
            if(Time.realtimeSinceStartupAsDouble<flushAt)return;
            flushAt=Time.realtimeSinceStartupAsDouble+1;
            arena?.Flush();
        }

        void OnDestroy() => Close();
        void Close()
        {
            web?.Dispose();
            transport?.Dispose();
            arena?.Dispose();
            web=null;
            transport=null;
            arena=null;
        }
    }
}
#endif
