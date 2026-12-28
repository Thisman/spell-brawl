using System.Collections.Generic;
using UnityEngine;

namespace SpellBrawl
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    internal static class Icons
    {
        static readonly Dictionary<string, Texture2D> textures = new();

        internal static Texture2D Get(string path)
        {
            if (!textures.TryGetValue(path, out var image) || !image)
                textures[path] = image = Resources.Load<Texture2D>("Icons/" + path);
            return image;
        }

        internal static Texture2D Card(string id) => Get("Cards/" + id);

        internal static Texture2D Menu(LocalUi.Icon icon)
        {
            int n = (int)icon - LocalUi.FirstOutfitIcon;
            return Get(n >= 0 && n < LocalUi.OutfitIconCount
                ? $"Outfits/{n/12}-{n%12/4}-{n%4}" : "Menu/" + icon);
        }
    }
}
