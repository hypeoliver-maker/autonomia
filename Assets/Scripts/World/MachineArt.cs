using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The pictures of the machines (Oliver, 25 Dec 2026: "more industrial"), painted at 64 px a block like the ground they stand
    /// on. All machines share one casing: a plain grey steel sheet, a head rail, a dark foot rail and four rivets. The head rail
    /// has the colour of the tier (graphite, bronze, gold, violet); the rest of the front belongs to the one thing the machine does.
    /// The depth is World/MachineShapes.cs, what moves is Machines/MachineMotion.cs; both use the measure of these pictures.
    ///
    /// Measured in 32nds of a block, x to the right and y down from the upper left corner; half a unit is one pixel.
    /// Crates, the clay kiln and the gold cable are still painted by World/MachinePanels.cs.
    /// </summary>
    internal static class MachineArt
    {
        const int N = 64;

        internal enum Look
        {
            Generator, GasEngine, Furnace, BigFurnace, Blast, Smasher, Crusher, Battery, Solar, Refinery, TwinRefinery, Extractor,
            ItemPump, FluidPump, OilPump, Farm, Monitor, Quarry, Bench, AutoBench, Windmill, Charger, Totem, Reactor, Plain,
            HugeBench, AutoBench4, AutoBench5, Research, Server, SuitBench,   // the deep dark (DeepDark/)
        }

        internal enum Tier { Basic, Bronze, Gold, Titanium, Green }

        static Color Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        static readonly Color Casing = Hex(0xa9afae), Frame = Hex(0x646c71), Graphite = Hex(0x4b545b), Foot = Hex(0x3a4147), Pit = Hex(0x15191d),
            Steel = Hex(0x9aa09c), Pale = Hex(0xd3d6d0), Copper = Hex(0xb5653a), Red = Hex(0xa8402f), Amber = Hex(0xffbe55), Cream = Hex(0xe2d8b4),
            Green = Hex(0x63d67c), Brick = Hex(0x8d4f3a), Ember = Hex(0xe65a23), Wood = Hex(0xa9804f);

        static Color AccentOf(Tier t) => t == Tier.Bronze ? Hex(0xb27a42) : t == Tier.Gold ? Hex(0xd9ad42) : t == Tier.Titanium ? Hex(0x7c6cd6) : t == Tier.Green ? Hex(0x5f8a5c) : Graphite;

        // ---- the finished tiles -------------------------------------------------------------------------------------

        // tile -> 64 x 64, lower left origin. Kept: under a megabyte, and the icons and the world both ask for them.
        static readonly Dictionary<int, Color32[]> tiles = new Dictionary<int, Color32[]>();

        /// <summary>Paints one face (0 lid, 2 front, 3 side, 1 the underside) into a tile.</summary>
        internal static void Paint(int tile, Look look, Tier tier, int face)
        {
            if (tiles.ContainsKey(tile)) return;
            var c = new Canvas();
            c.Draw(look, tier, face);
            tiles[tile] = c.Done(tile);
        }

        /// <summary>The machines whose tiles are not in the lists of MachinePanels.</summary>
        static void PaintOthers()
        {
            Paint(BlockInfo.RefineryTile, Look.Refinery, Tier.Bronze, 2);
            Paint(BlockInfo.PumpTopTile, Look.OilPump, Tier.Bronze, 0);
            Paint(BlockInfo.FluidPumpTile, Look.FluidPump, Tier.Basic, 2);
            Paint(BlockInfo.QuarryTile, Look.Quarry, Tier.Basic, 2);
            Paint(BlockInfo.TotemTile, Look.Totem, Tier.Basic, 2);
            for (int k = 0; k < 3; k++)
            {
                int face = k == 0 ? 0 : k == 1 ? 3 : 2;
                Paint(BlockInfo.ReactorTile + k, Look.Reactor, Tier.Titanium, face);
                Paint(BlockInfo.WindmillTileStart + k, Look.Windmill, Tier.Bronze, face);
                Paint(BlockInfo.AdvancedQuarryTileStart + k, Look.Quarry, Tier.Gold, face);
            }
            // The deep dark, in the order of the block ids from HugeCraftingTable on.
            Look[] deep = { Look.HugeBench, Look.AutoBench4, Look.AutoBench5, Look.Research, Look.Server, Look.SuitBench, Look.Quarry };
            for (int i = 0; i < deep.Length; i++)
                for (int k = 0; k < 3; k++) Paint(BlockInfo.DeepMachineTile + i * 3 + k, deep[i], deep[i] == Look.AutoBench4 ? Tier.Gold : Tier.Titanium, k == 0 ? 0 : k == 1 ? 3 : 2);
            for (int t = 0; t < 4; t++)
            {
                int start = t == 3 ? BlockInfo.TitaniumChargerTile : BlockInfo.ChargerTileStart + t * 2;
                Paint(start, Look.Charger, (Tier)t, 0);
                Paint(start + 1, Look.Charger, (Tier)t, 3);
            }
        }

        /// <summary>All of them into row zero of a 32 px atlas.</summary>
        public static void PaintSmall(Color32[] pixels, int rows)
        {
            PaintOthers();
            const int n = BlockAtlas.Size;
            int stride = BlockInfo.TileCount * n;
            foreach (var kv in tiles)
            {
                BlockAtlas.Spot(kv.Key, rows, out int column, out int row);
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++) pixels[(row * n + y) * stride + column * n + x] = Mean(kv.Value, x, y);
            }
        }

        /// <summary>And at full size into the world's atlas (size: 64 px a block, or half of it on an old card).</summary>
        public static void PaintFull(Unity.Collections.NativeArray<Color32> atlas, int stride, int size)
        {
            var line = new Color32[size];
            foreach (var kv in tiles)
                for (int y = 0; y < size; y++)
                {
                    BlockAtlas.Spot(kv.Key, BlockAtlas.Rows, out int column, out int row);
                    for (int x = 0; x < size; x++) line[x] = size == N ? kv.Value[y * N + x] : Mean(kv.Value, x, y);
                    Unity.Collections.NativeArray<Color32>.Copy(line, 0, atlas, (row * size + y) * stride + column * size, size);
                }
        }

        static Color32 Mean(Color32[] p, int x, int y)
        {
            int i = 2 * y * N + 2 * x;
            Color32 a = p[i], b = p[i + 1], c = p[i + N], d = p[i + N + 1];
            return new Color32((byte)((a.r + b.r + c.r + d.r + 2) >> 2), (byte)((a.g + b.g + c.g + d.g + 2) >> 2), (byte)((a.b + b.b + c.b + d.b + 2) >> 2), 255);
        }

        // ---- the painter --------------------------------------------------------------------------------------------

        sealed class Canvas
        {
            readonly Color[] art = new Color[N * N];   // from the upper left
            readonly bool[] bright = new bool[N * N];  // lamps and fire: no dirt on them

            static int U(float v) => Mathf.Clamp(Mathf.RoundToInt(v * 2f), 0, N);
            static Color Dim(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, 1f);
            static Color Lift(Color c, float k) => Color.Lerp(c, Color.white, k);

            void Px(int x, int y, Color c, bool lit = false) { if (x >= 0 && y >= 0 && x < N && y < N) { art[y * N + x] = c; bright[y * N + x] = lit; } }
            void Fill(float x0, float y0, float x1, float y1, Color c, bool lit = false)
            {
                for (int y = U(y0); y < U(y1); y++) for (int x = U(x0); x < U(x1); x++) Px(x, y, c, lit);
            }
            void Tone(int x0, int y0, int x1, int y1, float k)
            {
                for (int y = Mathf.Max(0, y0); y < Mathf.Min(N, y1); y++) for (int x = Mathf.Max(0, x0); x < Mathf.Min(N, x1); x++) art[y * N + x] = k > 1f ? Lift(art[y * N + x], k - 1f) : Dim(art[y * N + x], k);
            }

            // A plate on the casing: light along the top and left, dark along the others, a thin shadow under it.
            void Raise(float x0, float y0, float x1, float y1, Color c)
            {
                int a = U(x0), b = U(y0), r = U(x1), d = U(y1);
                Tone(a, d, r + 1, d + 1, 0.62f); Tone(r, b + 1, r + 1, d, 0.72f);
                Fill(x0, y0, x1, y1, c);
                Tone(a, b, r, b + 1, 1.30f); Tone(a, b + 1, a + 1, d, 1.16f);
                Tone(a, d - 1, r, d, 0.62f); Tone(r - 1, b, r, d - 1, 0.74f);
            }

            // An opening: in shadow under its upper edge, its lower lip catches the light.
            void Sunk(float x0, float y0, float x1, float y1, Color c)
            {
                int a = U(x0), b = U(y0), r = U(x1), d = U(y1);
                Tone(a - 1, b - 1, r + 1, b, 0.55f); Tone(a - 1, b, a, d, 0.6f); Tone(a - 1, d, r + 1, d + 1, 1.28f); Tone(r, b, r + 1, d, 1.18f);
                Fill(x0, y0, x1, y1, c);
                Tone(a, b, r, b + 3, 0.62f); Tone(a, b + 3, a + 2, d, 0.75f);
            }

            void Donut(float cx, float cy, float outer, float inner, Color c, bool lit = false)
            {
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float dx = (x + 0.5f) / 2f - cx, dy = (y + 0.5f) / 2f - cy, d = Mathf.Sqrt(dx * dx + dy * dy);
                        if (d > outer || d < inner) continue;
                        // Lit from the upper left: the outer edge as a bevel, the inner one the other way round.
                        float way = d < 0.01f ? 0f : (-dx * 0.6f - dy * 0.8f) / d, edge = outer - d < 0.55f ? 0.34f : inner > 0f && d - inner < 0.55f ? -0.34f : 0.05f;
                        float k = way * edge;
                        Px(x, y, lit ? c : k > 0f ? Lift(c, k) : Dim(c, 1f + k * 1.5f), lit);
                    }
            }
            void Disc(float cx, float cy, float r, Color c, bool lit = false) => Donut(cx, cy, r, 0f, c, lit);

            void Rivet(float x, float y)
            {
                int a = U(x), b = U(y);
                for (int j = -1; j <= 2; j++) for (int i = -1; i <= 2; i++) if (!((i == -1 || i == 2) && (j == -1 || j == 2))) Px(a + i, b + j, Dim(Casing, i + j >= 3 ? 0.48f : 0.70f));
                Px(a, b, Lift(Casing, 0.5f)); Px(a + 1, b, Lift(Casing, 0.2f)); Px(a, b + 1, Lift(Casing, 0.2f)); Px(a + 1, b + 1, Dim(Casing, 0.85f));
            }

            void Lamp(float x, float y, Color c)
            {
                Sunk(x, y, x + 2.5f, y + 2.5f, Pit);
                Fill(x + 0.5f, y + 0.5f, x + 2f, y + 2f, Dim(c, 0.75f), true); Fill(x + 0.5f, y + 0.5f, x + 1f, y + 1f, Lift(c, 0.5f), true);
            }

            void Hazard(float x0, float y0, float x1, float y1)
            {
                for (int y = U(y0); y < U(y1); y++) for (int x = U(x0); x < U(x1); x++) Px(x, y, ((x + y) & 15) < 8 ? Hex(0xd8a02c) : Hex(0x23272b));
            }

            void Louvres(float x0, float y0, float x1, int rows, float step = 3f)
            {
                for (int i = 0; i < rows; i++) { Fill(x0, y0 + i * step, x1, y0 + i * step + step * 0.45f, Pit); Raise(x0, y0 + (i + 0.45f) * step, x1, y0 + (i + 0.95f) * step, Steel); }
            }

            // ---- the casing ----

            void Shell(Color accent, int face)
            {
                Fill(0, 0, 32, 32, Frame);
                if (face == 1)
                {
                    Raise(1, 1, 31, 31, Foot);
                    foreach (float x in new[] { 3f, 24f }) foreach (float y in new[] { 3f, 24f }) Raise(x, y, x + 5, y + 5, Graphite);
                    return;
                }
                if (face == 0)
                {
                    Raise(0.5f, 0.5f, 31.5f, 31.5f, Graphite);
                    Raise(3, 3, 29, 29, Dim(Casing, 0.76f));   // the sun is on it
                    foreach (float x in new[] { 1f, 30f }) foreach (float y in new[] { 1f, 30f }) Rivet(x, y);
                    return;
                }
                Raise(0.5f, 1, 31.5f, 30, Casing);
                Fill(0.5f, 3.2f, 1.5f, 28.5f, Frame); Fill(30.5f, 3.2f, 31.5f, 28.5f, Frame);
                Raise(0, 0, 32, 3, accent);
                Raise(0, 28.5f, 32, 32, Foot);
                Fill(5, 30, 10, 31, Pit); Fill(22, 30, 27, 31, Pit);
                Rivet(2.8f, 4.6f); Rivet(28.2f, 4.6f); Rivet(2.8f, 26.2f); Rivet(28.2f, 26.2f);
            }

            public void Draw(Look look, Tier tier, int face)
            {
                var accent = AccentOf(tier);
                Shell(accent, face);
                if (face == 0) Lid(look, accent);
                else if (face == 3) Side(look, accent);
                else if (face == 2) Front(look, accent, tier);
            }

            void Side(Look look, Color accent)
            {
                if (look == Look.Charger) { Cells(accent); return; }
                Raise(5, 6, 27, 26, Dim(Casing, 0.95f));
                Sunk(6, 7, 26, 25, Dim(Frame, 0.95f));
                switch (look)
                {
                    case Look.Refinery: case Look.TwinRefinery: case Look.Extractor: case Look.FluidPump: case Look.OilPump: case Look.GasEngine: case Look.ItemPump:
                        foreach (float x in new[] { 9f, 18.5f })                       // two pipes and their flanges
                        {
                            Raise(x, 7, x + 4.5f, 25, x < 10 ? Copper : Steel);
                            Raise(x - 0.7f, 10, x + 5.2f, 12, Graphite); Raise(x - 0.7f, 20, x + 5.2f, 22, Graphite);
                        }
                        break;
                    case Look.Blast: case Look.Smasher: case Look.Crusher: case Look.Quarry: case Look.Plain: case Look.HugeBench: case Look.SuitBench:
                        for (int i = 0; i < 4; i++) Raise(7.6f + i * 4.6f, 8, 10.6f + i * 4.6f, 24, Casing);   // ribs
                        break;
                    case Look.Farm:
                        int[] seed = { 0xae8560, 0x5f9c74, 0x3d424e, 0xc98468, 0xe5bb5e };                    // a window for each kind of seed
                        for (int i = 0; i < 5; i++)
                        {
                            float x = 7.2f + i * 3.7f, level = 12f + i * 3 % 5;
                            Sunk(x, 9, x + 2.8f, 23, Pit); Fill(x, level, x + 2.8f, 23, Hex(seed[i])); Fill(x, level, x + 2.8f, level + 0.5f, Lift(Hex(seed[i]), 0.4f));
                        }
                        break;
                    default: Louvres(8, 9, 24, 5); break;
                }
            }

            void Cells(Color accent)
            {
                Sunk(5, 7, 27, 24, Pit);
                for (int i = 0; i < 3; i++)
                {
                    float x = 6.6f + i * 6.8f;
                    Raise(x, 9.4f, x + 5, 23, accent == Graphite ? Steel : Lift(accent, 0.1f)); Raise(x + 1.2f, 8.2f, x + 3.8f, 9.4f, Copper);
                    Fill(x + 1.4f, 11.4f, x + 3.6f, 21, Green, true);
                }
                Raise(7, 25.4f, 25, 27, accent);
            }

            void Lid(Look look, Color accent)
            {
                switch (look)
                {
                    case Look.Solar:
                        Sunk(3, 3, 29, 29, Hex(0x14263f));
                        for (int y = U(3.5f); y < U(28.5f); y++)
                            for (int x = U(3.5f); x < U(28.5f); x++)
                            {
                                int cx = (x - 7) % 17, cy = (y - 7) % 17;
                                if (cx == 16 || cy == 16) { Px(x, y, Hex(0x8fa0ad)); continue; }                       // the cells' edges
                                Px(x, y, cx == 5 || cx == 10 ? Hex(0x5d7691) : Color.Lerp(Hex(0x1b3a63), Hex(0x2c5b8c), Mathf.Clamp01((32f - cx - cy) / 40f + (cy % 3 == 0 ? 0.1f : 0f))));
                            }
                        break;
                    case Look.Furnace: case Look.BigFurnace:
                        Sunk(7, 8, 25, 24, Pit);
                        for (int i = 0; i < 4; i++) Raise(7, 9 + i * 4, 25, 11 + i * 4, Steel);
                        break;
                    case Look.Crusher:
                        Raise(6.8f, 6.8f, 25.2f, 25.2f, accent); Sunk(9, 9, 23, 23, Pit);
                        foreach (float y in new[] { 9.8f, 16.6f }) { Raise(9, y, 23, y + 5.6f, Steel); for (int i = 0; i < 4; i++) Raise(9.8f + i * 3.4f, y + 1.2f, 11.6f + i * 3.4f, y + 4.2f, Pale); }
                        break;
                    case Look.Battery:
                        Donut(10.5f, 16, 4.6f, 0, Red); Donut(10.5f, 16, 2.4f, 0, Copper); Donut(21.5f, 16, 4.6f, 0, Graphite); Donut(21.5f, 16, 2.4f, 0, Steel);
                        Fill(10, 8.5f, 11, 11, Red); Fill(9.2f, 9.2f, 11.8f, 10.2f, Red); Fill(20.2f, 9.2f, 22.8f, 10.2f, Graphite);
                        break;
                    case Look.Generator: Donut(14, 17, 9.5f, 0, Graphite); Donut(14, 17, 7, 0, Steel); Donut(14, 17, 2.4f, 0, Graphite); Raise(21.5f, 2.8f, 27.5f, 8.8f, Graphite); Fill(22.7f, 4, 26.3f, 7.6f, Pit); break;
                    case Look.GasEngine: Raise(7, 11, 25, 27, Graphite); for (int i = 0; i < 2; i++) Raise(9, 12.5f + i * 7, 23, 17.5f + i * 7, accent); break;
                    case Look.Blast: Donut(16, 16, 12, 0, Graphite); Donut(16, 16, 8, 0, Brick); Donut(16, 16, 6, 0, Pit); break;
                    case Look.Smasher: Donut(16, 16, 9, 0, Graphite); Donut(16, 16, 6, 0, Steel); Donut(16, 16, 2.8f, 0, Copper); break;
                    case Look.Refinery: case Look.TwinRefinery: Donut(12.5f, 17.5f, 8, 0, Steel); Donut(12.5f, 17.5f, 5, 0, accent); Donut(24, 8.5f, 3, 0, Copper); Donut(24, 8.5f, 1.8f, 0, Pit); break;
                    case Look.Extractor: Donut(16, 16, 9.5f, 0, Graphite); Donut(16, 16, 6.5f, 0, Cream); break;
                    case Look.Farm: Donut(16, 16, 11, 0, Graphite); Donut(16, 16, 9, 0, Hex(0x3a2417)); for (int y = 11; y <= 21; y += 5) for (int x = 10; x <= 22; x += 4) Fill(x - 0.7f, y - 0.7f, x + 0.8f, y + 0.8f, Hex(0x5fa83c)); break;
                    case Look.Bench: case Look.AutoBench: case Look.HugeBench: case Look.AutoBench4: case Look.AutoBench5:
                    {
                        int n = look == Look.AutoBench ? 3 : look == Look.Bench || look == Look.AutoBench4 ? 4 : 5;
                        Raise(4, 4, 28, 28, Wood);
                        for (int y = U(4.5f); y < U(27.5f); y++) for (int x = U(4.5f); x < U(27.5f); x++) Px(x, y, Dim(Wood, 0.84f + 0.26f * BlockAtlas.Hash(x / 9, y, 611)));
                        for (int i = 0; i <= n; i++) { float p = 5 + i * 21.5f / n; Fill(p, 5, p + 0.5f, 27, Hex(0x3b2a18)); Fill(5, p, 27, p + 0.5f, Hex(0x3b2a18)); }
                        break;
                    }
                    case Look.Charger:
                        Donut(16, 16, 13, 0, Graphite); Donut(16, 16, 11.5f, 9.5f, accent == Graphite ? Copper : accent); Donut(16, 16, 7.5f, 5.5f, accent == Graphite ? Copper : accent); Donut(16, 16, 4, 0, Pit);
                        Fill(15.2f, 13.4f, 17.4f, 15.6f, Amber, true); Fill(14.2f, 15.4f, 17.4f, 16.6f, Amber, true); Fill(14.2f, 16.6f, 16.2f, 19, Amber, true);
                        break;
                    case Look.Windmill: Donut(16, 16, 11, 0, Graphite); Donut(16, 16, 8.5f, 0, accent); Donut(16, 16, 4.5f, 0, Steel); break;
                    case Look.Quarry: Donut(16, 16, 11, 0, Graphite); Donut(16, 16, 8.5f, 0, accent == Graphite ? Hex(0xd8a02c) : accent); Donut(16, 16, 5, 0, Pit); break;
                    case Look.ItemPump: case Look.FluidPump: case Look.OilPump: Donut(16, 16, 9, 0, Graphite); Donut(16, 16, 6.5f, 0, accent == Graphite ? Steel : accent); Donut(16, 16, 3, 0, Copper); break;
                    case Look.Reactor:   // the cap over the core, and four ports for the fuel rods
                        Donut(16, 16, 9, 0, Steel); Donut(16, 16, 6.6f, 0, Graphite); Donut(16, 16, 3.6f, 0, Hex(0x9deeff), true);
                        foreach (float x in new[] { 6.5f, 25.5f }) foreach (float y in new[] { 6.5f, 25.5f }) { Donut(x, y, 2.8f, 0, accent); Donut(x, y, 1.4f, 0, Hex(0x9acb4c), true); }
                        break;
                    case Look.Research:   // a table of light: a ring of data round a slot for the cartridge
                        Raise(4, 4, 28, 28, Graphite); Sunk(5.5f, 5.5f, 26.5f, 26.5f, Hex(0x07161c));
                        for (int i = 1; i < 6; i++) { Fill(5.5f + i * 3.5f, 6, 6f + i * 3.5f, 26, Hex(0x123440), true); Fill(6, 5.5f + i * 3.5f, 26, 6f + i * 3.5f, Hex(0x123440), true); }
                        Donut(16, 16, 9, 8.2f, Hex(0x3fc6de), true); Donut(16, 16, 6.2f, 5.7f, Hex(0x2a7f93), true);
                        for (int i = 0; i < 6; i++) { float a = i * Mathf.PI / 3f; Disc(16 + Mathf.Cos(a) * 8.6f, 16 + Mathf.Sin(a) * 8.6f, 1.3f, Hex(0xaef4ff), true); }
                        Raise(13, 14, 19, 18, Steel); Fill(14, 15.4f, 18, 16.6f, Pit);
                        break;
                    case Look.Server:   // two fans that blow the heat out
                        foreach (float y in new[] { 10.2f, 21.8f }) Porthole(16, y, 5.6f, 4.6f, Graphite, 5, Steel);
                        foreach (float x in new[] { 4.6f, 25f }) Louvre(x, 6, 26);
                        break;
                    case Look.SuitBench:   // the stand for the armor, between two arms
                        Donut(16, 16, 11.5f, 0, Graphite); Donut(16, 16, 10, 8.8f, Hex(0x3fc6de), true); Donut(16, 16, 7.4f, 0, Steel); Donut(16, 16, 3, 0, accent);
                        foreach (float x in new[] { 3.6f, 24.4f }) Raise(x, 13, x + 4, 19, accent);
                        break;
                    default: Raise(8, 8, 24, 24, Dim(Casing, 0.92f)); Raise(11, 11, 21, 21, Steel); break;
                }
            }

            // A round opening with a heavy ring round it, and what turns in it.
            void Porthole(float cx, float cy, float outer, float inner, Color ring, int blades, Color blade)
            {
                Donut(cx, cy, outer, 0, ring); Donut(cx, cy, inner, 0, Pit);
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float dx = (x + 0.5f) / 2f - cx, dy = (y + 0.5f) / 2f - cy, d = Mathf.Sqrt(dx * dx + dy * dy);
                        if (d > inner - 0.7f) continue;
                        float a = Mathf.Repeat(Mathf.Atan2(dy, dx) / (2f * Mathf.PI) * blades + d * 0.05f, 1f);
                        if (a < 0.52f) Px(x, y, Dim(blade, 0.65f + 0.6f * (1f - a / 0.52f)));
                    }
                Donut(cx, cy, inner * 0.25f + 0.4f, 0, Graphite);
            }

            void Fire(float x0, float x1, float foot, float tall)
            {
                for (int x = U(x0); x < U(x1); x++)
                {
                    float h = tall * (0.45f + 0.55f * BlockAtlas.Hash(x / 3, 0, 613)) * (1f - 0.5f * Mathf.Abs((x / 2f - x0) / (x1 - x0) * 2f - 1f));
                    for (int y = U(foot - h); y < U(foot); y++) { float k = (foot - y / 2f) / h; Px(x, y, k > 0.7f ? Dim(Ember, 0.9f) : k > 0.34f ? Hex(0xf78a2c) : Hex(0xffdf7a), true); }
                }
            }

            void Rod(float x0, float y0, float x1, float y1)
            {
                Fill(x0 - 0.5f, y0, x1 + 0.5f, y1, Dim(Ember, 0.8f), true); Fill(x0, y0, x1, y1, Hex(0xff9a3c), true);
                if (x1 - x0 < y1 - y0) Fill(x0 + 0.5f, y0, x1 - 0.5f, y1, Hex(0xffe08a), true); else Fill(x0, y0 + 0.5f, x1, y1 - 0.5f, Hex(0xffe08a), true);
            }

            void Front(Look look, Color accent, Tier tier)
            {
                switch (look)
                {
                    case Look.Generator:
                        Donut(8.6f, 8.6f, 3.9f, 0, Steel); Donut(8.6f, 8.6f, 3, 0, Cream); Fill(8.4f, 6.4f, 8.9f, 9, Red);
                        Louvres(15.5f, 5, 26.5f, 3, 2.6f);
                        Raise(3.6f, 12.6f, 28.4f, 27.9f, Graphite); Sunk(5, 14, 27, 26.5f, Pit);
                        Fire(5.6f, 26.4f, 26, 10); for (int i = 0; i < 4; i++) Raise(8 + i * 4.6f, 14, 9.4f + i * 4.6f, 26.5f, Graphite);
                        break;
                    case Look.GasEngine:
                        Porthole(11.5f, 16, 9.4f, 7, tier == Tier.Basic ? Graphite : accent, 5, Steel);
                        Raise(22.4f, 5.2f, 28.4f, 20.8f, Graphite); Sunk(23.4f, 6.2f, 27.4f, 19.8f, Pit); Fill(24, 10, 26.8f, 19.4f, Amber, true); Fill(24, 10, 26.8f, 10.5f, Lift(Amber, 0.5f), true);
                        Donut(25.4f, 24.2f, 2.4f, 0, Red); Donut(25.4f, 24.2f, 1, 0, Graphite);
                        break;
                    case Look.Furnace:
                        Porthole(8.5f, 8.8f, 5.2f, 3.8f, Graphite, 4, Steel);
                        Raise(17, 4.2f, 28, 13, Graphite); Sunk(18, 5.2f, 23.6f, 9, Pit); for (int i = 0; i < 4; i++) Fill(18.7f + i * 1.2f, 8.4f - (1 + i * 5 % 3) * 0.8f, 19.5f + i * 1.2f, 8.5f, Amber, true);
                        Lamp(24.6f, 5.4f, Green); Raise(18.4f, 10.2f, 20.4f, 12, Red); Raise(21.6f, 10.2f, 23.6f, 12, Steel); Raise(24.8f, 10.2f, 26.8f, 12, Steel);
                        Raise(3.8f, 13.9f, 28.2f, 28.1f, accent); Sunk(5, 15, 27, 27, Dim(Brick, 0.4f));
                        for (int i = 0; i < 5; i++) Rod(6.9f + i * 4.1f, 16, 8.7f + i * 4.1f, 26);
                        break;
                    case Look.BigFurnace:
                        Porthole(8.5f, 7.5f, 4.2f, 3, Graphite, 4, Copper); Porthole(23.5f, 7.5f, 4.2f, 3, Graphite, 4, Copper);
                        Raise(14, 4.2f, 18, 11, Graphite); for (int i = 0; i < 3; i++) Fill(15, 5.2f + i * 1.9f, 17, 6.4f + i * 1.9f, Green, true);
                        Raise(3.2f, 11.9f, 28.8f, 28.2f, accent); Sunk(4.5f, 13, 27.5f, 27, Dim(Brick, 0.4f));
                        for (int i = 0; i < 3; i++) Rod(6, 14.6f + i * 4.2f, 26, 16.8f + i * 4.2f);
                        break;
                    case Look.Blast:
                        Raise(3, 5, 29, 8.4f, Copper); foreach (float x in new[] { 6f, 15f, 24f }) Raise(x, 4.4f, x + 2, 9, Graphite);
                        Raise(4, 10.4f, 28, 28.2f, Graphite); Sunk(6, 12, 26, 27, Dim(Brick, 0.5f)); Fire(6.5f, 25.5f, 27, 9);
                        Fill(6, 25, 26, 27, Hex(0xffb347), true); Fill(6, 25, 26, 25.6f, Hex(0xffe9a0), true);
                        break;
                    case Look.Smasher:
                        Raise(3.3f, 3.2f, 28.7f, 28.3f, Graphite); Sunk(4.5f, 3.6f, 27.5f, 28, Pit);
                        Raise(5.5f, 3.6f, 8, 23, Steel); Raise(24, 3.6f, 26.5f, 23, Steel); Raise(14, 3.6f, 18, 9, Pale); Raise(7.5f, 9, 24.5f, 15, Steel); Fill(9, 14, 23, 15, Copper);
                        Fill(11, 19.4f, 21, 21.6f, Ember, true); Fill(12, 19.8f, 20, 21, Amber, true);
                        Raise(4.5f, 21.8f, 27.5f, 28, Foot); Hazard(5, 24.4f, 27, 27);
                        break;
                    case Look.Crusher:
                        Raise(3.7f, 4.7f, 28.3f, 22.3f, accent); Sunk(5, 6, 27, 21, Pit);
                        foreach (float y in new[] { 7f, 14f })
                        {
                            Raise(5, y, 27, y + 6, Dim(Steel, 0.85f));
                            for (int i = 0; i < 5; i++) Raise(6.2f + i * 4.1f + (y > 10 ? 1.6f : 0), y + 1.2f, 8.4f + i * 4.1f + (y > 10 ? 1.6f : 0), y + 4.6f, Pale);
                        }
                        Raise(8, 23.2f, 21, 28, Graphite); Sunk(9, 24, 20, 27, Pit); Lamp(24.4f, 24, Green);
                        break;
                    case Look.Battery:
                        Raise(3.8f, 4.8f, 28.2f, 21.4f, accent); Sunk(5, 6, 27, 20.2f, Pit);
                        for (int i = 0; i < 3; i++) { float x = 6.5f + i * 6.8f; Raise(x, 9, x + 5.4f, 20.2f, Steel); Raise(x + 1.4f, 7.4f, x + 4, 9, Copper); Fill(x, 13, x + 5.4f, 16, i == 1 ? Red : Graphite); }
                        Raise(5, 22.4f, 27, 27, Graphite); Sunk(6, 23.2f, 26, 26.2f, Pit); for (int i = 0; i < 8; i++) Fill(6.8f + i * 2.35f, 23.9f, 8.6f + i * 2.35f, 25.6f, i < 6 ? Green : Dim(Green, 0.25f), true);
                        break;
                    case Look.Solar:
                        for (int i = 0; i < 4; i++) Raise(5, 5 + i * 2.9f, 27, 6.8f + i * 2.9f, Steel);
                        Raise(5, 17.6f, 27, 26.8f, Graphite); Sunk(6, 18.6f, 26, 25.8f, Pit); Fill(8, 23.2f, 22, 24.4f, Green, true); for (int i = 0; i < 9; i++) Fill(8 + i * 1.8f, 20.4f, 8.5f + i * 1.8f, i % 4 == 0 ? 22.4f : 21.6f, Pale);
                        break;
                    case Look.TwinRefinery:
                        foreach (float x in new[] { 5f, 18f }) { Raise(x - 0.9f, 3.4f, x + 9.9f, 22.9f, Steel); Oil(x, 4, x + 9, 22); }
                        Raise(12, 7, 20, 9, accent); Raise(12, 13, 20, 15, accent); Sunk(7, 24.6f, 19, 26.8f, Pit); Lamp(22, 24.6f, Green);
                        break;
                    case Look.Refinery:
                        Raise(3.8f, 3.8f, 15.2f, 26.4f, accent); Oil(5, 5, 14, 25.2f);
                        Raise(17.4f, 3.4f, 21, 28.3f, Steel); Raise(24, 3.4f, 27.4f, 28.3f, Copper);
                        foreach (float y in new[] { 7f, 23.5f }) { Raise(16.8f, y, 21.6f, y + 2, Graphite); Raise(23.4f, y, 28, y + 2, Graphite); }
                        Raise(19, 14.6f, 26, 17.4f, Steel); Donut(22.5f, 16, 3.6f, 0, Red); Donut(22.5f, 16, 2.4f, 0, Graphite); Fill(19.4f, 15.6f, 25.6f, 16.5f, Red); Fill(22, 13, 23, 19, Red);
                        break;
                    case Look.Extractor:
                        Raise(4.1f, 3.4f, 27.9f, 15.9f, accent); Sunk(5, 4, 27, 15, Hex(0x3a3830));
                        for (int x = U(5.5f); x < U(26.5f); x++) { float level = 8f + 0.6f * Mathf.Sin(x * 0.28f); Fill(x / 2f, level, x / 2f + 0.5f, 14.5f, Cream); Fill(x / 2f, level, x / 2f + 0.5f, level + 0.5f, Hex(0xfbf6e0)); }
                        Sunk(5, 17, 27, 28, Pit); Porthole(10.8f, 22.5f, 4.8f, 3.4f, Steel, 6, Pale); Porthole(21.2f, 22.5f, 4.8f, 3.4f, Steel, 6, Pale);
                        break;
                    case Look.ItemPump: Porthole(16, 15.8f, 11.6f, 8.6f, Graphite, 6, Copper); Lamp(3.4f, 22.6f, Green); break;
                    case Look.FluidPump: Porthole(16, 15.8f, 11.6f, 8.6f, Hex(0x3f7480), 6, Hex(0x6fb4c4)); Lamp(3.4f, 22.6f, Green); break;
                    case Look.OilPump:
                        Raise(4.8f, 4.2f, 27.2f, 27.6f, accent); Sunk(6, 5.4f, 26, 26.4f, Pit);
                        foreach (float x in new[] { 8f, 18f }) { Raise(x + 1.8f, 5.4f, x + 4.2f, 16, Pale); Raise(x, 15.5f, x + 6, 26.4f, Steel); Raise(x - 0.6f, 15, x + 6.6f, 17, Copper); }
                        break;
                    case Look.Farm:
                        Raise(2.8f, 3.6f, 29.2f, 22.4f, accent); Sunk(4, 4.8f, 28, 21.2f, Hex(0x16302b)); Fill(4, 4.8f, 28, 6, Hex(0x3a6d5c));
                        Fill(4, 19, 28, 21.2f, Hex(0x4a2f1c)); for (int i = 0; i < 9; i++) Fill(4.6f + i * 2.6f, 19, 5.6f + i * 2.6f, 19.6f, Hex(0x7a5233));
                        Raise(4, 7.4f, 28, 8.8f, Steel);
                        Sprout(8.5f, 19, 5, Hex(0x4f9a35), Hex(0x9fd65f)); Sprout(16, 19, 6, Hex(0x4f9a35), Hex(0x9fd65f)); Sprout(23.5f, 19, 8, Hex(0xcf9b33), Hex(0xffe07a));
                        Sunk(5, 24, 20, 27, Pit); Lamp(24, 24.2f, Green);
                        break;
                    case Look.Monitor:
                    {
                        Raise(2.8f, 3.4f, 29.2f, 24.6f, Graphite); Sunk(4, 4.6f, 28, 23.4f, Hex(0x0b1614));
                        for (int i = 1; i < 6; i++) Fill(4 + i * 4, 5.4f, 4.5f + i * 4, 23, Hex(0x17302a), true); for (int i = 1; i < 5; i++) Fill(4.4f, 4.6f + i * 3.8f, 27.6f, 5.1f + i * 3.8f, Hex(0x17302a), true);
                        float[] bars = { 9, 13, 6, 11, 8, 12, 4, 10, 7 };
                        for (int i = 0; i < 9; i++)
                        {
                            float x = 5.6f + i * 2.1f + i / 3 * 1.4f, h = bars[i] * 1.1f; var bar = i < 3 ? Green : i < 6 ? Hex(0x65cfbf) : Amber;
                            Fill(x, 22 - h, x + 1.5f, 22, Dim(bar, 0.85f), true); Fill(x, 22 - h, x + 1.5f, 22.5f - h, Lift(bar, 0.5f), true);
                        }
                        Louvres(5, 25.2f, 19, 1, 2.4f); Lamp(24, 25.2f, Green);
                        break;
                    }
                    case Look.Quarry:
                        Hazard(3, 4, 29, 7.4f); Raise(6, 8.6f, 26, 22.4f, accent); Sunk(7, 9.6f, 25, 21.4f, Pit);
                        for (int y = U(11); y < U(20.5f); y++) { float half = (20.5f - y / 2f) * 0.5f; for (int x = U(16 - half); x < U(16 + half); x++) Px(x, y, (x + y * 2) % 9 < 4 ? Steel : Graphite); }   // the drill
                        Sunk(5, 24.2f, 20, 27, Pit); for (int i = 0; i < 4; i++) Fill(6 + i * 3, 25, 8 + i * 3, 26.2f, Amber, true); Lamp(24, 24.4f, Green);
                        break;
                    case Look.Bench: case Look.AutoBench: case Look.HugeBench: case Look.AutoBench4: case Look.AutoBench5:
                        Raise(2.8f, 4.8f, 29.2f, 26.2f, accent); Sunk(4, 6, 28, 25, Hex(0x2a2f33));
                        Raise(7, 9, 25, 11, Steel); Raise(7, 14, 25, 16, Steel); for (int i = 0; i < 4; i++) Raise(9 + i * 4, 17, 11 + i * 4, 23, i % 2 == 0 ? Pale : Copper);
                        if (look != Look.Bench && look != Look.HugeBench) Lamp(24.6f, 5, Green);
                        break;
                    case Look.Research:   // a wide screen: a brain of dots and lines, and a graph under it; the slot for cartridges
                        Raise(2.8f, 3.6f, 29.2f, 21.4f, Graphite); Sunk(4, 4.8f, 28, 20.2f, Hex(0x07161c));
                        float[] nx = { 7, 7, 7, 12, 12, 12, 12, 17, 17, 17, 22, 25 }, ny = { 8, 12.4f, 16.8f, 6.6f, 10.4f, 14.4f, 18.2f, 8.4f, 12.4f, 16.4f, 12.4f, 12.4f };
                        int[] layer = { 0, 0, 0, 1, 1, 1, 1, 2, 2, 2, 3, 4 };
                        for (int i = 0; i < 12; i++) for (int j = 0; j < 12; j++) if (layer[j] == layer[i] + 1) Wire(nx[i], ny[i], nx[j], ny[j], Hex(0x1f5f70));
                        for (int i = 0; i < 12; i++) Disc(nx[i], ny[i], i == 11 ? 1.5f : 1f, i == 11 ? Hex(0xd8fbff) : Hex(0x5fd8ec), true);
                        Raise(4, 23, 17, 27.6f, Steel); Sunk(5.4f, 24.4f, 15.6f, 26.2f, Pit); Lamp(19, 24, Hex(0x5fd8ec)); Lamp(22, 24, Green); Lamp(25, 24, Amber);
                        break;
                    case Look.Server:   // six blades with their lamps
                        Raise(2.8f, 3.6f, 29.2f, 28.2f, Graphite); Sunk(4, 4.6f, 28, 27.6f, Pit);
                        for (int i = 0; i < 6; i++)
                        {
                            float y = 5.2f + i * 3.7f;
                            Raise(4.6f, y, 27.4f, y + 3.1f, i % 2 == 0 ? Hex(0x39424b) : Hex(0x424c56)); Raise(5.2f, y + 0.6f, 6.4f, y + 2.5f, accent);
                            for (int k = 0; k < 6; k++) Fill(8 + k * 1.6f, y + 0.8f, 8.8f + k * 1.6f, y + 2.3f, Pit);
                            Fill(19, y + 1f, 20, y + 2, Hex(0x5fd8ec), true); Fill(21.2f, y + 1f, 22.2f, y + 2, i % 3 == 1 ? Dim(Hex(0x5fd8ec), 0.3f) : Hex(0x5fd8ec), true); Fill(24.6f, y + 1f, 25.6f, y + 2, i == 4 ? Amber : Green, true);
                        }
                        break;
                    case Look.SuitBench:   // the outline of a suit on a screen, tools on both sides
                        Raise(7.8f, 3.6f, 24.2f, 27.8f, accent); Sunk(9, 4.8f, 23, 26.6f, Hex(0x07161c));
                        Color line = Hex(0x5fd8ec), dim = Hex(0x23687a);
                        Fill(14.4f, 6, 17.6f, 9, line, true); Fill(12.4f, 9.8f, 19.6f, 16.4f, dim, true); Fill(14.4f, 11, 17.6f, 13.4f, Hex(0xd8fbff), true);
                        Fill(10.4f, 10, 11.8f, 16.6f, line, true); Fill(20.2f, 10, 21.6f, 16.6f, line, true); Fill(12.6f, 17.2f, 15.4f, 25, line, true); Fill(16.6f, 17.2f, 19.4f, 25, line, true);
                        foreach (float x in new[] { 3.4f, 25.4f }) { Raise(x, 6, x + 3.2f, 16, Steel); Raise(x + 0.8f, 16, x + 2.4f, 21, Copper); Lamp(x + 0.4f, 23.6f, x < 16 ? Green : Amber); }
                        break;
                    case Look.Reactor:   // a thick window on the glowing core, with the fuel rods standing in it
                        Raise(3.6f, 3.4f, 28.4f, 25.4f, Steel); Sunk(5, 4.6f, 27, 24, Hex(0x0e2b3d)); Fill(6.5f, 7, 25.5f, 22.5f, Hex(0x1f6f96), true); Fill(8, 19.5f, 24, 22.5f, Hex(0x9deeff), true);
                        for (int i = 0; i < 4; i++) { float x = 8.4f + i * 4.6f; Raise(x, 5.4f, x + 1.8f, 21, Hex(0x8fbf45)); Fill(x, 9, x + 0.5f, 19, Hex(0xd6f29a), true); }
                        Hazard(5, 25.8f, 20, 28); Lamp(23, 25.4f, Hex(0x9acb4c));
                        break;
                    case Look.Windmill: Donut(16, 16, 11.5f, 0, Graphite); Donut(16, 16, 9.5f, 0, accent); Donut(16, 16, 6, 0, Graphite); Donut(16, 16, 3.5f, 0, Steel); break;
                    case Look.Charger: Cells(accent); break;
                    case Look.Totem:
                        Raise(4.4f, 3.8f, 27.6f, 28, Graphite); Sunk(6, 5.4f, 26, 26.4f, Pit); Raise(10, 23.4f, 22, 26.4f, Steel); Raise(10, 5.4f, 22, 7.6f, Steel);
                        for (int y = U(8); y < U(23.4f); y++)   // the crystal: two bright facets and two in shade
                            for (int x = U(10); x < U(22); x++)
                            {
                                float dx = (x + 0.5f) / 2f - 16f, dy = (y + 0.5f) / 2f - 15.7f;
                                if (Mathf.Abs(dx) / 4.8f + Mathf.Max(0f, Mathf.Abs(dy) - 3.4f) / 4.3f > 1f) continue;
                                Px(x, y, Dim(Hex(0xd8344a), dx < -1.4f ? 1.25f : dx < 0f ? 1f : dx < 2f ? 0.78f : 0.58f), true);
                            }
                        foreach (float x in new[] { 7.4f, 22.6f }) Raise(x, 14.6f, x + 2, 17.4f, Copper);
                        break;
                    default: Louvres(7, 8, 25, 5); break;
                }
            }

            // A thin glowing line between two points.
            void Wire(float x0, float y0, float x1, float y1, Color c)
            {
                int steps = Mathf.CeilToInt(Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0)) * 2f);
                for (int i = 0; i <= steps; i++) Px(U(Mathf.Lerp(x0, x1, i / (float)steps)), U(Mathf.Lerp(y0, y1, i / (float)steps)), c, true);
            }

            void Louvre(float x, float y0, float y1) { for (float y = y0; y < y1; y += 2.4f) { Fill(x, y, x + 2.4f, y + 1.2f, Pit); Raise(x, y + 1.2f, x + 2.4f, y + 2.2f, Steel); } }

            void Oil(float x0, float y0, float x1, float y1)
            {
                Sunk(x0, y0, x1, y1, Pit);
                for (int y = U(y0 + 2.5f); y < U(y1); y++) Fill(x0 + 0.5f, y / 2f, x1 - 0.5f, y / 2f + 0.5f, Color.Lerp(Hex(0xe0a23c), Hex(0x2a1c12), (y / 2f - y0) / (y1 - y0)));
                Fill(x0 + 0.5f, y0 + 2.5f, x1 - 0.5f, y0 + 3, Hex(0xffdc92)); Fill(x0 + 1, y0 + 1, x0 + 1.5f, y1 - 1, Color.Lerp(Hex(0xe0a23c), Color.white, 0.4f));
            }

            void Sprout(float x, float ground, float h, Color leaf, Color light)
            {
                Fill(x, ground - h, x + 0.5f, ground, leaf);
                for (float y = ground - 1.5f; y > ground - h; y -= 1.6f) { Fill(x - 1, y, x, y + 0.5f, leaf); Fill(x - 1.8f, y - 0.6f, x - 0.8f, y, light); Fill(x + 0.5f, y - 0.5f, x + 1.5f, y, leaf); Fill(x + 1.3f, y - 1.1f, x + 2.3f, y - 0.5f, light); }
                Fill(x - 0.5f, ground - h - 0.5f, x + 1, ground - h + 0.5f, light);
            }

            /// <summary>Brushed metal, a little dirt that gathers low down, and here and there a scratch.</summary>
            public Color32[] Done(int salt)
            {
                var done = new Color32[N * N];
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        var c = art[y * N + x];
                        if (!bright[y * N + x])
                        {
                            float brush = BlockAtlas.Hash((x + (int)(BlockAtlas.Hash(0, y, salt + 41) * 23f)) / 13, y, salt), grain = BlockAtlas.Hash(x, y, salt + 7);
                            float dirt = Smooth(x / 11f, y / 11f, salt + 19) * Mathf.Lerp(0.35f, 1f, y / 63f);
                            float k = 0.965f + 0.055f * brush + 0.035f * grain - 0.13f * dirt * dirt + 0.03f * (1f - y / 63f);
                            c = new Color(c.r * k, c.g * (k - 0.012f * dirt), c.b * (k - 0.03f * dirt), 1f);
                            if (grain > 0.9955f && c.g > 0.4f) c = Lift(c, 0.22f);
                        }
                        done[(N - 1 - y) * N + x] = new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), 1f);
                    }
                return done;
            }

            static float Smooth(float x, float y, int salt)
            {
                int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(y);
                float u = Mathf.SmoothStep(0, 1, x - i), v = Mathf.SmoothStep(0, 1, y - j);
                return Mathf.Lerp(Mathf.Lerp(BlockAtlas.Hash(i, j, salt), BlockAtlas.Hash(i + 1, j, salt), u), Mathf.Lerp(BlockAtlas.Hash(i, j + 1, salt), BlockAtlas.Hash(i + 1, j + 1, salt), u), v);
            }
        }
    }
}
