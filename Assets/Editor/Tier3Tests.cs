using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Autonomia.EditorTools
{
    /// <summary>
    /// Tier 3 checks (Oliver, 21 Dec 2026): Voltite, the explosive charge (from the refinery's gasoline) and the Voltite drill.
    /// Menu: Autonomia > Tier 3 report. Headless:
    /// Unity.exe -batchmode -quit -nographics -projectPath ... -executeMethod Autonomia.EditorTools.Tier3Tests.Run
    ///
    /// Ore: over 600 generated chunks, Voltite only in the lower half of the regular stone, in veins of 2-4, never touching
    /// cave air or liquid, rarer than cobaltine. Mining: no pickaxe or drill digs Voltite; only the Voltite drill digs hard
    /// stone at the normal speed. Blast: in a small test world, a charge against Voltite frees it clean, takes only the
    /// blocks of its small area, leaves hard stone and machines alone, and two charges clear a vein of four. Recipes:
    /// the Voltite drill and the charge (tier 3 tab of the recipe book); a powered refinery's gasoline crafts charges.
    /// Every line starts with TIER3; failures with TIER3 FAIL. Exit code 1 if anything failed.
    /// The same things in the running game (crafting, holding the drill to the rock, the charge): Tier3/Tier3GameTest.cs.
    /// </summary>
    public static class Tier3Tests
    {
        const int Seed = 12345, BlockW = 20, BlockD = 30, Ox = 300, Oz = 300;   // 600 chunks, as the tier 2 report

        static StringBuilder sb;
        static bool ok;

        static void Line(string s) => sb.AppendLine("TIER3 " + s);
        static void Check(bool cond, string msg)
        {
            sb.AppendLine((cond ? "TIER3 PASS " : "TIER3 FAIL ") + msg);
            if (!cond) ok = false;
        }

        [MenuItem("Autonomia/Tier 3 report (Voltite, charge, drill)")]
        public static void Menu()
        {
            string text = Build();
            Debug.Log(text);
            EditorUtility.DisplayDialog("Tier 3 report", text.Length > 3000 ? text.Substring(0, 3000) + "\n..." : text, "OK");
        }

        public static void Run()
        {
            string text;
            try { text = Build(); }
            catch (System.Exception ex) { text = (sb != null ? sb.ToString() : "") + "TIER3 FAIL exception: " + ex; ok = false; }
            Debug.Log(text);
            Debug.Log(ok ? "[Autonomia] TIER3 CHECKS PASSED" : "[Autonomia] TIER3 CHECKS FAILED");
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }

        public static string Build()
        {
            sb = new StringBuilder();
            ok = true;
            BlockChecks();
            OreChecks();
            MiningChecks();
            RecipeChecks();
            WorldChecks();
            return sb.ToString();
        }

        // ---- the block ---------------------------------------------------------------------------------

        static void BlockChecks()
        {
            var v = BlockType.Voltite;
            Check((int)v == 134 && (int)ItemId.GoldCoil == 332 && (int)ItemId.Gasoline == 336 && (int)ItemId.Voltite == 337 && (int)ItemId.OilCanister == 338 &&
                  (int)ItemId.ExplosiveCharge == 339 && (int)ItemId.VoltiteDrill == 340, "block 134 and items 337-340 are the ids the live game saved (21 Dec 2026)");
            // The canister is retired: old ones still load, but nothing makes, uses or lists it.
            bool canister = ItemBook.Catalogue().Contains((ushort)ItemId.OilCanister);
            foreach (var r in Recipes.All)
            {
                if (r.Output == (ushort)ItemId.OilCanister) canister = true;
                if (r.Ingredients != null && System.Array.IndexOf(r.Ingredients, (ushort)ItemId.OilCanister) >= 0) canister = true;
                if (r.Key != null && r.Key.ContainsValue((ushort)ItemId.OilCanister)) canister = true;
            }
            Check(!canister, "the old oil canister is in no recipe and not in the item book");
            Check(BlockInfo.IsOre(v) && BlockInfo.IsSolid(v) && BlockInfo.IsOpaque(v), "Voltite is a solid ore block");
            Check(BlockInfo.Glows(v), "Voltite glows: drawn at full brightness, so it shows from far in a dark tunnel");
            Check(BlockInfo.Tile(v, 0) == BlockInfo.VoltiteTile && BlockInfo.VoltiteTile < BlockInfo.TileCount, "Voltite has its own tile in the block atlas");
            // The tile is mostly white crystal and dark rock.
            int white = 0, dark = 0;
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    var c = VoltiteArt.Pixel(x, y);
                    if (c.r > 0.8f && c.g > 0.8f && c.b > 0.85f) white++;
                    else if (c.grayscale < 0.3f) dark++;
                }
            Line($"Voltite tile: {white} white crystal pixels, {dark} dark rock pixels of 1024");
            Check(white > 150 && dark > 300, "the Voltite tile is white crystal in dark rock");
            Check(ItemInfo.Name((ushort)ItemId.Voltite) == "Voltite" && ItemInfo.Name((ushort)ItemId.ExplosiveCharge) == "Explosive charge" &&
                  ItemInfo.Name((ushort)ItemId.VoltiteDrill) == "Voltite drill",
                  "the new items have names");
        }

        // ---- the ore -----------------------------------------------------------------------------------

        static void OreChecks()
        {
            var cfg = OreSettings.Current;
            OreSettings.OreEntry e = null, cob = null;
            foreach (var o in cfg.Ores)
            {
                if (o != null && o.Ore == BlockType.Voltite) e = o;
                if (o != null && o.Ore == BlockType.CobaltineOre) cob = o;
            }
            Check(e != null, "the ore settings (Resources/OreSettings.asset) have a Voltite entry");
            if (e == null) return;
            Line($"settings: Voltite {e.VeinsPerChunk} veins per chunk, veins of {e.MinSize}-{e.MaxSize}, layer {e.Layer} {e.LayerFrom:0.##}-{e.LayerTo:0.##}, strip mining only {e.StripMineOnly}");
            Check(e.Layer == StoneLayer.Regular && e.DepthByLayer && e.LayerFrom <= 0.001f && Mathf.Abs(e.LayerTo - 0.5f) < 0.001f,
                "Voltite is set to the lower half of the regular stone (tier 2)");
            Check(e.StripMineOnly && e.MinSize == 2 && e.MaxSize == 4, "Voltite veins are 2-4 blocks and strip mining only");

            var gen = new WorldGenerator(Seed);
            Mining.Seed = Seed;
            int S = Chunk.S, chunks = BlockW * BlockD;
            var stats = new OreGenerator.Stats();
            long voltite = 0, outside = 0, high = 0, touching = 0, cobaltine = 0;
            float lo = 9f, hi = -9f;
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
                                    if (BlockInfo.BaseOre(b) == BlockType.CobaltineOre && BlockInfo.IsOre(b)) cobaltine++;
                                    if (b != BlockType.Voltite) continue;
                                    voltite++;
                                    if (y >= soft || y < hard) outside++;
                                    OreGenerator.LayerBounds(c, StoneLayer.Regular, x, z, out int bottom, out int top);
                                    float share = (y - bottom) / (float)Mathf.Max(1, top - bottom);
                                    lo = Mathf.Min(lo, share); hi = Mathf.Max(hi, share);
                                    if (share > 0.5f + 0.5f / Mathf.Max(1, top - bottom)) high++;
                                    for (int d = 0; d < 6; d++)
                                    {
                                        int nx = x + (d == 0 ? 1 : d == 1 ? -1 : 0), ny = y + (d == 2 ? 1 : d == 3 ? -1 : 0), nz = z + (d == 4 ? 1 : d == 5 ? -1 : 0);
                                        if (nx < 0 || nz < 0 || nx >= S || nz >= S) { touching++; continue; }   // veins keep a block from the chunk edge
                                        var n = (BlockType)c.Blocks[Chunk.Index(nx, ny, nz)];
                                        if (n == BlockType.Air || BlockInfo.IsLiquid(n)) touching++;
                                    }
                                }
                            }
                    }
            }
            finally { OreGenerator.Counter = null; }

            stats.Sizes.TryGetValue(BlockType.Voltite, out var vs);
            int veins = vs != null ? vs.Count : 0;
            double per = voltite / (double)chunks, cobPer = cobaltine / (double)chunks;
            Line($"over {chunks} chunks (seed {Seed}): {voltite} Voltite blocks in {veins} veins ({per:F2} blocks and {veins / (double)chunks:F2} veins per chunk), " +
                 $"smallest {(vs != null && veins > 0 ? vs.Min : 0)}, largest {(vs != null ? vs.Max : 0)}, average {(vs != null ? vs.Average : 0):F2}; " +
                 $"cobaltine {cobPer:F2} blocks per chunk; Voltite from {lo:F2} to {hi:F2} of the regular stone (0 = bottom, 1 = top)");
            Check(voltite > 0, "Voltite spawns");
            Check(outside == 0, $"Voltite only in the regular stone ({outside} blocks outside it)");
            Check(high == 0 && hi <= 0.51f, $"Voltite only in the lower half of the regular stone (highest at {hi:F2} of the layer)");
            Check(touching == 0, $"Voltite never touches cave air or liquid ({touching} open faces)");
            Check(veins > 0 && vs.Min >= 2 && vs.Max <= 4, "every Voltite vein has 2-4 blocks");
            Check(per < cobPer, $"Voltite is rarer than cobaltine ({per:F2} against {cobPer:F2} blocks per chunk)");
            Check(per > 0.5, $"Voltite is rare but there (at least a vein in every few chunks: {per:F2} blocks per chunk)");
        }

        // ---- mining ------------------------------------------------------------------------------------

        static void MiningChecks()
        {
            var noTool = new List<string>();
            foreach (var t in new[] { (ushort)0, (ushort)ItemId.FlintAxe, (ushort)ItemId.IronPickaxe, (ushort)ItemId.RubyPickaxe,
                                      (ushort)ItemId.BasicDrill, (ushort)ItemId.IndustrialDrill, (ushort)ItemId.VoltiteDrill })
                if (Mining.BreakTime(BlockType.Voltite, t, out _, out _)) noTool.Add(ItemInfo.Name(t));
            Check(noTool.Count == 0, "no pickaxe or drill can break Voltite (not the iron or ruby pickaxe, the basic, industrial or Voltite drill)" +
                                     (noTool.Count > 0 ? ": " + string.Join(", ", noTool) : ""));
            Mining.BreakTime(BlockType.Voltite, (ushort)ItemId.IndustrialDrill, out _, out string why);
            Line("holding the industrial drill to Voltite says: " + why);

            bool t3 = Mining.BreakTime(BlockType.HardStone, (ushort)ItemId.VoltiteDrill, out float hard3, out _);
            Mining.BreakTime(BlockType.Stone, (ushort)ItemId.IndustrialDrill, out float stone2, out _);
            Check(t3 && Mathf.Abs(hard3 - stone2) < 0.01f,
                $"the Voltite drill mines hard stone at the normal speed ({hard3:F2} s a block, as the industrial drill in regular stone: {stone2:F2} s)");
            Check(!Mining.BreakTime(BlockType.HardStone, (ushort)ItemId.IndustrialDrill, out _, out string why2) &&
                  !Mining.BreakTime(BlockType.HardStone, (ushort)ItemId.BasicDrill, out _, out _),
                  "the industrial (tier 2) and basic drills cannot mine hard stone (" + why2 + ")");
            bool pick = Mining.BreakTime(BlockType.HardStone, (ushort)ItemId.IronPickaxe, out float hardPick, out _);
            Check(!pick || hardPick >= hard3 * 5f, $"a pickaxe is no way round it: hard stone takes it {hardPick:F1} s a block");
            Mining.BreakTime(BlockType.Stone, (ushort)ItemId.VoltiteDrill, out float stone3, out _);
            Mining.BreakTime(BlockType.CoalOreT2, (ushort)ItemId.VoltiteDrill, out float ore3, out _);
            Mining.BreakTime(BlockType.CoalOreT2, (ushort)ItemId.IndustrialDrill, out float ore2, out _);
            Check(stone3 <= stone2 && ore3 <= ore2, $"the Voltite drill digs regular stone and its ores at least as fast as the industrial drill ({stone3:F2} s / {ore3:F2} s)");
            Check(ItemInfo.ToolTier((ushort)ItemId.VoltiteDrill) == 3 && DrillModes.IsDrill((ushort)ItemId.VoltiteDrill) &&
                  ItemInfo.IsPoweredTool((ushort)ItemId.VoltiteDrill) && ItemInfo.CapacityWh((ushort)ItemId.VoltiteDrill) > ItemInfo.CapacityWh((ushort)ItemId.IndustrialDrill),
                  "the Voltite drill is a tier 3 powered drill with the drill modes and a bigger battery");
            var drops = new List<ItemStack>();
            Mining.Drops(BlockType.Voltite, 0, 0, 0, drops);
            Check(drops.Count == 1 && drops[0].id == (ushort)ItemId.Voltite && drops[0].count == 1, "a Voltite block gives one Voltite");
            Check(!Quarry.Allowed(BlockType.Voltite), "the quarry does not take Voltite");
        }

        // ---- recipes -----------------------------------------------------------------------------------

        static void RecipeChecks()
        {
            Recipe drill = null, charge = null;
            foreach (var r in Recipes.All)
            {
                if (r.Output == (ushort)ItemId.VoltiteDrill) drill = r;
                if (r.Output == (ushort)ItemId.ExplosiveCharge) charge = r;
            }
            Check(drill != null && drill.Tier == 3 && charge != null && charge.Tier == 3, "the Voltite drill and the explosive charge have (placeholder) tier 3 recipes");
            var tabs = typeof(ContainerUI).GetField("Tabs", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)?.GetValue(null) as string[];
            Check(tabs != null && tabs.Length > 3 && tabs[3] == "Tier 3", "the recipe book has a Tier 3 tab, where both recipes show");

            // The drill: 3 Voltite on top, the industrial drill in the middle, an industrial circuit below; it keeps the drill's charge.
            var grid = new ItemStack[9];
            grid[0] = grid[1] = grid[2] = ItemStack.Of(ItemId.Voltite);
            grid[4] = ItemStack.Of(ItemId.IndustrialDrill);
            grid[4].ChargeWh = 60f;
            grid[7] = ItemStack.Of(ItemId.IndustrialCircuit);
            ItemStack made = default;
            Check(Recipes.TryCraft(grid, 3, ref made) && made.id == (ushort)ItemId.VoltiteDrill && Mathf.Abs(made.ChargeWh - 60f) < 0.01f && grid[0].IsEmpty && grid[4].IsEmpty,
                  "3 Voltite, the industrial drill and an industrial circuit make the Voltite drill (it keeps the industrial drill's charge)");
            var cob = new ItemStack[9];
            cob[0] = cob[1] = cob[2] = ItemStack.Of(ItemId.Cobaltine);
            cob[4] = ItemStack.Of(ItemId.IndustrialDrill); cob[7] = ItemStack.Of(ItemId.IndustrialCircuit);
            Check(Recipes.Match(cob, 3)?.Output != (ushort)ItemId.VoltiteDrill, "cobaltine does not make the Voltite drill");

            // The charge: gasoline on a machine casing, in the inventory grid too.
            var small = new ItemStack[4];
            small[0] = ItemStack.Of(ItemId.Gasoline); small[2] = ItemStack.Of(ItemId.MachineCasing);
            made = default;
            Check(Recipes.TryCraft(small, 2, ref made) && made.id == (ushort)ItemId.ExplosiveCharge && made.count == Tier3Settings.ChargesPerCraft,
                  $"gasoline on a machine casing makes {Tier3Settings.ChargesPerCraft} explosive charges");
        }

        // ---- the blast, in a small world ------------------------------------------------------------

        static VoxelWorld world;
        static Machines machines;

        static void Put(Vector3Int p, BlockType t)
        {
            var before = world.GetBlock(p.x, p.y, p.z);
            world.SetBlock(p.x, p.y, p.z, t);
            if (Machines.Instance != machines) machines.OnBlockChanged(p.x, p.y, p.z, before, t);
        }

        static Dictionary<Vector3Int, BlockType> Snapshot(Vector3Int o, int r)
        {
            var d = new Dictionary<Vector3Int, BlockType>();
            for (int y = -r; y <= r; y++)
                for (int z = -r; z <= r; z++)
                    for (int x = -r; x <= r; x++)
                    {
                        var p = o + new Vector3Int(x, y, z);
                        d[p] = world.GetBlock(p.x, p.y, p.z);
                    }
            return d;
        }

        static int Count(List<ItemStack> drops, ItemId id)
        {
            int n = 0;
            foreach (var s in drops) if (s.id == (ushort)id) n += s.count;
            return n;
        }

        static void WorldChecks()
        {
            var go = new GameObject("Tier3TestWorld");
            try
            {
                world = go.AddComponent<VoxelWorld>();
                world.Init(Seed, new Material(Resources.Load<Shader>("VoxelUnlit")));
                machines = go.AddComponent<Machines>();
                int mid = WorldSettings.SizeBlocks / 2;
                var o = new Vector3Int(mid + 60, WorldSettings.Height - 60, mid - 60);

                // A 9 x 9 x 9 cube of regular stone; inside it a straight vein of 4 Voltite along x, a gold ore and a hard stone
                // block right beside the vein, and a crate.
                for (int y = -4; y <= 4; y++)
                    for (int z = -4; z <= 4; z++)
                        for (int x = -4; x <= 4; x++)
                            Put(o + new Vector3Int(x, y, z), BlockType.Stone);
                var vein = new[] { o + new Vector3Int(-1, 0, 0), o, o + new Vector3Int(1, 0, 0), o + new Vector3Int(2, 0, 0) };
                foreach (var v in vein) Put(v, BlockType.Voltite);
                var gold = o + new Vector3Int(0, 1, 0);
                var hard = o + new Vector3Int(0, -1, 0);
                var crate = o + new Vector3Int(0, 0, 1);
                Put(gold, BlockType.GoldOre);
                Put(hard, BlockType.HardStone);
                Put(crate, BlockType.Crate);
                machines.Get(crate).Slots[0] = ItemStack.Of(BlockType.Planks, 5);
                var water = o + new Vector3Int(1, 0, -1);
                Put(water, BlockType.Water);

                // First charge, against the second Voltite block.
                var before = Snapshot(o, 4);
                var drops = new List<ItemStack>();
                var removed = new List<(Vector3Int at, BlockType was)>();
                int n = ExplosiveCharge.Detonate(world, o, drops, removed);
                var area = new List<Vector3Int>();
                ExplosiveCharge.Cells(o, Tier3Settings.BlastRadius, area);
                var areaSet = new HashSet<Vector3Int>(area);
                Line($"first charge: {n} blocks removed, drops {string.Join(", ", drops.ConvertAll(d => d.count + " " + ItemInfo.Name(d.id)))}");
                Check(area.Count == 7, $"the blast covers the Voltite block and the 6 touching it (radius {Tier3Settings.BlastRadius}: {area.Count} blocks)");
                Check(world.GetBlock(o.x, o.y, o.z) == BlockType.Air && Count(drops, ItemId.Voltite) == 3,
                      $"the charge frees the Voltite it is placed against, and the Voltite touching it ({Count(drops, ItemId.Voltite)} Voltite)");
                Check(drops.TrueForAll(d => d.id == (ushort)ItemId.Voltite || d.id == (ushort)BlockType.GoldOre),
                      "the Voltite comes out clean: one Voltite a block, no stone, and the gold ore beside it as mined");
                Check(Count(drops, ItemId.Voltite) == 3 && drops.Exists(d => d.id == (ushort)BlockType.GoldOre) && world.GetBlock(gold.x, gold.y, gold.z) == BlockType.Air,
                      "other ore inside the blast gives what mining gives");
                Check(world.GetBlock(hard.x, hard.y, hard.z) == BlockType.HardStone, "hard stone inside the blast stays (the Voltite drill's job)");
                Check(world.GetBlock(crate.x, crate.y, crate.z) == BlockType.Crate && machines.Get(crate)?.Slots[0].count == 5, "a crate inside the blast stays, with what is in it");
                int changedOutside = 0, changedInside = 0;
                foreach (var kv in before)
                {
                    var now = world.GetBlock(kv.Key.x, kv.Key.y, kv.Key.z);
                    if (now == kv.Value) continue;
                    if (areaSet.Contains(kv.Key)) changedInside++; else if (kv.Key != water) changedOutside++;
                }
                Check(changedOutside == 0, $"no block outside the small area changed ({changedOutside}; stone, ore and the far end of the vein are untouched)");
                Check(world.GetBlock(vein[3].x, vein[3].y, vein[3].z) == BlockType.Voltite, "the Voltite 2 blocks away is still there");
                Check(changedInside == n && n == 5, $"inside the area it took the 3 Voltite, the gold and the stone, nothing else ({n} blocks)");

                // Second charge, against the last block of the vein: the vein is gone.
                var drops2 = new List<ItemStack>();
                ExplosiveCharge.Detonate(world, vein[3], drops2);
                int left = 0;
                foreach (var v in vein) if (world.GetBlock(v.x, v.y, v.z) == BlockType.Voltite) left++;
                Check(left == 0 && Count(drops, ItemId.Voltite) + Count(drops2, ItemId.Voltite) == 4,
                      $"two charges clear a vein of four ({Count(drops, ItemId.Voltite) + Count(drops2, ItemId.Voltite)} Voltite, {left} left)");

                // Tier 2 feeds tier 3: a powered refinery turns oil into gasoline, and the gasoline crafts charges.
                var refPos = o + new Vector3Int(0, 8, 0);
                Put(refPos, BlockType.Refinery);
                Put(refPos + Vector3Int.right, BlockType.Generator);
                machines.Get(refPos + Vector3Int.right).Slots[0] = ItemStack.Of(ItemId.Coal, 10);
                var refinery = machines.Get(refPos);
                refinery.Fluid = BlockType.Oil;
                refinery.FluidAmount = IndustrialSettings.RefineryOilPerBatch * 2f;
                for (int i = 0; i < Mathf.CeilToInt(IndustrialSettings.RefinerySeconds * 2.5f / 0.1f); i++) machines.Step(0.1f);
                var gas = refinery.Slots[0];
                Check(gas.id == (ushort)ItemId.Gasoline && gas.count > 0, $"a powered refinery turns oil into gasoline ({gas.count} gasoline, {refinery.FluidAmount:0} L of oil left)");
                var chain = new ItemStack[4];
                chain[0] = gas.id == (ushort)ItemId.Gasoline ? ItemStack.Of(ItemId.Gasoline) : default; chain[2] = ItemStack.Of(ItemId.MachineCasing);
                ItemStack charges = default;
                Check(Recipes.TryCraft(chain, 2, ref charges) && charges.id == (ushort)ItemId.ExplosiveCharge, "that gasoline crafts explosive charges");
            }
            finally
            {
                if (machines != null) machines.Clear();
                Object.DestroyImmediate(go);
            }
        }
    }
}
