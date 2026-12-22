using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The pictures of the tier 2 pipes (Pipes update, 22 Dec 2026), painted into the block atlas after the moon tiles
    /// (BlockInfo.PipeTileStart): valve, sorting, gold, teleport pipe, teleport power cable. Like the plain item pipe they are an
    /// open frame: a thin bright rim round every face and nothing in between, so you see straight through them and the items
    /// inside. Each has its own colour and, in the middle of the tile, a solid patch: a valve's orange arrow, a sorting pipe's
    /// white gem, a teleport pipe's glowing portal (the mesher uses the patch for the valve's arrow too).
    /// </summary>
    public static class PipeArt
    {
        // Rim colours: light edge, body, dark outline; patch colour.
        static readonly Color[] Rim = { new Color(0.62f, 0.78f, 0.94f), new Color(0.50f, 0.90f, 0.92f), new Color(1f, 0.86f, 0.40f), new Color(0.76f, 0.58f, 1f), new Color(0.92f, 0.62f, 1f) };
        static readonly Color[] Body = { new Color(0.28f, 0.46f, 0.70f), new Color(0.16f, 0.58f, 0.64f), new Color(0.80f, 0.56f, 0.12f), new Color(0.40f, 0.22f, 0.70f), new Color(0.42f, 0.22f, 0.66f) };
        static readonly Color[] Patch = { new Color(0.98f, 0.55f, 0.12f), new Color(0.96f, 0.98f, 1f), new Color(1f, 0.95f, 0.62f), new Color(0.35f, 0.95f, 0.98f), new Color(1f, 0.82f, 0.30f) };

        public static void PaintInto(Color32[] pixels, int size)
        {
            for (int t = 0; t < BlockInfo.PipeTiles; t++)
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        int u = x * 32 / size, v = y * 32 / size;   // the picture is drawn on 32 x 32 whatever the atlas size
                        pixels[y * size * BlockInfo.TileCount + (BlockInfo.PipeTileStart + t) * size + x] = Pixel(t, u, v);
                    }
        }

        static Color32 Pixel(int t, int u, int v)
        {
            int edge = Mathf.Min(Mathf.Min(u, 31 - u), Mathf.Min(v, 31 - v));
            if (edge == 0) return new Color(0.07f, 0.08f, 0.10f, 1f);
            if (edge == 1) return Rim[t];
            if (edge == 2) return (u + v) % 6 == 0 ? Rim[t] : Body[t];
            // The patch in the middle (tile 12..19): the arrow's shaft and head, the gem, the portal.
            if (u >= 12 && u <= 19 && v >= 12 && v <= 19)
            {
                var c = Patch[t];
                if (t >= 3) c = Color.Lerp(c, Body[t] * 1.6f, Mathf.Clamp01((Mathf.Abs(u - 15.5f) + Mathf.Abs(v - 15.5f)) / 9f));   // a glow that fades outward
                c.a = 1f;
                return c;
            }
            // Corner studs in the frame of the gold pipe and the teleport cable, a faint glint across the pane for the rest.
            if (edge == 3 && (t == 2 || t == 4) && (u + v) % 8 == 0) return Rim[t];
            if (u + v == 27 && u < 14) return new Color(0.86f, 0.94f, 0.96f, 0.30f);
            return new Color(0.50f, 0.66f, 0.72f, 0.04f);   // the open pane: nearly nothing
        }
    }
}
