using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The shapes that are not whole blocks and are made from wood or found in nature: doors, fences, gates,
    /// sloped roofs, berry bushes and sticks lying on the ground. They never hide their neighbours.
    ///
    /// Doors and gates have no stored direction: they line up with the wall or fence beside them (a door
    /// with walls left and right of it spans between them). Roofs keep their direction in the block id
    /// (WoodRoof .. WoodRoofWest), picked from the way the player faces when placing one.
    /// </summary>
    public static partial class ChunkMesher
    {
        const float Px = 1f / 16f;

        /// <summary>
        /// A box whose faces show the tile at block scale (the texture is not squashed to fit a thin post).
        /// skipFaces: bit f leaves face f out (0 top, 1 bottom, 2 +x, 3 -x, 4 +z, 5 -z).
        /// </summary>
        static void WoodBox(int tile, int x, int y, int z, float x0, float y0, float z0, float x1, float y1, float z1, float tileW, float pad, int skipFaces = 0)
        {
            var lo = new Vector3(x0, y0, z0);
            var hi = new Vector3(x1, y1, z1);
            for (int f = 0; f < 6; f++)
            {
                if ((skipFaces & (1 << f)) != 0) continue;
                int n = f < 2 ? 1 : f < 4 ? 0 : 2;       // the axis the face looks along
                int ua = n == 1 ? 0 : n == 0 ? 2 : 0;    // tile x follows this axis
                int va = n == 1 ? 2 : 1;                 // tile y follows this axis
                byte sh = (byte)Mathf.RoundToInt(Shade[f] * 255f);
                var col = new Color32(sh, sh, sh, 255);
                int start = Verts.Count;
                for (int k = 0; k < 4; k++)
                {
                    var p = new Vector3(Corners[f, k, 0] == 1 ? hi.x : lo.x, Corners[f, k, 1] == 1 ? hi.y : lo.y, Corners[f, k, 2] == 1 ? hi.z : lo.z);
                    Verts.Add(new Vector3(x + p.x, y + p.y, z + p.z));
                    float u = Mathf.Clamp(p[ua], pad, 1f - pad), v = Mathf.Clamp(p[va], pad, 1f - pad);
                    Uvs.Add(new Vector2((tile + u) * tileW, v));
                    Colors.Add(col);
                }
                Tris.Add(start); Tris.Add(start + 1); Tris.Add(start + 2);
                Tris.Add(start); Tris.Add(start + 2); Tris.Add(start + 3);
            }
        }

        /// <summary>One flat face (a triangle when p3 == p2), turned so it faces 'outward'. UVs are 0..1 inside the tile.</summary>
        static void WoodFace(int tile, Vector3 cell, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3,
                             Vector2 t0, Vector2 t1, Vector2 t2, Vector2 t3, Vector3 outward, float shade, float tileW, float pad)
        {
            bool flip = Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), outward) < 0f;
            byte sh = (byte)Mathf.RoundToInt(shade * 255f);
            var col = new Color32(sh, sh, sh, 255);
            int start = Verts.Count;
            void V(Vector3 p, Vector2 t)
            {
                Verts.Add(cell + p);
                Uvs.Add(new Vector2((tile + Mathf.Clamp(t.x, pad, 1f - pad)) * tileW, Mathf.Clamp(t.y, pad, 1f - pad)));
                Colors.Add(col);
            }
            V(p0, t0); V(p1, t1); V(p2, t2); V(p3, t3);
            if (flip) { Tris.Add(start); Tris.Add(start + 2); Tris.Add(start + 1); Tris.Add(start); Tris.Add(start + 3); Tris.Add(start + 2); }
            else { Tris.Add(start); Tris.Add(start + 1); Tris.Add(start + 2); Tris.Add(start); Tris.Add(start + 2); Tris.Add(start + 3); }
        }

        static void AddWoodPiece(Chunk c, VoxelWorld world, BlockType type, int x, int y, int z, float tileW, float pad)
        {
            int tile = BlockInfo.Tile(type, 0);
            if (type == BlockType.WoodFence) AddFence(c, world, tile, x, y, z, tileW, pad);
            else if (BlockInfo.IsGate(type)) AddGate(c, world, type, tile, x, y, z, tileW, pad);
            else if (BlockInfo.IsDoor(type)) AddDoor(c, world, type, tile, x, y, z, tileW, pad);
            else if (BlockInfo.IsRoof(type)) AddRoof(BlockInfo.RoofFacing(type), tile, x, y, z, tileW, pad);
        }

        /// <summary>Fences and gates join other fences and gates, and lean on whole blocks.</summary>
        static bool FenceJoins(BlockType n) => n == BlockType.WoodFence || BlockInfo.IsGate(n) || BlockInfo.IsOpaque(n);

        static void AddFence(Chunk c, VoxelWorld world, int tile, int x, int y, int z, float tileW, float pad)
        {
            const float p0 = 6 * Px, p1 = 10 * Px;
            WoodBox(tile, x, y, z, p0, 0f, p0, p1, 1f, p1, tileW, pad);
            for (int f = 2; f < 6; f++)
            {
                if (!FenceJoins(Neighbour(c, world, x + Dir[f, 0], y, z + Dir[f, 2]))) continue;
                for (int r = 0; r < 2; r++)
                {
                    float y0 = r == 0 ? 6 * Px : 12 * Px, y1 = y0 + 3 * Px;
                    const float t0 = 7 * Px, t1 = 9 * Px;
                    switch (f)
                    {
                        case 2: WoodBox(tile, x, y, z, p1, y0, t0, 1f, y1, t1, tileW, pad); break;
                        case 3: WoodBox(tile, x, y, z, 0f, y0, t0, p0, y1, t1, tileW, pad); break;
                        case 4: WoodBox(tile, x, y, z, t0, y0, p1, t1, y1, 1f, tileW, pad); break;
                        default: WoodBox(tile, x, y, z, t0, y0, 0f, t1, y1, p0, tileW, pad); break;
                    }
                }
            }
        }

        /// <summary>Does this door or gate span along x (true) or along z? It lines up with what is beside it.</summary>
        static bool SpansX(Chunk c, VoxelWorld world, int x, int y, int z, bool fence)
        {
            bool Joins(BlockType n) => fence ? FenceJoins(n) : BlockInfo.IsOpaque(n);
            bool xs = Joins(Neighbour(c, world, x + 1, y, z)) || Joins(Neighbour(c, world, x - 1, y, z));
            bool zs = Joins(Neighbour(c, world, x, y, z + 1)) || Joins(Neighbour(c, world, x, y, z - 1));
            if (!fence && !xs && !zs)
            {
                // the other half of the door may have the wall beside it
                int oy = BlockInfo.IsDoorTop(Neighbour(c, world, x, y, z)) ? y - 1 : y + 1;
                xs = Joins(Neighbour(c, world, x + 1, oy, z)) || Joins(Neighbour(c, world, x - 1, oy, z));
                zs = Joins(Neighbour(c, world, x, oy, z + 1)) || Joins(Neighbour(c, world, x, oy, z - 1));
            }
            return xs || !zs;
        }

        /// <summary>A box given along the door's or gate's own axes: a = along it, p = across it.</summary>
        static void SpanBox(bool spansX, int tile, int x, int y, int z, float a0, float a1, float p0, float p1, float y0, float y1, float tileW, float pad)
        {
            if (spansX) WoodBox(tile, x, y, z, a0, y0, p0, a1, y1, p1, tileW, pad);
            else WoodBox(tile, x, y, z, p0, y0, a0, p1, y1, a1, tileW, pad);
        }

        static void AddGate(Chunk c, VoxelWorld world, BlockType type, int tile, int x, int y, int z, float tileW, float pad)
        {
            bool sx = SpansX(c, world, x, y, z, true);
            const float q0 = 7 * Px, q1 = 9 * Px;
            // posts at both ends
            SpanBox(sx, tile, x, y, z, 0f, 2 * Px, q0, q1, 0f, 15 * Px, tileW, pad);
            SpanBox(sx, tile, x, y, z, 14 * Px, 1f, q0, q1, 0f, 15 * Px, tileW, pad);
            if (type == BlockType.WoodGate)
            {
                // two rails with a brace in the middle
                SpanBox(sx, tile, x, y, z, 2 * Px, 14 * Px, q0, q1, 6 * Px, 9 * Px, tileW, pad);
                SpanBox(sx, tile, x, y, z, 2 * Px, 14 * Px, q0, q1, 12 * Px, 15 * Px, tileW, pad);
                SpanBox(sx, tile, x, y, z, 7 * Px, 9 * Px, q0, q1, 9 * Px, 12 * Px, tileW, pad);
            }
            else
            {
                // open: each half swung back against its post
                for (int s = 0; s < 2; s++)
                {
                    float a0 = s == 0 ? 0f : 14 * Px, a1 = a0 + 2 * Px;
                    SpanBox(sx, tile, x, y, z, a0, a1, q1, 15 * Px, 6 * Px, 9 * Px, tileW, pad);
                    SpanBox(sx, tile, x, y, z, a0, a1, q1, 15 * Px, 12 * Px, 15 * Px, tileW, pad);
                }
            }
        }

        static void AddDoor(Chunk c, VoxelWorld world, BlockType type, int tile, int x, int y, int z, float tileW, float pad)
        {
            bool sx = SpansX(c, world, x, y, z, false);
            bool open = BlockInfo.IsOpenWoodPiece(type), top = BlockInfo.IsDoorTop(type);
            const float d0 = 6.5f * Px, d1 = 9.5f * Px;   // 3 px thick, in the middle of the wall
            if (!open)
            {
                SpanBox(sx, tile, x, y, z, 0f, 1f, d0, d1, 0f, 1f, tileW, pad);
                // a dark wooden handle on both sides, at hand height
                if (!top) SpanBox(sx, 20, x, y, z, 12 * Px, 14 * Px, d0 - Px, d1 + Px, 14 * Px, 1f, tileW, pad);
            }
            else
            {
                // swung open on its hinge at the 'a = 0' end, flat against the side of the doorway
                SpanBox(sx, tile, x, y, z, 0f, 3 * Px, 0f, 1f, 0f, 1f, tileW, pad);
                if (!top) SpanBox(sx, 20, x, y, z, 3 * Px, 4 * Px, 12 * Px, 14 * Px, 14 * Px, 1f, tileW, pad);
            }
        }

        /// <summary>
        /// A sloped roof piece: a wedge that rises from its low edge to its high edge (facing: 0 +z, 1 +x,
        /// 2 -z, 3 -x), with a flat bottom, a straight back and two triangle ends.
        /// </summary>
        static void AddRoof(int facing, int tile, int x, int y, int z, float tileW, float pad)
        {
            // local r = toward the high side, s = sideways
            Vector3 L(float r, float s, float h)
            {
                switch (facing & 3)
                {
                    case 0: return new Vector3(s, h, r);
                    case 1: return new Vector3(r, h, 1f - s);
                    case 2: return new Vector3(1f - s, h, 1f - r);
                    default: return new Vector3(1f - r, h, s);
                }
            }
            var cell = new Vector3(x, y, z);
            Vector3 rise = L(1f, 0.5f, 0f) - L(0f, 0.5f, 0f), side = L(0.5f, 1f, 0f) - L(0.5f, 0f, 0f);
            // slope (lit like a top face, a little darker)
            WoodFace(tile, cell, L(0, 0, 0), L(0, 1, 0), L(1, 1, 1), L(1, 0, 1),
                     new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1), Vector3.up - rise, 0.92f, tileW, pad);
            // bottom and back
            WoodFace(tile, cell, L(0, 0, 0), L(1, 0, 0), L(1, 1, 0), L(0, 1, 0),
                     new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), Vector3.down, Shade[1], tileW, pad);
            WoodFace(tile, cell, L(1, 0, 0), L(1, 0, 1), L(1, 1, 1), L(1, 1, 0),
                     new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), rise, 0.7f, tileW, pad);
            // the two triangle ends
            WoodFace(tile, cell, L(0, 0, 0), L(1, 0, 0), L(1, 0, 1), L(1, 0, 1),
                     new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(1, 1), -side, 0.8f, tileW, pad);
            WoodFace(tile, cell, L(0, 1, 0), L(1, 1, 0), L(1, 1, 1), L(1, 1, 1),
                     new Vector2(1, 0), new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 1), side, 0.8f, tileW, pad);
        }

        /// <summary>A berry bush: a round leafy clump (ripe ones show red berries), a little different each time.</summary>
        static void AddBerryBush(BlockType type, int x, int y, int z, float tileW, float pad)
        {
            uint h = PebbleHash(x, y, z);
            float R(int shift) => ((h >> shift) & 0xF) / 15f;
            float w = 0.36f + R(0) * 0.06f, ht = 0.62f + R(4) * 0.14f;
            float cx = 0.5f + (R(8) - 0.5f) * 0.08f, cz = 0.5f + (R(12) - 0.5f) * 0.08f;
            AddBox(type, x, y, z, cx - w, 0f, cz - w, cx + w, ht, cz + w, tileW, pad);
            float t = w * 0.62f;
            AddBox(type, x, y, z, cx - t, ht, cz - t, cx + t, ht + 0.12f, cz + t, tileW, pad);
        }

        /// <summary>A stick lying on the ground: a thin bark-coloured rod with a small twig off one side.</summary>
        static void AddLooseStick(int x, int y, int z, float tileW, float pad)
        {
            uint h = PebbleHash(x, y, z);
            float R(int shift) => ((h >> shift) & 0xF) / 15f;
            bool alongX = (h & 1) == 0;
            float len = 0.62f + R(4) * 0.2f, start = 0.08f + R(8) * (0.84f - len), across = 0.25f + R(12) * 0.5f;
            const float th = 1.3f * Px;
            int tile = BlockInfo.Tile(BlockType.LooseStick, 0);
            void Rod(float a0, float a1, float p0, float p1, float y0, float y1)
            {
                if (alongX) WoodBox(tile, x, y, z, a0, y0, p0, a1, y1, p1, tileW, pad, 2);
                else WoodBox(tile, x, y, z, p0, y0, a0, p1, y1, a1, tileW, pad, 2);
            }
            Rod(start, start + len, across, across + th, 0f, th);
            // the twig: a short stub off to one side, part way along
            float at = start + len * (0.3f + R(16) * 0.4f), side = R(20) < 0.5f ? -1f : 1f;
            float q0 = side < 0 ? across - 0.14f : across + th, q1 = side < 0 ? across : across + th + 0.14f;
            Rod(at, at + th * 0.8f, Mathf.Clamp01(q0), Mathf.Clamp01(q1), 0f, th * 0.8f);
        }
    }
}
