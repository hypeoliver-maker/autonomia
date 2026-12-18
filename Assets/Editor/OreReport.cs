using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Autonomia.EditorTools
{
    /// <summary>
    /// Ore balance check. Menu: Autonomia > Ore report (100 chunks). Headless:
    /// Unity.exe -batchmode -quit -projectPath ... -executeMethod Autonomia.EditorTools.OreReport.Run
    /// Generates chunks with the current OreSettings and prints, per ore: blocks per chunk from the veins,
    /// from the cave bonus, the total, and how many touch cave air (visible). Also checks the spacing of
    /// the big veins and compares ore in cave walls with ore in fresh stone (what a branch miner digs).
    /// </summary>
    public static class OreReport
    {
        const int Seed = 12345, Samples = 100, Block = 10; // 100 scattered chunks + one 10 x 10 block for spacing

        [MenuItem("Autonomia/Ore report (100 chunks)")]
        public static void Menu()
        {
            string text = Build();
            Debug.Log(text);
            EditorUtility.DisplayDialog("Ore report", text, "OK");
        }

        public static void Run() => Debug.Log(Build());

        [MenuItem("Autonomia/Create ore settings asset")]
        public static void CreateAsset()
        {
            const string path = "Assets/Resources/OreSettings.asset";
            if (AssetDatabase.LoadAssetAtPath<OreSettings>(path) != null) { Debug.Log("ORE_REPORT " + path + " already exists"); return; }
            var s = OreSettings.CreateDefault();
            s.name = "OreSettings";
            AssetDatabase.CreateAsset(s, path);
            AssetDatabase.SaveAssets();
            OreSettings.Override(null);
            Debug.Log("ORE_REPORT created " + path);
        }

        static readonly BlockType[] Bases = { BlockType.CoalOre, BlockType.IronOre, BlockType.CopperOre, BlockType.TinOre, BlockType.CobaltineOre };

        public static string Build()
        {
            var cfg = OreSettings.Current;
            var gen = new WorldGenerator(Seed);
            Mining.Seed = Seed;
            int S = Chunk.S, H = Chunk.H;
            var stats = new OreGenerator.Stats();
            OreGenerator.Counter = stats;
            var visible = new double[256];
            double wallSoft = 0, wallSoftOre = 0, freshSoft = 0, freshSoftOre = 0;
            int caveChunks = 0; double caveChunkVisible = 0;
            try
            {
                uint r = 99;
                for (int n = 0; n < Samples; n++)
                {
                    r = r * 1664525u + 1013904223u; int cx = 60 + (int)(r >> 8) % 500;
                    r = r * 1664525u + 1013904223u; int cz = 60 + (int)(r >> 8) % 500;
                    var c = new Chunk(cx, cz);
                    gen.Fill(c);
                    double chunkVisible = 0, chunkAir = 0;
                    for (int y = 2; y < H - 2; y++)
                        for (int z = 0; z < S; z++)
                            for (int x = 0; x < S; x++)
                            {
                                int g = c.GroundAt(x, z);
                                if (y >= g - 4) continue;
                                var b = (BlockType)c.Blocks[Chunk.Index(x, y, z)];
                                if (b == BlockType.Air) { chunkAir++; continue; }
                                bool ore = BlockInfo.IsOre(b);
                                bool soft = b == BlockType.SoftStone || (ore && y >= c.SoftBottom[x + z * S]);
                                bool exposed = Exposed(c, x, y, z);
                                if (soft)
                                {
                                    if (exposed) { wallSoft++; if (ore) wallSoftOre++; }
                                    else { freshSoft++; if (ore) freshSoftOre++; }
                                }
                                if (ore && exposed) { visible[(byte)BlockInfo.BaseOre(b)]++; chunkVisible++; }
                            }
                    if (chunkAir > 200) { caveChunks++; caveChunkVisible += chunkVisible; }
                }

                // Spacing check: a solid block of chunks, so neighbouring big veins are all seen.
                var spacingStats = new OreGenerator.Stats();
                OreGenerator.Counter = spacingStats;
                for (int z = 0; z < Block; z++)
                    for (int x = 0; x < Block; x++)
                        gen.Fill(new Chunk(300 + x, 300 + z));
                stats.SpacedStarts.Clear();
                foreach (var kv in spacingStats.SpacedStarts) stats.SpacedStarts[kv.Key] = kv.Value;
            }
            finally { OreGenerator.Counter = null; }

            var sb = new StringBuilder();
            sb.AppendLine("ORE_REPORT settings: " + cfg.name + ", seed " + Seed + ", " + Samples + " chunks (16 x 16 columns)");
            sb.AppendLine("ORE_REPORT ore          planned  veins  +cave  =total  rich  visible-in-caves   (blocks per chunk)");
            double sumPlan = 0, sumVein = 0, sumCave = 0, sumVis = 0;
            foreach (var t in Bases)
            {
                double plan = 0;
                foreach (var e in cfg.Ores) if (e != null && e.Ore == t) plan += OreGenerator.Budget(e);
                var rich = BlockInfo.RichOf(t);
                double vein = (stats.Vein[(byte)t] + stats.Vein[(byte)rich]) / Samples;
                double cave = (stats.Cave[(byte)t] + stats.Cave[(byte)rich]) / Samples;
                double richN = (stats.Vein[(byte)rich] + stats.Cave[(byte)rich]) / Samples;
                double vis = visible[(byte)t] / Samples;
                sumPlan += plan; sumVein += vein; sumCave += cave; sumVis += vis;
                sb.AppendLine(string.Format("ORE_REPORT {0,-12} {1,7:F1} {2,6:F1} {3,6:F1} {4,7:F1} {5,5:F2} {6,8:F1}", t, plan, vein, cave, vein + cave, richN, vis));
            }
            sb.AppendLine(string.Format("ORE_REPORT {0,-12} {1,7:F1} {2,6:F1} {3,6:F1} {4,7:F1}       {5,8:F1}", "ALL", sumPlan, sumVein, sumCave, sumVein + sumCave, sumVis));
            int veins = stats.Veins + stats.CaveVeins;
            sb.AppendLine(string.Format("ORE_REPORT veins: {0} normal + {1} cave bonus; {2:P1} hold a rich block (setting {3:P0})",
                stats.Veins, stats.CaveVeins, veins > 0 ? (double)stats.RichVeins / veins : 0, cfg.RichChance));
            sb.AppendLine("ORE_REPORT (planned = tries x average size. Veins come out below plan where caves and layer borders cut them.)");

            foreach (var e in cfg.Ores)
            {
                if (e == null || e.MinSpacing <= 0) continue;
                float chance = OreGenerator.CellChance(e, cfg, out int cell);
                int min = int.MaxValue;
                if (stats.SpacedStarts.TryGetValue(e.Ore, out var starts))
                {
                    var list = new List<Vector3Int>(starts);
                    for (int i = 0; i < list.Count; i++)
                        for (int j = i + 1; j < list.Count; j++)
                            min = Mathf.Min(min, Mathf.RoundToInt(Vector3Int.Distance(list[i], list[j])));
                }
                sb.AppendLine(string.Format("ORE_REPORT spacing {0}: {1} big veins in {2}x{2} chunks, closest two {3} blocks apart (min {4}); cell {5}, chance per cell {6:F2}{7}",
                    e.Ore, starts?.Count ?? 0, Block, min == int.MaxValue ? "-" : min.ToString(), e.MinSpacing, cell, chance,
                    chance > 1f ? "  WARNING: budget can't be reached with this spacing and band" : ""));
            }

            double wallRate = wallSoft > 0 ? 1000.0 * wallSoftOre / wallSoft : 0, freshRate = freshSoft > 0 ? 1000.0 * freshSoftOre / freshSoft : 0;
            sb.AppendLine(string.Format("ORE_REPORT soft stone: {0:F1} ore per 1000 cave-wall blocks vs {1:F1} per 1000 blocks of fresh stone (branch mining) = {2:F2}x",
                wallRate, freshRate, freshRate > 0 ? wallRate / freshRate : 0));
            sb.AppendLine(string.Format("ORE_REPORT a chunk with caves shows {0:F1} ore blocks in its cave walls ({1} of {2} chunks have caves)",
                caveChunks > 0 ? caveChunkVisible / caveChunks : 0, caveChunks, Samples));

            // Ore per hour: the number Oliver tunes against (caving about 1.5-2x branch mining).
            Hourly(cfg, out double branch, out double caver);
            var noBonus = Object.Instantiate(cfg);
            noBonus.CaveWallChance = 0f;
            Hourly(noBonus, out double branch0, out double caver0);
            Object.DestroyImmediate(noBonus);
            sb.AppendLine(string.Format("ORE_REPORT per hour (iron pickaxe): branch mining {0:F0} ore, caving {1:F0} ore = {2:F2}x   (without the cave bonus: {3:F0} vs {4:F0} = {5:F2}x)",
                branch, caver, branch > 0 ? caver / branch : 0, branch0, caver0, branch0 > 0 ? caver0 / branch0 : 0));
            sb.AppendLine("ORE_REPORT   model: a branch miner digs 1x2 tunnels 4 apart through solid soft stone and mines every vein the tunnel touches or");
            sb.AppendLine("ORE_REPORT   shows; a caver walks the soft stone caves at " + CaveMetresPerSecond + " m of new cave per second (exploring, backtracking) and");
            sb.AppendLine("ORE_REPORT   mines every vein that shows in the walls. Both pay the real break time per block.");
            return sb.ToString();
        }

        const float CaveMetresPerSecond = 1.5f, CaveCrossSection = 20f; // soft stone tunnels are about 5 wide and 4 tall

        /// <summary>Ore blocks collected per hour by a branch miner and by a caver (see the model above).</summary>
        static void Hourly(OreSettings cfg, out double branchRate, out double caveRate)
        {
            OreSettings.Override(cfg);
            try
            {
                Mining.BreakTime(BlockType.SoftStone, (ushort)ItemId.IronPickaxe, out float stoneT, out _);
                Mining.BreakTime(BlockType.IronOre, (ushort)ItemId.IronPickaxe, out float oreT, out _);
                var gen = new WorldGenerator(Seed);
                int S = Chunk.S;
                double bOre = 0, bTime = 0, cOre = 0, cTime = 0;
                var taken = new HashSet<int>();
                uint r = 4242;
                for (int n = 0; n < 60; n++)
                {
                    r = r * 1664525u + 1013904223u; int cx = 60 + (int)(r >> 8) % 500;
                    r = r * 1664525u + 1013904223u; int cz = 60 + (int)(r >> 8) % 500;
                    var c = new Chunk(cx, cz);
                    gen.Fill(c);

                    // Branch mining: tunnels along x at z = 1, 5, 9, 13 and every 24 blocks of height.
                    taken.Clear();
                    for (int z = 1; z < S; z += 4)
                        for (int y = 340; y < 540; y += 24)
                        {
                            bool solid = true;
                            for (int x = 0; x < S && solid; x++)
                            {
                                if (y < c.SoftBottom[x + z * S] + 2 || y + 1 >= c.GroundAt(x, z) - 8) solid = false;
                                for (int dy = -1; dy <= 2 && solid; dy++)
                                    for (int dz = -1; dz <= 1 && solid; dz++)
                                        if (z + dz >= 0 && z + dz < S && c.Blocks[Chunk.Index(x, y + dy, z + dz)] == 0) solid = false;
                            }
                            if (!solid) continue;
                            for (int x = 0; x < S; x++)
                                for (int dy = 0; dy <= 1; dy++)
                                {
                                    if (!BlockInfo.IsOre((BlockType)c.Blocks[Chunk.Index(x, y + dy, z)])) bTime += stoneT;
                                    // the dug block and everything it shows (sides, floor, ceiling)
                                    bOre += TakeVein(c, x, y + dy, z, taken);
                                    bOre += TakeVein(c, x, y + dy, z - 1, taken) + TakeVein(c, x, y + dy, z + 1, taken);
                                    if (dy == 0) bOre += TakeVein(c, x, y - 1, z, taken);
                                    if (dy == 1) bOre += TakeVein(c, x, y + 2, z, taken);
                                }
                        }

                    // Caving: every ore block that touches soft stone cave air, and its whole vein.
                    double air = 0;
                    var cTaken = new HashSet<int>();
                    for (int y = 2; y < Chunk.H - 2; y++)
                        for (int z = 0; z < S; z++)
                            for (int x = 0; x < S; x++)
                            {
                                if (y >= c.GroundAt(x, z) - 4 || y < c.SoftBottom[x + z * S]) continue;
                                byte b = c.Blocks[Chunk.Index(x, y, z)];
                                if (b == 0) { air++; continue; }
                                if (BlockInfo.IsOre((BlockType)b) && Exposed(c, x, y, z)) cOre += TakeVein(c, x, y, z, cTaken);
                            }
                    cTime += air / CaveCrossSection / CaveMetresPerSecond;
                }
                bTime += bOre * oreT;
                cTime += cOre * oreT;
                branchRate = bTime > 0 ? bOre / bTime * 3600 : 0;
                caveRate = cTime > 0 ? cOre / cTime * 3600 : 0;
            }
            finally { OreSettings.Override(null); }
        }

        /// <summary>If (x, y, z) is ore not taken yet, takes its whole vein (connected ore of the same kind, inside this chunk).</summary>
        static int TakeVein(Chunk c, int x, int y, int z, HashSet<int> taken)
        {
            int S = Chunk.S;
            if (x < 0 || z < 0 || x >= S || z >= S || y < 1 || y >= Chunk.H - 1) return 0;
            var kind = BlockInfo.BaseOre((BlockType)c.Blocks[Chunk.Index(x, y, z)]);
            if (!BlockInfo.IsOre(kind) || taken.Contains(Chunk.Index(x, y, z))) return 0;
            int count = 0;
            var stack = new Stack<Vector3Int>();
            stack.Push(new Vector3Int(x, y, z));
            taken.Add(Chunk.Index(x, y, z));
            while (stack.Count > 0)
            {
                var p = stack.Pop();
                count++;
                for (int d = 0; d < 6; d++)
                {
                    var q = p + (d == 0 ? Vector3Int.right : d == 1 ? Vector3Int.left : d == 2 ? Vector3Int.up : d == 3 ? Vector3Int.down : d == 4 ? new Vector3Int(0, 0, 1) : new Vector3Int(0, 0, -1));
                    if (q.x < 0 || q.z < 0 || q.x >= S || q.z >= S || q.y < 1 || q.y >= Chunk.H - 1) continue;
                    int i = Chunk.Index(q.x, q.y, q.z);
                    if (taken.Contains(i) || BlockInfo.BaseOre((BlockType)c.Blocks[i]) != kind) continue;
                    taken.Add(i);
                    stack.Push(q);
                }
            }
            return count;
        }

        static bool Exposed(Chunk c, int x, int y, int z)
        {
            int S = Chunk.S;
            if (c.Blocks[Chunk.Index(x, y + 1, z)] == 0 || c.Blocks[Chunk.Index(x, y - 1, z)] == 0) return true;
            if (x + 1 < S && c.Blocks[Chunk.Index(x + 1, y, z)] == 0) return true;
            if (x > 0 && c.Blocks[Chunk.Index(x - 1, y, z)] == 0) return true;
            if (z + 1 < S && c.Blocks[Chunk.Index(x, y, z + 1)] == 0) return true;
            if (z > 0 && c.Blocks[Chunk.Index(x, y, z - 1)] == 0) return true;
            return false;
        }
    }
}
