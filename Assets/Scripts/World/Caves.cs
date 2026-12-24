using System.Collections.Generic;

namespace Autonomia
{
    /// <summary>
    /// Carves caves into a freshly filled chunk. Every stone layer has its own style, and a cave never
    /// crosses from one layer into another (README: deeper layers are only reached by digging through):
    /// each layer's caves stay a few blocks away from the layer borders.
    ///
    /// - Soft stone (tier 1): a labyrinth. Five stacked levels of long, winding, fairly wide corridors
    ///   that go on and on (each level is the network of lines where a 2D noise crosses zero, so the
    ///   corridors join up into a maze), joined by twisting 3D tunnels that climb between the levels.
    ///   Corridors swell and narrow along the way. Every so often there is a big room; many hold a
    ///   pool of water. Entrances lead down from the surface. (Ore in cave walls: Nature/OreGenerator.cs.)
    /// - Regular stone (tier 2): very big, roomy caverns joined by wide tunnels that drop steeply and
    ///   run a long way. Lava lakes fill the lowest parts.
    /// - Hard stone (tier 3): very long, very narrow, cramped crawlways (1 to 2 wide, 2 tall) on four
    ///   stacked levels.
    ///
    /// The cave noise is sampled every 4 blocks and blended in between, which keeps a chunk fast.
    /// Same seed, same caves: like the rest of the world, this only depends on block coordinates.
    /// </summary>
    public sealed class Caves
    {
        const int S = Chunk.S;
        const int H = Chunk.H;
        const int Step = 4;
        const int L = S / Step + 1;         // lattice points per side (6)
        const int LY = H / Step + 1;        // lattice points up the column (161)

        /// <summary>Caves stay this many blocks away from the border of their stone layer.</summary>
        public const int LayerMargin = 4;
        /// <summary>Soft stone caves stay at least this far under the ground (except entrances).</summary>
        public const int SurfaceCover = 8;
        /// <summary>Cave air in regular stone at or below this height is a lava lake.</summary>
        public const int LavaLevel = WorldGenerator.HardStoneTop + 16;

        enum Band : byte { None, Soft, Regular, Hard }

        readonly WorldGenerator gen;
        readonly uint softC, softD, regA, regB, regCavern, chamberSeed, entranceSeed;

        // Stacked maze levels: where on the layer each level sits (0 = bottom, 1 = top), and its seeds.
        static readonly float[] SoftLevelAt = { 0.18f, 0.42f, 0.66f, 0.88f };
        static readonly float[] HardLevelAt = { 0.15f, 0.36f, 0.57f, 0.78f };
        readonly uint[] softLine, softRise, softWide, hardLine, hardRise;

        // Per column: the y range of each maze level's corridor here (empty when lo > hi).
        readonly int[] softLo = new int[4], softHi = new int[4], hardLo = new int[4], hardHi = new int[4];

        // Lattice samples for one chunk (reused between chunks; world generation runs on one thread).
        readonly float[] f0 = new float[L * L * LY], f1 = new float[L * L * LY], f2 = new float[L * L * LY], f3 = new float[L * L * LY];
        readonly Band[] lband = new Band[L * L * LY];
        // One column's samples, blended from the 4 lattice columns around it.
        readonly float[] c0 = new float[LY], c1 = new float[LY], c2 = new float[LY], c3 = new float[LY];

        public Caves(WorldGenerator generator, int seed)
        {
            gen = generator;
            softC = Noise.SubSeed(seed, 102); softD = Noise.SubSeed(seed, 103);
            regA = Noise.SubSeed(seed, 110); regB = Noise.SubSeed(seed, 111); regCavern = Noise.SubSeed(seed, 112);
            softLine = new uint[5]; softRise = new uint[5]; softWide = new uint[5];
            for (uint k = 0; k < 5; k++) { softLine[k] = Noise.SubSeed(seed, 150 + k); softRise[k] = Noise.SubSeed(seed, 160 + k); softWide[k] = Noise.SubSeed(seed, 170 + k); }
            hardLine = new uint[4]; hardRise = new uint[4];
            for (uint k = 0; k < 4; k++) { hardLine[k] = Noise.SubSeed(seed, 180 + k); hardRise[k] = Noise.SubSeed(seed, 190 + k); }
            chamberSeed = Noise.SubSeed(seed, 130);
            entranceSeed = Noise.SubSeed(seed, 140);
        }

