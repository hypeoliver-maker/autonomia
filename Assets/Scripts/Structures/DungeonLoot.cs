using System.Collections.Generic;

namespace Autonomia
{
    /// <summary>
    /// Loot tables for the bigger dungeons (fort, ship crash, mineshafts, hideout). Weighted: a bigger
    /// weight comes up more often. Every crate holds at most 9 stacks and one stack per item type.
    /// </summary>
    public static class DungeonLoot
    {
        public struct Entry
        {
            public ushort Item; public int Min, Max, Weight;
            public Entry(ItemId item, int min, int max, int weight) { Item = (ushort)item; Min = min; Max = max; Weight = weight; }
            public Entry(BlockType block, int min, int max, int weight) { Item = (ushort)block; Min = min; Max = max; Weight = weight; }
        }

        /// <summary>Fort treasure room: the good stuff.</summary>
        public static readonly Entry[] FortTreasure =
        {
            new Entry(ItemId.ElectronicCircuit, 2, 4, 6),
            new Entry(ItemId.AdvancedCircuit,   1, 1, 2),
            new Entry(ItemId.IronGear,          2, 4, 5),
            new Entry(ItemId.IronPlate,         3, 6, 5),
            new Entry(ItemId.CopperCoil,        1, 2, 4),
            new Entry(ItemId.DenseCopperCoil,   1, 1, 2),
            new Entry(ItemId.BatteryCell,       1, 2, 3),
            new Entry(ItemId.Cobaltine,         1, 2, 2),
            new Entry(ItemId.IronIngot,         4, 10, 5),
            new Entry(ItemId.CopperIngot,       4, 8, 4),
            new Entry(ItemId.IronSword,         1, 1, 2),
        };

        /// <summary>Fort supply crates and hideout crates: what goblins hoard day to day.</summary>
        public static readonly Entry[] Supplies =
        {
            new Entry(ItemId.ElectronicCircuit, 1, 2, 4),
            new Entry(ItemId.IronIngot,         2, 5, 6),
            new Entry(ItemId.CopperIngot,       2, 4, 5),
            new Entry(ItemId.TinIngot,          2, 4, 4),
            new Entry(ItemId.TinWire,           2, 5, 4),
            new Entry(ItemId.IronGear,          1, 2, 3),
            new Entry(ItemId.Coal,              4, 10, 5),
            new Entry(ItemId.CookedChicken,     2, 5, 4),
            new Entry(ItemId.RawChicken,        2, 4, 3),
            new Entry(BlockType.Torch,          4, 10, 4),
        };

        /// <summary>The crashed ship's cargo (the quantum circuit is added on top of this).</summary>
        public static readonly Entry[] Ship =
        {
            new Entry(ItemId.SiliconWafer,      2, 4, 6),
            new Entry(ItemId.AdvancedCircuit,   1, 2, 4),
            new Entry(ItemId.ElectronicCircuit, 2, 4, 5),
            new Entry(ItemId.BatteryCell,       2, 3, 5),
            new Entry(ItemId.DenseCopperCoil,   1, 2, 4),
            new Entry(ItemId.CopperCoil,        1, 3, 4),
            new Entry(ItemId.MachineCasing,     1, 2, 3),
            new Entry(ItemId.CopperPlate,       2, 5, 3),
            new Entry(ItemId.TinPlate,          2, 5, 3),
        };

        /// <summary>A working goblin mine: fresh ore and fuel.</summary>
        public static readonly Entry[] Mine =
        {
            new Entry(ItemId.IronOreChunk,      4, 12, 6),
            new Entry(ItemId.CopperOreChunk,    4, 12, 5),
            new Entry(ItemId.TinOreChunk,       3, 10, 4),
            new Entry(ItemId.Coal,              6, 16, 6),
            new Entry(ItemId.IronIngot,         2, 5, 3),
            new Entry(ItemId.ElectronicCircuit, 1, 1, 2),
            new Entry(BlockType.Torch,          6, 12, 3),
            new Entry(ItemId.Cobaltine,         1, 1, 1),
        };

