using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>The next item an item pump will send: where it comes from and the route it will take.</summary>
    internal sealed class PumpJob
    {
        public BlockEntity Source;
        public int Slot;
        public ItemStack Item;      // one item (count 1)
        public Vector3Int[] Route;  // pump, pipe cells..., destination
    }

    /// <summary>
    /// Item pipes (tier 1). An item pump sits next to a crate or machine and sends one item out of it every Interval
    /// seconds (the player picks 0.1 to 60 s) into the pipe at its front. It needs no power (Pipes update, 22 Dec 2026):
    /// it has an on/off switch in its panel, and it waits by itself while nothing can take what it holds.
    /// The item then travels on its own at PipeSpeed blocks a second to the nearest block with room.
    /// The other pipes (valve, sorting, gold, teleport) are in Machines/PipeKinds.cs.
    ///
    /// Cheap by design: an item in a pipe is one small object in a list, moved 10 times a second by
    /// adding to a number; the route is searched once when it leaves the pump (and again only if its
    /// destination is gone or full when it arrives). Every block counts the items already heading to it,
    /// so pumps never send more than fits. Pipes themselves are part of the chunk meshes, and all items
    /// in flight are drawn as one mesh (TransportView).
    /// </summary>
    public sealed partial class Machines
    {
        sealed class PipeItem
        {
            public ItemStack Stack;
            public Vector3Int[] Path;
            public int Seg;      // index of the cell it last passed
            public float T;      // 0..1 along the step from Path[Seg] to Path[Seg + 1]
            public int NetId;    // multiplayer: its number for joined friends (Machines/MachinesNet.cs)
            public int Version;  // goes up when it takes a new route (friends get the new one)
        }

        /// <summary>The rates the pump panel offers: seconds between two items.</summary>
        public static readonly float[] PumpIntervals = { 0.1f, 0.25f, 0.5f, 1f, 2f, 5f, 10f, 20f, 30f, 60f };
        public const float DefaultPumpInterval = 2f;
        public const float PipeSpeed = 3f;      // blocks per second
        public const int MaxInFlight = 4096;    // pumps wait while this many items are in pipes

        public static float PumpInterval(BlockEntity e) => e.Interval > 0f ? e.Interval : DefaultPumpInterval;

        readonly HashSet<Vector3Int> pipes = new HashSet<Vector3Int>();
        readonly List<PipeItem> moving = new List<PipeItem>();
        readonly List<(Vector3Int at, ItemStack stack)> stranded = new List<(Vector3Int, ItemStack)>();
        readonly Dictionary<Vector3Int, int> incoming = new Dictionary<Vector3Int, int>();
        readonly List<ushort> triedIds = new List<ushort>();
        PipeRouting routing;
        int transportVersion;   // goes up whenever a pipe, pump, tank or pipe-joined block is placed or removed

        PipeRouting Routing => routing ??= new PipeRouting(Sides, entities, pipes, incoming, PartnerOf);

        /// <summary>Items in item pipes right now.</summary>
        public int ItemsInPipes => moving.Count;

        void ClearTransport()
        {
            pipes.Clear();
            moving.Clear();
            stranded.Clear();
            incoming.Clear();
            ClearFluids();
            linksDirty = true;
            ClearBeacons();   // the beacons' red lines (Machines/GroundPump.cs)
            ClearTotems();    // kept chunks and their outline (Machines/ChunkTotem.cs)
            transportVersion++;
        }

        // An entity block was removed: forget what its pump was about to do.
        void RemoveCargoVisual(BlockEntity e)
        {
            e.Job = null;
            reach.Remove(e);
        }

        void TransportBlockChanged(Vector3Int p, BlockType before, BlockType after)
        {
            if (BlockInfo.IsItemPipe(before)) pipes.Remove(p);
            if (BlockInfo.IsItemPipe(after)) pipes.Add(p);
            if (IsTeleport(before) || IsTeleport(after)) linksDirty = true;
            if (before == BlockType.FluidPipe) fluidPipes.Remove(p);
            if (after == BlockType.FluidPipe) fluidPipes.Add(p);
            if (Joins(before) || Joins(after)) { transportVersion++; fluidViewDirty = true; }

            static bool Joins(BlockType t) => BlockInfo.IsPipe(t) || t == BlockType.ItemPump || t == BlockType.FluidPump ||
                                              t == BlockType.FluidTank || t == BlockType.GroundPump || t == BlockType.Refinery || JoinsTanksDirectly(t) ||
                                              PipeRouting.Compatible(t);
        }

        void Reserve(Vector3Int dest) => incoming[dest] = (incoming.TryGetValue(dest, out int n) ? n : 0) + 1;

        void Release(Vector3Int dest)
        {
            if (!incoming.TryGetValue(dest, out int n)) return;
            if (n <= 1) incoming.Remove(dest); else incoming[dest] = n - 1;
        }

        // ---- the pump ------------------------------------------------------------------------------

        /// <summary>Watts a (power) pump asks for this tick: 0 while it has nothing to move (or nowhere to put it). The item pump needs no power.</summary>
        float PumpDemand(BlockEntity e, float dt)
        {
            if (e.Type == BlockType.FluidPump) return FluidPumpDemand(e, dt);
            if (e.Type == BlockType.GroundPump) return GroundPumpDemand(e);
            return 0f;
        }

        void RunPump(BlockEntity e, float work)
        {
            if (e.Type == BlockType.FluidPump) { RunFluidPump(e, work); return; }
            if (e.Type == BlockType.GroundPump) RunGroundPump(e, work);
        }

        /// <summary>
        /// Item pumps (no power): switched on, a pump takes one item out of the blocks around it (not out of its front) every
        /// interval and sends it down the pipe at its front. A pump from an older save has no front: it uses every side as before.
        /// </summary>
        void TickItemPumps(float dt)
        {
            foreach (var e in With(Job.Pumps))
            {
                e.Running = false;
                if (e.Mode != 0) { e.Progress = 0f; e.Job = null; continue; }   // switched off
                float interval = PumpInterval(e);
                var job = e.Job;
                if (job != null && (job.Source.Slots == null || job.Source.Slots[job.Slot].id != job.Item.id ||
                                    !entities.TryGetValue(job.Source.Pos, out var still) || still != job.Source))
                    e.Job = job = null;
                if (job == null)
                {
                    if ((e.Retry -= dt) > 0f) continue;
                    e.Job = job = FindJob(e);
                    if (job == null) { e.Retry = RetryAfter(e); continue; }
                }
                e.Running = true;
                e.Progress = Mathf.Min(e.Progress + dt, interval);
                if (e.Progress < interval || moving.Count >= MaxInFlight) continue;
                RunPumpJob(e);
            }
        }

        /// <summary>A waiting pump looks again within a second, each at a moment of its own: hundreds of them never all search in one tick.</summary>
        static float RetryAfter(BlockEntity e) => 0.8f + 0.2f * BlockAtlas.Hash(e.Pos.x, e.Pos.z, e.Pos.y);

        void RunPumpJob(BlockEntity e)
        {
            // The source or the way may have changed since the job was picked: check, else look again now.
            if (e.Job == null || !Routing.StillGood(e.Job.Route, e.Job.Item)) e.Job = FindJob(e);
            if (e.Job == null) { e.Retry = RetryAfter(e); return; }
            Dispatch(e.Job);
            e.Job = null;
            e.Retry = 0f;
            e.Progress = 0f;
        }

        /// <summary>The first item in a neighbouring block's output that has somewhere to go.</summary>
        PumpJob FindJob(BlockEntity pump)
        {
            triedIds.Clear();
            foreach (var side in Sides)
            {
                if (side == pump.Facing) continue;   // the front is where it sends things, never where it takes them from
                if (!entities.TryGetValue(pump.Pos + side, out var src) || src.Slots == null) continue;
                int first = PipeRouting.OutputStart(src.Type);
                if (first < 0) continue;
                for (int i = first; i < src.Slots.Length; i++)
                {
                    var st = src.Slots[i];
                    if (st.IsEmpty || triedIds.Contains(st.id)) continue;
                    triedIds.Add(st.id);
                    var one = st;
                    one.count = 1;
                    var route = Routing.Find(pump.Pos, one, true, pump.Facing);
                    if (route != null) return new PumpJob { Source = src, Slot = i, Item = one, Route = route };
                    if (triedIds.Count >= 6) return null;   // bound the work of one look
                }
            }
            return null;
        }

        void Dispatch(PumpJob job)
        {
            ref var slot = ref job.Source.Slots[job.Slot];
            if (slot.IsEmpty || slot.id != job.Item.id) return;
            var one = slot;
            one.count = 1;
            if (--slot.count <= 0) slot = default;
            Reserve(job.Route[job.Route.Length - 1]);
            moving.Add(new PipeItem { Stack = one, Path = job.Route });
        }

        // ---- items in the pipes --------------------------------------------------------------------

        void TickTransport(float dt)
        {
            if (stranded.Count > 0) RouteStranded();
            var world = VoxelWorld.Instance;
            TickItemPumps(dt);
            for (int i = moving.Count - 1; i >= 0; i--)
            {
                var it = moving[i];
                it.T += PipeSpeed * dt * SpeedAt(world, it.Path[Mathf.Min(it.Seg, it.Path.Length - 1)]);
                bool gone = false;
                while (it.T >= 1f && !gone)
                {
                    it.T -= 1f;
                    it.Seg = SkipLinks(it.Path, it.Seg + 1);
                    int last = it.Path.Length - 1;
                    if (it.Seg >= last) gone = Arrive(it);
                    else if (!pipes.Contains(it.Path[it.Seg]))
                    {
                        // The pipe under it was broken: the item falls out there.
                        Release(it.Path[last]);
                        Drop(it.Stack, it.Path[it.Seg]);
                        gone = true;
                    }
                }
                if (gone) { moving[i] = moving[moving.Count - 1]; moving.RemoveAt(moving.Count - 1); }
            }
            TickRubber(dt);   // automatic tree taps fill tanks, rubber extractors draw from them (Machines/RubberLine.cs)
            TickTanks(dt);
            TickOil(dt);   // pumps lay their pipes, beacons show their lines (Machines/GroundPump.cs)
            TickTotems();  // chunk totems keep their chunks loaded (Machines/ChunkTotem.cs)
        }

        /// <summary>Hands the item to its destination; if that can't take it any more, sends it on. True when it left the pipes.</summary>
        bool Arrive(PipeItem it)
        {
            var end = it.Path[it.Path.Length - 1];
            Release(end);
            if (entities.TryGetValue(end, out var dest) && PipeRouting.Insert(dest, it.Stack)) return true;
            var from = it.Path[it.Path.Length - 2];
            var route = pipes.Contains(from) ? Routing.Find(from, it.Stack, false) : null;
            if (route == null) { Drop(it.Stack, from); return true; }
            Reserve(route[route.Length - 1]);
            it.Path = route;
            it.Version++;
            it.Seg = SkipLinks(route, 0);   // it may start in a teleport pipe: then it is at the other one at once
            it.T = 0f;
            return false;
        }

        // Items read from a save (or an old pump's cargo) start again from where they were.
        void RouteStranded()
        {
            foreach (var (at, stack) in stranded)
            {
                var route = Routing.Find(at, stack, !pipes.Contains(at));
                if (route == null) { Drop(stack, at); continue; }
                Reserve(route[route.Length - 1]);
                moving.Add(new PipeItem { Stack = stack, Path = route, Seg = SkipLinks(route, 0) });
            }
            stranded.Clear();
        }

        static void Drop(ItemStack stack, Vector3Int cell)
        {
            if (Application.isPlaying) DroppedItems.Spawn(stack, cell + Vector3.one * 0.5f);
        }

        // ---- saving --------------------------------------------------------------------------------

        // Pipes and items in them are saved as extra entries: type TransportPipe (an item in the slots
        // means an item in that pipe), type FluidPipe.
        void ExportTransport(List<EntitySave> list)
        {
            foreach (var p in pipes) list.Add(new EntitySave { x = p.x, y = p.y, z = p.z, type = (byte)BlockType.TransportPipe });
            foreach (var p in fluidPipes) list.Add(new EntitySave { x = p.x, y = p.y, z = p.z, type = (byte)BlockType.FluidPipe });
            foreach (var it in moving)
            {
                int i = Mathf.Clamp(it.Seg, 0, it.Path.Length - 2);
                if (!pipes.Contains(it.Path[i]) && it.Path.Length > 2) i = 1;
                var p = it.Path[i];
                list.Add(new EntitySave { x = p.x, y = p.y, z = p.z, type = (byte)BlockType.TransportPipe, slots = new[] { it.Stack } });
            }
            foreach (var (p, stack) in stranded)
                list.Add(new EntitySave { x = p.x, y = p.y, z = p.z, type = (byte)BlockType.TransportPipe, slots = new[] { stack } });
        }

        /// <summary>Reads a pipe entry; true if the entry was one (nothing else to do with it).</summary>
        bool ImportTransport(EntitySave s)
        {
            var p = new Vector3Int(s.x, s.y, s.z);
            var t = (BlockType)s.type;
            bool cargo = s.slots != null && s.slots.Length > 0 && !s.slots[0].IsEmpty;
            if (t == BlockType.TransportPipe)
            {
                if (cargo) stranded.Add((p, s.slots[0])); else pipes.Add(p);
                return true;
            }
            if (t == BlockType.FluidPipe) { fluidPipes.Add(p); return true; }
            if (t == BlockType.ItemPump && cargo) stranded.Add((p, s.slots[0]));   // the first pump kept its cargo in a slot
            return false;
        }
    }
}
