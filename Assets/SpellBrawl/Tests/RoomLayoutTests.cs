using System.Collections;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace SpellBrawl.Tests
{
    // Attach the actual UXML to an editor panel to resolve USS, transforms and
    // template overrides without entering Play Mode or resizing the Game view.
    internal sealed class LayoutPreview : System.IDisposable
    {
        sealed class PreviewWindow : EditorWindow { }
        readonly EditorWindow window;
        public VisualElement Root { get; }

        public LayoutPreview(string document, float width, float height)
        {
            var template = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/SpellBrawl/UI/"+document+".uxml");
            Assert.IsNotNull(template,document);
            Root = template.CloneTree();
            Root.style.position = Position.Absolute;
            Root.style.width = width;
            Root.style.height = height;
            window = ScriptableObject.CreateInstance<PreviewWindow>();
            window.position = new Rect(0,0,1,1);
            window.ShowPopup();
            window.rootVisualElement.Add(Root);
        }

        public IEnumerator Layout()
        {
            window.Repaint();
            yield return null;
            Root.panel.Pick(Vector2.zero);
        }

        public static void AssertCaptionFits(VisualElement slot)
        {
            var label = slot.Q<Label>("caption");
            var size = label.MeasureTextSize(label.text,0,VisualElement.MeasureMode.Undefined,
                0,VisualElement.MeasureMode.Undefined);
            Assert.LessOrEqual(size.x,label.contentRect.width,label.text);
            Assert.LessOrEqual(size.y,slot.Q<Button>().contentRect.height,label.text);
        }

        public void Dispose() => window.Close();
    }

    public sealed class RoomLayoutTests
    {
        [UnityTest]
        public IEnumerator MainMenuFitsTheNarrowestLayout()
        {
            using var preview = new LayoutPreview("Frontend/Home",980,720);
            var menu = preview.Root;
            Rect Box(string name) => menu.Q(name).worldBound;
            Assert.AreEqual("Быстрая игра",menu.Q("play").Q<Label>("caption").text);
            Assert.AreEqual("Войти в AB123",menu.Q("invite").Q<Label>("caption").text);
            menu.Q("invite").Q<Label>("caption").text = "Войти в WWWWWWWWWWWW";
            foreach (bool invited in new[] { false, true })
            foreach (bool resume in new[] { false, true })
            {
                menu.Q("invite").style.display = invited ? DisplayStyle.Flex : DisplayStyle.None;
                menu.Q("join").style.display = invited ? DisplayStyle.None : DisplayStyle.Flex;
                menu.Q("play").EnableInClassList("primary",!invited);
                menu.Q("resume").style.display = resume ? DisplayStyle.Flex : DisplayStyle.None;
                yield return preview.Layout();
                Assert.Greater(Box("logo").height,0);
                Assert.GreaterOrEqual(Box("logo").yMin,menu.worldBound.yMin);
                Assert.Less(Box("logo").yMax,Box("name").yMin);
                Assert.IsTrue(Box("name").Contains(Box("dice").center));
                float gap = Box("customize").yMin-Box(resume ? "resume" : invited ? "create" : "join").yMax;
                Assert.Greater(gap,0);
                var previous = Box("name");
                foreach (var name in new[] { "invite","play","create","join","resume","customize" })
                {
                    if (menu.Q(name).resolvedStyle.display == DisplayStyle.None) continue;
                    var button = Box(name);
                    var control = menu.Q(name).Q<Button>();
                    var image = control.Q("icon");
                    var icon = image.worldBound;
                    foreach (var element in new VisualElement[] { control, image })
                    {
                        Assert.AreEqual(10,element.resolvedStyle.paddingLeft,name);
                        Assert.AreEqual(10,element.resolvedStyle.paddingRight,name);
                        Assert.AreEqual(10,element.resolvedStyle.paddingTop,name);
                        Assert.AreEqual(10,element.resolvedStyle.paddingBottom,name);
                        Assert.AreEqual(28,element.contentRect.height,1,name);
                    }
                    LayoutPreview.AssertCaptionFits(menu.Q(name));
                    Assert.AreEqual(Box("create").size,button.size,name);
                    Assert.AreEqual(button.height,control.worldBound.height,1,name);
                    Assert.AreEqual(button.height,icon.width,1,name);
                    Assert.AreEqual(button.xMin,icon.xMin,1,name);
                    Assert.AreEqual(button.center.y,icon.center.y,1,name);
                    Assert.AreEqual(gap,button.yMin-previous.yMax,1,name);
                    Assert.Less(button.xMax,Box("home-preview").xMin,name);
                    previous = button;
                }
                Assert.Less(Box("customize").yMax,Box("footer").yMin);
                Assert.Less(Box("footer").yMax,menu.worldBound.yMax);
            }
        }

        [UnityTest]
        public IEnumerator LobbyFitsAllSeatsAndControls()
        {
            using var preview = new LayoutPreview("Frontend/Lobby",980,720);
            var lobby = preview.Root;
            Rect Box(string name) => lobby.Q(name).worldBound;
            Assert.AreEqual("AB123",lobby.Q("code").Q<Label>("caption").text);
            Assert.IsNotEmpty(lobby.Q("fill").Q<Label>("caption").text);
            foreach (bool teams in new[] { false, true })
            foreach (bool direct in new[] { false, true })
            {
                lobby.Q("team-actions").style.display = teams ? DisplayStyle.Flex : DisplayStyle.None;
                lobby.Q("direct-options").style.display = direct ? DisplayStyle.Flex : DisplayStyle.None;
                lobby.Q("code").EnableInClassList("long-code",direct);
                lobby.Q("code").Q<Label>("caption").text = direct ? "WWWWWWWWWWWW" : "AB123";
                yield return preview.Layout();
                var panel = Box("room-panel");
                Assert.GreaterOrEqual(panel.yMin-lobby.worldBound.yMin,60);
                Assert.LessOrEqual(panel.yMax,lobby.worldBound.yMax);
                Assert.Less(Box("occupancy").xMax,Box("share").xMin);
                Assert.Less(Box("share").xMax,Box("code").xMin);
                Assert.Less(Box("code").xMax,panel.xMax);
                LayoutPreview.AssertCaptionFits(lobby.Q("share"));
                LayoutPreview.AssertCaptionFits(lobby.Q("code"));
                Assert.AreEqual(Box("start").height,Box("code").height,1);
                Assert.AreEqual(Box("start").height,Box("share").height,1);
                Assert.AreEqual(Box("start").height,Box("ffa").height,1);
                Assert.Greater(Box("modes").yMin,Box("room-header").yMax);
                if (teams) Assert.Greater(Box("team-actions").yMin,Box("modes").yMax);
                for (int i=0;i<10;i++)
                {
                    var seat = Box("seat"+i);
                    Assert.Greater(seat.height,0);
                    Assert.IsTrue(panel.Contains(seat.min));
                    Assert.IsTrue(panel.Contains(seat.max));
                    Assert.Greater(seat.yMin,Box(teams ? "team-actions" : "modes").yMax);
                    Assert.Less(seat.yMax,Box("fill").yMin);
                    for (int j=0;j<i;j++) Assert.IsFalse(seat.Overlaps(Box("seat"+j)));
                }
                Assert.Less(Box(direct ? "direct-note" : "fill").yMax,Box("start").yMin);
                Assert.Less(Box("leave").xMax,Box("start").xMin);
                Assert.Less(Box("start").yMax,panel.yMax);
            }
        }

        [UnityTest]
        public IEnumerator SwitchingInputKeepsCustomizeUnderTheTap()
        {
            using var preview = new LayoutPreview("Frontend/Home",1280,720);
            yield return preview.Layout();
            var desktop = preview.Root.Q("customize").worldBound;
            var point = desktop.center-preview.Root.worldBound.position;
            float scale = LocalUi.DisplayScale(480,270);
            preview.Root.style.width = 480/scale;
            preview.Root.style.height = 270/scale;
            yield return preview.Layout();
            var mobile = preview.Root.Q("customize").worldBound;
            var screenPoint = new Vector2(point.x*scale,270-point.y*scale);
            var local = LocalUi.ScreenToUi(screenPoint,new Rect(0,0,480,270),scale);
            Assert.IsTrue(mobile.Contains(preview.Root.worldBound.position+local));
            Assert.AreEqual(desktop,mobile);
        }
    }
}
