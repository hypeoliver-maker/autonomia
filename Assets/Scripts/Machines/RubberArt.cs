using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Block atlas tiles of the rubber line: liquid rubber, and the automatic tree tap's four swatches (AddBox in
    /// World/ChunkMesher.cs samples a quarter each). The extractor's front is in World/MachinePanels.cs with the other machines.
    /// </summary>
    public static class RubberArt
    {
        static readonly Color Milk = new Color(0.93f, 0.89f, 0.76f), MilkShade = new Color(0.82f, 0.76f, 0.60f);

        public static void PaintInto(Color32[] pixels, int size)
        {
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    Put(BlockInfo.LiquidRubberTile, Liquid(x, y));
                    Put(BlockInfo.AutoTapTile, Swatch(x, y, size / 2));

                    void Put(int tile, Color c)
                    {
                        c.a = 1f;
                        pixels[y * size * BlockInfo.TileCount + tile * size + x] = c;
                    }
                }
        }

        // Thick and milky: slow, wide folds.
        static Color Liquid(int x, int y)
        {
            float fold = Mathf.Sin((x + 3f * Mathf.Sin(y * Mathf.PI / 8f)) * Mathf.PI / 8f) * 0.5f + 0.5f;
            var c = Color.Lerp(MilkShade, Milk, 0.35f + 0.65f * fold);
            return c * (0.98f + 0.04f * BlockAtlas.Hash(x, y, 971));
        }

        // Upper left steel, upper right copper, lower left dark iron, lower right liquid rubber (the gauge glass).
        static Color Swatch(int x, int y, int half)
        {
            bool right = x >= half, top = y >= half;
            float grain = 0.93f + 0.12f * BlockAtlas.Hash(x / 2, y, 972);
            if (top) return (right ? new Color(0.76f, 0.44f, 0.22f) : new Color(0.60f, 0.65f, 0.67f)) * grain;
            return right ? Liquid(x, y) : new Color(0.22f, 0.25f, 0.28f) * grain;
        }
    }
}
