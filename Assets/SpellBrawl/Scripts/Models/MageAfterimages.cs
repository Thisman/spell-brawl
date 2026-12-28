using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SpellBrawl
{
    // Hold up to four previous poses in world space, including the scarf,
    // footsteps and casting arm.
    internal sealed class MageAfterimages : IDisposable
    {
        const float Interval = .085f, Lifetime = .33f;
        const int PartLimit = 10; // Also used by MageEcho.shader.
        readonly Transform owner;
        readonly Transform[] parts;
        readonly Mesh mesh;
        readonly Matrix4x4[] pose = new Matrix4x4[PartLimit];
        internal const int Count = 4;
        readonly Image[] trail = new Image[Count];
        readonly int eyes;
        Vector3 last;
        int next;
        float elapsed;

        sealed class Image
        {
            public readonly MeshRenderer renderer;
            public readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
            public Vector3 position;
            public float age = Lifetime;

            public Image(MeshRenderer renderer, Mesh mesh, Material source)
            {
                this.renderer = renderer;
                renderer.enabled = false;
                renderer.GetComponent<MeshFilter>().sharedMesh = mesh;
                renderer.gameObject.SetActive(true);
                block.SetFloat("_Row", source.GetFloat("_Row"));
                block.SetFloat("_Stage", source.GetFloat("_Stage"));
            }

            public void Show(float alpha)
            {
                renderer.enabled = alpha > .005f;
                if (!renderer.enabled) return;
                renderer.transform.position = position;
                block.SetFloat("_Opacity", alpha);
                renderer.SetPropertyBlock(block);
            }
        }

        public MageAfterimages(MageModel mage, MeshRenderer[] equipped)
        {
            owner = mage.transform;
            if (mage.trailRenderers.Length != Count || Array.Exists(mage.trailRenderers,r => !r))
                throw new InvalidOperationException("The battle mage needs four assigned afterimage renderers.");
            var surfaces = Array.FindAll(equipped, r => r.sharedMaterial.HasProperty("_Row"));
            parts = Array.ConvertAll(surfaces, r => r.transform);
            if (parts.Length > PartLimit) throw new InvalidOperationException("Too many mage parts");

            // Combine once. The second UV's unused component selects the
            // sampled transform, so individual poses only cost ten matrices.
            var pieces = Array.ConvertAll(surfaces,
                r => new CombineInstance { mesh = r.GetComponent<MeshFilter>().sharedMesh });
            mesh = new Mesh { name = "Mage silhouette" };
            mesh.CombineMeshes(pieces, true, false);
            var uv = new List<Vector2>(mesh.vertexCount);
            mesh.GetUVs(1, uv);
            int vertex = 0;
            for (int i = 0; i < pieces.Length; ++i)
            {
                int end = vertex + pieces[i].mesh.vertexCount;
                for (; vertex < end; ++vertex) uv[vertex] = new Vector2(uv[vertex].x, i);
            }
            mesh.SetUVs(1, uv);
            mesh.bounds = new Bounds(Vector3.up, Vector3.one * 6);
            mesh.UploadMeshData(true);
            eyes = Array.IndexOf(parts, mage.face);
            for (int i = 0; i < trail.Length; ++i)
                trail[i] = new Image(mage.trailRenderers[i],mesh,surfaces[0].sharedMaterial);
            Clear();
        }

        void Capture(Image image)
        {
            for (int i = 0; i < parts.Length; ++i) pose[i] = parts[i].localToWorldMatrix;
            image.block.SetMatrixArray("_Pose", pose);
            image.position = owner.position;
            image.age = 0;
        }

        public void Clear()
        {
            foreach (var image in trail)
            {
                image.age = Lifetime;
                image.renderer.enabled = false;
            }
            elapsed = Interval;
            last = owner.position;
        }

        public void Tick(float dt, bool accelerated, float brightness, bool rage)
        {
            Vector3 position = owner.position;
            if ((position - last).sqrMagnitude > 9) Clear(); // Discontinuous teleport or demo restart.
            last = position;
            elapsed += dt;
            foreach (var image in trail)
            {
                if (image.age >= Lifetime) continue;
                image.age += dt;
                float distance = (position - image.position).magnitude;
                float fade = Mathf.Clamp01(1 - image.age / Lifetime);
                image.Show(.36f * fade * Mathf.SmoothStep(0, 1, distance / .65f));
            }
            if (!accelerated || elapsed < Interval) return;
            var previous = trail[(next + trail.Length - 1) % trail.Length];
            if (previous.age < Lifetime && (previous.position - position).sqrMagnitude < .16f) return;
            var sample = trail[next];
            sample.block.SetFloat("_Brightness",brightness);
            sample.block.SetFloat("_Eyes",rage ? eyes : -1);
            Capture(sample);
            sample.renderer.enabled = false;
            next = (next + 1) % trail.Length;
            elapsed = 0;
        }

        public void Dispose()
        {
            // The renderer slots belong to the prefab. Only the combined
            // silhouette depends on the equipped set of meshes.
            foreach (var image in trail)
            {
                var renderer = image.renderer;
                if (!renderer) continue;
                renderer.enabled = false;
                renderer.SetPropertyBlock(null);
                renderer.GetComponent<MeshFilter>().sharedMesh = null;
                renderer.transform.localPosition = Vector3.zero;
                renderer.gameObject.SetActive(false);
            }
            if (Application.isPlaying) Object.Destroy(mesh);
            else Object.DestroyImmediate(mesh);
        }
    }
}
