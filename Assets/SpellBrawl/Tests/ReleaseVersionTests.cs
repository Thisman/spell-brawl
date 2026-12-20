using NUnit.Framework;
using SpellBrawl.Editor;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using Part = SpellBrawl.Editor.ReleaseVersion.Part;

namespace SpellBrawl.Tests
{
    public class ReleaseVersionTests
    {
        [TestCase("0.0.0", Part.Patch, "0.0.1")]
        [TestCase("2.9.99", Part.Patch, "2.9.100")]
        [TestCase("0.9.3", Part.Minor, "0.10.0")]
        [TestCase("2.9.99", Part.Major, "3.0.0")]
        [TestCase("1.2.4294967295", Part.Patch, "1.2.4294967296")]
        public void BumpOnlyResetsLowerComponents(string current, Part change, string expected)
        {
            Assert.AreEqual(expected, ReleaseVersion.Next(current, change));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase(".0.1")]
        [TestCase("1..0")]
        [TestCase("1.0")]
        [TestCase("1.0.0.0")]
        [TestCase("v1.0.0")]
        [TestCase("01.0.0")]
        [TestCase("1.00.0")]
        [TestCase("1.0.02")]
        [TestCase("1.0.-1")]
        [TestCase("1.0.+1")]
        [TestCase("1.0.３")]
        [TestCase(" 1.0.0")]
        [TestCase("1.0.0\n")]
        [TestCase("1.0.0-rc.1")]
        [TestCase("1.0.0+build")]
        public void RejectsMalformedOrNonReleaseNumbers(string version)
        {
            Assert.Throws<BuildFailedException>(() => ReleaseVersion.Next(version, Part.Minor));
        }

        [Test]
        public void RepeatedBuildChecksKeepTheVersionDisplayedInGame()
        {
            string before = PlayerSettings.bundleVersion;
            var check = new ReleaseVersion();
            check.OnPreprocessBuild(null);
            check.OnPreprocessBuild(null);
            Assert.AreEqual(before, ReleaseVersion.Current);
            Assert.AreEqual(before, Application.version);
        }
    }
}
