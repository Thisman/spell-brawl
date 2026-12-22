using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using Debug = UnityEngine.Debug;

namespace SpellBrawl.Editor
{
    // Only the two player outputs belong on the host. Keep room saves, logs,
    // debug symbols, test recordings and Unity import caches out of the web root.
    public static class PackageBuild
    {
        const string AssetsRoot = "Assets/SpellBrawl/";
        const string Linux = "Server/SpellBrawl.x86_64";
        const string ItchName = "Spell-Brawl-Itch";
        static string[] WebFiles => new[] { "index.html", "Build/Web.loader.js", "Build/Web.data",
            "Build/Web.framework.js", "Build/Web.wasm" };

        [MenuItem("Spell Brawl/Build/Pack website")]
        public static void Website()
        {
            foreach (string file in WebFiles.Select(path => "Web/" + path).Concat(new[] {
                Linux, "Server/UnityPlayer.so", "Server/SpellBrawl_Data/globalgamemanagers"}))
                if (!File.Exists("Builds/" + file))
                    throw new BuildFailedException("Missing " + file + ". Build the Web player and Linux Dedicated Server first.");

            Pack("Spell-Brawl-Web", archive =>
            {
                AddTree(archive, "Builds/Web", "Web");
                AddTree(archive, "Builds/Server", "Server");
                AddLicenses(archive);
                Add(archive, AssetsRoot + "Documentation~/Hosting.md", "Hosting.md");
            });
        }

        [MenuItem("Spell Brawl/Build/Pack itch.io")]
        public static void Itch()
        {
            const string root = "Builds/Web/";
            foreach (string file in WebFiles)
                if (!File.Exists(root + file) || new FileInfo(root + file).Length == 0)
                    throw new BuildFailedException("Missing or empty " + root + file + ". Build the Web player first.");

            Pack(ItchName, archive =>
            {
                // Keep Unity's Minimal template paths intact under itch's per-upload URL.
                foreach (string file in WebFiles) Add(archive, root + file, file);
                foreach (string folder in new[] { "TemplateData", "StreamingAssets" })
                    if (Directory.Exists(root + folder)) AddTree(archive, root + folder, folder);
                const string image = "spell-brawl-duel.jpg";
                if (File.Exists(root + image)) Add(archive, root + image, image);
                AddLicenses(archive);
            }, CheckItchArchive);
        }

        [MenuItem("Spell Brawl/Tests/Check itch.io package")]
        public static void CheckItch()
        {
            CheckItchArchive("Builds/" + ItchName + ".zip");
            Debug.Log("itch.io package verified.");
        }

        static void CheckItchArchive(string path)
        {
            using var stream = File.OpenRead(path);
            using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
            foreach (var entry in archive.Entries)
            {
                string name = entry.FullName;
                if (name.Contains("\\") || name.Contains(":") || name.EndsWith(".pdb", StringComparison.OrdinalIgnoreCase) ||
                    name.Split('/').Any(part => part.Length == 0 || part == "." || part == ".." ||
                        part.Equals("Server", StringComparison.OrdinalIgnoreCase)))
                    throw new BuildFailedException("Unexpected itch.io archive entry " + name);
            }
            foreach (string file in WebFiles)
                if (archive.Entries.Count(entry => entry.FullName == file) != 1 || archive.GetEntry(file).Length == 0)
                    throw new BuildFailedException("Missing, empty or duplicate itch.io player file " + file);

            using var reader = new StreamReader(archive.GetEntry("index.html").Open());
            string html = reader.ReadToEnd();
            if (Regex.IsMatch(html, @"<base\b", RegexOptions.IgnoreCase))
                throw new BuildFailedException("Remove the base URL from the Unity Minimal template for itch.io.");
            // These are the literal paths emitted by the project's Unity Minimal template.
            void CheckPath(string field, string expected)
            {
                var hits = Regex.Matches(html, @"\b" + field + @"\b[""']?\s*[:=]\s*[""']([^""']+)[""']",
                    RegexOptions.IgnoreCase);
                string value = hits.Count == 1 ? hits[0].Groups[1].Value : null;
                if (value != expected && value != "./" + expected)
                    throw new BuildFailedException("Expected a relative " + field + " in index.html pointing to " + expected);
            }
            CheckPath("src", "Build/Web.loader.js");
            CheckPath("dataUrl", "Build/Web.data");
            CheckPath("frameworkUrl", "Build/Web.framework.js");
            CheckPath("codeUrl", "Build/Web.wasm");
            CheckPath("streamingAssetsUrl", "StreamingAssets");
        }

        static void AddLicenses(ZipArchive archive)
        {
            foreach (string path in Directory.GetFiles(AssetsRoot + "Licenses", "*.txt"))
                Add(archive, path, "Licenses/" + Path.GetFileName(path));
        }

        [MenuItem("Spell Brawl/Build/Export Unity project")]
        public static void Sources()
        {
            Pack("Spell-Brawl-Unity", archive =>
            {
                foreach (string folder in new[] {"Assets", "Packages", "ProjectSettings"})
                    AddTree(archive, folder, folder);
                if (Directory.Exists("Tools")) AddTree(archive, "Tools", "Tools");
                Add(archive, "README.md", "README.md");
                Add(archive, "AGENTS.md", "AGENTS.md");
                Add(archive, ".gitignore", ".gitignore");
            });
        }

        static void Pack(string name, Action<ZipArchive> write, Action<string> validate = null)
        {
            ReleaseVersion.Validate();
            Directory.CreateDirectory("Builds");
            string output = "Builds/" + name + ".zip";
            string temp = output + ".tmp";
            try
            {
                using (var stream = File.Create(temp))
                using (var archive = new ZipArchive(stream, ZipArchiveMode.Create))
                    write(archive);
                validate?.Invoke(temp);
                if (File.Exists(output)) File.Replace(temp, output, null);
                else File.Move(temp, output);
                Debug.Log("Archive created at " + Path.GetFullPath(output));
            }
            finally
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
        }

        static void AddTree(ZipArchive archive, string source, string destination)
        {
            foreach (string path in Directory.GetFiles(source).OrderBy(p => p, StringComparer.Ordinal))
            {
                string name = Path.GetFileName(path);
                if (name.StartsWith(".", StringComparison.Ordinal) || name.EndsWith(".pdb", StringComparison.OrdinalIgnoreCase) ||
                    name.EndsWith(".log", StringComparison.OrdinalIgnoreCase)) continue;
                Add(archive, path, destination + "/" + name);
            }
            foreach (string path in Directory.GetDirectories(source).OrderBy(p => p, StringComparer.Ordinal))
            {
                string name = Path.GetFileName(path);
                if (name.StartsWith(".", StringComparison.Ordinal) || name.Contains("DontShip") ||
                    name.Contains("DoNotShip") || name == "Highlights" || name == "obj" || name == "bin") continue;
                AddTree(archive, path, destination + "/" + name);
            }
        }

        static void Add(ZipArchive archive, string path, string name)
        {
            var entry = archive.CreateEntry(name, CompressionLevel.Optimal);
            bool executable = name == Linux || name.EndsWith(".so");
            entry.ExternalAttributes = (executable ? 0x81ed : 0x81a4) << 16;
            using var input = File.OpenRead(path);
            using var output = entry.Open();
            input.CopyTo(output);
        }
    }
}
