using UnityEngine;

namespace Autonomia
{
    /// <summary>The materials figures are painted with: skin, hair, cloth, leather, metal. Every texel is worked out here, no pictures are loaded.</summary>
    public static class FigurePaint
    {
        public static Color Rgb(int v) => new Color((v >> 16 & 255) / 255f, (v >> 8 & 255) / 255f, (v & 255) / 255f);
        public static readonly Color Hole = new Color(0f, 0f, 0f, 0f);

        public static Color Lit(Color c, float k) => new Color(Mathf.Clamp01(c.r * k), Mathf.Clamp01(c.g * k), Mathf.Clamp01(c.b * k), 1f);
        public static Color Mix(Color a, Color b, float k) { var c = Color.Lerp(a, b, k); c.a = 1f; return c; }

        public static float Hash(int x, int y, int z)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + z * 1274126177;
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0xffff) / 65535f;
            }
        }
        static float Hash(Vector3 p, int salt) => Hash(Mathf.FloorToInt(p.x * 1.01f) + salt, Mathf.FloorToInt(p.y * 1.01f), Mathf.FloorToInt(p.z * 1.01f) - salt);

        /// <summary>Soft noise, 0..1.</summary>
        public static float Noise(float x, float y, float z)
        {
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y), iz = Mathf.FloorToInt(z);
            float fx = Smooth(x - ix), fy = Smooth(y - iy), fz = Smooth(z - iz);
            float Plane(int k) => Mathf.Lerp(Mathf.Lerp(Hash(ix, iy, k), Hash(ix + 1, iy, k), fx), Mathf.Lerp(Hash(ix, iy + 1, k), Hash(ix + 1, iy + 1, k), fx), fy);
            return Mathf.Lerp(Plane(iz), Plane(iz + 1), fz);
        }
        static float Smooth(float t) => t * t * (3f - 2f * t);

        /// <summary>Darker toward the edges of a side, so each box reads as a solid thing.</summary>
        static float Rim(Texel t, float amount)
        {
            int d = Mathf.Min(Mathf.Min(t.U, t.W - 1 - t.U), Mathf.Min(t.V, t.H - 1 - t.V));
            return d == 0 ? 1f - amount : d == 1 ? 1f - amount * 0.4f : 1f;
        }

        public static Color Skin(Color c, Texel t)
        {
            float k = 1f + (Hash(t.P, 3) - 0.5f) * 0.035f + (Noise(t.P.x * 0.16f, t.P.y * 0.16f, t.P.z * 0.16f) - 0.5f) * 0.07f;
            return Lit(c, k * Rim(t, 0.05f));
        }

        /// <summary>Strands running down, lighter where the light catches them.</summary>
        public static Color Hair(Color c, Texel t, int salt = 0)
        {
            Vector3 p = t.P;
            float strand = Noise(p.x * 0.85f + salt, p.y * 0.10f, p.z * 0.85f), fine = Hash(Mathf.FloorToInt(p.x) + salt, Mathf.FloorToInt(p.y / 5f), Mathf.FloorToInt(p.z));
            float k = 0.80f + strand * 0.30f + (fine - 0.5f) * 0.13f;
            if (t.Across) k *= Mathf.Lerp(0.90f, 1.10f, Mathf.Clamp01((t.V + 1f) / t.H));
            return Lit(c, k);
        }

        /// <summary>Woven cloth with soft folds.</summary>
        public static Color Cloth(Color c, Texel t, float folds = 1f)
        {
            Vector3 p = t.P;
            float fold = Noise(p.x * 0.28f + 11f, p.y * 0.09f, p.z * 0.28f) + 0.5f * Noise(p.x * 0.10f, p.y * 0.26f + 5f, p.z * 0.10f) - 0.75f;
            float k = 1f + fold * 0.20f * folds + (((t.U + t.V) & 1) == 0 ? 0.014f : -0.014f) + (Hash(p, 7) - 0.5f) * 0.05f;
            return Lit(c, k * Rim(t, 0.07f));
        }

        /// <summary>Worn leather: blotchy, the edges rubbed light.</summary>
        public static Color Leather(Color c, Texel t)
        {
            Vector3 p = t.P;
            float blot = Noise(p.x * 0.22f, p.y * 0.22f, p.z * 0.22f + 3f), scratch = Hash(p, 19) > 0.965f ? 0.16f : 0f;
            float k = 0.90f + blot * 0.22f + scratch + (Hash(p, 23) - 0.5f) * 0.05f;
            if (t.Edge) k *= 1.10f;
            return Lit(c, k);
        }

        /// <summary>Hammered metal: bright upper edges, dark lower ones.</summary>
        public static Color Metal(Color c, Texel t)
        {
            Vector3 p = t.P;
            float k = 0.93f + Noise(p.x * 0.30f, p.y * 0.30f, p.z * 0.30f) * 0.16f + (Hash(p, 29) - 0.5f) * 0.04f;
            if (t.V == t.H - 1 || t.U == 0) k *= 1.22f;
            else if (t.V == 0 || t.U == t.W - 1) k *= 0.76f;
            else if (t.Across) k *= Mathf.Lerp(0.92f, 1.08f, (float)t.V / t.H);
            return Lit(c, k);
        }

        public static Color Fur(Color c, Texel t)
        {
            Vector3 p = t.P;
            float k = 0.74f + Hash(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y / 2f), Mathf.FloorToInt(p.z)) * 0.40f;
            return Lit(c, k);
        }

        // A plain box of one material.
        public static Paint OfCloth(Color c, float folds = 1f) => t => Cloth(c, t, folds);
        public static Paint OfLeather(Color c) => t => Leather(c, t);
        public static Paint OfMetal(Color c) => t => Metal(c, t);
        public static Paint OfSkin(Color c) => t => Skin(c, t);
        public static Paint OfFur(Color c) => t => Fur(c, t);
        public static Paint OfHair(Color c, int salt = 0) => t => Hair(c, t, salt);

        /// <summary>Hair whose lower end is uneven: 'rag' texels at most are missing.</summary>
        public static Paint Ragged(Color c, int rag, int salt = 0) => t =>
        {
            if (t.Side == 1) return Hole;   // nothing under the uneven end
            if (t.Across)
            {
                int column = Mathf.FloorToInt((Mathf.Abs(t.P.x) * 1.7f + t.P.z * 1.3f) / 2f);
                if (t.V < Hash(column, salt, 71) * rag) return Hole;
            }
            return Hair(c, t, salt);
        };
    }
}
