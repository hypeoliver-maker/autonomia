using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Saplings: what a felled tree drops, and how a planted sapling grows into a tree.
    ///
    /// Drops (per tree felled with an axe, see BlockInteraction.FellTree): every tree gives 1 sapling of
    /// its own kind for sure, plus a second one with a fixed chance.
    ///   oak and pine:  1 + 0.50 = 1.5 saplings on average
    ///   rubber tree:   1 + 0.20 = 1.2 saplings on average
    /// The extra one is decided by a hash of the tree's foot position and the world seed, so it is
    /// the same every time for the same tree (no save-and-retry tricks).
    ///
    /// Growth: a placed sapling is a small block entity (Machines) that counts seconds; when its time
    /// is up it turns into a tree grown from the same blueprints the world generator uses.
    /// </summary>
    public static class SaplingGrowth
    {
        public const float OakPineSeconds = 240f;   // 4 minutes
        public const float RubberSeconds = 420f;    // 7 minutes: rubber trees are slow on purpose
        public const float OakPineExtraChance = 0.50f;
        public const float RubberExtraChance = 0.20f;

        public static float GrowSeconds(BlockType sapling) => sapling == BlockType.SaplingRubber ? RubberSeconds : OakPineSeconds;

        // ---- drops -------------------------------------------------------------------------------

        /// <param name="logType">Log or RubberLog (what the tree is made of).</param>
        /// <param name="pine">True if its leaves are pine needles.</param>
        /// <param name="foot">The tree's lowest log, used to make the 'extra sapling' roll repeatable.</param>
        public static void AddDrops(BlockType logType, bool pine, Vector3Int foot, List<ItemStack> into)
        {
            BlockType sapling = logType == BlockType.RubberLog ? BlockType.SaplingRubber : pine ? BlockType.SaplingPine : BlockType.SaplingOak;
            float extra = sapling == BlockType.SaplingRubber ? RubberExtraChance : OakPineExtraChance;

            int n = 1;
            unchecked
            {
                uint h = Noise.Mix((uint)Mining.Seed ^ (uint)(foot.x * 73856093) ^ (uint)(foot.y * 19349663) ^ (uint)(foot.z * 83492791) ^ 0x5A17u);
                if ((h % 1000u) / 1000f < extra) n = 2;
            }
            into.Add(ItemStack.Of(sapling, n));
        }

        // ---- growth ------------------------------------------------------------------------------

        static bool Free(BlockType b) => b == BlockType.Air || BlockInfo.IsLeaves(b) || BlockInfo.IsPebble(b) || BlockInfo.IsSapling(b);

        /// <summary>
        /// Tries to grow the sapling at 'pos' into a tree. A trunk of 2x2 blocks (the big oak, the grown pine) starts at the sapling and
        /// reaches towards +x and +z; without room for it an oak becomes a kind with a slim trunk. Fails (and the sapling waits) if the ground under the trunk isn't grass or dirt,
        /// or something solid is in the way of the first few blocks of trunk. Returns true if the tree grew.
        /// </summary>
        public static bool TryGrow(VoxelWorld world, Vector3Int pos, BlockType sapling)
        {
            if (world == null || !BlockInfo.IsSapling(sapling)) return false;

            bool Room(int side)
            {
                for (int dz = 0; dz < side; dz++)
                    for (int dx = 0; dx < side; dx++)
                    {
                        var under = world.GetBlock(pos.x + dx, pos.y - 1, pos.z + dz);
                        if (under != BlockType.Grass && under != BlockType.Dirt) return false;
                        for (int dy = 0; dy < 4; dy++)
                            if (!Free(world.GetBlock(pos.x + dx, pos.y + dy, pos.z + dz))) return false;
                    }
                return true;
            }
            if (!Room(1)) return false;

            bool rubber = sapling == BlockType.SaplingRubber;
            var species = sapling == BlockType.SaplingPine ? TreeSpecies.Pine : rubber ? TreeSpecies.Rubber : TreeSpecies.Oak;
            var logType = rubber ? BlockType.RubberLog : sapling == BlockType.SaplingPine ? BlockType.PineLog : BlockType.Log;
            int seed = unchecked((int)Noise.Mix((uint)world.Seed ^ (uint)(pos.x * 73856093) ^ (uint)(pos.y * 19349663) ^ (uint)(pos.z * 83492791)));
            var tree = TreeBlueprint.Generate(species, seed);
            if (tree.Wide && !Room(2))
            {
                if (species == TreeSpecies.Pine) return false;
                tree = TreeBlueprint.Generate(species, seed, false, true);
            }

            world.BeginBatch();
            try
            {
                foreach (var v in tree.Voxels)
                {
                    int wx = pos.x + v.Pos.x, wy = pos.y + v.Pos.y, wz = pos.z + v.Pos.z;
                    if (wy < 0 || wy >= Chunk.H) continue;
                    BlockType block;
                    bool wood = v.Part == TreePart.Trunk || v.Part == TreePart.Branch;
                    block = wood ? logType : TreePlacer.BlockFor(v.Part, species);

                    var existing = world.GetBlock(wx, wy, wz);
                    bool free = existing == BlockType.Air || BlockInfo.IsPebble(existing) || BlockInfo.IsSapling(existing)
                        || (wood && BlockInfo.IsLeaves(existing));
                    if (!free) continue;
                    world.SetBlock(wx, wy, wz, block);
                }
            }
            finally { world.EndBatch(); }
            return true;
        }
    }
}
