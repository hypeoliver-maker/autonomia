using System.Collections.Generic;

namespace Autonomia
{
    /// <summary>What a goblin dungeon crate can hold. Weighted: a bigger weight comes up more often.</summary>
    public static class GoblinLoot
    {
        struct Entry
        {
            public ItemId Item; public int Min, Max, Weight;
            public Entry(ItemId item, int min, int max, int weight) { Item = item; Min = min; Max = max; Weight = weight; }
        }

        // TODO gears: there is no Gear item yet (Items.cs). Oliver wants gears in these crates:
        // when ItemId.Gear exists, add it here, e.g. new Entry(ItemId.Gear, 1, 3, 6).
        static readonly Entry[] Table =
        {
            new Entry(ItemId.ElectronicCircuit, 1, 2, 7),   // the circuit boards
            new Entry(ItemId.CopperCoil,        1, 1, 4),
            new Entry(ItemId.TinWire,           2, 5, 6),
            new Entry(ItemId.IronIngot,         2, 6, 6),
            new Entry(ItemId.CopperIngot,       2, 5, 5),
            new Entry(ItemId.TinIngot,          2, 4, 4),
            new Entry(ItemId.SiliconWafer,      1, 1, 2),
            new Entry(ItemId.BatteryCell,       1, 1, 2),
            new Entry(ItemId.DenseCopperCoil,   1, 1, 1),   // rare
            new Entry(ItemId.Coal,              3, 8, 3),
        };

        /// <summary>Rolls the contents of one crate. A crate has 9 slots, so there are never more than 9 stacks.</summary>
        public static ItemStack[] Roll(System.Random rng, int stacks, bool withCircuit)
        {
            if (stacks > 9) stacks = 9;
            var result = new List<ItemStack>();
            if (withCircuit)
            {
                var c = Table[0];
                result.Add(ItemStack.Of(c.Item, rng.Next(c.Min, c.Max + 1)));
            }
            while (result.Count < stacks)
            {
                var e = Pick(rng);
                bool already = false;
                foreach (var s in result) if (s.id == (ushort)e.Item) { already = true; break; }
                if (already) continue;                       // one stack per item type in a crate
                result.Add(ItemStack.Of(e.Item, rng.Next(e.Min, e.Max + 1)));
            }
            return result.ToArray();
        }

        static Entry Pick(System.Random rng)
        {
            int total = 0;
            foreach (var e in Table) total += e.Weight;
            int roll = rng.Next(total);
            foreach (var e in Table)
            {
                if (roll < e.Weight) return e;
                roll -= e.Weight;
            }
            return Table[0];
        }
    }
}
