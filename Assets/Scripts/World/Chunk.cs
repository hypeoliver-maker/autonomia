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

        public GameObject Object;
        public bool HasMesh;

        public Chunk(int x, int z)
        {
            X = x;
            Z = z;
        }

        public static int Index(int x, int y, int z) => (y * S + z) * S + x;
    }
}
