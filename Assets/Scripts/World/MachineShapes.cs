using System.Collections.Generic;
using UnityEngine;
using static Autonomia.ShapeArt;

namespace Autonomia
{
    /// <summary>
    /// The 3D bodies of machines and crafting tables (Oliver, 23 Dec 2026: "3D textures ... don't overdo it"). A machine still fills
    /// its block, but its faces have depth: chambers sunk into the front, louvres, frames, lids and chimneys. They go into the
    /// chunk's own mesh (ChunkMesherShapes.cs), so a machine costs no extra object or draw call. What moves is Machines/MachineMotion.cs.
    /// Since 25 Dec 2026 all of them stand in the same steel casing (Casing below): a head rail in the colour of the tier, a dark
    /// foot rail and two posts, with the one thing the machine does in the middle of its front.
    ///
    /// Everything is measured in 32nds of a block, like the machine pictures (World/MachineArt.cs): x to the right, y down from the
    /// top left corner, d out of the face (negative = into the machine). On a lid, down is towards the machine's front.
    /// </summary>
    public static class MachineShapes
    {
        /// <summary>One flat piece. P = (right, up, out) in blocks from the face's lower left corner, T = where in the tile (0..1).</summary>
        public struct Quad
        {
            public Vector3 A, B, C, D, Normal;
            public Vector2 Ta, Tb, Tc, Td;
            public bool OwnPicture, Glow;
            public float Tone;
        }

        // ---- sizes the moving parts share with the bodies (MachineMotion) ----
        internal static readonly Vector4 FireBox = new Vector4(5, 14, 27, 26.5f), KilnMouth = new Vector4(8, 9, 24, 23),
            Oven = new Vector4(5, 15, 27, 27), BigOven = new Vector4(4.5f, 13, 27.5f, 27), Press = new Vector4(4.5f, 3.6f, 27.5f, 28);

        /// <summary>Builds the pieces of one face.</summary>
        internal sealed class Relief
        {
            const float S = 1f / 32f;
            readonly List<Quad> quads = new List<Quad>();
            readonly List<(float x0, float y0, float x1, float y1)> holes = new List<(float, float, float, float)>();

            static Vector3 P(float x, float y, float d) => new Vector3(x * S, 1f - y * S, d * S);
            static Vector2 Art(float x, float y) => new Vector2(Mathf.Clamp(x, 0.32f, 31.68f) * S, 1f - Mathf.Clamp(y, 0.32f, 31.68f) * S);

            void Add(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Vector2 ta, Vector2 tb, Vector2 tc, Vector2 td, int look, float tone, bool glow) =>
                quads.Add(new Quad { A = a, B = b, C = c, D = d, Normal = normal, Ta = ta, Tb = tb, Tc = tc, Td = td, OwnPicture = look == Own, Tone = tone, Glow = glow });

            // A flat piece facing out.
            void Flat(float x0, float y0, float x1, float y1, float d, int look, float tone, bool glow = false)
            {
                Vector2 T(float x, float y) => look == Own ? Art(x, y) : Uv(look, x - x0, y1 - y);
                Add(P(x0, y1, d), P(x0, y0, d), P(x1, y0, d), P(x1, y1, d), Vector3.forward, T(x0, y1), T(x0, y0), T(x1, y0), T(x1, y1), look, tone, glow);
            }

            // The four sides between two depths: seen from outside (a box) or from inside (a chamber).
            void Walls(float x0, float y0, float x1, float y1, float d0, float d1, int look, float tone, bool inside, bool glow = false)
            {
                float w = d1 - d0;
                void Side(Vector3 low0, Vector3 high0, Vector3 high1, Vector3 low1, Vector3 normal, Vector2 at0, Vector2 at1, float length)
                {
                    // low0..low1 runs to the right when seen from the side that shows.
                    if (look == Own) Add(low0, high0, high1, low1, normal, at0, at0, at1, at1, look, tone, glow);
                    else Add(low0, high0, high1, low1, normal, Uv(look, 0, 0), Uv(look, 0, w), Uv(look, length, w), Uv(look, length, 0), look, tone, glow);
                }
                float n = inside ? -1f : 1f, k = 0.5f;
                // left, right, top, bottom side of the rectangle; own pictures repeat the row of pixels along the edge
                Vector3 a, b;
                a = P(x0, inside ? y1 : y0, 0); b = P(x0, inside ? y0 : y1, 0);
                Side(a + O(d0), a + O(d1), b + O(d1), b + O(d0), new Vector3(-n, 0, 0), Art(x0 + k, inside ? y1 : y0), Art(x0 + k, inside ? y0 : y1), y1 - y0);
                a = P(x1, inside ? y0 : y1, 0); b = P(x1, inside ? y1 : y0, 0);
                Side(a + O(d0), a + O(d1), b + O(d1), b + O(d0), new Vector3(n, 0, 0), Art(x1 - k, inside ? y0 : y1), Art(x1 - k, inside ? y1 : y0), y1 - y0);
                a = P(inside ? x0 : x1, y0, 0); b = P(inside ? x1 : x0, y0, 0);
                Side(a + O(d0), a + O(d1), b + O(d1), b + O(d0), new Vector3(0, n, 0), Art(inside ? x0 : x1, y0 + k), Art(inside ? x1 : x0, y0 + k), x1 - x0);
                a = P(inside ? x1 : x0, y1, 0); b = P(inside ? x0 : x1, y1, 0);
                Side(a + O(d0), a + O(d1), b + O(d1), b + O(d0), new Vector3(0, -n, 0), Art(inside ? x1 : x0, y1 - k), Art(inside ? x0 : x1, y1 - k), x1 - x0);
            }
            static Vector3 O(float d) => new Vector3(0, 0, d * S);

            /// <summary>Presses a rectangle of the face in. Rectangles must not overlap.</summary>
            public Relief Sink(float x0, float y0, float x1, float y1, float depth, int floor = Own, float tone = 0.86f, int wall = Own)
            {
                holes.Add((x0, y0, x1, y1));
                Flat(x0, y0, x1, y1, -depth, floor, tone);
                Walls(x0, y0, x1, y1, -depth, 0f, floor == Own ? Own : wall == Own ? floor : wall, tone * 0.9f, true);
                return this;
            }

            /// <summary>A block standing on the face (or in a chamber), from depth d0 out to d1.</summary>
            public Relief Box(float x0, float y0, float x1, float y1, float d0, float d1, int look = Own, float tone = 1f, bool glow = false)
            {
                Flat(x0, y0, x1, y1, d1, look, tone, glow);
                Walls(x0, y0, x1, y1, d0, d1, look, glow ? tone : tone * 0.92f, false, glow);
                return this;
            }

