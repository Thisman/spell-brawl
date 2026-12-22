using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SpellBrawl.Editor
{
    // Keep scene selection, version and platform settings shared. Profiles do
    // not override PlayerSettings or carry a second copy of the game version.
    public static class ClientBuild
    {
        static readonly BuildTarget[] targets={
            BuildTarget.WebGL,BuildTarget.StandaloneOSX,BuildTarget.StandaloneWindows64,
            BuildTarget.Android,BuildTarget.iOS
        };

        [MenuItem("Spell Brawl/Build/macOS player")]
        public static void Mac() => Build(BuildTarget.StandaloneOSX);

        [MenuItem("Spell Brawl/Build/Windows player")]
        public static void Windows() => Build(BuildTarget.StandaloneWindows64);

        [MenuItem("Spell Brawl/Build/Android player")]
        public static void Android() => Build(BuildTarget.Android);

        [MenuItem("Spell Brawl/Build/iOS Xcode project")]
        public static void IOS() => Build(BuildTarget.iOS);

        public static BuildPlayerOptions Profile(BuildTarget target)
        {
            string path=target switch
            {
                BuildTarget.WebGL=>"Builds/Web",
                BuildTarget.StandaloneOSX=>"Builds/macOS/SpellBrawl.app",
                BuildTarget.StandaloneWindows64=>"Builds/Windows/SpellBrawl.exe",
                BuildTarget.Android=>EditorUserBuildSettings.exportAsGoogleAndroidProject
                    ? "Builds/Android/Gradle"
                    : "Builds/Android/SpellBrawl"+(EditorUserBuildSettings.buildAppBundle ? ".aab" : ".apk"),
                BuildTarget.iOS=>"Builds/iOS",
                _=>throw new ArgumentOutOfRangeException(nameof(target),"Unsupported client target.")
            };
            var group=BuildPipeline.GetBuildTargetGroup(target);
            return new BuildPlayerOptions {
                target=target,targetGroup=group,locationPathName=path,
                subtarget=group==BuildTargetGroup.Standalone ? (int)StandaloneBuildSubtarget.Player : 0,
                scenes=WebBuild.PlayerScenes,options=BuildOptions.None
            };
        }

        static void Validate(BuildPlayerOptions profile)
        {
            foreach (string scene in profile.scenes)
                if (!File.Exists(scene)) throw new BuildFailedException("Missing client scene "+scene);
            if (profile.target==BuildTarget.WebGL) return;
            var network=Resources.Load<RoomNetworkSettings>("NetworkSettings");
            if (!network || !network.UsesRelay && string.IsNullOrEmpty(network.Endpoint))
                throw new BuildFailedException("Choose Relay or set a dedicated HTTPS origin in NetworkSettings.");
            var target=NamedBuildTarget.FromBuildTargetGroup(profile.targetGroup);
            if (string.IsNullOrWhiteSpace(PlayerSettings.GetApplicationIdentifier(target)))
                throw new BuildFailedException("Missing application identifier for "+profile.target);
            if (profile.target is not (BuildTarget.Android or BuildTarget.iOS)) return;
            if (PlayerSettings.defaultInterfaceOrientation!=UIOrientation.AutoRotation ||
                !PlayerSettings.allowedAutorotateToLandscapeLeft || !PlayerSettings.allowedAutorotateToLandscapeRight ||
                PlayerSettings.allowedAutorotateToPortrait || PlayerSettings.allowedAutorotateToPortraitUpsideDown)
                throw new BuildFailedException("Enable both landscape orientations only in Player Settings.");
            if (profile.target==BuildTarget.Android &&
                ((PlayerSettings.Android.targetArchitectures&AndroidArchitecture.ARM64)==0 ||
                 PlayerSettings.GetScriptingBackend(target)!=ScriptingImplementation.IL2CPP ||
                 !PlayerSettings.Android.forceInternetPermission))
                throw new BuildFailedException("Android needs IL2CPP, ARM64 and Internet Access set to Require.");
            if (profile.target==BuildTarget.iOS && PlayerSettings.iOS.targetDevice!=iOSTargetDevice.iPhoneAndiPad)
                throw new BuildFailedException("Enable iPhone and iPad in Player Settings.");
        }

        [MenuItem("Spell Brawl/Build/Check client profiles")]
        public static void CheckProfiles()
        {
            string version=ReleaseVersion.Current;
            foreach (var profile in targets.Select(Profile))
            {
                bool available=BuildPipeline.IsBuildTargetSupported(profile.targetGroup,profile.target);
                if (available) Validate(profile);
                Debug.Log($"Spell Brawl v{version} {profile.target} → {profile.locationPathName} " +
                    (available ? "(module available)" : "(build module unavailable)"));
            }
        }

        internal static void Build(BuildTarget target)
        {
            var profile=Profile(target);
            if (!BuildPipeline.IsBuildTargetSupported(profile.targetGroup,target))
                throw new BuildFailedException("Build support is unavailable for "+target+" in this Editor.");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Validate(profile);
            Directory.CreateDirectory(Path.GetDirectoryName(profile.locationPathName));
            var report=BuildPipeline.BuildPlayer(profile);
            if (report.summary.result!=BuildResult.Succeeded)
                throw new BuildFailedException(target+" build failed: "+report.summary.result);
            Debug.Log($"Spell Brawl v{ReleaseVersion.Current} player ready in {profile.locationPathName}.");
        }
    }
}