        static Band BandAt(int y, int ground, int hardTop, int softBottom)
        {
            if (y >= softBottom + LayerMargin && y <= ground - SurfaceCover) return Band.Soft;
            if (y >= hardTop + LayerMargin && y <= softBottom - LayerMargin) return Band.Regular;
            if (y >= 6 && y <= hardTop - LayerMargin) return Band.Hard;
            return Band.None;
        }

        static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;

        /// <summary>The floors (first air block) of the long soft stone tunnels in this column.</summary>
        public void TunnelFloors(int x, int z, List<int> into)
        {
            into.Clear();
            gen.StoneLayers(x, z, out int ht, out int sb);
            MazeLevels(x, z, gen.Height(x, z), ht, sb);
            for (int k = 0; k < softLo.Length; k++) if (softLo[k] <= softHi[k]) into.Add(softLo[k]);
        }

        /// <summary>
        /// Is this block open cave in the regular stone? The same test Carve makes, worked out straight from the noise (no
        /// 4-block lattice), so it can differ right at a cave wall. slack moves the walls: 0 = as carved, +1 = only the
        /// middle of the tunnels and caverns, -1 = the caves plus a skin of about 3 blocks of rock around them. ht and sb are
        /// the column's StoneLayers. The oil lakes (World/OilLakes.cs) use it to hang off a real cave and to stay clear of the
        /// others.
        /// </summary>
        public bool RegularCaveAt(int x, int y, int z, int ht, int sb, float slack)
        {
            if (y < ht + LayerMargin || y > sb - LayerMargin) return false;
            float edge = Clamp01(System.Math.Min(y - (ht + LayerMargin), (sb - LayerMargin) - y) / 12f);
            float a = Noise.Fbm3(x / 95f, y / 55f, z / 95f, regA, 2);
            float b = Noise.Fbm3(x / 95f, y / 55f, z / 95f, regB, 2);
            float w = 0.12f * (0.3f + 0.7f * edge) * (1f - 0.45f * slack);
            if (a * a + b * b < w * w) return true;
            float cav = Noise.Fbm3(x / 120f, y / 60f, z / 120f, regCavern, 3);
            return cav > 0.30f + 0.3f * (1f - edge) + 0.06f * slack;
        }

        /// <summary>
        /// Exactly what Carve decides for this block in the regular stone (the same 4-block lattice, blended the same way),
        /// at the dearer price of 8 noise points. Away from the layer borders (the oil lake keeps 6 blocks from them).
        /// </summary>
        public bool RegularCaveExact(int x, int y, int z, int ht, int sb)
        {
            if (y < ht + LayerMargin || y > sb - LayerMargin) return false;
            int x0 = x - (x & 3), y0 = y - (y & 3), z0 = z - (z & 3);
            float fx = (x - x0) / (float)Step, fy = (y - y0) / (float)Step, fz = (z - z0) / (float)Step;
            float a = 0f, b = 0f, cav = 0f;
            for (int cz = 0; cz < 2; cz++)
                for (int cy = 0; cy < 2; cy++)
                    for (int cx = 0; cx < 2; cx++)
                    {
                        float w = (cx == 0 ? 1f - fx : fx) * (cy == 0 ? 1f - fy : fy) * (cz == 0 ? 1f - fz : fz);
                        if (w == 0f) continue;
                        int px = x0 + cx * Step, py = y0 + cy * Step, pz = z0 + cz * Step;
                        ref var p = ref RegularPoint(px, py, pz);
                        a += w * p.A;
                        b += w * p.B;
                        cav += w * p.Cavern;
                    }
            float edge = Clamp01(System.Math.Min(y - (ht + LayerMargin), (sb - LayerMargin) - y) / 12f);
            float ww = 0.12f * (0.3f + 0.7f * edge);
            return cav > 0.30f + 0.3f * (1f - edge) || a * a + b * b < ww * ww;
        }

        // The lattice points asked for last: whoever walks up a cave or looks round in it wants the same few again and again.
        struct Point { public int X, Y, Z; public bool Known; public float A, B, Cavern; }
        const int Points = 2048;
        readonly Point[] points = new Point[Points];

