using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The real shape of a thin block (wires, pipes, cables): a small core and an arm toward every neighbour it joins. The mesher
    /// draws this shape, and aiming uses it too (Pipes update, 22 Dec 2026): a ray only "hits" a pipe where the pipe really is, so
    /// you can reach past one to the block behind it, and the outline you see when you look at it is the pipe, not a whole block.
    /// </summary>
    public static class ThinShape
    {
        /// <summary>Half of the free space round an item pipe's core: the core runs from 0.27 to 0.73 (thinner than a fluid pipe).</summary>
        public const float ItemPipeLo = 0.27f, FluidPipeLo = 0.30f;

        /// <summary>Face order of the mesher: 0 up, 1 down, 2 +x, 3 -x, 4 +z, 5 -z.</summary>
        public static readonly Vector3Int[] Dirs =
        {
            new Vector3Int(0, 1, 0), new Vector3Int(0, -1, 0), new Vector3Int(1, 0, 0), new Vector3Int(-1, 0, 0), new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1),
        };

        /// <summary>One box inside a cell, in cell coordinates (0..1).</summary>
        public struct Box
        {
            public Vector3 Min, Max;
        }

        public static bool IsThin(BlockType t) => BlockInfo.IsCable(t);

        /// <summary>Where the core of this thin block starts (it ends at 1 minus this).</summary>
        public static float LoOf(BlockType t)
        {
            if (t == BlockType.InsulatedCopperWire || t == BlockType.GoldCable || t == BlockType.TitaniumCable) return 5f / 16f;
            if (t == BlockType.CopperWire) return 6f / 16f;
            return t == BlockType.FluidPipe ? FluidPipeLo : ItemPipeLo;
        }

        /// <summary>
        /// Does a thin block of type 'self' join the block 'other' on face f (mesher order)? 'facing' is the valve pipe's flow
        /// direction (zero for every other block): a valve pipe only has arms at its back and its front.
        /// </summary>
        public static bool Joins(BlockType self, BlockType other, int f, Vector3Int facing)
        {
            if (!ChunkMesher.CableJoins(self, other)) return false;
            if (self == BlockType.ValvePipe && facing != Vector3Int.zero)
            {
                var d = Dirs[f];
                return d.x * facing.x + d.y * facing.y + d.z * facing.z != 0;
            }
            return true;
        }

        /// <summary>The direction a block's flow is set to (the valve pipe), zero if none or not known.</summary>
        public static Vector3Int FacingOf(BlockType t, Vector3Int cell) =>
            t == BlockType.ValvePipe && Machines.Instance != null ? Machines.Instance.FacingAt(cell) : Vector3Int.zero;

        /// <summary>The boxes of the thin block at cell: the core first, then one arm for every join. Returns how many.</summary>
        public static int Boxes(VoxelWorld world, Vector3Int cell, BlockType type, Box[] buf)
        {
            float lo = LoOf(type), hi = 1f - lo;
            int n = 0;
            buf[n++] = new Box { Min = new Vector3(lo, lo, lo), Max = new Vector3(hi, hi, hi) };
            var facing = FacingOf(type, cell);
            for (int f = 0; f < 6; f++)
            {
                var q = cell + Dirs[f];
                if (!Joins(type, world.GetBlock(q.x, q.y, q.z), f, facing)) continue;
                var min = new Vector3(lo, lo, lo);
                var max = new Vector3(hi, hi, hi);
                switch (f)
                {
                    case 0: min.y = hi; max.y = 1f; break;
                    case 1: min.y = 0f; max.y = lo; break;
                    case 2: min.x = hi; max.x = 1f; break;
                    case 3: min.x = 0f; max.x = lo; break;
                    case 4: min.z = hi; max.z = 1f; break;
                    default: min.z = 0f; max.z = lo; break;
                }
                buf[n++] = new Box { Min = min, Max = max };
            }
            return n;
        }

        static readonly Box[] scratch = new Box[7];

        /// <summary>Everything the thin block at cell takes up, as one box in world coordinates (the outline shown while you look at it).</summary>
        public static Bounds BoundsOf(VoxelWorld world, Vector3Int cell, BlockType type)
        {
            int n = Boxes(world, cell, type, scratch);
            Vector3 min = scratch[0].Min, max = scratch[0].Max;
            for (int i = 1; i < n; i++) { min = Vector3.Min(min, scratch[i].Min); max = Vector3.Max(max, scratch[i].Max); }
            var b = new Bounds();
            b.SetMinMax(min + cell, max + cell);
            return b;
        }

        /// <summary>Does the ray (origin, dir) touch the thin block at cell within maxDist? Fills in the distance to the first box it touches.</summary>
        public static bool Hit(VoxelWorld world, Vector3Int cell, BlockType type, Vector3 origin, Vector3 dir, float maxDist, out float distance)
        {
            int n = Boxes(world, cell, type, scratch);
            distance = float.MaxValue;
            // A little extra room (a few centimetres) so a thin wire is not a pixel-perfect target.
            const float slack = 0.03f;
            for (int i = 0; i < n; i++)
            {
                var min = scratch[i].Min + cell - Vector3.one * slack;
                var max = scratch[i].Max + cell + Vector3.one * slack;
                if (RayBox(origin, dir, min, max, out float t) && t <= maxDist && t < distance) distance = t;
            }
            return distance < float.MaxValue;
        }

        /// <summary>Slab test: where does the ray first enter the box (0 if it starts inside)?</summary>
        public static bool RayBox(Vector3 o, Vector3 d, Vector3 min, Vector3 max, out float tEnter)
        {
            float t0 = 0f, t1 = float.MaxValue;
            tEnter = 0f;
            for (int a = 0; a < 3; a++)
            {
                if (Mathf.Abs(d[a]) < 1e-8f)
                {
                    if (o[a] < min[a] || o[a] > max[a]) return false;
                    continue;
                }
                float inv = 1f / d[a];
                float ta = (min[a] - o[a]) * inv, tb = (max[a] - o[a]) * inv;
                if (ta > tb) { float s = ta; ta = tb; tb = s; }
                t0 = Mathf.Max(t0, ta);
                t1 = Mathf.Min(t1, tb);
                if (t0 > t1) return false;
            }
            tEnter = t0;
            return true;
        }
    }
}
