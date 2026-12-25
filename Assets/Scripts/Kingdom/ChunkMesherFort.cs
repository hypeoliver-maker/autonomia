using UnityEngine;

namespace Autonomia
{
    /// <summary>The fortress's own shapes (Oliver, 25 Dec 2026): cloth flags on a rod, long pennants on a pole, and horns, teeth and spikes that
    /// run to a point over as many blocks as they are high. Only pictures: the plan of the fortress is in GoblinFortress.cs.</summary>
    public static partial class ChunkMesher
    {
        static readonly Vector3Int[] FortWays = { Vector3Int.forward, Vector3Int.right, Vector3Int.back, Vector3Int.left };
        const int HornSides = 8, FlagStrips = 4;

        static void AddFort(Chunk c, Around world, BlockType type, int x, int y, int z, int depth, float tileW, float pad)
        {
            if (type == BlockType.FortBanner) AddFlag(c, world, x, y, z, depth, tileW, pad);
            else if (type == BlockType.FortPennant) AddPennant(c, world, x, y, z, depth, tileW);
            else AddHorn(c, world, type, x, y, z, depth, tileW);
        }

        static int FortRun(Chunk c, Around world, BlockType type, int x, int y, int z, Vector3Int d, int most)
        {
            int n = 0;
            while (n < most && Neighbour(c, world, x + d.x * (n + 1), y + d.y * (n + 1), z + d.z * (n + 1)) == type) n++;
            return n;
        }

        static Color32 Dim(Color32 light, float shade) => new Color32((byte)Mathf.Clamp(light.r * shade, 0f, 255f), (byte)Mathf.Clamp(light.g * shade, 0f, 255f), (byte)Mathf.Clamp(light.b * shade, 0f, 255f), light.a);

        // Four corners in a ring, seen from the side 'outward' points to.
        static void FortQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, Color32 ca, Color32 cb, Color32 cc, Color32 cd, Vector3 outward)
        {
            int s = Verts.Count;
            Verts.Add(a); Verts.Add(b); Verts.Add(c); Verts.Add(d); Uvs.Add(ua); Uvs.Add(ub); Uvs.Add(uc); Uvs.Add(ud); Colors.Add(ca); Colors.Add(cb); Colors.Add(cc); Colors.Add(cd);
            bool turn = Vector3.Dot(Vector3.Cross(b - a, c - a) + Vector3.Cross(c - a, d - a), outward) < 0f;
            Tris.Add(s); Tris.Add(turn ? s + 2 : s + 1); Tris.Add(turn ? s + 1 : s + 2);
            Tris.Add(s); Tris.Add(turn ? s + 3 : s + 2); Tris.Add(turn ? s + 2 : s + 3);
        }

