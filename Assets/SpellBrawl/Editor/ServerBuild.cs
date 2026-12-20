using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SpellBrawl.Editor
{
    public static class ServerBuild
    {
        const string Path="Assets/SpellBrawl/Scenes/DedicatedServer.unity";

        [MenuItem("Spell Brawl/Open dedicated server")]
        public static void Open()
        {
            if(EditorApplication.isPlaying || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            EditorSceneManager.OpenScene(Path);
        }

        [MenuItem("Spell Brawl/Build/Linux Dedicated Server")]
        public static void Linux() => Build(BuildTarget.StandaloneLinux64,"Builds/Server/SpellBrawl.x86_64",StandaloneBuildSubtarget.Server);

        [MenuItem("Spell Brawl/Build/Local macOS server")]
        public static void Mac() => Build(BuildTarget.StandaloneOSX,"Builds/LocalServer/SpellBrawl.app",StandaloneBuildSubtarget.Player);

        static void Build(BuildTarget target,string output, StandaloneBuildSubtarget subtarget)
        {
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                target=target, subtarget=(int)subtarget, locationPathName=output, scenes=new[] {Path}, options=BuildOptions.None
            });
            if(report.summary.result!=BuildResult.Succeeded)throw new BuildFailedException("Server build failed: "+report.summary.result);
            Debug.Log("Server built in "+output);
        }
    }
}
