using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>Builds one mesh from a set of unit cells, skipping faces hidden between two cells.</summary>
    public static class BlockMesh
    {
        static readonly Vector3Int[] Dirs =
        {
            new Vector3Int(1, 0, 0), new Vector3Int(-1, 0, 0),
            new Vector3Int(0, 1, 0), new Vector3Int(0, -1, 0),
            new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1),
        };

        // For each direction, the four corners of that face (counter-clockwise seen from outside).
        static readonly Vector3[][] Corners =
        {
            new[] { new Vector3(1,0,0), new Vector3(1,1,0), new Vector3(1,1,1), new Vector3(1,0,1) },
            new[] { new Vector3(0,0,1), new Vector3(0,1,1), new Vector3(0,1,0), new Vector3(0,0,0) },
            new[] { new Vector3(0,1,0), new Vector3(0,1,1), new Vector3(1,1,1), new Vector3(1,1,0) },
            new[] { new Vector3(0,0,1), new Vector3(0,0,0), new Vector3(1,0,0), new Vector3(1,0,1) },
            new[] { new Vector3(1,0,1), new Vector3(1,1,1), new Vector3(0,1,1), new Vector3(0,0,1) },
            new[] { new Vector3(0,0,0), new Vector3(0,1,0), new Vector3(1,1,0), new Vector3(1,0,0) },
        };

        /// <param name="cells">The cells that exist. Hidden faces are culled against this set.</param>
        /// <param name="solid">Cells that hide a neighbour's face (usually all cells of the whole tree).</param>
        public static Mesh Build(IEnumerable<Vector3Int> cells, HashSet<Vector3Int> solid, float size, Vector3 offset)
        {
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var tris = new List<int>();

            foreach (var c in cells)
            {
                for (int d = 0; d < 6; d++)
                {
                    if (solid.Contains(c + Dirs[d])) continue;
                    int start = verts.Count;
                    for (int k = 0; k < 4; k++)
                    {
                        verts.Add((new Vector3(c.x, c.y, c.z) + Corners[d][k]) * size + offset);
                        norms.Add(new Vector3(Dirs[d].x, Dirs[d].y, Dirs[d].z));
                    }
                    tris.Add(start); tris.Add(start + 1); tris.Add(start + 2);
                    tris.Add(start); tris.Add(start + 2); tris.Add(start + 3);
                }
            }

            var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// A flat-coloured unlit material with block-style face shading, fog and night dimming
        /// (Resources/FlatUnlit.shader). It lives in Resources so it is also included in builds.
        /// </summary>
        public static Material MakeMaterial(Color color)
        {
            var shader = Resources.Load<Shader>("FlatUnlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            return new Material(shader) { color = color };
        }

        /// <summary>Material for things in the far sky: no fog, no depth, never dimmed (Resources/SkyUnlit.shader).</summary>
        public static Material MakeSkyMaterial(Color color, Texture tex = null)
        {
            var shader = Resources.Load<Shader>("SkyUnlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            var m = new Material(shader) { color = color };
            if (tex != null) m.mainTexture = tex;
            return m;
        }
    }
}
