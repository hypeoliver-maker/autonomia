using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The moon. It is the far corner of the same block grid, so digging, building, saving, machines and multiplayer work there without anything new.
    /// Nobody can walk there: players on Earth are kept out of the corner, players on the moon are kept in it, and only the rocket goes across (Rocket/).
    /// Dull grey dust over rock, low hills and craters, no water, caves or trees. Its ores are in DeepDark/MoonDanger.cs.
    /// </summary>
    public static class Moon
    {
        /// <summary>From here on (both x and z) the ground is the moon's.</summary>
        public const int Start = 8800;
        /// <summary>The part you can walk on: the view never reaches its edges.</summary>
        public const int WalkMin = 9100, WalkMax = 9780, Middle = (WalkMin + WalkMax) / 2;
        const int EarthMax = Start - 170;
        const int Level = 70, Dust = 3;

        public const float Gravity = 5f, EarthGravity = 28f;
        /// <summary>How far you can fall there unharmed.</summary>
        public const float SafeFall = 14f;

        public static bool Contains(Vector3 p) => p.x >= Start && p.z >= Start;
        public static bool Contains(int x, int z) => x >= Start && z >= Start;
        public static float GravityAt(Vector3 p) => Contains(p) ? Gravity : EarthGravity;

        /// <summary>y of the top block.</summary>
        public static int Height(int seed, int x, int z)
        {
            uint s = Noise.SubSeed(seed, 9101);
            float h = Level + 9f * Noise.Fbm(x / 130f, z / 130f, s, 3) + 1.6f * Noise.Fbm(x / 21f, z / 21f, s ^ 0x5bd1u, 2);
            h += Craters(s, x, z, 96, 40f, 0.75f) + Craters(s ^ 0x71u, x, z, 34, 13f, 0.7f) + Craters(s ^ 0xE3u, x, z, 13, 4.5f, 0.45f);
            return Mathf.Clamp(Mathf.RoundToInt(h), 20, 140);
        }

        /// <summary>Round bowls with a raised rim: at most one in each cell.</summary>
        static float Craters(uint s, int x, int z, int cell, float biggest, float chance)
        {
            float sum = 0f;
            int cx = x / cell, cz = z / cell;
            for (int a = -1; a <= 1; a++)
                for (int b = -1; b <= 1; b++)
                {
                    uint h = Noise.Mix(s ^ Noise.Mix((uint)((cx + a) * 92821 + (cz + b) * 68917)));
                    if ((h & 0xFF) / 256f >= chance) continue;
                    float r = biggest * (0.45f + 0.55f * ((h >> 8 & 0xFF) / 255f));
                    float mx = (cx + a + (h >> 16 & 0xFF) / 255f) * cell, mz = (cz + b + (h >> 24) / 255f) * cell;
                    float d = Mathf.Sqrt((x - mx) * (x - mx) + (z - mz) * (z - mz)) / r;
                    if (d < 1f) sum -= r * 0.24f * (1f - d * d) - r * 0.07f * d * d;
                    else if (d < 1.5f) sum += r * 0.07f * (1.5f - d) * 2f;
                }
            return sum;
        }

        public static void Fill(Chunk c, int seed)
        {
            const int S = Chunk.S, G = S + 2;
            int max = 0;
            for (int z = -1; z <= S; z++)
                for (int x = -1; x <= S; x++)
                {
                    int h = Height(seed, c.X * S + x, c.Z * S + z);
                    c.Ground[(z + 1) * G + x + 1] = (short)h;
                    if (x < 0 || z < 0 || x == S || z == S) continue;
                    c.HardTop[x + z * S] = 0; c.SoftBottom[x + z * S] = 0;
                    for (int y = 0; y <= h; y++) c.Blocks[Chunk.Index(x, y, z)] = (byte)(y > h - Dust ? BlockType.MoonDust : BlockType.MoonRock);
                    if (h > max) max = h;
                }
            c.MaxY = max;
            MoonOres.Stamp(c, seed);   // DeepDark/MoonDanger.cs
            c.UpdateOpenSlices();
        }

        /// <summary>Keeps a walking player on their own side: Earth or moon.</summary>
        public static Vector3 KeepIn(Vector3 p, bool onMoon)
        {
            if (onMoon) return new Vector3(Mathf.Clamp(p.x, WalkMin, WalkMax), p.y, Mathf.Clamp(p.z, WalkMin, WalkMax));
            if (p.x > EarthMax && p.z > EarthMax) { if (p.x - EarthMax < p.z - EarthMax) p.x = EarthMax; else p.z = EarthMax; }
            return p;
        }
    }
}
