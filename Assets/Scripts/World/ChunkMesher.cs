using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Autonomia
{
    /// <summary>Turns a chunk's blocks into one mesh, only emitting faces that touch air.</summary>
    public static class ChunkMesher
    {
        const int S = Chunk.S;

        static readonly List<Vector3> Verts = new List<Vector3>(8192);
        static readonly List<Vector2> Uvs = new List<Vector2>(8192);
        static readonly List<Color32> Colors = new List<Color32>(8192);
        static readonly List<int> Tris = new List<int>(16384);

        // Face order: 0 top, 1 bottom, 2 +x, 3 -x, 4 +z, 5 -z. Corners are clockwise seen from outside (Unity front faces).
        static readonly int[,] Dir =
        {
            { 0, 1, 0 }, { 0, -1, 0 }, { 1, 0, 0 }, { -1, 0, 0 }, { 0, 0, 1 }, { 0, 0, -1 },
        };

        static readonly int[,,] Corners =
        {
            { { 0, 1, 0 }, { 0, 1, 1 }, { 1, 1, 1 }, { 1, 1, 0 } },
            { { 0, 0, 0 }, { 1, 0, 0 }, { 1, 0, 1 }, { 0, 0, 1 } },
            { { 1, 0, 0 }, { 1, 1, 0 }, { 1, 1, 1 }, { 1, 0, 1 } },
            { { 0, 0, 1 }, { 0, 1, 1 }, { 0, 1, 0 }, { 0, 0, 0 } },
            { { 1, 0, 1 }, { 1, 1, 1 }, { 0, 1, 1 }, { 0, 0, 1 } },
            { { 0, 0, 0 }, { 0, 1, 0 }, { 1, 1, 0 }, { 1, 0, 0 } },
        };

        static readonly Vector2[] QuadUv = { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
        static readonly float[] Shade = { 1f, 0.5f, 0.8f, 0.8f, 0.65f, 0.65f };

        static bool Solid(Chunk c, VoxelWorld world, int x, int y, int z)
        {
            if (y < 0) return true;                 // nothing is drawn under the world
            if (y >= Chunk.H) return false;
            if (x >= 0 && x < S && z >= 0 && z < S)
                return c.Blocks[Chunk.Index(x, y, z)] != 0;
            return world.GetBlock(c.X * S + x, y, c.Z * S + z) != BlockType.Air;
        }

        public static Mesh Build(Chunk c, VoxelWorld world)
        {
            Verts.Clear(); Uvs.Clear(); Colors.Clear(); Tris.Clear();
            const float pad = 0.02f; // keep samples inside the tile so neighbouring tiles never bleed in
            float tileW = 1f / BlockInfo.TileCount;

            int top = Mathf.Min(c.MaxY, Chunk.H - 1);
            for (int y = 0; y <= top; y++)
            {
                for (int z = 0; z < S; z++)
                {
                    for (int x = 0; x < S; x++)
                    {
                        var type = (BlockType)c.Blocks[Chunk.Index(x, y, z)];
                        if (type == BlockType.Air) continue;

                        for (int f = 0; f < 6; f++)
                        {
                            if (Solid(c, world, x + Dir[f, 0], y + Dir[f, 1], z + Dir[f, 2])) continue;

                            int tile = BlockInfo.Tile(type, f == 0 ? 0 : f == 1 ? 1 : 2);
                            float u0 = tile * tileW + pad * tileW;
                            float u1 = (tile + 1) * tileW - pad * tileW;
                            byte sh = (byte)Mathf.RoundToInt(Shade[f] * 255f);
                            var col = new Color32(sh, sh, sh, 255);

                            int start = Verts.Count;
                            for (int k = 0; k < 4; k++)
                            {
                                Verts.Add(new Vector3(x + Corners[f, k, 0], y + Corners[f, k, 1], z + Corners[f, k, 2]));
                                Uvs.Add(new Vector2(Mathf.Lerp(u0, u1, QuadUv[k].x), Mathf.Lerp(pad, 1f - pad, QuadUv[k].y)));
                                Colors.Add(col);
                            }
                            Tris.Add(start); Tris.Add(start + 1); Tris.Add(start + 2);
                            Tris.Add(start); Tris.Add(start + 2); Tris.Add(start + 3);
                        }
                    }
                }
            }

            var mesh = new Mesh { name = $"Chunk {c.X},{c.Z}", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(Verts);
            mesh.SetUVs(0, Uvs);
            mesh.SetColors(Colors);
            mesh.SetTriangles(Tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
