using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Autonomia.EditorTools
{
    /// <summary>The tier pass of 22 Dec 2026: names, tier 2 recipes, the motor, the chainsaw and the drill in dirt. -executeMethod Autonomia.EditorTools.TierPassTests.Run</summary>
    public static class TierPassTests
    {
        static bool ok;
        static void Check(bool pass, string what) { if (!pass) ok = false; Debug.Log("[TierPass] " + (pass ? "PASS " : "FAIL ") + what); }
        static ushort I(ItemId i) => (ushort)i;
        static float Time(BlockType b, ItemId tool) => Mining.BreakTime(b, I(tool), out float s, out _) ? s : float.PositiveInfinity;

        [MenuItem("Autonomia/Checks/Tier pass")]
        public static void Run()
        {
            ok = true;
            var names = new (ushort id, string name)[]
            {
                (I(ItemId.ElectronicCircuit), "Electronic circuit"), (I(ItemId.AdvancedCircuit), "Advanced electronic circuit"), (I(ItemId.IndustrialCircuit), "Industrial electronic circuit"),
                (I(ItemId.AdvancedIndustrialCircuit), "Advanced industrial electronic circuit"), (I(ItemId.BasicDrill), "Drill"), (I(ItemId.IndustrialDrill), "Advanced drill"), (I(ItemId.VoltiteDrill), "Voltite drill"),
                (I(ItemId.BatteryCell), "Battery cell"), (I(ItemId.NickelBatteryCell), "Industrial battery cell"), ((ushort)BlockType.BatteryBox, "Battery box"), ((ushort)BlockType.IndustrialBatteryBox, "Industrial battery box"),
                ((ushort)BlockType.SolarPanel, "Solar panel"), ((ushort)BlockType.IndustrialSolarPanel, "Industrial solar panel"), ((ushort)BlockType.AdvancedIndustrialSolarPanel, "Advanced industrial solar panel"),
                ((ushort)BlockType.AutoFarm, "Automatic farming block"), ((ushort)BlockType.IndustrialAutoFarm, "Industrial automatic farming block"), ((ushort)BlockType.AdvancedAutoFarm, "Tier 3 automatic farming block"),
                ((ushort)BlockType.Quarry, "Quarry"), ((ushort)BlockType.Crate, "Crate"), (I(ItemId.Motor), "Motor"), (I(ItemId.Chainsaw), "Chainsaw"),
            };
            foreach (var (id, name) in names) if (ItemInfo.Name(id) != name) Check(false, $"name of {id}: {ItemInfo.Name(id)}, should be {name}");
            Check(true, names.Length + " names follow the tier rule");
            var all = Recipes.All.Select(r => r.Output).Distinct().ToList();
            var twice = all.GroupBy(ItemInfo.Name).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
            Check(twice.Count == 0, "no two things you can make have the same name " + string.Join(", ", twice));

            // Tier 2 recipes: the plain metals of tier 1 may not be most of it.
            var plain = new HashSet<ushort> { I(ItemId.IronIngot), I(ItemId.IronPlate), I(ItemId.IronGear), I(ItemId.CopperIngot), I(ItemId.CopperPlate), I(ItemId.TinIngot), I(ItemId.TinPlate), I(ItemId.BronzeIngot),
                I(ItemId.BronzePlate), I(ItemId.BronzeCasing), I(ItemId.RefinedIronIngot), I(ItemId.RefinedIronPlate), I(ItemId.MachineCasing), I(ItemId.ElectronicCircuit), I(ItemId.AdvancedCircuit) };
            var may = new HashSet<ushort> { I(ItemId.Motor), I(ItemId.CopperCasing), I(ItemId.NickelWireCoil) };   // the motor and the casing are components, made of these on purpose
            foreach (var r in Recipes.All.Where(r => r.Tier == 2 && !may.Contains(r.Output)))
            {
                int n = 0, bad = 0;
                if (r.Pattern != null) foreach (var row in r.Pattern) foreach (char ch in row) { if (ch == '.' || ch == ' ') continue; n++; if (plain.Contains(r.Key[ch])) bad++; }
                else foreach (var i in r.Ingredients) { n++; if (plain.Contains(i)) bad++; }
                if (bad * 2 > n) Check(false, $"{ItemInfo.Name(r.Output)} is mostly tier 1 metal ({bad} of {n})");
            }
            Check(true, Recipes.All.Count(r => r.Tier == 2) + " tier 2 recipes looked at");

            // Can everything be made from the start? No recipe may need, down the line, itself.
            var makeable = new HashSet<ushort>();
            foreach (BlockType b in System.Enum.GetValues(typeof(BlockType))) if (!all.Contains((ushort)b)) makeable.Add((ushort)b);
            foreach (ItemId i in System.Enum.GetValues(typeof(ItemId))) if (!all.Contains(I(i)) && Recipes.Smelting.All(s => s.Output != I(i))) makeable.Add(I(i));
            foreach (var r in Recipes.All) if (r.Output == (ushort)BlockType.SoftStone) makeable.Add(r.Output);
            foreach (var b in new[] { BlockType.Dirt, BlockType.Stone, BlockType.HardStone }) makeable.Add((ushort)b);   // dug up; two halves also make one
            foreach (var i in new[] { ItemId.Stick, ItemId.Flint, ItemId.IronPebble }) makeable.Add(I(i));   // found lying about as well
            bool more = true;
            while (more)
            {
                more = false;
                foreach (var s in Recipes.Smelting) if (makeable.Contains(s.Input) && makeable.Add(s.Output)) more = true;
                foreach (var r in Recipes.All)
                {
                    if (makeable.Contains(r.Output)) continue;
                    bool can = r.Pattern != null ? r.Pattern.All(row => row.All(ch => ch == '.' || ch == ' ' || makeable.Contains(r.Key[ch]))) : r.Ingredients.All(makeable.Contains);
                    if (can) { makeable.Add(r.Output); more = true; }
                }
            }
            var stuck = all.Where(o => !makeable.Contains(o)).Select(ItemInfo.Name).ToList();
            Check(stuck.Count == 0, "everything can be made, nothing needs itself " + string.Join(", ", stuck));

            var motor = Recipes.All.First(r => r.Output == I(ItemId.Motor));
            var used = string.Concat(motor.Pattern).GroupBy(c => motor.Key[c]).ToDictionary(g => g.Key, g => g.Count());
            Check(used[I(ItemId.IronGear)] == 4 && used[I(ItemId.RefinedIronIngot)] == 4 && used[I(ItemId.DenseCopperCoil)] == 1, "motor: 4 gears, 4 refined iron, 1 dense copper coil");
            var saw = Recipes.All.First(r => r.Output == I(ItemId.Chainsaw));
            Check(saw.Key.Values.Contains(I(ItemId.Motor)) && saw.Key.Values.Contains(I(ItemId.NickelBatteryCell)) && saw.Key.Values.Contains(I(ItemId.BauxitePlate)), "chainsaw: a motor, a battery cell and bauxite");

            // The chainsaw.
            Check(ItemInfo.IsPoweredTool(I(ItemId.Chainsaw)) && ItemInfo.CapacityWh(I(ItemId.Chainsaw)) == Chainsaw.CapacityWh && !DrillModes.IsDrill(I(ItemId.Chainsaw)), "it runs on a battery and is no drill");
            var st = ItemStack.Of(ItemId.Chainsaw, 1);
            int empty = Combat.DamageOf(st); st.ChargeWh = 50f; int full = Combat.DamageOf(st);
            Check(full > Combat.WeaponDamage(I(ItemId.RubySword)) && empty < Combat.WeaponDamage(I(ItemId.FlintKnife)), $"it hits harder than the ruby sword ({full}), and hardly at all when empty ({empty})");
            Check(TreeCut.UsesLeft(st) == 50 && TreeCut.UsesLeft(ItemStack.Of(ItemId.Chainsaw, 1)) == 0, "one log for each Wh");
            Check(Time(BlockType.Log, ItemId.Chainsaw) < Time(BlockType.Log, ItemId.RubyAxe) * 0.6f && Time(BlockType.Planks, ItemId.Chainsaw) < Time(BlockType.Planks, ItemId.RubyAxe) * 0.6f,
                $"it cuts wood far faster than a ruby axe (log {Time(BlockType.Log, ItemId.Chainsaw):0.00} s, ruby axe {Time(BlockType.Log, ItemId.RubyAxe):0.00} s)");
            Check(float.IsInfinity(Time(BlockType.SoftStone, ItemId.Chainsaw)), "it cannot dig stone");
            Check(Mining.PowerCost(BlockType.Log, I(ItemId.Chainsaw)) == 1f && Mining.PowerCost(BlockType.Dirt, I(ItemId.Chainsaw)) == 0f, "it only uses power on wood");

            // The drill in loose ground.
            foreach (var b in new[] { BlockType.Dirt, BlockType.Sand, BlockType.Grass })
            {
                float hand = Time(b, ItemId.Coal), one = Time(b, ItemId.BasicDrill), two = Time(b, ItemId.IndustrialDrill), three = Time(b, ItemId.VoltiteDrill);
                Check(one < hand * 0.5f && two < one && three < two, $"drills dig {b} faster than your hands: {hand:0.00} s, drill {one:0.00}, advanced {two:0.00}, Voltite {three:0.00}");
            }
            Check(ItemIcons.TryGet(I(ItemId.Motor), out _) && ItemIcons.TryGet(I(ItemId.Chainsaw), out _), "motor and chainsaw have icons");
            Debug.Log("[TierPass] FINISHED " + (ok ? "PASSED" : "FAILED"));
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }
    }
}
