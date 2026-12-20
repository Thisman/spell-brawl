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

        [Test]
        public void EverySlotCanBeTappedAndNavigationCannotFire()
        {
            foreach (float width in new[] { 980f, 1280f, 1920f })
            {
                for (int i = 0; i < 5; i++)
                    Assert.AreEqual(i,LocalGame.ControlAt(new Vector2(width*.5f-146+i*73,656),width,720,true));
                var jump = new Vector2(width-70,574);
                Assert.AreEqual(5,LocalGame.ControlAt(jump,width,720,true));
                Assert.AreEqual(-1,LocalGame.ControlAt(jump,width,720,false));
                Assert.AreEqual(-2,LocalGame.ControlAt(new Vector2(width-140,40),width,720,true));
                Assert.AreEqual(-1,LocalGame.ControlAt(new Vector2(width*.5f,295),width,720,true));
            }
        }

        [TestCase(1280,720,481,650,0)]
        [TestCase(1280,720,559,650,1)]
        [TestCase(1280,720,637,650,2)]
        [TestCase(1280,720,714,650,3)]
        [TestCase(1280,720,799,650,4)]
        [TestCase(1280,720,522,650,-1)]
        [TestCase(1280,720,756,650,-1)]
        [TestCase(1280,720,637,694,2)]
        [TestCase(1920,1080,1170,990,4)]
        [TestCase(768,600,258,542,0)]
        public void SpellHotspotsFollowTheVisibleCombatBar(float width,float height,float x,float y,int slot)
        {
            float scale = Mathf.Min(width/980,height/720);
            Assert.AreEqual(slot,LocalGame.ControlAt(new Vector2(x,y)/scale,width/scale,height/scale,false,scale));
        }

        [TestCase(1215,570,5)]
        [TestCase(1179,570,-1)]
        [TestCase(1215,603,-1)]
        [TestCase(637,622,-1)]
        [TestCase(637,687,2)]
        [TestCase(637,694,-1)]
        public void TouchUsesTheJumpButtonAndRaisedSpellKeys(int x,int y,int expected) =>
            Assert.AreEqual(expected,LocalGame.ControlAt(new Vector2(x,y),1280,720,true));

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
