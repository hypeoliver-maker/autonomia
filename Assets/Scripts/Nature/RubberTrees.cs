using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Which logs belong to one rubber tree. A tree is all the rubber logs joined together (touching
    /// each other, corners count: branches climb diagonally). Used for "one tree tap per tree" and for
    /// counting how often a tree has been tapped. Two rubber trees whose branches touch count as one.
    /// </summary>
    public static class RubberTrees
    {
        const int MaxLogs = 800;

        static readonly Vector3Int[] Around = BuildAround();
        static readonly Vector3Int[] Sides =
        {
            new Vector3Int(1, 0, 0), new Vector3Int(-1, 0, 0), new Vector3Int(0, 1, 0),
            new Vector3Int(0, -1, 0), new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1),
        };

        static Vector3Int[] BuildAround()
        {
            var l = new List<Vector3Int>();
            for (int dy = -1; dy <= 1; dy++)
                for (int dz = -1; dz <= 1; dz++)
                    for (int dx = -1; dx <= 1; dx++)
                        if (dx != 0 || dy != 0 || dz != 0) l.Add(new Vector3Int(dx, dy, dz));
            return l.ToArray();
        }

        static bool Lower(Vector3Int a, Vector3Int b) =>
            a.y != b.y ? a.y < b.y : a.x != b.x ? a.x < b.x : a.z < b.z;

        /// <summary>
        /// Collects every rubber log of the tree that 'start' belongs to into 'logs' (if not null) and
        /// returns the tree's key: its lowest log (then lowest x, then z). The key stays the same
        /// as long as the foot of the tree is there, so it can be used to remember things about the tree.
        /// </summary>
        public static Vector3Int Gather(VoxelWorld world, Vector3Int start, List<Vector3Int> logs)
        {
            var seen = new HashSet<Vector3Int> { start };
            var stack = new Stack<Vector3Int>();
            stack.Push(start);
            var key = start;
            while (stack.Count > 0 && seen.Count < MaxLogs)
            {
                var p = stack.Pop();
                if (Lower(p, key)) key = p;
                if (logs != null) logs.Add(p);
                foreach (var d in Around)
                {
                    var q = p + d;
                    if (seen.Contains(q)) continue;
                    if (world.GetBlock(q.x, q.y, q.z) != BlockType.RubberLog) continue;
                    seen.Add(q);
                    stack.Push(q);
                }
            }
            return key;
        }

        /// <summary>The key of the tree whose log touches this block (a tree tap), or null if no rubber log is next to it.</summary>
        public static Vector3Int? KeyNextTo(VoxelWorld world, Vector3Int block)
        {
            foreach (var d in Sides)
            {
                var q = block + d;
                if (world.GetBlock(q.x, q.y, q.z) == BlockType.RubberLog) return Gather(world, q, null);
            }
            return null;
        }

        /// <summary>True if a tree tap (by hand or automatic) already sits on the tree that this log belongs to.</summary>
        public static bool HasTap(VoxelWorld world, Vector3Int log)
        {
            var logs = new List<Vector3Int>();
            Gather(world, log, logs);
            foreach (var l in logs)
                foreach (var d in Sides)
                {
                    var q = l + d;
                    var b = world.GetBlock(q.x, q.y, q.z);
                    if (b == BlockType.TreeTapBlock || b == BlockType.AutoTreeTap) return true;
                }
            return false;
        }
    }
}
