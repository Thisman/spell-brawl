using UnityEngine;

namespace SpellBrawl
{
    // One point-sampled palette sheet. Each piece moves independently in the
    // character's local screen plane, including the two halves of the sword.
    internal static class StatusSprites
    {
        internal enum Piece { Briar, Bind, Leaf, Snow, Flake, Glint,
            Silence, Hilt, Blade, Pull, Ember }
        internal const int Columns = 4, Rows = 3, Width = 48, Height = 48;

        // A single batch in the shader. Each source remains an independently editable PNG.
        internal static Texture2D Create()
        {
            var sheet = new Texture2D(Width*Columns,Height*Rows,TextureFormat.RGBA32,false)
            {
                name="Mage effects", filterMode=FilterMode.Point, wrapMode=TextureWrapMode.Clamp
            };
            sheet.SetPixels32(new Color32[sheet.width*sheet.height]);
            foreach (Piece piece in System.Enum.GetValues(typeof(Piece)))
            {
                var image = piece==Piece.Silence ? Icons.Card("mute") : Icons.Get("Status/" + piece);
                sheet.SetPixels32((int)piece%Columns*Width,(int)piece/Columns*Height,Width,Height,image.GetPixels32());
            }
            sheet.Apply(false,true);
            return sheet;
        }
    }
}
