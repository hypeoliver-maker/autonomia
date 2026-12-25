using System.Collections.Generic;

namespace Autonomia
{
    /// <summary>
    /// How long blocks take to break, which tool they need, how much a tool wears, and what drops.
    ///
    /// Tier 0: logs cannot be broken by hand at all, you need an axe (a flint axe fells whole trees).
    /// The first sticks and flint come from the ground and from leaves. Flint cannot touch stone. Tier 1: the iron pickaxe mines soft stone and its ores.
    /// Regular and hard stone can be mined with it too, but very slowly and with heavy wear (the drill
    /// will make that practical later). The dev-mode quantum drill breaks anything almost instantly.
    /// </summary>
    public static class Mining
    {
        /// <summary>World seed (set when a world starts). Used by things that need a per-world random number.</summary>
        public static int Seed;

        /// <summary>
        /// How many pieces an ore block drops: 1, or OreSettings.RichMultiplier for the one rich block a vein
        /// may hold (replaces the old poor / normal / rich grades by noise).
        /// </summary>
        /// <summary>How much faster than by hand a pickaxe digs what needs one (iron, and the slightly quicker ruby).</summary>
        public const float IronPickSpeed = 1.2f, RubyPickSpeed = 1.45f;

        // Scenery uses ordinary tools and yields existing materials, never directional log items.
        static BlockType MaterialOf(BlockType b) => b == BlockType.MossyRock ? BlockType.SoftStone :
            b == BlockType.DeadTrunk || b == BlockType.FallenLogX || b == BlockType.FallenLogZ ? BlockType.Log : HomeBlocks.IsHome(b) ? BlockType.Planks :   // whoever knows the place asks Home.Like first
            HalfBlocks.IsHalf(b) ? HalfBlocks.FullOf(b) : b;

        public static int OreYield(BlockType b) => BlockInfo.IsRichOre(b) ? System.Math.Max(1, OreSettings.Current.RichMultiplier) : 1;

        /// <summary>The walls of the goblin fortress and the dwarf kingdom: no tool, machine or charge takes them (dev mode does).</summary>
        public static bool Unbreakable(BlockType b) => b >= BlockType.FortStone && b <= BlockType.DwarfHalf || b >= BlockType.FortPennant && b <= BlockType.FortIvory;

        static bool NeedsPickaxe(BlockType b) =>
            b == BlockType.RuinBrick || b == BlockType.SoftStone || b == BlockType.Stone || b == BlockType.HardStone || BlockInfo.IsOre(b) ||
            BlockInfo.IsBuildingStone(b);

        /// <summary>Rock and ore as the world made it: what the mining skill is about (Skills/Skills.cs).</summary>
        public static bool IsRock(BlockType b)
        {
            b = BlockInfo.BaseOre(MaterialOf(b));
            return b != BlockType.RuinBrick && (NeedsPickaxe(b) || b == BlockType.OilStone || b == BlockType.MoonRock || b == BlockType.RoofSpike);
        }

        /// <summary>Ground you can dig by hand; a drill does it faster.</summary>
        static bool IsLooseGround(BlockType b) =>
            b == BlockType.Grass || b == BlockType.Dirt || b == BlockType.TilledSoil || b == BlockType.Sand || b == BlockType.Clay || b == BlockType.Snow || b == BlockType.JungleMoss;

        /// <summary>The power (Wh) breaking one block of this kind takes from the tool in hand, in the drill mode set now.</summary>
        public static float PowerCost(BlockType b, ushort held) => PowerCost(b, new ItemStack { id = held, count = 1 });
        public static float PowerCost(BlockType b, ItemStack held) =>
            held.id == (ushort)ItemId.Chainsaw ? (Chainsaw.Cuts(MaterialOf(b)) ? Chainsaw.CutWh : 0f) : DrillCost(held, DrillModes.For(held));
        /// <summary>One block with a drill in this mode; better wiring in the power claw makes it cheaper.</summary>
        public static float DrillCost(ItemStack held, DrillMode mode) =>
            ItemInfo.MiningCostWh(held.id) * DrillModes.PowerFactor(mode) * (PowerSuit.IsClaw(held.id) ? PowerSuit.Thrift(held) : 1f);

