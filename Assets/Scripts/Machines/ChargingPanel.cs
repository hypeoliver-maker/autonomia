using UnityEngine;

namespace Autonomia
{
    /// <summary>The screen of battery boxes and charging tables: one big battery (UI/MachineFace.cs). The tool slot is drawn by UI/MachinePanels.cs.</summary>
    public static class ChargingPanel
    {
        public static void Draw(BlockEntity m, Rect r)
        {
            bool table = Machines.IsChargingTable(m.Type);
            MachineFace.Battery(r, m, table ? $"Stand on it: it charges everything you carry\n{Machines.ChargeWhPerSecond(m.Type):0} Wh a second" : "Stored for when it is needed");
        }
    }
}
