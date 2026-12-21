using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Autonomia.EditorTools
{
    /// <summary>
    /// The power system, measured: generator output, battery charge and discharge, solar output, power flowing
    /// into machines, and what happens with no power or an empty battery. Every check prints what it measured,
    /// so the log doubles as a report. Expected numbers come from the same constants the game uses.
    /// Run with the editor closed: -batchmode -nographics -executeMethod Autonomia.EditorTools.PowerTests.Run
    /// </summary>
    public static class PowerTests
    {
        static VoxelWorld world;
        static Machines machines;
        static int site;
        static readonly StringBuilder report = new StringBuilder();
        static int passed, failed;

        public static void Run()
        {
            if (!Application.isBatchMode || Application.isPlaying) throw new InvalidOperationException("Batch mode only");
            var root = new GameObject("Power test");
            bool ok = false;
            try
            {
                world = root.AddComponent<VoxelWorld>();
                machines = root.AddComponent<Machines>();
                typeof(Machines).GetMethod("Awake", System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic).Invoke(machines, null);
                world.Init(12345, null);
                passed = failed = 0;
                report.Clear();
                Verify();
                ok = failed == 0;
                Debug.Log("[PowerTests] " + passed + " passed, " + failed + " failed\n" + report);
                Debug.Log(ok ? "[PowerTests] PASSED" : "[PowerTests] FAILED");
            }
            catch (Exception ex) { Debug.LogError("[PowerTests] crashed: " + ex); }
            finally { UnityEngine.Object.DestroyImmediate(root); }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        static void Check(bool ok, string name, string measured)
        {
            if (ok) passed++; else failed++;
            report.Append(ok ? "  PASS  " : "  FAIL  ").Append(name).Append("   [").Append(measured).Append("]\n");
        }

        static bool Near(float a, float b, float tolerance = 0.02f) => Mathf.Abs(a - b) <= tolerance * Mathf.Max(1f, Mathf.Abs(b));

        // Each test gets its own spot high in the sky, far enough from the others that no two networks touch.
        static Vector3Int NextSite()
        {
            int i = site++;
            return new Vector3Int(5003 + (i % 6) * 10, Chunk.H - 12, 5003 + (i / 6) * 10);
        }

        static BlockEntity Put(Vector3Int p, BlockType t)
        {
            world.SetBlock(p.x, p.y, p.z, t);
            return machines.Get(p);
        }

        static void Run(float seconds) { for (int i = 0, n = Mathf.RoundToInt(seconds * 10f); i < n; i++) machines.Step(0.1f); }

        static void Verify()
        {
            float genW = Machines.GeneratorW, furnaceW = Machines.FurnaceW, solarW = Machines.SolarW;
            float batteryWh = Machines.BatteryWh, rateW = Machines.BatteryRateW;
            float copperTime = Machines.ElectricSmeltTime(ItemStack.Of(ItemId.CopperOreChunk));
            float coalSeconds = ItemInfo.FuelSeconds((ushort)ItemId.Coal);
            report.Append("Settings: generator ").Append(genW).Append(" W, furnace ").Append(furnaceW).Append(" W, solar ")
                  .Append(solarW).Append(" W, battery box ").Append(batteryWh).Append(" Wh at up to ").Append(rateW)
                  .Append(" W, copper wire ").Append(Machines.WireW).Append(" W, coal burns ").Append(coalSeconds)
                  .Append(" s, copper smelts in ").Append(copperTime.ToString("0.00")).Append(" s\n");

            // ---- generators ----------------------------------------------------------------------
            {
                var p = NextSite();
                var gen = Put(p, BlockType.Generator);
                var furnace = Put(p + Vector3Int.right, BlockType.ElectricFurnace);
                gen.Slots[0] = ItemStack.Of(ItemId.Coal, 2);
                furnace.Slots[0] = ItemStack.Of(ItemId.CopperOreChunk, 10);
                Run(1f);
                Check(Near(gen.Net.SupplyW, genW) && gen.Slots[0].count == 1, "a generator with coal and a furnace to run makes its full output",
                      $"{gen.Net.SupplyW:0} W made, {gen.Slots[0].count} coal left, fuel {gen.Fuel:0.0}/{gen.FuelMax:0} s");
                Check(Near(furnace.Progress, Mathf.Min(1f, genW / furnaceW)), "the furnace gets all the power it asks for",
                      $"{furnace.Progress:0.00} s of smelting in 1 s, network delivered {gen.Net.DeliveredW:0} W of {gen.Net.DemandW:0} W wanted");
                Run(copperTime * 3f);
                Check(furnace.Slots[1].count == 3, "smelting speed on generator power", $"{furnace.Slots[1].count} copper ingots after {1f + copperTime * 3f:0.0} s");
            }
            {
                var p = NextSite();
                var gen = Put(p, BlockType.Generator);
                gen.Slots[0] = ItemStack.Of(ItemId.Coal, 1);
                Run(5f);
                Check(gen.Slots[0].count == 1 && gen.Fuel <= 0f, "a generator with nothing to power does not burn its coal",
                      $"{gen.Slots[0].count} coal left, fuel {gen.Fuel:0.0} s, {gen.Net.SupplyW:0} W made");
            }
            {
                var p = NextSite();
                var gen = Put(p, BlockType.Generator);
                var furnace = Put(p + Vector3Int.right, BlockType.ElectricFurnace);
                gen.Slots[0] = ItemStack.Of(ItemId.Coal, 1);
                furnace.Slots[0] = ItemStack.Of(ItemId.CopperOreChunk, 1);
                Run(copperTime + 2f);
                float fuelAfter = gen.Fuel;
                Run(5f);
                Check(furnace.Slots[1].count == 1 && fuelAfter > 0f, "a lit coal keeps burning after the work is done (fuel is not saved)",
                      $"fuel {fuelAfter:0.0} s after the smelt, {gen.Fuel:0.0} s 5 s later");
            }
            {
                var p = NextSite();
                var gen = Put(p, BlockType.Generator);
                var furnace = Put(p + Vector3Int.right, BlockType.ElectricFurnace);
                gen.Slots[0] = ItemStack.Of(ItemId.Coal, 1);
                furnace.Slots[0] = ItemStack.Of(ItemId.CopperOreChunk, 64);
                Run(coalSeconds + 3f);
                float progress = furnace.Progress; int made = furnace.Slots[1].count;
                Run(3f);
                Check(gen.Fuel <= 0f && gen.Slots[0].IsEmpty && Near(furnace.Progress, progress) && furnace.Slots[1].count == made,
                      "a generator out of coal stops, and so does its furnace", $"{gen.Net.SupplyW:0} W made, {made} ingots, furnace progress kept at {furnace.Progress:0.00} s");
                int ingotsPerCoal = made;
                Check(ingotsPerCoal > 0, "copper smelted per coal in a generator-run furnace", ingotsPerCoal + " ingots per coal");
            }

            // ---- batteries -----------------------------------------------------------------------
            {
                var p = NextSite();
                var gen = Put(p, BlockType.Generator);
                var bat = Put(p + Vector3Int.right, BlockType.BatteryBox);
                gen.Slots[0] = ItemStack.Of(ItemId.Coal, 1);
                Run(10f);
                float expect = Mathf.Min(genW, rateW) * 10f / 3600f;
                Check(Near(bat.Energy, expect), "a battery box charges from spare generator power",
                      $"{bat.Energy:0.000} Wh after 10 s (expected {expect:0.000})");
            }
            {
                var p = NextSite();
                var gen = Put(p, BlockType.Generator);
                var furnace = Put(p + Vector3Int.right, BlockType.ElectricFurnace);
                var bat = Put(p + Vector3Int.left, BlockType.BatteryBox);
                gen.Slots[0] = ItemStack.Of(ItemId.Coal, 1);
                furnace.Slots[0] = ItemStack.Of(ItemId.CopperOreChunk, 64);
                Run(10f);
                float expect = Mathf.Max(0f, genW - furnaceW) * 10f / 3600f;
                Check(Near(bat.Energy, expect) && Near(furnace.Progress + furnace.Slots[1].count * copperTime, 10f, 0.03f),
                      "the furnace comes first, the battery gets what is left over",
                      $"battery {bat.Energy:0.000} Wh (expected {expect:0.000}), furnace ran at full speed");
            }
            {
                var p = NextSite();
                var gen = Put(p, BlockType.Generator);
                var bat = Put(p + Vector3Int.right, BlockType.BatteryBox);
                gen.Slots[0] = ItemStack.Of(ItemId.Coal, 3);
                bat.Energy = batteryWh - 0.5f;
                Run(10f);
                Check(Mathf.Approximately(bat.Energy, batteryWh), "a battery box stops at its capacity", $"{bat.Energy:0.000} of {batteryWh} Wh");
                gen.Fuel = 0f;
                Run(2f);
                Check(gen.Slots[0].count == 2 && gen.Fuel <= 0f, "a full battery does not make the generator burn more coal",
                      $"{gen.Slots[0].count} of 3 coal left after the battery filled");
            }
            {
                var p = NextSite();
                var bat = Put(p, BlockType.BatteryBox);
                var furnace = Put(p + Vector3Int.right, BlockType.ElectricFurnace);
                bat.Energy = batteryWh;
                furnace.Slots[0] = ItemStack.Of(ItemId.CopperOreChunk, 64);
                Run(10f);
                float used = batteryWh - bat.Energy, expect = Mathf.Min(furnaceW, rateW) * 10f / 3600f;
                Check(Near(used, expect) && furnace.Slots[1].count == Mathf.FloorToInt(10f / copperTime),
                      "a full battery box runs a furnace at full speed", $"{used:0.000} Wh used in 10 s (expected {expect:0.000}), {furnace.Slots[1].count} ingots");
                float hours = batteryWh / furnaceW;
                Check(hours > 0f, "how long a full battery runs one furnace", $"{hours * 60f:0.0} minutes, {hours * 3600f / copperTime:0} copper ingots");
            }
            {
                var p = NextSite();
                var bat = Put(p, BlockType.BatteryBox);
                var f1 = Put(p + Vector3Int.right, BlockType.ElectricFurnace);
                var f2 = Put(p + Vector3Int.left, BlockType.ElectricFurnace);
                var f3 = Put(p + Vector3Int.forward, BlockType.ElectricFurnace);
                bat.Energy = batteryWh;
                foreach (var f in new[] { f1, f2, f3 }) f.Slots[0] = ItemStack.Of(ItemId.CopperOreChunk, 64);
                Run(1f);
                float share = Mathf.Min(1f, rateW / (3f * furnaceW));
                Check(Near(bat.Net.DeliveredW, Mathf.Min(rateW, 3f * furnaceW)) && Near(f1.Progress, share),
                      "one battery box gives at most its rate", $"{bat.Net.DeliveredW:0} W delivered to 3 furnaces asking {3f * furnaceW:0} W, each runs at {f1.Progress:P0}");
            }
            {
                var p = NextSite();
                var bat = Put(p, BlockType.BatteryBox);
                var furnace = Put(p + Vector3Int.right, BlockType.ElectricFurnace);
                bat.Energy = 0f;
                furnace.Slots[0] = ItemStack.Of(ItemId.CopperOreChunk, 5);
                Run(5f);
                Check(bat.Energy == 0f && furnace.Progress == 0f && furnace.Slots[0].count == 5 && bat.Net.DeliveredW == 0f,
                      "an empty battery gives nothing: the furnace waits, nothing goes negative",
                      $"battery {bat.Energy} Wh, furnace progress {furnace.Progress}, {furnace.Slots[0].count} ore left");
                bat.Energy = 0.2f;
                Run(5f);
                float expect = 0.2f * 3600f / furnaceW;
                Check(bat.Energy == 0f && Near(furnace.Progress, expect, 0.05f), "a nearly empty battery gives its last watt-hours, then stops",
                      $"furnace ran {furnace.Progress:0.00} s on 0.2 Wh (expected {expect:0.00} s)");
            }
            {
                var p = NextSite();
                var gen = Put(p, BlockType.Generator);
                var bat = Put(p + Vector3Int.right, BlockType.BatteryBox);
                var furnace = Put(p + Vector3Int.right * 2, BlockType.ElectricFurnace);
                gen.Slots[0] = ItemStack.Of(ItemId.Coal, 1);
                bat.Energy = 1f;
                furnace.Slots[0] = ItemStack.Of(ItemId.CopperOreChunk, 64);
                Run(coalSeconds + 1f);
                float before = bat.Energy;
                Run(1f);
                Check(Near(furnace.Net.DeliveredW, Mathf.Min(furnaceW, rateW)) && bat.Energy < before,
                      "when the coal runs out the battery takes over at once", $"{furnace.Net.DeliveredW:0} W delivered, battery {before:0.000} -> {bat.Energy:0.000} Wh");
            }
            {
                // Saved worlds: a battery holding more than the box can take (after a capacity change).
                var p = NextSite();
                var bat = Put(p, BlockType.BatteryBox);
                bat.Energy = batteryWh * 3f;
                var saved = machines.Export();
                machines.Import(saved);
                bat = machines.Get(p);
                Run(0.2f);
                Check(bat.Energy <= batteryWh + 0.001f, "a loaded battery never holds more than its capacity", $"{bat.Energy:0.0} Wh in a {batteryWh} Wh box after loading");
            }
            {
                var p = NextSite();
                var bat = Put(p, BlockType.BatteryBox);
                bat.Energy = batteryWh;
                bat.Slots[0] = ItemStack.Of(ItemId.IndustrialDrill);
                Run(10f);
                float got = bat.Slots[0].ChargeWh;
                Check(got > 0f && Near(batteryWh - bat.Energy, got, 0.01f), "a battery box charges a drill in its slot (energy is moved, not made)",
                      $"drill {got:0.000} Wh in 10 s = {got * 360f:0} W, battery lost {batteryWh - bat.Energy:0.000} Wh");
                bat.Slots[0].ChargeWh = ItemInfo.CapacityWh((ushort)ItemId.IndustrialDrill) - 0.01f;
                float e0 = bat.Energy;
                Run(2f);
                Check(Near(bat.Slots[0].ChargeWh, ItemInfo.CapacityWh((ushort)ItemId.IndustrialDrill)) && Near(e0 - bat.Energy, 0.01f, 0.2f),
                      "a full drill takes no more", $"drill {bat.Slots[0].ChargeWh:0.000} Wh, battery lost {e0 - bat.Energy:0.0000} Wh");
            }

            // ---- solar ---------------------------------------------------------------------------
            {
                var p = NextSite();
                var sun = Put(p, BlockType.SolarPanel);
                var furnace = Put(p + Vector3Int.right, BlockType.ElectricFurnace);
                furnace.Slots[0] = ItemStack.Of(ItemId.CopperOreChunk, 5);
                Run(10f);
                Check(Near(sun.Net.SupplyW, solarW) && Near(furnace.Progress, 10f * solarW / furnaceW),
                      "a solar panel in full sun makes its output; a furnace on it runs slower instead of stopping",
                      $"{sun.Net.SupplyW:0} W made, furnace did {furnace.Progress:0.00} s of work in 10 s ({solarW / furnaceW:P0} speed)");
            }
            {
                var p = NextSite();
                var sun = Put(p, BlockType.SolarPanel);
                var bat = Put(p + Vector3Int.right, BlockType.BatteryBox);
                Run(10f);
                float expect = solarW * 10f / 3600f;
                Check(Near(bat.Energy, expect), "a solar panel charges a battery box", $"{bat.Energy:0.0000} Wh in 10 s (expected {expect:0.0000})");
                Check(true, "a full battery box from one solar panel", $"{batteryWh / solarW:0.0} hours of full sun");
            }
            {
                var p = NextSite();
                var sun = Put(p, BlockType.SolarPanel);
                var gen = Put(p + Vector3Int.right, BlockType.Generator);
                var furnace = Put(p + Vector3Int.left, BlockType.ElectricFurnace);
                gen.Slots[0] = ItemStack.Of(ItemId.Coal, 1);
                furnace.Slots[0] = ItemStack.Of(ItemId.CopperOreChunk, 64);
                Run(1f);
                Check(Near(sun.Net.SupplyW, solarW + genW) && gen.Slots[0].IsEmpty, "sun and generator add up; the generator burns when the sun is not enough",
                      $"{sun.Net.SupplyW:0} W made");
            }
            {
                var p = NextSite();
                var sun = Put(p, BlockType.SolarPanel);
                var gen = Put(p + Vector3Int.right, BlockType.Generator);
                var bat = Put(p + Vector3Int.left, BlockType.BatteryBox);
                gen.Slots[0] = ItemStack.Of(ItemId.Coal, 1);
                bat.Energy = batteryWh;
                Run(2f);
                Check(gen.Slots[0].count == 1, "a full battery and nothing to run: the generator stays cold", $"{gen.Slots[0].count} coal left");
            }

            // ---- no power, wires -----------------------------------------------------------------
            {
                var p = NextSite();
                var furnace = Put(p, BlockType.ElectricFurnace);
                furnace.Slots[0] = ItemStack.Of(ItemId.CopperOreChunk, 5);
                Run(5f);
                Check(furnace.Progress == 0f && furnace.Slots[0].count == 5 && furnace.Slots[1].IsEmpty, "a furnace with no power does nothing and keeps its ore",
                      $"progress {furnace.Progress}, {furnace.Slots[0].count} ore");
                var gen = Put(p + Vector3Int.right * 3, BlockType.Generator);
                gen.Slots[0] = ItemStack.Of(ItemId.Coal, 1);
                Run(2f);
                Check(furnace.Progress == 0f && gen.Slots[0].count == 1, "a generator two blocks away (no wire) does not power it",
                      $"progress {furnace.Progress}, generator kept its coal: {gen.Slots[0].count == 1}");
                Put(p + Vector3Int.right, BlockType.CopperWire);
                Put(p + Vector3Int.right * 2, BlockType.CopperWire);
                Run(1f);
                Check(furnace.Progress > 0.9f && gen.Net == furnace.Net, "joined by copper wire, it runs", $"progress {furnace.Progress:0.00} s after 1 s");
            }
            {
                var p = NextSite();
                var gens = new List<BlockEntity>();
                for (int i = 0; i < 3; i++)
                {
                    var g = Put(p + new Vector3Int(i, 0, 0), BlockType.Generator);
                    g.Slots[0] = ItemStack.Of(ItemId.Coal, 1);
                    gens.Add(g);
                }
                Put(p + new Vector3Int(3, 0, 0), BlockType.CopperWire);
                var furnaces = new List<BlockEntity>();
                for (int i = 0; i < 4; i++)
                {
                    var f = Put(p + new Vector3Int(4 + i, 0, 0), BlockType.ElectricFurnace);
                    f.Slots[0] = ItemStack.Of(ItemId.CopperOreChunk, 64);
                    furnaces.Add(f);
                }
                Run(1f);
                var n = furnaces[0].Net;
                Check(Near(n.DeliveredW, Mathf.Min(Machines.WireW, Mathf.Min(3 * genW, 4 * furnaceW))) && n == gens[0].Net,
                      "copper wire caps what the network can carry", $"{n.SupplyW:0} W made, {n.DemandW:0} W wanted, {n.DeliveredW:0} W delivered (wire {Machines.WireW} W)");
                world.SetBlock(p.x + 3, p.y, p.z, BlockType.InsulatedCopperWire);
                Run(1f);
                n = furnaces[0].Net;
                Check(Near(n.DeliveredW, Mathf.Min(Machines.InsulatedWireW, Mathf.Min(3 * genW, 4 * furnaceW))), "insulated wire carries more",
                      $"{n.DeliveredW:0} W delivered (insulated {Machines.InsulatedWireW} W)");
            }
            PowerPassChecks();
        }

        static Recipe Craft(int size, params object[] cells)
        {
            var g = new ItemStack[size * size];
            for (int i = 0; i < cells.Length && i < g.Length; i++)
            {
                if (cells[i] == null) continue;
                g[i] = ItemStack.Of(cells[i] is ItemId item ? (ushort)item : (ushort)(BlockType)cells[i]);
            }
            return Recipes.Match(g, size);
        }

        static bool Makes(Recipe r, ItemId id, int count) => r != null && r.Output == (ushort)id && r.Count == count;
        static bool Makes(Recipe r, BlockType id, int count) => r != null && r.Output == (ushort)id && r.Count == count;

        /// <summary>Oliver's power pass (parts 2 to 9): numbers, machines, recipes and the progression chain.</summary>
        static void PowerPassChecks()
        {
            report.Append("Power pass:\n");
            // ---- part 2: batteries ---------------------------------------------------------------
            Check(Near(PowerSettings.BatteryWh, 670f, 0.001f) && Near(PowerSettings.IndustrialBatteryWh, 2.5f * 670f, 0.001f) &&
                  Machines.CapacityWh(BlockType.BatteryBox) == PowerSettings.BatteryWh && Machines.CapacityWh(BlockType.IndustrialBatteryBox) == PowerSettings.IndustrialBatteryWh,
                  "battery box 33% smaller than the original 1000 Wh, industrial battery box 2.5 x the battery box (Oliver, 21 Dec 2026)",
                  $"{Machines.CapacityWh(BlockType.BatteryBox):0} Wh and {Machines.CapacityWh(BlockType.IndustrialBatteryBox):0} Wh");
            {
                var p = NextSite();
                var gen = Put(p, BlockType.Generator);
                var ind = Put(p + Vector3Int.right, BlockType.IndustrialBatteryBox);
                var box = Put(p + Vector3Int.left, BlockType.BatteryBox);
                gen.Slots[0] = ItemStack.Of(ItemId.Coal, 8);
                ind.Energy = PowerSettings.IndustrialBatteryWh - 0.3f;
                box.Energy = PowerSettings.BatteryWh - 0.3f;
                Run(5f);
                Check(Mathf.Approximately(ind.Energy, PowerSettings.IndustrialBatteryWh) && Mathf.Approximately(box.Energy, PowerSettings.BatteryWh) &&
                      Near(ind.Net.StorageWh, PowerSettings.BatteryWh + PowerSettings.IndustrialBatteryWh),
                      "each battery box fills to its own capacity; the network counts both",
                      $"industrial {ind.Energy:0.0} Wh, battery box {box.Energy:0.0} Wh, network {ind.Net.StoredWh:0.0} / {ind.Net.StorageWh:0} Wh");
                world.SetBlock(p.x, p.y, p.z, BlockType.ElectricFurnace);
                var furnace = machines.Get(p);
                furnace.Slots[0] = ItemStack.Of(ItemId.CopperOreChunk, 64);
                float before = ind.Energy + box.Energy;
                Run(10f);
                float used = before - ind.Energy - box.Energy;
                Check(Near(used, furnaceWh(10f), 0.02f), "the industrial battery box runs machines like the battery box", $"{used:0.000} Wh used in 10 s");
                ind.Energy = 99999f;
                var json = JsonUtility.ToJson(new SaveData { machines = machines.Export() });
                machines.Import(JsonUtility.FromJson<SaveData>(json).machines);
                Check(machines.Get(p + Vector3Int.right).Energy <= PowerSettings.IndustrialBatteryWh, "a loaded industrial battery box is clamped to its capacity",
                      $"{machines.Get(p + Vector3Int.right).Energy:0.0} Wh");
            }
            Check(Makes(Craft(3, ItemId.BauxitePlate, ItemId.CopperCasing, ItemId.BauxitePlate, BlockType.GoldCable, ItemId.BronzeCasing, BlockType.GoldCable,
                  ItemId.NickelBatteryCell, ItemId.NickelBatteryCell, ItemId.NickelBatteryCell), BlockType.IndustrialBatteryBox, 1),
                  "industrial battery box uses three nickel cells, casings, bauxite plates and gold cables", "recipe matches");
            Check(Makes(Craft(3, null, BlockType.CopperWire, null, ItemId.RefinedIronPlate, ItemId.NickelWireCoil, ItemId.RefinedIronPlate),
                  ItemId.NickelBatteryCell, 1) && Recipes.SmeltFor((ushort)BlockType.NickelOre)?.Output == (ushort)ItemId.NickelIngot,
                  "nickel battery cell and nickel ore processing", "recipe matches");

            // ---- part 3: crank and grinder -------------------------------------------------------
            Check(Makes(Craft(2, ItemId.Stick, ItemId.IronPlate, ItemId.IronPlate, ItemId.Stick), BlockType.Crank, PowerSettings.CrankMade),
                  "crank: 2 sticks and 2 iron plates (any order, fits the inventory grid)", "recipe matches");
            {
                var p = NextSite();
                var grinder = Put(p, BlockType.Grinder);
                var crankPos = p + Vector3Int.up;
                Put(crankPos, BlockType.Crank);
                int clicks = PowerSettings.CrankClicksPerTurn * PowerSettings.GrinderTurnsPerItem;
                Check(machines.TurnCrank(crankPos) == Machines.CrankTurn.Empty && grinder.Progress == 0f, "a crank on an empty grinder turns but grinds nothing", "no progress");
                grinder.Slots[0] = ItemStack.Of(ItemId.IronIngot, 2);
                bool early = true;
                for (int i = 0; i < clicks - 1; i++) early &= machines.TurnCrank(crankPos) == Machines.CrankTurn.Turned;
                Run(1f);
                Check(early && grinder.Slots[0].count == 2 && grinder.Slots[1].IsEmpty, "before a full turn the ingot does nothing",
                      $"{clicks - 1} clicks = {(clicks - 1) * 360 / PowerSettings.CrankClicksPerTurn} degrees, still {grinder.Slots[0].count} ingots, no dust");
                var last = machines.TurnCrank(crankPos);
                Check(last == Machines.CrankTurn.Ground && grinder.Slots[0].count == 1 && grinder.Slots[1].id == (ushort)ItemId.IronDust && grinder.Slots[1].count == PowerSettings.GrinderDust,
                      "one full turn of the crank grinds one ingot into dust", $"{clicks} clicks of {360 / PowerSettings.CrankClicksPerTurn} degrees: {grinder.Slots[1].count} {ItemInfo.Name(grinder.Slots[1].id)}");
                // Half a turn, then the ingot is taken out: the next ingot needs a whole turn of its own.
                grinder.Slots[1] = default;
                machines.TurnCrank(crankPos); machines.TurnCrank(crankPos);
                grinder.Slots[0] = default;
                Run(0.5f);
                grinder.Slots[0] = ItemStack.Of(ItemId.CopperIngot);
                for (int i = 0; i < clicks - 1; i++) machines.TurnCrank(crankPos);
                Check(grinder.Slots[0].id == (ushort)ItemId.CopperIngot && grinder.Slots[1].IsEmpty, "taking the ingot out starts the turn again",
                      $"progress {grinder.Progress} of {clicks} clicks after {clicks - 1} more");
                machines.TurnCrank(crankPos);
                Check(grinder.Slots[0].IsEmpty && grinder.Slots[1].id == (ushort)ItemId.CopperDust, "... and grinds on its own full turn", ItemInfo.Name(grinder.Slots[1].id));
                // The output must have room: tin dust does not go on copper dust.
                grinder.Slots[0] = ItemStack.Of(ItemId.TinIngot);
                for (int i = 0; i < clicks; i++) machines.TurnCrank(crankPos);
                Check(grinder.Slots[0].id == (ushort)ItemId.TinIngot && grinder.Slots[1].id == (ushort)ItemId.CopperDust && grinder.Progress == 0,
                      "with other dust in the output the grinder waits (nothing is lost)", $"tin ingot still in: {grinder.Slots[0].id == (ushort)ItemId.TinIngot}");
                grinder.Slots[1] = default;
                foreach (var (ingot, dust) in new[] { (ItemId.CopperIngot, ItemId.CopperDust), (ItemId.TinIngot, ItemId.TinDust), (ItemId.BronzeIngot, ItemId.BronzeDust),
                                                      (ItemId.RefinedIronIngot, ItemId.RefinedIronDust), (ItemId.Coal, ItemId.CoalDust) })
                {
                    grinder.Slots[0] = ItemStack.Of(ingot); grinder.Slots[1] = default; grinder.Progress = 0;
                    for (int i = 0; i < clicks; i++) machines.TurnCrank(crankPos);
                    Check(grinder.Slots[1].id == (ushort)dust, "the grinder makes " + ItemInfo.Name((ushort)dust) + " from " + ItemInfo.Name((ushort)ingot), "ok");
                }
                Check(!Machines.ProcessResult(BlockType.Grinder, (ushort)ItemId.IronOreChunk, out _, out _) && Inventory.Accepts(grinder, 0, (ushort)ItemId.IronIngot) &&
                      !Inventory.Accepts(grinder, 0, (ushort)BlockType.Dirt), "the grinder takes ingots (and coal), not ore or dirt", "slot filter");
                grinder.Slots[0] = ItemStack.Of(ItemId.IronIngot); grinder.Slots[1] = default; grinder.Progress = 0;
                machines.TurnCrank(crankPos); machines.TurnCrank(crankPos);
                var json = JsonUtility.ToJson(new SaveData { machines = machines.Export() });
                machines.Import(JsonUtility.FromJson<SaveData>(json).machines);
                grinder = machines.Get(p);
                Check(grinder.Progress == 2 && grinder.Slots[0].id == (ushort)ItemId.IronIngot, "a half-turned grinder keeps its turn through saving", $"progress {grinder.Progress}");
                var away = NextSite();
                Put(away, BlockType.Crank);
                Check(machines.TurnCrank(away) == Machines.CrankTurn.NoGrinder, "a crank that is not on a grinder does nothing", "NoGrinder");
            }

            // ---- part 4 and 6: dusts, bronze, refined iron, smelting -----------------------------
            Check(Makes(Craft(2, ItemId.TinDust, ItemId.CopperDust), ItemId.BronzeDust, PowerSettings.BronzeDustMade), "1 tin dust + 1 copper dust = 1 bronze dust", "recipe matches");
            Check(Makes(Craft(2, ItemId.IronDust, null, ItemId.CoalDust), ItemId.RefinedIronDust, PowerSettings.RefinedIronDustMade), "coal dust + iron dust = refined iron dust", "recipe matches");
            foreach (var (dust, ingot) in new[] { (ItemId.IronDust, ItemId.IronIngot), (ItemId.CopperDust, ItemId.CopperIngot), (ItemId.TinDust, ItemId.TinIngot),
                                                  (ItemId.BronzeDust, ItemId.BronzeIngot), (ItemId.RefinedIronDust, ItemId.RefinedIronIngot) })
            {
                var r = Recipes.SmeltFor((ushort)dust);
                Check(r != null && r.Output == (ushort)ingot && !r.ElectricOnly, ItemInfo.Name((ushort)dust) + " smelts into " + ItemInfo.Name((ushort)ingot) + " (kiln or electric furnace)",
                      r == null ? "no recipe" : $"{r.Heat} heat");
            }
            Check(Recipes.SmeltFor((ushort)ItemId.CoalDust) == null, "coal dust has no ingot, so it does not smelt", "assumption");
            Check(Makes(Craft(3, ItemId.BronzePlate, ItemId.BronzePlate, ItemId.BronzePlate, ItemId.BronzePlate, ItemId.Stick, ItemId.BronzePlate, ItemId.BronzePlate, ItemId.BronzePlate, ItemId.BronzePlate),
                  ItemId.BronzeCasing, 1), "8 bronze plates and a stick make a bronze casing", "recipe matches");
            Check(Anvil.Plate((ushort)ItemId.BronzeIngot) == ItemId.BronzePlate && Anvil.Plate((ushort)ItemId.RefinedIronIngot) == ItemId.RefinedIronPlate,
                  "bronze and refined iron ingots make plates on the anvil", "anvil");

            // ---- part 5: macerator -----------------------------------------------------------------
            Check(Makes(Craft(3, ItemId.Flint, ItemId.Flint, ItemId.Flint), BlockType.Macerator, 1),
                  "macerator: 3 flint in a row (Oliver, 20 Dec 2026)", "FFF");
            Check(Makes(Craft(3, BlockType.InsulatedCopperWire, BlockType.InsulatedCopperWire, BlockType.InsulatedCopperWire, ItemId.TinWireCoil, ItemId.RefinedIronPlate, ItemId.TinWireCoil,
                  BlockType.InsulatedCopperWire, BlockType.InsulatedCopperWire, BlockType.InsulatedCopperWire), ItemId.IndustrialCircuit, 1),
                  "industrial electronic circuit: tin coils and a refined iron plate", "recipe matches");
            {
                var p = NextSite();
                var mac = Put(p, BlockType.Macerator);
                mac.Slots[0] = ItemStack.Of(ItemId.IronOreChunk, 3);
                Run(3f);
                Check(mac.Progress == 0f && mac.Slots[1].IsEmpty, "a macerator with no power does nothing", $"progress {mac.Progress}");
                var bat = Put(p + Vector3Int.right, BlockType.BatteryBox);
                bat.Energy = PowerSettings.BatteryWh;
                Run(PowerSettings.MaceratorSeconds + 0.3f);
                Check(mac.Slots[1].id == (ushort)ItemId.IronDust && mac.Slots[1].count == PowerSettings.MaceratorDust && mac.Slots[0].count == 2,
                      "a powered macerator turns 1 ore into 2 dust, slowly", $"{mac.Slots[1].count} iron dust after {PowerSettings.MaceratorSeconds:0} s at {PowerSettings.MaceratorW:0} W");
                Check(Near(PowerSettings.BatteryWh - bat.Energy, PowerSettings.MaceratorW * (PowerSettings.MaceratorSeconds + 0.3f) / 3600f, 0.03f), "it draws its rated power",
                      $"{PowerSettings.BatteryWh - bat.Energy:0.00} Wh used");
                mac.Slots[0] = ItemStack.Of(ItemId.Coal); mac.Slots[1] = default; mac.Progress = 0;
                Run(PowerSettings.MaceratorSeconds + 0.3f);
                Check(mac.Slots[1].id == (ushort)ItemId.CoalDust && mac.Slots[1].count == 2, "the macerator crushes coal into 2 coal dust", $"{mac.Slots[1].count}");
                Check(!Inventory.Accepts(mac, 0, (ushort)ItemId.IronIngot) && Inventory.Accepts(mac, 0, (ushort)ItemId.TinOreChunk), "the macerator takes ore, not ingots", "slot filter");
            }

            // ---- part 7: generators --------------------------------------------------------------
            Check(Near(PowerSettings.GeneratorW, 2000f * 1.5f) && Near(PowerSettings.FurnaceSpeed, 1.5f), "generators make 50% more and their furnaces smelt 50% faster",
                  $"{PowerSettings.GeneratorW:0} W, copper {Machines.ElectricSmeltTime(ItemStack.Of(ItemId.CopperOreChunk)):0.00} s (was {10f * 0.56f:0.00} s)");

            // ---- part 8: solar panels --------------------------------------------------------------
            Check(Makes(Craft(3, ItemId.SiliconWafer, ItemId.SiliconWafer, ItemId.SiliconWafer, ItemId.ThinCarbonPlating, ItemId.ThinCarbonPlating, ItemId.ThinCarbonPlating,
                  ItemId.ElectronicCircuit, BlockType.Generator, ItemId.ElectronicCircuit), BlockType.SolarPanel, 1), "solar panel: wafers on top, carbon plating in the middle, circuits and a generator below", "recipe matches");
            Check(Makes(Craft(2, ItemId.CoalDust, null, ItemId.CoalDust), ItemId.ThinCarbonPlating, PowerSettings.ThinCarbonPlatingMade) &&
                  Craft(2, ItemId.CoalDust, ItemId.CoalDust) == null, "thin carbon plating: 2 coal dust stacked (side by side makes nothing)", "recipe matches");
            Check(Makes(Craft(3, BlockType.SolarPanel, BlockType.SolarPanel, BlockType.SolarPanel, ItemId.IndustrialCircuit, ItemId.BronzeCasing, ItemId.IndustrialCircuit,
                  BlockType.SolarPanel, BlockType.SolarPanel, BlockType.SolarPanel), BlockType.IndustrialSolarPanel, 1), "industrial solar panel: 6 solar panels, a bronze casing, 2 industrial circuits", "recipe matches");
            {
                var p = NextSite();
                var sun = Put(p, BlockType.IndustrialSolarPanel);
                var bat = Put(p + Vector3Int.right, BlockType.BatteryBox);
                Run(10f);
                float six = 6f * PowerSettings.SolarW;
                Check(Near(sun.Net.SupplyW, six * 1.25f) && Near(bat.Energy, six * 1.25f * 10f / 3600f), "the industrial solar panel makes 25% more than its 6 solar panels",
                      $"{sun.Net.SupplyW:0} W in full sun (6 panels: {six:0} W)");
            }

            // ---- part 9: ingot smasher -----------------------------------------------------------
            Check(Makes(Craft(3, ItemId.IronPlate, ItemId.ElectronicCircuit, ItemId.IronPlate, ItemId.IronGear, ItemId.MachineCasing, ItemId.IronGear, null, BlockType.Anvil), BlockType.IngotSmasher, 1),
                  "ingot smasher: the pump pattern with an anvil underneath", "PEP / GMG / .A.");
            {
                var p = NextSite();
                var sm = Put(p, BlockType.IngotSmasher);
                sm.Slots[0] = ItemStack.Of(ItemId.IronIngot, 2);
                Run(2f);
                Check(sm.Progress == 0f, "an ingot smasher with no power does nothing", $"progress {sm.Progress}");
                var sun = Put(p + Vector3Int.right, BlockType.SolarPanel);
                Run(PowerSettings.SmasherSeconds);
                float expect = PowerSettings.SmasherSeconds * Mathf.Min(1f, PowerSettings.SolarW / PowerSettings.SmasherW);
                Check(sm.Slots[1].IsEmpty && Near(sm.Progress, expect, 0.05f), "short of power it runs slower instead of stopping", $"{sm.Progress:0.00} s of work in {PowerSettings.SmasherSeconds} s on one solar panel");
                var bat = Put(p + Vector3Int.left, BlockType.BatteryBox);
                bat.Energy = PowerSettings.BatteryWh;
                Run(PowerSettings.SmasherSeconds);
                Check(sm.Slots[1].id == (ushort)ItemId.IronPlate && sm.Slots[1].count == PowerSettings.SmasherPlates, "a powered ingot smasher presses an ingot into a plate", $"{sm.Slots[1].count} iron plate");
                Check(Inventory.Accepts(sm, 0, (ushort)ItemId.BronzeIngot) && !Inventory.Accepts(sm, 0, (ushort)ItemId.IronOreChunk), "it takes every ingot the anvil takes", "slot filter");
            }

            // ---- blocks are complete -------------------------------------------------------------
            foreach (var b in new[] { BlockType.IndustrialBatteryBox, BlockType.Crank, BlockType.Macerator, BlockType.IngotSmasher, BlockType.IndustrialSolarPanel, BlockType.Grinder, BlockType.GridMonitor })
            {
                bool tiles = true;
                for (int f = 0; f < 4; f++) tiles &= BlockInfo.Tile(b, f) >= 0 && BlockInfo.Tile(b, f) < BlockInfo.TileCount;
                Check(tiles && Machines.IsEntityBlock(b) && !ItemInfo.Name((ushort)b).Contains("Industrial" + "B") && ItemIcons.TryGet((ushort)b, out _),
                      ItemInfo.Name((ushort)b) + " is a working block (entity, textures, icon)", $"tiles {BlockInfo.Tile(b, 0)}/{BlockInfo.Tile(b, 2)} of {BlockInfo.TileCount}");
            }

            GridMonitorChecks();
            ProgressionCheck();
        }

        /// <summary>
        /// The grid monitor: its recipe and parts, the three sections adding up to the grid line in every case (surplus,
        /// short of power, on batteries), that it never changes the grid, and that the report a joined friend gets is the same.
        /// </summary>
        static void GridMonitorChecks()
        {
            report.Append("Grid monitor:\n");
            var R = ItemId.RefinedIronPlate;
            Check(Makes(Craft(3, R, ItemId.IndustrialCircuit, R, R, ItemId.BauxiteCasing, R, R, ItemId.GoldCoil, R), BlockType.GridMonitor, 1),
                  "grid monitor: a bauxite plate casing, an industrial circuit, a gold coil and 6 refined iron plates", "PEP / PMP / PGP");
            var B = ItemId.BauxitePlate;
            Check(Makes(Craft(3, B, B, B, B, ItemId.Stick, B, B, B, B), ItemId.BauxiteCasing, 1), "bauxite plate casing: 8 bauxite plates around a stick, like the bronze casing", "recipe matches");
            Check(Makes(Craft(3, null, ItemId.GoldPlate, null, ItemId.GoldPlate, ItemId.CopperCoil, ItemId.GoldPlate, null, ItemId.GoldPlate), ItemId.GoldCoil, 1),
                  "gold coil: 4 gold plates around a copper coil", "recipe matches");
            Check(Recipes.SmeltFor((ushort)BlockType.BauxiteOre)?.Output == (ushort)ItemId.BauxiteIngot && Anvil.Plate((ushort)ItemId.BauxiteIngot) == ItemId.BauxitePlate &&
                  Machines.ProcessResult(BlockType.IngotSmasher, (ushort)ItemId.BauxiteIngot, out var smashed, out _) && smashed == (ushort)ItemId.BauxitePlate,
                  "bauxite ore smelts into an ingot; the anvil and the ingot smasher make the plate", "smelt + anvil + smasher");
            Check(Machines.IsPowerBlock(BlockType.GridMonitor) && Machines.IsEntityBlock(BlockType.GridMonitor) && ItemIcons.TryGet((ushort)BlockType.GridMonitor, out _) &&
                  ItemBook.Catalogue().Contains((ushort)BlockType.GridMonitor), "the grid monitor joins power networks, has an icon and is in the item browser",
                  $"tiles {BlockInfo.Tile(BlockType.GridMonitor, 0)}/{BlockInfo.Tile(BlockType.GridMonitor, 3)}/{BlockInfo.Tile(BlockType.GridMonitor, 2)} of {BlockInfo.TileCount}");

            // A network with everything: generator, solar, industrial solar, two batteries, two furnaces (one idle), a macerator.
            BlockEntity mon = null;
            BlockEntity Build(Vector3Int p, bool withMonitor, float batteryWh, bool coal)
            {
                var gen = Put(p, BlockType.Generator);
                if (coal) gen.Slots[0] = ItemStack.Of(ItemId.Coal, 4);
                Put(p + new Vector3Int(1, 0, 0), BlockType.SolarPanel);
                Put(p + new Vector3Int(2, 0, 0), BlockType.IndustrialSolarPanel);
                Put(p + new Vector3Int(0, 0, 1), BlockType.BatteryBox).Energy = batteryWh;
                Put(p + new Vector3Int(1, 0, 1), BlockType.IndustrialBatteryBox).Energy = batteryWh;
                Put(p + new Vector3Int(2, 0, 1), BlockType.ElectricFurnace).Slots[0] = ItemStack.Of(ItemId.CopperOreChunk, 64);
                Put(p + new Vector3Int(3, 0, 1), BlockType.ElectricFurnace);   // nothing to smelt: idle
                Put(p + new Vector3Int(3, 0, 0), BlockType.Macerator).Slots[0] = ItemStack.Of(ItemId.IronOreChunk, 64);
                if (withMonitor) mon = Put(p + new Vector3Int(0, 1, 0), BlockType.GridMonitor);
                return gen;
            }
            void Totals(GridReport g, string when)
            {
                Check(g.connected && Near(g.ProducedW, g.supplyW, 0.001f) && Near(g.UsedW, g.deliveredW, 0.001f) && Near(g.HeldWh, g.storedWh, 0.001f) &&
                      Near(g.HoldableWh, g.storageWh, 0.001f) && Near(Wanted(g), g.demandW, 0.001f),
                      "grid monitor totals match the grid line " + when,
                      $"made {g.ProducedW:0.0} / supply {g.supplyW:0.0} W, used {g.UsedW:0.0} / delivered {g.deliveredW:0.0} W, wanted {Wanted(g):0} / demand {g.demandW:0} W, " +
                      $"stored {g.HeldWh:0.00} / {g.storedWh:0.00} Wh of {g.storageWh:0} Wh");
            }
            {
                var p = NextSite();
                Build(p, true, 100f, true);
                Run(2f);
                var g = machines.GridReportFor(mon, true);
                var n = mon.Net;
                Check(g.supplyW == n.SupplyW && g.demandW == n.DemandW && g.deliveredW == n.DeliveredW && g.storedWh == n.StoredWh && g.storageWh == n.StorageWh,
                      "the grid monitor's grid line is the network's own numbers", $"Supply {g.supplyW:0} W  Demand {g.demandW:0} W  Delivered {g.deliveredW:0} W");
                Totals(g, "(surplus: batteries charging)");
                string made = Lines(g.producers), used = Lines(g.consumers);
                Check(made.Contains("Generator x1") && made.Contains("SolarPanel x1") && made.Contains("IndustrialSolarPanel x1") && g.storage.Count == 2 &&
                      used.Contains("ElectricFurnace x1") && used.Contains("Macerator x1") && g.consumers.Exists(c => c.type == (byte)BlockType.ElectricFurnace && c.wantW == 0f),
                      "production, storage and consumption list each machine (the idle furnace too)", $"made [{made}] stored [{Lines(g.storage)}] used [{used}]");
                Check(g.storage.Exists(s => s.w > 0f) && g.storage.Exists(s => s.capacityWh == PowerSettings.IndustrialBatteryWh),
                      "storage shows what each battery holds and that it is charging", string.Join(", ", g.storage.ConvertAll(s => $"{s.wh:0.00}/{s.capacityWh:0} Wh +{s.w:0} W")));
            }
            {
                var p = NextSite();
                Build(p, true, 0f, false);   // no coal, empty batteries: the sun only, short of power
                Run(2f);
                var g = machines.GridReportFor(mon, true);
                Totals(g, "(short of power)");
                Check(g.deliveredW < g.demandW && g.consumers.Exists(c => c.w > 0f && c.w < c.wantW), "short of power the machines show less than they asked for",
                      string.Join(", ", g.consumers.ConvertAll(c => $"{(BlockType)c.type} {c.w:0}/{c.wantW:0} W")));
            }
            {
                var p = NextSite();
                Build(p, true, 300f, false);   // no coal, batteries carry it
                Run(2f);
                var g = machines.GridReportFor(mon, true);
                Totals(g, "(on batteries)");
                Check(g.storage.Exists(s => s.w < 0f), "storage shows a battery discharging", string.Join(", ", g.storage.ConvertAll(s => $"{s.w:0} W")));
            }
            {
                var p = NextSite();
                mon = Put(p, BlockType.GridMonitor);
                Run(0.5f);
                var g = machines.GridReportFor(mon, true);
                Check(!g.connected && g.producers.Count == 0 && g.consumers.Count == 0, "a grid monitor on its own says it is not connected", $"connected {g.connected}");
            }

            // Never changes the grid: the same network with and without a monitor ends in exactly the same state.
            {
                var a = NextSite(); var b = NextSite();
                var genA = Build(a, false, 100f, true);
                var genB = Build(b, true, 100f, true);
                Run(30f);
                var fa = machines.Get(a + new Vector3Int(2, 0, 1)); var fb = machines.Get(b + new Vector3Int(2, 0, 1));
                var ba = machines.Get(a + new Vector3Int(1, 0, 1)); var bb = machines.Get(b + new Vector3Int(1, 0, 1));
                var ma = machines.Get(a + new Vector3Int(3, 0, 0)); var mb = machines.Get(b + new Vector3Int(3, 0, 0));
                bool same = genA.Fuel == genB.Fuel && genA.Slots[0].count == genB.Slots[0].count && fa.Progress == fb.Progress && fa.Slots[1].count == fb.Slots[1].count &&
                            ba.Energy == bb.Energy && ma.Progress == mb.Progress && ma.Slots[1].count == mb.Slots[1].count &&
                            genA.Net.SupplyW == genB.Net.SupplyW && genA.Net.DemandW == genB.Net.DemandW && genA.Net.DeliveredW == genB.Net.DeliveredW;
                Check(same, "the grid monitor only reads: the same grid with and without it runs exactly the same",
                      $"furnace {fa.Progress:0.000}/{fb.Progress:0.000} s, battery {ba.Energy:0.0000}/{bb.Energy:0.0000} Wh, coal {genA.Slots[0].count}/{genB.Slots[0].count}");

                // Multiplayer: the report travels as JSON with the panel contents; the friend's copy draws the same numbers.
                var batch = new EntityBatch();
                batch.list.Add(machines.ExportOne(mon));
                batch.grids.Add(machines.BuildGridReport(mon, true));
                var back = JsonUtility.FromJson<EntityBatch>(JsonUtility.ToJson(batch)).grids[0];
                var host = batch.grids[0];
                bool equal = back.supplyW == host.supplyW && back.demandW == host.demandW && back.deliveredW == host.deliveredW && back.storedWh == host.storedWh &&
                             back.storageWh == host.storageWh && back.connected == host.connected && Lines(back.producers) == Lines(host.producers) &&
                             Lines(back.storage) == Lines(host.storage) && Lines(back.consumers) == Lines(host.consumers) && back.UsedW == host.UsedW &&
                             back.ProducedW == host.ProducedW && back.HeldWh == host.HeldWh && back.Pos == mon.Pos;
                Check(equal, "the report a joined friend gets is the host's, number for number",
                      $"{JsonUtility.ToJson(host).Length} bytes, Supply {back.supplyW:0} W, Demand {back.demandW:0} W, Delivered {back.deliveredW:0} W");
                var own = machines.BuildGridReport(fb, false);
                Check(!own.full && own.producers.Count == 0 && Near(own.selfW, fb.PowerW, 0.001f) && own.selfW > 0f,
                      "a furnace's panel gets only its own power (no grid line)", $"{own.selfW:0} W of {own.selfWantW:0} W");
            }
        }

        static float Wanted(GridReport g) { float t = 0f; foreach (var c in g.consumers) t += c.wantW; return t; }

        static string Lines(List<GridEntry> lines) => string.Join(", ", lines.ConvertAll(l => (BlockType)l.type + " x" + l.count));

        static float furnaceWh(float seconds) => Mathf.Min(Machines.FurnaceW, Machines.BatteryRateW) * seconds / 3600f;

        /// <summary>
        /// Walks the whole crafting chain from what the world gives (ores, wood, sand...) and checks every new item can
        /// actually be made: recipes, smelting (the electric furnace only once it can be built), the anvil, the grinder
        /// with its crank, the macerator and the ingot smasher.
        /// </summary>
        static void ProgressionCheck()
        {
            var have = new HashSet<ushort>();
            void Add(object o) => have.Add(o is ItemId i ? (ushort)i : (ushort)(BlockType)o);
            foreach (var o in new object[] { BlockType.Log, BlockType.RubberLog, BlockType.Clay, BlockType.Sand, BlockType.SoftStone, BlockType.Cactus, BlockType.Dirt,
                         ItemId.Flint, ItemId.Stick, ItemId.Coal, ItemId.IronOreChunk, ItemId.CopperOreChunk, ItemId.TinOreChunk, ItemId.IronPebble,
                         ItemId.Cobaltine, ItemId.RawRubber, ItemId.Ruby, ItemId.RawChicken, ItemId.Berries, BlockType.BauxiteOre, BlockType.GoldOre, BlockType.NickelOre })
                Add(o);
            bool Has(object o) => have.Contains(o is ItemId i ? (ushort)i : (ushort)(BlockType)o);
            for (bool grew = true; grew;)
            {
                int before = have.Count;
                foreach (var r in Recipes.All)
                {
                    bool ok = true;
                    if (r.Pattern != null) { foreach (var v in r.Key.Values) ok &= have.Contains(v); }
                    else foreach (var v in r.Ingredients) ok &= have.Contains(v);
                    if (ok) have.Add(r.Output);
                }
                bool electric = Has(BlockType.ElectricFurnace) && Has(BlockType.Generator);
                foreach (var s in Recipes.Smelting)
                    if (have.Contains(s.Input) && (Has(BlockType.ClayKiln) || electric) && (!s.ElectricOnly || electric)) have.Add(s.Output);
                foreach (var id in new List<ushort>(have))
                {
                    if (Has(BlockType.Anvil) && Has(ItemId.Hammer) && Anvil.Plate(id) != ItemId.None) have.Add((ushort)Anvil.Plate(id));
                    if (Has(BlockType.Grinder) && Has(BlockType.Crank) && Machines.GrindResult(id) != ItemId.None) have.Add((ushort)Machines.GrindResult(id));
                    if (Has(BlockType.Macerator) && Has(BlockType.Generator) && Machines.MacerateResult(id) != ItemId.None) have.Add((ushort)Machines.MacerateResult(id));
                }
                grew = have.Count > before;
            }
            var missing = new List<string>();
            foreach (var o in new object[] { BlockType.Grinder, BlockType.Crank, ItemId.IronDust, ItemId.CopperDust, ItemId.TinDust, ItemId.CoalDust, ItemId.BronzeDust,
                         ItemId.RefinedIronDust, ItemId.BronzeIngot, ItemId.RefinedIronIngot, ItemId.BronzePlate, ItemId.RefinedIronPlate, ItemId.BronzeCasing,
                         ItemId.IndustrialCircuit, ItemId.ThinCarbonPlating, ItemId.ElectronicCircuit, BlockType.SolarPanel, BlockType.IndustrialSolarPanel,
                         BlockType.BatteryBox, BlockType.IndustrialBatteryBox, BlockType.Macerator, BlockType.IngotSmasher, BlockType.Quarry, BlockType.ItemPump,
                         BlockType.FluidPump, ItemId.BasicDrill, ItemId.IndustrialDrill,
                         ItemId.BauxiteIngot, ItemId.BauxitePlate, ItemId.BauxiteCasing, ItemId.GoldCoil, BlockType.GridMonitor,
                         ItemId.NickelIngot, ItemId.NickelWire, ItemId.NickelWireCoil, ItemId.NickelBatteryCell, ItemId.CopperCasing, ItemId.CarbonFiber,
                         BlockType.AdvancedIndustrialSolarPanel })
                if (!Has(o)) missing.Add(o.ToString());
            Check(missing.Count == 0, "the whole chain can be made from what the world gives (no item needs itself)",
                  missing.Count == 0 ? have.Count + " things reachable" : "cannot be made: " + string.Join(", ", missing));
        }
    }
}
