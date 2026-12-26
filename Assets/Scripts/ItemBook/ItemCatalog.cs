using System;
using System.Collections.Generic;

namespace Autonomia
{
    /// <summary>
    /// The item panel's order (Oliver, 25 Dec 2026): every item has a panel ID, and every material has a block of 100 IDs
    /// (iron 100-199, copper 200-299...). A new item goes at the END of its material's list, a new material takes a free block.
    /// Panel IDs are only for the order on screen: worlds still store the old numbers (BlockType, ItemId), so nothing in a
    /// save ever changes. Building pieces are 10000 + their number.
    /// </summary>
    public static class ItemCatalog
    {
        public const int BlockSize = 100, PieceStart = 10000, Unlisted = 9000;

        public static readonly (int start, string material, object[] items)[] Materials =
        {
            (0, "Wood and flint", new object[] {
                BlockType.Log, BlockType.PineLog, BlockType.Planks, ItemId.Stick, ItemId.Flint, ItemId.FlintKnifeHead,
                ItemId.FlintKnife, ItemId.FlintSaw, ItemId.FlintAxe, ItemId.Hoe, BlockType.CraftingTable, BlockType.Crate, ItemId.Charcoal,
                BlockType.Torch, ItemId.WoodenGear }),
            (100, "Iron", new object[] {
                BlockType.IronOre, BlockType.IronOreT2, BlockType.RichIronOre, ItemId.IronPebble, ItemId.IronOreChunk, ItemId.IronDust,
                ItemId.IronIngot, ItemId.IronPlate, ItemId.IronGear, ItemId.MachineCasing, ItemId.IronPickaxe, ItemId.IronAxe,
                ItemId.IronSword, ItemId.IronSaw, ItemId.Hammer, ItemId.Chisel, ItemId.TreeTap, ItemId.BasicDrill, BlockType.Anvil,
                ItemId.IronHelmet, ItemId.IronChestplate, ItemId.IronGreaves, BlockType.Lantern, ItemId.LanternHelmet, BlockType.BlastFurnace,
                BlockType.Grinder, BlockType.Crank, BlockType.Macerator, BlockType.IngotSmasher, BlockType.TransportPipe, BlockType.ValvePipe,
                BlockType.FluidPipe, BlockType.FluidTank, BlockType.ItemPump, BlockType.AutoFarm, BlockType.IronCrate, ItemId.IronCrateUpgrade }),
            (200, "Copper", new object[] {
                BlockType.CopperOre, BlockType.CopperOreT2, BlockType.RichCopperOre, ItemId.CopperOreChunk, ItemId.CopperDust, ItemId.CopperIngot,
                ItemId.CopperPlate, BlockType.CopperWire, BlockType.InsulatedCopperWire, ItemId.CopperCoil, ItemId.DenseCopperCoil,
                ItemId.CopperCasing, ItemId.ElectronicCircuit, ItemId.AdvancedCircuit, ItemId.SiliconWafer, BlockType.Generator,
                BlockType.ElectricFurnace, BlockType.SolarPanel }),
            (300, "Tin", new object[] {
                BlockType.TinOre, BlockType.TinOreT2, BlockType.RichTinOre, ItemId.TinOreChunk, ItemId.TinDust, ItemId.TinIngot, ItemId.TinPlate,
                ItemId.TinWire, ItemId.TinWireCoil, ItemId.BatteryCell, BlockType.BatteryBox }),
            (400, "Bronze", new object[] {
                ItemId.BronzeDust, ItemId.BronzeIngot, ItemId.BronzePlate, ItemId.BronzeGear, ItemId.BronzeCasing, ItemId.WindTurbine,
                BlockType.ChargingTable, BlockType.BronzeCrate, ItemId.BronzeCrateUpgrade }),
            (500, "Coal and carbon", new object[] {
                BlockType.CoalOre, BlockType.CoalOreT2, BlockType.RichCoalOre, ItemId.Coal, ItemId.CoalDust, ItemId.ThinCarbonPlating,
                ItemId.CarbonFiber, ItemId.HeavyCompressedCarbon, ItemId.CarbonSupportCasing,
                ItemId.KelvarHelmet, ItemId.KelvarChestplate, ItemId.KelvarGreaves,
                ItemId.AdvancedKelvarHelmet, ItemId.AdvancedKelvarChestplate, ItemId.AdvancedKelvarGreaves }),
            (600, "Stone", new object[] {
                BlockType.SoftStone, BlockType.SoftStoneHalf, BlockType.Stone, BlockType.StoneHalf, BlockType.HardStone, BlockType.HardStoneHalf,
                BlockType.RoofSpike, BlockType.RuinBrick, BlockType.Marble, BlockType.PolishedMarble, BlockType.MarbleBricks, BlockType.MarblePillar,
                BlockType.ChiseledMarble, BlockType.Sandstone, BlockType.SmoothSandstone, BlockType.SandstoneBricks, BlockType.ChiseledSandstone,
                BlockType.Basalt, BlockType.PolishedBasalt, BlockType.BasaltBricks }),
            (700, "Ground and plants", new object[] {
                BlockType.Grass, BlockType.GrassHalf, BlockType.Dirt, BlockType.DirtHalf, BlockType.Sand, BlockType.Glass, BlockType.Clay,
                BlockType.ClayKiln, BlockType.Snow, BlockType.Ice, BlockType.Cactus, ItemId.CactusSubstance, BlockType.Leaves,
                BlockType.LeavesLight, BlockType.PineNeedles, BlockType.RubberLeaves, BlockType.SaplingOak, BlockType.SaplingPine, BlockType.SaplingRubber,
                BlockType.TallGrass, BlockType.Flower, BlockType.Wildflowers, BlockType.Reeds, BlockType.MossyRock, BlockType.DeadTrunk,
                BlockType.FallenLogX, BlockType.FallenLogZ }),
            (800, "Food and farming", new object[] {
                BlockType.TilledSoil, ItemId.BeetrootSeeds, ItemId.KaleSeeds, ItemId.OnionSeeds, ItemId.BeanSeeds, ItemId.WheatSeeds,
                ItemId.Beetroot, ItemId.Kale, ItemId.Onion, ItemId.Beans, ItemId.Wheat, BlockType.BerryBush, BlockType.BerryBushPicked,
                ItemId.Berries, ItemId.CaveMushroom, ItemId.RoastedMushroom, ItemId.RawChicken, ItemId.CookedChicken, ItemId.RawFish,
                ItemId.CookedFish, ItemId.RawMeat, ItemId.CookedMeat, ItemId.Dough, ItemId.Bread, ItemId.GardenSalad, ItemId.ChickenSoup,
                ItemId.FishAndGreens, ItemId.HeartyStew, ItemId.HunterSandwich }),
            (900, "Rubber", new object[] {
                BlockType.RubberLog, ItemId.RawRubber, ItemId.Rubber, BlockType.AutoTreeTap, BlockType.RubberExtractor }),
            (1000, "Ruby", new object[] {
                BlockType.RubyOre, BlockType.RubyOreT2, ItemId.Ruby, ItemId.RubyPickaxe, ItemId.RubyAxe, ItemId.RubySword, ItemId.RubySaw,
                ItemId.RubyHelmet, ItemId.RubyChestplate, ItemId.RubyGreaves, BlockType.Beacon, BlockType.BeaconLit }),
            (1100, "Refined iron", new object[] {
                ItemId.RefinedIronDust, ItemId.RefinedIronIngot, ItemId.RefinedIronPlate, ItemId.RefinedHelmet, ItemId.RefinedChestplate,
                ItemId.RefinedGreaves, ItemId.Motor, BlockType.Windmill, ItemId.SteelDust, ItemId.SteelIngot, ItemId.SteelPlate }),
            (1200, "Zinc and nickel", new object[] {
                BlockType.ZincOre, BlockType.RichZincOre, BlockType.NickelOre, BlockType.RichNickelOre, ItemId.NickelIngot, ItemId.NickelWire,
                ItemId.NickelWireCoil, ItemId.NickelBatteryCell, ItemId.IndustrialCircuit }),
            (1300, "Bauxite", new object[] {
                BlockType.BauxiteOre, ItemId.BauxiteIngot, ItemId.BauxitePlate, ItemId.BauxiteCasing, ItemId.Chainsaw, BlockType.IndustrialBatteryBox,
                BlockType.IndustrialSolarPanel, BlockType.AdvancedIndustrialSolarPanel, BlockType.IndustrialElectricFurnace,
                BlockType.IndustrialMacerator, BlockType.FluidPump, BlockType.LargeCraftingTable, BlockType.AutoCraftingTable,
                BlockType.IndustrialChargingTable, BlockType.IndustrialAutoFarm, BlockType.GridMonitor, BlockType.Quarry, BlockType.RocketPad,
                BlockType.Rocket, ItemId.Jetpack, ItemId.BatteryPack }),
            (1400, "Gold", new object[] {
                BlockType.GoldOre, BlockType.RichGoldOre, ItemId.GoldIngot, ItemId.GoldPlate, ItemId.GoldGear, ItemId.GoldCoil, BlockType.GoldCable,
                ItemId.DenseGoldCable, ItemId.AdvancedIndustrialCircuit, BlockType.AdvancedIndustrialBatteryBox, BlockType.AdvancedChargingTable,
                BlockType.AdvancedAutoFarm, BlockType.GoldPipe, BlockType.TeleportPipe, BlockType.TeleportCable, ItemId.RelicOfWar,
                BlockType.ChunkTotem, ItemId.Hoverpack, ItemId.Wristwatch, BlockType.GoldCrate, ItemId.GoldCrateUpgrade }),
            (1500, "Sapphire", new object[] {
                BlockType.SapphireOre, ItemId.Sapphire, ItemId.SapphireGear, ItemId.SapphireSaw, ItemId.SapphireHelmet, ItemId.SapphireChestplate,
                ItemId.SapphireGreaves, BlockType.SortingPipe, BlockType.AdvancedQuarry }),
            (1600, "Cobaltine", new object[] {
                BlockType.CobaltineOre, BlockType.RichCobaltineOre, ItemId.Cobaltine, ItemId.IndustrialDrill }),
            (1700, "Oil", new object[] {
                BlockType.OilStone, BlockType.Oil, BlockType.GroundPump, BlockType.PumpPipe, BlockType.Refinery, ItemId.Gasoline,
                BlockType.GasolineGenerator }),
            (1800, "Voltite", new object[] {
                BlockType.Voltite, ItemId.Voltite, ItemId.ExplosiveCharge, ItemId.VoltiteDrill }),
            (1900, "Titanium", new object[] {
                BlockType.TitaniumOre, ItemId.TitaniumOreChunk, ItemId.TitaniumDust, ItemId.TitaniumIngot, ItemId.TitaniumPlate,
                ItemId.TitaniumCasing, ItemId.TitaniumCoil, ItemId.TitaniumCircuit, ItemId.TitaniumBatteryCell, BlockType.TitaniumCable,
                BlockType.TitaniumFurnace, BlockType.TitaniumMacerator, BlockType.TitaniumSmasher, BlockType.TitaniumBatteryBox,
                BlockType.TitaniumSolarPanel, BlockType.TitaniumGenerator, BlockType.TitaniumRefinery, BlockType.TitaniumExtractor,
                BlockType.TitaniumChargingTable, BlockType.TitaniumCrate, ItemId.TitaniumCrateUpgrade, ItemId.TitaniumPlatinumPlate,
                ItemId.PlatinumHelmet, ItemId.PlatinumChestplate, ItemId.PlatinumGreaves }),
            (2000, "Diamond", new object[] {
                BlockType.DiamondOre, ItemId.Diamond, ItemId.DiamondCircuit, ItemId.DiamondDrill, ItemId.DiamondSword }),
            (2100, "Uranium", new object[] {
                BlockType.UraniumOre, BlockType.RichUraniumOre, ItemId.UraniumOreChunk, ItemId.UraniumDust, ItemId.UraniumIngot, ItemId.UraniumRod, BlockType.UraniumReactor }),
            (2200, "Moon", new object[] { BlockType.MoonDust, BlockType.MoonRock, BlockType.HeliumOre, ItemId.HeliumCell, BlockType.LuniteOre, ItemId.LuniteCrystal, BlockType.AutoCraftingTable5 }),
            (2300, "Other finds", new object[] {
                ItemId.QuantumCircuit, ItemId.GoblinRelic, BlockType.Fire, ItemId.Cheeseburger, ItemId.QuantumDrill }),
            (2400, "Lithium", new object[] {
                BlockType.LithiumOre, ItemId.LithiumOreChunk, ItemId.LithiumDust, ItemId.LithiumIngot, ItemId.LithiumCell }),
            (2500, "Research", new object[] {
                ItemId.ProcessorBlade, ItemId.SilverProcessor, ItemId.DataCartridge, ItemId.AdvancedCartridge, BlockType.ResearchTable, BlockType.ServerRack }),
            (2600, "Power armor", new object[] {
                ItemId.Servo, ItemId.ArmorFrame, ItemId.PowerCore, BlockType.ArmorWorkbench, ItemId.PowerHelmet, ItemId.PowerChestplate,
                ItemId.PowerGreaves, ItemId.PowerClaw }),
            (2700, "Silver", new object[] {
                BlockType.SilverOre, ItemId.SilverOreChunk, ItemId.SilverDust, ItemId.SilverIngot, ItemId.SilverPlate, ItemId.SilverWire,
                ItemId.SilverCoil, ItemId.SilverCircuit, BlockType.HugeCraftingTable, BlockType.AutoCraftingTable4, BlockType.TitaniumQuarry }),
            (2800, "Tungsten", new object[] {
                BlockType.TungstenOre, ItemId.TungstenOreChunk, ItemId.TungstenDust, ItemId.TungstenIngot, ItemId.TungstenPlate,
                ItemId.TungstenCarbide, ItemId.TungstenBlade, ItemId.RocketNozzle }),
            (2900, "Platinum and iridium", new object[] {
                BlockType.PlatinumOre, ItemId.PlatinumOreChunk, ItemId.PlatinumDust, ItemId.PlatinumIngot, ItemId.PlatinumPlate,
                BlockType.IridiumOre, ItemId.IridiumOreChunk, ItemId.IridiumDust, ItemId.IridiumIngot, ItemId.IridiumPlate }),
            (3000, "The dark jungle", new object[] {
                BlockType.JungleMoss, BlockType.JungleLog, BlockType.JungleLeaves, BlockType.JungleVine, BlockType.JungleFern, ItemId.StalkerEye }),
            (3100, "Goblin fortress and dwarf kingdom", new object[] {
                BlockType.GoblinTotem, ItemId.GoldCoin, ItemId.SpeedRune1, ItemId.SpeedRune2, ItemId.SpeedRune3, ItemId.ThriftRune1, ItemId.ThriftRune2, ItemId.ThriftRune3,
                ItemId.BountyRune1, ItemId.BountyRune2, ItemId.BountyRune3, ItemId.StorageRune, BlockType.FortStone, BlockType.FortPlate, BlockType.FortBanner, BlockType.FortHalf,
                BlockType.FortPennant, BlockType.FortBone, BlockType.FortSpike, BlockType.FortIvory, BlockType.DwarfStone, BlockType.DwarfRune, BlockType.DwarfCracked, BlockType.DwarfLamp,
                BlockType.DwarfHalf }),
        };

