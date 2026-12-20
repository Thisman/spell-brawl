using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SpellBrawl.Editor
{
    public static class WebBuild
    {
        const string Paths = "Assets/SpellBrawl/Scenes/";
        [MenuItem("Spell Brawl/Build/Web player")]
        public static void Build()
        {
            if(!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WebGL, BuildTarget.WebGL))
                throw new BuildFailedException("Install Web Build Support for this Editor.");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                target = BuildTarget.WebGL, locationPathName = "Builds/Web",
                scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(),
                options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException("Web build failed: " + report.summary.result);
            Debug.Log("Web player ready in Builds/Web.");
        }

        // Fit the standard Unity Minimal template to the viewport. The player
        // and its loader come unmodified from the editor's Web build support.
        [UnityEditor.Callbacks.PostProcessBuild(500)]
        public static void FitCanvas(BuildTarget target, string output)
        {
            if (target!=BuildTarget.WebGL) return;
            string file=Path.Combine(output,"index.html");
            var html=File.ReadAllText(file);
            // The original summon sprite is under the canvas pixels. The first
            // opaque player frame covers it without a second layer or startup code.
            string summon=System.Convert.ToBase64String(File.ReadAllBytes("Assets/SpellBrawl/Editor/Summon.svg.bytes"));
            string fit="<style>body{background:#17102e;overflow:hidden}canvas{display:block;width:100vw!important;height:100vh!important;touch-action:none;outline:0;"+
                "--art:min(78vw,54vh,396px);--caption:clamp(14px,2.25vh,18px);"+
                // Retain the original art position without displaying estimated progress.
                "background:url('data:image/svg+xml;base64,"+summon+"') center calc(50% - .025 * var(--art) - 11px - 1.275 * var(--caption)) / var(--art) auto no-repeat,"+
                "radial-gradient(ellipse at 50% 46%,#502f77 0,#29194b 38%,#17102e 80%)!important}</style>";
            html=html.Replace("</head>",fit+"</head>").Replace("Unity Web Player | ","");
            // WebResolution.jslib owns the render target size. CSS still fills the viewport.
            const string config = "arguments: [],";
            if (!html.Contains(config)) throw new BuildFailedException("Unexpected Unity Web template.");
            html=html.Replace(config,config+"\n        matchWebGLToCanvasSize: false,");
            File.WriteAllText(file,html);
            const string shareImage="spell-brawl-duel.jpg";
            File.Copy("Assets/SpellBrawl/Editor/"+shareImage,Path.Combine(output,shareImage),true);
        }

        [MenuItem("Spell Brawl/Open game")]
        static void Game() => Open("Main");
        [MenuItem("Spell Brawl/Inspect spells")]
        static void Spells() => Open("Spells");
        [MenuItem("Spell Brawl/Inspect effects")]
        static void Effects() => Open("Effects");
        [MenuItem("Spell Brawl/Inspect models")]
        static void Models() => Open("Customization");
        static void Open(string name)
        {
            if (!EditorApplication.isPlaying && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(Paths + name + ".unity");
        }
    }
}
