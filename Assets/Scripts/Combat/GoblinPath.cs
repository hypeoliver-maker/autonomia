using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Finds walking routes for goblins: round tree trunks, up single blocks, down drops of up to 3, never through water,
    /// lava or fire. Only looks at loaded chunks. A cell here is where the feet go (solid block below, two free above).
    /// </summary>
    public static class GoblinPath
    {
        struct Node { public Vector3Int Cell; public int From; public float Cost; public bool Done; }

        static readonly List<Node> nodes = new List<Node>();
        static readonly Dictionary<Vector3Int, int> index = new Dictionary<Vector3Int, int>();
        static readonly List<(float f, int node)> heap = new List<(float, int)>();
        static int frame, searches;

        /// <summary>At most two searches a frame for all goblins together, so a crowd never costs a visible hitch.</summary>
        public static bool MaySearch()
        {
            if (Time.frameCount != frame) { frame = Time.frameCount; searches = 0; }
            return searches++ < 2;
        }

        public static Vector3 Feet(Vector3Int c) => new Vector3(c.x + .5f, c.y + .01f, c.z + .5f);

        static bool Free(VoxelWorld w, int x, int y, int z) =>
            w.TryGetBlock(x, y, z, out var b) && !BlockInfo.IsSolid(b) && !BlockInfo.IsLiquid(b) && b != BlockType.Fire;

        public static bool Stands(VoxelWorld w, Vector3Int c) =>
            w.TryGetBlock(c.x, c.y - 1, c.z, out var below) && BlockInfo.IsSolid(below) && Free(w, c.x, c.y, c.z) && Free(w, c.x, c.y + 1, c.z);

        /// <summary>From a half block up onto a whole one is a block and a half: too high to hop (a half block counts as filling its cell).</summary>
        static bool TooHigh(VoxelWorld w, Vector3Int from, Vector3Int to) =>
            to.y > from.y && HalfBlocks.Sink(w, from.x, from.y, from.z) < 0f && HalfBlocks.Sink(w, to.x, to.y, to.z) == 0f;

        /// <summary>The cell to stand in at this place: here, a step up, or up to 'down' blocks lower.</summary>
        public static bool Ground(VoxelWorld w, Vector3 at, int down, out Vector3Int cell)
        {
            int x = Mathf.FloorToInt(at.x), y = Mathf.FloorToInt(at.y + .1f), z = Mathf.FloorToInt(at.z);
            for (int dy = 1; dy >= -down; dy--)
            {
                cell = new Vector3Int(x, y + dy, z);
                if (Stands(w, cell)) return true;
            }
            cell = default;
            return false;
        }

        /// <summary>Can it simply walk straight there (single steps up and down, nothing in the way)?</summary>
        public static bool Straight(VoxelWorld w, Vector3 from, Vector3 to)
        {
            Vector3 flat = to - from; flat.y = 0f;
            float length = flat.magnitude;
            if (length < .05f) return Mathf.Abs(to.y - from.y) < 1.5f;
            Vector3 dir = flat / length, side = new Vector3(dir.z, 0f, -dir.x) * .3f;
            int end = 0;
            for (int k = -1; k <= 1; k += 2)
            {
                int y = Mathf.FloorToInt(from.y + .1f);
                int lx = int.MinValue, lz = 0;
                for (float d = 0f; ; d += .4f)
                {
                    if (d > length) d = length;
                    Vector3 p = from + dir * d + side * k;
                    int x = Mathf.FloorToInt(p.x), z = Mathf.FloorToInt(p.z);
                    if (x != lx || z != lz)
                    {
                        var was = new Vector3Int(lx, y, lz);
                        bool first = lx == int.MinValue;
                        lx = x; lz = z;
                        if (Stands(w, new Vector3Int(x, y, z))) { }
                        else if (Stands(w, new Vector3Int(x, y + 1, z)))
                        {
                            if (!first && TooHigh(w, was, new Vector3Int(x, y + 1, z))) return false;
                            y++;
                        }
                        else if (Free(w, x, y, z) && Free(w, x, y + 1, z) && Stands(w, new Vector3Int(x, y - 1, z))) y--;
                        else return false;
                    }
                    if (d >= length) break;
                }
                end = y;
            }
            return Mathf.Abs(end - Mathf.FloorToInt(to.y + .1f)) <= 1;
        }

        /// <summary>
        /// A* from one place to another, at most 'most' cells. True if the route ends within 'within' blocks of the goal;
        /// otherwise the route goes as near as it got. The start cell is left out.
        /// </summary>
        public static bool Find(VoxelWorld w, Vector3 from, Vector3 to, int most, List<Vector3Int> route, float within = 1.2f)
        {
            route.Clear();
            nodes.Clear(); index.Clear(); heap.Clear();
            if (!Ground(w, from, 3, out var start))
            {
                // Pressed against an edge: the cell beside it.
                bool ok = false;
                for (int i = 0; i < 4 && !ok; i++) ok = Ground(w, from + new Vector3(i == 0 ? .35f : i == 1 ? -.35f : 0f, 0f, i == 2 ? .35f : i == 3 ? -.35f : 0f), 3, out start);
                if (!ok) return false;
            }
            Vector3 goal = to - new Vector3(.5f, 0f, .5f);
            nodes.Add(new Node { Cell = start, From = -1 });
            index[start] = 0;
            Push(Vector3.Distance(start, goal), 0);
            int best = 0;
            float bestLeft = Vector3.Distance(start, goal);
            bool found = false;
            while (heap.Count > 0 && nodes.Count < most)
            {
                int at = Pop();
                var n = nodes[at];
                if (n.Done) continue;
                n.Done = true;
                nodes[at] = n;
                float left = Vector3.Distance(n.Cell, goal);
                if (left < bestLeft) { bestLeft = left; best = at; }
                if (left <= within) { best = at; found = true; break; }

                bool headroom = Free(w, n.Cell.x, n.Cell.y + 2, n.Cell.z);
                int sides = 0;
                for (int i = 0; i < 4; i++)
                {
                    int dx = i == 0 ? 1 : i == 1 ? -1 : 0, dz = i == 2 ? 1 : i == 3 ? -1 : 0;
                    var c = new Vector3Int(n.Cell.x + dx, n.Cell.y, n.Cell.z + dz);
                    if (Free(w, c.x, c.y, c.z) && Free(w, c.x, c.y + 1, c.z))
                    {
                        sides |= 1 << i;
                        for (int drop = 0; drop <= 3; drop++, c.y--)
                        {
                            if (Stands(w, c)) { Reach(c, at, n.Cost + 1f + drop * .6f, goal); break; }
                            if (!Free(w, c.x, c.y - 1, c.z)) break;
                        }
                    }
                    else if (headroom)
                    {
                        c.y++;
                        if (Stands(w, c) && !TooHigh(w, n.Cell, c)) Reach(c, at, n.Cost + 1.6f, goal);
                    }
                }
                for (int i = 0; i < 4; i++)
                {
                    int dx = i < 2 ? 1 : -1, dz = (i & 1) == 0 ? 1 : -1;
                    if ((sides & (dx > 0 ? 1 : 2)) == 0 || (sides & (dz > 0 ? 4 : 8)) == 0) continue;
                    var c = new Vector3Int(n.Cell.x + dx, n.Cell.y, n.Cell.z + dz);
                    if (Stands(w, c)) Reach(c, at, n.Cost + 1.42f, goal);
                }
            }
            for (int i = best; i > 0; i = nodes[i].From) route.Add(nodes[i].Cell);
            route.Reverse();
            return found;
        }

        static void Reach(Vector3Int c, int from, float cost, Vector3 goal)
        {
            if (index.TryGetValue(c, out int i))
            {
                if (nodes[i].Done || nodes[i].Cost <= cost) return;
                nodes[i] = new Node { Cell = c, From = from, Cost = cost };
            }
            else
            {
                i = nodes.Count;
                index[c] = i;
                nodes.Add(new Node { Cell = c, From = from, Cost = cost });
            }
            Push(cost + Vector3.Distance(c, goal), i);
        }

        static void Push(float f, int node)
        {
            int i = heap.Count;
            heap.Add((f, node));
            while (i > 0)
            {
                int up = (i - 1) / 2;
                if (heap[up].f <= f) break;
                heap[i] = heap[up];
                i = up;
            }
            heap[i] = (f, node);
        }

        static int Pop()
        {
            int top = heap[0].node, last = heap.Count - 1;
            var moved = heap[last];
            heap.RemoveAt(last);
            if (last == 0) return top;
            int i = 0;
            while (true)
            {
                int c = i * 2 + 1;
                if (c >= last) break;
                if (c + 1 < last && heap[c + 1].f < heap[c].f) c++;
                if (heap[c].f >= moved.f) break;
                heap[i] = heap[c];
                i = c;
            }
            heap[i] = moved;
            return top;
        }
    }
}
