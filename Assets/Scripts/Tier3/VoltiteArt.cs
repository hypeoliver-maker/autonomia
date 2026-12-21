using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The Voltite block's texture (Oliver, 21 Dec 2026: "white, like crystal, and it should illuminate a little bit"):
    /// a cluster of white crystal shards with pale blue facets in dark rock. Painted into the block atlas
    /// (World/BlockAtlas.cs, Create) at BlockInfo.VoltiteTile.
    ///
    /// Voltite glows (BlockInfo.Glows), so the mesher draws it at full brightness even in a dark tunnel. The rock between
    /// the crystals is painted dark for that reason: lit at full brightness it still reads as shadowed stone, and the
    /// white crystals stand out from far away.
    /// </summary>
    public static class VoltiteArt
    {
        /// <summary>One crystal shard: a long six-sided prism seen from the side, from base (x0, y0) to tip.</summary>
        struct Shard
        {
            public float X, Y, Angle, Length, Width;
            public Shard(float x, float y, float angleDeg, float length, float width)
            { X = x; Y = y; Angle = angleDeg * Mathf.Deg2Rad; Length = length; Width = width; }
        }

        // A cluster growing out of the lower left, a second from the upper right, and small chips, on a 32 x 32 tile.
        // The shards cross the tile edges a little less than a block, so faces next to each other don't line up.
        static readonly Shard[] Shards =
        {
            new Shard(5f, 3f, 62f, 21f, 4.2f),
            new Shard(8f, 2f, 38f, 16f, 3.4f),
            new Shard(3f, 7f, 84f, 14f, 3.0f),
            new Shard(28f, 30f, 236f, 19f, 4.0f),
            new Shard(30f, 26f, 205f, 13f, 3.0f),
            new Shard(24f, 31f, 262f, 11f, 2.6f),
            new Shard(27f, 6f, 118f, 9f, 2.4f),
            new Shard(6f, 27f, 320f, 8f, 2.2f),
            new Shard(17f, 15f, 20f, 7f, 2.0f),
        };

        static readonly Color RockDark = new Color(0.07f, 0.08f, 0.11f), RockLight = new Color(0.19f, 0.21f, 0.26f);
        static readonly Color Glow = new Color(0.62f, 0.80f, 0.98f);
        static readonly Color FaceLit = new Color(0.99f, 0.99f, 1.00f), FaceMid = new Color(0.84f, 0.90f, 0.98f),
                              FaceShade = new Color(0.62f, 0.73f, 0.90f), Edge = new Color(0.40f, 0.50f, 0.70f);

        public static void PaintInto(Color32[] pixels, int size)
        {
            int tile = BlockInfo.VoltiteTile;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var c = Pixel(x * 32f / size, y * 32f / size);
                    c.a = 1f;
                    pixels[y * size * BlockInfo.TileCount + tile * size + x] = c;
                }
        }

        /// <summary>The colour at (x, y) in a 32 x 32 tile, lower left origin.</summary>
        public static Color Pixel(float x, float y)
        {
            // Rock: dark slate in broken planes, with a faint blue halo near the crystals (their light on the stone).
            float plane = BlockAtlas.Hash((int)(x / 4f), (int)(y / 3f), 961), fine = BlockAtlas.Hash((int)x, (int)y, 962);
            Color rock = Color.Lerp(RockDark, RockLight, Mathf.Floor((plane * 0.7f + fine * 0.3f) * 4f) / 3f);
            float near = float.MaxValue;
            foreach (var s in Shards)
            {
                float dx = Mathf.Cos(s.Angle), dy = Mathf.Sin(s.Angle);
                float px = x + 0.5f - s.X, py = y + 0.5f - s.Y;
                float along = px * dx + py * dy, across = -px * dy + py * dx;
                if (along < -1f || along > s.Length + 1f) { near = Mathf.Min(near, Mathf.Sqrt(px * px + py * py)); continue; }
                // Half width: full along the body, narrowing to a point over the last third (the tip).
                float t = along / s.Length;
                float half = s.Width * (t < 0.66f ? 1f : Mathf.Max(0f, (1f - t) / 0.34f));
                float out_ = Mathf.Abs(across) - half;
                near = Mathf.Min(near, Mathf.Max(0f, out_));
                if (out_ > 0f) continue;
                if (out_ > -0.9f) return Edge;                                  // the dark rim of the shard
                // Three facets across the prism: a lit face, the middle face and the shaded face.
                float k = across / Mathf.Max(0.01f, half);
                Color face = k < -0.33f ? FaceLit : k < 0.33f ? FaceMid : FaceShade;
                if (t > 0.66f && k < 0.2f) face = FaceLit;                         // the bright tip
                if (Mathf.Abs(k + 0.62f) < 0.12f && t < 0.62f) return Color.white; // a glint along the lit edge
                return face;
            }
            float halo = Mathf.Clamp01(1f - near / 4.5f);
            return Color.Lerp(rock, Glow, halo * halo * 0.45f);
        }
    }
}