        /// <summary>One block of a flag that hangs flat before a wall. All the blocks beside and under each other are one flag with one picture on it.</summary>
        static void AddFlag(Chunk c, Around world, int x, int y, int z, int depth, float tileW, float pad)
        {
            const BlockType Me = BlockType.FortBanner;
            Vector3Int wall = Vector3Int.forward; int widest = 0;
            foreach (var d in FortWays)
            {
                if (!BlockInfo.IsOpaque(Neighbour(c, world, x + d.x, y, z + d.z))) continue;
                var s = new Vector3Int(d.z, 0, -d.x);
                int run = 1 + FortRun(c, world, Me, x, y, z, s, 9) + FortRun(c, world, Me, x, y, z, -s, 9);
                if (run > widest) { widest = run; wall = d; }
            }
            var right = new Vector3Int(wall.z, 0, -wall.x);      // to the right of somebody who looks at it
            int col = FortRun(c, world, Me, x, y, z, -right, 9), wide = col + 1 + FortRun(c, world, Me, x, y, z, right, 9);
            int row = FortRun(c, world, Me, x, y, z, Vector3Int.up, 15), high = row + 1 + FortRun(c, world, Me, x, y, z, Vector3Int.down, 15);
            var sheet = BlockAtlas.Terrain[BlockInfo.Tile(Me, 2)];
            var light = FaceColour(c, Me, 0, x, y, z, y, depth);
            float side = wall.x != 0 ? 0.92f : 0.84f, phase = ((c.X * S + x - right.x * col) * 7 + (c.Z * S + z - right.z * col) * 13) % 11;
            Vector3 mid = new Vector3(x + 0.5f, y, z + 0.5f), W = wall, R = right;
            bool last = row == high - 1;
            // How far the end is cut up: two points on a wide flag, a swallow's tail on a narrow one.
            float Cut(float u) => !last ? 0f : wide >= 3 ? 0.85f * Mathf.Abs(Mathf.Repeat(u * 2f, 1f) * 2f - 1f) : 0.6f * (1f - Mathf.Abs(2f * u - 1f));
            float Wave(float u) => u * wide * 2.7f + phase;
            Vector3 P(float a, float h, float u) { float t = (row + 1f - h) / high; return mid + Vector3.up * h + R * (a - 0.5f) + W * (0.5f - 0.10f - (0.02f + 0.09f * t) * (0.5f + 0.5f * Mathf.Sin(Wave(u)))); }
            Vector2 Uv(float h, float u) => new Vector2((sheet.X + Mathf.Clamp(u * 3f, 0.015f, 2.985f)) * tileW, sheet.Y + Mathf.Clamp(4f - 4f * (row + 1f - h) / high, 0.015f, 3.985f));
            for (int i = 0; i < FlagStrips; i++)
            {
                float a0 = i / (float)FlagStrips, a1 = (i + 1f) / FlagStrips, u0 = (col + a0) / wide, u1 = (col + a1) / wide, h0 = Cut(u0), h1 = Cut(u1);
                Color32 c0 = Dim(light, side * (1f + 0.17f * Mathf.Cos(Wave(u0)))), c1 = Dim(light, side * (1f + 0.17f * Mathf.Cos(Wave(u1))));
                Vector3 p0 = P(a0, h0, u0), p1 = P(a0, 1f, u0), p2 = P(a1, 1f, u1), p3 = P(a1, h1, u1);
                FortQuad(p0, p1, p2, p3, Uv(h0, u0), Uv(1f, u0), Uv(1f, u1), Uv(h1, u1), c0, c0, c1, c1, -W);
                FortQuad(p0, p1, p2, p3, Uv(h0, u0), Uv(1f, u0), Uv(1f, u1), Uv(h1, u1), Dim(c0, 0.7f), Dim(c0, 0.7f), Dim(c1, 0.7f), Dim(c1, 0.7f), W);
            }
            if (row > 0) return;
            Vector3 one = mid + Vector3.up * 0.86f + W * 0.5f - R * 0.5f, two = mid + Vector3.up * 0.99f + W * 0.26f + R * 0.5f, lo = Vector3.Min(one, two) - new Vector3(x, y, z), hi = Vector3.Max(one, two) - new Vector3(x, y, z);
            int first = Colors.Count;
            AddBox(BlockType.FortSpike, x, y, z, lo.x, lo.y, lo.z, hi.x, hi.y, hi.z, tileW, pad);
            CaveLight(first, c, x, y, z, depth);
        }

        /// <summary>A long pointed pennant that flies from a pole beside it. Its top row draws all of it.</summary>
        static void AddPennant(Chunk c, Around world, int x, int y, int z, int depth, float tileW)
        {
            const BlockType Me = BlockType.FortPennant;
            if (Neighbour(c, world, x, y + 1, z) == Me) return;
            int high = 1 + FortRun(c, world, Me, x, y, z, Vector3Int.down, 5), at = 0;
            var pole = Vector3Int.left;
            foreach (var d in FortWays)
            {
                int n = FortRun(c, world, Me, x, y, z, d, 9);
                if (Neighbour(c, world, x + d.x * (n + 1), y, z + d.z * (n + 1)) == BlockType.FortSpike) { pole = d; at = n; break; }
            }
            int length = at + 1 + FortRun(c, world, Me, x, y, z, -pole, 9);
            Vector3 away = -(Vector3)pole, side = new Vector3(away.z, 0f, -away.x), mid = new Vector3(x + 0.5f, y + 1f - high * 0.5f, z + 0.5f);
            var sheet = BlockAtlas.Terrain[BlockInfo.Tile(Me, 2)];
            var light = FaceColour(c, Me, 0, x, y, z, y, depth);
            float phase = ((c.X * S + x + pole.x * at) * 5 + (c.Z * S + z + pole.z * at) * 3) % 7;
            void Point(float s, out Vector3 low, out Vector3 up, out Vector2 ul, out Vector2 uu, out Color32 col)
            {
                float u = Mathf.Clamp01((at + s) / length), half = high * 0.48f * (1f - 0.94f * u), w = u * length * 1.7f + phase;
                var m = mid + away * (s - 0.5f) + side * (Mathf.Sin(w) * 0.34f * Mathf.Min(1f, u * 2.5f)) + Vector3.up * (0.16f * Mathf.Sin(w * 0.8f) * u - 0.3f * u * u);
                low = m - Vector3.up * half; up = m + Vector3.up * half;
                float v = sheet.Y + Mathf.Clamp(4f - 4f * u, 0.02f, 3.98f), across = 0.47f * (1f - 0.94f * u);
                ul = new Vector2((sheet.X + 3.5f - across) * tileW, v); uu = new Vector2((sheet.X + 3.5f + across) * tileW, v);
                col = Dim(light, 0.9f + 0.18f * Mathf.Cos(w));
            }
            for (int i = 0; i < 4; i++)
            {
                float s0 = i == 0 && at == 0 ? -0.5f : i / 4f, s1 = (i + 1) / 4f;
                Point(s0, out var a, out var b, out var ua, out var ub, out var ca); Point(s1, out var e, out var d, out var ue, out var ud, out var ce);
                FortQuad(a, b, d, e, ua, ub, ud, ue, ca, ca, ce, ce, side); FortQuad(a, b, d, e, ua, ub, ud, ue, ca, ca, ce, ce, -side);
            }
        }

