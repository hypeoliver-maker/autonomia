using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Autonomia.EditorTools
{
    /// <summary>
    /// Checks for the balance pass (Items/BalanceSettings.cs): flint rate, stone pebbles by the water, stick drops, flint
    /// axe durability and the partial cut-down, tin in caves, iron pickaxe durability. Each number is changed once to
    /// prove the game reads it from the settings.
    /// Headless: Unity.exe -batchmode -quit -projectPath ... -executeMethod Autonomia.EditorTools.BalanceTests.Run
    /// </summary>
    public static class BalanceTests
    {
        static int failures;
        static void Check(bool ok, string what) { Debug.Log((ok ? "[PASS] " : "[FAIL] ") + what); if (!ok) failures++; }

        public static void Run()
        {
            failures = 0;
            try { Tools(); Felling(); Sticks(); World(); Power(); Fighting(); }
            catch (System.Exception e) { failures++; Debug.LogError("[BalanceTests] crashed: " + e); }
            Debug.Log(failures == 0 ? "[BalanceTests] BALANCE TESTS PASSED" : "[BalanceTests] BALANCE TESTS FAILED (" + failures + ")");
            if (Application.isBatchMode) EditorApplication.Exit(failures == 0 ? 0 : 1);
        }

        /// <summary>The power ladder of Machines/PowerSettings.cs (Oliver, 26 Dec 2026): each tier's furnace needs that tier's generator, and
        /// a solar panel never beats the generator of its own tier.</summary>
        static void Power()
        {
            float coal = Machines.GeneratorOutputW(BlockType.Generator), gas = Machines.GeneratorOutputW(BlockType.GasolineGenerator),
                turbine = Machines.GeneratorOutputW(BlockType.TitaniumGenerator), reactor = Machines.GeneratorOutputW(BlockType.UraniumReactor);
            Check(gas == 4f * coal && turbine == 4f * gas && reactor > 3f * turbine, $"generators: coal {coal:0} W, gasoline {gas:0}, turbine {turbine:0}, reactor {reactor:0}");
            float f1 = Machines.FurnaceDrawW(BlockType.ElectricFurnace), f2 = Machines.FurnaceDrawW(BlockType.IndustrialElectricFurnace), f3 = Machines.FurnaceDrawW(BlockType.TitaniumFurnace),
                blast = Machines.FurnaceDrawW(BlockType.BlastFurnace);
            Check(coal >= 2f * f1 && gas >= 2f * f2 && turbine >= 2f * f3, $"one generator runs two furnaces of its own tier: {f1:0}, {f2:0}, {f3:0} W");
            Check(coal < f2 && gas < f3 && gas < blast && turbine > blast, $"and not one furnace of the next tier (blast furnace {blast:0} W)");

            float s1 = Machines.PeakSolarW(BlockType.IndustrialSolarPanel), s2 = Machines.PeakSolarW(BlockType.AdvancedIndustrialSolarPanel), s3 = Machines.PeakSolarW(BlockType.TitaniumSolarPanel);
            float share = 0f;   // of its noon power, over a whole day (World/DayNightCycle.cs)
            for (int i = 0; i < 1000; i++) share += Mathf.Clamp01(4f * Mathf.Sin(i / 1000f * 2f * Mathf.PI) + 0.5f) / 1000f;
            Check(share > 0.45f && share < 0.6f, $"a solar panel makes {share:P0} of its best over a whole day without clouds");
            Check(s1 < coal && s2 < gas && s2 * share < gas * 0.5f, $"tier 2: the best panel ({s2:0} W at noon, {s2 * share:0} over a day) stays below the gasoline generator ({gas:0} W)");
            Check(s3 > 2f * gas && s3 * share > 1.1f * gas && s3 < turbine, $"tier 3: the titanium panel ({s3:0} W at noon, {s3 * share:0} over a day) is well ahead of the gasoline generator, not of the turbine");
            Check(s1 < f2 && s2 > f2, "an industrial furnace runs on an industrial panel by day, never on an advanced one");

            Check(Machines.WireW >= coal && Machines.WireW < f2 && Machines.InsulatedWireW >= gas && Machines.InsulatedWireW < f3 && TitaniumSettings.CableW >= reactor,
                $"copper carries tier 1 ({Machines.WireW:0} W), insulated wire tier 2 ({Machines.InsulatedWireW:0} W), titanium cable everything ({TitaniumSettings.CableW:0} W)");
            Check(Machines.RateW(BlockType.BatteryBox) >= f1 && Machines.RateW(BlockType.IndustrialBatteryBox) >= f2 && Machines.RateW(BlockType.TitaniumBatteryBox) >= 2f * f3, "each battery box can feed the furnaces of its tier");
            float per1 = f1, per2 = f2 / IndustrialSettings.SpeedFactor, per3 = f3 / TitaniumSettings.FurnaceSpeed;
            Check(per1 < per2 && per2 < per3, $"speed costs energy: 1 : {per2 / per1:0.00} : {per3 / per1:0.00} for each ingot");

            // The gasoline generator is easier to make than it was: five plates and no casing (which was seven more).
            var made = Recipes.All.Find(r => r.Output == (ushort)BlockType.GasolineGenerator);
            int plates = 0; bool casing = false;
            foreach (string row in made.Pattern)
                foreach (char c in row)
                    if (c != ' ' && c != '.' && made.Key.TryGetValue(c, out ushort id)) { if (id == (ushort)ItemId.BauxitePlate) plates++; casing |= id == (ushort)ItemId.BauxiteCasing; }
            Check(plates == 5 && !casing, $"the gasoline generator takes {plates} plates and no casing");
        }

        /// <summary>Which gear is for which enemy, in plain numbers; the fights themselves are played by "-combattest duel" (Combat/CombatTests.cs).</summary>
        static void Fighting()
        {
            ItemStack[] Set(int tier) { var e = new ItemStack[Armor.SlotCount]; for (int s = 0; s < 3; s++) e[s] = ItemStack.Of(Armor.Piece(tier, (EquipSlot)s), 1); return e; }
            float carry = 0f;
            var none = new ItemStack[Armor.SlotCount];
            var suit = new ItemStack[Armor.SlotCount];
            for (int s = 0; s < 3; s++) { suit[s] = ItemStack.Of((ItemId)((int)ItemId.PowerHelmet + s), 1); suit[s].ChargeWh = PowerSuit.CapacityWh(suit[s]); }
            float bearNone = 100f, bearKelvar = 100f - Armor.ReductionPercent(Set(4), CombatSettings.Bear.Pierce), bearSuit = 100f - Armor.ReductionPercent(suit, CombatSettings.Bear.Pierce);
            Check(bearKelvar > 80f && bearSuit <= 50f, $"a bear's claws: {bearKelvar:0} % gets through Kelvar, {bearSuit:0} % through power armor");
            Check(100f - Armor.ReductionPercent(Set(4), 0f) < 60f, "other blows are held by Kelvar");
            float last = 0f; bool rising = true;
            for (int t = 0; t < Armor.Tiers; t++) { float p = Armor.ReductionPercent(Set(t), 0f); rising &= p >= last + 5f; last = p; }
            Check(rising && last < Armor.ReductionPercent(suit, 0f) + 15f, $"each armor is a real step up (best plain set {last:0} %)");
            Check(Armor.Reduce(CombatSettings.Bear.Damage, none, ref carry, CombatSettings.Bear.Pierce) == CombatSettings.Bear.Damage, "without armor a blow does what it says");
            Check(CombatSettings.WolfHealth < CombatSettings.SpearHealth && CombatSettings.Wolf.Damage < CombatSettings.Spear.Damage && CombatSettings.SpearHealth < CombatSettings.BearHealth
                && CombatSettings.HardenedHealth > 1.2f && CombatSettings.HardenedDamage > 1.2f, "wolves are the weakest, then goblins, then the hardened ones; bears are always big");
            int full = 20;
            Check(PlayerHealth.Survivable(999, full, full) < full && PlayerHealth.Survivable(999, full - 1, full) >= full - 1, "no single blow kills a player with all their hearts");
        }

        static void Tools()
        {
            Check(ItemInfo.Durability((ushort)ItemId.FlintAxe) == 30 && BalanceSettings.FlintAxeDurability == 30, "flint axe lasts 30 uses");
            Check(ItemInfo.Durability((ushort)ItemId.IronPickaxe) == 120 && BalanceSettings.IronPickaxeDurability == 120, "iron pickaxe lasts 120 uses");
            int axe = BalanceSettings.FlintAxeDurability, pick = BalanceSettings.IronPickaxeDurability;
            BalanceSettings.FlintAxeDurability = 7; BalanceSettings.IronPickaxeDurability = 9;
            Check(ItemInfo.Durability((ushort)ItemId.FlintAxe) == 7 && ItemInfo.Durability((ushort)ItemId.IronPickaxe) == 9, "tool durability is read from BalanceSettings");
            BalanceSettings.FlintAxeDurability = axe; BalanceSettings.IronPickaxeDurability = pick;
            var worn = new ItemStack { id = (ushort)ItemId.FlintAxe, count = 1, wear = 25 };
            Check(TreeCut.UsesLeft(worn) == 5, "a flint axe with 25 wear has 5 uses left");
        }

        /// <summary>The logs of a real big oak, foot first, the way BlockInteraction.FindTree lists them.</summary>
        static List<Vector3Int> OakLogs()
        {
            for (int seed = 1; seed < 200; seed++)
            {
                var tree = TreeBlueprint.Generate(TreeSpecies.Oak, seed);
                var logs = new List<Vector3Int>();
                foreach (var v in tree.Voxels)
                    if (v.Part == TreePart.Trunk || v.Part == TreePart.Branch) logs.Add(v.Pos);
                if (logs.Count < 40) continue;   // a big one: more logs than a fresh flint axe has uses
                logs.Sort((a, b) => a.y != b.y ? a.y.CompareTo(b.y) : a.x != b.x ? a.x.CompareTo(b.x) : a.z.CompareTo(b.z));
                return logs;
            }
            return null;
        }

        static void Felling()
        {
            var logs = OakLogs();
            Check(logs != null, "found a big oak to fell");
            if (logs == null) return;
            int n = logs.Count;
            foreach (var (uses, where) in new[] { (1, "bottom"), (n / 2, "middle"), (n - 1, "top"), (n, "full"), (BalanceSettings.FlintAxeDurability, "fresh flint axe") })
            {
                var cut = TreeCut.Plan(logs, uses);
                var set = new HashSet<Vector3Int>(cut);
                int highestCut = int.MinValue, lowestLeft = int.MaxValue;
                foreach (var l in logs)
                    if (set.Contains(l)) highestCut = Mathf.Max(highestCut, l.y); else lowestLeft = Mathf.Min(lowestLeft, l.y);
                bool ok = cut.Count == Mathf.Min(uses, n) && set.Contains(logs[0]) && highestCut <= lowestLeft;
                Check(ok, "axe breaks at the " + where + " (" + uses + " uses left, " + n + " logs): cuts " + cut.Count + " logs from the bottom up, the rest stands");
            }
        }

        static void Sticks()
        {
            int leaf = 0, felled = 0, trials = 200000;
            var drops = new List<ItemStack>();
            for (int i = 0; i < trials; i++)
            {
                drops.Clear(); Mining.Drops(BlockType.Leaves, i, 600, i * 7, drops); leaf += drops.Count;
                drops.Clear(); Mining.LeafStick(i, 600, i * 7, BalanceSettings.FelledTreeStickChance, drops); felled += drops.Count;
            }
            float leafRate = leaf / (float)trials, felledRate = felled / (float)trials;
            Check(Mathf.Abs(leafRate - 0.0156f) < 0.003f, "sticks from leaves: " + (leafRate * 100f).ToString("F2") + "% (was 15.6%, now a tenth)");
            Check(Mathf.Abs(felledRate - 0.0156f) < 0.003f, "sticks from felled trees: " + (felledRate * 100f).ToString("F2") + "% (was 15.6%, now a tenth)");
            float keep = BalanceSettings.LeafStickChance;
            BalanceSettings.LeafStickChance = 0f;
            int none = 0;
            for (int i = 0; i < 5000; i++) { drops.Clear(); Mining.Drops(BlockType.Leaves, i, 600, i * 7, drops); none += drops.Count; }
            BalanceSettings.LeafStickChance = keep;
            Check(none == 0, "the leaf stick chance is read from BalanceSettings");
            drops.Clear(); Mining.Drops(BlockType.StonePebble, 0, 0, 0, drops);
            Check(drops.Count == 1 && drops[0].id == (ushort)BlockType.SoftStone && BlockInfo.IsPebble(BlockType.StonePebble), "a stone pebble is a pebble and gives one soft stone");
        }

        static void Count(WorldGenerator gen, int cx0, int cz0, int side, out int flint, out int stones, out int stonesWrong)
        {
            flint = stones = stonesWrong = 0;
            int S = Chunk.S;
            for (int cz = cz0; cz < cz0 + side; cz++)
                for (int cx = cx0; cx < cx0 + side; cx++)
                {
                    var c = new Chunk(cx, cz);
                    gen.Fill(c);
                    for (int z = 0; z < S; z++)
                        for (int x = 0; x < S; x++)
                        {
                            int g = c.GroundAt(x, z);
                            if (g + 1 >= Chunk.H) continue;
                            var b = (BlockType)c.Blocks[Chunk.Index(x, g + 1, z)];
                            if (b == BlockType.FlintPebble) flint++;
                            if (b != BlockType.StonePebble) continue;
                            stones++;
                            int wx = cx * S + x, wz = cz * S + z, reach = BalanceSettings.StonePebbleReach + 2;
                            bool dry = gen.Sample(wx, wz).Water < 0, water = false;
                            for (int dz = -reach; dz <= reach && !water; dz++)
                                for (int dx = -reach; dx <= reach && !water; dx++)
                                    if (gen.Sample(wx + dx, wz + dz).Water >= 0) water = true;
                            if (!dry || !water) stonesWrong++;
                        }
                }
        }

        static void World()
        {
            int cm = WorldSettings.ChunksPerSide / 2 - 6;
            float flintKeep = BalanceSettings.FlintChance, stoneKeep = BalanceSettings.StonePebbleChance;
            Count(new WorldGenerator(12345), cm, cm, 12, out int flint, out int stones, out int wrong);
            BalanceSettings.FlintChance = 400f;   // the old rate
            Count(new WorldGenerator(12345), cm, cm, 12, out int oldFlint, out _, out _);
            BalanceSettings.FlintChance = 0f; BalanceSettings.StonePebbleChance = 0f;
            Count(new WorldGenerator(12345), cm, cm, 12, out int noFlint, out int noStones, out _);
            BalanceSettings.FlintChance = flintKeep; BalanceSettings.StonePebbleChance = stoneKeep;
            float ratio = oldFlint > 0 ? flint / (float)oldFlint : 0f;
            Check(flint > 0 && ratio > 0.55f && ratio < 0.78f, "flint is a third rarer: " + flint + " now vs " + oldFlint + " at the old rate (" + (ratio * 100f).ToString("F0") + "%) around spawn");
            Check(noFlint == 0 && noStones == 0, "flint and stone pebble rates are read from BalanceSettings");
            Check(stones > 0 && wrong == 0, "stone pebbles lie on dry shore by rivers and lakes (" + stones + " around spawn, " + wrong + " away from water or in it)");

            // Tin is back in caves; cobaltine is still strip mining only.
            OreSettings.OreEntry tin = null, cob = null;
            foreach (var e in OreSettings.Current.Ores) { if (e.Ore == BlockType.TinOre) tin = e; if (e.Ore == BlockType.CobaltineOre) cob = e; }
            Check(tin != null && !tin.StripMineOnly && cob != null && cob.StripMineOnly, "tin may touch caves, cobaltine is still strip mining only (OreSettings)");
            var gen = new WorldGenerator(12345);
            int tinOpen = 0, cobOpen = 0;
            for (int i = 0; i < 40; i++)
            {
                var c = new Chunk(200 + i * 3, 300);
                gen.Fill(c);
                for (int y = 2; y < Chunk.H - 2; y++)
                    for (int z = 1; z < Chunk.S - 1; z++)
                        for (int x = 1; x < Chunk.S - 1; x++)
                        {
                            var b = BlockInfo.BaseOre((BlockType)c.Blocks[Chunk.Index(x, y, z)]);
                            if (b != BlockType.TinOre && b != BlockType.CobaltineOre) continue;
                            bool open = c.Blocks[Chunk.Index(x + 1, y, z)] == 0 || c.Blocks[Chunk.Index(x - 1, y, z)] == 0 || c.Blocks[Chunk.Index(x, y + 1, z)] == 0
                                     || c.Blocks[Chunk.Index(x, y - 1, z)] == 0 || c.Blocks[Chunk.Index(x, y, z + 1)] == 0 || c.Blocks[Chunk.Index(x, y, z - 1)] == 0;
                            if (!open) continue;
                            if (b == BlockType.TinOre) tinOpen++; else cobOpen++;
                        }
            }
            Check(tinOpen > 0 && cobOpen == 0, "tin shows in cave walls (" + tinOpen + " blocks in 40 chunks), cobaltine never does (" + cobOpen + ")");
        }
    }
}
