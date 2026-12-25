using System;
using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>One line of the grid monitor: machines of one kind that make, store or use the same power.</summary>
    [Serializable]
    public class GridEntry
    {
        public byte type;          // the block
        public int count = 1;      // how many machines this line stands for (batteries: always 1, each holds its own)
        public float w;            // watts made / used by all of them (battery: + charging, - discharging)
        public float wantW;        // makers: their peak; users: what they asked for (all of them)
        public float wh, capacityWh;   // batteries: what it holds, what it can hold
    }

    /// <summary>
    /// What a grid monitor shows: the grid line (the same numbers as the network: supply, demand, delivered) and what
    /// makes, stores and uses the power. Built from the host's network; a joined friend gets the same report from the host
    /// (Net/NetServer.cs SendEntity) for the panel it has open. The report only reads: it never changes the grid.
    /// </summary>
    [Serializable]
    public class GridReport
    {
        public int x, y, z;        // the block whose panel it is for
        public bool full;          // false: only the block's own power (selfW), for the other machines' panels
        public bool connected;     // the monitor shares its network with at least one other machine
        public float supplyW, demandW, deliveredW, storedWh, storageWh, capacityW;
        public float lossW, lossPercent;   // power lost in the wires: watts now, and the share of what is made (Machines/WireLoss.cs)
        public float selfW, selfWantW;   // that block's own PowerW, PowerWantW
        public List<GridEntry> producers = new List<GridEntry>(), storage = new List<GridEntry>(), consumers = new List<GridEntry>();

        public Vector3Int Pos => new Vector3Int(x, y, z);

        public float ProducedW { get { float t = 0f; foreach (var e in producers) t += e.w; return t; } }
        public float UsedW { get { float t = 0f; foreach (var e in consumers) t += e.w; return t; } }
        public float HeldWh { get { float t = 0f; foreach (var e in storage) t += e.wh; return t; } }
        public float HoldableWh { get { float t = 0f; foreach (var e in storage) t += e.capacityWh; return t; } }
    }

    public sealed partial class Machines
    {
        public static bool IsProducer(BlockType t) => IsGenerator(t) || IsSolar(t) || t == BlockType.Windmill;

        public static bool IsConsumer(BlockType t) =>
            t == BlockType.ElectricFurnace || t == BlockType.Macerator || t == BlockType.IngotSmasher ||
            t == BlockType.FluidPump || t == BlockType.GroundPump || Quarry.IsController(t) ||
            t == BlockType.IndustrialElectricFurnace || t == BlockType.IndustrialMacerator || t == BlockType.Refinery ||
            DeepItems.AutoSize(t) > 0 || t == BlockType.ResearchTable || t == BlockType.ServerRack ||
            IsElectricFurnace(t) || IsProcessor(t) && t != BlockType.Grinder || IsRefinery(t) || IsExtractor(t) || IsAutoFarm(t);

        /// <summary>
        /// The report for the panel of the power block e, from its network as the last grid tick left it. full: the whole
        /// network (grid monitor), else only e's own power. Only reads.
        /// </summary>
        public GridReport BuildGridReport(BlockEntity e, bool full)
        {
            var r = new GridReport { x = e.Pos.x, y = e.Pos.y, z = e.Pos.z, full = full, selfW = e.PowerW, selfWantW = e.PowerWantW };
            var n = e.Net;
            if (n == null) return r;
            r.supplyW = n.SupplyW; r.demandW = n.DemandW; r.deliveredW = n.DeliveredW;
            r.storedWh = n.StoredWh; r.storageWh = n.StorageWh; r.capacityW = n.CapacityW;
            r.lossW = n.LossW; r.lossPercent = (1f - n.Transmittance) * 100f;
            foreach (var m in n.Members) if (m != e) { r.connected = true; break; }
            if (!full) return r;
            foreach (var m in n.Members)
            {
                if (IsBattery(m.Type))
                    r.storage.Add(new GridEntry { type = (byte)m.Type, w = m.PowerW, wh = m.Energy, capacityWh = CapacityWh(m) });
                else if (IsProducer(m.Type)) AddLine(r.producers, m);
                else if (IsConsumer(m.Type)) AddLine(r.consumers, m);
            }
            // Biggest first; idle machines last.
            r.producers.Sort(ByWatts);
            r.consumers.Sort(ByWatts);
            r.storage.Sort((a, b) => a.type != b.type ? b.type.CompareTo(a.type) : b.wh.CompareTo(a.wh));
            return r;
        }

        static int ByWatts(GridEntry a, GridEntry b) => b.w != a.w ? b.w.CompareTo(a.w) : a.type.CompareTo(b.type);

        /// <summary>Machines of the same kind that make or use the same power share a line ("Electric furnace x 3").</summary>
        static void AddLine(List<GridEntry> lines, BlockEntity m)
        {
            int each = Mathf.RoundToInt(m.PowerW), wants = Mathf.RoundToInt(m.PowerWantW);
            foreach (var l in lines)
            {
                if (l.type != (byte)m.Type || Mathf.RoundToInt(l.w / l.count) != each || Mathf.RoundToInt(l.wantW / l.count) != wants) continue;
                l.count++; l.w += m.PowerW; l.wantW += m.PowerWantW;
                return;
            }
            lines.Add(new GridEntry { type = (byte)m.Type, w = m.PowerW, wantW = m.PowerWantW });
        }

        // ---- multiplayer: a friend's game keeps the host's last report for each panel ------------------------

        readonly Dictionary<Vector3Int, GridReport> hostReports = new Dictionary<Vector3Int, GridReport>();

        /// <summary>A friend's game: the host's report for an open panel (Net/NetClient.cs).</summary>
        public void ApplyGridReport(GridReport r)
        {
            if (r == null) return;
            hostReports[r.Pos] = r;
            if (entities.TryGetValue(r.Pos, out var e)) { e.PowerW = r.selfW; e.PowerWantW = r.selfWantW; }
        }

        /// <summary>
        /// The report a panel draws: built here in single player and on the host, the host's last one on a friend's game
        /// (null until it arrives). Host and friends draw from the same numbers.
        /// </summary>
        public GridReport GridReportFor(BlockEntity e, bool full)
        {
            if (e == null) return null;
            if (!Net.IsClient) return BuildGridReport(e, full);
            return hostReports.TryGetValue(e.Pos, out var r) && (r.full || !full) ? r : null;
        }
    }
}