        public static bool IsWood(BlockType b) =>
            BlockInfo.IsLog(b) || b == BlockType.Planks || b == BlockType.CraftingTable || Crates.IsCrate(b) || BlockInfo.IsWoodPiece(b) ||
            b == BlockType.LargeCraftingTable || b == BlockType.AutoCraftingTable || b == BlockType.HugeCraftingTable || b == BlockType.GoblinTotem;

        static bool IsMachine(BlockType b) =>
            b == BlockType.Generator || b == BlockType.ElectricFurnace || b == BlockType.SolarPanel || b == BlockType.BatteryBox ||
            b == BlockType.CopperWire || b == BlockType.InsulatedCopperWire || b == BlockType.BlastFurnace || BlockInfo.IsItemPipe(b) || b == BlockType.TeleportCable ||
            b == BlockType.Anvil || b == BlockType.Quarry || b == BlockType.Grinder || b == BlockType.ItemPump ||
            b == BlockType.FluidPipe || b == BlockType.FluidTank || b == BlockType.FluidPump ||
            b == BlockType.IndustrialBatteryBox || b == BlockType.IndustrialSolarPanel || b == BlockType.Macerator || b == BlockType.IngotSmasher ||
            b == BlockType.GroundPump || b == BlockType.Refinery || b == BlockType.ChunkTotem || b == BlockType.GridMonitor ||
            b == BlockType.GoldCable || b == BlockType.AdvancedIndustrialBatteryBox || b == BlockType.IndustrialElectricFurnace ||   // industrial tier 2
            b == BlockType.AdvancedIndustrialSolarPanel || b == BlockType.GasolineGenerator || b == BlockType.IndustrialMacerator ||
            b == BlockType.RubberExtractor || Machines.IsAutoFarm(b) ||
            b == BlockType.Windmill || Machines.IsChargingTable(b) || b == BlockType.AdvancedQuarry || Titanium.IsMade(b) || DeepItems.IsMachine(b) && b != BlockType.HugeCraftingTable;

        /// <summary>Seconds to break one block of a roof spike, whatever you hold.</summary>
        public const float SpikeSeconds = 0.6f;

        /// <summary>Seconds by hand, before any tool.</summary>
        static float BaseSeconds(BlockType b)
        {
            if (BlockInfo.IsLeaves(b)) return 0.35f;
            if (BlockInfo.IsPebble(b)) return 0.1f;
            if (b == BlockType.TreeTapBlock || b == BlockType.AutoTreeTap) return 0.4f;
            if (BlockInfo.IsLight(b)) return 0.15f;
            if (BlockInfo.IsSapling(b)) return 0.1f;
            if (BlockInfo.IsPlant(b)) return 0.05f;      // tall grass and flowers
            if (BlockInfo.IsBasalt(b)) return 2f;       // like marble
            if (BlockInfo.IsBerryBush(b)) return 0.4f;
            if (BlockInfo.IsLog(b)) return 7f;          // only with an axe (see BreakTime), which divides this
            if (BlockInfo.IsWoodPiece(b)) return 1.5f;
            if (BlockInfo.IsOre(b)) return 2.2f;
            if (b == BlockType.GoblinTotem) return 2f;
            switch (b)
            {
                case BlockType.Grass:
                case BlockType.Dirt:
                case BlockType.TilledSoil:
                case BlockType.Sand:
                case BlockType.Clay:
                case BlockType.MoonDust:
                case BlockType.JungleMoss:
                case BlockType.Snow: return 0.75f;
                case BlockType.Planks:
                case BlockType.CraftingTable:
                case BlockType.LargeCraftingTable:
                case BlockType.HugeCraftingTable:
                case BlockType.AutoCraftingTable:
                case BlockType.Crate: case BlockType.IronCrate: case BlockType.BronzeCrate: case BlockType.TitaniumCrate: case BlockType.GoldCrate: return 2f;
                case BlockType.ClayKiln: return 1.5f;
                case BlockType.RuinBrick:
                case BlockType.MoonRock: case BlockType.Rocket: case BlockType.RocketHull:
                case BlockType.SoftStone: return 1.5f;
                case BlockType.Marble: case BlockType.PolishedMarble: case BlockType.MarbleBricks:
                case BlockType.MarblePillar: case BlockType.ChiseledMarble: return 2f;
                case BlockType.Sandstone: case BlockType.SmoothSandstone: case BlockType.SandstoneBricks:
                case BlockType.ChiseledSandstone: return 1.2f;
                case BlockType.Stone: return 8f;
                case BlockType.HardStone: return 20f;
                default: return IsMachine(b) ? 2f : 1f;
            }
        }

