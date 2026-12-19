using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>One underground oil lake: a flat-topped, roughly elliptical body of oil with a low roof of air over it.</summary>
    public sealed class OilLake
    {
        public int X, Z;            // centre column
        public int Top;             // y of the top layer of oil
        public int Depth;           // oil depth in the middle; shallower towards the shore
        public int Headroom;        // air over the oil in the middle
        public float A, B, Cos, Sin, P1, P2;
        /// <summary>Oil blocks in the full shape (before any are left out where a cave touches it).</summary>
        public int Volume;
        public int Reach;           // furthest any part of it is from the centre

        /// <summary>0..1 inside the shore line (1 in the middle), or a negative number outside.</summary>
        float Inside(int x, int z)
        {
            float dx = x + 0.5f - X, dz = z + 0.5f - Z;
            float u = (dx * Cos + dz * Sin) / A, v = (-dx * Sin + dz * Cos) / B;
            float r2 = u * u + v * v;
            if (r2 > 2.2f) return -1f;
            float phi = Mathf.Atan2(v, u);
            float k = 1f + 0.14f * Mathf.Sin(3f * phi + P1) + 0.07f * Mathf.Sin(5f * phi + P2); // a ragged shore line
            r2 /= k * k;
            return r2 >= 1f ? -1f : 1f - r2;
        }

        /// <summary>How many oil blocks the column holds, counted down from Top (0 = outside the lake).</summary>
        public int ColumnDepth(int x, int z)
        {
            float f = Inside(x, z);
            return f < 0f ? 0 : Mathf.Max(1, Mathf.CeilToInt(Depth * Mathf.Sqrt(f)));
        }

        /// <summary>How many blocks of air the column has over the oil (the roof is a low dome over the same shore line).</summary>
        public int ColumnRoof(int x, int z)
        {
            if (Headroom <= 0) return 0;
            float f = Inside(x, z);
            return f < 0f ? 0 : Mathf.Max(1, Mathf.CeilToInt(Headroom * Mathf.Sqrt(f)));
        }

        public bool IsOil(int x, int y, int z) => y <= Top && y > Top - Depth && y > Top - ColumnDepth(x, z);
        public bool IsRoof(int x, int y, int z) => y > Top && y <= Top + Headroom && y <= Top + ColumnRoof(x, z);
    }

    /// <summary>
    /// The rare underground oil lake of tier 2 (Oliver, 19 Dec 2026; numbers in Items/Tier2Settings.cs). Not made by the
    /// cave generator: the world is cut into squares of OilLakeCell blocks and each holds a lake with OilLakeChance, in the
    /// regular stone, about OilLakeBlocks blocks of oil under a low roof of air. It may touch caves; oil is only placed where
    /// rock (or its own roof) seals it in, so nothing pours out into a cave when the world loads. Found with the beacon and
    /// drained with the pump (Machines/GroundPump.cs). Everything comes from the seed.
    /// </summary>
    public sealed class OilLakes
    {
        const int MaxReach = 24;

        readonly WorldGenerator gen;
        readonly uint seed;
        readonly Dictionary<long, OilLake> cache = new Dictionary<long, OilLake>();
        readonly List<OilLake> near = new List<OilLake>();

        public OilLakes(WorldGenerator gen)
        {
            this.gen = gen;
            seed = Noise.SubSeed(gen.Seed, 43);
        }

        static int Cell => Mathf.Max(64, Tier2Settings.OilLakeCell);

        static long CellKey(int cx, int cz) => ((long)cx << 32) ^ (uint)cz;

        /// <summary>The lake of a square, or null.</summary>
        public OilLake LakeInCell(int cx, int cz)
        {
            long key = CellKey(cx, cz);
            if (cache.TryGetValue(key, out var p)) return p;
            if (cache.Count > 4096) cache.Clear();
            p = MakeLake(cx, cz);
            cache[key] = p;
            return p;
        }

        OilLake MakeLake(int cx, int cz)
        {
            int cell = Cell;
            if (cx < 0 || cz < 0 || cx * cell >= WorldSettings.SizeBlocks || cz * cell >= WorldSettings.SizeBlocks) return null;
            uint h = Noise.Mix(seed ^ Noise.Mix((uint)cx * 0x27d4eb2du ^ (uint)cz * 0x165667b1u));
            if ((h & 0xFFFF) / 65536f >= Tier2Settings.OilLakeChance) return null;

            var rng = new System.Random(unchecked((int)Noise.Mix(h ^ 0x2545F491u)));
            var p = new OilLake
            {
                X = cx * cell + MaxReach + rng.Next(Mathf.Max(1, cell - 2 * MaxReach)),
                Z = cz * cell + MaxReach + rng.Next(Mathf.Max(1, cell - 2 * MaxReach)),
                Depth = Mathf.Max(1, Tier2Settings.OilLakeDepth),
                Headroom = Mathf.Max(0, Tier2Settings.OilLakeHeadroom),
            };
            if (p.X < 32 || p.Z < 32 || p.X >= WorldSettings.SizeBlocks - 32 || p.Z >= WorldSettings.SizeBlocks - 32) return null;

            int target = Mathf.Max(20, Tier2Settings.OilLakeBlocks);
            float area = target / (p.Depth * 0.6f);
            float aspect = 1f + (float)rng.NextDouble() * 0.8f;
            p.A = Mathf.Sqrt(area / Mathf.PI * aspect);
            p.B = p.A / aspect;
            float ang = (float)(rng.NextDouble() * Mathf.PI);
            p.Cos = Mathf.Cos(ang); p.Sin = Mathf.Sin(ang);
            p.P1 = (float)(rng.NextDouble() * 6.283); p.P2 = (float)(rng.NextDouble() * 6.283);

            // In the regular stone, with rock above and below it.
            gen.StoneLayers(p.X, p.Z, out int hardTop, out int softBottom);
            int lo = hardTop + 10 + p.Depth, hi = softBottom - 10 - p.Headroom;
            if (hi < lo) return null;
            p.Top = lo + rng.Next(hi - lo + 1);

            // Count the blocks and scale the shore until the lake holds about the target (within 5%).
            int ext = 0;
            for (int tries = 0; tries < 8; tries++)
            {
                ext = Mathf.CeilToInt(Mathf.Max(p.A, p.B) * 1.3f) + 1;
                p.Volume = 0;
                for (int z = p.Z - ext; z <= p.Z + ext; z++)
                    for (int x = p.X - ext; x <= p.X + ext; x++)
                        p.Volume += p.ColumnDepth(x, z);
                if (p.Volume > 0 && Mathf.Abs(p.Volume - target) <= target * 0.05f) break;
                float f = Mathf.Sqrt(target / (float)Mathf.Max(1, p.Volume));
                p.A *= f; p.B *= f;
            }
            p.Reach = Mathf.Min(ext, MaxReach);
            return p.Volume > 0 ? p : null;
        }

        /// <summary>Lakes that may reach into the box [x0, x1] x [z0, z1].</summary>
        public void LakesNear(int x0, int z0, int x1, int z1, List<OilLake> into)
        {
            into.Clear();
            int cell = Cell;
            int c0x = Mathf.FloorToInt((x0 - MaxReach) / (float)cell), c1x = Mathf.FloorToInt((x1 + MaxReach) / (float)cell);
            int c0z = Mathf.FloorToInt((z0 - MaxReach) / (float)cell), c1z = Mathf.FloorToInt((z1 + MaxReach) / (float)cell);
            for (int cz = c0z; cz <= c1z; cz++)
                for (int cx = c0x; cx <= c1x; cx++)
                {
                    var p = LakeInCell(cx, cz);
                    if (p == null) continue;
                    if (p.X + p.Reach < x0 || p.X - p.Reach > x1 || p.Z + p.Reach < z0 || p.Z - p.Reach > z1) continue;
                    into.Add(p);
                }
        }

        static bool Open(BlockType b) => b == BlockType.Air || b == BlockType.Water || b == BlockType.Lava;

        /// <summary>Puts the lakes near this chunk into it: the roof of air, then the oil where it is sealed in. Call after the caves.</summary>
        public void Stamp(Chunk c)
        {
            const int S = Chunk.S;
            int bx = c.X * S, bz = c.Z * S;
            LakesNear(bx, bz, bx + S - 1, bz + S - 1, near);
            if (near.Count == 0) return;
            byte stone = (byte)BlockType.Stone;
            foreach (var p in near)
            {
                // 1. The roof: a low dome of air over the oil.
                for (int z = 0; z < S; z++)
                    for (int x = 0; x < S; x++)
                    {
                        int roof = p.ColumnRoof(bx + x, bz + z);
                        for (int y = p.Top + 1; y <= p.Top + roof; y++)
                        {
                            int i = Chunk.Index(x, y, z);
                            if (c.Blocks[i] == stone) c.Blocks[i] = (byte)BlockType.Air;
                        }
                    }

                // 2. Oil, only where rock or its own roof seals it in (a cell next to a cave stays rock).
                for (int z = 0; z < S; z++)
                    for (int x = 0; x < S; x++)
                    {
                        int t = p.ColumnDepth(bx + x, bz + z);
                        for (int y = p.Top; y > p.Top - t; y--)
                        {
                            int i = Chunk.Index(x, y, z);
                            if (c.Blocks[i] != stone) continue;
                            if (Sealed(c, p, x, y, z)) c.Blocks[i] = (byte)BlockType.Oil;
                        }
                    }

                // 3. Open space on this chunk's edge beside the lake's oil in the next chunk is closed with rock:
                //    that chunk can't see our caves, so it counts on us to seal them.
                for (int y = p.Top - p.Depth + 1; y <= p.Top; y++)
                    for (int i = 0; i < S; i++)
                    {
                        SealEdge(c, p, 0, y, i, -1, 0);
                        SealEdge(c, p, S - 1, y, i, 1, 0);
                        SealEdge(c, p, i, y, 0, 0, -1);
                        SealEdge(c, p, i, y, S - 1, 0, 1);
                    }
            }
        }

        static bool Sealed(Chunk c, OilLake p, int x, int y, int z)
        {
            const int S = Chunk.S;
            if (y <= 1 || y >= Chunk.H - 2) return false;
            int wx = c.X * S + x, wz = c.Z * S + z;
            if (Open((BlockType)c.Blocks[Chunk.Index(x, y + 1, z)]) && !p.IsRoof(wx, y + 1, wz)) return false;
            if (Open((BlockType)c.Blocks[Chunk.Index(x, y - 1, z)])) return false;
            if (x + 1 < S && Open((BlockType)c.Blocks[Chunk.Index(x + 1, y, z)])) return false;
            if (x > 0 && Open((BlockType)c.Blocks[Chunk.Index(x - 1, y, z)])) return false;
            if (z + 1 < S && Open((BlockType)c.Blocks[Chunk.Index(x, y, z + 1)])) return false;
            if (z > 0 && Open((BlockType)c.Blocks[Chunk.Index(x, y, z - 1)])) return false;
            return true; // across the chunk edge: the neighbour seals its side (SealEdge)
        }

        void SealEdge(Chunk c, OilLake p, int x, int y, int z, int dx, int dz)
        {
            int idx = Chunk.Index(x, y, z);
            if (!Open((BlockType)c.Blocks[idx])) return;
            int wx = c.X * Chunk.S + x, wz = c.Z * Chunk.S + z;
            if (!p.IsOil(wx + dx, y, wz + dz)) return;
            c.Blocks[idx] = (byte)gen.StoneAt(wx, y, wz);
        }

        /// <summary>Lakes (count, average blocks) in a square of the world, for the checks.</summary>
        public void Count(int x0, int z0, int size, out int lakes, out long blocks, out float chunks)
        {
            lakes = 0; blocks = 0;
            int cell = Cell, cells = 0;
            for (int cz = Mathf.Max(0, z0 / cell); cz < (z0 + size) / cell; cz++)
                for (int cx = Mathf.Max(0, x0 / cell); cx < (x0 + size) / cell; cx++)
                {
                    cells++;
                    var p = LakeInCell(cx, cz);
                    if (p == null) continue;
                    lakes++;
                    blocks += p.Volume;
                }
            chunks = cells * (float)(cell * cell) / (Chunk.S * Chunk.S);
        }
    }
}
