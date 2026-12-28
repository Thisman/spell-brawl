using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using SpellBrawl.Editor;
using UnityEditor;

namespace SpellBrawl.Tests
{
    public sealed class ClientBuildTests
    {
        [TestCase(BuildTarget.WebGL,BuildTargetGroup.WebGL,"Builds/Web")]
        [TestCase(BuildTarget.StandaloneOSX,BuildTargetGroup.Standalone,"Builds/macOS/SpellBrawl.app")]
        [TestCase(BuildTarget.StandaloneWindows64,BuildTargetGroup.Standalone,"Builds/Windows/SpellBrawl.exe")]
        [TestCase(BuildTarget.Android,BuildTargetGroup.Android,"Builds/Android/")]
        [TestCase(BuildTarget.iOS,BuildTargetGroup.iOS,"Builds/iOS")]
        public void ProfilesShareOnlyPlayerScenesAndPreserveTheReleaseVersion(
            BuildTarget target,BuildTargetGroup group,string output)
        {
            string version=ReleaseVersion.Current;
            var profile=ClientBuild.Profile(target);
            Assert.AreEqual(target,profile.target);
            Assert.AreEqual(group,profile.targetGroup);
            if (group==BuildTargetGroup.Standalone)
                Assert.AreEqual((int)StandaloneBuildSubtarget.Player,profile.subtarget);
            if (target==BuildTarget.Android)
                StringAssert.StartsWith(output,profile.locationPathName);
            else Assert.AreEqual(output,profile.locationPathName);
            CollectionAssert.AreEqual(new[]{"Main","Lobby","Wardrobe","Preparation","Battle","Settings"}
                .Select(name => "Assets/SpellBrawl/Scenes/Game/"+name+".unity"),profile.scenes);
            foreach (string scene in profile.scenes) Assert.IsTrue(File.Exists(scene),scene);
            Assert.AreEqual(version,ReleaseVersion.Current);
        }

        [Test]
        public void UnknownTargetCannotSilentlyOverwriteAnExistingBuild() =>
            Assert.Throws<ArgumentOutOfRangeException>(()=>ClientBuild.Profile(BuildTarget.NoTarget));
    }
}
