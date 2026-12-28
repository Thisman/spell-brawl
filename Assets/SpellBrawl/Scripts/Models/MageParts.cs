using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("SpellBrawl.Editor")]

namespace SpellBrawl
{
    // Geometry and default materials belong to the nested prefabs. Only the
    // palette and daylight variants are shared across instances at runtime.
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    internal sealed partial class MageParts : ScriptableObject
    {
        static MageParts library;
        public static MageParts Shared => library ? library : library = Resources.Load<MageParts>("Visuals/MageParts");

        [ColorUsage(false, true)] public Color[] jewelEmission;
        [ColorUsage(false, true)] public Color[] jewelGlow;

        readonly Dictionary<(Material,int,bool,bool),Material> variants = new();
        readonly Dictionary<Material,Material[]> fades = new();
        readonly System.Random idle = new();
        Material silhouette;
        public float NextIdlePhase() => (float)idle.NextDouble() * 2 * Mathf.PI;

#if UNITY_EDITOR
        // Scene colour is a preview only. Never assign temporary material
        // instances to a renderer that might be saved with the scene.
        internal void Preview(MeshRenderer[] surfaces, MageModel.Style[] styles, int skin, bool daylight)
        {
            var block = new MaterialPropertyBlock();
            foreach (var renderer in surfaces)
            {
                var source = renderer.sharedMaterial;
                if (!source || !source.HasProperty("_Stage")) continue;
                if (skin == 0 && !daylight)
                {
                    renderer.SetPropertyBlock(null);
                    continue;
                }
                block.Clear();
                if (daylight) block.SetFloat("_Stage",1);
                bool gem = System.Array.Exists(styles,style => style != null && style.jewel &&
                    renderer.transform.IsChildOf(style.jewel));
                if (source.HasProperty("_Row"))
                {
                    block.SetFloat("_Row",(skin+.5f)/6);
                    if (gem) block.SetVector("_Emission",jewelEmission[skin]);
                }
                else if (gem && source.HasProperty("_Tint"))
                {
                    Color tint = jewelGlow[skin];
                    tint.a = source.GetVector("_Tint").w;
                    block.SetVector("_Tint",tint);
                }
                renderer.SetPropertyBlock(block);
            }
        }
#endif

        public void Dress(MeshRenderer[] surfaces, Transform jewel, int skin, bool daylight)
        {
            if (skin == 0 && !daylight) return;
            foreach (var renderer in surfaces)
            {
                bool gem = renderer.transform == jewel || renderer.transform.IsChildOf(jewel);
                var originals = renderer.sharedMaterials;
                for (int i = 0; i < originals.Length; i++)
                {
                    var source = originals[i];
                    if (!source || !source.HasProperty("_Stage")) continue;
                    var key = (source,skin,daylight,gem);
                    if (!variants.TryGetValue(key,out var mat) || !mat)
                    {
                        mat = variants[key] = new Material(source);
                        if (daylight) mat.SetFloat("_Stage", 1);
                        if (mat.HasProperty("_Row"))
                        {
                            mat.SetFloat("_Row", (skin + .5f) / 6);
                            if (gem) mat.SetVector("_Emission", jewelEmission[skin]);
                        }
                        else if (gem && mat.HasProperty("_Tint"))
                        {
                            Color tint = jewelGlow[skin];
                            tint.a = source.GetVector("_Tint").w;
                            mat.SetVector("_Tint", tint);
                        }
                    }
                    originals[i] = mat;
                }
                renderer.sharedMaterials = originals;
            }
        }

        // Draw the nearest surface of the entire frozen pose before blending
        // the colours, so the far arm and the back of the robe don't show through.
        internal Material[] Fade(Material surface)
        {
            if (fades.TryGetValue(surface,out var pair)) return pair;
            if (!silhouette)
            {
                silhouette = new Material(surface.shader) { name="Mage depth", renderQueue=3001 };
                silhouette.SetFloat("_Channels",0);
            }
            var fade = new Material(surface) { name="Fading "+surface.name, renderQueue=3002 };
            fade.SetFloat("_Src",(float)BlendMode.SrcAlpha);
            fade.SetFloat("_Dst",(float)BlendMode.OneMinusSrcAlpha);
            return fades[surface] = new[]{silhouette,fade};
        }

        void OnDisable()
        {
            void Free(Material mat)
            {
                if (!mat) return;
                if (Application.isPlaying) Destroy(mat);
                else DestroyImmediate(mat);
            }
            foreach (var mat in variants.Values) Free(mat);
            foreach (var pair in fades.Values) Free(pair[1]);
            Free(silhouette);
            variants.Clear();
            fades.Clear();
        }
    }
}
