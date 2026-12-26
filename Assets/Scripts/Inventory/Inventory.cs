using System;
using UnityEngine;

namespace Autonomia
{
    [Serializable]
    public struct ItemStack
    {
        public ushort id;   // item id (see ItemId): 1..255 are blocks, 256+ items; 0 = empty
        public int count;
        public int wear;    // durability used, or stored mWh for powered tools (never both)
        public int mods;    // the upgrades of power armor and the power claw (DeepDark/PowerSuit.cs), 0 for everything else
        // The existing per-stack state travels through every slot, drop and save.
        public float ChargeWh
        {
            get => ItemInfo.IsPoweredTool(id) ? wear / 1000f : 0f;
            set => wear = Mathf.RoundToInt(Mathf.Clamp(value, 0f, ItemInfo.CapacityWh(this)) * 1000f);
        }
        public byte block;  // old saves stored only a block here; Inventory.Migrate moves it into id

        public bool IsEmpty => id == 0 || count <= 0;

        public static ItemStack Of(ushort id, int count = 1) => new ItemStack { id = id, count = count };
        public static ItemStack Of(ItemId id, int count = 1) => Of((ushort)id, count);
        public static ItemStack Of(BlockType b, int count = 1) => Of((ushort)b, count);
    }

    /// <summary>
    /// 36 slots, Minecraft style: slots 0-8 are the hotbar, 9-35 the main inventory. All of them are free:
    /// the recipe book used to sit in slot 0, now the recipes are in the item book beside the inventory.
    /// </summary>
    public sealed class Inventory
    {
        public const int HotbarSize = 9;
        public const int Size = 36;
        /// <summary>No slot is reserved any more (the recipe book is gone). Kept so old checks against it compile.</summary>
        public const int BookSlot = -1;

        public readonly ItemStack[] Slots = new ItemStack[Size];
        public int Selected;

        public ItemStack SelectedStack => Slots[Selected];
        public ushort SelectedId => Slots[Selected].IsEmpty ? (ushort)0 : Slots[Selected].id;

        /// <summary>The selected slot as a block to place, or Air if it is not a placeable block.</summary>
        public BlockType SelectedBlock
        {
            get
            {
                ushort id = SelectedId;
                if (!ItemInfo.IsBlock(id)) return BlockType.Air;
                var b = (BlockType)id;
                return b == BlockType.Water || b == BlockType.Lava ? BlockType.Air : b;
            }
        }

        /// <summary>Uses up one item of the selected slot (placing a block, eating).</summary>
        public void TakeSelected()
        {
            if (Slots[Selected].IsEmpty) return;
            Slots[Selected].count--;
            if (Slots[Selected].count <= 0) Slots[Selected] = default;
        }

        /// <summary>Wears the selected tool. Returns true if it broke.</summary>
        public bool WearSelected(int uses)
        {
            var st = Slots[Selected];
            int dur = ItemInfo.Durability(st.id);
            if (st.IsEmpty || dur <= 0 || uses <= 0) return false;
            st.wear += uses;
            if (st.wear >= dur) { Slots[Selected] = default; return true; }
            Slots[Selected] = st;
            return false;
        }

        public void Clear() { for (int i = 0; i < Size; i++) Slots[i] = default; Selected = 0; }

        /// <summary>A new survival player starts with nothing.</summary>
        public void GiveStarterItems() => Clear();

        /// <summary>Takes the old recipe book out of saves that still have one (its recipes are in the item book now).</summary>
        public void RemoveOldBook()
        {
            for (int i = 0; i < Size; i++)
                if (Slots[i].id == (ushort)ItemId.RecipeBook) Slots[i] = default;
        }

        /// <summary>Converts slots from old saves (which stored only a block id) and takes out the old recipe book.</summary>
        public void Migrate()
        {
            for (int i = 0; i < Size; i++)
            {
                var st = Slots[i];
                if (st.id == 0 && st.block != 0 && st.count > 0) { st.id = st.block; }
                st.block = 0;
                Slots[i] = st.IsEmpty ? default : st;
            }
            RemoveOldBook();
        }

        public int Add(BlockType type, int amount) => Add(ItemStack.Of(type, amount));
        public int Add(ItemId id, int amount) => Add(ItemStack.Of(id, amount));

        /// <summary>Is there room for at least one of these?</summary>
        public bool HasRoom(ItemStack st)
        {
            int max = ItemInfo.MaxStackOf(st.id);
            for (int i = 0; i < Size; i++)
                if (Slots[i].IsEmpty || max > 1 && Slots[i].id == st.id && Slots[i].wear == st.wear && Slots[i].count < max) return true;
            return false;
        }

