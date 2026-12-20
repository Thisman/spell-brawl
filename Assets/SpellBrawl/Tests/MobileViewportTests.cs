using NUnit.Framework;
using static SpellBrawl.LocalUi;

namespace SpellBrawl.Tests
{
    public sealed class MobileViewportTests
    {
        [TestCase(480, 270, Viewport.Play)]
        [TestCase(568, 320, Viewport.Play)]
        [TestCase(844, 390, Viewport.Play)]
        [TestCase(1024, 768, Viewport.Play)]
        [TestCase(390, 844, Viewport.Rotate)]
        [TestCase(768, 1024, Viewport.Rotate)]
        [TestCase(600, 600, Viewport.Rotate)]
        public void MobileRequiresLandscapeAtAnySize(int width, int height, Viewport expected)
            => Assert.AreEqual(expected, ScreenMode(width, height, mobile:true));

        [Test]
        public void NarrowDesktopWindowDoesNotEnablePhoneControls()
        {
            Assert.IsFalse(Mobile);
            Assert.AreEqual(Viewport.Small, ScreenMode(844, 390));
        }
    }
}