        ref Point RegularPoint(int x, int y, int z)
        {
            ref var p = ref points[(x / Step * 37 + y / Step * 11 + z / Step * 401) & (Points - 1)];
            if (p.Known && p.X == x && p.Y == y && p.Z == z) return ref p;
            p.X = x; p.Y = y; p.Z = z; p.Known = true;
            p.A = Noise.Fbm3(x / 95f, y / 55f, z / 95f, regA, 2);
            p.B = Noise.Fbm3(x / 95f, y / 55f, z / 95f, regB, 2);
            p.Cavern = Noise.Fbm3(x / 120f, y / 60f, z / 120f, regCavern, 3);
            return ref p;
        }

        // ---- noise fields per style ---------------------------------------------------------

        void SampleLattice(int x, int y, int z, Band band, int i)
        {
            lband[i] = band;
            switch (band)
            {
                case Band.Soft:
                    // Twisting 3D tunnels that climb between the maze levels: a tunnel runs where
                    // both noises are near zero.
                    f0[i] = 9f; f1[i] = 9f;
                    f2[i] = Noise.Fbm3(x / 44f, y / 30f, z / 44f, softC, 2);
                    f3[i] = Noise.Fbm3(x / 44f, y / 30f, z / 44f, softD, 2);
                    break;
                case Band.Regular:
                    // Big tunnels that also change height a lot (steep), plus huge blobs of open cavern.
                    f0[i] = Noise.Fbm3(x / 95f, y / 55f, z / 95f, regA, 2);
                    f1[i] = Noise.Fbm3(x / 95f, y / 55f, z / 95f, regB, 2);
                    f2[i] = Noise.Fbm3(x / 120f, y / 60f, z / 120f, regCavern, 3);
                    f3[i] = 0f;
                    break;
                case Band.Hard: // the crawlways are worked out per column (MazeLevels)
                    f0[i] = f1[i] = f2[i] = f3[i] = 9f;
                    break;
                default:
                    f0[i] = f1[i] = f2[i] = f3[i] = 9f; // far from any cave
                    break;
            }
        }

