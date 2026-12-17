using System;
using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    public enum TreeSpecies { Oak, Pine }

    public enum TreePart : byte
    {
        Trunk,       // dark bark
        Branch,      // thinner wood
        Leaves,      // main foliage
        LeavesLight, // sunlit foliage, gives the crown some variation
    }

    public struct TreeVoxel
    {
        public Vector3Int Pos;
        public TreePart Part;
        public TreeVoxel(int x, int y, int z, TreePart part) { Pos = new Vector3Int(x, y, z); Part = part; }
    }

    /// <summary>
    /// The shape of one tree, as a list of blocks. It is only a blueprint: nothing here touches the
    /// world. The same species + seed always gives the same tree (own System.Random, no UnityEngine.Random),
    /// so a world generator can later stamp trees from a per-tree seed and get identical results everywhere.
    ///
    /// Coordinates: y = 0 is the ground block the tree stands on, x/z are relative to the trunk's
    /// south-west corner. The trunk is 2x2 blocks (x 0..1, z 0..1), much bigger than a Minecraft tree.
    /// </summary>
    public sealed class TreeBlueprint
    {
        public TreeSpecies Species { get; private set; }
        public int Seed { get; private set; }
        public IReadOnlyList<TreeVoxel> Voxels => voxels;
        public int Height { get; private set; }

        readonly List<TreeVoxel> voxels = new List<TreeVoxel>();

        // Higher priority wins when two parts want the same block (wood beats leaves).
        readonly Dictionary<Vector3Int, TreePart> map = new Dictionary<Vector3Int, TreePart>();

        public static TreeBlueprint Generate(TreeSpecies species, int seed)
        {
            var t = new TreeBlueprint { Species = species, Seed = seed };
            var rng = new System.Random(unchecked((int)Noise.SubSeed(seed, (uint)species + 101u)));
            // About 4 in 10 trees are a smaller, younger variant, so a forest isn't all the same size.
            bool small = rng.NextDouble() < 0.4;
            if (species == TreeSpecies.Pine) { if (small) t.BuildSmallPine(rng); else t.BuildPine(rng); }
            else { if (small) t.BuildSmallOak(rng); else t.BuildOak(rng); }
            foreach (var kv in t.map) t.voxels.Add(new TreeVoxel(kv.Key.x, kv.Key.y, kv.Key.z, kv.Value));
            return t;
        }

        static bool IsWood(TreePart p) => p == TreePart.Trunk || p == TreePart.Branch;

        void Put(int x, int y, int z, TreePart part)
        {
            var k = new Vector3Int(x, y, z);
            TreePart old;
            if (map.TryGetValue(k, out old) && IsWood(old) && !IsWood(part)) return; // never bury wood in leaves
            map[k] = part;
        }

        // ---------------------------------------------------------------- oak
        void BuildOak(System.Random rng)
        {
            int trunkH = rng.Next(11, 15);          // 11..14 blocks, Minecraft oak is 4-6
            Height = trunkH;
            int thickTop = (int)(trunkH * 0.7f);    // 2x2 trunk up to here, 1x1 above

            // Trunk. Starts at y=0 (the ground block level) and goes up.
            for (int y = 0; y < trunkH; y++)
                for (int x = 0; x < 2; x++)
                    for (int z = 0; z < 2; z++)
                    {
                        if (y >= thickTop && !(x == 0 && z == 0)) continue;
                        Put(x, y, z, TreePart.Trunk);
                    }

            // Root flare: a few blocks splay out around the foot of the trunk.
            int[][] roots = { new[]{-1,0}, new[]{-1,1}, new[]{2,0}, new[]{2,1}, new[]{0,-1}, new[]{1,-1}, new[]{0,2}, new[]{1,2} };
            foreach (var r in roots)
                if (rng.NextDouble() < 0.55) Put(r[0], 0, r[1], TreePart.Trunk);

            // Branches: thick limbs leaving the upper trunk, each ending in its own leaf puff.
            int branchCount = rng.Next(3, 6);
            int[][] sideDirs = { new[]{1,0}, new[]{-1,0}, new[]{0,1}, new[]{0,-1} };
            int startDir = rng.Next(4);
            for (int i = 0; i < branchCount; i++)
            {
                var dir = sideDirs[(startDir + i) % 4];
                int by = Mathf.Clamp(thickTop - 2 + rng.Next(0, 4) + i, 4, trunkH - 2);
                int len = rng.Next(3, 6);
                // start at the trunk edge facing the direction
                int x = dir[0] > 0 ? 1 : 0, z = dir[1] > 0 ? 1 : 0;
                for (int s = 1; s <= len; s++)
                {
                    x += dir[0]; z += dir[1];
                    if (s % 2 == 0) by++; // limbs climb as they go out
                    Put(x, by, z, TreePart.Branch);
                }
                Puff(x, by + 1, z, 2.6f, 2.2f, rng);
            }

            // Main crown: a wide, slightly flattened ellipsoid on top, roughly centred on the trunk.
            Puff(0, trunkH + 1, 0, 5.2f, 3.8f, rng);
            // A couple of lumps so it is not a clean ball.
            for (int i = 0; i < 3; i++)
                Puff(rng.Next(-3, 4), trunkH + rng.Next(-2, 2), rng.Next(-3, 4), 2.8f, 2.4f, rng);
            Put(0, trunkH, 0, TreePart.Leaves);
        }

        /// <summary>A young oak: 1-wide trunk 4..6 tall with a small round crown.</summary>
        void BuildSmallOak(System.Random rng)
        {
            int trunkH = rng.Next(4, 7);
            Height = trunkH + 2;
            for (int y = 0; y < trunkH; y++) Put(0, y, 0, TreePart.Trunk);
            if (rng.NextDouble() < 0.5)
            {
                // one short side branch
                int dx = rng.Next(2) == 0 ? -1 : 1;
                Put(dx, trunkH - 2, 0, TreePart.Branch);
            }
            SmallPuff(0, trunkH, 0, 2.4f, 2.0f, rng);
            if (rng.NextDouble() < 0.6) SmallPuff(rng.Next(-1, 2), trunkH - 1, rng.Next(-1, 2), 1.6f, 1.4f, rng);
            Put(0, trunkH, 0, TreePart.Leaves);
        }

        /// <summary>A young pine: 1-wide trunk 6..9 tall with narrow tiers.</summary>
        void BuildSmallPine(System.Random rng)
        {
            int trunkH = rng.Next(6, 10);
            Height = trunkH + 1;
            for (int y = 0; y < trunkH + 1; y++) Put(0, y, 0, TreePart.Trunk);
            for (int y = 2; y <= trunkH; y += 2)
            {
                float t = (float)(y - 2) / Mathf.Max(1, trunkH - 2);
                float radius = Mathf.Lerp(2.6f, 0.6f, t);
                SmallDisc(y, radius, rng);
                SmallDisc(y + 1, Mathf.Max(0.5f, radius - 1.1f), rng);
            }
            Put(0, trunkH + 1, 0, TreePart.LeavesLight);
        }

        // Shapes for 1-wide trunks: centred on the block (0, 0) instead of a 2 x 2 trunk.
        void SmallPuff(int cx, int cy, int cz, float radiusXZ, float radiusY, System.Random rng)
        {
            int rx = Mathf.CeilToInt(radiusXZ), ry = Mathf.CeilToInt(radiusY);
            for (int dy = -ry; dy <= ry; dy++)
                for (int dx = -rx; dx <= rx; dx++)
                    for (int dz = -rx; dz <= rx; dz++)
                    {
                        float fx = dx / radiusXZ, fz = dz / radiusXZ, fy = dy / radiusY;
                        float d = fx * fx + fy * fy + fz * fz;
                        if (d > 1f) continue;
                        if (d > 0.7f && rng.NextDouble() < 0.35) continue;
                        bool light = dy > 0 && rng.NextDouble() < 0.28;
                        Put(cx + dx, cy + dy, cz + dz, light ? TreePart.LeavesLight : TreePart.Leaves);
                    }
        }

        void SmallDisc(int y, float radius, System.Random rng)
        {
            int r = Mathf.CeilToInt(radius);
            for (int x = -r; x <= r; x++)
                for (int z = -r; z <= r; z++)
                {
                    float d = Mathf.Sqrt(x * x + z * z);
                    if (d > radius) continue;
                    if (d > radius - 1f && rng.NextDouble() < 0.3) continue;
                    Put(x, y, z, rng.NextDouble() < 0.18 ? TreePart.LeavesLight : TreePart.Leaves);
                }
        }

        // ---------------------------------------------------------------- pine
        void BuildPine(System.Random rng)
        {
            int trunkH = rng.Next(15, 20);
            Height = trunkH + 2;
            int thickTop = (int)(trunkH * 0.45f);

            for (int y = 0; y < trunkH + 2; y++)
                for (int x = 0; x < 2; x++)
                    for (int z = 0; z < 2; z++)
                    {
                        if (y >= thickTop && !(x == 0 && z == 0)) continue;
                        Put(x, y, z, TreePart.Trunk);
                    }

            // Tiers of leaves, wide at the bottom, narrow at the top. Each tier is a flat disc;
            // the radius shrinks as we go up, and every other tier is a little smaller.
            int firstTier = 4;
            int tiers = 0;
            for (int y = firstTier; y <= trunkH + 1; y += 2)
            {
                float t = (float)(y - firstTier) / (trunkH + 1 - firstTier); // 0 at bottom, 1 at top
                float radius = Mathf.Lerp(5.2f, 0.6f, t);
                if (tiers % 2 == 1) radius -= 1.1f;
                if (radius < 0.5f) radius = 0.5f;
                Disc(y, radius, rng);
                // a second, tighter ring right above gives each tier some thickness
                Disc(y + 1, Mathf.Max(0.5f, radius - 1.4f), rng);
                tiers++;
            }
            Put(0, trunkH + 2, 0, TreePart.LeavesLight);
        }

        void Disc(int y, float radius, System.Random rng)
        {
            // Centre of the 2x2 trunk is (0.5, 0.5).
            int r = Mathf.CeilToInt(radius) + 1;
            for (int x = -r; x <= r + 1; x++)
                for (int z = -r; z <= r + 1; z++)
                {
                    float dx = x - 0.5f, dz = z - 0.5f;
                    float d = Mathf.Sqrt(dx * dx + dz * dz);
                    if (d > radius) continue;
                    if (d > radius - 1f && rng.NextDouble() < 0.3) continue; // ragged edge
                    Put(x, y, z, rng.NextDouble() < 0.18 ? TreePart.LeavesLight : TreePart.Leaves);
                }
        }

        // ---------------------------------------------------------------- shared shapes
        /// <summary>A lumpy ellipsoid of leaves. (cx, cy, cz) is the centre; radiusXZ and radiusY are in blocks.</summary>
        void Puff(int cx, int cy, int cz, float radiusXZ, float radiusY, System.Random rng)
        {
            int rx = Mathf.CeilToInt(radiusXZ);
            int ry = Mathf.CeilToInt(radiusY);
            for (int dy = -ry; dy <= ry; dy++)
                for (int dx = -rx; dx <= rx + 1; dx++)
                    for (int dz = -rx; dz <= rx + 1; dz++)
                    {
                        // the trunk is 2 wide, so centre the shape on (cx+0.5, cz+0.5) to look even
                        float fx = (dx - 0.5f) / radiusXZ, fz = (dz - 0.5f) / radiusXZ, fy = dy / radiusY;
                        float d = fx * fx + fy * fy + fz * fz;
                        if (d > 1f) continue;
                        if (d > 0.7f && rng.NextDouble() < 0.35) continue; // fuzzy surface
                        // upper blocks catch more light
                        bool light = dy > 0 && rng.NextDouble() < 0.28;
                        Put(cx + dx, cy + dy, cz + dz, light ? TreePart.LeavesLight : TreePart.Leaves);
                    }
        }
    }
}
