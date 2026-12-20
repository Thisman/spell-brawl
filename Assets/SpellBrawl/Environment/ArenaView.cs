using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace SpellBrawl
{
    // Geometry and texels are exported from the original seeded map generators.
    // The safe radius comes from Match, never from the visual clock.
    public sealed class ArenaView : MonoBehaviour
    {
        readonly List<Object> owned = new List<Object>();
        readonly List<Material> animated = new List<Material>();
        readonly List<Blocker> blockers = new List<Blocker>();
        Camera view;
        Transform sky, skyline;
        Islands islands;
        float lastTime = float.NaN;

        public static ArenaView Create(string map, Camera camera)
        {
            if (map != "ruins" && map != "isles") map = "arena";
            var arena = new GameObject("Arena / " + map).AddComponent<ArenaView>();
            arena.Build(map, camera);
            return arena;
        }

        static Color Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        void Build(string map, Camera camera)
        {
            view = camera;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = Hex(map == "arena" ? 0xf79fa6 : 0xd9cace);
            view.farClipPlane = 330;

            using var shared = Open("shared");
            using var file = Open(map);
            var grass = Texture(file, true, false, false);
            var fire = Texture(file, true, true, true);
            var panorama = Texture(file, false, true, false);

            var plane = Geometry(shared);
            Material Ground(float variant)
            {
                var mat = Surface("Ground", true);
                mat.SetTexture("_Grass", grass);
                mat.SetTexture("_Fire", fire);
                mat.SetFloat("_Map", variant);
                return mat;
            }
            Place("Ground", plane, Ground(map == "arena" ? 0 : map == "ruins" ? 1 : 2));
            if (map == "isles") Place("Mist", plane, Ground(3)).localPosition = Vector3.down * 6;

            var mountains = Surface("Skyline");
            mountains.SetVector("_Mist", Hex(map == "arena" ? 0xca83aa : map == "isles" ? 0xaabadd : 0xb1b5c5).linear);
            skyline = Place("Distant islands", Geometry(shared), mountains);
            var background = Surface("Panorama");
            background.SetTexture("_Sky", panorama);
            sky = Place("Sky", Geometry(shared), background);
            sky.localScale = Vector3.one * 10;

            var garden = Surface("Foliage", true);
            Place("Meadow", Geometry(file), garden);
            var flowers = Surface("Foliage", true);
            flowers.SetFloat("_Type", 1);
            Place("Wildflowers", Geometry(file, true), flowers);
            if (map != "isles")
            {
                var sparks = Surface("Foliage", true);
                sparks.SetFloat("_Type", 2);
                sparks.SetFloat("_Depth", 0);
                sparks.SetFloat("_Dest", (float)BlendMode.One);
                sparks.renderQueue = 3000;
                Place("Embers", Geometry(shared, true, true), sparks);
            }
            if (map != "arena")
            {
                var tile = Texture(file, false, false, false, true);
                Material Props()
                {
                    var mat = Surface("Props");
                    mat.SetTexture("_Tile", tile);
                    mat.SetVector("_FogColor", Hex(0xb2b9cd));
                    return mat;
                }

                if (map == "isles") islands = new Islands(this, file, Props());
                else
                {
                    int count = file.ReadInt32();
                    for (int i = 0; i < count; i++)
                    {
                        var mat = Props();
                        var part = Place("Masonry", Geometry(file), mat);
                        part.localPosition = ReadVector(file);
                        part.localRotation = Quaternion.Euler(0, file.ReadSingle() * Mathf.Rad2Deg, 0);
                        blockers.Add(new Blocker(file, mat));
                    }
                }
            }
            Tick(0, 24);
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
            skyline.position = center - Vector3.ClampMagnitude(center, 25);
            islands?.Shrink(radius);
            if (blockers.Count == 0) return;
            Vector3 target = actor.HasValue ? actor.Value + Vector3.up - eye : view.transform.forward * 11;
            var ray = new Ray(eye, target);
            float blend = float.IsNaN(lastTime) ? 1 : Mathf.Clamp01((time-lastTime)*13);
            lastTime = time;
            foreach (var blocker in blockers) blocker.Fade(ray, target.magnitude, blend);
        }

        // Test the individual blocks of a vault. A ray through the opening must
        // leave its stones opaque, even though it intersects the overall bounds.
        sealed class Blocker
        {
            readonly Material mat;
            readonly Bounds box;
            readonly Bounds[] stones;
            float opacity = 1;

            public Blocker(BinaryReader file, Material mat)
            {
                this.mat = mat;
                box = ReadBox(file);
                stones = new Bounds[file.ReadInt32()];
                for (int i = 0; i < stones.Length; i++) stones[i] = ReadBox(file);
            }

            static Bounds ReadBox(BinaryReader file)
            {
                var bounds = new Bounds();
                bounds.SetMinMax(ReadVector(file), ReadVector(file));
                return bounds;
            }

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

                float next = Mathf.MoveTowards(opacity, blocked ? .15f : 1, blend);
                if (opacity == next) return;
                opacity = next;
                mat.SetFloat("_Alpha", opacity);
                mat.SetFloat("_Depth", opacity < 1 ? 0 : 1);
                mat.renderQueue = opacity < 1 ? 3000 : 2000;
            }
        }

        sealed class Islands
        {
            readonly Transform hub;
            readonly Transform[] coasts, spans;
            readonly Mesh rim;
            readonly int[] indices;
            readonly (float radius,int count)[] groups;
            readonly Cliff hubCliff, bankCliff;
            float previous = float.NaN;

            public Islands(ArenaView view, BinaryReader file, Material mat)
            {
                Transform[] Radial(string name, Mesh mesh)
                {
                    var parts = new Transform[4];
                    for (int i = 0; i < parts.Length; i++)
                    {
                        parts[i] = view.Place(name, mesh, mat);
                        parts[i].localRotation = Quaternion.Euler(0, -90*i, 0);
                    }
                    return parts;
                }
                var core = view.Geometry(file);
                var banks = view.Geometry(file);
                hub = view.Place("Hub",core,mat);
                hubCliff = new Cliff(core,false);
                bankCliff = new Cliff(banks,true);
                coasts = Radial("Bank",banks);
                rim = view.Geometry(file);
                indices = rim.triangles;
                Radial("Shore",rim);
                spans = Radial("Bridge",view.Geometry(file));
                groups = new (float,int)[file.ReadInt32()];
                for (int i = 0; i < groups.Length; i++)
                    groups[i] = (file.ReadSingle(), file.ReadInt32());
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
                foreach (var span in spans)
                {
                    span.gameObject.SetActive(radius > 11.94f);
                    span.localPosition = span.localRotation * Vector3.right * 11.6f;
                    span.localScale = new Vector3(Mathf.Clamp((radius-11.6f)/4, .02f, 1), 1, 1);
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

        const string Path = "BrawlArena/";
        static BinaryReader Open(string name)
        {
            var bytes = Resources.Load<TextAsset>(Path+name).bytes;
            var file = new BinaryReader(new MemoryStream(bytes));
            if (file.ReadInt32() != 0x31414253) throw new InvalidDataException("Invalid arena resource header.");
            return file;
        }

        Material Surface(string name, bool dynamic = false)
        {
            var material = new Material(Resources.Load<Shader>(Path+name));
            owned.Add(material);
            if (dynamic) animated.Add(material);
            return material;
        }

        Texture2D Texture(BinaryReader file, bool mipmaps, bool wrapX, bool wrapY, bool linear = false)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, mipmaps, linear);
            owned.Add(tex);
            if (!tex.LoadImage(file.ReadBytes(file.ReadInt32()),!mipmaps)) throw new InvalidDataException("Arena PNG");
            if (mipmaps)
            {
                BuildTerrainMips(tex);
                tex.Apply(false,true);
            }
            tex.wrapModeU = wrapX ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            tex.wrapModeV = wrapY ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Point;
            return tex;
        }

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

        Transform Place(string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform,false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go.transform;
        }

        static Vector3 ReadVector(BinaryReader file) => new Vector3(file.ReadSingle(),file.ReadSingle(),file.ReadSingle());

        Mesh Geometry(BinaryReader file, bool billboards = false, bool seeds = false)
        {
            int count = file.ReadInt32(), indexed = file.ReadInt32();
            bool colors = file.ReadInt32() != 0, uvs = file.ReadInt32() != 0;
            int n = count*(billboards ? 4 : 1);
            var pos = new Vector3[n];
            var rgb = colors ? new Color[n] : null;
            var uv = uvs || billboards ? new Vector2[n] : null;
            int[] tris = new int[billboards ? 6*count : indexed>0 ? indexed : n];
            for (int i = 0; i < count; i++)
            {
                var p = ReadVector(file);
                var c = colors ? new Color(file.ReadSingle(), file.ReadSingle(), file.ReadSingle()) : Color.white;
                if (billboards)
                {
                    // Expand point sprites in the vertex shader on all platforms.
                    // Ember positions store random parameters, not world coordinates.
                    if (seeds) p.z = -p.z;
                    int first = 4*i;
                    for (int j = 0; j < 4; j++)
                    {
                        pos[first+j] = p;
                        if (colors) rgb[first+j] = c;
                        uv[first+j] = new Vector2(j%2,j/2);
                    }
                    int t = i*6;
                    tris[t] = first; tris[t+1] = first+1; tris[t+2] = first+2;
                    tris[t+3] = first+2; tris[t+4] = first+1; tris[t+5] = first+3;
                }
                else
                {
                    pos[i] = p;
                    if (colors) rgb[i] = c;
                    if (uvs) uv[i] = new Vector2(file.ReadSingle(),file.ReadSingle());
                }
            }
            if (!billboards)
                for (int i = 0; i < tris.Length; i++) tris[i] = indexed>0 ? file.ReadUInt16() : i;
            var mesh = new Mesh {vertices = pos, triangles = tris};
            owned.Add(mesh);
            if (colors) mesh.colors = rgb;
            if (uv != null) mesh.uv = uv;
            if (seeds) mesh.bounds = new Bounds(Vector3.zero,Vector3.one*64);
            return mesh;
        }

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
