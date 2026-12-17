using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Builds a small model out of boxes that can be turned (BoxMesh only does boxes lined up with the axes).
    /// Each face is shaded by the way it faces, so a model made of flat colours still looks solid.
    /// </summary>
    public sealed class ModelBuilder
    {
        static readonly Vector3[] Normals = { Vector3.up, Vector3.down, Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
        // Same corner order as BoxMesh: clockwise seen from outside.
        static readonly int[,,] Corners =
        {
            { { 0, 1, 0 }, { 0, 1, 1 }, { 1, 1, 1 }, { 1, 1, 0 } },
            { { 0, 0, 0 }, { 1, 0, 0 }, { 1, 0, 1 }, { 0, 0, 1 } },
            { { 1, 0, 0 }, { 1, 1, 0 }, { 1, 1, 1 }, { 1, 0, 1 } },
            { { 0, 0, 1 }, { 0, 1, 1 }, { 0, 1, 0 }, { 0, 0, 0 } },
            { { 1, 0, 1 }, { 1, 1, 1 }, { 0, 1, 1 }, { 0, 0, 1 } },
            { { 0, 0, 0 }, { 0, 1, 0 }, { 1, 1, 0 }, { 1, 0, 0 } },
        };
        static readonly Vector3 Light = new Vector3(-0.35f, 0.85f, -0.4f).normalized;

        readonly List<Vector3> verts = new List<Vector3>();
        readonly List<Color32> colors = new List<Color32>();
        readonly List<Vector2> uvs = new List<Vector2>();
        readonly List<int> tris = new List<int>();

        /// <summary>A box of the given size around 'centre', turned by 'rot'.</summary>
        public void Box(Vector3 centre, Vector3 size, Quaternion rot, Color col)
        {
            Vector3 half = size * 0.5f;
            for (int f = 0; f < 6; f++)
            {
                float lit = Vector3.Dot(rot * Normals[f], Light);
                float k = Mathf.Clamp(0.62f + 0.38f * lit, 0.32f, 1f);
                var c = new Color32((byte)Mathf.Clamp(col.r * k * 255f, 0, 255), (byte)Mathf.Clamp(col.g * k * 255f, 0, 255), (byte)Mathf.Clamp(col.b * k * 255f, 0, 255), 255);
                int start = verts.Count;
                for (int i = 0; i < 4; i++)
                {
                    var local = new Vector3(Corners[f, i, 0] == 1 ? half.x : -half.x, Corners[f, i, 1] == 1 ? half.y : -half.y, Corners[f, i, 2] == 1 ? half.z : -half.z);
                    verts.Add(centre + rot * local);
                    colors.Add(c);
                    uvs.Add(new Vector2(0.5f, 0.5f));
                }
                tris.Add(start); tris.Add(start + 1); tris.Add(start + 2);
                tris.Add(start); tris.Add(start + 2); tris.Add(start + 3);
            }
        }

        public void Box(Vector3 centre, Vector3 size, Color col) => Box(centre, size, Quaternion.identity, col);

        /// <summary>A limb: a box running from 'from' to 'to' with the given thickness.</summary>
        public void Limb(Vector3 from, Vector3 to, float thickness, Color col)
        {
            Vector3 d = to - from;
            float len = d.magnitude;
            if (len < 0.0001f) return;
            Box((from + to) * 0.5f, new Vector3(thickness, thickness, len), Quaternion.LookRotation(d / len, Vector3.up), col);
        }

        public Mesh ToMesh(string name)
        {
            var m = new Mesh { name = name };
            m.SetVertices(verts);
            m.SetUVs(0, uvs);
            m.SetColors(colors);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
