using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Icons drawn by code for the early game: berries, the flint knife head, knife and saw, and the wooden
    /// door, fence, gate and roof. Each one is filled in on the 16 x 16 grid, then outlined automatically.
    /// </summary>
    public static partial class ItemIcons
    {
        static readonly Color FlintC = C(0.30f, 0.31f, 0.36f), FlintEdge = C(0.78f, 0.76f, 0.70f);
        static readonly Color Plank = C(0.66f, 0.50f, 0.30f), PlankDark = C(0.48f, 0.35f, 0.20f);
        static readonly Color BerryC = C(0.76f, 0.11f, 0.20f);
        static readonly Color RubyC = C(0.78f, 0.07f, 0.18f), RubyLight = C(1.00f, 0.45f, 0.52f);

        static bool EarlyLook(string name, out Look look)
        {
            switch (name)
            {
                case "Berries": look = new Look(null, BerryC, C(0.98f, 0.62f, 0.62f), C(0.28f, 0.55f, 0.20f)); return true;
                case "FlintKnifeHead":
                case "FlintKnife":
                case "FlintSaw": look = new Look(null, FlintC, FlintEdge, Wood); return true;
                case "WoodDoor":
                case "WoodFence":
                case "WoodGate":
                case "WoodRoof": look = new Look(null, Plank, PlankDark, C(0.20f, 0.20f, 0.22f)); return true;
                case "Ruby": look = new Look(null, RubyC, RubyLight, C(0.45f, 0.03f, 0.10f)); return true;
                // the iron tool pictures, in ruby red
                case "RubyPickaxe": look = new Look(Pickaxe, RubyC, RubyLight, Wood); return true;
                case "RubyAxe": look = new Look(Axe, RubyC, RubyLight, Wood); return true;
                case "RubySword": look = new Look(Sword, RubyC, C(0.62f, 0.46f, 0.18f), Wood); return true;
            }
            look = default;
            return false;
        }

        /// <summary>Draws one of the code-drawn icons into g (x, y with y = 0 at the top). False if this id is not one.</summary>
        static bool DrawEarly(ushort id, Color[,] g, Look l)
        {
            string name = ItemInfo.IsBlock(id) ? ((BlockType)id).ToString() : ((ItemId)id).ToString();
            switch (name)
            {
                case "Berries": Berries(g, l); break;
                case "FlintKnifeHead": Blade(g, l, 3.5f, 12.5f, 12f, 4f, 2.6f); break;
                case "FlintKnife":
                    Line(g, 2.5f, 13.5f, 6.5f, 9.5f, 1.2f, l.accent2);                 // wooden handle
                    Line(g, 5.6f, 10.4f, 6.6f, 9.4f, 1.4f, Color.Lerp(l.accent2, Color.black, 0.35f)); // binding
                    Blade(g, l, 6.5f, 9.5f, 12.5f, 3.5f, 2.1f);
                    break;
                case "FlintSaw": Saw(g, l); break;
                case "WoodDoor": Door(g, l); break;
                case "WoodFence": Fence(g, l, false); break;
                case "WoodGate": Fence(g, l, true); break;
                case "WoodRoof": Roof(g, l); break;
                case "Ruby": Gem(g, l); break;
                default: return false;
            }
            AutoOutline(g);
            return true;
        }

        static void Fill(Color[,] g, int x0, int y0, int x1, int y1, Color c)
        {
            for (int y = Mathf.Max(0, y0); y <= Mathf.Min(15, y1); y++)
                for (int x = Mathf.Max(0, x0); x <= Mathf.Min(15, x1); x++) g[x, y] = c;
        }

        static float SegDist(float px, float py, float ax, float ay, float bx, float by, out float t)
        {
            float dx = bx - ax, dy = by - ay;
            t = Mathf.Clamp01(((px - ax) * dx + (py - ay) * dy) / (dx * dx + dy * dy));
            float qx = ax + dx * t - px, qy = ay + dy * t - py;
            return Mathf.Sqrt(qx * qx + qy * qy);
        }

        static void Line(Color[,] g, float ax, float ay, float bx, float by, float half, Color c)
        {
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                    if (SegDist(x + 0.5f, y + 0.5f, ax, ay, bx, by, out _) <= half) g[x, y] = c;
        }

        /// <summary>A knapped flint blade from (ax, ay) to the tip (bx, by): widest a third of the way, a pale cutting edge.</summary>
        static void Blade(Color[,] g, Look l, float ax, float ay, float bx, float by, float width)
        {
            float nx = -(by - ay), ny = bx - ax, nl = Mathf.Sqrt(nx * nx + ny * ny);
            nx /= nl; ny /= nl;
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    float d = SegDist(x + 0.5f, y + 0.5f, ax, ay, bx, by, out float t);
                    // (sin(pi) is a hair below zero in floats, and Pow of a negative is NaN: clamp it)
                    float w = width * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Lerp(0.18f, 1f, t))), 0.8f);
                    if (d > w) continue;
                    float sideOf = (x + 0.5f - ax) * nx + (y + 0.5f - ay) * ny;
                    Color c = l.main;
                    if (sideOf < 0 && d > w - 1f) c = l.accent;                              // the sharp edge
                    else if (((x * 3 + y * 5) & 7) == 0) c = Color.Lerp(l.main, Color.white, 0.18f); // knapping scars
                    g[x, y] = c;
                }
        }

        static void Saw(Color[,] g, Look l)
        {
            // a flint blade with teeth along the bottom, and a wooden grip on the right
            Fill(g, 1, 6, 10, 9, l.main);
            for (int x = 1; x <= 10; x += 2) g[x, 10] = l.accent;
            Fill(g, 1, 9, 10, 9, l.accent);
            for (int x = 2; x <= 9; x += 3) g[x, 7] = Color.Lerp(l.main, Color.white, 0.18f);
            Fill(g, 11, 4, 14, 11, l.accent2);
            Fill(g, 12, 6, 13, 9, Color.clear);   // the hole for the fingers
            Fill(g, 10, 5, 10, 10, Color.Lerp(l.accent2, Color.black, 0.35f));
        }

        static void Berries(Color[,] g, Look l)
        {
            // a little leaf and three berries, the back one first
            Fill(g, 8, 1, 10, 2, l.accent2); g[7, 2] = l.accent2; g[8, 3] = l.accent2;
            Berry(g, l, 8f, 6.5f);
            Berry(g, l, 5f, 10.5f);
            Berry(g, l, 11f, 10.5f);
        }

        static void Berry(Color[,] g, Look l, float cx, float cy)
        {
            const float r = 3.1f;
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy, d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d > r) continue;
                    Color c = l.main;
                    if (dx + dy > 2.4f) c = l.main * 0.68f;                // shadow on the lower right
                    if (Mathf.Abs(dx + 1.2f) < 0.8f && Mathf.Abs(dy + 1.2f) < 0.8f) c = l.accent;   // shine
                    c.a = 1f;
                    g[x, y] = c;
                }
            // a ring of outline so the three berries stay apart
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy, d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d > r && d <= r + 0.75f && g[x, y].a > 0f) g[x, y] = Outline;
                }
        }

        static void Door(Color[,] g, Look l)
        {
            Fill(g, 4, 1, 11, 14, l.main);
            for (int x = 4; x <= 11; x++)
                for (int y = 1; y <= 14; y++)
                    if ((x - 4) % 3 == 2) g[x, y] = Color.Lerp(l.main, l.accent, 0.55f);   // plank seams
            Fill(g, 4, 4, 11, 4, l.accent);   // cross boards
            Fill(g, 4, 11, 11, 11, l.accent);
            Fill(g, 9, 7, 10, 8, l.accent2);  // handle
        }

        static void Fence(Color[,] g, Look l, bool gate)
        {
            Color top = Color.Lerp(l.main, Color.white, 0.25f);
            int a = gate ? 1 : 2, b = gate ? 13 : 11, w = gate ? 1 : 2;
            Fill(g, a, 2, a + w, 14, l.main); Fill(g, a, 2, a + w, 2, top);
            Fill(g, b, 2, b + w, 14, l.main); Fill(g, b, 2, b + w, 2, top);
            Fill(g, a + w + 1, 5, b - 1, 6, l.accent);
            Fill(g, a + w + 1, 10, b - 1, 11, l.accent);
            if (gate) Line(g, a + w + 1f, 11f, b, 6f, 0.7f, l.accent);
            else Fill(g, 7, 3, 8, 14, l.main);   // a middle post
        }

        static void Roof(Color[,] g, Look l)
        {
            // a sloped wedge of shingles seen from the side, rising to the right
            for (int x = 1; x <= 14; x++)
            {
                int topY = 14 - Mathf.RoundToInt((x - 1) * 12f / 13f);
                for (int y = topY; y <= 14; y++)
                {
                    bool shingle = ((y - topY) == 0) || ((x + 2 * y) % 5 == 0);
                    g[x, y] = y == topY ? Color.Lerp(l.main, Color.white, 0.2f) : shingle ? l.accent : l.main;
                }
            }
        }

        /// <summary>A cut gem: a wide crown with bright facets on top, tapering to a dark point below.</summary>
        static void Gem(Color[,] g, Look l)
        {
            for (int y = 3; y <= 13; y++)
            {
                int half = y <= 6 ? 3 + (y - 3) : 6 - (y - 6) * 6 / 7;   // crown widens, pavilion narrows
                for (int x = 8 - half; x < 8 + half; x++)
                {
                    Color c = y <= 6 ? ((x + y) % 3 == 0 ? l.accent : l.main) : (x < 8 ? l.main : l.accent2);
                    if (y == 6) c = Color.Lerp(l.main, Color.white, 0.25f);   // the girdle line
                    g[x, y] = c;
                }
            }
            g[6, 4] = Color.white; g[7, 4] = l.accent;   // glint
        }

        /// <summary>Every empty pixel next to a drawn one becomes the dark outline.</summary>
        static void AutoOutline(Color[,] g)
        {
            var edge = new bool[16, 16];
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    if (g[x, y].a > 0f) continue;
                    bool near = (x > 0 && g[x - 1, y].a > 0f && g[x - 1, y] != Outline) || (x < 15 && g[x + 1, y].a > 0f && g[x + 1, y] != Outline)
                             || (y > 0 && g[x, y - 1].a > 0f && g[x, y - 1] != Outline) || (y < 15 && g[x, y + 1].a > 0f && g[x, y + 1] != Outline);
                    edge[x, y] = near;
                }
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                    if (edge[x, y]) g[x, y] = Outline;
        }
    }
}
