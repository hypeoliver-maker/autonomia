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
        // The existing per-stack state travels through every slot, drop and save.
        public float ChargeWh
        {
            get => ItemInfo.IsPoweredTool(id) ? wear / 1000f : 0f;
            set => wear = Mathf.RoundToInt(Mathf.Clamp(value, 0f, ItemInfo.CapacityWh(id)) * 1000f);
        }
        public byte block;  // old saves stored only a block here; Inventory.Migrate moves it into id

        public bool IsEmpty => id == 0 || count <= 0;

        public static ItemStack Of(ushort id, int count = 1) => new ItemStack { id = id, count = count };
        public static ItemStack Of(ItemId id, int count = 1) => Of((ushort)id, count);
        public static ItemStack Of(BlockType b, int count = 1) => Of((ushort)b, count);
    }

    /// <summary>
    /// 36 slots, Minecraft style: slots 0-8 are the hotbar, 9-35 the main inventory. Slot 0 always
    /// holds the recipe book: it cannot be moved, dropped or replaced.
    /// </summary>
    public sealed class Inventory
    {
        public const int HotbarSize = 9;
        public const int Size = 36;
        public const int BookSlot = 0;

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
            if (Selected == BookSlot || Slots[Selected].IsEmpty) return;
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

        public void Clear() { for (int i = 0; i < Size; i++) Slots[i] = default; Selected = 0; EnsureBook(); }

        /// <summary>A new survival player starts with nothing but the recipe book.</summary>
        public void GiveStarterItems() => Clear();

        /// <summary>Puts the recipe book in slot 0 (moving anything that was there elsewhere).</summary>
        public void EnsureBook()
        {
            var first = Slots[BookSlot];
            Slots[BookSlot] = ItemStack.Of(ItemId.RecipeBook);
            if (!first.IsEmpty && first.id != (ushort)ItemId.RecipeBook) Add(first);
            for (int i = 1; i < Size; i++)
                if (Slots[i].id == (ushort)ItemId.RecipeBook) Slots[i] = default;
        }

        /// <summary>Converts slots from old saves (which stored only a block id) and puts the book in place.</summary>
        public void Migrate()
        {
            for (int i = 0; i < Size; i++)
            {
                var st = Slots[i];
                if (st.id == 0 && st.block != 0 && st.count > 0) { st.id = st.block; }
                st.block = 0;
                Slots[i] = st.IsEmpty ? default : st;
            }
            EnsureBook();
        }

        public int Add(BlockType type, int amount) => Add(ItemStack.Of(type, amount));
        public int Add(ItemId id, int amount) => Add(ItemStack.Of(id, amount));

        /// <summary>Adds items, topping up stacks first. Returns how many did not fit.</summary>
        public int Add(ItemStack st)
        {
            if (st.IsEmpty) return 0;
            int amount = st.count, max = ItemInfo.MaxStackOf(st.id);
            if (max > 1)
            {
                for (int i = 1; i < Size && amount > 0; i++)
                {
                    if (Slots[i].IsEmpty || Slots[i].id != st.id || Slots[i].count >= max) continue;
                    int n = Mathf.Min(amount, max - Slots[i].count);
                    Slots[i].count += n; amount -= n;
                }
            }
            for (int i = 1; i < Size && amount > 0; i++)
            {
                if (!Slots[i].IsEmpty) continue;
                int n = Mathf.Min(amount, max);
                Slots[i] = new ItemStack { id = st.id, count = n, wear = st.wear }; amount -= n;
            }
            return amount;
        }

        public int CountOf(ushort id)
        {
            int n = 0;
            foreach (var s in Slots) if (!s.IsEmpty && s.id == id) n += s.count;
            return n;
        }

        /// <summary>Click-to-swap used by the inventory screen; merges equal stacks. Slot 0 (the book) never moves.</summary>
        public void Swap(ref ItemStack held, int slot)
        {
            if (slot == BookSlot) return;
            SlotClick(Slots, slot, ref held, 0);
        }

        /// <summary>
        /// Shared slot behaviour for every screen. Left click: put down / pick up / merge / swap.
        /// Right click: pick up half, or put down one.
        /// </summary>
        public static void SlotClick(ItemStack[] slots, int i, ref ItemStack held, int button)
        {
            var s = slots[i];
            if (button == 1)
            {
                if (held.IsEmpty && !s.IsEmpty)
                {
                    int half = (s.count + 1) / 2;
                    held = new ItemStack { id = s.id, count = half, wear = s.wear };
                    s.count -= half;
                    slots[i] = s.count <= 0 ? default : s;
                }
                else if (!held.IsEmpty && (s.IsEmpty || (s.id == held.id && s.count < ItemInfo.MaxStackOf(s.id))))
                {
                    if (s.IsEmpty) s = new ItemStack { id = held.id, count = 0, wear = held.wear };
                    s.count++; held.count--;
                    slots[i] = s;
                    if (held.count <= 0) held = default;
                }
                return;
            }
            if (!held.IsEmpty && !s.IsEmpty && held.id == s.id && ItemInfo.MaxStackOf(s.id) > 1)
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

        public void Scroll(int dir) => Selected = ((Selected + dir) % HotbarSize + HotbarSize) % HotbarSize;
    }
}
