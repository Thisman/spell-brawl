using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using static SpellBrawl.Editor.VisualPrefabBuilder;

namespace SpellBrawl.Editor
{
    internal sealed class ArenaBuilder
    {
        readonly List<MeshRenderer> animated = new();
        readonly List<ArenaView.Blocker> blockers = new();
        ArenaView arena;
        string folder;
        int wallIndex;

        static Color Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        public void Bake(string map)
        {
            string name = char.ToUpperInvariant(map[0])+map.Substring(1);
            folder = "Environment/"+name+"/";
            arena = RootObject(name).AddComponent<ArenaView>();
            arena.background = Hex(0x182f32);
            arena.islands = new ArenaView.Islands();

            using var shared = Open("shared");
            using var file = Open(map);
            // Skip the old heraldic floor in the binary map.
            file.BaseStream.Seek(file.ReadInt32(),SeekOrigin.Current);
            var grass = ImportImage(folder+"Grass",TerrainPainting.Generate(map));
            var fire = Texture(file, "Lava");
            var panorama = Texture(file, "Panorama");

            var plane = SaveMesh(Geometry(shared),"Environment/Common/Ground");
            Material Ground(float variant)
            {
                var mat = Surface("Ground");
                mat.SetTexture("_Grass", grass);
                mat.SetTexture("_Fire", fire);
                mat.SetFloat("_Map", variant);
                return mat;
            }
            Place("Ground", plane, Ground(map == "arena" ? 0 : map == "ruins" ? 1 : 2));
            if (map == "isles") Place("Mist", plane, Ground(3)).localPosition = Vector3.down * 6;

            var mountains = Surface("Skyline");
            mountains.SetVector("_Mist", Hex(map == "arena" ? 0x5495a6 : map == "isles" ? 0x8cabc5 : 0x829caa).linear);
            arena.skyline = Place("Distant islands", Geometry(shared), mountains);
            AlpineLandscape.Attach(arena.skyline);
            var background = Surface("Panorama");
            background.SetTexture("_Sky", panorama);
            arena.sky = Place("Sky", Geometry(shared), background);
            arena.sky.localScale = Vector3.one * 10;

            var garden = Surface("Foliage");
            Place("Meadow", Geometry(file), garden);
            var flowers = Surface("Foliage");
            flowers.SetFloat("_Type", 1);
            Place("Wildflowers", Geometry(file, true), flowers);
            if (map != "isles")
            {
                var sparks = Surface("Foliage");
                sparks.SetTexture("_Sheet", EffectSheet());
                sparks.SetFloat("_Type", 2);
                sparks.SetFloat("_Depth", 0);
                sparks.SetFloat("_Dest", (float)BlendMode.One);
                sparks.renderQueue = 3000;
                Place("Embers", Geometry(shared, true, true), sparks);
            }
            if (map != "arena")
            {
                var tile = Texture(file, "Tiles");
                Material Props()
                {
                    var mat = Surface("Props");
                    mat.SetTexture("_Tile", tile);
                    mat.SetVector("_FogColor", Hex(0xb2b9cd));
                    return mat;
                }

                if (map == "isles") BuildIslands(file, Props());
                else
                {
                    int count = file.ReadInt32();
                    for (int i = 0; i < count; i++)
                    {
                        var mat = Props();
                        var part = Place("Masonry", Geometry(file), mat);
                        part.localPosition = ReadVector(file);
                        part.localRotation = Quaternion.Euler(0, file.ReadSingle() * Mathf.Rad2Deg, 0);
                        var wall = new ArenaView.Blocker {
                            wall = part.GetComponent<MeshRenderer>(), box = ReadBox(file),
                            stones = new Bounds[file.ReadInt32()]
                        };
                        for (int j = 0; j < wall.stones.Length; j++) wall.stones[j] = ReadBox(file);
                        blockers.Add(wall);
                    }
                }
            }
            arena.blockers = blockers.ToArray();
            arena.movingSurfaces = animated.ToArray();
            SavePrefab(arena.gameObject, Prefabs+"Environment/"+name);
        }

        static Bounds ReadBox(BinaryReader file)
        {
            var bounds = new Bounds();
            bounds.SetMinMax(ReadVector(file), ReadVector(file));
            return bounds;
        }

