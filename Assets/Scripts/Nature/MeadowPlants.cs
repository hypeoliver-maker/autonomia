using UnityEngine;

namespace Autonomia
{
    /// <summary>The wild flowers. Which one grows somewhere depends only on the place, so a meadow has patches of one kind.</summary>
    public enum FlowerKind { Poppy, Daisy, Cornflower, Buttercup, Lupine }

    /// <summary>
    /// Tall grass and flowers (BlockType.TallGrass, Flower and Wildflowers): soft painted plants that stand in the living grass and
    /// bend with it (Nature/GrassField.cs builds them, Resources/GrassWind.shader moves them). The chunk mesh leaves them out.
    /// Also how big a small plant really is, so you aim at the plant and not at the whole block it stands in.
    /// Everything here depends only on the block position.
    /// </summary>
    public static class MeadowPlants
    {
        public const int Flowers = 5;

        /// <summary>Drawn by the grass field. You can build over them, and water carries them off.</summary>
        public static bool Is(BlockType b) => b == BlockType.TallGrass || b == BlockType.Flower || b == BlockType.Wildflowers;

        static uint Hash(int x, int z, uint salt) => Noise.Mix(unchecked((uint)x * 73856093u ^ (uint)z * 83492791u ^ salt));

        internal static FlowerKind? Only;   // pictures of one kind (Look/AliveShot.cs)

        /// <summary>The nearest of a loose net of points, about 13 blocks apart, says which flower grows here.</summary>
        public static FlowerKind KindAt(int x, int z)
        {
            if (Only != null) return Only.Value;
            const int cell = 13;
            int cx = Mathf.FloorToInt(x / (float)cell), cz = Mathf.FloorToInt(z / (float)cell);
            float best = float.MaxValue; uint who = 0;
            for (int dx = -1; dx <= 1; dx++)
            for (int dz = -1; dz <= 1; dz++)
            {
                uint h = Hash(cx + dx, cz + dz, 0x51ed270bu);
                float px = (cx + dx + (h & 255) / 255f) * cell - x, pz = (cz + dz + ((h >> 8) & 255) / 255f) * cell - z, d = px * px + pz * pz;
                if (d < best) { best = d; who = h; }
            }
            return (FlowerKind)((who >> 16) % Flowers);
        }

        /// <summary>One stem of a flower block: where it stands in the block and how tall it is.</summary>
        public struct Stem { public float X, Z, High, Yaw, Size; public uint Own; }

        public static int Stems(BlockType b, int x, int z) => b == BlockType.Wildflowers ? 2 + (int)(Hash(x, z, 77u) % 2) : 3 + (int)(Hash(x, z, 77u) % 2);

        public static Stem StemOf(int x, int z, int i, FlowerKind kind)
        {
            uint h = Noise.Mix(Hash(x, z, 901u) + (uint)i * 0x9E3779B9u);
            float a = i * 2.4f + (h & 255) / 255f, r = i == 0 ? 0.05f : 0.17f + 0.10f * ((h >> 8) & 255) / 255f, t = ((h >> 16) & 255) / 255f;
            float low = kind == FlowerKind.Lupine ? 0.62f : kind == FlowerKind.Buttercup ? 0.26f : kind == FlowerKind.Daisy ? 0.30f : 0.38f;
            float more = kind == FlowerKind.Lupine ? 0.22f : 0.18f;
            return new Stem { X = 0.5f + Mathf.Cos(a) * r, Z = 0.5f + Mathf.Sin(a) * r, High = low + more * t, Yaw = ((h >> 4) & 255) / 255f * Mathf.PI * 2f, Size = 0.9f + 0.25f * ((h >> 20) & 15) / 15f, Own = h };
        }

