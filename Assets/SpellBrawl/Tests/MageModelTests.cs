using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace SpellBrawl.Tests
{
    public sealed class MageModelTests
    {
        static MeshRenderer[] Images(MageModel mage) => mage.GetComponentsInChildren<MeshRenderer>()
            .Where(renderer => renderer.enabled && renderer.name == "Afterimage").ToArray();

        [TestCase(0)]
        [TestCase(63)]
        public void SpeedTrailFreezesRealPosesAndFadesWithoutFollowingTheMage(int outfit)
        {
            var mage = MageModel.Create(3, outfit, false);
            try
            {
                var parts = mage.GetComponentsInChildren<MeshRenderer>().Where(r => r.sharedMaterial.HasProperty("_Row")).ToArray();
                var origin = new Vector3(3, 0, -6);
                mage.transform.position = origin;
                mage.Tick(0, .1f, 9, accelerated:true);
                Assert.IsEmpty(Images(mage));
                var firstPose = parts.Select(p => p.localToWorldMatrix).ToArray();
                mage.Cast();
                mage.transform.SetPositionAndRotation(origin + Vector3.right, Quaternion.Euler(0, 60, 0));
                mage.Tick(.1f, .1f, 9, accelerated:true);
                var image = Images(mage).Single();
                Assert.Less(Vector3.Distance(origin, image.transform.position), .0001f);
                Assert.AreEqual(parts.Sum(r => r.GetComponent<MeshFilter>().sharedMesh.vertexCount),
                    image.GetComponent<MeshFilter>().sharedMesh.vertexCount);
                var block = new MaterialPropertyBlock();
                image.GetPropertyBlock(block);
                CollectionAssert.AreEqual(firstPose, block.GetMatrixArray("_Pose").Take(firstPose.Length));
                float alpha = block.GetFloat("_Opacity");
                Assert.That(alpha, Is.InRange(.1f, .5f));
                mage.transform.position += Vector3.right;
                mage.Tick(.2f, .1f, 9, accelerated:true);
                Assert.AreEqual(2, Images(mage).Length);
                image.GetPropertyBlock(block);
                Assert.Less(block.GetFloat("_Opacity"), alpha);
                mage.Tick(.6f, .4f);
                Assert.IsEmpty(Images(mage));
            }
            finally { Object.DestroyImmediate(mage.gameObject); }
        }

        [Test]
        public void TrailSkipsStationaryMagesAndClearsOnBlinkAndDeath()
        {
            var mage = MageModel.Create(0, 0, false);
            try
            {
                for (int i = 0; i < 10; ++i) mage.Tick(i*.1f, .1f, accelerated:true);
                Assert.IsEmpty(Images(mage));
                mage.transform.position += Vector3.right;
                mage.Tick(1, .1f, 10, accelerated:true);
                Assert.IsNotEmpty(Images(mage));
                mage.transform.position += Vector3.right * 11;
                mage.Tick(1.1f, .1f, accelerated:true);
                Assert.IsEmpty(Images(mage));
                mage.transform.position += Vector3.right;
                mage.Tick(1.2f, .1f, 10, accelerated:true);
                Assert.IsNotEmpty(Images(mage));
                mage.Tick(1.3f, .1f, death:0);
                Assert.IsEmpty(Images(mage));
            }
            finally { Object.DestroyImmediate(mage.gameObject); }
        }

        [Test]
        public void VeilDimsOpaquePartsAndRageOnlyChangesTheEyesAndScale()
        {
            var mage = MageModel.Create(2, 20, false);
            try
            {
                var parts = mage.GetComponentsInChildren<MeshRenderer>().Where(r =>
                    r.sharedMaterial.HasProperty("_Row")).ToArray();
                var block = new MaterialPropertyBlock();
                var original = mage.transform.localScale;
                mage.Tick(1,.1f,veiled:true);
                Assert.IsEmpty(Images(mage));
                foreach (var part in parts)
                {
                    Assert.IsTrue(part.enabled);
                    Assert.AreEqual("Opaque",part.sharedMaterial.GetTag("RenderType",false));
                    part.GetPropertyBlock(block);
                    Assert.That(block.GetFloat("_Brightness"),Is.InRange(.3f,.8f));
                }
                mage.Tick(1.1f,.1f,veiled:true,rage:true);
                Assert.AreEqual(original*2,mage.transform.localScale);
                var eyes = parts.Single(r => r.name=="arena/face");
                eyes.GetPropertyBlock(block);
                Assert.AreEqual(1,block.GetFloat("_RageEyes"));
                Assert.Less(block.GetFloat("_Brightness"),1);
                mage.Tick(1.2f,.1f,rage:true);
                eyes.GetPropertyBlock(block);
                Assert.AreEqual(1,block.GetFloat("_Brightness"));
                Assert.AreEqual(1,block.GetFloat("_RageEyes"));
                Assert.IsFalse(parts.Where(r=>r!=eyes).Any(r=>r.HasPropertyBlock()));
                mage.Tick(1.3f,.1f);
                Assert.AreEqual(original,mage.transform.localScale);
                Assert.IsFalse(eyes.HasPropertyBlock());
            }
            finally { Object.DestroyImmediate(mage.gameObject); }
        }

        [TestCase(true, -.28f, .8034093f, 1.0159413f, -1.3071303f, -.7694356f, 1.5285770f, .6904502f)]
        [TestCase(false, 1.16f, 1.0785766f, .7822748f, .4820709f, -.6043771f, 1.1770043f, -.5180654f)]
        public void RunningCastMatchesStaffPivotAndScarfTip(bool detail, float yaw,
            float x, float y, float z, float sx, float sy, float sz)
        {
            // Reference world positions with idle argument 8, stride 1.4 and 100 ms of casting.
            var mage = MageModel.Create(0,0,detail);
            try
            {
                mage.transform.rotation = Quaternion.Euler(0,180 - yaw * Mathf.Rad2Deg,0);
                mage.Tick(0,.1f,5);
                mage.Cast();
                mage.Tick((8 - mage.IdlePhase)/2.7f,.1f,5,.65f);
                Transform Part(string name) => System.Array.Find(mage.GetComponentsInChildren<Transform>(),
                    part => part.name == (detail ? "preview/" : "arena/") + name);
                Assert.Less(Vector3.Distance(Part("jewel0").position,new Vector3(x,y,z)),.00002f);
                Assert.Less(Vector3.Distance(Part("cloak00").TransformPoint(Vector3.up),new Vector3(sx,sy,sz)),.00002f);
            }
            finally { Object.DestroyImmediate(mage.gameObject); }
        }

        [TestCase(1280,720,.25711884f)]
        [TestCase(1216,840,.30408249f)]
        public void PreviewFramesThePlatformAndRetainsEachSkinsPose(int width,int height,float platformY)
        {
            var eye = new GameObject("Wardrobe test camera").AddComponent<Camera>();
            try
            {
                eye.aspect = (float)width / height;
                using var room = new DressingRoom(eye);
                room.Tick(1,.01f,0,0,-.28f);
                var first = room.Hero;
                var point = eye.WorldToViewportPoint(Vector3.zero);
                Assert.AreEqual(.73f,point.x,.00001f);
                Assert.AreEqual(platformY,point.y,.00001f);
                room.Tick(2,.01f,1,0,-.28f);
                Assert.IsFalse(first.gameObject.activeSelf);
                room.Tick(3,.01f,0,0,-.28f);
                Assert.AreSame(first,room.Hero);
                Assert.IsTrue(first.gameObject.activeSelf);
                room.Tick(4,.01f,0,1,-.28f);
                Assert.AreEqual(1,room.Hero.Outfit);
                Assert.IsFalse(first);
            }
            finally { Object.DestroyImmediate(eye.gameObject); }
        }

        [TestCase(false, 10854)]
        [TestCase(true, 12954)]
        public void EveryOutfitCanWalkJumpAndCast(bool preview, int defaultVertices)
        {
            var forms = new HashSet<string>();
            var counts = new List<int>();
            for (int code = 0; code < 64; ++code)
            {
                var mage = MageModel.Create(code % 6, code, preview);
                try
                {
                    mage.Cast();
                    mage.transform.position = Vector3.up;
                    mage.Tick(.12f, .06f, 3, .2f);
                    Assert.AreEqual(code, mage.Outfit);
                    bool hasCloak = mage.GetComponentsInChildren<Transform>().Any(part => part.name.Contains("/cloak"));
                    Assert.AreEqual(((code >> 2) & 3) != 2,hasCloak,"Cloak for outfit "+code);
                    counts.Clear();
                    int vertices = 0;
                    foreach (var filter in mage.GetComponentsInChildren<MeshFilter>())
                    {
                        Assert.IsTrue(filter.transform.localToWorldMatrix.ValidTRS());
                        int n = filter.sharedMesh.vertexCount;
                        if (n == 4) continue; // Glow or ground shadow
                        counts.Add(n);
                        vertices += n;
                    }
                    if (code == 0) Assert.AreEqual(defaultVertices, vertices);
                    Assert.IsTrue(forms.Add(string.Join("/", counts)), "Duplicate outfit " + code);
                    if (!preview) Assert.AreEqual(.032f, mage.transform.Find("Shadow").position.y, 1e-5f);
                }
                finally { Object.DestroyImmediate(mage.gameObject); }
            }
        }

        [TestCase(true, 0f)]
        [TestCase(false, 2f)]
        public void DeathFreezesTheLastRunningCastWhileTheBodyFades(bool preview, float height)
        {
            var mage = MageModel.Create(0, 0, preview);
            try
            {
                mage.transform.position = Vector3.up * height;
                mage.Tick(0, .1f, 5);
                mage.Cast();
                mage.Tick(.1f, .1f, 5, height > 0 ? 1 : 0);
                var parts = mage.GetComponentsInChildren<Transform>();
                var hat = parts.Single(part => part.name.EndsWith("/hat0"));
                var frozen = parts.Where(part => part != hat && !part.IsChildOf(hat))
                    .ToDictionary(part => part, part => part.localToWorldMatrix);
                var suit = parts.Single(part => part.name.EndsWith("/suit0")).GetComponent<MeshRenderer>();
                var solid = suit.sharedMaterial;
                var block = new MaterialPropertyBlock();
                float start = hat.position.y;

                mage.Tick(.2f, .1f, death:0);
                Assert.AreSame(mage.transform, hat.parent);
                Assert.AreEqual(start, hat.position.y, .0001f);
                mage.Tick(.8f, .2f, death:.28f);
                foreach (var part in frozen)
                    Assert.AreEqual(part.Value, part.Key.localToWorldMatrix, part.Key.name);
                Assert.Less(hat.position.y, start);
                Assert.IsTrue(suit.gameObject.activeInHierarchy && suit.enabled);
                suit.GetPropertyBlock(block);
                Assert.That(block.GetFloat("_Opacity"), Is.GreaterThan(0f).And.LessThan(1f));

                mage.Tick(1, .2f, death:.5f);
                Assert.IsFalse(mage.transform.Find("Body").gameObject.activeSelf);
                foreach (var foot in parts.Where(p => p.name.Contains("/foot")))
                    Assert.IsFalse(foot.gameObject.activeInHierarchy);
                Assert.AreEqual(height, mage.transform.position.y);
                Assert.IsTrue(hat.gameObject.activeInHierarchy);

                mage.Tick(2, .1f);
                Assert.IsTrue(suit.gameObject.activeInHierarchy);
                Assert.AreSame(solid, suit.sharedMaterial);
                Assert.AreSame(mage.transform.Find("Body"), hat.parent);
            }
            finally { Object.DestroyImmediate(mage.gameObject); }
        }

        [TestCase(true, 0f)]
        [TestCase(false, 0f)]
        [TestCase(false, 2f)]
        public void DeathLeavesOnlyTheHatOnTheGroundAndCanBeReplayed(bool preview, float height)
        {
            for (int style = 0; style < 4; ++style)
            {
                var mage = MageModel.Create(0, style * 21, preview); // same variant in all three slots
                try
                {
                    mage.transform.SetPositionAndRotation(new Vector3(3,height,-6), Quaternion.Euler(0,135,0));
                    mage.Tick(1,0);
                    var parts = mage.GetComponentsInChildren<Transform>();
                    var initial = System.Array.ConvertAll(parts, part => part.localToWorldMatrix);
                    var body = mage.transform.Find("Body");
                    var hat = System.Array.Find(parts, part => part.name.EndsWith("/hat"+style));
                    float start = hat.position.y;

                    mage.Tick(2,0,death:0);
                    Assert.AreEqual(start, hat.position.y, .0001f);
                    mage.Tick(3,0,death:.28f);
                    Assert.Less(hat.position.y, start);
                    Assert.AreEqual(Vector3.one,body.localScale);
                    mage.Tick(4,0,death:1);
                    Assert.IsFalse(body.gameObject.activeSelf);
                    Assert.AreEqual(height,mage.transform.position.y);
                    Assert.IsTrue(hat.gameObject.activeInHierarchy);
                    Assert.That(hat.GetComponent<Renderer>().bounds.min.y, Is.InRange(0f,.02f));
                    if (!preview) Assert.AreEqual(.032f, mage.transform.Find("Shadow").position.y, 1e-5f);

                    mage.Tick(5,0,death:0);
                    Assert.IsTrue(body.gameObject.activeSelf);
                    Assert.AreEqual(start, hat.position.y, .02f);
                    mage.Tick(1,0);
                    for (int i = 0; i < parts.Length; ++i)
                        Assert.AreEqual(initial[i], parts[i].localToWorldMatrix, parts[i].name);
                }
                finally { Object.DestroyImmediate(mage.gameObject); }
            }
        }

        [Test]
        public void CastingCanInterruptDeathPreview()
        {
            var mage = MageModel.Create(0,0,true);
            try
            {
                var staff = System.Array.Find(mage.GetComponentsInChildren<Transform>(),
                    part => part.name == "preview/staff0");
                var idle = staff.localRotation;
                mage.Tick(0,0,death:.8f);
                mage.Cast();
                mage.Tick(0,.1f);
                Assert.IsTrue(staff.gameObject.activeInHierarchy);
                Assert.Greater(Quaternion.Angle(idle,staff.localRotation), 30);
            }
            finally { Object.DestroyImmediate(mage.gameObject); }
        }

        [Test]
        public void SkinChangesShareGeometryAndFabric()
        {
            var a = MageModel.Create(0, 0, true);
            var b = MageModel.Create(5, 0, true);
            try
            {
                var first = a.GetComponentsInChildren<MeshFilter>();
                var second = b.GetComponentsInChildren<MeshFilter>();
                Assert.AreEqual(first.Length, second.Length);
                for (int i = 0; i < first.Length; ++i)
                    Assert.AreSame(first[i].sharedMesh, second[i].sharedMesh);
                Material left = first[0].GetComponent<MeshRenderer>().sharedMaterial;
                Material right = second[0].GetComponent<MeshRenderer>().sharedMaterial;
                Assert.AreNotEqual(left.GetFloat("_Row"), right.GetFloat("_Row"));
                Assert.AreSame(left.GetTexture("_Fabric"), right.GetTexture("_Fabric"));
                Assert.AreEqual(FilterMode.Point, left.GetTexture("_Fabric").filterMode);
            }
            finally
            {
                Object.DestroyImmediate(a.gameObject);
                Object.DestroyImmediate(b.gameObject);
            }
        }
    }
}
