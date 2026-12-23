using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Autonomia
{
    public enum GolemKind : byte { Wood, Stone }

    /// <summary>
    /// The looks of a golem: a plain block of wood or stone, drawn exactly like a real one. When it gets curious it stands
    /// up on four small legs and its face pops up on the side towards you: big black eyes, pink cheeks, a wavy mouth with
    /// one tooth (Oliver's drawing). Nothing else: no moss, no flower, nothing on top.
    /// </summary>
    public sealed class GolemModel
    {
        /// <summary>How high its legs lift it.</summary>
        public const float LegLift = 0.22f;
        const float Pixel = 1f / 32f;

        static Material paint;
        static Material world;

        readonly GolemKind kind;
        readonly Transform lift, face, eyes;
        readonly Transform[] legs = new Transform[4];
        readonly GameObject[] legObjects = new GameObject[4];
        readonly Part body, faceMarks, eyeMarks;
        readonly Part[] legMarks = new Part[4];

        // The block as last dressed: the four corners of each face and how bright each face is.
        readonly Vector3[] verts = new Vector3[24];
        readonly Vector2[] uvs = new Vector2[24];
        readonly Color32[] colours = new Color32[24], light = new Color32[6];
        readonly Vector3[] freshVerts = new Vector3[24];
        readonly Vector2[] freshUvs = new Vector2[24];

        int side = -1;                  // the face it looks out of (mesher face 2..5)

        // The colours of the face and legs live in a texture, like a block's: torch light then lights black eyes as black.
        // (With white texture and coloured corners, a torch washes everything to one pale colour.)
        enum Skin { Ink, Blush, Tooth, Bark, Rock }
        static readonly int[] Skins = { 0x0E0B0C, 0xDC8798, 0xEFE6D4, 0x7A5B3C, 0x6E6E74 };

        static Material Paint()
        {
            var tex = new Texture2D(Skins.Length, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "Golem skin" };
            for (int i = 0; i < Skins.Length; i++) tex.SetPixel(i, 0, new Color32((byte)(Skins[i] >> 16), (byte)(Skins[i] >> 8), (byte)Skins[i], 255));
            tex.Apply();
            return new Material(Resources.Load<Shader>("VoxelUnlit")) { mainTexture = tex };
        }

        /// <summary>A mesh of the face or a leg that can be lit again when the golem moves into other light.</summary>
        sealed class Part
        {
            public readonly Mesh Mesh = new Mesh { name = "Golem part" };
            readonly List<Vector3> v = new List<Vector3>();
            readonly List<float> shade = new List<float>();
            readonly List<Color32> lit = new List<Color32>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<int> tris = new List<int>();

            public void Clear() { v.Clear(); shade.Clear(); lit.Clear(); uv.Clear(); tris.Clear(); }

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Skin skin, float bright = 1f)
            {
                int s = v.Count;
                v.Add(a); v.Add(b); v.Add(c); v.Add(d);
                var at = new Vector2(((int)skin + .5f) / Skins.Length, .5f);
                for (int i = 0; i < 4; i++) { shade.Add(bright); lit.Add(new Color32(255, 255, 255, 255)); uv.Add(at); }
                tris.Add(s); tris.Add(s + 1); tris.Add(s + 2); tris.Add(s); tris.Add(s + 2); tris.Add(s + 3);
            }

            /// <summary>A box with each side shaded like a block's.</summary>
            public void Box(Vector3 middle, Vector3 size, Skin skin)
            {
                Vector3 h = size * .5f;
                Vector3 P(float x, float y, float z) => middle + new Vector3(x * h.x, y * h.y, z * h.z);
                Quad(P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1), skin, 1f);
                Quad(P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1), skin, .55f);
                Quad(P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1), skin, .82f);
                Quad(P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), P(-1, -1, -1), skin, .82f);
                Quad(P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), P(-1, -1, 1), skin, .7f);
                Quad(P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), P(1, -1, -1), skin, .7f);
            }

            public void Upload()
            {
                Mesh.Clear();
                Mesh.SetVertices(v);
                Mesh.SetUVs(0, uv);
                Mesh.SetColors(lit);
                Mesh.SetTriangles(tris, 0);
                Mesh.RecalculateBounds();
            }

            public void Light(Color32 by)
            {
                for (int i = 0; i < shade.Count; i++)
                    lit[i] = new Color32((byte)(shade[i] * by.r), (byte)(shade[i] * by.g), (byte)(shade[i] * by.b), by.a);
                Mesh.SetColors(lit);
            }
        }

        public GolemModel(Transform root, GolemKind kind)
        {
            this.kind = kind;
            if (paint == null) paint = Paint();
            lift = Child(root, "Lift", null, null);
            body = new Part();
            Child(lift, "Block", body.Mesh, WorldMaterial());
            face = Child(lift, "Face", (faceMarks = new Part()).Mesh, paint);
            eyes = Child(lift, "Eyes", (eyeMarks = new Part()).Mesh, paint);
            var hide = kind == GolemKind.Wood ? Skin.Bark : Skin.Rock;
            for (int i = 0; i < 4; i++)
            {
                legs[i] = Child(root, "Leg", (legMarks[i] = new Part()).Mesh, paint);
                legObjects[i] = legs[i].gameObject;
                legMarks[i].Box(new Vector3(0, -.13f, 0), new Vector3(.18f, .26f, .18f), hide);
                legMarks[i].Upload();
            }
            Pose(0f, 0f, 0f, 0f);
        }

        // The very material the chunks are drawn with, so a hidden golem cannot be told apart.
        static Material WorldMaterial()
        {
            if (world != null) return world;
            var w = VoxelWorld.Instance;
            var renderer = w != null ? w.GetComponentInChildren<MeshRenderer>() : null;
            return renderer != null ? world = renderer.sharedMaterials[0] : paint;
        }

        static Transform Child(Transform parent, string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            if (mesh != null)
            {
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = material;
                if (name != "Block") r.shadowCastingMode = ShadowCastingMode.Off;
            }
            return go.transform;
        }

        // ---- dressing as a block ------------------------------------------------------------------------------------

        /// <summary>
        /// Looks like 'type' in this cell. With 'reshape' false only the light changes (it is on the move, and its texture
        /// must stay on it instead of sliding with the world).
        /// </summary>
        public void Dress(VoxelWorld voxels, Vector3Int cell, BlockType type, bool reshape)
        {
            ChunkMesher.Disguise(voxels, cell, type, freshVerts, freshUvs, colours, light);
            if (reshape)
            {
                System.Array.Copy(freshVerts, verts, 24);
                System.Array.Copy(freshUvs, uvs, 24);
                body.Mesh.Clear();
                body.Mesh.vertices = verts;
                body.Mesh.uv = uvs;
                body.Mesh.colors32 = colours;
                var tris = new int[36];
                for (int f = 0; f < 6; f++)
                    for (int i = 0; i < 6; i++) tris[f * 6 + i] = f * 4 + (i < 3 ? i : i == 3 ? 0 : i - 2);
                body.Mesh.triangles = tris;
                body.Mesh.RecalculateBounds();
                int was = side < 0 ? 4 : side;
                side = -1;
                Face(was);
            }
            else body.Mesh.colors32 = colours;
            LightUp();
        }

        void LightUp()
        {
            if (side >= 0) { faceMarks.Light(colours[side * 4 + 1]); eyeMarks.Light(colours[side * 4 + 1]); }
            foreach (var l in legMarks) l.Light(light[0]);
        }

        // ---- the face -----------------------------------------------------------------------------------------------

        /// <summary>Which way the face on a side looks, in degrees.</summary>
        public static float SideYaw(int face) => face == 2 ? 90f : face == 3 ? 270f : face == 4 ? 0f : 180f;
        /// <summary>The side that looks closest to a direction.</summary>
        public static int SideToward(Vector3 way) =>
            Mathf.Abs(way.x) > Mathf.Abs(way.z) ? (way.x > 0 ? 2 : 3) : (way.z > 0 ? 4 : 5);

        /// <summary>Puts the face on this side of the block.</summary>
        public void Face(int to)
        {
            if (to == side) return;
            side = to;
            faceMarks.Clear();
            eyeMarks.Clear();

            // Big black eyes, a little taller than wide. They sit on their own mesh, so they can open and shut.
            float eyeLine = On(side, .5f, 17f * Pixel, 0f).y;
            Oval(eyeMarks, side, 9f, 17f, 3f, 5.2f, Skin.Ink, 2, -eyeLine);
            Oval(eyeMarks, side, 23f, 17f, 3f, 5.2f, Skin.Ink, 2, -eyeLine);

            Oval(faceMarks, side, 5.5f, 10f, 3.6f, 2.4f, Skin.Blush, 0);
            Oval(faceMarks, side, 26.5f, 10f, 3.6f, 2.4f, Skin.Blush, 0);
            // One square tooth under a wavy mouth.
            Pix(faceMarks, side, 13, 5, 7, 5, Skin.Ink, 1);
            Pix(faceMarks, side, 14, 6, 5, 4, Skin.Tooth, 2);
            int[] wave = { 11, 10, 9, 9, 10, 10, 10, 10, 10, 10, 9, 9, 10, 11 };
            for (int i = 0; i < wave.Length; i++) Pix(faceMarks, side, 9 + i, wave[i], 1, 1, Skin.Ink, 3);

            faceMarks.Upload();
            eyeMarks.Upload();
            eyes.localPosition = new Vector3(0f, eyeLine, 0f);
            LightUp();
        }

        // A point on a side of the block (u to the right, v up, as seen from outside), 'proud' blocks out from it.
        Vector3 On(int f, float u, float v, float proud)
        {
            Vector3 bl = verts[f * 4], tl = verts[f * 4 + 1], br = verts[f * 4 + 3];
            var p = bl + (br - bl) * u + (tl - bl) * v;
            return p + Vector3.Cross(tl - bl, br - bl).normalized * proud;
        }

        // Pixels of a 32 x 32 face.
        void Pix(Part part, int f, int x, int y, int w, int h, Skin skin, int layer, float drop = 0f)
        {
            float proud = .004f + .002f * layer;
            var down = new Vector3(0f, drop, 0f);
            part.Quad(On(f, x * Pixel, y * Pixel, proud) + down, On(f, x * Pixel, (y + h) * Pixel, proud) + down,
                On(f, (x + w) * Pixel, (y + h) * Pixel, proud) + down, On(f, (x + w) * Pixel, y * Pixel, proud) + down, skin);
        }

        void Oval(Part part, int f, float cx, float cy, float rx, float ry, Skin skin, int layer, float drop = 0f)
        {
            for (int x = Mathf.FloorToInt(cx - rx); x < cx + rx; x++)
                for (int y = Mathf.FloorToInt(cy - ry); y < cy + ry; y++)
                {
                    float dx = (x + .5f - cx) / rx, dy = (y + .5f - cy) / ry;
                    if (dx * dx + dy * dy <= 1.08f) Pix(part, f, x, y, 1, 1, skin, layer, drop);
                }
        }

        // ---- posing -------------------------------------------------------------------------------------------------

        /// <summary>
        /// rise: 0 a block, 1 up on its legs. open: its eyes, 0 to 1. phase and stride: the legs on the run.
        /// </summary>
        public void Pose(float rise, float open, float phase, float stride)
        {
            float up = rise * LegLift;
            float bob = Mathf.Abs(Mathf.Sin(phase)) * .06f * stride;
            lift.localPosition = new Vector3(0f, up + bob, 0f);
            bool standing = rise > .02f;
            for (int i = 0; i < 4; i++)
            {
                if (legObjects[i].activeSelf != standing) legObjects[i].SetActive(standing);
                float x = i % 2 == 0 ? -.29f : .29f, z = i < 2 ? .29f : -.29f;
                legs[i].localPosition = new Vector3(x, up + bob + .01f, z);
                float swing = Mathf.Sin(phase + (i == 0 || i == 3 ? 0f : Mathf.PI)) * 40f * stride;
                legs[i].localRotation = Quaternion.Euler(0f, side < 0 ? 0f : SideYaw(side), 0f) * Quaternion.Euler(swing, 0f, 0f);
            }
            // The face pops up with the eyes: nothing of it shows on a block.
            bool shown = rise > .3f && open > .05f;
            if (face.gameObject.activeSelf != shown) face.gameObject.SetActive(shown);
            if (eyes.gameObject.activeSelf != shown) eyes.gameObject.SetActive(shown);
            eyes.localScale = new Vector3(1f, Mathf.Clamp(open, .05f, 1.15f), 1f);
        }

        public void Destroy()
        {
            Object.Destroy(body.Mesh);
            Object.Destroy(faceMarks.Mesh);
            Object.Destroy(eyeMarks.Mesh);
            foreach (var l in legMarks) Object.Destroy(l.Mesh);
        }
    }
}
