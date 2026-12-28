using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SpellBrawl
{
    // Shared geometry stays on the prefab. A scene owns the few animated
    // materials, fading walls and deformable island meshes that it changes.
    public sealed class ArenaView : MonoBehaviour
    {
        [Header("Horizon")]
        [SerializeField] internal Color background;
        [SerializeField, Min(10)] internal float farClip = 330;
        [SerializeField] internal Transform sky, skyline;
        [SerializeField, Min(0)] float parallaxDistance = 25;

        [Header("Terrain")]
        [SerializeField] internal MeshRenderer[] movingSurfaces;
        [SerializeField] internal Blocker[] blockers;
        [SerializeField] internal Islands islands;

        readonly List<Object> owned = new();
        readonly List<Material> animated = new();
        Camera view;
        Texture2D scorch;
        int paintedRevision = -1;
        bool initialized;
        float lastTime = float.NaN;

        Material Own(MeshRenderer renderer)
        {
            var mat = new Material(renderer.sharedMaterial);
            renderer.sharedMaterial = mat;
            owned.Add(mat);
            return mat;
        }

        internal void Bind(Camera camera)
        {
            view = camera;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = background;
            view.farClipPlane = farClip;
            if (!initialized)
            {
                foreach (var renderer in movingSurfaces) animated.Add(Own(renderer));
                foreach (var blocker in blockers) blocker.Bind(this);
                if (islands.hub) islands.Bind(this);
                initialized = true;
            }
            foreach (var mat in animated)
                if (mat.HasProperty("_Horizon")) mat.SetColor("_Horizon",background);
            paintedRevision = -1;
            if (scorch) SetScorch(null);
            // Restore the full island and resolve wall opacity immediately, even
            // when the previous round ended at a much later simulation time.
            lastTime = float.NaN;
            Tick(0,24);
        }

        void SetScorch(Texture texture)
        {
            foreach (var mat in animated)
                if (mat.HasProperty("_Scorch")) mat.SetTexture("_Scorch",texture);
        }

        internal void Paint(GroundMarks marks)
        {
            if (paintedRevision == marks.Revision) return;
            if (marks.Pixels == null)
            {
                if (scorch) SetScorch(null);
                paintedRevision = marks.Revision;
                return;
            }
            if (!scorch)
            {
                scorch = new Texture2D(GroundMarks.Size,GroundMarks.Size,TextureFormat.R8,false,true) {
                    name = "Scorched terrain", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
                };
                owned.Add(scorch);
            }
            scorch.LoadRawTextureData(marks.Pixels);
            scorch.Apply(false,false);
            SetScorch(scorch);
            paintedRevision = marks.Revision;
        }

        public void Tick(float time, float radius, Vector3? actor = null)
        {
            foreach (var mat in animated)
            {
                mat.SetFloat("_Clock", time);
                mat.SetFloat("_Radius", radius);
            }
            Vector3 eye = view.transform.position;
            sky.position = eye;
            Vector3 center = new Vector3(eye.x, 0, eye.z);
            skyline.position = center - Vector3.ClampMagnitude(center, parallaxDistance);
            if (islands.hub) islands.Shrink(radius);
            if (blockers.Length == 0) return;
            Vector3 target = actor.HasValue ? actor.Value + Vector3.up - eye : view.transform.forward * 11;
            var ray = new Ray(eye, target);
            float blend = float.IsNaN(lastTime) ? 1 : Mathf.Clamp01((time-lastTime)*13);
            lastTime = time;
            foreach (var blocker in blockers) blocker.Fade(ray, target.magnitude, blend);
        }

        // Test the individual blocks of a vault. A ray through the opening must
        // leave its stones opaque, even though it intersects the overall bounds.
        [Serializable]
        internal sealed class Blocker
        {
            public MeshRenderer wall;
            public Bounds box;
            public Bounds[] stones;
            [Range(0,1)] public float fadedAlpha = .15f;
            Material mat;
            float opacity = 1;

            public void Bind(ArenaView view) => mat = view.Own(wall);

            static bool Blocks(Bounds bounds, Ray ray, float range) =>
                bounds.Contains(ray.origin) || (bounds.IntersectRay(ray, out float d) && d < range);

            public void Fade(Ray ray, float range, float blend)
            {
                bool blocked = Blocks(box,ray,range);
                if (blocked && stones.Length > 0)
                {
                    blocked = false;
                    foreach (var stone in stones)
                        if (Blocks(stone, ray, range)) { blocked = true; break; }
                }

                float next = Mathf.MoveTowards(opacity, blocked ? fadedAlpha : 1, blend);
                if (opacity == next) return;
                opacity = next;
                mat.SetFloat("_Alpha", opacity);
                mat.SetFloat("_Depth", opacity < 1 ? 0 : 1);
                mat.renderQueue = opacity < 1 ? 3000 : 2000;
            }
        }

        [Serializable]
        internal sealed class Islands
        {
            [Serializable]
            internal struct ShoreGroup
            {
                public float radius;
                public int count;
            }

            public Transform hub;
            public Transform[] coasts, shores, spans;
            public ShoreGroup[] groups;
            Mesh rim;
            int[] indices;
            Cliff hubCliff, bankCliff;
            float previous = float.NaN;
            Vector3[] scales;

            public void Bind(ArenaView view)
            {
                Mesh Copy(Transform first, Transform[] rest = null)
                {
                    var filter = first.GetComponent<MeshFilter>();
                    var mesh = Instantiate(filter.sharedMesh);
                    view.owned.Add(mesh);
                    filter.sharedMesh = mesh;
                    if (rest != null)
                        for (int i = 1; i < rest.Length; i++)
                            rest[i].GetComponent<MeshFilter>().sharedMesh = mesh;
                    return mesh;
                }
                hubCliff = new Cliff(Copy(hub),false);
                bankCliff = new Cliff(Copy(coasts[0],coasts),true);
                rim = Copy(shores[0],shores);
                indices = rim.triangles;
                scales = Array.ConvertAll(spans, span => span.localScale);
            }

            public void Shrink(float radius)
            {
                if (previous == radius) return;
                if (radius < 12 || previous < 12) hubCliff.Reshape(Mathf.Clamp(radius,0,12));
                hub.gameObject.SetActive(radius > .05f);
                foreach (var bank in coasts) bank.gameObject.SetActive(radius > 15);
                if (radius > 15) bankCliff.Reshape(Mathf.Min(24,radius));
                int end = 0;
                foreach (var group in groups)
                    if (radius >= group.radius) end = group.count;
                rim.SetTriangles(indices, 0, end, 0, false);
                for (int i = 0; i < spans.Length; i++)
                {
                    spans[i].gameObject.SetActive(radius > 11.94f);
                    var scale = scales[i];
                    scale.x *= Mathf.Clamp((radius-11.6f)/4, .02f, 1);
                    spans[i].localScale = scale;
                }
                previous = radius;
            }
        }

        // A bank's rim is the intersection of two circles. Thirty segments follow
        // its natural shore and eight more follow the arc cut by the safe radius.
        sealed class Cliff
        {
            readonly Mesh mesh;
            readonly int count, cap;
            readonly Vector3[] vertices;
            readonly Vector2[] ring;
            readonly float[] taper;

            public Cliff(Mesh mesh, bool bank)
            {
                this.mesh = mesh;
                vertices = mesh.vertices;
                count = bank ? 30 : 64;
                cap = bank ? 8 : 0;
                ring = new Vector2[count+cap];
                taper = new float[vertices.Length];
                for (int i = 0; i < vertices.Length; i++)
                {
                    var p = vertices[i];
                    taper[i] = new Vector2(p.x - (bank ? 19.5f : 0), p.z).magnitude / (bank ? 4.5f : 12);
                }
            }

            public void Reshape(float radius)
            {
                const float d = 19.5f, r = 4.5f;
                float u = (radius*radius+d*d-r*r)/(2*d);
                float v = Mathf.Sqrt(Mathf.Max(0, r*r - (u-d)*(u-d)));
                bool bank = cap > 0;
                float a = bank ? Mathf.Atan2(v, u-d) : 0;
                float beta = Mathf.Atan2(v,u);
                float center = bank ? (15+radius)/2 : 0;
                for (int i = 0; i < count; i++)
                {
                    float t = a+(2*Mathf.PI-2*a)*i/count;
                    ring[i] = new Vector2(bank ? d : 0,0) + (bank ? r : radius)*new Vector2(Mathf.Cos(t),-Mathf.Sin(t));
                }
                for (int j = 0; j < cap; j++)
                {
                    float t = beta*(2f*j/cap-1);
                    ring[count+j] = radius * new Vector2(Mathf.Cos(t), -Mathf.Sin(t));
                }
                for (int i = 0; i < vertices.Length; i++)
                {
                    int band = i/16 + (i%4 == 1 || i%4 == 2 ? 1 : 0);
                    Vector2 p = ring[band%ring.Length];
                    vertices[i].x = center + (p.x-center)*taper[i];
                    vertices[i].z = p.y*taper[i];
                }
                mesh.vertices = vertices;
                mesh.RecalculateBounds();
            }
        }

#if UNITY_EDITOR
        // The source textures were sRGB WebGL attachments. Averaging their
        // encoded bytes directly in a gamma project darkens distant gold and lava.
        internal static void BuildTerrainMips(Texture2D tex)
        {
            var linear = new float[256];
            for (int i = 0; i < linear.Length; i++) linear[i] = Mathf.GammaToLinearSpace(i / 255f);
            byte Average(byte a, byte b, byte c, byte d)
            {
                if (a == b && a == c && a == d) return a;
                float light = (linear[a] + linear[b] + linear[c] + linear[d]) * .25f;
                return (byte)Mathf.RoundToInt(255 * Mathf.LinearToGammaSpace(light));
            }

            // LoadImage may decode to ARGB32 on Web. Read and write Color32
            // channels via Unity's conversion rather than relying on byte order.
            int width = tex.width;
            var previous = tex.GetPixels32(0);
            for (int level = 1; level < tex.mipmapCount; level++)
            {
                int size = width/2;
                var pixels = new Color32[size*size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int i = (y*width/size)*width + x*width/size;
                    Color32 a = previous[i], b = previous[i+1], c = previous[i+width], d = previous[i+width+1];
                    pixels[y*size+x] = new Color32(Average(a.r,b.r,c.r,d.r), Average(a.g,b.g,c.g,d.g),
                        Average(a.b,b.b,c.b,d.b), 255);
                }
                tex.SetPixels32(pixels,level);
                previous = pixels;
                width = size;
            }
        }

#endif
        void OnDestroy()
        {
            foreach (var resource in owned)
            {
                if (Application.isPlaying) Destroy(resource);
                else DestroyImmediate(resource);
            }
        }
    }
}
