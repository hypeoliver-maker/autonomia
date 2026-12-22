using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Textures of the farming update, painted into the block atlas (BlockAtlas.Create): tilled soil (top and side) and one
    /// sheet per crop. A crop sheet is not a picture of the crop: it holds the materials its 3D model is made of
    /// (Farming/ChunkMesherCrops.cs), see the Swatch list. The panels of the farming blocks are in World/MachinePanels.cs.
    /// </summary>
    public static class FarmArt
    {
        /// <summary>
        /// The parts of a crop sheet (32 x 32, lower left origin): the grown leaf, the young leaf and the fruit are 16 x 16,
        /// the stem and three small accents 8 x 8.
        /// </summary>
        public enum Swatch { Leaf, Young, Fruit, Stem, Accent, Accent2, Accent3 }

        /// <summary>Where a swatch lies in the sheet, 0..1.</summary>
        public static Rect Area(Swatch s)
        {
            switch (s)
            {
                case Swatch.Leaf: return new Rect(0f, 0.5f, 0.5f, 0.5f);
                case Swatch.Young: return new Rect(0.5f, 0.5f, 0.5f, 0.5f);
                case Swatch.Fruit: return new Rect(0f, 0f, 0.5f, 0.5f);
                case Swatch.Stem: return new Rect(0.5f, 0.25f, 0.25f, 0.25f);
                case Swatch.Accent: return new Rect(0.75f, 0.25f, 0.25f, 0.25f);
                case Swatch.Accent2: return new Rect(0.5f, 0f, 0.25f, 0.25f);
                default: return new Rect(0.75f, 0f, 0.25f, 0.25f);
            }
        }

        static float H(int x, int y, int salt) => BlockAtlas.Hash(x, y, salt);
        static Color Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        static Color Shade(Color c, float f) => new Color(Mathf.Clamp01(c.r * f), Mathf.Clamp01(c.g * f), Mathf.Clamp01(c.b * f), 1f);

        public static void PaintInto(Color32[] pixels, int size)
        {
            for (int t = 0; t < 2 + Crops.Kinds; t++)
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        int px = x * 32 / size, py = y * 32 / size;
                        pixels[y * size * BlockInfo.TileCount + (BlockInfo.FarmTileStart + t) * size + x] =
                            t == 0 ? SoilTop(px, py) : t == 1 ? SoilSide(px, py) : Crop((CropKind)(t - 2), px, py);
                    }
        }

        // ---- soil ----------------------------------------------------------------------------------------

        // Dark, damp earth in crumbs, with the odd root and pebble. The ridges themselves are real geometry.
        static Color SoilTop(int x, int y)
        {
            float clod = H(x / 3, y / 2, 1301), grain = H(x, y, 1302);
            Color c = Color.Lerp(Hex(0x3a2417), Hex(0x6a452b), Mathf.Floor((clod * 0.6f + grain * 0.4f) * 5f) / 4f);
            if (grain > 0.965f) return Hex(0x8a6644);                                  // a bit of straw
            if (H(x, y, 1303) > 0.985f) return Hex(0x7d756c);                          // a pebble
            if (H(x, y + 1, 1301) > 0.86f && grain < 0.5f) c = Shade(c, 0.74f);        // shadow under a crumb
            return c;
        }

        /// <summary>How high the plain earth reaches on the side of tilled soil (32 px tile); above it lies the loose soil.</summary>
        internal static int SoilEdge(int x) => 25 + (int)(H(x / 2, 0, 1304) * 4f);

        static Color SoilSide(int x, int y)
        {
            int edge = SoilEdge(x);
            if (y > edge) return SoilTop(x, y);
            float clod = H(x / 4, y / 3, 1305), grain = H(x, y, 1306);
            Color c = Color.Lerp(Hex(0x5f412b), Hex(0x8b6442), Mathf.Floor((clod * 0.6f + grain * 0.4f) * 5f) / 4f);
            return y == edge ? Shade(c, 0.7f) : c;
        }

        // ---- crop sheets -----------------------------------------------------------------------------------

        static Color Crop(CropKind kind, int x, int y)
        {
            if (y >= 16) return Leaf(kind, x >= 16, x & 15, y - 16);
            if (x < 16) return Fruit(kind, x, y);
            return Small(kind, (x >= 24 ? 1 : 0) + (y < 8 ? 2 : 0), x & 7, y & 7);
        }

        /// <summary>A leaf from its base (v = 0) to its tip (v = 15): a midrib, side veins and a paler rim.</summary>
        static Color Leaf(CropKind kind, bool young, int u, int v)
        {
            Color dark, mid, light, rib;
            switch (kind)
            {
                case CropKind.Beetroot: dark = Hex(0x24592a); mid = Hex(0x35793a); light = Hex(0x53994b); rib = Hex(0xb02a56); break;
                case CropKind.Kale: dark = Hex(0x1e4f42); mid = Hex(0x2f6d56); light = Hex(0x5f9c74); rib = Hex(0xa9cfa0); break;
                case CropKind.Onion: dark = Hex(0x35703c); mid = Hex(0x4d9148); light = Hex(0x7fb863); rib = Hex(0xa6d084); break;
                case CropKind.Beans: dark = Hex(0x33701f); mid = Hex(0x4c9130); light = Hex(0x74b448); rib = Hex(0xa8d06c); break;
                default: dark = Hex(0xa87c2a); mid = Hex(0xcfa03c); light = Hex(0xe8c763); rib = Hex(0xf6e094); break;   // ripe wheat is straw
            }
            if (young)
            {
                // Sprouts are a fresher green, whatever they become.
                Color fresh = kind == CropKind.Kale ? Hex(0x6fae72) : Hex(0x86c04e);
                if (kind == CropKind.Wheat) { dark = Hex(0x437f2c); mid = Hex(0x5d9c38); light = Hex(0x8cc052); rib = Hex(0xb4d877); }
                else { dark = Color.Lerp(dark, fresh, 0.35f); mid = Color.Lerp(mid, fresh, 0.45f); light = Color.Lerp(light, fresh, 0.5f); }
            }
            float side = Mathf.Abs(u - 7.5f);
            float grain = H(u, v, 1310 + (int)kind * 2 + (young ? 1 : 0));
            if (side < 1f) return Shade(rib, 0.9f + 0.15f * grain);
            Color c = Color.Lerp(dark, mid, 0.35f + 0.65f * grain);
            if (kind == CropKind.Kale)
            {
                // Curly: pale crinkles all over and a frilled, light edge.
                float curl = H(u / 2, v / 2, 1330);
                if (curl > 0.62f) c = Color.Lerp(c, light, 0.55f);
                if (side > 5.4f - 1.4f * H(0, v, 1331)) c = Color.Lerp(light, rib, 0.35f * grain);
                if (((int)side + v) % 5 == 0 && side < 5f) c = Color.Lerp(c, rib, 0.45f);
                return c;
            }
            if (kind == CropKind.Onion || kind == CropKind.Wheat) return Color.Lerp(c, light, (u % 4 == 1 ? 0.55f : 0.1f));   // long parallel veins
            if (((int)side + v * 2) % 8 == 0) return Color.Lerp(c, kind == CropKind.Beetroot ? rib : light, 0.55f);            // veins to the rim
            return side > 6f ? Color.Lerp(c, light, 0.6f) : v > 12 ? Color.Lerp(c, light, 0.25f) : c;
        }

        static Color Fruit(CropKind kind, int x, int y)
        {
            float grain = H(x, y, 1340 + (int)kind);
            switch (kind)
            {
                case CropKind.Beetroot:   // a dull purple skin with faint rings, darker toward the ground
                {
                    Color c = Color.Lerp(Hex(0x5e1230), Hex(0x97244e), 0.3f + 0.5f * grain + 0.02f * y);
                    if (y % 5 == 2 && grain > 0.3f) c = Shade(c, 0.8f);
                    return x > 3 && x < 7 && y > 7 && y < 13 ? Color.Lerp(c, Hex(0xd66f93), 0.5f) : c;
                }
                case CropKind.Onion:      // papery golden skin with vertical lines
                {
                    Color c = Color.Lerp(Hex(0xb8732c), Hex(0xe0a550), 0.25f + 0.6f * grain);
                    if (x % 4 == 1) c = Shade(c, 0.78f);
                    if (x % 4 == 3 && y > 4) c = Color.Lerp(c, Hex(0xf6d692), 0.55f);
                    return y > 12 ? Color.Lerp(c, Hex(0xe9d9ae), 0.5f) : c;
                }
                case CropKind.Beans:      // a pod: pale bumps where the beans are
                {
                    Color c = Color.Lerp(Hex(0x6fa534), Hex(0x9ccb52), 0.3f + 0.5f * grain);
                    float bump = Mathf.Abs((y % 5) - 2f);
                    if (bump < 1f && x > 3 && x < 12) c = Color.Lerp(c, Hex(0xdcef9c), 0.6f);
                    return x == 0 || x == 15 || (bump > 1.5f && grain > 0.4f) ? Shade(c, 0.76f) : c;
                }
                case CropKind.Wheat:      // an ear: kernels in a herringbone
                {
                    int fold = Mathf.Abs(x - 8), row = (y + fold / 2) % 4;
                    Color c = row == 0 ? Hex(0x9c6a22) : row == 3 ? Hex(0xf7dc85) : Color.Lerp(Hex(0xd9a63d), Hex(0xeec262), grain);
                    return fold < 1 ? Shade(c, 0.82f) : c;
                }
                default:                  // kale has no fruit: the heart of the plant
                    return Color.Lerp(Hex(0x5f9c74), Hex(0x9fce93), grain);
            }
        }

        // 0 stem, 1 accent, 2 accent2, 3 accent3.
        static Color Small(CropKind kind, int part, int x, int y)
        {
            float grain = 0.88f + 0.2f * H(x, y, 1350 + (int)kind * 4 + part);
            int rgb;
            switch (kind)
            {
                case CropKind.Beetroot: rgb = part == 0 ? 0xb02a56 : part == 1 ? 0x7a1c40 : part == 2 ? 0xd4527c : 0x4a1026; break;
                case CropKind.Kale: rgb = part == 0 ? 0x8fb98a : part == 1 ? 0x5c8a63 : part == 2 ? 0xcfe5b4 : 0x2b5a46; break;
                case CropKind.Onion: rgb = part == 0 ? 0xcfe0a0 : part == 1 ? 0xe9d9ae : part == 2 ? 0x8a5a24 : 0xf4f0dc; break;
                case CropKind.Beans: rgb = part == 0 ? 0x5e8f35 : part == 1 ? 0xf2eee2 : part == 2 ? 0xc9a5d8 : 0x3d6b22; break;
                default: rgb = part == 0 ? 0xd9b257 : part == 1 ? 0x7faa45 : part == 2 ? 0xf6e094 : 0xb88a34; break;
            }
            Color c = Shade(Hex(rgb), grain);
            return part == 0 && x % 4 == 0 ? Shade(c, 0.85f) : c;
        }
    }
}