            /// <summary>A round (eight-sided) one.</summary>
            public Relief Disc(float cx, float cy, float r, float d0, float d1, int look = Own, float tone = 1f)
            {
                const int n = 8;
                Vector3 C(int i, float d) { float a = (i + 0.5f) * Mathf.PI * 2f / n; return P(cx + Mathf.Sin(a) * r, cy - Mathf.Cos(a) * r, d); }
                Vector2 T(int i, float k) { float a = (i + 0.5f) * Mathf.PI * 2f / n, x = Mathf.Sin(a) * k, y = -Mathf.Cos(a) * k; return look == Own ? Art(cx + x * r, cy + y * r) : Uv(look, 4 + x * 3.4f, 4 - y * 3.4f); }
                for (int i = 0; i < n; i++)
                {
                    float a = (i + 1) * Mathf.PI * 2f / n;
                    Add(C(i + 1, d0), C(i + 1, d1), C(i, d1), C(i, d0), new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0), T(i + 1, 0.95f), T(i + 1, 0.95f), T(i, 0.95f), T(i, 0.95f), look, tone * 0.92f, false);
                }
                // The lid: three quads make an octagon.
                Add(C(5, d1), C(6, d1), C(7, d1), C(4, d1), Vector3.forward, T(5, 1), T(6, 1), T(7, 1), T(4, 1), look, tone, false);
                Add(C(4, d1), C(7, d1), C(0, d1), C(3, d1), Vector3.forward, T(4, 1), T(7, 1), T(0, 1), T(3, 1), look, tone, false);
                Add(C(3, d1), C(0, d1), C(1, d1), C(2, d1), Vector3.forward, T(3, 1), T(0, 1), T(1, 1), T(2, 1), look, tone, false);
                return this;
            }

            /// <summary>A twelve-sided ring: the rim of a round opening. It covers the corners of a square chamber behind it.</summary>
            public Relief Ring(float cx, float cy, float outer, float inner, float d0, float d1, int look, float tone = 1f)
            {
                const int n = 12;
                Vector3 C(int i, float r, float d) { float a = (i + 0.5f) * Mathf.PI * 2f / n; return P(cx + Mathf.Sin(a) * r, cy - Mathf.Cos(a) * r, d); }
                for (int i = 0; i < n; i++)
                {
                    float a = (i + 1) * Mathf.PI * 2f / n, w = outer - inner, s = i * 2.6f % 4f;
                    var way = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0);
                    Vector2 low = Uv(look, s, 0.8f), low1 = Uv(look, s + 3f, 0.8f), high = Uv(look, s, 0.8f + w), high1 = Uv(look, s + 3f, 0.8f + w);
                    Add(C(i + 1, inner, d1), C(i, inner, d1), C(i, outer, d1), C(i + 1, outer, d1), Vector3.forward, low1, low, high, high1, look, tone, false);
                    Add(C(i + 1, outer, d0), C(i + 1, outer, d1), C(i, outer, d1), C(i, outer, d0), way, low1, high1, high, low, look, tone * 0.92f, false);
                    Add(C(i, inner, d0), C(i, inner, d1), C(i + 1, inner, d1), C(i + 1, inner, d0), -way, low, high, high1, low1, look, tone * 0.85f, false);
                }
                return this;
            }

            /// <summary>A raised frame round a rectangle.</summary>
            public Relief Frame(float x0, float y0, float x1, float y1, float w, float high, int look, float tone = 1f) =>
                Box(x0 - w, y0 - w, x1 + w, y0, 0f, high, look, tone).Box(x0 - w, y1, x1 + w, y1 + w, 0f, high, look, tone)
                .Box(x0 - w, y0, x0, y1, 0f, high, look, tone).Box(x1, y0, x1 + w, y1, 0f, high, look, tone);

            /// <summary>The rest of the face, flat, round the chambers.</summary>
            public Quad[] Done()
            {
                var xs = new List<float> { 0, 32 }; var ys = new List<float> { 0, 32 };
                foreach (var h in holes) { xs.Add(h.x0); xs.Add(h.x1); ys.Add(h.y0); ys.Add(h.y1); }
                xs.Sort(); ys.Sort();
                for (int j = 0; j + 1 < ys.Count; j++)
                    for (int i = 0; i + 1 < xs.Count; i++)
                    {
                        float x0 = xs[i], x1 = xs[i + 1], y0 = ys[j], y1 = ys[j + 1], mx = (x0 + x1) / 2, my = (y0 + y1) / 2;
                        if (x1 - x0 < 0.01f || y1 - y0 < 0.01f || holes.Exists(h => mx > h.x0 && mx < h.x1 && my > h.y0 && my < h.y1)) continue;
                        Flat(x0, y0, x1, y1, 0f, Own, 1f);
                    }
                return quads.ToArray();
            }

