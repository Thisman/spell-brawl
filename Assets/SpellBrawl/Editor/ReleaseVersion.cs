using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace SpellBrawl.Editor
{
    public sealed class ReleaseVersion : IPreprocessBuildWithReport
    {
        const string Specification = "Assets/SpellBrawl/Documentation~/Specification/README.md";
        const string Heading = "# Spell Brawl · спецификация ";

        public enum Part { Major, Minor, Patch }

        public static string Current => Require(PlayerSettings.bundleVersion);
        public int callbackOrder => -1000;
        public void OnPreprocessBuild(BuildReport report) => Validate();

        static string Require(string version)
        {
            string[] parts = version?.Split('.');
            if (parts == null || parts.Length != 3 || parts.Any(part =>
                part.Length == 0 || (part.Length > 1 && part[0] == '0') ||
                part.Any(c => c < '0' || c > '9')))
                throw new BuildFailedException("PlayerSettings.bundleVersion must be MAJOR.MINOR.PATCH " +
                    "using decimal digits without leading zeros, prefixes or suffixes.");
            return version;
        }

        public static string Next(string version, Part part)
        {
            string[] parts = Require(version).Split('.');
            int index = (int)part;
            if (index < 0 || index >= parts.Length) throw new ArgumentOutOfRangeException(nameof(part));
            var number = BigInteger.Parse(parts[index], CultureInfo.InvariantCulture);
            parts[index] = (number + 1).ToString(CultureInfo.InvariantCulture);
            for (int i = index + 1; i < parts.Length; ++i) parts[i] = "0";
            return string.Join(".", parts);
        }

        static void Bump(Part part)
        {
            string before = Current;
            string next = Next(before, part);
            CheckSpecification(before);
            string document = File.ReadAllText(Specification);
            File.WriteAllText(Specification, Heading + next + document.Substring(Heading.Length + before.Length));
            PlayerSettings.bundleVersion = next;
            AssetDatabase.SaveAssets();
            Debug.Log($"Spell Brawl version changed from {before} to {Current}.");
        }

        [MenuItem("Spell Brawl/Version/Bump patch")]
        public static void Patch() => Bump(Part.Patch);

        [MenuItem("Spell Brawl/Version/Bump minor")]
        public static void Minor() => Bump(Part.Minor);

        [MenuItem("Spell Brawl/Version/Bump major")]
        public static void Major() => Bump(Part.Major);

        static void CheckSpecification(string version)
        {
            if (!File.Exists(Specification) || File.ReadLines(Specification).FirstOrDefault() != Heading + version)
                throw new BuildFailedException($"Expected specification {version} in {Specification}. " +
                    "Review the requirements and run python Tools/Spec/check.py --write.");
        }

        [MenuItem("Spell Brawl/Version/Validate")]
        public static void Validate()
        {
            CheckSpecification(Current);
            Debug.Log($"Spell Brawl v{Current}");
        }
    }
}
