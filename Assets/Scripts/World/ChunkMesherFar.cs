using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Land far away, drawn in steps of 2 or 4 blocks: a block there is only a pixel or two wide, and drawing every one of them would be most
    /// of the work of a long view. Only the surface (no caves), with the same pictures and light as close by.
    /// </summary>
    public static partial class ChunkMesher
    {
        /// <summary>How a section is drawn: everything, without the 3D details, in steps of 2 blocks, in steps of 4.</summary>
        internal const int Full = 0, NoDetails = 1, Half = 2, Quarter = 3;
        const int FarDeep = 10;   // blocks under the ground that are still drawn (cliffs, river banks)

        [System.ThreadStatic] static byte[] farCells;

        /// <summary>One side of a far cube, small enough to keep for every chunk: a mesh of many chunks is put together from them (World/FarLand.cs).</summary>
        internal struct FarQuad
        {
            public short Y;
            public ushort Tile;
            public byte X, Z, Row, Side;   // Side: the face, + 8 for steps of 4, + 16 for water, + 32 for a picture from a sheet
            public Color32 Light;
        }
        [System.ThreadStatic] static List<FarQuad> farQuads;

        /// <summary>Any thread: the whole surface of a chunk in steps of 2 (Half) or 4 blocks (Quarter).</summary>
        internal static FarQuad[] MakeFar(Chunk c, Around world, int level)
        {
            var list = farQuads ??= new List<FarQuad>(4096);
            list.Clear();
            for (int i = c.SurfaceLow; i <= c.MaxY / Chunk.SectionHeight; i++) GatherFar(c, world, i * Chunk.SectionHeight, (i + 1) * Chunk.SectionHeight, level == Half ? 2 : 4, list);
            return list.ToArray();
        }

        internal static Scratch Rent() => pool.TryTake(out var own) ? own : new Scratch();

        /// <summary>Adds a chunk's far sides to a mesh, moved by (dx, dz) blocks.</summary>
        internal static void AddFar(Scratch to, FarQuad[] quads, int dx, int dz)
        {
            float tileW = 1f / BlockInfo.TileCount;
            foreach (var q in quads)
            {
                int f = q.Side & 7, step = (q.Side & 8) != 0 ? 4 : 2;
                bool water = (q.Side & 16) != 0;
                float inset = (q.Side & 32) != 0 ? .002f : .01f, u0 = (q.Tile + inset) * tileW, u1 = (q.Tile + 1 - inset) * tileW, top = water ? step - (1f - WaterSurface) : step;
                int start = to.Verts.Count;
                for (int k = 0; k < 4; k++)
                {
                    to.Verts.Add(new Vector3(dx + q.X + Corners[f, k, 0] * step, q.Y + (Corners[f, k, 1] == 1 ? top : 0f), dz + q.Z + Corners[f, k, 2] * step));
                    to.Uvs.Add(new Vector2(Mathf.Lerp(u0, u1, QuadUv[k].x), q.Row + Mathf.Lerp(inset, 1f - inset, QuadUv[k].y)));
                    to.Colors.Add(q.Light);
                }
                var tris = water ? to.WaterTris : to.Tris;
                tris.Add(start); tris.Add(start + 1); tris.Add(start + 2); tris.Add(start); tris.Add(start + 2); tris.Add(start + 3);
            }
        }

        internal static void Close(Scratch s) => Finish(s);

        // What a cube of step x step x step blocks looks like: solid or water when at least half of it is, and then like its topmost block.
        static BlockType FarCell(Chunk c, Around world, int x, int y, int z, int step)
        {
            if (y < 0) return BlockType.Stone;
            if (y >= Chunk.H) return BlockType.Air;
            bool inside = x >= 0 && z >= 0 && x < S && z < S;
            var blocks = inside ? c.Blocks : null;
            int solid = 0, wet = 0, gap = step / 2;
            BlockType look = BlockType.Air;
            for (int dy = step - gap; dy >= 0; dy -= gap)
                for (int dz = 0; dz < step; dz += gap)
                    for (int dx = 0; dx < step; dx += gap)
                    {
                        var b = inside ? (BlockType)blocks[Chunk.Index(x + dx, y + dy, z + dz)] : world.GetBlock(c.X * S + x + dx, y + dy, c.Z * S + z + dz);
                        if (b == BlockType.Air) continue;
                        if (b == BlockType.Water) { wet++; continue; }
                        if (HalfBlocks.IsHalf(b)) b = HalfBlocks.FullOf(b);
                        if (!BlockInfo.IsOpaque(b)) continue;
                        solid++;
                        if (look == BlockType.Air) look = b;
                    }
            return solid >= 4 ? look : wet > 0 && solid + wet >= 4 ? BlockType.Water : BlockType.Air;
        }

        static void GatherFar(Chunk c, Around world, int low, int highEnd, int step, List<FarQuad> into)
        {
            int n = S / step, wide = n + 2, high = (highEnd - low) / step;
            var cells = farCells ??= new byte[12 * 12 * (Chunk.SectionHeight / 2 + 2)];
            int At(int x, int y, int z) => ((y + 1) * wide + z + 1) * wide + x + 1;
            bool any = false;
            for (int y = -1; y <= high; y++)
                for (int z = -1; z <= n; z++)
                    for (int x = -1; x <= n; x++)
                    {
                        // The rock deep under the ground is not looked at at all.
                        int by = low + y * step, ground = c.GroundAt(Mathf.Clamp(x * step, -1, S), Mathf.Clamp(z * step, -1, S));
                        var b = by < ground - FarDeep - 2 * step ? BlockType.Stone : by > c.MaxY + 24 ? BlockType.Air : FarCell(c, world, x * step, by, z * step, step);
                        cells[At(x, y, z)] = (byte)b;
                        any |= b != BlockType.Air;
                    }
            if (!any) return;

            for (int y = 0; y < high; y++)
                for (int z = 0; z < n; z++)
                    for (int x = 0; x < n; x++)
                    {
                        var type = (BlockType)cells[At(x, y, z)];
                        if (type == BlockType.Air) continue;
                        int bx = x * step, by = low + y * step, bz = z * step;
                        if (by + step < c.GroundAt(bx, bz) - FarDeep) continue;
                        bool water = type == BlockType.Water;
                        int wx = c.X * S + bx, wz = c.Z * S + bz;
                        for (int f = 0; f < 6; f++)
                        {
                            if (f == 1 && !BlockInfo.IsLeaves(type)) continue;
                            var next = (BlockType)cells[At(x + Dir[f, 0], y + Dir[f, 1], z + Dir[f, 2])];
                            if (water ? f != 0 || next != BlockType.Air : next != BlockType.Air && next != BlockType.Water) continue;
                            int tile = BlockInfo.Tile(type, f < 2 ? f : f < 4 ? 3 : 2);
                            var sheet = BlockAtlas.Terrain[tile];
                            int row = 0;
                            if (sheet.Span != 0)
                            {
                                int ux = wx / step, uz = wz / step;
                                int u = f == 0 || f == 5 ? ux : f == 4 ? -ux - 1 : f == 3 ? -uz - 1 : uz, v = f == 0 ? uz : f == 1 ? ux : by / step;
                                tile = sheet.X + (u & (sheet.Span - 1)); row = sheet.Y + (v & (sheet.Span - 1));
                            }
                            var col = FaceColour(c, type, f, bx, by, bz, by, 0);
                            if (type == BlockType.Grass && f == 0)
                            {
                                float warmth = Noise.Gradient(wx * .115f, wz * .115f, 179u);
                                col.r = (byte)Mathf.Clamp(222 + (int)(warmth * 64), 0, 255); col.g = (byte)Mathf.Clamp(245 + (int)(warmth * 20), 0, 255); col.b = (byte)Mathf.Clamp(239 - (int)(warmth * 44), 0, 255);
                            }
                            else if (BlockInfo.IsLeaves(type)) { col.r = (byte)(col.r * 240 / 256); col.b = (byte)(col.b * 236 / 256); }
                            into.Add(new FarQuad { X = (byte)bx, Y = (short)by, Z = (byte)bz, Tile = (ushort)tile, Row = (byte)row, Light = col, Side = (byte)(f | (step == 4 ? 8 : 0) | (water ? 16 : 0) | (sheet.Span != 0 ? 32 : 0)) });
                        }
                    }
        }
    }
}
