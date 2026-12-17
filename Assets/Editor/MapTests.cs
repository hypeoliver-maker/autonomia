using System;
using System.IO;
using UnityEngine;

namespace Autonomia.EditorTools
{
    /// <summary>Headless checks of the map: packing, colours, save data. Optional args: -mapPng file, -mapSeed n.</summary>
    public static class MapTests
    {
        static int failures;

        static void Check(bool ok, string what)
        {
            if (!ok) failures++;
            Debug.Log("[Autonomia] " + (ok ? "PASS " : "FAIL ") + what);
        }

        public static void Run()
        {
            failures = 0;
            try
            {
                // packing
                var state = new byte[1250 * 1250];
                for (int i = 0; i < state.Length; i += 7) state[i] = 2;
                string packed = MapSystem.Pack(state);
                var back = new byte[state.Length];
                MapSystem.Unpack(packed, back);
                bool same = true;
                for (int i = 0; i < state.Length; i++) if ((state[i] != 0) != (back[i] != 0)) { same = false; break; }
                Check(same, "pack/unpack keeps every explored square");
                Check(packed.Length < 400000, "packed map is small (" + packed.Length + " characters)");
                bool bad = false;
                try { MapSystem.Unpack("%%%not base64%%%", back); } catch (FormatException) { bad = true; }
                Check(bad, "damaged map text is rejected");

                // save data round trip
                var d = new SaveData { name = "t", mapSeen = packed, hasHome = true, homeX = 5.5f, homeY = 600f, homeZ = -2f, homeYaw = 90f };
                d.waypoints = new[] { new MapWaypoint { name = "Base", x = 1, y = 2, z = 3, color = 2 }, new MapWaypoint { name = "Mine", x = 40, y = 50, z = 60, color = 4 } };
                var d2 = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(d));
                Check(d2.hasHome && d2.homeX == 5.5f && d2.homeYaw == 90f, "home survives the save");
                Check(d2.waypoints.Length == 2 && d2.waypoints[1].name == "Mine" && d2.waypoints[1].z == 60, "waypoints survive the save");
                Check(d2.mapSeen == packed, "explored squares survive the save");
                var old = JsonUtility.FromJson<SaveData>("{\"name\":\"old\",\"seed\":5}");
                Check(!old.hasHome && old.waypoints == null && string.IsNullOrEmpty(old.mapSeen), "an old save without map data loads empty");

                // colours
                int seed = 12345;
                string a = Arg("-mapSeed"); if (a != null) int.TryParse(a, out seed);
                var gen = new WorldGenerator(seed);
                int water = 0, sand = 0, green = 0, snow = 0, rock = 0, n = 0;
                const int step = 40;
                for (int z = 0; z < WorldSettings.SizeBlocks; z += step)
                    for (int x = 0; x < WorldSettings.SizeBlocks; x += step)
                    {
                        Color32 c = MapSystem.Terrain(gen, x, z, 8);
                        n++;
                        if (c.b > c.r + 40 && c.b > c.g) water++;
                        else if (c.g > c.r + 15 && c.g > c.b + 40) green++;
                        else if (c.r > 235 && c.g > 235 && c.b > 235) snow++;
                        else if (c.r > 190 && c.g > 170 && c.b < 160) sand++;
                        else rock++;
                    }
                Debug.Log($"[Autonomia] map sample {n}: water {water}, green {green}, sand {sand}, rock {rock}, snow {snow}");
                Check(water > 0 && green > 0, "map colours show both water and land");

                string png = Arg("-mapPng");
                if (png != null)
                {
                    const int px = 625, cell = 16;
                    var tex = new Texture2D(px, px, TextureFormat.RGBA32, false);
                    var pix = new Color32[px * px];
                    for (int j = 0; j < px; j++)
                        for (int i = 0; i < px; i++) pix[j * px + i] = MapSystem.Terrain(gen, i * cell + cell / 2, j * cell + cell / 2, cell);
                    tex.SetPixels32(pix);
                    File.WriteAllBytes(png, tex.EncodeToPNG());
                    Debug.Log("[Autonomia] wrote " + png);
                }
            }
            catch (Exception e) { failures++; Debug.LogError("[Autonomia] map test crashed: " + e); }
            Debug.Log(failures == 0 ? "[Autonomia] MAP TESTS PASSED" : "[Autonomia] MAP TESTS FAILED (" + failures + ")");
            if (Application.isBatchMode) UnityEditor.EditorApplication.Exit(failures == 0 ? 0 : 1);
        }

        static string Arg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == name) return args[i + 1];
            return null;
        }
    }
}
