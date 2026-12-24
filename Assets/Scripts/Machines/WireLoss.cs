using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Power lost in wires (Oliver, 22 Dec 2026). Every block of wire loses a small share of the power that passes through it:
    /// bare and insulated copper wire a little (so a long copper line is worth replacing), golden power cable hardly any
    /// (Machines/PowerSettings.cs has the numbers). The grid works out, once when its wires change, how much of the power
    /// reaches the machines: for each machine the wire between it and the nearest generator or battery counts, and the grid
    /// takes the average over its machines. The grid tick then takes that share off what the generators make
    /// (Machines.TickNetwork), and the grid monitor shows it as "Lost in wires".
    /// </summary>
    public sealed partial class Machines
    {
        /// <summary>The share of the power one block of this wire loses (0 for anything that is not a wire).</summary>
        public static float WireLossPerBlock(BlockType t)
        {
            switch (t)
            {
                case BlockType.CopperWire: return PowerSettings.CopperLossPerBlock;
                case BlockType.InsulatedCopperWire: return PowerSettings.InsulatedLossPerBlock;
                case BlockType.GoldCable: return PowerSettings.GoldLossPerBlock;
                case BlockType.TitaniumCable: return TitaniumSettings.CableLossPerBlock;
                default: return 0f;
            }
        }

        /// <summary>
        /// The share (0..1) of the power that gets through the wires of this network: the average, over its machines, of what is
        /// left after the wires between each machine and the nearest generator or battery. 1 when there is nothing to lose.
        /// </summary>
        float WireTransmittance(VoxelWorld world, Network net, List<Vector3Int> cells)
        {
            var sinks = new List<BlockEntity>();
            var left = new Dictionary<Vector3Int, float>();
            var queue = new Queue<Vector3Int>();
            foreach (var e in net.Members)
            {
                if (IsProducer(e.Type) || IsBattery(e.Type)) { left[e.Pos] = 1f; queue.Enqueue(e.Pos); }
                else if (IsConsumer(e.Type)) sinks.Add(e);
            }
            if (sinks.Count == 0 || queue.Count == 0) return 1f;
            var inNet = new HashSet<Vector3Int>(cells);
            while (queue.Count > 0)
            {
                var p = queue.Dequeue();
                float here = left[p];
                foreach (var d in Sides)
                {
                    var q = p + d;
                    if (!inNet.Contains(q) || left.ContainsKey(q)) continue;
                    left[q] = here * (1f - WireLossPerBlock(world.GetBlock(q.x, q.y, q.z)));
                    queue.Enqueue(q);
                }
                if (entities.TryGetValue(p, out var tp) && tp.Type == BlockType.TeleportCable)
                {
                    var other = PartnerOf(tp);
                    if (other != null && inNet.Contains(other.Pos) && !left.ContainsKey(other.Pos)) { left[other.Pos] = here; queue.Enqueue(other.Pos); }
                }
            }
            float sum = 0f;
            foreach (var s in sinks) sum += left.TryGetValue(s.Pos, out var v) ? v : 1f;
            return Mathf.Clamp(sum / sinks.Count, 1f - PowerSettings.MaxWireLoss, 1f);
        }

        /// <summary>The share of the power the network at p loses in its wires, 0..1 (the wire message; tests).</summary>
        public float WireLossAt(Vector3Int p) => NetworkAt(p) is Network n ? 1f - n.Transmittance : 0f;
    }
}
