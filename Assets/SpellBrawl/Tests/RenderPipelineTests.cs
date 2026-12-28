using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SpellBrawl.Tests
{
    public sealed class RenderPipelineTests
    {
        [Test]
        public void ProjectAndAllQualityLevelsUseTheUniversalRenderer()
        {
            var pipeline = GraphicsSettings.defaultRenderPipeline;
            Assert.IsInstanceOf<UniversalRenderPipelineAsset>(pipeline);
            var urp = (UniversalRenderPipelineAsset)pipeline;
            Assert.AreEqual(1f,urp.renderScale);
            Assert.AreEqual(4,urp.msaaSampleCount);
            for (int level = 0; level < QualitySettings.names.Length; level++)
            {
                var selected = QualitySettings.GetRenderPipelineAssetAt(level);
                Assert.AreEqual(pipeline, selected, QualitySettings.names[level]);
            }
        }

        [Test]
        public void ArtShadersImportWithoutErrors()
        {
            string[] shaders = AssetDatabase.FindAssets("t:Shader", new[] {"Assets/SpellBrawl"});
            Assert.GreaterOrEqual(shaders.Length, 9);
            foreach (string guid in shaders)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
                Assert.IsNotNull(shader, path);
                Assert.IsFalse(ShaderUtil.ShaderHasError(shader), path);
            }
        }
    }
}
