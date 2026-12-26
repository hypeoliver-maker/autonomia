using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The realistic block textures (64 x 64 per block, Oliver's choice of 22 Dec 2026): ready-made pictures in Resources/Blocks,
    /// painted by Tools/BlockTextures/paint.js. Each picture is a sheet of several blocks that repeats without a seam.
    /// An ore is a see-through picture laid over the stone it sits in, so the rock runs on around it.
    /// BlockAtlas.Create puts them in the atlas in place of its own 32 px paintings. A tile whose picture is missing keeps
    /// the painted one.
    /// </summary>
    public static class BlockSheets
    {
        /// <summary>Pixels per block side in the pictures.</summary>
        public const int Px = 64;

        // tile, picture, what lies over it
        static readonly (int tile, string file, string over)[] List =
        {
            (0, "grass", null), (1, "grassside", null), (2, "dirt", null), (3, "stone", null), (18, "softstone", null), (19, "hardstone", null),
            (4, "water", null), (20, "log", null), (21, "logtop", null), (38, "rubberlog", null), (33, "planks", null), (BlockInfo.PineLogTile, "pinelog", null), (BlockInfo.PineLogTopTile, "pinelogtop", null),
            (22, "leaves", null), (23, "leaveslight", null), (24, "needles", null), (BlockInfo.RubberLeavesTile, "rubberleaves", null), (BlockInfo.BerryBushTile, "berrybush", null),
            (50, "stone", "oilstone"),
            // tier 1 ores in soft stone, the rest in regular stone (see BlockAtlas.Painter.SoftHosted)
            (8, "softstone", "coal"), (9, "softstone", "iron"), (10, "softstone", "copper"), (11, "softstone", "tin"),
            (15, "softstone", "cobaltine"), (BlockInfo.RubyOreTile, "softstone", "ruby"),
            (12, "stone", "zinc"), (13, "stone", "nickel"), (14, "stone", "gold"), (16, "hardstone", "uranium"),
            (BlockInfo.Tier2TileStart, "stone", "coal"), (BlockInfo.Tier2TileStart + 1, "stone", "iron"), (BlockInfo.Tier2TileStart + 2, "stone", "copper"),
            (BlockInfo.Tier2TileStart + 3, "stone", "tin"), (BlockInfo.Tier2TileStart + 4, "stone", "ruby"),
            (BlockInfo.BauxiteTile, "stone", "bauxite"), (BlockInfo.SapphireTile, "stone", "sapphire"),
            (BlockInfo.TitaniumTile, "hardstone", "titanium"), (BlockInfo.DiamondTile, "hardstone", "diamond"),
            // the goblin fortress and the dwarf kingdom (Kingdom/)
            (BlockInfo.KingdomTile, "fortstone", null), (BlockInfo.KingdomTile + 1, "fortplate", null), (BlockInfo.KingdomTile + 2, "fortbanner", null), (BlockInfo.KingdomTile + 3, "dwarfstone", null),
            (BlockInfo.KingdomTile + 4, "dwarfrune", null), (BlockInfo.KingdomTile + 5, "dwarfcracked", null), (BlockInfo.KingdomTile + 6, "dwarflamp", null), (BlockInfo.KingdomTile + 7, "totem", null),
            (BlockInfo.KingdomTile + 8, "fortbone", null), (BlockInfo.KingdomTile + 9, "fortspike", null),
            // the deep dark (DeepDark/)
            (BlockInfo.DeepTile, "stone", "lithium"), (BlockInfo.DeepTile + 1, "hardstone", "silver"), (BlockInfo.DeepTile + 2, "hardstone", "tungsten"),
            (BlockInfo.DeepTile + 3, "moonrock", "platinum"), (BlockInfo.DeepTile + 4, "moonrock", "lunite"), (BlockInfo.DeepTile + 5, "moonrock", "helium"), (BlockInfo.DeepTile + 6, "meteor", "iridium"),
            (BlockInfo.DeepTile + 7, "junglemoss", null), (BlockInfo.DeepTile + 8, "junglelog", null), (BlockInfo.DeepTile + 9, "junglelogtop", null), (BlockInfo.DeepTile + 10, "jungleleaves", null), (BlockInfo.DeepTile + 11, "junglefern", null),
            (BlockInfo.MoonTileStart + 1, "moonrock", null),
        };

        /// <summary>A square picture, lower left origin.</summary>
        sealed class Picture
        {
            public int W;
            public Color32[] Pixels;
            public Color32 At(int x, int y) => Pixels[(y & (W - 1)) * W + (x & (W - 1))];
        }

        // One block of every tile at 32 px, for the icons, the dropped items and the small models. Kept, so only the first
        // atlas has to read the pictures again.
        static Dictionary<int, Color32[]> small;
        static Dictionary<string, Picture> pictures;    // only while an atlas is being made

        static Color32 Over(Color32 a, Color32 b)
        {
            int t = b.a, s = 255 - t;
            return t == 0 ? a : new Color32((byte)((a.r * s + b.r * t + 127) / 255), (byte)((a.g * s + b.g * t + 127) / 255), (byte)((a.b * s + b.b * t + 127) / 255), 255);
        }

        static Color32 Mean(Color32 a, Color32 b, Color32 c, Color32 d) => new Color32(
            (byte)((a.r + b.r + c.r + d.r + 2) >> 2), (byte)((a.g + b.g + c.g + d.g + 2) >> 2), (byte)((a.b + b.b + c.b + d.b + 2) >> 2), 255);

        static Dictionary<string, Picture> Read()
        {
            var all = new Dictionary<string, Picture>();
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            foreach (var asset in Resources.LoadAll<TextAsset>("Blocks"))
            {
                if (tex.LoadImage(asset.bytes) && tex.width == tex.height && Mathf.IsPowerOfTwo(tex.width) && tex.width >= Px)
                    all[asset.name] = new Picture { W = tex.width, Pixels = tex.GetPixels32() };
                else Debug.LogError("[BlockSheets] unusable picture: " + asset.name);
                Resources.UnloadAsset(asset);
            }
            if (Application.isPlaying) Object.Destroy(tex); else Object.DestroyImmediate(tex);
            return all;
        }

        static bool Find(Dictionary<string, Picture> all, (int tile, string file, string over) e, out Picture under, out Picture over)
        {
            over = null;
            return all.TryGetValue(e.file, out under) && (e.over == null || all.TryGetValue(e.over, out over));
        }

        /// <summary>True if this tile comes from a picture, so nothing needs to be painted for it.</summary>
        public static bool Has(int tile)
        {
            if (small == null) Shrink(pictures = Read());
            return small.ContainsKey(tile);
        }

        /// <summary>The atlas is done: let the large pictures go.</summary>
        public static void Close() => pictures = null;

        static void Shrink(Dictionary<string, Picture> all)
        {
            const int n = BlockAtlas.Size;
            small = new Dictionary<int, Color32[]>();
            foreach (var e in List)
            {
                if (!Find(all, e, out var under, out var over)) continue;
                if (BlockAtlas.Terrain[e.tile].Span != 0)   // where the 3D lumps and bark go (BlockRelief.cs)
                {
                    if (over != null && e.over != "oilstone") BlockRelief.LearnOre(e.tile, over.Pixels, over.W);
                    else if (e.tile == 20 || e.tile == 38 || e.tile == BlockInfo.PineLogTile || e.tile == BlockInfo.DeepTile + 8) BlockRelief.LearnBark(e.tile, under.Pixels, under.W);
                }
                var px = new Color32[n * n];
                Color32 P(int x, int y) => over == null ? under.At(x, y) : Over(under.At(x, y), over.At(x, y));
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                        px[y * n + x] = Mean(P(2 * x, 2 * y), P(2 * x + 1, 2 * y), P(2 * x, 2 * y + 1), P(2 * x + 1, 2 * y + 1));
                small[e.tile] = px;
            }
        }

        /// <summary>The small tiles into row zero of a 32 px atlas.</summary>
        public static void PaintSmall(Color32[] pixels, int rows)
        {
            const int n = BlockAtlas.Size;
            Has(0);
            int stride = BlockInfo.TileCount * n;
            foreach (var kv in small)
            {
                BlockAtlas.Spot(kv.Key, rows, out int column, out int row);
                for (int y = 0; y < n; y++) System.Array.Copy(kv.Value, y * n, pixels, (row * n + y) * stride + column * n, n);
            }
            if (!small.TryGetValue(2, out var soil)) return;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    var c = soil[y * n + x];
                    pixels[y * stride + BlockInfo.SoilTile * n + x] = Damp(c);
                    pixels[y * stride + (BlockInfo.SoilTile + 1) * n + x] = y >= FarmArt.SoilEdge(x) ? Damp(c) : c;
                }
        }

        // Tilled soil is the same earth as the dirt under it, turned over: damp and dark on top and along the upper edge of its sides.
        static Color32 Damp(Color32 c) => new Color32((byte)(c.r * 74 / 100), (byte)(c.g * 70 / 100), (byte)(c.b * 70 / 100), 255);

        /// <summary>Every sheet into the detailed atlas, with one block of it in row zero. size: pixels per block, Px or half of it.</summary>
        public static void PaintFull(Unity.Collections.NativeArray<Color32> atlas, int stride, int size)
        {
            var all = pictures ?? (pictures = Read());
            var line = new Color32[16 * size];
            int k = Px / size;
            Color32 Pick(Picture under, Picture over, int x, int y)
            {
                Color32 P(int px, int py) => over == null ? under.At(px, py) : Over(under.At(px, py), over.At(px, py));
                return k == 1 ? P(x, y) : Mean(P(2 * x, 2 * y), P(2 * x + 1, 2 * y), P(2 * x, 2 * y + 1), P(2 * x + 1, 2 * y + 1));
            }
            foreach (var e in List)
            {
                if (!Find(all, e, out var under, out var over)) continue;
                var sheet = BlockAtlas.Terrain[e.tile];
                BlockAtlas.Spot(e.tile, BlockAtlas.Rows, out int ownColumn, out int ownRow);
                for (int part = 0; part < 2; part++)
                {
                    int span = part == 0 ? 1 : sheet.Span, column = part == 0 ? ownColumn : sheet.X, row = part == 0 ? ownRow : sheet.Y;
                    for (int y = 0; y < span * size; y++)
                    {
                        for (int x = 0; x < span * size; x++) line[x] = Pick(under, over, x, y);
                        Unity.Collections.NativeArray<Color32>.Copy(line, 0, atlas, (row * size + y) * stride + column * size, span * size);
                    }
                }
            }
            if (!all.TryGetValue("dirt", out var soil)) return;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var c = Pick(soil, null, x, y);
                    atlas[y * stride + BlockInfo.SoilTile * size + x] = Damp(c);
                    atlas[y * stride + (BlockInfo.SoilTile + 1) * size + x] = y >= FarmArt.SoilEdge(x * BlockAtlas.Size / size) * size / BlockAtlas.Size ? Damp(c) : c;
                }
        }
    }
}
