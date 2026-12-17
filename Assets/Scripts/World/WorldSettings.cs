namespace Autonomia
{
    /// <summary>Fixed world dimensions and streaming settings.</summary>
    public static class WorldSettings
    {
        /// <summary>The world is a fixed square of this many blocks per side.</summary>
        public const int SizeBlocks = 1000;

        /// <summary>Blocks per chunk side. 1000 / 20 = 50 chunks per side, so the world is exactly 1000 blocks.</summary>
        public const int ChunkSize = 20;

        public const int ChunksPerSide = SizeBlocks / ChunkSize;

        /// <summary>Block rows from bedrock-level (y = 0) to the sky. The README later asks for ~500 deep; raise this when layers arrive.</summary>
        public const int Height = 128;

        /// <summary>How many chunks around the player are meshed and visible.</summary>
        public const int RenderDistanceChunks = 8;
    }
}