        static Dictionary<ushort, int> numbers;

        /// <summary>The item's panel ID. An item missing from the lists still shows up, after the materials (the checks complain).</summary>
        public static int Number(ushort id)
        {
            if (numbers == null)
            {
                numbers = new Dictionary<ushort, int>();
                foreach (var m in Materials)
                    for (int i = 0; i < m.items.Length; i++) numbers[IdOf(m.items[i])] = m.start + i;
            }
            if (HomeBlocks.OfItem(id) is HomeDef piece) return PieceStart + piece.Id;
            return numbers.TryGetValue(id, out int n) ? n : Unlisted + id;
        }

        public static ushort IdOf(object entry) => entry is BlockType block ? (ushort)block : (ushort)(ItemId)entry;

        /// <summary>Only for developers: these cannot be had in a survival game.</summary>
        public static bool DevOnly(ushort id) => id == (ushort)ItemId.Cheeseburger || id == (ushort)ItemId.QuantumDrill || id < 256 && Mining.Unbreakable((BlockType)id);

        // ---- tiers ------------------------------------------------------------------------------------------------------

        public const int Tiers = 5;   // 0 surface, 1 soft stone, 2 regular stone, 3 hard stone, 4 the moon

        static Dictionary<ushort, int> tiers;

        /// <summary>
        /// The tier an item belongs to: how deep you must have been for what it is made of (worked out from the recipes, the
        /// furnaces and the machines), and no lower than the tier its recipe was written for.
        /// </summary>
        public static int TierOf(ushort id)
        {
            if (tiers == null) tiers = WorkOutTiers();
            return tiers.TryGetValue(id, out int t) ? t : 0;
        }

