using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>Six-way shortest pipe routes. Queries only the logistics index, never loads terrain.</summary>
    internal sealed class PipeRouting
    {
        readonly Queue<Vector3Int> frontier = new Queue<Vector3Int>();
        readonly Dictionary<Vector3Int, Vector3Int> parent = new Dictionary<Vector3Int, Vector3Int>();
        readonly Vector3Int[] sides;
        readonly Dictionary<Vector3Int, BlockEntity> entities;
        readonly HashSet<Vector3Int> pipes;

        public PipeRouting(Vector3Int[] directions, Dictionary<Vector3Int, BlockEntity> blocks, HashSet<Vector3Int> pipeCells)
        {
            sides = directions;
            entities = blocks;
            pipes = pipeCells;
        }

        public static bool Compatible(BlockType type) => type == BlockType.Crate || type == BlockType.ClayKiln ||
            type == BlockType.ElectricFurnace || type == BlockType.Generator;

        static bool Fits(ItemStack slot, ushort id) =>
            slot.IsEmpty || slot.id == id && slot.count < ItemInfo.MaxStackOf(id);

        public static int Input(BlockEntity e, ushort id)
        {
            switch (e.Type)
            {
                case BlockType.Crate:
                    int empty = -1;
                    for (int i = 0; i < e.Slots.Length; i++)
                    {
                        if (e.Slots[i].IsEmpty) { if (empty < 0) empty = i; }
                        else if (Fits(e.Slots[i], id)) return i;
                    }
                    return empty;
                case BlockType.Generator:
                    return ItemInfo.FuelSeconds(id) > 0 && Fits(e.Slots[0], id) ? 0 : -1;
                case BlockType.ClayKiln:
                case BlockType.ElectricFurnace:
                    var recipe = Recipes.SmeltFor(id);
                    bool kiln = e.Type == BlockType.ClayKiln;
                    if (recipe != null && (!kiln || !recipe.ElectricOnly) && Fits(e.Slots[0], id)) return 0;
                    return kiln && ItemInfo.FuelSeconds(id) > 0 && Fits(e.Slots[1], id) ? 1 : -1;
                default: return -1;
            }
        }

        // Every container touching the pump is on the supply side. Only take finished machine output.
        public bool FindSource(Vector3Int pump, out BlockEntity source, out int slot, out Vector3Int[] route)
        {
            foreach (var side in sides)
            {
                if (!entities.TryGetValue(pump + side, out var e)) continue;
                int first = e.Type == BlockType.Crate ? 0 : e.Type == BlockType.ClayKiln ? 2 :
                            e.Type == BlockType.ElectricFurnace ? 1 : -1;
                if (first < 0) continue;
                for (int i = first; i < e.Slots.Length; i++)
                {
                    if (e.Slots[i].IsEmpty) continue;
                    route = Find(pump, e.Slots[i].id);
                    if (route == null) continue;
                    source = e;
                    slot = i;
                    return true;
                }
            }
            source = null;
            slot = -1;
            route = null;
            return false;
        }

        public Vector3Int[] Find(Vector3Int pump, ushort id)
        {
            frontier.Clear();
            parent.Clear();
            frontier.Enqueue(pump);
            while (frontier.Count > 0)
            {
                var cell = frontier.Dequeue();
                foreach (var side in sides)
                {
                    var q = cell + side;
                    if (pipes.Contains(q))
                    {
                        if (parent.TryAdd(q, cell)) frontier.Enqueue(q);
                        continue;
                    }
                    if (cell == pump || (q - pump).sqrMagnitude <= 1 || !entities.TryGetValue(q, out var dest) || Input(dest, id) < 0) continue;
                    var path = new List<Vector3Int> { q };
                    for (var p = cell; p != pump; p = parent[p]) path.Add(p);
                    path.Add(pump);
                    path.Reverse();
                    return path.ToArray();
                }
            }
            return null;
        }
    }
}