        /// <summary>Carves this chunk. ground, hardTop and softBottom are per column (x + z * S).</summary>
        public void Carve(Chunk c, int[] ground, int[] hardTop, int[] softBottom)
        {
            int bx = c.X * S, bz = c.Z * S;

            // 1. Noise on a coarse lattice (every 4 blocks), each point in the style of its own layer.
            for (int lz = 0; lz < L; lz++)
            {
                for (int lx = 0; lx < L; lx++)
                {
                    int wx = bx + lx * Step, wz = bz + lz * Step;
                    int g = gen.Height(wx, wz);
                    gen.StoneLayers(wx, wz, out int ht, out int sb);
                    for (int ly = 0; ly < LY; ly++)
                    {
                        int y = ly * Step;
                        // Sample a little past the layer edges so blending near a border still has data.
                        var band = BandAt(y, g, ht, sb);
                        if (band == Band.None)
                        {
                            if (y > sb && y <= g) band = Band.Soft;
                            else if (y > ht && y <= sb) band = Band.Regular;
                            else if (y <= ht) band = Band.Hard;
                            if (y > g) band = Band.None;
                        }
                        SampleLattice(wx, y, wz, band, (lz * L + lx) * LY + ly);
                    }
                }
            }

            // 2. Every block in a cave band: blend the lattice and decide air or stone.
            for (int z = 0; z < S; z++)
            {
                for (int x = 0; x < S; x++)
                {
                    int col = x + z * S;
                    int g = ground[col], ht = hardTop[col], sb = softBottom[col];
                    BlendColumn(x, z);

                    MazeLevels(bx + x, bz + z, g, ht, sb);
                    bool connectorHere = Noise.Fbm((bx + x) / 150f, (bz + z) / 150f, softWide[4], 2) > 0.22f;

                    int yTop = g - SurfaceCover;
                    for (int y = 6; y <= yTop; y++)
                    {
                        var band = BandAt(y, g, ht, sb);
                        if (band == Band.None) continue;
                        int ly = y / Step;
                        float t = (y - ly * Step) / (float)Step;
                        int ly1 = ly + 1 < LY ? ly + 1 : ly;
                        float a = c0[ly] + (c0[ly1] - c0[ly]) * t;
                        float b = c1[ly] + (c1[ly1] - c1[ly]) * t;
                        bool air;
                        switch (band)
                        {
                            case Band.Soft:
                            {
                                air = InLevel(y, softLo, softHi);
                                if (!air)
                                {
                                    // Pinch the climbing tunnels shut near the top and bottom of the layer.
                                    float edge = Clamp01(System.Math.Min(y - (sb + LayerMargin), yTop - y) / 5f);
                                    // Only in some areas (about one fifth of the map), so they don't chop
                                    // the long corridors into short pieces.
                                    if (connectorHere)
                                    {
                                        float w = 0.042f * (0.4f + 0.6f * edge);
                                        float cc = c2[ly] + (c2[ly1] - c2[ly]) * t;
                                        float dd = c3[ly] + (c3[ly1] - c3[ly]) * t;
                                        air = cc * cc + dd * dd < w * w;
                                    }
                                }
                                break;
                            }
                            case Band.Regular:
                            {
                                float edge = Clamp01(System.Math.Min(y - (ht + LayerMargin), (sb - LayerMargin) - y) / 12f);
                                float cav = c2[ly] + (c2[ly1] - c2[ly]) * t;
                                float w = 0.12f * (0.3f + 0.7f * edge);
                                air = cav > 0.30f + 0.3f * (1f - edge) || a * a + b * b < w * w;
                                break;
                            }
                            default: // Hard
                                air = InLevel(y, hardLo, hardHi);
                                break;
                        }
                        if (!air) continue;
                        int idx = Chunk.Index(x, y, z);
                        c.Blocks[idx] = (byte)(band == Band.Regular && y <= LavaLevel ? BlockType.Lava : BlockType.Air);
                    }
                }
            }

            // 3. Entrances from the surface down into the soft stone maze.
            CarveEntrances(c, ground);

            // 4. Big rooms in the soft stone, many with a pool.
            CarveChambers(c, ground, softBottom);
        }

        static bool InLevel(int y, int[] lo, int[] hi)
        {
            for (int k = 0; k < lo.Length; k++) if (y >= lo[k] && y <= hi[k]) return true;
            return false;
        }

        /// <summary>
        /// The maze levels at one column. Each level is a network of corridors along the lines where a
        /// 2D noise crosses zero (like the rivers on the surface): long, winding, joined into a maze.
        /// Each corridor's floor rises and falls gently, and it is tallest along its middle.
        /// </summary>
        void MazeLevels(int x, int z, int ground, int hardTop, int softBottom)
        {
            // Soft stone: few but very long snaking tunnels (Oliver: you should almost get lost in them).
            // Each level follows the zero line of a big, warped noise (like the rivers on the surface),
            // so a tunnel winds on for hundreds of blocks instead of closing into a short loop. Its floor
            // climbs and drops over long distances, so the levels cross and join into one system.
            // Fairly wide: about 4 to 7 blocks, 3 to 5 tall.
            int softFloor = softBottom + LayerMargin, softCeil = ground - SurfaceCover;
            for (int k = 0; k < softLo.Length; k++)
            {
                softLo[k] = 1; softHi[k] = 0;
                float wx = x + 55f * Noise.Fbm(x / 130f, z / 130f, softWide[k] ^ 0xA5A5A5A5u, 2);
                float wz = z + 55f * Noise.Fbm(x / 130f, z / 130f, softWide[k] ^ 0x5A5A5A5Au, 2);
                float n = System.Math.Abs(Noise.Fbm(wx / 260f, wz / 260f, softLine[k], 2));
                float w = 0.016f * (1f + 0.45f * Noise.Fbm(x / 60f, z / 60f, softWide[k], 2)); // swells and narrows
                if (n >= w) continue;
                float mid = 1f - n / w;                                    // 1 in the middle of the corridor
                float cy = softFloor + (softCeil - softFloor) * SoftLevelAt[k]
                         + 38f * Noise.Fbm(x / 320f, z / 320f, softRise[k], 2)
                         + 5f * Noise.Fbm(x / 50f, z / 50f, softRise[k] ^ 0x3C3C3C3Cu, 1);
                float tall = 2f + 3f * mid;
                // Clamp instead of cutting off, so a tunnel never just ends at the top or bottom of the layer.
                if (cy < softFloor) cy = softFloor;
                if (cy + tall > softCeil) cy = softCeil - tall;
                if (cy < softFloor) continue;                              // the layer is too thin here
                softLo[k] = (int)cy; softHi[k] = (int)(cy + tall);
            }

            // Hard stone: cramped crawlways, 1 to 2 wide and 2 tall (just enough to squeeze through).
            int hardFloor = 6, hardCeil = hardTop - LayerMargin;
            for (int k = 0; k < hardLo.Length; k++)
            {
                hardLo[k] = 1; hardHi[k] = 0;
                float n = System.Math.Abs(Noise.Fbm(x / 90f, z / 90f, hardLine[k], 2));
                if (n >= 0.016f) continue;
                float cy = hardFloor + (hardCeil - hardFloor) * HardLevelAt[k] + 9f * Noise.Fbm(x / 120f, z / 120f, hardRise[k], 2);
                int lo = (int)cy, hi = lo + 1;
                if (lo < hardFloor || hi > hardCeil) continue;
                hardLo[k] = lo; hardHi[k] = hi;
            }
        }

