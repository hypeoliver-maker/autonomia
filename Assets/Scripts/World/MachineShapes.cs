using System.Collections.Generic;
using UnityEngine;
using static Autonomia.ShapeArt;

namespace Autonomia
{
    /// <summary>
    /// The 3D bodies of machines and crafting tables (Oliver, 23 Dec 2026: "3D textures ... don't overdo it"). A machine still fills
    /// its block, but its faces have depth: chambers sunk into the front, louvres, frames, lids and chimneys. They go into the
    /// chunk's own mesh (ChunkMesherShapes.cs), so a machine costs no extra object or draw call. What moves is Machines/MachineMotion.cs.
    ///
    /// Everything is measured in pixels of the 32 px machine pictures (World/MachinePanels.cs): x to the right, y down from the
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
        internal static readonly Vector4 FireBox = new Vector4(4, 14, 28, 28), KilnMouth = new Vector4(8, 9, 24, 23),
            Oven = new Vector4(4, 16, 28, 28), BigOven = new Vector4(4, 13, 28, 28), Press = new Vector4(4, 3, 28, 28);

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
                case BlockType.LargeCraftingTable:
                case BlockType.AutoCraftingTable: return Workshop(r, kind, type == BlockType.AutoCraftingTable).Done();
                case BlockType.ClayKiln: return Kiln(r, kind).Done();
            }
            if (type == BlockType.GoblinTotem) return KingdomShapes.Totem(r, kind);
            if (Titanium.IsMade(type)) return TitaniumShapes.Make(r, type, kind);
            bool machine = type == BlockType.Generator || type == BlockType.GasolineGenerator || Machines.IsElectricFurnace(type) || type == BlockType.BlastFurnace ||
                Machines.IsBattery(type) || Machines.IsSolar(type) || type == BlockType.Grinder || type == BlockType.Macerator || type == BlockType.IndustrialMacerator ||
                type == BlockType.IngotSmasher || type == BlockType.ItemPump || type == BlockType.FluidPump || type == BlockType.GroundPump || type == BlockType.Refinery ||
                type == BlockType.RubberExtractor || type == BlockType.Quarry || type == BlockType.ChunkTotem || type == BlockType.GridMonitor || Machines.IsAutoFarm(type);
            if (!machine) return null;
            if (kind == 3) return Side(r, type).Done();
            return (kind == 0 ? Lid(r, type) : Front(r, type))?.Done();
        }

        // ---- sides ----------------------------------------------------------------------------------------------

        // Corner irons and feet of the painted shell (MachinePanels.Shell).
        static Relief Corners(Relief r)
        {
            foreach (int x in new[] { 1, 26 }) r.Box(x, 2, x + 5, 7, 0f, 0.7f).Box(x, 25, x + 5, 31, 0f, 0.9f);
            return r;
        }

        static Relief Side(Relief r, BlockType type)
        {
            const float deep = 1.7f;
            Corners(r).Sink(6, 8, 26, 25, deep, Own, 0.94f);
            if (Machines.IsAutoFarm(type))
                for (int i = 0; i < 5; i++) r.Box(9.6f + i * 4, 9, 11.2f + i * 4, 19, -deep, -0.4f);      // between the seed windows
            else if (Machines.IsElectricFurnace(type) || Machines.IsProcessor(type) && type != BlockType.IngotSmasher || type == BlockType.Refinery ||
                     type == BlockType.RubberExtractor || type == BlockType.Quarry || type == BlockType.ChunkTotem)
                r.Box(10, 9, 22, 20, -deep, -0.2f);                                                         // a cover full of holes
            else
                for (int i = 0; i < 3; i++) r.Box(8, 11.9f + i * 3, 24, 13.2f + i * 3, -deep, 0.2f);      // louvres
            return r.Box(8, 21, 16, 23, -deep, -0.4f).Box(17, 21, 21, 23, -deep, 0.1f);
        }

        // ---- lids -----------------------------------------------------------------------------------------------

        static Relief Chimney(Relief r, float x, float y, float w, float high)
        {
            return r.Box(x, y, x + w, y + w, 0f, high, Dark).Box(x - 0.7f, y - 0.7f, x + w + 0.7f, y + w + 0.7f, high - 1.4f, high, Steel)
                .Box(x + 1f, y + 1f, x + w - 1f, y + w - 1f, high, high + 0.05f, Black);
        }

        static Relief Lid(Relief r, BlockType type)
        {
            if (Machines.IsSolar(type))
            {
                r.Sink(3, 3, 29, 29, 1.3f, Own, 1f);
                foreach (int x in new[] { 9, 15, 21 }) r.Box(x, 3, x + 1, 29, -1.3f, -0.5f);
                foreach (int y in new[] { 11, 19 }) r.Box(3, y, 29, y + 1, -1.3f, -0.4f);
                return r;
            }
            if (type == BlockType.GroundPump) return null;
            Corners(r);
            switch (type)
            {
                case BlockType.Generator:
                    return Chimney(r.Disc(15.5f, 16.5f, 9.5f, 0f, 1.3f), 21.5f, 2.8f, 6f, 7f);
                case BlockType.GasolineGenerator:
                    return Chimney(Chimney(r.Box(8, 12, 24, 26, 0f, 2.2f, Dark).Box(10, 14, 22, 16, 2.2f, 3f, Steel).Box(10, 18, 22, 20, 2.2f, 3f, Steel).Box(10, 22, 22, 24, 2.2f, 3f, Steel),
                        5f, 3f, 4.5f, 6f), 22.5f, 3f, 4.5f, 6f);
                case BlockType.ElectricFurnace:
                case BlockType.IndustrialElectricFurnace:
                    r.Sink(7, 8, 25, 24, 3.5f, Black, 0.9f, Dark);
                    for (int i = 0; i < 4; i++) r.Box(7, 9 + i * 4, 25, 11 + i * 4, -2f, 0f, Steel, 0.95f);
                    r.Frame(7, 8, 25, 24, 1f, 0.8f, Dark);
                    if (type == BlockType.IndustrialElectricFurnace) r.Box(8, 3, 24, 5.5f, 0f, 2.4f, Copper).Box(10, 2.4f, 12, 6.1f, 0f, 3f, Dark).Box(20, 2.4f, 22, 6.1f, 0f, 3f, Dark);
                    return r;
                case BlockType.BlastFurnace:
                    return r.Disc(15.5f, 15.5f, 12f, 0f, 1.2f).Disc(15.5f, 15.5f, 8f, 1.2f, 4f, Dark).Disc(15.5f, 15.5f, 6.3f, 4f, 4.05f, Black);
                case BlockType.BatteryBox:
                case BlockType.IndustrialBatteryBox:
                case BlockType.AdvancedIndustrialBatteryBox:
                    return r.Disc(10.5f, 15.5f, 4.6f, 0f, 1.6f, Red).Disc(10.5f, 15.5f, 2.2f, 1.6f, 3.6f, Copper)
                        .Disc(21.5f, 15.5f, 4.6f, 0f, 1.6f, Dark).Disc(21.5f, 15.5f, 2.2f, 1.6f, 3.6f, Steel);
                case BlockType.Macerator:
                case BlockType.IndustrialMacerator:
                {
                    int metal = type == BlockType.Macerator ? Bronze : Gold;
                    r.Sink(9, 9, 23, 23, 7f, Black, 0.8f, Dark).Frame(9, 9, 23, 23, 2.2f, 3f, metal);
                    foreach (float y in new[] { 9.6f, 16.6f })   // two toothed rollers down in the hopper
                    {
                        r.Box(9, y, 23, y + 5.8f, -7f, -3f, Steel, 0.8f);
                        for (int i = 0; i < 4; i++) r.Box(9.6f + i * 3.5f, y + 1f, 11.4f + i * 3.5f, y + 4.8f, -3f, -1.8f, Steel, 0.95f);
                    }
                    return r;
                }
                case BlockType.IngotSmasher:   // the cylinder that drives the ram
                    r.Disc(16, 16, 8.5f, 0f, 1.6f, Dark).Disc(16, 16, 6f, 1.6f, 5f, Steel).Disc(16, 16, 3f, 5f, 6f, Copper);
                    return r.Box(23, 14.8f, 28, 17.2f, 0f, 2.4f, Copper);
                case BlockType.Refinery:
                    return r.Disc(13, 17, 8f, 0f, 3f, Steel).Disc(13, 17, 5.5f, 3f, 5f, Steel, 0.94f).Disc(24.5f, 8.5f, 3f, 0f, 7f, Copper).Disc(24.5f, 8.5f, 2f, 7f, 7.05f, Black);
                case BlockType.RubberExtractor:
                    return r.Disc(15.5f, 15.5f, 9.5f, 0f, 1.2f).Disc(15.5f, 15.5f, 5f, 1.2f, 3f, Cream, 0.9f);
                case BlockType.AutoFarm:
                case BlockType.IndustrialAutoFarm:
                case BlockType.AdvancedAutoFarm:
                    return r.Disc(15.5f, 15.5f, 11f, 0f, 1f).Box(5, 15, 26, 17, 1f, 2f).Box(15, 5, 17, 26, 1f, 2.1f).Box(13, 13, 19, 19, 1f, 3f);
                case BlockType.ItemPump:
                case BlockType.FluidPump:
                    return r.Disc(16.5f, 16.5f, 8.3f, 0f, 1.2f).Disc(16.5f, 16.5f, 3.5f, 1.2f, 2.4f, Copper);
                case BlockType.GridMonitor:
                    return r.Box(10, 10, 22, 22, 0f, 1f).Box(23.4f, 4, 24.6f, 5.2f, 0f, 9f, Dark).Box(22.9f, 3.5f, 25.1f, 5.7f, 9f, 10.6f, Red);   // a little mast
                default:   // grinder (its crank stands on this), quarry, chunk totem
                    return r.Disc(15.5f, 15.5f, 10.5f, 0f, 0.8f);
            }
        }

        // ---- fronts ---------------------------------------------------------------------------------------------

        static Relief Chamber(Relief r, Vector4 at, float deep, int back, float tone, int wall) => r.Sink(at.x, at.y, at.z, at.w, deep, back, tone, wall);

        static Relief Front(Relief r, BlockType type)
        {
            switch (type)
            {
                case BlockType.Generator:   // a pressure dial over a fire box with coal behind bars
                    r.Sink(6, 4, 26, 13, 1.4f, Own, 1f).Box(15, 6, 17, 11, -1.4f, -0.5f);
                    Chamber(r, FireBox, 9f, Black, 1f, Dark).Frame(4, 14, 28, 28, 1f, 0.9f, Dark);
                    for (int i = 0; i < 6; i++) r.Box(4.2f + i * 3.95f, 24.6f - i * 7 % 3 * 0.8f, 7.9f + i * 3.95f, 28, -8.6f, -2.4f + i % 2 * 0.5f, Coal, 1.3f);
                    for (int i = 0; i < 4; i++) r.Box(7.6f + i * 5, 14, 8.9f + i * 5, 28, -1.4f, -0.1f, Dark, 1.1f);
                    return r.Box(3.5f, 28, 28.5f, 29.4f, 0.9f, 2.4f, Steel);
                case BlockType.GasolineGenerator:   // the dial over two cooling fans
                    r.Sink(6, 4, 26, 12, 1.4f, Own, 1f).Box(15, 6, 17, 11, -1.4f, -0.5f);
                    foreach (float x in new[] { 4f, 16.8f })
                    {
                        r.Sink(x, 15.4f, x + 11.2f, 27.4f, 4f, Black, 1.2f, Dark).Frame(x, 15.4f, x + 11.2f, 27.4f, 0.8f, 0.8f, Dark);
                        r.Box(x, 18.6f, x + 11.2f, 19.3f, -0.7f, 0f, Steel).Box(x, 23.5f, x + 11.2f, 24.2f, -0.7f, 0f, Steel);
                    }
                    return r;
                case BlockType.ElectricFurnace:   // a fan and a control panel over an oven with five glowing bars
                    r.Sink(4.5f, 4, 14.5f, 14, 3.4f, Black, 1.2f, Dark).Frame(4.5f, 4, 14.5f, 14, 0.8f, 0.8f, Dark);
                    r.Box(4.5f, 6.8f, 14.5f, 7.4f, -0.7f, 0f, Steel).Box(4.5f, 10.6f, 14.5f, 11.2f, -0.7f, 0f, Steel);
                    Panel(r, 17.5f, 4);
                    Chamber(r, Oven, 8f, Brick, 0.55f, Brick).Frame(4, 16, 28, 28, 0.9f, 1f, Dark);
                    for (int i = 0; i < 5; i++) r.Box(6.3f + i * 4.4f, 16, 8.1f + i * 4.4f, 28, -6.2f, -4.6f, Copper, 0.62f);
                    return r;
                case BlockType.IndustrialElectricFurnace:   // two fans, and a wide oven with three thick rods
                    foreach (float x in new[] { 4f, 19f })
                    {
                        r.Sink(x, 2.6f, x + 9f, 11f, 3.4f, Black, 1.2f, Dark).Frame(x, 2.6f, x + 9f, 11f, 0.7f, 0.8f, Dark);
                        r.Box(x, 6.4f, x + 9f, 7.1f, -0.7f, 0f, Steel);
                    }
                    r.Box(14.2f, 4, 17.8f, 10, 0f, 1f, Dark);
                    Chamber(r, BigOven, 9f, Brick, 0.55f, Brick).Frame(4, 13, 28, 28, 0.9f, 1.2f, Gold, 0.9f);
                    for (int i = 0; i < 3; i++)
                        r.Box(4, 15.3f + i * 4.3f, 28, 17.6f + i * 4.3f, -7f, -4.8f, Copper, 0.6f).Box(4, 14.7f + i * 4.3f, 6.2f, 18.2f + i * 4.3f, -7.4f, -4.2f, Steel, 0.8f).Box(25.8f, 14.7f + i * 4.3f, 28, 18.2f + i * 4.3f, -7.4f, -4.2f, Steel, 0.8f);
                    return r;
                case BlockType.IngotSmasher:   // two guide columns and a bed; the ram and the ingot are MachineMotion's
                    Chamber(r, Press, 11f, Black, 1.5f, Dark).Frame(4, 3, 28, 28, 1f, 1f, Dark);
                    r.Box(5.5f, 3, 8, 23, -8f, -4.5f, Steel, 0.8f).Box(24, 3, 26.5f, 23, -8f, -4.5f, Steel, 0.8f);
                    r.Box(4, 23, 28, 28, -11f, -1.5f, Dark, 0.95f).Box(9, 21.8f, 23, 23, -9.5f, -2.8f, Steel, 0.95f);
                    for (int i = 0; i < 4; i++) r.Box(5 + i * 6, 24.6f, 8 + i * 6, 26.4f, -1.5f, -1.1f, Amber, 0.9f);   // warning stripes on the bed
                    return r;
                case BlockType.BlastFurnace:
                    return r.Sink(5, 5, 27, 12, 1.2f, Own, 1f).Sink(4, 13, 28, 27, 4f, Own, 1f).Frame(4, 13, 28, 27, 0.9f, 1f, Dark).Box(9, 27.9f, 23, 29.4f, 0f, 2.4f, Dark);
                case BlockType.BatteryBox:
                case BlockType.IndustrialBatteryBox:
                case BlockType.AdvancedIndustrialBatteryBox:
                    r.Sink(5, 6, 27, 18, 2.4f, Own, 0.95f);
                    for (int i = 0; i < 4; i++) r.Box(8 + i * 4, 9, 11 + i * 4, 15, -2.4f, -0.5f);
                    return r.Box(21, 21, 25, 25, 0f, 0.9f).Box(6, 21.9f, 18, 23.1f, 0f, 0.8f).Box(6, 24.9f, 18, 26.1f, 0f, 0.8f);
                case BlockType.SolarPanel:
                case BlockType.IndustrialSolarPanel:
                case BlockType.AdvancedIndustrialSolarPanel:
                    for (int i = 0; i < 3; i++) r.Box(5, 7.9f + i * 3, 27, 9.1f + i * 3, 0f, 0.8f);
                    return r.Sink(6, 18, 26, 26, 1.4f);
                case BlockType.Grinder:
                case BlockType.Macerator:
                case BlockType.IndustrialMacerator:   // jaws: an upper and a lower row of teeth
                    r.Sink(4, 6, 28, 21, 6f, Black, 1.2f, Dark).Frame(4, 6, 28, 21, 0.9f, 0.9f, Dark);
                    r.Box(4, 6, 28, 9, -6f, -1.6f, Steel, 0.8f).Box(4, 18, 28, 21, -6f, -1.6f, Steel, 0.8f);
                    for (int i = 0; i < 5; i++)
                        r.Box(5.4f + i * 4.6f, 9, 7.8f + i * 4.6f, 12.6f, -5f, -2f, Steel, 0.95f).Box(7.7f + i * 4.2f, 14.6f, 10.1f + i * 4.2f, 18, -5f, -2f, Steel, 0.95f);
                    return r.Box(21, 23, 25, 27, 0f, 0.9f);
                case BlockType.RubberExtractor:
                    return r.Sink(5, 4, 27, 15, 1.6f, Own, 1f).Sink(4, 16, 28, 28, 4f, Own, 0.9f).Disc(10.5f, 21.5f, 4.2f, -4f, -0.4f).Disc(21.5f, 21.5f, 4.2f, -4f, -0.4f);
                case BlockType.AutoFarm:
                case BlockType.IndustrialAutoFarm:
                case BlockType.AdvancedAutoFarm:
                    return r.Sink(3, 4, 29, 22, 3f, Own, 1f).Sink(6, 23, 19, 28, 1.2f).Box(21, 23, 25, 27, 0f, 0.9f).Box(13, 9, 19, 11, -3f, -1f);
                case BlockType.GridMonitor:
                    return r.Sink(4, 4, 28, 24, 1.6f, Own, 1f).Box(22, 26, 26, 30, 0f, 0.8f);
                case BlockType.ItemPump:
                    return r.Disc(15.5f, 15.5f, 11.2f, 0f, 1f).Disc(15.5f, 15.5f, 3.4f, 1f, 2.4f).Box(23, 23, 27, 27, 0f, 1.5f);
                case BlockType.Quarry:
                    return r.Sink(7, 6, 25, 21, 2.2f, Own, 0.96f);
                default: return null;   // pump, refinery and totem keep their picture in front
            }
        }

        // The furnace's control panel: a dark screen, a lamp and three buttons.
        static void Panel(Relief r, float x, float y) =>
            r.Box(x, y, x + 10.5f, y + 10f, 0f, 1f, Steel).Box(x + 1.2f, y + 1.4f, x + 6.4f, y + 5.4f, 1f, 1.2f, Black).Box(x + 7.4f, y + 1.6f, x + 9.4f, y + 3.6f, 1f, 1.7f, Teal, 0.55f)
             .Box(x + 1.4f, y + 7f, x + 3.2f, y + 8.6f, 1f, 1.7f, Red).Box(x + 4.3f, y + 7f, x + 6.1f, y + 8.6f, 1f, 1.7f, Dark).Box(x + 7.2f, y + 7f, x + 9f, y + 8.6f, 1f, 1.7f, Dark);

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

        static Relief Workshop(Relief r, int kind, bool auto)
        {
            if (kind == 0)
            {
                Corners(r).Box(5, 5, 27, 27, 0f, 1.2f);
                if (!auto) return r.Box(8, 21, 19, 22.4f, 1.2f, 2.4f, Wood).Box(5.8f, 19.4f, 8.6f, 24, 1.2f, 3.2f, Steel).Box(20, 7, 22, 15, 1.2f, 1.8f, Steel).Box(19.6f, 14.6f, 22.4f, 18.6f, 1.2f, 2.4f, Red);
                // A folded arm at the back, its gripper over the grid.
                return r.Box(13.5f, 1.2f, 18.5f, 5, 0f, 7f, Dark).Box(14.6f, 2.2f, 17.4f, 15.6f, 7f, 9f, Steel).Box(14.2f, 13.6f, 17.8f, 16.8f, 5f, 7f, Copper).Box(14.4f, 14f, 15.2f, 16.4f, 3f, 5f, Dark).Box(16.8f, 14f, 17.6f, 16.4f, 3f, 5f, Dark);
            }
            if (kind == 3) { Corners(r).Sink(6, 8, 26, 25, 1.7f, Own, 0.94f); for (int i = 0; i < 3; i++) r.Box(8, 11.9f + i * 3, 24, 13.2f + i * 3, -1.7f, 0.2f); return r.Box(8, 21, 16, 23, -1.7f, -0.4f).Box(17, 21, 21, 23, -1.7f, 0.1f); }
            r.Sink(4, 6, 28, 25, 4f, Own, 0.85f).Box(7, 9, 25, 11, -4f, -1.6f).Box(7, 14, 25, 16, -4f, -1.6f);
            for (int i = 0; i < 4; i++) r.Box(9 + i * 4, 17, 11 + i * 4, 23, -4f, -2.6f);
            return r.Box(22, 26, 26, 30, 0f, 0.9f);
        }
    }
}
