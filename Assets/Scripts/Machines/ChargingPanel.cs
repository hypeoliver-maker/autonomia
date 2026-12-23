using UnityEngine;
using static Autonomia.Workshop;

namespace Autonomia
{
    /// <summary>A charging table's screen (the tool slot itself is drawn by UI/ContainerUI.cs).</summary>
    public static class ChargingPanel
    {
        public static void Draw(BlockEntity m, Rect top)
        {
            float wh = Machines.CapacityWh(m.Type);
            Text(At(top, 0, 8, 106, 23), "Charge tool", 14, Ink, 0, true);
            Text(At(top, 120, 7, 335, 28), "Stored energy", 16, Ink, -1, true);
            Text(At(top, 120, 7, 335, 28), $"{m.Energy:0.##} / {wh:0} Wh", 16, Moss, 1, true);
            Meter(At(top, 120, 42, 335, 25), m.Energy / wh);
            Text(At(top, 120, 73, 335, 25), $"Charges {Machines.ChargeWhPerSecond(m.Type):0} Wh a second   /   {Machines.RateW(m.Type):0} W limit", 14, Muted, -1);
            Text(At(top, 14, 112, 441, 24), m.PowerW > 0.05f ? $"Filling from the wire   {m.PowerW:0} W" : m.PowerW < -0.05f ? $"Feeding the wire   {-m.PowerW:0} W" : "Idle", 14, Moss, -1, true);
            int capacity = ItemInfo.CapacityWh(m.Slots[0].id);
            if (capacity > 0)
            {
                Text(At(top, 14, 140, 236, 24), $"Tool   {m.Slots[0].ChargeWh:0.##} / {capacity} Wh", 14, Moss, -1, true);
                Meter(At(top, 251, 144, 204, 14), m.Slots[0].ChargeWh / capacity);
            }
            Text(At(top, 14, 170, 441, 22), "Stand on the table to charge everything you carry.", 14, Muted, -1);
        }
    }
}
