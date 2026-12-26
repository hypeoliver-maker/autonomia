using UnityEngine;

namespace Autonomia
{
    /// <summary>Ground queries on the voxel world, for things that walk or grow on it (chickens, grass).</summary>
    public static class NatureGround
    {
        public static bool IsFoliage(BlockType t) =>
            t == BlockType.Leaves || t == BlockType.LeavesLight || t == BlockType.PineNeedles || t == BlockType.RubberLeaves;

        /// <summary>
        /// Looks straight down from 'fromY' (at most 'depth' blocks) for something to stand on.
        /// Leaves do not count (a chicken walks under the canopy), water does not count (returns false).
        /// On success groundY is the y of the top face of the block, which is where feet go.
        /// </summary>
        public static bool TryGround(VoxelWorld world, float x, float z, float fromY, int depth, out float groundY)
        {
            groundY = 0f;
            int bx = Mathf.FloorToInt(x), bz = Mathf.FloorToInt(z);
            int y0 = Mathf.Min(Mathf.FloorToInt(fromY), WorldSettings.Height - 1);
            int y1 = Mathf.Max(0, y0 - depth);
            for (int y = y0; y >= y1; y--)
            {
                var b = world.GetBlock(bx, y, bz);
                if (b == BlockType.Water) return false;
                if (BlockInfo.IsSolid(b) && !IsFoliage(b)) { groundY = y + HalfBlocks.Fill(b); return true; }
            }
            return false;
        }

        /// <summary>A fence, or a closed gate or door: low enough to step on, but animals must not, or no pen would hold them.</summary>
        public static bool IsFence(VoxelWorld world, int x, int y, int z)
        {
            var b = world.GetBlock(x, y, z);
            if (b == BlockType.HomeShape && Home.DefAt(new Vector3Int(x, y, z)) is HomeDef piece)
                return piece.Shape == HomeShape.Fence || piece.Shape == HomeShape.Gate || piece.Shape == HomeShape.Wall || piece.Shape == HomeShape.Door || piece.Shape == HomeShape.Screen || piece.Shape == HomeShape.Window;
            return BlockInfo.IsWoodPiece(b) && !BlockInfo.IsOpenWoodPiece(b);
        }

        /// <summary>
        /// The top surface of a column, found from the top of the chunk down, ignoring tree leaves.
        /// Returns false if the column is water, or the ground is covered by a log or other block.
        /// 'surface' is the block you would stand on; y is where feet go (top of that block).
        /// </summary>
        public static bool TopSurface(VoxelWorld world, int x, int z, out BlockType surface, out int y)
        {
            surface = BlockType.Air;
            y = 0;
            if (x < 0 || z < 0 || x >= WorldSettings.SizeBlocks || z >= WorldSettings.SizeBlocks) return false;
            var chunk = world.GetChunk(x / Chunk.S, z / Chunk.S);
            int lx = x % Chunk.S, lz = z % Chunk.S;
            for (int by = Mathf.Min(chunk.MaxY + 1, Chunk.H - 1); by >= 0; by--)
            {
                var b = (BlockType)chunk.Blocks[Chunk.Index(lx, by, lz)];
                if (b == BlockType.Air || IsFoliage(b)) continue;
                if (b == BlockType.Water) return false;
                // The first solid block from the top. It must have free air above it (not a log).
                if (by + 1 < Chunk.H)
                {
                    var above = (BlockType)chunk.Blocks[Chunk.Index(lx, by + 1, lz)];
                    if (above != BlockType.Air && !IsFoliage(above)) return false;
                }
                if (b == BlockType.Log || b == BlockType.PineLog) return false;
                surface = b;
                y = by + 1;   // of the cell above it: a half block's own top is half a block lower
                return true;
            }
            return false;
        }
    }
}
