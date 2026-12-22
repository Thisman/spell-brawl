using UnityEngine;

namespace SpellBrawl
{
    // One small entry per map. Opening the wardrobe or another arena doesn't
    // have to load all terrain, island and ruin dependencies.
    internal sealed class ArenaReference : ScriptableObject
    {
        public ArenaView prefab;
    }
}
