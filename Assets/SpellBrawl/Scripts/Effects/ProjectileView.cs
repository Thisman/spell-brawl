using UnityEngine;

namespace SpellBrawl
{
    // One editable template per wire kind. SpellView draws these directly in
    // shared batches, including mid-flight shots from a reconnect snapshot.
    [DisallowMultipleComponent]
    public sealed class ProjectileView : MonoBehaviour
    {
        public enum Shape
        {
            Bolt, Rocket, Hook, Fireball, Scatter, Swarm, Boomerang,
            Boulder, Frost, Dart, Ricochet, Orb, Ball
        }

        [SerializeField, HideInInspector] internal string kind;
        [Header("Appearance")]
        public Shape shape;
        [Tooltip("Multiplier for the spell colours. White preserves the source art.")]
        [ColorUsage(false, true)] public Color tint = Color.white;
        [Range(.25f,3)] public float scale = 1;
        [Range(0,3)] public float animationSpeed = 1;
        [Range(0,1)] public float shadowOpacity = .24f;

        [Header("Glow")]
        [Range(0,2)] public float glowIntensity = 1;
        [Range(.1f,3)] public float glowSize = 1;

        [Header("Trail")]
        [Range(0,3)] public float trailLength = 1;
        [Range(0,7)] public int trailSteps = 7;
        [Range(0,12)] public int sparks = 5;
    }
}
