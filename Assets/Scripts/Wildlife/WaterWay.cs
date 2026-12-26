using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The way through the water from a school of fish to somebody's end of it (FishSchools). It looks over the lake in steps of three blocks and
    /// gives back the corners to swim by, so a school finds its way round a headland, and knows at once when a player stands by other water.
    /// </summary>
    static class WaterWay
    {
        const int Step = 3, Half = 44, Side = Half * 2 + 1;   // 132 blocks to every side
        static readonly int[] from = new int[Side * Side];
        static readonly Queue<int> open = new Queue<int>();
        static readonly List<Vector3> cells = new List<Vector3>();

        static bool Wet(VoxelWorld w, float x, float y, float z) =>
            w.TryGetBlock(Mathf.FloorToInt(x), Mathf.FloorToInt(y), Mathf.FloorToInt(z), out var b) && b == BlockType.Water;

        // Room for a fish to pass: water here and one block to every side.
        static bool Room(VoxelWorld w, float x, float y, float z) =>
            Wet(w, x, y, z) && Wet(w, x + 1f, y, z) && Wet(w, x - 1f, y, z) && Wet(w, x, y, z + 1f) && Wet(w, x, y, z - 1f);

        static bool Straight(VoxelWorld w, Vector3 a, Vector3 b)
        {
            float d = Vector3.Distance(a, b);
            for (float t = 1f; t < d; t += 1f) { var p = Vector3.Lerp(a, b, t / d); if (!Room(w, p.x, p.y, p.z)) return false; }
            return true;
        }

        /// <summary>Fills 'way' with the corners. True: it ends within 'near' blocks of the goal.</summary>
        public static bool Find(VoxelWorld w, Vector3 start, Vector3 goal, float near, List<Vector3> way)
        {
            way.Clear();
            // Along the surface, however deep the fish is now: further down, every shallow part of the lake would be a wall.
            for (int i = 0; i < 60 && Wet(w, start.x, start.y + 1f, start.z); i++) start.y += 1f;
            start.y = Mathf.Floor(start.y) + .42f;
            System.Array.Clear(from, 0, from.Length);   // 0 = not seen; else the cell it was reached from, plus one
            open.Clear();
            Vector3 At(int i) => new Vector3(start.x + (i % Side - Half) * Step, start.y, start.z + (i / Side - Half) * Step);
            float Off(int i) { var p = At(i); float x = p.x - goal.x, z = p.z - goal.z; return x * x + z * z; }
            int middle = Half * Side + Half, best = middle;
            float least = Off(middle);
            from[middle] = middle + 1;
            open.Enqueue(middle);
            while (open.Count > 0)
            {
                int i = open.Dequeue(), cx = i % Side, cz = i / Side;
                float off = Off(i);
                if (off < least) { least = off; best = i; }
                if (least < near * near * .25f) break;   // near enough
                for (int k = 0; k < 4; k++)
                {
                    int nx = cx + (k == 0 ? 1 : k == 1 ? -1 : 0), nz = cz + (k == 2 ? 1 : k == 3 ? -1 : 0), n = nz * Side + nx;
                    if (nx < 0 || nz < 0 || nx >= Side || nz >= Side || from[n] != 0) continue;
                    var p = At(n);
                    if (!Room(w, p.x, p.y, p.z)) { from[n] = -1; continue; }
                    from[n] = i + 1;
                    open.Enqueue(n);
                }
            }
            if (least > near * near) return false;
            cells.Clear();
            for (int i = best; ; i = from[i] - 1) { cells.Add(At(i)); if (i == middle) break; }
            cells.Reverse();
            // Only the corners: as far as a straight line stays in the water, but no more than about 24 blocks at a time.
            for (int a = 0; a < cells.Count - 1;)
            {
                int b = a + 1;
                while (b + 1 < cells.Count && b - a < 8 && Straight(w, cells[a], cells[b + 1])) b++;
                way.Add(cells[b]);
                a = b;
            }
            return true;
        }
    }
}
