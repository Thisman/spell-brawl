using System.IO;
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
                // Inspection scenes must stay in the Editor even if added to Build Settings.
                scenes = new[] { Paths + "Main.unity" },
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
            // Inline the sprite so its reduced-motion query follows the page.
            // Keep it behind the canvas and retire its animations when Unity starts.
            string summon=File.ReadAllText("Assets/SpellBrawl/Editor/Summon.svg.bytes");
            const string fit="<meta name=\"viewport\" content=\"width=device-width, initial-scale=1, viewport-fit=cover\">"+
                "<style>html,body{overflow:hidden;overscroll-behavior:none}"+
                "html{box-sizing:border-box;height:100vh;height:100dvh;"+
                "padding:env(safe-area-inset-top) env(safe-area-inset-right) env(safe-area-inset-bottom) env(safe-area-inset-left)}"+
                "body{position:relative;height:100%;"+
                "background:radial-gradient(ellipse at 50% 46%,#502f77 0,#29194b 38%,#17102e 80%)}"+
                "#summon{position:absolute;pointer-events:none;left:50%;transform:translate(-50%,-50%);"+
                "--art:min(78vw,54vh,396px);--caption:clamp(14px,2.25vh,18px);width:var(--art);"+
                "top:calc(50% - .025 * var(--art) - 11px - 1.275 * var(--caption))}"+
                "canvas{position:relative;display:block;width:100%!important;height:100%!important;"+
                "background:transparent!important;touch-action:none;outline:0;"+
                "-webkit-touch-callout:none;-webkit-user-select:none;user-select:none}</style>";
            const string canvas = "<canvas ";
            const string config = "arguments: [],";
            const string ready = ".then((unityInstance) => {";
            // The Minimal template injects a second viewport tag and fixes the
            // canvas to the window on phones, bypassing the safe-area padding.
            int mobile=html.IndexOf("if (/iPhone|iPad|iPod|Android/i.test(navigator.userAgent))",System.StringComparison.Ordinal);
            int launch=html.IndexOf("createUnityInstance(",System.StringComparison.Ordinal);
            if (mobile<0 || launch<=mobile || !html.Contains(canvas) || !html.Contains(config) || !html.Contains(ready))
                throw new BuildFailedException("Unexpected Unity Web template.");
            html=html.Remove(mobile,launch-mobile)
                .Replace("</head>",fit+"</head>").Replace("Unity Web Player | ","")
                .Replace(canvas,summon+"\n    "+canvas)
                .Replace(config,config+"\n        matchWebGLToCanvasSize: false,")
                .Replace(ready,ready+"\n        document.getElementById('summon').remove();");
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
