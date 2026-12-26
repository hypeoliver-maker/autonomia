using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Builds the block texture atlas at runtime. Nature (grass, dirt, sand, trees, water) looks natural;
    /// stone is a duller grey, and machines and man-made blocks are worn, gritty industrial steel.
    /// </summary>
    public static class BlockAtlas
    {
        const int Tile = 16;

        // ---- Industrial look: worn steel, grime, rust, hazard stripes (machines and man-made blocks). ----
        static readonly Color SteelDark = new Color(0.095f, 0.115f, 0.14f);
        static readonly Color Steel = new Color(0.29f, 0.34f, 0.37f);
        static readonly Color SteelLight = new Color(0.59f, 0.64f, 0.65f);
        static readonly Color Copper = new Color(0.71f, 0.40f, 0.24f);

        /// <summary>Repeatable 0..1 noise for one pixel of one tile.</summary>
        internal static float Hash(int x, int y, int salt)
        {
            uint h = (uint)(x * 73856093) ^ (uint)(y * 19349663) ^ (uint)(salt * 83492791);
            h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
            return (h & 0xFFFF) / 65535f;
        }

        // Wires and transparent pipe windows retain their original 16 px UVs.
        static Color CableColor(int tile, int x, int y, out float spread)
        {
            spread = 0.06f;
            switch (tile)
            {
                // Wires are thin cables (see ChunkMesher.AddWire). Their sides read this tile with x running
                // along the cable and y across it, so the pattern repeats every 4 or 8 pixels and joins up from
                // block to block. The cut end of a cable reads a small square at the bottom of the tile.
                case 30: // bare copper wire, 4 px thick (rows 6..9): twisted strands, a little green patina
                    spread = 0.03f;
                    if (y <= 3 && x >= 6 && x <= 9) // cut end: strand ends
                        return ((x + y) % 2 == 0) ? Copper * 1.3f : Copper * 0.7f;
                    {
                        int r = Mathf.Clamp(y - 6, 0, 3);
                        int twist = (x + r) % 4;
                        Color c = twist == 0 ? Copper * 0.55f : twist == 1 ? Copper * 1.35f : Copper;
                        if (r == 0 || r == 3) c *= 0.8f;
                        if (Hash(x, r, tile) > 0.93f) c = Color.Lerp(c, new Color(0.27f, 0.48f, 0.40f), 0.7f);
                        return c;
                    }
                case 31: // insulated wire, 6 px thick (rows 5..10): black rubber wrapped round in a spiral,
                         // an orange binding ring every 8 px, darker edges so it reads round
                    spread = 0.03f;
                    {
                        var rubber = new Color(0.085f, 0.085f, 0.095f);
                        var rim = new Color(0.035f, 0.035f, 0.04f);
                        if (y <= 5 && x >= 5 && x <= 10) // cut end: copper core in the rubber
                        {
                            int dx = x - 5;
                            if (y == 5 || y == 0 || dx == 0 || dx == 5) return rim;
                            if ((dx == 2 || dx == 3) && (y == 2 || y == 3)) return (dx + y) % 2 == 0 ? Copper * 1.3f : Copper;
                            return rubber * 0.7f;
                        }
                        int r = Mathf.Clamp(y - 5, 0, 5);
                        if (r == 0 || r == 5) return rim;
                        if (x % 8 == 3) return r == 1 || r == 4 ? new Color(0.62f, 0.33f, 0.12f) : new Color(0.86f, 0.50f, 0.18f);
                        float lift = r == 2 || r == 3 ? 1.2f : 0.9f;        // a soft highlight down the middle
                        int wrap = (x + r) % 4;                             // diagonal turns of the wrapped tape:
                        float seam = wrap == 0 ? 0.35f : wrap == 1 ? 2.3f : wrap == 2 ? 1.55f : 1.1f;  // gap, lit edge, falling off
                        return rubber * lift * seam;
                    }
                default: // Iron pipe windows. The transparent chunk pass reads the pane opacity.
                    int edge = Mathf.Min(Mathf.Min(x, 15 - x), Mathf.Min(y, 15 - y));
                    if (edge == 0) return SteelDark;
                    if (edge == 1) return (x + y) % 5 == 0 ? SteelLight : Steel;
                    if (x + y == 13 && x < 8) return new Color(0.76f, 0.9f, 0.93f, 0.28f);
                    return new Color(0.40f, 0.60f, 0.66f, 0.035f);   // an open frame: you see straight through the pipe
            }
        }

        // Legacy swatches for small models and liquid effects.
        static Color GameplayColor(int tile, int x, int y, out float spread)
        {
            spread = 0.10f;
            switch (tile)
            {
                case 48: // crude oil: near black with a faint oily rainbow sheen
                    spread = 0.05f;
                    {
                        float sheen = Mathf.Sin((x + y * 0.6f) * 0.7f) * 0.5f + 0.5f;
                        var dark = new Color(0.035f, 0.032f, 0.04f);
                        if (Hash(x, y, 48) > 0.93f) return new Color(0.16f, 0.12f, 0.20f);
                        return Color.Lerp(dark, new Color(0.10f, 0.08f, 0.13f), sheen * 0.6f);
                    }
                case 49: // fire: yellow at the bottom, orange flames thinning upwards
                    spread = 0.08f;
                    {
                        float flame = (1f - y / 16f) * (0.75f + 0.25f * Mathf.Sin(x * 1.7f + y * 0.9f));
                        if (flame < 0.25f) return new Color(0.55f, 0.12f, 0.03f);
                        return Color.Lerp(new Color(1.00f, 0.38f, 0.06f), new Color(1.00f, 0.92f, 0.45f), Mathf.Clamp01((flame - 0.25f) * 1.6f));
                    }
                case 50: // oil-stained stone: grey stone with black streaks running down
                    spread = 0.12f;
                    if ((x * 5 + 3) % 7 < 2 && Hash(x, y / 3, 50) > 0.35f) return new Color(0.06f, 0.055f, 0.06f);
                    return Hash(x / 2, y / 2, 51) > 0.8f ? new Color(0.30f, 0.30f, 0.30f) : new Color(0.40f, 0.42f, 0.43f);
                case 39: // flint: dark glassy grey-black
                    spread = 0.30f;
                    return (x + y) % 5 == 0 ? new Color(0.45f, 0.45f, 0.50f) : new Color(0.16f, 0.16f, 0.19f);
                case 43: // tree tap: light wood spout with a dark sap drop
                    spread = 0.10f;
                    // four 8 x 8 swatches the 3D tap model samples: copper spout (top left), gray bucket (top right), dark rim (bottom left), sap (bottom right)
                    if (y >= 8) return x < 8 ? (((x + y) & 3) == 0 ? new Color(0.82f, 0.36f, 0.22f) : new Color(0.70f, 0.27f, 0.16f)) : (((x * 3 + y) % 7) == 0 ? new Color(0.70f, 0.72f, 0.74f) : new Color(0.55f, 0.58f, 0.61f));
                    return x < 8 ? new Color(0.17f, 0.17f, 0.19f) : (((x + y) & 1) == 0 ? new Color(0.78f, 0.55f, 0.20f) : new Color(0.70f, 0.47f, 0.15f));
                default: // 40 iron pebble: rusty brown with orange specks
                    spread = 0.25f;
                    return (x * 7 + y * 3) % 6 == 0 ? new Color(0.85f, 0.45f, 0.20f) : new Color(0.45f, 0.30f, 0.24f);
            }
        }

        // Coordinates start at the lower left, like the chunk UVs. Strokes wrap over
        // all four edges so larger marks can continue across adjacent blocks.
        internal const int Size = 32;
        /// <summary>The world's atlas holds 64 px per block: the realistic pictures (BlockSheets) at full size, everything painted here doubled.</summary>
        internal const int Fine = BlockSheets.Px;
        static Color Ink(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        static Color Shade(Color c, float value) => new Color(c.r * value, c.g * value, c.b * value, c.a);

        // Coal, iron, copper, tin, zinc, nickel, gold, cobaltine and uranium.
        static readonly int[] Minerals =
        {
            0x34383b, 0xbb8b76, 0xdc773a, 0xc4c7bd, 0x68a1ac,
            0x8eab84, 0xe7af41, 0x497dcc, 0x96bf54
        };

        // Row zero stays in the original order for models, liquids and icon generation.
        // Each entry below spans a periodic square, in blocks.
        public readonly struct Sheet
        {
            public readonly int X, Y, Span;
            public Sheet(int x, int y, int span) { X = x; Y = y; Span = span; }
        }

        public const int Rows = HomeArt.FirstRow + HomeArt.AtlasRows + 1;   // the two before the last hold the pictures of the building pieces (Home/HomeArt.cs)
        /// <summary>The row of the tiles from BlockInfo.MoreTiles on: the last one, in the world's atlas and in the small one (which has two).</summary>
        public const int MoreRow = Rows - 1, PlainRows = 2;

        /// <summary>Where a tile's first pixel is in an atlas of this many rows, in blocks.</summary>
        internal static void Spot(int tile, int rows, out int column, out int row) { column = tile % BlockInfo.TileCount; row = tile < BlockInfo.TileCount ? 0 : rows - 1; }

        /// <summary>A place in the world's atlas: u as tile / TileCount (over 1 for the tiles of the last row), v in rows.</summary>
        internal static Vector2 Place(Vector2 uv) => uv.x > 1f ? new Vector2(uv.x - 1f, (uv.y + MoreRow) / Rows) : new Vector2(uv.x, uv.y / Rows);
        /// <summary>The same in the small atlas of icons and drops, v from 0 to 1 within the tile.</summary>
        internal static Vector2 PlainPlace(Vector2 uv) => uv.x > 1f ? new Vector2(uv.x - 1f, (uv.y + PlainRows - 1) / PlainRows) : new Vector2(uv.x, uv.y / PlainRows);

        public static readonly Sheet[] Terrain = Layout();

        static Sheet[] Layout()
        {
            var sheets = new Sheet[BlockInfo.AllTiles];
            sheets[0] = new Sheet(0, 1, 16); // grass
            sheets[3] = new Sheet(16, 1, 16); // stone
            // Two rows of eight smaller sheets. The grass banks and dirt share a soil field.
            int[] tiles = { 1, 2, 5, 6, 7, 18, 19, 50, 22, 23, 24,
                BlockInfo.StoneTileStart, BlockInfo.StoneTileStart + 6, BlockInfo.StoneTileStart + 7,
                BlockInfo.BiomeTileStart, BlockInfo.BiomeTileStart + 1 };
            for (int i = 0; i < tiles.Length; i++)
                sheets[tiles[i]] = new Sheet(32 + (i % 8) * 8, 1 + (i / 8) * 8, 8);
            // Water, wood and the ores (each ore on its own piece of the rock around it), in two rows of eleven.
            int t2 = BlockInfo.Tier2TileStart;
            int[] more = { 4, 20, 38, 33, 8, 9, 10, 11, 15, BlockInfo.RubyOreTile, 12,
                13, 14, 16, t2, t2 + 1, t2 + 2, t2 + 3, t2 + 4, BlockInfo.BauxiteTile, BlockInfo.SapphireTile, 21 };
            for (int i = 0; i < more.Length; i++)
                sheets[more[i]] = new Sheet(96 + (i % 11) * 8, 1 + (i / 11) * 8, more[i] == 21 ? 4 : 8);
            // pine logs sit in the room the log ends leave free
            sheets[BlockInfo.PineLogTile] = new Sheet(180, 9, 4);
            sheets[BlockInfo.PineLogTopTile] = new Sheet(176, 13, 4);
            // the two ores of hard stone, right of the others
            sheets[BlockInfo.TitaniumTile] = new Sheet(184, 1, 8);
            sheets[BlockInfo.DiamondTile] = new Sheet(184, 9, 8);
            // the fortress and the dwarf kingdom, right of those
            sheets[BlockInfo.KingdomTile] = new Sheet(192, 1, 8);
            sheets[BlockInfo.KingdomTile + 1] = new Sheet(200, 1, 8);
            sheets[BlockInfo.KingdomTile + 3] = new Sheet(208, 1, 8);
            sheets[BlockInfo.KingdomTile + 5] = new Sheet(216, 1, 8);
            sheets[BlockInfo.KingdomTile + 4] = new Sheet(192, 9, 4);
            sheets[BlockInfo.KingdomTile + 2] = new Sheet(196, 9, 4);
            sheets[BlockInfo.KingdomTile + 8] = new Sheet(200, 9, 4);
            sheets[BlockInfo.KingdomTile + 9] = new Sheet(204, 9, 4);
            // the deep dark: its ores, moss and leaves in the columns after those, log, log end and fern in the corner under the fort's cloth
            int[] deep = { 0, 1, 2, 3, 4, 5, 6, 7, 10 };
            for (int i = 0; i < deep.Length; i++) sheets[BlockInfo.DeepTile + deep[i]] = i == 8 ? new Sheet(208, 9, 8) : new Sheet(224 + i % 4 * 8, 1 + i / 4 * 8, 8);
            sheets[BlockInfo.DeepTile + 8] = new Sheet(192, 13, 4);
            sheets[BlockInfo.DeepTile + 9] = new Sheet(196, 13, 4);
            sheets[BlockInfo.RubberLeavesTile] = new Sheet(216, 9, 8);   // right of the jungle's leaves
            return sheets;
        }

        // The lattice wraps at the canvas edge. Cell widths, heights and canvas sizes are powers of two.
        internal static float Field(int x, int y, int w, int h, int seed, int size)
        {
            int u = (x & (size - 1)) / w, v = (y & (size - 1)) / h;
            int right = (u + 1) % (size / w), up = (v + 1) % (size / h);
            float a = (x & (w - 1)) / (float)w, b = (y & (h - 1)) / (float)h;
            return Mathf.Lerp(Mathf.Lerp(Hash(u, v, seed), Hash(right, v, seed), a),
                              Mathf.Lerp(Hash(u, up, seed), Hash(right, up, seed), a), b);
        }

        sealed class Painter
        {
            readonly int Size, span;
            readonly Color[] art;

            public Painter(int blocks = 1)
            {
                span = blocks;
                Size = blocks * BlockAtlas.Size;
                art = new Color[Size * Size];
            }

            float Field(int x, int y, int w, int h, int seed) => BlockAtlas.Field(x, y, w, h, seed, Size);
            int At(int x, int y) => (y & (Size - 1)) * Size + (x & (Size - 1));
            void Dot(int x, int y, Color c) => art[At(x, y)] = c;
            void Stroke(int x, int y, int width, Color c)
            {
                for (int i = 0; i < width; i++) Dot(x + i, y, c);
            }

            // Broken shelves in the rock, with a warm upper bevel and a cooler fissure.
            // Quantise the broad planes before adding small fractures so they survive mipmapping.
            void Rock(int tile)
            {
                bool soft = tile == 18, hard = tile == 19;
                Color shadow = Ink(soft ? 0x726556 : hard ? 0x292934 : 0x48494a);
                Color light = Ink(soft ? 0xc1b499 : hard ? 0x696679 : 0x989893);
                Color seam = Ink(soft ? 0x514339 : hard ? 0x191925 : 0x303034);
                for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                    {
                        int tilt = Mathf.RoundToInt((Field(x, y, 8, 8, 53) - .5f) * (hard ? 9 : 5));
                        float slab = Field(x, y + tilt, 8, soft ? 4 : 8, 50 + tile);
                        float split = Field(x, y + tilt, 4, 2, 77);
                        float v = slab * .54f + split * .32f + Field(x, y, 2, 2, 75) * .14f;
                        Color c = Color.Lerp(shadow, light, Mathf.Floor(v * 8) / 7f);
                        if (Hash(x, y, 453) > .936f) c = Shade(c, split > .48f ? 1.15f : .84f);
                        Dot(x, y, c);
                    }

                var rng = new System.Random(tile + 124);
                for (int i = 0; i < (soft ? 24 : 17) * span * span; i++)
                {
                    int x = (rng.Next(Size) + i * 13) & (Size - 1), y = (rng.Next(Size) + i * 5) & (Size - 1);
                    int length = rng.Next(4, soft ? 12 : 14);
                    int slope = rng.Next(2) == 1 ? 1 : -1;
                    bool steep = i % (hard ? 3 : 5) == 0;
                    for (int j = 0; j < length; j++)
                    {
                        float weight = Mathf.Min(1f, Mathf.Min(j + 1, length - j) * .32f);
                        Color bed = art[At(x, y)];
                        Dot(x, y, Color.Lerp(bed, seam, weight * (i % 3 == 0 ? .66f : .47f)));
                        if (rng.Next(5) != 0)
                        {
                            int bx = steep ? x - slope : x, by = steep ? y : y - 1;
                            Dot(bx, by, Color.Lerp(art[At(bx, by)], light, .65f * weight));
                        }
                        if (!steep || rng.Next(3) == 0) x++;
                        if (steep || rng.Next(soft ? 6 : 3) == 0) y += slope;
                    }
                }
            }

            // Mineral pockets have an oxidised rim, a recessed side and a broken
            // reflective face. Keep the warm and cool highlights distinct in torchlight.
            void Crystal(int cx, int cy, int rx, int ry, int lean, Color metal, bool gem)
            {
                Color socket = Color.Lerp(Ink(0x242229), metal, .16f);
                Color glint = Color.Lerp(metal, Ink(0xfff5dc), gem ? .78f : .52f);
                for (int j = -ry; j <= ry; j++)
                {
                    int cut = Mathf.Abs(j) * rx / ry;
                    int width = gem ? rx - cut : rx - (cut * 3 + 1) / 4;
                    width = Mathf.Max(1, width);
                    int x = cx + j * lean / 2, y = cy + j;
                    for (int i = -width; i <= width; i++)
                    {
                        bool rim = Mathf.Abs(i) == width || Mathf.Abs(j) == ry;
                        bool lit = j > 0 && i < 1;
                        Color c = Shade(metal, i + j < -ry / 2 ? .61f : i > j ? .85f : 1.04f);
                        if (lit) c = Color.Lerp(metal, glint, .51f);
                        if (j == ry - 1 && i <= 0 || j >= 0 && i == 1 - width) c = glint;
                        if (i == j - 1 && j >= 0) c = Shade(metal, 1.18f);
                        if (rim) c = j > 0 && i <= 0 ? Shade(metal, .64f) : socket;
                        if (!gem && (i == width || i == -width) && Hash(x + i, y, 98) < .24f) continue;
                        Dot(x + i, y, c);
                    }
                }
            }

            // Tier 1 ores (coal, iron, copper, tin, cobaltine, ruby) sit in soft stone, so they are drawn on soft stone;
            // zinc, nickel, gold and uranium on regular stone. The tier 2 copies of the tier 1 ores are drawn on regular
            // stone by Tier2 below (Oliver, 19 Dec 2026).
            static bool SoftHosted(int tile) => (tile >= 8 && tile <= 11) || tile == 15 || tile == BlockInfo.RubyOreTile;

            void Ore(int tile)
            {
                bool ruby = tile == BlockInfo.RubyOreTile;
                Ore(tile, SoftHosted(tile) ? 18 : 3, ruby ? 0xce2343 : Minerals[tile - 8], ruby || tile == 15 || tile == 12);
            }

            void Ore(int tile, int host, int colour, bool gem)
            {
                Rock(host);
                Color metal = Ink(colour);
                var rng = new System.Random(39 * tile);
                // Three staggered pockets with smaller chips following the fracture.
                // Keep the large facets inside the tile even on mirrored faces.
                bool flip = rng.Next(2) == 0;
                for (int n = 0; n < 3; n++)
                {
                    int x = n == 1 ? 22 : n == 0 ? 8 : 10;
                    int y = n == 1 ? 16 : n == 0 ? 8 : 24;
                    x += rng.Next(-1, 2);
                    if (flip) x = 31 - x;
                    int lean = rng.Next(2) == 0 ? -1 : 1;
                    for (int j=-7; j <= 7; j++)
                    {
                        int u = x + j, v = y + j * lean / 2 + rng.Next(-1, 2);
                        Dot(u, v, Color.Lerp(art[At(u, v)], Shade(metal, .58f), .68f));
                        if (rng.Next(3) != 0) Dot(u, v + 1, Shade(metal, .87f));
                    }
                    for (int j = 0; j < 8; j++)
                    {
                        int u = x + rng.Next(-7, 8), v = y + rng.Next(-7, 8);
                        Stroke(u, v, 2, Shade(metal, .54f));
                        Dot(u, v + 1, Shade(metal, 1.16f));
                    }
                    int across = (x < 16 ? 1 : -1);
                    Crystal(x + across * rng.Next(5, 8), y + lean * 4, 3, 3, -lean, metal, gem);
                    int rx = gem ? 4 : rng.Next(4, 7);
                    int ry = gem ? 6 : rng.Next(3, 6);
                    Crystal(x, y, rx, ry, lean, metal, gem);
                    if (n == 1) Crystal(x + across * 6, y - 4 * lean, 3, 2, 0, metal, false);
                }
            }

            // Tier 2 tiles (BlockInfo.Tier2TileStart): coal, iron, copper, tin and ruby on regular stone, bauxite, sapphire,
            // then placeholder art for the beacon, pump and refinery (World/Tier2Tiles.cs).
            void Tier2(int t)
            {
                int tile = BlockInfo.Tier2TileStart + t;
                if (t < 4) { Ore(tile, 3, Minerals[t], false); return; }
                if (t == 4) { Ore(tile, 3, 0xce2343, true); return; }          // ruby
                if (t == 5) { Ore(tile, 3, 0xc06a34, false); return; }         // bauxite: rusty red-brown
                if (t == 6) { Ore(tile, 3, 0x2f63e6, true); return; }          // sapphire: deep blue gem
                for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                        Dot(x, y, Tier2Tiles.Pixel(t, x * 32 / Size, y * 32 / Size));
            }

            void Earth(int tile)
            {
                bool sand = tile == 5, clay = tile == 6, snow = tile == 7;
                Color shadow = Ink(sand ? 0xb39767 : clay ? 0x7d483d : snow ? 0xacbfd1 : 0x49332b);
                Color light = Ink(sand ? 0xe9d5a5 : clay ? 0xd69573 : snow ? 0xfffcf0 : 0xa07853);
                Color chip = Ink(sand ? 0x886b49 : clay ? 0x744337 : snow ? 0x96aebe : 0x44332b);
                for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                    {
                        int bend = Mathf.RoundToInt(Field(x, y, 8, 8, 119) * (sand ? 7 : 4));
                        float layer = Field(x, y + bend, 8, clay || sand ? 2 : 4, 71 + tile);
                        float clod = Field(x, y, 4, 4, 153) * .66f + Field(x, y, 2, 2, 19) * .34f;
                        float f = Mathf.Lerp(layer, clod, clay ? .27f : sand ? .4f : .65f);
                        Color c = Color.Lerp(shadow, light, Mathf.Floor(f * 7) / 6f);
                        if (snow || sand) c = Color.Lerp(c, light, snow ? .48f : .26f);
                        if (Hash(x, y, 710) > .89f) c = Color.Lerp(c, layer > .52f ? light : shadow, .34f);
                        Dot(x, y, c);
                    }
                var rng = new System.Random(tile + 321);
                for (int i = 0; i < (snow ? 14 : 32) * span * span; i++)
                {
                    int x = rng.Next(Size), y = rng.Next(Size);
                    int w = rng.Next(2, clay ? 10 : sand || snow ? 6 : 5);
                    Color baseC = art[At(x, y)];
                    Stroke(x, y, w, Color.Lerp(baseC, chip, sand || snow ? .27f : .64f));
                    if (i % 3 != 0) Stroke(x + 1, y + 1, w - 1, Color.Lerp(baseC, light, .7f));
                    if (tile == 2 && i % 4 == 0)
                    {
                        Color pebble = Ink(i % 8 == 0 ? 0x877463 : 0x9b7757);
                        Stroke(x - 1, y, w + 1, chip);
                        Stroke(x - 1, y + 1, w, pebble);
                        Stroke(x, y + 2, w - 1, Shade(pebble, 1.22f));
                    }
                }
            }

            // Grass tufts share a dark root and split into two or three lit tips.
            // The side's ragged sod and exposed fine roots sit over the same soil as dirt.
            void Turf(bool side)
            {
                if (side) Earth(2);
                Color shadow = Ink(0x324d35), leaf = Ink(0x718644), sun = Ink(0xb4b961);
                for (int strip = 0; strip < (side ? span : 1); strip++)
                for (int x = 0; x < Size; x++)
                {
                    int baseY = strip * BlockAtlas.Size;
                    int border = side ? baseY + 19 + (int)(Field(x, baseY, 4, 4, 46) * 5 + Hash(x / 2, strip, 109) * 5) : 0;
                    if (side)
                    {
                        Dot(x, border - 2, Ink(0x49352a));
                        Dot(x, border - 1, Ink(0x3f4326));
                        if (Hash(x, strip, 184) > .72f)
                        {
                            int len = 2 + (int)(Hash(x, strip, 185) * 5);
                            for (int j = 0; j < len; j++)
                                Dot(x + j / 3, border - j - 2, Ink(j < 2 ? 0x686236 : 0x997044));
                        }
                    }
                    int end = side ? baseY + BlockAtlas.Size : Size;
                    for (int y = border; y < end; y++)
                    {
                        float f = Field(x, y, 8, 8, 6) * .46f + Field(x, y, 4, 4, 92) * .33f + Field(x, y, 2, 2, 84) * .21f;
                        float value = Mathf.Floor(f * 9) / 8f;
                        if (side) value = value * .62f + Hash(x / 2, y / 2, 278) * .38f;
                        Color c = value < .5f ? Color.Lerp(shadow, leaf, value * 2) : Color.Lerp(leaf, sun, (value - .5f) * 1.62f);
                        if (side) c = Shade(c, Mathf.Lerp(.67f, 1.09f, (y - border) / 5f));
                        Dot(x, y, c);
                    }
                }
                var rng = new System.Random(281);
                for (int i = 0; i < (side ? 23 : 88) * span * span; i++)
                {
                    int x = rng.Next(Size), y = side ? (i % span) * BlockAtlas.Size + rng.Next(26, 30) : rng.Next(Size);
                    int dir = rng.Next(2) == 0 ? 1 : -1;
                    Color c = art[At(x, y)];
                    if (side && c.r > c.g) continue;
                    Color tip = Color.Lerp(c, i % 9 == 0 ? Ink(0xd2bc70) : sun, .42f);
                    Stroke(x - 1, y, 3, Color.Lerp(c, shadow, .5f));
                    Dot(x, y + 1, tip);
                    Dot(x - dir, y + 1, Shade(c, 1.09f));
                    if (i % 3 == 0)
                    {
                        Dot(x + dir, y + 2, tip);
                        Dot(x - dir * 2, y + 2, Shade(c, 1.17f));
                    }
                }
            }

            void Leaves(int tile)
            {
                bool pine = tile == 24;
                Color deep = Ink(pine ? 0x142e2c : tile == 22 ? 0x1e3526 : 0x344524);
                Color mid = Ink(pine ? 0x33594a : tile == 22 ? 0x496636 : 0x6a8439);
                Color light = Ink(pine ? 0x78a076 : tile == 22 ? 0x92a553 : 0xb9c25e);
                for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                        Dot(x, y, Color.Lerp(deep, mid, Field(x, y, 4, 4, 832) * .88f));

                var rng = new System.Random(283 + tile);
                for (int i = 0; i < (pine ? 52 : 87) * span * span; i++)
                {
                    int x = rng.Next(Size), y = rng.Next(Size), d = rng.Next(2) == 0 ? 1 : -1;
                    float open = Field(x, y, 8, 8, 33);
                    Color c = Color.Lerp(deep, mid, .39f + open * .8f);
                    c = Color.Lerp(c, light, rng.Next(5) * .11f + open * .18f);
                    if (pine)
                    {
                        // Paired drooping needles growing off a short woody stem.
                        int length = rng.Next(4, 9);
                        for (int j = 0; j < length; j++)
                        {
                            int u = x + d * j, v = y - j / 2;
                            Dot(u, v, Shade(c, .72f));
                            Dot(u, v - 1, c);
                            if (j % 2 != 0) continue;
                            Dot(u, v - 2, Shade(c, .86f));
                            Dot(u + d, v - 3, Shade(c, .79f));
                            Dot(u + d, v + 1, Color.Lerp(c, light, .41f));
                        }
                    }
                    else
                    {
                        // Two halves of a pointed leaf, divided by its diagonal vein.
                        int len = rng.Next(3, 6);
                        for (int j = 0; j < len; j++)
                        {
                            int u = x + j * d, v = y + (j + 1) / 2;
                            Dot(u, v - 2, Color.Lerp(c, deep, .83f));
                            Dot(u, v - 1, Shade(c, .77f));
                            Dot(u, v, c);
                            if (j > 0 && j < len - 1) Dot(u, v + 1, Color.Lerp(c, light, .43f));
                        }
                        Dot(x + d * len, y + len / 2, Shade(c, 1.08f));
                    }
                }
            }

            /// <summary>A ripe berry bush: dark leaves dotted with small red berries, each with a bright highlight.</summary>
            void Berries()
            {
                Leaves(22);
                var rng = new System.Random(911);
                Color red = Ink(0xb01e2e), dark = Ink(0x6e1020), shine = Ink(0xf08080);
                for (int i = 0; i < 18; i++)
                {
                    int x = rng.Next(1, Size - 2), y = rng.Next(1, Size - 2);
                    Dot(x, y, red); Dot(x + 1, y, red); Dot(x, y + 1, dark); Dot(x + 1, y + 1, dark);
                    Dot(x, y, shine);
                }
            }

            void Trunk(int tile)
            {
                bool pale = tile == 38;
                Color split = Ink(pale ? 0x5c4832 : 0x35251f);
                Color bark = Ink(pale ? 0x99805b : 0x664532);
                Color ridge = Ink(pale ? 0xceb789 : 0x9b714b);
                for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                    {
                        float fibre = Field(x, y, 2, 8, 79);
                        if (tile == 21)
                        {
                            float u = Mathf.Abs(x - 14.5f), v = Mathf.Abs(y - 16f);
                            float r = Mathf.Max(u, v) + Mathf.Min(u, v) * .31f + Field(x, y, 8, 8, 51) * 1.8f;
                            float rim = Mathf.Max(Mathf.Abs(x - 15.5f), Mathf.Abs(y - 15.5f));
                            Color end = Color.Lerp(Ink(0xa87242), Ink(0xdfb57b), .19f + fibre * .8f);
                            int ring = (int)(r * 1.35f) % 5;
                            if (ring == 0 || r < 2.8f) end = Shade(end, .76f);
                            if (ring == 1) end = Shade(end, 1.09f);
                            if (x == 12 + y / 5 && y < 11 || y == 20 + (x - 21) / 4 && x > 20 || x == 8 && y > 24) end = bark;
                            if (rim > 13 || r > 17f) end = Color.Lerp(split, bark, fibre);
                            Dot(x, y, end);
                            continue;
                        }
                        int bend = Mathf.RoundToInt((Field(x, y, 8, 8, 92) - .5f) * 5);
                        int u0 = x + bend;
                        float groove = Field(u0, y, 4, 16, 71) * .55f + Field(u0, y, 2, 8, 511) * .45f;
                        float grain = Field(u0, y, 1, 8, 48);
                        Color c = Color.Lerp(bark, ridge, Mathf.Floor(groove * 6) / 5f);
                        if (groove < .38f) c = Color.Lerp(split, bark, groove * 2);
                        if (grain < .28f) c = Color.Lerp(c, split, .56f);
                        if (grain > .74f) c = Color.Lerp(c, ridge, .65f);
                        Dot(x, y, Shade(c, .87f + .075f * Mathf.Floor(fibre * 4)));
                    }
                if (tile == 21) return;
                var rng = new System.Random(516);
                for (int i = 0; i < 20; i++)
                {
                    int x = rng.Next(Size), y = rng.Next(Size), n = rng.Next(4, 15);
                    for (int j = 0; j < n; j++)
                    {
                        if (j > 1 && rng.Next(5) == 0) x += rng.Next(2) == 0 ? 1 : -1;
                        Dot(x, y + j, Color.Lerp(art[At(x, y + j)], split, .79f));
                        if (j > 0 && j < n - 2) Dot(x + 1, y + j, Color.Lerp(art[At(x + 1, y + j)], ridge, .66f));
                    }
                }
                // A knot in the heartwood, or a bead of amber on the pale rubber tree.
                for (int i = 0; i < (pale ? 4 : 2); i++)
                {
                    int x = (7 + i * 13) & 31, y = (10 + i * 17 + i / 2 * 12) & 31;
                    Stroke(x - 1, y, 4, split);
                    Stroke(x, y + 1, 2, Shade(bark, .77f));
                    Stroke(x, y - 1, 2, pale ? Ink(0xc87823) : split);
                    Dot(x - 1, y - 1, ridge);
                    Dot(x, y - 2, pale ? Ink(0xffc867) : ridge);
                    Dot(x + 1, y - 2, pale ? Ink(0xc16d1f) : ridge);
                }
            }

            // The bench and crafted boards retain their existing planks.
            void Planks()
            {
                Color wood = Ink(0xaa7b50), split = Ink(0x503122);
                for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                    {
                        int band = y / 8, u = y & 7;
                        float fibre = Field(y, x, 2, 8, 79);
                        Color c = Shade(wood, .79f + Hash(band, 0, 9) * .16f + .065f * Mathf.Floor(fibre * 4));
                        if (u == 0) c = split;
                        else if (u == 1) c = Shade(c, .86f);
                        else if (u == 7) c = Shade(c, 1.15f);
                        else if (Field(y, x, 1, 8, 48) > .76f) c = Shade(c, .77f);
                        int seam = (x + band * 13) & 31;
                        if (seam == 0) c = split;
                        if ((seam == 2 || seam == 30) && u == 4) c = Ink(0x5c4836);
                        Dot(x, y, c);
                    }
            }

            void Masonry()
            {
                // Three courses of uneven grey-green ashlar with chipped arrises.
                for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                    {
                        int course = y < 10 ? 0 : y < 22 ? 1 : 2;
                        int v = course == 0 ? y : course == 1 ? y - 10 : y - 22;
                        int u = (x + course * 7) & 31;
                        int joint = course == 1 ? 19 : 14;
                        int brick = u >= joint ? 1 : 0;
                        int left = brick == 0 ? u : u - joint, right = brick == 0 ? joint - u : 32 - u;
                        int top = (course == 1 ? 11 : 9) - v;
                        Color c = Color.Lerp(Ink(0x65706d), Ink(0x928872), Hash(brick, course, 104));
                        if (v == 0 || left == 0 || (v == 1 || top == 0) && (left == 1 || right == 1))
                            c = Ink(0x3c4140);
                        else if (v == 1 || right == 1) c = Shade(c, .73f);
                        else if (top == 0 || left == 1) c = Shade(c, 1.21f);
                        else
                        {
                            c = Shade(c, .89f + .06f * Mathf.Floor(Field(x, y, 4, 4, 43) * 4));
                            if (v < 4 && Field(x, y, 4, 2, 45) > .59f) c = Color.Lerp(c, Ink(0x596039), .5f);
                        }
                        Dot(x, y, c);
                    }
            }

            void Bench(bool top)
            {
                Planks();
                for (int y = 3; y <= 28; y++)
                    for (int x = 3; x <= 28; x++)
                    {
                        if (top)
                        {
                            bool seam = (x - 4) % 8 == 0 || (y - 4) % 8 == 0;
                            bool rim = x == 3 || y == 3 || x == 28 || y == 28;
                            Dot(x, y, Ink(rim ? 0xce8749 : seam ? 0x41494b : ((x - 5) % 8 == 0 || (y - 3) % 8 == 0) ? 0x9da098 : 0x747e7b));
                        }
                        else if (y >= 18 && y <= 23)
                            Dot(x, y, Ink(y == 23 ? 0xc68a50 : y == 18 ? 0x2e3332 : 0x505957));
                    }
                if (top) return;
                for (int i = 0; i < 3; i++)
                {
                    int x = 8 + i * 7;
                    for (int y = 8 + i; y < 24; y++)
                        Stroke(x, y, 2, Ink(y < 14 ? 0x4b3329 : 0xb8b8a6));
                    Stroke(x - 1, 24, 4, Ink(0xcfcbb3));
                    if (i == 0) Stroke(x - 2, 25, 6, Ink(0x777e79));
                    if (i == 1) { Dot(x - 1, 25, SteelLight); Dot(x + 2, 25, SteelLight); }
                }
            }

            void Glazing(bool lantern)
            {
                for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                    {
                        int u = Mathf.Min(x, 31 - x), v = Mathf.Min(y, 31 - y);
                        int edge = Mathf.Min(u, v);
                        Color c;
                        if (edge < 3 || (lantern && (v < 6 || u == 15)))
                        {
                            c = Ink(edge == 0 ? 0x1e292c : edge == 1 ? 0x65706d : 0x344144);
                            if (u == 2 && v == 2 || lantern && v == 4) c = Ink(0xc3874b);
                        }
                        else if (lantern)
                        {
                            int d = Mathf.Abs(x % 16 - 8) + Mathf.Abs(y - 15);
                            c = Ink(d < 6 ? 0xffefad : d < 11 ? 0xffc763 : 0xe98b37);
                        }
                        else
                        {
                            bool streak = (y - x == 9 || y - x == 10 || y - x == 14) && x < 14;
                            c = Ink(streak ? 0xd4e2d9 : 0x81a8a6);
                            c.a = streak ? .43f : .17f;
                        }
                        Dot(x, y, c);
                    }
            }

            void Torch()
            {
                for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                    {
                        int tip = 22 + (int)(Field(x, y, 4, 8, 7) * 7);
                        int colour = y >= tip ? 0xffefae : y >= 21 ? 0xffaa40 :
                            y == 20 || y == 16 ? 0xb57541 : y > 16 ? 0x413431 :
                            Field(x, y, 4, 8, 14) > .53f ? 0x93603c : 0x71442b;
                        Dot(x, y, Ink(colour));
                    }
            }

            void Fluid(bool lava)
            {
                for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                    {
                        float f = Field(x, y, 8, 8, 48) * .7f + Field(x, y, 4, 4, 39) * .3f;
                        if (lava)
                        {
                            float hot = Mathf.Abs(f - .49f);
                            Dot(x, y, Ink(hot < .032f ? 0xffcf65 : hot < .09f ? 0xf78a37 : hot < .18f ? 0xd85226 : hot < .23f ? 0x963524 : 0x512d2d));
                        }
                        else
                        {
                            float wave = Field(x, y, 8, 2, 98);
                            Color c = Color.Lerp(Ink(0x316772), Ink(0x508994), Mathf.Floor(f * 6) / 5f);
                            Dot(x, y, wave > .83f ? Shade(c, 1.22f) : c);
                        }
                    }
            }

            // ---- loose stones (flint and iron pebbles, Vintage Story style) ----------------------------

            // Flint (Oliver's reference of knapped blades): smooth glassy grey-brown with long, straight flake scars
            // and now and then a patch of chalky white cortex. Pale on purpose: each flake on the ground darkens it
            // by its own amount (ChunkMesher.AddFlintShard), from pale grey-brown to nearly black.
            void Flake()
            {
                Color core = Ink(0x86817a), light = Ink(0x9b968c), scar = Ink(0x68635c), skin = Ink(0xe2ddd0);
                int Band(int x, int y) => Mathf.FloorToInt(Field(x, y, 16, 4, 221) * 3.2f);
                for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                    {
                        int band = Band(x, y);
                        Color c = Color.Lerp(core, light, band / 3f + Field(x, y, 8, 8, 207) * 0.25f);
                        if (band != Band(x, (y + Size - 1) % Size)) c = scar;   // the ridge between two flake scars
                        if (Field(x, y, 8, 8, 209) > 0.84f) c = Color.Lerp(skin, Shade(skin, 0.88f), Hash(x, y, 5));
                        Dot(x, y, c);
                    }
            }

            // Iron pebble: a dense rust-brown lump, darker pitted spots and bright orange rust specks.
            void Nodule(bool iron)
            {
                if (!iron) { Flake(); return; }
                Color core = Ink(iron ? 0x5e4234 : 0x45484f), light = Ink(iron ? 0x7d5038 : 0x61656e);
                Color skin = Ink(iron ? 0x9a5a34 : 0xa49d8e), dark = Ink(iron ? 0x35251e : 0x2c2e33);
                for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                    {
                        float f = Field(x, y, 8, 8, iron ? 211 : 207);
                        Color c = Color.Lerp(core, light, Mathf.Floor(f * 4) / 4f);
                        if (!iron)
                        {
                            // ripples round a few strike points, like knapped flint
                            float rip = Mathf.Sin((Mathf.Sqrt((x - 9) * (x - 9) + (y - 22) * (y - 22)) + Field(x, y, 4, 4, 3) * 3f) * 1.3f);
                            if (rip > 0.82f) c = Shade(c, 1.12f);
                            else if (rip < -0.9f) c = Shade(c, 0.82f);
                        }
                        float cortex = Field(x, y, 8, 4, iron ? 215 : 209);
                        if (cortex > (iron ? 0.74f : 0.78f)) c = Color.Lerp(skin, Shade(skin, 0.85f), Hash(x / 2, y / 2, 5));
                        if (Field(x, y, 2, 2, iron ? 217 : 213) > 0.9f) c = dark;
                        if (iron && Hash(x, y, 219) > 0.96f) c = Ink(0xc07438);
                        Dot(x, y, c);
                    }
            }

            // ---- marble and sandstone (BlockInfo.StoneTileStart + 0..10) -----------------------------

            static readonly Color MarbleC = Ink(0xe4e1da), MarbleVein = Ink(0x8f939a), SandC = Ink(0xd9c38f), SandDark = Ink(0xb39a68);

            void Cloudy(Color c, float amount, int seed)
            {
                for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                    {
                        float f = Field(x, y, 8, 8, seed) * .6f + Field(x, y, 4, 4, seed + 1) * .4f;
                        Dot(x, y, Shade(c, 1f - amount + amount * 2f * Mathf.Floor(f * 5) / 5f));
                    }
            }

            // Thin grey veins wandering diagonally; they wrap over the tile edges so they run on from block to block.
            void Veins(float strength, int count, int seed)
            {
                var rng = new System.Random(seed);
                for (int i = 0; i < count * span * span; i++)
                {
                    int x = rng.Next(Size), y = rng.Next(Size), dir = rng.Next(2) == 0 ? 1 : -1;
                    int len = rng.Next(18, 40);
                    float s = i % count == 0 ? strength : strength * .55f;
                    for (int j = 0; j < len; j++)
                    {
                        Color c = art[At(x, y)];
                        Dot(x, y, Color.Lerp(c, MarbleVein, s));
                        if (i % count == 0 && j % 3 != 0) Dot(x + 1, y, Color.Lerp(art[At(x + 1, y)], MarbleVein, s * .45f));
                        x += 1; if (rng.Next(3) != 0) y += dir;
                        if (rng.Next(9) == 0) dir = -dir;
                    }
                }
            }

            // Courses of bricks with recessed joints, each brick a slightly different shade.
            void Bricks(Color face, Color joint, int courseH, int brickW, int seed)
            {
                for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                    {
                        int course = y / courseH, v = y % courseH;
                        int u = (x + (course % 2) * brickW / 2) % brickW;
                        int brick = (x + (course % 2) * brickW / 2) / brickW;
                        Color c = art[At(x, y)];
                        c = Shade(c, .93f + Hash(brick, course, seed) * .12f);
                        if (v == 0 || u == 0) c = joint;
                        else if (v == courseH - 1 || u == 1) c = Shade(c, 1.12f);   // lit upper and left lips
                        else if (v == 1 || u == brickW - 1) c = Shade(c, .86f);
                        Dot(x, y, c);
                    }
            }

            void Frame(int inset, float lit, float shade)
            {
                for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                    {
                        int e = Mathf.Min(Mathf.Min(x, 31 - x), Mathf.Min(y, 31 - y));
                        if (e != inset) continue;
                        bool upperLeft = x - inset < 1 || 31 - y - inset < 1;
                        Dot(x, y, Shade(art[At(x, y)], upperLeft ? lit : shade));
                    }
            }

            void Carved(int k)
            {
                bool sand = k >= 6;
                Color baseC = sand ? SandC : MarbleC;
                switch (k)
                {
                    case 0: // raw marble: cloudy white with grey veins
                        Cloudy(Ink(0xd5d1c5), .082f, 301);
                        Veins(.34f, 4, 298);
                        Veins(.84f, 2, 302);
                        break;
                    case 1: // polished marble: brighter, faint veins, a fine bevelled edge
                        Cloudy(Shade(MarbleC, 1.04f), .025f, 303); Veins(.35f, 2, 304);
                        Frame(0, .78f, .78f); Frame(1, 1.08f, .88f);
                        break;
                    case 2: // marble bricks
                        Cloudy(MarbleC, .03f, 305); Veins(.3f, 2, 306);
                        Bricks(MarbleC, Ink(0xa8aaa9), 8, 16, 307);
                        break;
                    case 3: // pillar side: vertical flutes between a capital and a base band
                        Cloudy(MarbleC, .02f, 308);
                        for (int y = 0; y < Size; y++)
                            for (int x = 0; x < Size; x++)
                            {
                                Color c = art[At(x, y)];
                                if (y <= 2 || y >= 29) c = Shade(c, y == 2 || y == 29 ? .8f : y == 0 || y == 31 ? .9f : 1.06f);
                                else { int u = x % 6; c = Shade(c, u == 0 ? .78f : u == 1 ? .9f : u == 4 ? 1.07f : 1f); }
                                Dot(x, y, c);
                            }
                        break;
                    case 4: // pillar top: rings round the middle
                        Cloudy(MarbleC, .02f, 309);
                        for (int y = 0; y < Size; y++)
                            for (int x = 0; x < Size; x++)
                            {
                                float d = Mathf.Sqrt((x - 15.5f) * (x - 15.5f) + (y - 15.5f) * (y - 15.5f));
                                int r = Mathf.RoundToInt(d);
                                if (r == 13 || r == 8) Dot(x, y, Shade(art[At(x, y)], .8f));
                                else if (r == 12 || r == 7) Dot(x, y, Shade(art[At(x, y)], 1.07f));
                            }
                        Frame(0, .85f, .85f);
                        break;
                    case 5: // chiseled marble: a framed panel with a carved diamond
                    case 10: // chiseled sandstone: the same idea with a carved sun (a ring and rays)
                        if (sand) Cloudy(SandC, .03f, 310); else Cloudy(MarbleC, .02f, 311);
                        Frame(0, .78f, .78f); Frame(2, 1.1f, .82f); Frame(3, .84f, 1.08f);
                        for (int y = 5; y < 27; y++)
                            for (int x = 5; x < 27; x++)
                            {
                                int dx = Mathf.Abs(x * 2 - 31), dy = Mathf.Abs(y * 2 - 31);
                                Color c = art[At(x, y)];
                                if (!sand)
                                {
                                    int d = (dx + dy) / 2;
                                    if (d == 14 || d == 7) c = Shade(c, x + y < 31 ? .8f : 1.1f);
                                    else if (d < 3) c = Shade(c, .86f);
                                }
                                else
                                {
                                    float px = x - 15.5f, py = y - 15.5f, d = Mathf.Sqrt(px * px + py * py);
                                    float ang = Mathf.Atan2(py, px) * 8f / Mathf.PI;          // 16 rays
                                    bool ray = d > 7.5f && d < 10.5f && Mathf.Abs(ang - Mathf.Round(ang)) < 0.2f && Mathf.RoundToInt(ang) % 2 == 0;
                                    if (Mathf.Abs(d - 5.5f) < 0.6f) c = Shade(c, py + px < 0 ? .76f : 1.1f);
                                    else if (d < 2.2f) c = Shade(c, .82f);
                                    else if (ray) c = Shade(c, .8f);
                                }
                                Dot(x, y, c);
                            }
                        break;
                    case 6: // sandstone side: thin, undulating sediment layers
                        for (int y = 0; y < Size; y++)
                            for (int x = 0; x < Size; x++)
                            {
                                int bend = Mathf.RoundToInt((Field(x, y, 8, 8, 312) - .5f) * 3);
                                float layer = Field(x, y + bend, 8, 4, 313);
                                int lamina = (y + bend + 32) & 7;
                                Color c = Color.Lerp(Ink(0xb28958), Ink(0xecd39a), Mathf.Floor(layer * 5) / 4f);
                                if (lamina == 0) c = Shade(c, .87f);
                                if (lamina == 1) c = Shade(c, 1.07f);
                                if (Hash(x, y, 314) > .89f) c = Shade(c, .88f);
                                Dot(x, y, c);
                            }
                        break;
                    case 7: // sandstone top: packed grains
                    case 8: // smooth sandstone
                        for (int y = 0; y < Size; y++)
                            for (int x = 0; x < Size; x++)
                            {
                                float g = Field(x, y, 4, 4, 315 + k);
                                Color c = Shade(SandC, .94f + Mathf.Floor(g * 3) * (k == 7 ? .04f : .02f));
                                if (k == 7)
                                {
                                    c = Color.Lerp(Ink(0xb69768), Ink(0xe4c88e), .44f * g + .56f * Field(x, y, 8, 4, 451));
                                    if (Hash(x, y, 317) > .88f) c = Shade(c, .88f);
                                }
                                Dot(x, y, c);
                            }
                        if (k == 8) Frame(0, .86f, .86f);
                        break;
                    case 9: // sandstone bricks
                        Cloudy(SandC, .03f, 318);
                        Bricks(SandC, SandDark, 8, 16, 319);
                        break;
                }
            }

            public void Paint(int tile, Color32[] pixels, int column = -1, int row = 0)
            {
                switch (tile)
                {
                    case 39: case 40: Nodule(tile == 40); break;
                    case 0: case 1: Turf(tile == 1); break;
                    case 2: case 5: case 6: case 7: Earth(tile); break;
                    case 3: case 18: case 19: Rock(tile); break;
                    case 4: case 25: Fluid(tile == 25); break;
                    case 20: case 21: case 38: Trunk(tile); break;
                    case 33: Planks(); break;
                    case 22: case 23: case 24: Leaves(tile); break;
                    case 34: case 35: Bench(tile == 34); break;
                    case 41: case 45: Glazing(tile == 45); break;
                    case 44: Torch(); break;
                    case 47: Masonry(); break;
                    case BlockInfo.BerryBushTile: Berries(); break;
                    case BlockInfo.RubyOreTile: Ore(tile); break;
                    case BlockInfo.BiomeTileStart:
                    case BlockInfo.BiomeTileStart + 1:
                        for (int y = 0; y < Size; y++)
                            for (int x = 0; x < Size; x++)
                                Dot(x, y, BiomeTiles.Pixel(tile - BlockInfo.BiomeTileStart, x, y, Size));
                        break;
                    case 50 when span > 1:
                        Rock(3);
                        for (int y = 0; y < Size; y++)
                            for (int x = 0; x < Size; x++)
                            {
                                int u = x + (int)(Field(x, y, 8, 8, 744) * 5);
                                float oil = Mathf.SmoothStep(0f, 1f, (Field(u, y, 4, 16, 742) - .36f) * 3);
                                Dot(x, y, Color.Lerp(art[At(x, y)], Ink(0x141418), oil * .89f));
                            }
                        break;
                    default:
                        if (tile >= BlockInfo.Tier2TileStart) Tier2(tile - BlockInfo.Tier2TileStart);
                        else if (tile >= BlockInfo.StoneTileStart) Carved(tile - BlockInfo.StoneTileStart);
                        else if (tile >= 8 && tile <= 16) Ore(tile);
                        else Special(tile);
                        break;
                }
                if (column < 0) column = tile;
                int stride = BlockInfo.TileCount * BlockAtlas.Size;
                int offset = (row * stride + column) * BlockAtlas.Size;
                for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                        pixels[offset + y * stride + x] = art[y * Size + x];
            }

            // Preserve the wire cross sections, tap swatches, transparency and
            // liquid artwork that have separate sampling rules in the mesher.
            void Special(int tile)
            {
                for (int y = 0; y < Tile; y++)
                    for (int x = 0; x < Tile; x++)
                    {
                        float spread;
                        Color c = tile >= 30 && tile <= 32 ? CableColor(tile, x, y, out spread) : GameplayColor(tile, x, y, out spread);
                        if (tile != 32) c.a = 1f;
                        c = Shade(c, 1f + (Hash(x, y, tile) - .5f) * spread);
                        Stroke(2 * x, 2 * y, 2, c);
                        Stroke(2 * x, 2 * y + 1, 2, c);
                    }
            }
        }

        // ---- Fluid pipe, tank and fluid pump (32 px, lower left origin). Glass pixels keep a low alpha:
        // pipes and tanks are drawn in the transparent chunk pass, which multiplies by the texture alpha.
        static readonly Color Bronze = new Color(0.55f, 0.34f, 0.17f), BronzeDark = new Color(0.20f, 0.12f, 0.07f);
        static readonly Color Gunmetal = new Color(0.17f, 0.19f, 0.21f), Brass = new Color(0.86f, 0.62f, 0.27f);

        static Color GlassPane(int x, int y, Color tint, float alpha)
        {
            bool streak = (x + y == 22 || x + y == 23 || x + y == 27) && x > 6 && x < 20;
            return streak ? new Color(0.86f, 0.93f, 0.92f, alpha + 0.32f) : new Color(tint.r, tint.g, tint.b, alpha);
        }

        static Color TransportPixel(int tile, int x, int y)
        {
            int u = Mathf.Min(x, 31 - x), v = Mathf.Min(y, 31 - y), edge = Mathf.Min(u, v);
            if (tile == BlockInfo.FluidPipeTile)
            {
                // A narrow bronze frame round every face, warm glass in between.
                if (edge == 0) return BronzeDark;
                if (edge <= 2) return (x + y) % 7 == 0 ? Brass : Shade(Bronze, edge == 1 ? 0.8f : 1.1f);
                return GlassPane(x, y, new Color(0.62f, 0.52f, 0.36f), 0.12f);
            }
            if (tile == BlockInfo.TankSideTile || tile == BlockInfo.TankTopTile)
            {
                // Heavy gunmetal frame with brass rivets; the side has a gauge of ticks to read the level by.
                if (edge == 0) return new Color(0.06f, 0.07f, 0.08f);
                if (edge <= 3)
                {
                    bool rivet = edge == 2 && (u == 2 && v % 8 == 4 || v == 2 && u % 8 == 4);
                    return rivet ? Brass : Shade(Gunmetal, edge == 1 ? 1.45f : edge == 3 ? 0.75f : 1.1f);
                }
                if (tile == BlockInfo.TankSideTile && x >= 4 && x <= 6 && y >= 4 && y <= 27)
                    return y % 4 == 0 ? new Color(0.92f, 0.88f, 0.70f) : x == 4 && y % 8 == 0 ? Brass : new Color(0.3f, 0.3f, 0.3f, 0.35f);
                return GlassPane(x, y, new Color(0.55f, 0.70f, 0.72f), 0.10f);
            }
            // Fluid pump front: a steel plate, a round sight glass over a dark impeller, a brass valve wheel.
            Color c = Shade(SteelLight, 0.82f);
            if (edge == 0) return SteelDark;
            if (edge == 1) return SteelLight;
            if (edge == 2) return Steel;
            c = Shade(c, 0.92f + Hash(x / 3, y / 3, tile) * 0.12f);
            float dx = x - 13.5f, dy = y - 13.5f, d = Mathf.Sqrt(dx * dx + dy * dy);
            if (d < 10f)
            {
                if (d > 8.6f) return SteelDark;
                if (d > 7.4f) return dx + dy > 0 ? Steel : SteelLight;
                float angle = Mathf.Atan2(dy, dx) * 3f / Mathf.PI;
                bool blade = Mathf.Abs(angle - Mathf.Round(angle)) < 0.18f && d > 1.8f;
                Color fluid = new Color(0.12f, 0.24f, 0.28f);
                return blade ? new Color(0.35f, 0.42f, 0.44f) : d < 1.8f ? Brass : Shade(fluid, 0.8f + 0.4f * (dy + 8f) / 16f);
            }
            float wx = x - 25f, wy = y - 25f, wd = Mathf.Sqrt(wx * wx + wy * wy);
            if (wd < 4.6f && (wd > 3.4f || Mathf.Abs(wx) < 0.6f || Mathf.Abs(wy) < 0.6f)) return wd > 4.1f ? BronzeDark : Brass;
            if (y >= 3 && y <= 6 && x >= 22 && x <= 28) return y == 6 ? SteelLight : Steel;    // outlet flange
            if (u == 4 && v == 4) return Brass;                           // bolts
            return c;
        }

        static void PaintTransport(int tile, Color32[] pixels)
        {
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    var c = TransportPixel(tile, x, y);
                    if (c.a >= 0.99f) c = Shade(c, 1f + (Hash(x, y, tile) - .5f) * .06f);
                    pixels[y * Size * BlockInfo.TileCount + tile * Size + x] = c;
                }
        }

        // Every level ends on exact tile boundaries. Stop at one texel per tile
        // so the GPU can never average adjacent materials into the same sample.
        static Color32[] Half(Color32[] src, int size)
        {
            int width = size * BlockInfo.TileCount, stride = 2 * width;
            var dst = new Color32[src.Length / 4];
            int height = dst.Length / width;
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    int i = y * 2 * stride + x * 2;
                    dst[y * width + x] = ((Color)src[i] + src[i + 1] + src[i + stride] + src[i + stride + 1]) * .25f;
                }
            return dst;
        }

        public static Texture2D Create(bool detailed = false, bool small = false)
        {
            int rows = detailed ? Rows : PlainRows;
            var pixels = new Color32[Size * Size * BlockInfo.TileCount * rows];
            var painter = new Painter();
            for (int tile = 0; tile < BlockInfo.BaseTileCount; tile++)
                if (!MachinePanels.IsFront(tile) && !BlockSheets.Has(tile)) painter.Paint(tile, pixels);
            MachinePanels.PaintInto(pixels);
            for (int i = 0; i < BlockInfo.TransportTiles; i++) PaintTransport(BlockInfo.TransportTileStart + i, pixels);
            for (int i = 0; i < BlockInfo.StoneTiles; i++) painter.Paint(BlockInfo.StoneTileStart + i, pixels);
            painter.Paint(BlockInfo.BerryBushTile, pixels);
            painter.Paint(BlockInfo.RubyOreTile, pixels);
            ForestArt.Paint(pixels, Size);
            BiomeTiles.PaintInto(pixels, Size);   // ice, basalt, cactus, flower (World/BiomeTiles.cs)
            for (int i = 0; i < BlockInfo.Tier2Tiles; i++) painter.Paint(BlockInfo.Tier2TileStart + i, pixels);   // tier 2 ores, beacon, pump, refinery
            RubberArt.PaintInto(pixels, Size);    // liquid rubber, automatic tree tap (Machines/RubberArt.cs)
            VoltiteArt.PaintInto(pixels, Size);   // tier 3 Voltite crystal (Tier3/VoltiteArt.cs)
            MoonArt.PaintInto(pixels, Size);      // moon ground and the launch platform (Rocket/MoonArt.cs)
            FarmArt.PaintInto(pixels, Size);      // tilled soil and the crop sheets (Farming/FarmArt.cs)
            PipeArt.PaintInto(pixels, Size);      // valve, sorting, gold and teleport pipes (Machines/PipeArt.cs)
            ShapeArt.PaintInto(pixels, Size);     // metal, wood and embers for the 3D parts (World/ShapeArt.cs)
            MachineArt.PaintSmall(pixels, rows);        // every machine, half size (World/MachineArt.cs)
            // Four horizontal swatches for cast steel, black scale, polished face and copper.
            for (int y=0;y<Size;y++)
            for (int x=0;x<Size;x++)
            {
                Color c = y < 8 ? new Color(.32f,.34f,.38f) : y < 16 ? new Color(.18f,.19f,.22f)
                    : y < 24 ? new Color(.60f,.62f,.65f) : new Color(.78f,.42f,.19f);
                float light = .88f + .16f*Hash(x/3,y,88) + .08f*Hash(x,y,89);
                if (y%8 == 7) light += .15f;
                pixels[(y*BlockInfo.TileCount+BlockInfo.AnvilTile)*Size+x] = new Color(c.r*light,c.g*light,c.b*light,1);
            }

            BlockSheets.PaintSmall(pixels, rows);   // the realistic ground, stone, ore, wood and leaves (Resources/Blocks)

            if (detailed)
            {
                var large = new Painter(16);
                var medium = new Painter(8);
                for (int tile = 0; tile < Terrain.Length; tile++)
                {
                    var sheet = Terrain[tile];
                    if (sheet.Span == 0 || BlockSheets.Has(tile)) continue;
                    if (sheet.X < 96) { (sheet.Span == 16 ? large : medium).Paint(tile, pixels, sheet.X, sheet.Y); continue; }
                    int stride = BlockInfo.TileCount * Size;    // no picture: the single painted tile, over and over
                    for (int y = 0; y < sheet.Span * Size; y++)
                        for (int x = 0; x < sheet.Span; x++)
                            System.Array.Copy(pixels, ((tile < BlockInfo.TileCount ? 0 : MoreRow * Size) + (y & (Size - 1))) * stride + tile % BlockInfo.TileCount * Size, pixels, (sheet.Y * Size + y) * stride + (sheet.X + x) * Size, Size);
                }
            }

            // A system that cannot hold the full size (no graphics at all, or a very old card) gets the same art at half of it.
            int size = !detailed ? Tile : !small && BlockInfo.TileCount * Fine <= SystemInfo.maxTextureSize ? Fine : Size;
            int levels = detailed ? 1 + Mathf.RoundToInt(Mathf.Log(size, 2)) : 1;
            var tex = new Texture2D(size * BlockInfo.TileCount, size * rows, TextureFormat.RGBA32, levels, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "BlockAtlas"
            };
            if (!detailed)
            {
                tex.SetPixels32(Half(pixels, size));
                tex.Apply(false, false);
                BlockSheets.Close();
                return tex;
            }

            // Straight into the texture's own memory, a line at a time: the whole atlas is some 50 MB.
            int width = tex.width;
            var data = tex.GetPixelData<Color32>(0);
            var line = new Color32[width];
            int times = size / Size;    // the painted tiles are 32 px: twice as large, or as they are
            for (int y = 0; y < Size * rows; y++)
            {
                for (int x = 0; x < width; x++) line[x] = pixels[(y * width + x) / times];
                for (int i = 0; i < times; i++) Unity.Collections.NativeArray<Color32>.Copy(line, 0, data, (y * times + i) * width, width);
            }
            BlockSheets.PaintFull(data, width, size);
            HomeArt.PaintInto(data, width, size);   // the building pieces (Resources/Home)
            MachineArt.PaintFull(data, width, size);
            BlockSheets.Close();
            for (int level = 1; level < levels; level++) Smaller(tex.GetPixelData<Color32>(level - 1), tex.GetPixelData<Color32>(level), width >> (level - 1));
            tex.Apply(false, Application.isPlaying);   // the game never reads it back

            // The shaders look up which block a point belongs to (Resources/BlockAtlas.cginc).
            Shader.SetGlobalVector("_AtlasGrid", new Vector4(BlockInfo.TileCount, Rows));
            Shader.SetGlobalVector("_WaterSheet", Area(4));
            return tex;
        }

        // The columns and rows of one tile's sheet.
        static Vector4 Area(int tile)
        {
            var s = Terrain[tile];
            Spot(tile, Rows, out int column, out int row);
            return s.Span == 0 ? new Vector4(column, row, column + 1, row + 1) : new Vector4(s.X, s.Y, s.X + s.Span, s.Y + s.Span);
        }

        // The next mip level. Every level ends on exact tile boundaries, down to one texel per block.
        static void Smaller(Unity.Collections.NativeArray<Color32> from, Unity.Collections.NativeArray<Color32> to, int width)
        {
            Color32[] a = new Color32[width], b = new Color32[width], half = new Color32[width / 2];
            for (int y = 0, lines = from.Length / width / 2; y < lines; y++)
            {
                Unity.Collections.NativeArray<Color32>.Copy(from, 2 * y * width, a, 0, width);
                Unity.Collections.NativeArray<Color32>.Copy(from, (2 * y + 1) * width, b, 0, width);
                for (int x = 0, i = 0; x < half.Length; x++, i += 2)
                {
                    Color32 p = a[i], q = a[i + 1], r = b[i], s = b[i + 1];
                    half[x] = new Color32((byte)((p.r + q.r + r.r + s.r + 2) >> 2), (byte)((p.g + q.g + r.g + s.g + 2) >> 2),
                        (byte)((p.b + q.b + r.b + s.b + 2) >> 2), (byte)((p.a + q.a + r.a + s.a + 2) >> 2));
                }
                Unity.Collections.NativeArray<Color32>.Copy(half, 0, to, y * half.Length, half.Length);
            }
        }
    }
}
