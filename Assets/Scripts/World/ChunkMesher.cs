using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Autonomia
{
    /// <summary>
    /// Turns a chunk's blocks into one mesh with two parts: submesh 0 is solid blocks (only faces
    /// that touch air or water), submesh 1 is see-through water (only faces that touch air).
    /// </summary>
    public static class ChunkMesher
    {
        const int S = Chunk.S;

        static readonly List<Vector3> Verts = new List<Vector3>(8192);
        static readonly List<Vector2> Uvs = new List<Vector2>(8192);
        static readonly List<Color32> Colors = new List<Color32>(8192);
        static readonly List<int> Tris = new List<int>(16384);
        static readonly List<int> WaterTris = new List<int>(4096);

        /// <summary>Water surface sits a little below the top of its block, like a real pond.</summary>
        const float WaterSurface = 0.875f;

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

        static BlockType Neighbour(Chunk c, VoxelWorld world, int x, int y, int z)
        {
            if (y < 0) return BlockType.Stone;      // nothing is drawn under the world
            if (y >= Chunk.H) return BlockType.Air;
            if (x >= 0 && x < S && z >= 0 && z < S)
                return (BlockType)c.Blocks[Chunk.Index(x, y, z)];
            return world.GetBlock(c.X * S + x, y, c.Z * S + z);
        }

        public static Mesh Build(Chunk c, VoxelWorld world)
        {
            Verts.Clear(); Uvs.Clear(); Colors.Clear(); Tris.Clear(); WaterTris.Clear();
            const float pad = 0.02f; // keep samples inside the tile so neighbouring tiles never bleed in
            float tileW = 1f / BlockInfo.TileCount;

            int top = Mathf.Min(c.MaxY, Chunk.H - 1);
            for (int y = Mathf.Max(0, c.MinY); y <= top; y++)
            {
                for (int z = 0; z < S; z++)
                {
                    for (int x = 0; x < S; x++)
                    {
                        var type = (BlockType)c.Blocks[Chunk.Index(x, y, z)];
                        if (type == BlockType.Air) continue;
                        bool water = type == BlockType.Water;
                        // Lower the water surface when there is air above it.
                        float topY = water && Neighbour(c, world, x, y + 1, z) == BlockType.Air ? WaterSurface : 1f;

                        for (int f = 0; f < 6; f++)
                        {
                            var n = Neighbour(c, world, x + Dir[f, 0], y + Dir[f, 1], z + Dir[f, 2]);
                            if (water ? n != BlockType.Air : BlockInfo.IsOpaque(n)) continue;

                            int tile = BlockInfo.Tile(type, f == 0 ? 0 : f == 1 ? 1 : 2);
                            float u0 = tile * tileW + pad * tileW;
                            float u1 = (tile + 1) * tileW - pad * tileW;
                            byte sh = (byte)Mathf.RoundToInt(Shade[f] * 255f);
                            var col = new Color32(sh, sh, sh, 255);

                            int start = Verts.Count;
                            for (int k = 0; k < 4; k++)
                            {
                                Verts.Add(new Vector3(x + Corners[f, k, 0], y + (Corners[f, k, 1] == 1 ? topY : 0f), z + Corners[f, k, 2]));
                                Uvs.Add(new Vector2(Mathf.Lerp(u0, u1, QuadUv[k].x), Mathf.Lerp(pad, 1f - pad, QuadUv[k].y)));
                                Colors.Add(col);
                            }
                            var tris = water ? WaterTris : Tris;
                            tris.Add(start); tris.Add(start + 1); tris.Add(start + 2);
                            tris.Add(start); tris.Add(start + 2); tris.Add(start + 3);
                        }
                    }
                }
            }

            var mesh = new Mesh { name = $"Chunk {c.X},{c.Z}", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(Verts);
            mesh.SetUVs(0, Uvs);
            mesh.SetColors(Colors);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(Tris, 0);
            mesh.SetTriangles(WaterTris, 1);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
