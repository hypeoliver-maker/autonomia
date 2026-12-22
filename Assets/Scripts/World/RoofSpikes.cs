using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The stone spikes that hang from the roof of the tier 2 caves. A spike is a column of RoofSpike blocks: thick where it meets the roof and
    /// thinner block by block down to its tip, so its shape comes from how many blocks hang above and below each one. Nothing walks into it and it
    /// never falls or hurts anybody. Break one block and everything below it comes off with it, as items; take away the roof and the same happens.
    /// </summary>
    public static class RoofSpikes
    {
        /// <summary>The longest a spike can be, also when you build one yourself.</summary>
        public const int Longest = 24;

        /// <summary>What a spike can hang from: anything solid, or more spike.</summary>
        static bool Holds(BlockType b) => b == BlockType.RoofSpike || BlockInfo.IsSolid(b);

        /// <summary>Would a spike block hold in this cell?</summary>
        public static bool HoldsAt(VoxelWorld world, Vector3Int cell)
        {
            if (cell.y + 1 >= Chunk.H || !Holds(world.GetBlock(cell.x, cell.y + 1, cell.z))) return false;
            Column(world, cell, out int above, out _);
            return above + 1 < Longest;
        }

        /// <summary>How many spike blocks hang above this cell, and how long the whole spike is.</summary>
        public static void Column(VoxelWorld world, Vector3Int cell, out int above, out int length)
        {
            above = 0;
            while (above < Longest && world.GetBlock(cell.x, cell.y + above + 1, cell.z) == BlockType.RoofSpike) above++;
            int below = 0;
            while (below < Longest && world.GetBlock(cell.x, cell.y - below - 1, cell.z) == BlockType.RoofSpike) below++;
            length = above + 1 + below;
        }

        // ---- the shape (the mesher draws it, aiming and the outline follow it) ----

        public static uint Hash(int wx, int wz) => Noise.Mix(unchecked((uint)wx * 0x8da6b343u ^ (uint)wz * 0xd8163841u ^ 0x3c6ef372u));

        /// <summary>How thick the spike is 'down' blocks below the roof (half its width).</summary>
        public static float Radius(uint hash, int length, float down)
        {
            float end = length - 0.12f - 0.3f * ((hash >> 4 & 0xF) / 15f);      // the tip ends somewhere in the last block
            if (down >= end) return 0f;
            float root = Mathf.Min(0.80f, 0.22f + 0.055f * length) * (0.85f + 0.3f * ((hash & 0xF) / 15f));
            float left = 1f - down / end;
            float flare = down < 1f ? 0.10f * (1f - down) * (1f - down) : 0f;   // it spreads out against the roof
            return root * (0.55f * left + 0.45f * left * left) + 0.025f + flare;
        }

        /// <summary>Where the middle of the spike is in its cell, 'down' blocks below the roof: never quite straight.</summary>
        public static Vector2 Axis(uint hash, float down)
        {
            float a = (hash >> 8 & 0xFF) / 255f * Mathf.PI * 2f, lean = 0.012f * (hash >> 16 & 0x7) / 7f * down;
            float sway = 0.05f * Mathf.Sin(down * 0.9f + (hash >> 19 & 0xF));
            return new Vector2(Mathf.Clamp(0.5f + 0.12f * Mathf.Cos(a * 3f) + lean * Mathf.Cos(a) + sway, 0.3f, 0.7f),
                               Mathf.Clamp(0.5f + 0.12f * Mathf.Sin(a * 2f) + lean * Mathf.Sin(a) - sway, 0.3f, 0.7f));
        }

        /// <summary>Half the width of the box round this block of the spike, for aiming at it.</summary>
        public static float Reach(VoxelWorld world, Vector3Int cell)
        {
            if (world == null) return 0.3f;
            Column(world, cell, out int above, out int length);
            uint h = Hash(cell.x, cell.z);
            if (length == 1) return 0.4f;                 // a little group of short ones
            var mid = Axis(h, above + 0.5f);
            return Mathf.Clamp(Radius(h, length, above) + Mathf.Max(Mathf.Abs(mid.x - 0.5f), Mathf.Abs(mid.y - 0.5f)), 0.16f, 0.5f);
        }

        // ---- coming off ----

        /// <summary>
        /// VoxelWorld.SetBlock: whatever took the block above a spike away (a pickaxe, a drill, a blast), the spike comes off and lies there as items.
        /// The host decides; a joined game gets every block from it.
        /// </summary>
        public static void OnBlockChanged(VoxelWorld world, int x, int y, int z, BlockType before, BlockType after)
        {
            if (y < 1 || Net.IsClient || !Holds(before) || Holds(after) || world.GetBlock(x, y - 1, z) != BlockType.RoofSpike) return;
            int n = 0;
            world.BeginBatch();
            try
            {
                // The lowest first, so no piece is ever left hanging and this never calls itself for the next one.
                while (n < Longest * 2 && y - n - 1 > 0 && world.GetBlock(x, y - n - 1, z) == BlockType.RoofSpike) n++;
                for (int k = n; k >= 1; k--) world.SetBlock(x, y - k, z, BlockType.Air);
            }
            finally { world.EndBatch(); }
            if (n == 0 || !Application.isPlaying) return;
            var pieces = new List<ItemStack> { ItemStack.Of(BlockType.RoofSpike, n) };
            DroppedItems.SpawnAll(pieces, new Vector3(x + 0.5f, y - 0.5f, z + 0.5f));
        }
    }
}
