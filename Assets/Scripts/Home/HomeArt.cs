using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The pictures of the home pieces (Resources/Home/home.bytes, painted by Tools/HomeTextures/paint.js). They fill two extra rows
    /// of the block atlas in the world, and a small texture of their own for icons, dropped items and moving parts.
    ///
    /// A picture is named by one number: below 1000 a tile of the block atlas, 1000 + n a sheet (2 x 2 blocks), 2000 + 4 n + q a
    /// quarter of a sheet, 3000 + i one flat colour.
    /// </summary>
    public static class HomeArt
    {
        public const int AtlasRows = 2, FirstRow = 17;
        const int Across = 16, SheetPx = 128, SheetRows = 5;   // of the picture file
        const float ItemRows = SheetRows * 2 + 1;   // of the small texture: the sheets, and the borrowed tiles above them

        public static int Sheet(HomeTile t) => 1000 + (int)t;
        public static int Quarter(HomeTile t, int q) => 2000 + (int)t * 4 + q;
        public static int Swatch(int i) => 3000 + i;

        // Tiles of the block atlas that home pieces use as well: they get a place in the small texture.
        static int[] borrowed;
        static int[] Borrowed => borrowed ?? (borrowed = new[] { 20, 33, BlockInfo.Tile(BlockType.MarbleBricks, 2), BlockInfo.Tile(BlockType.SandstoneBricks, 2), BlockInfo.Tile(BlockType.BasaltBricks, 2) });

        /// <summary>Texture coordinate of a point (0..1) of a picture. In the world v counts rows (ChunkMesher divides at the end).</summary>
        public static Vector2 Cell(int tile, int cu, int cv, Vector2 at, bool world)
        {
            const float pad = 0.004f;
            float u = Mathf.Lerp(pad, 1f - pad, at.x), v = Mathf.Lerp(pad, 1f - pad, at.y);
            if (tile < 1000)
            {
                if (!world)
                {
                    int i = Mathf.Max(0, System.Array.IndexOf(Borrowed, tile));
                    return new Vector2((i + u) / (Across * 2f), (SheetRows * 2 + v) / ItemRows);   // the row above the sheets
                }
                var s = BlockAtlas.Terrain[tile];
                return s.Span == 0 ? new Vector2((tile + u) / BlockInfo.TileCount, v)
                                   : new Vector2((s.X + (cu & (s.Span - 1)) + u) / BlockInfo.TileCount, s.Y + (cv & (s.Span - 1)) + v);
            }
            int sheet; float x, y;   // in blocks, from the sheet's lower left corner
            if (tile < 2000) { sheet = tile - 1000; x = (cu & 1) + u; y = (cv & 1) + v; }
            else if (tile < 3000) { int q = tile - 2000; sheet = q / 4; x = (q & 1) + u; y = ((q & 2) == 0 ? 1 : 0) + v; }
            else { int i = tile - 3000; sheet = (int)HomeTile.Swatches; x = (i % 8 + 0.5f) / 4f; y = (7 - i / 8 + 0.5f) / 4f; }
            if (world) return new Vector2((sheet * 2 + x) / BlockInfo.TileCount, FirstRow + y);
            return new Vector2((sheet % Across * 2 + x) / (Across * 2f), ((SheetRows - 1 - sheet / Across) * 2 + y) / ItemRows);
        }

        static Color32[] Read(out int w, out int h)
        {
            w = h = 0;
            var asset = Resources.Load<TextAsset>("Home/home");
            if (asset == null) { Debug.LogError("[Home] Resources/Home/home is missing"); return null; }
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            Color32[] px = null;
            if (tex.LoadImage(asset.bytes) && tex.width == Across * SheetPx) { px = tex.GetPixels32(); w = tex.width; h = tex.height; }
            else Debug.LogError("[Home] unusable picture");
            Drop(tex);
            return px;
        }

        static void Drop(Object o) { if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o); }

        /// <summary>The sheets into the two top rows of the block atlas. size: pixels per block, 64 or 32.</summary>
        public static void PaintInto(Unity.Collections.NativeArray<Color32> atlas, int stride, int size)
        {
            var px = Read(out int w, out int h);
            if (px == null) return;
            int k = 64 / size, n = SheetPx / k;
            var line = new Color32[n];
            foreach (HomeTile t in System.Enum.GetValues(typeof(HomeTile)))
            {
                int i = (int)t, sx = i % Across * SheetPx, sy = h - (i / Across + 1) * SheetPx;
                for (int y = 0; y < n; y++)
                {
                    for (int x = 0; x < n; x++) line[x] = At(px, w, sx + x * k, sy + y * k, k);
                    Unity.Collections.NativeArray<Color32>.Copy(line, 0, atlas, (FirstRow * size + y) * stride + i * 2 * size, n);
                }
            }
        }

        static Color32 At(Color32[] px, int w, int x, int y, int k)
        {
            if (k == 1) return px[y * w + x];
            Color32 a = px[y * w + x], b = px[y * w + x + 1], c = px[(y + 1) * w + x], d = px[(y + 1) * w + x + 1];
            return new Color32((byte)((a.r + b.r + c.r + d.r + 2) >> 2), (byte)((a.g + b.g + c.g + d.g + 2) >> 2), (byte)((a.b + b.b + c.b + d.b + 2) >> 2), (byte)((a.a + b.a + c.a + d.a + 2) >> 2));
        }

        // ---- loose models: icons, dropped items, things in your hand, moving parts ----

        static Color32[] itemPixels;
        static int itemW, itemH;
        static Texture2D itemTexture;

        /// <summary>The small texture at 32 px per block: the sheets, and above them the borrowed block tiles.</summary>
        public static Color32[] ItemPixels(out int w, out int h)
        {
            if (itemPixels == null)
            {
                const int b = 32;
                const int top = SheetRows * 2 * b;   // where the borrowed tiles start
                itemW = Across * 2 * b; itemH = top + b;
                itemPixels = new Color32[itemW * itemH];
                var px = Read(out int pw, out int ph);
                if (px != null)
                    for (int y = 0; y < ph / 2; y++)
                        for (int x = 0; x < itemW; x++) itemPixels[(y + top - ph / 2) * itemW + x] = At(px, pw, x * 2, y * 2, 2);
                var atlas = BlockAtlas.Create();   // 16 px a tile
                var ap = atlas.GetPixels32();
                for (int i = 0; i < Borrowed.Length; i++)
                    for (int y = 0; y < b; y++)
                        for (int x = 0; x < b; x++) itemPixels[(top + y) * itemW + i * b + x] = ap[y / 2 * atlas.width + Borrowed[i] * 16 + x / 2];
                Drop(atlas);
            }
            w = itemW; h = itemH;
            return itemPixels;
        }

        public static Texture2D ItemTexture
        {
            get
            {
                if (itemTexture == null)
                {
                    var px = ItemPixels(out int w, out int h);
                    itemTexture = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "HomeItems", hideFlags = HideFlags.DontSave };
                    itemTexture.SetPixels32(px);
                    itemTexture.Apply(false, false);
                }
                return itemTexture;
            }
        }

        static Material itemMaterial;
        /// <summary>The voxel shader with the small texture: night and lamps work on it as on the walls around it.</summary>
        public static Material ItemMaterial
        {
            get
            {
                if (itemMaterial == null) itemMaterial = new Material(Resources.Load<Shader>("VoxelUnlit")) { mainTexture = ItemTexture, name = "HomeItems", hideFlags = HideFlags.DontSave };
                return itemMaterial;
            }
        }

        static readonly Dictionary<ushort, Mesh> models = new Dictionary<ushort, Mesh>();
        /// <summary>The whole piece as a loose model, one block wide, its middle at zero.</summary>
        public static Mesh Model(ushort item)
        {
            if (models.TryGetValue(item, out var mesh) && mesh != null) return mesh;
            var m = Drawn(item);
            var box = Box(m);
            float k = 1f / Mathf.Max(1f, Mathf.Max(box.size.x, Mathf.Max(box.size.y, box.size.z)));
            for (int i = 0; i < m.V.Count; i++) m.V[i] = (m.V[i] - box.center) * k;
            mesh = m.ToMesh("Home item " + item);
            mesh.hideFlags = HideFlags.DontSave;
            models[item] = mesh;
            return mesh;
        }

        /// <summary>The piece as a small model standing on your fist. The caller owns it (HandView throws it away again).</summary>
        public static Mesh HeldMesh(ushort item)
        {
            var mesh = Object.Instantiate(Model(item));
            var v = mesh.vertices;
            var turn = Quaternion.Euler(0f, 62f, 0f);
            for (int i = 0; i < v.Length; i++) v[i] = turn * v[i] * 0.22f + new Vector3(0f, 0.14f, 0.02f);
            mesh.vertices = v;
            mesh.RecalculateBounds();
            return mesh;
        }

        static HomeMesh Drawn(ushort item)
        {
            var m = new HomeMesh();
            m.At(0, 0, 0, 0);
            var d = HomeBlocks.OfItem(item);
            if (d != null) HomeShapes.DrawAll(m, d, 0);
            return m;
        }

        static Bounds Box(HomeMesh m)
        {
            var b = new Bounds(m.V.Count > 0 ? m.V[0] : Vector3.zero, Vector3.zero);
            foreach (var v in m.V) b.Encapsulate(v);
            return b;
        }

        /// <summary>
        /// Draws the item's icon into a cell x cell square of an icon sheet: the real model seen from above and to the side, as the
        /// block icons are, three samples each way for clean edges, and the same dark outline.
        /// </summary>
        public static void DrawIcon(ushort item, Color32[] into, int stride, int ox, int oy, int cell, Color outline)
        {
            const int fine = 3;
            int n = cell * fine;
            var m = Drawn(item);
            var tex = ItemPixels(out int tw, out int th);
            var d = HomeBlocks.OfItem(item);
            // wall pieces hang facing you, everything else stands as the block icons do
            bool flat = d != null && (d.Place == HomePlace.Wall && d.Shape != HomeShape.Shelf || d.Shape == HomeShape.Door);
            var turn = flat ? Quaternion.Euler(-12, 24, 0) : d != null && (d.Shape == HomeShape.Rug || d.Shape == HomeShape.Mat || d.Shape == HomeShape.BearRug) ? Quaternion.Euler(-48, 0, 0) * Quaternion.Euler(0, 20, 0)
                : Quaternion.Euler(-30, 0, 0) * Quaternion.Euler(0, 45, 0);
            var p = new Vector3[m.V.Count];
            Vector2 lo = Vector2.one * 99, hi = -lo;
            for (int i = 0; i < p.Length; i++) { p[i] = turn * (m.V[i] - Vector3.one * 0.5f); lo = Vector2.Min(lo, p[i]); hi = Vector2.Max(hi, p[i]); }
            float size = Mathf.Max(hi.x - lo.x, hi.y - lo.y), k = (n - 2f * fine) / Mathf.Max(size, 0.35f);
            var mid = (lo + hi) * 0.5f;
            for (int i = 0; i < p.Length; i++) p[i] = new Vector3((p[i].x - mid.x) * k + n * 0.5f, (p[i].y - mid.y) * k + n * 0.5f, p[i].z);
            var colour = new Color[n * n]; var depth = new float[n * n];
            for (int i = 0; i < depth.Length; i++) depth[i] = float.MaxValue;
            void Fill(List<int> tris, bool glass)
            {
                for (int t = 0; t < tris.Count; t += 3)
                {
                    int a = tris[t], b = tris[t + 1], c = tris[t + 2];
                    Vector3 A = p[a], B = p[b], C = p[c];
                    float area = (B.x - A.x) * (C.y - A.y) - (B.y - A.y) * (C.x - A.x);
                    if (area >= -1e-5f && !glass) continue;   // clockwise = towards you
                    if (Mathf.Abs(area) < 1e-5f) continue;
                    int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(A.x, Mathf.Min(B.x, C.x)))), x1 = Mathf.Min(n - 1, Mathf.CeilToInt(Mathf.Max(A.x, Mathf.Max(B.x, C.x))));
                    int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(A.y, Mathf.Min(B.y, C.y)))), y1 = Mathf.Min(n - 1, Mathf.CeilToInt(Mathf.Max(A.y, Mathf.Max(B.y, C.y))));
                    for (int y = y0; y <= y1; y++)
                        for (int x = x0; x <= x1; x++)
                        {
                            float px = x + 0.5f, py = y + 0.5f;
                            float wb = ((px - A.x) * (C.y - A.y) - (py - A.y) * (C.x - A.x)) / area, wc = ((B.x - A.x) * (py - A.y) - (B.y - A.y) * (px - A.x)) / area, wa = 1f - wb - wc;
                            if (wa < 0f || wb < 0f || wc < 0f) continue;
                            float z = A.z * wa + B.z * wb + C.z * wc;
                            int at = y * n + x;
                            if (z >= depth[at]) continue;
                            var uv = m.Uv[a] * wa + m.Uv[b] * wb + m.Uv[c] * wc;
                            Color s = tex[Mathf.Clamp((int)(uv.y * th), 0, th - 1) * tw + Mathf.Clamp((int)(uv.x * tw), 0, tw - 1)];
                            Color v = (Color)m.C[a] * wa + (Color)m.C[b] * wb + (Color)m.C[c] * wc;
                            var o = new Color(s.r * v.r, s.g * v.g, s.b * v.b, 1f);
                            if (glass) { var u = colour[at]; o = u.a > 0f ? Color.Lerp(u, o, 0.4f) : new Color(o.r, o.g, o.b, 0.75f); }
                            else depth[at] = z;
                            colour[at] = o;
                        }
                }
            }
            Fill(m.T, false); Fill(m.GlassT, true);
            var filled = new bool[cell, cell];
            for (int y = 0; y < cell; y++)
                for (int x = 0; x < cell; x++)
                {
                    float r = 0, g = 0, b = 0, a = 0;
                    for (int j = 0; j < fine; j++) for (int i = 0; i < fine; i++) { var c = colour[(y * fine + j) * n + x * fine + i]; r += c.r * c.a; g += c.g * c.a; b += c.b * c.a; a += c.a; }
                    if (a < fine * fine * 0.4f) continue;
                    into[(oy + y) * stride + ox + x] = new Color(r / a * 1.06f, g / a * 1.06f, b / a * 1.06f, 1f);
                    filled[x, y] = true;
                }
            for (int y = 0; y < cell; y++)
                for (int x = 0; x < cell; x++)
                    if (!filled[x, y] && (x > 0 && filled[x - 1, y] || x < cell - 1 && filled[x + 1, y] || y > 0 && filled[x, y - 1] || y < cell - 1 && filled[x, y + 1])) into[(oy + y) * stride + ox + x] = outline;
        }
    }
}