        /// <summary>Does anything say which tier this is? (The checks: an item without one would sit in tier 0 by accident.)</summary>
        public static bool HasTier(ushort id)
        {
            if (tiers == null) tiers = WorkOutTiers();
            return tiers.ContainsKey(id);
        }

        /// <summary>The tier whose stone this is, or 0: collecting one opens that tier (TierProgress).</summary>
        public static int StoneTier(ushort id)
        {
            switch ((BlockType)(id < 256 ? id : 0))
            {
                case BlockType.SoftStone: case BlockType.SoftStoneHalf: return 1;
                case BlockType.Stone: case BlockType.StoneHalf: return 2;
                case BlockType.HardStone: case BlockType.HardStoneHalf: return 3;
                case BlockType.MoonRock: return 4;
                default: return 0;
            }
        }

        // What is found in the world rather than made, by how deep it lies.
        static readonly object[][] Found =
        {
            new object[] {
                BlockType.Grass, BlockType.GrassHalf, BlockType.Dirt, BlockType.Sand, BlockType.Clay, BlockType.Snow, BlockType.Ice,
                BlockType.Basalt, BlockType.Cactus, BlockType.Log, BlockType.PineLog, BlockType.RubberLog, BlockType.Leaves,
                BlockType.LeavesLight, BlockType.PineNeedles, BlockType.RubberLeaves, BlockType.SaplingOak, BlockType.SaplingPine, BlockType.SaplingRubber,
                BlockType.TallGrass, BlockType.Flower, BlockType.Wildflowers, BlockType.Reeds, BlockType.MossyRock, BlockType.DeadTrunk,
                BlockType.FallenLogX, BlockType.FallenLogZ, BlockType.LooseStick, BlockType.Sandstone, BlockType.BerryBush,
                BlockType.BerryBushPicked, BlockType.RuinBrick, BlockType.Fire, BlockType.TilledSoil, ItemId.Flint, ItemId.IronPebble,
                ItemId.Stick, ItemId.Berries, ItemId.RawChicken, ItemId.RawFish, ItemId.RawMeat, ItemId.Beetroot, ItemId.Kale,
                ItemId.Onion, ItemId.Beans, ItemId.Wheat, ItemId.BeetrootSeeds, ItemId.KaleSeeds, ItemId.OnionSeeds, ItemId.BeanSeeds,
                ItemId.WheatSeeds },
            new object[] {
                BlockType.SoftStone, BlockType.CoalOre, BlockType.IronOre, BlockType.CopperOre, BlockType.TinOre, BlockType.CobaltineOre,
                BlockType.RubyOre, BlockType.Marble, BlockType.CaveMushroom, ItemId.CaveMushroom, ItemId.Coal, ItemId.IronOreChunk,
                ItemId.CopperOreChunk, ItemId.TinOreChunk, ItemId.Cobaltine, ItemId.Ruby, ItemId.QuantumCircuit, ItemId.GoblinRelic,
                ItemId.RawRubber },
            new object[] {
                BlockType.Stone, BlockType.CoalOreT2, BlockType.IronOreT2, BlockType.CopperOreT2, BlockType.TinOreT2, BlockType.RubyOreT2,
                BlockType.ZincOre, BlockType.NickelOre, BlockType.GoldOre, BlockType.BauxiteOre, BlockType.SapphireOre, ItemId.Sapphire,
                BlockType.Oil, BlockType.OilStone, BlockType.RoofSpike, BlockType.Voltite, ItemId.Voltite, BlockType.PumpPipe, BlockType.LithiumOre, ItemId.LithiumOreChunk,
                BlockType.GoblinTotem, ItemId.GoldCoin, ItemId.SpeedRune1, ItemId.SpeedRune2, ItemId.SpeedRune3, ItemId.ThriftRune1, ItemId.ThriftRune2, ItemId.ThriftRune3,
                ItemId.BountyRune1, ItemId.BountyRune2, ItemId.BountyRune3, ItemId.StorageRune },
            new object[] {
                BlockType.HardStone, BlockType.TitaniumOre, ItemId.TitaniumOreChunk, BlockType.DiamondOre, ItemId.Diamond,
                BlockType.UraniumOre, ItemId.UraniumOreChunk, BlockType.SilverOre, ItemId.SilverOreChunk, BlockType.TungstenOre, ItemId.TungstenOreChunk,
                BlockType.JungleMoss, BlockType.JungleLog, BlockType.JungleLeaves, BlockType.JungleVine, BlockType.JungleFern, ItemId.StalkerEye },
            new object[] { BlockType.MoonDust, BlockType.MoonRock, BlockType.PlatinumOre, ItemId.PlatinumOreChunk, BlockType.LuniteOre, ItemId.LuniteCrystal,
                BlockType.HeliumOre, ItemId.HeliumCell, BlockType.IridiumOre, ItemId.IridiumOreChunk },
        };

