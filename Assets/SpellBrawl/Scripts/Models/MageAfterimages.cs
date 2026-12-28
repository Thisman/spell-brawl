using System;
using UnityEngine;

namespace SpellBrawl
{
    // Four reusable billboards stay at the sampled positions as the mage moves.
    internal sealed class MageAfterimages : IDisposable
    {
        const float Interval = .085f, Lifetime = .33f;
        // Same top-down warp clip as SpellClips. Texture coordinates start at the bottom.
        const int WarpStart = 94, WarpFrames = 12, Columns = 8, Rows = 26;
        internal const int Count = 4;
        readonly Transform owner;
        readonly Image[] trail = new Image[Count];
        Vector3 last;
        int next;
        float elapsed;

        sealed class Image
        {
            public readonly MeshRenderer renderer;
            readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
            public Vector3 position;
            public float age = Lifetime;
            float diameter;

            public Image(MeshRenderer renderer, Mesh quad, float stage)
            {
                this.renderer = renderer;
                renderer.enabled = false;
                renderer.GetComponent<MeshFilter>().sharedMesh = quad;
                renderer.gameObject.SetActive(true);
                // Cover the quad at any camera angle, even when the owner turns.
                renderer.localBounds = new Bounds(Vector3.zero, Vector3.one * 1.5f);
                block.SetFloat("_Stage",stage);
            }

            public void Start(Vector3 origin, float scale, float brightness)
            {
                position = origin;
                diameter = 1.9f * scale;
                age = 0;
                block.SetFloat("_Brightness",brightness);
                renderer.enabled = false;
            }

            public void Advance(float dt, Vector3 current, float scale)
            {
                if (age >= Lifetime) return;
                age += dt;
                float t = Mathf.Clamp01(age / Lifetime);
                float distance = Vector3.Distance(current,position);
                float alpha = .68f * (1-t) * Mathf.SmoothStep(0,1,distance/.65f);
                renderer.enabled = alpha > .005f;
                if (!renderer.enabled) return;
                // Preserve world size and height even across a rage transition.
                renderer.transform.position = position + Vector3.up * (.5f * diameter);
                renderer.transform.localScale = Vector3.one * (diameter/scale);
                int cell = WarpStart + Mathf.Min(WarpFrames-1, (int)(t*WarpFrames));
                block.SetVector("_Cell",new Vector4(cell%Columns,Rows-1-cell/Columns,0,0));
                block.SetFloat("_Opacity",alpha);
                renderer.SetPropertyBlock(block);
            }
        }

        public MageAfterimages(MageModel mage)
        {
            owner = mage.transform;
            if (mage.trailRenderers.Length != Count || Array.Exists(mage.trailRenderers,r => !r))
                throw new InvalidOperationException("The battle mage needs four assigned trail renderers.");
            var quad = mage.shadow.GetComponent<MeshFilter>().sharedMesh;
            float stage = mage.Stage;
            for (int i=0; i<trail.Length; ++i)
                trail[i] = new Image(mage.trailRenderers[i],quad,stage);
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

        public void Tick(float dt, bool accelerated, float brightness)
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
            trail[next].Start(position,scale,brightness);
            next = (next + 1) % Count;
            elapsed = 0;
        }

        public void Dispose()
        {
            foreach (var image in trail)
            {
                var renderer = image.renderer;
                if (!renderer) continue;
                renderer.enabled = false;
                renderer.SetPropertyBlock(null);
                renderer.ResetLocalBounds();
                renderer.GetComponent<MeshFilter>().sharedMesh = null;
                renderer.transform.localPosition = Vector3.zero;
                renderer.transform.localScale = Vector3.one;
                renderer.gameObject.SetActive(false);
            }
        }
    }
}
