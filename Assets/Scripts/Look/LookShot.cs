using System.Collections;
using System.IO;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Pictures of the game's look for a visual check: Autonomia.exe -lookshot FOLDER (needs a window, not -nographics).
    /// Finds a lake shore, a meadow and a cave in a throwaway world and photographs them at different times and weathers, and
    /// writes the average frame time with fancy graphics on and off to times.txt.
    /// </summary>
    public sealed class LookShot : MonoBehaviour
    {
        static string Folder { get { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-lookshot"); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install() { if (Folder != null) new GameObject("Look shot").AddComponent<LookShot>(); }

        GameManager gm; DayNightCycle day; WeatherSystem weather;
        Vector3 at; float yaw, pitch;

        IEnumerator Start()
        {
            yield return null; yield return null;
            AudioListener.volume = 0f;
            Directory.CreateDirectory(Folder);
            bool had = GameSettings.FancyLook, debug = GameSettings.ShowDebug;
            GameSettings.FancyLook = true; GameSettings.ShowDebug = false;
            QualitySettings.vSyncCount = 0;
            gm = GameManager.Instance;
            var info = SaveSystem.Create("lookshot-temp", 12345);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(1f);
            gm.SetDevMode(true);
            foreach (var s in FindObjectsByType<GoblinSpawner>(FindObjectsSortMode.None)) s.enabled = false;
            day = FindAnyObjectByType<DayNightCycle>(); weather = FindAnyObjectByType<WeatherSystem>();
            day.paused = true;
            var g = gm.World.Generator;

            // A shore: land here, plenty of water ahead.
            Vector3 shore = Vector3.zero, meadow = Vector3.zero; float shoreYaw = 0;
            var start = gm.Player.transform.position;
            for (int r = 0; r < 900 && shore == Vector3.zero; r += 12)
            for (int a = 0; a < 360 && shore == Vector3.zero; a += 15)
            {
                int x = Mathf.FloorToInt(start.x + Mathf.Cos(a * Mathf.Deg2Rad) * r), z = Mathf.FloorToInt(start.z + Mathf.Sin(a * Mathf.Deg2Rad) * r);
                if (x < 200 || z < 200 || x > 9800 || z > 9800) continue;
                var c = g.Sample(x, z);
                if (c.Water > c.Ground) continue;
                for (int d = 0; d < 360; d += 45)
                {
                    var way = Quaternion.Euler(0, d, 0) * Vector3.forward; int wet = 0;
                    for (int k = 5; k < 45; k += 4) { var s = g.Sample(x + Mathf.RoundToInt(way.x * k), z + Mathf.RoundToInt(way.z * k)); if (s.Water > s.Ground) wet++; }
                    if (wet >= 9) { shore = new Vector3(x + .5f, Mathf.Max(c.Ground, c.Water) + 4.2f, z + .5f); shoreYaw = d; break; }
                }
            }
            for (int r = 0; r < 600 && meadow == Vector3.zero; r += 10)
            for (int a = 0; a < 360 && meadow == Vector3.zero; a += 20)
            {
                int x = Mathf.FloorToInt(start.x + Mathf.Cos(a * Mathf.Deg2Rad) * r), z = Mathf.FloorToInt(start.z + Mathf.Sin(a * Mathf.Deg2Rad) * r), grass = 0;
                if (x < 200 || z < 200 || x > 9800 || z > 9800) continue;
                for (int k = 0; k < 9; k++) if (NatureGround.TopSurface(gm.World, x + (k % 3) * 6 - 6, z + (k / 3) * 6 - 6, out var b, out _) && b == BlockType.Grass) grass++;
                if (grass == 9 && NatureGround.TopSurface(gm.World, x, z, out _, out int y)) meadow = new Vector3(x + .5f, y + 1.7f, z + .5f);
            }

            weather.Set(WeatherSystem.Kind.Clear);
            SharedClock.Seconds = 400;
            yield return Shot("01-meadow-noon", meadow, 40, 6, 0.44f, 3f);
            yield return Shot("02-meadow-low-sun", meadow, 205, 0, 0.70f, 1f);
            yield return Shot("03-grass-close", meadow + Vector3.down * 0.6f, 100, 14, 0.38f, 1f);
            yield return Times("meadow");
            yield return Shot("04-shore-day", shore, shoreYaw, 10, 0.42f, 4f);
            yield return Times("shore");
            yield return Shot("05-shore-sunset", shore, 205, 4, 0.735f, 1f);
            yield return Shot("05b-sunset-west", meadow + Vector3.up * 14, SunYaw(0.735f), -6, 0.735f, 2f);
            yield return Shot("05c-over-the-trees", meadow + Vector3.up * 34, SunYaw(0.70f) + 40, 8, 0.70f, 3f);
            yield return Shot("06-shore-dusk", shore, shoreYaw, 2, 0.765f, 1f);
            yield return Shot("07-night-sky", meadow + Vector3.up * 2, 25, -35, 0.02f, 3f);
            yield return Shot("08-moon", meadow + Vector3.up * 2, 25, -52, 0.90f, 1f);
            yield return Shot("09-night-shore", shore, 25, -2, 0.86f, 3f);
            weather.Set(WeatherSystem.Kind.Storm);
            yield return Shot("10-storm", meadow, 40, 2, 0.5f, 14f);
            weather.Set(WeatherSystem.Kind.Fog);
            yield return Shot("11-fog", meadow, 40, 2, 0.5f, 14f);
            weather.Set(WeatherSystem.Kind.Clear);
            yield return new WaitForSeconds(10f);
            GameSettings.FancyLook = false;
            yield return Shot("12-plain-meadow", meadow, 40, 6, 0.44f, 2f);
            yield return Shot("13-plain-shore", shore, shoreYaw, 10, 0.42f, 3f);
            GameSettings.FancyLook = had; GameSettings.ShowDebug = debug; GameSettings.Save();
            gm.ExitToTitle();
            SaveSystem.Delete(info);
            Debug.Log("[LookShot] FINISHED");
            Application.Quit(0);
        }

        void LateUpdate()
        {
            if (gm == null || !gm.InGame || at == Vector3.zero) return;
            var cam = Camera.main.transform;
            cam.position = at; cam.rotation = Quaternion.Euler(pitch, yaw, 0);
        }

        /// <summary>Which way to look to see the sun at this time of day.</summary>
        float SunYaw(float time)
        {
            float was = day.timeOfDay; day.timeOfDay = time;
            day.SendMessage("Update");
            var d = day.SunDirection; day.timeOfDay = was;
            return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        }

        IEnumerator Shot(string name, Vector3 where, float y, float p, float time, float wait)
        {
            if (where == Vector3.zero) { Debug.Log("[LookShot] no place for " + name); yield break; }
            at = where; yaw = y; pitch = p; day.timeOfDay = time;
            gm.Player.Teleport(where);
            yield return new WaitForSeconds(wait);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(Folder, name + ".png"));
            yield return null; yield return null;
        }

        IEnumerator Times(string name)
        {
            foreach (bool fancy in new[] { true, false })
            {
                GameSettings.FancyLook = fancy;
                yield return new WaitForSeconds(1f);
                float t = Time.realtimeSinceStartup; int f = Time.frameCount;
                yield return new WaitForSeconds(2f);
                File.AppendAllText(Path.Combine(Folder, "times.txt"), $"{name} fancy={fancy}: {(Time.realtimeSinceStartup - t) * 1000f / (Time.frameCount - f):0.00} ms a frame\n");
            }
            GameSettings.FancyLook = true;
        }
    }
}
