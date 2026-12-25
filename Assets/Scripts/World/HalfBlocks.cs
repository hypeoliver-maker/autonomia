using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Half blocks: the lower half of grass, dirt and the three stones. You stand on one half a block up, walk up it without a jump, and two of them
    /// make a whole block again. The world puts some at steps in the ground (World/CaveDetails.cs).
    ///
    /// Everything that walks still thinks in whole cells, where a half block fills its cell; only the height it stands at comes from here.
    /// </summary>
    public static class HalfBlocks
    {
        /// <summary>How high a half block is, and so how high a step you walk up without jumping.</summary>
        public const float Height = 0.5f;

        public static bool IsHalf(BlockType b) => b >= BlockType.GrassHalf && b <= BlockType.HardStoneHalf || b == BlockType.FortHalf || b == BlockType.DwarfHalf;

        /// <summary>The whole block a half was cut from. Anything else is returned as it is.</summary>
        public static BlockType FullOf(BlockType b)
        {
            switch (b)
            {
                case BlockType.GrassHalf: return BlockType.Grass;
                case BlockType.DirtHalf: return BlockType.Dirt;
                case BlockType.SoftStoneHalf: return BlockType.SoftStone;
                case BlockType.StoneHalf: return BlockType.Stone;
                case BlockType.HardStoneHalf: return BlockType.HardStone;
                case BlockType.FortHalf: return BlockType.FortStone;      // the steps of the fortress and the kingdom (Kingdom/)
                case BlockType.DwarfHalf: return BlockType.DwarfStone;
                default: return b;
            }
        }

        /// <summary>The half of this block, or Air if it has none.</summary>
        public static BlockType HalfOf(BlockType b)
        {
            switch (b)
            {
                case BlockType.Grass: return BlockType.GrassHalf;
                case BlockType.Dirt: return BlockType.DirtHalf;
                case BlockType.SoftStone: return BlockType.SoftStoneHalf;
                case BlockType.Stone: return BlockType.StoneHalf;
                case BlockType.HardStone: return BlockType.HardStoneHalf;
                default: return BlockType.Air;
            }
        }

        /// <summary>How much of its cell this solid block fills, from the bottom up.</summary>
        public static float Fill(BlockType b) => IsHalf(b) ? Height : 1f;

        /// <summary>Is the block in cell 'y' solid at this height or anywhere above it (inside the cell)? The test for a body whose feet are at 'feet'.</summary>
        public static bool Blocks(BlockType b, int y, float feet) => BlockInfo.IsSolid(b) && (!IsHalf(b) || feet < y + Height);

        /// <summary>Is this very point inside something solid?</summary>
        public static bool SolidAt(VoxelWorld world, Vector3 p)
        {
            int y = Mathf.FloorToInt(p.y);
            return world.TryGetBlock(Mathf.FloorToInt(p.x), y, Mathf.FloorToInt(p.z), out var b) && Blocks(b, y, p.y);
        }

        /// <summary>
        /// How far up from the bottom of cell (x, y, z) somebody who stands in it really stands. Path finding calls the cell above a half block the
        /// floor (a half block fills its cell), so the feet belong half a block lower: 0 on whole ground, -0.5 on a half block.
        /// </summary>
        public static float Sink(VoxelWorld world, int x, int y, int z) =>
            world.TryGetBlock(x, y - 1, z, out var under) && IsHalf(under) ? Height - 1f : 0f;
    }
}
