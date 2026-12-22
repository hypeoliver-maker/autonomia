using System;
using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>One texel being painted: on which side of its box, where on that side, and where in the model.</summary>
    public struct Texel
    {
        public int Side;            // 0 top, 1 bottom, 2 right (+x), 3 left (-x), 4 front (+z), 5 back (-z)
        public int U, V, W, H;      // from the left and from the bottom, looking at that side from outside
        public Vector3 P;           // place in the part, before the box was turned
        public bool Front => Side == 4;
        public bool Back => Side == 5;
        public bool Across => Side >= 2;
        /// <summary>From the middle of the side to the right, and from its top down.</summary>
        public float Mid => U + 0.5f - W * 0.5f;
        public int Down => H - 1 - V;
        public bool Edge => U == 0 || V == 0 || U == W - 1 || V == H - 1;
    }

    /// <summary>The colour of a texel. Alpha 0 leaves a hole.</summary>
    public delegate Color Paint(Texel t);

    /// <summary>The picture every part of one figure is painted on. 64 texels per block, like the world.</summary>
    public sealed class FigureCanvas
    {
        const int Gap = 2;
        public readonly int Size;
        readonly Color32[] px;
        int x = Gap, y = Gap, row;

        public FigureCanvas(int size) { Size = size; px = new Color32[size * size]; }

        /// <summary>Room for a w x h picture.</summary>
        public Vector2Int Take(int w, int h)
        {
            if (x + w + Gap > Size) { x = Gap; y += row + Gap * 2; row = 0; }
            if (y + h + Gap > Size) throw new InvalidOperationException("The figure's canvas is full");
            var at = new Vector2Int(x, y);
            x += w + Gap * 2;
            row = Mathf.Max(row, h);
            return at;
        }

        public void Set(int px0, int py0, Color c) => px[py0 * Size + px0] = c;

        /// <summary>Repeats a picture's border outside it, so a smaller copy of the picture mixes in nothing foreign.</summary>
        public void Bleed(Vector2Int at, int w, int h)
        {
            for (int j = -Gap; j < h + Gap; j++)
                for (int i = -Gap; i < w + Gap; i++)
                {
                    if (i >= 0 && j >= 0 && i < w && j < h) continue;
                    px[(at.y + j) * Size + at.x + i] = px[(at.y + Mathf.Clamp(j, 0, h - 1)) * Size + at.x + Mathf.Clamp(i, 0, w - 1)];
                }
        }

        public float Used => (float)(y + row) / Size;

        public Texture2D ToTexture()
        {
            var t = new Texture2D(Size, Size, TextureFormat.RGBA32, 3, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "Figure" };
            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }
    }

    /// <summary>
    /// One moving part of a figure (a head, a lower arm), built from painted boxes. Everything is measured in texels:
    /// 64 to a metre, so a texel on a sleeve is as big as one on a block of stone.
    /// </summary>
    public sealed class FigureMesh
    {
        public const float Texel = 1f / 64f;

        readonly FigureCanvas canvas;
        readonly List<Vector3> verts = new List<Vector3>(), normals = new List<Vector3>();
        readonly List<Vector2> uvs = new List<Vector2>();
        readonly List<int> tris = new List<int>();
        /// <summary>Every box from here on is turned and moved by this.</summary>
        public Matrix4x4 Frame = Matrix4x4.identity;

        public FigureMesh(FigureCanvas canvas) { this.canvas = canvas; }

        static readonly Vector3[] Out = { Vector3.up, Vector3.down, Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
        // What is "to the right" and "up" when you look at each side from outside.
        static readonly Vector3[] Right = { Vector3.left, Vector3.left, Vector3.forward, Vector3.back, Vector3.left, Vector3.right };
        static readonly Vector3[] Up = { Vector3.back, Vector3.forward, Vector3.up, Vector3.up, Vector3.up, Vector3.up };

        /// <summary>Turns everything that follows around a point (degrees).</summary>
        public void Turn(float x, float y, float z, float rx, float ry, float rz) =>
            Frame = Frame * Matrix4x4.TRS(new Vector3(x, y, z), Quaternion.Euler(rx, ry, rz), Vector3.one);

        /// <summary>A box from corner to corner. skip: a bit per side (1 &lt;&lt; Texel.Side) that nobody can see.</summary>
        public void Box(float x0, float y0, float z0, float x1, float y1, float z1, Paint paint, int skip = 0)
        {
            Vector3 min = new Vector3(Mathf.Min(x0, x1), Mathf.Min(y0, y1), Mathf.Min(z0, z1)), max = new Vector3(Mathf.Max(x0, x1), Mathf.Max(y0, y1), Mathf.Max(z0, z1));
            Vector3 centre = (min + max) * 0.5f, half = (max - min) * 0.5f;
            for (int f = 0; f < 6; f++)
            {
                if ((skip >> f & 1) != 0) continue;
                float wide = Mathf.Abs(Vector3.Dot(Right[f], half)) * 2f, tall = Mathf.Abs(Vector3.Dot(Up[f], half)) * 2f;
                int w = Mathf.Max(1, Mathf.RoundToInt(wide)), h = Mathf.Max(1, Mathf.RoundToInt(tall));
                Vector3 face = centre + Vector3.Scale(Out[f], half);
                var at = canvas.Take(w, h);
                for (int v = 0; v < h; v++)
                    for (int u = 0; u < w; u++)
                    {
                        var t = new Texel { Side = f, U = u, V = v, W = w, H = h };
                        t.P = face + Right[f] * (((u + 0.5f) / w - 0.5f) * wide) + Up[f] * (((v + 0.5f) / h - 0.5f) * tall);
                        canvas.Set(at.x + u, at.y + v, paint(t));
                    }
                canvas.Bleed(at, w, h);

                int start = verts.Count;
                Vector3 r = Right[f] * (wide * 0.5f), up = Up[f] * (tall * 0.5f);
                Vector3 n = Frame.MultiplyVector(Out[f]).normalized;
                Corner(face - r - up, n, at.x, at.y);
                Corner(face - r + up, n, at.x, at.y + h);
                Corner(face + r + up, n, at.x + w, at.y + h);
                Corner(face + r - up, n, at.x + w, at.y);
                tris.Add(start); tris.Add(start + 1); tris.Add(start + 2);
                tris.Add(start); tris.Add(start + 2); tris.Add(start + 3);
            }
        }

        void Corner(Vector3 p, Vector3 n, float u, float v)
        {
            verts.Add(Frame.MultiplyPoint3x4(p) * Texel);
            normals.Add(n);
            uvs.Add(new Vector2(u / canvas.Size, v / canvas.Size));
        }

        public bool Empty => verts.Count == 0;

        public Mesh ToMesh(string name)
        {
            var m = new Mesh { name = name };
            m.SetVertices(verts);
            m.SetNormals(normals);
            m.SetUVs(0, uvs);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
