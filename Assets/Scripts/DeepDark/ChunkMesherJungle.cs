using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The plants of the underground jungle: a fern is a rosette of fronds that arch over, a vine two or three strands with leaves
    /// that hang on from block to block. Nothing solid. Every shape depends only on where it grows.
    /// </summary>
    public static partial class ChunkMesher
    {
        static void AddJungle(Chunk c, Around world, BlockType type, int x, int y, int z, float tileW)
        {
            int first = Verts.Count;
            uint column = Noise.Mix(unchecked((uint)(c.X * S + x) * 73856093u ^ (uint)(c.Z * S + z) * 83492791u ^ 0x3C6EF35Fu)), here = Noise.Mix(column + (uint)y * 0x9E3779B9u);
            if (type == BlockType.JungleFern) Fern(new Vector3(x, y, z), here, tileW);
            else Vine(new Vector3(x, y, z), column, here, Neighbour(c, world, x, y - 1, z) == BlockType.JungleVine, tileW);
            CaveLight(first, c, x, y, z, DepthAt(c, x, y, z));
        }

        static float Part(uint h, int shift) => ((h >> shift) & 0xFF) / 255f;

        static void Fern(Vector3 cell, uint h, float tileW)
        {
            int tile = BlockInfo.Tile(BlockType.JungleFern, 0), n = 6 + (int)(h % 3);
            var foot = cell + new Vector3(0.4f + 0.2f * Part(h, 4), 0f, 0.4f + 0.2f * Part(h, 12));
            float turn = Part(h, 20) * 6.283f;
            for (int i = 0; i < n; i++)
            {
                uint own = Noise.Mix(h + (uint)i * 0x85EBCA6Bu);
                float a = turn + 6.283f * (i + 0.5f * Part(own, 0)) / n, far = 0.42f + 0.22f * Part(own, 8), tall = 0.42f + 0.36f * Part(own, 16);
                var way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var side = new Vector3(-way.z, 0f, way.x);
                // Three pieces: up, over, and hanging at the tip.
                Vector3 p0 = foot, p1 = foot + way * far * 0.38f + Vector3.up * tall * 0.80f, p2 = foot + way * far * 0.80f + Vector3.up * tall, p3 = foot + way * far * 1.18f + Vector3.up * tall * 0.72f;
                Leaf(tile, p0, p1, side, 0.035f, 0.125f, 0.02f, tileW, 0.72f);
                Leaf(tile, p1, p2, side, 0.125f, 0.105f, 0.34f, tileW, 0.92f);
                Leaf(tile, p2, p3, side, 0.105f, 0.015f, 0.66f, tileW, 1f);
            }
        }

        static void Vine(Vector3 cell, uint column, uint here, bool goesOn, float tileW)
        {
            int tile = BlockInfo.Tile(BlockType.JungleVine, 0), n = 2 + (int)(column % 2);
            for (int i = 0; i < n; i++)
            {
                uint own = Noise.Mix(column + (uint)i * 0xC2B2AE35u), now = Noise.Mix(here + (uint)i * 0x27D4EB2Fu);
                var at = cell + new Vector3(0.18f + 0.64f * Part(own, 0), 0f, 0.18f + 0.64f * Part(own, 8));
                float low = goesOn ? 0f : 0.15f + 0.6f * Part(now, 0), a = Part(own, 16) * 6.283f;
                var side = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var across = new Vector3(-side.z, 0f, side.x);
                Leaf(tile, at + Vector3.up, at + Vector3.up * low, side, 0.022f, 0.022f, 0.05f, tileW, 0.55f);
                Leaf(tile, at + Vector3.up, at + Vector3.up * low, across, 0.022f, 0.022f, 0.05f, tileW, 0.55f);
                for (int k = 0; k < 3; k++)
                {
                    float up = low + (1f - low) * (0.12f + 0.3f * k), b = a + k * 2.2f + Part(now, 8) * 2f;
                    var way = new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b));
                    var root = at + Vector3.up * up;
                    Leaf(tile, root, root + way * 0.17f + Vector3.down * 0.05f, new Vector3(-way.z, 0f, way.x), 0.03f, 0.075f, 0.3f * k, tileW, 0.92f);
                    Leaf(tile, root + way * 0.17f + Vector3.down * 0.05f, root + way * 0.25f + Vector3.down * 0.17f, new Vector3(-way.z, 0f, way.x), 0.075f, 0.008f, 0.3f * k + 0.1f, tileW, 1f);
                }
            }
        }

        /// <summary>A flat strip from a to b, half as wide as wa at a and wb at b, seen from both sides. from: where in the picture it starts.</summary>
        static void Leaf(int tile, Vector3 a, Vector3 b, Vector3 side, float wa, float wb, float from, float tileW, float tone)
        {
            float far = Mathf.Min(0.32f, (b - a).magnitude);
            Vector2 T(float u, float v) => new Vector2((tile + Mathf.Clamp(u, 0.02f, 0.98f)) * tileW, Mathf.Clamp(v, 0.02f, 0.98f));
            byte lit = (byte)(255f * tone), under = (byte)(205f * tone);
            for (int k = 0; k < 2; k++)
            {
                var s = k == 0 ? side : -side;
                var col = k == 0 ? new Color32(lit, lit, lit, 255) : new Color32(under, under, under, 255);
                int start = Verts.Count;
                Verts.Add(a - s * wa); Verts.Add(b - s * wb); Verts.Add(b + s * wb); Verts.Add(a + s * wa);
                Uvs.Add(T(0.5f - wa * 1.4f, from)); Uvs.Add(T(0.5f - wb * 1.4f, from + far)); Uvs.Add(T(0.5f + wb * 1.4f, from + far)); Uvs.Add(T(0.5f + wa * 1.4f, from));
                Colors.Add(col); Colors.Add(col); Colors.Add(col); Colors.Add(col);
                QuadTris(start);
            }
        }
    }
}