        /// <summary>An abandoned mine: what the old miners left behind.</summary>
        public static readonly Entry[] OldMine =
        {
            new Entry(ItemId.Coal,              3, 10, 6),
            new Entry(ItemId.IronOreChunk,      2, 6, 5),
            new Entry(ItemId.CopperOreChunk,    2, 6, 4),
            new Entry(ItemId.IronIngot,         1, 3, 3),
            new Entry(ItemId.Stick,             3, 8, 4),
            new Entry(BlockType.Torch,          2, 6, 4),
            new Entry(BlockType.Planks,         4, 10, 3),
            new Entry(ItemId.IronPickaxe,       1, 1, 1),
            new Entry(ItemId.ElectronicCircuit, 1, 1, 2),
        };

        /// <summary>The treasure room of a tier 2 maze (GoblinMaze.cs): the best loot under the ground.</summary>
        public static readonly Entry[] DeepTreasure =
        {
            new Entry(ItemId.Ruby,              2, 4, 5),
            new Entry(ItemId.Sapphire,          1, 3, 4),
            new Entry(ItemId.GoldIngot,         4, 9, 6),
            new Entry(ItemId.GoldPlate,         2, 4, 4),
            new Entry(ItemId.NickelIngot,       4, 9, 5),
            new Entry(ItemId.RefinedIronIngot,  4, 8, 5),
            new Entry(ItemId.IndustrialCircuit, 1, 3, 4),
            new Entry(ItemId.AdvancedCircuit,   1, 3, 4),
            new Entry(ItemId.Cobaltine,         2, 4, 3),
            new Entry(ItemId.RubySword,         1, 1, 1),
            new Entry(ItemId.RelicOfWar,        1, 1, 1),
        };

        /// <summary>The dwarf kingdom: what they left behind. No coins: those are only in goblin hands (Oliver, 25 Dec 2026).</summary>
        public static readonly Entry[] Dwarven =
        {
            new Entry(ItemId.GoldIngot,         3, 7, 5),
            new Entry(ItemId.GoldPlate,         1, 3, 4),
            new Entry(ItemId.RefinedIronIngot,  3, 7, 5),
            new Entry(ItemId.NickelIngot,       3, 7, 4),
            new Entry(ItemId.Ruby,              1, 2, 3),
            new Entry(ItemId.Sapphire,          1, 2, 3),
            new Entry(ItemId.IndustrialCircuit, 1, 2, 3),
            new Entry(ItemId.IronGear,          2, 4, 4),
            new Entry(ItemId.Coal,              6, 14, 4),
            new Entry(BlockType.Lantern,        1, 3, 3),
            new Entry(ItemId.IronPickaxe,       1, 1, 2),
            new Entry(ItemId.TitaniumOreChunk,  1, 3, 1),
        };

        /// <summary>Rolls one crate: the 'must' stacks first, then picks from the table up to 'stacks'.</summary>
        public static ItemStack[] Roll(System.Random rng, Entry[] table, int stacks, params ItemStack[] must)
        {
            if (stacks > 9) stacks = 9;
            var result = new List<ItemStack>(must);
            if (stacks < result.Count) stacks = result.Count;
            int distinct = 0;
            foreach (var e in table) if (!Has(result, e.Item)) distinct++;
            stacks = System.Math.Min(stacks, result.Count + distinct);
            while (result.Count < stacks)
            {
                var e = Pick(rng, table);
                if (Has(result, e.Item)) continue;   // one stack per item type in a crate
                result.Add(ItemStack.Of(e.Item, rng.Next(e.Min, e.Max + 1)));
            }
            return result.ToArray();
        }

        static bool Has(List<ItemStack> list, ushort id)
        {
            foreach (var s in list) if (s.id == id) return true;
            return false;
        }

        static Entry Pick(System.Random rng, Entry[] table)
        {
            int total = 0;
            foreach (var e in table) total += e.Weight;
            int roll = rng.Next(total);
            foreach (var e in table)
            {
                if (roll < e.Weight) return e;
                roll -= e.Weight;
            }
            return table[0];
        }
    }
}
