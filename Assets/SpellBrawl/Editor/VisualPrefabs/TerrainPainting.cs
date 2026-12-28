using UnityEngine;
using static UnityEngine.Mathf;

namespace SpellBrawl.Editor
{
    // Editor-only colour maps. Keep the 12 texels/metre scale used by Ground
    // and let SpellArtImport build the same point-sampled mip chain for each.
    internal static class TerrainPainting
    {
        const int Size = 48*12;

        public static byte[] Generate(string map)
        {
            bool ruins = map == "ruins";
            bool islands = map == "isles";
            var pixels = new Color32[Size*Size];
            var random = new System.Random(islands ? 5197 : 3371);
            for (int y=0;y<Size;y++)
            for (int x=0;x<Size;x++)
            {
                int u = x + (islands ? 214 : 0);
                float grain = Noise(u,y,5);
                float patches = .58f*Noise(u+117,y+419,49) + .26f*Noise(u,y,18) + .16f*grain;
                int shade = 3*RoundToInt(7*(grain-.5f)) + random.Next(-2,3);
                pixels[y*Size+x] = ruins ? Masonry(x,y,patches,shade) : Meadow(patches,shade);
            }
            if (!ruins) Scatter(pixels,random);
            if (islands) Bridges(pixels);

            var texture = new Texture2D(Size,Size,TextureFormat.RGBA32,false);
            try
            {
                texture.SetPixels32(pixels,0);
                texture.Apply();
                return texture.EncodeToPNG();
            }
            finally { Object.DestroyImmediate(texture); }
        }

        static Color32 Tint(int rgb,int delta)
        {
            byte Channel(int shift) => (byte)Clamp(((rgb>>shift)&255)+delta,0,255);
            return new Color32(Channel(16),Channel(8),Channel(0),255);
        }

        static float Sample(int x,int y)
        {
            unchecked
            {
                uint n = (uint)x*0x1f123bb5u ^ (uint)y*0x5f356495u ^ 0x85a76f3bu;
                n = (n^(n>>16))*0x7feb352du;
                n = (n^(n>>15))*0x846ca68bu;
                return ((n^(n>>16))&65535u)/65535f;
            }
        }

        static float Noise(int x,int y,int step)
        {
            int i = x/step, j = y/step;
            float t = (x%step)/(float)step;
            return Lerp(Lerp(Sample(i,j),Sample(i+1,j),t),Lerp(Sample(i,j+1),Sample(i+1,j+1),t),
                (y%step)/(float)step);
        }

        static Color32 Meadow(float patches,int shade)
        {
            int color = patches switch
            {
                < .31f => 0x46745a, < .43f => 0x517c55, < .55f => 0x608352,
                < .62f => 0x6c874b, < .66f => 0x7e814d, < .71f => 0x91794f, _ => 0xa5815c
            };
            return Tint(color,shade);
        }

        static Color32 Masonry(int x,int y,float patches,int shade)
        {
            int row = y/11, offset = x+(row%2)*10;
            int i = offset%21, j = y%11;
            bool joint = i==0 || j==0 || Min(i,21-i)+Min(j,11-j)<3;
            if (patches > (joint ? .51f : .685f)) return Tint(0x70784d,shade);
            if (joint) return Tint(0x595760,shade);
            int light = RoundToInt(24*Sample(offset/21,row))-12;
            int bevel = i==1 || j==10 ? 13 : i==20 || j==1 ? -14 : 0;
            return Tint(0x85848a,shade/2+light+bevel);
        }

        static void Scatter(Color32[] pixels,System.Random random)
        {
            for (int n=0;n<1700;n++)
            {
                int at = random.Next(3,Size-3)*Size + random.Next(3,Size-3);
                var leaf = pixels[at];
                if (leaf.r>leaf.g) continue;
                pixels[at] = Tint(0x41633e,0);
                pixels[at+Size] = Tint(0x9dae55,random.Next(-20,12));
                pixels[at+Size+1] = Tint(0x779348,0);
                if (n%3==0) pixels[at+2*Size-1] = Tint(0x829e4a,0);
            }

            for (int n=0;n<105;n++)
            {
                int at = random.Next(8,Size-8)*Size + random.Next(8,Size-8);
                int radius = random.Next(2,5), shade = random.Next(-8,9);
                // Draw from top to bottom so the offset shadow never paints
                // over the sunlit facets in the preceding row.
                for (int y=radius;y>=-radius;y--)
                for (int x=-radius;x<=radius;x++)
                {
                    if (Abs(y)*3>radius*2 || Abs(x)+Abs(y)>radius+1) continue;
                    int p = at+y*Size+x;
                    pixels[p-Size+1] = Tint(0x364c39,shade);
                    int facet = y*2-x>radius ? 0xaaa593 : x-y>radius/2 ? 0x595563 : 0x827c7d;
                    pixels[p] = Tint(facet,shade);
                }
                if (n%2==0) pixels[at+radius+2] = Tint(0x999282,shade);
            }
        }

        static void Bridges(Color32[] pixels)
        {
            // Four 4 m decks from 11.6 to 15.6 m, matching the authored spans.
            int mid = Size/2;
            for (int along=139;along<187;along++)
            for (int side=-24;side<24;side++)
            {
                int plank = (along-139)/6;
                int edge = (along-139)%6;
                int shade = RoundToInt(18*Sample(plank,3)+8*Sample((side+24)/5,along))-13;
                int color = edge==0 ? 0x624737 : edge==5 ? 0xd79c62 : 0xb77a4e;
                if (edge==3 && (side==-21 || side==20)) color = 0x534745;
                var tint = Tint(color,shade);
                pixels[(mid+along)*Size+mid+side] = pixels[(mid-1-along)*Size+mid+side] = tint;
                pixels[(mid+side)*Size+mid+along] = pixels[(mid+side)*Size+mid-1-along] = tint;
            }
        }
    }
}