        /// <summary>The space a small plant really fills, inside its block. False: it is not a small plant.</summary>
        public static bool Box(BlockType b, int x, int z, out Vector3 min, out Vector3 max)
        {
            float side = 0f, high = 0f;
            if (b == BlockType.TallGrass) { side = 0.20f; high = 0.62f; }
            else if (b == BlockType.Flower || b == BlockType.Wildflowers)
            {
                var kind = KindAt(x, z);
                side = 0.24f;
                for (int i = Stems(b, x, z) - 1; i >= 0; i--) high = Mathf.Max(high, StemOf(x, z, i, kind).High + 0.05f);
            }
            else if (b == BlockType.Reeds) { side = 0.16f; high = 0.80f; }
            else if (b == BlockType.CaveMushroom) { side = 0.14f; high = 0.45f; }
            else if (Crops.IsCrop(b))
            {
                int stage = Crops.Stage(b);
                float ripe = 0.46f;
                switch (Crops.Kind(b)) { case CropKind.Wheat: ripe = 0.88f; break; case CropKind.Beans: ripe = 0.68f; break; case CropKind.Kale: ripe = 0.56f; break; }
                side = 0.10f;
                high = stage == 3 ? ripe : stage == 2 ? ripe * 0.66f : 0.26f;
            }
            else { min = Vector3.zero; max = Vector3.one; return false; }
            min = new Vector3(side, 0f, side);
            max = new Vector3(1f - side, high, 1f - side);
            return true;
        }

        // ---- the pictures ---------------------------------------------------------------------------------------
        // One sheet of 256 x 128: the short tufts (row at 0), tall grass and lupines (at 32, 48 high), stems (at 80), flower heads (at 112).

        public const int SheetW = 256, SheetH = 128, Short = 6, Tall = 4;

        public static Rect ShortTuft(int i) => Part(i * 32, 0, 32, 32);
        public static Rect TallTuft(int i) => Part(i * 32, 32, 32, 48);
        public static Rect Lupine(int i) => Part(128 + i * 32, 32, 32, 48);
        public static Rect StemPicture(FlowerKind k) => Part((int)k * 32, 80, 32, 32);
        public static Rect Head(FlowerKind k, int i) => Part((int)k * 32 + i * 16, 112, 16, 16);
        static Rect Part(int x, int y, int w, int h) => new Rect((x + 0.02f) / SheetW, (y + 0.02f) / SheetH, (w - 0.04f) / SheetW, (h - 0.04f) / SheetH);

        static readonly Color Root = Rgb(0x2e3d1f), Green = Rgb(0x5e7436), Sunny = Rgb(0x9aa658), Seeds = Rgb(0x8d9455);
        static Color Rgb(int v) => new Color32((byte)(v >> 16), (byte)(v >> 8), (byte)v, 255);

