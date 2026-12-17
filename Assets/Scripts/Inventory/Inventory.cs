using System;
using UnityEngine;

namespace Autonomia
{
    [Serializable]
    public struct ItemStack
    {
        public byte block; // BlockType, 0 = empty
        public int count;
        public bool IsEmpty => block == 0 || count <= 0;
    }

    /// <summary>36 slots, Minecraft style: slots 0-8 are the hotbar, 9-35 the main inventory.</summary>
    public sealed class Inventory
    {
        public const int HotbarSize = 9;
        public const int Size = 36;
        public const int MaxStack = 64;

        public readonly ItemStack[] Slots = new ItemStack[Size];
        public int Selected;

        public BlockType SelectedBlock => Slots[Selected].IsEmpty ? BlockType.Air : (BlockType)Slots[Selected].block;

        /// <summary>Uses up one item of the selected slot (placing a block).</summary>
        public void TakeSelected()
        {
            if (Slots[Selected].IsEmpty) return;
            Slots[Selected].count--;
            if (Slots[Selected].count <= 0) Slots[Selected] = default;
        }

        public void Clear() { for (int i = 0; i < Size; i++) Slots[i] = default; Selected = 0; }

        public void GiveStarterItems()
        {
            Clear();
            Add(BlockType.Grass, 64);
            Add(BlockType.Dirt, 64);
            Add(BlockType.Stone, 64);
        }

        /// <summary>Adds items, topping up stacks first. Returns how many did not fit.</summary>
        public int Add(BlockType type, int amount)
        {
            byte b = (byte)type;
            for (int i = 0; i < Size && amount > 0; i++)
            {
                if (Slots[i].IsEmpty || Slots[i].block != b || Slots[i].count >= MaxStack) continue;
                int n = Mathf.Min(amount, MaxStack - Slots[i].count);
                Slots[i].count += n; amount -= n;
            }
            for (int i = 0; i < Size && amount > 0; i++)
            {
                if (!Slots[i].IsEmpty) continue;
                int n = Mathf.Min(amount, MaxStack);
                Slots[i] = new ItemStack { block = b, count = n }; amount -= n;
            }
            return amount;
        }

        /// <summary>Click-to-swap used by the inventory screen; merges equal stacks.</summary>
        public void Swap(ref ItemStack held, int slot)
        {
            var s = Slots[slot];
            if (!held.IsEmpty && !s.IsEmpty && held.block == s.block)
            {
                int n = Mathf.Min(held.count, MaxStack - s.count);
                s.count += n; held.count -= n;
                if (held.count <= 0) held = default;
                Slots[slot] = s;
                return;
            }
            Slots[slot] = held;
            held = s;
        }

        public void Scroll(int dir) => Selected = ((Selected + dir) % HotbarSize + HotbarSize) % HotbarSize;
    }
}
