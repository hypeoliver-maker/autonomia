namespace Autonomia
{
    /// <summary>
    /// Things to gather on the surface, placed when a chunk is made (after the trees and pebbles):
    ///  - Berry bushes in small patches (about 5 to 9 bushes close together) on open plains with few trees,
    ///    with nothing in between: about one patch per 75 x 75 blocks of plains. Right click one for berries; it
    ///    grows them back after a game day. Breaking it destroys it for good.
    ///  - Sticks lying on the ground: rare, a few more in forests. With the flint and the sticks that fall
    ///    out of leaves they are how you make your first axe (logs cannot be broken by hand).
    /// Like the trees, where something lies depends only on the seed and the block position.
    /// </summary>
    public static class Forage
    {
        const int S = Chunk.S;
        const uint LayerForage = 110, LayerPatches = 111;

        // Berry patches: at most one per PatchCell x PatchCell square, PatchRadius blocks across around its centre.
        const int PatchCell = 48, PatchRadius = 4;
        const float PatchChance = 0.4f, BushInPatch = 0.16f;
        // Sticks: chance per grass column, out of 10000.
        const float StickPlains = 3f, StickForest = 22f;

        public static void Stamp(Chunk c, WorldGenerator g)
        {
            uint seed = Noise.SubSeed(g.Seed, LayerForage), patchSeed = Noise.SubSeed(g.Seed, LayerPatches);
            for (int z = 0; z < S; z++)
            {
                for (int x = 0; x < S; x++)
                {
                    int h = c.GroundAt(x, z);
                    if (h < 0 || h + 1 >= Chunk.H) continue;
                    if ((BlockType)c.Blocks[Chunk.Index(x, h, z)] != BlockType.Grass) continue;
                    if (c.Blocks[Chunk.Index(x, h + 1, z)] != (byte)BlockType.Air) continue;
                    if (h > WorldGenerator.WaterLevel + 30) continue;   // not on rocky high ground
                    int wx = c.X * S + x, wz = c.Z * S + z;
                    uint r = Noise.Mix(seed ^ Noise.Mix((uint)wx * 0x9e3779b1u ^ (uint)wz * 0x85ebca77u));
                    float roll = r % 10000u;

                    float forest = TreePlacer.Forestness(wx, wz);
                    float bush = InBerryPatch(g, patchSeed, wx, wz) ? BushInPatch * 10000f : 0f;
                    float stick = StickPlains + (StickForest - StickPlains) * forest;

                    BlockType put = BlockType.Air;
                    if (roll < bush) put = BlockType.BerryBush;
                    else if (roll < bush + stick) put = BlockType.LooseStick;
                    if (put == BlockType.Air) continue;
                    c.Blocks[Chunk.Index(x, h + 1, z)] = (byte)put;
                    if (h + 1 > c.MaxY) c.MaxY = h + 1;
                }
            }
        }

        /// <summary>Is (x, z) inside a berry patch? A patch's centre must be on open plains, away from mountains.</summary>
        static bool InBerryPatch(WorldGenerator g, uint patchSeed, int x, int z)
        {
            int cx = x >= 0 ? x / PatchCell : (x + 1) / PatchCell - 1, cz = z >= 0 ? z / PatchCell : (z + 1) / PatchCell - 1;
            uint h = Noise.Mix(patchSeed ^ Noise.Mix((uint)cx * 0x27d4eb2du ^ (uint)cz * 0x165667b1u));
            if ((h & 0xFFFF) / 65536f >= PatchChance) return false;
            int span = PatchCell - 2 * (PatchRadius + 1);
            int mx = cx * PatchCell + PatchRadius + 1 + (int)((h >> 16) % (uint)span);
            int mz = cz * PatchCell + PatchRadius + 1 + (int)((h >> 24) % (uint)span);
            int dx = x - mx, dz = z - mz;
            if (dx * dx + dz * dz > PatchRadius * PatchRadius) return false;
            return TreePlacer.Forestness(mx, mz) < 0.3f && Smooth(g.Mountains(mx, mz)) < 0.5f;
        }

        static float Smooth(float mountain)
        {
            float t = mountain <= 0.05f ? 0f : mountain >= 0.25f ? 1f : (mountain - 0.05f) / 0.2f;
            return t * t * (3f - 2f * t);
        }
    }
}
