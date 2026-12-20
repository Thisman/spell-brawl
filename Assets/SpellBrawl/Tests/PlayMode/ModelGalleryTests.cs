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
            yield return Open("Customization");
            var gallery = Camera.main.GetComponent<ModelGallery>();
            var mage = Read<DressingRoom>(gallery,"display").Hero;
            var body = mage.transform.Find("Body");
            var hat = System.Array.Find(body.GetComponentsInChildren<Transform>(), part => part.name.StartsWith("preview/hat"));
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

                yield return Press(Key.W);
                Assert.IsTrue(Read<bool>(gallery,"walk"));
                float height = hat.position.y;
                yield return Press(Key.D);
                Assert.IsFalse(Read<bool>(gallery,"walk"));
                Assert.AreSame(mage.transform,hat.parent);
                var pose = body.localRotation;
                yield return new WaitForSeconds(animation.DeathDuration * .5f);
                Assert.AreEqual(pose,body.localRotation);
                Assert.AreEqual(Vector3.one,body.localScale);
                Assert.IsFalse(body.gameObject.activeSelf);
                Assert.IsTrue(hat.gameObject.activeInHierarchy);
                float dropped = hat.position.y;
                Assert.Less(dropped,height);
                yield return Press(Key.D);
                Assert.That(Read<float>(gallery,"death"), Is.InRange(0f,.49f));
                Assert.IsTrue(body.gameObject.activeSelf);
                Assert.Greater(hat.position.y,dropped);
                yield return new WaitForSeconds(animation.DeathDuration);
                Assert.Less(Read<float>(gallery,"death"),0);
                Assert.AreEqual(Vector3.one,body.localScale);
                Assert.AreSame(body,hat.parent);
                Assert.IsTrue(body.gameObject.activeSelf);
                duration.floatValue = 0;
                inspector.ApplyModifiedPropertiesWithoutUndo();
                yield return Press(Key.D);
                Assert.Less(Read<float>(gallery,"death"),0);
                Assert.AreSame(body,hat.parent);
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
