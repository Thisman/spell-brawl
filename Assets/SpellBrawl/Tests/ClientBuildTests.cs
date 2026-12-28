using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using NUnit.Framework;
using SpellBrawl.Editor;
using UnityEditor;
using UnityEngine;

namespace SpellBrawl.Tests
{
    public sealed class ClientBuildTests
    {
        [Test]
        public void LocalServerPlayLeavesAnExistingListenerAlone()
        {
            var listener = new TcpListener(IPAddress.Loopback,0);
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;
            try
            {
                Assert.IsFalse(LocalServerPlay.Available(port));
                Assert.IsTrue(listener.Server.IsBound);
            }
            finally { listener.Stop(); }
            Assert.IsTrue(LocalServerPlay.Available(port));
            Assert.IsTrue(LocalServerPlay.Available(port));
        }

        [Test]
        public void LocalServerPlayDoesNotChangeTheSavedEndpoint()
        {
            var original = RoomClient.Endpoint;
            var saved = PlayerPrefs.GetString("spellbrawl.api");
            try
            {
                RoomClient.PlayEndpoint = RoomClient.DefaultEndpoint;
                Assert.AreEqual("http://127.0.0.1:4174/api",RoomClient.Endpoint);
                RoomClient.Endpoint = "http://127.0.0.1:8123";
                Assert.AreEqual("http://127.0.0.1:8123/api",RoomClient.Endpoint);
                Assert.AreEqual(saved,PlayerPrefs.GetString("spellbrawl.api"));
            }
            finally { RoomClient.PlayEndpoint = ""; }
            Assert.AreEqual(original,RoomClient.Endpoint);
        }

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
