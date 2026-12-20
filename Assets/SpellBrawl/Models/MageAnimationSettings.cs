using UnityEngine;

namespace SpellBrawl
{
    // Shared by arena mages and the standalone outfit preview.
    public sealed class MageAnimationSettings : ScriptableObject
    {
        [SerializeField, Min(0), Tooltip("Duration in seconds. Zero skips the death animation and spectator delay.")]
        float deathDuration = 3f;

        public float DeathDuration => Mathf.Max(0, deathDuration);

        internal static MageAnimationSettings Load() =>
            Resources.Load<MageAnimationSettings>(nameof(MageAnimationSettings));
    }
}
