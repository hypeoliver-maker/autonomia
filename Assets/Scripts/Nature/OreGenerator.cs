using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Puts ore into the stone. Called at the end of WorldGenerator.Fill for each chunk, after the caves.
    /// All numbers come from OreSettings (Assets/Resources/OreSettings.asset).
    ///
    /// Two passes:
    ///  1. Veins (the baseline a branch miner digs for). Each ore has tries per chunk x vein size, in a
    ///     height band, inside one stone layer. Two kinds of placement:
    ///       - normal ores (MinSpacing 0): a number of vein starts per 16 x 16 column, anywhere in the band;
    ///       - "chunky" ores (MinSpacing > 0): big veins on a jittered 3D grid, so two veins of that ore
    ///         are never closer than MinSpacing blocks (a lucky find can't turn into endless iron).
    ///  2. Cave bonus: bare cave-wall blocks have a small chance to start a small vein of that layer's ore,
    ///     so exploring caves pays off.
    /// Every vein (both passes) has a RichChance to hold exactly one rich ore block (drops several times).
    /// Veins only replace their own layer's stone, so they stop at the layer border and never mix layers.
    ///
    /// Vein positions depend only on the world seed and block coordinates (no state), so every chunk
    /// agrees on a vein that crosses a chunk border.
    /// </summary>
    public static class OreGenerator
    {
        const int S = Chunk.S;
        const uint CaveBonusNoise = 219;

        /// <summary>Counts what each pass placed. Null in the game; the ore report sets it.</summary>
        public class Stats
        {
            public readonly double[] Vein = new double[256], Cave = new double[256];
            public int Veins, CaveVeins, RichVeins;
            /// <summary>Start blocks of the spaced ("chunky") veins, per ore, to check their spacing.</summary>
            public readonly Dictionary<BlockType, HashSet<Vector3Int>> SpacedStarts = new Dictionary<BlockType, HashSet<Vector3Int>>();
        }
        public static Stats Counter;

        static int FloorDiv(int a, int b) => a >= 0 ? a / b : -((-a + b - 1) / b);

        static uint Hash(uint seed, int a, int b, int c)
        {
            unchecked
            {
                return Noise.Mix(seed ^ Noise.Mix((uint)a * 0x27d4eb2du + 1u) ^ Noise.Mix((uint)b * 0x165667b1u + 7u) ^ Noise.Mix((uint)c * 0x9E3779B1u + 13u));
            }
        }

        static float Unit(uint h) => (h & 0xFFFFFF) / 16777216f;

        static readonly Vector3Int[] Dirs =
        {
            new Vector3Int(1, 0, 0), new Vector3Int(-1, 0, 0), new Vector3Int(0, 1, 0),
            new Vector3Int(0, -1, 0), new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1),
        };

        static readonly List<Vector3Int> vein = new List<Vector3Int>(64);
        static readonly HashSet<Vector3Int> veinSet = new HashSet<Vector3Int>();

        /// <summary>How far a vein of this size can reach from its start block (it is kept inside this box).</summary>
        public static int Reach(int maxSize) => 3 + Mathf.CeilToInt(Mathf.Pow(Mathf.Max(1, maxSize), 1f / 3f));

        /// <summary>
        /// Chance per grid cell for a spaced ore, so that it averages TriesPerChunk veins per chunk.
        /// Above 1 means the spacing makes the budget impossible (the ore report warns about it).
        /// </summary>
        public static float CellChance(OreSettings.OreEntry e, OreSettings cfg, out int cell)
        {
            int jitter = Mathf.Max(1, cfg.SpacingJitter);
            cell = e.MinSpacing + jitter;
            float band = Mathf.Max(1, e.MaxY - e.MinY + 1);
            return e.TriesPerChunk * cell * cell * cell / (S * S * band);
        }

        public static void Stamp(Chunk c, int worldSeed)
        {
            var cfg = OreSettings.Current;
            foreach (var e in cfg.Ores)
            {
                if (e == null || e.TriesPerChunk <= 0f || e.MaxSize < 1 || e.MaxY < e.MinY || !BlockInfo.IsOre(e.Ore)) continue;
                uint seed = Noise.SubSeed(worldSeed, e.NoiseId);
                if (e.MinSpacing > 0) StampSpaced(c, e, cfg, seed);
                else StampColumns(c, e, cfg, seed);
            }
        }

        /// <summary>Normal ores: TriesPerChunk vein starts per 16 x 16 column (the fraction is a dice roll).</summary>
        static void StampColumns(Chunk c, OreSettings.OreEntry e, OreSettings cfg, uint seed)
        {
            int reach = Reach(e.MaxSize);
            int ox = c.X * S, oz = c.Z * S;
            int k0x = FloorDiv(ox - reach, S), k1x = FloorDiv(ox + S - 1 + reach, S);
            int k0z = FloorDiv(oz - reach, S), k1z = FloorDiv(oz + S - 1 + reach, S);
            int whole = Mathf.FloorToInt(e.TriesPerChunk);
            float part = e.TriesPerChunk - whole;
            for (int kz = k0z; kz <= k1z; kz++)
                for (int kx = k0x; kx <= k1x; kx++)
                {
                    uint h = Hash(seed, kx, 0x5EED, kz);
                    int n = whole + (Unit(h) < part ? 1 : 0);
                    for (int j = 0; j < n; j++)
                    {
                        uint r = Hash(seed, kx, j + 1, kz);
                        uint r2 = Noise.Mix(r + 0x9E3779B9u);
                        int px = kx * S + (int)(r & 0xF);
                        int pz = kz * S + (int)((r >> 4) & 0xF);
                        int py = e.MinY + (int)((r >> 8) % (uint)(e.MaxY - e.MinY + 1));
                        if (px + reach < ox || px - reach >= ox + S || pz + reach < oz || pz - reach >= oz + S) continue;
                        Place(c, e, cfg, r2, px, py, pz, reach);
                    }
                }
        }

        /// <summary>
        /// Big veins on a 3D grid of cells (MinSpacing + jitter wide). Each cell holds at most one vein start,
        /// placed in its first 'jitter' blocks, so starts in neighbouring cells are always at least MinSpacing
        /// apart. Every row of cells (in y) is shifted sideways by its own random amount, so there's no
        /// visible pattern.
        /// </summary>
        static void StampSpaced(Chunk c, OreSettings.OreEntry e, OreSettings cfg, uint seed)
        {
            float chance = CellChance(e, cfg, out int cell);
            int jitter = Mathf.Max(1, cfg.SpacingJitter);
            int reach = Reach(e.MaxSize);
            int ox = c.X * S, oz = c.Z * S;
            int cy0 = FloorDiv(e.MinY, cell), cy1 = FloorDiv(e.MaxY, cell);
            for (int cy = cy0; cy <= cy1; cy++)
            {
                uint rowHash = Hash(seed, 0x7A11, cy, 0x7A11);
                int sx = (int)(rowHash % (uint)cell), sz = (int)((rowHash >> 12) % (uint)cell);
                int cx0 = FloorDiv(ox - reach - sx, cell), cx1 = FloorDiv(ox + S - 1 + reach - sx, cell);
                int cz0 = FloorDiv(oz - reach - sz, cell), cz1 = FloorDiv(oz + S - 1 + reach - sz, cell);
                for (int cz = cz0; cz <= cz1; cz++)
                    for (int cx = cx0; cx <= cx1; cx++)
                    {
                        uint r = Hash(seed, cx, cy, cz);
                        if (Unit(r) >= chance) continue;
                        uint r2 = Noise.Mix(r + 0x9E3779B9u);
                        int px = cx * cell + sx + (int)(r2 % (uint)jitter);
                        int py = cy * cell + (int)((r2 >> 8) % (uint)jitter);
                        int pz = cz * cell + sz + (int)((r2 >> 16) % (uint)jitter);
                        if (py < e.MinY || py > e.MaxY) continue;
                        if (px + reach < ox || px - reach >= ox + S || pz + reach < oz || pz - reach >= oz + S) continue;
                        Place(c, e, cfg, Noise.Mix(r2 ^ 0x5bd1e995u), px, py, pz, reach);
                    }
            }
        }

        static void Place(Chunk c, OreSettings.OreEntry e, OreSettings cfg, uint r, int px, int py, int pz, int reach)
        {
            int min = Mathf.Max(1, Mathf.Min(e.MinSize, e.MaxSize));
            int size = min + (int)((r >> 4) % (uint)(e.MaxSize - min + 1));
            Grow(Noise.Mix(r + 0x68e31da4u), px, py, pz, size, reach);
            uint rich = Noise.Mix(r ^ 0xB5297A4Du);
            int richIndex = Unit(rich) < cfg.RichChance ? (int)((rich >> 24) % (uint)vein.Count) : -1;
            bool counted = Write(c, e.Ore, OreSettings.StoneOf(e.Layer), richIndex, Counter?.Vein);
            if (Counter != null && counted)
            {
                Counter.Veins++;
                if (richIndex >= 0) Counter.RichVeins++;
                if (e.MinSpacing > 0)
                {
                    if (!Counter.SpacedStarts.TryGetValue(e.Ore, out var set)) Counter.SpacedStarts[e.Ore] = set = new HashSet<Vector3Int>();
                    set.Add(new Vector3Int(px, py, pz));
                }
            }
        }

        /// <summary>Grows a vein of 'size' touching blocks from a start block, never further than 'reach' from it.</summary>
        static void Grow(uint seed, int x, int y, int z, int size, int reach)
        {
            vein.Clear();
            veinSet.Clear();
            var start = new Vector3Int(x, y, z);
            vein.Add(start);
            veinSet.Add(start);
            uint r = seed;
            for (int tries = 0; vein.Count < size && tries < size * 20; tries++)
            {
                r = Noise.Mix(r + 0x9E3779B9u);
                var from = vein[(int)(r % (uint)vein.Count)];
                var next = from + Dirs[(r >> 16) % 6u];
                if (Mathf.Abs(next.x - x) > reach || Mathf.Abs(next.y - y) > reach || Mathf.Abs(next.z - z) > reach) continue;
                if (veinSet.Add(next)) vein.Add(next);
            }
        }

        /// <summary>
        /// Writes the vein's blocks that lie in this chunk, replacing only 'stone'. Block number 'richIndex'
        /// of the vein (if any) becomes rich ore. True if this chunk holds the vein's start (for counting
        /// every vein once).
        /// </summary>
        static bool Write(Chunk c, BlockType ore, BlockType stone, int richIndex, double[] count)
        {
            int ox = c.X * S, oz = c.Z * S;
            for (int k = 0; k < vein.Count; k++)
            {
                var p = vein[k];
                int lx = p.x - ox, lz = p.z - oz;
                if (lx < 0 || lz < 0 || lx >= S || lz >= S || p.y < 1 || p.y >= Chunk.H) continue;
                int i = Chunk.Index(lx, p.y, lz);
                if (c.Blocks[i] != (byte)stone) continue;
                var put = k == richIndex ? BlockInfo.RichOf(ore) : ore;
                c.Blocks[i] = (byte)put;
                if (count != null) count[(byte)put]++;
            }
            var s = vein[0];
            return s.x >= ox && s.x < ox + S && s.z >= oz && s.z < oz + S;
        }

        // ---- pass 2: cave bonus ----------------------------------------------------------------------

        /// <summary>
        /// Small veins in bare cave walls: each stone block next to cave air rolls CaveWallChance to start
        /// a CaveVeinMin..CaveVeinMax vein of an ore from its layer's table (picked by each ore's budget and
        /// height band). Stays inside this chunk and inside the layer.
        /// </summary>
        public static void StampCaveBonus(Chunk c, int worldSeed)
        {
            var cfg = OreSettings.Current;
            if (cfg.CaveWallChance <= 0f || cfg.CaveVeinMax < 1) return;
            uint seed = Noise.SubSeed(worldSeed, CaveBonusNoise);
            for (int y = 2; y < Chunk.H - 2; y++)
            {
                if (!c.Open[y]) continue; // no cave in this slice of the chunk
                for (int z = 0; z < S; z++)
                {
                    for (int x = 0; x < S; x++)
                    {
                        var here = (BlockType)c.Blocks[Chunk.Index(x, y, z)];
                        StoneLayer layer;
                        if (here == BlockType.SoftStone) layer = StoneLayer.Soft;
                        else if (here == BlockType.Stone) layer = StoneLayer.Regular;
                        else if (here == BlockType.HardStone) layer = StoneLayer.Hard;
                        else continue;
                        if (y >= c.GroundAt(x, z) - 4) continue;   // not the stone right under the surface
                        if (!NextToAir(c, x, y, z)) continue;
                        int wx = c.X * S + x, wz = c.Z * S + z;
                        uint r = Hash(seed, wx, y, wz);
                        if (Unit(r) >= cfg.CaveWallChance) continue;
                        var e = PickOre(cfg, layer, y, Noise.Mix(r + 0x632BE5ABu));
                        if (e == null) continue;
                        uint r2 = Noise.Mix(r ^ 0x85EBCA6Bu);
                        int min = Mathf.Max(1, Mathf.Min(cfg.CaveVeinMin, cfg.CaveVeinMax));
                        int size = min + (int)(r2 % (uint)(cfg.CaveVeinMax - min + 1));
                        Grow(Noise.Mix(r2 + 0x27D4EB2Fu), wx, y, wz, size, Reach(size));
                        uint rich = Noise.Mix(r2 ^ 0xB5297A4Du);
                        int richIndex = Unit(rich) < cfg.RichChance ? (int)((rich >> 24) % (uint)vein.Count) : -1;
                        Write(c, e.Ore, here, richIndex, Counter?.Cave);
                        if (Counter != null) { Counter.CaveVeins++; if (richIndex >= 0) Counter.RichVeins++; }
                    }
                }
            }
        }

        static bool NextToAir(Chunk c, int x, int y, int z)
        {
            if (c.Blocks[Chunk.Index(x, y + 1, z)] == 0 || c.Blocks[Chunk.Index(x, y - 1, z)] == 0) return true;
            if (x + 1 < S && c.Blocks[Chunk.Index(x + 1, y, z)] == 0) return true;
            if (x > 0 && c.Blocks[Chunk.Index(x - 1, y, z)] == 0) return true;
            if (z + 1 < S && c.Blocks[Chunk.Index(x, y, z + 1)] == 0) return true;
            if (z > 0 && c.Blocks[Chunk.Index(x, y, z - 1)] == 0) return true;
            return false;
        }

        /// <summary>An ore from this layer's table whose band holds y, weighted by its budget (tries x size).</summary>
        static OreSettings.OreEntry PickOre(OreSettings cfg, StoneLayer layer, int y, uint r)
        {
            float total = 0f;
            foreach (var e in cfg.Ores)
                if (e != null && e.Layer == layer && y >= e.MinY && y <= e.MaxY && e.TriesPerChunk > 0f) total += Budget(e);
            if (total <= 0f) return null;
            float pick = Unit(r) * total;
            foreach (var e in cfg.Ores)
            {
                if (e == null || e.Layer != layer || y < e.MinY || y > e.MaxY || e.TriesPerChunk <= 0f) continue;
                pick -= Budget(e);
                if (pick < 0f) return e;
            }
            return null;
        }

        /// <summary>Planned ore blocks per chunk for an entry: tries x average vein size.</summary>
        public static float Budget(OreSettings.OreEntry e) => e.TriesPerChunk * (e.MinSize + e.MaxSize) * 0.5f;
    }
}
