using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace SpellBrawl.Tests
{
    public sealed class SheepModelTests
    {
        static SkinnedMeshRenderer Visible(MageModel mage) =>
            mage.GetComponentsInChildren<SkinnedMeshRenderer>().Single();

        static Texture2D Paint(Renderer renderer)
        {
            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            return (Texture2D)block.GetTexture("_MainTex");
        }

        static Vector3 WorldVertex(SkinnedMeshRenderer sheep, int index)
        {
            var mesh = sheep.sharedMesh;
            int bone = mesh.boneWeights[index].boneIndex0;
            return sheep.bones[bone].TransformPoint(mesh.bindposes[bone].MultiplyPoint3x4(mesh.vertices[index]));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SheepKeepsSixtyFivePercentOfEveryHeroHeight(bool preview)
        {
            var mage = Object.Instantiate(MageModelTests.Prefab(preview));
            try
            {
                var shadow = mage.shadow.localScale;
                foreach (var hero in MageModelTests.Heroes.OrderBy(h => h.palette))
                {
                    mage.Configure(hero.palette,hero.outfit,false);
                    var original = Visible(mage);
                    float height = original.sharedMesh.bounds.size.y * original.transform.lossyScale.y;
                    foreach (bool rage in new[] { false,true })
                    {
                        mage.Tick(0,0,rage:rage,sheep:true);
                        var sheep = Visible(mage);
                        float scale = rage ? 2 : 1;
                        float worldHeight = height * scale;
                        Assert.AreEqual(.65f*height,mage.StandingHeight,.0001f,hero.name);
                        float shaderHeight = MageModelTests.Property(sheep,"_Height") * sheep.transform.lossyScale.y;
                        Assert.AreEqual(.65f*worldHeight,shaderHeight,.0001f,hero.name);
                        Assert.AreEqual(.65f*shadow.x,mage.shadow.localScale.x,.0001f);
                        Assert.AreEqual(.032f,mage.shadow.position.y,.0001f);
                        var vertices = sheep.sharedMesh.vertices;
                        int sole = 0, top = 0;
                        for (int i=1; i<vertices.Length; ++i)
                        {
                            if (vertices[i].y < vertices[sole].y) sole = i;
                            if (vertices[i].y > vertices[top].y) top = i;
                        }
                        Assert.AreEqual(0,WorldVertex(sheep,sole).y,.001f);
                        // The idle pose tilts the head slightly above bind height.
                        Assert.AreEqual(.65f,WorldVertex(sheep,top).y/worldHeight,.025f,hero.name);
                    }
                    mage.Tick(3,0);
                    Assert.AreSame(original,Visible(mage));
                    Assert.AreEqual(height,mage.StandingHeight,.0001f);
                    Assert.AreEqual(shadow,mage.shadow.localScale);
                }
            }
            finally { Object.DestroyImmediate(mage.gameObject); }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SheepReplacesTheHeroAndTrotsOnFourLegs(bool preview)
        {
            var mage = Object.Instantiate(MageModelTests.Prefab(preview));
            try
            {
                mage.Configure(2,220,false);
                var original = Visible(mage);
                var height = mage.StandingHeight;
                mage.Tick(0,0,sheep:true);
                var sheep = Visible(mage);
                Assert.AreNotSame(original,sheep);
                Assert.IsFalse(original.gameObject.activeSelf);
                Assert.AreSame(original.sharedMaterial,sheep.sharedMaterial);
                Assert.AreEqual(FilterMode.Point,Paint(sheep).filterMode);
                Assert.Less(mage.StandingHeight,height);
                Assert.AreEqual(0,sheep.sharedMesh.bounds.min.y,.001f);
                Assert.AreEqual(1,sheep.sharedMesh.subMeshCount);
                var legs = sheep.bones.Where(b => b.name.EndsWith("leg")).ToArray();
                Assert.AreEqual(4,legs.Length);
                var rest = legs[0].localRotation;
                mage.Tick(1f/12,1f/12,4,sheep:true);
                Assert.Greater(Quaternion.Angle(rest,legs[0].localRotation),15);
                Assert.Greater(Quaternion.Angle(legs[0].localRotation,legs[1].localRotation),30);
                Assert.AreEqual(legs[0].localRotation,legs[3].localRotation);
                var step = legs[0].localRotation;
                mage.Tick(.1f,1f/60,4,sheep:true);
                Assert.AreEqual(step,legs[0].localRotation);
                mage.Tick(.25f,.15f,sheep:true,dance:true);
                Assert.AreSame(sheep,Visible(mage));
                mage.Tick(3,.1f);
                Assert.AreSame(original,Visible(mage));
                Assert.AreEqual(height,mage.StandingHeight);
                Assert.IsNull(Paint(original));
            }
            finally { Object.DestroyImmediate(mage.gameObject); }
        }

        [Test]
        public void ReuseAndDeathRestoreTheHeroAndReleaseTemporaryAssets()
        {
            var mage = Object.Instantiate(MageModelTests.Prefab(false));
            Mesh mesh;
            Texture2D paint;
            try
            {
                mage.Configure(2,220,false);
                mage.Tick(0,0,sheep:true);
                var sheep = Visible(mage);
                mesh = sheep.sharedMesh;
                paint = Paint(sheep);
                var dyes = paint.GetPixels32();
                mage.gameObject.SetActive(false);
                mage.Configure(3,170,true);
                mage.gameObject.SetActive(true);
                Assert.AreSame(mage.Current.surface,Visible(mage));
                mage.Tick(0,0,sheep:true);
                Assert.AreSame(sheep,Visible(mage));
                Assert.AreSame(mesh,sheep.sharedMesh);
                Assert.AreSame(paint,Paint(sheep));
                CollectionAssert.AreNotEqual(dyes,paint.GetPixels32());
                Assert.AreEqual(1,MageModelTests.Property(sheep,"_Stage"));
                mage.Tick(.1f,.1f,death:.2f,sheep:true);
                Assert.AreSame(mage.Current.surface,Visible(mage));
                mage.Tick(.2f,.1f,sheep:true);
                Assert.AreSame(sheep,Visible(mage));
                mage.ClearEffects();
                Assert.AreSame(mage.Current.surface,Visible(mage));
            }
            finally { Object.DestroyImmediate(mage.gameObject); }
            Assert.IsFalse(mesh);
            Assert.IsFalse(paint);
        }

        [Test]
        public void TheCurrentFormOwnsStatusEffectsAndSpeedTrail()
        {
            var mage = Object.Instantiate(MageModelTests.Prefab(false));
            try
            {
                mage.Configure(2,220,false);
                mage.Tick(0,0,6,accelerated:true);
                var scale = mage.transform.localScale;
                mage.Tick(.1f,.1f,6,accelerated:true,rage:true,sheep:true,reflecting:true);
                var sheep = Visible(mage);
                var block = new MaterialPropertyBlock();
                sheep.GetPropertyBlock(block);
                Assert.AreEqual(1,block.GetFloat("_Rage"));
                Assert.AreEqual(1,block.GetVector("_StatusGlow").y);
                Assert.AreEqual(2*scale,mage.transform.localScale);
                var vertices = sheep.sharedMesh.vertices;
                int top = 0;
                for (int i=1; i<vertices.Length; ++i)
                    if (vertices[i].y > vertices[top].y) top = i;
                var crown = WorldVertex(sheep,top);
                mage.transform.position += Vector3.forward;
                mage.Tick(.2f,.1f,6,accelerated:true,sheep:true,reflecting:true);
                var echo = mage.trailRenderers.Single(r => r.enabled);
                Assert.AreSame(Paint(sheep),Paint(echo));
                var captured = echo.GetComponent<MeshFilter>().sharedMesh;
                Assert.AreEqual(sheep.sharedMesh.vertexCount,captured.vertexCount);
                Assert.Less(Vector3.Distance(crown,echo.transform.TransformPoint(captured.vertices[top])),.001f);
                mage.Tick(.3f,.1f);
                Assert.IsFalse(mage.trailRenderers.Any(r => r.enabled));
                Assert.AreEqual(scale,mage.transform.localScale);
                Assert.AreSame(mage.Current.surface,Visible(mage));
            }
            finally { Object.DestroyImmediate(mage.gameObject); }
        }
    }
}
