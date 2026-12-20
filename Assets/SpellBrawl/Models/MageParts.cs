using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpellBrawl
{
    // One library per application. All six skins and both levels of detail
    // share geometry, the fabric swatches and a small palette of linear dyes.
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    internal sealed partial class MageParts
    {
        internal enum Stage { Arena, Daylight, Wardrobe }
        const int SkinCount = 6;
        const int PaletteWidth = 256;
        const int AtlasSize = 128;

        static MageParts library;
        public static MageParts Shared
        {
            get
            {
                if (library == null || !library.atlas) library = new MageParts();
                return library;
            }
        }

        struct Glow
        {
            public Vector3 position;
            public float size, opacity;
            public bool shadow;
            public int tint;
        }

        struct Part
        {
            public Vector3 position;
            public int mode, emissive;
            public Mesh mesh;
            public Glow[] glows;
        }

        readonly Dictionary<string, Part> parts = new Dictionary<string, Part>();
        readonly Dictionary<(int, Stage, int, int), Material> materials =
            new Dictionary<(int, Stage, int, int), Material>();
        readonly Texture2D atlas, palette;
        readonly Color[] dyes = new Color[PaletteWidth * SkinCount];
        readonly Mesh quad, previewQuad, motes;
        readonly Material[] previewGlow;
        readonly Shader modelShader;
        readonly Material glow, shadow, echo;
        readonly Dictionary<Material,Material[]> fades = new Dictionary<Material,Material[]>();
        Material silhouette;
        readonly System.Random idle = new System.Random();
        public float NextIdlePhase() => (float)idle.NextDouble() * 2 * Mathf.PI;

        static Vector3 Point(BinaryReader input) =>
            new Vector3(input.ReadSingle(), input.ReadSingle(), input.ReadSingle());

        MageParts()
        {
            modelShader = Resources.Load<Shader>("MageSurface");
            Shader halo = Resources.Load<Shader>("MageGlow");
            var asset = Resources.Load<TextAsset>("MageParts");
            if (!modelShader || !halo || !asset)
                throw new InvalidDataException("Missing or invalid MageParts resource.");

            using var input = new BinaryReader(new MemoryStream(asset.bytes));
            if (new string(input.ReadChars(4)) != "SBM1") throw new InvalidDataException("Unknown mage format");
            atlas = new Texture2D(AtlasSize, AtlasSize, TextureFormat.RGBA32, false, true)
            {
                name = "Cloth and stone", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
            };
            atlas.LoadRawTextureData(input.ReadBytes(AtlasSize * AtlasSize * 4));
            atlas.Apply(false, true);

            int count = input.ReadByte();
            for (int i = 0; i < count; ++i)
                for (int s = 0; s < SkinCount; ++s)
                    dyes[PaletteWidth * s + i] = new Color(input.ReadSingle(), input.ReadSingle(), input.ReadSingle());
            palette = new Texture2D(PaletteWidth, SkinCount, TextureFormat.RGBAFloat, false, true)
            {
                name = "Mage dyes", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
            };
            palette.SetPixels(dyes);
            palette.Apply(false, true);
            echo = new Material(Resources.Load<Shader>("MageEcho")) { name = "Mage afterimage" };
            echo.SetTexture("_Fabric", atlas);
            echo.SetTexture("_Dyes", palette);
            motes = MakeMotes(input.ReadByte(), input.ReadByte());
            var meshes = new Mesh[input.ReadByte()];
            for (int i = 0; i < meshes.Length; ++i) meshes[i] = ReadMesh(input);
            var arenaMeshes = new HashSet<Mesh>();
            int partCount = input.ReadByte();
            for (int i = 0; i < partCount; ++i)
            {
                string key = input.ReadString();
                var part = new Part
                {
                    position = Point(input),
                    mode = input.ReadByte(),
                    mesh = meshes[input.ReadByte()],
                    emissive = input.ReadByte(),
                    glows = new Glow[input.ReadByte()]
                };
                part.mesh.name = key;
                if (key.StartsWith("arena/", StringComparison.Ordinal)) arenaMeshes.Add(part.mesh);
                for (int j = 0; j < part.glows.Length; ++j)
                {
                    part.glows[j] = new Glow
                    {
                        position = Point(input), size = input.ReadSingle(), opacity = input.ReadSingle(),
                        shadow = input.ReadBoolean(), tint = input.ReadByte()
                    };
                }
                parts.Add(key, part);
            }
            if (input.BaseStream.Position != input.BaseStream.Length)
                throw new InvalidDataException("Trailing mage data");
            // Only arena parts need a readable copy to combine the equipped
            // pieces into a single draw for each translucent pose.
            foreach (var mesh in meshes) mesh.UploadMeshData(!arenaMeshes.Contains(mesh));
            quad = new Mesh
            {
                name = "Halo",
                vertices = new[] {new Vector3(-.5f,-.5f), new Vector3(.5f,-.5f),
                    new Vector3(.5f,.5f), new Vector3(-.5f,.5f)},
                triangles = new[] {0, 1, 2, 0, 2, 3}
            };
            glow = new Material(halo) {name = "Glow"};
            shadow = new Material(halo) {name = "Shadow"};
            shadow.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            shadow.SetFloat("_Shadow", 1f);

            // In the menu the additive layer originally sat on transparent
            // pixels above the dusk image. Remove its alpha coverage from the
            // sky first, leaving the opaque model and platform untouched.
            previewQuad = UnityEngine.Object.Instantiate(quad);
            previewQuad.subMeshCount = 2;
            previewQuad.SetTriangles(quad.triangles, 1);
            var coverage = new Material(halo) {name = "Glow over sky", renderQueue = 2999};
            coverage.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            coverage.SetInt("_DepthTest", (int)CompareFunction.Equal);
            coverage.SetFloat("_SkyCoverage", 1f);
            previewGlow = new[] {coverage, glow};
        }

        static Mesh ReadMesh(BinaryReader input)
        {
            int n = input.ReadInt32();
            var vertices = new Vector3[n];
            var uv = new Vector2[n];
            var pigment = new Vector2[n];
            var indices = new int[n];
            for (int i = 0; i < n; ++i)
            {
                vertices[i] = Point(input);
                uv[i] = new Vector2(input.ReadUInt16() / 65535f, input.ReadUInt16() / 65535f);
                pigment[i].x = (input.ReadByte() + .5f) / PaletteWidth;
            }
            // Reflection changes the winding, while the split vertices keep
            // each individual facet flat under two-sided illumination.
            for (int i = 0; i < n; i += 3)
            {
                indices[i] = i;
                indices[i+1] = i+2;
                indices[i+2] = i+1;
            }
            var mesh = new Mesh {vertices = vertices, uv = uv, uv2 = pigment, triangles = indices};
            mesh.RecalculateNormals();
            return mesh;
        }

        // All 46 floating octahedra in one batch. UVs carry orbit parameters
        // for the vertex shader. These never consume gameplay randomness.
        static Mesh MakeMotes(int gold, int white)
        {
            const int count = 46;
            var random = new System.Random(3347);
            var vertices = new Vector3[count * 6];
            var uv = new Vector2[vertices.Length];
            var pigment = new Vector2[vertices.Length];
            var indices = new int[count * 24];
            Vector3[] corners = {Vector3.right,Vector3.forward,Vector3.left,Vector3.back,Vector3.up,Vector3.down};
            for (int i = 0; i < count; ++i)
            {
                int start = i * 6;
                var orbit = new Vector2(1 + (float)random.NextDouble() * 1.34f, (float)random.NextDouble() * 6.28f);
                var color = new Vector2(((i%4 == 0 ? white : gold) + .5f) / PaletteWidth,
                    i + Mathf.Min(.999996f, (float)random.NextDouble()));
                for (int j = 0; j < 6; ++j)
                {
                    vertices[start+j] = corners[j];
                    uv[start+j] = orbit;
                    pigment[start+j] = color;
                }
                for (int j = 0; j < 4; ++j)
                {
                    int k = i*24 + j*6;
                    indices[k] = indices[k+3] = start+j;
                    indices[k+1] = indices[k+4] = start+(j+1)%4;
                    indices[k+2] = start+4;
                    indices[k+5] = start+5;
                }
            }
            return new Mesh
            {
                name = "Golden motes", vertices = vertices, uv = uv, uv2 = pigment, triangles = indices,
                bounds = new Bounds(Vector3.up, new Vector3(5, 5, 5))
            };
        }

        Material Surface(int skin, Stage stage, int mode, int emissive)
        {
            var key = (skin, stage, mode, emissive);
            if (materials.TryGetValue(key, out var surface)) return surface;
            surface = new Material(modelShader) {name = stage + " " + skin};
            surface.SetTexture("_Fabric", atlas);
            surface.SetTexture("_Dyes", palette);
            surface.SetFloat("_Row", (skin + .5f) / SkinCount);
            surface.SetFloat("_Stage", (float)stage);
            surface.SetFloat("_Mode", mode);
            surface.SetVector("_Emission", dyes[PaletteWidth * skin + emissive]);
            materials.Add(key, surface);
            return surface;
        }

        // Draw the nearest surface of the entire frozen pose before blending
        // the colours, so the far arm and the back of the robe don't show through.
        internal Material[] Fade(Material surface)
        {
            if (fades.TryGetValue(surface,out var pair)) return pair;
            if (!silhouette)
            {
                silhouette = new Material(modelShader) { name="Mage depth", renderQueue=3001 };
                silhouette.SetFloat("_Channels",0);
            }
            var fade = new Material(surface) { name="Fading "+surface.name, renderQueue=3002 };
            fade.SetFloat("_Src",(float)BlendMode.SrcAlpha);
            fade.SetFloat("_Dst",(float)BlendMode.OneMinusSrcAlpha);
            return fades[surface] = new[]{silhouette,fade};
        }

        static MeshRenderer Draw(Transform parent, string name, Mesh mesh, Material material)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return renderer;
        }

        Transform Halo(Transform parent, Vector3 position, Color tint, float diameter, float opacity, bool dark, Stage stage)
        {
            bool overSky = stage == Stage.Wardrobe && !dark;
            var renderer = Draw(parent, dark ? "Shadow" : "Halo", overSky ? previewQuad : quad, dark ? shadow : glow);
            if (overSky) renderer.sharedMaterials = previewGlow;
            var tr = renderer.transform;
            tr.localPosition = position;
            tr.localScale = Vector3.one * diameter;
            if (dark) tr.localRotation = Quaternion.Euler(90, 0, 0);
            var block = new MaterialPropertyBlock();
            block.SetVector("_Tint", new Vector4(tint.r, tint.g, tint.b, opacity));
            block.SetFloat("_Stage", (float)stage);
            renderer.SetPropertyBlock(block);
            return tr;
        }

        public Transform GroundShadow(Transform parent, Stage stage) =>
            Halo(parent, Vector3.zero, ((Color)new Color32(11, 9, 37, 255)).linear, 2.55f / .77f, .76f, true, stage);

        internal MeshRenderer Afterimage(Transform parent, Mesh mesh) => Draw(parent, "Afterimage", mesh, echo);

        public Transform Attach(Transform parent, string key, int skin, Stage stage)
        {
            var part = parts[key];
            var surface = Surface(skin, stage, part.mode, part.emissive);
            var tr = Draw(parent, key, part.mesh, surface).transform;
            tr.localPosition = part.position;
            foreach (var g in part.glows)
                Halo(tr, g.position, dyes[PaletteWidth * skin + g.tint], g.size, g.opacity, g.shadow, stage);
            return tr;
        }

        public GameObject Platform()
        {
            var root = new GameObject("Floating sundial");
            root.transform.rotation = Quaternion.Euler(0, 180, 0);
            Attach(root.transform, "platform", 0, Stage.Wardrobe);
            Attach(root.transform, "inlay", 0, Stage.Wardrobe);
            Draw(root.transform, "Sparks", motes, Surface(0, Stage.Wardrobe, 3, 0));
            return root;
        }
    }
}
