using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The 3D details of blocks inside a chunk's mesh: machine bodies (MachineShapes), lumps on ore (BlockRelief), torches and
    /// lanterns. And the raised bark of logs, which is a mesh of its own: a forest has a great many logs, so VoxelWorld only
    /// builds it for the chunks right round the player.
    /// </summary>
    public static partial class ChunkMesher
    {
        // The face being built: where its lower left corner is, and which way right, up and out are.
        static Vector3 faceAt, faceRight, faceUp, faceOut;
        static Color32 faceLight;       // white under the light of this place

        static Vector3 CornerOf(int f, int k) => new Vector3(Corners[f, k, 0], Corners[f, k, 1], Corners[f, k, 2]);

        /// <summary>
        /// The frame of a block's face. A lid turns with the machine: its lower edge is on the side of the front.
        /// </summary>
        internal static void FaceFrame(int f, int front, out Vector3 corner, out Vector3 right, out Vector3 up, out Vector3 outward)
        {
            corner = CornerOf(f, 0); right = CornerOf(f, 3) - corner; up = CornerOf(f, 1) - corner;
            outward = new Vector3(Dir[f, 0], Dir[f, 1], Dir[f, 2]);
            if (f != 0 || front < 2) return;
            up = -new Vector3(Dir[front, 0], 0, Dir[front, 2]);
            right = new Vector3(up.z, 0, -up.x);
            corner = new Vector3(0.5f, 1f, 0.5f) - (right + up) * 0.5f;
        }

        static float ShadeOf(Vector3 n) => n.x * n.x * Shade[2] + n.z * n.z * Shade[4] + n.y * n.y * (n.y > 0 ? Shade[0] : Shade[1]);

        static Color32 Lit(Color32 light, float k) =>
            new Color32((byte)Mathf.Clamp(light.r * k, 0, 255), (byte)Mathf.Clamp(light.g * k, 0, 255), (byte)Mathf.Clamp(light.b * k, 0, 255), light.a);

        static void QuadTris(int start)
        {
            Tris.Add(start); Tris.Add(start + 1); Tris.Add(start + 2);
            Tris.Add(start); Tris.Add(start + 2); Tris.Add(start + 3);
        }

        /// <summary>Adds ready-made pieces to the face at hand (faceAt ...).</summary>
        static void AddPieces(MachineShapes.Quad[] pieces, int tile, float tileW)
        {
            foreach (var q in pieces)
            {
                int start = Verts.Count;
                float u = q.OwnPicture ? tile : BlockInfo.ShapeTile;
                Color32 colour = q.Glow ? new Color32(255, 255, 255, 0) : Lit(faceLight, q.Tone * ShadeOf(faceRight * q.Normal.x + faceUp * q.Normal.y + faceOut * q.Normal.z));
                Verts.Add(faceAt + faceRight * q.A.x + faceUp * q.A.y + faceOut * q.A.z);
                Verts.Add(faceAt + faceRight * q.B.x + faceUp * q.B.y + faceOut * q.B.z);
                Verts.Add(faceAt + faceRight * q.C.x + faceUp * q.C.y + faceOut * q.C.z);
                Verts.Add(faceAt + faceRight * q.D.x + faceUp * q.D.y + faceOut * q.D.z);
                Uvs.Add(new Vector2((u + q.Ta.x) * tileW, q.Ta.y)); Uvs.Add(new Vector2((u + q.Tb.x) * tileW, q.Tb.y));
                Uvs.Add(new Vector2((u + q.Tc.x) * tileW, q.Tc.y)); Uvs.Add(new Vector2((u + q.Td.x) * tileW, q.Td.y));
                Colors.Add(colour); Colors.Add(colour); Colors.Add(colour); Colors.Add(colour);
                QuadTris(start);
            }
        }

        /// <summary>Draws one visible face of a machine with depth. False: this face is a plain one.</summary>
        static bool AddShapedFace(Chunk c, BlockType type, int f, int front, BlockType beside, int x, int y, int z, int depth, int tile, float tileW)
        {
            var pieces = MachineShapes.For(type, f == 0 ? 0 : front >= 0 ? (f == front ? 2 : 3) : f < 4 ? 3 : 2);
            if (pieces == null) return false;
            FaceFrame(f, front, out var corner, out faceRight, out faceUp, out faceOut);
            faceAt = new Vector3(x, y, z) + corner;
            faceLight = Tint(c, type, 1f, x, y, z, y + Dir[f, 1], depth);
            AddPieces(pieces, tile, tileW);
            if (BlockInfo.IsCable(beside) && CableJoins(beside, type)) AddPieces(MachineShapes.Socket, tile, tileW);
            return true;
        }

        // ---- ore --------------------------------------------------------------------------------------------------

        /// <summary>The lumps on one face of an ore block. They sit on the painted ones and carry on their picture; a rich ore has more and bigger ones.</summary>
        static void AddNuggets(Chunk c, BlockType type, int f, int x, int y, int z, int depth, int sheetTile, int column, int row, float tileW)
        {
            var lumps = BlockRelief.Ore(sheetTile, column, row);
            if (lumps == null) return;
            bool rich = BlockInfo.IsRichOre(type);
            FaceFrame(f, -1, out var corner, out faceRight, out faceUp, out faceOut);
            faceAt = new Vector3(x, y, z) + corner;
            faceLight = Tint(c, type, 1f, x, y, z, y + Dir[f, 1], depth);
            float reach = rich ? 1.12f : 1f;
            const int n = BlockRelief.Sides;
            int count = Mathf.Min(lumps.Length, rich ? 7 : 4);
            var sheet = BlockAtlas.Terrain[sheetTile];
            Vector2 at0 = new Vector2(sheet.X + (column & (sheet.Span - 1)), sheet.Y + (row & (sheet.Span - 1)));
            Vector2 Uv(Vector2 p) => new Vector2((at0.x + Mathf.Clamp(p.x, 0.01f, 0.99f)) * tileW, at0.y + Mathf.Clamp(p.y, 0.01f, 0.99f));
            for (int i = 0; i < count; i++)
            {
                var lump = lumps[i];
                float high = Mathf.Clamp(lump.Radius * 0.42f, 0.028f, 0.062f) * (rich ? 1.55f : 1f);
                Vector3 At(Vector2 p, float h) => faceAt + faceRight * Mathf.Clamp(p.x, 0.005f, 0.995f) + faceUp * Mathf.Clamp(p.y, 0.005f, 0.995f) + faceOut * h;
                Vector2 Low(int k) => lump.Centre + (lump.Rim[k % n] - lump.Centre) * reach;
                Vector2 Top(int k) => lump.Centre + (lump.Rim[k % n] - lump.Centre) * (0.70f * reach);
                for (int k = 0; k < n; k++)
                {
                    Vector2 a = Low(k + 1), b = Low(k), way = ((a + b) * 0.5f - lump.Centre).normalized;
                    var colour = Lit(faceLight, 0.94f * ShadeOf((faceRight * way.x + faceUp * way.y) * 0.8f + faceOut * 0.6f));
                    int s = Verts.Count;
                    Verts.Add(At(a, 0f)); Verts.Add(At(Top(k + 1), high)); Verts.Add(At(Top(k), high)); Verts.Add(At(b, 0f));
                    Uvs.Add(Uv(Vector2.Lerp(lump.Centre, a, 0.92f))); Uvs.Add(Uv(Top(k + 1))); Uvs.Add(Uv(Top(k))); Uvs.Add(Uv(Vector2.Lerp(lump.Centre, b, 0.92f)));
                    Colors.Add(colour); Colors.Add(colour); Colors.Add(colour); Colors.Add(colour);
                    QuadTris(s);
                }
                int first = Verts.Count;
                var lid = Lit(faceLight, Mathf.Min(1.12f * ShadeOf(faceOut), 1f));
                for (int k = 0; k < n; k++) { Verts.Add(At(Top(k), high)); Uvs.Add(Uv(Top(k))); Colors.Add(lid); }
                for (int k = 1; k + 1 < n; k++) { Tris.Add(first); Tris.Add(first + k); Tris.Add(first + k + 1); }
            }
        }

        // Voltite: a few crystals growing out of the rock. It glows, and so do they.
        static void AddCrystals(int f, int x, int y, int z, int tile, float tileW)
        {
            FaceFrame(f, -1, out var corner, out faceRight, out faceUp, out faceOut);
            faceAt = new Vector3(x, y, z) + corner;
            uint h = PebbleHash(x * 7 + f, y, z);
            for (int i = 0; i < 3; i++)
            {
                float R(int shift) => ((h >> (shift + i * 5)) & 15) / 15f;
                float u = 0.2f + 0.3f * i + 0.08f * (R(0) - 0.5f), v = 0.2f + 0.6f * R(7), w = 0.05f + 0.03f * R(3), high = 0.07f + 0.09f * R(11);
                Vector3 At(float a, float b, float d) => faceAt + faceRight * a + faceUp * b + faceOut * d;
                Vector3 tip = At(u + 0.03f * (R(2) - 0.5f), v + 0.03f * (R(5) - 0.5f), high);
                Vector3[] foot = { At(u - w, v - w, 0), At(u - w, v + w, 0), At(u + w, v + w, 0), At(u + w, v - w, 0) };
                for (int k = 0; k < 4; k++)
                {
                    int s = Verts.Count; byte light = (byte)(k == 1 ? 255 : k == 2 ? 236 : k == 0 ? 222 : 205);
                    // Clockwise from outside: the foot's edge the other way round, then the tip.
                    Verts.Add(foot[(k + 1) % 4]); Verts.Add(tip); Verts.Add(foot[k]);
                    for (int j = 0; j < 3; j++) { Uvs.Add(new Vector2((tile + (j == 1 ? 0.40f : 0.36f)) * tileW, j == 1 ? 0.50f : 0.42f)); Colors.Add(new Color32(light, light, 255, 0)); }
                    Tris.Add(s); Tris.Add(s + 1); Tris.Add(s + 2);
                }
            }
        }

        // ---- torches and lanterns -----------------------------------------------------------------------------------

        /// <summary>A small upright box in the cell, in one of the ShapeArt materials.</summary>
        static void AddPiece(int x, int y, int z, float x0, float y0, float z0, float x1, float y1, float z1, int look, float tileW, bool glow = false, float tone = 1f)
        {
            for (int f = y0 <= 0f ? 2 : 0; f < 6 + (y0 <= 0f ? 1 : 0); f++)
            {
                int g = f == 6 ? 0 : f;   // standing on the ground: no underside
                int start = Verts.Count;
                Vector3 size = new Vector3(x1 - x0, y1 - y0, z1 - z0);
                Vector3 a = CornerOf(g, 0), right = CornerOf(g, 3) - a, up = CornerOf(g, 1) - a;
                float s = Mathf.Abs(Vector3.Dot(Vector3.Scale(right, size), Vector3.one)) * 32f, t = Mathf.Abs(Vector3.Dot(Vector3.Scale(up, size), Vector3.one)) * 32f;
                Color32 colour = glow ? Lit(new Color32(255, 255, 255, 0), tone) : Lit(faceLight, tone * Shade[g]);
                for (int k = 0; k < 4; k++)
                {
                    var p = Vector3.Scale(CornerOf(g, k), size);
                    Verts.Add(new Vector3(x + x0 + p.x, y + y0 + p.y, z + z0 + p.z));
                    var uv = ShapeArt.Uv(look, QuadUv[k].x * s, QuadUv[k].y * t);
                    Uvs.Add(new Vector2((BlockInfo.ShapeTile + uv.x) * tileW, uv.y));
                    Colors.Add(colour);
                }
                QuadTris(start);
            }
        }

        static void AddTorch(Chunk c, int x, int y, int z, float w)
        {
            faceLight = Tint(c, BlockType.Planks, 1f, x, y, z, y, DepthAt(c, x, y, z));
            AddPiece(x, y, z, 0.455f, 0f, 0.455f, 0.545f, 0.46f, 0.545f, ShapeArt.WoodDark, w, tone: 1.15f);
            AddPiece(x, y, z, 0.435f, 0.40f, 0.435f, 0.565f, 0.52f, 0.565f, ShapeArt.Dark, w);           // pitch-soaked cloth in an iron band
            AddPiece(x, y, z, 0.445f, 0.52f, 0.445f, 0.555f, 0.60f, 0.555f, ShapeArt.Hot, w, true);
            AddPiece(x, y, z, 0.425f, 0.54f, 0.47f, 0.50f, 0.66f, 0.55f, ShapeArt.Amber, w, true);
            AddPiece(x, y, z, 0.485f, 0.55f, 0.445f, 0.570f, 0.70f, 0.52f, ShapeArt.Amber, w, true);
            AddPiece(x, y, z, 0.472f, 0.60f, 0.472f, 0.528f, 0.78f, 0.528f, ShapeArt.HotYellow, w, true);
        }

        static void AddLantern(Chunk c, int x, int y, int z, float w)
        {
            faceLight = Tint(c, BlockType.Planks, 1f, x, y, z, y, DepthAt(c, x, y, z));
            AddPiece(x, y, z, 0.31f, 0f, 0.31f, 0.69f, 0.05f, 0.69f, ShapeArt.Dark, w, tone: 1.2f);
            AddPiece(x, y, z, 0.35f, 0.05f, 0.35f, 0.65f, 0.08f, 0.65f, ShapeArt.Steel, w);
            AddPiece(x, y, z, 0.375f, 0.08f, 0.375f, 0.625f, 0.35f, 0.625f, ShapeArt.Amber, w, true);
            AddPiece(x, y, z, 0.44f, 0.13f, 0.365f, 0.56f, 0.27f, 0.635f, ShapeArt.HotYellow, w, true);   // the flame, seen through all four panes
            AddPiece(x, y, z, 0.365f, 0.13f, 0.44f, 0.635f, 0.27f, 0.56f, ShapeArt.HotYellow, w, true);
            foreach (float a in new[] { 0.335f, 0.625f })
                foreach (float b in new[] { 0.335f, 0.625f }) AddPiece(x, y, z, a, 0.05f, b, a + 0.04f, 0.36f, b + 0.04f, ShapeArt.Dark, w, tone: 1.2f);
            AddPiece(x, y, z, 0.31f, 0.35f, 0.31f, 0.69f, 0.40f, 0.69f, ShapeArt.Steel, w);
            AddPiece(x, y, z, 0.37f, 0.40f, 0.37f, 0.63f, 0.45f, 0.63f, ShapeArt.Dark, w, tone: 1.2f);
            AddPiece(x, y, z, 0.44f, 0.45f, 0.44f, 0.56f, 0.48f, 0.56f, ShapeArt.Copper, w);
            AddPiece(x, y, z, 0.40f, 0.47f, 0.485f, 0.43f, 0.58f, 0.515f, ShapeArt.Dark, w, tone: 1.2f);   // the handle
            AddPiece(x, y, z, 0.57f, 0.47f, 0.485f, 0.60f, 0.58f, 0.515f, ShapeArt.Dark, w, tone: 1.2f);
            AddPiece(x, y, z, 0.40f, 0.58f, 0.485f, 0.60f, 0.61f, 0.515f, ShapeArt.Dark, w, tone: 1.2f);
        }

        // ---- bark ---------------------------------------------------------------------------------------------------

        /// <summary>One side of a log that can be seen: enough to raise its bark later without looking at the blocks again.</summary>
        public struct LogFace
        {
            public byte X, Z, F, Column, Row, Tile;
            public short Y;
            public Color32 Light;
        }

        static readonly List<LogFace> Logs = new List<LogFace>(512);

        static void NoteLog(int x, int y, int z, int f, int tile, int column, int row, Color32 light) =>
            Logs.Add(new LogFace { X = (byte)x, Y = (short)y, Z = (byte)z, F = (byte)f, Tile = (byte)tile, Column = (byte)(column & 15), Row = (byte)(row & 15), Light = light });

        /// <summary>The raised bark of a chunk's logs, or null if it has none.</summary>
        public static Mesh BuildBark(LogFace[] faces)
        {
            if (faces == null || faces.Length == 0) return null;
            Verts.Clear(); Uvs.Clear(); Colors.Clear(); Tris.Clear();
            float tileW = 1f / BlockInfo.TileCount;
            foreach (var log in faces)
            {
                var plates = BlockRelief.Bark(log.Tile, log.Column, log.Row);
                if (plates == null) continue;
                FaceFrame(log.F, -1, out var corner, out faceRight, out faceUp, out faceOut);
                faceAt = new Vector3(log.X, log.Y, log.Z) + corner;
                var sheet = BlockAtlas.Terrain[log.Tile];
                float tu = sheet.X + (log.Column & (sheet.Span - 1)), tv = sheet.Y + (log.Row & (sheet.Span - 1));
                for (int i = 0; i < plates.Length; i++)
                {
                    var p = plates[i];
                    float high = 0.030f + 0.010f * ((log.Column * 3 + log.Row * 5 + i * 7) % 3);
                    void Side(Vector2 a, Vector2 b, float ha, float hb, Vector2 inward, float tone)
                    {
                        // From the wood at a..b (clockwise seen from outside) up to the plate's edge.
                        int s = Verts.Count;
                        Vector3 At(Vector2 q, float h) => faceAt + faceRight * q.x + faceUp * q.y + faceOut * h;
                        Vector2 T(Vector2 q) => new Vector2((tu + Mathf.Clamp(q.x, 0.01f, 0.99f)) * tileW, tv + Mathf.Clamp(q.y, 0.01f, 0.99f));
                        Verts.Add(At(a, ha)); Verts.Add(At(a, hb)); Verts.Add(At(b, hb)); Verts.Add(At(b, ha));
                        var colour = Lit(log.Light, tone);
                        for (int k = 0; k < 4; k++) { Uvs.Add(T((k < 2 ? a : b) + inward * 0.02f)); Colors.Add(colour); }
                        QuadTris(s);
                    }
                    Vector2 lo = p.min, hi = p.max;
                    int face = Verts.Count;
                    Vector2[] round = { lo, new Vector2(lo.x, hi.y), hi, new Vector2(hi.x, lo.y) };
                    var top = Lit(log.Light, 1.06f);
                    foreach (var q in round)
                    {
                        Verts.Add(faceAt + faceRight * q.x + faceUp * q.y + faceOut * high);
                        Uvs.Add(new Vector2((tu + Mathf.Clamp(q.x, 0.002f, 0.998f)) * tileW, tv + Mathf.Clamp(q.y, 0.002f, 0.998f))); Colors.Add(top);
                    }
                    QuadTris(face);
                    Side(round[1], round[0], 0f, high, Vector2.right, 0.74f);
                    Side(round[3], round[2], 0f, high, Vector2.left, 0.62f);
                    Side(round[2], round[1], 0f, high, Vector2.down, 0.95f);
                    Side(round[0], round[3], 0f, high, Vector2.up, 0.50f);
                }
            }
            if (Verts.Count == 0) return null;
            var mesh = new Mesh { name = "Bark", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(Verts);
            for (int i = 0; i < Uvs.Count; i++) Uvs[i] = new Vector2(Uvs[i].x, Uvs[i].y / BlockAtlas.Rows);
            mesh.SetUVs(0, Uvs); mesh.SetColors(Colors); mesh.SetTriangles(Tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>White under the light in front of a block's face, for things that are not in the chunk's mesh (Machines/MachineMotion.cs).</summary>
        public static Color32 LightAt(Chunk c, int x, int y, int z, int f)
        {
            int ny = y + Dir[f, 1];
            return Tint(c, BlockType.Planks, 1f, x, y, z, ny, DepthAt(c, x + Dir[f, 0], ny, z + Dir[f, 2]));
        }
    }
}
