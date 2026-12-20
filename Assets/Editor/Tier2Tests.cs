using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Autonomia.EditorTools
{
    /// <summary>
    /// Tier 2 checks (Oliver, 19 Dec 2026). Menu: Autonomia > Tier 2 report. Headless:
    /// Unity.exe -batchmode -quit -nographics -projectPath ... -executeMethod Autonomia.EditorTools.Tier2Tests.Run
    ///
    /// Ores: over a solid block of chunks, for every ore of tier 1 (soft stone) and tier 2 (regular stone): vein count,
    /// smallest, largest and average vein, and blocks per chunk; the tier totals (tier 2 must be higher); cobaltine never in
    /// tier 2, zinc and nickel never in tier 1, bauxite and sapphire next to lava, gold at most 4 a vein, ruby in the whole
    /// soft stone and rarer than iron, coal, copper and tin. Then the tier 1 tool nerf in regular stone, the oil lake
    /// (rarity, size, sealed in), the recipes, and a working pump, refinery and beacon in a small test world.
    /// Every line starts with TIER2; failures with TIER2 FAIL. Exit code 1 if anything failed.
    /// </summary>
    public static class Tier2Tests
    {
        const int Seed = 12345, BlockW = 20, BlockD = 30, Ox = 300, Oz = 300;   // 600 chunks

        static readonly BlockType[] Tier1 = { BlockType.CoalOre, BlockType.IronOre, BlockType.CopperOre, BlockType.TinOre, BlockType.RubyOre, BlockType.CobaltineOre };
        static readonly BlockType[] Tier2 = { BlockType.CoalOreT2, BlockType.IronOreT2, BlockType.CopperOreT2, BlockType.TinOreT2, BlockType.RubyOreT2,
                                              BlockType.ZincOre, BlockType.NickelOre, BlockType.BauxiteOre, BlockType.GoldOre, BlockType.SapphireOre };

        static StringBuilder sb;
        static bool ok;

        static void Line(string s) => sb.AppendLine("TIER2 " + s);
        static void Check(bool cond, string msg)
        {
            sb.AppendLine((cond ? "TIER2 PASS " : "TIER2 FAIL ") + msg);
            if (!cond) ok = false;
        }

        [MenuItem("Autonomia/Tier 2 report (ores, oil lake, pump)")]
        public static void Menu()
        {
            string text = Build();
            Debug.Log(text);
            EditorUtility.DisplayDialog("Tier 2 report", text.Length > 3000 ? text.Substring(0, 3000) + "\n..." : text, "OK");
        }

        public static void Run()
        {
            string text;
            try { text = Build(); }
            catch (System.Exception ex) { text = "TIER2 FAIL exception: " + ex; ok = false; }
            Debug.Log(text);
            Debug.Log(ok ? "[Autonomia] TIER2 CHECKS PASSED" : "[Autonomia] TIER2 CHECKS FAILED");
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }

        public static string Build()
        {
            sb = new StringBuilder();
            ok = true;
            OreChecks();
            MiningChecks();
            LakeChecks();
            RecipeChecks();
            MachineChecks();
            return sb.ToString();
        }

        // ---- ores ------------------------------------------------------------------------------------

        static void OreChecks()
        {
            var cfg = OreSettings.Current;
            var gen = new WorldGenerator(Seed);
            Mining.Seed = Seed;
            int S = Chunk.S, chunks = BlockW * BlockD;
            var stats = new OreGenerator.Stats();
            var blocks = new Dictionary<BlockType, long>[3];
            for (int i = 0; i < 3; i++) blocks[i] = new Dictionary<BlockType, long>();
            float rubyLo = 9f, rubyHi = -9f;
            OreGenerator.Counter = stats;
            try
            {
                for (int bz = 0; bz < BlockD; bz++)
                    for (int bx = 0; bx < BlockW; bx++)
                    {
                        var c = new Chunk(Ox + bx, Oz + bz);
                        gen.Fill(c);
                        for (int z = 0; z < S; z++)
                            for (int x = 0; x < S; x++)
                            {
                                int col = x + z * S, soft = c.SoftBottom[col], hard = c.HardTop[col];
                                for (int y = 1; y < Chunk.H - 1; y++)
                                {
                                    var b = (BlockType)c.Blocks[Chunk.Index(x, y, z)];
                                    if (!BlockInfo.IsOre(b)) continue;
                                    b = BlockInfo.BaseOre(b);
                                    int layer = y >= soft ? 0 : y >= hard ? 1 : 2;
                                    blocks[layer][b] = (blocks[layer].TryGetValue(b, out long n) ? n : 0) + 1;
                                    if (b == BlockType.RubyOre && layer == 0)
                                    {
                                        OreGenerator.LayerBounds(c, StoneLayer.Soft, x, z, out int bottom, out int top);
                                        float share = (y - bottom) / (float)Mathf.Max(1, top - bottom);
                                        rubyLo = Mathf.Min(rubyLo, share); rubyHi = Mathf.Max(rubyHi, share);
                                    }
                                }
                            }
                    }
            }
            finally { OreGenerator.Counter = null; }

            Line($"ores over {chunks} chunks (seed {Seed}, chunks {Ox}-{Ox + BlockW - 1} x {Oz}-{Oz + BlockD - 1}), veins of both passes (normal veins and the cave bonus):");
            double t1 = Table("tier 1 (soft stone)", Tier1, 0, cfg, stats, blocks, chunks);
            double t2 = Table("tier 2 (regular stone)", Tier2, 1, cfg, stats, blocks, chunks);
            Line($"TOTAL tier 1 {t1:F1} ore blocks per chunk, tier 2 {t2:F1} ore blocks per chunk ({(t1 > 0 ? t2 / t1 : 0):P0} of tier 1)");
            Check(t2 > t1, $"tier 2 holds more ore blocks per chunk than tier 1 ({t2:F1} > {t1:F1})");

            // Share of tier 1 rates, per ore.
            Line("tier 2 rate as a share of tier 1 (setting / real):");
            var shareOff = new List<string>();
            var shareOver = new List<string>();
            foreach (var e in cfg.Ores)
            {
                if (e == null || e.RateOf == BlockType.Air) continue;
                double mine = Per(blocks[1], e.Ore, chunks), src = Per(blocks[0], e.RateOf, chunks);
                double real = src > 0 ? mine / src : 0, want = cfg.Tier2Share(e.Ore);
                Line(string.Format("  {0,-12} {1,4:P0} of tier 1 {2,-10} -> {3,5:F1} vs {4,5:F1} blocks per chunk = {5,4:P0}",
                    e.Ore, want, e.RateOf, mine, src, real));
                if (want > 0 && Mathf.Abs((float)(real / want) - 1f) > 0.25f) shareOff.Add($"{e.Ore} {real:P0} (setting {want:P0})");
                if (want < 1 && real >= 1) shareOver.Add($"{e.Ore} {real:P0}");
            }
            Check(shareOff.Count == 0, "every tier 2 ore's real rate is within 25% of its Tier 2 rates setting" + (shareOff.Count > 0 ? ": " + string.Join(", ", shareOff) : ""));
            Check(shareOver.Count == 0, "each tier 1 ore spawns less often in tier 2 than in tier 1" + (shareOver.Count > 0 ? ": " + string.Join(", ", shareOver) : ""));

            Check(Per(blocks[1], BlockType.CobaltineOre, chunks) == 0 && Per(blocks[2], BlockType.CobaltineOre, chunks) == 0,
                "cobaltine never spawns in tier 2 (" + Count(blocks[1], BlockType.CobaltineOre) + " blocks in regular stone)");
            Check(Count(blocks[0], BlockType.ZincOre) == 0 && Count(blocks[0], BlockType.NickelOre) == 0,
                $"zinc and nickel never spawn in tier 1 ({Count(blocks[0], BlockType.ZincOre)} zinc, {Count(blocks[0], BlockType.NickelOre)} nickel blocks in soft stone)");
            bool noMix = true;
            foreach (var t in Tier2) if (Count(blocks[0], t) > 0) noMix = false;
            foreach (var t in Tier1) if (Count(blocks[1], t) > 0) noMix = false;
            Check(noMix, "tier 1 ore blocks only in soft stone, tier 2 ore blocks only in regular stone");
            Check(Count(blocks[0], BlockType.RubyOre) > 0, $"ruby spawns in tier 1 ({Per(blocks[0], BlockType.RubyOre, chunks):F2} blocks per chunk)");
            Check(rubyLo < 0.15f && rubyHi > 0.85f, $"ruby is found through the whole soft stone layer (from {rubyLo:F2} to {rubyHi:F2} of the layer, 0 = bottom, 1 = top)");
            double ruby = Per(blocks[0], BlockType.RubyOre, chunks);
            bool rarer = true;
            foreach (var t in new[] { BlockType.IronOre, BlockType.CoalOre, BlockType.CopperOre, BlockType.TinOre })
                if (Per(blocks[0], t, chunks) <= ruby) rarer = false;
            Check(rarer, "tier 1 ruby is rarer than iron, coal, copper and tin");
            foreach (var e in cfg.Ores)
                if (e != null && e.Ore == BlockType.RubyOre) Check(!e.StripMineOnly, "tier 1 ruby is not strip mining only");

            stats.Sizes.TryGetValue(BlockType.GoldOre, out var gold);
            Check(gold != null && gold.Count > 0 && gold.Max <= 4, $"gold never has more than 4 per vein (largest {(gold != null ? gold.Max : 0)} in {(gold != null ? gold.Count : 0)} veins)");
            Lava(stats, BlockType.SapphireOre, 1.0, "sapphire spawns in the wall next to lava");
            Lava(stats, BlockType.BauxiteOre, 0.8, "bauxite spawns (almost only) next to lava");
            Line($"lava ore veins not placed because their chunk had no lava: {stats.NoLava}");
        }

        static void Lava(OreGenerator.Stats stats, BlockType ore, double need, string what)
        {
            stats.Sizes.TryGetValue(ore, out var vs);
            stats.LavaVeins.TryGetValue(ore, out int lava);
            int n = vs != null ? vs.Count : 0;
            double share = n > 0 ? lava / (double)n : 0;
            Check(n > 0 && share >= need - 1e-9, $"{what}: {lava} of {n} veins touch lava ({share:P0}, needs {need:P0})");
        }

        static long Count(Dictionary<BlockType, long> d, BlockType t) => d.TryGetValue(t, out long n) ? n : 0;
        static double Per(Dictionary<BlockType, long> d, BlockType t, int chunks) => Count(d, t) / (double)chunks;

        static double Table(string title, BlockType[] ores, int layer, OreSettings cfg, OreGenerator.Stats stats, Dictionary<BlockType, long>[] blocks, int chunks)
        {
            Line(title + ":");
            Line("  ore           limits  veins  veins/chunk  smallest  largest  average  blocks/chunk");
            double total = 0;
            foreach (var t in ores)
            {
                int lo = 0, hi = 0;
                foreach (var e in cfg.Ores) if (e != null && e.Ore == t) { lo = e.MinSize; hi = e.MaxSize; }
                stats.Sizes.TryGetValue(t, out var vs);
                double per = Per(blocks[layer], t, chunks);
                total += per;
                bool inLimits = vs == null || hi == 0 || (vs.Min >= lo && vs.Max <= hi);
                Line(string.Format("  {0,-12} {1,6} {2,6} {3,12:F2} {4,9} {5,8} {6,8:F2} {7,13:F2}", t, lo + "-" + hi, vs != null ? vs.Count : 0,
                    vs != null ? vs.Count / (double)chunks : 0, vs != null && vs.Count > 0 ? vs.Min : 0, vs != null ? vs.Max : 0, vs != null ? vs.Average : 0, per));
                if (!inLimits) Check(false, $"{t}: a vein is outside its limits {lo}-{hi} (smallest {vs.Min}, largest {vs.Max})");
            }
            Line(string.Format("  {0,-12} {1,6} {2,6} {3,12} {4,9} {5,8} {6,8} {7,13:F2}", "ALL", "", "", "", "", "", "", total));
            return total;
        }

        // ---- mining ----------------------------------------------------------------------------------

        static void MiningChecks()
        {
            float k = Tier2Settings.Tier1ToolSlowdown;
            foreach (var pick in new[] { ItemId.IronPickaxe, ItemId.RubyPickaxe })
            {
                Mining.BreakTime(BlockType.SoftStone, (ushort)pick, out float soft, out _);
                Mining.BreakTime(BlockType.Stone, (ushort)pick, out float stone, out _);
                Mining.BreakTime(BlockType.CoalOre, (ushort)pick, out float ore1, out _);
                Mining.BreakTime(BlockType.CoalOreT2, (ushort)pick, out float ore2, out _);
                Mining.BreakTime(BlockType.GoldOre, (ushort)pick, out float gold, out _);
                Check(Mathf.Abs(stone / soft - k) < 0.01f && Mathf.Abs(ore2 / ore1 - k) < 0.01f && Mathf.Abs(gold / ore1 - k) < 0.01f,
                    $"{pick}: regular stone {stone:F1} s vs soft stone {soft:F2} s, tier 2 ore {ore2:F1} s vs tier 1 ore {ore1:F2} s = {stone / soft:F1}x (setting {k}x)");
            }
            bool drill = Mining.BreakTime(BlockType.Stone, (ushort)ItemId.IndustrialDrill, out float dt, out _) &&
                         Mining.BreakTime(BlockType.BauxiteOre, (ushort)ItemId.IndustrialDrill, out float db, out _);
            Check(drill && dt < 2f, $"the industrial drill digs regular stone ({dt:F2} s) and its ores");
            Check(!Mining.BreakTime(BlockType.ZincOre, (ushort)ItemId.BasicDrill, out _, out _), "the basic drill cannot dig tier 2 ore");
            var drops = new List<ItemStack>();
            Mining.Drops(BlockType.IronOreT2, 0, 0, 0, drops);
            Mining.Drops(BlockType.RubyOreT2, 0, 0, 0, drops);
            Mining.Drops(BlockType.SapphireOre, 0, 0, 0, drops);
            Mining.Drops(BlockType.BeaconLit, 0, 0, 0, drops);
            Check(drops.Count == 4 && drops[0].id == (ushort)ItemId.IronOreChunk && drops[1].id == (ushort)ItemId.Ruby &&
                  drops[2].id == (ushort)ItemId.Sapphire && drops[3].id == (ushort)BlockType.Beacon,
                  "tier 2 iron drops iron ore, tier 2 ruby a ruby, sapphire ore a sapphire, a lit beacon a beacon");
        }

        // ---- the oil lake ----------------------------------------------------------------------------

        static void LakeChecks()
        {
            var gen = new WorldGenerator(Seed);
            gen.Lakes.Count(0, 0, WorldSettings.SizeBlocks, out int lakes, out long volume, out float chunks);
            Line($"oil lakes in the whole world: {lakes} (one per {(lakes > 0 ? chunks / lakes : 0):F0} chunks), average {(lakes > 0 ? volume / (double)lakes : 0):F0} oil blocks (setting {Tier2Settings.OilLakeBlocks}, {Tier2Settings.OilLakeCell}-block squares, chance {Tier2Settings.OilLakeChance})");
            Check(lakes > 0, "the world has oil lakes");
            Check(lakes > 0 && Mathf.Abs(volume / (float)lakes - Tier2Settings.OilLakeBlocks) <= Tier2Settings.OilLakeBlocks * 0.1f, "a lake holds about OilLakeBlocks of oil (within 10%)");

            // The lake nearest the middle: generate its chunks, count its oil, and check that none of it touches open space.
            OilLake lake = null;
            int cell = Tier2Settings.OilLakeCell, mid = WorldSettings.SizeBlocks / 2 / cell;
            for (int r = 0; r < 10 && lake == null; r++)
                for (int cz = mid - r; cz <= mid + r && lake == null; cz++)
                    for (int cx = mid - r; cx <= mid + r && lake == null; cx++)
                        lake = gen.Lakes.LakeInCell(cx, cz);
            if (lake == null) { Check(false, "found a lake near the middle"); return; }
            int S = Chunk.S;
            var loaded = new Dictionary<long, Chunk>();
            int c0x = (lake.X - lake.Reach - 1) / S, c1x = (lake.X + lake.Reach + 1) / S;
            int c0z = (lake.Z - lake.Reach - 1) / S, c1z = (lake.Z + lake.Reach + 1) / S;
            for (int cz = c0z; cz <= c1z; cz++)
                for (int cx = c0x; cx <= c1x; cx++) { var c = new Chunk(cx, cz); gen.Fill(c); loaded[((long)cx << 32) ^ (uint)cz] = c; }
            BlockType At(int x, int y, int z) =>
                loaded.TryGetValue(((long)(x / S) << 32) ^ (uint)(z / S), out var c) ? (BlockType)c.Blocks[Chunk.Index(x % S, y, z % S)] : BlockType.Stone;
            int oil = 0, leaks = 0, roof = 0;
            for (int z = lake.Z - lake.Reach; z <= lake.Z + lake.Reach; z++)
                for (int x = lake.X - lake.Reach; x <= lake.X + lake.Reach; x++)
                    for (int y = lake.Top - lake.Depth + 1; y <= lake.Top + lake.Headroom; y++)
                    {
                        if (lake.IsRoof(x, y, z) && At(x, y, z) == BlockType.Air) roof++;
                        if (!lake.IsOil(x, y, z) || At(x, y, z) != BlockType.Oil) continue;
                        oil++;
                        for (int d = 0; d < 5; d++)   // sides and below (above is its own roof or rock)
                        {
                            int nx = x + (d == 0 ? 1 : d == 1 ? -1 : 0), nz = z + (d == 2 ? 1 : d == 3 ? -1 : 0), ny = d == 4 ? y - 1 : y;
                            var n = At(nx, ny, nz);
                            if (n == BlockType.Air || n == BlockType.Water || n == BlockType.Lava) leaks++;
                        }
                        var up = At(x, y + 1, z);
                        if ((up == BlockType.Air || up == BlockType.Water || up == BlockType.Lava) && !lake.IsRoof(x, y + 1, z)) leaks++;
                    }
            Line($"lake at ({lake.X}, {lake.Top}, {lake.Z}): {oil} oil blocks placed of {lake.Volume}, {roof} blocks of air roof, in {gen.StoneAt(lake.X, lake.Top, lake.Z)}");
            Check(gen.StoneAt(lake.X, lake.Top, lake.Z) == BlockType.Stone && gen.StoneAt(lake.X, lake.Top - lake.Depth, lake.Z) == BlockType.Stone, "the lake lies in regular (tier 2) stone");
            Check(oil >= lake.Volume * 0.7f && oil <= lake.Volume, $"most of the lake's oil is placed ({oil} of {lake.Volume}; cells by caves stay rock)");
            Check(leaks == 0, $"no oil of the lake touches open space it could pour into ({leaks})");
            Check(roof > 0, "the lake has its roof of air");
        }

        // ---- recipes ---------------------------------------------------------------------------------

        static void RecipeChecks()
        {
            Recipe beacon = null, pump = null, refinery = null;
            foreach (var r in Recipes.All)
            {
                if (r.Output == (ushort)BlockType.Beacon) beacon = r;
                if (r.Output == (ushort)BlockType.GroundPump) pump = r;
                if (r.Output == (ushort)BlockType.Refinery) refinery = r;
            }
            Check(beacon != null && beacon.Pattern != null && beacon.Pattern.Length == 3 &&
                  beacon.Key[beacon.Pattern[0][0]] == (ushort)BlockType.Glass && beacon.Key[beacon.Pattern[1][0]] == (ushort)ItemId.Ruby &&
                  beacon.Key[beacon.Pattern[2][0]] == (ushort)BlockType.Torch, "beacon: glass on top, ruby in the middle, torch at the bottom");
            Check(pump != null && refinery != null, "the pump and the refinery have (placeholder) recipes");
            var grid = new ItemStack[9];
            grid[1] = ItemStack.Of(BlockType.Glass); grid[4] = ItemStack.Of(ItemId.Ruby); grid[7] = ItemStack.Of(BlockType.Torch);
            Check(Recipes.Match(grid, 3) == beacon, "the beacon can be crafted at the crafting table");
        }

        // ---- the pump, refinery and beacon in a small world ----------------------------------------

        static VoxelWorld world;
        static Machines machines;

        static void Put(Vector3Int p, BlockType t)
        {
            var before = world.GetBlock(p.x, p.y, p.z);
            world.SetBlock(p.x, p.y, p.z, t);
            if (Machines.Instance != machines) machines.OnBlockChanged(p.x, p.y, p.z, before, t);
        }

        static void Step(float seconds)
        {
            for (int i = 0, n = Mathf.RoundToInt(seconds / 0.1f); i < n; i++) machines.Step(0.1f);
        }

        static void MachineChecks()
        {
            var go = new GameObject("Tier2TestWorld");
            try
            {
                world = go.AddComponent<VoxelWorld>();
                var shader = Resources.Load<Shader>("VoxelUnlit");
                world.Init(Seed, new Material(shader));
                machines = go.AddComponent<Machines>();
                int mid = WorldSettings.SizeBlocks / 2;
                var o = new Vector3Int(mid - 90, WorldSettings.Height - 70, mid + 90);

                // A sealed pool of 3 x 3 x 2 oil sources, 10 blocks of stone over it, the pump on top.
                for (int y = -1; y <= 11; y++)
                    for (int z = -3; z <= 3; z++)
                        for (int x = -3; x <= 3; x++)
                            Put(o + new Vector3Int(x, y, z), BlockType.Stone);
                for (int y = 0; y <= 1; y++)
                    for (int z = -1; z <= 1; z++)
                        for (int x = -1; x <= 1; x++)
                            Put(o + new Vector3Int(x, y, z), BlockType.Oil);
                var pumpPos = o + new Vector3Int(0, 12, 0);
                Put(pumpPos, BlockType.GroundPump);
                Put(pumpPos + new Vector3Int(1, 0, 0), BlockType.Generator);
                machines.Get(pumpPos + new Vector3Int(1, 0, 0)).Slots[0] = ItemStack.Of(ItemId.Coal, 20);
                for (int x = 1; x <= 3; x++) Put(pumpPos + new Vector3Int(-x, 0, 0), BlockType.FluidPipe);
                Put(pumpPos + new Vector3Int(-4, 0, 0), BlockType.FluidTank);
                Put(pumpPos + new Vector3Int(0, 0, -1), BlockType.FluidPipe);
                Put(pumpPos + new Vector3Int(0, 0, -2), BlockType.Refinery);

                Step(1f);
                var info = machines.PumpStatus(pumpPos);
                Check(info != null && info.LiquidDepth == 11 && info.Liquid == BlockType.Oil,
                    $"the pump finds the oil 11 blocks down through the stone (found {(info != null ? info.LiquidDepth : -1)} {(info != null ? info.Liquid : BlockType.Air)})");
                Step(6f);
                info = machines.PumpStatus(pumpPos);
                Check(info != null && info.Pipe == 10 && info.Reached, $"the pump lays its pipe down to the oil (pipe {(info != null ? info.Pipe : 0)} blocks, reached {info?.Reached})");
                Check(world.GetBlock(pumpPos.x, pumpPos.y - 1, pumpPos.z) == BlockType.PumpPipe && world.GetBlock(o.x, o.y + 2, o.z) == BlockType.PumpPipe,
                    "the pipe runs from under the pump to just above the oil");

                Step(90f);
                var tank = machines.Get(pumpPos + new Vector3Int(-4, 0, 0));
                var refinery = machines.Get(pumpPos + new Vector3Int(0, 0, -2));
                int left = 0;
                for (int y = 0; y <= 1; y++)
                    for (int z = -1; z <= 1; z++)
                        for (int x = -1; x <= 1; x++)
                            if (world.GetBlock(o.x + x, o.y + y, o.z + z) == BlockType.Oil) left++;
                float moved = tank.FluidAmount + refinery.FluidAmount;
                Check(tank.Fluid == BlockType.Oil && refinery.Fluid == BlockType.Oil && moved >= 17000f,
                    $"with power it pumps the oil up into the tank and the refinery ({tank.FluidAmount:0} L + {refinery.FluidAmount:0} L)");
                Check(left == 0, $"the pool is drained ({left} oil blocks left of 18)");
                Check(world.GetBlock(o.x, o.y + 1, o.z) == BlockType.PumpPipe, "the pipe followed the oil down as the pool drained");
                Check(refinery.FluidAmount <= Tier2Settings.RefineryLitres + 0.01f, "the refinery holds oil up to its size and does nothing else");

                // No power: nothing moves.
                var noPower = o + new Vector3Int(0, 12, 6);
                for (int y = -1; y <= 11; y++) Put(o + new Vector3Int(0, y, 6), BlockType.Stone);
                Put(o + new Vector3Int(0, 0, 6), BlockType.Oil);
                Put(noPower, BlockType.GroundPump);
                Put(noPower + new Vector3Int(-1, 0, 0), BlockType.FluidPipe);
                Put(noPower + new Vector3Int(-2, 0, 0), BlockType.FluidTank);
                Step(10f);
                var dry = machines.Get(noPower + new Vector3Int(-2, 0, 0));
                Check(machines.PumpStatus(noPower).Reached && dry.FluidAmount == 0f, "without power the pump lays its pipe but pumps nothing");

                var b = o + new Vector3Int(3, 12, 3);
                Put(b, BlockType.BeaconLit);
                Step(0.2f);
                Check(machines.BeamAt(b) != null, "lit beacon shows a line");
                void Toggle(BlockType expected)
                {
                    var before = world.GetBlock(b.x, b.y, b.z);
                    Check(Machines.ToggleBeacon(world, b) && world.GetBlock(b.x, b.y, b.z) == expected, "right click toggles to " + expected);
                    if (Machines.Instance != machines) machines.OnBlockChanged(b.x, b.y, b.z, before, expected);
                    Step(0.2f);
                }
                Toggle(BlockType.Beacon);
                Check(machines.BeamAt(b) == null, "turning off removes the line");
                Toggle(BlockType.BeaconLit);
                var beam = machines.BeamAt(b);
                Check(beam != null && Mathf.Abs(beam.GetPosition(1).y - beam.GetPosition(0).y - Tier2Settings.BeaconLineLength) < 0.01f && beam.startColor.r > 0.9f && beam.startColor.g < 0.2f,
                    $"its red line goes straight up {Tier2Settings.BeaconLineLength} blocks");
                Step(5f);
                Check(machines.BeamAt(b) != null, "the line stays");
                Put(b, BlockType.Air);
                Step(0.2f);
                Check(machines.BeamAt(b) == null, "breaking the beacon takes the line away");
                Check(BlockInfo.Glows(BlockType.Beacon) && !BlockInfo.IsSolid(BlockType.Beacon), "the beacon is a small glowing block like a torch");
            }
            finally
            {
                if (machines != null) machines.Clear();
                Object.DestroyImmediate(go);
            }
        }
    }
}
