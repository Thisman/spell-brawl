#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace SpellBrawl.PlayTests
{
    public sealed class EffectGalleryTests : SceneInputTest
    {
        [UnityTest]
        public IEnumerator ArrowsRevealTheCurrentEffectWithoutZoomingThePreview()
        {
            yield return Open("EffectGallery");
            var gallery = Camera.main.GetComponent<EffectGallery>();
            var root = TestScenes.Document("EffectGallery","Gallery").rootVisualElement;
            var scroll = root.Q<ScrollView>("catalog-scroll");
            var rows = root.Q("effects");
            scroll.style.maxHeight = 144;
            gallery.SendMessage("Select",(object)0);
            yield return null;
            yield return null;
            foreach (int delta in new[] {-1,1})
            {
                gallery.SendMessage("Next",delta);
                yield return null;
                yield return null;
                var row = rows[delta<0 ? rows.childCount-1 : 0];
                Assert.IsTrue(row.ClassListContains("checked"));
                if (Headless) continue;
                var viewport = scroll.contentViewport.worldBound;
                Assert.GreaterOrEqual(row.worldBound.yMin,viewport.yMin-1);
                Assert.LessOrEqual(row.worldBound.yMax,viewport.yMax+1);
            }
            if (Headless) yield break;
            float initial = Read<float>(gallery,"zoom");
            var ui = Read<LocalUi>(gallery,"ui");
            IEnumerator WheelOver(VisualElement area)
            {
                var point = area.worldBound.center*ui.Scale;
                var position = new Vector2(point.x,Screen.height-point.y);
                InputSystem.QueueStateEvent(mouse,new MouseState {position=position});
                yield return null;
                InputSystem.QueueStateEvent(mouse,new MouseState {position=position,scroll=Vector2.down*120});
                yield return null;
                yield return null;
            }
            yield return WheelOver(scroll);
            Assert.AreEqual(initial,Read<float>(gallery,"zoom"));
            yield return WheelOver(root.Q("stage"));
            Assert.Greater(Read<float>(gallery,"zoom"),initial);
        }

        [UnityTest]
        public IEnumerator PreviewAppliesModelEffectsAndFollowsTheSelectedHero()
        {
            yield return Open("EffectGallery");
            var gallery = Camera.main.GetComponent<EffectGallery>();
            var actor = Object.FindAnyObjectByType<MageModel>();
            var spells = Object.FindAnyObjectByType<SpellView>();
            var surface = actor.Current.surface;
            var solid = surface.sharedMaterial;
            var properties = new MaterialPropertyBlock();
            var mesh = spells.statusSprites.GetComponent<MeshFilter>().sharedMesh;
            var height = surface.sharedMesh.bounds.size.y*actor.transform.lossyScale.y;
            foreach (int i in new[]{0,4,5,10,11})
            {
                gallery.SendMessage("Select",i);
                yield return null;
                Assert.IsTrue(spells.statusSprites.enabled);
                Assert.That(mesh.vertices[0].y-height,Is.InRange(.23f,.4f));
            }
            foreach (int i in new[]{1,8,9,10,11})
            {
                gallery.SendMessage("Select",i);
                yield return null;
                surface.GetPropertyBlock(properties);
                var glow = properties.GetVector("_StatusGlow");
                Assert.AreEqual(i==1,glow.z>0);
                Assert.AreEqual(i==8 ? .2f : 1,properties.GetFloat("_Opacity"));
                Assert.AreEqual(i==8,surface.sharedMaterial!=solid);
                Assert.AreEqual(i==9,properties.GetFloat("_Rage")>0);
                Assert.AreEqual(i==10,glow.x>0);
                Assert.AreEqual(i==11,glow.y>0);
                Assert.AreEqual(i==10 || i==11,spells.statusSprites.enabled);
                Assert.IsFalse(spells.sprites.enabled || spells.halos.enabled);
            }
            LogAssert.NoUnexpectedReceived();
        }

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
            for (int i=0; i<14; ++i)
            {
                if (i == 1) continue;
                gallery.SendMessage("Select",i);
                yield return null;
            }
            Assert.IsTrue(p.stun && p.frozen && p.poisoned && p.root && p.silence && p.disarmed);
            Assert.IsTrue(p.pulled && p.haste && p.phase && p.veil && p.rage && p.reflect);
            Assert.IsTrue(p.sheep && p.dance);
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
            Assert.IsFalse(p.sheep || p.dance);
            Assert.AreEqual(0,p.shield);
            double x = p.x;
            yield return null;
            Assert.Greater(p.x,x);
            LogAssert.NoUnexpectedReceived();
        }
    }
}
#endif
