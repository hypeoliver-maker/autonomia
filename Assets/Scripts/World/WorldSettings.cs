namespace Autonomia
{
    /// <summary>Fixed world dimensions and streaming settings.</summary>
    public static class WorldSettings
    {
        /// <summary>The world is a fixed square of this many blocks per side.</summary>
        public const int SizeBlocks = 10000;

        /// <summary>Blocks per chunk side. 10000 / 20 = 500 chunks per side, so the world is exactly 10000 blocks.</summary>
        public const int ChunkSize = 20;

        public const int ChunksPerSide = SizeBlocks / ChunkSize;

        /// <summary>
        /// Block rows from the bottom of the world (y = 0) to the sky. The surface sits around y = 546,
        /// so there are about 500 blocks of stone below it (soft, regular and hard stone layers) and
        /// room for mountains above.
        /// </summary>
        public const int Height = 640;

        /// <summary>How many chunks around the player are meshed and visible.</summary>
        public static int RenderDistanceChunks => GameSettings.ViewChunks;
    }
}