            /// <summary>Only the parts, without the face behind them.</summary>
            public Quad[] Parts() => quads.ToArray();
        }

        static readonly Dictionary<int, Quad[]> made = new Dictionary<int, Quad[]>();
        static Quad[] socket;

        /// <summary>The plate a cable or pipe plugs into: level with the edge of the block, where the pipe ends.</summary>
        internal static Quad[] Socket => socket ??= new Relief().Box(9, 9, 23, 23, -11f, 0f, Dark).Box(11, 11, 21, 21, 0f, 0.35f, Steel).Parts();

        static bool[] shaped;
        /// <summary>Has this block a 3D body at all? Asked for every block of the world that can be seen, so it is one look in a list.</summary>
        internal static bool Shaped(BlockType type)
        {
            if (shaped == null)
            {
                var all = new bool[256];
                for (int i = 0; i < 256; i++) all[i] = Make((BlockType)i, 3) != null || Make((BlockType)i, 0) != null;
                shaped = all;   // only once it is complete
            }
            return shaped[(byte)type];
        }

        /// <summary>The 3D face of a block (kind: 0 lid, 2 front, 3 side), or null if it is a plain cube there.</summary>
        internal static Quad[] For(BlockType type, int kind)
        {
            if (!Shaped(type)) return null;
            int key = (int)type * 4 + kind;
            lock (made)   // several mesh workers can ask at once
            {
                if (!made.TryGetValue(key, out var quads)) made[key] = quads = Make(type, kind);
                return quads;
            }
        }

        static Quad[] Make(BlockType type, int kind)
        {
            var r = new Relief();
            switch (type)
            {
                case BlockType.CraftingTable: return Bench(r, kind).Done();
                case BlockType.LargeCraftingTable: case BlockType.HugeCraftingTable: case BlockType.AutoCraftingTable: case BlockType.AutoCraftingTable4: case BlockType.AutoCraftingTable5:
                    return Workshop(r, kind, type).Done();
                case BlockType.ResearchTable: case BlockType.ServerRack: case BlockType.ArmorWorkbench: return DeepShapes.Make(r, type, kind).Done();   // DeepDark/DeepShapes.cs
                case BlockType.ClayKiln: return Kiln(r, kind).Done();
            }
            if (type == BlockType.GoblinTotem) return KingdomShapes.Totem(r, kind);
            if (Titanium.IsMade(type)) return TitaniumShapes.Make(r, type, kind);
            bool machine = type == BlockType.Generator || type == BlockType.GasolineGenerator || Machines.IsElectricFurnace(type) || type == BlockType.BlastFurnace ||
                Machines.IsBattery(type) || Machines.IsSolar(type) || type == BlockType.Grinder || type == BlockType.Macerator || type == BlockType.IndustrialMacerator ||
                type == BlockType.IngotSmasher || type == BlockType.ItemPump || type == BlockType.FluidPump || type == BlockType.GroundPump || type == BlockType.Refinery ||
                type == BlockType.RubberExtractor || Quarry.IsController(type) || type == BlockType.Windmill || type == BlockType.ChunkTotem || type == BlockType.GridMonitor || Machines.IsAutoFarm(type);
            if (!machine) return null;
            if (kind == 3) return Side(r, type).Done();
            return (kind == 0 ? Lid(r, type) : Front(r, type))?.Done();
        }

        // ---- sides ----------------------------------------------------------------------------------------------

        /// <summary>The colour of the tier: what the head rail and the frame of the front are made of.</summary>
        static int Accent(BlockType type)
        {
            switch (type)
            {
                case BlockType.GasolineGenerator: case BlockType.IndustrialElectricFurnace: case BlockType.Macerator: case BlockType.IndustrialBatteryBox: case BlockType.IndustrialSolarPanel:
                case BlockType.IndustrialAutoFarm: case BlockType.Refinery: case BlockType.GroundPump: case BlockType.Windmill: case BlockType.IndustrialChargingTable: return Bronze;
                case BlockType.IndustrialMacerator: case BlockType.AdvancedIndustrialBatteryBox: case BlockType.AdvancedIndustrialSolarPanel: case BlockType.AdvancedAutoFarm:
                case BlockType.AdvancedQuarry: case BlockType.AdvancedChargingTable: return Gold;
                case BlockType.TitaniumQuarry: case BlockType.HugeCraftingTable: case BlockType.AutoCraftingTable5: return Violet;
                case BlockType.AutoCraftingTable4: return Gold;
                case BlockType.AutoFarm: return Leaf;
                case BlockType.ChargingTable: return Copper;
                default: return Titanium.IsMade(type) ? Violet : Dark;
            }
        }

        /// <summary>What every machine stands in: a rail along the head, a foot and two posts.</summary>
        internal static Relief Casing(Relief r, int accent) =>
            r.Box(0.4f, 0.3f, 31.6f, 3f, 0f, 1f, accent).Box(0.4f, 28.6f, 31.6f, 31.7f, 0f, 1.2f, Foot).Box(0.4f, 3f, 2f, 28.6f, 0f, 0.6f, Frame).Box(30f, 3f, 31.6f, 28.6f, 0f, 0.6f, Frame);

        static bool Piped(BlockType type) => Machines.IsRefinery(type) || Machines.IsExtractor(type) || type == BlockType.FluidPump || type == BlockType.GroundPump ||
            type == BlockType.ItemPump || type == BlockType.GasolineGenerator;

        static Relief Side(Relief r, BlockType type)
        {
            const float deep = 2.2f;
            int accent = Accent(type);
            Casing(r, accent);
            if (Machines.IsChargingTable(type)) return Cells(r, accent);
            r.Frame(6, 7, 26, 25, 1f, 0.8f, Plate, 1.05f);
            if (Piped(type))   // two pipes with their flanges
            {
                r.Sink(6, 7, 26, 25, deep, Dark, 0.75f);
                foreach (float x in new[] { 9f, 18.5f })
                    r.Box(x, 7, x + 4.5f, 25, -deep, 0.6f, x < 10f ? Copper : Steel).Box(x - 0.7f, 10, x + 5.2f, 12, -deep, 1.1f, Dark).Box(x - 0.7f, 20, x + 5.2f, 22, -deep, 1.1f, Dark);
                return r;
            }
            if (Machines.IsAutoFarm(type))   // between the seed windows
            {
                r.Sink(6, 7, 26, 25, 1.2f, Own, 0.95f);
                for (int i = 0; i < 4; i++) r.Box(10.1f + i * 3.7f, 7, 10.8f + i * 3.7f, 25, -1.2f, 0.2f, Frame);
                return r;
            }
            r.Sink(6, 7, 26, 25, deep, Dark, 0.7f);
            if (type == BlockType.BlastFurnace || Machines.IsProcessor(type) || Quarry.IsController(type) || type == BlockType.Windmill || type == BlockType.ChunkTotem)
                for (int i = 0; i < 4; i++) r.Box(7.6f + i * 4.6f, 7, 10.6f + i * 4.6f, 25, -deep, 0.3f, Plate, 0.95f);        // ribs that carry the weight
            else
                for (int i = 0; i < 5; i++) r.Box(7, 8.4f + i * 3.3f, 25, 10.2f + i * 3.3f, -deep, 0.1f, Plate, 0.95f);         // louvres
            return r;
        }

        // Three cells behind glass, lit: the charging tables, round all sides.
        static Relief Cells(Relief r, int accent)
        {
            r.Sink(5, 7, 27, 24, 2.6f, Black, 1.1f, Dark);
            for (int i = 0; i < 3; i++)
                r.Box(6.6f + i * 6.8f, 9.4f, 11.6f + i * 6.8f, 24, -2.6f, 0f, Steel).Box(8 + i * 6.8f, 11.4f, 10.2f + i * 6.8f, 21, 0f, 0.4f, Teal, 1.2f, true).Box(7.8f + i * 6.8f, 7.8f, 10.4f + i * 6.8f, 9.4f, -2.2f, -0.4f, Copper);
            return r.Box(7, 25.4f, 25, 27, 0f, 0.8f, accent);
        }

        // ---- lids -----------------------------------------------------------------------------------------------

        // A pipe that lets the smoke out, with a heavy collar.
        static Relief Chimney(Relief r, float x, float y, float w, float high)
        {
            float c = w / 2f;
            return r.Box(x - 1f, y - 1f, x + w + 1f, y + w + 1f, 0f, 1.4f, Foot).Disc(x + c, y + c, c, 1.4f, high, Steel).Ring(x + c, y + c, c + 0.8f, c - 0.8f, high - 1.4f, high + 0.4f, Dark).Disc(x + c, y + c, c - 0.7f, high, high + 0.05f, Black);
        }

        static Relief Insulator(Relief r, float x, int foot) =>   // a terminal on porcelain rings
            r.Disc(x, 16, 5f, 0f, 1.2f, foot).Disc(x, 16, 3.4f, 1.2f, 2.2f, Cream).Disc(x, 16, 2.4f, 2.2f, 3f, Cream, 0.9f).Disc(x, 16, 3f, 3f, 3.8f, Cream).Disc(x, 16, 1.5f, 3.8f, 5.6f, Copper);

        static Relief Lid(Relief r, BlockType type)
        {
            int accent = Accent(type);
            r.Frame(2.4f, 2.4f, 29.6f, 29.6f, 2f, 0.8f, Dark);
            if (Machines.IsSolar(type))
            {
                r.Sink(3, 3, 29, 29, 1f, Own, 1.12f);
                return r.Frame(3, 3, 29, 29, 1.4f, 1.2f, accent == Dark ? Steel : accent);
            }
            if (Machines.IsChargingTable(type))   // low enough to stand on
                return r.Disc(16, 16, 13f, 0f, 0.5f, Dark).Ring(16, 16, 11.6f, 9.4f, 0.5f, 0.9f, accent).Ring(16, 16, 7.6f, 5.4f, 0.5f, 0.9f, accent)
                    .Box(15.2f, 13.2f, 17.6f, 15.8f, 0.5f, 1f, Amber, 1f, true).Box(14.2f, 15.8f, 17.6f, 16.8f, 0.5f, 1f, Amber, 1f, true).Box(14.2f, 16.8f, 16.4f, 19.4f, 0.5f, 1f, Amber, 1f, true);
            switch (type)
            {
                case BlockType.Generator:   // a boiler drum with its manhole, and the flue
                    return Chimney(r.Disc(13.5f, 17.5f, 10f, 0f, 1.8f, Dark).Disc(13.5f, 17.5f, 7.4f, 1.8f, 3.4f, Steel).Ring(13.5f, 17.5f, 4.4f, 3f, 3.4f, 4.4f, Dark), 21.7f, 2.8f, 5.6f, 9f);
                case BlockType.GasolineGenerator:   // an engine block with two exhausts; the rocker covers on it jump (MachineMotion)
                    return Chimney(Chimney(r.Box(6, 11.4f, 26, 27.4f, 0f, 2.6f, Dark).Box(8, 13, 24, 18, 2.6f, 3.4f, Steel, 0.9f).Box(8, 20.6f, 24, 25.6f, 2.6f, 3.4f, Steel, 0.9f), 5f, 3.4f, 4.5f, 8f), 22.5f, 3.4f, 4.5f, 8f);
                case BlockType.ElectricFurnace:
                case BlockType.IndustrialElectricFurnace:
                    r.Sink(7, 9, 25, 24, 3.5f, Black, 0.9f, Dark);
                    for (int i = 0; i < 4; i++) r.Box(7, 10 + i * 3.8f, 25, 12 + i * 3.8f, -2f, 0.4f, Steel, 0.95f);
                    r.Frame(7, 9, 25, 24, 1.2f, 1f, Frame);
                    if (accent != Dark) { r.Box(7, 4, 25, 6.6f, 0f, 2.6f, Copper); foreach (float x in new[] { 9f, 15f, 21f }) r.Box(x, 3.5f, x + 2, 7.1f, 0f, 3.2f, Dark); }   // a thick bus bar
                    return r;
                case BlockType.BlastFurnace:   // a brick throat in an iron hoop
                    return r.Disc(16, 16, 12f, 0f, 1.6f, Dark).Disc(16, 16, 9f, 1.6f, 5f, Brick).Ring(16, 16, 9.8f, 6.6f, 4f, 6f, Dark).Disc(16, 16, 6.8f, 5f, 5.05f, Black);
                case BlockType.BatteryBox:
                case BlockType.IndustrialBatteryBox:
                case BlockType.AdvancedIndustrialBatteryBox:
                    return Insulator(Insulator(r, 10f, Red), 22f, accent).Box(15.2f, 7, 16.8f, 25, 0f, 0.8f, Frame);
                case BlockType.Macerator:
                case BlockType.IndustrialMacerator:   // the hopper; the two rollers in it are MachineMotion's
                    r.Sink(9, 9, 23, 23, 7f, Black, 0.8f, Dark).Frame(9, 9, 23, 23, 2f, 3.6f, accent).Frame(9, 9, 23, 23, 3.6f, 1.4f, Dark);
                    foreach (float y in new[] { 12.6f, 19.4f }) r.Box(9, y - 1.8f, 23, y + 1.8f, -5.8f, -2.2f, Steel, 0.8f);
                    return r;
                case BlockType.IngotSmasher:   // what drives the ram
                    // Two pressure tanks feed the collar at the front, through which the ram's rod comes up.
                    foreach (float x in new[] { 9.6f, 22.4f }) r.Disc(x, 12, 5.8f, 0f, 1.4f, Dark).Disc(x, 12, 4.8f, 1.4f, 6.4f, Steel).Ring(x, 12, 5.4f, 3.4f, 5.4f, 7f, Dark).Box(x - 0.9f, 16, x + 0.9f, 24, 1.4f, 3.2f, Copper);
                    return r.Box(9, 22.6f, 13, 24.4f, 1.4f, 3.2f, Copper).Box(19, 22.6f, 23, 24.4f, 1.4f, 3.2f, Copper).Ring(16, 25.2f, 4.3f, 2.5f, 0f, 3.6f, Dark);
                case BlockType.Refinery:   // the still, a thin column beside it, and the pipe from one to the other
                    return r.Disc(12.5f, 18.5f, 9f, 0f, 3.4f, Steel).Ring(12.5f, 18.5f, 9.6f, 7f, 2.6f, 4.2f, Dark).Disc(12.5f, 18.5f, 5f, 3.4f, 6.4f, Bronze).Disc(24.5f, 8, 3.6f, 0f, 9f, Copper).Ring(24.5f, 8, 4.4f, 2.6f, 7.6f, 9.6f, Dark)
                        .Box(12f, 7, 23, 9, 3.4f, 5.4f, Copper).Box(11.4f, 7, 13.6f, 16, 3.4f, 5.4f, Copper);
                case BlockType.RubberExtractor:
                    return r.Disc(16, 16, 10f, 0f, 1.4f, Dark).Ring(16, 16, 8.4f, 6f, 1.4f, 3f, Steel).Disc(16, 16, 6.2f, 1.4f, 2f, Cream, 0.95f);
                case BlockType.AutoFarm:
                case BlockType.IndustrialAutoFarm:
                case BlockType.AdvancedAutoFarm:   // a hatch over the seed bed, the harvester's arms folded across it
                    return r.Ring(16, 16, 11.6f, 9.4f, 0f, 1.6f, accent).Box(6, 15, 26, 17, 0f, 1.8f, Steel).Box(15, 6, 17, 26, 0f, 1.9f, Steel).Disc(16, 16, 3.4f, 1.9f, 3.2f, Dark);
                case BlockType.ItemPump:
                case BlockType.FluidPump:
                case BlockType.GroundPump:   // the motor
                    return r.Disc(16, 16, 9f, 0f, 1.4f, Dark).Disc(16, 16, 6.6f, 1.4f, 4f, type == BlockType.FluidPump ? Blue : accent == Dark ? Steel : accent).Ring(16, 16, 7.2f, 5.4f, 3.4f, 4.6f, Dark).Disc(16, 16, 2.4f, 4f, 5f, Copper);
                case BlockType.GridMonitor:   // a little mast
                    return r.Box(9, 9, 23, 23, 0f, 1.2f, Frame).Box(23.4f, 4.4f, 24.6f, 5.6f, 0f, 9f, Dark).Box(22.9f, 3.9f, 25.1f, 6.1f, 9f, 10.6f, Red);
                case BlockType.Quarry:
                case BlockType.AdvancedQuarry:
                case BlockType.TitaniumQuarry:
                    return r.Disc(16, 16, 11f, 0f, 1.4f, Dark).Ring(16, 16, 9f, 6f, 1.4f, 2.6f, accent == Dark ? Amber : accent, 0.85f);
                case BlockType.Windmill:   // the mast's foot
                    return r.Disc(16, 16, 11f, 0f, 1.6f, Dark).Disc(16, 16, 8f, 1.6f, 3f, accent).Disc(16, 16, 4.6f, 3f, 5f, Steel);
                default:   // grinder (its crank stands on this), chunk totem
                    return r.Disc(16, 16, 10f, 0f, 0.8f, Frame).Disc(16, 16, 6f, 0.8f, 1.2f, Steel);
            }
        }

        // ---- fronts ---------------------------------------------------------------------------------------------

        static Relief Chamber(Relief r, Vector4 at, float deep, int back, float tone, int wall) => r.Sink(at.x, at.y, at.z, at.w, deep, back, tone, wall);
        static Relief Round(Relief r, Vector4 at, float w, float high, int look) => r.Frame(at.x, at.y, at.z, at.w, w, high, look);

        /// <summary>A round opening: a square chamber whose corners are under the ring. half = half its side.</summary>
        static Relief Porthole(Relief r, float cx, float cy, float half, float deep, float high, int ring) =>
            r.Sink(cx - half, cy - half, cx + half, cy + half, deep, Black, 1.2f, Dark).Ring(cx, cy, half * 1.49f, half * 1.05f, 0f, high, ring);

        static Relief Lamp(Relief r, float x, float y) => r.Box(x, y, x + 2.5f, y + 2.5f, 0f, 0.7f, Dark).Box(x + 0.5f, y + 0.5f, x + 2f, y + 2f, 0.7f, 1.1f, Leaf, 0.6f);

        // Where the status lamps sit, for the moving parts to light them.
        internal static Vector2 LampOf(BlockType type) => Machines.IsAutoFarm(type) || type == BlockType.Macerator || type == BlockType.IndustrialMacerator ? new Vector2(24.4f, 24.2f) :
            type == BlockType.TitaniumRefinery ? new Vector2(22f, 24.8f) : new Vector2(3.4f, 22.6f);

        static Relief Front(Relief r, BlockType type)
        {
            int accent = Accent(type);
            Casing(r, accent);
            var lamp = LampOf(type);
            switch (type)
            {
                case BlockType.Generator:   // a pressure gauge over a cast iron fire door with bars, and the ash ledge
                    r.Disc(8.6f, 8.6f, 4.2f, 0f, 1.4f, Dark).Disc(8.6f, 8.6f, 3.2f, 1.4f, 1.6f, Cream);
                    for (int i = 0; i < 3; i++) r.Box(15.5f, 5.4f + i * 2.4f, 27, 6.8f + i * 2.4f, 0f, 1f, Frame);
                    Round(Chamber(r, FireBox, 9f, Black, 1f, Dark), FireBox, 1.6f, 1.8f, Dark);
                    for (int i = 0; i < 6; i++) r.Box(5.2f + i * 3.6f, 23.2f - i * 7 % 3 * 0.8f, 8.6f + i * 3.6f, 26.5f, -8.6f, -2.4f + i % 2 * 0.5f, Coal, 1.3f);
                    for (int i = 0; i < 4; i++) r.Box(8.2f + i * 4.6f, 14, 9.5f + i * 4.6f, 26.5f, -1.4f, 0.4f, Dark, 1.1f);
                    r.Box(2.4f, 15.6f, 4.4f, 18, 0f, 2.6f, Steel).Box(2.4f, 22.4f, 4.4f, 24.8f, 0f, 2.6f, Steel).Box(27.2f, 18.6f, 29.4f, 21.6f, 0f, 3f, Copper);   // hinges and latch
                    return r.Box(4.4f, 27, 27.6f, 28.4f, 1.8f, 3.6f, Steel);
                case BlockType.GasolineGenerator:   // one great cooling fan, the glass that shows the fuel, and its cock
                    Porthole(r, 11.5f, 16, 6.4f, 5f, 2f, accent).Box(4.8f, 15.4f, 18.2f, 16.6f, -0.9f, 0.6f, Steel).Box(10.9f, 9.3f, 12.1f, 22.7f, -0.9f, 0.4f, Steel);
                    r.Sink(23.6f, 6, 27.4f, 20, 1.4f, Black, 1f, Dark).Frame(23.6f, 6, 27.4f, 20, 1f, 1.2f, Dark).Box(24.2f, 10, 26.8f, 20, -1.4f, -0.3f, Amber, 0.85f);
                    return r.Disc(25.5f, 24.6f, 2.6f, 0f, 1.4f, Red).Box(24.9f, 22.4f, 26.1f, 26.8f, 1.4f, 2.4f, Dark);
                case BlockType.ElectricFurnace:   // a fan and a control panel over an oven with five glowing bars
                    Porthole(r, 8.5f, 8.7f, 3.4f, 3.4f, 1.6f, Dark);
                    Panel(r, 17.2f, 4.2f);
                    Round(Chamber(r, Oven, 8f, Brick, 0.55f, Brick), Oven, 1.2f, 1.8f, accent);
                    for (int i = 0; i < 5; i++) r.Box(6.9f + i * 4.1f, 15, 8.7f + i * 4.1f, 27, -6.2f, -4.6f, Copper, 0.62f);
                    return r;
                case BlockType.IndustrialElectricFurnace:   // two fans, and a wide oven with three thick rods
                    foreach (float x in new[] { 8.5f, 23.5f }) Porthole(r, x, 7.5f, 2.8f, 3.4f, 1.6f, Dark);
                    r.Box(14.2f, 4.2f, 17.8f, 11, 0f, 1.2f, Dark);
                    Round(Chamber(r, BigOven, 9f, Brick, 0.55f, Brick), BigOven, 1.2f, 2f, accent);
                    for (int i = 0; i < 3; i++)
                        r.Box(4.5f, 14.7f + i * 4.2f, 27.5f, 17f + i * 4.2f, -7f, -4.8f, Copper, 0.6f).Box(4.5f, 14.1f + i * 4.2f, 6.5f, 17.6f + i * 4.2f, -7.4f, -4.2f, Cream, 0.8f).Box(25.5f, 14.1f + i * 4.2f, 27.5f, 17.6f + i * 4.2f, -7.4f, -4.2f, Cream, 0.8f);
                    return r;
                case BlockType.IngotSmasher:   // two guide columns and a bed with warning stripes; the ram and the ingot are MachineMotion's
                    PressFrame(r, Dark, Steel);
                    for (int i = 0; i < 7; i++) r.Box(5.2f + i * 3.1f, 24.8f, 8.3f + i * 3.1f, 26.8f, -1.5f, -1f, i % 2 == 0 ? Amber : Black, i % 2 == 0 ? 0.85f : 1.2f);
                    return r;
                case BlockType.BlastFurnace:   // the air main with its flanges over a deep hearth with its fire (it can't be made yet, so nothing in it moves)
                    r.Box(2.6f, 5, 29.4f, 8.6f, 0f, 3f, Copper);
                    foreach (float x in new[] { 6f, 15f, 24f }) r.Box(x, 4.4f, x + 2, 9.2f, 0f, 3.6f, Dark);
                    r.Sink(6, 12, 26, 27, 8f, Own, 1.1f, Brick).Frame(6, 12, 26, 27, 2f, 2f, Dark).Box(6, 12, 8.6f, 14.6f, -8f, 0f, Brick, 0.8f).Box(23.4f, 12, 26, 14.6f, -8f, 0f, Brick, 0.8f);
                    return r.Box(9, 26.4f, 23, 28.4f, 2f, 4f, Foot);
                case BlockType.BatteryBox:
                case BlockType.IndustrialBatteryBox:
                case BlockType.AdvancedIndustrialBatteryBox:   // three cells, and under them how full they are (MachineMotion lights it)
                    r.Sink(5, 6, 27, 20.2f, 3.4f, Black, 1.2f, Dark).Frame(5, 6, 27, 20.2f, 1.2f, 1.4f, accent);
                    for (int i = 0; i < 3; i++)
                    {
                        float x = 6.5f + i * 6.8f;
                        r.Box(x, 9, x + 5.4f, 20.2f, -3.4f, -0.2f, Steel).Box(x + 1.4f, 7.2f, x + 4, 9, -2.8f, -0.8f, Copper).Box(x - 0.2f, 13, x + 5.6f, 16, -3.4f, 0.2f, i == 1 ? Red : Dark);
                    }
                    r.Box(5, 22.6f, 27, 27.2f, 0f, 0.9f, Dark);
                    for (int i = 0; i < 8; i++) r.Box(6.6f + i * 2.4f, 23.8f, 8.4f + i * 2.4f, 26, 0.9f, 1.1f, Black, 1.2f);
                    return r;
                case BlockType.SolarPanel:
                case BlockType.IndustrialSolarPanel:
                case BlockType.AdvancedIndustrialSolarPanel:   // the inverter: cooling fins over a meter
                    for (int i = 0; i < 4; i++) r.Box(5, 5 + i * 2.9f, 27, 6.6f + i * 2.9f, 0f, 1.4f, Steel);
                    return r.Sink(6, 18.6f, 26, 25.8f, 1.4f, Own, 1.05f).Frame(6, 18.6f, 26, 25.8f, 1f, 0.8f, accent);
                case BlockType.Grinder:   // turned by hand: teeth that never move by themselves
                    r.Sink(5, 6, 27, 21, 6f, Black, 1.2f, Dark).Frame(5, 6, 27, 21, 1.3f, 1.4f, accent);
                    r.Box(5, 6, 27, 9, -6f, -1.6f, Steel, 0.8f).Box(5, 18, 27, 21, -6f, -1.6f, Steel, 0.8f);
                    for (int i = 0; i < 5; i++)
                        r.Box(6.2f + i * 4.2f, 9, 8.6f + i * 4.2f, 12.6f, -5f, -2f, Steel, 0.95f).Box(8.3f + i * 3.8f, 14.6f, 10.7f + i * 3.8f, 18, -5f, -2f, Steel, 0.95f);
                    return Chute(r, accent);
                case BlockType.Macerator:
                case BlockType.IndustrialMacerator:   // two toothed rollers turn towards each other behind this window (MachineMotion)
                    r.Sink(5, 6, 27, 21, 8f, Black, 1.2f, Dark).Frame(5, 6, 27, 21, 1.3f, 1.8f, accent);
                    foreach (float y in new[] { 9.6f, 17.4f }) r.Box(5, y - 1.7f, 27, y + 1.7f, -6f, -2.6f, Steel, 0.8f);   // their axles, seen from afar
                    r.Box(5, 6, 6.4f, 21, -6.4f, -0.6f, Frame).Box(25.6f, 6, 27, 21, -6.4f, -0.6f, Frame);
                    return Lamp(Chute(r, accent), lamp.x, lamp.y);
                case BlockType.Refinery:   // a glass column with the oil in it, two pipes and a hand wheel
                    r.Sink(5, 5, 14, 25.2f, 2.6f, Own, 1.05f).Frame(5, 5, 14, 25.2f, 1.2f, 1.6f, accent);
                    r.Box(17.6f, 3, 21, 28.6f, 0f, 2.4f, Steel).Box(24, 3, 27.4f, 28.6f, 0f, 2.4f, Copper);
                    foreach (float y in new[] { 7f, 23.4f }) r.Box(16.8f, y, 21.8f, y + 2, 0f, 3f, Dark).Box(23.2f, y, 28.2f, y + 2, 0f, 3f, Dark);
                    return r.Box(21, 14.8f, 24, 17.2f, 0f, 2.2f, Steel).Ring(22.5f, 16, 3.9f, 2.9f, 3.4f, 4.2f, Red).Box(19.4f, 15.5f, 25.6f, 16.5f, 3.2f, 3.9f, Red).Box(22, 12.9f, 23, 19.1f, 3.2f, 3.9f, Red);
                case BlockType.RubberExtractor:   // the sight glass over two rollers (MachineMotion turns them)
                    r.Sink(5, 4, 27, 15, 1.8f, Own, 1.05f).Frame(5, 4, 27, 15, 1f, 1.4f, accent).Sink(5, 17, 27, 28, 4.6f, Black, 1.2f, Dark);
                    return r.Disc(10.7f, 22.5f, 3f, -4.6f, -1.4f, Steel, 0.8f).Disc(21.3f, 22.5f, 3f, -4.6f, -1.4f, Steel, 0.8f);
                case BlockType.AutoFarm:
                case BlockType.IndustrialAutoFarm:
                case BlockType.AdvancedAutoFarm:   // a lit window onto a row of crops; the cutter runs along the rail
                    r.Sink(4, 4.8f, 28, 21.2f, 3.4f, Own, 1.05f).Frame(4, 4.8f, 28, 21.2f, 1.2f, 1.4f, accent).Box(4, 7.4f, 28, 8.6f, -2.2f, -1.4f, Steel);
                    return Lamp(r.Sink(5, 24, 20, 27, 1.6f, Black, 1.2f, Dark).Frame(5, 24, 20, 27, 0.8f, 0.8f, Dark), lamp.x, lamp.y);
                case BlockType.GridMonitor:
                    return r.Sink(4, 4.6f, 28, 23.4f, 1.2f, Own, 1.15f).Frame(4, 4.6f, 28, 23.4f, 1.3f, 1.6f, Dark).Box(5, 25.6f, 19, 27, 0f, 0.7f, Frame).Box(24, 25.4f, 26.4f, 27.6f, 0f, 1f, Red);
                case BlockType.ItemPump:
                case BlockType.FluidPump:   // the impeller is MachineMotion's
                    return Lamp(Porthole(r, 16, 15.8f, 7.9f, 5f, 2.2f, type == BlockType.FluidPump ? Blue : Dark).Disc(16, 15.8f, 2f, -5f, -3.4f, Steel), lamp.x, lamp.y);
                case BlockType.GroundPump:   // two cylinders; their rods go up and down in turn
                    r.Sink(6, 5.4f, 26, 26.4f, 5.4f, Black, 1.2f, Dark).Frame(6, 5.4f, 26, 26.4f, 1.3f, 1.8f, accent);
                    foreach (float x in new[] { 8f, 18f }) r.Box(x, 16, x + 6, 26.4f, -5f, -0.6f, Steel).Box(x - 0.6f, 15, x + 6.6f, 17, -5.2f, 0f, Copper);
                    return r;
                case BlockType.Quarry:
                case BlockType.AdvancedQuarry:
                case BlockType.TitaniumQuarry:
                    return r.Sink(7, 9.6f, 25, 21.4f, 2.2f, Own, 1f).Frame(7, 9.6f, 25, 21.4f, 1.1f, 1.4f, accent).Box(3, 4, 29, 7.4f, 0f, 0.6f);
                case BlockType.Windmill:   // the bearing the turbine turns in
                    return r.Disc(16, 16, 11f, 0f, 1.4f, Dark).Ring(16, 16, 9.6f, 6f, 1.4f, 2.6f, accent);
                case BlockType.ChunkTotem:   // a red crystal held in a dark frame
                    r.Sink(6, 5.4f, 26, 26.4f, 5f, Black, 1.3f, Dark).Frame(6, 5.4f, 26, 26.4f, 1.6f, 2f, Dark);
                    r.Box(10, 23.4f, 22, 26.4f, -5f, -0.4f, Steel, 0.8f).Box(10, 5.4f, 22, 7.6f, -5f, -0.8f, Steel, 0.8f);
                    r.Box(13.4f, 9.6f, 18.6f, 22.4f, -4.4f, -0.8f, Red, 1.25f).Box(14.8f, 8.2f, 17.2f, 23.6f, -3.8f, -0.2f, Red, 1.6f).Box(12, 12.4f, 20, 19.6f, -4f, -1.4f, Red, 1.05f);
                    foreach (float x in new[] { 7.4f, 22.6f }) r.Box(x, 14.6f, x + 2f, 17.4f, -5f, -0.8f, Copper).Box(x < 16 ? 9.4f : 20f, 15.4f, x < 16 ? 12f : 22.6f, 16.6f, -3.6f, -2f, Steel);
                    return r;
                default: return Cells(r, accent);   // charging tables
            }
        }

        static Relief Chute(Relief r, int accent) => r.Sink(9, 24, 20, 27, 2.4f, Black, 1.2f, Dark).Frame(9, 24, 20, 27, 0.9f, 1f, Dark).Box(8.4f, 27, 20.6f, 28.4f, 1f, 2.8f, accent);

        /// <summary>The chamber, columns and bed of a press, the same for all of them: one ram fits.</summary>
        internal static Relief PressFrame(Relief r, int frame, int column)
        {
            r.Sink(Press.x, Press.y, Press.z, Press.w, 11f, Black, 1.5f, Dark).Frame(Press.x, Press.y, Press.z, Press.w, 1.2f, 1.6f, frame);
            r.Box(5.5f, 3.6f, 8, 23, -8f, -4.5f, column, 0.85f).Box(24, 3.6f, 26.5f, 23, -8f, -4.5f, column, 0.85f);
            return r.Box(4.5f, 23, 27.5f, 28, -11f, -1.5f, Foot, 1.1f).Box(9, 21.8f, 23, 23, -9.5f, -2.8f, column, 0.95f);
        }

        // The furnace's control panel: a dark screen, a lamp and three buttons.
        static void Panel(Relief r, float x, float y) =>
            r.Box(x, y, x + 10.8f, y + 8.8f, 0f, 1.2f, Dark).Box(x + 1f, y + 1f, x + 6.4f, y + 4.8f, 1.2f, 1.3f, Black).Box(x + 7.6f, y + 1.4f, x + 9.6f, y + 3.4f, 1.2f, 1.9f, Teal, 0.55f)
             .Box(x + 1.4f, y + 6f, x + 3.4f, y + 7.8f, 1.2f, 2f, Red).Box(x + 4.5f, y + 6f, x + 6.5f, y + 7.8f, 1.2f, 2f, Steel).Box(x + 7.6f, y + 6f, x + 9.6f, y + 7.8f, 1.2f, 2f, Steel);

        // ---- the clay kiln --------------------------------------------------------------------------------------

        static Relief Kiln(Relief r, int kind)
        {
            // Some bricks stand out a little. The courses are 5 px high (MachinePanels.Kiln), every other one half a brick along.
            void Bricks(params int[] at) { foreach (int i in at) { int row = i / 10, k = i % 10, x = k * 12 - row % 2 * 6 + 1; r.Box(Mathf.Max(0.6f, x), row * 5 + 1, Mathf.Min(31.4f, x + 11), row * 5 + 5, 0f, 0.8f); } }
            if (kind == 3) { Bricks(0, 12, 21, 30, 42, 51); return r; }
            if (kind == 0)
            {
                r.Sink(10.5f, 10.5f, 21.5f, 21.5f, 9f, Black, 0.9f, Brick);
                return r.Frame(10.5f, 10.5f, 21.5f, 21.5f, 2.6f, 4f, Brick, 0.95f);
            }
            Chamber(r, KilnMouth, 10f, Black, 1f, Brick);
            r.Box(8, 9, 10.5f, 11.5f, -10f, 0f, Brick, 0.9f).Box(21.5f, 9, 24, 11.5f, -10f, 0f, Brick, 0.9f);    // the arch
            r.Box(6.4f, 7.4f, 25.6f, 9, 0f, 1.1f, Brick).Box(6.4f, 9, 8, 23, 0f, 1.1f, Brick).Box(24, 9, 25.6f, 23, 0f, 1.1f, Brick);
            r.Box(5.4f, 23, 26.6f, 25.4f, 0f, 2.6f, Dark, 1.1f);                                                    // a stone ledge
            for (int i = 0; i < 4; i++) r.Box(8.2f + i * 3.9f, 21.4f - i % 2 * 0.7f, 11.9f + i * 3.9f, 23, -9.5f, -1.6f - i % 3 * 0.6f, Coal, 1.2f);
            Bricks(1, 50, 52);
            return r;
        }

        // ---- crafting tables ------------------------------------------------------------------------------------

        static Relief Bench(Relief r, int kind)
        {
            if (kind == 0)
            {
                r.Sink(3, 3, 29, 29, 0.7f, Own, 1f);
                r.Box(9, 20.2f, 19, 21.6f, -0.7f, 0.7f, Wood).Box(6.2f, 18.6f, 9.4f, 23.2f, -0.7f, 1.6f, Steel);                       // a hammer
                return r.Box(14, 8, 23, 10.6f, -0.7f, 0f, Steel).Box(22.6f, 7, 27, 11.4f, -0.7f, 0.8f, WoodDark);                    // a saw
            }
            // A thick top on four legs, the tools hang on the boards behind.
            r.Sink(4, 6, 28, 32, 4.5f, Own, 0.8f);
            for (int i = 0; i < 3; i++) r.Box(8 + i * 7, 8, 10 + i * 7, 24 - i, -4.5f, -3f);
            return r.Box(4, 28.4f, 28, 30.4f, -4.5f, -1.2f, WoodDark);   // a rail between the legs
        }

        static Relief Workshop(Relief r, int kind, BlockType type)
        {
            bool auto = type != BlockType.LargeCraftingTable && type != BlockType.HugeCraftingTable;
            int accent = Accent(type);
            if (kind == 0)
            {
                r.Frame(2.4f, 2.4f, 29.6f, 29.6f, 2f, 0.8f, accent).Box(4, 4, 28, 28, 0f, 1.2f);
                if (type == BlockType.HugeCraftingTable)   // room for big things: only a lamp on an arm at the back and a vice in front
                    return r.Box(3, 1.4f, 5.4f, 3.8f, 0f, 9f, Violet).Box(3.4f, 1.8f, 12, 3.4f, 9f, 10f, Pale).Box(10, 1.2f, 14, 4.2f, 7.6f, 9.4f, Ice, 1f, true).Box(23, 26, 28, 30.4f, 0f, 3f, Pale).Box(24.4f, 25, 26.6f, 31, 3f, 4f, Violet);
                if (!auto) return r.Box(8, 21, 19, 22.4f, 1.2f, 2.4f, Wood).Box(5.8f, 19.4f, 8.6f, 24, 1.2f, 3.2f, Steel).Box(20, 7, 22, 15, 1.2f, 1.8f, Steel).Box(19.6f, 14.6f, 22.4f, 18.6f, 1.2f, 2.4f, Red);
                // A folded arm at the back, its gripper over the grid.
                return r.Box(13.5f, 1.2f, 18.5f, 5, 0f, 7f, Dark).Box(14.6f, 2.2f, 17.4f, 15.6f, 7f, 9f, Steel).Box(14.2f, 13.6f, 17.8f, 16.8f, 5f, 7f, Copper).Box(14.4f, 14f, 15.2f, 16.4f, 3f, 5f, Dark).Box(16.8f, 14f, 17.6f, 16.4f, 3f, 5f, Dark);
            }
            if (kind == 3) return Side(r, type);
            Casing(r, accent).Sink(4, 6, 28, 25, 4f, Own, 0.85f).Frame(4, 6, 28, 25, 1.2f, 1.2f, accent).Box(4, 9, 28, 11, -4f, -1.6f, Steel).Box(4, 14, 28, 16, -4f, -1.6f, Steel);
            for (int i = 0; i < 4; i++) r.Box(9 + i * 4, 16, 11 + i * 4, 23, -4f, -2.2f, i % 2 == 0 ? Steel : Copper);   // the tools on the rack
            return r;
        }
    }
}
