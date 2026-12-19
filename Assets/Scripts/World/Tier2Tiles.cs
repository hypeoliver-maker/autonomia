using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Placeholder art for the tier 2 machine tiles, painted by BlockAtlas (Painter.Tier2) at BlockInfo.Tier2TileStart + 7..11:
    /// 7 beacon, 8 pump top, 9 refinery front, 10 pump pipe side, 11 pump pipe end. 32 x 32 pixels, lower left origin.
    /// The ore tiles (0-6) are drawn by BlockAtlas's ore painter.
    /// </summary>
    public static class Tier2Tiles
    {
        static readonly Color Dark = new Color(0.08f, 0.09f, 0.10f), Steel = new Color(0.30f, 0.34f, 0.37f), SteelLight = new Color(0.56f, 0.60f, 0.62f);
        static readonly Color Bronze = new Color(0.55f, 0.34f, 0.17f), BronzeDark = new Color(0.22f, 0.13f, 0.07f), Brass = new Color(0.86f, 0.62f, 0.27f);
        static readonly Color Red = new Color(0.95f, 0.12f, 0.14f), RedDark = new Color(0.45f, 0.04f, 0.06f);

        static Color Shade(Color c, float f) => new Color(Mathf.Clamp01(c.r * f), Mathf.Clamp01(c.g * f), Mathf.Clamp01(c.b * f), 1f);
        static float N(int x, int y, int salt) => BlockAtlas.Hash(x, y, salt);

        public static Color Pixel(int t, int x, int y)
        {
            int u = Mathf.Min(x, 31 - x), v = Mathf.Min(y, 31 - y), edge = Mathf.Min(u, v);
            float dx = x - 15.5f, dy = y - 15.5f, d = Mathf.Sqrt(dx * dx + dy * dy);
            switch (t)
            {
                case 7:   // beacon: a ruby in a glass case on a dark iron foot
                {
                    if (d < 6f) return Color.Lerp(Red, Color.white, Mathf.Clamp01((4f - d) / 6f) * 0.5f);
                    if (d < 7.5f) return RedDark;
                    if (edge < 2) return Dark;
                    return Shade(new Color(0.62f, 0.72f, 0.76f), 0.85f + 0.2f * N(x / 2, y / 2, 801));
                }
                case 8:   // pump top: a steel plate with the pipe hole in the middle and four bolts
                {
                    if (edge == 0) return Dark;
                    if (d < 4f) return new Color(0.03f, 0.03f, 0.04f);
                    if (d < 6.5f) return d < 5.2f ? BronzeDark : Bronze;
                    if (u == 4 && v == 4) return Brass;
                    if (edge == 1) return SteelLight;
                    return Shade(Steel, 0.9f + 0.15f * N(x / 3, y / 3, 802));
                }
                case 9:   // refinery front: a tall column with rings, a gauge, a hazard stripe at the foot
                {
                    if (edge == 0) return Dark;
                    if (y < 5) return ((x + y) / 3) % 2 == 0 ? new Color(0.86f, 0.70f, 0.12f) : Dark;
                    if (x >= 10 && x <= 21)
                    {
                        if (y % 7 == 0) return Brass;
                        return Shade(SteelLight, 0.7f + 0.5f * Mathf.Cos((x - 15.5f) / 6f * 1.5f));
                    }
                    if (x >= 24 && x <= 28 && y >= 20 && y <= 26) return (x == 26 && y >= 22) ? Red : new Color(0.92f, 0.90f, 0.80f);
                    return Shade(Steel, 0.85f + 0.15f * N(x / 3, y / 3, 803));
                }
                case 10:  // pump pipe side: a bronze pipe running up and down through dark rock
                {
                    if (x >= 11 && x <= 20)
                    {
                        if (y % 8 == 0) return Brass;                       // couplings
                        return Shade(Bronze, 0.6f + 0.6f * Mathf.Cos((x - 15.5f) / 5f * 1.4f));
                    }
                    if (x == 10 || x == 21) return BronzeDark;
                    return Shade(new Color(0.24f, 0.24f, 0.26f), 0.8f + 0.35f * N(x / 2, y / 2, 804));
                }
                default:  // pump pipe end: the pipe seen end on, in dark rock
                {
                    if (d < 3f) return new Color(0.03f, 0.03f, 0.04f);
                    if (d < 5f) return Bronze;
                    if (d < 6f) return BronzeDark;
                    return Shade(new Color(0.24f, 0.24f, 0.26f), 0.8f + 0.35f * N(x / 2, y / 2, 805));
                }
            }
        }
    }
}
