using System.Reflection;
using UnityEngine;

namespace Autonomia.EditorTools
{
    /// <summary>
    /// Checks for the realistic block pictures (World/BlockSheets.cs, Resources/Blocks).
    ///   Unity.exe -batchmode -projectPath . -executeMethod Autonomia.EditorTools.BlockSheetTests.Run [-shotOut C:/folder]
    /// Needs a graphics device for the pictures only; with -nographics it runs the checks.
    /// </summary>
    public static class BlockSheetTests
    {
        static int fails;
        static void Check(bool ok, string what) { Debug.Log((ok ? "[PASS] " : "[FAIL] ") + what); if (!ok) fails++; }

        public static void Run()
        {
            fails = 0;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var atlas = BlockAtlas.Create(detailed: true);
            Debug.Log("[Autonomia] atlas made in " + watch.ElapsedMilliseconds + " ms");
            const int P = 64;
            Check(atlas.width == BlockInfo.TileCount * P && atlas.width <= 16384, "the atlas has 64 px per block and fits a graphics card: " + atlas.width + " x " + atlas.height);
            Check(atlas.mipmapCount == 7, "the smallest level has one pixel per block");

            BlockType[] real = { BlockType.Grass, BlockType.Dirt, BlockType.Stone, BlockType.SoftStone, BlockType.HardStone, BlockType.Water, BlockType.Log, BlockType.RubberLog,
                BlockType.Planks, BlockType.Leaves, BlockType.LeavesLight, BlockType.PineNeedles, BlockType.BerryBush, BlockType.OilStone, BlockType.CoalOre, BlockType.IronOre, BlockType.CopperOre,
                BlockType.TinOre, BlockType.ZincOre, BlockType.NickelOre, BlockType.GoldOre, BlockType.CobaltineOre, BlockType.UraniumOre, BlockType.RubyOre, BlockType.CoalOreT2, BlockType.IronOreT2,
                BlockType.CopperOreT2, BlockType.TinOreT2, BlockType.RubyOreT2, BlockType.BauxiteOre, BlockType.SapphireOre, BlockType.TitaniumOre, BlockType.DiamondOre };
            string missing = "";
            foreach (var b in real) for (int f = 0; f < 4; f++) if (!BlockSheets.Has(BlockInfo.Tile(b, f))) missing += " " + b;
            Check(missing == "", "every ground, rock, ore, wood and leaf block has its picture" + missing);

            // No two sheets on top of each other, all inside the atlas.
            var used = new int[BlockInfo.TileCount, BlockAtlas.Rows]; bool apart = true, inside = true;
            for (int t = 0; t < BlockAtlas.Terrain.Length; t++)
            {
                var s = BlockAtlas.Terrain[t];
                for (int x = s.X; x < s.X + s.Span; x++)
                    for (int y = s.Y; y < s.Y + s.Span; y++)
                    {
                        if (x >= BlockInfo.TileCount || y >= BlockAtlas.Rows || y < 1) { inside = false; continue; }
                        if (used[x, y] != 0) apart = false;
                        used[x, y] = t + 1;
                    }
            }
            Check(inside, "every sheet lies inside the atlas"); Check(apart, "no two sheets overlap");

            // Every ore stands out from the rock it sits in: enough pixels of clearly another colour in every single block of the sheet.
            foreach (var b in real)
            {
                if (!BlockInfo.IsOre(b)) continue;
                var s = BlockAtlas.Terrain[BlockInfo.Tile(b, 2)];
                bool softHost = b == BlockType.CoalOre || b == BlockType.IronOre || b == BlockType.CopperOre || b == BlockType.TinOre || b == BlockType.CobaltineOre || b == BlockType.RubyOre;
                var host = BlockAtlas.Terrain[softHost ? 18 : 3];
                float least = 1f;
                for (int c = 0; c < 16; c++)
                {
                    int bx = c % 4, by = c / 4, other = 0;
                    var a = atlas.GetPixels((s.X + bx) * P, (s.Y + by) * P, P, P); var r = atlas.GetPixels((host.X + bx) * P, (host.Y + by) * P, P, P);
                    for (int i = 0; i < a.Length; i++) if (Mathf.Abs(a[i].r - r[i].r) + Mathf.Abs(a[i].g - r[i].g) + Mathf.Abs(a[i].b - r[i].b) > 0.3f) other++;
                    least = Mathf.Min(least, other / (float)a.Length);
                }
                Check(least > 0.09f, b + " shows on at least " + (least * 100).ToString("0") + "% of every block");
            }

            // Sheets repeat without a seam: the step over the edge is no bigger than the steps inside.
            foreach (var b in new[] { BlockType.Grass, BlockType.Dirt, BlockType.Stone, BlockType.SoftStone, BlockType.HardStone, BlockType.Water, BlockType.Leaves, BlockType.IronOre })
            {
                var s = BlockAtlas.Terrain[BlockInfo.Tile(b, 0)]; int w = s.Span * P;
                float Step(int x0, int x1) { float sum = 0; for (int y = 0; y < w; y++) { Color p = atlas.GetPixel(s.X * P + x0, s.Y * P + y), q = atlas.GetPixel(s.X * P + x1, s.Y * P + y); sum += Mathf.Abs(p.g - q.g); } return sum / w; }
                float seam = Step(w - 1, 0), usual = 0; for (int k = 1; k < 9; k++) usual += Step(k * 17, k * 17 + 1) / 8f;
                Check(seam < usual * 1.5f + 0.01f, b + " runs on over the edge of its sheet (" + seam.ToString("0.000") + " against " + usual.ToString("0.000") + ")");
            }

            // A system without room for the full size gets the same pictures at half of it.
            var half = BlockAtlas.Create(detailed: true, small: true);
            Check(half.width == BlockInfo.TileCount * 32 && half.width <= 8192 && half.height == BlockAtlas.Rows * 32, "the half-size atlas fits where 8192 px is the limit: " + half.width + " x " + half.height);
            float off = 0f; var big = atlas.GetPixels32(1); var low = half.GetPixels32(0);
            for (int i = 0; i < big.Length; i += 97) off = Mathf.Max(off, Mathf.Abs(big[i].r - low[i].r), Mathf.Abs(big[i].g - low[i].g), Mathf.Abs(big[i].b - low[i].b));
            Check(big.Length == low.Length && off <= 2f, "and shows the same as the full one (largest difference " + off + " of 255)");
            Object.DestroyImmediate(half);

            var plain = BlockAtlas.Create();
            Check(plain.width == BlockInfo.TileCount * 16 && plain.height == 32, "the small atlas for icons and drops is unchanged in size");
            Object.DestroyImmediate(plain);
            var args = System.Environment.GetCommandLineArgs(); int at = System.Array.IndexOf(args, "-shotOut");
            if (at > 0) Shots(args[at + 1], atlas); else Object.DestroyImmediate(atlas);
            Debug.Log(fails == 0 ? "[Autonomia] BLOCK SHEETS PASSED" : "[Autonomia] BLOCK SHEETS FAILED: " + fails);
            if (Application.isBatchMode) UnityEditor.EditorApplication.Exit(fails == 0 ? 0 : 1);
        }

