using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Finds out of the block pictures themselves (BlockSheets) where something sticks out, so the 3D parts always sit exactly on
    /// what is painted there: the lumps in the ore pictures, and the raised plates of the bark. Worked out once, when the pictures are read.
    /// </summary>
    public static class BlockRelief
    {
        public const int Sides = 6;

        /// <summary>A lump of ore: its middle, and how far it reaches in Sides directions (all 0..1 of the block's side).</summary>
        public sealed class Nugget
        {
            public Vector2 Centre;
            public float Radius;
            public readonly Vector2[] Rim = new Vector2[Sides];
        }

        static readonly Dictionary<int, Nugget[][]> ores = new Dictionary<int, Nugget[][]>();
        static readonly Dictionary<int, Rect[][]> barks = new Dictionary<int, Rect[][]>();

        /// <summary>The lumps on one block of an ore's sheet, the biggest first (null: this tile has no picture).</summary>
        public static Nugget[] Ore(int tile, int column, int row) => ores.TryGetValue(tile, out var all) ? all[Cell(all.Length, column, row)] : null;

        /// <summary>The bark plates on one block of a log's sheet.</summary>
        public static Rect[] Bark(int tile, int column, int row) => barks.TryGetValue(tile, out var all) ? all[Cell(all.Length, column, row)] : null;

        static int Cell(int cells, int column, int row)
        {
            int span = cells == 16 ? 4 : cells == 64 ? 8 : cells == 4 ? 2 : cells == 256 ? 16 : 1;
            return (row & (span - 1)) * span + (column & (span - 1));
        }

        /// <summary>How long the looking took while the game started, in milliseconds (ShapeShot.cs prints it).</summary>
        internal static double Spent;

        /// <summary>One number for everything that was found, to see whether a change here changes the look.</summary>
        internal static int Fingerprint()
        {
            double sum = 0; int n = 0;
            foreach (var kv in ores) foreach (var cell in kv.Value) foreach (var l in cell) { sum += (++n % 97 + kv.Key) * (l.Centre.x * 3 + l.Centre.y * 7 + l.Radius * 11 + l.Rim[2].x * 13); }
            foreach (var kv in barks) foreach (var cell in kv.Value) foreach (var p in cell) { sum += (++n % 97 + kv.Key) * (p.x * 3 + p.y * 7 + p.width * 11 + p.height * 13); }
            return (int)(sum * 10);
        }

        // Small pictures are enough: 32 x 32 points a block.
        const int N = 32;

        internal static void LearnOre(int tile, Color32[] px, int width)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            int span = width / BlockSheets.Px;
            var all = new Nugget[span * span][];
            for (int c = 0; c < all.Length; c++)
            {
                var solid = new bool[N * N];
                int x0 = c % span * BlockSheets.Px, y0 = c / span * BlockSheets.Px;
                // The lump itself is painted solid, the shadow round it is see-through.
                for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) solid[y * N + x] = px[(y0 + 2 * y) * width + x0 + 2 * x].a > 170;
                all[c] = Lumps(solid);
            }
            ores[tile] = all;
            Spent += watch.Elapsed.TotalMilliseconds;
        }

        static readonly (int i, int j, float far)[] Around = MakeAround();
        static (int, int, float)[] MakeAround()
        {
            var all = new List<(int i, int j, float far)>();
            for (int j = -6; j <= 6; j++) for (int i = -6; i <= 6; i++) all.Add((i, j, Mathf.Sqrt(i * i + j * j)));
            all.Sort((a, b) => a.far.CompareTo(b.far));
            return all.ToArray();
        }

        /// <summary>The widest circle that fits in what is left, again and again; each one becomes a lump that follows the picture's outline.</summary>
        static Nugget[] Lumps(bool[] solid)
        {
            var found = new List<Nugget>();
            bool In(float x, float y) => x >= 0.5f && y >= 0.5f && x < N - 0.5f && y < N - 0.5f && solid[(int)y * N + (int)x];
            while (found.Count < 7)
            {
                int bx = 0, by = 0; float best = 0f;
                for (int y = 1; y < N - 1; y++)
                    for (int x = 1; x < N - 1; x++)
                    {
                        if (!solid[y * N + x]) continue;
                        float room = Mathf.Min(Mathf.Min(x, y), Mathf.Min(N - 1 - x, N - 1 - y)) + 0.5f;
                        if (room <= best) continue;
                        foreach (var (i, j, far) in Around)   // the nearest first: the first gap it meets is the one
                        {
                            if (far >= room) break;
                            int u = x + i, v = y + j;
                            if (u < 0 || v < 0 || u >= N || v >= N || solid[v * N + u]) continue;
                            room = far;
                            break;
                        }
                        if (room > best) { best = room; bx = x; by = y; }
                    }
                if (best < 2f) break;
                var lump = new Nugget { Centre = new Vector2(bx + 0.5f, by + 0.5f) / N, Radius = best / N };
                float turn = BlockAtlas.Hash(bx, by, 1301) * Mathf.PI;
                for (int k = 0; k < Sides; k++)
                {
                    float a = turn - k * Mathf.PI * 2f / Sides, dx = Mathf.Cos(a), dy = Mathf.Sin(a), r = best * 0.8f;   // clockwise, as the faces are built
                    while (r < best * 1.5f && In(bx + 0.5f + dx * (r + 0.5f), by + 0.5f + dy * (r + 0.5f))) r += 0.5f;
                    lump.Rim[k] = lump.Centre + new Vector2(dx, dy) * (r / N);
                }
                found.Add(lump);
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                        if ((x - bx) * (x - bx) + (y - by) * (y - by) < best * best * 2.2f) solid[y * N + x] = false;
            }
            return found.ToArray();
        }

        internal static void LearnBark(int tile, Color32[] px, int width)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            const int G = 16;
            int span = width / BlockSheets.Px, step = BlockSheets.Px / G;
            var all = new Rect[span * span][];
            for (int c = 0; c < all.Length; c++)
            {
                // Brightness of 16 x 16 points, added up from the corner, so any plate's mean costs four reads.
                var sum = new float[(G + 1) * (G + 1)];
                for (int y = 0; y < G; y++)
                    for (int x = 0; x < G; x++)
                    {
                        float v = 0f;
                        for (int j = 0; j < step; j++)
                            for (int i = 0; i < step; i++) { var p = px[(c / span * BlockSheets.Px + y * step + j) * width + c % span * BlockSheets.Px + x * step + i]; v += p.r + p.g + p.b; }
                        sum[(y + 1) * (G + 1) + x + 1] = v + sum[y * (G + 1) + x + 1] + sum[(y + 1) * (G + 1) + x] - sum[y * (G + 1) + x];
                    }
                var plates = new List<Rect>(); var used = new bool[G * G];
                for (int n = 0; n < 4; n++)
                {
                    float best = -1f; int bx = 0, by = 0, bw = 0, bh = 0;
                    for (int w = 2; w <= 4; w++)
                        for (int h = 5; h <= 9; h += 2)
                            for (int y = 0; y + h <= G; y++)
                                for (int x = 0; x + w <= G; x++)
                                {
                                    float mean = (sum[(y + h) * (G + 1) + x + w] - sum[y * (G + 1) + x + w] - sum[(y + h) * (G + 1) + x] + sum[y * (G + 1) + x]) / (w * h);
                                    mean *= 1f + 0.05f * w + 0.012f * h;   // rather a big plate than a splinter
                                    if (mean <= best) continue;
                                    bool free = true;
                                    for (int j = y; j < y + h && free; j++) for (int i = Mathf.Max(0, x - 1); i < Mathf.Min(G, x + w + 1); i++) if (used[j * G + i]) { free = false; break; }
                                    if (free) { best = mean; bx = x; by = y; bw = w; bh = h; }
                                }
                    if (best < 0f) break;
                    for (int j = by; j < by + bh; j++) for (int i = bx; i < bx + bw; i++) used[j * G + i] = true;
                    plates.Add(new Rect(bx / (float)G, by / (float)G, bw / (float)G, bh / (float)G));
                }
                all[c] = plates.ToArray();
            }
            barks[tile] = all;
            Spent += watch.Elapsed.TotalMilliseconds;
        }
    }
}
