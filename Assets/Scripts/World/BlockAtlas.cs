using UnityEngine;

namespace Autonomia
{
    /// <summary>Builds the placeholder (deliberately plain) block texture atlas at runtime.</summary>
    public static class BlockAtlas
    {
        const int Tile = 16;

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

            for (int tile = 0; tile < BlockInfo.TileCount; tile++)
            {
                for (int y = 0; y < Tile; y++)
                {
                    for (int x = 0; x < Tile; x++)
                    {
                        Color baseColor;
                        switch (tile)
                        {
                            case 0: baseColor = grass; break;
                            case 1: baseColor = y >= Tile - 4 ? grass : dirt; break; // green strip on top of the side
                            case 2: baseColor = dirt; break;
                            default: baseColor = stone; break;
                        }
                        float v = 0.88f + (float)rng.NextDouble() * 0.24f;
                        tex.SetPixel(tile * Tile + x, y, new Color(baseColor.r * v, baseColor.g * v, baseColor.b * v, 1f));
                    }
                }
            }
            tex.Apply(false, false);
            return tex;
        }
    }
}
