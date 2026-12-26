using System;
using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    public enum TreeSpecies { Oak, Pine, Rubber }

    /// <summary>What it looks like. Old* = the shapes from before 26 Dec 2026, which still stand where somebody had been by then (TreeLayout.cs).</summary>
    public enum TreeKind { YoungOak, RoundOak, TallOak, WideOak, ForkedOak, PaleOak, BigOak, Pine, YoungPine, Rubber, YoungRubber }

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
    /// south-west corner. Most trunks are one block wide; the big oak and the grown pine have one of 2x2 blocks (x 0..1, z 0..1).
    /// </summary>
    public sealed class TreeBlueprint
    {
        public TreeSpecies Species { get; private set; }
        public int Seed { get; private set; }
        public IReadOnlyList<TreeVoxel> Voxels => voxels;
        public int Height { get; private set; }
        public TreeKind Kind { get; private set; }
        /// <summary>It stands on 2 x 2 blocks.</summary>
        public bool Wide => Kind == TreeKind.BigOak || Kind == TreeKind.Pine;

        /// <summary>Of a hundred oaks, how many are of which kind.</summary>
        static readonly (TreeKind kind, int share)[] Oaks =
        {
            (TreeKind.RoundOak, 24), (TreeKind.TallOak, 17), (TreeKind.YoungOak, 15), (TreeKind.ForkedOak, 14), (TreeKind.WideOak, 13),
            (TreeKind.BigOak, 10), (TreeKind.PaleOak, 7),
        };

        readonly List<TreeVoxel> voxels = new List<TreeVoxel>();

        // Higher priority wins when two parts want the same block (wood beats leaves).
        readonly Dictionary<Vector3Int, TreePart> map = new Dictionary<Vector3Int, TreePart>();

        /// <param name="old">The shapes from before 26 Dec 2026 (a rubber tree was an oak then).</param>
        /// <param name="narrow">There is no room for a trunk of 2 x 2 (oaks only).</param>
        public static TreeBlueprint Generate(TreeSpecies species, int seed, bool old = false, bool narrow = false)
        {
            if (old || species == TreeSpecies.Pine) return Before(species == TreeSpecies.Pine ? species : TreeSpecies.Oak, seed);
            var rng = new System.Random(unchecked((int)Noise.SubSeed(seed, (uint)species + 201u)));
            int roll = rng.Next(100);
            var kind = TreeKind.RoundOak;
            if (species == TreeSpecies.Rubber) kind = roll < 30 ? TreeKind.YoungRubber : TreeKind.Rubber;
            else foreach (var (k, share) in Oaks) { if (roll < share) { kind = k; break; } roll -= share; }
            if (narrow && kind == TreeKind.BigOak) kind = TreeKind.RoundOak;
            return Make(kind, seed, rng);
        }

        /// <summary>One of a certain kind (pictures and tests).</summary>
        public static TreeBlueprint Make(TreeKind kind, int seed) => Make(kind, seed, new System.Random(unchecked((int)Noise.SubSeed(seed, 300u))));

        static TreeBlueprint Make(TreeKind kind, int seed, System.Random rng)
        {
            var t = new TreeBlueprint { Seed = seed, Kind = kind };
            switch (kind)
            {
                case TreeKind.YoungOak: t.BuildSmallOak(rng); break;
                case TreeKind.RoundOak: t.BuildRoundOak(rng); break;
                case TreeKind.TallOak: t.BuildTallOak(rng); break;
                case TreeKind.WideOak: t.BuildWideOak(rng); break;
                case TreeKind.ForkedOak: t.BuildForkedOak(rng); break;
                case TreeKind.PaleOak: t.BuildPaleOak(rng); break;
                case TreeKind.BigOak: t.BuildOak(rng); break;
                case TreeKind.Pine: t.Species = TreeSpecies.Pine; t.BuildPine(rng); break;
                case TreeKind.YoungPine: t.Species = TreeSpecies.Pine; t.BuildSmallPine(rng); break;
                default: t.Species = TreeSpecies.Rubber; t.BuildRubber(rng, kind == TreeKind.YoungRubber); break;
            }
            foreach (var kv in t.map) t.voxels.Add(new TreeVoxel(kv.Key.x, kv.Key.y, kv.Key.z, kv.Value));
            return t;
        }

        static TreeBlueprint Before(TreeSpecies species, int seed)
        {
            var t = new TreeBlueprint { Species = species, Seed = seed };
            var rng = new System.Random(unchecked((int)Noise.SubSeed(seed, (uint)species + 101u)));
            // About 4 in 10 trees are a smaller, younger variant, so a forest isn't all the same size.
            bool small = rng.NextDouble() < 0.4;
            t.Kind = species == TreeSpecies.Pine ? small ? TreeKind.YoungPine : TreeKind.Pine : small ? TreeKind.YoungOak : TreeKind.BigOak;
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

        // ---- the oaks of 26 Dec 2026 (Oliver: more kinds, no fat trunks). All reach at most 6 blocks from the trunk (Kingdom/BigSites.TreeReach), and
        // every leaf is near enough to a log to come down with the tree (BlockInteraction.FellTree). NatureTests checks both.
        static readonly int[] Dx = { 1, 1, 0, -1, -1, -1, 0, 1 }, Dz = { 0, 1, 1, 1, 0, -1, -1, -1 };

        /// <summary>A limb of 'length' blocks out from (x, y, z), a block higher every 'climb' steps. Returns where it ends.</summary>
        Vector3Int Limb(int x, int y, int z, int dir, int length, int climb)
        {
            for (int s = 1; s <= length; s++)
            {
                x += Dx[dir & 7]; z += Dz[dir & 7];
                if (s % climb == 0) y++;
                Put(x, y, z, TreePart.Branch);
            }
            return new Vector3Int(x, y, z);
        }

        /// <summary>The oak of the meadows: a short trunk under one big round crown.</summary>
        void BuildRoundOak(System.Random rng)
        {
            int h = rng.Next(5, 8);
            for (int y = 0; y < h + 2; y++) Put(0, y, 0, TreePart.Trunk);
            Height = h + 5;
            int first = rng.Next(8), limbs = rng.Next(3, 5);
            SmallPuff(0, h + 1, 0, 3.6f, 3f, rng);
            for (int i = 0; i < limbs; i++)
            {
                var end = Limb(0, h - 1 + i % 2, 0, first + i * 8 / limbs, 2, 2);
                SmallPuff(end.x, end.y + 1, end.z, 2.2f, 1.9f, rng);
            }
        }

        /// <summary>The oak of the deep wood: high and slender, its leaves in clouds one over the other.</summary>
        void BuildTallOak(System.Random rng)
        {
            int h = rng.Next(11, 15);
            for (int y = 0; y < h; y++) Put(0, y, 0, TreePart.Trunk);
            Height = h + 2;
            int dir = rng.Next(8);
            for (int y = h - 6; y < h - 2; y += 2, dir += 3)
            {
                var end = Limb(0, y, 0, dir, rng.Next(1, 3), 2);
                SmallPuff(end.x, end.y + 1, end.z, 2.1f, 1.5f, rng);
            }
            SmallPuff(0, h - 2, 0, 2.9f, 1.8f, rng);
            SmallPuff(0, h, 0, 2.2f, 2.2f, rng);
        }

        /// <summary>The oak that stands alone: low, with long limbs to all sides and a wide flat roof of leaves.</summary>
        void BuildWideOak(System.Random rng)
        {
            int h = rng.Next(4, 7);
            for (int y = 0; y < h + 1; y++) Put(0, y, 0, TreePart.Trunk);
            Height = h + 4;
            int first = rng.Next(8), limbs = rng.Next(4, 6);
            for (int i = 0; i < limbs; i++)
            {
                int dir = first + i * 8 / limbs;
                bool slant = (dir & 1) == 1;
                var end = Limb(0, h - 1 + rng.Next(2), 0, dir, slant ? 3 : 4, 2);
                SmallPuff(end.x, end.y + 1, end.z, 2.5f, 1.5f, rng);
            }
            SmallPuff(0, h + 2, 0, 3.1f, 1.6f, rng);
        }

        /// <summary>The oak that split when it was young: two stems, one higher than the other, each with a crown.</summary>
        void BuildForkedOak(System.Random rng)
        {
            int fork = rng.Next(3, 5), dir = rng.Next(8);
            for (int y = 0; y < fork; y++) Put(0, y, 0, TreePart.Trunk);
            for (int side = 0; side < 2; side++)
            {
                int d = (dir + side * 4) & 7, up = side == 0 ? rng.Next(5, 7) : rng.Next(3, 5), x = 0, z = 0;
                for (int s = 0; s < up; s++)
                {
                    if (s == 0 || s == 2) { x += Dx[d]; z += Dz[d]; }
                    Put(x, fork + s, z, TreePart.Trunk);
                }
                SmallPuff(x, fork + up, z, side == 0 ? 2.9f : 2.5f, side == 0 ? 2.4f : 2f, rng);
                if (side == 0) Height = fork + up + 2;
            }
        }

        /// <summary>The pale oak: thin, with a high narrow crown of light leaves and a few wisps hanging from it.</summary>
        void BuildPaleOak(System.Random rng)
        {
            int h = rng.Next(8, 11);
            for (int y = 0; y < h; y++) Put(0, y, 0, TreePart.Trunk);
            Height = h + 2;
            for (int y = h - 5; y <= h + 2; y++)
            {
                float k = (y - (h - 5)) / 7f, r = 0.9f + 1.7f * Mathf.Sin(Mathf.PI * Mathf.Pow(k * 0.94f + 0.05f, 0.75f));
                for (int x = -3; x <= 3; x++)
                    for (int z = -3; z <= 3; z++)
                    {
                        float d = Mathf.Sqrt(x * x + z * z);
                        if (d > r || d > r - 0.8f && d > 0.5f && rng.NextDouble() < 0.3) continue;
                        Put(x, y, z, rng.NextDouble() < 0.12 ? TreePart.Leaves : TreePart.LeavesLight);
                        if (y == h - 4 && d > 1f && rng.NextDouble() < 0.4) for (int drop = 1; drop <= 1 + rng.Next(2); drop++) Put(x, y - drop, z, TreePart.LeavesLight);
                    }
            }
        }

        // ---------------------------------------------------------------- rubber
        /// <summary>The rubber tree (Oliver, 26 Dec 2026: smaller, never 2 x 2, leaves of its own): one straight slim trunk, bare for most of its height, and
        /// flat plates of big dark leaves with air between them, whose edges droop.</summary>
        void BuildRubber(System.Random rng, bool young)
        {
            int h = young ? rng.Next(4, 6) : rng.Next(6, 9);
            for (int y = 0; y <= h; y++) Put(0, y, 0, TreePart.Trunk);
            Height = h + 2;
            float wide = young ? 2.1f : 3.1f;
            Plate(h - 1, wide, true, rng);
            if (!young) for (int i = 0, d = rng.Next(4) * 2; i < 4; i++) { Put(Dx[(d + i * 2) & 7], h - 1, Dz[(d + i * 2) & 7], TreePart.Branch); }
            Plate(h + 1, wide - 0.9f, false, rng);
            Put(0, h + 2, 0, TreePart.Leaves);
            if (!young) foreach (int i in new[] { 0, 2, 4, 6 }) if (rng.NextDouble() < 0.5) Put(Dx[i], h + 2, Dz[i], TreePart.Leaves);
            // The leaves between the plates, close to the trunk.
            foreach (int i in new[] { 0, 2, 4, 6 }) if (rng.NextDouble() < 0.35) Put(Dx[i], h, Dz[i], TreePart.Leaves);
        }

        void Plate(int y, float radius, bool hangs, System.Random rng)
        {
            int r = Mathf.CeilToInt(radius);
            for (int x = -r; x <= r; x++)
                for (int z = -r; z <= r; z++)
                {
                    float d = Mathf.Sqrt(x * x + z * z);
                    if (d > radius + 0.15f) continue;
                    bool rim = d > radius - 0.95f;
                    if (rim && rng.NextDouble() < 0.18) continue;
                    // The rim of the lower one hangs down here and there.
                    Put(x, y, z, TreePart.Leaves);
                    if (rim && hangs && rng.NextDouble() < 0.5) Put(x, y - 1, z, TreePart.Leaves);
                }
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
