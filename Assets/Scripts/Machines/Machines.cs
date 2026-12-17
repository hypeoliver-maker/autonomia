using System;
using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>A placed block that holds things or runs: crate, clay kiln, generator, furnace, battery, solar panel.</summary>
    public sealed class BlockEntity
    {
        public Vector3Int Pos;
        public BlockType Type;
        public ItemStack[] Slots;
        public float Fuel, FuelMax;   // seconds of burning left / of the current fuel item
        public float Progress;        // seconds of smelting done on the current item
        public float Energy;          // battery box: watt-hours stored
        public Network Net;           // power network it belongs to (power blocks only)
    }

    /// <summary>Power blocks joined by wire (or touching each other). Watts are worked out per network.</summary>
    public sealed class Network
    {
        public readonly List<BlockEntity> Members = new List<BlockEntity>();
        public float CapacityW;       // the weakest wire limits how much power the network can move
        public float SupplyW, DemandW, DeliveredW, StoredWh, StorageWh;
    }

    [Serializable]
    public class EntitySave
    {
        public int x, y, z;
        public byte type;
        public ItemStack[] slots;
        public float fuel, fuelMax, progress, energy;
    }

    /// <summary>
    /// Keeps and runs every block entity. Power, in real units:
    /// generator 2000 W while burning; electric furnace uses 1500 W and smelts one item in 10 s;
    /// solar panel 150 W in full daylight; battery box stores 1 kWh and moves up to 4000 W;
    /// copper wire carries 4000 W, insulated copper wire 16000 W. When the network is short of
    /// power, furnaces run slower instead of stopping.
    /// </summary>
    public sealed class Machines : MonoBehaviour
    {
        public static Machines Instance { get; private set; }

        public const float SmeltSeconds = 10f;
        public const float GeneratorW = 2000f, FurnaceW = 1500f, SolarW = 150f;
        public const float BatteryWh = 1000f, BatteryRateW = 4000f;
        public const float WireW = 4000f, InsulatedWireW = 16000f;

        readonly Dictionary<Vector3Int, BlockEntity> entities = new Dictionary<Vector3Int, BlockEntity>();
        readonly List<Network> networks = new List<Network>();
        bool networksDirty = true;
        DayNightCycle sky;

        void Awake() => Instance = this;

        public static bool IsEntityBlock(BlockType t) =>
            t == BlockType.Crate || t == BlockType.ClayKiln || t == BlockType.Generator || t == BlockType.ElectricFurnace ||
            t == BlockType.BatteryBox || t == BlockType.SolarPanel || t == BlockType.TreeTapBlock;

        public static bool IsPowerBlock(BlockType t) =>
            t == BlockType.CopperWire || t == BlockType.InsulatedCopperWire || t == BlockType.Generator ||
            t == BlockType.ElectricFurnace || t == BlockType.BatteryBox || t == BlockType.SolarPanel;

        static int SlotCount(BlockType t)
        {
            switch (t)
            {
                case BlockType.Crate: return 9;
                case BlockType.ClayKiln: return 3;        // input, fuel, output
                case BlockType.Generator: return 1;       // fuel
                case BlockType.ElectricFurnace: return 2; // input, output
                case BlockType.TreeTapBlock: return 1;    // raw rubber collected so far
                default: return 0;
            }
        }

        public void Clear()
        {
            entities.Clear();
            networks.Clear();
            networksDirty = true;
        }

        /// <summary>The entity at a block (made on first use), or null if the block isn't one.</summary>
        public BlockEntity Get(Vector3Int p)
        {
            var world = VoxelWorld.Instance;
            if (world == null) return null;
            var t = world.GetBlock(p.x, p.y, p.z);
            if (!IsEntityBlock(t)) return null;
            if (entities.TryGetValue(p, out var e) && e.Type == t) return e;
            e = new BlockEntity { Pos = p, Type = t, Slots = new ItemStack[SlotCount(t)] };
            entities[p] = e;
            if (IsPowerBlock(t)) networksDirty = true;
            return e;
        }

        /// <summary>Called by the world whenever a block changes.</summary>
        public void OnBlockChanged(int x, int y, int z, BlockType before, BlockType after)
        {
            var p = new Vector3Int(x, y, z);
            if (IsEntityBlock(before) && before != after) entities.Remove(p);
            if (IsEntityBlock(after)) Get(p);
            if (IsPowerBlock(before) || IsPowerBlock(after)) networksDirty = true;
        }

        /// <summary>Takes everything out of an entity (when it is broken): contents go to the player.</summary>
        public List<ItemStack> TakeContents(Vector3Int p)
        {
            var list = new List<ItemStack>();
            if (!entities.TryGetValue(p, out var e) || e.Slots == null) return list;
            foreach (var s in e.Slots) if (!s.IsEmpty) list.Add(s);
            for (int i = 0; i < e.Slots.Length; i++) e.Slots[i] = default;
            return list;
        }

        // ---- saving ------------------------------------------------------------------------------

        public EntitySave[] Export()
        {
            var list = new List<EntitySave>();
            foreach (var e in entities.Values)
                list.Add(new EntitySave
                {
                    x = e.Pos.x, y = e.Pos.y, z = e.Pos.z, type = (byte)e.Type,
                    slots = e.Slots, fuel = e.Fuel, fuelMax = e.FuelMax, progress = e.Progress, energy = e.Energy,
                });
            return list.ToArray();
        }

        public void Import(EntitySave[] saved)
        {
            Clear();
            if (saved == null) return;
            foreach (var s in saved)
            {
                var t = (BlockType)s.type;
                if (!IsEntityBlock(t)) continue;
                var e = new BlockEntity
                {
                    Pos = new Vector3Int(s.x, s.y, s.z), Type = t,
                    Slots = s.slots != null && s.slots.Length == SlotCount(t) ? s.slots : new ItemStack[SlotCount(t)],
                    Fuel = s.fuel, FuelMax = s.fuelMax, Progress = s.progress, Energy = s.energy,
                };
                entities[e.Pos] = e;
            }
        }

        // ---- running -----------------------------------------------------------------------------

        float tickTimer;

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || !gm.InGame || gm.Paused) return;
            tickTimer += Time.deltaTime;
            if (tickTimer < 0.1f) return;
            float dt = tickTimer;
            tickTimer = 0f;
            Step(dt);
        }

        /// <summary>Runs every machine for dt seconds (the game calls this 10 times a second; tests call it directly).</summary>
        public void Step(float dt)
        {
            if (networksDirty) RebuildNetworks();
            foreach (var e in entities.Values)
            {
                if (e.Type == BlockType.ClayKiln) TickKiln(e, dt);
                else if (e.Type == BlockType.TreeTapBlock) TickTap(e, dt);
            }
            foreach (var n in networks) TickNetwork(n, dt);
        }

        static bool CanSmelt(ItemStack input, ItemStack output, bool electric)
        {
            if (input.IsEmpty) return false;
            var r = Recipes.SmeltFor(input.id);
            if (r == null || (r.ElectricOnly && !electric)) return false;
            return output.IsEmpty || (output.id == r.Output && output.count + r.Count <= ItemInfo.MaxStackOf(r.Output));
        }

        /// <summary>Seconds to smelt one of this item (10 for most things).</summary>
        public static float SmeltTime(ItemStack input)
        {
            var r = input.IsEmpty ? null : Recipes.SmeltFor(input.id);
            return r == null ? SmeltSeconds : r.Seconds;
        }

        static void FinishSmelt(ref ItemStack input, ref ItemStack output)
        {
            var r = Recipes.SmeltFor(input.id);
            input.count--;
            if (input.count <= 0) input = default;
            if (output.IsEmpty) output = ItemStack.Of(r.Output, r.Count);
            else output.count += r.Count;
        }

        /// <summary>Clay kiln: burns wood, charcoal or coal to smelt one item every 10 seconds.</summary>
        static void TickKiln(BlockEntity e, float dt)
        {
            bool can = CanSmelt(e.Slots[0], e.Slots[2], false);
            if (e.Fuel <= 0f && can && !e.Slots[1].IsEmpty && ItemInfo.FuelSeconds(e.Slots[1].id) > 0f)
            {
                e.FuelMax = e.Fuel = ItemInfo.FuelSeconds(e.Slots[1].id);
                e.Slots[1].count--;
                if (e.Slots[1].count <= 0) e.Slots[1] = default;
            }
            if (e.Fuel > 0f) e.Fuel -= dt;
            if (e.Fuel > 0f && can)
            {
                e.Progress += dt;
                if (e.Progress >= SmeltTime(e.Slots[0])) { e.Progress = 0f; FinishSmelt(ref e.Slots[0], ref e.Slots[2]); }
            }
            else if (!can) e.Progress = 0f;
        }

        /// <summary>1 at noon, 0 at night (from the sky). Full sun if there is no day/night cycle.</summary>
        public const float TapSeconds = 30f;
        public const int TapHolds = 4;

        /// <summary>A tree tap touching a rubber log fills with raw rubber: one every 30 s, up to 4.</summary>
        static void TickTap(BlockEntity e, float dt)
        {
            var world = VoxelWorld.Instance;
            bool onTree = false;
            foreach (var d in Sides)
            {
                var q = e.Pos + d;
                if (world.GetBlock(q.x, q.y, q.z) == BlockType.RubberLog) { onTree = true; break; }
            }
            if (!onTree || e.Slots[0].count >= TapHolds) { e.Progress = 0f; return; }
            e.Progress += dt;
            if (e.Progress < TapSeconds) return;
            e.Progress = 0f;
            if (e.Slots[0].IsEmpty) e.Slots[0] = ItemStack.Of(ItemId.RawRubber, 1);
            else e.Slots[0].count++;
        }

        float Daylight()
        {
            if (sky == null) sky = FindFirstObjectByType<DayNightCycle>();
            float d = sky == null ? 1f : Mathf.Clamp01(1f - sky.Night);
            return d * (1f - 0.75f * WeatherSystem.Overcast); // clouds and storms cut solar power
        }

        void TickNetwork(Network n, float dt)
        {
            float solar = 0f, demand = 0f, storage = 0f, stored = 0f;
            var generators = new List<BlockEntity>();
            var furnaces = new List<BlockEntity>();
            var batteries = new List<BlockEntity>();
            foreach (var e in n.Members)
            {
                switch (e.Type)
                {
                    case BlockType.SolarPanel: solar += SolarW * Daylight(); break;
                    case BlockType.Generator: generators.Add(e); break;
                    case BlockType.ElectricFurnace:
                        if (CanSmelt(e.Slots[0], e.Slots[1], true)) { demand += FurnaceW; furnaces.Add(e); }
                        else e.Progress = 0f;
                        break;
                    case BlockType.BatteryBox: batteries.Add(e); storage += BatteryWh; stored += e.Energy; break;
                }
            }

            // Generators only burn when something wants the power (a furnace, or a battery with room).
            bool wanted = demand > solar || stored < storage - 0.01f;
            float gen = 0f;
            foreach (var g in generators)
            {
                if (g.Fuel <= 0f && wanted && !g.Slots[0].IsEmpty && ItemInfo.FuelSeconds(g.Slots[0].id) > 0f)
                {
                    g.FuelMax = g.Fuel = ItemInfo.FuelSeconds(g.Slots[0].id);
                    g.Slots[0].count--;
                    if (g.Slots[0].count <= 0) g.Slots[0] = default;
                }
                if (g.Fuel > 0f) { g.Fuel -= dt; gen += GeneratorW; }
            }

            float supply = gen + solar;
            float cap = n.CapacityW;
            float delivered;
            if (supply >= demand)
            {
                delivered = Mathf.Min(demand, cap);
                float surplus = Mathf.Min(supply - delivered, cap - delivered);
                foreach (var b in batteries)
                {
                    if (surplus <= 0f) break;
                    float w = Mathf.Min(surplus, BatteryRateW, (BatteryWh - b.Energy) * 3600f / dt);
                    b.Energy = Mathf.Min(BatteryWh, b.Energy + w * dt / 3600f);
                    surplus -= w;
                }
            }
            else
            {
                float deficit = demand - supply, fromBatteries = 0f;
                foreach (var b in batteries)
                {
                    if (deficit <= 0f) break;
                    float w = Mathf.Min(deficit, BatteryRateW, b.Energy * 3600f / dt);
                    b.Energy = Mathf.Max(0f, b.Energy - w * dt / 3600f);
                    deficit -= w; fromBatteries += w;
                }
                delivered = Mathf.Min(supply + fromBatteries, cap);
            }

            float share = demand > 0f ? delivered / demand : 0f;
            foreach (var f in furnaces)
            {
                f.Progress += dt * share;
                if (f.Progress >= SmeltTime(f.Slots[0])) { f.Progress = 0f; FinishSmelt(ref f.Slots[0], ref f.Slots[1]); }
            }

            n.SupplyW = supply; n.DemandW = demand; n.DeliveredW = delivered;
            n.StorageWh = storage;
            n.StoredWh = 0f;
            foreach (var b in batteries) n.StoredWh += b.Energy;
        }

        static readonly Vector3Int[] Sides =
        {
            new Vector3Int(1, 0, 0), new Vector3Int(-1, 0, 0), new Vector3Int(0, 1, 0),
            new Vector3Int(0, -1, 0), new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1),
        };

        void RebuildNetworks()
        {
            networksDirty = false;
            networks.Clear();
            var world = VoxelWorld.Instance;
            if (world == null) return;
            foreach (var e in entities.Values) e.Net = null;

            var seen = new HashSet<Vector3Int>();
            var queue = new Queue<Vector3Int>();
            foreach (var start in new List<BlockEntity>(entities.Values))
            {
                if (!IsPowerBlock(start.Type) || seen.Contains(start.Pos)) continue;
                var net = new Network { CapacityW = InsulatedWireW };
                queue.Clear();
                queue.Enqueue(start.Pos);
                seen.Add(start.Pos);
                while (queue.Count > 0 && seen.Count < 20000)
                {
                    var p = queue.Dequeue();
                    var t = world.GetBlock(p.x, p.y, p.z);
                    if (t == BlockType.CopperWire) net.CapacityW = Mathf.Min(net.CapacityW, WireW);
                    if (IsEntityBlock(t))
                    {
                        var e = Get(p);
                        if (e != null) { e.Net = net; net.Members.Add(e); }
                    }
                    foreach (var d in Sides)
                    {
                        var q = p + d;
                        if (seen.Contains(q) || !IsPowerBlock(world.GetBlock(q.x, q.y, q.z))) continue;
                        seen.Add(q);
                        queue.Enqueue(q);
                    }
                }
                networks.Add(net);
            }
        }

        /// <summary>The network a wire or machine at p belongs to (for the wire info message).</summary>
        public Network NetworkAt(Vector3Int p)
        {
            if (networksDirty) RebuildNetworks();
            foreach (var n in networks)
                foreach (var m in n.Members)
                    if ((m.Pos - p).sqrMagnitude <= 0) return n;
            // A plain wire: find a machine connected to it.
            var world = VoxelWorld.Instance;
            var seen = new HashSet<Vector3Int> { p };
            var q = new Queue<Vector3Int>();
            q.Enqueue(p);
            while (q.Count > 0 && seen.Count < 5000)
            {
                var c = q.Dequeue();
                if (entities.TryGetValue(c, out var e) && e.Net != null) return e.Net;
                foreach (var d in Sides)
                {
                    var n2 = c + d;
                    if (seen.Contains(n2) || !IsPowerBlock(world.GetBlock(n2.x, n2.y, n2.z))) continue;
                    seen.Add(n2); q.Enqueue(n2);
                }
            }
            return null;
        }
    }
}
