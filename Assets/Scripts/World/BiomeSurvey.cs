using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The biome check (menu Autonomia > Biome map): the biome map of a whole world as a picture and a text grid, the
    /// share of the world each biome covers, how big its patches are, and checks that
    ///  - every biome appears and the order runs snow, spruce, middle biomes, desert from north to south,
    ///  - the stonelands are the rarest biome,
    ///  - rubber trees grow in every biome as before (the same groves everywhere, oak and spruce forests included),
    ///  - the tier 0 things (wood, flint, clay, iron pebbles, rubber trees) are on the surface near the start.
    /// No Unity editor needed: it only generates the world.
    /// </summary>
    public static class BiomeSurvey
    {
        public const int MapStep = 20;   // one picture pixel = 20 x 20 blocks (a 500 x 500 picture)
        const int PerBiome = 250;        // real chunks made deep inside each biome for the rubber tree and surface checks
        static readonly string Letters = "POSNDTHM";   // Plains, Oak forest, Spruce forest, sNow, Desert, sTonelands, Hills, Mountains

        public static string Run(int seed, out Color32[] picture, out int side, bool full = true)
        {
            var gen = new WorldGenerator(seed);
            int n = WorldSettings.SizeBlocks / MapStep;
            side = n;
            picture = new Color32[n * n];
            var grid = new Biome[n * n];
            int kinds = System.Enum.GetValues(typeof(Biome)).Length;
            var count = new long[kinds];
            var sumZ = new double[kinds];
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    int x = i * MapStep + MapStep / 2, z = j * MapStep + MapStep / 2;
                    var b = gen.Biomes.At(x, z);
                    grid[j * n + i] = b;
                    count[(int)b]++;
                    sumZ[(int)b] += z;
                    picture[j * n + i] = BiomeSettings.MapColour[(int)b];
                }
            foreach (var v in gen.Biomes.Volcanoes)
                for (int dz = -v.Radius; dz <= v.Radius; dz += MapStep / 2)
                    for (int dx = -v.Radius; dx <= v.Radius; dx += MapStep / 2)
                    {
                        if (dx * dx + dz * dz > v.Radius * v.Radius) continue;
                        int i = (v.X + dx) / MapStep, j = (v.Z + dz) / MapStep;
                        if (i >= 0 && j >= 0 && i < n && j < n) picture[j * n + i] = dx * dx + dz * dz < v.Radius * v.Radius / 9 ? new Color32(200, 60, 20, 255) : new Color32(45, 42, 48, 255);
                    }

            var sb = new StringBuilder();
            sb.AppendLine("BIOMES seed " + seed + ": world " + WorldSettings.SizeBlocks + " x " + WorldSettings.SizeBlocks + " blocks, north (+z) at the top. Cell size " + BiomeSettings.CellSize);
            sb.AppendLine("BIOMES text map, one letter = 200 x 200 blocks: P plains, O oak forest, S spruce forest, N snow, D desert, T stonelands, H hills, M mountains, V volcano");
            int t = 200 / MapStep;
            for (int j = n - t / 2; j >= 0; j -= t)
            {
                var line = new StringBuilder("  ");
                for (int i = t / 2; i < n; i += t)
                {
                    int x = i * MapStep, z = j * MapStep;
                    bool volcano = false;
                    foreach (var v in gen.Biomes.Volcanoes) if ((v.X - x) * (v.X - x) + (v.Z - z) * (v.Z - z) < (v.Radius + 60) * (v.Radius + 60)) volcano = true;
                    line.Append(volcano ? 'V' : Letters[(int)grid[j * n + i]]);
                }
                sb.AppendLine(line.ToString());
            }

            // Shares, patch sizes and where each biome sits north to south.
            Patches(grid, n, kinds, out var patches, out var largest);
            sb.AppendLine("BIOMES biome           share   patches  average patch  largest patch  middle (share of the way north)");
            double total = (double)n * n;
            var share = new double[kinds];
            var north = new double[kinds];
            for (int b = 0; b < kinds; b++)
            {
                share[b] = count[b] / total;
                north[b] = count[b] > 0 ? sumZ[b] / count[b] / WorldSettings.SizeBlocks : -1;
                double avgArea = patches[b] > 0 ? count[b] * (double)MapStep * MapStep / patches[b] : 0;
                sb.AppendLine(string.Format("BIOMES {0,-14} {1,6:P1} {2,9} {3,10:F0} m {4,11:F0} m  {5:F2}", (Biome)b, share[b], patches[b],
                    System.Math.Sqrt(avgArea), System.Math.Sqrt(largest[b] * (double)MapStep * MapStep), north[b]));
            }
            sb.AppendLine("BIOMES (a patch's size is the side of a square with its area; " + gen.Biomes.Volcanoes.Count + " volcanoes in the snow)");

            var fails = new List<string>();
            for (int b = 0; b < kinds; b++) if (count[b] == 0) fails.Add((Biome)b + " does not appear");
            double middleMin = double.MaxValue, middleMax = double.MinValue;
            foreach (var b in new[] { Biome.Plains, Biome.OakForest, Biome.Stonelands, Biome.Hills, Biome.Mountains })
            { middleMin = System.Math.Min(middleMin, north[(int)b]); middleMax = System.Math.Max(middleMax, north[(int)b]); }
            if (!(north[(int)Biome.Snow] > north[(int)Biome.SpruceForest] && north[(int)Biome.SpruceForest] > middleMax && middleMin > north[(int)Biome.Desert]))
                fails.Add("north-south order is not snow > spruce > middle biomes > desert");
            for (int b = 0; b < kinds; b++)
                if (b != (int)Biome.Stonelands && share[b] <= share[(int)Biome.Stonelands]) fails.Add("stonelands are not the rarest (" + (Biome)b + " is rarer)");
            for (int b = 0; b < kinds; b++)
                if (b != (int)Biome.Stonelands && patches[b] > 0 && count[b] / (double)patches[b] <= count[(int)Biome.Stonelands] / (double)System.Math.Max(1, patches[(int)Biome.Stonelands]))
                    fails.Add("stonelands patches are not the smallest (" + (Biome)b + " is smaller)");

            if (full) Ground(gen, sb, fails);

            sb.AppendLine(fails.Count == 0 ? "BIOMES ALL CHECKS PASSED" : "BIOMES FAILED: " + string.Join("; ", fails));
            return sb.ToString();
        }

        static void Patches(Biome[] grid, int n, int kinds, out int[] patches, out long[] largest)
        {
            patches = new int[kinds];
            largest = new long[kinds];
            var seen = new bool[grid.Length];
            var stack = new Stack<int>();
            for (int s = 0; s < grid.Length; s++)
            {
                if (seen[s]) continue;
                var b = grid[s];
                long size = 0;
                seen[s] = true; stack.Push(s);
                while (stack.Count > 0)
                {
                    int p = stack.Pop(); size++;
                    int i = p % n, j = p / n;
                    void Try(int q) { if (!seen[q] && grid[q] == b) { seen[q] = true; stack.Push(q); } }
                    if (i > 0) Try(p - 1); if (i < n - 1) Try(p + 1); if (j > 0) Try(p - n); if (j < n - 1) Try(p + n);
                }
                patches[(int)b]++;
                if (size > largest[(int)b]) largest[(int)b] = size;
            }
        }

        /// <summary>Real chunks: rubber trees per biome (same groves everywhere), and tier 0 things near the start.</summary>
        static void Ground(WorldGenerator gen, StringBuilder sb, List<string> fails)
        {
            int S = Chunk.S, kinds = System.Enum.GetValues(typeof(Biome)).Length;
            // Rubber trees: PerBiome chunks deep inside each biome, picked across the world.
            var rubber = new long[kinds]; var chunksIn = new int[kinds]; var surfaceOk = new int[kinds];
            uint r = 12345;
            int tries = 0;
            while (tries++ < 200000)
            {
                bool done = true;
                for (int b = 0; b < kinds; b++) if (chunksIn[b] < PerBiome) done = false;
                if (done) break;
                r = r * 1664525u + 1013904223u; int cx = 5 + (int)((r >> 8) % (uint)(WorldSettings.ChunksPerSide - 10));
                r = r * 1664525u + 1013904223u; int cz = 5 + (int)((r >> 8) % (uint)(WorldSettings.ChunksPerSide - 10));
                var mix = gen.Biomes.Mix(cx * S + S / 2, cz * S + S / 2);
                int k = (int)mix.Main;
                if (chunksIn[k] >= PerBiome || mix.Edge < 0.9f) continue;
                var c = new Chunk(cx, cz);
                gen.Fill(c);
                chunksIn[k]++;
                bool ok = true;
                for (int i = 0; i < c.Blocks.Length; i++) if (c.Blocks[i] == (byte)BlockType.RubberLog) rubber[k]++;
                // The surface is the biome's own (no grass in the stonelands or the desert, no sand or dirt in the stonelands).
                for (int z = 0; z < S; z++)
                    for (int x = 0; x < S; x++)
                    {
                        var top = (BlockType)c.Blocks[Chunk.Index(x, c.GroundAt(x, z), z)];
                        if (mix.Main == Biome.Stonelands && (top == BlockType.Grass || top == BlockType.Dirt || top == BlockType.Sand)) ok = false;
                        if (mix.Main == Biome.Desert && top == BlockType.Grass) ok = false;
                        if (mix.Main == Biome.Stonelands)
                            for (int y = c.GroundAt(x, z) - 3; y < Chunk.H - 1; y++)
                            {
                                var bt = (BlockType)c.Blocks[Chunk.Index(x, y, z)];
                                if (bt == BlockType.Log || bt == BlockType.RubberLog || BlockInfo.IsLeaves(bt)) { ok = false; break; }
                                // tin and cobaltine never on show: none may touch the air
                                if ((BlockInfo.BaseOre(bt) == BlockType.TinOre || BlockInfo.BaseOre(bt) == BlockType.CobaltineOre) && BlockInfo.IsOre(bt)
                                    && (c.Blocks[Chunk.Index(x, y + 1, z)] == 0 || c.Blocks[Chunk.Index(x, y - 1, z)] == 0)) { ok = false; break; }
                            }
                    }
                if (ok) surfaceOk[k]++;
            }
            sb.AppendLine("BIOMES rubber tree wood per 100 chunks deep inside each biome (one grove logic everywhere: about the same in all but the stonelands):");
            var line = new StringBuilder("BIOMES  ");
            for (int b = 0; b < kinds; b++) line.Append((Biome)b + " " + (chunksIn[b] > 0 ? rubber[b] * 100.0 / chunksIn[b] : 0).ToString("F0") + "   ");
            sb.AppendLine(line.ToString());
            if (rubber[(int)Biome.OakForest] == 0 || rubber[(int)Biome.SpruceForest] == 0) fails.Add("no rubber trees in the forests");
            foreach (var b in new[] { Biome.Plains, Biome.Snow, Biome.Desert }) if (rubber[(int)b] == 0) fails.Add("no rubber trees in " + b + " any more");
            for (int b = 0; b < kinds; b++) if (chunksIn[b] > 0 && surfaceOk[b] < chunksIn[b]) fails.Add((Biome)b + ": wrong surface blocks in " + (chunksIn[b] - surfaceOk[b]) + " chunks");

            // Tier 0 near the start: the nearest log, rubber log, flint, iron pebble and clay, within 300 blocks.
            gen.FindSpawn(out int sx, out int sz);
            var spawnBiome = gen.Sample(sx, sz).Biome;
            sb.AppendLine("BIOMES start at " + sx + " " + sz + " in " + spawnBiome);
            if (spawnBiome != BiomeSettings.SpawnBiome) fails.Add("the start is not in the " + BiomeSettings.SpawnBiome);
            var want = new[] { BlockType.Log, BlockType.RubberLog, BlockType.FlintPebble, BlockType.IronPebble, BlockType.Clay };
            var nearest = new float[want.Length];
            for (int i = 0; i < want.Length; i++) nearest[i] = float.MaxValue;
            int reach = 300 / S, scx = sx / S, scz = sz / S;
            for (int cz = scz - reach; cz <= scz + reach; cz++)
                for (int cx = scx - reach; cx <= scx + reach; cx++)
                {
                    var c = new Chunk(cx, cz);
                    gen.Fill(c);
                    for (int z = 0; z < S; z++)
                        for (int x = 0; x < S; x++)
                        {
                            int g = c.GroundAt(x, z);
                            for (int y = g - 1; y <= g + 2 && y < Chunk.H; y++)
                            {
                                var bt = (BlockType)c.Blocks[Chunk.Index(x, y, z)];
                                int w = System.Array.IndexOf(want, bt);
                                if (w < 0) continue;
                                float dx = cx * S + x - sx, dz = cz * S + z - sz, d = Mathf.Sqrt(dx * dx + dz * dz);
                                if (d < nearest[w]) nearest[w] = d;
                            }
                        }
                }
            line = new StringBuilder("BIOMES nearest to the start: ");
            for (int i = 0; i < want.Length; i++)
            {
                line.Append(want[i] + " " + (nearest[i] < float.MaxValue ? Mathf.RoundToInt(nearest[i]) + " blocks" : "none within 300") + "   ");
                if (nearest[i] == float.MaxValue) fails.Add(want[i] + " not within 300 blocks of the start");
            }
            sb.AppendLine(line.ToString());
        }
    }
}
