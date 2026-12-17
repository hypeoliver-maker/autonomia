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
            Debug.Log("Item icons saved to " + Path.GetFullPath(path));
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }
    }
}
