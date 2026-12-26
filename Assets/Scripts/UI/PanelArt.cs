using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The pictures of the machine panels (Oliver, 26 Dec 2026: every machine its own picture, all of one family, and it fills up red).
    /// Each is a small pixel picture made here in code. A letter is one square:
    ///   # the picture, o a lighter square, x a darker one, w the frame round it (never fills), . nothing.
    /// MachineFace draws it twice: faint for what is still to come, and glowing red to orange for what is done.
    /// </summary>
    public sealed class PanelArt
    {
        /// <summary>Which way it fills.</summary>
        public enum Way { Up, Right, Down }

        public readonly int W, H;
        public readonly Way Fills;
        readonly string[] rows;
        Texture2D lit, dim;

        PanelArt(Way way, string[] rows)
        {
            Fills = way;
            this.rows = rows;
            H = rows.Length;
            foreach (var r in rows) W = Mathf.Max(W, r.Length);
        }

        static readonly Color Deep = new Color(0.74f, 0.07f, 0.10f), Hot = new Color(1f, 0.27f, 0.13f), Tip = new Color(1f, 0.70f, 0.24f);

        /// <summary>The colour of everything that is done or stored: deep red where it began, orange at the front.</summary>
        public static Color Ember(float t) => t < 0.55f ? Color.Lerp(Deep, Hot, t / 0.55f) : Color.Lerp(Hot, Tip, (t - 0.55f) / 0.45f);

        char At(int x, int y) => y < 0 || y >= H || x < 0 || x >= rows[y].Length ? '.' : rows[y][x];

        Texture2D Bake(bool done)
        {
            var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    char c = At(x, y);
                    var col = new Color(1f, 1f, 1f, 0f);
                    if (c == 'w') { if (!done) col = new Color(0.66f, 0.84f, 0.95f, 0.75f); }
                    else if (c != '.' && c != ' ')
                    {
                        float along = Fills == Way.Right ? (x + 0.5f) / W : Fills == Way.Up ? 1f - (y + 0.5f) / H : (y + 0.5f) / H;
                        col = done ? Ember(along) : new Color(0.60f, 0.82f, 0.96f, 0.20f);
                        if (c == 'o') col = done ? Color.Lerp(col, new Color(1f, 0.93f, 0.70f), 0.45f) : new Color(0.72f, 0.90f, 1f, 0.32f);
                        if (c == 'x') col = done ? Color.Lerp(col, Color.black, 0.32f) : new Color(0.50f, 0.72f, 0.88f, 0.12f);
                    }
                    px[(H - 1 - y) * W + x] = col;
                }
            t.SetPixels(px);
            t.Apply(false, true);
            return t;
        }

        public Texture2D Lit => lit != null ? lit : lit = Bake(true);
        public Texture2D Dim => dim != null ? dim : dim = Bake(false);

        /// <summary>How many squares are part of the picture (for the check in UiTests).</summary>
        public int Squares { get { int n = 0; foreach (var r in rows) foreach (char c in r) if (c != '.' && c != ' ' && c != 'w') n++; return n; } }

        /// <summary>Only letters that mean something.</summary>
        public bool Sound { get { foreach (var r in rows) foreach (char c in r) if ("#oxw. ".IndexOf(c) < 0) return false; return true; } }

        // ---- putting pictures together -----------------------------------------------------------------------------

        /// <summary>Side by side, each in the middle of the height, with this many empty squares between.</summary>
        static string[] Row(int gap, params string[][] parts)
        {
            int h = 0;
            foreach (var p in parts) h = Mathf.Max(h, p.Length);
            var made = new string[h];
            for (int y = 0; y < h; y++)
            {
                var line = "";
                for (int i = 0; i < parts.Length; i++)
                {
                    int w = 0, top = (h - parts[i].Length + 1) / 2;
                    foreach (var r in parts[i]) w = Mathf.Max(w, r.Length);
                    string part = y >= top && y < top + parts[i].Length ? parts[i][y - top] : "";
                    line += (i > 0 ? new string('.', gap) : "") + part.PadRight(w, '.');
                }
                made[y] = line;
            }
            return made;
        }

        static string[] Shape(int w, int h, System.Func<float, float, char> at)
        {
            var made = new string[h];
            for (int y = 0; y < h; y++)
            {
                var line = new char[w];
                for (int x = 0; x < w; x++) line[x] = at(x + 0.5f - w / 2f, h / 2f - y - 0.5f);
                made[y] = new string(line);
            }
            return made;
        }

        static float Turn(float x, float y) => Mathf.Repeat(Mathf.Atan2(y, x) * Mathf.Rad2Deg, 360f);

        // ---- the shapes --------------------------------------------------------------------------------------------

        static readonly string[] flame =
        {
            ".......#........",
            ".......##.......",
            "......###.......",
            "......####......",
            ".....#####..#...",
            "....######..##..",
            "...#######.###..",
            "..############..",
            "..#############.",
            ".#####oo#######.",
            ".####oooo######.",
            ".###oooooo#####.",
            ".###ooooooo####.",
            ".####oooooo###..",
            "..###ooooo###...",
            "....#######.....",
        };

        static readonly string[] arrow =
        {
            "..............#.........",
            "..............###.......",
            "..............#####.....",
            "ooooooooooooooooo####...",
            "#######################.",
            "########################",
            "#######################.",
            "xxxxxxxxxxxxxx#######...",
            "..............#####.....",
            "..............###.......",
            "..............#.........",
        };

        static readonly string[] chevron = { "#....", "##...", ".##..", "..##.", "...##", "..##.", ".##..", "##...", "#...." };

        // A lump of ore on the left that comes apart, and a heap of dust on the right.
        static readonly string[] crumble =
        {
            "...####........................",
            "..#oo###.......................",
            ".##oo####...#..................",
            ".#########.....................",
            "####x####...#...#..............",
            "###xx###..#............#.......",
            "#####oo##...#..#..#............",
            "####ooo#.#.......#....#..o.....",
            "########..#..#.#....#..........",
            "###x#####...#.....#...#.##..#..",
            ".##xx###.#....#.#....#.####....",
            ".#######...#.#....#..###oo##...",
            "..#####..#....#..#.####ooo####.",
            "...###....#.#...#.############.",
        };

        static readonly string[] ingot =
        {
            "...ooooooo..",
            "..oooooooo#.",
            "..#########.",
            ".##########x",
            ".#########xx",
            "##########xx",
            "#########xx.",
        };
        static readonly string[] plate = { "..oooooooooo", ".ooooooooooo", "############", "xxxxxxxxxxx." };

        static readonly string[] drop =
        {
            "....#.....",
            "....##....",
            "...###....",
            "...####...",
            "..#####...",
            "..######..",
            ".#######..",
            ".########.",
            "##o#######",
            "#oo#######",
            "#oo#######",
            "##oo#####.",
            ".#######..",
            "...####...",
        };

        static readonly string[] can =
        {
            ".#####......",
            ".#...###....",
            ".#...#####..",
            "############",
            "#oo########x",
            "#o#..##..##x",
            "#o##....###x",
            "#o###..####x",
            "#o##....###x",
            "#o#..##..##x",
            "#o#########x",
            "###########x",
            ".#########x.",
        };

        static readonly string[] rubber =
        {
            "...#####...",
            ".##ooo####.",
            "##ooo######",
            "##oo#######",
            "##########x",
            "#########xx",
            ".#######xx.",
            "...#xxx....",
        };

        static readonly string[] sprout =
        {
            "..............##",
            ".##.........####",
            "######.....#####",
            "#######...#####.",
            ".#######..#####.",
            "..######.#####..",
            "....####.###....",
            "......####......",
            ".......##.......",
            ".......##.......",
            ".......##.......",
            ".......##.......",
            "..xxxxxxxxxxxx..",
            ".xxxxxxxxxxxxxx.",
            "xxxxxxxxxxxxxxxx",
        };

        static readonly string[] bit =
        {
            "...######...",
            "...######...",
            ".##########.",
            ".oooooooooo.",
            "xxxxxxxxxxxx",
            ".##########.",
            "..oo######..",
            "..xxxxxxxx..",
            "..########..",
            "...oo####...",
            "...xxxxxx...",
            "...######...",
            "....o###....",
            "....xxxx....",
            ".....##.....",
            ".....##.....",
        };

        static readonly string[] bolt =
        {
            "....####",
            "...####.",
            "..####..",
            ".####...",
            "#######.",
            "..####..",
            "..###...",
            ".###....",
            ".##.....",
            "##......",
            "#.......",
        };

        static readonly string[] gusts =
        {
            "..........####......",
            ".........##..##.....",
            ".............##.....",
            "##############......",
            "....................",
            "################....",
            "...............###..",
            ".................##.",
            "..........##....##..",
            "###########.#####...",
            "....................",
            ".....##...##........",
            "......#####.........",
        };

        // Five cells in a case with a pole on the right.
        static string[] Battery()
        {
            const int w = 34, h = 14;
            var made = new string[h];
            for (int y = 0; y < h; y++)
            {
                var line = new char[w];
                for (int x = 0; x < w; x++)
                {
                    bool edge = x < 32 && (y == 0 || y == h - 1 ? x > 0 && x < 31 : x == 0 || x == 31), pole = x >= 32 && y >= 4 && y <= 9;
                    bool cell = x >= 2 && x <= 29 && y >= 2 && y <= h - 3 && (x - 2) % 6 != 5;
                    line[x] = edge || pole ? 'w' : cell ? (y <= 3 ? 'o' : y >= h - 4 ? 'x' : '#') : '.';
                }
                made[y] = new string(line);
            }
            return made;
        }

        static string[] Sun() => Shape(19, 19, (x, y) =>
        {
            float d = Mathf.Sqrt(x * x + y * y), a = Mathf.Abs(Mathf.DeltaAngle(Turn(x, y), Mathf.Round(Turn(x, y) / 45f) * 45f));
            return d < 2.4f ? 'o' : d < 4.7f ? '#' : d > 6f && d < 9.4f && d * Mathf.Sin(a * Mathf.Deg2Rad) < 0.85f ? '#' : '.';
        });

        // Three blades round a hub: the sign for radiation.
        static string[] Trefoil() => Shape(19, 19, (x, y) =>
        {
            float d = Mathf.Sqrt(x * x + y * y), a = Mathf.Repeat(Turn(x, y) - 60f, 120f);
            return d < 1.9f ? 'o' : d > 3.1f && d < 9.4f && a < 60f ? (d > 7.6f ? 'x' : '#') : '.';
        });

        // The wheel of a turbine: bent blades in a ring.
        static string[] Fan() => Shape(19, 19, (x, y) =>
        {
            float d = Mathf.Sqrt(x * x + y * y), a = Mathf.Repeat(Turn(x, y) + d * 9f, 45f);
            return d > 8.3f && d < 9.5f ? 'w' : d < 2.2f ? 'o' : d < 7.6f && a < 26f ? (a < 8f ? 'o' : '#') : '.';
        });

        static string[] Gear() => Shape(17, 17, (x, y) =>
        {
            float d = Mathf.Sqrt(x * x + y * y), a = Mathf.Repeat(Turn(x, y) + 11.25f, 45f);
            return d < 2.6f ? '.' : d < 3.8f ? 'o' : d < 6.4f ? '#' : d < 8.6f && a < 22.5f ? 'x' : '.';
        });

        // A millstone from above: a hole in the middle and grooves.
        static string[] Mill() => Shape(17, 17, (x, y) =>
        {
            float d = Mathf.Sqrt(x * x + y * y), a = Mathf.Repeat(Turn(x, y) + d * 5f, 45f);
            return d < 1.9f || d > 8.4f ? '.' : d > 7.1f ? 'x' : a < 9f ? 'x' : a < 20f ? 'o' : '#';
        });

        static string[] Chip() => Shape(18, 18, (x, y) =>
        {
            float ax = Mathf.Abs(x), ay = Mathf.Abs(y), far = Mathf.Max(ax, ay), near = Mathf.Min(ax, ay);
            if (far > 6.4f) return far < 8.8f && near < 5.6f && Mathf.Repeat((ax > ay ? y : x) + 6f, 3f) < 1.5f ? 'x' : '.';
            return far < 2.6f ? 'o' : far > 3.4f && far < 4.6f ? 'x' : '#';
        });

        public static readonly PanelArt
            Flame = new PanelArt(Way.Up, flame), Arrow = new PanelArt(Way.Right, arrow),
            ToDust = new PanelArt(Way.Right, crumble), ToPlate = new PanelArt(Way.Right, Row(3, ingot, chevron, plate)),
            ToGasoline = new PanelArt(Way.Right, Row(3, drop, chevron, can)), ToRubber = new PanelArt(Way.Right, Row(3, drop, chevron, rubber)),
            GasCan = new PanelArt(Way.Up, can), Drop = new PanelArt(Way.Up, drop), Cells = new PanelArt(Way.Right, Battery()),
            SunDisc = new PanelArt(Way.Up, Sun()), Atom = new PanelArt(Way.Up, Trefoil()), Turbine = new PanelArt(Way.Up, Fan()),
            Cog = new PanelArt(Way.Up, Gear()), Millstone = new PanelArt(Way.Up, Mill()), Processor = new PanelArt(Way.Up, Chip()),
            Plant = new PanelArt(Way.Up, sprout), DrillBit = new PanelArt(Way.Down, bit), Bolt = new PanelArt(Way.Up, bolt), Gusts = new PanelArt(Way.Right, gusts);

        /// <summary>All of them, for the picture of the pictures and the check.</summary>
        public static readonly (string name, PanelArt art)[] All =
        {
            ("flame", Flame), ("arrow", Arrow), ("to dust", ToDust), ("to plate", ToPlate), ("to gasoline", ToGasoline), ("to rubber", ToRubber), ("can", GasCan), ("drop", Drop),
            ("battery", Cells), ("sun", SunDisc), ("atom", Atom), ("turbine", Turbine), ("gear", Cog), ("millstone", Millstone), ("processor", Processor), ("plant", Plant),
            ("drill", DrillBit), ("bolt", Bolt), ("wind", Gusts),
        };

        /// <summary>What a machine's panel shows while it works, or null for one without a picture of its own.</summary>
        public static PanelArt Of(BlockType t)
        {
            switch (t)
            {
                case BlockType.ClayKiln: return Arrow;   // its flame is the fuel under it
                case BlockType.Grinder: return Millstone;
                case BlockType.Macerator: case BlockType.IndustrialMacerator: case BlockType.TitaniumMacerator: return ToDust;
                case BlockType.IngotSmasher: case BlockType.TitaniumSmasher: return ToPlate;
                case BlockType.Refinery: case BlockType.TitaniumRefinery: return ToGasoline;
                case BlockType.RubberExtractor: case BlockType.TitaniumExtractor: return ToRubber;
                case BlockType.Generator: return Flame;
                case BlockType.GasolineGenerator: return GasCan;
                case BlockType.TitaniumGenerator: return Turbine;
                case BlockType.UraniumReactor: return Atom;
                case BlockType.Windmill: return Gusts;
                case BlockType.ResearchTable: case BlockType.ServerRack: return Processor;
            }
            if (Machines.IsElectricFurnace(t)) return Flame;
            if (Machines.IsBattery(t)) return Cells;
            if (Machines.IsSolar(t)) return SunDisc;
            if (Machines.IsAutoFarm(t)) return Plant;
            if (Quarry.IsController(t)) return DrillBit;
            return DeepItems.AutoSize(t) > 0 ? Cog : null;
        }
    }
}
