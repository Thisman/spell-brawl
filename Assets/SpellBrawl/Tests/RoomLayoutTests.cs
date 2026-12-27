using NUnit.Framework;
using UnityEngine;

namespace SpellBrawl.Tests
{
    public sealed class RoomLayoutTests
    {
        [TestCase(768,600)]
        [TestCase(980,720)]
        [TestCase(1280,720)]
        [TestCase(844,390)]
        public void NoticesFitAboveEveryLobbyAndClearNavigation(int width, int height)
        {
            float scale = LocalUi.DisplayScale(width,height);
            float w = width/scale, h = height/scale;
            var navigation = new Rect(w-254,0,254,76);
            foreach (bool teams in new[] { false, true })
            foreach (bool direct in new[] { false, true })
            {
                var room = LocalGame.LobbyPanel(w,h,teams,direct);
                var text = LocalGame.NoticeAbove(w,room);
                Assert.That(text.center.x,Is.EqualTo(room.center.x).Within(.01f));
                Assert.GreaterOrEqual(text.y,0);
                Assert.GreaterOrEqual(text.height,40);
                Assert.Less(text.yMax,room.y);
                Assert.IsFalse(text.Overlaps(navigation));
                Assert.LessOrEqual(room.yMax,h);
            }
        }

        [TestCase(false,false)]
        [TestCase(false,true)]
        [TestCase(true,true)]
        [TestCase(true,false)]
        public void MainMenuFitsTheNarrowestLayout(bool touch,bool resume)
        {
            var menu = new MainMenuLayout(980,720,touch,resume,notice:true);
            var text = LocalGame.NoticeAbove(980,menu.Logo);
            Assert.AreEqual(menu.Logo.center.x,text.center.x,.01f);
            Assert.GreaterOrEqual(text.x,0);
            Assert.GreaterOrEqual(text.y,0);
            Assert.Less(text.yMax,menu.Logo.y);
            Assert.Less(menu.Logo.yMax,menu.Name.y);
            Assert.Less(menu.Name.yMax,menu.Primary.y);
            Rect previous = menu.Primary;
            for (int i=0;i<(resume ? 3 : 2);i++)
            {
                var button = menu.Secondary(i);
                Assert.AreEqual(menu.Secondary(0).size,button.size);
                Assert.Less(previous.yMax,button.y);
                Assert.Less(button.yMax,670);
                previous = button;
            }
            Assert.AreEqual(menu.Secondary(0).size,menu.Customize.size);
            Assert.Less(previous.yMax,menu.Customize.y);
            Assert.Less(menu.Customize.yMax+6,720);
            Assert.IsFalse(menu.Customize.Overlaps(menu.Footer));
            if (touch) Assert.IsFalse(menu.Name.Overlaps(menu.Dice));
        }

        [TestCase(480,270)]
        [TestCase(568,320)]
        [TestCase(667,375)]
        [TestCase(750,369)]
        [TestCase(844,390)]
        [TestCase(1024,768)]
        public void TouchMenuKeepsFortyEightPixelTargetsAndEightPixelGaps(int width,int height)
        {
            float scale = LocalUi.DisplayScale(width,height);
            float w = width/scale, h = height/scale;
            float target = LocalUi.TouchTarget(width,height);
            var nav = new LocalUi.NavigationLayout(w,false,target);
            foreach (bool resume in new[] {false,true})
            {
                var menu = new MainMenuLayout(w,h,true,resume,target,notice:true);
                var controls = new System.Collections.Generic.List<Rect> {
                    nav.Sound,nav.Settings,nav.Language,menu.Name,menu.Dice,menu.Primary,
                    menu.Secondary(0),menu.Secondary(1),menu.Customize
                };
                if (resume) controls.Add(menu.Secondary(2));
                Assert.AreEqual(menu.Secondary(0).size,menu.Customize.size);
                Assert.AreEqual(menu.Secondary(1).size,menu.Customize.size);
                Assert.Less(menu.Secondary(resume ? 2 : 1).yMax,menu.Customize.y);
                Assert.Greater(menu.Logo.height,0);
                Assert.Greater(menu.Preview.width,0);
                Assert.Greater(menu.Preview.height,0);
                Assert.Greater(menu.Preview.y,nav.Bounds.yMax);
                for (int i=0;i<controls.Count;i++)
                {
                    var box = controls[i];
                    Assert.GreaterOrEqual(Mathf.Min(box.width,box.height)*scale,47.99f);
                    Assert.GreaterOrEqual(Mathf.Min(box.x,box.y),0);
                    Assert.LessOrEqual(box.xMax,w);
                    Assert.LessOrEqual(box.yMax,h);
                    Assert.IsFalse(box.Overlaps(menu.Logo));
                    Assert.IsFalse(box.Overlaps(menu.Preview));
                    Assert.IsFalse(box.Overlaps(menu.Footer));
                    for (int j=0;j<i;j++)
                    {
                        var other = controls[j];
                        float dx = Mathf.Max(box.x-other.xMax,other.x-box.xMax);
                        float dy = Mathf.Max(box.y-other.yMax,other.y-box.yMax);
                        Assert.GreaterOrEqual(Mathf.Max(dx,dy)*scale,7.99f);
                    }
                }
            }
        }

        [Test]
        public void SwitchingInputKeepsCustomizeUnderTheTap()
        {
            var desktop = new MainMenuLayout(1280,720,false,false);
            var touch = new MainMenuLayout(1280,720,true,false);
            Assert.IsTrue(touch.Customize.Contains(desktop.Customize.center));
            Assert.IsTrue(desktop.Customize.Contains(new Vector2(345,630)));
        }
    }
}
