using System.Collections.Generic;

namespace Autonomia
{
    /// <summary>What the biome map says about one column.</summary>
    public struct BiomeMix
    {
        /// <summary>The biome this column belongs to (its surface blocks, trees and decoration).</summary>
        public Biome Main;
        /// <summary>Land shape, blended across borders so the ground never jumps where two biomes meet.</summary>
        public float Rolling, Mountain;
        /// <summary>Chance of a tree per 8 x 8 cell, blended, and how much of oak or spruce forest is here (0..1).</summary>
        public float TreeChance, Forest;
        /// <summary>How sure the main biome is: about 0.5 right on a border, 1 deep inside.</summary>
        public float Edge;
        /// <summary>How much of the new flat stonelands is here (0..1), and whether they are the main biome.</summary>
        public float Stone;
        public bool Bare;
    }

    /// <summary>A volcano in the snow: a basalt cone with a crater on top.</summary>
    public sealed class Volcano
    {
        public int X, Z, Radius, Height;
    }

    /// <summary>
    /// The biome map of one world (all numbers in World/BiomeSettings.cs). Cold north (+z), hot south:
    /// snow, then spruce forest on its southern edge, then plains, oak forest, hills, mountains and the rare
    /// stonelands in the middle, and desert in the south. Mountains and hills never sit inside snow or desert.
    ///
    /// The world is cut into cells of about CellSize blocks. Each cell has a centre placed at random inside it
    /// and a biome picked from the seed by how far north that centre is. A column belongs to the nearest centre,
    /// measured on noise-bent coordinates so borders curve. Land shape is blended from all nearby cells (the
    /// nearer, the more), so hills fade into plains over BlendWidth blocks instead of stopping at a wall.
    /// Only depends on the seed and the block position: any chunk can be made on its own, the same every time.
    /// </summary>
    public sealed class Biomes
    {
        // Noise layer ids for the biome map: own numbers, never reused.
        const uint LayerCells = 400, LayerWarpX = 401, LayerWarpZ = 402, LayerVolcano = 403, LayerBare = 404;

        readonly uint cellSeed, warpXSeed, warpZSeed, volcanoSeed;
        readonly int cells, size;          // cells per side (plus one ring outside the world), cell size
        readonly float[] centreX, centreZ;
        readonly Biome[] biome;
        readonly Volcano[] volcanoOf;      // per cell: its volcano, or null
        readonly bool[] bare;              // per cell: the flat stonelands of 24 Dec 2026

        public readonly List<Volcano> Volcanoes = new List<Volcano>();

        public Biomes(int seed, GroundLayout ground = null)
        {
            cellSeed = Noise.SubSeed(seed, LayerCells);
            warpXSeed = Noise.SubSeed(seed, LayerWarpX);
            warpZSeed = Noise.SubSeed(seed, LayerWarpZ);
            volcanoSeed = Noise.SubSeed(seed, LayerVolcano);
            size = System.Math.Max(64, BiomeSettings.CellSize);
            cells = (WorldSettings.SizeBlocks + size - 1) / size + 2;
            centreX = new float[cells * cells];
            centreZ = new float[cells * cells];
            biome = new Biome[cells * cells];
            volcanoOf = new Volcano[cells * cells];
            float mid = WorldSettings.SizeBlocks / 2f, nearest = float.MaxValue;
            int spawnCell = 0;
            for (int j = 0; j < cells; j++)
                for (int i = 0; i < cells; i++)
                {
                    int cx = i - 1, cz = j - 1, k = j * cells + i;
                    uint h = Hash(cx, cz);
                    float jit = BiomeSettings.CellJitter;
                    centreX[k] = (cx + 0.5f + (Unit(h) - 0.5f) * jit) * size;
                    centreZ[k] = (cz + 0.5f + (Unit(Noise.Mix(h + 1u)) - 0.5f) * jit) * size;
                    biome[k] = Pick(centreZ[k], Noise.Mix(h + 2u));
                    float dx = centreX[k] - mid, dz = centreZ[k] - mid;
                    if (dx * dx + dz * dz < nearest) { nearest = dx * dx + dz * dz; spawnCell = k; }
                }
            biome[spawnCell] = BiomeSettings.SpawnBiome;   // the middle of the world, where you start
            // A gentle start: no mountains or stonelands right around it (tier 0 on easy ground close by).
            float reach = BiomeSettings.GentleStartCells * size;
            for (int k = 0; k < biome.Length; k++)
            {
                float dx = centreX[k] - centreX[spawnCell], dz = centreZ[k] - centreZ[spawnCell];
                if (dx * dx + dz * dz > reach * reach) continue;
                if (biome[k] == Biome.Mountains) biome[k] = Biome.OakForest;
                else if (biome[k] == Biome.Stonelands) biome[k] = Biome.Plains;
            }
            // The flat stonelands: a cell shapes the land one cell further than its own, plus what the borders wobble.
            bare = new bool[cells * cells];
            uint bareSeed = Noise.SubSeed(seed, LayerBare);
            for (int k = 0; k < biome.Length; k++)
            {
                float dx = centreX[k] - centreX[spawnCell], dz = centreZ[k] - centreZ[spawnCell];
                bool turns = biome[k] == Biome.Stonelands || (biome[k] == Biome.Plains || biome[k] == Biome.OakForest) && dx * dx + dz * dz > reach * reach &&
                             Unit(Noise.Mix(bareSeed ^ (uint)k * 0x9E3779B1u)) < BiomeSettings.BareChance;
                if (!turns) continue;
                int cx = k % cells - 1, cz = k / cells - 1;
                float w = BiomeSettings.BorderWarp;
                if (ground != null && !ground.New((cx - 1) * size - w, (cz - 1) * size - w, (cx + 2) * size + w, (cz + 2) * size + w)) continue;
                biome[k] = Biome.Stonelands; bare[k] = true;
            }
        }