        /// <summary>
        /// Time to break this block holding this item. Returns false (and why) if it can't be broken
        /// with it at all.
        /// </summary>
        public static bool BreakTime(BlockType b, ushort held, out float seconds, out string why)
        {
            why = null;
            if (b == BlockType.Reeds) { seconds = 0f; return true; }
            b = BlockInfo.BaseOre(MaterialOf(b)); // rich ore breaks like its normal ore
            if (b == BlockType.OilStone) b = BlockType.Stone; // oil-stained stone is just stone to dig
            seconds = BaseSeconds(b);
            if (b == BlockType.RoofSpike) { seconds = SpikeSeconds; return true; }   // thin: anything breaks it, the bare hand too
            if (b == BlockType.Air || BlockInfo.IsLiquid(b)) { seconds = 0f; why = ""; return false; }

            if (Unbreakable(b) || Unbreakable(HalfBlocks.FullOf(b))) { why = "Nothing breaks this"; return false; }
            var tool = ItemInfo.Tool(held);
            int tier = ItemInfo.ToolTier(held);
            if (tool == ToolKind.Drill) { seconds = 0.06f; return true; }
            // Tier 3 (Oliver, 21 Dec 2026): no pickaxe or drill digs Voltite. An explosive charge blows it free (Tier3/ExplosiveCharge.cs).
            if (b == BlockType.Voltite) { why = "Too hard for any tool: blast it free with an explosive charge"; return false; }
            if (BlockInfo.IsLog(b) && tool != ToolKind.Axe && held != (ushort)ItemId.PowerClaw) { why = "Too tough: needs an axe"; return false; }

            if (ItemInfo.IsPoweredTool(held) && tool != ToolKind.Axe)
            {
                // The hard stone layer is tier 3: only the Voltite drill digs it (the iron pickaxe still can, very slowly).
                if ((b == BlockType.HardStone || Titanium.IsOre(b)) && tier < 3) { why = "Too hard: needs a Voltite drill"; return false; }
                if (tier < 2 && BlockInfo.IsTier2Rock(b))   // regular stone and every tier 2 ore
                {
                    why = "Requires an advanced drill";
                    return false;
                }
                if (NeedsPickaxe(b) || IsMachine(b))
                    seconds = b == BlockType.HardStone || Titanium.IsOre(b) ? Tier3Settings.DrillHardStoneSeconds
                            : b == BlockType.Stone ? (tier >= 3 ? Tier3Settings.DrillStoneSeconds : 1.4f)
                            : seconds / (tier >= 3 ? 4f : tier == 2 ? 3f : 1.9f);
                else if (IsLooseGround(b)) seconds /= tier >= 3 ? 5f : tier == 2 ? 4f : 2.5f;   // dirt, sand and the like: faster than by hand
                if (held == (ushort)ItemId.DiamondDrill) seconds /= TitaniumSettings.DrillSpeed;
                if (held == (ushort)ItemId.PowerClaw) seconds /= (IsWood(b) ? 7f : TitaniumSettings.DrillSpeed) * PowerSuit.ClawBaseSpeed;   // its upgrades: PowerSuit.DigSpeed
                return true;
            }

            if (NeedsPickaxe(b))
            {
                if (Titanium.IsOre(b)) { why = "Too hard: needs a Voltite drill"; return false; }
                if (tool != ToolKind.Pickaxe || tier < 1) { why = "Too hard: needs an iron pickaxe"; return false; }
                // Tier 2 (Oliver, 19 Dec 2026): tier 1 tools dig regular stone and its ores Tier2Settings.Tier1ToolSlowdown (25)
                // times slower than soft stone and its ores. The industrial drill (above) is the tool for it.
                if (BlockInfo.IsTier2Rock(b))
                    seconds = (BlockInfo.IsOre(b) ? BaseSeconds(BlockType.CoalOre) : BaseSeconds(BlockType.SoftStone)) * Tier2Settings.Tier1ToolSlowdown;
                // Oliver, 19 Dec 2026: the iron pickaxe 20% slower than before (it was 1.5); ruby is a little faster than iron.
                seconds /= held == (ushort)ItemId.RubyPickaxe ? RubyPickSpeed : IronPickSpeed;
                return true;
            }
            if (held == (ushort)ItemId.Chainsaw && Chainsaw.Cuts(b)) { seconds /= Chainsaw.Speed; return true; }
            if (IsWood(b) && tool == ToolKind.Axe) seconds /= held == (ushort)ItemId.RubyAxe ? 8.5f : tier >= 1 ? 7f : 4f;
            if (IsMachine(b) && tool == ToolKind.Pickaxe) seconds /= 2f;
            return true;
        }