        /// <summary>Adds items, topping up stacks first. Returns how many did not fit.</summary>
        public int Add(ItemStack st)
        {
            if (st.IsEmpty) return 0;
            int amount = st.count, max = ItemInfo.MaxStackOf(st.id);
            if (max > 1)
            {
                for (int i = 0; i < Size && amount > 0; i++)
                {
                    if (Slots[i].IsEmpty || Slots[i].id != st.id || Slots[i].wear != st.wear || Slots[i].count >= max) continue;
                    int n = Mathf.Min(amount, max - Slots[i].count);
                    Slots[i].count += n; amount -= n;
                }
            }
            for (int i = 0; i < Size && amount > 0; i++)
            {
                if (!Slots[i].IsEmpty) continue;
                int n = Mathf.Min(amount, max);
                Slots[i] = new ItemStack { id = st.id, count = n, wear = st.wear, mods = st.mods }; amount -= n;
            }
            return amount;
        }

        public int CountOf(ushort id)
        {
            int n = 0;
            foreach (var s in Slots) if (!s.IsEmpty && s.id == id) n += s.count;
            return n;
        }

        /// <summary>Click-to-swap used by the inventory screen; merges equal stacks.</summary>
        public void Swap(ref ItemStack held, int slot)
        {
            SlotClick(Slots, slot, ref held, 0);
        }

        /// <summary>
        /// Shared slot behaviour for every screen. Left click: put down / pick up / merge / swap.
        /// Right click: pick up half, or put down one.
        /// </summary>
        public static void SlotClick(ItemStack[] slots, int i, ref ItemStack held, int button)
        {
            if (button != 0 && button != 1) return;
            var s = slots[i];
            if (button == 1)
            {
                if (held.IsEmpty && !s.IsEmpty)
                {
                    int half = (s.count + 1) / 2;
                    held = new ItemStack { id = s.id, count = half, wear = s.wear, mods = s.mods };
                    s.count -= half;
                    slots[i] = s.count <= 0 ? default : s;
                }
                else if (!held.IsEmpty && (s.IsEmpty || (s.id == held.id && s.wear == held.wear && s.count < ItemInfo.MaxStackOf(s.id))))
                {
                    if (s.IsEmpty) s = new ItemStack { id = held.id, count = 0, wear = held.wear, mods = held.mods };
                    s.count++; held.count--;
                    slots[i] = s;
                    if (held.count <= 0) held = default;
                }
                return;
            }
            if (!held.IsEmpty && !s.IsEmpty && held.id == s.id && held.wear == s.wear && ItemInfo.MaxStackOf(s.id) > 1)
            {
                int n = Mathf.Min(held.count, ItemInfo.MaxStackOf(s.id) - s.count);
                s.count += n; held.count -= n;
                if (held.count <= 0) held = default;
                slots[i] = s;
                return;
            }
            slots[i] = held;
            held = s;
        }

        // Every input route (click, drag, hotkey, quick move) uses the same machine filters.
        public static bool Accepts(BlockEntity machine, int index, ushort id)
        {
            if (machine == null || Crates.IsCrate(machine.Type)) return true;
            switch (machine.Type)
            {
                case BlockType.ClayKiln:
                    if (index == 1) return ItemInfo.FuelSeconds(id) > 0;
                    return index == 0 && Recipes.SmeltFor(id)?.ElectricOnly == false;
                case BlockType.Generator:
                case BlockType.TitaniumGenerator: case BlockType.GasolineGenerator: case BlockType.UraniumReactor: return index == 0 && Machines.GeneratorFuelSeconds(machine.Type, id) > 0;
                case BlockType.ElectricFurnace:
                case BlockType.TitaniumFurnace: case BlockType.IndustrialElectricFurnace: return index == 0 && Recipes.SmeltFor(id)?.BlastOnly == false;
                case BlockType.BlastFurnace: return index == 0 && Recipes.SmeltFor(id) != null;
                case BlockType.AutoCraftingTable: case BlockType.AutoCraftingTable4: case BlockType.AutoCraftingTable5:
                    return index < machine.Slots.Length - 1 && (machine.Filter == null || machine.Filter[index] == id);
                case BlockType.ResearchTable: return id == (ushort)(index == 0 ? ItemId.DataCartridge : ItemId.AdvancedCartridge);
                case BlockType.ServerRack: return id == (ushort)ItemId.ProcessorBlade || id == (ushort)ItemId.SilverProcessor;
                case BlockType.ArmorWorkbench: return PowerSuit.IsPart(id);
                case BlockType.BatteryBox:
                case BlockType.IndustrialBatteryBox:
                case BlockType.TitaniumBatteryBox: case BlockType.AdvancedIndustrialBatteryBox: return index == 0 && ItemInfo.IsPoweredTool(id);
                case BlockType.Grinder:
                case BlockType.Macerator:
                case BlockType.TitaniumMacerator: case BlockType.IndustrialMacerator:
                case BlockType.TitaniumSmasher: case BlockType.IngotSmasher: return index == 0 && Machines.ProcessResult(machine.Type, id, out _, out _);
                case BlockType.Windmill: return id == (ushort)ItemId.WindTurbine;
                case BlockType.ChargingTable: case BlockType.IndustrialChargingTable:
                case BlockType.TitaniumChargingTable: case BlockType.AdvancedChargingTable: return ItemInfo.IsPoweredTool(id);
                case BlockType.AutoFarm:
                case BlockType.IndustrialAutoFarm:
                case BlockType.AdvancedAutoFarm: return index < Machines.SeedSlots && id == (ushort)Crops.Seed((CropKind)index);
                default: return false;
            }
        }