        static Dictionary<ushort, int> WorkOutTiers()
        {
            var found = new Dictionary<ushort, int>();
            for (int t = 0; t < Found.Length; t++)
                foreach (var entry in Found[t]) found[IdOf(entry)] = t;

            // Every way of making something: what goes in, and the tier the recipe was written for.
            var ways = new List<(ushort output, ushort[] inputs, int floor)>();
            foreach (var r in Recipes.All)
            {
                var inputs = new List<ushort>();
                if (r.Pattern == null) inputs.AddRange(r.Ingredients);
                else
                    foreach (var row in r.Pattern)
                        foreach (char c in row)
                            if (c != '.' && r.Key.TryGetValue(c, out ushort part)) inputs.Add(part);
                // The building recipes use the tier field for a page of their own (4): for those only the materials count.
                ways.Add((r.Output, inputs.ToArray(), r.Tier < 4 || DeepItems.IsMachine((BlockType)(r.Output < 256 ? r.Output : 0)) ? r.Tier : 0));
            }
            foreach (var s in Recipes.Smelting)
                ways.Add((s.Output, s.BlastOnly ? new[] { s.Input, (ushort)BlockType.BlastFurnace } : s.ElectricOnly ? new[] { s.Input, (ushort)BlockType.ElectricFurnace } : new[] { s.Input }, 0));
            var all = ItemBook.Catalogue();
            foreach (var id in all)
            {
                if (Anvil.Ingot(id) != ItemId.None)
                    ways.Add((id, new[] { (ushort)Anvil.Ingot(id), (ushort)BlockType.Anvil, (ushort)ItemId.Hammer }, 0));
                if (!ItemInfo.IsBlock(id) || !Machines.IsProcessor((BlockType)id)) continue;
                foreach (var input in all)
                    if (Machines.ProcessResult((BlockType)id, input, out var output, out _)) ways.Add((output, new[] { input, id }, 0));
            }
            foreach (var upgrade in Crates.Upgrades)
                ways.Add(((ushort)upgrade.Result, new[] { (ushort)upgrade.From, (ushort)upgrade.Kit }, 0));
            ways.Add(((ushort)ItemId.Gasoline, new[] { (ushort)BlockType.Oil, (ushort)BlockType.Refinery }, 0));

            var best = new Dictionary<ushort, int>(found);
            for (bool changed = true; changed;)
            {
                changed = false;
                foreach (var way in ways)
                {
                    int t = way.floor;
                    bool known = true;
                    foreach (var input in way.inputs)
                    {
                        if (!best.TryGetValue(input, out int need)) { known = false; break; }
                        t = Math.Max(t, need);
                    }
                    if (!known || best.TryGetValue(way.output, out int had) && had <= t) continue;
                    best[way.output] = t;
                    changed = true;
                }
            }
            foreach (var id in all)   // a rich ore lies where its ore lies
                if (ItemInfo.IsBlock(id) && BlockInfo.IsRichOre((BlockType)id) && best.TryGetValue((ushort)BlockInfo.BaseOre((BlockType)id), out int ore)) best[id] = ore;
            if (best.TryGetValue((ushort)BlockType.Beacon, out int beacon)) best[(ushort)BlockType.BeaconLit] = beacon;
            // The keys into the hard stone are made before you get there, whatever their recipes say.
            best[(ushort)ItemId.ExplosiveCharge] = 2;
            best[(ushort)ItemId.VoltiteDrill] = 2;
            return best;
        }
    }
}
