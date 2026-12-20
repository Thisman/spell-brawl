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

        [TestCase(false,true)]
        [TestCase(true,true)]
        [TestCase(true,false)]
        public void MainMenuFitsTheNarrowestLayout(bool touch,bool resume)
        {
            var menu = new MainMenuLayout(980,720,touch,resume);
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
                Assert.Less(button.xMax,menu.Palette.x);
                Assert.Less(button.yMax,670);
                previous = button;
            }
            Assert.Less(menu.Palette.yMax,menu.Customize.y);
            Assert.Less(menu.Customize.yMax,720);
            if (touch) Assert.IsFalse(menu.Name.Overlaps(menu.Dice));
        }

        [Test]
        public void SwitchingInputKeepsTheSameColorUnderTheTap()
        {
            var tap = new Vector2(954,612);
            foreach (bool touch in new[] { false, true })
            {
                var menu = new MainMenuLayout(1280,720,touch,false);
                Assert.IsTrue(menu.Swatch(3,0).Contains(tap));
                Assert.IsTrue(menu.Customize.Contains(new Vector2(935,667)));
            }
        }
    }
}
