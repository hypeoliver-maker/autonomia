using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>Builds meshes out of boxes with simple per-face shading (same look as the voxel world).</summary>
    public sealed class BoxMesh
    {
        // Same face order and clockwise corner order as ChunkMesher: 0 top, 1 bottom, 2 +x, 3 -x, 4 +z, 5 -z.
        static readonly int[,,] Corners =
        {
            { { 0, 1, 0 }, { 0, 1, 1 }, { 1, 1, 1 }, { 1, 1, 0 } },
            { { 0, 0, 0 }, { 1, 0, 0 }, { 1, 0, 1 }, { 0, 0, 1 } },
            { { 1, 0, 0 }, { 1, 1, 0 }, { 1, 1, 1 }, { 1, 0, 1 } },
            { { 0, 0, 1 }, { 0, 1, 1 }, { 0, 1, 0 }, { 0, 0, 0 } },
            { { 1, 0, 1 }, { 1, 1, 1 }, { 0, 1, 1 }, { 0, 0, 1 } },
            { { 0, 0, 0 }, { 0, 1, 0 }, { 1, 1, 0 }, { 1, 0, 0 } },
        };
        static readonly float[] Shade = { 1f, 0.5f, 0.8f, 0.8f, 0.65f, 0.65f };

        readonly List<Vector3> verts = new List<Vector3>();
        readonly List<Color32> colors = new List<Color32>();
        readonly List<Vector2> uvs = new List<Vector2>();
        readonly List<int> tris = new List<int>();

        public void Add(Vector3 min, Vector3 max, Color color, bool shade = true)
        {
            for (int f = 0; f < 6; f++)
            {
                float k = shade ? Shade[f] : 1f;
                var c = new Color32((byte)(color.r * k * 255f), (byte)(color.g * k * 255f), (byte)(color.b * k * 255f), 255);
                int start = verts.Count;
                for (int i = 0; i < 4; i++)
                {
                    verts.Add(new Vector3(
                        Corners[f, i, 0] == 1 ? max.x : min.x,
                        Corners[f, i, 1] == 1 ? max.y : min.y,
                        Corners[f, i, 2] == 1 ? max.z : min.z));
                    colors.Add(c);
                    uvs.Add(new Vector2(0.5f, 0.5f));   // the texture is a single white pixel
                }
                tris.Add(start); tris.Add(start + 1); tris.Add(start + 2);
                tris.Add(start); tris.Add(start + 2); tris.Add(start + 3);
            }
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

        /// <summary>Unlit material using the voxel shader with a plain white texture, so vertex colours show as is.</summary>
        public static Material WhiteMaterial()
        {
            var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            tex.SetPixel(0, 0, Color.white);
            tex.Apply();
            return Painted(tex);
        }

        /// <summary>The voxel shader for models whose colours are on their corners, with a white or grey picture over them: a fire or torch then lights up those colours.</summary>
        public static Material Painted(Texture tex)
        {
            var m = new Material(Resources.Load<Shader>("VoxelUnlit")) { mainTexture = tex };
            m.SetFloat("_Painted", 1f);
            return m;
        }
    }
}
