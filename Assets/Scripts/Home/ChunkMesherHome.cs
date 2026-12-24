using UnityEngine;

namespace Autonomia
{
    /// <summary>Building pieces and furniture in the chunk mesh: the forms are in HomeShapes.cs, this adds the light of the place.</summary>
    public static partial class ChunkMesher
    {
        [System.ThreadStatic] static HomeMesh homeMesh;

        static void AddHome(Chunk c, Around world, int x, int y, int z, int viewLo, int viewHi)
        {
            int wx = c.X * S + x, wz = c.Z * S + z;
            ushort state = Home.Get(wx, y, wz);
            var d = HomeBlocks.Def(state);
            if (d == null) return;
            int depth = DepthAt(c, x, y, z);
            if (depth >= 3 && (y < viewLo - 1 || y > viewHi + 1)) return;
            homeMesh ??= new HomeMesh { InWorld = true };
            var m = homeMesh;
            m.V = Verts; m.Uv = Uvs; m.C = Colors; m.T = Tris; m.GlassT = WaterTris;
            m.At(wx, y, wz, HomeBlocks.RotOf(state));
            m.Origin = new Vector3(x, y, z);
            // The cave light of the cell; the open side of a wall may be one block further, which nobody sees.
            m.Light = Color.white; m.Sky = 1f;
            if (depth >= 1)
            {
                int col = Mathf.Clamp(x, 0, S - 1) + Mathf.Clamp(z, 0, S - 1) * S;
                float under = Mathf.SmoothStep(0f, 1f, depth / 6f);
                m.Light = Color.Lerp(Color.white, y >= c.SoftBottom[col] ? SoftCave : y >= c.HardTop[col] ? RegularCave : HardCave, under);
                m.Sky = 1f - under;
            }
            if (BlockInfo.IsOpaque((BlockType)c.Blocks[Chunk.Index(x, y, z)])) m.Edges = FloorEdges(c, world, x, y + 1, z);
            HomeShapes.Draw(m, d, HomeBlocks.FlagOf(state));
        }
    }
}
