using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static SpellBrawl.Editor.VisualPrefabBuilder;

namespace SpellBrawl.Editor
{
    internal sealed class MageBuilder
    {
        enum Stage { Arena, Daylight, Wardrobe }
        const int SkinCount = 6, PaletteWidth = 256, AtlasSize = 128;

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
        readonly Mesh quad, previewQuad;
        readonly Material[] previewGlow;
        readonly Shader modelShader;
        readonly Material glow, shadow, echo;

        static Vector3 Point(BinaryReader input) =>
            new Vector3(input.ReadSingle(), input.ReadSingle(), input.ReadSingle());

        public MageBuilder()
        {
            modelShader = Resources.Load<Shader>("MageSurface");
            using var input = new BinaryReader(File.OpenRead(Sources+"MageParts.bytes"));
            if (new string(input.ReadChars(4)) != "SBM1") throw new InvalidDataException("Unknown mage format");
            var fabric = new Texture2D(AtlasSize, AtlasSize, TextureFormat.RGBA32, false, true);
            fabric.LoadRawTextureData(input.ReadBytes(AtlasSize * AtlasSize * 4));
            fabric.Apply();
            atlas = ImportImage("Models/Fabric", fabric.EncodeToPNG());
            Object.DestroyImmediate(fabric);

            int count = input.ReadByte();
            for (int i = 0; i < count; ++i)
                for (int s = 0; s < SkinCount; ++s)
                    dyes[PaletteWidth * s + i] = new Color(input.ReadSingle(), input.ReadSingle(), input.ReadSingle());
            input.ReadUInt16(); // Reserved palette indices in the model archive.
            var meshes = new Mesh[input.ReadByte()];
            for (int i = 0; i < meshes.Length; ++i) meshes[i] = ReadMesh(input);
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
                part.mesh.name = key.Replace('/','_');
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
            string dyePath = Textures+"Models/Dyes.asset";
            palette = new Texture2D(PaletteWidth, SkinCount, TextureFormat.RGBAFloat, false, true)
                {
                    name = "Mage dyes", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
                };
            palette.SetPixels(dyes);
            palette.Apply(false);
            palette = Save(palette,dyePath);
            foreach (var mesh in meshes)
            {
                if (mesh.name != "platform" && mesh.name != "inlay")
                {
                    Object.DestroyImmediate(mesh);
                    continue;
                }
                Mesh saved = SaveMesh(mesh, "Models/" + mesh.name);
                if (saved == mesh) continue;
                foreach (string key in new List<string>(parts.Keys))
                {
                    var part = parts[key];
                    if (!ReferenceEquals(part.mesh,mesh)) continue;
                    part.mesh = saved;
                    parts[key] = part;
                }
            }

            Shader halo = Resources.Load<Shader>("MageGlow");
            echo = new Material(Resources.Load<Shader>("MageEcho")) { name = "Mage afterimage" };
            var sheet = EffectSheet();
            echo.SetTexture("_Sheet", sheet);
            quad = new Mesh
            {
                name = "Halo",
                vertices = new[] {new Vector3(-.5f,-.5f), new Vector3(.5f,-.5f),
                    new Vector3(.5f,.5f), new Vector3(-.5f,.5f)},
                triangles = new[] {0, 1, 2, 0, 2, 3}
            };
            glow = new Material(halo) {name = "Glow"};
            glow.SetTexture("_Sheet",sheet);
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
            coverage.SetTexture("_Sheet",sheet);
            coverage.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            coverage.SetInt("_DepthTest", (int)CompareFunction.Equal);
            coverage.SetFloat("_SkyCoverage", 1f);
            previewGlow = new[] {coverage, glow};
            quad = SaveMesh(quad, "Models/Halo");
            previewQuad = SaveMesh(previewQuad, "Models/Preview Halo");
            echo = SaveMaterial(echo, "Models/Echo");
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
            surface = SaveMaterial(surface, $"Models/{stage} Surface {mode} Emission {emissive}");
            materials.Add(key, surface);
            return surface;
        }

