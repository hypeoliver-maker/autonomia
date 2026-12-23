using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The drawing kit of the home pieces: boxes, slanted beams and flat faces, given in sixteenths of a block and turned the way
    /// the piece faces. It fills either the chunk's own lists (in the world) or its own (icons, dropped items, moving parts).
    /// Textures lie at block scale, so a thin post shows the same grain as a whole wall.
    /// </summary>
    public sealed class HomeMesh
    {
        public List<Vector3> V = new List<Vector3>();
        public List<Vector2> Uv = new List<Vector2>();
        public List<Color32> C = new List<Color32>();
        public List<int> T = new List<int>(), GlassT = new List<int>();

        /// <summary>In the world (block atlas, neighbours) or a loose model (HomeArt.ItemTexture).</summary>
        public bool InWorld;
        public Vector3 Origin;      // of the cell, in the mesh's own space
        public int X, Y, Z;         // world position of the cell
        public int Rot;
        public Color Light = Color.white;
        public float Sky = 1f;
        public Color Tint = Color.white;
        public bool Glow;
        /// <summary>Walls standing next to the top of this cube, for the soft shade in the corner (ChunkMesher.FloorEdges).</summary>
        public int Edges;

        public void Clear() { V.Clear(); Uv.Clear(); C.Clear(); T.Clear(); GlassT.Clear(); }
        public void At(int x, int y, int z, int rot) { X = x; Y = y; Z = z; Rot = rot; Tint = Color.white; Glow = false; Edges = 0; }

        // ---- neighbours, in the piece's own directions ----

        public Vector3Int Turn(int dx, int dy, int dz)
        {
            for (int i = 0; i < Rot; i++) (dx, dz) = (dz, -dx);
            return new Vector3Int(X + dx, Y + dy, Z + dz);
        }
        public HomeDef Near(int dx, int dy, int dz, out ushort state)
        {
            state = 0;
            if (!InWorld) return null;
            var p = Turn(dx, dy, dz);
            state = Home.Get(p.x, p.y, p.z);
            return state == 0 ? null : HomeBlocks.Def(state);
        }
        public bool Opaque(int dx, int dy, int dz)
        {
            if (!InWorld || VoxelWorld.Instance == null) return false;
            var p = Turn(dx, dy, dz);
            return BlockInfo.IsOpaque(VoxelWorld.Instance.GetBlock(p.x, p.y, p.z));
        }

        // ---- points ----

        Vector3 Place(Vector3 px)
        {
            float x = px.x / 16f - 0.5f, z = px.z / 16f - 0.5f;
            for (int i = 0; i < Rot; i++) (x, z) = (z, -x);
            return Origin + new Vector3(x + 0.5f, px.y / 16f, z + 0.5f);
        }
        Vector3 Spin(Vector3 d) { for (int i = 0; i < Rot; i++) d = new Vector3(d.z, d.y, -d.x); return d; }

        static float Shade(Vector3 n) => n.x * n.x * 0.8f + n.z * n.z * 0.65f + n.y * n.y * (n.y > 0f ? 1f : 0.5f);

        void Vert(Vector3 at, Vector2 uv, float shade)
        {
            V.Add(at); Uv.Add(uv);
            if (Glow) { C.Add(new Color32((byte)(Mathf.Clamp01(Tint.r) * 255f), (byte)(Mathf.Clamp01(Tint.g) * 255f), (byte)(Mathf.Clamp01(Tint.b) * 255f), 0)); return; }
            float r = Mathf.Clamp01(shade * Light.r * Tint.r), g = Mathf.Clamp01(shade * Light.g * Tint.g), b = Mathf.Clamp01(shade * Light.b * Tint.b);
            C.Add(new Color32((byte)(r * 255f), (byte)(g * 255f), (byte)(b * 255f), (byte)(Sky * 255f)));
        }

        /// <summary>Four corners (a triangle when c == d) in sixteenths, turned to face 'outward'. uv 0..1 inside the picture; cu, cv pick the block of a larger sheet.</summary>
        public void Quad(int tile, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, Vector3 outward, int cu = 0, int cv = 0, bool glass = false, float shade = -1f, int edges = 0)
        {
            var n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-9f) n = Vector3.Cross(c - a, d - a);
            bool flip = Vector3.Dot(n, outward) < 0f;
            if (flip) n = -n;
            if (shade < 0f) shade = Shade(Spin(n.normalized));
            int s = V.Count;
            float K(int k) { if (edges == 0) return shade; int e = ((edges >> (k < 2 ? 0 : 1)) & 1) + ((edges >> (k == 0 || k == 3 ? 2 : 3)) & 1); return e == 0 ? shade : shade * (e == 1 ? 0.80f : 0.66f); }
            Vert(Place(a), HomeArt.Cell(tile, cu, cv, ua, InWorld), K(0)); Vert(Place(b), HomeArt.Cell(tile, cu, cv, ub, InWorld), K(1));
            Vert(Place(c), HomeArt.Cell(tile, cu, cv, uc, InWorld), K(2)); Vert(Place(d), HomeArt.Cell(tile, cu, cv, ud, InWorld), K(3));
            var t = glass ? GlassT : T;
            if (flip) { t.Add(s); t.Add(s + 2); t.Add(s + 1); t.Add(s); t.Add(s + 3); t.Add(s + 2); }
            else { t.Add(s); t.Add(s + 1); t.Add(s + 2); t.Add(s); t.Add(s + 2); t.Add(s + 3); }
        }

        // Faces as in ChunkMesher: 0 top, 1 bottom, 2 +x, 3 -x, 4 +z, 5 -z.
        static readonly Vector3[] Normal = { Vector3.up, Vector3.down, Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
        static readonly int[] TurnFace = { 0, 1, 5, 4, 2, 3 };   // where a side face points after a quarter turn: +x -> -z, -x -> +z, +z -> +x, -z -> -x

        static float Cut(float v, float lo) => Mathf.Clamp01(v - Mathf.Floor(lo + 1e-4f));

        /// <summary>A box in sixteenths. The texture runs on from block to block as on a normal wall. skip: bit f leaves face f out.</summary>
        public void Box(int tile, float x0, float y0, float z0, float x1, float y1, float z1, int skip = 0, bool glass = false)
        {
            for (int f = 0; f < 6; f++)
            {
                if ((skip & (1 << f)) != 0) continue;
                int wf = f; for (int i = 0; i < Rot; i++) wf = TurnFace[wf];
                int cu = wf == 0 || wf == 5 ? X : wf == 4 ? -X - 1 : wf == 3 ? -Z - 1 : Z, cv = wf == 0 ? Z : wf == 1 ? X : Y;
                Corners(f, x0, y0, z0, x1, y1, z1, out var a, out var b, out var c, out var d);
                Vector2 U(Vector3 p)
                {
                    float u, v;
                    if (f < 2)
                    {
                        var w = Place(p) - Origin;   // lying faces follow the world, so floors match whichever way a piece was put down
                        var lo = Vector3.Min(Place(a), Place(c)) - Origin;
                        u = f == 0 ? Cut(w.x, lo.x) : Cut(w.z, lo.z); v = f == 0 ? Cut(w.z, lo.z) : Cut(w.x, lo.x);
                    }
                    else
                    {
                        float along = f == 2 ? p.z : f == 3 ? 16f - p.z : f == 4 ? 16f - p.x : p.x, least = f == 2 ? z0 : f == 3 ? 16f - z1 : f == 4 ? 16f - x1 : x0;
                        u = Cut(along / 16f, least / 16f); v = Cut(p.y / 16f, y0 / 16f);
                    }
                    return new Vector2(u, v);
                }
                Quad(tile, a, b, c, d, U(a), U(b), U(c), U(d), Normal[f], cu, cv, glass, -1f, f == 0 ? Edges : 0);
            }
        }

        static void Corners(int f, float x0, float y0, float z0, float x1, float y1, float z1, out Vector3 a, out Vector3 b, out Vector3 c, out Vector3 d)
        {
            switch (f)
            {
                case 0: a = new Vector3(x0, y1, z0); b = new Vector3(x0, y1, z1); c = new Vector3(x1, y1, z1); d = new Vector3(x1, y1, z0); break;
                case 1: a = new Vector3(x0, y0, z0); b = new Vector3(x1, y0, z0); c = new Vector3(x1, y0, z1); d = new Vector3(x0, y0, z1); break;
                case 2: a = new Vector3(x1, y0, z0); b = new Vector3(x1, y1, z0); c = new Vector3(x1, y1, z1); d = new Vector3(x1, y0, z1); break;
                case 3: a = new Vector3(x0, y0, z1); b = new Vector3(x0, y1, z1); c = new Vector3(x0, y1, z0); d = new Vector3(x0, y0, z0); break;
                case 4: a = new Vector3(x1, y0, z1); b = new Vector3(x1, y1, z1); c = new Vector3(x0, y1, z1); d = new Vector3(x0, y0, z1); break;
                default: a = new Vector3(x0, y0, z0); b = new Vector3(x0, y1, z0); c = new Vector3(x1, y1, z0); d = new Vector3(x1, y0, z0); break;
            }
        }

        /// <summary>A piece of wood (or cloth, or metal) by itself: the grain follows its long side. Turned about its own middle by 'turn'.</summary>
        public void Bar(int tile, Vector3 lo, Vector3 hi, Quaternion turn, int skip = 0, int end = -1, int seed = 0)
        {
            Vector3 mid = (lo + hi) * 0.5f, half = (hi - lo) * 0.5f;
            int along = half.x >= half.y && half.x >= half.z ? 0 : half.y >= half.z ? 1 : 2;
            uint h = Noise.Mix((uint)(X * 73856093) ^ (uint)(Y * 19349663) ^ (uint)(Z * 83492791) ^ (uint)(seed * 7919 + 13));
            float su = (h & 15) / 15f, sv = ((h >> 4) & 15) / 15f;
            for (int f = 0; f < 6; f++)
            {
                if ((skip & (1 << f)) != 0) continue;
                Corners(f, -half.x, -half.y, -half.z, half.x, half.y, half.z, out var a, out var b, out var c, out var d);
                int n = f < 2 ? 1 : f < 4 ? 0 : 2;
                int ua = n == along ? (along + 1) % 3 : along, va = 3 - n - ua;
                float lu = Mathf.Min(1f, half[ua] / 8f), lv = Mathf.Min(1f, half[va] / 8f), ou = (1f - lu) * su, ov = (1f - lv) * sv;
                Vector2 U(Vector3 p) => new Vector2(ou + (p[ua] / Mathf.Max(half[ua], 1e-4f) * 0.5f + 0.5f) * lu, ov + (p[va] / Mathf.Max(half[va], 1e-4f) * 0.5f + 0.5f) * lv);
                Quad(n == along && end >= 0 ? end : tile, mid + turn * a, mid + turn * b, mid + turn * c, mid + turn * d, U(a), U(b), U(c), U(d), turn * Normal[f], (int)(h >> 8) & 1, (int)(h >> 9) & 1);
            }
        }
        public void Bar(int tile, float x0, float y0, float z0, float x1, float y1, float z1, int skip = 0, int end = -1) =>
            Bar(tile, new Vector3(x0, y0, z0), new Vector3(x1, y1, z1), Quaternion.identity, skip, end, (int)(x0 * 3 + y0 * 5 + z0 * 7));

        /// <summary>A straight rod between two points.</summary>
        public void Rod(int tile, Vector3 a, Vector3 b, float thick, int skip = 0, int end = -1)
        {
            var d = b - a; float len = d.magnitude;
            var mid = (a + b) * 0.5f; var h = new Vector3(thick * 0.5f, thick * 0.5f, len * 0.5f);
            Bar(tile, mid - h, mid + h, Quaternion.LookRotation(d, Mathf.Abs(d.normalized.y) > 0.95f ? Vector3.forward : Vector3.up), skip, end, (int)(a.x + a.y * 3));
        }

        /// <summary>A small box in one flat colour.</summary>
        public void Dab(int swatch, float x0, float y0, float z0, float x1, float y1, float z1) => Bar(HomeArt.Swatch(swatch), x0, y0, z0, x1, y1, z1);
        public void Dab(int swatch, Vector3 mid, Vector3 size, Quaternion turn) => Bar(HomeArt.Swatch(swatch), mid - size * 0.5f, mid + size * 0.5f, turn);

        /// <summary>A whole picture on an upright rectangle that looks towards the room (-z).</summary>
        public void Picture(int tile, float x0, float y0, float x1, float y1, float z) =>
            Quad(tile, new Vector3(x0, y0, z), new Vector3(x0, y1, z), new Vector3(x1, y1, z), new Vector3(x1, y0, z), Vector2.zero, Vector2.up, Vector2.one, Vector2.right, Vector3.back, 0, 0, false, 0.92f);
        /// <summary>A whole picture lying flat, its top away from whoever put it down.</summary>
        public void Lying(int tile, float x0, float z0, float x1, float z1, float y) =>
            Quad(tile, new Vector3(x0, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z1), new Vector3(x1, y, z0), Vector2.zero, Vector2.up, Vector2.one, Vector2.right, Vector3.up);

        public Mesh ToMesh(string name)
        {
            var m = new Mesh { name = name };
            m.SetVertices(V); m.SetUVs(0, Uv); m.SetColors(C);
            var all = new List<int>(T); all.AddRange(GlassT);
            m.SetTriangles(all, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