        void BlendColumn(int x, int z)
        {
            int lx = x / Step, lz = z / Step;
            float fx = (x - lx * Step) / (float)Step, fz = (z - lz * Step) / (float)Step;
            int lx1 = lx + 1 < L ? lx + 1 : lx, lz1 = lz + 1 < L ? lz + 1 : lz;
            int i00 = (lz * L + lx) * LY, i10 = (lz * L + lx1) * LY, i01 = (lz1 * L + lx) * LY, i11 = (lz1 * L + lx1) * LY;
            float w00 = (1 - fx) * (1 - fz), w10 = fx * (1 - fz), w01 = (1 - fx) * fz, w11 = fx * fz;
            for (int ly = 0; ly < LY; ly++)
            {
                c0[ly] = f0[i00 + ly] * w00 + f0[i10 + ly] * w10 + f0[i01 + ly] * w01 + f0[i11 + ly] * w11;
                c1[ly] = f1[i00 + ly] * w00 + f1[i10 + ly] * w10 + f1[i01 + ly] * w01 + f1[i11 + ly] * w11;
                c2[ly] = f2[i00 + ly] * w00 + f2[i10 + ly] * w10 + f2[i01 + ly] * w01 + f2[i11 + ly] * w11;
                c3[ly] = f3[i00 + ly] * w00 + f3[i10 + ly] * w10 + f3[i01 + ly] * w01 + f3[i11 + ly] * w11;
            }
        }

        // ---- big rooms (soft stone) -----------------------------------------------------------

        const int ChamberCell = 112, ChamberMargin = 38;
        const float ShellScale = 1.45f; // a solid wall this much bigger than the room seals its pool

        struct Chamber
        {
            public bool Active, Pool;
            public int X, Y, Z, Rx, Ry, Rz, WaterTop;
            public uint Seed;
        }

        readonly Dictionary<long, Chamber> chambers = new Dictionary<long, Chamber>();

        static long CellKey(int cx, int cz) => ((long)cx << 32) ^ (uint)cz;

        Chamber GetChamber(int cx, int cz)
        {
            long key = CellKey(cx, cz);
            if (chambers.TryGetValue(key, out var ch)) return ch;
            ch = PlaceChamber(cx, cz);
            chambers[key] = ch;
            return ch;
        }

