using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Industrial tier 2 (Oliver, 21 Dec 2026). Numbers in Machines/IndustrialSettings.cs and Machines/PowerSettings.cs.
    ///
    /// Industrial electric furnace, industrial macerator: the plain machine at 2 x the power and 2 x the speed
    /// (IndustrialSettings.PowerCostFactor, SpeedFactor). They run through the same code as the plain ones
    /// (Machines.cs TickNetwork, Machines/Processing.cs).
    /// Gasoline generator: burns gasoline (and only gasoline) for 2 x the coal generator's power.
    /// Refinery: draws power while it has a batch of oil (RefineryOilPerBatch litres, from the pipes) and room in its
    /// output slot, and every RefinerySeconds makes RefineryGasolinePerBatch gasoline items into that slot. A pump or an item
    /// pipe can take the gasoline out and feed it to a gasoline generator.
    /// Golden power cable: a power block that carries PowerSettings.GoldWireW (see RebuildNetworks).
    /// </summary>
    public sealed partial class Machines
    {
        public static bool IsRefinery(BlockType t) => t == BlockType.Refinery || t == BlockType.TitaniumRefinery;
        public static float RefineryW(BlockType t) => t == BlockType.TitaniumRefinery ? TitaniumSettings.RefineryW : IndustrialSettings.RefineryW;
        public static float RefinerySeconds(BlockType t) => t == BlockType.TitaniumRefinery ? TitaniumSettings.RefinerySeconds : IndustrialSettings.RefinerySeconds;
        /// <summary>Gasoline out of one batch of oil.</summary>
        public static int RefineryGasoline(BlockType t) => t == BlockType.TitaniumRefinery ? TitaniumSettings.RefineryGasoline : IndustrialSettings.RefineryGasolinePerBatch;

        /// <summary>True if the refinery holds a batch of oil and its output slot has room for the gasoline.</summary>
        public static bool CanRefine(BlockEntity e)
        {
            if (e == null || !IsRefinery(e.Type) || e.Slots == null || e.Slots.Length < 1) return false;
            if (e.Fluid != BlockType.Oil || e.FluidAmount < IndustrialSettings.RefineryOilPerBatch - 0.001f) return false;
            var o = e.Slots[0];
            ushort gas = (ushort)ItemId.Gasoline;
            return o.IsEmpty || (o.id == gas && o.wear == 0 && o.count + RefineryGasoline(e.Type) <= ItemInfo.MaxStackOf(gas));
        }

        /// <summary>Runs a refinery for this many seconds of full power (less when the network is short).</summary>
        void RunRefinery(BlockEntity e, float work)
        {
            e.Running = work > 0f;
            if (work <= 0f) return;
            e.Progress += work;
            if (e.Progress < RefinerySeconds(e.Type)) return;
            e.Progress = 0f;
            if (!CanRefine(e)) return;
            TakeFluid(e, IndustrialSettings.RefineryOilPerBatch);
            int n = RefineryGasoline(e.Type);
            if (e.Slots[0].IsEmpty) e.Slots[0] = ItemStack.Of(ItemId.Gasoline, n);
            else e.Slots[0].count += n;
            AddBounty(e, ref e.Slots[0], n);
            Sfx.MachineComplete(e.Pos);
            fluidViewDirty = true;
        }
    }
}
