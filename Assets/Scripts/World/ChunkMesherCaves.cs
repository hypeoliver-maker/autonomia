using UnityEngine;

namespace Autonomia
{
    /// <summary>The shapes of the cave details: roof spikes, and the cave light on small stones (World/CaveDetails.cs puts them in the world).</summary>
    public static partial class ChunkMesher
    {
        const int SpikeSides = 6;
        static readonly Vector3[] RingA = new Vector3[SpikeSides], RingB = new Vector3[SpikeSides];

        /// <summary>One block of a hanging spike. Its outline runs on from the block above to the block below.</summary>
        static void AddSpike(Chunk c, VoxelWorld world, int x, int y, int z, int depth)
        {
            int above = 0, below = 0;
            while (above < RoofSpikes.Longest && y + above + 1 < Chunk.H && c.Blocks[Chunk.Index(x, y + above + 1, z)] == (byte)BlockType.RoofSpike) above++;
            while (below < RoofSpikes.Longest && y - below > 0 && c.Blocks[Chunk.Index(x, y - below - 1, z)] == (byte)BlockType.RoofSpike) below++;
            int length = above + 1 + below, wx = c.X * S + x, wz = c.Z * S + z;
            uint h = RoofSpikes.Hash(wx, wz);
            var light = FaceColour(c, BlockType.Stone, 0, x, y, z, y, depth);
            if (length == 1)
            {
                // Short ones hang in little groups.
                int count = 2 + (int)(h >> 28 & 1);
                for (int i = 0; i < count; i++)
                {
                    uint b = Noise.Mix(h + (uint)i * 0x9E3779B9u);
                    float R(int s) => (b >> s & 0xFF) / 255f;
                    Cone(new Vector3(x + 0.2f + 0.6f * R(0), y + 1f, z + 0.2f + 0.6f * R(8)), 0.09f + 0.10f * R(16), 0.30f + 0.62f * R(24) * (i == 0 ? 1f : 0.7f), b, wx, y, wz, light);
                }
                return;
            }
            // Two rings of corners a block: thinner than one block a step would look like a stack of flower pots.
            int steps = above == 0 ? 2 : 1;
            Ring(RingA, h, length, above, x, y + 1f, z);
            for (int i = 1; i <= steps; i++)
            {
                float part = i / (float)steps;
                Ring(RingB, h, length, above + part, x, y + 1f - part, z);
                bool tip = below == 0 && i == steps;
                if (tip)
                {
                    float end = length - 0.12f - 0.3f * ((h >> 4 & 0xF) / 15f);
                    var mid = RoofSpikes.Axis(h, end);
                    Ring(RingB, h, length, end, x, y + above + 1f - end, z);
                    for (int k = 0; k < SpikeSides; k++) RingB[k] = new Vector3(x + mid.x, y + above + 1f - end, z + mid.y);
                }
                for (int k = 0; k < SpikeSides; k++) Side(RingA[k], RingA[(k + 1) % SpikeSides], RingB[k], RingB[(k + 1) % SpikeSides], h + (uint)k * 0x9E3779B9u, wx, y, wz, light, tip);
                for (int k = 0; k < SpikeSides; k++) RingA[k] = RingB[k];
            }
            if (above == 0 && length >= 3)
                for (int i = 0; i < 2; i++)
                {
                    uint b = Noise.Mix(h + 77u + (uint)i);
                    if (i == 1 && (b & 3) == 0) continue;
                    float a = (b >> 8 & 0xFF) / 255f * Mathf.PI * 2f, off = 0.42f + 0.12f * ((b >> 16 & 0xF) / 15f);
                    var mid = RoofSpikes.Axis(h, 0f);
                    Cone(new Vector3(x + mid.x + Mathf.Cos(a) * off, y + 1f, z + mid.y + Mathf.Sin(a) * off), 0.10f + 0.05f * ((b >> 20 & 0xF) / 15f), 0.35f + 0.55f * ((b >> 24 & 0xF) / 15f), b, wx, y, wz, light);
                }
        }

