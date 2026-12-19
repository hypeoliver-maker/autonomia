namespace Autonomia
{
    /// <summary>
    /// Plains plants (World/BiomeDecor.cs): tall grass as a tuft of thin blades, a flower as a stem with a head.
    /// Not solid, they never hide their neighbours. Where each blade stands depends only on the block position.
    /// </summary>
    public static partial class ChunkMesher
    {
        static void AddPlant(BlockType type, int x, int y, int z, float tileW, float pad)
        {
            uint h = Noise.Mix((uint)(x * 73856093) ^ (uint)(y * 19349663) ^ (uint)(z * 83492791) ^ 0x5bd1e995u);
            float R(int shift) => ((h >> shift) & 0xF) / 15f;
            int grass = BlockInfo.Tile(BlockType.TallGrass, 0);
            if (type == BlockType.Flower)
            {
                float sx = 0.4f + 0.2f * R(0), sz = 0.4f + 0.2f * R(4), top = 0.42f + 0.18f * R(8);
                WoodBox(grass, x, y, z, sx - 0.035f, 0f, sz - 0.035f, sx + 0.035f, top, sz + 0.035f, tileW, pad);
                WoodBox(grass, x, y, z, sx + 0.03f, top * 0.4f, sz - 0.03f, sx + 0.16f, top * 0.4f + 0.05f, sz + 0.06f, tileW, pad);   // a leaf
                int head = BlockInfo.Tile(BlockType.Flower, 0);
                WoodBox(head, x, y, z, sx - 0.13f, top, sz - 0.13f, sx + 0.13f, top + 0.12f, sz + 0.13f, tileW, pad);
                return;
            }
            // Tall grass: 6 blades of different heights, leaning a little.
            for (int i = 0; i < 6; i++)
            {
                uint b = Noise.Mix(h + (uint)i * 0x9E3779B9u);
                float bx = 0.12f + 0.76f * ((b & 0xFF) / 255f), bz = 0.12f + 0.76f * (((b >> 8) & 0xFF) / 255f);
                float tall = 0.45f + 0.45f * (((b >> 16) & 0xFF) / 255f), w = 0.035f + 0.02f * (((b >> 24) & 0x7) / 7f);
                WoodBox(grass, x, y, z, bx - w, 0f, bz - w, bx + w, tall * 0.55f, bz + w, tileW, pad, 2);
                float lean = (((b >> 27) & 1) == 0 ? 1f : -1f) * 0.05f;
                WoodBox(grass, x, y, z, bx - w * 0.7f + lean, tall * 0.55f, bz - w * 0.7f, bx + w * 0.7f + lean, tall, bz + w * 0.7f, tileW, pad, 2);
            }
        }
    }
}
