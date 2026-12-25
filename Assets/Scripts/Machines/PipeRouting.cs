using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Shortest item pipe routes (breadth first, six ways). Reads only the pipe index and the entity
    /// table, never the terrain, so it never loads a chunk. A destination is only chosen while it still
    /// has room once the items already on their way to it are counted.
    /// </summary>
    internal sealed class PipeRouting
    {
        /// <summary>Most cells one search may visit: a runaway pipe maze cannot stall a tick.</summary>
        public const int MaxCells = 8192;

        readonly Queue<Vector3Int> frontier = new Queue<Vector3Int>();
        readonly Dictionary<Vector3Int, Vector3Int> parent = new Dictionary<Vector3Int, Vector3Int>();
        readonly List<Vector3Int> path = new List<Vector3Int>();
        readonly Vector3Int[] sides;
        readonly Dictionary<Vector3Int, BlockEntity> entities;
        readonly HashSet<Vector3Int> pipes;
        readonly Dictionary<Vector3Int, int> incoming;
        readonly System.Func<BlockEntity, BlockEntity> partnerOf;   // the other teleport pipe on the same number (Machines/PipeKinds.cs)

        public PipeRouting(Vector3Int[] directions, Dictionary<Vector3Int, BlockEntity> blocks, HashSet<Vector3Int> pipeCells,
                           Dictionary<Vector3Int, int> onTheWay, System.Func<BlockEntity, BlockEntity> partner = null)
        {
            sides = directions;
            entities = blocks;
            pipes = pipeCells;
            incoming = onTheWay;
            partnerOf = partner;
        }

        /// <summary>Blocks an item pipe connects to (besides pipes and the item pump).</summary>
        public static bool Compatible(BlockType type) => Quarry.IsController(type) || Crates.IsCrate(type) || type == BlockType.ClayKiln ||
            type == BlockType.ElectricFurnace || type == BlockType.Generator || Machines.IsProcessor(type) ||
            type == BlockType.IndustrialElectricFurnace || type == BlockType.GasolineGenerator || type == BlockType.Refinery ||
            DeepItems.AutoSize(type) > 0 || type == BlockType.ResearchTable ||
            Machines.IsElectricFurnace(type) || Machines.IsGenerator(type) || Machines.IsRefinery(type) || Machines.IsExtractor(type) || Machines.IsAutoFarm(type);


        /// <summary>First slot a pump may take items from (finished output only), or -1 if it gives nothing.</summary>
        public static int OutputStart(BlockType type)
        {
            switch (type)
            {
                case BlockType.Crate: case BlockType.IronCrate: case BlockType.BronzeCrate: case BlockType.TitaniumCrate: case BlockType.GoldCrate: return 0;
                case BlockType.Quarry: case BlockType.TitaniumQuarry:
                case BlockType.AdvancedQuarry: return 0;
                case BlockType.AutoCraftingTable: return 9;   // what it made; the ingredients stay in
                case BlockType.AutoCraftingTable4: return 16;
                case BlockType.AutoCraftingTable5: return 25;
                case BlockType.ClayKiln: return 2;
                case BlockType.ElectricFurnace:
                case BlockType.TitaniumFurnace: case BlockType.IndustrialElectricFurnace: case BlockType.BlastFurnace: return 1;
                case BlockType.TitaniumRefinery: case BlockType.Refinery: return 0;   // the gasoline it made
                case BlockType.TitaniumExtractor: case BlockType.RubberExtractor: return 0;   // the rubber it made
                case BlockType.Grinder:
                case BlockType.Macerator:
                case BlockType.TitaniumMacerator: case BlockType.IndustrialMacerator:
                case BlockType.TitaniumSmasher: case BlockType.IngotSmasher: return 1;
                case BlockType.AutoFarm:
                case BlockType.IndustrialAutoFarm:
                case BlockType.AdvancedAutoFarm: return Machines.SeedSlots;   // the harvest; its own seeds stay in
                default: return -1;
            }
        }

        static bool Same(ItemStack slot, ItemStack item) => slot.id == item.id && slot.wear == item.wear;

        /// <summary>How many more of this item fit in one slot.</summary>
        static int SlotRoom(ItemStack slot, ItemStack item)
        {
            int max = ItemInfo.MaxStackOf(item.id);
            if (slot.IsEmpty) return max;
            return Same(slot, item) ? Mathf.Max(0, max - slot.count) : 0;
        }

        static bool Smeltable(BlockType machine, ushort id)
        {
            var r = Recipes.SmeltFor(id);
            return r != null && (machine != BlockType.ClayKiln || !r.ElectricOnly) && (machine == BlockType.BlastFurnace || !r.BlastOnly);
        }

        /// <summary>The slot an arriving item goes into, or -1 if it does not fit.</summary>
        public static int Input(BlockEntity e, ItemStack item)
        {
            if (e?.Slots == null || item.IsEmpty) return -1;
            switch (e.Type)
            {
                case BlockType.Crate: case BlockType.IronCrate: case BlockType.BronzeCrate: case BlockType.TitaniumCrate: case BlockType.GoldCrate:
                    int empty = -1;
                    for (int i = 0; i < e.Slots.Length; i++)
                    {
                        if (e.Slots[i].IsEmpty) { if (empty < 0) empty = i; }
                        else if (SlotRoom(e.Slots[i], item) > 0) return i;   // top up a stack first
                    }
                    return empty;
                case BlockType.Generator:
                case BlockType.TitaniumGenerator: case BlockType.GasolineGenerator: case BlockType.UraniumReactor:
                    return Machines.GeneratorFuelSeconds(e.Type, item.id) > 0 && SlotRoom(e.Slots[0], item) > 0 ? 0 : -1;
                case BlockType.Grinder:
                case BlockType.Macerator:
                case BlockType.TitaniumMacerator: case BlockType.IndustrialMacerator:
                case BlockType.TitaniumSmasher: case BlockType.IngotSmasher:
                    return Machines.ProcessResult(e.Type, item.id, out _, out _) && SlotRoom(e.Slots[0], item) > 0 ? 0 : -1;
                case BlockType.ClayKiln:
                case BlockType.ElectricFurnace:
                case BlockType.TitaniumFurnace: case BlockType.IndustrialElectricFurnace: case BlockType.BlastFurnace:
                    if (Smeltable(e.Type, item.id) && SlotRoom(e.Slots[0], item) > 0) return 0;
                    return e.Type == BlockType.ClayKiln && ItemInfo.HeatUnits(item.id) > 0 && SlotRoom(e.Slots[1], item) > 0 ? 1 : -1;
                case BlockType.AutoFarm:
                case BlockType.IndustrialAutoFarm:
                case BlockType.AdvancedAutoFarm:   // seeds go into the store of their crop
                    return Crops.IsSeed(item.id) && Machines.SeedRoom(e, Crops.KindOf(item.id)) > 0 ? (int)Crops.KindOf(item.id) : -1;
                case BlockType.AutoCraftingTable: case BlockType.AutoCraftingTable4: case BlockType.AutoCraftingTable5: return Machines.AutoInput(e, item);
                case BlockType.ResearchTable:
                    int slot = item.id == (ushort)ItemId.DataCartridge ? 0 : item.id == (ushort)ItemId.AdvancedCartridge ? 1 : -1;
                    return slot >= 0 && SlotRoom(e.Slots[slot], item) > 0 ? slot : -1;
                default: return -1;
            }
        }

        /// <summary>How many of this item the block could still take.</summary>
        public static int Room(BlockEntity e, ItemStack item)
        {
            if (e?.Slots == null || item.IsEmpty) return 0;
            switch (e.Type)
            {
                case BlockType.Crate: case BlockType.IronCrate: case BlockType.BronzeCrate: case BlockType.TitaniumCrate: case BlockType.GoldCrate:
                    int room = 0;
                    foreach (var s in e.Slots) room += SlotRoom(s, item);
                    return room;
                case BlockType.Generator:
                case BlockType.TitaniumGenerator: case BlockType.GasolineGenerator: case BlockType.UraniumReactor:
                    return Machines.GeneratorFuelSeconds(e.Type, item.id) > 0 ? SlotRoom(e.Slots[0], item) : 0;
                case BlockType.Grinder:
                case BlockType.Macerator:
                case BlockType.TitaniumMacerator: case BlockType.IndustrialMacerator:
                case BlockType.TitaniumSmasher: case BlockType.IngotSmasher:
                    return Machines.ProcessResult(e.Type, item.id, out _, out _) ? SlotRoom(e.Slots[0], item) : 0;
                case BlockType.ClayKiln:
                case BlockType.ElectricFurnace:
                case BlockType.TitaniumFurnace: case BlockType.IndustrialElectricFurnace: case BlockType.BlastFurnace:
                    int n = Smeltable(e.Type, item.id) ? SlotRoom(e.Slots[0], item) : 0;
                    if (e.Type == BlockType.ClayKiln && ItemInfo.HeatUnits(item.id) > 0) n += SlotRoom(e.Slots[1], item);
                    return n;
                case BlockType.AutoFarm:
                case BlockType.IndustrialAutoFarm:
                case BlockType.AdvancedAutoFarm:
                    return Crops.IsSeed(item.id) ? Machines.SeedRoom(e, Crops.KindOf(item.id)) : 0;
                case BlockType.AutoCraftingTable: case BlockType.AutoCraftingTable4: case BlockType.AutoCraftingTable5: return Machines.AutoRoom(e, item);
                case BlockType.ResearchTable: return Input(e, item) is int at && at >= 0 ? SlotRoom(e.Slots[at], item) : 0;
                default: return 0;
            }
        }

        /// <summary>Puts an item in; false (and nothing changed) if it does not fit.</summary>
        public static bool Insert(BlockEntity e, ItemStack item)
        {
            int i = Input(e, item);
            if (i < 0) return false;
            if (e.Slots[i].IsEmpty) e.Slots[i] = item;
            else e.Slots[i].count += item.count;
            return true;
        }

        int Free(Vector3Int cell, BlockEntity e, ItemStack item) =>
            Room(e, item) - (incoming.TryGetValue(cell, out int n) ? n : 0);

        /// <summary>
        /// May an item step from cell 'from' to the next cell 'to'? A valve pipe lets items through one way only (from its back
        /// to its front), a sorting pipe only lets an item out of the sides its filters allow (Machines/PipeKinds.cs).
        /// </summary>
        bool Allowed(Vector3Int from, Vector3Int to, ushort item)
        {
            var d = to - from;
            if (entities.TryGetValue(from, out var a))
            {
                if (a.Type == BlockType.ValvePipe && a.Facing != Vector3Int.zero && d != a.Facing) return false;
                if (a.Type == BlockType.SortingPipe && !Machines.PassesSide(a, d, item)) return false;
            }
            return !(entities.TryGetValue(to, out var b) && b.Type == BlockType.ValvePipe && b.Facing != Vector3Int.zero && d != b.Facing);
        }

        /// <summary>
        /// The shortest route from start through pipes to the nearest block with room for the item:
        /// start, pipe cells..., destination. From a pump, blocks touching the pump are its supply side
        /// and never a destination, except the one in front of a pump that has a front (then only that side is
        /// used). Two teleport pipes on the same number count as next to each other. Null if nothing can take it.
        /// </summary>
        public Vector3Int[] Find(Vector3Int start, ItemStack item, bool fromPump, Vector3Int front = default)
        {
            frontier.Clear();
            parent.Clear();
            frontier.Enqueue(start);
            parent[start] = start;
            while (frontier.Count > 0 && parent.Count < MaxCells)
            {
                var cell = frontier.Dequeue();
                foreach (var side in sides)
                {
                    if (fromPump && front != Vector3Int.zero && cell == start && side != front) continue;   // a pump with a front sends only that way
                    var q = cell + side;
                    if (!Allowed(cell, q, item.id)) continue;
                    if (pipes.Contains(q))
                    {
                        if (parent.TryAdd(q, cell)) frontier.Enqueue(q);
                        continue;
                    }
                    bool inFront = front != Vector3Int.zero && cell == start && q == start + front;
                    if (fromPump && (q - start).sqrMagnitude <= 1 && !inFront) continue;   // the pump's own neighbours supply it
                    if (parent.ContainsKey(q) || !entities.TryGetValue(q, out var dest) || Free(q, dest, item) <= 0) continue;
                    path.Clear();
                    path.Add(q);
                    for (var p = cell; p != start; p = parent[p]) path.Add(p);
                    path.Add(start);
                    path.Reverse();
                    return path.ToArray();
                }
                // A teleport pipe is joined to the one on its number, however far away.
                if (partnerOf != null && entities.TryGetValue(cell, out var tp) && tp.Type == BlockType.TeleportPipe)
                {
                    var other = partnerOf(tp);
                    if (other != null && pipes.Contains(other.Pos) && parent.TryAdd(other.Pos, cell)) frontier.Enqueue(other.Pos);
                }
            }
            return null;
        }

        /// <summary>True while every cell between the ends is still a pipe and the end still has room.</summary>
        public bool StillGood(Vector3Int[] route, ItemStack item)
        {
            if (route == null || route.Length < 2) return false;
            for (int i = 1; i < route.Length - 1; i++)
                if (!pipes.Contains(route[i])) return false;
            var end = route[route.Length - 1];
            return entities.TryGetValue(end, out var dest) && Free(end, dest, item) > 0;
        }
    }
}
