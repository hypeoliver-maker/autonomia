using System;
using System.IO;
using UnityEngine;

namespace Autonomia.EditorTools
{
    /// <summary>
    /// Pictures of everything held in one hand (Models/HandView.cs, HeldModels.cs) as you see it in first person: all of them at
    /// rest, and the blows of the swords, the knife and the hand. Needs a graphics device (no -nographics):
    /// Unity.exe -batchmode -projectPath ... -executeMethod Autonomia.EditorTools.HeldPreview.Render -heldOut C:/folder
    /// </summary>
    public static class HeldPreview
    {
        const int W = 480, H = 270;
        static Camera cam; static RenderTexture rt; static Material white, blocks, icons;
        static Transform rig, picture, arm;

        public static void Render()
        {
            string folder = ".";
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-heldOut") folder = args[i + 1];
            Directory.CreateDirectory(folder);
            rt = new RenderTexture(W, H, 24) { antiAliasing = 4 };
            white = BoxMesh.WhiteMaterial(); blocks = HandView.BlockLook(); icons = HandView.IconLook();
            var go = new GameObject("Cam");
            cam = go.AddComponent<Camera>();
            cam.fieldOfView = 70f; cam.nearClipPlane = 0.05f; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.55f, 0.70f, 0.86f); cam.targetTexture = rt;
            Transform Part(string n, Transform p) { var t = new GameObject(n).transform; t.SetParent(p, false); t.gameObject.AddComponent<MeshFilter>(); t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = white; return t; }
            rig = Part("Rig", go.transform); rig.localScale = Vector3.one * ToolView.Scale;
            picture = Part("Picture", rig); arm = Part("Arm", go.transform);
            arm.GetComponent<MeshFilter>().sharedMesh = ToolView.ArmMesh();
            var ground = Part("Ground", null);
            var g = new BoxMesh(); g.Add(new Vector3(-8, -2.1f, 0), new Vector3(8, -1.6f, 14), new Color(0.36f, 0.52f, 0.28f)); ground.GetComponent<MeshFilter>().sharedMesh = g.ToMesh("Ground");

            var ids = new[]
            {
                (ushort)ItemId.IronSword, (ushort)ItemId.RubySword, (ushort)ItemId.FlintKnife, (ushort)ItemId.FlintSaw, (ushort)ItemId.Chisel,
                (ushort)ItemId.TreeTap, (ushort)ItemId.Stick, (ushort)ItemId.ExplosiveCharge, (ushort)ItemId.RecipeBook, (ushort)BlockType.Torch,
                (ushort)BlockType.Lantern, (ushort)ItemId.RawChicken, (ushort)ItemId.CookedChicken, (ushort)ItemId.RawMeat, (ushort)ItemId.CookedMeat,
                (ushort)ItemId.RawFish, (ushort)ItemId.CookedFish, (ushort)ItemId.DiamondSword, (ushort)ItemId.TitaniumIngot, (ushort)ItemId.GoldIngot,
                (ushort)BlockType.Stone, (ushort)BlockType.Planks, (ushort)ItemId.Coal, (ushort)ItemId.Rubber, (ushort)0,
            };
            Sheet(Path.Combine(folder, "held.png"), 5, 5, i => (ids[i], -1f, false));
            var movers = new[] { (ushort)ItemId.IronSword, (ushort)ItemId.DiamondSword, (ushort)ItemId.FlintKnife, (ushort)0 };
            float[] at = { 0.12f, 0.22f, 0.33f, 0.48f, 0.75f };
            Sheet(Path.Combine(folder, "blows.png"), 5, 4, i => (movers[i / 5], at[i % 5], i / 5 == 1));
            Debug.Log("[Autonomia] Held preview -> " + folder);
            UnityEditor.EditorApplication.Exit(0);
        }

        static void Sheet(string file, int cols, int rows, Func<int, (ushort id, float t, bool back)> what)
        {
            var sheet = new Texture2D(W * cols, H * rows, TextureFormat.RGB24, false);
            var shot = new Texture2D(W, H, TextureFormat.RGB24, false);
            for (int i = 0; i < cols * rows; i++)
            {
                var (id, t, back) = what(i);
                rig.GetComponent<MeshFilter>().sharedMesh = HandView.BuildShape(id, out var mesh, out bool block);
                picture.GetComponent<MeshFilter>().sharedMesh = mesh;
                picture.GetComponent<MeshRenderer>().sharedMaterial = HomeBlocks.OfItem(id) != null ? HomeArt.ItemMaterial : block ? blocks : icons;
                HandView.PoseOf(id, t, back, out var pos, out var rot);
                rig.localPosition = pos; rig.localRotation = rot;
                ToolView.PlaceArm(arm, HandView.ShoulderFor(id), pos, ToolView.ForearmRight);
                cam.Render();
                RenderTexture.active = rt;
                shot.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                for (int x = 0; x < W; x++) shot.SetPixel(x, 0, Color.black);
                for (int y = 0; y < H; y++) shot.SetPixel(0, y, Color.black);
                sheet.SetPixels(i % cols * W, (rows - 1 - i / cols) * H, W, H, shot.GetPixels());
            }
            RenderTexture.active = null;
            sheet.Apply();
            File.WriteAllBytes(file, sheet.EncodeToPNG());
        }
    }
}
