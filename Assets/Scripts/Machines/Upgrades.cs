using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The rune slots of a machine (Oliver, 25 Dec 2026; what a rune does: Kingdom/Runes.cs, the numbers: Kingdom/KingdomSettings.cs).
    /// Three beside the panel of every powered machine that makes something and of every battery box, one rune in each. They are saved and
    /// sent with the machine and come back to you when you break it.
    /// </summary>
    public sealed partial class Machines
    {
        /// <summary>Empty rune slots for a machine that takes runes, else null.</summary>
        static ItemStack[] RuneRack(BlockType t) => Runes.Fits(t) ? new ItemStack[KingdomSettings.RuneSlots] : null;

        static ItemStack[] RuneRack(BlockType t, ItemStack[] saved)
        {
            var rack = RuneRack(t);
            if (rack != null && saved != null && saved.Length == rack.Length)
                for (int i = 0; i < rack.Length; i++) if (!saved[i].IsEmpty && Runes.Fits(t, saved[i].id)) rack[i] = saved[i];
            return rack;
        }

        /// <summary>Watt-hours this very box holds, with its storage runes.</summary>
        public static float CapacityWh(BlockEntity e) => CapacityWh(e.Type) * Runes.Storage(e);

        /// <summary>Watts this very machine asks for at full work, with its runes (0 for one that needs none).</summary>
        public static float DrawW(BlockEntity e)
        {
            var t = e.Type;
            float w = IsElectricFurnace(t) ? FurnaceDrawW(t) : IsProcessor(t) ? ProcessW(t) : IsRefinery(t) ? RefineryW(t) : IsExtractor(t) ? ExtractorW(t) : IsAutoFarm(t) ? FarmW(t) : DeepItems.AutoSize(t) is int size && size > 0 ? DeepSettings.AutoW[size - 3] : 0f;
            return w * Runes.Power(e);
        }

        /// <summary>What the bounty runes add to pieces just made, straight into the output slot. What finds no room there waits for the next time.</summary>
        static void AddBounty(BlockEntity e, ref ItemStack output, int made)
        {
            int more = Runes.Extra(e, made);
            if (more <= 0 || output.IsEmpty) return;
            int fits = Mathf.Clamp(ItemInfo.MaxStackOf(output.id) - output.count, 0, more);
            output.count += fits;
            e.Bonus += Mathf.Min(1f, more - fits);
        }

        /// <summary>One rune out of 'from' into a free slot of the machine. False if it does not belong there or all are full.</summary>
        public static bool PutRune(BlockEntity e, ref ItemStack from)
        {
            if (e?.Runes == null || from.IsEmpty || !Runes.Fits(e.Type, from.id)) return false;
            for (int i = 0; i < e.Runes.Length; i++) if (e.Runes[i].IsEmpty) { Inventory.Move(ref from, ref e.Runes[i], 1); return true; }
            return false;
        }

        /// <summary>A click on a rune slot: takes the rune out, puts one in, or swaps two single ones.</summary>
        public static void ClickRune(BlockEntity e, int i, ref ItemStack held)
        {
            if (e?.Runes == null || i < 0 || i >= e.Runes.Length) return;
            if (held.IsEmpty) { (held, e.Runes[i]) = (e.Runes[i], default); return; }
            if (!Runes.Fits(e.Type, held.id)) return;
            if (e.Runes[i].IsEmpty) Inventory.Move(ref held, ref e.Runes[i], 1);
            else if (held.count == 1) (held, e.Runes[i]) = (e.Runes[i], held);
        }
    }
}
