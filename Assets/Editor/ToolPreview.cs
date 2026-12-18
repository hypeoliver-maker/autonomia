using System;
using System.IO;
using UnityEngine;

namespace Autonomia.EditorTools
{
    /// <summary>
    /// Renders the held pickaxe and axes (Models/ToolView.cs) in first person at a few points of the swing,
    /// one row per tool: wound up, at rest, mid-strike, at impact. Needs a graphics device (batch mode without -nographics):
    /// Unity.exe -batchmode -projectPath ... -executeMethod Autonomia.EditorTools.ToolPreview.Render -toolOut C:\path\tools.png
    /// </summary>
    public static class ToolPreview
    {
        public static void Render()
        {
            string output = "tools.png";
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-toolOut") output = args[i + 1];

            const int w = 640, h = 360;
            ushort[] tools = { (ushort)ItemId.IronPickaxe, (ushort)ItemId.IronAxe, (ushort)ItemId.FlintAxe };
            float[] poses = { -1f, 0f, 0.55f, 1f };
            var sheet = new Texture2D(w * poses.Length, h * tools.Length, TextureFormat.RGB24, false);
            var rt = new RenderTexture(w, h, 24);
            var mat = BoxMesh.WhiteMaterial();

            var camGo = new GameObject("PreviewCam");
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 70f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 100f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.55f, 0.70f, 0.86f);
            cam.targetTexture = rt;

            // the block you aim at (2 m ahead, on the crosshair), one under it, and ground
            var scene = new BoxMesh();
            scene.Add(new Vector3(-0.5f, -0.5f, 2.0f), new Vector3(0.5f, 0.5f, 3.0f), new Color(0.50f, 0.50f, 0.52f));
            scene.Add(new Vector3(-0.5f, -1.5f, 2.0f), new Vector3(0.5f, -0.5f, 3.0f), new Color(0.42f, 0.42f, 0.44f));
            scene.Add(new Vector3(-6f, -2.1f, 0f), new Vector3(6f, -1.5f, 12f), new Color(0.36f, 0.52f, 0.28f));
            var sceneGo = new GameObject("PreviewScene");
            sceneGo.AddComponent<MeshFilter>().sharedMesh = scene.ToMesh("PreviewScene");
            sceneGo.AddComponent<MeshRenderer>().sharedMaterial = mat;

            Transform Part(string name, Mesh mesh)
            {
                var t = new GameObject(name).transform;
                t.SetParent(camGo.transform, false);
                t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = mat;
                return t;
            }
            var arm = ToolView.ArmMesh();
            var armR = Part("ArmR", arm);
            var armL = Part("ArmL", arm);
            var tool = Part("Tool", null);

            for (int row = 0; row < tools.Length; row++)
            {
                tool.GetComponent<MeshFilter>().sharedMesh = ToolView.BuildTool(tools[row]);
                for (int col = 0; col < poses.Length; col++)
                {
                    ToolView.PoseOf(tools[row], poses[col], out Vector3 pos, out Quaternion rot);
                    tool.localPosition = pos; tool.localRotation = rot; tool.localScale = Vector3.one * ToolView.Scale;
                    ToolView.PlaceArm(armR, ToolView.ShoulderRight, ToolView.ToolPoint(pos, rot, ToolView.GripRight), ToolView.ForearmRight);
                    ToolView.PlaceArm(armL, ToolView.ShoulderLeft, ToolView.ToolPoint(pos, rot, ToolView.GripLeft), ToolView.ForearmLeft);
                    cam.Render();
                    RenderTexture.active = rt;
                    var shot = new Texture2D(w, h, TextureFormat.RGB24, false);
                    shot.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                    shot.Apply();
                    sheet.SetPixels(col * w, (tools.Length - 1 - row) * h, w, h, shot.GetPixels());
                    UnityEngine.Object.DestroyImmediate(shot);
                }
            }
            // thin separators between the frames
            for (int x = 0; x < sheet.width; x++) for (int r = 1; r < tools.Length; r++) sheet.SetPixel(x, r * h, Color.black);
            for (int y = 0; y < sheet.height; y++) for (int c = 1; c < poses.Length; c++) sheet.SetPixel(c * w, y, Color.black);
            // the crosshair in each frame
            for (int r = 0; r < tools.Length; r++)
                for (int c = 0; c < poses.Length; c++)
                    for (int k = -6; k <= 6; k++)
                    {
                        sheet.SetPixel(c * w + w / 2 + k, r * h + h / 2, Color.white);
                        sheet.SetPixel(c * w + w / 2, r * h + h / 2 + k, Color.white);
                    }
            sheet.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(output, sheet.EncodeToPNG());
            Debug.Log("[Autonomia] Tool preview -> " + output);
            EditorExit();
        }

        static void EditorExit() => UnityEditor.EditorApplication.Exit(0);
    }
}
