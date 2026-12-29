using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SpellBrawl
{
    // Sample the animated skin into a ring of meshes. Each pose stays in world
    // space while the mage moves, turns or changes size.
    internal sealed class MageAfterimages : IDisposable
    {
        const float Interval = .085f, Lifetime = .33f;
        internal const int Count = 4;
        readonly Transform owner;
        readonly SkinnedMeshRenderer surface;
        readonly Image[] trail = new Image[Count];
        Vector3 last;
        int next;
        float elapsed;

        sealed class Image
        {
            public readonly MeshRenderer renderer;
            public readonly Mesh pose = new Mesh { name = "Mage afterimage" };
            readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
            public Vector3 position;
            public float age = Lifetime;
            Quaternion rotation;
            float scale, opacity;

            public Image(MeshRenderer renderer, Texture paint, float stage)
            {
                this.renderer = renderer;
                renderer.enabled = false;
                pose.MarkDynamic();
                renderer.GetComponent<MeshFilter>().sharedMesh = pose;
                renderer.gameObject.SetActive(true);
                block.SetTexture("_MainTex",paint);
                block.SetFloat("_Stage",stage);
            }

            public void Capture(SkinnedMeshRenderer source, float visibility)
            {
                // Bake in local units. The echo transform restores the sampled
                // world scale, including the battle prefab's 0.77 scale.
                source.BakeMesh(pose,true);
                var root = source.transform;
                position = root.position;
                rotation = root.rotation;
                scale = root.lossyScale.y;
                opacity = .57f * visibility;
                age = 0;
                renderer.enabled = false;
            }

            public void Advance(float dt, Vector3 current, float ownerScale)
            {
                if (age >= Lifetime) return;
                age += dt;
                float t = Mathf.Clamp01(age / Lifetime);
                float distance = Vector3.Distance(current,position);
                float alpha = opacity * (1-t) * Mathf.SmoothStep(0,1,distance/.65f);
                renderer.enabled = alpha > .001f;
                if (!renderer.enabled) return;
                renderer.transform.SetPositionAndRotation(position,rotation);
                renderer.transform.localScale = Vector3.one * (scale/ownerScale);
                block.SetFloat("_Opacity",alpha);
                renderer.SetPropertyBlock(block);
            }
        }

        public MageAfterimages(MageModel mage, SheepModel sheep)
        {
            owner = mage.transform;
            surface = sheep?.Surface ?? mage.Current.surface;
            if (mage.trailRenderers.Length != Count || Array.Exists(mage.trailRenderers,r => !r))
                throw new InvalidOperationException("The battle mage needs four assigned trail renderers.");
            var paint = sheep?.Paint ?? surface.sharedMaterial.mainTexture;
            for (int i=0; i<trail.Length; ++i)
                trail[i] = new Image(mage.trailRenderers[i],paint,mage.Stage);
            Clear();
        }

        public void Clear()
        {
            foreach (var image in trail)
            {
                image.age = Lifetime;
                image.renderer.enabled = false;
            }
            next = 0;
            elapsed = Interval;
            last = owner.position;
        }

        public void Tick(float dt, bool accelerated, float visibility)
        {
            Vector3 position = owner.position;
            if ((position - last).sqrMagnitude > 9) Clear(); // Teleport or demo restart.
            last = position;
            elapsed += dt;
            float scale = Mathf.Max(.001f,owner.lossyScale.y);
            foreach (var image in trail) image.Advance(dt,position,scale);
            if (!accelerated || elapsed < Interval) return;
            var previous = trail[(next + Count - 1) % Count];
            if (previous.age < Lifetime && (previous.position - position).sqrMagnitude < .16f) return;
            trail[next].Capture(surface,visibility);
            next = (next + 1) % Count;
            elapsed = 0;
        }

        public void Dispose()
        {
            foreach (var image in trail)
            {
                var renderer = image.renderer;
                if (renderer)
                {
                    renderer.enabled = false;
                    renderer.SetPropertyBlock(null);
                    renderer.GetComponent<MeshFilter>().sharedMesh = null;
                    renderer.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
                    renderer.transform.localScale = Vector3.one;
                    renderer.gameObject.SetActive(false);
                }
                if (Application.isPlaying) Object.Destroy(image.pose);
                else Object.DestroyImmediate(image.pose);
            }
        }
    }
}
