namespace Autonomia
{
    /// <summary>
    /// Seed-based terrain: the same seed always gives the same world. Only depends on block
    /// coordinates, so any chunk can be generated on its own at any time.
    ///
    /// The surface is three noise layers mixed together:
    /// - hilliness (very large scale) picks flat plains or rolling hills,
    /// - mountains (large scale) raise ridged ranges over a small part of the map,
    /// - rolling (medium scale) is the actual up-and-down of the ground.
    /// </summary>
    public sealed class WorldGenerator
    {
        const float BaseHeight = 44f;
        const int DirtDepth = 3;

        // Noise layer ids. Changing these changes every world, so only ever add new ones.
        const uint LayerRolling = 1, LayerHilliness = 2, LayerMountains = 3, LayerRidges = 4;

        public readonly int Seed;
        readonly uint rollingSeed, hillinessSeed, mountainSeed, ridgeSeed;

        public WorldGenerator(int seed)
        {
            Seed = seed;
            rollingSeed = Noise.SubSeed(seed, LayerRolling);
            hillinessSeed = Noise.SubSeed(seed, LayerHilliness);
            mountainSeed = Noise.SubSeed(seed, LayerMountains);
            ridgeSeed = Noise.SubSeed(seed, LayerRidges);
        }

        static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;

        /// <summary>0 below lo, 1 above hi, smooth in between.</summary>
        static float SmoothStep(float lo, float hi, float v)
        {
            float t = Clamp01((v - lo) / (hi - lo));
            return t * t * (3f - 2f * t);
        }

        /// <summary>0 = flat plains, 1 = full hills.</summary>
        public float Hilliness(int x, int z) => SmoothStep(-0.25f, 0.25f, Noise.Fbm(x / 320f, z / 320f, hillinessSeed, 2));

        /// <summary>0 = no mountains, 1 = in the middle of a mountain range.</summary>
        public float Mountains(int x, int z) => SmoothStep(0.12f, 0.38f, Noise.Fbm(x / 420f, z / 420f, mountainSeed, 2));

        /// <summary>y of the top (grass) block at this column.</summary>
        public int Height(int x, int z)
        {
            float rolling = Noise.Fbm(x / 110f, z / 110f, rollingSeed, 4);
            float hilly = Hilliness(x, z);
            float h = BaseHeight + rolling * (3f + 20f * hilly);

            float mountain = Mountains(x, z);
            if (mountain > 0f)
            {
                float ridge = 1f - System.Math.Abs(Noise.Fbm(x / 150f, z / 150f, ridgeSeed, 4)) * 1.6f;
                ridge = Clamp01(ridge);
                h += mountain * (10f + ridge * ridge * 42f);
            }

            int y = (int)System.Math.Round(h);
            return y < 4 ? 4 : y > WorldSettings.Height - 4 ? WorldSettings.Height - 4 : y;
        }

        public void Fill(Chunk c)
        {
            const int S = Chunk.S;
            int maxY = 0;
            for (int z = 0; z < S; z++)
            {
                for (int x = 0; x < S; x++)
                {
                    int h = Height(c.X * S + x, c.Z * S + z);
                    if (h > maxY) maxY = h;
                    for (int y = 0; y <= h; y++)
                    {
                        BlockType t = y == h ? BlockType.Grass : (y >= h - DirtDepth ? BlockType.Dirt : BlockType.Stone);
                        c.Blocks[Chunk.Index(x, y, z)] = (byte)t;
                    }
                }
            }
            c.MaxY = maxY;
        }
    }
}
