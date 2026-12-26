using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Autonomia.EditorTools
{
    /// <summary>
    /// Industrial tier 2 (Oliver, 21 Dec 2026), measured: the bigger battery boxes, the golden power cable, the industrial
    /// furnace and macerator (4 x the power, 3 x the speed), the gasoline generator, the refinery (oil to gasoline), the new recipes
    /// and the 4x4 crafting grid. Expected numbers come from the same constants the game uses.
    /// Run with the editor closed: -batchmode -nographics -executeMethod Autonomia.EditorTools.IndustrialTests.Run
    /// </summary>
    public static class IndustrialTests
    {
        static VoxelWorld world;
        static Machines machines;
        static int site;
        static readonly StringBuilder report = new StringBuilder();
        static int passed, failed;

        public static void Run()
        {
            if (!Application.isBatchMode || Application.isPlaying) throw new InvalidOperationException("Batch mode only");
            var root = new GameObject("Industrial test");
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
                Debug.Log("[IndustrialTests] " + passed + " passed, " + failed + " failed\n" + report);
                Debug.Log(ok ? "[IndustrialTests] PASSED" : "[IndustrialTests] FAILED");
            }
            catch (Exception ex) { Debug.LogError("[IndustrialTests] crashed: " + ex); }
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

        static void Step(float seconds) { for (int i = 0, n = Mathf.RoundToInt(seconds * 10f); i < n; i++) machines.Step(0.1f); }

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

        static void Verify()
        {
            report.Append("Industrial tier 2:\n");

            // ---- battery boxes -------------------------------------------------------------------
            Check(Near(PowerSettings.IndustrialBatteryWh, 2.5f * PowerSettings.BatteryWh, 0.001f) &&
                  Near(PowerSettings.AdvancedIndustrialBatteryWh, 1.33f * PowerSettings.IndustrialBatteryWh, 0.001f) &&
                  Machines.CapacityWh(BlockType.AdvancedIndustrialBatteryBox) == PowerSettings.AdvancedIndustrialBatteryWh,
                  "industrial battery box holds 2.5 x the battery box, the advanced one 33% more than that",
                  $"{PowerSettings.BatteryWh:0} / {PowerSettings.IndustrialBatteryWh:0} / {PowerSettings.AdvancedIndustrialBatteryWh:0} Wh");
            Check(Machines.IsBattery(BlockType.AdvancedIndustrialBatteryBox) && Machines.IsPowerBlock(BlockType.AdvancedIndustrialBatteryBox) &&
                  Inventory.Accepts(Put(NextSite(), BlockType.AdvancedIndustrialBatteryBox), 0, (ushort)ItemId.BasicDrill),
                  "the advanced battery box is a battery and charges tools like the others", "slot filter");

            // ---- solar ---------------------------------------------------------------------------
            Check(Near(Machines.PeakSolarW(BlockType.AdvancedIndustrialSolarPanel),
                      PowerSettings.IndustrialSolarW * 8f * 1.10f, 0.01f) &&
                  Machines.IsSolar(BlockType.AdvancedIndustrialSolarPanel),
                  "the Industrial Solar Panel makes the output of eight Advanced Solar Panels, plus 10%",
                  $"{Machines.PeakSolarW(BlockType.AdvancedIndustrialSolarPanel):0} W peak");
            {
                var p = NextSite();
                var sun = Put(p, BlockType.AdvancedIndustrialSolarPanel);
                var battery = Put(p + Vector3Int.right, BlockType.AdvancedIndustrialBatteryBox);
                Step(1f);
                Check(sun.Net != null && sun.Net == battery.Net && sun.PowerWantW > 0f && sun.PowerW > 0f && battery.Energy > 0f,
                      "an advanced solar panel charges an advanced battery box next to it", $"{sun.PowerW:0} W made, {battery.Energy:0.00} Wh stored");
            }

            // ---- the golden power cable ----------------------------------------------------------
            {
                var p = NextSite();
                var gen = Put(p, BlockType.Generator);
                for (int i = 1; i <= 3; i++) world.SetBlock(p.x + i, p.y, p.z, BlockType.GoldCable);
                var furnace = Put(p + new Vector3Int(4, 0, 0), BlockType.ElectricFurnace);
                Step(0.1f);
                Check(gen.Net != null && gen.Net == furnace.Net && Near(gen.Net.CapacityW, PowerSettings.GoldWireW, 0.001f) &&
                      PowerSettings.GoldWireW > Machines.InsulatedWireW,
                      "golden power cable joins machines and carries more than the insulated wire", $"{gen.Net?.CapacityW:0} W");
                world.SetBlock(p.x + 2, p.y, p.z, BlockType.InsulatedCopperWire);
                Step(0.1f);
                Check(gen.Net != null && Near(gen.Net.CapacityW, Machines.InsulatedWireW, 0.001f),
                      "the weakest cable limits the network", $"{gen.Net?.CapacityW:0} W with one insulated wire in the line");
                world.SetBlock(p.x + 2, p.y, p.z, BlockType.CopperWire);
                Step(0.1f);
                Check(gen.Net != null && Near(gen.Net.CapacityW, Machines.WireW, 0.001f), "...and plain copper wire limits it most", $"{gen.Net?.CapacityW:0} W");
            }

            // ---- industrial furnace: 4 x the power, 3 x the speed --------------------------------
            {
                var p = NextSite();
                for (int i = 0; i < 4; i++) { var g = Put(p + new Vector3Int(0, 0, i), BlockType.Generator); g.Slots[0] = ItemStack.Of(ItemId.Coal, 16); }
                var plain = Put(p + new Vector3Int(1, 0, 0), BlockType.ElectricFurnace);
                var industrial = Put(p + new Vector3Int(1, 0, 1), BlockType.IndustrialElectricFurnace);
                plain.Slots[0] = ItemStack.Of(ItemId.CopperOreChunk, 64);
                industrial.Slots[0] = ItemStack.Of(ItemId.CopperOreChunk, 64);
                industrial.Progress = Machines.ElectricSmeltTime(industrial.Slots[0]) * 0.5f;
                Check(Near(Machines.SmeltProgress(industrial), 0.5f, 0.001f), "industrial furnace shows 50% progress at half the work", "completion bar uses base work seconds");
                industrial.Progress = 0f;
                Step(20f);
                int a = plain.Slots[1].count, b = industrial.Slots[1].count;
                Check(Near(industrial.PowerWantW, IndustrialSettings.PowerCostFactor * plain.PowerWantW, 0.001f) && Near(industrial.PowerWantW, IndustrialSettings.IndustrialFurnaceW, 0.001f),
                      "the industrial electric furnace asks for four times the power of the electric furnace", $"{industrial.PowerWantW:0} W against {plain.PowerWantW:0} W");
                Check(a > 0 && Mathf.Abs(b - IndustrialSettings.SpeedFactor * a) <= 1.01f,
                      "...and smelts three times as fast", $"{b} ingots against {a} in 20 s");
                Check(Inventory.Accepts(industrial, 0, (ushort)ItemId.IronOreChunk) && !Inventory.Accepts(industrial, 1, (ushort)ItemId.IronOreChunk),
                      "it takes ore into its input slot only", "slot filter");
            }

            // ---- industrial macerator ------------------------------------------------------------
            {
                var p = NextSite();
                for (int i = 0; i < 3; i++) { var g = Put(p + new Vector3Int(0, 0, i), BlockType.Generator); g.Slots[0] = ItemStack.Of(ItemId.Coal, 16); }
                var plain = Put(p + new Vector3Int(1, 0, 0), BlockType.Macerator);
                var industrial = Put(p + new Vector3Int(1, 0, 1), BlockType.IndustrialMacerator);
                plain.Slots[0] = ItemStack.Of(ItemId.IronOreChunk, 32);
                industrial.Slots[0] = ItemStack.Of(ItemId.IronOreChunk, 32);
                Step(PowerSettings.MaceratorSeconds * 2f + 1f);
                int a = plain.Slots[1].count, b = industrial.Slots[1].count;
                Check(Near(Machines.ProcessW(BlockType.IndustrialMacerator), IndustrialSettings.PowerCostFactor * Machines.ProcessW(BlockType.Macerator), 0.001f) &&
                      Machines.IsProcessor(BlockType.IndustrialMacerator), "the industrial macerator draws four times the power of the macerator",
                      $"{Machines.ProcessW(BlockType.IndustrialMacerator):0} W against {Machines.ProcessW(BlockType.Macerator):0} W");
                Check(plain.Slots[1].id == (ushort)ItemId.IronDust && industrial.Slots[1].id == (ushort)ItemId.IronDust && a == 2 * PowerSettings.MaceratorDust &&
                      b == Mathf.FloorToInt((PowerSettings.MaceratorSeconds * 2f + 1f) / IndustrialSettings.IndustrialMaceratorSeconds) * IndustrialSettings.IndustrialMaceratorDust && b >= 3 * a,
                      "...and works three times as fast with the same dust per ore", $"{b} dust against {a} in {PowerSettings.MaceratorSeconds * 2f + 1f:0} s");
            }

            // ---- gasoline generator --------------------------------------------------------------
            {
                var p = NextSite();
                var gasGen = Put(p, BlockType.GasolineGenerator);
                var coalGen = Put(p + new Vector3Int(0, 0, 1), BlockType.Generator);
                Check(Inventory.Accepts(gasGen, 0, (ushort)ItemId.Gasoline) && !Inventory.Accepts(gasGen, 0, (ushort)ItemId.Coal) &&
                      !Inventory.Accepts(coalGen, 0, (ushort)ItemId.Gasoline) && Inventory.Accepts(coalGen, 0, (ushort)ItemId.Coal),
                      "the gasoline generator burns gasoline only, the coal generator never takes it", "slot filters");
                var battery = Put(p + Vector3Int.right, BlockType.IndustrialBatteryBox);   // something that wants power, so the generator burns
                gasGen.Slots[0] = ItemStack.Of(ItemId.Gasoline, 2);
                Step(1f);
                Check(Near(gasGen.PowerW, IndustrialSettings.GasolineGeneratorW, 0.001f) && IndustrialSettings.GasolineGeneratorW > Machines.GeneratorW &&
                      gasGen.Slots[0].count == 1 && battery.Energy > 0f,
                      "a burning gasoline generator makes more power than the coal generator and uses one gasoline",
                      $"{gasGen.PowerW:0} W, {gasGen.Slots[0].count} gasoline left, {battery.Energy:0.00} Wh stored");
                Check(Near(gasGen.FuelMax, IndustrialSettings.GasolineSeconds, 0.001f), "one gasoline burns for GasolineSeconds", $"{gasGen.FuelMax:0} s");
            }

            // ---- refinery: oil in, gasoline out ----------------------------------------------------
            {
                var p = NextSite();
                var refinery = Put(p, BlockType.Refinery);
                refinery.Fluid = BlockType.Oil;
                refinery.FluidAmount = 1000f;
                var gen = Put(p + Vector3Int.right, BlockType.Generator);
                gen.Slots[0] = ItemStack.Of(ItemId.Coal, 8);
                Put(p + Vector3Int.left, BlockType.Generator).Slots[0] = ItemStack.Of(ItemId.Coal, 8);   // one alone runs it at three quarters
                Check(Machines.IsPowerBlock(BlockType.Refinery) && refinery.Slots.Length == 1 &&
                      !Inventory.Accepts(refinery, 0, (ushort)ItemId.Gasoline), "the refinery is a power block with one output slot nobody can put things into", "slot filter");
                Step(IndustrialSettings.RefinerySeconds * 2f + 1f);
                Check(refinery.Slots[0].id == (ushort)ItemId.Gasoline && refinery.Slots[0].count == 2 * IndustrialSettings.RefineryGasolinePerBatch &&
                      Near(refinery.FluidAmount, 1000f - 2f * IndustrialSettings.RefineryOilPerBatch, 0.001f),
                      "with power the refinery turns oil into gasoline",
                      $"{refinery.Slots[0].count} gasoline, {refinery.FluidAmount:0} L oil left after {IndustrialSettings.RefinerySeconds * 2f + 1f:0} s");
                refinery.Slots[0] = ItemStack.Of(ItemId.Gasoline, ItemInfo.MaxStackOf((ushort)ItemId.Gasoline));
                float oil = refinery.FluidAmount;
                Step(IndustrialSettings.RefinerySeconds + 1f);
                Check(Mathf.Approximately(refinery.FluidAmount, oil), "a full output slot stops the refinery (no oil is used up)", $"{refinery.FluidAmount:0} L");
                var cold = Put(NextSite(), BlockType.Refinery);
                cold.Fluid = BlockType.Oil; cold.FluidAmount = 500f;
                Step(IndustrialSettings.RefinerySeconds * 2f);
                Check(cold.Slots[0].IsEmpty && Mathf.Approximately(cold.FluidAmount, 500f), "a refinery with no power does nothing", $"{cold.FluidAmount:0} L");
            }

            // ---- recipes -------------------------------------------------------------------------
            Check(Makes(Craft(3, ItemId.GoldIngot, ItemId.GoldIngot, ItemId.GoldIngot, ItemId.Rubber, ItemId.Rubber, ItemId.Rubber), BlockType.GoldCable, PowerSettings.GoldCableMade),
                  "golden power cable: 3 gold ingots over 3 rubber", "recipe matches");
            var W = BlockType.GoldCable;
            Check(Makes(Craft(3, W, W, W, W, ItemId.GoldCoil, W, W, W, W), ItemId.DenseGoldCable, 1), "dense gold cable: 8 golden power cables around a gold coil", "recipe matches");
            Check(Makes(Craft(3, W, W, W, ItemId.GoldCoil, ItemId.IndustrialCircuit, ItemId.GoldCoil, W, W, W), ItemId.AdvancedIndustrialCircuit, 1),
                  "advanced industrial electronic circuit: an industrial circuit in golden power cable and gold coils", "recipe matches");
            Check(Makes(Craft(3, ItemId.ThinCarbonPlating, ItemId.ThinCarbonPlating, ItemId.ThinCarbonPlating, ItemId.ThinCarbonPlating, ItemId.BauxiteCasing,
                      ItemId.ThinCarbonPlating, ItemId.ThinCarbonPlating, ItemId.ThinCarbonPlating, ItemId.ThinCarbonPlating), ItemId.CarbonSupportCasing, 1),
                  "carbon machine support casing: a bauxite casing wrapped in thin carbon plating", "recipe matches");
            Check(Makes(Craft(3, ItemId.GoldPlate, ItemId.DenseGoldCable, ItemId.GoldPlate, null, BlockType.IndustrialBatteryBox, null, ItemId.GoldPlate, ItemId.BauxiteCasing, ItemId.GoldPlate),
                  BlockType.AdvancedIndustrialBatteryBox, 1), "advanced industrial battery box recipe", "recipe matches");
            Check(Makes(Craft(3, ItemId.BauxitePlate, ItemId.IndustrialCircuit, ItemId.BauxitePlate, null, BlockType.ElectricFurnace, null, ItemId.BauxitePlate, ItemId.BauxiteCasing, ItemId.BauxitePlate),
                  BlockType.IndustrialElectricFurnace, 1), "industrial electric furnace recipe", "recipe matches");
            Check(Makes(Craft(3, ItemId.BauxitePlate, ItemId.IndustrialCircuit, ItemId.BauxitePlate, null, BlockType.Macerator, null, ItemId.BauxitePlate, ItemId.BauxiteCasing, ItemId.BauxitePlate),
                  BlockType.IndustrialMacerator, 1), "industrial macerator recipe", "recipe matches");
            Check(Makes(Craft(3, ItemId.BauxitePlate, ItemId.IndustrialCircuit, ItemId.BauxitePlate, ItemId.BauxitePlate, BlockType.Generator, ItemId.Motor, ItemId.BauxitePlate, null, ItemId.BauxitePlate),
                  BlockType.GasolineGenerator, 1), "gasoline generator recipe", "recipe matches");
            Check(Makes(Craft(3, BlockType.Planks, BlockType.Planks, BlockType.Planks, ItemId.BauxitePlate, BlockType.CraftingTable, ItemId.BauxitePlate, BlockType.Planks, BlockType.Planks, BlockType.Planks),
                  BlockType.LargeCraftingTable, 1), "4x4 crafting table recipe (made at the 3x3 table)", "recipe matches");
            Check(Makes(Craft(3, null, ItemId.IndustrialCircuit, null, ItemId.BauxitePlate, BlockType.CraftingTable, ItemId.BauxitePlate, null, ItemId.Motor, null),
                  BlockType.AutoCraftingTable, 1), "automatic crafting table recipe", "recipe matches");
            {
                object E = ItemId.IndustrialCircuit, G = BlockType.GoldCable, S = BlockType.IndustrialSolarPanel, K = BlockType.Generator;
                var cells = new object[] { S, S, S, S, E, ItemId.SiliconWafer, E, G, K, ItemId.CarbonFiber, ItemId.BauxitePlate, K, S, S, S, S };
                Check(Makes(Craft(4, cells), BlockType.AdvancedIndustrialSolarPanel, 1), "Industrial Solar Panel: a 4x4 recipe", "recipe matches in a 4x4 grid");
                var three = new object[] { S, S, S, E, G, K, S, S, S };
                Check(Craft(3, three) == null, "...and is not craftable in the 3x3 table", "no match");
                var grid = new ItemStack[16];
                for (int i = 0; i < 16; i++) if (cells[i] != null) grid[i] = ItemStack.Of(cells[i] is ItemId item ? (ushort)item : (ushort)(BlockType)cells[i]);
                ItemStack held = default;
                bool crafted = Recipes.TryCraft(grid, 4, ref held);
                bool empty = true;
                foreach (var s in grid) empty &= s.IsEmpty;
                Check(crafted && held.id == (ushort)BlockType.AdvancedIndustrialSolarPanel && empty, "TryCraft works on a 4x4 grid and uses the ingredients up", $"{held.count} made");
            }

            // ---- blocks are complete -------------------------------------------------------------
            foreach (var b in new[] { BlockType.GoldCable, BlockType.AdvancedIndustrialBatteryBox, BlockType.IndustrialElectricFurnace, BlockType.AdvancedIndustrialSolarPanel,
                         BlockType.GasolineGenerator, BlockType.IndustrialMacerator, BlockType.LargeCraftingTable, BlockType.AutoCraftingTable })
            {
                bool tiles = true;
                for (int f = 0; f < 4; f++) tiles &= BlockInfo.Tile(b, f) >= 0 && BlockInfo.Tile(b, f) < BlockInfo.TileCount;
                bool entity = Machines.IsEntityBlock(b) || b == BlockType.GoldCable || b == BlockType.LargeCraftingTable;
                Check(tiles && entity && !ItemInfo.Name((ushort)b).StartsWith("Block") && ItemIcons.TryGet((ushort)b, out _),
                      ItemInfo.Name((ushort)b) + " is a working block (textures, name, icon)", $"tiles {BlockInfo.Tile(b, 0)}/{BlockInfo.Tile(b, 2)} of {BlockInfo.TileCount}");
            }
            foreach (var i in new[] { ItemId.AdvancedIndustrialCircuit, ItemId.DenseGoldCable, ItemId.CarbonSupportCasing, ItemId.Gasoline,
                ItemId.NickelIngot, ItemId.NickelWire, ItemId.NickelWireCoil, ItemId.NickelBatteryCell, ItemId.CopperCasing, ItemId.CarbonFiber })
                Check(ItemInfo.Name((ushort)i).Length > 0 && ItemIcons.TryGet((ushort)i, out _),
                      ItemInfo.Name((ushort)i) + " is a working item (name, icon)", ItemInfo.Name((ushort)i));
            Check(new PlayerState(false).Grid4.Length == 16, "every player has a 4x4 crafting grid (it is saved back to the bag when a panel closes)", "16 slots");
        }
    }
}
