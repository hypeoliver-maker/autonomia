using System;
using System.IO;
using UnityEngine;

namespace Autonomia.EditorTools
{
    /// <summary>
    /// Pictures of the player model (Character/PlayerFigure.cs): the classes from three sides, every hair style, beard and
    /// expression, the armor and the poses. Needs a graphics device (no -nographics):
    /// Unity.exe -batchmode -projectPath ... -executeMethod Autonomia.EditorTools.FigurePreview.Render -figureOut C:/folder
    /// </summary>
    public static class FigurePreview
    {
        static Camera cam; static RenderTexture rt; static int W, H;

        public static void Render()
        {
            string folder = ".";
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-figureOut") folder = args[i + 1];
            Directory.CreateDirectory(folder);
            cam = new GameObject("Cam").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.13f, 0.18f, 0.23f); cam.nearClipPlane = 0.05f;
            float t0 = Time.realtimeSinceStartup;
            var him = Appearance.Default; him.Beard = FacialHair.ShortBeard;
            var her = new Appearance { Female = true, Skin = 2, Eyes = 3, HairColour = 6, Hair = HairStyle.Ponytail, Face = Expression.Smile };

            Size(300, 520);
            Sheet(folder, "classes.png", 8, 2, i =>
            {
                var f = PlayerFigure.Create("f" + i, null, i < 8 ? him : her, (PlayerClass)(i % 8 / 2), true);
                Pose(f, new PlayerFigure.Motion(), 0.6f);
                f.transform.rotation = Quaternion.Euler(0f, i % 2 == 0 ? 24f : 205f, 0f);
                Aim(0.93f, 5.2f, 23f);
                return f;
            });
            Debug.Log("[Autonomia] a figure takes " + ((Time.realtimeSinceStartup - t0) / 16f * 1000f).ToString("0") + " ms with its picture");

            Size(260, 280);
            Sheet(folder, "hair.png", 6, 4, i =>
            {
                var a = new Appearance { Female = i % 12 >= 7, Skin = (byte)(i % 12 % 8), Eyes = (byte)(i % 8), HairColour = (byte)(i % 12 % 10), Hair = (HairStyle)(i % 12) };
                var f = PlayerFigure.Create("h" + i, null, a, PlayerClass.Survivor, true);
                Pose(f, new PlayerFigure.Motion(), 0.6f);
                f.transform.rotation = Quaternion.Euler(0f, i < 12 ? 28f : 215f, 0f);
                Aim(1.58f, 2.3f, 23f);
                return f;
            });
            Sheet(folder, "faces.png", 8, 3, i =>
            {
                var a = new Appearance { Female = i / 8 == 1, Skin = (byte)(i / 8 == 2 ? i % 8 : 1), Eyes = (byte)(i % 8), HairColour = (byte)(i / 8 == 2 ? i % 8 : 3), Hair = i / 8 == 1 ? HairStyle.Bob : HairStyle.SideParting };
                a.Face = i / 8 < 2 ? (Expression)(i % 8) : Expression.Calm;
                if (i / 8 == 2) a.Beard = (FacialHair)(i % 8);
                var f = PlayerFigure.Create("x" + i, null, a, PlayerClass.Survivor, true);
                Pose(f, new PlayerFigure.Motion(), 0.6f);
                f.transform.rotation = Quaternion.Euler(0f, i / 8 == 2 ? 24f : 8f, 0f);
                Aim(1.63f, 1.55f, 23f);
                return f;
            });

            Size(300, 520);
            Sheet(folder, "gear.png", 8, 2, i =>
            {
                int n = i % 8;
                var f = PlayerFigure.Create("g" + i, null, i < 8 ? him : her, PlayerClass.Survivor, true);
                ushort pack = (ushort)(n % 3 == 0 ? ItemId.Jetpack : n % 3 == 1 ? ItemId.BatteryPack : ItemId.Hoverpack);
                f.Wear(n == 7 ? new[] { (ushort)ItemId.LanternHelmet, (ushort)0, (ushort)0, (ushort)ItemId.Jetpack, (ushort)ItemId.Wristwatch }
                    : new[] { (ushort)Armor.Piece(n, EquipSlot.Head), (ushort)Armor.Piece(n, EquipSlot.Torso), (ushort)Armor.Piece(n, EquipSlot.Legs), pack, (ushort)ItemId.Wristwatch });
                Pose(f, new PlayerFigure.Motion(), 0.6f);
                f.transform.rotation = Quaternion.Euler(0f, i < 8 ? 28f : 210f, 0f);
                Aim(0.95f, 5.4f, 23f);
                return f;
            });

            Sheet(folder, "poses.png", 9, 2, i =>
            {
                var cls = (PlayerClass)(i % 4);
                var f = PlayerFigure.Create("p" + i, null, i % 2 == 0 ? him : her, cls, true);
                var m = new PlayerFigure.Motion();
                int n = i % 9;
                if (n < 3) m.Walk = new Vector2(0f, 4.2f);
                else if (n < 5) m.Walk = new Vector2(0f, 6.5f);
                else if (n == 5) m.Crouching = true;
                else if (n == 6) m.Up = 4f;
                else if (n == 7) m.Dead = true;
                if (n == 8) f.Hold((ushort)ItemId.IronSword);
                if (n == 0) f.Hold((ushort)BlockType.Torch);
                if (n == 4) f.Hold((ushort)ItemId.IronPickaxe);
                if (n == 5) f.Hold((ushort)BlockType.Stone);
                Pose(f, m, 1f + n * 0.11f);
                if (n == 8) { f.Swing(0.35f); Pose(f, m, i < 9 ? 0.11f : 0.2f); }
                f.transform.rotation = Quaternion.Euler(0f, i < 9 ? 62f : 20f, 0f);
                Aim(0.95f, 5.6f, 24f);
                return f;
            });
            Debug.Log("[Autonomia] Figure preview -> " + folder);
            UnityEditor.EditorApplication.Exit(0);
        }

        static void Size(int w, int h) { W = w; H = h; rt = new RenderTexture(W, H, 24) { antiAliasing = 8 }; cam.targetTexture = rt; }
        static void Pose(PlayerFigure f, PlayerFigure.Motion m, float seconds) { for (float t = 0; t < seconds; t += 1f / 60f) f.Animate(m, 1f / 60f); }
        static void Aim(float height, float distance, float fov) { cam.fieldOfView = fov; cam.transform.position = new Vector3(0f, height + distance * 0.06f, distance); cam.transform.LookAt(new Vector3(0f, height, 0f)); }

        static void Sheet(string folder, string file, int cols, int rows, Func<int, PlayerFigure> make)
        {
            var sheet = new Texture2D(W * cols, H * rows, TextureFormat.RGB24, false);
            var shot = new Texture2D(W, H, TextureFormat.RGB24, false);
            for (int i = 0; i < cols * rows; i++)
            {
                var f = make(i);
                cam.Render();
                RenderTexture.active = rt;
                shot.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                sheet.SetPixels(i % cols * W, (rows - 1 - i / cols) * H, W, H, shot.GetPixels());
                UnityEngine.Object.DestroyImmediate(f.gameObject);
            }
            RenderTexture.active = null;
            sheet.Apply();
            File.WriteAllBytes(Path.Combine(folder, file), sheet.EncodeToPNG());
        }
    }
}
