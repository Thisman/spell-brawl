using UnityEngine;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("SpellBrawl.Editor")]

namespace SpellBrawl
{
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    internal sealed partial class MageParts : ScriptableObject
    {
        static MageParts library;
        public static MageParts Shared => library ? library : library = Resources.Load<MageParts>("Visuals/MageParts");

        readonly System.Random idle = new();
        public float NextIdlePhase() => (float)idle.NextDouble() * 2 * Mathf.PI;
    }
}