        // Every changed block in one picture: a bank with the ground layers, all ores, a tree, boards and a pond.
        static void Shots(string folder, Texture2D atlas)
        {
            System.IO.Directory.CreateDirectory(folder);
            System.IO.File.WriteAllBytes(folder + "/atlas.png", atlas.EncodeToPNG());
            var root = new GameObject("BlockSheetSnapshot");
            var world = root.AddComponent<VoxelWorld>();
            world.Init(12345, new Material(Resources.Load<Shader>("VoxelUnlit")) { mainTexture = atlas });
            int mid = WorldSettings.SizeBlocks / 2;
            var o = new Vector3Int(mid + 2, WorldSettings.Height - 30, mid + 2);
            void Put(int x, int y, int z, BlockType b) => world.SetBlock(o.x + x, o.y + y, o.z + z, b);
            for (int x = 0; x < 22; x++)
                for (int z = 0; z < 12; z++)
                    for (int y = -9; y <= 0; y++)
                        Put(x, y, z, y == 0 ? BlockType.Grass : y >= -2 ? BlockType.Dirt : y >= -5 ? BlockType.SoftStone : y >= -7 ? BlockType.Stone : BlockType.HardStone);
            BlockType[] softOre = { BlockType.CoalOre, BlockType.IronOre, BlockType.CopperOre, BlockType.TinOre, BlockType.CobaltineOre, BlockType.RubyOre };
            BlockType[] ore = { BlockType.CoalOreT2, BlockType.IronOreT2, BlockType.CopperOreT2, BlockType.TinOreT2, BlockType.RubyOreT2, BlockType.BauxiteOre, BlockType.SapphireOre, BlockType.ZincOre, BlockType.NickelOre, BlockType.GoldOre, BlockType.UraniumOre };
            for (int i = 0; i < softOre.Length; i++) { Put(1 + i * 3, -4, 0, softOre[i]); Put(2 + i * 3, -4, 0, softOre[i]); Put(2 + i * 3, -5, 0, softOre[i]); }
            for (int i = 0; i < ore.Length; i++) Put(i * 2, -7 + i % 2, 0, ore[i]);
            for (int y = 1; y <= 5; y++) Put(4, y, 5, BlockType.Log);
            for (int x = 2; x <= 6; x++) for (int z = 3; z <= 7; z++) for (int y = 5; y <= 7; y++) if ((x != 4 || z != 5 || y > 5) && Mathf.Abs(x - 4) + Mathf.Abs(z - 5) + (y == 7 ? 1 : 0) < 4) Put(x, y, z, BlockType.Leaves);
            for (int y = 1; y <= 3; y++) { Put(9, y, 9, BlockType.RubberLog); Put(12, y, 9, BlockType.Log); }
            for (int x = 8; x <= 13; x++) Put(x, 4, 9, x < 11 ? BlockType.LeavesLight : BlockType.PineNeedles);
            for (int x = 15; x < 20; x++) for (int y = 1; y < 4; y++) Put(x, y, 9, BlockType.Planks);
            for (int x = 13; x < 20; x++) for (int z = 2; z < 7; z++) Put(x, 0, z, BlockType.Water);
            Put(8, 1, 3, BlockType.Log); Put(8, 1, 4, BlockType.BerryBush); Put(10, 1, 3, BlockType.BerryBushPicked);
            for (int x = 7; x < 11; x++) Put(x, 0, 1, BlockType.TilledSoil);
            for (int cz = (o.z - 2) / Chunk.S; cz <= (o.z + 13) / Chunk.S; cz++) for (int cx = (o.x - 2) / Chunk.S; cx <= (o.x + 23) / Chunk.S; cx++) world.EnsureMesh(cx, cz);

            var camGo = new GameObject("Camera"); var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.55f, 0.70f, 0.85f); cam.nearClipPlane = 0.05f; cam.fieldOfView = 45f;
            void Shot(string name, Vector3 from, Vector3 to)
            {
                camGo.transform.position = o + from; camGo.transform.LookAt(o + to);
                var rt = new RenderTexture(1600, 900, 24) { antiAliasing = 4 }; cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
                var img = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false); img.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); img.Apply();
                System.IO.File.WriteAllBytes(folder + "/" + name + ".png", img.EncodeToPNG()); RenderTexture.active = null; cam.targetTexture = null;
            }
            Shot("all", new Vector3(11, 7, -17), new Vector3(11, -1.5f, 3)); Shot("ores", new Vector3(8, -4.6f, -8), new Vector3(8, -4.8f, 0)); Shot("top", new Vector3(12, 6, -3), new Vector3(10, 0.5f, 6));
            Object.DestroyImmediate(camGo); Object.DestroyImmediate(root);
        }
    }
}
