using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Boxes for things that live in the dark. The colour comes from a small palette texture instead of the vertex colour,
    /// so a torch brings the real colour out (light on a white texture turns everything pale), and far away in the dark
    /// they fade like the rock does. Glowing boxes (eyes) keep their full colour at any distance.
    /// </summary>
    sealed class SpiderMesh
    {
        const int Side = 8;
        const int Dark = 158;                     // brightness without any light near, out of 255
        static readonly List<int> palette = new List<int>();
        static Texture2D colours;
        static Material material;

        readonly BoxMesh boxes = new BoxMesh();
        readonly List<(int colour, bool glow)> looks = new List<(int, bool)>();

        public static Material Material
        {
            get
            {
                if (!colours) { colours = new Texture2D(Side, Side, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp }; Paint(); }
                if (!material) material = new Material(Resources.Load<Shader>("VoxelUnlit")) { mainTexture = colours };
                return material;
            }
        }

        static int Entry(int rgb)
        {
            int i = palette.IndexOf(rgb);
            if (i >= 0) return i;
            palette.Add(rgb);
            Paint();
            return palette.Count - 1;
        }

        static void Paint()
        {
            if (!colours) return;
            for (int i = 0; i < palette.Count && i < Side * Side; i++)
                colours.SetPixel(i % Side, i / Side, new Color32((byte)(palette[i] >> 16), (byte)(palette[i] >> 8), (byte)palette[i], 255));
            colours.Apply();
        }

        public void Add(Vector3 min, Vector3 max, int rgb, bool shade = true, bool glow = false)
        {
            boxes.Add(min, max, Color.white, shade);
            looks.Add((Entry(rgb), glow));
        }

        public Mesh ToMesh(string name, int dark = Dark)
        {
            var m = boxes.ToMesh(name);
            var uv = new Vector2[m.vertexCount];
            var light = m.colors32;
            int each = looks.Count > 0 ? m.vertexCount / looks.Count : 0;
            for (int i = 0; i < uv.Length; i++)
            {
                var (colour, glow) = looks[i / each];
                uv[i] = new Vector2((colour % Side + .5f) / Side, (colour / Side + .5f) / Side);
                byte k = glow ? (byte)255 : (byte)(light[i].r * dark / 255);
                light[i] = new Color32(k, k, k, 0);
            }
            m.uv = uv;
            m.colors32 = light;
            return m;
        }
    }
}