        Chamber PlaceChamber(int cx, int cz)
        {
            var ch = new Chamber();
            uint r1 = Noise.Mix(chamberSeed ^ Noise.Mix((uint)cx * 0x8da6b343u ^ (uint)cz * 0xd8163841u));
            uint r2 = Noise.Mix(r1 + 0x9E3779B9u), r3 = Noise.Mix(r2 + 0x9E3779B9u);
            if ((r1 & 0xFF) >= 150) return ch; // about 60% of squares have a big room

            int span = ChamberCell - 2 * ChamberMargin;
            ch.X = cx * ChamberCell + ChamberMargin + (int)((r1 >> 8) % (uint)span);
            ch.Z = cz * ChamberCell + ChamberMargin + (int)((r2 >> 8) % (uint)span);
            if (ch.X < 40 || ch.Z < 40 || ch.X > WorldSettings.SizeBlocks - 40 || ch.Z > WorldSettings.SizeBlocks - 40) return ch;
            ch.Rx = 12 + (int)(r2 % 11u);     // 12..22 blocks
            ch.Rz = 12 + (int)(r3 % 11u);
            ch.Ry = 7 + (int)((r3 >> 8) % 5u); // 7..11 blocks
            ch.Pool = ((r3 >> 16) & 0xFF) < 160; // most rooms have water
            ch.Seed = r3;

            // It must fit inside the soft stone under the lowest ground around it.
            int minGround = int.MaxValue, maxSoftBottom = int.MinValue;
            for (int i = 0; i < 9; i++)
            {
                int px = ch.X + (i % 3 - 1) * (int)(ch.Rx * ShellScale);
                int pz = ch.Z + (i / 3 - 1) * (int)(ch.Rz * ShellScale);
                minGround = System.Math.Min(minGround, gen.Height(px, pz));
                gen.StoneLayers(px, pz, out _, out int sb);
                maxSoftBottom = System.Math.Max(maxSoftBottom, sb);
            }
            int lo = maxSoftBottom + LayerMargin + (int)(ch.Ry * ShellScale) + 2;
            int hi = minGround - SurfaceCover - (int)(ch.Ry * ShellScale) - 2;
            if (hi < lo) return ch;
            ch.Y = lo + (int)((r1 >> 20) % (uint)(hi - lo + 1)) / 2; // lower half of the layer more often
            ch.WaterTop = ch.Y - (int)(ch.Ry * 0.3f);
            ch.Active = true;
            return ch;
        }

        float ChamberDistance(in Chamber ch, int x, int y, int z)
        {
            float dx = (x - ch.X) / (float)ch.Rx, dy = (y - ch.Y) / (float)ch.Ry, dz = (z - ch.Z) / (float)ch.Rz;
            if (dy < 0f) dy *= 1.25f; // a flatter floor than ceiling
            float d = dx * dx + dy * dy + dz * dz;
            return d * (1f + 0.22f * Noise.Gradient3(x / 7f, y / 7f, z / 7f, ch.Seed)); // rough, natural walls
        }

        void CarveChambers(Chunk c, int[] ground, int[] softBottom)
        {
            int bx = c.X * S, bz = c.Z * S;
            int cx0 = (bx - 30) / ChamberCell, cx1 = (bx + S + 30) / ChamberCell;
            int cz0 = (bz - 30) / ChamberCell, cz1 = (bz + S + 30) / ChamberCell;
            for (int ccz = cz0; ccz <= cz1; ccz++)
            {
                for (int ccx = cx0; ccx <= cx1; ccx++)
                {
                    if (ccx < 0 || ccz < 0) continue;
                    var ch = GetChamber(ccx, ccz);
                    if (!ch.Active) continue;
                    int ex = (int)(ch.Rx * ShellScale) + 1, ey = (int)(ch.Ry * ShellScale) + 1, ez = (int)(ch.Rz * ShellScale) + 1;
                    int x0 = System.Math.Max(0, ch.X - ex - bx), x1 = System.Math.Min(S - 1, ch.X + ex - bx);
                    int z0 = System.Math.Max(0, ch.Z - ez - bz), z1 = System.Math.Min(S - 1, ch.Z + ez - bz);
                    if (x0 > x1 || z0 > z1) continue;
                    float shell2 = ShellScale * ShellScale;
                    for (int z = z0; z <= z1; z++)
                    {
                        for (int x = x0; x <= x1; x++)
                        {
                            for (int y = ch.Y - ey; y <= ch.Y + ey; y++)
                            {
                                float d = ChamberDistance(ch, bx + x, y, bz + z);
                                if (d >= shell2) continue;
                                int idx = Chunk.Index(x, y, z);
                                if (d < 1f)
                                {
                                    c.Blocks[idx] = (byte)(ch.Pool && y <= ch.WaterTop ? BlockType.Water : BlockType.Air);
                                    continue;
                                }
                                // The wall around the room: solid below the water line so the pool can't
                                // leak into a tunnel. (Its ore comes from the normal ore passes, like any cave wall.)
                                var b = (BlockType)c.Blocks[idx];
                                bool open = b == BlockType.Air || b == BlockType.Water;
                                if (ch.Pool && y <= ch.WaterTop + 1 && open) c.Blocks[idx] = (byte)BlockType.SoftStone;
                            }
                        }
                    }
                }
            }
        }

