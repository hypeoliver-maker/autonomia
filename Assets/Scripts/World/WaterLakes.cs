using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The underground water lakes of tier 1 (Oliver, 24 Dec 2026): a big domed cavern in the soft stone with a lake on its floor and ledges round it,
    /// beside one of the long tunnels. It has the shape of an oil lake (OilLakes.cs), but the tunnels that cross it open into it, and a short wide
    /// passage makes sure there is always a way in. Numbers in BiomeSettings.cs. At most one per square, and only in squares nobody had seen.
    /// </summary>
    public sealed class WaterLakes
    {
        const int MaxReach = OilLakes.MaxReach, Attempts = 30, Directions = 8;
        readonly WorldGenerator gen;
        readonly uint seed;
        readonly Dictionary<long, OilLake> cache = new Dictionary<long, OilLake>();
        readonly List<OilLake> near = new List<OilLake>();
        readonly List<int> floors = new List<int>();
        /// <summary>For the checks: squares that rolled a lake, and how many of them had no room for it.</summary>
        public int Planned, Failed;

        public WaterLakes(WorldGenerator gen) { this.gen = gen; seed = Noise.SubSeed(gen.Seed, 44); }

        public static int Cell => Mathf.Max(2 * MaxReach + 16, BiomeSettings.WaterLakeCell);

        public OilLake LakeInCell(int cx, int cz)
        {
            long key = ((long)cx << 32) ^ (uint)cz;
            if (cache.TryGetValue(key, out var p)) return p;
            if (cache.Count > 4096) cache.Clear();
            return cache[key] = Make(cx, cz);
        }

        OilLake Make(int cx, int cz)
        {
            int cell = Cell;
            if (cx < 0 || cz < 0 || cx * cell >= WorldSettings.SizeBlocks || cz * cell >= WorldSettings.SizeBlocks) return null;
            uint h = Noise.Mix(seed ^ Noise.Mix((uint)cx * 0x27d4eb2du ^ (uint)cz * 0x165667b1u));
            if ((h & 0xFFFF) / 65536f >= BiomeSettings.WaterLakeChance || !gen.Ground.New(cx * cell, cz * cell, (cx + 1) * cell, (cz + 1) * cell)) return null;
            Planned++;
            var rng = new System.Random(unchecked((int)Noise.Mix(h ^ 0x2545F491u)));
            for (int i = 0; i < Attempts; i++) { var p = Try(cx, cz, rng); if (p != null) return p; }
            Failed++;
            return null;
        }

        OilLake Try(int cx, int cz, System.Random rng)
        {
            int cell = Cell;
            float R() => (float)rng.NextDouble();
            float size = Mathf.Lerp(BiomeSettings.WaterLakeRadiusMin, BiomeSettings.WaterLakeRadiusMax, R()), aspect = 1f + 0.5f * R(), turn = R() * Mathf.PI;
            var p = new OilLake
            {
                X = cx * cell + MaxReach + rng.Next(Mathf.Max(1, cell - 2 * MaxReach)), Z = cz * cell + MaxReach + rng.Next(Mathf.Max(1, cell - 2 * MaxReach)),
                Depth = 5 + rng.Next(3), CeilH = 11 + rng.Next(5), BankRise = 4, Qc = 1.4f + 0.2f * R(),
                A = size * Mathf.Sqrt(aspect), B = size / Mathf.Sqrt(aspect), Cos = Mathf.Cos(turn), Sin = Mathf.Sin(turn), P1 = R() * 6.283f, P2 = R() * 6.283f,
                Shape = (uint)rng.Next() ^ 0x3c6ef372u, Open = true, Liquid = BlockType.Water, Rock = BlockType.SoftStone,
            };
            if (p.X < 100 || p.Z < 100 || p.X >= WorldSettings.SizeBlocks - 100 || p.Z >= WorldSettings.SizeBlocks - 100 || Moon.Contains(p.X, p.Z)) return null;
            int span = Mathf.CeilToInt(p.A * (p.Qc + 0.35f) * 1.22f) + 2;
            if (span + 4 > MaxReach) return null;

            // Room for it: over the border to the regular stone, and well under the lowest ground above it.
            int low = 0, high = int.MaxValue;
            for (int z = p.Z - span; z <= p.Z + span; z += 8)
                for (int x = p.X - span; x <= p.X + span; x += 8)
                {
                    if (p.Q(x, z) > p.Qc + 0.3f) continue;
                    gen.StoneLayers(x, z, out _, out int sb);
                    low = Mathf.Max(low, sb + Caves.LayerMargin + p.Depth + 5);
                    high = Mathf.Min(high, gen.Height(x, z) - Caves.SurfaceCover - p.CeilH - 8);
                }
            if (high < low) return null;

            int first = rng.Next(Directions);
            for (int k = 0; k < Directions; k++)
            {
                float ang = (first + k) * Mathf.PI * 2f / Directions, dx = Mathf.Cos(ang), dz = Mathf.Sin(ang);
                p.Top = 0;
                float t = 2f;
                while (t < 80f && p.Q(Mathf.FloorToInt(p.X + dx * t), Mathf.FloorToInt(p.Z + dz * t)) < 0.84f * p.Qc) t += 0.5f;
                int ex = Mathf.FloorToInt(p.X + dx * t), ez = Mathf.FloorToInt(p.Z + dz * t);
                int rise = p.FloorTop(ex, ez, p.Q(ex, ez));
                if (p.CeilTop(ex, ez, p.Q(ex, ez)) - rise < 5) continue;
                for (int d = 8; d <= 26; d++)
                {
                    int mx = Mathf.FloorToInt(ex + 0.5f + dx * d), mz = Mathf.FloorToInt(ez + 0.5f + dz * d);
                    gen.Caves.TunnelFloors(mx, mz, floors);
                    if (floors.Count == 0) continue;
                    int yM = floors[rng.Next(floors.Count)], yE = yM + rng.Next(-2, 3);
                    p.Top = yE - 1 - rise;
                    if (p.Top < low || p.Top > high) continue;
                    OilLakes.BuildPath(p, ex + 0.5f, ez + 0.5f, mx + 0.5f, mz + 0.5f, yE, yM, dx, dz, 1.5f, 1f, 0f, R() * 6.283f, 0.7f);
                    p.Entry = new Vector3Int(ex, yE, ez); p.Mouth = new Vector3Int(mx, yM, mz);
                    float reach = span;
                    for (int n = 0; n < p.Path.Length; n++)
                        reach = Mathf.Max(reach, new Vector2(p.Path[n].x - p.X, p.Path[n].z - p.Z).magnitude + p.PathR[n] + 3f);
                    p.Reach = Mathf.CeilToInt(reach);
                    if (p.Reach > MaxReach) continue;
                    p.Volume = 0;
                    for (int z = p.Z - span; z <= p.Z + span; z++) for (int x = p.X - span; x <= p.X + span; x++) p.Volume += p.ColumnDepth(x, z);
                    return p;
                }
            }
            return null;
        }

        /// <summary>Lakes that may reach into the box [x0, x1] x [z0, z1].</summary>
        public void LakesNear(int x0, int z0, int x1, int z1, List<OilLake> into)
        {
            into.Clear();
            int cell = Cell;   // a lake never leaves its own square
            for (int cz = Mathf.Max(0, z0) / cell; cz <= Mathf.Max(0, z1) / cell; cz++)
                for (int cx = Mathf.Max(0, x0) / cell; cx <= Mathf.Max(0, x1) / cell; cx++)
                {
                    var p = LakeInCell(cx, cz);
                    if (p != null && p.X + p.Reach >= x0 && p.X - p.Reach <= x1 && p.Z + p.Reach >= z0 && p.Z - p.Reach <= z1) into.Add(p);
                }
        }

        public void Stamp(Chunk c)
        {
            int x = c.X * Chunk.S, z = c.Z * Chunk.S;
            LakesNear(x, z, x + Chunk.S - 1, z + Chunk.S - 1, near);
            foreach (var p in near) gen.Lakes.StampLake(c, p);
        }
    }
}
