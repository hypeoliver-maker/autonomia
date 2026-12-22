using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Planted crops growing. A crop in stage 1 or 2 is a block entity whose Progress counts the seconds, so it is saved and
    /// keeps counting while its chunk is unloaded: you come back to a field that has caught up. A crop whose ground is dug
    /// away pops off and drops. Runs on the host only (Machines.Step).
    /// </summary>
    public sealed partial class Machines
    {
        readonly List<BlockEntity> cropsDue = new List<BlockEntity>();
        readonly List<Vector3Int> uprooted = new List<Vector3Int>();

        // Fields change twice a second, not on every tick: each change redraws the chunk.
        const float CropBeat = 0.5f;
        float cropClock;
        bool cropBeat = true;

        void TickCrop(BlockEntity e, float dt)
        {
            e.Progress += dt;
            if (!cropBeat || e.Progress < Crops.StageSeconds(e.Type, e.Pos)) return;
            var world = VoxelWorld.Instance;
            if (world != null && world.IsLoaded(e.Pos.x / Chunk.S, e.Pos.z / Chunk.S)) cropsDue.Add(e);
        }

        /// <summary>After the entity loop (these change blocks, and so the entity table).</summary>
        void FinishCrops(float dt)
        {
            cropClock += dt;
            cropBeat = cropClock >= CropBeat;
            if (cropBeat) cropClock = 0f;
            var world = VoxelWorld.Instance;
            if (world == null || cropsDue.Count == 0 && uprooted.Count == 0) return;
            world.BeginBatch();
            try
            {
                foreach (var e in cropsDue)
                {
                    var p = e.Pos;
                    if (world.GetBlock(p.x, p.y, p.z) != e.Type) { entities.Remove(p); continue; }   // cannot happen: the block and its entity change together
                    float left = e.Progress - Crops.StageSeconds(e.Type, p);
                    if (!world.SetBlock(p.x, p.y, p.z, e.Type + 1)) continue;
                    if (Crops.IsGrowing(e.Type + 1)) Get(p).Progress = left;   // time it already waited counts toward the next stage
                }
                for (int i = 0; i < uprooted.Count; i++)
                {
                    var p = uprooted[i];
                    var crop = world.GetBlock(p.x, p.y, p.z);
                    if (!Crops.IsCrop(crop) || Crops.Holds(world.GetBlock(p.x, p.y - 1, p.z))) continue;   // picked meanwhile, or the ground is back
                    if (!world.SetBlock(p.x, p.y, p.z, BlockType.Air)) continue;
                    var drops = new List<ItemStack>();
                    Crops.Drops(crop, drops);
                    DroppedItems.SpawnAll(drops, p + Vector3.one * 0.5f);
                }
            }
            finally
            {
                world.EndBatch();
                cropsDue.Clear();
                uprooted.Clear();
            }
        }

        /// <summary>The ground under a crop changed (OnBlockChanged). The crop itself goes in the next step, not in the middle of this change.</summary>
        void GroundChanged(Vector3Int p, BlockType before, BlockType after)
        {
            if (Net.IsClient || !Crops.Holds(before) || Crops.Holds(after)) return;
            var world = VoxelWorld.Instance;
            if (world != null && world.TryGetBlock(p.x, p.y + 1, p.z, out var above) && Crops.IsCrop(above)) uprooted.Add(p + Vector3Int.up);
        }

        // ---- planting and picking (the player and the farming blocks) ------------------------------------------

        /// <summary>Can a seed go into the ground block at 'soil'?</summary>
        public static bool CanPlant(VoxelWorld world, Vector3Int soil) =>
            soil.y + 1 < Chunk.H && world.TryGetBlock(soil.x, soil.y, soil.z, out var ground) && ground == BlockType.TilledSoil &&
            world.TryGetBlock(soil.x, soil.y + 1, soil.z, out var above) && Crops.Clearable(above);

        /// <summary>Plants a sprout in the tilled soil at 'soil'. False if it does not fit there.</summary>
        public static bool Plant(VoxelWorld world, Vector3Int soil, CropKind kind) =>
            CanPlant(world, soil) && world.SetBlock(soil.x, soil.y + 1, soil.z, Crops.Block(kind, 1));
    }
}
