using UnityEngine;

namespace Autonomia
{
    /// <summary>Moon dust, moon rock and the two faces of the launch platform, painted into the block atlas (BlockAtlas.Create).</summary>
    public static class MoonArt
    {
        static float H(int x, int y, int salt) => BlockAtlas.Hash(x, y, salt);

        public static void PaintInto(Color32[] pixels, int size)
        {
            for (int t = 0; t < 4; t++)
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        int px = x * 32 / size, py = y * 32 / size;
                        pixels[y * size * BlockInfo.TileCount + (BlockInfo.MoonTileStart + t) * size + x] = t == 0 ? Dust(px, py) : t == 1 ? Rock(px, py) : Pad(px, py, t == 2);
                    }
        }

        static Color Grey(float v) => new Color(v, v * 0.995f, v * 1.0f, 1f);

        // Fine dust: soft patches, a few pits with a light lower rim.
        static Color Dust(int x, int y)
        {
            float v = 0.31f + 0.05f * H(x / 5, y / 4, 1401) + 0.05f * H(x / 2, y / 2, 1402) + 0.05f * H(x, y, 1403);
            foreach (var p in new[] { new Vector3Int(9, 10, 3), new Vector3Int(23, 22, 2) })
            {
                float d = Mathf.Sqrt((x - p.x) * (x - p.x) + (y - p.y) * (y - p.y));
                if (d < p.z - 0.6f) v *= 0.92f;
                else if (d < p.z + 0.5f) v *= y < p.y ? 1.06f : 0.96f;
            }
            return Grey(v);
        }

        // Packed rock: broken layers and dark seams.
        static Color Rock(int x, int y)
        {
            int row = (y + (int)(3f * H(x / 6, 0, 1411))) / 7;
            float v = 0.23f + 0.07f * H(row, x / 9, 1412) + 0.06f * H(x / 2, y / 2, 1413) + 0.04f * H(x, y, 1414);
            if ((y + (int)(3f * H(x / 6, 0, 1411))) % 7 == 0 && H(x / 3, row, 1415) > 0.25f) v *= 0.66f;
            return Grey(v);
        }

        // Launch platform: a dark steel plate, bolts, and yellow and black stripes along the edge.
        static Color Pad(int x, int y, bool top)
        {
            float n = 0.95f + 0.1f * H(x, y, 1421);
            int edge = Mathf.Min(Mathf.Min(x, 31 - x), top ? Mathf.Min(y, 31 - y) : 31 - y);
            if (edge < 1) return new Color(0.12f, 0.12f, 0.14f);
            if (edge < 4 && (top || 31 - y < 4)) return ((x + y) / 4 % 2 == 0 ? new Color(0.86f, 0.66f, 0.12f) : new Color(0.13f, 0.13f, 0.14f)) * n;
            if (top && (Mathf.Abs(x - 7) < 1.5f || Mathf.Abs(x - 24) < 1.5f) && (Mathf.Abs(y - 7) < 1.5f || Mathf.Abs(y - 24) < 1.5f)) return new Color(0.62f, 0.64f, 0.68f) * n;
            float v = 0.30f + 0.03f * H(x / 8, y, 1422);
            if (!top && y % 10 == 0 || top && (x == 16 || y == 16)) v *= 0.7f;
            return new Color(v, v * 1.02f, v * 1.08f, 1f) * n;
        }
    }
}