        // ---- entrances ------------------------------------------------------------------------

        const int EntranceCell = 128, EntranceMargin = 30;

        sealed class Entrance
        {
            public bool Active;
            public float[] Px, Py, Pz, R;
        }

        readonly Dictionary<long, Entrance> entrances = new Dictionary<long, Entrance>();

        Entrance GetEntrance(int cx, int cz)
        {
            long key = CellKey(cx, cz);
            if (entrances.TryGetValue(key, out var e)) return e;
            e = PlaceEntrance(cx, cz);
            entrances[key] = e;
            return e;
        }

        Entrance PlaceEntrance(int cx, int cz)
        {
            var e = new Entrance();
            uint r1 = Noise.Mix(entranceSeed ^ Noise.Mix((uint)cx * 0x8da6b343u ^ (uint)cz * 0xd8163841u));
            uint r2 = Noise.Mix(r1 + 0x9E3779B9u), r3 = Noise.Mix(r2 + 0x9E3779B9u);
            if ((r1 & 0xFF) >= 200) return e; // most squares try to get an entrance

            int span = EntranceCell - 2 * EntranceMargin;
            int sx = cx * EntranceCell + EntranceMargin + (int)((r1 >> 8) % (uint)span);
            int sz = cz * EntranceCell + EntranceMargin + (int)((r2 >> 8) % (uint)span);
            if (sx < 100 || sz < 100 || sx > WorldSettings.SizeBlocks - 100 || sz > WorldSettings.SizeBlocks - 100) return e;

            // Aim for the nearest point on one of the two top tunnel levels, so every entrance really
            // leads into the long tunnels (and doesn't end in a dead end).
            int mouthGround = gen.Height(sx, sz);
            float bestD = float.MaxValue, tx = 0f, tz = 0f, ty = 0f;
            for (int oz = -72; oz <= 72; oz += 3)
            {
                for (int ox = -72; ox <= 72; ox += 3)
                {
                    float d = ox * ox + oz * oz;
                    if (d >= bestD || d < 24f * 24f) continue;               // at least 24 blocks of slope
                    int qx = sx + ox, qz = sz + oz;
                    int g = gen.Height(qx, qz);
                    gen.StoneLayers(qx, qz, out int ht, out int sb);
                    MazeLevels(qx, qz, g, ht, sb);
                    for (int k = softLo.Length - 1; k >= softLo.Length - 2; k--)
                    {
                        if (softLo[k] > softHi[k]) continue;
                        float drop = mouthGround - softLo[k];
                        if (drop < 12f || drop > (float)System.Math.Sqrt(d) * 1.3f) continue; // not too steep
                        bestD = d; tx = qx; tz = qz; ty = softLo[k] + 1.5f;
                        break;
                    }
                }
            }
            if (bestD == float.MaxValue) return e;

            float radius = 2.4f + ((r3 >> 16) % 10u) / 10f;
            int length = (int)System.Math.Sqrt(bestD) + 4;           // runs a little into the tunnel
            float dirX = (tx - sx) / (float)System.Math.Sqrt(bestD), dirZ = (tz - sz) / (float)System.Math.Sqrt(bestD);
            float depth = mouthGround + 1.5f - ty;
            int n = length + 1;
            e.Px = new float[n]; e.Py = new float[n]; e.Pz = new float[n]; e.R = new float[n];

            for (int i = 0; i < n; i++)
            {
                float t = System.Math.Min(1f, i / (float)(length - 4));
                float wiggle = 5f * (float)System.Math.Sin(t * System.Math.PI * 2.0 + (r1 & 7)) * (1f - t);
                float px = sx + dirX * (length - 4) * t - dirZ * wiggle + (i > length - 4 ? dirX * (i - (length - 4)) : 0f);
                float pz = sz + dirZ * (length - 4) * t + dirX * wiggle + (i > length - 4 ? dirZ * (i - (length - 4)) : 0f);
                float slope = t < 0.15f ? t / 0.15f * 0.15f : t; // a gentle mouth, then steeper
                e.Px[i] = px; e.Pz[i] = pz;
                e.Py[i] = mouthGround + 1.5f - depth * slope;
                e.R[i] = radius * (i == 0 ? 1.3f : 1f);

                // Never near water (it would pour into the hole) and never out of the soft stone.
                if (i % 3 != 0 && i != n - 1) continue;
                int ix = (int)px, iz = (int)pz;
                for (int k = 0; k < 5; k++)
                {
                    int ox = k == 1 ? 4 : k == 2 ? -4 : 0, oz = k == 3 ? 4 : k == 4 ? -4 : 0;
                    var col = gen.Sample(ix + ox, iz + oz);
                    if (col.Water >= 0 || col.Shore || col.Ground <= WorldGenerator.WaterLevel + 2) return e;
                }
                gen.StoneLayers(ix, iz, out _, out int sb);
                if (e.Py[i] - radius < sb + LayerMargin + 2) return e;
            }
            e.Active = true;
            return e;
        }

