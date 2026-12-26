using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Plants trees into a chunk. Called at the end of WorldGenerator.Fill for each chunk, after the
    /// terrain is made. Like the terrain it has no state: where a tree stands depends only on the seed
    /// and the block coordinates, so a tree that crosses a chunk border is cut identically by both chunks.
    ///
    /// How it decides:
    ///  - The world is cut into 8x8 cells. Each cell has at most one tree, at a random spot inside it,
    ///    so trees are never packed shoulder to shoulder.
    ///  - Each spot gets a chance to hold a tree. Forest areas (a very large-scale noise) have a high
    ///    chance, plains have a very low chance (a lone tree here and there), "bare" areas have none,
    ///    and mountains have none.
    ///  - A tree only grows on dry, level ground, away from water, sand and cliffs, and never on top of
    ///    the player's spawn point.
    /// </summary>
    public static class TreePlacer
    {
        const int S = Chunk.S;
        const int Cell = 8;
        internal const int Margin = 8;          // how far (in blocks) a tree reaches from its trunk
        const int MaxAboveWater = 30;  // no trees higher than this above the water level (rocky and snowy ground)

        // Chance that a cell holds a tree.
        const float ForestChance = 0.5f;
        const float PlainsChance = 0.02f;   // roughly 3 trees on a 100x100 patch of plains
        const float SpawnClearRadius = 7f;

        // Noise layer ids for this file (own numbers, kept away from the terrain's).
        const uint LayerForest = 100, LayerBare = 101, LayerSpecies = 102, LayerTrees = 103, LayerGroves = 104;

        // Rubber trees only grow in groves (Oliver: rarer, but 3 to 8 together when you find them).
        const int GroveCell = 96, GroveMargin = 20;
        const float GroveRadius = 13f;

        // Per-world values, worked out once when a new generator shows up.
        [System.ThreadStatic] static WorldGenerator cachedGen;   // each worker has its own generator (World/ChunkWorkers.cs)
        [System.ThreadStatic] static uint forestSeed, bareSeed, speciesSeed, treeSeed, groveSeed;
        [System.ThreadStatic] static int spawnX, spawnZ;

        static int FloorDiv(int a, int b) => a >= 0 ? a / b : -((-a + b - 1) / b);

        static float SmoothStep(float lo, float hi, float v)
        {
            float t = Mathf.Clamp01((v - lo) / (hi - lo));
            return t * t * (3f - 2f * t);
        }

        static void Prepare(WorldGenerator g)
        {
            if (g == cachedGen) return;
            cachedGen = g;
            forestSeed = Noise.SubSeed(g.Seed, LayerForest);
            bareSeed = Noise.SubSeed(g.Seed, LayerBare);
            speciesSeed = Noise.SubSeed(g.Seed, LayerSpecies);
            treeSeed = Noise.SubSeed(g.Seed, LayerTrees);
            groveSeed = Noise.SubSeed(g.Seed, LayerGroves);
            g.FindSpawn(out spawnX, out spawnZ);
        }

        /// <summary>0 = open land, 1 = deep oak or spruce forest (from the biome map; blends over the border).</summary>
        public static float Forestness(int x, int z) => cachedGen != null ? cachedGen.Biomes.Mix(x, z).Forest : 0f;

        /// <summary>
        /// Chance (0..1) that the 8x8 cell around this spot holds a tree: the biome's own chance (World/BiomeSettings.cs
        /// TreeChance: dense oak and spruce forests, a few trees on the plains and in the snow, none in the desert,
        /// the stonelands or on mountains), blended across borders.
        /// </summary>
        static float Chance(WorldGenerator g, int x, int z, in BiomeMix mix)
        {
            float p = mix.TreeChance;
            // Treeless stretches of plains (not inside forests).
            float bare = SmoothStep(-0.10f, -0.22f, Noise.Fbm(x / 190f, z / 190f, bareSeed, 2));
            p *= 1f - bare * (1f - mix.Forest);
            // No trees on mountains.
            p *= 1f - SmoothStep(0.05f, 0.25f, mix.Mountain);
            return p;
        }

        /// <summary>True inside a rubber tree grove: about one 96 x 96 square in five has one, 13 blocks across.</summary>
        static bool InRubberGrove(int x, int z)
        {
            int gx = FloorDiv(x, GroveCell), gz = FloorDiv(z, GroveCell);
            for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int cx = gx + dx, cz = gz + dz;
                    uint h = Noise.Mix(groveSeed ^ Noise.Mix((uint)cx * 0x8da6b343u ^ (uint)cz * 0xd8163841u));
                    if ((h & 0xFF) >= 50) continue;
                    int span = GroveCell - 2 * GroveMargin;
                    float px = cx * GroveCell + GroveMargin + (h >> 8) % (uint)span;
                    float pz = cz * GroveCell + GroveMargin + (h >> 16) % (uint)span;
                    float ddx = x - px, ddz = z - pz;
                    if (ddx * ddx + ddz * ddz <= GroveRadius * GroveRadius) return true;
                }
            return false;
        }

        static uint Hash(int cx, int cz)
        {
            unchecked { return Noise.Mix(treeSeed ^ Noise.Mix((uint)cx * 0x27d4eb2du + 3u) ^ Noise.Mix((uint)cz * 0x165667b1u + 11u)); }
        }

        /// <summary>Dry, level, non-shore ground for a 2x2 trunk whose south-west corner is (x, z). Returns the ground y.</summary>
        static bool FindGround(WorldGenerator g, int x, int z, out int ground)
        {
            ground = 0;
            var a = g.Sample(x, z);
            if (a.Water >= 0 || a.Shore) return false;
            ground = a.Ground;
            if (ground <= WorldGenerator.WaterLevel + 2 || ground > WorldGenerator.WaterLevel + MaxAboveWater) return false;
            // The other three trunk columns must be the same height, dry and not shore.
            var b = g.Sample(x + 1, z); if (b.Water >= 0 || b.Shore || b.Ground != ground) return false;
            var c = g.Sample(x, z + 1); if (c.Water >= 0 || c.Shore || c.Ground != ground) return false;
            var d = g.Sample(x + 1, z + 1); if (d.Water >= 0 || d.Shore || d.Ground != ground) return false;
            // Gentle slope all round: a cliff edge or river bank is no place for a tree.
            if (Mathf.Abs(g.Sample(x - 1, z).Ground - ground) > 1) return false;
            if (Mathf.Abs(g.Sample(x + 2, z).Ground - ground) > 1) return false;
            if (Mathf.Abs(g.Sample(x, z - 1).Ground - ground) > 1) return false;
            if (Mathf.Abs(g.Sample(x, z + 2).Ground - ground) > 1) return false;
            return true;
        }

        internal static BlockType BlockFor(TreePart part, TreeSpecies species)
        {
            switch (part)
            {
                case TreePart.Trunk:
                case TreePart.Branch: return BlockType.Log;
                case TreePart.LeavesLight: return species == TreeSpecies.Pine ? BlockType.PineNeedles : species == TreeSpecies.Rubber ? BlockType.RubberLeaves : BlockType.LeavesLight;
                default: return species == TreeSpecies.Pine ? BlockType.PineNeedles : species == TreeSpecies.Rubber ? BlockType.RubberLeaves : BlockType.Leaves;
            }
        }

        /// <summary>The south-west trunk block of every tree in a box, both corners included (Kingdom/BigSites.cs fells those in its way).</summary>
        internal static List<(int x, int z)> Roots(WorldGenerator g, int x0, int z0, int x1, int z1)
        {
            Prepare(g);
            var found = new List<(int, int)>();
            for (int cz = FloorDiv(z0, Cell); cz <= FloorDiv(z1, Cell); cz++)
                for (int cx = FloorDiv(x0, Cell); cx <= FloorDiv(x1, Cell); cx++)
                    if (Grows(g, cx, cz, out int ax, out int az, out _, out _, out _, out _) && ax >= x0 && az >= z0 && ax <= x1 && az <= z1) found.Add((ax, az));
            return found;
        }

        // Does this cell hold a tree (or a dead trunk), and where?
        static bool Grows(WorldGenerator g, int cx, int cz, out int ax, out int az, out uint h, out BiomeMix mix, out bool grove, out int ground)
        {
            h = Hash(cx, cz); grove = false; ground = 0; mix = default;
            // Trunk position inside the cell: 1..6, so two trunks are always at least 3 blocks apart.
            ax = cx * Cell + 1 + (int)((h >> 8) % 6u);
            az = cz * Cell + 1 + (int)((h >> 16) % 6u);
            if (ax < 3 || az < 3 || ax >= WorldSettings.SizeBlocks - 4 || az >= WorldSettings.SizeBlocks - 4) return false;
            mix = g.Biomes.Mix(ax, az);
            if (mix.Main == Biome.Stonelands) return false;                // bare stone: no trees at all
            grove = InRubberGrove(ax, az);
            if (grove) { if ((h & 0xFF) >= 220) return false; }            // most cells in a grove grow one (same in every biome)
            else if ((h & 0xFF) / 256f >= Chance(g, ax, az, mix)) return false;
            float dxs = ax - spawnX, dzs = az - spawnZ;
            if (dxs * dxs + dzs * dzs < SpawnClearRadius * SpawnClearRadius) return false;
            return FindGround(g, ax, az, out ground) && !g.Caves.NearEntranceMouth(ax, az, 3); // never on top of a cave mouth
        }

        public static void Stamp(Chunk c, WorldGenerator g)
        {
            Prepare(g);
            int ox = c.X * S, oz = c.Z * S;
            int cx0 = FloorDiv(ox - Margin, Cell), cx1 = FloorDiv(ox + S - 1 + Margin, Cell);
            int cz0 = FloorDiv(oz - Margin, Cell), cz1 = FloorDiv(oz + S - 1 + Margin, Cell);

            for (int cz = cz0; cz <= cz1; cz++)
            {
                for (int cx = cx0; cx <= cx1; cx++)
                {
                    if (!Grows(g, cx, cz, out int ax, out int az, out uint h, out var mix, out bool grove, out int ground)) continue;
                    if (!grove && ForestDecor.DeadTree(c, g, mix.Main, ax, ground, az, h)) continue;

                    // Spruce (pine) in the spruce forest and the snow, oaks in the oak forest and on the plains; on hills
                    // and mountains spruce high up. Rubber trees have a shape and leaves of their own, but for places known from before (TreeLayout.cs).
                    bool pine = !grove && (BiomeSettings.Spruce[(int)mix.Main]
                        || ((mix.Main == Biome.Hills || mix.Main == Biome.Mountains) && ground > WorldGenerator.WaterLevel + 20));
                    var species = pine ? TreeSpecies.Pine : grove ? TreeSpecies.Rubber : TreeSpecies.Oak;
                    var tree = TreeBlueprint.Generate(species, unchecked((int)(h >> 4)), !g.Trees.New(ax, az));
                    // Rubber trees only in their groves (place a tree tap on them for raw rubber).
                    bool rubber = grove;
                    Place(c, tree, ax, ground + 1, az, rubber ? BlockType.RubberLog : pine ? BlockType.PineLog : BlockType.Log);
                }
            }
        }

        static void Place(Chunk c, TreeBlueprint tree, int ax, int baseY, int az, BlockType logType)
        {
            int ox = c.X * S, oz = c.Z * S;
            foreach (var v in tree.Voxels)
            {
                int wx = ax + v.Pos.x, wz = az + v.Pos.z, wy = baseY + v.Pos.y;
                if (wx < ox || wx >= ox + S || wz < oz || wz >= oz + S) continue;
                if (wy < 0 || wy >= Chunk.H) continue;
                int lx = wx - ox, lz = wz - oz;
                var block = BlockFor(v.Part, tree.Species);
                bool wood = block == BlockType.Log;
                if (wood) block = logType;

                int i = Chunk.Index(lx, wy, lz);
                var existing = (BlockType)c.Blocks[i];
                // Only grow into air; wood may also replace leaves of a neighbouring tree.
                bool free = existing == BlockType.Air
                    || (wood && BlockInfo.IsLeaves(existing));
                if (!free) continue;
                c.Blocks[i] = (byte)block;
                if (wy > c.MaxY) c.MaxY = wy;

                // Roots at the foot of the trunk reach down to the ground if it dips there.
                if (wood && v.Pos.y == 0)
                {
                    for (int y = wy - 1; y >= 0; y--)
                    {
                        int j = Chunk.Index(lx, y, lz);
                        if ((BlockType)c.Blocks[j] != BlockType.Air) break;
                        c.Blocks[j] = (byte)logType;
                    }
                }
            }
        }
    }
}