        /// <summary>One block of a horn, tooth or spike: it grows from what it stands on or hangs from, and the longer it is the thicker.</summary>
        static void AddHorn(Chunk c, Around world, BlockType type, int x, int y, int z, int depth, float tileW)
        {
            int below = FortRun(c, world, type, x, y, z, Vector3Int.down, 12), above = FortRun(c, world, type, x, y, z, Vector3Int.up, 12), length = below + 1 + above;
            bool up = BlockInfo.IsSolid(Neighbour(c, world, x, y - below - 1, z)), bone = type == BlockType.FortBone, pole = false;
            if (!bone) foreach (var d in FortWays) for (int k = -below; k <= above; k++) pole |= Neighbour(c, world, x + d.x, y + k, z + d.z) == BlockType.FortPennant;
            int from = up ? below : above, wx = c.X * S + x, wz = c.Z * S + z;
            uint hash = Noise.Mix((uint)wx * 73856093u ^ (uint)wz * 19349663u);
            float thick = pole ? 0.13f : bone ? (length == 1 ? 0.33f : length == 2 ? 0.41f : length == 3 ? 0.47f : length == 4 ? 0.54f : length < 7 ? 0.68f : 1.0f) : Mathf.Min(0.46f, 0.24f + 0.055f * length);
            float turn = (hash & 0xFF) / 255f * Mathf.PI * 2f, lean = pole || bone && length > 4 ? 0f : bone ? 0.05f * length : 0.13f * length * (0.4f + 0.6f * ((hash >> 8 & 0xFF) / 255f));
            var light = FaceColour(c, type, 0, x, y, z, y, depth);
            var sheet = BlockAtlas.Terrain[BlockInfo.Tile(type, 2)];
            Vector3 root = new Vector3(x + 0.5f, 0f, z + 0.5f);
            Vector3 Axis(float t) => root + new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)) * (lean * t * t);
            float Radius(float t) => pole ? Mathf.Lerp(thick, 0.06f, t) : thick * Mathf.Pow(Mathf.Max(0f, 1f - t), 0.72f);
            const int Steps = 3;
            for (int i = 0; i < Steps; i++)
            {
                float s0 = i / (float)Steps, s1 = (i + 1f) / Steps, t0 = (from + s0) / length, t1 = (from + s1) / length, y0 = up ? y + s0 : y + 1f - s0, y1 = up ? y + s1 : y + 1f - s1;
                float r0 = Radius(t0), r1 = Radius(t1); Vector3 m0 = Axis(t0), m1 = Axis(t1);
                float V(float h) => sheet.Y + (y & 3) + Mathf.Clamp(h - y, 0.004f, 0.996f);
                for (int k = 0; k < HornSides; k++)
                {
                    float a = k * Mathf.PI * 2f / HornSides, b = (k + 1) * Mathf.PI * 2f / HornSides, u0 = (hash >> 16 & 1) + k * 0.25f, u1 = u0 + 0.25f;
                    Vector3 na = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), nb = new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b));
                    Color32 Lit(Vector3 n) => Dim(light, (0.86f * n.x * n.x + 0.76f * n.z * n.z) * (1f + 0.12f * (n.x + n.z)) + (up ? 0.06f : -0.06f));
                    Vector3 p0 = m0 + na * r0, p1 = m1 + na * r1, p2 = m1 + nb * r1, p3 = m0 + nb * r0; p0.y = p3.y = y0; p1.y = p2.y = y1;
                    Vector2 T(float u, float h) => new Vector2((sheet.X + Mathf.Clamp(u, 0.01f, 3.99f)) * tileW, V(h));
                    FortQuad(p0, p1, p2, p3, T(u0, y0), T(u0, y1), T(u1, y1), T(u1, y0), Lit(na), Lit(na), Lit(nb), Lit(nb), na + nb);
                }
            }
        }
    }
}