        void BuildIslands(BinaryReader file, Material mat)
        {
            Transform[] Radial(string name, Mesh mesh)
            {
                var parts = new Transform[4];
                for (int i = 0; i < parts.Length; i++)
                {
                    parts[i] = Place(name, mesh, mat);
                    parts[i].localRotation = Quaternion.Euler(0, -90*i, 0);
                }
                return parts;
            }
            var islands = arena.islands;
            islands.hub = Place("Hub",Geometry(file),mat);
            islands.coasts = Radial("Bank",Geometry(file));
            islands.shores = Radial("Shore",Geometry(file));
            islands.spans = Radial("Bridge",Geometry(file));
            foreach (var span in islands.spans)
                span.localPosition = span.localRotation * Vector3.right * 11.6f;
            islands.groups = new ArenaView.Islands.ShoreGroup[file.ReadInt32()];
            for (int i = 0; i < islands.groups.Length; i++)
                islands.groups[i] = new ArenaView.Islands.ShoreGroup {
                    radius = file.ReadSingle(), count = file.ReadInt32()
                };
        }

        static BinaryReader Open(string name)
        {
            var file = new BinaryReader(File.OpenRead(Sources+name+".bytes"));
            if (file.ReadInt32() != 0x31414253) throw new InvalidDataException("Invalid arena resource header.");
            return file;
        }

        static Material Surface(string name) => new Material(Resources.Load<Shader>("BrawlArena/"+name));

        Texture2D Texture(BinaryReader file, string name) =>
            ImportImage(folder+name, file.ReadBytes(file.ReadInt32()));

        Transform Place(string name, Mesh mesh, Material material)
        {
            string id = name == "Masonry" ? name + ++wallIndex : name;
            var go = new GameObject(name);
            go.transform.SetParent(arena.transform,false);
            string meshName = name is "Ground" or "Distant islands" or "Sky" or "Embers"
                ? "Environment/Common/"+id : folder+id;
            go.AddComponent<MeshFilter>().sharedMesh = SaveMesh(mesh, meshName);
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = SaveMaterial(material, folder+id);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            if (renderer.sharedMaterial.HasProperty("_Radius")) animated.Add(renderer);
            return go.transform;
        }

        static Vector3 ReadVector(BinaryReader file) => new Vector3(file.ReadSingle(),file.ReadSingle(),file.ReadSingle());

        Mesh Geometry(BinaryReader file, bool billboards = false, bool seeds = false)
        {
            int count = file.ReadInt32(), indexed = file.ReadInt32();
            bool colors = file.ReadInt32() != 0, uvs = file.ReadInt32() != 0;
            int n = count*(billboards ? 4 : 1);
            var pos = new Vector3[n];
            var rgb = colors ? new Color[n] : null;
            var uv = uvs || billboards ? new Vector2[n] : null;
            int[] tris = new int[billboards ? 6*count : indexed>0 ? indexed : n];
            for (int i = 0; i < count; i++)
            {
                var p = ReadVector(file);
                var c = colors ? new Color(file.ReadSingle(), file.ReadSingle(), file.ReadSingle()) : Color.white;
                if (billboards)
                {
                    // Expand point sprites in the vertex shader on all platforms.
                    // Ember positions store random parameters, not world coordinates.
                    if (seeds) p.z = -p.z;
                    int first = 4*i;
                    for (int j = 0; j < 4; j++)
                    {
                        pos[first+j] = p;
                        if (colors) rgb[first+j] = c;
                        uv[first+j] = new Vector2(j%2,j/2);
                    }
                    int t = i*6;
                    tris[t] = first; tris[t+1] = first+1; tris[t+2] = first+2;
                    tris[t+3] = first+2; tris[t+4] = first+1; tris[t+5] = first+3;
                }
                else
                {
                    pos[i] = p;
                    if (colors) rgb[i] = c;
                    if (uvs) uv[i] = new Vector2(file.ReadSingle(),file.ReadSingle());
                }
            }
            if (!billboards)
                for (int i = 0; i < tris.Length; i++) tris[i] = indexed>0 ? file.ReadUInt16() : i;
            var mesh = new Mesh {vertices = pos, triangles = tris};
            if (colors) mesh.colors = rgb;
            if (uv != null) mesh.uv = uv;
            if (seeds) mesh.bounds = new Bounds(Vector3.zero,Vector3.one*64);
            return mesh;
        }

    }
}
