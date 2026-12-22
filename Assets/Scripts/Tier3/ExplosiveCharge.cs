using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Tier 3 (Oliver, 21 Dec 2026): the explosive charge. Numbers in Tier3Settings.
    ///
    /// Voltite (BlockType.Voltite) is too hard for every pickaxe and drill (Items/Mining.cs). Right click it holding an
    /// explosive charge: the charge goes off at once (no timer, no remote). The blast covers the Voltite block and every
    /// block within Tier3Settings.BlastRadius of it (radius 1: the block and the six blocks touching its faces), and nothing
    /// further away. Inside that small area it takes out:
    ///   - Voltite, which comes out whole: each block gives one Voltite, straight into the inventory of the player who placed
    ///     the charge (what does not fit drops at their feet);
    ///   - other ore, which gives what mining it gives (to the same player);
    ///   - natural rock and earth (regular and soft stone, oil-stained stone, dirt, sand, clay, snow, marble, sandstone,
    ///     basalt), which is shattered and gives nothing.
    /// It leaves everything else alone, even inside the area: hard stone (the Voltite drill's job), liquids, machines,
    /// crates, lights and anything built from planks, glass or metal.
    ///
    /// The host does the blast (a joined friend's right click is sent to it, BlockInteraction.RunRemote), so every player
    /// sees the same blocks go (the normal block sync) and the same flash (Blast.Show, sent as a mob event with id 0).
    ///
    /// The charge is crafted from gasoline on a machine casing (Items/Recipes.cs). The refinery makes the gasoline from oil the
    /// pump brings up (Machines/Industrial.cs), so the tier 2 pump and refinery feed tier 3.
    /// </summary>
    public static class ExplosiveCharge
    {
        /// <summary>The blocks a blast centred on 'centre' covers (radius in blocks, round: radius 1 is the centre and its 6 neighbours).</summary>
        public static void Cells(Vector3Int centre, int radius, List<Vector3Int> into)
        {
            into.Clear();
            radius = Mathf.Max(0, radius);
            int r2 = radius * radius;
            for (int dy = -radius; dy <= radius; dy++)
                for (int dz = -radius; dz <= radius; dz++)
                    for (int dx = -radius; dx <= radius; dx++)
                        if (dx * dx + dy * dy + dz * dz <= r2) into.Add(centre + new Vector3Int(dx, dy, dz));
        }

        /// <summary>Natural rock and earth the blast shatters (gives nothing).</summary>
        public static bool Shatters(BlockType t)
        {
            switch (t)
            {
                case BlockType.Stone: case BlockType.OilStone: case BlockType.SoftStone:
                case BlockType.Dirt: case BlockType.Grass: case BlockType.TilledSoil: case BlockType.Sand: case BlockType.Clay: case BlockType.Snow:
                case BlockType.Marble: case BlockType.Sandstone: case BlockType.Basalt:
                case BlockType.RoofSpike:
                    return true;
                default: return HalfBlocks.IsHalf(t) || BlockInfo.IsStonePebble(t);
            }
        }

        /// <summary>Does the blast take this block out (ore of any kind, Voltite included, or natural rock)?</summary>
        public static bool Takes(BlockType t) => BlockInfo.IsOre(t) || Shatters(t);

        static readonly List<Vector3Int> cells = new List<Vector3Int>(33);

        /// <summary>
        /// Host: blows the blast area around 'centre' (the Voltite block) out of the world. What comes out goes into 'drops'
        /// (Voltite clean, other ore as mined, rock nothing). Returns the number of blocks removed; 'removed' gets them if given.
        /// No effects: see Effects.
        /// </summary>
        public static int Detonate(VoxelWorld world, Vector3Int centre, List<ItemStack> drops, List<(Vector3Int at, BlockType was)> removed = null)
        {
            Cells(centre, Tier3Settings.BlastRadius, cells);
            int n = 0;
            world.BeginBatch();
            try
            {
                foreach (var p in cells)
                {
                    if (p.y <= 0 || p.y >= Chunk.H - 1) continue;           // never the bottom of the world
                    var t = world.GetBlock(p.x, p.y, p.z);
                    if (!Takes(t)) continue;
                    if (!world.SetBlock(p.x, p.y, p.z, BlockType.Air)) continue;
                    if (BlockInfo.IsOre(t)) Mining.Drops(t, p.x, p.y, p.z, drops);   // Voltite gives one Voltite (Items/Mining.cs)
                    removed?.Add((p, t));
                    n++;
                }
            }
            finally { world.EndBatch(); }
            return n;
        }

        /// <summary>The flash and the bang at the blast, here and on every friend's game near it.</summary>
        public static void Effects(Vector3Int centre, List<(Vector3Int at, BlockType was)> removed)
        {
            var at = centre + new Vector3(0.5f, 0.5f, 0.5f);
            Blast.Show(at);
            Sfx.TreeFall(at);   // the deep thud
            if (removed != null)
                for (int i = 0; i < removed.Count && i < 2; i++) Sfx.Break(removed[i].was, removed[i].at + new Vector3(0.5f, 0.5f, 0.5f));
            // Friends get the blocks through the normal block sync (their game plays the break sounds); the flash as a
            // mob event with id 0, which their game shows as Blast.Show (Net/NetClient.cs OnMobEvent).
            NetServer.Instance?.MobEvent(MobEv.Blast, 0, at, Vector3.zero);
        }
    }
}
