using System.Collections.Generic;
using UnityEngine;

namespace SpellBrawl
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    internal static class Icons
    {
        static readonly Dictionary<string, Texture2D> textures = new();

        static Texture2D Get(string path)
        {
            if (!textures.TryGetValue(path, out var image) || !image)
                textures[path] = image = Resources.Load<Texture2D>("Icons/" + path);
            return image;
        }

        internal static Texture2D Card(string id) => Get("Cards/" + id);

        internal static Texture2D Menu(LocalUi.Icon icon) => Get("Menu/" + icon);
    }
}
