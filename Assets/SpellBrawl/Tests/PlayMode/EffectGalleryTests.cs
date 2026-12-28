#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace SpellBrawl.PlayTests
{
    public sealed class EffectGalleryTests : SceneInputTest
    {
        [UnityTest]
        public IEnumerator PreviewPlaysAndCombinesEffectsWithoutCasting()
        {
            // This inspection scene is deliberately outside the player build.
            yield return Open("EffectGallery");
            var gallery = Camera.main.GetComponent<EffectGallery>();
            var frame = Read<MatchState>(gallery,"frame");
            Assert.AreEqual(1,frame.players.Length);
            Assert.AreEqual(1,Object.FindObjectsByType<MageModel>().Length);
            var p = frame.players[0];
            Assert.IsTrue(p.root);
            gallery.SendMessage("Select",1);
            yield return null;
            Assert.IsFalse(p.root);
            Assert.IsTrue(p.frozen);
            Assert.That(p.freeze,Is.InRange(0d,1d));
            gallery.SendMessage("Combine",true);
            for (int i=0; i<12; ++i)
            {
                if (i == 1) continue;
                gallery.SendMessage("Select",i);
                yield return null;
            }
            Assert.IsTrue(p.stun && p.frozen && p.poisoned && p.root && p.silence && p.disarmed);
            Assert.IsTrue(p.pulled && p.haste && p.phase && p.veil && p.rage && p.reflect);
            Assert.AreEqual(26,p.shield);
            Assert.AreEqual(1,p.pullX*p.pullX+p.pullZ*p.pullZ,1e-5);
            Assert.IsEmpty(frame.events);
            Assert.IsEmpty(frame.shots);
            Assert.IsEmpty(frame.zones);
            Assert.AreEqual(p.maxHp,p.hp);
            gallery.SendMessage("Combine",false);
            gallery.SendMessage("Select",7);
            yield return null;
            Assert.IsTrue(p.haste);
            Assert.IsFalse(p.stun || p.frozen || p.poisoned || p.root || p.silence || p.disarmed || p.pulled);
            Assert.IsFalse(p.phase || p.veil || p.rage || p.reflect);
            Assert.AreEqual(0,p.shield);
            double x = p.x;
            yield return null;
            Assert.Greater(p.x,x);
            LogAssert.NoUnexpectedReceived();
        }
    }
}
#endif