        // The corners round the spike at this depth: each side sticks out its own amount all the way down, and a little differently at every block.
        static void Ring(Vector3[] into, uint h, int length, float down, int x, float height, int z)
        {
            float r = RoofSpikes.Radius(h, length, down);
            var mid = RoofSpikes.Axis(h, down);
            float turn = (h >> 12 & 0xFF) / 255f * Mathf.PI;
            for (int k = 0; k < SpikeSides; k++)
            {
                uint own = Noise.Mix(h + (uint)k * 0x51ed270bu), here = Noise.Mix(own ^ (uint)Mathf.RoundToInt(down * 2f) * 0x27d4eb2du);
                float a = turn + (k + 0.35f * ((own & 0xFF) / 255f - 0.5f)) * Mathf.PI * 2f / SpikeSides;
                float out_ = r * (0.80f + 0.32f * ((own >> 8 & 0xFF) / 255f) + 0.14f * ((here & 0xFF) / 255f));
                into[k] = new Vector3(x + mid.x + Mathf.Cos(a) * out_, height, z + mid.y + Mathf.Sin(a) * out_);
            }
        }

        // A small plain spike, four sides.
        static void Cone(Vector3 root, float r, float tall, uint h, int wx, int y, int wz, Color32 light)
        {
            var tip = root + new Vector3(((h >> 3 & 0xF) / 15f - 0.5f) * 0.08f, -tall, ((h >> 7 & 0xF) / 15f - 0.5f) * 0.08f);
            float turn = (h >> 11 & 0xFF) / 255f * Mathf.PI;
            for (int k = 0; k < 4; k++)
            {
                float a = turn + k * Mathf.PI / 2f, b = a + Mathf.PI / 2f;
                Side(root + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r, root + new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b)) * r, tip, tip, h + (uint)k, wx, y, wz, light, true);
            }
        }

        // One flat side between two corners above (a0, a1) and two below. 'point': the lower two are one.
        static void Side(Vector3 a0, Vector3 a1, Vector3 b0, Vector3 b1, uint h, int wx, int y, int wz, Color32 light, bool point)
        {
            var n = Vector3.Cross(a0 - b0, a1 - b0).normalized;
            // The same light from the sides as on whole blocks (Shade), blended for the slanted ones.
            float shade = 0.80f * n.x * n.x + 0.65f * n.z * n.z + (n.y < 0f ? 0.5f : 1f) * n.y * n.y;
            shade *= n.x + n.z > 0f ? 1.05f : 0.93f;
            var col = new Color32((byte)Mathf.Min(255f, light.r * shade), (byte)Mathf.Min(255f, light.g * shade), (byte)Mathf.Min(255f, light.b * shade), light.a);
            // Stone at block scale, never a squeezed picture. The height follows the world, so it runs on from block to block.
            var sheet = BlockAtlas.Terrain[BlockInfo.Tile(BlockType.Stone, 2)];
            int span = Mathf.Max(1, sheet.Span);
            int tx = sheet.Span == 0 ? BlockInfo.Tile(BlockType.Stone, 2) : sheet.X + (int)((h >> 5) & (uint)(span - 1)), row = sheet.Span == 0 ? 0 : sheet.Y + (y & (span - 1));
            float wide = Mathf.Min(0.9f, (a1 - a0).magnitude), u = 0.02f + (h >> 9 & 0xFF) / 255f * (0.96f - wide), tileW = 1f / BlockInfo.TileCount;
            float V(float height) => row + Mathf.Clamp(height - y, 0.004f, 0.996f);
            int start = Verts.Count;
            void Corner(Vector3 p, float at) { Verts.Add(p); Uvs.Add(new Vector2((tx + at) * tileW, V(p.y))); Colors.Add(col); }
            if (point) { Corner(b0, u + wide * 0.5f); Corner(a0, u); Corner(a1, u + wide); }
            else
            {
                float lower = Mathf.Min(wide, (b1 - b0).magnitude), inset = (wide - lower) * 0.5f;
                Corner(b0, u + inset); Corner(a0, u); Corner(a1, u + wide); Corner(b1, u + inset + lower);
                Tris.Add(start); Tris.Add(start + 2); Tris.Add(start + 3);
            }
            Tris.Add(start); Tris.Add(start + 1); Tris.Add(start + 2);
        }

        /// <summary>Gives everything drawn since 'start' the light of the cave it is in: small stones are drawn as if they lay in the sun.</summary>
        static void CaveLight(int start, Chunk c, int x, int y, int z, int depth)
        {
            if (depth < 1) return;
            var light = FaceColour(c, BlockType.Stone, 0, x, y, z, y, depth);
            for (int i = start; i < Colors.Count; i++)
            {
                var own = Colors[i];
                Colors[i] = new Color32((byte)(own.r * light.r / 255), (byte)(own.g * light.g / 255), (byte)(own.b * light.b / 255), light.a);
            }
        }
    }
}
