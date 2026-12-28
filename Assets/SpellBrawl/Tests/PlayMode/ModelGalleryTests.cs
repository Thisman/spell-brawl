#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace SpellBrawl.PlayTests
{
    public sealed class ModelGalleryTests : SceneInputTest
    {
        [UnityTest]
        public IEnumerator DeathPreviewStopsRunningCanReplayAndReturnsToIdle()
        {
            yield return Open("ModelGallery");
            var gallery = Camera.main.GetComponent<ModelGallery>();
            var display = Read<DressingRoom>(gallery,"display");
            var shared = Resources.Load<MageAnimationSettings>(nameof(MageAnimationSettings));
            Assert.AreSame(shared,gallery.MageAnimation);
            var animation = Object.Instantiate(shared);
            var previous = Keyboard.current;
            var keys = InputSystem.AddDevice<Keyboard>();
            try
            {
                using var inspector = new UnityEditor.SerializedObject(animation);
                var duration = inspector.FindProperty("deathDuration");
                duration.floatValue = 1.5f;
                inspector.ApplyModifiedPropertiesWithoutUndo();
                gallery.MageAnimation = animation;
                InputSystem.EnableDevice(keys);
                keys.MakeCurrent();
                IEnumerator Press(Key key)
                {
                    InputSystem.QueueStateEvent(keys,new KeyboardState(key));
                    yield return null;
                    InputSystem.QueueStateEvent(keys,new KeyboardState());
                    yield return null;
                }

                void ExpectHero(int character)
                {
                    var current = display.Hero;
                    int outfit = OutfitCode.ForCharacter(character);
                    Assert.AreEqual(outfit,current.Outfit);
                    Assert.AreEqual(OutfitCode.Palette(outfit),current.Skin);
                    Assert.AreSame(current.Current,display.GetComponentInChildren<MageCharacter>());
                    Assert.AreEqual(OutfitCode.Hero(character).key,current.Current.name);
                    Assert.AreEqual(1,display.GetComponentsInChildren<MageModel>().Length);
                }
                ExpectHero(1);
                for (int i=1; i<=OutfitCode.Count; ++i)
                {
                    yield return Press(Key.RightArrow);
                    ExpectHero(i%OutfitCode.Count+1);
                }
                for (int i=OutfitCode.Count; i>=1; --i)
                {
                    yield return Press(Key.LeftArrow);
                    ExpectHero(i);
                }
                var mage = display.Hero;
                var body = mage.body;
                var actor = mage.Current;
                var head = System.Array.Find(actor.bones,bone => bone.name=="Head");
                float floor = mage.transform.localPosition.y;
                yield return Press(Key.J);
                Assert.Greater(mage.transform.localPosition.y,floor);
                yield return Press(Key.W);
                Assert.IsTrue(Read<bool>(gallery,"walk"));
                yield return Press(Key.D);
                Assert.IsFalse(Read<bool>(gallery,"walk"));
                Assert.AreEqual(floor,mage.transform.localPosition.y);
                var impact = head.position;
                yield return new WaitForSeconds(animation.DeathDuration * .5f);
                Assert.AreEqual(Vector3.one,body.localScale);
                Assert.IsTrue(actor.surface.gameObject.activeInHierarchy);
                Assert.Greater(Vector3.Distance(impact,head.position),.1f);
                var fallen = head.position;
                yield return Press(Key.D);
                Assert.That(Read<float>(gallery,"death"), Is.InRange(0f,.49f));
                Assert.IsTrue(body.gameObject.activeSelf);
                Assert.Greater(Vector3.Distance(fallen,head.position),.1f);
                yield return new WaitForSeconds(animation.DeathDuration);
                Assert.Less(Read<float>(gallery,"death"),0);
                Assert.AreEqual(Vector3.one,body.localScale);
                Assert.IsTrue(actor.surface.gameObject.activeInHierarchy);
                duration.floatValue = 0;
                inspector.ApplyModifiedPropertiesWithoutUndo();
                yield return Press(Key.D);
                Assert.Less(Read<float>(gallery,"death"),0);
                Assert.IsTrue(actor.surface.gameObject.activeInHierarchy);
            }
            finally
            {
                gallery.MageAnimation = shared;
                Object.Destroy(animation);
                InputSystem.RemoveDevice(keys);
                if (previous != null && previous.added) previous.MakeCurrent();
            }
        }
    }
}
#endif
