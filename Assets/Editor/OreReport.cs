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
    /// from the cave bonus, the total, and how many touch cave air (visible). Also prints every ore's veins
    /// (count, smallest, largest, average size, ore per chunk) over a 15 x 20 block of chunks next to the
    /// numbers from before the Dec 2026 vein rework, and compares ore in cave walls with ore in fresh stone.
    /// Last, the strip-mining ores (tin, cobaltine): vein sizes, blocks per chunk, blocks touching air (must be 0),
    /// depth, tin against before, and the cobaltine around the spawn of five seeds (the industrial drill needs 3).
    /// </summary>
    public static class OreReport
    {
        const int Seed = 12345, Samples = 100, BlockW = 15, BlockD = 20; // 100 scattered chunks + one 15 x 20 block (300 chunks) for vein sizes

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
            OreGenerator.Stats veinStats = null;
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

                // Vein sizes: a solid block of chunks; every vein lies inside one chunk, so each is counted whole.
                veinStats = new OreGenerator.Stats();
                OreGenerator.Counter = veinStats;
                for (int z = 0; z < BlockD; z++)
                    for (int x = 0; x < BlockW; x++)
                        gen.Fill(new Chunk(300 + x, 300 + z));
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
            sb.AppendLine(string.Format("ORE_REPORT (planned = veins x average size. {0} veins were skipped: no spot gave them their minimum size.)", stats.Skipped));

            // Veins per ore over the solid block of chunks, with the numbers from before the rework.
            sb.AppendLine("ORE_REPORT veins over " + BlockW * BlockD + " chunks (both passes):");
            sb.AppendLine("ORE_REPORT ore           limits   veins/chunk  smallest  largest  average  ore/chunk");
            int blockChunks = BlockW * BlockD;
            foreach (var t in Bases)
            {
                int lo = 0, hi = 0;
                foreach (var e in cfg.Ores) if (e != null && e.Ore == t) { lo = e.MinSize; hi = e.MaxSize; }
                veinStats.Sizes.TryGetValue(t, out var vs);
                var rich = BlockInfo.RichOf(t);
                double perChunk = (veinStats.Vein[(byte)t] + veinStats.Vein[(byte)rich] + veinStats.Cave[(byte)t] + veinStats.Cave[(byte)rich]) / blockChunks;
                bool ok = vs == null || hi == 0 || (vs.Min >= lo && vs.Max <= hi);
                sb.AppendLine(string.Format("ORE_REPORT {0,-12} {1,7} {2,11:F2} {3,9} {4,8} {5,8:F1} {6,10:F1}{7}", t, lo + "-" + hi,
                    vs != null ? vs.Count / (double)blockChunks : 0, vs != null ? vs.Min : 0, vs != null ? vs.Max : 0, vs != null ? vs.Average : 0, perChunk,
                    ok ? "" : "   WARNING: a vein is outside its limits"));
            }
            sb.AppendLine("ORE_REPORT before the Dec 2026 vein rework (1200 chunks, seeds 12345/-5/777; ore clusters as a player sees them):");
            sb.AppendLine("ORE_REPORT   CoalOre       4.19 veins/chunk, smallest 1, largest 49, average 10.8, 46.6 ore/chunk (old veins 32-48, plus 2-5 cave specks)");
            sb.AppendLine("ORE_REPORT   IronOre       5.12 veins/chunk, smallest 1, largest 52, average 10.1, 53.3 ore/chunk (old veins 32-48, plus 2-5 cave specks)");
            sb.AppendLine("ORE_REPORT   CopperOre     9.22 veins/chunk, smallest 1, largest 19, average  5.5, 51.0 ore/chunk (old veins 6-10, plus 2-5 cave specks)");
            sb.AppendLine("ORE_REPORT   TinOre        7.32 veins/chunk, smallest 1, largest 20, average  6.2, 46.0 ore/chunk (old veins 6-10, plus 2-5 cave specks)");
            sb.AppendLine("ORE_REPORT   CobaltineOre  0.13 veins/chunk, smallest 1, largest  3, average  2.0,  0.3 ore/chunk");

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
            StripReport(sb);
            return sb.ToString();
        }

        // Tin before the 19 Dec 2026 strip-mining change (432 chunks, seeds 12345/-5/777): 43.0 from veins + 5.4 cave bonus.
        const double TinBefore = 48.4;
        /// <summary>The industrial drill (Items/Recipes.cs) needs 3 cobaltine; one cobaltine ore block gives one.</summary>
        const int CobaltineForDrill = 3;

        /// <summary>
        /// Tin and cobaltine (strip mining only), over the 15 x 20 block of chunks: veins, smallest, largest, average,
        /// blocks per chunk, blocks touching air or liquid (must be 0), and the height range (for cobaltine: must stay in
        /// the lower half of the soft stone). Then cobaltine around the spawn of five seeds, per 4 x 4-chunk region.
        /// </summary>
        static void StripReport(StringBuilder sb)
        {
            var gen = new WorldGenerator(Seed);
            int S = Chunk.S, chunks = BlockW * BlockD;
            var stats = new OreGenerator.Stats();
            var ores = new[] { BlockType.TinOre, BlockType.CobaltineOre };
            var blocks = new long[2]; var touching = new long[2];
            int[] minY = { int.MaxValue, int.MaxValue }, maxY = { 0, 0 };
            float[] minShare = { 9f, 9f }, maxShare = { -9f, -9f };
            var perOre = new Dictionary<BlockType, double>();
            OreGenerator.Counter = stats;
            try
            {
                for (int bz = 0; bz < BlockD; bz++)
                    for (int bx = 0; bx < BlockW; bx++)
                    {
                        var c = new Chunk(300 + bx, 300 + bz);
                        gen.Fill(c);
                        for (int z = 0; z < S; z++)
                            for (int x = 0; x < S; x++)
                            {
                                OreGenerator.LayerBounds(c, StoneLayer.Soft, x, z, out int bottom, out int top);
                                for (int y = 2; y < Chunk.H - 2; y++)
                                {
                                    var b = (BlockType)c.Blocks[Chunk.Index(x, y, z)];
                                    if (!BlockInfo.IsOre(b)) continue;
                                    var k = BlockInfo.BaseOre(b);
                                    perOre[k] = (perOre.TryGetValue(k, out var v) ? v : 0) + 1;
                                    int i = System.Array.IndexOf(ores, k);
                                    if (i < 0) continue;
                                    blocks[i]++;
                                    if (Exposed(c, x, y, z) || Wet(c, x, y, z)) touching[i]++;
                                    minY[i] = Mathf.Min(minY[i], y); maxY[i] = Mathf.Max(maxY[i], y);
                                    float share = (y - bottom) / (float)Mathf.Max(1, top - bottom);
                                    minShare[i] = Mathf.Min(minShare[i], share); maxShare[i] = Mathf.Max(maxShare[i], share);
                                }
                            }
                    }
            }
            finally { OreGenerator.Counter = null; }

            sb.AppendLine("ORE_REPORT tin and cobaltine over " + chunks + " chunks (cobaltine is strip mining only: its touching-air must be 0; tin is in caves too):");
            sb.AppendLine("ORE_REPORT ore           veins/chunk  smallest  largest  average  blocks/chunk  touching-air  skipped  y-range   share of soft layer");
            for (int i = 0; i < 2; i++)
            {
                var t = ores[i];
                stats.Sizes.TryGetValue(t, out var vs);
                stats.SkippedBy.TryGetValue(t, out int skipped);
                sb.AppendLine(string.Format("ORE_REPORT {0,-12} {1,11:F2} {2,9} {3,8} {4,8:F2} {5,13:F1} {6,13} {7,8}  {8,-9} {9}", t,
                    vs != null ? vs.Count / (double)chunks : 0, vs != null ? vs.Min : 0, vs != null ? vs.Max : 0, vs != null ? vs.Average : 0,
                    blocks[i] / (double)chunks, touching[i], skipped, blocks[i] > 0 ? minY[i] + "-" + maxY[i] : "-",
                    blocks[i] > 0 ? minShare[i].ToString("F2") + "-" + maxShare[i].ToString("F2") + " (0 = bottom, 1 = top)" : "-"));
                bool strip = false;
                foreach (var e in OreSettings.Current.Ores) if (e != null && e.Ore == t && e.StripMineOnly) strip = true;
                if (strip && touching[i] > 0) sb.AppendLine("ORE_REPORT   WARNING: " + t + " is strip mining only but touches air or liquid");
            }
            if (maxShare[1] > 0.5f) sb.AppendLine("ORE_REPORT   WARNING: cobaltine above the lower half of the soft stone");
            double tin = blocks[0] / (double)chunks, cob = blocks[1] / (double)chunks;
            sb.AppendLine(string.Format("ORE_REPORT tin {0:F1} blocks per chunk, before the change {1:F1} ({2:+0.0;-0.0}%)", tin, TinBefore, (tin / TinBefore - 1) * 100));
            sb.AppendLine(string.Format("ORE_REPORT cobaltine {0:F1} blocks per chunk = {1:P0} of tin; guarantee pass added {2} blocks", cob, tin > 0 ? cob / tin : 0, stats.Guaranteed));
            var rarer = new List<string>(); var notRarer = new List<string>();
            foreach (var kv in perOre)
            {
                if (kv.Key == BlockType.CobaltineOre) continue;
                double n = kv.Value / chunks;
                (cob < n ? rarer : notRarer).Add(kv.Key + " " + n.ToString("F1"));
            }
            sb.AppendLine("ORE_REPORT cobaltine is rarer than: " + string.Join(", ", rarer) + (notRarer.Count > 0 ? "; not rarer than: " + string.Join(", ", notRarer) : ""));

            // Every world needs cobaltine for the drill: count it around the spawn of a few seeds, per 4 x 4-chunk region.
            foreach (int seed in new[] { 12345, -5, 777, 2024, 99 })
            {
                var g = new WorldGenerator(seed);
                g.FindSpawn(out int sx, out int sz);
                int scx = sx / S - 6, scz = sz / S - 6;
                var region = new long[9];
                long total = 0;
                for (int cz = 0; cz < 12; cz++)
                    for (int cx = 0; cx < 12; cx++)
                    {
                        var c = new Chunk(scx + cx, scz + cz);
                        g.Fill(c);
                        long n = 0;
                        foreach (byte b in c.Blocks) if (b == (byte)BlockType.CobaltineOre || b == (byte)BlockType.RichCobaltineOre) n++;
                        total += n;
                        region[cz / 4 * 3 + cx / 4] += n;
                    }
                long fewest = long.MaxValue;
                foreach (var r in region) fewest = System.Math.Min(fewest, r);
                sb.AppendLine(string.Format("ORE_REPORT seed {0,6}: {1} cobaltine blocks in the 12 x 12 chunks around spawn ({2}, {3}); fewest in one 4 x 4-chunk area {4} (the drill needs {5}){6}",
                    seed, total, sx, sz, fewest, CobaltineForDrill, fewest < CobaltineForDrill ? "   WARNING: too little" : ""));
            }
        }

        static bool Wet(Chunk c, int x, int y, int z)
        {
            int S = Chunk.S;
            bool W(int bx, int by, int bz) => bx >= 0 && bz >= 0 && bx < S && bz < S && BlockInfo.IsLiquid((BlockType)c.Blocks[Chunk.Index(bx, by, bz)]);
            return W(x + 1, y, z) || W(x - 1, y, z) || W(x, y + 1, z) || W(x, y - 1, z) || W(x, y, z + 1) || W(x, y, z - 1);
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
