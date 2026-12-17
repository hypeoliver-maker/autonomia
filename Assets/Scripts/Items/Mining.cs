using System.Collections.Generic;

namespace Autonomia
{
    /// <summary>
    /// How long blocks take to break, which tool they need, how much a tool wears, and what drops.
    ///
    /// Tier 0: wood can be punched by hand but it takes forever; a flint axe makes it quick and fells
    /// whole trees. Flint cannot touch stone. Tier 1: the iron pickaxe mines soft stone and its ores.
    /// Regular and hard stone can be mined with it too, but very slowly and with heavy wear (the drill
    /// will make that practical later). The dev-mode quantum drill breaks anything almost instantly.
    /// </summary>
    public static class Mining
    {
        /// <summary>World seed, for ore grades (set when a world starts).</summary>
        public static int Seed;

        public const int Poor = 1, Normal = 2, Rich = 3;

        /// <summary>
        /// Ore grade at a block: poor, normal (most common) or rich. Neighbouring blocks usually share a
        /// grade, so a vein tends to be all rich or all poor. Also used to tint ore in the world.
        /// </summary>
        public static int OreGrade(int x, int y, int z)
        {
            float v = Noise.Gradient3(x / 4.5f, y / 4.5f, z / 4.5f, Noise.SubSeed(Seed, 300));
            return v < -0.22f ? Poor : v > 0.26f ? Rich : Normal;
        }

        public static string GradeName(int grade) => grade == Poor ? "Poor" : grade == Rich ? "Rich" : "Normal";

        static bool NeedsPickaxe(BlockType b) =>
            b == BlockType.RuinBrick || b == BlockType.SoftStone || b == BlockType.Stone || b == BlockType.HardStone || BlockInfo.IsOre(b);

        static bool IsWood(BlockType b) =>
            BlockInfo.IsLog(b) || b == BlockType.Planks || b == BlockType.CraftingTable || b == BlockType.Crate;

        static bool IsMachine(BlockType b) =>
            b == BlockType.Generator || b == BlockType.ElectricFurnace || b == BlockType.SolarPanel || b == BlockType.BatteryBox ||
            b == BlockType.CopperWire || b == BlockType.InsulatedCopperWire || b == BlockType.BlastFurnace || b == BlockType.TransportPipe ||
            b == BlockType.Grinder || b == BlockType.ItemPump;

        /// <summary>Seconds by hand, before any tool.</summary>
        static float BaseSeconds(BlockType b)
        {
            if (BlockInfo.IsLeaves(b)) return 0.35f;
            if (BlockInfo.IsPebble(b)) return 0.1f;
            if (b == BlockType.TreeTapBlock) return 0.4f;
            if (BlockInfo.IsLight(b)) return 0.15f;
            if (BlockInfo.IsSapling(b)) return 0.1f;
            if (BlockInfo.IsLog(b)) return 7f;          // punching wood: the early-game grind
            if (BlockInfo.IsOre(b)) return 2.2f;
            switch (b)
            {
                case BlockType.Grass:
                case BlockType.Dirt:
                case BlockType.Sand:
                case BlockType.Clay:
                case BlockType.Snow: return 0.75f;
                case BlockType.Planks:
                case BlockType.CraftingTable:
                case BlockType.Crate: return 2f;
                case BlockType.ClayKiln: return 1.5f;
                case BlockType.RuinBrick:
                case BlockType.SoftStone: return 1.5f;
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
            seconds = BaseSeconds(b);
            if (b == BlockType.Air || BlockInfo.IsLiquid(b)) { seconds = 0f; why = ""; return false; }

            var tool = ItemInfo.Tool(held);
            int tier = ItemInfo.ToolTier(held);
            if (tool == ToolKind.Drill) { seconds = 0.06f; return true; }

            if (ItemInfo.IsPoweredTool(held))
            {
                if (b == BlockType.HardStone || b == BlockType.UraniumOre) { why = "Too hard for this drill"; return false; }
                if (tier < 2 && (b == BlockType.Stone || b == BlockType.GoldOre))
                {
                    why = "Requires an industrial drill";
                    return false;
                }
                if (NeedsPickaxe(b) || IsMachine(b)) seconds = b == BlockType.Stone ? 1.4f : seconds / (tier == 2 ? 3f : 1.9f);
                return true;
            }

            if (NeedsPickaxe(b))
            {
                if (tool != ToolKind.Pickaxe || tier < 1) { why = "Too hard: needs an iron pickaxe"; return false; }
                seconds /= 1.5f;
                return true;
            }
            if (IsWood(b) && tool == ToolKind.Axe) seconds /= tier >= 1 ? 7f : 4f;
            if (IsMachine(b) && tool == ToolKind.Pickaxe) seconds /= 2f;
            return true;
        }

        /// <summary>How many uses breaking this block costs the tool in hand (0 if the tool isn't the right one).</summary>
        public static int Wear(BlockType b, ushort held)
        {
            var tool = ItemInfo.Tool(held);
            if (tool == ToolKind.None || tool == ToolKind.Drill) return 0;
            if (tool == ToolKind.Axe) return IsWood(b) ? 1 : 0;
            if (!NeedsPickaxe(b) && !IsMachine(b)) return 0;
            return b == BlockType.HardStone ? 8 : b == BlockType.Stone ? 4 : 1;
        }

        /// <summary>What breaking this block gives.</summary>
        public static void Drops(BlockType b, int x, int y, int z, List<ItemStack> drops)
        {
            switch (b)
            {
                case BlockType.Air:
                case BlockType.Water:
                case BlockType.Lava: return;
                case BlockType.Grass: drops.Add(ItemStack.Of(BlockType.Dirt)); return;
                case BlockType.FlintPebble: drops.Add(ItemStack.Of(ItemId.Flint)); return;
                case BlockType.IronPebble: drops.Add(ItemStack.Of(ItemId.IronPebble)); return;
                case BlockType.TreeTapBlock: drops.Add(ItemStack.Of(ItemId.TreeTap)); return;
                case BlockType.CoalOre: drops.Add(ItemStack.Of(ItemId.Coal, OreGrade(x, y, z))); return;
                case BlockType.IronOre: drops.Add(ItemStack.Of(ItemId.IronOreChunk, OreGrade(x, y, z))); return;
                case BlockType.CopperOre: drops.Add(ItemStack.Of(ItemId.CopperOreChunk, OreGrade(x, y, z))); return;
                case BlockType.TinOre: drops.Add(ItemStack.Of(ItemId.TinOreChunk, OreGrade(x, y, z))); return;
                case BlockType.CobaltineOre: drops.Add(ItemStack.Of(ItemId.Cobaltine, OreGrade(x, y, z))); return;
            }
            if (BlockInfo.IsLeaves(b))
            {
                // Now and then a stick falls out of the leaves.
                uint h = Noise.Mix((uint)(x * 73856093) ^ (uint)(y * 19349663) ^ (uint)(z * 83492791));
                if ((h & 0xFF) < 40) drops.Add(ItemStack.Of(ItemId.Stick));
                return;
            }
            drops.Add(ItemStack.Of(b));
        }
    }
}
