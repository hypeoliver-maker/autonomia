using System;
using UnityEngine;

namespace Autonomia
{
    public static class Crates
    {
        internal static readonly (BlockType From, ItemId Plate, ItemId Kit, BlockType Result)[] Upgrades =
        {
            (BlockType.Crate, ItemId.IronPlate, ItemId.IronCrateUpgrade, BlockType.IronCrate),
            (BlockType.IronCrate, ItemId.BronzePlate, ItemId.BronzeCrateUpgrade, BlockType.BronzeCrate),
            (BlockType.BronzeCrate, ItemId.GoldPlate, ItemId.GoldCrateUpgrade, BlockType.GoldCrate),
            (BlockType.GoldCrate, ItemId.TitaniumPlate, ItemId.TitaniumCrateUpgrade, BlockType.TitaniumCrate)
        };

        public static int Capacity(BlockType type) => type switch
        {
            BlockType.Crate => 9,
            BlockType.IronCrate => 27,
            BlockType.BronzeCrate => 81,
            BlockType.GoldCrate => 243,
            BlockType.TitaniumCrate => TitaniumSettings.CrateSlots,
            _ => 0
        };

        public static bool IsCrate(BlockType type) => Capacity(type) != 0;

        public static bool IsKit(ushort id) => id == (ushort)ItemId.IronCrateUpgrade ||
            id == (ushort)ItemId.BronzeCrateUpgrade || id == (ushort)ItemId.GoldCrateUpgrade || id == (ushort)ItemId.TitaniumCrateUpgrade;

        public static BlockType Next(BlockType type, ushort kit)
        {
            foreach (var tier in Upgrades)
                if (tier.From == type && (ushort)tier.Kit == kit) return tier.Result;
            return BlockType.Air;
        }
    }

    public sealed partial class Machines
    {
        // Keep the entity reference held by pumps. SetBlock calls OnBlockChanged synchronously
        // and records the same edit as ordinary placement. No frame sees a vacant crate.
        public bool TryUpgradeCrate(Vector3Int p, Inventory bag)
        {
            var world = VoxelWorld.Instance;
            if (world == null || Instance != this || bag == null ||
                (uint)bag.Selected >= Inventory.HotbarSize || !Crates.IsKit(bag.SelectedId)) return false;
            var before = world.GetBlock(p.x,p.y,p.z);
            var after = Crates.Next(before,bag.SelectedId);
            if (after == BlockType.Air) return false;
            // Old empty crates may not have been opened since the world loaded.
            if (!entities.TryGetValue(p,out var crate)) crate = Get(p);
            if (crate == null || crate.Type != before ||
                crate.Slots == null || crate.Slots.Length != Crates.Capacity(before)) return false;

            var old = crate.Slots;
            var expanded = new ItemStack[Crates.Capacity(after)];
            Array.Copy(old,expanded,old.Length);
            world.BeginBatch();
            bool committed = false;
            try
            {
                crate.Type = after;
                crate.Slots = expanded;
                if (!world.SetBlock(p.x,p.y,p.z,after)) return false;
                bag.TakeSelected();
                committed = true;
                return true;
            }
            finally
            {
                try
                {
                    if (!committed)
                    {
                        crate.Type = before;
                        crate.Slots = old;
                        if (world.GetBlock(p.x,p.y,p.z) != before)
                            world.SetBlock(p.x,p.y,p.z,before);
                    }
                }
                finally { world.EndBatch(); }
            }
        }
    }
}