        /// <summary>A slot you can put things in but not take them out of: the seed store of an automatic farming block.</summary>
        public static bool Locked(BlockEntity machine, int index) =>
            machine != null && Machines.IsAutoFarm(machine.Type) && index >= 0 && index < Machines.SeedSlots;

        public static int Move(ref ItemStack from, ref ItemStack to, int limit)
        {
            if (from.IsEmpty || (!to.IsEmpty && (to.id != from.id || to.wear != from.wear))) return 0;
            int space = ItemInfo.MaxStackOf(from.id) - (to.IsEmpty ? 0 : to.count);
            int n = Mathf.Min(limit, Mathf.Min(from.count, space));
            if (n <= 0) return 0;
            if (to.IsEmpty) { to = from; to.count = 0; }
            to.count += n;
            from.count -= n;
            if (from.count == 0) from = default;
            return n;
        }

        // Only deposit item types the crate already holds. QuickMove fills compatible
        // stacks first, then empty slots, leaving overflow in the same backpack slot.
        public void QuickStack(BlockEntity crate)
        {
            if (crate?.Slots == null || !Crates.IsCrate(crate.Type) || crate.Slots == Slots) return;
            for (int i = HotbarSize; i < Slots.Length; i++)
            {
                if (Slots[i].IsEmpty) continue;
                foreach (var stored in crate.Slots)
                {
                    if (stored.IsEmpty || stored.id != Slots[i].id) continue;
                    QuickMove(Slots, i, crate);
                    break;
                }
            }
        }

        public void SortBackpack() => SortStorage(Slots, HotbarSize);

        public static void SortCrate(BlockEntity crate)
        {
            if (crate != null && Crates.IsCrate(crate.Type)) SortStorage(crate.Slots, 0);
        }

        // Reorder only the requested range. Keep the array itself so open containers and
        // pumps still reference the same slots. Move enforces wear, charge and stack limits.
        static void SortStorage(ItemStack[] slots, int start)
        {
            var entries = new (string name, ItemStack stack)[slots.Length - start];
            int count = 0;
            for (int i = start; i < slots.Length; i++)
                if (!slots[i].IsEmpty) entries[count++] = (ItemInfo.Name(slots[i].id), slots[i]);

            Array.Sort(entries, 0, count, System.Collections.Generic.Comparer<(string name, ItemStack stack)>.Create((a,b) =>
            {
                int order = StringComparer.OrdinalIgnoreCase.Compare(a.name, b.name);
                if (order != 0) return order;
                order = a.stack.id.CompareTo(b.stack.id);
                return order != 0 ? order : a.stack.wear.CompareTo(b.stack.wear);
            }));

            int write = start;
            for (int i = 0; i < count; i++)
            {
                var stack = entries[i].stack;
                if (write > start) Move(ref stack, ref slots[write-1], int.MaxValue);
                if (!stack.IsEmpty) slots[write++] = stack;
            }
            Array.Clear(slots, write, slots.Length - write);
        }

        public void QuickMove(ItemStack[] source, int index, BlockEntity machine)
        {
            var target = source == Slots && machine != null ? machine.Slots : Slots;
            if (target == null) return;
            if (source != Slots && machine != null && source == machine.Slots && Locked(machine, index)) return;   // these seeds stay in
            int start = 0, end = target.Length;
            if (source == target)
            {
                if (index < HotbarSize) start = HotbarSize;
                else end = HotbarSize;
            }
            ref var stack = ref source[index];
            for (int pass = 0; pass < 2 && !stack.IsEmpty; pass++)
            for (int i = start; i < end && !stack.IsEmpty; i++)
            {
                if (target[i].IsEmpty != (pass == 1)) continue;
                if (target != Slots && !Accepts(machine, i, stack.id)) continue;
                Move(ref stack, ref target[i], stack.count);
            }
        }

        public void Scroll(int dir) => Selected = ((Selected + dir) % HotbarSize + HotbarSize) % HotbarSize;
    }
}