        public static Texture2D Paint()
        {
            var px = new Color[SheetW * SheetH];
            for (int i = 0; i < px.Length; i++) { px[i] = Green; px[i].a = 0f; }
            void Dot(int left, int bottom, int w, int h, int x, int y, Color c)
            {
                if (x < 0 || y < 0 || x >= w || y >= h) return;
                c.a = 1f;
                px[(bottom + y) * SheetW + left + x] = c;
            }

            // Short tufts: thin leaning blades, dark at the root and sunny at the tip. Only the last kind carries a few soft seed heads.
            for (int kind = 0; kind < Short; kind++)
                Blades(new System.Random(51 + kind * 7), 13, 4, 12f, 31f, 11f, kind == Short - 1 ? 2 : 0, 32, (x, y, c) => Dot(kind * 32, 0, 32, 32, x, y, c));
            // Tall grass: longer blades that hang over at the end.
            for (int kind = 0; kind < Tall; kind++)
                Blades(new System.Random(311 + kind * 13), 15, 5, 24f, 47f, 17f, kind == 1 ? 3 : kind == 3 ? 2 : 0, 48, (x, y, c) => Dot(kind * 32, 32, 32, 48, x, y, c));

            for (int k = 0; k < Flowers; k++)
            {
                var kind = (FlowerKind)k;
                if (kind == FlowerKind.Lupine) continue;
                PaintStem(kind, (x, y, c) => Dot(k * 32, 80, 32, 32, x, y, c));
                for (int i = 0; i < 2; i++) PaintHead(kind, i, (x, y, c) => Dot(k * 32 + i * 16, 112, 16, 16, x, y, c));
            }
            for (int i = 0; i < 2; i++) PaintLupine(i, (x, y, c) => Dot(128 + i * 32, 32, 32, 48, x, y, c));

            var tex = new Texture2D(SheetW, SheetH, TextureFormat.RGBA32, false) { name = "Meadow", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        delegate void Brush(int x, int y, Color c);

        static void Blades(System.Random rng, int fewest, int spread, float low, float high, float sway, int heads, int size, Brush dot)
        {
            const int w = 32;
            float R() => (float)rng.NextDouble();
            int blades = fewest + rng.Next(spread);
            for (int b = 0; b < blades; b++)
            {
                float x = 3f + (w - 6f) * (b + 0.5f) / blades + R() * 2f - 1f;
                float lean = (R() - 0.5f) * sway + (x - w / 2f) * 0.28f;
                float tall = Mathf.Lerp(low, high, R()) * (1f - 0.25f * Mathf.Abs(x - w / 2f) / (w / 2f));
                float tone = 0.86f + 0.26f * R();
                bool seeds = heads > 0 && b % (blades / heads) == blades / heads / 2;
                if (seeds) { tall = high; lean *= 0.5f; }
                for (int y = 0; y < (int)tall; y++)
                {
                    float t = y / tall;
                    int cx = Mathf.RoundToInt(x + lean * t * t);
                    Color c = t < 0.45f ? Color.Lerp(Root, Green, t / 0.45f) : Color.Lerp(Green, Sunny, (t - 0.45f) / 0.55f * 0.7f);
                    bool head = seeds && t > 0.80f;
                    if (head) c = Color.Lerp(c, Seeds, 0.8f) * (y % 2 == 0 ? 1.06f : 0.94f);
                    c *= tone;
                    int wide = t < 0.5f || head && y % 2 == 0 && t < 0.95f ? 2 : 1;
                    for (int k = 0; k < wide; k++) dot(cx + k, y, k == 1 ? c * 0.84f : c);
                }
            }
        }

        static void PaintStem(FlowerKind kind, Brush dot)
        {
            Color dark = Rgb(0x35502a), leaf = Rgb(0x567a35), light = Rgb(0x7d9d4a);
            // The stem ends in the middle of the top edge, right under the head.
            for (int y = 0; y < 32; y++)
            {
                float t = y / 31f;
                int x = 15 + Mathf.RoundToInt(Mathf.Sin(t * 3.1f) * (kind == FlowerKind.Poppy ? 1.6f : 0.8f));
                dot(x, y, Color.Lerp(dark, leaf, t)); dot(x + 1, y, Color.Lerp(leaf, light, t * 0.7f));
            }
            void Leaf(int y0, int dir, int length, int wide)
            {
                for (int i = 1; i <= length; i++)
                {
                    float t = i / (float)length;
                    int x = 15 + (dir > 0 ? 1 : 0) + dir * i, y = y0 + Mathf.RoundToInt(length * 0.55f * Mathf.Sin(t * 2.0f));
                    int w = Mathf.Max(1, Mathf.RoundToInt(wide * Mathf.Sin(Mathf.PI * Mathf.Min(1f, 0.18f + t * 0.82f))));
                    for (int k = 0; k < w; k++) dot(x, y + k - w / 2, Color.Lerp(k == 0 ? dark : leaf, light, 0.55f * t));
                }
            }
            switch (kind)
            {
                case FlowerKind.Poppy: Leaf(3, 1, 9, 3); Leaf(5, -1, 8, 3); Leaf(11, 1, 6, 2); break;
                case FlowerKind.Daisy: Leaf(1, 1, 10, 4); Leaf(1, -1, 10, 4); Leaf(3, -1, 6, 3); break;
                case FlowerKind.Cornflower: Leaf(4, 1, 8, 1); Leaf(9, -1, 9, 1); Leaf(15, 1, 7, 1); Leaf(2, -1, 6, 1); break;
                default: Leaf(2, 1, 8, 4); Leaf(4, -1, 9, 4); Leaf(13, 1, 5, 2); break;
            }
        }

        /// <summary>A flower from above: petals round a middle, darker toward it, with a light rim and a shadow between two petals.</summary>
        static void PaintHead(FlowerKind kind, int variant, Brush dot)
        {
            int petals; float deep, turn = variant * 0.37f; Color inner, outer, rim, eye, eyeRing; float eyeSize;
            switch (kind)
            {
                case FlowerKind.Poppy: petals = 4; deep = 0.16f; inner = Rgb(0x8e1717); outer = Rgb(0xd0301f); rim = Rgb(0xf0684a); eye = Rgb(0xa9b86a); eyeRing = Rgb(0x2a1418); eyeSize = 2.6f; break;
                case FlowerKind.Daisy: petals = variant == 0 ? 10 : 11; deep = 0.42f; inner = Rgb(0xd7d9dc); outer = Rgb(0xf6f5ef); rim = Rgb(0xffffff); eye = Rgb(0xf7c63a); eyeRing = Rgb(0xd9942a); eyeSize = 2.7f; break;
                case FlowerKind.Cornflower: petals = 8; deep = 0.46f; inner = Rgb(0x3a3fb0); outer = Rgb(0x4f74e6); rim = Rgb(0x8fb0ff); eye = Rgb(0x6a3aa0); eyeRing = Rgb(0x40246e); eyeSize = 2.2f; break;
                default: petals = 5; deep = 0.24f; inner = Rgb(0xe09a12); outer = Rgb(0xfbcb2c); rim = Rgb(0xffe77a); eye = Rgb(0xc9b13a); eyeRing = Rgb(0xb27a14); eyeSize = 2.0f; break;
            }
            for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                float dx = x - 7.5f, dy = y - 7.5f, r = Mathf.Sqrt(dx * dx + dy * dy), a = Mathf.Atan2(dy, dx) + turn;
                float wave = Mathf.Abs(Mathf.Cos(a * petals * 0.5f)), edge = 7.9f * (1f - deep * (1f - Mathf.Pow(wave, 0.7f)));
                if (kind == FlowerKind.Cornflower && ((x * 7 + y * 13 + variant) & 3) == 0) edge -= 1.1f;   // frayed
                if (r > edge) continue;
                Color c;
                if (r < eyeSize - 1f) c = eye;
                else if (r < eyeSize) c = eyeRing;
                else
                {
                    float t = Mathf.InverseLerp(eyeSize, edge, r);
                    c = t < 0.8f ? Color.Lerp(inner, outer, t / 0.55f) : Color.Lerp(outer, rim, (t - 0.8f) / 0.2f);
                    if (wave < 0.24f) c *= 0.80f;                                        // between two petals
                    c *= 0.97f + 0.06f * ((x * 5 + y * 3) % 3) / 2f;
                    if (kind == FlowerKind.Poppy && r < eyeSize + 1.1f) c = Color.Lerp(c, eyeRing, 0.6f);
                }
                dot(x, y, c);
            }
        }

        /// <summary>A lupine from the side: a tall spire of small flowers, blue-violet at the foot and pink at the tip, over a ring of leaves.</summary>
        static void PaintLupine(int variant, Brush dot)
        {
            Color dark = Rgb(0x35502a), leaf = Rgb(0x567a35), light = Rgb(0x86a552);
            Color low = variant == 0 ? Rgb(0x5a3fb2) : Rgb(0x8a3f9e), high = variant == 0 ? Rgb(0xb58cf0) : Rgb(0xf0a0cc), tip = Rgb(0xb9c987);
            for (int y = 0; y < 44; y++) { dot(15, y, dark); dot(16, y, leaf); }
            for (int i = 0; i < 7; i++)
            {
                float a = Mathf.Lerp(-0.25f, Mathf.PI + 0.25f, i / 6f);
                for (int k = 1; k < 13; k++)
                {
                    float t = k / 12f;
                    int x = 16 + Mathf.RoundToInt(Mathf.Cos(a) * k * 1.05f), y = 6 + Mathf.RoundToInt(Mathf.Sin(a) * k * 0.75f - t * t * 2f);
                    dot(x, y, Color.Lerp(leaf, light, t)); if (t > 0.25f && t < 0.85f) dot(x, y - 1, dark);
                }
            }
            for (int y = 17; y < 47; y++)
            {
                float t = (y - 17) / 29f, half = Mathf.Lerp(5.6f, 0.9f, Mathf.Pow(t, 1.25f));
                int row = (y - 17) / 3, phase = (y - 17) % 3;
                if (phase == 2) half -= 1.3f;       // a little air between two rings of flowers
                for (int x = Mathf.CeilToInt(15.5f - half); x <= 15.5f + half; x++)
                {
                    Color c = t > 0.88f ? tip : Color.Lerp(low, high, t * 1.05f);
                    bool lit = (x + row) % 3 == 0;
                    c = lit ? Color.Lerp(c, Color.white, 0.35f) : (x + row) % 3 == 1 ? c : c * 0.80f;
                    if (phase == 0) c *= 0.88f;
                    dot(x, y, c);
                }
            }
        }
    }
}
