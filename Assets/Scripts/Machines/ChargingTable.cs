using UnityEngine;

namespace Autonomia
{
    /// <summary>Numbers of the three charging tables (Oliver, 22 Dec 2026). Each holds what its battery box holds and takes in
    /// and gives out power as fast (PowerSettings); only the charging below is its own.</summary>
    public static class ChargingSettings
    {
        /// <summary>Watt-hours a second a table puts into tools, by tier. (A battery box's charge slot: 0.5.)</summary>
        public const float BasicWhPerSecond = 10f, IndustrialWhPerSecond = 25f, AdvancedWhPerSecond = 60f;
    }

    /// <summary>
    /// Charging tables: a battery box that charges very fast. It fills the powered tool put in its slot, and, when somebody
    /// stands on it, every powered tool they carry and the battery pack or hoverpack they wear. One speed per table: the slot
    /// and the people on it share it. Runs where the machines run (single player or the host).
    /// </summary>
    public sealed partial class Machines
    {
        public static bool IsChargingTable(BlockType t) => t >= BlockType.ChargingTable && t <= BlockType.AdvancedChargingTable || t == BlockType.TitaniumChargingTable;

        /// <summary>The battery box whose size and power limit a charging table shares (and is crafted from).</summary>
        public static BlockType ChargerBattery(BlockType t) =>
            t == BlockType.TitaniumChargingTable ? BlockType.TitaniumBatteryBox :
            t == BlockType.AdvancedChargingTable ? BlockType.AdvancedIndustrialBatteryBox :
            t == BlockType.IndustrialChargingTable ? BlockType.IndustrialBatteryBox : BlockType.BatteryBox;

        public static float ChargeWhPerSecond(BlockType t) =>
            t == BlockType.TitaniumChargingTable ? TitaniumSettings.ChargeWhPerSecond :
            t == BlockType.AdvancedChargingTable ? ChargingSettings.AdvancedWhPerSecond :
            t == BlockType.IndustrialChargingTable ? ChargingSettings.IndustrialWhPerSecond :
            t == BlockType.ChargingTable ? ChargingSettings.BasicWhPerSecond : 0.5f;   // 0.5: a battery box's own slot

        /// <summary>Is somebody with these feet standing on the block at p?</summary>
        public static bool StandsOn(Vector3 feet, Vector3Int p) =>
            feet.x >= p.x - 0.3f && feet.x <= p.x + 1.3f && feet.z >= p.z - 0.3f && feet.z <= p.z + 1.3f &&
            feet.y >= p.y + 0.9f && feet.y <= p.y + 1.3f;

        /// <summary>One tick of a battery's or table's charging, out of the energy it stores.</summary>
        void ChargeFrom(BlockEntity b, float dt)
        {
            float budget = Mathf.Min(b.Energy, dt * ChargeWhPerSecond(b.Type));
            if (ItemInfo.IsPoweredTool(b.Slots[0].id)) budget -= TopUp(b, ref b.Slots[0], budget);
            if (!IsChargingTable(b.Type)) return;
            var gm = GameManager.Instance;
            foreach (var who in WorldPlayers.All())
            {
                if (!StandsOn(who.Feet, b.Pos)) continue;
                var state = who.Remote ?? gm.Local;
                budget = Mathf.Min(b.Energy, ChargeCarried(b, state.Equip, state.Inventory.Slots, budget));
            }
        }

        /// <summary>Fills what somebody carries: the worn pack first, then their bag. Returns what is left of the budget.</summary>
        public static float ChargeCarried(BlockEntity b, ItemStack[] worn, ItemStack[] bag, float budget)
        {
            if (worn != null)
                for (int i = 0; i < worn.Length && budget > 0f; i++)
                    if (ItemInfo.IsPoweredTool(worn[i].id)) budget -= TopUp(b, ref worn[i], budget);
            for (int i = 0; i < bag.Length && budget > 0f; i++)
                if (ItemInfo.IsPoweredTool(bag[i].id)) budget -= TopUp(b, ref bag[i], budget);
            return budget;
        }

        // Moves whole milliwatt-hours only (a tool stores them), so energy is never made or lost by rounding.
        static float TopUp(BlockEntity b, ref ItemStack tool, float budget)
        {
            int milli = Mathf.Min(Mathf.FloorToInt(Mathf.Min(b.Energy, budget) * 1000f), ItemInfo.CapacityWh(tool.id) * 1000 - tool.wear);
            if (milli <= 0) return 0f;
            float before = tool.ChargeWh;
            tool.wear += milli;   // wear is the stored mWh of a powered tool
            float moved = tool.ChargeWh - before;
            b.Energy = Mathf.Max(0f, b.Energy - moved);
            b.Running = true;
            return moved;
        }
    }
}
