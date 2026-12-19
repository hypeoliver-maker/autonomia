using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Placeholder textures for the biome blocks, painted into the block atlas (BlockAtlas.Create) at
    /// BlockInfo.BiomeTileStart: ice, basalt, polished basalt, basalt bricks, cactus side, cactus top, flower.
    /// </summary>
    public static class BiomeTiles
    {
        static float H(int x, int y, int salt) => BlockAtlas.Hash(x, y, salt);

        static Color Shade(Color c, float f) => new Color(Mathf.Clamp01(c.r * f), Mathf.Clamp01(c.g * f), Mathf.Clamp01(c.b * f), c.a);

        public static void PaintInto(Color32[] pixels, int size)
        {
            for (int t = 0; t < BlockInfo.BiomeTiles; t++)
            {
                int tile = BlockInfo.BiomeTileStart + t;
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        var c = Pixel(t, x, y, size);
                        c.a = 1f;
                        pixels[y * size * BlockInfo.TileCount + tile * size + x] = c;
                    }
            }
        }

        static Color Pixel(int t, int x, int y, int n)
        {
            float noise = H(x / 2, y / 2, 700 + t), fine = H(x, y, 720 + t);
            switch (t)
            {
                case 0:   // ice: pale blue, lighter towards the top, a few white cracks
                {
                    var c = Color.Lerp(new Color(0.62f, 0.80f, 0.93f), new Color(0.80f, 0.91f, 0.98f), y / (float)n);
                    bool crack = Mathf.Abs((x + y * 0.6f) % 13f - 6f) < 0.5f && H(x / 4, y / 4, 731) > 0.45f
                              || Mathf.Abs((x * 0.4f - y) % 17f - 8f) < 0.5f && H(x / 5, y / 5, 733) > 0.5f;
                    return crack ? new Color(0.95f, 0.98f, 1f) : Shade(c, 0.96f + 0.08f * noise);
                }
                case 1:   // basalt: dark blue-grey, rough, small gas bubbles
                {
                    var c = Shade(new Color(0.22f, 0.22f, 0.25f), 0.8f + 0.35f * noise + 0.1f * fine);
                    return fine > 0.93f ? new Color(0.10f, 0.10f, 0.11f) : c;
                }
                case 2:   // polished basalt: smooth and dark with a lighter rim and a soft sheen
                {
                    int edge = Mathf.Min(Mathf.Min(x, n - 1 - x), Mathf.Min(y, n - 1 - y));
                    var c = Shade(new Color(0.20f, 0.21f, 0.24f), 0.95f + 0.06f * noise + 0.12f * Mathf.Clamp01(1f - Mathf.Abs(x - y) / (n * 0.35f)));
                    return edge == 0 ? new Color(0.12f, 0.12f, 0.14f) : edge == 1 ? new Color(0.32f, 0.33f, 0.37f) : c;
                }
                case 3:   // basalt bricks: two rows of bricks, offset, with dark joints
                {
                    int row = y / (n / 4), bw = n / 2, off = row % 2 == 0 ? 0 : bw / 2;
                    bool joint = y % (n / 4) == 0 || (x + off) % bw == 0;
                    var c = Shade(new Color(0.25f, 0.25f, 0.28f), 0.85f + 0.25f * H((x + off) / bw, row, 740) + 0.12f * fine);
                    return joint ? new Color(0.10f, 0.10f, 0.12f) : c;
                }
                case 4:   // cactus side: green ribs running up, pale spines
                {
                    float rib = Mathf.Abs(Mathf.Sin(x * Mathf.PI / (n / 4f)));
                    var c = Color.Lerp(new Color(0.18f, 0.40f, 0.16f), new Color(0.36f, 0.62f, 0.26f), rib);
                    bool spine = rib > 0.95f && y % 6 == 2;
                    return spine ? new Color(0.92f, 0.90f, 0.70f) : Shade(c, 0.92f + 0.12f * noise);
                }
                case 5:   // cactus top: rings round a pale middle
                {
                    float dx = x - n / 2f + 0.5f, dy = y - n / 2f + 0.5f, d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d < 2.5f) return new Color(0.80f, 0.86f, 0.55f);
                    float ring = Mathf.Abs(Mathf.Sin(d * 0.8f));
                    return Shade(Color.Lerp(new Color(0.20f, 0.44f, 0.17f), new Color(0.38f, 0.64f, 0.28f), ring), 0.92f + 0.1f * noise);
                }
                default:  // flower: red petals round a yellow middle
                {
                    float dx = x - n / 2f + 0.5f, dy = y - n / 2f + 0.5f, d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d < n * 0.16f) return new Color(0.98f, 0.82f, 0.20f);
                    float petal = Mathf.Abs(Mathf.Cos(Mathf.Atan2(dy, dx) * 2.5f));
                    return Shade(Color.Lerp(new Color(0.75f, 0.12f, 0.18f), new Color(0.98f, 0.42f, 0.45f), petal), 0.9f + 0.12f * fine);
                }
            }
        }
    }
}