        static MeshRenderer Draw(Transform parent, string name, Mesh mesh, Material material)
        {
            var obj = RootObject(name);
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

        readonly Dictionary<(Material,Vector4,Stage), Material> glows = new();
        Material HaloMaterial(Material source, Vector4 color, Stage stage)
        {
            var key = (source,color,stage);
            if (glows.TryGetValue(key,out var mat)) return mat;
            mat = new Material(source);
            mat.SetVector("_Tint", color);
            mat.SetFloat("_Stage", (float)stage);
            // Keep the two legacy eye material slots reserved in the wardrobe.
            int index = glows.Count + (stage == Stage.Wardrobe ? 2 : 0);
            return glows[key] = SaveMaterial(mat, $"Models/{stage} {source.name} {index}");
        }

        Transform Halo(Transform parent, Vector3 position, Color tint, float diameter, float opacity, bool dark, Stage stage)
        {
            bool overSky = stage == Stage.Wardrobe && !dark;
            var color = new Vector4(tint.r,tint.g,tint.b,opacity);
            var material = HaloMaterial(dark ? shadow : glow,color,stage);
            var renderer = Draw(parent, dark ? "Shadow" : "Halo", overSky ? previewQuad : quad, material);
            if (overSky) renderer.sharedMaterials = new[] { HaloMaterial(previewGlow[0],color,stage), material };
            var tr = renderer.transform;
            tr.localPosition = position;
            tr.localScale = Vector3.one * diameter;
            if (dark) tr.localRotation = Quaternion.Euler(90, 0, 0);
            return tr;
        }

        Transform Attach(Transform parent, string key, Stage stage, Material surface = null)
        {
            var part = parts[key];
            if (!surface) surface = Surface(0, stage, part.mode, part.emissive);
            var tr = Draw(parent, key, part.mesh, surface).transform;
            tr.localPosition = part.position;
            foreach (var g in part.glows)
                Halo(tr, g.position, dyes[g.tint], g.size, g.opacity, g.shadow, stage);
            return tr;
        }

        void BakePlatform()
        {
            var root = RootObject("Floating sundial");
            root.transform.rotation = Quaternion.Euler(0, 180, 0);
            Attach(root.transform, "platform", Stage.Wardrobe);
            Attach(root.transform, "inlay", Stage.Wardrobe);
            SavePrefab(root,Prefabs+"Models/Sundial");
        }

        internal static bool MissingCharacters()
        {
            foreach (var name in new[] { "Mage", "Mage Preview" })
            {
                var root = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs+"Models/"+name+".prefab");
                if (!root) return true;
                var actors = root.GetComponent<MageModel>().characters;
                if (actors.Length != OutfitCode.Count || System.Array.Exists(actors,c=> !c || !c.motion)) return true;
            }
            return false;
        }

        void BakeModel(bool preview)
        {
            string name = preview ? "Mage Preview" : "Mage";
            var stage = preview ? Stage.Wardrobe : Stage.Arena;
            string path = Prefabs+"Models/"+name+".prefab";
            if (File.Exists(path))
            {
                using var scope = new PrefabUtility.EditPrefabContentsScope(path);
                OpenGameBuilder.Populate(scope.prefabContentsRoot.GetComponent<MageModel>());
                return;
            }
            var mage = RootObject(name).AddComponent<MageModel>();
            mage.detail = preview;
            mage.transform.localScale = Vector3.one * (preview ? 1f : .77f);
            mage.body = RootObject("Body").transform;
            mage.body.SetParent(mage.transform,false);
            float scale = mage.transform.localScale.y;
            mage.shadow = Halo(mage.transform, Vector3.up*(.032f/scale),
                ((Color)new Color32(11,9,37,255)).linear,2.55f/scale,.76f,true,Stage.Arena);

            OpenGameBuilder.Populate(mage);
            if (!preview) AddAfterimages(mage,echo);
            SavePrefab(mage.gameObject,Prefabs+"Models/"+name);
        }

        static void AddAfterimages(MageModel mage, Material material)
        {
            mage.trailRenderers = new MeshRenderer[MageAfterimages.Count];
            for (int i=0;i<mage.trailRenderers.Length;i++)
            {
                var part = new GameObject("Afterimage "+(i+1),typeof(MeshFilter),typeof(MeshRenderer));
                part.transform.SetParent(mage.transform,false);
                part.SetActive(false);
                var renderer = part.GetComponent<MeshRenderer>();
                renderer.enabled = false;
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                mage.trailRenderers[i] = renderer;
            }
        }

        public void Bake()
        {
            var library = ScriptableObject.CreateInstance<MageParts>();
            BakeModel(false);
            BakeModel(true);
            if (!File.Exists(Prefabs+"Models/Sundial.prefab")) BakePlatform();
            Save(library,Catalog+"MageParts.asset");
            Object.DestroyImmediate(glow);
            Object.DestroyImmediate(shadow);
            Object.DestroyImmediate(previewGlow[0]);
        }
    }
}