        uint Hash(int cx, int cz) =>
            Noise.Mix(cellSeed ^ Noise.Mix(unchecked((uint)cx * 0x8da6b343u) ^ Noise.Mix(unchecked((uint)cz * 0xd8163841u + 7u))));

        static float Unit(uint h) => (h & 0xFFFFFF) / 16777216f;

        /// <summary>A cell's biome from how far north its centre is (z / world size) and a roll.</summary>
        static Biome Pick(float z, uint h)
        {
            float north = z / WorldSettings.SizeBlocks + (Unit(h) - 0.5f) * 2f * BiomeSettings.BandWobble;
            uint roll = Noise.Mix(h ^ 0x5bd1e995u);
            if (north < BiomeSettings.DesertTo) return Biome.Desert;
            if (north >= BiomeSettings.SnowFrom) return Biome.Snow;
            if (north >= BiomeSettings.SpruceFrom)
                return Weighted(roll, (Biome.SpruceForest, BiomeSettings.SpruceWeight), (Biome.Hills, BiomeSettings.SpruceHillsWeight),
                                (Biome.Mountains, BiomeSettings.SpruceMountainsWeight));
            return Weighted(roll, (Biome.Plains, BiomeSettings.PlainsWeight), (Biome.OakForest, BiomeSettings.OakForestWeight),
                            (Biome.Hills, BiomeSettings.HillsWeight), (Biome.Mountains, BiomeSettings.MountainsWeight),
                            (Biome.Stonelands, BiomeSettings.StonelandsWeight));
        }

        static Biome Weighted(uint roll, params (Biome b, int w)[] table)
        {
            int total = 0;
            foreach (var t in table) total += System.Math.Max(0, t.w);
            if (total <= 0) return table[0].b;
            int r = (int)(roll % (uint)total);
            foreach (var t in table)
            {
                r -= System.Math.Max(0, t.w);
                if (r < 0) return t.b;
            }
            return table[0].b;
        }

        float Reach(int k) => bare[k] ? BiomeSettings.BareReach : biome[k] == Biome.Stonelands ? System.Math.Max(0.1f, BiomeSettings.StonelandsReach) : 1f;

        void Warp(int x, int z, out float wx, out float wz)
        {
            float s = BiomeSettings.BorderWarpScale, a = BiomeSettings.BorderWarp;
            wx = x + a * Noise.Fbm(x / s, z / s, warpXSeed, 3);
            wz = z + a * Noise.Fbm(x / s, z / s, warpZSeed, 3);
        }

        static int FloorDiv(float v, int d) => (int)System.Math.Floor(v / d);

        /// <summary>The biome of this column (just the nearest cell, no blending).</summary>
        public Biome At(int x, int z)
        {
            Warp(x, z, out float wx, out float wz);
            int ci = FloorDiv(wx, size), cj = FloorDiv(wz, size);
            float best = float.MaxValue;
            Biome b = Biome.Plains;
            for (int dj = -1; dj <= 1; dj++)
                for (int di = -1; di <= 1; di++)
                {
                    int k = Index(ci + di, cj + dj);
                    if (k < 0) continue;
                    float dx = wx - centreX[k], dz = wz - centreZ[k];
                    float d = (float)System.Math.Sqrt(dx * dx + dz * dz) / Reach(k);
                    if (d < best) { best = d; b = biome[k]; }
                }
            return b;
        }

        int Index(int cx, int cz)
        {
            int i = cx + 1, j = cz + 1;
            if (i < 0 || j < 0 || i >= cells || j >= cells) return -1;
            return j * cells + i;
        }

