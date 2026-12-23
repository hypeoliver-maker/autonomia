using UnityEngine;

namespace Autonomia
{
    // A part of the chunk mesher, kept with the golems: a hidden golem has to look exactly like a real block, so it is
    // drawn with the mesher's own textures, shades and cave light.
    public static partial class ChunkMesher
    {
        /// <summary>
        /// The six faces of one block of 'type' as they would be drawn in this cell, around the middle of its floor.
        /// Vertices 4 * f to 4 * f + 3 belong to face f (the mesher's face order). 'light' gets one colour per face: how
        /// bright that side of the block is here (white in the open, dim and tinted in a cave).
        /// </summary>
        public static void Disguise(VoxelWorld world, Vector3Int cell, BlockType type, Vector3[] verts, Vector2[] uvs, Color32[] colours, Color32[] light)
        {
            var c = world.GetChunk(cell.x / S, cell.z / S);
            int x = cell.x - c.X * S, y = cell.y, z = cell.z - c.Z * S, wx = cell.x, wz = cell.z;
            float tileW = 1f / BlockInfo.TileCount;
            const float pad = 0.01f;   // the mesher's
            for (int f = 0; f < 6; f++)
            {
                int tile = BlockInfo.Tile(type, f < 2 ? f : f < 4 ? 3 : 2);
                var sheet = BlockAtlas.Terrain[tile];
                int row = 0;
                float inset = pad;
                if (sheet.Span != 0)
                {
                    int u = f == 0 || f == 5 ? wx : f == 4 ? -wx - 1 : f == 3 ? -wz - 1 : wz;
                    int v = f == 0 ? wz : f == 1 ? wx : y;
                    tile = sheet.X + (u & (sheet.Span - 1));
                    row = sheet.Y + (v & (sheet.Span - 1));
                    inset = .002f;
                }
                float u0 = (tile + inset) * tileW, u1 = (tile + 1 - inset) * tileW;
                int ny = y + Dir[f, 1];
                int depth = DepthAt(c, x + Dir[f, 0], ny, z + Dir[f, 2]);
                var col = FaceColour(c, type, f, x, y, z, ny, depth);
                light[f] = FaceColour(c, type, 0, x, y, z, ny, depth);   // as a top face: without the shade of this side
                bool baseShade = f >= 2 && depth < 1 && BlockInfo.IsLog(type) && y > 0 &&
                    (BlockType)c.Blocks[Chunk.Index(x, y - 1, z)] != type;
                int edges = f == 0 ? FloorEdges(c, world, x, ny, z) : 0;   // the soft shade along a wall or trunk
                for (int k = 0; k < 4; k++)
                {
                    int i = f * 4 + k;
                    var point = new Vector3(x + Corners[f, k, 0], y + Corners[f, k, 1], z + Corners[f, k, 2]);
                    verts[i] = point - new Vector3(x + .5f, y, z + .5f);
                    var uv = QuadUv[k];
                    uvs[i] = new Vector2(Mathf.Lerp(u0, u1, uv.x), (row + Mathf.Lerp(inset, 1f - inset, uv.y)) / BlockAtlas.Rows);
                    var colour = col;
                    int cx = wx + Corners[f, k, 0], cy = y + Corners[f, k, 1], cz = wz + Corners[f, k, 2];
                    if (type == BlockType.Stone || type == BlockType.SoftStone || type == BlockType.HardStone)
                    {
                        uint variation = Noise.Mix(unchecked((uint)cx * 73856093u ^ (uint)cz * 19349663u ^ (uint)cy * 83492791u));
                        int shade = (int)((variation >> 8) & 15);
                        colour.r = (byte)(col.r * (238 + shade) / 256);
                        colour.b = (byte)(col.b * (254 - shade) / 256);
                    }
                    if (edges != 0) colour = Contact(colour, edges, k);
                    if (baseShade && Corners[f, k, 1] == 0)
                        colour = new Color32((byte)(colour.r * .76f), (byte)(colour.g * .79f), (byte)(colour.b * .84f), colour.a);
                    colours[i] = colour;
                }
            }
        }
    }
}
