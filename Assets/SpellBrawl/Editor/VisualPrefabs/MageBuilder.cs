using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static SpellBrawl.Editor.VisualPrefabBuilder;

namespace SpellBrawl.Editor
{
    internal static class MageBuilder
    {
        static Transform AddShadow(MageModel mage)
        {
            var quad = SaveMesh(new Mesh
            {
                vertices = new[] {new Vector3(-.5f,-.5f), new Vector3(.5f,-.5f),
                    new Vector3(.5f,.5f), new Vector3(-.5f,.5f)},
                triangles = new[] {0, 1, 2, 0, 2, 3}
            }, "Models/Halo");
            var material = new Material(Resources.Load<Shader>("MageGlow"));
            material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_Shadow", 1f);
            Color tint = ((Color)new Color32(11,9,37,255)).linear;
            tint.a = .76f;
            material.SetColor("_Tint", tint);

            var obj = RootObject("Shadow");
            obj.transform.SetParent(mage.transform,false);
            obj.AddComponent<MeshFilter>().sharedMesh = quad;
            var renderer = obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = SaveMaterial(material,"Models/Arena Shadow 0");
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            float scale = mage.transform.localScale.y;
            obj.transform.localPosition = Vector3.up*(.032f/scale);
            obj.transform.localScale = Vector3.one*(2.55f/scale);
            obj.transform.localRotation = Quaternion.Euler(90, 0, 0);
            return obj.transform;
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

        static void BakeModel(bool preview)
        {
            string name = preview ? "Mage Preview" : "Mage";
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
            mage.shadow = AddShadow(mage);
            OpenGameBuilder.Populate(mage);
            if (!preview) AddAfterimages(mage);
            SavePrefab(mage.gameObject,Prefabs+"Models/"+name);
        }

        static void AddAfterimages(MageModel mage)
        {
            var echo = new Material(Resources.Load<Shader>("MageEcho"));
            echo.SetTexture("_Sheet",EffectSheet());
            var material = SaveMaterial(echo,"Models/Echo");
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

        public static void Bake()
        {
            BakeModel(false);
            BakeModel(true);
        }
    }
}
