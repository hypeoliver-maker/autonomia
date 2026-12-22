using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Autonomia.EditorTools
{
    /// <summary>
    /// Pictures of the farming update, to look at it without starting the game: every crop in its three stages with the three
    /// automatic farming blocks, close-ups, wild patches in a generated world, the icons, and the hoe in hand.
    /// Needs a graphics device (batch mode without -nographics):
    /// Unity.exe -batchmode -projectPath ... -executeMethod Autonomia.EditorTools.FarmPreview.Render -farmOut C:\path\folder
    /// </summary>
    public static class FarmPreview
    {
        static string folder = "Logs";
        static VoxelWorld world;
        static Camera cam;

        public static void Render()
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-farmOut") folder = args[i + 1];
            Directory.CreateDirectory(folder);
            bool ok = false;
            var root = new GameObject("Farm preview");
            try
            {
                Icons();
                Hoe();
                world = root.AddComponent<VoxelWorld>();
                world.Init(12345, new Material(Resources.Load<Shader>("VoxelUnlit")) { mainTexture = BlockAtlas.Create(detailed: true) });
                cam = new GameObject("Camera").AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.55f, 0.70f, 0.85f);
                cam.fieldOfView = 55f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 300f;
                Field();
                Wild();
                ok = true;
            }
            catch (Exception ex) { Debug.LogError("[FarmPreview] " + ex); }
            if (cam != null) UnityEngine.Object.DestroyImmediate(cam.gameObject);
            UnityEngine.Object.DestroyImmediate(root);
            Debug.Log("[FarmPreview] " + (ok ? "saved to " + Path.GetFullPath(folder) : "FAILED"));
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }

        static void Shot(string name, Vector3 from, Vector3 at, float fov = 55f)
        {
            cam.fieldOfView = fov;
            cam.transform.position = from;
            cam.transform.LookAt(at);
            var rt = new RenderTexture(1280, 720, 24) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var img = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            img.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            img.Apply();
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), img.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(img);
        }

        static void Mesh(Vector3Int a, Vector3Int b)
        {
            for (int cz = a.z / Chunk.S; cz <= b.z / Chunk.S; cz++)
                for (int cx = a.x / Chunk.S; cx <= b.x / Chunk.S; cx++) world.EnsureMesh(cx, cz);
        }

        static void Field()
        {
            int mid = WorldSettings.SizeBlocks / 2;
            var o = new Vector3Int(mid + 4, WorldSettings.Height - 30, mid + 4);
            void Put(int x, int y, int z, BlockType b) => world.SetBlock(o.x + x, o.y + y, o.z + z, b);
            world.BeginBatch();
            for (int z = -4; z <= 14; z++) for (int x = -4; x <= 20; x++) { Put(x, -1, z, BlockType.Grass); Put(x, -2, z, BlockType.Dirt); }
            // five crops side by side (3 wide), three rows of stages (2 deep), young in front
            for (int k = 0; k < Crops.Kinds; k++)
                for (int st = 1; st <= 3; st++)
                    for (int dz = 0; dz < 2; dz++)
                        for (int dx = 0; dx < 3; dx++)
                        {
                            Put(k * 3 + dx, -1, (st - 1) * 2 + dz, BlockType.TilledSoil);
                            Put(k * 3 + dx, 0, (st - 1) * 2 + dz, Crops.Block((CropKind)k, st));
                        }
            for (int x = 15; x < 18; x++) for (int z = 0; z < 3; z++) Put(x, -1, z, BlockType.TilledSoil);   // empty soil
            Put(3, 0, 8, BlockType.AutoFarm); Put(7, 0, 8, BlockType.IndustrialAutoFarm); Put(11, 0, 8, BlockType.AdvancedAutoFarm);
            world.EndBatch();
            Mesh(o + new Vector3Int(-4, 0, -4), o + new Vector3Int(21, 0, 15));
            Vector3 p = o;
            Shot("field", p + new Vector3(8.5f, 6.5f, -5.5f), p + new Vector3(8.5f, 0f, 3.6f));
            Shot("eye", p + new Vector3(-1.4f, 1.6f, -1.2f), p + new Vector3(6f, 0f, 5f), 65f);
            for (int k = 0; k < Crops.Kinds; k++)
                Shot("crop-" + (CropKind)k, p + new Vector3(k * 3 + 1.5f, 2.5f, -1.9f), p + new Vector3(k * 3 + 1.5f, 0.1f, 2.9f), 42f);
            Shot("machines", p + new Vector3(7.5f, 2.7f, 4.2f), p + new Vector3(7.5f, 0.3f, 8.5f), 62f);
            Shot("soil", p + new Vector3(18.6f, 1.5f, -1.6f), p + new Vector3(16.2f, -0.6f, 1.4f), 50f);
        }

        // The first patch of each crop near the middle of a real world.
        static void Wild()
        {
            var g = new WorldGenerator(12345);
            int mid = WorldSettings.SizeBlocks / 2 / FarmSettings.PatchCell;
            var found = new bool[Crops.Kinds];
            for (int r = 0; r < 60; r++)
                for (int cz = -r; cz <= r; cz++)
                    for (int cx = -r; cx <= r; cx++)
                    {
                        if (Mathf.Max(Mathf.Abs(cx), Mathf.Abs(cz)) != r) continue;
                        if (!WildCrops.Patch(g, mid + cx, mid + cz, out int x, out int z, out var kind, out _) || found[(int)kind]) continue;
                        int best = -1, bx = 0, bz = 0, n = 0;
                        for (int dz = -FarmSettings.PatchRadius; dz <= FarmSettings.PatchRadius; dz++)
                            for (int dx = -FarmSettings.PatchRadius; dx <= FarmSettings.PatchRadius; dx++)
                            {
                                int y = g.Sample(x + dx, z + dz).Ground + 1;
                                if (!Crops.IsCrop(world.GetBlock(x + dx, y, z + dz))) continue;
                                n++; best = y; bx = x + dx; bz = z + dz;
                            }
                        if (n < 4) continue;
                        found[(int)kind] = true;
                        Mesh(new Vector3Int(bx - 40, 0, bz - 40), new Vector3Int(bx + 40, 0, bz + 40));
                        var at = new Vector3(bx + 0.5f, best, bz + 0.5f);
                        Shot("wild-" + kind, at + new Vector3(-4.2f, 3.4f, -4.2f), at + new Vector3(0.6f, 0f, 0.6f), 60f);
                        Debug.Log($"[FarmPreview] wild {kind} at {bx}, {best}, {bz} ({n} plants)");
                    }
        }

        static void Icons()
        {
            const int scale = 8, cell = 32 * scale + 16;
            var ids = new[] { (ushort)ItemId.Hoe, (ushort)BlockType.TilledSoil, (ushort)BlockType.AutoFarm, (ushort)BlockType.IndustrialAutoFarm, (ushort)BlockType.AdvancedAutoFarm,
                (ushort)ItemId.Beetroot, (ushort)ItemId.Kale, (ushort)ItemId.Onion, (ushort)ItemId.Beans, (ushort)ItemId.Wheat,
                (ushort)ItemId.BeetrootSeeds, (ushort)ItemId.KaleSeeds, (ushort)ItemId.OnionSeeds, (ushort)ItemId.BeanSeeds, (ushort)ItemId.WheatSeeds };
            var src = ItemIcons.Atlas;
            var img = new Texture2D(cell * 5, cell * 3, TextureFormat.RGB24, false);
            var bg = new Color(0.56f, 0.60f, 0.62f);
            for (int y = 0; y < img.height; y++)
                for (int x = 0; x < img.width; x++)
                {
                    int col = x / cell, row = 2 - y / cell, px = (x % cell - 8) / scale, py = (y % cell - 8) / scale;
                    var c = bg;
                    if (x % cell >= 8 && y % cell >= 8 && px < 32 && py < 32 && ItemIcons.TryGet(ids[row * 5 + col], out var uv))
                    {
                        var s = src.GetPixel(Mathf.RoundToInt(uv.x * src.width) + px, Mathf.RoundToInt(uv.y * src.height) + py);
                        c = Color.Lerp(bg, new Color(s.r, s.g, s.b), s.a);
                    }
                    img.SetPixel(x, y, c);
                }
            img.Apply();
            File.WriteAllBytes(Path.Combine(folder, "icons.png"), img.EncodeToPNG());
        }

        static void Hoe()
        {
            const int w = 480, h = 270;
            float[] poses = { -1f, 0f, 0.55f, 1f };
            var sheet = new Texture2D(w * poses.Length, h, TextureFormat.RGB24, false);
            var rt = new RenderTexture(w, h, 24) { antiAliasing = 4 };
            var mat = BoxMesh.WhiteMaterial();
            var go = new GameObject("PreviewCam");
            var c = go.AddComponent<Camera>();
            c.fieldOfView = 70f; c.nearClipPlane = 0.05f; c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(0.55f, 0.70f, 0.86f);
            c.targetTexture = rt;
            Transform Part(Mesh mesh)
            {
                var t = new GameObject("part").transform;
                t.SetParent(go.transform, false);
                t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = mat;
                return t;
            }
            var armR = Part(ToolView.ArmMesh()); var armL = Part(ToolView.ArmMesh()); var tool = Part(ToolView.BuildTool((ushort)ItemId.Hoe));
            for (int i = 0; i < poses.Length; i++)
            {
                ToolView.PoseOf((ushort)ItemId.Hoe, poses[i], out var pos, out var rot);
                tool.localPosition = pos; tool.localRotation = rot; tool.localScale = Vector3.one * ToolView.Scale;
                ToolView.PlaceArm(armR, ToolView.ShoulderRight, ToolView.ToolPoint(pos, rot, ToolView.GripRight), ToolView.ForearmRight);
                ToolView.PlaceArm(armL, ToolView.ShoulderLeft, ToolView.ToolPoint(pos, rot, ToolView.GripLeft), ToolView.ForearmLeft);
                c.Render();
                RenderTexture.active = rt;
                sheet.ReadPixels(new Rect(0, 0, w, h), i * w, 0);
            }
            RenderTexture.active = null;
            sheet.Apply();
            File.WriteAllBytes(Path.Combine(folder, "hoe.png"), sheet.EncodeToPNG());
            c.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(go);
            UnityEngine.Object.DestroyImmediate(rt);
        }
    }
}
