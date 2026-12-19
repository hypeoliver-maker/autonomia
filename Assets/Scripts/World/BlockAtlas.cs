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
                    if (x + y == 13 && x < 8) return new Color(0.76f, 0.9f, 0.93f, 0.55f);
                    return new Color(0.34f, 0.55f, 0.62f, 0.13f);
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
        static Color Ink(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        static Color Shade(Color c, float value) => new Color(c.r * value, c.g * value, c.b * value, c.a);

        // Coal, iron, copper, tin, zinc, nickel, gold, cobaltine and uranium.
        static readonly int[] Minerals =
        {
            0x34383b, 0xc28b6c, 0xd27543, 0xbfc6bf, 0x79a6b0,
            0x8eab84, 0xe7af41, 0x497dcc, 0x96bf54
        };

        // Periodic value noise on a coarse grid. Use broad patches and a few
        // stepped shades rather than an independent brightness roll on each pixel.
        static float Field(int x, int y, int w, int h, int seed)
        {
            int u = (x & 31) / w, v = (y & 31) / h;
            int right = (u + 1) % (Size / w), up = (v + 1) % (Size / h);
            float a = (x & (w - 1)) / (float)w, b = (y & (h - 1)) / (float)h;
            return Mathf.Lerp(Mathf.Lerp(Hash(u, v, seed), Hash(right, v, seed), a),
                              Mathf.Lerp(Hash(u, up, seed), Hash(right, up, seed), a), b);
        }

        sealed class Painter
        {
            readonly Color[] art = new Color[Size * Size];
            static int At(int x, int y) => (y & 31) * Size + (x & 31);
            void Dot(int x, int y, Color c) => art[At(x, y)] = c;
            void Stroke(int x, int y, int width, Color c)
            {
                for (int i = 0; i < width; i++) Dot(x + i, y, c);
            }

            // Broken horizontal planes with a sunward lip. The same stone bed
            // under every ore keeps a vein visually connected to the rock.
            void Rock(int tile)
            {
                bool soft = tile == 18, hard = tile == 19;
                Color bed = Ink(soft ? 0x9e9786 : hard ? 0x484957 : 0x777b79);
                for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                    {
                        int bend = Mathf.RoundToInt((Field(x, y, 8, 8, 53) - .5f) * 5);
                        float layer = Field(x, y + bend, 8, 4, 50 + tile);
                        float chip = Field(x, y, 4, 2, 78);
                        float v = Mathf.Floor(layer * 5) * .045f + Mathf.Floor(chip * 4) * .024f;
                        Dot(x, y, Shade(bed, .87f + v));
                    }
                var rng = new System.Random(tile + 124);
                for (int i = 0; i < 22; i++)
                {
                    int x = rng.Next(Size), y = rng.Next(Size), span = rng.Next(3, 10);
                    float depth = soft ? .9f : hard ? .76f : .84f;
                    for (int j = 0; j < span; j++)
                    {
                        if (j > 0 && rng.Next(4) == 0) y += hard ? 1 : -1;
                        Color c = art[At(x + j, y)];
                        Dot(x + j, y, Shade(c, depth));
                        if (j > 1 && j < span - 1) Dot(x + j, y - 1, Shade(bed, 1.12f));
                    }
                }
            }

            void Ore(int tile)
            {
                Rock(3);
                Color metal = Ink(Minerals[tile - 8]);
                var rng = new System.Random(39 * tile);
                // A staggered run of angular inclusions, each with a dark socket,
                // a broken facet and an upper edge that can still catch torchlight.
                for (int i = 0; i < 8; i++)
                {
                    int cx = 4 + i % 3 * 11 + rng.Next(-3, 4);
                    int cy = 5 + i / 3 * 11 + rng.Next(-3, 4) + (i % 3 - 1) * 3;
                    int rx = rng.Next(3, 6), ry = rng.Next(3, 5);
                    if (tile == 12 || tile == 15) { rx = 3; ry = 5; }
                    if (tile == 9 || tile == 11) { rx = 5; ry = 3; }
                    if (i % 3 == 1) { rx--; ry--; }
                    cx = Mathf.Clamp(cx, rx + 1, Size - rx - 1);
                    cy = Mathf.Clamp(cy, ry + 1, Size - ry - 2);
                    int slope = i % 2 == 0 ? 1 : -1;
                    for (int j = -ry; j <= ry; j++)
                    {
                        int half = rx - Mathf.Max(0, Mathf.Abs(j) - 1) * (rx - 1) / (ry - 1);
                        if (half < 1) continue;
                        int left = cx - half + j * slope / 2, y = cy + j;
                        Stroke(left, y, half * 2, Ink(0x505350));
                        if (j == -ry || j == ry) continue;
                        Stroke(left + 1, y, half * 2 - 2, Shade(metal, j < 0 ? .69f : 1f));
                        Stroke(left + 1, y, half - 1, Shade(metal, j < 0 ? .91f : 1.13f));
                        if (j == ry - 1 || j == ry - 2 && half > 2 && j > 0)
                            Stroke(left + 1, y, half - 1, Color.Lerp(metal, Ink(0xfff0cf), tile == 8 ? .16f : .55f));
                    }
                }
            }

            /// <summary>Ruby ore: stone with a few cut-looking red crystals, each with a dark socket and a bright glint.</summary>
            void Ruby()
            {
                Rock(3);
                var rng = new System.Random(889);
                Color socket = Ink(0x3a2a2c), deep = Ink(0x6e0a1c), red = Ink(0xc4122e), bright = Ink(0xff4d63), glint = Ink(0xffd8de);
                for (int i = 0; i < 4; i++)
                {
                    int cx = 8 + (i % 2) * 16 + rng.Next(-3, 4), cy = 8 + (i / 2) * 16 + rng.Next(-3, 4), r = rng.Next(3, 6);
                    for (int y = -r - 1; y <= r + 1; y++)
                        for (int x = -r - 1; x <= r + 1; x++)
                        {
                            int d = Mathf.Abs(x) + Mathf.Abs(y);
                            if (d > r + 1) continue;
                            Color c = d == r + 1 ? socket : x + y < -1 ? bright : x + y > 1 ? deep : red;
                            if (d <= r && x == -r / 2 && y == -r / 2) c = glint;
                            Dot(cx + x, cy + y, c);
                        }
                }
            }

            void Earth(int tile)
            {
                bool sand = tile == 5, clay = tile == 6, snow = tile == 7;
                Color soil = Ink(sand ? 0xd4ba86 : clay ? 0xad7861 : snow ? 0xdde4e4 : 0x896046);
                Color grit = Ink(sand ? 0xb09264 : clay ? 0x945844 : snow ? 0xc1d4df : 0x624736);
                for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                    {
                        float patch = Field(x, y, 8, 4, 17) + Field(x, y, 4, 2, 119) * .52f;
                        float value = Mathf.Floor(patch * 4) * .044f;
                        Dot(x, y, Shade(soil, .89f + value * (snow ? .52f : 1f)));
                    }
                var rng = new System.Random(tile + 321);
                for (int i = 0; i < 28; i++)
                {
                    int x = rng.Next(Size), y = rng.Next(Size), w = rng.Next(2, clay ? 10 : 5);
                    Stroke(x, y, w, Color.Lerp(soil, grit, .72f));
                    if (i % 2 == 0) Stroke(x + 1, y + 1, w - 1, Shade(soil, 1.13f));
                    if (!snow && !clay && !sand && i % 5 == 1)
                        Stroke(x, y + 1, 2, Ink(0xa69074));
                }
            }

            void Turf(bool side)
            {
                if (side) Earth(2);
                for (int x = 0; x < Size; x++)
                {
                    int border = side ? 20 + (int)(Field(x, 0, 4, 4, 46) * 7 + Hash(x / 2, 0, 109) * 3) : 0;
                    if (side)
                    {
                        Dot(x, border - 2, Ink(0x684930));
                        Dot(x, border - 1, Ink(0x4c502e));
                    }
                    for (int y = border; y < Size; y++)
                    {
                        float f = Field(x, y, 8, 8, 6) * .52f + Field(x, y, 4, 4, 92) * .48f;
                        Color c = Color.Lerp(Ink(0x506838), Ink(0x93a659), Mathf.Floor(f * 6) / 5f);
                        Dot(x, y, side && y < border + 3 ? Shade(c, .82f) : c);
                    }
                }
                var rng = new System.Random(281);
                for (int i = 0; i < (side ? 12 : 56); i++)
                {
                    int x = rng.Next(Size), y = side ? rng.Next(27, 31) : rng.Next(Size);
                    Color c = art[At(x, y)];
                    Stroke(x, y, 2, Shade(c, .85f));
                    Dot(x + 1, y + 1, Shade(c, 1.18f));
                    if (i % 3 == 0) Dot(x + 2, y + 2, Color.Lerp(c, Ink(0xd2c879), .51f));
                }
            }

            void Leaves(int tile)
            {
                bool pine = tile == 24;
                Color lo = Ink(pine ? 0x1f403a : tile == 22 ? 0x344c2a : 0x50682e);
                Color hi = Ink(pine ? 0x527f63 : tile == 22 ? 0x769044 : 0xa2b453);
                for (int i = 0; i < art.Length; i++) art[i] = lo;
                var rng = new System.Random(283 + tile);
                for (int i = 0; i < 104; i++)
                {
                    int x = rng.Next(Size), y = rng.Next(Size), flip = i % 2 == 0 ? 1 : -1;
                    Color c = Color.Lerp(lo, hi, .19f + .24f * rng.Next(4));
                    if (pine)
                    {
                        for (int j = 0; j < 6; j++)
                        {
                            Dot(x + j * flip, y - j, Shade(c, .8f));
                            Stroke(x + j * flip, y - j + 1, 2, c);
                        }
                    }
                    else
                    {
                        Stroke(x, y - 1, 3, Shade(c, .74f));
                        Stroke(x - 1, y, 5, c);
                        Stroke(x, y + 1, 4, c);
                        Stroke(x + 1, y + 2, 2, Shade(c, 1.12f));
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

            void Timber(int tile)
            {
                bool bark = tile == 20 || tile == 38, pale = tile == 38;
                Color wood = Ink(bark ? (pale ? 0xad9968 : 0x80563b) : 0xaa7b50);
                Color split = Ink(pale ? 0x665437 : 0x503122);
                for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                    {
                        if (tile == 21)
                        {
                            float a = Mathf.Abs(x - 15.5f), b = Mathf.Abs(y - 15.5f);
                            float ring = Mathf.Max(a, b) + Mathf.Min(a, b) * .24f + Field(x, y, 8, 8, 51) * 1.7f;
                            Color end = Ink((int)ring % 4 == 0 ? 0xa57748 : 0xd19f65);
                            if (x == 14 && y < 12 || y == 19 && x > 22) end = wood;
                            Dot(x, y, Mathf.Max(a, b) > 13 || ring > 16 ? split : end);
                            continue;
                        }
                        int across = bark ? x : y, along = bark ? y : x;
                        int band = across / 8;
                        int bend = bark ? Mathf.RoundToInt((Field(across, along, 8, 8, 92) - .5f) * 4) : 0;
                        int u = (across + bend) & 7;
                        float fibre = Field(across + bend, along, 2, 8, 79);
                        Color c = Shade(wood, .79f + Hash(band, 0, 9) * .16f + .065f * Mathf.Floor(fibre * 4));
                        if (u == 0) c = split;
                        else if (u == 1) c = Shade(c, .86f);
                        else if (u == 7) c = Shade(c, 1.15f);
                        else if (Field(across + bend, along, 1, 8, 48) > .76f) c = Shade(c, .77f);
                        if (!bark)
                        {
                            int seam = (along + band * 13) & 31;
                            if (seam == 0) c = split;
                            if ((seam == 2 || seam == 30) && u == 4) c = Ink(0x5c4836);
                        }
                        Dot(x, y, c);
                    }
                if (bark)
                {
                    for (int i = 0; i < 6; i++)
                    {
                        int x = (4 + i * 13) & 31, y = (8 + i * 7) & 31;
                        Stroke(x, y, 3, split);
                        Dot(x + 1, y - 1, pale ? Ink(0xdb9239) : split);
                        Dot(x + 1, y - 2, pale ? Ink(0xffcb65) : Shade(wood, 1.19f));
                    }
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
                Timber(33);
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
                for (int i = 0; i < count; i++)
                {
                    int x = rng.Next(Size), y = rng.Next(Size), dir = rng.Next(2) == 0 ? 1 : -1;
                    int len = rng.Next(18, 40);
                    float s = i == 0 ? strength : strength * .55f;
                    for (int j = 0; j < len; j++)
                    {
                        Color c = art[At(x, y)];
                        Dot(x, y, Color.Lerp(c, MarbleVein, s));
                        if (i == 0 && j % 3 != 0) Dot(x + 1, y, Color.Lerp(art[At(x + 1, y)], MarbleVein, s * .45f));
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
                        Cloudy(MarbleC, .05f, 301); Veins(.75f, 3, 302);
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
                    case 6: // sandstone side: layered strata, a harder band along the top
                        for (int y = 0; y < Size; y++)
                            for (int x = 0; x < Size; x++)
                            {
                                int bend = Mathf.RoundToInt((Field(x, y, 8, 8, 312) - .5f) * 3);
                                float layer = Field(x, y + bend, 8, 4, 313);
                                Color c = Shade(SandC, .9f + Mathf.Floor(layer * 4) * .05f);
                                if (y >= 27) c = Shade(SandC, y == 27 ? .82f : 1.04f);
                                if (Hash(x, y, 314) > .9f) c = Shade(c, .9f);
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
                                if (k == 7 && Hash(x, y, 317) > .88f) c = Color.Lerp(c, SandDark, .5f);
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

            public void Paint(int tile, Color32[] pixels)
            {
                switch (tile)
                {
                    case 39: case 40: Nodule(tile == 40); break;
                    case 0: case 1: Turf(tile == 1); break;
                    case 2: case 5: case 6: case 7: Earth(tile); break;
                    case 3: case 18: case 19: Rock(tile); break;
                    case 4: case 25: Fluid(tile == 25); break;
                    case 20: case 21: case 33: case 38: Timber(tile); break;
                    case 22: case 23: case 24: Leaves(tile); break;
                    case 34: case 35: Bench(tile == 34); break;
                    case 41: case 45: Glazing(tile == 45); break;
                    case 44: Torch(); break;
                    case 47: Masonry(); break;
                    case BlockInfo.BerryBushTile: Berries(); break;
                    case BlockInfo.RubyOreTile: Ruby(); break;
                    default:
                        if (tile >= BlockInfo.StoneTileStart) Carved(tile - BlockInfo.StoneTileStart);
                        else if (tile >= 8 && tile <= 16) Ore(tile);
                        else Special(tile);
                        break;
                }
                for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                        pixels[y * Size * BlockInfo.TileCount + tile * Size + x] = art[At(x, y)];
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
            var dst = new Color32[width * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < width; x++)
                {
                    int i = y * 2 * stride + x * 2;
                    dst[y * width + x] = ((Color)src[i] + src[i + 1] + src[i + stride] + src[i + stride + 1]) * .25f;
                }
            return dst;
        }

        public static Texture2D Create(bool detailed = false)
        {
            var pixels = new Color32[Size * Size * BlockInfo.TileCount];
            var painter = new Painter();
            for (int tile = 0; tile < BlockInfo.BaseTileCount; tile++)
                if (!MachinePanels.IsFront(tile)) painter.Paint(tile, pixels);
            MachinePanels.PaintInto(pixels);
            QuarryRig.PaintController(pixels);
            for (int i = 0; i < BlockInfo.TransportTiles; i++) PaintTransport(BlockInfo.TransportTileStart + i, pixels);
            for (int i = 0; i < BlockInfo.StoneTiles; i++) painter.Paint(BlockInfo.StoneTileStart + i, pixels);
            painter.Paint(BlockInfo.BerryBushTile, pixels);
            painter.Paint(BlockInfo.RubyOreTile, pixels);
            BiomeTiles.PaintInto(pixels, Size);   // ice, basalt, cactus, flower (World/BiomeTiles.cs)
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

            int size = detailed ? Size : Tile;
            int levels = detailed ? 1 + Mathf.RoundToInt(Mathf.Log(Size, 2)) : 1;
            var tex = new Texture2D(size * BlockInfo.TileCount, size, TextureFormat.RGBA32, levels, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "BlockAtlas"
            };
            if (!detailed) pixels = Half(pixels, size);
            for (int level = 0; level < levels; level++)
            {
                if (level > 0) pixels = Half(pixels, size >> level);
                tex.SetPixels32(pixels, level);
            }
            tex.Apply(false, false);
            return tex;
        }
    }
}
