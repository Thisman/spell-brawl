using UnityEngine;

namespace SpellBrawl
{
    // Shared by arena mages and the standalone outfit preview.
    public sealed class MageAnimationSettings : ScriptableObject
    {
        [SerializeField, Min(0), Tooltip("Duration in seconds. Zero skips the death animation and spectator delay.")]
        float deathDuration = 3f;

        [SerializeField, Range(0,1), Tooltip("All characters. 0 disables pixelation, 0.5 is the original look, 1 is the coarsest grid.")]
        float characterPixelation = .5f;

        public float DeathDuration => Mathf.Max(0, deathDuration);
        public float CharacterPixelation => Mathf.Clamp01(characterPixelation);

        internal static MageAnimationSettings Load() =>
            Resources.Load<MageAnimationSettings>(nameof(MageAnimationSettings));

#if !UNITY_SERVER
        // Both hero shaders share this uniform. Material reimports and equipment
        // effects cannot overwrite the art direction for individual characters.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        internal static void ApplyPixelation()
        {
            var shared = Load();
            Shader.SetGlobalFloat("_SpellBrawlHeroPixelationOffset",shared ? shared.CharacterPixelation-.5f : 0);
        }

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
        static void ScheduleRefresh()
        {
            UnityEditor.EditorApplication.delayCall -= Refresh;
            UnityEditor.EditorApplication.delayCall += Refresh;
        }

        void OnValidate() => ScheduleRefresh();

        static void Refresh()
        {
            ApplyPixelation();
            UnityEditor.SceneView.RepaintAll();
            UnityEditor.EditorApplication.QueuePlayerLoopUpdate();
        }
#endif
#endif
    }
}
