using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// One column of blocks. Blocks are stored in a flat byte array (one byte per block),
    /// indexed as (y * S + z) * S + x, so machines and pipes can later be added as extra layers
    /// on top of this same chunk grid.
    /// </summary>
    public sealed class Chunk
    {
        public const int S = WorldSettings.ChunkSize;
        public const int H = WorldSettings.Height;

        public readonly int X;
        public readonly int Z;
        public readonly byte[] Blocks = new byte[S * S * H];

        /// <summary>Highest y that contains a solid block (used to skip empty sky when meshing).</summary>
        public int MaxY;

        /// <summary>Lowest y with an open (air or water) block in this chunk, minus one. For information.</summary>
        public int MinY;

        /// <summary>
        /// Open[y] is true when the slice at height y has any air or water in it. The mesher skips
        /// slices where this slice, the ones above and below, and the same slice of the four
        /// neighbouring chunks are all closed: nothing can be seen there. Anything that digs a block
        /// (mining) must set Open[y] = true for that block's chunk, then rebuild the mesh.
        /// </summary>
        public readonly bool[] Open = new bool[H];

        /// <summary>Ground height (top solid block before caves) for this chunk's columns plus a
        /// one-column border: index (z + 1) * (S + 2) + (x + 1), x and z from -1 to S.</summary>
        public readonly short[] Ground = new short[(S + 2) * (S + 2)];

        /// <summary>Per column (x + z * S): where hard stone ends and where soft stone begins.</summary>
        public readonly short[] HardTop = new short[S * S];
        public readonly short[] SoftBottom = new short[S * S];

        public int GroundAt(int x, int z) => Ground[(z + 1) * (S + 2) + (x + 1)];

        /// <summary>Works out Open[] and MinY from the blocks. Call after generating or carving.</summary>
        public void UpdateOpenSlices()
        {
            MinY = H;
            for (int y = 0; y < H; y++)
            {
                bool open = false;
                int start = y * S * S, end = start + S * S;
                for (int i = start; i < end; i++)
                {
                    byte b = Blocks[i];
                    if (b == (byte)BlockType.Air || b == (byte)BlockType.Water) { open = true; break; }
                }
                Open[y] = open;
                if (open && MinY == H) MinY = y > 0 ? y - 1 : 0;
            }
        }

        public GameObject Object;
        /// <summary>The visible sides of its logs (from the last mesh), and their raised bark while the player is near (VoxelWorld.ShowBark).</summary>
        internal ChunkMesher.LogFace[] Logs;
        internal GameObject Bark;
        internal bool BarkOld;
        public bool HasMesh;

        public Chunk(int x, int z)
        {
            X = x;
            Z = z;
        }

        public static int Index(int x, int y, int z) => (y * S + z) * S + x;
    }
}
