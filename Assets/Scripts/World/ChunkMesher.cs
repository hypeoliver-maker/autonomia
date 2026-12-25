using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Autonomia
{
    /// <summary>
    /// Turns a chunk's blocks into one mesh with two parts: submesh 0 is solid blocks (only faces
    /// that touch air or water), submesh 1 is see-through water (only faces that touch air).
    /// </summary>
    public static partial class ChunkMesher
    {
        const int S = Chunk.S;

        /// <summary>What one mesh is put together in. Every thread has its own, so the workers (ChunkWorkers.cs) can build side by side.</summary>
        internal sealed class Scratch
        {
            public readonly List<Vector3> Verts = new List<Vector3>(8192), ShardPts = new List<Vector3>(16);
            public readonly List<Vector2> Uvs = new List<Vector2>(8192);
            public readonly List<Color32> Colors = new List<Color32>(8192);
            public readonly List<int> Tris = new List<int>(16384), WaterTris = new List<int>(4096);
            public readonly List<LogFace> Logs = new List<LogFace>(512);
            public readonly List<Vector3> Rise = new List<Vector3>();     // empty, or one for every corner: how moving liquid glides (LiquidSurface.cs)
            public Bounds Box;
            public void Clear() { Verts.Clear(); Uvs.Clear(); Colors.Clear(); Tris.Clear(); WaterTris.Clear(); Logs.Clear(); Rise.Clear(); }
            public readonly float[] WireLo = new float[3], WireHi = new float[3], WireP = new float[3];
            public readonly Vector3[] RingA = new Vector3[SpikeSides], RingB = new Vector3[SpikeSides];
        }
        [System.ThreadStatic] static Scratch scratch;
        static Scratch My => scratch ??= new Scratch();
        static List<Vector3> Verts => My.Verts;
        static List<Vector2> Uvs => My.Uvs;
        static List<Color32> Colors => My.Colors;
        static List<int> Tris => My.Tris;
        static List<int> WaterTris => My.WaterTris;
        static List<LogFace> Logs => My.Logs;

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

        static BlockType Neighbour(Chunk c, Around world, int x, int y, int z)
        {
            if (y < 0) return BlockType.Stone;      // nothing is drawn under the world
            if (y >= Chunk.H) return BlockType.Air;
            if (x >= 0 && x < S && z >= 0 && z < S)
                return (BlockType)c.Blocks[Chunk.Index(x, y, z)];
            return world.GetBlock(c.X * S + x, y, c.Z * S + z);
        }

        static Chunk NeighbourChunk(Around world, int cx, int cz)
        {
            if (cx < 0 || cz < 0 || cx >= WorldSettings.ChunksPerSide || cz >= WorldSettings.ChunksPerSide) return null;
            return world.GetChunk(cx, cz);
        }

        static bool OpenAt(Chunk n, int y) => n == null || n.Open[y];

        // Cave light per stone layer: warm and dim in soft stone, cold in regular stone, deep violet and
        // darkest in hard stone. Faces get this tint by how far under the ground the open side is.
        // The vertex alpha says how much sky reaches the face (1 = open sky, 0 = deep cave or glowing):
        // the voxel shaders only apply the night darkening that much, so caves are equally dark day and night.
        static readonly Color SoftCave = new Color(0.25f, 0.225f, 0.20f);
        static readonly Color RegularCave = new Color(0.145f, 0.18f, 0.23f);
        static readonly Color HardCave = new Color(0.13f, 0.11f, 0.18f);
        static readonly Color RichGlint = new Color(1.35f, 1.12f, 0.70f);

        /// <summary>How far under the ground (as generated) the open space at (nx, ny, nz) is.</summary>
        static int DepthAt(Chunk c, int nx, int ny, int nz) => c.GroundAt(Mathf.Clamp(nx, -1, S), Mathf.Clamp(nz, -1, S)) - ny;

        /// <summary>The light on something small that stands in this cell and is drawn elsewhere (Nature/GrassField.cs): white under the sky, dim below the ground; alpha = how much sky.</summary>
        internal static Color32 SmallLight(Chunk c, int x, int y, int z)
        {
            int depth = DepthAt(c, x, y, z);
            return depth < 1 ? new Color32(255, 255, 255, 255) : Tint(c, BlockType.Stone, 1f, x, y, z, y, depth);
        }

        static Color32 FaceColour(Chunk c, BlockType type, int f, int x, int y, int z, int ny, int depth) => Tint(c, type, Shade[f], x, y, z, ny, depth);

        static Color32 Tint(Chunk c, BlockType type, float shade, int x, int y, int z, int ny, int depth)
        {
            if (BlockInfo.Glows(type)) return new Color32(255, 255, 255, 0);
            // Rich ore (one block in some veins): a warm golden glint that stays bright even in a dark cave.
            bool rich = BlockInfo.IsRichOre(type);
            if (depth < 1)
            {
                if (rich)
                {
                    Color g = RichGlint * shade;
                    return new Color32((byte)Mathf.Clamp(Mathf.RoundToInt(g.r * 255f), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(g.g * 255f), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(g.b * 255f), 0, 255), 255);
                }
                byte sh = (byte)Mathf.Clamp(Mathf.RoundToInt(shade * 255f), 0, 255);
                return new Color32(sh, sh, sh, 255);
            }
            int col = Mathf.Clamp(x, 0, S - 1) + Mathf.Clamp(z, 0, S - 1) * S;
            Color tint = ny >= c.SoftBottom[col] ? SoftCave : ny >= c.HardTop[col] ? RegularCave : HardCave;
            float under = Mathf.SmoothStep(0f, 1f, depth / 6f);
            if (type == BlockType.RuinBrick)
            {
                tint = new Color(0.135f, 0.165f, 0.18f);
                under = Mathf.Max(under, 0.92f);
            }
            Color lit = Color.Lerp(Color.white, tint, rich ? under * 0.45f : under) * shade;
            if (rich) lit *= RichGlint;
            byte sky = (byte)Mathf.RoundToInt((1f - under) * 255f);
            return new Color32((byte)Mathf.Clamp(Mathf.RoundToInt(lit.r * 255f), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(lit.g * 255f), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(lit.b * 255f), 0, 255), sky);
        }

        // Soft contact shade where a floor meets a wall. Read the four cardinal
        // neighbours only, matching the chunks invalidated by boundary edits.
        static int FloorEdges(Chunk c, Around world, int x, int y, int z)
        {
            int mask = 0;
            if (BlockInfo.IsOpaque(Neighbour(c, world, x - 1, y, z))) mask |= 1;
            if (BlockInfo.IsOpaque(Neighbour(c, world, x + 1, y, z))) mask |= 2;
            if (BlockInfo.IsOpaque(Neighbour(c, world, x, y, z - 1))) mask |= 4;
            if (BlockInfo.IsOpaque(Neighbour(c, world, x, y, z + 1))) mask |= 8;
            return mask;
        }

        static Color32 Contact(Color32 colour, int edges, int corner)
        {
            int sides = (edges >> (corner < 2 ? 0 : 1)) & 1;
            sides += (edges >> (corner == 0 || corner == 3 ? 2 : 3)) & 1;
            if (sides == 0) return colour;
            int light = sides == 1 ? 204 : 168;
            return new Color32((byte)(colour.r * light / 256), (byte)(colour.g * light / 256),
                (byte)(colour.b * (light + 7) / 256), colour.a);
        }

        // Only exposed ground gets a leaf shadow. A short scan within this column
        // is rebuilt automatically when leaves grow or fall, including at a chunk edge.
        static int LeafCover(Chunk c, int x, int y, int z, int top)
        {
            int layers = 0;
            int end = Mathf.Min(top, y + 12);
            for (int h = y + 1; h <= end; h++)
            {
                if (!BlockInfo.IsLeaves((BlockType)c.Blocks[Chunk.Index(x, h, z)])) continue;
                if (++layers == 4) break;
            }
            return layers;
        }

        static Color32 UnderLeaves(Color32 colour, int layers, int wx, int wz)
        {
            // Shared world-space corners give soft pools of light between the trees.
            uint h = Noise.Mix(unchecked((uint)wx * 73856093u ^ (uint)wz * 19349663u));
            int shade = 256 - (12 + (int)(h & 15)) * layers;
            return new Color32((byte)(colour.r * shade / 256),
                (byte)(colour.g * (shade + layers * 2) / 256),
                (byte)(colour.b * (shade + layers * 6) / 256), colour.a);
        }

        /// <summary>Builds the mesh with only the surface (no caves). Used when nobody is looking.</summary>
        /// <summary>Everything flat, as it was before the 3D details: only for the speed check (ShapeShot.cs), which compares the two.</summary>
        internal static bool Flat;

        public static Mesh Build(Chunk c, VoxelWorld world) => Build(c, world, Chunk.H, Chunk.H);

        /// <summary>
        /// A loose stone lying on the block below (flint, iron pebble), like Vintage Story's: a chunky lump with a
        /// smaller knob on top and a chip or two beside it. Each one has its own size, spot and texture patch, so
        /// a field of them does not look like a grid. The texture is sampled at block scale (no squashed picture).
        /// </summary>
        static uint PebbleHash(int x, int y, int z) => Noise.Mix((uint)(x * 73856093) ^ (uint)(y * 19349663) ^ (uint)(z * 83492791));

        /// <summary>
        /// The main lump of a loose stone: corner (ox, oz) and size w × ht × d inside its cell. x and z are the
        /// cell's coordinates inside its chunk (BreakEffects fits the cracks to this).
        /// </summary>
        public static void PebbleLump(BlockType type, int x, int y, int z, out float ox, out float oz, out float w, out float d, out float ht)
        {
            uint h = PebbleHash(x, y, z);
            float R(int shift) => ((h >> shift) & 0xF) / 15f;
            if (type == BlockType.FlintPebble)
            {
                // the main shard's footprint (BreakEffects stretches the height by 1.45, so give it back)
                FlintShard(x, y, z, ShardPts);
                float x0 = 1f, x1 = 0f, z0 = 1f, z1 = 0f, top = 0f;
                foreach (var p in ShardPts)
                {
                    x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x); z0 = Mathf.Min(z0, p.z); z1 = Mathf.Max(z1, p.z); top = Mathf.Max(top, p.y);
                }
                ox = x0; oz = z0; w = x1 - x0; d = z1 - z0; ht = top / 1.45f;
                return;
            }
            bool iron = type == BlockType.IronPebble;
            w = (iron ? 0.24f : 0.30f) + R(0) * 0.10f; d = (iron ? 0.22f : 0.26f) + R(4) * 0.10f;
            ht = (iron ? 0.15f : 0.13f) + R(8) * 0.06f;
            ox = 0.12f + R(12) * (0.76f - w); oz = 0.12f + R(16) * (0.76f - d);
        }

        static void AddAnvil(int x, int y, int z, float tileW, float pad)
        {
            void Part(float left, float right, float bottom, float top, float width, int band)
            {
                AddBox(BlockType.Anvil,x,y,z,left,bottom,.5f-width/2,right,top,.5f+width/2,
                    tileW,pad,vMin:band*.25f+.008f,vMax:(band+1)*.25f-.008f);
            }
            Part(.08f,.81f,0,.12f,.62f,1);
            Part(.12f,.77f,.12f,.18f,.57f,0);
            Part(.19f,.70f,.18f,.25f,.48f,1);
            Part(.25f,.64f,.25f,.34f,.38f,0);
            Part(.30f,.59f,.34f,.57f,.30f,1);
            Part(.29f,.60f,.39f,.425f,.32f,3);
            Part(.23f,.65f,.57f,.66f,.36f,0);
            Part(.13f,.71f,.66f,.73f,.42f,1);
            Part(.04f,.73f,.73f,.88f,.46f,0);
            Part(.035f,.735f,.88f,.94f,.47f,2);
            // A squared heel on the left and a stepped forging horn on the right.
            for (int i=0;i<5;i++)
            {
                float a=.73f+i*.052f;
                Part(a,a+.052f,.742f+i*.036f,.936f,.385f-.079f*i,i==4?2:0);
            }
            for (int i=0;i<2;i++)
            for (int j=0;j<2;j++)
            {
                float a=.14f+.53f*i,b=.25f+.45f*j;
                AddBox(BlockType.Anvil,x,y,z,a,.18f,b,a+.065f,.21f,b+.05f,tileW,pad,vMin:.54f,vMax:.70f);
            }
        }

        static List<Vector3> ShardPts => My.ShardPts;

        /// <summary>
        /// A flint flake (Oliver's reference: knapped flint blades): one thin, flat, sharp piece lying on the ground,
        /// long and narrow with a pointed tip a little to one side, a slanted butt and razor edges. It rises only
        /// slightly to a ridge down its length (the scar where the last flake came off). Fills 'pts' with the 7
        /// base corners (y = 0, going round) and then the 2 ridge points, all inside the cell (0..1).
        /// </summary>
        static void FlintShard(int x, int y, int z, List<Vector3> pts)
        {
            uint h = Noise.Mix(PebbleHash(x, y, z));
            float R(int shift) => ((h >> shift) & 0xF) / 15f;
            float len = 0.50f + R(0) * 0.18f, wid = 0.18f + R(4) * 0.08f, ht = 0.035f + R(8) * 0.02f;
            float yaw = R(12) * Mathf.PI * 2f + R(16) * 0.4f;
            float cx = 0.5f + (R(20) - 0.5f) * 0.14f, cz = 0.5f + (R(24) - 0.5f) * 0.14f;
            float side = (h & 1) == 0 ? 1f : -1f;   // which side the tip leans to (mirror image)
            pts.Clear();
            float cs = Mathf.Cos(yaw), sn = Mathf.Sin(yaw);
            void P(float u, float v, float py)
            {
                u *= len; v *= wid * side;
                pts.Add(new Vector3(Mathf.Clamp(cx + u * cs - v * sn, 0.02f, 0.98f), py, Mathf.Clamp(cz + u * sn + v * cs, 0.02f, 0.98f)));
            }
            float j(int s) => (R(s) - 0.5f) * 0.14f;   // a little wobble on each corner
            // base, going round from the tip: a pointed tip off to one side, long nearly straight edges, a slanted butt
            P(0.50f, 0.18f + j(1), 0f);
            P(0.20f + j(3), 0.50f, 0f);
            P(-0.30f + j(5), 0.42f + j(7), 0f);
            P(-0.50f, 0.08f + j(9), 0f);
            P(-0.40f + j(11), -0.46f, 0f);
            P(0.04f + j(13), -0.50f, 0f);
            P(0.34f + j(15), -0.16f + j(17), 0f);
            // the ridge runs down the length, a little off the middle, highest near the butt
            float off = 0.04f + R(18) * 0.12f;
            P(0.30f, off + 0.04f, ht * 0.8f);
            P(-0.30f, off, ht);
        }

        /// <summary>The faces of a flint flake: each base edge slopes up to the ridge point over its end.</summary>
        static void AddFlintShard(int x, int y, int z, float tileW, float pad)
        {
            FlintShard(x, y, z, ShardPts);
            Vector3 r0 = ShardPts[7], r1 = ShardPts[8];
            // base corners 0, 1 and 6 (the tip half) rise to r0, the rest to r1
            Vector3 Top(int i) => i == 0 || i == 1 || i == 6 ? r0 : r1;
            Vector3 mid = Vector3.zero;
            for (int i = 0; i < 7; i++) mid += ShardPts[i];
            mid = mid / 7f - Vector3.up * 0.05f;   // below the flake, so every top facet faces out
            // each flake has its own shade, from pale grey-brown to nearly black, like a pile of real flint
            uint h = Noise.Mix(PebbleHash(x, y, z) ^ 0x5bd1e995u);
            CurTint = 0.30f + ((h >> 4) & 0xF) / 15f * 0.70f;
            int tile = BlockInfo.Tile(BlockType.FlintPebble, 0);
            for (int i = 0; i < 7; i++)
            {
                Vector3 a = ShardPts[i], b = ShardPts[(i + 1) % 7], ta = Top(i), tb = Top((i + 1) % 7);
                Facet(a, b, tb, mid, tile, tileW, pad);
                if (ta != tb) Facet(a, tb, ta, mid, tile, tileW, pad);
            }
        }

        /// <summary>One flat triangle of a flake, turned to face outward, shaded by its slope, textured from above.</summary>
        static void Facet(Vector3 a, Vector3 b, Vector3 c, Vector3 mid, int tile, float tileW, float pad)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-10f) return;
            n.Normalize();
            if (Vector3.Dot(n, (a + b + c) / 3f - mid) < 0f) { var t = b; b = c; c = t; n = -n; }
            // light from above and one side: the two slopes of the ridge differ, so the edges read as sharp
            float light = Mathf.Clamp(0.62f + 0.38f * Mathf.Max(0f, n.y) + 0.45f * n.x - 0.25f * n.z, 0.45f, 1f) * CurTint;
            byte sh = (byte)Mathf.RoundToInt(Mathf.Clamp01(light) * 255f);
            var col = new Color32(sh, sh, sh, 255);
            void Corner(Vector3 p)
            {
                Verts.Add(new Vector3(CurX + p.x, CurY + p.y, CurZ + p.z));
                Uvs.Add(new Vector2((tile + pad + Mathf.Clamp01(p.x) * (1f - 2f * pad)) * tileW, pad + Mathf.Clamp01(p.z) * (1f - 2f * pad)));
                Colors.Add(col);
            }
            int start = Verts.Count;
            Corner(a); Corner(b); Corner(c);
            Tris.Add(start); Tris.Add(start + 1); Tris.Add(start + 2);
        }

        [System.ThreadStatic] static int CurX, CurY, CurZ;   // the cell AddFlintShard is building in (Facet adds it to every corner)
        [System.ThreadStatic] static float CurTint;     // this flake's shade

        static void AddPebble(BlockType type, int x, int y, int z, float tileW, float pad)
        {
            if (type == BlockType.FlintPebble)
            {
                CurX = x; CurY = y; CurZ = z;
                AddFlintShard(x, y, z, tileW, pad);
                return;
            }
            uint h = PebbleHash(x, y, z);
            float R(int shift) => ((h >> shift) & 0xF) / 15f;   // 0..1 from four bits of the hash
            PebbleLump(type, x, y, z, out float ox, out float oz, out float w, out float d, out float ht);
            Lump(type, x, y, z, ox, 0f, oz, ox + w, ht, oz + d, R(20), tileW, pad);
            // a smaller knob on top, off to one side
            float kw = w * 0.78f, kd = d * 0.74f, kx = ox + R(24) * (w - kw), kz = oz + R(28) * (d - kd);
            Lump(type, x, y, z, kx, ht, kz, kx + kw, ht + ht * 0.3f, kz + kd, R(2), tileW, pad);
            // a chip or two lying nearby
            int chips = 1 + (int)((h >> 30) & 1);
            for (int i = 0; i < chips; i++)
            {
                float s = 0.07f + R(6 + i * 9) * 0.05f;
                float cx = R(10 + i * 7) < 0.5f ? ox - s - 0.03f : ox + w + 0.03f;
                float cz = oz + R(14 + i * 5) * d;
                cx = Mathf.Clamp(cx, 0.02f, 0.98f - s); cz = Mathf.Clamp(cz, 0.02f, 0.98f - s);
                Lump(type, x, y, z, cx, 0f, cz, cx + s, s * 0.8f, cz + s, R(18 + i * 3), tileW, pad);
            }
        }

        static void Lump(BlockType type, int x, int y, int z, float x0, float y0, float z0, float x1, float y1, float z1, float patch, float tileW, float pad)
        {
            // one patch of the tile, as big as the lump is (so every face shows the stone at block scale)
            float su = Mathf.Max(x1 - x0, z1 - z0), sv = Mathf.Max(y1 - y0, z1 - z0);
            float u = patch * (1f - su), v = 0.05f + (1f - patch) * (0.9f - sv);
            AddBox(type, x, y, z, x0, y0, z0, x1, y1, z1, tileW, pad, 0f, 0, u, u + su, v, v + sv);
        }

        /// <summary>A small box inside the block cell (from x0,y0,z0 to x1,y1,z1, all 0..1).</summary>
        // For every face of a box, which axis the picture's u and v run along, and whether they run with the axis (+1) or against it (-1).
        static readonly int[] FaceUAxis = new int[6], FaceVAxis = new int[6], FaceUSign = new int[6], FaceVSign = new int[6];
        static bool faceAxesKnown;

        static void LearnFaceAxes()
        {
            for (int f = 0; f < 6; f++)
                for (int i = 0; i < 3; i++)
                {
                    int du = Corners[f, 3, i] - Corners[f, 0, i], dv = Corners[f, 1, i] - Corners[f, 0, i];
                    if (du != 0) { FaceUAxis[f] = i; FaceUSign[f] = du; }
                    if (dv != 0) { FaceVAxis[f] = i; FaceVSign[f] = dv; }
                }
            faceAxesKnown = true;
        }

        /// <summary>
        /// 'crop' (frame pipes): bit 2a cuts the picture's rim at the low end of axis a (0 x, 1 y, 2 z), bit 2a + 1 at the high end.
        /// A pipe leaves the rim off where it carries on into the next box, so a straight pipe is four clean rails, not a chain of cubes.
        /// </summary>
        static void AddBox(BlockType type, int x, int y, int z, float x0, float y0, float z0, float x1, float y1, float z1, float tileW, float pad, float inset = 0f, int skipFaces = 0, float uMin = 0f, float uMax = 1f, float vMin = 0f, float vMax = 1f, int crop = 0)
        {
            int tile = BlockInfo.Tile(type, 0);
            if (crop != 0 && !faceAxesKnown) LearnFaceAxes();
            const float Rim = 3f / 32f;   // the width of the rim in the pipe pictures
            for (int f = 0; f < 6; f++)
            {
                if ((skipFaces & (1 << f)) != 0) continue;
                // 'inset' samples only the middle of the tile, so a thin cable shows the strand, not a squashed picture.
                float fuMin = uMin, fuMax = uMax, fvMin = vMin, fvMax = vMax;
                if (crop != 0)
                {
                    int ua = FaceUAxis[f], va = FaceVAxis[f];
                    bool lowU = (crop & (1 << (2 * ua + (FaceUSign[f] > 0 ? 0 : 1)))) != 0, highU = (crop & (1 << (2 * ua + (FaceUSign[f] > 0 ? 1 : 0)))) != 0;
                    bool lowV = (crop & (1 << (2 * va + (FaceVSign[f] > 0 ? 0 : 1)))) != 0, highV = (crop & (1 << (2 * va + (FaceVSign[f] > 0 ? 1 : 0)))) != 0;
                    if (lowU) fuMin += Rim * (uMax - uMin);
                    if (highU) fuMax -= Rim * (uMax - uMin);
                    if (lowV) fvMin += Rim * (vMax - vMin);
                    if (highV) fvMax -= Rim * (vMax - vMin);
                }
                float p = pad + inset;
                float pu = p * (fuMax - fuMin), pv = p * (fvMax - fvMin);
                float u0 = (tile + fuMin) * tileW + pu * tileW, u1 = (tile + fuMax) * tileW - pu * tileW;
                float vMin_ = fvMin, vMax_ = fvMax;
                if (f == 1 && y0 <= 0f) continue; // bottom: lies on the ground
                byte sh = (byte)Mathf.RoundToInt(Shade[f] * 255f);
                // Light sources shine at full brightness (alpha 0 = no night darkening), like lava.
                var col = BlockInfo.Glows(type) ? new Color32(255, 255, 255, 0) : new Color32(sh, sh, sh, 255);
                int start = Verts.Count;
                for (int k = 0; k < 4; k++)
                {
                    float cx = Corners[f, k, 0] == 1 ? x1 : x0;
                    float cy = Corners[f, k, 1] == 1 ? y1 : y0;
                    float cz = Corners[f, k, 2] == 1 ? z1 : z0;
                    Verts.Add(new Vector3(x + cx, y + cy, z + cz));
                    Uvs.Add(new Vector2(Mathf.Lerp(u0, u1, QuadUv[k].x), Mathf.Lerp(vMin_ + pv, vMax_ - pv, QuadUv[k].y)));
                    Colors.Add(col);
                }
                var tris = BlockInfo.IsFramePipe(type) ? WaterTris : Tris;
                tris.Add(start); tris.Add(start + 1); tris.Add(start + 2);
                tris.Add(start); tris.Add(start + 2); tris.Add(start + 3);
            }
        }

        /// <summary>
        /// The tree tap: a copper spout that comes out of the rubber log, bends down and drips into a gray
        /// bucket that hangs below it, with a little sap in the bottom. Turned to face away from the log.
        /// </summary>
        static void AddTap(Chunk c, Around world, BlockType type, int x, int y, int z, float tileW, float pad)
        {
            int dx = 0, dz = -1;   // direction from the tap to the log
            var pos = new Vector3Int(c.X * S + x, y, c.Z * S + z);
            var support = Machines.Instance?.TapOffset(pos) ?? Vector3Int.zero;
            if (support.y == 0 && support.sqrMagnitude == 1) { dx = support.x; dz = support.z; }
            else if (Neighbour(c, world, x + 1, y, z) == BlockType.RubberLog) { dx = 1; dz = 0; }
            else if (Neighbour(c, world, x - 1, y, z) == BlockType.RubberLog) { dx = -1; dz = 0; }
            else if (Neighbour(c, world, x, y, z + 1) == BlockType.RubberLog) { dx = 0; dz = 1; }
            // a = sideways across the log face, d = how far out of the log (0 = against the log)
            void B(float a0, float a1, float d0, float d1, float y0, float y1, int swatch)
            {
                // The mount starts at the shared boundary and extends away from it.
                float ox = dx, oz = dz, px = -oz, pz = ox;
                float X0 = 0.5f + px * (a0 - 0.5f) + ox * (0.5f - d0), Z0 = 0.5f + pz * (a0 - 0.5f) + oz * (0.5f - d0);
                float X1 = 0.5f + px * (a1 - 0.5f) + ox * (0.5f - d1), Z1 = 0.5f + pz * (a1 - 0.5f) + oz * (0.5f - d1);
                float uLo = (swatch & 1) * 0.5f, vLo = (swatch & 2) != 0 ? 0f : 0.5f;   // 0 spout, 1 bucket, 2 rim, 3 sap
                AddBox(type, x, y, z, Mathf.Min(X0, X1), y0, Mathf.Min(Z0, Z1), Mathf.Max(X0, X1), y1, Mathf.Max(Z0, Z1), tileW, pad, 0.04f, 0, uLo, uLo + 0.5f, vLo, vLo + 0.5f);
            }
            const float t = 0.035f;
            // spout: a plate on the log, a pipe out, a bend down and a nozzle
            B(0.40f, 0.60f, 0f, 0.05f, 0.62f, 0.86f, 0);
            B(0.45f, 0.55f, 0.05f, 0.36f, 0.68f, 0.78f, 0);
            B(0.45f, 0.55f, 0.28f, 0.36f, 0.56f, 0.78f, 0);
            B(0.47f, 0.53f, 0.30f, 0.34f, 0.50f, 0.56f, 2);
            // bucket on a hook: floor, four walls, a rim and the sap inside
            const float a0 = 0.25f, a1 = 0.75f, d0 = 0.10f, d1 = 0.60f, b0 = 0.02f, b1 = 0.46f;
            B(a0, a1, d0, d1, b0, b0 + t, 1);
            B(a0, a0 + t, d0, d1, b0, b1, 1);
            B(a1 - t, a1, d0, d1, b0, b1, 1);
            B(a0 + t, a1 - t, d0, d0 + t, b0, b1, 1);
            B(a0 + t, a1 - t, d1 - t, d1, b0, b1, 1);
            B(a0 - 0.015f, a1 + 0.015f, d0 - 0.015f, d0 + 0.02f, b1 - 0.03f, b1 + 0.02f, 2);
            B(a0 - 0.015f, a1 + 0.015f, d1 - 0.02f, d1 + 0.015f, b1 - 0.03f, b1 + 0.02f, 2);
            B(a0 + t, a1 - t, d0 + t, d1 - t, b0 + t, 0.17f, 3);
            B(0.47f, 0.53f, 0.05f, 0.30f, b1 - 0.02f, b1 + 0.02f, 2);   // the hook from the log
        }

        /// <summary>
        /// Automatic tree tap: a clamp and a copper spout on the log, a closed steel canister with a gauge of liquid rubber,
        /// and a short pipe from the canister to every waterproof pipe, tank or extractor next to it.
        /// </summary>
        static void AddAutoTap(Chunk c, Around world, BlockType type, int x, int y, int z, float tileW, float pad)
        {
            int dx = 0, dz = -1;   // direction from the tap to the log
            var support = Machines.Instance?.TapOffset(new Vector3Int(c.X * S + x, y, c.Z * S + z)) ?? Vector3Int.zero;
            if (support.y == 0 && support.sqrMagnitude == 1) { dx = support.x; dz = support.z; }
            else if (Neighbour(c, world, x + 1, y, z) == BlockType.RubberLog) { dx = 1; dz = 0; }
            else if (Neighbour(c, world, x - 1, y, z) == BlockType.RubberLog) { dx = -1; dz = 0; }
            else if (Neighbour(c, world, x, y, z + 1) == BlockType.RubberLog) { dx = 0; dz = 1; }
            // Swatches of the tile (Machines/RubberArt.cs): 0 steel, 1 copper, 2 dark iron, 3 liquid rubber.
            void Box(float x0, float y0, float z0, float x1, float y1, float z1, int swatch)
            {
                float u = (swatch & 1) * 0.5f, v = (swatch & 2) != 0 ? 0f : 0.5f;
                AddBox(type, x, y, z, x0, y0, z0, x1, y1, z1, tileW, pad, 0.04f, 0, u, u + 0.5f, v, v + 0.5f);
            }
            // a = sideways across the log face, d = how far out of the log (0 = against the log)
            void B(float a0, float a1, float d0, float d1, float y0, float y1, int swatch)
            {
                float X0 = 0.5f - dz * (a0 - 0.5f) + dx * (0.5f - d0), Z0 = 0.5f + dx * (a0 - 0.5f) + dz * (0.5f - d0);
                float X1 = 0.5f - dz * (a1 - 0.5f) + dx * (0.5f - d1), Z1 = 0.5f + dx * (a1 - 0.5f) + dz * (0.5f - d1);
                Box(Mathf.Min(X0, X1), y0, Mathf.Min(Z0, Z1), Mathf.Max(X0, X1), y1, Mathf.Max(Z0, Z1), swatch);
            }
            B(0.30f, 0.70f, 0f, 0.06f, 0.66f, 0.96f, 2);          // clamp on the log
            B(0.44f, 0.56f, 0.06f, 0.56f, 0.78f, 0.90f, 1);       // spout out of the log
            B(0.44f, 0.56f, 0.44f, 0.56f, 0.70f, 0.78f, 1);       // ... and down into the canister
            B(0.28f, 0.72f, 0.28f, 0.72f, 0.24f, 0.70f, 0);       // canister
            B(0.25f, 0.75f, 0.25f, 0.75f, 0.64f, 0.71f, 2);       // its lid
            B(0.25f, 0.75f, 0.25f, 0.75f, 0.23f, 0.29f, 2);       // its foot
            B(0.44f, 0.56f, 0.72f, 0.735f, 0.33f, 0.60f, 3);      // gauge
            B(0.265f, 0.28f, 0.44f, 0.56f, 0.33f, 0.60f, 3);
            B(0.72f, 0.735f, 0.44f, 0.56f, 0.33f, 0.60f, 3);
            for (int f = 0; f < 6; f++)
            {
                var n = Neighbour(c, world, x + Dir[f, 0], y + Dir[f, 1], z + Dir[f, 2]);
                if (n != BlockType.FluidPipe && n != BlockType.FluidTank && !Machines.IsExtractor(n)) continue;
                const float lo = 0.38f, hi = 0.62f;
                float x0 = lo, y0 = lo, z0 = lo, x1 = hi, y1 = hi, z1 = hi;
                if (Dir[f, 0] > 0) x1 = 1f; else if (Dir[f, 0] < 0) x0 = 0f;
                if (Dir[f, 1] > 0) y1 = 1f; else if (Dir[f, 1] < 0) y0 = 0.001f;
                if (Dir[f, 2] > 0) z1 = 1f; else if (Dir[f, 2] < 0) z0 = 0f;
                Box(x0, y0, z0, x1, y1, z1, 1);
            }
        }

        /// <summary>Does a cable or pipe at this cell join the block at (nx, ny, nz)?</summary>
        internal static bool CableJoins(BlockType self, BlockType other)
        {
            if (BlockInfo.IsItemPipe(self))
                return BlockInfo.IsItemPipe(other) || other == BlockType.ItemPump || PipeRouting.Compatible(other);
            if (self == BlockType.FluidPipe)
                return other == BlockType.FluidPipe || other == BlockType.FluidPump || other == BlockType.FluidTank ||
                       other == BlockType.GroundPump || Machines.IsRefinery(other) ||
                       other == BlockType.AutoTreeTap || Machines.IsExtractor(other);
            return BlockInfo.IsCable(other) && !BlockInfo.IsPipe(other) || Machines.IsPowerBlock(other);
        }

        /// <summary>A thin cable: a small core plus an arm toward every neighbour it joins (like Tekkit's cables).</summary>
        static void AddCable(Chunk c, Around world, BlockType type, int x, int y, int z, float tileW, float pad)
        {
            if (!BlockInfo.IsFramePipe(type)) { AddWire(c, world, type, x, y, z, tileW, pad); return; }
            float lo = ThinShape.LoOf(type), hi = 1f - lo, inset = 0f;   // the same numbers aiming uses (Machines/ThinShape.cs)
            bool pipe = true;
            int joins = 0;
            var facing = ThinShape.FacingOf(type, new Vector3Int(c.X * S + x, y, c.Z * S + z));
            for (int f = 0; f < 6; f++)
            {
                if (!ThinShape.Joins(type, Neighbour(c, world, x + Dir[f, 0], y + Dir[f, 1], z + Dir[f, 2]), f, facing)) continue;
                joins |= 1 << f;
                float ax0 = lo, ay0 = lo, az0 = lo, ax1 = hi, ay1 = hi, az1 = hi;
                switch (f)
                {
                    case 0: ay0 = hi; ay1 = 1f; break;
                    case 1: ay0 = 0f; ay1 = lo; break;
                    case 2: ax0 = hi; ax1 = 1f; break;
                    case 3: ax0 = 0f; ax1 = lo; break;
                    case 4: az0 = hi; az1 = 1f; break;
                    default: az0 = 0f; az1 = lo; break;
                }
                // An arm carries on at both ends (into the core, into the next pipe): no rim there.
                AddBox(type, x, y, z, ax0, ay0, az0, ax1, ay1, az1, tileW, pad, inset, pipe ? 3 << (f & ~1) : 0, crop: type == BlockType.FluidPipe ? 0 : 3 << (2 * FaceAxis(f)));
            }
            // The core carries on toward every arm: no rim on that side.
            int coreCrop = 0;
            if (type != BlockType.FluidPipe)
                for (int f = 0; f < 6; f++)
                    if ((joins & (1 << f)) != 0) coreCrop |= 1 << (2 * FaceAxis(f) + ((f & 1) == 0 ? 1 : 0));
            AddBox(type, x, y, z, lo, lo, lo, hi, hi, hi, tileW, pad, inset, pipe ? joins : 0, crop: coreCrop);
            // The valve pipe shows which way it lets items through: a solid arrow from its middle toward its front.
            if (type == BlockType.ValvePipe && facing != Vector3Int.zero)
            {
                int a = facing.x != 0 ? 0 : facing.y != 0 ? 1 : 2;
                float s = facing.x + facing.y + facing.z > 0 ? 1f : -1f;
                void Part(float along0, float along1, float half)
                {
                    float p0 = Mathf.Min(0.5f + s * along0, 0.5f + s * along1), p1 = Mathf.Max(0.5f + s * along0, 0.5f + s * along1);
                    var mn = new Vector3(0.5f - half, 0.5f - half, 0.5f - half);
                    var mx = new Vector3(0.5f + half, 0.5f + half, 0.5f + half);
                    mn[a] = p0; mx[a] = p1;
                    AddBox(type, x, y, z, mn.x, mn.y, mn.z, mx.x, mx.y, mx.z, tileW, pad, 0f, 0, 0.4f, 0.6f, 0.4f, 0.6f);
                }
                Part(0f, 0.2f, 0.045f);        // shaft
                Part(0.10f, 0.19f, 0.11f);     // head
            }
        }

        /// <summary>Axis a face looks along, in x, y, z order (0 = x, 1 = y, 2 = z).</summary>
        static int FaceAxis(int f) => f < 2 ? 1 : f < 4 ? 0 : 2;

        static float[] WireLo => My.WireLo;
        static float[] WireHi => My.WireHi;
        static float[] WireP => My.WireP;

        /// <summary>
        /// A wire: a thin core plus an arm toward every neighbour it joins. The sides read the tile with x
        /// running along the wire, taken from the position in the cell, so the wrapping runs on unbroken from
        /// block to block; y runs across it. A dead end shows the cut end (a small square at the bottom of the
        /// tile, see BlockAtlas). Faces inside the wire or pressed against what it joins are left out.
        /// </summary>
        static void AddWire(Chunk c, Around world, BlockType type, int x, int y, int z, float tileW, float pad)
        {
            // 6 px thick (insulated wire, golden power cable) or 4 px (bare copper wire).
            float lo = type == BlockType.InsulatedCopperWire || type == BlockType.GoldCable || type == BlockType.TitaniumCable ? 5f / 16f : 6f / 16f, hi = 1f - lo;
            int joins = 0, axes = 0;
            for (int f = 0; f < 6; f++)
                if (ThinShape.Joins(type, Neighbour(c, world, x + Dir[f, 0], y + Dir[f, 1], z + Dir[f, 2]), f, Vector3Int.zero))
                {
                    joins |= 1 << f;
                    axes |= 1 << FaceAxis(f);
                }
            int tile = BlockInfo.Tile(type, 0);

            for (int f = 0; f < 6; f++)
            {
                if ((joins & (1 << f)) == 0) continue;
                int a = FaceAxis(f);
                for (int i = 0; i < 3; i++) { WireLo[i] = lo; WireHi[i] = hi; }
                if ((f & 1) == 0) { WireLo[a] = hi; WireHi[a] = 1f; } else { WireLo[a] = 0f; WireHi[a] = lo; }
                for (int g = 0; g < 6; g++)
                    if (FaceAxis(g) != a) WireFace(tile, x, y, z, g, a, false, lo, tileW, pad);
            }

            for (int i = 0; i < 3; i++) { WireLo[i] = lo; WireHi[i] = hi; }
            for (int g = 0; g < 6; g++)
            {
                if ((joins & (1 << g)) != 0) continue;   // an arm carries on here
                int n = FaceAxis(g);
                bool cap = axes == 1 << n || (axes == 0 && n == 0);
                int along = n == 0 ? 2 : 0;
                for (int i = 0; i < 3; i++)
                    if (i != n && (axes & (1 << i)) != 0) { along = i; break; }
                WireFace(tile, x, y, z, g, along, cap, lo, tileW, pad);
            }
        }

        /// <summary>One face of the wire box WireLo..WireHi. 'along' is the axis the tile's x follows.</summary>
        static void WireFace(int tile, int x, int y, int z, int f, int along, bool cap, float lo, float tileW, float pad)
        {
            int n = FaceAxis(f);
            int ua = cap ? (n == 0 ? 1 : 0) : along;
            int va = 3 - n - ua;
            float vShift = cap ? lo : 0f;
            byte sh = (byte)Mathf.RoundToInt(Shade[f] * 255f);
            var col = new Color32(sh, sh, sh, 255);
            int start = Verts.Count;
            for (int k = 0; k < 4; k++)
            {
                for (int i = 0; i < 3; i++) WireP[i] = Corners[f, k, i] == 1 ? WireHi[i] : WireLo[i];
                Verts.Add(new Vector3(x + WireP[0], y + WireP[1], z + WireP[2]));
                float u = Mathf.Clamp(WireP[ua], pad, 1f - pad), v = Mathf.Clamp(WireP[va] - vShift, pad, 1f - pad);
                Uvs.Add(new Vector2((tile + u) * tileW, v));
                Colors.Add(col);
            }
            Tris.Add(start); Tris.Add(start + 1); Tris.Add(start + 2);
            Tris.Add(start); Tris.Add(start + 2); Tris.Add(start + 3);
        }

        /// <summary>
        /// Builds the mesh. Faces at the surface (and the first few blocks of a cave mouth) are always
        /// drawn; cave faces only between viewLo and viewHi, the heights around the player. Drawing
        /// every cave in 500 blocks of rock would be millions of hidden faces.
        /// </summary>
        public static Mesh Build(Chunk c, VoxelWorld world, int viewLo, int viewHi)
        {
            My.Clear();
            Gather(c, world, 0, Chunk.H, viewLo, viewHi, Flat);
            c.Logs = Logs.Count > 0 ? Logs.ToArray() : null;
            var mesh = new Mesh { name = $"Chunk {c.X},{c.Z}" };
            Finish(My);
            Fill(mesh, My, false);
            return mesh;
        }

        static readonly System.Collections.Concurrent.ConcurrentBag<Scratch> pool = new System.Collections.Concurrent.ConcurrentBag<Scratch>();

        /// <summary>
        /// Any thread: everything to see between two heights (highEnd not included), or null if there is nothing. Fill puts it in a
        /// mesh on the main thread, and GiveBack returns the lists for the next one.
        /// </summary>
        internal static Scratch Make(Chunk c, Around world, int low, int highEnd, bool plain)
        {
            var was = scratch;
            scratch = pool.TryTake(out var own) ? own : new Scratch();
            try
            {
                Gather(c, world, low, highEnd, -Chunk.H, 2 * Chunk.H, plain);
                var made = scratch;
                if (made.Verts.Count == 0) { GiveBack(made); return null; }
                Finish(made);
                return made;
            }
            finally { scratch = was; }
        }

        internal static void GiveBack(Scratch s) { s.Clear(); if (pool.Count < 48) pool.Add(s); }

        static void Finish(Scratch s)
        {
            // All model helpers still supply local V in row zero.
            var uvs = s.Uvs;
            for (int i = 0; i < uvs.Count; i++) uvs[i] = BlockAtlas.Place(uvs[i]);
            if (s.Verts.Count == 0) { s.Box = default; return; }
            Vector3 lo = s.Verts[0], hi = lo;
            foreach (var v in s.Verts)
            {
                if (v.x < lo.x) lo.x = v.x; else if (v.x > hi.x) hi.x = v.x;
                if (v.y < lo.y) lo.y = v.y; else if (v.y > hi.y) hi.y = v.y;
                if (v.z < lo.z) lo.z = v.z; else if (v.z > hi.z) hi.z = v.z;
            }
            s.Box = new Bounds((lo + hi) * 0.5f, hi - lo);
        }

        const MeshUpdateFlags Quick = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;

        /// <summary>Main thread. onlyCard: the mesh keeps no copy in ordinary memory (nobody reads it back).</summary>
        internal static void Fill(Mesh mesh, Scratch s, bool onlyCard)
        {
            mesh.indexFormat = s.Verts.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(s.Verts, 0, s.Verts.Count, Quick);
            mesh.SetUVs(0, s.Uvs, 0, s.Uvs.Count, Quick);
            mesh.SetColors(s.Colors, 0, s.Colors.Count, Quick);
            if (s.Rise.Count > 0)
            {
                while (s.Rise.Count < s.Verts.Count) s.Rise.Add(Vector3.zero);
                mesh.SetUVs(1, s.Rise, 0, s.Rise.Count, Quick);
            }
            // Without water it is one part, drawn once.
            mesh.subMeshCount = s.WaterTris.Count > 0 ? 2 : 1;
            mesh.SetTriangles(s.Tris, 0, false);
            if (s.WaterTris.Count > 0) mesh.SetTriangles(s.WaterTris, 1, false);
            mesh.bounds = s.Box;
            if (onlyCard) mesh.UploadMeshData(true);
        }

        /// <summary>Puts every visible face between two heights in this thread's lists. plain: far away, so without the 3D details and small things nobody could see.</summary>
        static void Gather(Chunk c, Around world, int low, int highEnd, int viewLo, int viewHi, bool plain)
        {
            int minSurface = int.MaxValue;
            foreach (short gy in c.Ground) if (gy < minSurface) minSurface = gy;

            const float pad = 0.01f; // less than half a texel on the detailed 32 px panels
            float tileW = 1f / BlockInfo.TileCount;

            int top = Mathf.Min(c.MaxY, Chunk.H - 1);
            // Neighbouring chunks (null = outside the world, which counts as open air).
            var nE = NeighbourChunk(world, c.X + 1, c.Z);
            var nW = NeighbourChunk(world, c.X - 1, c.Z);
            var nN = NeighbourChunk(world, c.X, c.Z + 1);
            var nS = NeighbourChunk(world, c.X, c.Z - 1);
            var blocks = c.Blocks;
            var verts = Verts; var uvs = Uvs; var colors = Colors; var tris0 = Tris; var tris1 = WaterTris;   // looked up once: they belong to the thread
            for (int y = low; y <= top && y < highEnd; y++)
            {
                // Skip slices of solid rock where nothing next to them is open: no face can show.
                bool visible = c.Open[y] || (y > 0 && c.Open[y - 1]) || (y + 1 < Chunk.H && c.Open[y + 1])
                               || OpenAt(nE, y) || OpenAt(nW, y) || OpenAt(nN, y) || OpenAt(nS, y);
                if (!visible) continue;
                if ((y < viewLo - 1 || y > viewHi + 1) && y < minSurface - 3) continue; // only caves out of view here

                for (int z = 0; z < S; z++)
                {
                    for (int x = 0; x < S; x++)
                    {
                        var type = (BlockType)blocks[Chunk.Index(x, y, z)];
                        if (type == BlockType.Air) continue;
                        if (Rockets.IsRocket(type)) continue;   // the model is Rocket/RocketView.cs
                        if (type == BlockType.Anvil) { AddAnvil(x,y,z,tileW,pad); continue; }
                        if (plain && (type == BlockType.LooseStick || type == BlockType.Wildflowers || BlockInfo.IsPebble(type) || BlockInfo.IsStonePebble(type))) continue;
                        if (type == BlockType.LooseStick) { AddLooseStick(x, y, z, tileW, pad); continue; }
                        if (type == BlockType.RoofSpike || BlockInfo.IsStonePebble(type))
                        {
                            int under = DepthAt(c, x, y, z);
                            if (under >= 3 && (y < viewLo || y > viewHi)) continue; // in a cave out of view
                            if (type == BlockType.RoofSpike) { AddSpike(c, world, x, y, z, under); continue; }   // ChunkMesherCaves.cs
                            int first = Colors.Count;
                            // Worn smooth and grey underground: in the pattern of the floor nobody would see them.
                            AddPebble(under < 1 ? type : BlockType.MoonDust, x, y, z, tileW, pad);
                            CaveLight(first, c, x, y, z, under);
                            continue;
                        }
                        if (BlockInfo.IsFortShape(type)) { AddFort(c, world, type, x, y, z, DepthAt(c, x, y, z), tileW, pad); continue; }   // Kingdom/ChunkMesherFort.cs
                        if (BlockInfo.IsPebble(type)) { AddPebble(type, x, y, z, tileW, pad); continue; }
                        if (HomeBlocks.IsHome(type)) { AddHome(c, world, x, y, z, viewLo, viewHi); continue; }   // building pieces and furniture (Home/ChunkMesherHome.cs)
                        if (BlockInfo.IsWoodPiece(type)) { AddWoodPiece(c, world, type, x, y, z, tileW, pad); continue; }
                        if (BlockInfo.IsBerryBush(type)) { AddBerryBush(type, x, y, z, tileW, pad); continue; }
                        if (BlockInfo.IsCable(type)) { AddCable(c, world, type, x, y, z, tileW, pad); continue; }
                        if (type == BlockType.Torch && !plain) { AddTorch(c, x, y, z, tileW); continue; }
                        if (type == BlockType.Lantern && !plain) { AddLantern(c, x, y, z, tileW); continue; }
                        if (plain && type == BlockType.Torch) { AddBox(type, x, y, z, 0.43f, 0f, 0.43f, 0.57f, 0.62f, 0.57f, tileW, pad); continue; }
                        if (plain && type == BlockType.Lantern) { AddBox(type, x, y, z, 0.3f, 0f, 0.3f, 0.7f, 0.5f, 0.7f, tileW, pad); continue; }
                        if (BlockInfo.IsBeacon(type)) { AddBox(type, x, y, z, 0.36f, 0f, 0.36f, 0.64f, 0.45f, 0.64f, tileW, pad); continue; }
                        if (type == BlockType.TreeTapBlock) { AddTap(c, world, type, x, y, z, tileW, pad); continue; }
                        if (type == BlockType.AutoTreeTap) { AddAutoTap(c, world, type, x, y, z, tileW, pad); continue; }
                        if (type == BlockType.Fire) { AddBox(type, x, y, z, 0.08f, 0f, 0.08f, 0.92f, 0.85f, 0.92f, tileW, pad); continue; }
                        if (MeadowPlants.Is(type)) continue;   // tall grass and flowers: Nature/GrassField.cs draws them
                        if (type == BlockType.Reeds)
                        {
                            AddForestPlant(c, type, x, y, z, tileW, pad);
                            continue;
                        }
                        if (Crops.IsCrop(type)) { AddCrop(type, x, y, z, tileW, pad); continue; }          // beetroot to wheat (Farming/ChunkMesherCrops.cs)
                        if (type == BlockType.CaveMushroom) { AddMushrooms(x, y, z, c.X * S + x, c.Z * S + z, tileW, pad); continue; }   // World/MushroomPatches.cs
                        if (type == BlockType.TilledSoil) AddFurrows(c, world, x, y, z, tileW, pad);       // its ridges, on top of the normal cube
                        if (type == BlockType.JungleVine || type == BlockType.JungleFern) { AddJungle(c, world, type, x, y, z, tileW); continue; }   // DeepDark/ChunkMesherJungle.cs
                        if (BlockInfo.IsSmallBox(type)) { AddBox(type, x, y, z, 0.32f, 0.3f, 0.32f, 0.68f, 0.72f, 0.68f, tileW, pad); continue; }
                        bool water = type == BlockType.Water;
                        bool glass = type == BlockType.Glass || type == BlockType.FluidTank;   // tanks: glass in a frame, stacked tanks join up
                        // Liquid surfaces: a source sits a little low under open air (water), a flowing block
                        // lower the further it is from its source (Liquids/LiquidSystem.cs), a falling one full.
                        float topY = 1f, bottomY = 0f;
                        // A half block looks like the lower half of its whole block (World/HalfBlocks.cs).
                        bool half = HalfBlocks.IsHalf(type);
                        if (half) { type = HalfBlocks.FullOf(type); topY = HalfBlocks.Height; }
                        int wx = c.X * S + x, wz = c.Z * S + z;
                        bool liquid = BlockInfo.IsLiquid(type);
                        LiquidTop surface = default;
                        if (liquid)
                        {
                            surface = TopOf(c, world, type, x, y, z);   // LiquidSurface.cs
                            if (HalfBlocks.IsHalf(Neighbour(c, world, x, y - 1, z))) bottomY = HalfBlocks.Height - 1f;   // it lies on the half block
                        }

                        int front = -2;   // looked up on the first visible side: placed machines face the player who placed them (Machines/Facing.cs)
                        for (int f = 0; f < 6; f++)
                        {
                            var n = Neighbour(c, world, x + Dir[f, 0], y + Dir[f, 1], z + Dir[f, 2]);
                            bool hide = water ? n != BlockType.Air && n != BlockType.Reeds : (BlockInfo.IsOpaque(n) || (glass && n == type));
                            // Lava and oil do not cover the block beside them all the way up, unless there is more of it on top.
                            if (hide && f != 0 && (n == BlockType.Lava || n == BlockType.Oil) && n != type
                                && Neighbour(c, world, x + Dir[f, 0], y + Dir[f, 1] + 1, z + Dir[f, 2]) != n) hide = false;
                            if (hide && f == 0 && liquid && n != type && !surface.Flat) hide = false;   // it slopes down under a roof
                            if (HalfBlocks.IsHalf(n)) hide = f < 2 ? f == 0 && !half || bottomY < 0f : half || (hide && !water);   // it covers what is under it, not all of what is beside it
                            else if (water && f != 1 && n == BlockType.RoofSpike) hide = false;
                            if (half && f == 0) hide = false;                 // its top is in the open, half a block down
                            if (hide) continue;

                            if (front == -2 && (f >= 2 || f == 0 && MachineShapes.Shaped(type))) front = Machines.FrontFace(type, wx, y, wz);
                            int tile = BlockInfo.Tile(type, f < 2 ? f : front >= 0 ? (f == front ? 2 : 3) : f < 4 ? 3 : 2);
                            if (type == BlockType.MossyRock && f >= 2 && Neighbour(c, world, x, y+1, z) == type)
                                tile = BlockInfo.ForestTile + 6; // no moss band between stacked stones
                            if (type == BlockType.Grass && !half && f >= 2 && HalfBlocks.IsHalf(Neighbour(c, world, x, y + 1, z)))
                                tile = BlockInfo.Tile(BlockType.Dirt, 2);   // one band of grass for the two of them, on the half block
                            var sheet = BlockAtlas.Terrain[tile];
                            int row = 0, ownTile = tile, column = 0, line = 0;   // ownTile, column, line: the block's place on its sheet, for its 3D details
                            float inset = pad;
                            if (sheet.Span != 0)
                            {
                                // Follow the winding of QuadUv, including reversed walls and ceilings.
                                int u = f == 0 || f == 5 ? wx : f == 4 ? -wx - 1 : f == 3 ? -wz - 1 : wz;
                                int v = f == 0 ? wz : f == 1 ? wx : y;
                                column = u; line = v;
                                tile = sheet.X + (u & (sheet.Span - 1));
                                row = sheet.Y + (v & (sheet.Span - 1));
                                inset = .002f; // Leave nearly the full texel width on both sides of each join.
                            }
                            float u0 = (tile + inset) * tileW;
                            float u1 = (tile + 1 - inset) * tileW;
                            int ny = half && f == 0 ? y : y + Dir[f, 1];
                            int depth = DepthAt(c, x + Dir[f, 0], ny, z + Dir[f, 2]);
                            if (depth >= 3 && (ny < viewLo || ny > viewHi)) continue; // a cave face out of view
                            if (f != 1 && !plain && MachineShapes.Shaped(type) && AddShapedFace(c, type, f, front, n, x, y, z, depth, tile, tileW)) continue;   // machines and tables (MachineShapes.cs)
                            var col = FaceColour(c, type, f, x, y, z, ny, depth);
                            if (plain) { }
                            else if (BlockInfo.IsOre(type) && !BlockInfo.IsLiquid(n))   // nothing pokes through the surface of water
                            {
                                if (type == BlockType.Voltite) AddCrystals(f, x, y, z, tile, tileW);
                                else if (sheet.Span != 0) AddNuggets(c, type, f, x, y, z, depth, ownTile, column, line, tileW);
                            }
                            else if (f >= 2 && BlockInfo.IsLog(type) && sheet.Span != 0) NoteLog(x, y, z, f, ownTile, column, line, col);
                            int edges = f == 0 && BlockInfo.IsOpaque(type) && !BlockInfo.Glows(type)
                                ? FloorEdges(c, world, x, ny, z) : 0;
                            // The sides of a half: the lower half of the stone, which runs on from the block below, but the upper half of the grass picture.
                            float vLo = half && f >= 2 && type == BlockType.Grass ? 1f - HalfBlocks.Height : 0f, vHi = half && f >= 2 ? vLo + HalfBlocks.Height : 1f;


                            // Ground the banks and tree bases without touching placed equipment.
                            bool baseShade = f >= 2 && depth < 1 && y > 0 &&
                                (type == BlockType.Grass || BlockInfo.IsLog(type)) &&
                                (BlockType)c.Blocks[Chunk.Index(x, y - 1, z)] != type;
                            int cover = 0;
                            if (depth < 1 && f == 0 && (type == BlockType.Grass || type == BlockType.Dirt ||
                                type == BlockType.Sand || type == BlockType.Snow || type == BlockType.Clay))
                                cover = LeafCover(c, x, y, z, top);

                            // Turn single pictures about for variety. An ore on a sheet must not turn: its rock runs on into the next block.
                            int turn = 0;
                            if (sheet.Span == 0 && (BlockInfo.IsOre(type) || type == BlockType.MossyRock))
                            {
                                uint variation = Noise.Mix(unchecked((uint)wx * 73856093u ^ (uint)wz * 19349663u ^ (uint)y * 83492791u));
                                if ((variation & 4) != 0) (u0, u1) = (u1, u0);
                                if (f == 0) turn = (int)(variation & 3);
                            }

                            int start = verts.Count;
                            for (int k = 0; k < 4; k++)
                            {
                                var point = new Vector3(x + Corners[f, k, 0], y + (Corners[f, k, 1] == 1 ? topY : bottomY), z + Corners[f, k, 2]);
                                if (liquid && Corners[f, k, 1] == 1) point.y = y + surface.Now(Corners[f, k, 0], Corners[f, k, 2]);
                                verts.Add(type == BlockType.MossyRock ? RockCorner(c, world, point) : point);
                                if (surface.Pace > 0f)
                                {
                                    if (surface.Falling) { if (Corners[f, k, 1] == 0) Glide(My, 1f - bottomY, surface.Start, surface.Pace); }
                                    else if (Corners[f, k, 1] == 1)
                                        Glide(My, surface.Old(Corners[f, k, 0], Corners[f, k, 2]) - surface.Now(Corners[f, k, 0], Corners[f, k, 2]), surface.Start, surface.Pace);
                                }
                                var uv = QuadUv[(k + turn) & 3];
                                uvs.Add(new Vector2(Mathf.Lerp(u0, u1, uv.x), row + Mathf.Lerp(inset, 1f - inset, Mathf.Lerp(vLo, vHi, uv.y))));
                                int cx = wx + Corners[f, k, 0], cy = y + Corners[f, k, 1], cz = wz + Corners[f, k, 2];
                                var colour = col;
                                if (type == BlockType.Grass && f == 0 && depth < 1)
                                {
                                    // Shared corner colours also agree across chunk boundaries.
                                    float warmth = Noise.Gradient(cx * .115f, cz * .115f, 179u);
                                    colour.r = (byte)Mathf.Clamp(222 + (int)(warmth * 64), 0, 255);
                                    colour.g = (byte)Mathf.Clamp(245 + (int)(warmth * 20), 0, 255);
                                    colour.b = (byte)Mathf.Clamp(239 - (int)(warmth * 44), 0, 255);
                                }
                                else if (type == BlockType.Stone || type == BlockType.SoftStone || type == BlockType.HardStone ||
                                         (depth < 1 && BlockInfo.IsLeaves(type)))
                                {
                                    uint variation = Noise.Mix(unchecked((uint)cx * 73856093u ^ (uint)cz * 19349663u ^ (uint)cy * 83492791u));
                                    int light = (int)((variation >> 8) & 15);
                                    if (BlockInfo.IsLeaves(type))
                                    {
                                        int tone = f == 1 ? 212 : f == 0 ? 255 - light : 241 - light;
                                        colour.r = (byte)(col.r * tone / 256);
                                        colour.b = (byte)(col.b * (f == 1 ? 254 : 222 + light * 2) / 256);
                                    }
                                    else
                                    {
                                        colour.r = (byte)(col.r * (238 + light) / 256);
                                        colour.b = (byte)(col.b * (254 - light) / 256);
                                    }
                                }
                                if (edges != 0) colour = Contact(colour, edges, k);
                                if (cover != 0) colour = UnderLeaves(colour, cover, cx, cz);
                                if (baseShade && Corners[f, k, 1] == 0)
                                    colour = new Color32((byte)(colour.r * .76f), (byte)(colour.g * .79f),
                                        (byte)(colour.b * .84f), colour.a);
                                colors.Add(colour);
                            }
                            var tris = water || glass ? tris1 : tris0;
                            tris.Add(start); tris.Add(start + 1); tris.Add(start + 2);
                            tris.Add(start); tris.Add(start + 2); tris.Add(start + 3);
                        }
                    }
                }
            }

        }
    }
}