        void CarveEntrances(Chunk c, int[] ground)
        {
            int bx = c.X * S, bz = c.Z * S;
            int cx = (bx + S / 2) / EntranceCell, cz = (bz + S / 2) / EntranceCell;
            for (int dz = -1; dz <= 1; dz++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (cx + dx < 0 || cz + dz < 0) continue;
                    var e = GetEntrance(cx + dx, cz + dz);
                    if (!e.Active) continue;
                    for (int i = 0; i < e.Px.Length; i++)
                    {
                        float r = e.R[i];
                        int x0 = (int)System.Math.Floor(e.Px[i] - r) - bx, x1 = (int)System.Math.Ceiling(e.Px[i] + r) - bx;
                        int z0 = (int)System.Math.Floor(e.Pz[i] - r) - bz, z1 = (int)System.Math.Ceiling(e.Pz[i] + r) - bz;
                        if (x1 < 0 || z1 < 0 || x0 >= S || z0 >= S) continue;
                        int y0 = (int)System.Math.Floor(e.Py[i] - r), y1 = (int)System.Math.Ceiling(e.Py[i] + r);
                        for (int z = System.Math.Max(0, z0); z <= System.Math.Min(S - 1, z1); z++)
                        {
                            for (int x = System.Math.Max(0, x0); x <= System.Math.Min(S - 1, x1); x++)
                            {
                                for (int y = System.Math.Max(1, y0); y <= System.Math.Min(H - 1, y1); y++)
                                {
                                    float ddx = bx + x + 0.5f - e.Px[i], ddy = y + 0.5f - e.Py[i], ddz = bz + z + 0.5f - e.Pz[i];
                                    if (ddx * ddx + ddy * ddy * 1.4f + ddz * ddz > r * r) continue;
                                    int idx = Chunk.Index(x, y, z);
                                    if (c.Blocks[idx] != (byte)BlockType.Water) c.Blocks[idx] = (byte)BlockType.Air;
                                }
                            }
                        }
                    }
                }
            }
        }

        /// <summary>True if a cave entrance opens at the surface within this many blocks (spawn and trees avoid it).</summary>
        public bool NearEntranceMouth(int x, int z, int distance)
        {
            int cx = x / EntranceCell, cz = z / EntranceCell;
            for (int dz = -1; dz <= 1; dz++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (cx + dx < 0 || cz + dz < 0) continue;
                    var e = GetEntrance(cx + dx, cz + dz);
                    if (!e.Active) continue;
                    // The first stretch of the tunnel is near the surface.
                    for (int i = 0; i < e.Px.Length && i < 20; i++)
                    {
                        float ddx = x - e.Px[i], ddz = z - e.Pz[i], r = e.R[i] + distance;
                        if (ddx * ddx + ddz * ddz <= r * r) return true;
                    }
                }
            }
            return false;
        }
    }
}