        /// <summary>Everything about this column's biome: the main one and the blended land shape.</summary>
        public BiomeMix Mix(int x, int z)
        {
            Warp(x, z, out float wx, out float wz);
            int ci = FloorDiv(wx, size), cj = FloorDiv(wz, size);
            System.Span<float> dist = stackalloc float[9];
            System.Span<Biome> kind = stackalloc Biome[9];
            System.Span<bool> flat = stackalloc bool[9];
            bool mainBare = false;
            int n = 0;
            float best = float.MaxValue;
            Biome main = Biome.Plains;
            for (int dj = -1; dj <= 1; dj++)
                for (int di = -1; di <= 1; di++)
                {
                    int k = Index(ci + di, cj + dj);
                    if (k < 0) continue;
                    float dx = wx - centreX[k], dz = wz - centreZ[k];
                    float d = (float)System.Math.Sqrt(dx * dx + dz * dz) / Reach(k);
                    dist[n] = d; kind[n] = biome[k]; flat[n] = bare[k]; n++;
                    if (d < best) { best = d; main = biome[k]; mainBare = bare[k]; }
                }
            var mix = new BiomeMix { Main = main, Bare = mainBare };
            float sum = 0f, width = System.Math.Max(1f, BiomeSettings.BlendWidth);
            for (int i = 0; i < n; i++)
            {
                float w = (float)System.Math.Exp(-(dist[i] - best) / width);
                int b = (int)kind[i];
                sum += w;
                mix.Rolling += w * (flat[i] ? BiomeSettings.BareRolling : BiomeSettings.Rolling[b]);
                if (flat[i]) mix.Stone += w; else mix.Mountain += w * BiomeSettings.MountainAmount[b];
                mix.TreeChance += w * BiomeSettings.TreeChance[b];
                if (kind[i] == Biome.OakForest || kind[i] == Biome.SpruceForest) mix.Forest += w;
                if (kind[i] == main) mix.Edge += w;
            }
            mix.Stone /= sum; mix.Rolling /= sum; mix.Mountain /= sum; mix.TreeChance /= sum; mix.Forest /= sum; mix.Edge /= sum;
            return mix;
        }

        // ---- volcanoes ------------------------------------------------------------------------------

        /// <summary>
        /// Picks the volcanoes: one in some snow cells, near the cell's centre. 'fits' says whether a cone of this
        /// radius may stand there (all snow around it, no river); the generator checks that.
        /// </summary>
        public void PlanVolcanoes(System.Func<int, int, int, bool> fits)
        {
            Volcanoes.Clear();
            for (int k = 0; k < biome.Length; k++)
            {
                volcanoOf[k] = null;
                if (biome[k] != Biome.Snow) continue;
                uint h = Noise.Mix(volcanoSeed ^ (uint)k * 0x9E3779B1u);
                if (Unit(h) >= BiomeSettings.VolcanoChance) continue;
                uint h2 = Noise.Mix(h + 0x632BE5ABu), h3 = Noise.Mix(h2 + 0x632BE5ABu);
                var v = new Volcano
                {
                    X = (int)centreX[k], Z = (int)centreZ[k],
                    Radius = BiomeSettings.VolcanoRadiusMin + (int)(h2 % (uint)System.Math.Max(1, BiomeSettings.VolcanoRadiusMax - BiomeSettings.VolcanoRadiusMin + 1)),
                    Height = BiomeSettings.VolcanoHeightMin + (int)(h3 % (uint)System.Math.Max(1, BiomeSettings.VolcanoHeightMax - BiomeSettings.VolcanoHeightMin + 1)),
                };
                if (v.X - v.Radius < 8 || v.Z - v.Radius < 8 || v.X + v.Radius >= WorldSettings.SizeBlocks - 8 || v.Z + v.Radius >= WorldSettings.SizeBlocks - 8) continue;
                if (!fits(v.X, v.Z, v.Radius)) continue;
                volcanoOf[k] = v;
                Volcanoes.Add(v);
            }
        }

        /// <summary>How many blocks a volcano raises this column (0 off any cone). The crater dips in the middle.</summary>
        public float VolcanoRise(int x, int z)
        {
            if (Volcanoes.Count == 0) return 0f;
            int ci = FloorDiv(x, size), cj = FloorDiv(z, size);
            for (int dj = -1; dj <= 1; dj++)
                for (int di = -1; di <= 1; di++)
                {
                    int k = Index(ci + di, cj + dj);
                    if (k < 0 || volcanoOf[k] == null) continue;
                    var v = volcanoOf[k];
                    float dx = x - v.X, dz = z - v.Z;
                    float d = (float)System.Math.Sqrt(dx * dx + dz * dz);
                    if (d >= v.Radius) continue;
                    return Cone(v, d) + 1.2f * Noise.Gradient(x / 9f, z / 9f, volcanoSeed) * (1f - d / v.Radius);
                }
            return 0f;
        }

        static float Cone(Volcano v, float d)
        {
            float slope(float r) => v.Height * (float)System.Math.Pow(1f - r / v.Radius, 1.35);
            float crater = BiomeSettings.CraterShare * v.Radius;
            if (d >= crater) return slope(d);
            float rim = slope(crater), floor = rim - BiomeSettings.CraterDepthShare * v.Height;
            float t = d / crater;
            return floor + (rim - floor) * t * t;
        }
    }
}
