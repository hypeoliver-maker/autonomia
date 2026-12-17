using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Seed-based terrain: the same seed always gives the same world. Only depends on block
    /// coordinates, so any chunk can be generated on its own at any time.
    /// </summary>
    public sealed class WorldGenerator
    {
        const int Octaves = 4;
        const float BaseHeight = 44f;
        const float HeightRange = 60f;   // total spread of the noise; hills reach roughly +-15 blocks
        const float BaseFrequency = 1f / 90f;
        const int DirtDepth = 3;

        public readonly int Seed;
        readonly float[] offX = new float[Octaves];
        readonly float[] offZ = new float[Octaves];

        public WorldGenerator(int seed)
        {
            Seed = seed;
            var rng = new System.Random(seed);
            for (int i = 0; i < Octaves; i++)
            {
                offX[i] = (float)(rng.NextDouble() * 10000.0);
                offZ[i] = (float)(rng.NextDouble() * 10000.0);
            }
        }

        /// <summary>y of the top (grass) block at this column.</summary>
        public int Height(int x, int z)
        {
            float amp = 1f, freq = BaseFrequency, sum = 0f, total = 0f;
            for (int o = 0; o < Octaves; o++)
            {
                sum += amp * Mathf.PerlinNoise(x * freq + offX[o], z * freq + offZ[o]);
                total += amp;
                amp *= 0.5f;
                freq *= 2f;
            }
            float n = sum / total; // roughly 0..1, centred on 0.5
            int h = Mathf.RoundToInt(BaseHeight + (n - 0.5f) * HeightRange);
            return Mathf.Clamp(h, 4, WorldSettings.Height - 4);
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
