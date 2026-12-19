using System.IO;
using UnityEditor;
using UnityEngine;

namespace Autonomia.EditorTools
{
    /// <summary>
    /// Menu Autonomia > Biome map: the biome map of a world (seed 12345) as a coloured picture (Build/BiomeMap.png in the
    /// project folder, one pixel = 20 x 20 blocks, north at the top) and a text grid, the share of the world each
    /// biome covers, and the checks in World/BiomeSurvey.cs. Takes about half a minute (it also builds real chunks).
    /// Headless: Unity.exe -batchmode -quit -projectPath ... -executeMethod Autonomia.EditorTools.BiomeReport.Run
    /// </summary>
    public static class BiomeReport
    {
        const int Seed = 12345;

        [MenuItem("Autonomia/Biome map")]
        public static void Menu()
        {
            string text = Build(out string png);
            Debug.Log(text);
            EditorUtility.DisplayDialog("Biome map", "Picture: " + png + "\n\nThe full report is in the Console.\n\n" + Last(text), "OK");
            EditorUtility.RevealInFinder(png);
        }

        public static void Run() => Debug.Log(Build(out _));

        static string Build(out string png)
        {
            string text = BiomeSurvey.Run(Seed, out var pixels, out int side);
            // Texture rows go bottom to top, which puts north (+z, the last rows) at the top of the picture.
            var tex = new Texture2D(side, side, TextureFormat.RGBA32, false);
            tex.SetPixels32(pixels);
            tex.Apply();
            png = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Build", "BiomeMap.png"));   // Build/ is ignored by git
            Directory.CreateDirectory(Path.GetDirectoryName(png));
            File.WriteAllBytes(png, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            return text;
        }

        static string Last(string text)
        {
            var lines = text.TrimEnd().Split('\n');
            var sb = new System.Text.StringBuilder();
            foreach (var l in lines) if (l.StartsWith("BIOMES ") && !l.StartsWith("BIOMES text") && l.Length < 200) sb.AppendLine(l.Substring(7));
            return sb.ToString();
        }
    }
}
