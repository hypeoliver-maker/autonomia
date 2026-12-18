namespace Autonomia
{
    /// <summary>
    /// Things to gather on the surface, placed when a chunk is made (after the trees and pebbles):
    ///  - Berry bushes, mostly on open plains where there are few trees. Right click one for berries; it
    ///    grows them back after a game day. Breaking it destroys it for good.
    ///  - Sticks lying on the ground: rare, a few more in forests. With the flint and the sticks that fall
    ///    out of leaves they are how you make your first axe (logs cannot be broken by hand).
    /// Like the trees, where something lies depends only on the seed and the block position.
    /// </summary>
    public static class Forage
    {
        const int S = Chunk.S;
        const uint LayerForage = 110, LayerPatches = 111;

        // Chances per grass column, out of 10000.
        const float BushPlains = 22f;     // about 22 bushes on a 100 x 100 patch of plains (in clumps)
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
                    float open = (1f - forest) * (1f - forest);
                    // Bushes grow in loose clumps: a patch noise makes some stretches of plains richer than others.
                    float patch = Noise.Fbm(wx / 40f, wz / 40f, patchSeed, 2);
                    float bush = BushPlains * open * (patch > 0.05f ? 2.4f : 0.35f) * (1f - Smooth(g.Mountains(wx, wz)));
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

        static float Smooth(float mountain)
        {
            float t = mountain <= 0.05f ? 0f : mountain >= 0.25f ? 1f : (mountain - 0.05f) / 0.2f;
            return t * t * (3f - 2f * t);
        }
    }
}
