using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>One face of one block that a spider can stand on: the open cell it is in, and which way is "up" there.</summary>
    public struct SurfaceNode
    {
        public Vector3Int Cell;
        public int Face;          // index into SpiderGrid.Dir: 2 = floor, 3 = ceiling, the others are walls
        public SurfaceNode(Vector3Int cell, int face) { Cell = cell; Face = face; }
        public Vector3 Normal => SpiderGrid.Dir[Face];
        /// <summary>The middle of the face.</summary>
        public Vector3 Point => Cell + new Vector3(.5f, .5f, .5f) - Normal * .5f;
        public bool Same(SurfaceNode o) => Face == o.Face && Cell == o.Cell;
    }

    /// <summary>What a spider likes to run on. Costs are per block; the cheapest should be about 1.</summary>
    public struct SpiderTaste
    {
        public float Floor, Wall, Ceiling;
        public int Seed;                       // each spider wobbles off the shortest line in its own way
        public Vector3 SideFrom, SideDir;      // keeps to this side of the line through SideFrom (zero: either side)
        public bool Shy;                       // keeps clear of ShyOf (the scout running home past you)
        public Vector3 ShyOf;
        public static SpiderTaste Even(int seed) => new SpiderTaste { Floor = 1f, Wall = 1f, Ceiling = 1f, Seed = seed };
        /// <summary>When nothing is wrong a spider keeps to the walls and the roof.</summary>
        public static SpiderTaste Home(int seed) => new SpiderTaste { Floor = 2.4f, Wall = 1f, Ceiling = 1.05f, Seed = seed };
    }

    /// <summary>
    /// The world as a spider sees it: every open block face it can cling to, joined along flat ground, up inner corners
    /// and round outer edges. Find is an A* over those faces. It never generates chunks: an unloaded block is neither
    /// solid nor open, so spiders simply stop at the edge of the loaded world. Main thread only (shared buffers).
    /// </summary>
    public static class SpiderGrid
    {
        public static readonly Vector3Int[] Dir =
        {
            new Vector3Int(1,0,0), new Vector3Int(-1,0,0), new Vector3Int(0,1,0),
            new Vector3Int(0,-1,0), new Vector3Int(0,0,1), new Vector3Int(0,0,-1),
        };
        public const int Floor = 2, Ceiling = 3;

        public static Vector3Int CellOf(Vector3 p) => Vector3Int.FloorToInt(p);
        public static int FaceOf(int axis, bool positive) => axis * 2 + (positive ? 0 : 1);

        public static bool Solid(VoxelWorld w, Vector3Int c) => w.TryGetBlock(c.x, c.y, c.z, out var b) && BlockInfo.IsSolid(b);
        public static bool Open(VoxelWorld w, Vector3Int c) =>
            w.TryGetBlock(c.x, c.y, c.z, out var b) && !BlockInfo.IsSolid(b) && !BlockInfo.IsLiquid(b) && b != BlockType.Fire;
        /// <summary>Room for the things of a nest on this face: no roof spike in the cell, and a rock that comes all the way up to it (a half block only does from below).</summary>
        public static bool Bare(VoxelWorld w, Vector3Int c, int face)
        {
            var rock = c - Dir[face];
            return w.TryGetBlock(c.x, c.y, c.z, out var b) && b != BlockType.RoofSpike &&
                (face == Ceiling || w.TryGetBlock(rock.x, rock.y, rock.z, out var r) && !HalfBlocks.IsHalf(r));
        }

        public static bool Stands(VoxelWorld w, Vector3Int c, int face) => Open(w, c) && Solid(w, c - Dir[face]);

        /// <summary>The face one step from here in tangent direction t: along the flat, up a wall, or round an edge.</summary>
        public static bool Next(VoxelWorld w, SurfaceNode from, int t, out SurfaceNode to)
        {
            var ahead = from.Cell + Dir[t];
            to = default;
            if (!w.TryGetBlock(ahead.x, ahead.y, ahead.z, out _)) return false;
            if (Solid(w, ahead)) { to = new SurfaceNode(from.Cell, t ^ 1); return true; }
            if (!Open(w, ahead)) return false;
            var below = ahead - Dir[from.Face];
            if (Solid(w, below)) { to = new SurfaceNode(ahead, from.Face); return true; }
            if (!Open(w, below)) return false;
            to = new SurfaceNode(below, t);
            return true;
        }

        /// <summary>The nearest face to a point (used after a landing, a placed block, or to put spiders in a nest).</summary>
        public static bool Nearest(VoxelWorld w, Vector3 p, int radius, out SurfaceNode node)
        {
            node = default;
            float best = float.MaxValue;
            var c = CellOf(p);
            for (int x = -radius; x <= radius; x++)
            for (int y = -radius; y <= radius; y++)
            for (int z = -radius; z <= radius; z++)
            {
                var cell = c + new Vector3Int(x, y, z);
                if (!Open(w, cell)) continue;
                for (int f = 0; f < 6; f++)
                {
                    if (!Solid(w, cell - Dir[f])) continue;
                    var n = new SurfaceNode(cell, f);
                    float d = (n.Point - p).sqrMagnitude;
                    if (d < best) { best = d; node = n; }
                }
            }
            return best < float.MaxValue;
        }

        /// <summary>The floor under a point (a player in mid jump), at most 'reach' blocks down.</summary>
        public static Vector3 FloorUnder(VoxelWorld w, Vector3 feet, int reach = 5)
        {
            var c = CellOf(feet + Vector3.up * .1f);
            for (int i = 0; i < reach; i++, c.y--)
                if (Stands(w, c, Floor)) return new Vector3(feet.x, c.y, feet.z);
            return feet;
        }

        // ---- search --------------------------------------------------------------------------------------

        struct Visit { public SurfaceNode Node; public int Parent; public float G; public bool Done; }
        static readonly List<Visit> visits = new List<Visit>(4096);
        static readonly Dictionary<long, int> index = new Dictionary<long, int>(4096);
        static readonly List<(float f, int i)> heap = new List<(float, int)>(4096);

        static long Key(SurfaceNode n) => ((((long)n.Cell.x << 14 | (long)n.Cell.z) << 10 | (long)n.Cell.y) << 3) | (long)n.Face;

        static float Wobble(SurfaceNode n, int seed)
        {
            // Blobs of two blocks, so a spider drifts instead of jittering.
            unchecked
            {
                uint h = (uint)((n.Cell.x >> 1) * 73856093 ^ (n.Cell.y >> 1) * 19349663 ^ (n.Cell.z >> 1) * 83492791 ^ seed * 40503);
                h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                return (h & 255) / 255f;
            }
        }

        static void Push(float f, int i)
        {
            heap.Add((f, i));
            int k = heap.Count - 1;
            while (k > 0)
            {
                int p = (k - 1) / 2;
                if (heap[p].f <= heap[k].f) break;
                (heap[p], heap[k]) = (heap[k], heap[p]);
                k = p;
            }
        }

        static int Pop()
        {
            int top = heap[0].i, last = heap.Count - 1;
            heap[0] = heap[last];
            heap.RemoveAt(last);
            for (int k = 0; ;)
            {
                int a = k * 2 + 1, b = a + 1, m = k;
                if (a < last && heap[a].f < heap[m].f) m = a;
                if (b < last && heap[b].f < heap[m].f) m = b;
                if (m == k) break;
                (heap[m], heap[k]) = (heap[k], heap[m]);
                k = m;
            }
            return top;
        }

        /// <summary>
        /// Route from a face to near a goal point. above: end on a ceiling straight over the goal with a clear drop to it.
        /// within: how close to the goal is good enough (squared). Returns true when the goal was reached; false leaves the route to the closest face found (or empty).
        /// </summary>
        public static bool Find(VoxelWorld w, SurfaceNode start, Vector3 goal, bool above, in SpiderTaste taste, int most, List<SurfaceNode> route, float within = 1.5f)
        {
            route.Clear();
            visits.Clear(); index.Clear(); heap.Clear();
            visits.Add(new Visit { Node = start, Parent = -1 });
            index[Key(start)] = 0;
            Push(0f, 0);
            int found = -1, closest = 0, done = 0;
            float closestD = (start.Point - goal).sqrMagnitude;
            while (heap.Count > 0 && done < most)
            {
                int i = Pop();
                var v = visits[i];
                if (v.Done) continue;
                v.Done = true;
                visits[i] = v;
                done++;
                Vector3 at = v.Node.Point, off = at - goal;
                float d2 = off.sqrMagnitude;
                if (d2 < closestD) { closestD = d2; closest = i; }
                if (above ? v.Node.Face == Ceiling && off.y > 1.5f && off.x * off.x + off.z * off.z < 1.7f && ClearDrop(w, at, goal) : d2 < within)
                { found = i; break; }
                for (int t = 0; t < 6; t++)
                {
                    if (t >> 1 == v.Node.Face >> 1 || !Next(w, v.Node, t, out var next)) continue;
                    long key = Key(next);
                    bool known = index.TryGetValue(key, out int j);
                    if (known && visits[j].Done) continue;
                    float cost = next.Face == Floor ? taste.Floor : next.Face == Ceiling ? taste.Ceiling : taste.Wall;
                    cost *= 1f + .55f * Wobble(next, taste.Seed);
                    Vector3 point = next.Point;
                    if (taste.SideDir != Vector3.zero && Vector3.Dot(point - taste.SideFrom, taste.SideDir) < -.5f) cost *= 1.7f;
                    if (taste.Shy)
                    {
                        float near = (point - taste.ShyOf).sqrMagnitude;
                        if (near < 25f) cost += (25f - near) * .5f;
                    }
                    float g = v.G + cost;
                    if (known)
                    {
                        if (visits[j].G <= g) continue;
                        visits[j] = new Visit { Node = next, Parent = i, G = g };
                    }
                    else
                    {
                        j = visits.Count;
                        visits.Add(new Visit { Node = next, Parent = i, G = g });
                        index[key] = j;
                    }
                    Vector3 left = goal - point;
                    if (above) left.y *= .3f;     // how high the roof is must not pull the search down to the floor
                    Push(g + left.magnitude * 1.1f, j);
                }
            }
            for (int i = found >= 0 ? found : closest; i >= 0; i = visits[i].Parent) route.Add(visits[i].Node);
            route.Reverse();
            return found >= 0;
        }

        static bool ClearDrop(VoxelWorld w, Vector3 from, Vector3 to)
        {
            for (float y = from.y - .5f; y > to.y + .6f; y -= .9f)
                if (!Open(w, CellOf(new Vector3(Mathf.Lerp(from.x, to.x, .5f), y, Mathf.Lerp(from.z, to.z, .5f))))) return false;
            return true;
        }

        /// <summary>Every face within 'steps' of here, nearest first, with how many steps away it is.</summary>
        public static void Flood(VoxelWorld w, SurfaceNode start, int steps, int most, List<SurfaceNode> nodes, List<int> dist)
        {
            nodes.Clear(); dist.Clear(); index.Clear();
            nodes.Add(start); dist.Add(0);
            index[Key(start)] = 0;
            for (int i = 0; i < nodes.Count && nodes.Count < most; i++)
            {
                if (dist[i] >= steps) break;
                for (int t = 0; t < 6; t++)
                {
                    if (t >> 1 == nodes[i].Face >> 1 || !Next(w, nodes[i], t, out var next)) continue;
                    long key = Key(next);
                    if (index.ContainsKey(key)) continue;
                    index[key] = 0;
                    nodes.Add(next); dist.Add(dist[i] + 1);
                }
            }
        }
    }
}
