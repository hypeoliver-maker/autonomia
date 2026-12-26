using System;
using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Pixel-art icons for every block and item, built once at runtime into one small texture
    /// (32 x 32 pixels per icon, point filtered).
    ///
    /// Blocks are drawn as a little 3D cube cut from their own block textures (top lit, the two
    /// sides shaded), so a new block gets an icon by itself. Everything else is drawn at native resolution:
    /// Parts.cs (resources, machine parts, armor), SharpIcons.cs (tools, food, pipes, cables, lamps, wooden pieces, small plants)
    /// and FarmIcons.cs (crops and seeds).
    /// </summary>
    public static partial class ItemIcons
    {
        public const int Cell = 32;
        const int Cols = 16;

        static Texture2D atlas;
        static readonly Dictionary<ushort, Rect> coords = new Dictionary<ushort, Rect>();

        /// <summary>The icon texture (built the first time it is asked for).</summary>
        public static Texture2D Atlas { get { if (atlas == null) Build(); return atlas; } }

        /// <summary>Where an item's icon sits in Atlas, as 0..1 texture coordinates (GUI.DrawTextureWithTexCoords).</summary>
        public static bool TryGet(ushort id, out Rect texCoords)
        {
            if (atlas == null) Build();
            return coords.TryGetValue(id, out texCoords);
        }

        static readonly Color Outline = new Color(0.06f, 0.06f, 0.07f, 1f);

        // ---- building ---------------------------------------------------------------------------

        static void Build()
        {
            var ids = new List<ushort>();
            foreach (BlockType b in Enum.GetValues(typeof(BlockType)))
                if (b != BlockType.Air) ids.Add((ushort)b);
            foreach (ItemId i in Enum.GetValues(typeof(ItemId)))
                if (i != ItemId.None) ids.Add((ushort)i);
            foreach (var piece in HomeBlocks.All) ids.Add(piece.Item);

            int rows = (ids.Count + Cols - 1) / Cols;
            int w = Cols * Cell, h = rows * Cell;
            var px = new Color32[w * h]; // all clear

            var blockTex = BlockAtlas.Create();
            var blockPx = blockTex.GetPixels32();
            int blockW = blockTex.width;
            if (Application.isPlaying) UnityEngine.Object.Destroy(blockTex); else UnityEngine.Object.DestroyImmediate(blockTex);

            var parts = new Parts();
            coords.Clear();
            for (int n = 0; n < ids.Count; n++)
            {
                ushort id = ids[n];
                int ox = (n % Cols) * Cell, oy = (n / Cols) * Cell;
                coords[id] = new Rect(ox / (float)w, oy / (float)h, Cell / (float)w, Cell / (float)h);
                if (HomeBlocks.OfItem(id) != null) { HomeArt.DrawIcon(id, px, w, ox, oy, Cell, Outline); continue; }
                if (parts.Draw(id, px, w, ox, oy)) continue;
                if (ItemInfo.IsBlock(id)) DrawCube(px, w, ox, oy, (BlockType)id, blockPx, blockW);
                else DrawPlain(px, w, ox, oy, ItemInfo.Colour(id));
            }

            atlas = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "ItemIcons",
                hideFlags = HideFlags.DontSave,
            };
            atlas.SetPixels32(px);
            atlas.Apply(false, false);
        }

        static void Put(Color32[] px, int w, int x, int y, Color c) => px[y * w + x] = c;

        static float SegDist(float px, float py, float ax, float ay, float bx, float by, out float t)
        {
            float dx = bx - ax, dy = by - ay;
            t = Mathf.Clamp01(((px - ax) * dx + (py - ay) * dy) / (dx * dx + dy * dy));
            float qx = ax + dx * t - px, qy = ay + dy * t - py;
            return Mathf.Sqrt(qx * qx + qy * qy);
        }

        /// <summary>A plain rounded square in the item's colour, for items that have no drawing yet.</summary>
        static void DrawPlain(Color32[] px, int w, int ox, int oy, Color c)
        {
            for (int y = 4; y < 28; y++)
                for (int x = 4; x < 28; x++)
                {
                    bool corner = (x == 4 || x == 27) && (y == 4 || y == 27);
                    if (corner) continue;
                    bool edge = x == 4 || x == 27 || y == 4 || y == 27;
                    Put(px, w, ox + x, oy + y, edge ? Outline : (y > 22 ? Color.Lerp(c, Color.white, 0.3f) : c));
                }
        }

        // ---- block cubes ------------------------------------------------------------------------

        // The cube in the 32 x 32 cell (y up): top face is a 2:1 diamond, the sides hang below it.
        static readonly Vector2 TopO = new Vector2(1f, 23f), TopA = new Vector2(15f, 7.5f), TopB = new Vector2(15f, -7.5f);
        static readonly Vector2 LeftO = new Vector2(1f, 8f), LeftA = new Vector2(15f, -7.5f), SideB = new Vector2(0f, 15f);
        static readonly Vector2 RightO = new Vector2(16f, 0.5f), RightA = new Vector2(15f, 7.5f);

        /// <summary>Solves p = o + u*a + v*b; true when (u, v) is inside the face.</summary>
        static bool Face(Vector2 p, Vector2 o, Vector2 a, Vector2 b, out float u, out float v)
        {
            Vector2 q = p - o;
            float det = a.x * b.y - a.y * b.x;
            u = (q.x * b.y - q.y * b.x) / det;
            v = (a.x * q.y - a.y * q.x) / det;
            return u >= 0f && u < 1f && v >= 0f && v < 1f;
        }

        static Color Texel(Color32[] blockPx, int blockW, int tile, float u, float v, float shade)
        {
            int tx = Mathf.Clamp((int)(u * 16f), 0, 15), ty = Mathf.Clamp((int)(v * 16f), 0, 15);
            BlockAtlas.Spot(tile, BlockAtlas.PlainRows, out int column, out int row);
            Color c = blockPx[(row * 16 + ty) * blockW + column * 16 + tx];
            return new Color(c.r * shade, c.g * shade, c.b * shade, 1f);
        }

        static void DrawCube(Color32[] px, int w, int ox, int oy, BlockType type, Color32[] blockPx, int blockW)
        {
            int top = BlockInfo.Tile(type, 0), side = BlockInfo.Tile(type, 2);
            // A half block: the same cube with the upper half of its sides cut away.
            bool half = HalfBlocks.IsHalf(type);
            Vector2 drop = half ? SideB * HalfBlocks.Height : Vector2.zero, tall = SideB - drop;
            float low = half ? HalfBlocks.Height : 0f, part = 1f - low;
            var filled = new bool[Cell, Cell];
            for (int y = 0; y < Cell; y++)
                for (int x = 0; x < Cell; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    Color c;
                    if (Face(p, TopO - drop, TopA, TopB, out float u, out float v)) c = Texel(blockPx, blockW, top, u, v, 1f);
                    else if (Face(p, LeftO, LeftA, tall, out u, out v)) c = Texel(blockPx, blockW, side, u, low + v * part, 0.78f);
                    else if (Face(p, RightO, RightA, tall, out u, out v)) c = Texel(blockPx, blockW, side, u, low + v * part, 0.58f);
                    else continue;
                    Put(px, w, ox + x, oy + y, c);
                    filled[x, y] = true;
                }
            // Tier 3 machines wear a violet rim, as their bodies in the world do: at this size the panels alone look like any other machine.
            if (Titanium.IsMade(type) || DeepItems.IsMachine(type) && type != BlockType.AutoCraftingTable4)
                for (int y = 0; y < Cell; y++)
                    for (int x = 0; x < Cell; x++)
                    {
                        if (!filled[x, y]) continue;
                        bool rim = false;
                        for (int k = 1; k <= 2 && !rim; k++) rim = x < k || x >= Cell - k || y < k || y >= Cell - k || !filled[x - k, y] || !filled[x + k, y] || !filled[x, y - k] || !filled[x, y + k];
                        Color was = px[(oy + y) * w + ox + x];
                        float grey = was.r * .3f + was.g * .5f + was.b * .2f;
                        var c = rim ? new Color(.46f, .40f, .86f) * (.55f + grey * .9f) : Color.Lerp(was, new Color(grey * .98f, grey * 1.02f, grey * 1.3f), .45f);
                        c.a = 1f; Put(px, w, ox + x, oy + y, c);
                    }
            // A dark outline round the cube so it reads on any slot background.
            for (int y = 0; y < Cell; y++)
                for (int x = 0; x < Cell; x++)
                {
                    if (filled[x, y]) continue;
                    bool next = (x > 0 && filled[x - 1, y]) || (x < Cell - 1 && filled[x + 1, y]) || (y > 0 && filled[x, y - 1]) || (y < Cell - 1 && filled[x, y + 1]);
                    if (next) Put(px, w, ox + x, oy + y, Outline);
                }
        }
    }
}