        /// <summary>How many uses breaking this block costs the tool in hand (0 if the tool isn't the right one).</summary>
        public static int Wear(BlockType b, ushort held)
        {
            b = MaterialOf(b);
            var tool = ItemInfo.Tool(held);
            if (tool == ToolKind.None || tool == ToolKind.Drill || held == (ushort)ItemId.Chainsaw) return 0;
            if (tool == ToolKind.Axe) return IsWood(b) ? 1 : 0;
            if (b == BlockType.OilStone) b = BlockType.Stone;
            if (!NeedsPickaxe(b) && !IsMachine(b)) return 0;
            return b == BlockType.HardStone ? 8 : b == BlockType.Stone ? 4 : 1;
        }

        /// <summary>A stick from a leaf block with this chance (the same leaf always gives the same answer).</summary>
        public static void LeafStick(int x, int y, int z, float chance, List<ItemStack> drops)
        {
            uint h = Noise.Mix((uint)(x * 73856093) ^ (uint)(y * 19349663) ^ (uint)(z * 83492791));
            if ((h & 0xFFFF) / 65536f < chance) drops.Add(ItemStack.Of(ItemId.Stick));
        }

        /// <summary>What breaking this block gives.</summary>
        public static void Drops(BlockType b, int x, int y, int z, List<ItemStack> drops)
        {
            if (b == BlockType.Reeds) return;
            if (HalfBlocks.IsHalf(b)) { drops.Add(ItemStack.Of(b == BlockType.GrassHalf ? BlockType.DirtHalf : b)); return; }
            if (HomeBlocks.IsHome(b)) { Home.Drops(new UnityEngine.Vector3Int(x, y, z), drops); return; }
            b = MaterialOf(b);
            int yield = OreYield(b);
            b = BlockInfo.Tier1Of(BlockInfo.BaseOre(b));   // tier 2 coal, iron, copper, tin and ruby drop what the tier 1 ore drops
            if (b == BlockType.OilStone) b = BlockType.Stone;
            switch (b)
            {
                case BlockType.Air:
                case BlockType.Water:
                case BlockType.Rocket: case BlockType.RocketHull:   // the whole rocket drops as one (Rocket/Rockets.cs)
                case BlockType.Lava: return;
                case BlockType.TilledSoil:
                case BlockType.Grass: drops.Add(ItemStack.Of(BlockType.Dirt)); return;
                case BlockType.FlintPebble: drops.Add(ItemStack.Of(ItemId.Flint)); return;
                case BlockType.IronPebble: drops.Add(ItemStack.Of(ItemId.IronPebble)); return;
                case BlockType.StonePebble: drops.Add(ItemStack.Of(BlockType.SoftStone)); return;   // a pebble by the water gives one soft stone
                case BlockType.RegularStonePebble: drops.Add(ItemStack.Of(BlockType.Stone)); return;
                case BlockType.HardStonePebble: drops.Add(ItemStack.Of(BlockType.HardStone)); return;
                case BlockType.LooseStick: drops.Add(ItemStack.Of(ItemId.Stick)); return;
                // A bush that is broken is gone for good: only the berries it had are left.
                case BlockType.BerryBush: drops.Add(ItemStack.Of(ItemId.Berries, 2)); return;
                case BlockType.BerryBushPicked: return;
                case BlockType.CaveMushroom: drops.Add(ItemStack.Of(ItemId.CaveMushroom)); return;
                case BlockType.WoodDoor: case BlockType.WoodDoorTop:
                case BlockType.WoodDoorOpen: case BlockType.WoodDoorOpenTop: drops.Add(ItemStack.Of(BlockType.WoodDoor)); return;
                case BlockType.WoodGateOpen: drops.Add(ItemStack.Of(BlockType.WoodGate)); return;
                case BlockType.WoodRoofEast: case BlockType.WoodRoofSouth:
                case BlockType.WoodRoofWest: drops.Add(ItemStack.Of(BlockType.WoodRoof)); return;
                case BlockType.TreeTapBlock: drops.Add(ItemStack.Of(ItemId.TreeTap)); return;
                case BlockType.CoalOre: drops.Add(ItemStack.Of(ItemId.Coal, yield)); return;
                case BlockType.IronOre: drops.Add(ItemStack.Of(ItemId.IronOreChunk, yield)); return;
                case BlockType.CopperOre: drops.Add(ItemStack.Of(ItemId.CopperOreChunk, yield)); return;
                case BlockType.TinOre: drops.Add(ItemStack.Of(ItemId.TinOreChunk, yield)); return;
                case BlockType.CobaltineOre: drops.Add(ItemStack.Of(ItemId.Cobaltine, yield)); return;
                case BlockType.RubyOre: drops.Add(ItemStack.Of(ItemId.Ruby)); return;   // a gem: no smelting
                case BlockType.SapphireOre: drops.Add(ItemStack.Of(ItemId.Sapphire)); return;   // a gem, like ruby
                case BlockType.TitaniumOre: drops.Add(ItemStack.Of(ItemId.TitaniumOreChunk)); return;
                case BlockType.DiamondOre: drops.Add(ItemStack.Of(ItemId.Diamond)); return;
                case BlockType.UraniumOre: drops.Add(ItemStack.Of(ItemId.UraniumOreChunk, yield)); return;
                case BlockType.LithiumOre: drops.Add(ItemStack.Of(ItemId.LithiumOreChunk)); return;
                case BlockType.SilverOre: drops.Add(ItemStack.Of(ItemId.SilverOreChunk)); return;
                case BlockType.TungstenOre: drops.Add(ItemStack.Of(ItemId.TungstenOreChunk)); return;
                case BlockType.PlatinumOre: drops.Add(ItemStack.Of(ItemId.PlatinumOreChunk)); return;
                case BlockType.LuniteOre: drops.Add(ItemStack.Of(ItemId.LuniteCrystal)); return;
                case BlockType.HeliumOre: drops.Add(ItemStack.Of(ItemId.HeliumCell)); return;
                case BlockType.IridiumOre: drops.Add(ItemStack.Of(ItemId.IridiumOreChunk)); return;
                case BlockType.Voltite: drops.Add(ItemStack.Of(ItemId.Voltite)); return;     // freed by a charge (Tier3/ExplosiveCharge.cs)
                case BlockType.BeaconLit: drops.Add(ItemStack.Of(BlockType.Beacon)); return;
                case BlockType.LiquidRubber: return;   // never a block in the world
                case BlockType.PumpPipe: return;   // part of the pump: it lays its own pipe
            }
            if (Crops.IsCrop(b)) { Crops.Drops(b, drops); return; }   // the crop and its seeds (Farming/Crops.cs)
            if (BlockInfo.IsLeaves(b))
            {
                // Now and then a stick falls out of the leaves (BalanceSettings.LeafStickChance).
                LeafStick(x, y, z, BalanceSettings.LeafStickChance, drops);
                return;
            }
            drops.Add(ItemStack.Of(b));
        }
    }
}
