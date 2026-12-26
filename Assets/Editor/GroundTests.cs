using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Autonomia.EditorTools
{
    /// <summary>
    /// The ground of 24 Dec 2026: flat stonelands with ore patches and lava lakes (numbers in World/BiomeSettings.cs), and that land somebody has seen
    /// keeps its old shape (World/GroundLayout.cs). The lakes under the ground are checked in Tier2Tests. Headless:
    /// Unity.exe -batchmode -quit -projectPath ... -executeMethod Autonomia.EditorTools.GroundTests.Run
    /// </summary>
    public static class GroundTests
    {
        const int S = Chunk.S;
        static StringBuilder sb;
        static bool ok;
        static void Check(bool cond, string msg) { sb.AppendLine((cond ? "GROUND PASS " : "GROUND FAIL ") + msg); if (!cond) ok = false; }

        public static void Run()
        {
            sb = new StringBuilder(); ok = true;
            try { foreach (int seed in new[] { 12345, 777, 4242 }) Map(seed); foreach (int seed in new[] { 12345, 777 }) Stone(seed); Old(12345); }
            catch (System.Exception ex) { ok = false; sb.AppendLine("GROUND FAIL exception: " + ex); }
            UnityEngine.Debug.Log(sb.ToString());
            UnityEngine.Debug.Log(ok ? "[Autonomia] GROUND CHECKS PASSED" : "[Autonomia] GROUND CHECKS FAILED");
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }

        static void Map(int seed)
        {
            string text = BiomeSurvey.Run(seed, out _, out _, false);
            foreach (var line in text.Split('\n')) if (line.StartsWith("BIOMES") && !line.Contains("text map")) sb.AppendLine(line.TrimEnd());
            Check(text.Contains("ALL CHECKS PASSED"), "the biome map of seed " + seed + " keeps its rules: stonelands are the rarest, so rarer than mountains");
        }

        static void Stone(int seed)
        {
            var gen = new WorldGenerator(seed);
            var rng = new System.Random(5);
            var loaded = new Dictionary<(int, int), Chunk>();
            Chunk Get(int cx, int cz) { if (!loaded.TryGetValue((cx, cz), out var c)) { c = new Chunk(cx, cz); gen.Fill(c); loaded[(cx, cz)] = c; } return c; }
            BlockType At(int x, int y, int z) => (BlockType)Get(x / S, z / S).Blocks[Chunk.Index(x % S, y, z % S)];
            int chunks = 0, wrong = 0, ore = 0, low = int.MaxValue, high = 0; var wrongs = new Dictionary<BlockType, int>(); var ores = new Dictionary<BlockType, int>();
            for (int tries = 0; tries < 200000 && chunks < 150; tries++)
            {
                int cx = rng.Next(10, WorldSettings.ChunksPerSide - 10), cz = rng.Next(10, WorldSettings.ChunksPerSide - 10);
                bool all = true;
                for (int k = 0; k < 9; k++) all &= gen.Biomes.Mix(cx * S + k % 3 * 9, cz * S + k / 3 * 9).Bare;
                if (!all) continue;
                chunks++;
                var c = Get(cx, cz);
                for (int x = 0; x < S; x++)
                    for (int z = 0; z < S; z++)
                    {
                        var col = gen.Sample(cx * S + x, cz * S + z);
                        low = Mathf.Min(low, col.Ground); high = Mathf.Max(high, col.Ground);
                        if (gen.Caves.NearEntranceMouth(cx * S + x, cz * S + z, 2)) continue;
                        for (int y = col.Ground - 3; y < col.Ground + 30; y++)
                        {
                            var b = (BlockType)c.Blocks[Chunk.Index(x, y, z)];
                            if (BlockInfo.IsOre(b)) { ore++; ores[b] = ores.TryGetValue(b, out int n) ? n + 1 : 1; }
                            else if (b != BlockType.Air && b != BlockType.SoftStone && b != BlockType.Lava && b != BlockType.IronPebble)
                            { wrong++; wrongs[b] = wrongs.TryGetValue(b, out int n) ? n + 1 : 1; }
                        }
                    }
            }
            string List(Dictionary<BlockType, int> d) { var s = ""; foreach (var p in d) s += p.Key + " " + p.Value + "  "; return s; }
            sb.AppendLine($"GROUND seed {seed}: {chunks} stonelands chunks, ground {low} to {high}, {ore / (float)Mathf.Max(1, chunks):F1} ore blocks a chunk at the surface: {List(ores)}");
            Check(chunks == 150 && wrong == 0, "nothing but stone, ore and lava on the stonelands: no grass, dirt, sand, wood or water " + List(wrongs));
            Check(ores.ContainsKey(BlockType.CopperOre) && ores.ContainsKey(BlockType.TinOre) && ores.ContainsKey(BlockType.CoalOre) && ores.ContainsKey(BlockType.IronOre), "copper, tin, coal and iron show at the surface");

            // Lava lakes: how many, and that no lava can run out.
            int cell = BiomeSettings.LavaLakeCell, lakes = 0, squares = 0, leaks = 0, lava = 0, looked = 0;
            for (int cx = 1; cx < WorldSettings.SizeBlocks / cell - 1; cx++)
                for (int cz = 1; cz < WorldSettings.SizeBlocks / cell - 1; cz++)
                {
                    if (!gen.Biomes.Mix(cx * cell + cell / 2, cz * cell + cell / 2).Bare) continue;
                    squares++;
                    bool here = false;
                    for (int x = cx * cell; x < (cx + 1) * cell; x += 3) for (int z = cz * cell; z < (cz + 1) * cell; z += 3) here |= gen.Sample(x, z).Lava > 0;
                    if (!here) continue;
                    lakes++;
                    if (looked++ >= 12) continue;
                    for (int x = cx * cell; x < (cx + 1) * cell; x++)
                        for (int z = cz * cell; z < (cz + 1) * cell; z++)
                        {
                            var col = gen.Sample(x, z);
                            if (col.Lava == 0) continue;
                            for (int y = col.Ground + 1; y <= col.Lava; y++)
                            {
                                lava++;
                                bool Out(BlockType b) => b != BlockType.Lava && !BlockInfo.IsSolid(b);
                                if (At(x, y, z) != BlockType.Lava || Out(At(x + 1, y, z)) || Out(At(x - 1, y, z)) || Out(At(x, y, z + 1)) || Out(At(x, y, z - 1)) || Out(At(x, y - 1, z))) leaks++;
                            }
                        }
                }
            Check(lakes * 5 >= squares && leaks == 0, $"{lakes} lava lakes in {squares} squares of {cell} blocks of stonelands; {lava} blocks of lava looked at, {leaks} could run out");
        }

        static uint Hash(Chunk c)
        {
            uint h = 2166136261;
            foreach (byte b in c.Blocks) h = (h ^ (b == (byte)BlockType.TitaniumOre || b == (byte)BlockType.DiamondOre ? (byte)BlockType.HardStone : b)) * 16777619;   // tier 3 ores came to every hard stone, seen or not
            return h;
        }

        /// <summary>A world seen for 40 chunks round its middle: the same blocks there as if the new ground did not exist, and new ground beyond.</summary>
        static void Old(int seed)
        {
            var save = new SaveData { seed = seed, hasPlayer = true, x = 5000, y = 560, z = 5000 };
            var mixed = new WorldGenerator(seed, save);
            Check(save.groundLayout != null && save.groundLayout.StartsWith("0+1:"), "an old world remembers what had been seen");
            var never = new WorldGenerator(seed, new SaveData { seed = seed, groundLayout = "none", treeLayout = "none" });
            var fresh = new WorldGenerator(seed, new SaveData { seed = seed, groundLayout = GroundLayout.Current });
            int mid = WorldSettings.ChunksPerSide / 2, changed = 0, news = 0, looked = 0; uint all = 0;
            for (int x = -40; x <= 40; x += 4)
                for (int z = -40; z <= 40; z += 4)
                {
                    Chunk a = new Chunk(mid + x, mid + z), b = new Chunk(mid + x, mid + z), c = new Chunk(mid + x, mid + z);
                    mixed.Fill(a); never.Fill(b); fresh.Fill(c);
                    looked++;
                    if (Hash(a) != Hash(b)) changed++;
                    if (Hash(b) != Hash(c)) news++;
                    all = all * 31 + Hash(b);
                }
            Check(changed == 0, $"nothing changed in {looked} chunks somebody had seen ({news} of them would be different in a new world)");
            Check(news > 0, "a new world does have the new ground there");
            int stone = 0, old = 0;
            for (int x = 10; x < 10000; x += 40) for (int z = 10; z < 10000; z += 40) { if (mixed.Biomes.Mix(x, z).Bare) stone++; if (never.Biomes.Mix(x, z).Bare) old++; }
            Check(stone > 0 && old == 0, $"the unseen land of an old world gets the new stonelands ({stone / 625f:F1}% of the world)");
            sb.AppendLine("GROUND old ground " + all.ToString("x8"));
            var t = Stopwatch.StartNew();
            for (int i = 0; i < 100; i++) never.Fill(new Chunk(100 + i, 300)); long was = t.ElapsedMilliseconds; t.Restart();
            for (int i = 0; i < 100; i++) fresh.Fill(new Chunk(100 + i, 300));
            sb.AppendLine($"GROUND 100 chunks: old ground {was} ms, new ground {t.ElapsedMilliseconds} ms");
        }

        /// <summary>The same number as "old ground" above, for a copy of the game from before (put this file in it to compare).</summary>
        public static void OldHash()
        {
            var save = new SaveData { seed = 12345 };
            typeof(SaveData).GetField("groundLayout")?.SetValue(save, "none"); typeof(SaveData).GetField("treeLayout")?.SetValue(save, "none");
            var gen = new WorldGenerator(12345, save);
            int mid = WorldSettings.ChunksPerSide / 2; uint all = 0;
            for (int x = -40; x <= 40; x += 4)
                for (int z = -40; z <= 40; z += 4) { var b = new Chunk(mid + x, mid + z); gen.Fill(b); all = all * 31 + Hash(b); }
            UnityEngine.Debug.Log("GROUND old ground " + all.ToString("x8"));
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }
    }
}
