using UnityEngine;

namespace Autonomia
{
    /// <summary>Builds the placeholder (deliberately plain) block texture atlas at runtime.</summary>
    public static class BlockAtlas
    {
        const int Tile = 16;

        // Fleck colors for tiles 8..16: coal, iron, copper, tin, zinc, nickel, gold, cobaltine, uranium.
        static readonly Color[] OreColors =
        {
            new Color(0.08f, 0.08f, 0.09f),
            new Color(0.80f, 0.60f, 0.48f),
            new Color(0.85f, 0.48f, 0.25f),
            new Color(0.82f, 0.84f, 0.86f),
            new Color(0.62f, 0.72f, 0.76f),
            new Color(0.62f, 0.70f, 0.60f),
            new Color(0.96f, 0.82f, 0.20f),
            new Color(0.15f, 0.35f, 0.90f),
            new Color(0.45f, 0.90f, 0.25f),
        };

        public static Texture2D Create()
        {
            var tex = new Texture2D(Tile * BlockInfo.TileCount, Tile, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "BlockAtlas",
            };

            var rng = new System.Random(1234);
            var grass = new Color(0.33f, 0.62f, 0.22f);
            var dirt = new Color(0.45f, 0.30f, 0.17f);
            var stone = new Color(0.50f, 0.50f, 0.52f);
            var water = new Color(0.20f, 0.42f, 0.78f);
            var sand = new Color(0.86f, 0.80f, 0.56f);
            var clay = new Color(0.60f, 0.63f, 0.70f);
            var snow = new Color(0.94f, 0.96f, 1.00f);
            var softStone = new Color(0.62f, 0.58f, 0.50f);  // warm, sandy grey: the top layer
            var hardStone = new Color(0.27f, 0.27f, 0.31f);  // dark blue-grey: the bottom layer

            for (int tile = 0; tile < BlockInfo.TileCount; tile++)
            {
                for (int y = 0; y < Tile; y++)
                {
                    for (int x = 0; x < Tile; x++)
                    {
                        Color baseColor;
                        float spread = 0.24f;
                        if (tile >= 8 && tile <= 16)
                        {
                            // Ore: stone with a few colored flecks (deterministic per pixel).
                            bool fleck = ((x * 7 + y * 13 + tile * 5) % 11) < 3 && ((x + y * 3 + tile) % 4) != 0;
                            baseColor = fleck ? OreColors[tile - 8] : stone;
                            spread = fleck ? 0.10f : 0.24f;
                            float ov = 1f - spread / 2f + (float)rng.NextDouble() * spread;
                            tex.SetPixel(tile * Tile + x, y, new Color(baseColor.r * ov, baseColor.g * ov, baseColor.b * ov, 1f));
                            continue;
                        }
                        if (tile == 17)
                        {
                            // Clay kiln: fired terracotta bricks with dark mortar lines.
                            bool mortar = y % 4 == 0 || (x + (y / 4 % 2) * 4) % 8 == 0;
                            baseColor = mortar ? new Color(0.30f, 0.17f, 0.12f) : new Color(0.72f, 0.38f, 0.22f);
                            spread = 0.12f;
                            float kv = 1f - spread / 2f + (float)rng.NextDouble() * spread;
                            tex.SetPixel(tile * Tile + x, y, new Color(baseColor.r * kv, baseColor.g * kv, baseColor.b * kv, 1f));
                            continue;
                        }
                        switch (tile)
                        {
                            case 0: baseColor = grass; break;
                            case 1: baseColor = y >= Tile - 4 ? grass : dirt; break; // green strip on top of the side
                            case 2: baseColor = dirt; break;
                            case 3: baseColor = stone; break;
                            case 4: baseColor = water; spread = 0.12f; break;
                            case 5: baseColor = sand; spread = 0.12f; break;
                            case 6: baseColor = clay; spread = 0.14f; break;
                            case 7: baseColor = snow; spread = 0.06f; break;
                            case 18: baseColor = softStone; spread = 0.22f; break;
                            case 19: baseColor = hardStone; spread = 0.30f; break;
                            default: baseColor = stone; break;
                        }
                        float v = 1f - spread / 2f + (float)rng.NextDouble() * spread;
                        tex.SetPixel(tile * Tile + x, y, new Color(baseColor.r * v, baseColor.g * v, baseColor.b * v, 1f));
                    }
                }
            }
            tex.Apply(false, false);
            return tex;
        }
    }
}
