namespace Autonomia
{
    /// <summary>
    /// The crops growing wild: small patches of ripe plants, each crop in its own biome (onions in the mountains, wheat on the
    /// plains...). At most one patch per PatchCell square, so you have to look around for them. Placed at the end of
    /// WorldGenerator.Fill; like the rest of the world it depends only on the seed and the position, so a patch across a chunk
    /// border comes out the same from both sides. All numbers in Farming/FarmSettings.cs.
    /// </summary>
    public static class WildCrops
    {
        const int S = Chunk.S;
        const uint Layer = 431;

        static uint Hash(uint seed, int x, int z) =>
            Noise.Mix(seed ^ Noise.Mix(unchecked((uint)x * 0x8da6b343u) ^ Noise.Mix(unchecked((uint)z * 0xd8163841u + 3u))));

        static float Unit(uint h) => (h & 0xFFFFFF) / 16777216f;

        /// <summary>The crop of a biome, or -1.</summary>
        public static int CropOf(Biome biome) => System.Array.IndexOf(FarmSettings.WildBiome, biome);

        /// <summary>The patch of a PatchCell square: its middle and its crop. False if the square has none.</summary>
        public static bool Patch(WorldGenerator g, int cellX, int cellZ, out int x, out int z, out CropKind kind, out uint hash)
        {
            const int cell = FarmSettings.PatchCell, margin = FarmSettings.PatchRadius;
            hash = Hash(Noise.SubSeed(g.Seed, Layer), cellX, cellZ);
            // The middle stays far enough from the edge of the square, so patches never run into each other.
            x = cellX * cell + margin + (int)(Noise.Mix(hash + 1u) % (cell - 2 * margin));
            z = cellZ * cell + margin + (int)(Noise.Mix(hash + 2u) % (cell - 2 * margin));
            kind = CropKind.Wheat;
            if (x < 0 || z < 0 || x >= WorldSettings.SizeBlocks || z >= WorldSettings.SizeBlocks) return false;
            int crop = CropOf(g.Biomes.At(x, z));
            if (crop < 0 || Unit(hash) >= FarmSettings.PatchChance[crop]) return false;
            kind = (CropKind)crop;
            return true;
        }

        public static void Stamp(Chunk c, WorldGenerator g, WorldGenerator.Column[] cols, int G)
        {
            const int cell = FarmSettings.PatchCell, r = FarmSettings.PatchRadius;
            int x0 = c.X * S, z0 = c.Z * S;
            for (int cz = z0 / cell; cz <= (z0 + S - 1) / cell; cz++)
                for (int cx = x0 / cell; cx <= (x0 + S - 1) / cell; cx++)
                {
                    if (!Patch(g, cx, cz, out int px, out int pz, out var kind, out uint hash)) continue;
                    if (px + r < x0 || px - r >= x0 + S || pz + r < z0 || pz - r >= z0 + S) continue;
                    int plants = FarmSettings.PatchMin + (int)(Noise.Mix(hash + 3u) % (uint)(FarmSettings.PatchMax - FarmSettings.PatchMin + 1));
                    for (int i = 0; i < plants; i++)
                    {
                        uint h = Noise.Mix(hash + 0x9E3779B9u * (uint)(i + 1));
                        int x = px + (int)(h % (2u * r + 1u)) - r - x0, z = pz + (int)((h >> 12) % (2u * r + 1u)) - r - z0;
                        if (x < 0 || z < 0 || x >= S || z >= S) continue;
                        var col = cols[(z + 1) * G + (x + 1)];
                        int y = col.Ground + 1;
                        if (col.Biome != FarmSettings.WildBiome[(int)kind] || col.Water >= 0 || y < 1 || y >= Chunk.H - 1) continue;
                        if (c.Blocks[Chunk.Index(x, y - 1, z)] != (byte)BlockType.Grass) continue;
                        if (!Crops.Clearable((BlockType)c.Blocks[Chunk.Index(x, y, z)])) continue;
                        c.Blocks[Chunk.Index(x, y, z)] = (byte)Crops.Block(kind, Crops.Stages);
                        if (y > c.MaxY) c.MaxY = y;
                    }
                }
        }
    }
}
