#if UNITY_EDITOR || !UNITY_WEBGL
using NUnit.Framework;
using UnityEngine;

namespace SpellBrawl.Tests
{
    public sealed class ButtonAudioTests
    {
        [TestCase("hi75-soft", 7)]
        [TestCase("ps5-dull", 7)]
        [TestCase("sd-resonant", 6)]
        public void ButtonSpriteIncludesFinalRelease(string name, int takes)
        {
            var sprite = Resources.Load<AudioClip>("Buttons/" + name);
            Assert.That(sprite, Is.Not.Null);
            Assert.That(sprite.loadType, Is.EqualTo(AudioClipLoadType.DecompressOnLoad));
            Assert.That(sprite.frequency, Is.Positive);
            Assert.That(sprite.samples, Is.GreaterThanOrEqualTo(Mathf.RoundToInt((takes + .38f)*sprite.frequency)));
        }
    }
}
#endif
