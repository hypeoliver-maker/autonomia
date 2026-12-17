namespace Autonomia
{
    /// <summary>
    /// Our own seeded 2D gradient noise. It uses only integer hashing and plain float maths (no
    /// UnityEngine calls), so a seed gives the same world on every machine and every Unity version.
    /// Saved worlds depend on this: do not change the hash or the maths without a save-format bump.
    /// </summary>
    public static class Noise
    {
        /// <summary>Scrambles a seed so nearby seeds (5, 6, -5) give unrelated streams. Every bit of the input matters.</summary>
        public static uint Mix(uint x)
        {
            unchecked
            {
                x ^= x >> 16; x *= 0x7feb352du;
                x ^= x >> 15; x *= 0x846ca68bu;
                x ^= x >> 16;
                return x;
            }
        }

        /// <summary>Derives an independent sub-seed for one noise layer of a world.</summary>
        public static uint SubSeed(int worldSeed, uint layer) => Mix(unchecked((uint)worldSeed ^ Mix(layer * 0x9E3779B9u + 1u)));

        static uint Hash(int x, int y, uint seed)
        {
            unchecked
            {
                uint h = seed ^ ((uint)x * 0x27d4eb2du);
                h = Mix(h ^ ((uint)y * 0x165667b1u));
                return h;
            }
        }

        static float Fade(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);

        static float Grad(uint h, float x, float y)
        {
            switch (h & 7u)
            {
                case 0: return x + y;
                case 1: return -x + y;
                case 2: return x - y;
                case 3: return -x - y;
                case 4: return x;
                case 5: return -x;
                case 6: return y;
                default: return -y;
            }
        }

        static int Floor(float v)
        {
            int i = (int)v;
            return v < i ? i - 1 : i;
        }

        /// <summary>Perlin-style gradient noise, roughly -1..1, 0 at every whole-number point.</summary>
        public static float Gradient(float x, float y, uint seed)
        {
            int x0 = Floor(x), y0 = Floor(y);
            float fx = x - x0, fy = y - y0;
            float u = Fade(fx), v = Fade(fy);
            float n00 = Grad(Hash(x0, y0, seed), fx, fy);
            float n10 = Grad(Hash(x0 + 1, y0, seed), fx - 1f, fy);
            float n01 = Grad(Hash(x0, y0 + 1, seed), fx, fy - 1f);
            float n11 = Grad(Hash(x0 + 1, y0 + 1, seed), fx - 1f, fy - 1f);
            float a = n00 + u * (n10 - n00);
            float b = n01 + u * (n11 - n01);
            return a + v * (b - a);
        }

        /// <summary>
        /// Fractal noise: several octaves, each twice the detail and half the strength. Result is
        /// roughly -1..1 (usually within +-0.6). Each octave gets its own seed and a small shift so
        /// their grids never line up, which would leave flat spots on a regular pattern.
        /// </summary>
        public static float Fbm(float x, float y, uint seed, int octaves)
        {
            float amp = 1f, sum = 0f, total = 0f;
            for (int o = 0; o < octaves; o++)
            {
                uint s = Mix(seed + (uint)o * 0x632BE5ABu);
                float sx = (s & 0xFFFF) / 65536f * 64f;
                float sy = (s >> 16) / 65536f * 64f;
                sum += amp * Gradient(x + sx, y + sy, s);
                total += amp;
                amp *= 0.5f;
                x *= 2f;
                y *= 2f;
            }
            return sum / total;
        }

        // ---- 3D (caves) -------------------------------------------------------------------

        static uint Hash3(int x, int y, int z, uint seed)
        {
            unchecked
            {
                uint h = seed ^ ((uint)x * 0x27d4eb2du);
                h = Mix(h ^ ((uint)y * 0x165667b1u));
                h = Mix(h ^ ((uint)z * 0x9E3779B1u));
                return h;
            }
        }

        static float Grad3(uint h, float x, float y, float z)
        {
            switch (h % 12u)
            {
                case 0: return x + y;
                case 1: return -x + y;
                case 2: return x - y;
                case 3: return -x - y;
                case 4: return x + z;
                case 5: return -x + z;
                case 6: return x - z;
                case 7: return -x - z;
                case 8: return y + z;
                case 9: return -y + z;
                case 10: return y - z;
                default: return -y - z;
            }
        }

        /// <summary>3D Perlin-style gradient noise, roughly -1..1.</summary>
        public static float Gradient3(float x, float y, float z, uint seed)
        {
            int x0 = Floor(x), y0 = Floor(y), z0 = Floor(z);
            float fx = x - x0, fy = y - y0, fz = z - z0;
            float u = Fade(fx), v = Fade(fy), w = Fade(fz);
            float n000 = Grad3(Hash3(x0, y0, z0, seed), fx, fy, fz);
            float n100 = Grad3(Hash3(x0 + 1, y0, z0, seed), fx - 1f, fy, fz);
            float n010 = Grad3(Hash3(x0, y0 + 1, z0, seed), fx, fy - 1f, fz);
            float n110 = Grad3(Hash3(x0 + 1, y0 + 1, z0, seed), fx - 1f, fy - 1f, fz);
            float n001 = Grad3(Hash3(x0, y0, z0 + 1, seed), fx, fy, fz - 1f);
            float n101 = Grad3(Hash3(x0 + 1, y0, z0 + 1, seed), fx - 1f, fy, fz - 1f);
            float n011 = Grad3(Hash3(x0, y0 + 1, z0 + 1, seed), fx, fy - 1f, fz - 1f);
            float n111 = Grad3(Hash3(x0 + 1, y0 + 1, z0 + 1, seed), fx - 1f, fy - 1f, fz - 1f);
            float a0 = n000 + u * (n100 - n000), a1 = n010 + u * (n110 - n010);
            float b0 = n001 + u * (n101 - n001), b1 = n011 + u * (n111 - n011);
            float a = a0 + v * (a1 - a0), b = b0 + v * (b1 - b0);
            return a + w * (b - a);
        }

        /// <summary>3D fractal noise, roughly -1..1. Same idea as Fbm.</summary>
        public static float Fbm3(float x, float y, float z, uint seed, int octaves)
        {
            float amp = 1f, sum = 0f, total = 0f;
            for (int o = 0; o < octaves; o++)
            {
                uint s = Mix(seed + (uint)o * 0x632BE5ABu);
                float sx = (s & 0x3FF) / 1024f * 64f;
                float sy = ((s >> 10) & 0x3FF) / 1024f * 64f;
                float sz = (s >> 20) / 4096f * 64f;
                sum += amp * Gradient3(x + sx, y + sy, z + sz, s);
                total += amp;
                amp *= 0.5f;
                x *= 2f;
                y *= 2f;
                z *= 2f;
            }
            return sum / total;
        }
    }
}
