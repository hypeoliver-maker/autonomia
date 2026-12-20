using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Textures for the biome blocks, painted into the block atlas (BlockAtlas.Create) at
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

        internal static Color Pixel(int t, int x, int y, int n)
        {
            float noise = H(x / 2, y / 2, 700 + t), fine = H(x, y, 720 + t);
            // The one-block icons keep their silhouettes. On terrain, bend the
            // fractures and vesicles through a continuous field across the sheet.
            if (n > BlockAtlas.Size)
            {
                int dx = Mathf.RoundToInt(BlockAtlas.Field(x, y, 8, 8, 733, n) * 7);
                int dy = Mathf.RoundToInt(BlockAtlas.Field(x, y, 16, 8, 735, n) * 9);
                float flecks = BlockAtlas.Field(x, y, 2, 2, 700 + t, n);
                if (t == 0)
                {
                    float plane = BlockAtlas.Field(x + dx, y + dy, 16, 16, 732, n);
                    float depth = .65f * plane + .35f * flecks;
                    Color c = Color.Lerp(new Color32(104, 152, 179, 255), new Color32(203, 225, 230, 255), depth);
                    if (Mathf.Abs(plane - .48f) < .017f && flecks > .25f) return new Color32(220, 237, 235, 255);
                    if (plane > .50f && plane < .53f) return Shade(c, .89f);
                    return fine > .973f ? Color.Lerp(c, Color.white, .58f) : c;
                }
                float slab = BlockAtlas.Field(x + dx, y + dy, 8, 4, 711, n);
                Color stone = Color.Lerp(new Color32(39, 38, 47, 255), new Color32(83, 83, 89, 255),
                    .66f * Mathf.Floor(slab * 6) / 5 + .34f * flecks);
                if (slab > .38f && slab < .44f) stone = Shade(stone, .72f);
                if (fine > .944f) return Shade(stone, .53f);
                return H(x, (y + 1) % n, 721) > .944f ? Shade(stone, 1.3f) : stone;
            }
            switch (t)
            {
                case 0:   // trapped air, pale fracture lips and a deeper blue below the ice
                {
                    int bend = Mathf.RoundToInt(H(x / 4, y / 4, 733) * 2);
                    int plane = (x + (y * 3) / 4 + bend) % 17;
                    float depth = .34f * H(x / 8, y / 8, 732) + .29f * noise + .37f * plane / 16f;
                    Color c = Color.Lerp(new Color32(104, 152, 179, 255), new Color32(203, 225, 230, 255), depth);
                    if (plane == 0 && noise > .24f) return new Color32(220, 237, 235, 255);
                    if (plane == 1) return Shade(c, .88f);
                    if (fine > .973f || ((2 * x - y + 68) % 19 == 0 && H(x / 6, y / 5, 739) > .73f))
                        c = Color.Lerp(c, Color.white, .58f);
                    return c;
                }
                case 1:   // basalt: uneven dark plates and small pairs of vesicles
                {
                    int u = x + (int)(3 * H(x / 8, y / 5, 735));
                    int v = y + u / 3;
                    float plate = H(u / 6, v / 5, 711);
                    var c = Color.Lerp(new Color32(39, 38, 47, 255), new Color32(83, 83, 89, 255), .66f * plate + .34f * noise);
                    if (v % 5 == 0 && plate < .55f) c = Shade(c, .72f);
                    if (fine > .944f) return Shade(c, .53f);
                    if (H(x, y + 1, 721) > .944f) return Shade(c, 1.3f);
                    return c;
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
                case 4:   // blue - green waxy ribs, ochre thorns on alternating ridges
                {
                    int u = x % 8;
                    int v = (y + (x / 8) * 4) % 8;
                    float rib = u < 3 ? u * .32f : (8 - u) * .19f;
                    var c = Color.Lerp(new Color32(35, 70, 50, 255), new Color32(119, 152, 70, 255), rib);
                    if (u == 3 && v == 3) return new Color32(232, 206, 142, 255);
                    if (u == 4 && v == 4) return new Color32(189, 175, 99, 255);
                    if ((u == 3 || u == 4) && v == 2) return Shade(c, .54f);
                    return Shade(c, .91f + .13f * noise + .04f * fine);
                }
                case 5:   // cut cactus: scalloped skin and a moist fibrous heart
                {
                    float dx = x + .5f - n / 2f, dy = y + .5f - n / 2f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float rib = Mathf.Cos(Mathf.Atan2(dy, dx) * 12);
                    float r = d + rib * 1.35f;
                    Color c = r > 14 ? new Color32(45, 83, 50, 255) : r > 11 ? new Color32(99, 138, 63, 255) :
                              d < 3 ? new Color32(205, 205, 127, 255) : new Color32(158, 181, 92, 255);
                    return Shade(c, .89f + .13f * noise + .06f * rib);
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
