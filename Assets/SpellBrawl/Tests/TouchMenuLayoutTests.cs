using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace SpellBrawl.Tests
{
    public sealed class TouchMenuLayoutTests
    {
        static void Fits(VisualElement parent,params string[] controls)
        {
            foreach (string name in controls)
            {
                Rect rect = parent.Q(name).worldBound;
                Assert.Greater(rect.width,0,name);
                Assert.Greater(rect.height,0,name);
                Assert.That(rect.xMin,Is.GreaterThanOrEqualTo(parent.worldBound.xMin-1),name);
                Assert.That(rect.yMin,Is.GreaterThanOrEqualTo(parent.worldBound.yMin-1),name);
                Assert.That(rect.xMax,Is.LessThanOrEqualTo(parent.worldBound.xMax+1),name);
                Assert.That(rect.yMax,Is.LessThanOrEqualTo(parent.worldBound.yMax+1),name);
            }
        }

        [UnityTest]
        public IEnumerator ResultsKeepBothActionsClearOfScoresAndNavigation()
        {
            using var preview = new LayoutPreview("Battle/Results",980,720);
            var root = preview.Root;
            var overlay = UnityEditor.AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(
                "Assets/SpellBrawl/UI/Overlay.uxml");
            overlay.CloneTree(root);
            root.Q("nav").AddToClassList("in-room");
            yield return preview.Layout();
            Fits(root,"score-panel","score9","home","again","nav");
            foreach (var name in new[] {"home","again"})
                Assert.Greater(root.Q(name).worldBound.yMin,root.Q("score9").worldBound.yMax);
            Assert.IsFalse(root.Q("score-panel").worldBound.Overlaps(root.Q("nav").worldBound));
            Assert.IsFalse(root.Q("home").worldBound.Overlaps(root.Q("again").worldBound));
        }

        [UnityTest]
        public IEnumerator PreviewDragAreaIsSeparateFromOutfitButtons()
        {
            using var preview = new LayoutPreview("Frontend/Outfit",980,720);
            yield return preview.Layout();
            Fits(preview.Root,"outfit-preview","outfit-close");
            for (int i=1;i<=OutfitCode.Count;i++) Fits(preview.Root,"character-"+i);
            var drag = preview.Root.Q("outfit-preview").worldBound;
            foreach (var button in preview.Root.Query<Button>().ToList())
                Assert.IsFalse(drag.Overlaps(button.worldBound),button.parent.parent.name);
        }

        [UnityTest]
        public IEnumerator SettingsAndJoinFitTheSharedViewport()
        {
            using (var preferences = new LayoutPreview("Settings",980,720))
            {
                var settings = preferences.Root.Q("settings");
                yield return preferences.Layout();
                Fits(settings,"settings-form","done","master","mute");
                Assert.LessOrEqual(settings.Q("mute").worldBound.yMax,settings.Q("done").worldBound.yMin);
            }
            using var preview = new LayoutPreview("Overlay",980,720);
            var root = preview.Root;
            root.Q("dialog").style.display = DisplayStyle.Flex;
            var panel = root.Q("dialog-panel");
            panel.AddToClassList("join");
            panel.Q("input").style.display = DisplayStyle.Flex;
            panel.Q("cancel").style.display = DisplayStyle.None;
            yield return preview.Layout();
            Fits(panel,"input","confirm","close");
            Assert.IsFalse(panel.worldBound.Overlaps(root.Q("language").worldBound));
        }
    }
}
