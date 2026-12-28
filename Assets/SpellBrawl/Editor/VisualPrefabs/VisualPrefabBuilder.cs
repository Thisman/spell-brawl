using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace SpellBrawl.Editor
{
    // One-time conversion, also safe for restoring missing assets. Never
    // refresh existing prefabs or materials over an artist's changes.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class VisualPrefabBuilder
    {
        internal const string Root = "Assets/SpellBrawl/";
        internal const string Sources = Root + "Editor/SourceAssets/";
        internal const string Textures = Root + "Art/Textures/";
        internal const string Catalog = Prefabs + "Resources/Visuals/";
        internal const string Prefabs = Root + "Prefabs/";
        public const string SpellPrefabPath = Prefabs+"SpellView.prefab";
        public static string ArenaPrefabPath(string map) =>
            Prefabs+"Environment/"+char.ToUpperInvariant(map[0])+map.Substring(1)+".prefab";
        static Scene stage;

        [MenuItem("Spell Brawl/Art/Create visual prefabs")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before importing art.");
            stage = EditorSceneManager.NewPreviewScene();
            try
            {
                if (!File.Exists(Catalog+"MageParts.asset") || !File.Exists(Prefabs+"Models/Mage.prefab")
                    || !File.Exists(Prefabs+"Models/Mage Preview.prefab") || !File.Exists(Prefabs+"Models/Sundial.prefab")
                    || MageBuilder.MissingCharacters())
                    new MageBuilder().Bake();
                foreach (string map in new[] {"arena","ruins","isles"})
                    if (!File.Exists(ArenaPrefabPath(map))) new ArenaBuilder().Bake(map);
                BuildProjectiles();
                Debug.Log("Spell Brawl visual prefabs ready in " + Prefabs);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(stage);
            }
        }

        internal static GameObject RootObject(string name)
        {
            var obj = new GameObject(name);
            SceneManager.MoveGameObjectToScene(obj, stage);
            return obj;
        }

        static void Folder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path).Replace('\\','/');
            Folder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        internal static GameObject SavePrefab(GameObject root, string path)
        {
            path += ".prefab";
            Folder(Path.GetDirectoryName(path).Replace('\\','/'));
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!prefab) prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            if (!prefab) throw new InvalidOperationException("Cannot save " + path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        internal static T Save<T>(T asset, string path) where T : Object
        {
            if (AssetDatabase.Contains(asset)) return asset;
            Folder(Path.GetDirectoryName(path).Replace('\\','/'));
            var saved = AssetDatabase.LoadAssetAtPath<T>(path);
            if (saved)
            {
                Object.DestroyImmediate(asset);
                return saved;
            }
            asset.name = Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(asset,path);
            return asset;
        }

        internal static Material SaveMaterial(Material material, string name) =>
            Save(material, Root+"Art/Materials/"+name+".mat");

        internal static Mesh SaveMesh(Mesh mesh, string name) =>
            Save(mesh, Root+"Art/Meshes/"+name+".asset");

        internal static Texture2D ImportImage(string name, byte[] png)
        {
            string path = Textures + name + ".png";
            Folder(Path.GetDirectoryName(path).Replace('\\','/'));
            if (!File.Exists(path)) File.WriteAllBytes(path,png);
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (!texture) throw new InvalidDataException("Failed to load " + path);
            return texture;
        }

        static MeshRenderer RenderPass(SpellView fx, string name)
        {
            var part = new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
            part.transform.SetParent(fx.transform,false);
            var renderer = part.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = false;
            return renderer;
        }

        internal static Texture2D EffectSheet() =>
            AssetDatabase.LoadAssetAtPath<Texture2D>(Textures+"Effects/SpellSheet.png") ??
            ImportImage("Effects/SpellSheet",File.ReadAllBytes(Sources+"Sheet.bytes"));

        static void BuildProjectiles()
        {
            if (File.Exists(SpellPrefabPath)) return;
            var fx = RootObject("SpellView").AddComponent<SpellView>();
            fx.sheet = EffectSheet();
            fx.shader = Resources.Load<Shader>("BrawlFX/SpellEffects");
            var kinds = Enum.GetValues(typeof(ProjectileView.Shape));
            fx.projectiles = new ProjectileView[kinds.Length];
            foreach (ProjectileView.Shape shape in kinds)
            {
                var shot = RootObject(shape.ToString()).AddComponent<ProjectileView>();
                shot.kind = shape.ToString().ToLowerInvariant();
                shot.shape = shape;
                var prefab = SavePrefab(shot.gameObject,Prefabs+"Projectiles/"+shape);
                fx.projectiles[(int)shape] = prefab.GetComponent<ProjectileView>();
            }
            fx.decals = RenderPass(fx,"Decals");
            fx.ribbons = RenderPass(fx,"Ribbons");
            fx.halos = RenderPass(fx,"Halos");
            fx.sprites = RenderPass(fx,"Sprites");
            fx.statusSprites = RenderPass(fx,"Conditions");
            SavePrefab(fx.gameObject,Prefabs+"SpellView");
        }
    }

    // Keep pixel-art textures lossless. The terrain shader samples explicitly
    // filtered levels and depends on the original non-power-of-two dimensions.
    sealed class SpellArtImport : AssetPostprocessor
    {
        bool Terrain => assetPath.EndsWith("/Grass.png") || assetPath.EndsWith("/Lava.png");
        bool Portrait => assetPath.StartsWith(VisualPrefabBuilder.Root+"Art/UI/Resources/Icons/Menu/",StringComparison.Ordinal);
        bool Applies => Portrait || assetPath.StartsWith(OpenGameBuilder.Folder,StringComparison.Ordinal)
            || assetPath.StartsWith(VisualPrefabBuilder.Textures+"Environment/",StringComparison.Ordinal)
            || assetPath == VisualPrefabBuilder.Textures+"Effects/SpellSheet.png"
            || assetPath == VisualPrefabBuilder.Textures+"Models/Fabric.png"
            || assetPath == VisualPrefabBuilder.Textures+"Models/Heroes.png";

        void OnPreprocessTexture()
        {
            if (!Applies) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.filterMode = FilterMode.Point;
            if (Portrait) importer.isReadable = true;
            importer.mipmapEnabled = Terrain;
            importer.sRGBTexture = !(assetPath.EndsWith("/Tiles.png") || assetPath.EndsWith("/Fabric.png")
                || assetPath.EndsWith("/Heroes.png"));
            importer.wrapMode = assetPath.EndsWith("/Lava.png") || assetPath.EndsWith("/Fabric.png")
                ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            if (assetPath.EndsWith("/Panorama.png")) importer.wrapModeU = TextureWrapMode.Repeat;
        }

        void OnPostprocessTexture(Texture2D texture)
        {
            if (!Applies || !Terrain) return;
            ArenaView.BuildTerrainMips(texture);
            texture.Apply(false);
        }
    }
}
