using UnityEngine;

namespace SpellBrawl
{
    // One point-sampled palette sheet. Each piece moves independently in the
    // character's local screen plane, including the two halves of the sword.
    internal static class StatusSprites
    {
        internal enum Piece { Briar, Bind, Leaf, Snow, Flake, Glint,
            Silence, Hilt, Blade, Pull, Ember }
        internal const int Columns = 4, Rows = 3, Width = LocalUi.CardSize, Height = LocalUi.CardSize;

        internal static Texture2D Create()
        {
            const int stride = Width*Columns;
            var pixels = new Color32[stride*Height*Rows];
            void Stamp(Piece piece, string palette, params string[] rows)
            {
                string[] inks = palette.Split(' ');
                var colors = new Color32[inks.Length];
                for (int i=0; i<inks.Length; ++i)
                {
                    ColorUtility.TryParseHtmlString("#"+inks[i],out var ink);
                    colors[i] = ink;
                }
                int width = 0;
                foreach (var row in rows) width = Mathf.Max(width,row.Length);
                int x = (int)piece%Columns*Width+(Width-width)/2;
                int y = (int)piece/Columns*Height+(Height+rows.Length)/2-1;
                // The first swatch outlines the silhouette, including cut-outs.
                for (int j=0; j<rows.Length; ++j)
                    for (int i=0; i<rows[j].Length; ++i)
                    {
                        char c = rows[j][i];
                        if (c == '.') continue;
                        int k = (y-j)*stride+x+i;
                        pixels[k] = colors[c-'0'];
                        void Edge(int n) { if (pixels[n].a==0) pixels[n]=colors[0]; }
                        Edge(k-1); Edge(k+1); Edge(k-stride); Edge(k+stride);
                    }
            }

            const string bark = "331c37 693336 9c4a2d d37d37 f7c45c 365730 6ea634 b0dc36 ecff78";
            Stamp(Piece.Briar,bark,
                "...........32",
                "..........343",
                ".........3431",
                ".......34321",
                "......34221..12",
                ".....343221.132",
                "32..3431221123",
                "342.342112233",
                ".34243211221",
                "..342322111",
                "...2343211",
                "....2433221",
                "....13223221..32",
                "...133221232213",
                "...23221112323",
                "..243212111231",
                "..3321232211211",
                ".242113432111321",
                "342..2321321..132",
                "2...32...111");
            Stamp(Piece.Bind,bark,
                "......443.............................43",
                "......134433......................344321",
                "........123443..................343321",
                "........112234433............3442321",
                "..........1112233443.....334433121",
                "......32....11122333444344332111.....34",
                "....342....3344443333223322211......343",
                "...342..344322223443332211113443...342",
                "..34233432112111222334443321123344321",
                ".343432111.....11111222333444321123221",
                "343221................11112332111..1232",
                "21........................111111.....12");
            Stamp(Piece.Leaf,bark,
                "......788",
                "...778877",
                "..7887766",
                ".77877665",
                "67877665",
                "6776665",
                "665555",
                "55");
            const string ice = "264579 366bba 4799dc 66c4f4 93e6ff c4f7ff efffff ffffff";
            Stamp(Piece.Snow,ice,
                ".............................666666",
                "...........................6777777766",
                "........66666.............677776667765",
                "......667777766.....666666776666666665",
                ".....6777666677666667777776666555556544",
                "....67766666666677777666666655544445544666",
                "....666665556666666665555566544333345567776",
                "..66765554445666555554444455543323445666665",
                ".677665443334455444433334444333234566655554",
                ".66665543332334433333322333332234555544332",
                "655544433222233322212332222233334443333221",
                "5444333222111222211112222222333322222211",
                ".3222211111112112222222111112221111111",
                "....11111111111111111111111111111");
            Stamp(Piece.Flake,ice,
                "....6","..6.7.6","...676",".6..7..6","467777764",".6..7..6","...676","..6.7.6","....6");
            Stamp(Piece.Glint,"a5faff ffffff","..1","..1","11111","..1","..1");
            // Use the very same bell as the spell card, with no extra draw call.
            var cards = Resources.Load<TextAsset>("CardArt").GetData<Color32>();
            var origin = LocalUi.CardOrigin("mute");
            int offset = (int)Piece.Silence/Columns*Height*stride + (int)Piece.Silence%Columns*Width;
            for (int y=0; y<Height; ++y)
                for (int x=0; x<Width; ++x)
                    pixels[offset+y*stride+x] = cards[(origin.y+y)*LocalUi.CardSheet+origin.x+x];
            const string steel = "481a3c 8c2345 db3654 ff6541 ffa535 fff276 716789 9daaca bde6ec ffffff";
            Stamp(Piece.Hilt,steel,
                "......98","......987.7","..45..98777","..44..98776...4","..344.88776..54",
                "...345555554543","....3443234443",".....33252333",".......323",".......313",".......212",".......312","......34443",".......343");
            Stamp(Piece.Blade,steel,
                "....9","...987","..99877","..98876","..98876","..98776","..98776","..98776","..987.6","..98","..9");
            Stamp(Piece.Pull,"242053 4632a7 3464c6 23b3eb 56f4ff c5fffa ffffff",
                "...........44",
                "...........464",
                "............4644",
                ".............46644",
                "..............466544",
                ".....44444444446666544",
                ".....466666666666666654",
                ".....45666666666666654",
                ".....344444444456654",
                "..............4564",
                ".............4544",
                "............454",
                "...........454",
                "...........44");
            Stamp(Piece.Ember,"a32b3c ff6732 ffd343 fff597",".2","23","12","1");
            var sheet = new Texture2D(stride,Height*Rows,TextureFormat.RGBA32,false)
            {
                name="Mage effects", filterMode=FilterMode.Point, wrapMode=TextureWrapMode.Clamp
            };
            sheet.SetPixels32(pixels);
            sheet.Apply(false,true);
            return sheet;
        }
    }
}
