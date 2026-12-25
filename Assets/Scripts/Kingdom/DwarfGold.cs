using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Dwarf gold (Oliver, 25 Dec 2026): coins the goblins carried off, in the crates of every dungeon but the dwarf kingdom itself. The last
    /// dwarf takes them for his runes (Craftsman.cs). They are put in when a crate is filled, not in the loot tables: those are rolled
    /// with the same dice that draw the dungeon, so one more line there would change dungeons people already know.
    /// </summary>
    public static class DwarfGold
    {
        public static ItemStack[] Into(ItemStack[] loot, StructureKind kind, bool deep, Vector3Int at)
        {
            if (loot == null || kind == StructureKind.DwarfKingdom || kind == StructureKind.JungleRuin) return loot;
            // The same crate always holds the same.
            uint h = Noise.Mix((uint)(at.x * 73856093) ^ Noise.Mix((uint)(at.y * 19349663) ^ Noise.Mix((uint)(at.z * 83492791) + 0x60D5u)));
            bool treasure = false;
            foreach (var s in loot)
                treasure |= s.id == (ushort)ItemId.GoblinRelic || s.id == (ushort)ItemId.RelicOfWar || s.id == (ushort)ItemId.Ruby || s.id == (ushort)ItemId.QuantumCircuit;
            float chance = treasure ? KingdomSettings.TreasureCoinChance : deep ? KingdomSettings.MineCoinChance : KingdomSettings.CoinChance;
            if ((h & 0xFFFF) / 65536f >= chance) return loot;
            int low = treasure ? KingdomSettings.TreasureCoinsMin : KingdomSettings.CoinsMin, high = treasure ? KingdomSettings.TreasureCoinsMax : KingdomSettings.CoinsMax;
            var coins = ItemStack.Of(ItemId.GoldCoin, low + (int)((h >> 16) % (uint)(high - low + 1)));
            var more = new ItemStack[Mathf.Min(9, loot.Length + 1)];   // a crate shows nine stacks: in a full one they lie where the last was
            System.Array.Copy(loot, more, Mathf.Min(loot.Length, more.Length));
            more[more.Length - 1] = coins;
            return more;
        }
    }
}
