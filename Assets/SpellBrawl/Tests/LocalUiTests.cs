using NUnit.Framework;
using UnityEngine;
using static SpellBrawl.LocalUi;

namespace SpellBrawl.Tests
{
    public sealed class LocalUiTests
    {
        [TestCase(768,600,Viewport.Play)]
        [TestCase(600,768,Viewport.Rotate)]
        [TestCase(1024,1024,Viewport.Rotate)]
        [TestCase(1366,768,Viewport.Play)]
        [TestCase(767,610,Viewport.Small)]
        [TestCase(1152,599,Viewport.Small)]
        [TestCase(390,844,Viewport.Small)]
        public void SupportedScreens(int width, int height, Viewport expected)
            => Assert.AreEqual(expected,ScreenMode(width,height));

        [TestCase(1280,720)]
        [TestCase(1600,900)]
        [TestCase(1920,1080)]
        [TestCase(2560,1440)]
        [TestCase(3840,2160)]
        public void ResolutionKeepsTheSameLayoutAndHitTargets(int w,int h)
        {
            float scale = DisplayScale(w,h);
            Assert.AreEqual(1280,w/scale,.001f);
            Assert.AreEqual(720,h/scale,.001f);
            var panel = SettingsPanelRect(w/scale,h/scale);
            Assert.AreEqual(540f/1280,panel.width*scale/w,.0001f);
            Assert.AreEqual(520f/720,panel.height*scale/h,.0001f);
            for (int i=0;i<5;i++)
            {
                var screen = new Vector2(w*(.5f+(i-2)*78f/1280),h*650f/720);
                Assert.AreEqual(i,LocalGame.ControlAt(screen/scale,w/scale,h/scale,false));
            }
        }

        [TestCase(960,720)]
        [TestCase(1280,800)]
        [TestCase(1680,720)]
        public void ScaleTracksPixelDensityAtOtherAspectRatios(int w,int h)
        {
            float scale = DisplayScale(w,h);
            Assert.AreEqual(2*scale,DisplayScale(2*w,2*h),.0001f);
            Assert.GreaterOrEqual(w/scale,980f-.001f);
            Assert.GreaterOrEqual(h/scale,720f-.001f);
        }

        [TestCase(568,320)]
        [TestCase(844,390)]
        [TestCase(1024,768)]
        [TestCase(1280,720)]
        [TestCase(2400,1080)]
        public void MobileControlsFitAndDoNotOverlap(float width,float height)
        {
            float scale = DisplayScale(width,height);
            float w = width/scale,h = height/scale;
            var layout = new TouchLayout(w,h);
            int Hit(Vector2 p) => LocalGame.ControlAt(p,w,h,true);
            Assert.AreEqual(TouchLayout.Camera,Hit(layout.Stick));
            Assert.Less(layout.Stick.x,w*.25f);
            Assert.Greater(layout.Pad.x,w*.75f);
            Assert.AreEqual(layout.Pad,layout.JumpButton.center);
            Assert.AreEqual(TouchLayout.Jump,Hit(layout.JumpButton.center));
            Assert.AreEqual(-1,LocalGame.ControlAt(layout.JumpButton.center,w,h,false));
            Assert.AreEqual(TouchLayout.Blocked,Hit(new Vector2(w-140,40)));
            Assert.AreEqual(TouchLayout.Blocked,Hit(layout.Health.center));
            Assert.AreEqual(TouchLayout.Arena,Hit(new Vector2(w*.5f,h*.41f)));
            Assert.AreEqual(w*.5f,layout.Health.center.x,.001f);
            Assert.AreEqual(layout.Health.x,layout.Tile(0).x,.001f);
            Assert.AreEqual(layout.Health.xMax,layout.Tile(4).xMax,.001f);
            for (int i=0;i<8;i++)
            {
                Rect icon = layout.Tile(i);
                Assert.AreEqual(i<5 ? i : TouchLayout.Blocked,Hit(icon.center));
                Assert.IsFalse(icon.Overlaps(layout.JumpButton));
                Assert.IsFalse(icon.Overlaps(layout.Health));
                Assert.Less(icon.yMax,h);
                Assert.AreEqual(layout.Tile(0).size,icon.size);
                Assert.GreaterOrEqual(icon.width*scale,42);
                if (i<5)
                {
                    Assert.AreEqual(layout.Tile(0).y,icon.y);
                    Assert.Greater(icon.y,layout.Health.yMax);
                }
                else
                {
                    Assert.AreEqual(layout.Tile(5).x,icon.x);
                    Assert.Less(icon.xMax,w*.15f);
                    Assert.Less(icon.yMax,h*.5f);
                    Assert.Less(icon.yMax,layout.Stick.y-1.25f*layout.Unit);
                    if (i>5) Assert.Greater(icon.y,layout.Tile(i-1).yMax);
                    Assert.AreEqual(TouchLayout.Blocked,Hit(icon.max-Vector2.one));
                }
            }
            foreach (var direction in new[]{ Vector2.up,Vector2.down,Vector2.left,Vector2.right })
            {
                Rect key = layout.Arrow(direction);
                Assert.AreEqual(TouchLayout.Walk,Hit(key.center));
                var axis = new Vector2(direction.x,-direction.y);
                Assert.AreEqual(axis,layout.Direction(key.center));
                Assert.AreEqual(axis,layout.Direction(key.min+Vector2.one));
                Assert.AreEqual(axis,layout.Direction(key.max-Vector2.one));
                Assert.IsFalse(key.Overlaps(layout.JumpButton));
                for (int i=0;i<8;i++) Assert.IsFalse(key.Overlaps(layout.Tile(i)));
                Assert.Less(key.xMax,w);
                Assert.Less(key.yMax,h);
            }
        }

        [TestCase(1280,720,481,650,0)]
        [TestCase(1280,720,559,650,1)]
        [TestCase(1280,720,637,650,2)]
        [TestCase(1280,720,714,650,3)]
        [TestCase(1280,720,799,650,4)]
        [TestCase(1280,720,52,126,-1)]
        [TestCase(1280,720,1070,650,-2)]
        [TestCase(1280,720,1147,650,-2)]
        [TestCase(1280,720,1225,650,-2)]
        [TestCase(1280,720,888,650,-1)]
        [TestCase(1280,720,522,650,-1)]
        [TestCase(1280,720,756,650,-1)]
        [TestCase(1280,720,637,694,2)]
        [TestCase(1920,1080,1170,990,4)]
        [TestCase(768,600,258,542,0)]
        public void SpellHotspotsFollowTheVisibleCombatBar(float width,float height,float x,float y,int slot)
        {
            float scale = DisplayScale(width,height);
            Assert.AreEqual(slot,LocalGame.ControlAt(new Vector2(x,y)/scale,width/scale,height/scale,false));
        }

        [Test]
        public void EveryMenuIconAndEquipmentStyleHasPixels()
        {
            var bytes = Resources.Load<TextAsset>("MenuArt").bytes;
            Assert.AreEqual(256*160*4,bytes.Length);
            for (int i = 0; i < 112; i++)
            {
                if (i > (int)Icon.Star && i < 40) continue;
                int filled = 0;
                for (int y = 0; y < 16; y++)
                    for (int x = 0; x < 16; x++)
                        if (bytes[((159-i/16*16-y)*256+i%16*16+x)*4+3] != 0) filled++;
                Assert.That(filled, Is.GreaterThan(8), "Empty tile "+i);
            }
        }
    }
}
