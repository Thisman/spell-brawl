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

        [TestCase(480,270)]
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
            var area = new Rect(0,0,w,h);
            var position = ScreenToUi(new Vector2(w*.5f,h*.25f),area,scale);
            Assert.AreEqual(640,position.x,.001f);
            Assert.AreEqual(540,position.y,.001f);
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

        [Test]
        public void EveryMenuIconAndPortraitHasPixels()
        {
            Assert.AreEqual(37,(int)Icon.Jump);
            Assert.AreEqual(38,(int)Icon.Grimhay);
            Assert.AreEqual(39,(int)Icon.Pixelia);
            Assert.AreEqual(112,(int)Icon.Morrow);
            foreach (Icon key in System.Enum.GetValues(typeof(Icon))) Check(key);
            var icons = System.Enum.GetNames(typeof(Icon));
            var textures = Resources.LoadAll<Texture2D>("Icons/Menu");
            CollectionAssert.AreEquivalent(System.Linq.Enumerable.Append(icons,"NoticeMage"),
                System.Array.ConvertAll(textures,t => t.name));
            Assert.IsEmpty(Resources.LoadAll<Texture2D>("Icons/Outfits"));

            static void Check(Icon key)
            {
                var icon = Icons.Menu(key);
                Assert.IsNotNull(icon,"Missing icon "+key);
                Assert.AreEqual(16, icon.width);
                Assert.AreEqual(16, icon.height);
                Assert.Greater(System.Array.FindAll(icon.GetPixels32(), p => p.a != 0).Length, 8, "Empty icon "+key);
            }
        }
    }
}
