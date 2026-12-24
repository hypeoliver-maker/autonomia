using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>One underground oil lake: a flat-topped, roughly elliptical body of oil sources.</summary>
    public sealed class OilPool
    {
        public int X, Z;            // centre column
        public int Top;             // y of the flat top
        public int Thickness;       // in the middle; thinner towards the edge
        public float A, B, Cos, Sin, P1, P2;
        public int Layer;           // 0 soft stone, 1 regular stone, 2 hard stone
        public BlockType Rock;      // the stone it sits in (oil only replaces this)
        /// <summary>Oil blocks in the full shape. Each block is one finite source: a future pump drains them one by one.</summary>
        public int Volume;
        public bool Spring;         // leaks up to the surface
        public int SpringY;
        public List<Vector3Int> SpringCells;
        public List<Vector3Int> Seeps; // oil-stained stone around it
        public int Reach;           // furthest any part of it (seeps included) is from the centre

        /// <summary>How many oil blocks the column (x, z) holds (0 = outside), counted down from Top.</summary>
        public int ColumnThickness(int x, int z)
        {
            float dx = x + 0.5f - X, dz = z + 0.5f - Z;
            float u = (dx * Cos + dz * Sin) / A, v = (-dx * Sin + dz * Cos) / B;
            float r2 = u * u + v * v;
            if (r2 > 2.2f) return 0;
            float phi = Mathf.Atan2(v, u);
            float k = 1f + 0.16f * Mathf.Sin(3f * phi + P1) + 0.08f * Mathf.Sin(5f * phi + P2); // a ragged shore line
            r2 /= k * k;
            if (r2 >= 1f) return 0;
            return Mathf.Max(1, Mathf.CeilToInt(Thickness * Mathf.Sqrt(1f - r2)));
        }

        public bool IsCell(int x, int y, int z)
        {
            if (y > Top || y <= Top - Thickness) return false;
            int t = ColumnThickness(x, z);
            return t > 0 && y > Top - t;
        }
    }

    /// <summary>
    /// Underground oil (numbers in Liquids/LiquidSettings.cs). The world is cut into square cells; each
    /// cell holds at most one pool, almost always in the regular (middle) stone. A pool is a flat lake
    /// of oil sources, 40-200 blocks, 2-4 thick. Only the part sealed in by solid rock is placed, so no
    /// oil pours out into a cave when the world loads. A few pools leak up to the surface as a small
    /// spring (on flat dry ground right above them), and bigger pools stain the rock around them.
    /// Everything comes from the seed, so any chunk can work out the pools near it on its own.
    /// </summary>
    public sealed class OilPools
    {
        const int Cell = LiquidSettings.PoolCell;
        const int MaxReach = 30; // a pool and its seeps never reach further than this from the centre

        readonly WorldGenerator gen;
        readonly uint seed;
        readonly Dictionary<long, OilPool> cache = new Dictionary<long, OilPool>();

        public OilPools(WorldGenerator gen)
        {
            this.gen = gen;
            seed = Noise.SubSeed(gen.Seed, 41);
        }

        static long CellKey(int cx, int cz) => ((long)cx << 32) ^ (uint)cz;

        /// <summary>The pool of a cell, or null. Worked out once, then remembered.</summary>
        public OilPool PoolInCell(int cx, int cz)
        {
            long key = CellKey(cx, cz);
            if (cache.TryGetValue(key, out var p)) return p;
            if (cache.Count > 4096) cache.Clear();
            p = MakePool(cx, cz);
            cache[key] = p;
            return p;
        }

        OilPool MakePool(int cx, int cz)
        {
            if (cx < 0 || cz < 0 || cx * Cell >= WorldSettings.SizeBlocks || cz * Cell >= WorldSettings.SizeBlocks) return null;
            uint h = Noise.Mix(seed ^ Noise.Mix((uint)cx * 0x27d4eb2du ^ (uint)cz * 0x165667b1u));
            float roll = (h & 0xFFFF) / 65536f;
            int layer;
            if (roll < LiquidSettings.PoolChanceRegular) layer = 1;
            else if (roll < LiquidSettings.PoolChanceRegular + LiquidSettings.PoolChanceSoft) layer = 0;
            else if (roll < LiquidSettings.PoolChanceRegular + LiquidSettings.PoolChanceSoft + LiquidSettings.PoolChanceHard) layer = 2;
            else return null;

            var rng = new System.Random(unchecked((int)Noise.Mix(h ^ 0x5bd1e995u)));
            var p = new OilPool { Layer = layer };
            p.X = cx * Cell + 4 + rng.Next(Cell - 8);
            p.Z = cz * Cell + 4 + rng.Next(Cell - 8);
            if (p.X < 24 || p.Z < 24 || p.X >= WorldSettings.SizeBlocks - 24 || p.Z >= WorldSettings.SizeBlocks - 24) return null;

            float r = (float)rng.NextDouble();
            int target = LiquidSettings.PoolMinVolume + Mathf.RoundToInt((LiquidSettings.PoolMaxVolume - LiquidSettings.PoolMinVolume) * r * r); // mostly smaller pools
            p.Thickness = rng.Next(LiquidSettings.PoolMinThickness, LiquidSettings.PoolMaxThickness + 1);
            float area = target / (p.Thickness * 0.72f);
            float aspect = 1f + (float)rng.NextDouble() * 1.2f;
            p.A = Mathf.Sqrt(area / Mathf.PI * aspect);
            p.B = p.A / aspect;
            float ang = (float)(rng.NextDouble() * Mathf.PI);
            p.Cos = Mathf.Cos(ang); p.Sin = Mathf.Sin(ang);
            p.P1 = (float)(rng.NextDouble() * 6.283); p.P2 = (float)(rng.NextDouble() * 6.283);

            gen.StoneLayers(p.X, p.Z, out int hardTop, out int softBottom);
            int ground = gen.Height(p.X, p.Z);
            int lo, hi;
            switch (layer)
            {
                case 0: lo = softBottom + 6 + p.Thickness; hi = ground - 18; p.Rock = BlockType.SoftStone; break;
                case 1: lo = hardTop + 8 + p.Thickness; hi = softBottom - 8; p.Rock = BlockType.Stone; break;
                default: lo = 12 + p.Thickness; hi = hardTop - 8; p.Rock = BlockType.HardStone; break;
            }
            if (hi < lo) return null;
            p.Top = lo + rng.Next(hi - lo + 1);

            // Count the blocks; a ragged shore can push a pool past the size limits, so shrink or grow it and count again.
            int ext = 0;
            for (int tries = 0; tries < 4; tries++)
            {
                ext = Mathf.CeilToInt(p.A * 1.3f) + 1;
                p.Volume = 0;
                for (int z = p.Z - ext; z <= p.Z + ext; z++)
                    for (int x = p.X - ext; x <= p.X + ext; x++)
                        p.Volume += p.ColumnThickness(x, z);
                if (p.Volume > LiquidSettings.PoolMaxVolume) { float f = Mathf.Sqrt(LiquidSettings.PoolMaxVolume * 0.97f / p.Volume); p.A *= f; p.B *= f; }
                else if (p.Volume < LiquidSettings.PoolMinVolume) { float f = Mathf.Sqrt(LiquidSettings.PoolMinVolume * 1.05f / System.Math.Max(1, p.Volume)); p.A *= f; p.B *= f; }
                else break;
            }
            p.Reach = ext;
            if (p.Volume == 0) return null;

            // A spring: a few oil blocks in the ground right above the pool, on flat dry land.
            if (rng.NextDouble() < LiquidSettings.SpringChance)
            {
                var cells = new List<Vector3Int>();
                int gy = ground;
                cells.Add(new Vector3Int(p.X, gy, p.Z));
                for (int d = 0; d < 4; d++)
                    if (rng.Next(3) > 0) cells.Add(new Vector3Int(p.X + (d == 0 ? 1 : d == 1 ? -1 : 0), gy, p.Z + (d == 2 ? 1 : d == 3 ? -1 : 0)));
                if (SpringFits(cells, gy)) { p.Spring = true; p.SpringY = gy; p.SpringCells = cells; }
            }

            // Seeps: patches of oil-stained stone in the rock around bigger pools.
            if (LiquidSettings.Seeps && p.Volume >= LiquidSettings.SeepMinVolume)
            {
                p.Seeps = new List<Vector3Int>();
                for (int i = 0; i < LiquidSettings.SeepPatches; i++)
                {
                    float a = (float)(rng.NextDouble() * 6.283);
                    float dist = p.A * (1.0f + (float)rng.NextDouble() * 0.3f) + 1 + rng.Next(LiquidSettings.SeepReach);
                    int sx = p.X + Mathf.RoundToInt(Mathf.Cos(a) * dist), sz = p.Z + Mathf.RoundToInt(Mathf.Sin(a) * dist);
                    int sy = p.Top - p.Thickness - 2 + rng.Next(p.Thickness + 6);
                    int n = 1 + rng.Next(4);
                    for (int k = 0; k < n; k++)
                        p.Seeps.Add(new Vector3Int(sx + rng.Next(3) - 1, sy - k, sz + rng.Next(3) - 1)); // streaks run downwards
                    p.Reach = Mathf.Max(p.Reach, Mathf.CeilToInt(dist) + 2);
                }
            }
            p.Reach = Mathf.Min(p.Reach, MaxReach);
            return p;
        }

        bool SpringFits(List<Vector3Int> cells, int gy)
        {
            foreach (var c in cells)
            {
                var col = gen.Sample(c.x, c.z);
                if (col.Ground != gy || col.Water >= 0 || col.Shore || col.Bare || gy <= WorldGenerator.WaterLevel) return false;
                for (int d = 0; d < 4; d++)
                {
                    int nx = c.x + (d == 0 ? 1 : d == 1 ? -1 : 0), nz = c.z + (d == 2 ? 1 : d == 3 ? -1 : 0);
                    if (gen.Height(nx, nz) < gy) return false; // the oil would run off downhill
                }
            }
            return true;
        }

        /// <summary>Pools that may reach into the box [x0, x1] x [z0, z1].</summary>
        public void PoolsNear(int x0, int z0, int x1, int z1, List<OilPool> into)
        {
            into.Clear();
            int c0x = Mathf.FloorToInt((x0 - MaxReach) / (float)Cell), c1x = Mathf.FloorToInt((x1 + MaxReach) / (float)Cell);
            int c0z = Mathf.FloorToInt((z0 - MaxReach) / (float)Cell), c1z = Mathf.FloorToInt((z1 + MaxReach) / (float)Cell);
            for (int cz = c0z; cz <= c1z; cz++)
                for (int cx = c0x; cx <= c1x; cx++)
                {
                    var p = PoolInCell(cx, cz);
                    if (p == null) continue;
                    if (p.X + p.Reach < x0 || p.X - p.Reach > x1 || p.Z + p.Reach < z0 || p.Z - p.Reach > z1) continue;
                    into.Add(p);
                }
        }

        readonly List<OilPool> near = new List<OilPool>();

        static bool Open(BlockType b) => b == BlockType.Air || b == BlockType.Water || b == BlockType.Lava;

        /// <summary>Puts the oil of nearby pools into a freshly carved chunk. Call right after the caves.</summary>
        public void Stamp(Chunk c)
        {
            const int S = Chunk.S;
            int bx = c.X * S, bz = c.Z * S;
            PoolsNear(bx, bz, bx + S - 1, bz + S - 1, near);
            if (near.Count == 0) return;

            foreach (var p in near)
            {
                // 1. Oil, only where it is sealed in by rock (a cell next to open space stays rock).
                for (int z = 0; z < S; z++)
                {
                    for (int x = 0; x < S; x++)
                    {
                        int t = p.ColumnThickness(bx + x, bz + z);
                        for (int y = p.Top; y > p.Top - t; y--)
                        {
                            int idx = Chunk.Index(x, y, z);
                            if (c.Blocks[idx] != (byte)p.Rock) continue;
                            if (Sealed(c, x, y, z)) c.Blocks[idx] = (byte)BlockType.Oil;
                        }
                    }
                }

                // 2. Open space on this chunk's edge next to the pool's cells in the neighbouring chunk is
                //    closed with rock: that chunk can't see our caves, so it counts on us to seal them.
                for (int y = p.Top - p.Thickness + 1; y <= p.Top; y++)
                {
                    for (int i = 0; i < S; i++)
                    {
                        SealEdge(c, p, 0, y, i, -1, 0);
                        SealEdge(c, p, S - 1, y, i, 1, 0);
                        SealEdge(c, p, i, y, 0, 0, -1);
                        SealEdge(c, p, i, y, S - 1, 0, 1);
                    }
                }

                // 3. Oil-stained stone around it.
                if (p.Seeps != null)
                    foreach (var s in p.Seeps)
                    {
                        int lx = s.x - bx, lz = s.z - bz;
                        if (lx < 0 || lz < 0 || lx >= S || lz >= S || s.y < 1 || s.y >= Chunk.H) continue;
                        int idx = Chunk.Index(lx, s.y, lz);
                        if (c.Blocks[idx] == (byte)p.Rock && !p.IsCell(s.x, s.y, s.z)) c.Blocks[idx] = (byte)BlockType.OilStone;
                    }

                // 4. The spring at the surface.
                if (p.Spring)
                    foreach (var s in p.SpringCells)
                    {
                        int lx = s.x - bx, lz = s.z - bz;
                        if (lx < 0 || lz < 0 || lx >= S || lz >= S) continue;
                        bool ok = true;
                        for (int d = 0; d < 5 && ok; d++)
                        {
                            int nx = lx + (d == 0 ? 1 : d == 1 ? -1 : 0), nz = lz + (d == 2 ? 1 : d == 3 ? -1 : 0), ny = d == 4 ? s.y - 1 : s.y;
                            if (nx < 0 || nz < 0 || nx >= S || nz >= S) continue;
                            var b = (BlockType)c.Blocks[Chunk.Index(nx, ny, nz)];
                            if (b != BlockType.Oil && !BlockInfo.IsSolid(b)) ok = false; // a cave mouth right here: no spring
                        }
                        if (ok) c.Blocks[Chunk.Index(lx, s.y, lz)] = (byte)BlockType.Oil;
                    }
            }
        }

        static bool Sealed(Chunk c, int x, int y, int z)
        {
            const int S = Chunk.S;
            if (y <= 0 || y >= Chunk.H - 1) return false;
            if (Open((BlockType)c.Blocks[Chunk.Index(x, y + 1, z)]) || Open((BlockType)c.Blocks[Chunk.Index(x, y - 1, z)])) return false;
            if (x + 1 < S && Open((BlockType)c.Blocks[Chunk.Index(x + 1, y, z)])) return false;
            if (x > 0 && Open((BlockType)c.Blocks[Chunk.Index(x - 1, y, z)])) return false;
            if (z + 1 < S && Open((BlockType)c.Blocks[Chunk.Index(x, y, z + 1)])) return false;
            if (z > 0 && Open((BlockType)c.Blocks[Chunk.Index(x, y, z - 1)])) return false;
            return true; // across the chunk edge: the neighbour seals its side (SealEdge)
        }

        void SealEdge(Chunk c, OilPool p, int x, int y, int z, int dx, int dz)
        {
            int idx = Chunk.Index(x, y, z);
            if (!Open((BlockType)c.Blocks[idx])) return;
            int wx = c.X * Chunk.S + x, wz = c.Z * Chunk.S + z;
            if (!p.IsCell(wx + dx, y, wz + dz)) return;
            c.Blocks[idx] = (byte)gen.StoneAt(wx, y, wz);
        }

        // ---- debug numbers ----------------------------------------------------------------------

        /// <summary>Counts pools and springs in a square of the world (cells whose centre lies inside it).</summary>
        public string Stats(int centreX, int centreZ, int size)
        {
            int x0 = Mathf.Clamp(centreX - size / 2, 0, WorldSettings.SizeBlocks - size), z0 = Mathf.Clamp(centreZ - size / 2, 0, WorldSettings.SizeBlocks - size);
            var count = new int[3];
            var volume = new long[3];
            int springs = 0, seeped = 0, cells = 0;
            for (int cz = z0 / Cell; cz < (z0 + size) / Cell; cz++)
                for (int cx = x0 / Cell; cx < (x0 + size) / Cell; cx++)
                {
                    cells++;
                    var p = PoolInCell(cx, cz);
                    if (p == null) continue;
                    count[p.Layer]++;
                    volume[p.Layer] += p.Volume;
                    if (p.Spring) springs++;
                    if (p.Seeps != null) seeped++;
                }
            float chunks = cells * (float)(Cell * Cell) / (Chunk.S * Chunk.S);
            float per100 = 100f / chunks;
            string[] names = { "soft stone", "regular stone", "hard stone" };
            var sb = new System.Text.StringBuilder();
            sb.Append($"Oil in {Mathf.RoundToInt(chunks)} chunks around ({centreX}, {centreZ}):\n");
            for (int l = 0; l < 3; l++)
                sb.Append($"  {names[l]}: {count[l] * per100:0.00} pools per 100 chunks, average {(count[l] > 0 ? volume[l] / (float)count[l] : 0f):0} blocks\n");
            int all = count[0] + count[1] + count[2];
            long allVol = volume[0] + volume[1] + volume[2];
            sb.Append($"  all layers: {all * per100:0.00} pools per 100 chunks, average {(all > 0 ? allVol / (float)all : 0f):0} blocks (before trimming at caves)\n");
            sb.Append($"  surface springs: {springs * per100:0.00} per 100 chunks (1 per {(springs > 0 ? chunks / springs : 0f):0} chunks)\n");
            sb.Append($"  pools with oil-stained rock around them: {seeped}");
            return sb.ToString();
        }
    }
}
