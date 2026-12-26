using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Autonomia.EditorTools
{
    /// <summary>
    /// Saves the item icon sheet (Scripts/Icons/ItemIcons.cs) as a PNG, blown up 4x, to look at the
    /// pixel art outside the game, and checks that every block and item has an icon.
    /// Menu: Autonomia > Export item icons. Headless (editor closed):
    ///   Unity.exe -batchmode -nographics -projectPath . -executeMethod Autonomia.EditorTools.IconPreview.Export -iconOut C:/path/icons.png -quit
    /// </summary>
    public static class IconPreview
    {
        [MenuItem("Autonomia/Export item icons")]
        public static void Export()
        {
            string path = Path.Combine(Application.dataPath, "..", "Logs", "item-icons.png");
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-iconOut") path = args[i + 1];

            bool ok = true;
            foreach (BlockType b in Enum.GetValues(typeof(BlockType)))
                if (b != BlockType.Air && !ItemIcons.TryGet((ushort)b, out _)) { Debug.Log("[FAIL] no icon for block " + b); ok = false; }
            foreach (ItemId i in Enum.GetValues(typeof(ItemId)))
                if (i != ItemId.None && !ItemIcons.TryGet((ushort)i, out _)) { Debug.Log("[FAIL] no icon for item " + i); ok = false; }
            Debug.Log((ok ? "[PASS]" : "[FAIL]") + " every block and item has an icon");

            const int scale = 4;
            var src = ItemIcons.Atlas;
            var big = new Texture2D(src.width * scale, src.height * scale, TextureFormat.RGBA32, false);
            var bg = new Color(0.12f, 0.12f, 0.12f, 1f);
            for (int y = 0; y < big.height; y++)
                for (int x = 0; x < big.width; x++)
                {
                    var c = src.GetPixel(x / scale, y / scale);
                    big.SetPixel(x, y, Color.Lerp(bg, new Color(c.r, c.g, c.b, 1f), c.a));
                }
            big.Apply();
            File.WriteAllBytes(path, big.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(big);
            SaveNames(Path.ChangeExtension(path, ".txt"));
            Debug.Log("Item icons saved to " + Path.GetFullPath(path));
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-wireOut") ExportWires(args[i + 1]);
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }

        /// <summary>Next to the sheet: which picture is whose (column, row from the top, id, name).</summary>
        static void SaveNames(string path)
        {
            var src = ItemIcons.Atlas; int rows = src.height / ItemIcons.Cell;
            using (var o = new StreamWriter(path))
                for (int id = 1; id <= ushort.MaxValue; id++)
                    if (ItemIcons.TryGet((ushort)id, out Rect r))
                        o.WriteLine(Mathf.RoundToInt(r.x * src.width / ItemIcons.Cell) + " " + (rows - 1 - Mathf.RoundToInt(r.y * rows)) + " " + id + " " + (ItemInfo.IsBlock((ushort)id) ? ((BlockType)id).ToString() : ((ItemId)id).ToString()));
        }

        /// <summary>
        /// The wire tiles as ChunkMesher.AddWire reads them: the side of three blocks of wire in a row, then
        /// the cut end. Copper wire on top, insulated wire below, blown up 12x.
        /// </summary>
        static void ExportWires(string path)
        {
            const int scale = 12, blocks = 3, gap = 4;
            var atlas = BlockAtlas.Create();
            var kinds = new[] { (BlockType.CopperWire, 6, 4), (BlockType.InsulatedCopperWire, 5, 6) };
            int w = (blocks * 16 + gap + 6) * scale, h = (2 * 6 + gap * 3) * scale;
            var img = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var bg = new Color(0.12f, 0.12f, 0.12f, 1f);
            var fill = new Color[w * h];
            for (int i = 0; i < fill.Length; i++) fill[i] = bg;
            img.SetPixels(fill);
            int row = gap;
            foreach (var (type, lo, thick) in kinds)
            {
                int tile = BlockInfo.Tile(type, 0);
                for (int py = 0; py < thick; py++)
                {
                    for (int px = 0; px < blocks * 16; px++) Block(img, px, row + py, atlas.GetPixel(tile * 16 + px % 16, lo + py), scale);
                    for (int px = 0; px < thick; px++) Block(img, blocks * 16 + gap + px, row + py, atlas.GetPixel(tile * 16 + lo + px, py), scale);
                }
                row += 6 + gap;
            }
            img.Apply();
            File.WriteAllBytes(path, img.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(img);
            UnityEngine.Object.DestroyImmediate(atlas);
            Debug.Log("Wire preview saved to " + Path.GetFullPath(path));
        }

        static void Block(Texture2D img, int x, int y, Color c, int scale)
        {
            for (int dy = 0; dy < scale; dy++)
                for (int dx = 0; dx < scale; dx++) img.SetPixel(x * scale + dx, y * scale + dy, c);
        }
    }
}
