using System.Collections;
using System.IO;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Checks and pictures of the asteroid: Autonomia.exe -asteroidtest FOLDER. With -batchmode (but not -nographics) it needs no
    /// window; the picture with the countdown in it is only taken in a window.
    /// </summary>
    public sealed class AsteroidTest : MonoBehaviour
    {
        static string Folder { get { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-asteroidtest"); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install() { if (Folder != null) new GameObject("Asteroid test").AddComponent<AsteroidTest>(); }

        GameManager gm; DayNightCycle day;
        Vector3 at; float yaw, pitch, fov;
        int passed, failed;

        void Check(bool ok, string what) { if (ok) passed++; else failed++; Debug.Log("[Asteroid] " + (ok ? "PASS " : "FAIL ") + what); }

        static void SetDay(double days) { SharedClock.Slept = 0; SharedClock.Seconds = days * DayNightCycle.DaySeconds; }

        IEnumerator Start()
        {
            yield return null; yield return null;
            AudioListener.volume = 0f;
            Application.runInBackground = true;   // go on when another window is in front
            Directory.CreateDirectory(Folder);
            gm = GameManager.Instance;
            bool had = GameSettings.FancyLook, debug = GameSettings.ShowDebug;
            GameSettings.FancyLook = true; GameSettings.ShowDebug = false;

            var calm = SaveSystem.Create("asteroid-calm-temp", 12345, Difficulty.Peaceful);
            gm.OpenWorld(calm); yield return new WaitForSeconds(0.5f);
            Check(Asteroid.TotalDays == 0 && Shader.GetGlobalVector("_AsteroidLook").x == 0f, "a peaceful world has no asteroid");
            gm.ExitToTitle(); yield return null; SaveSystem.Delete(calm);

            var info = SaveSystem.Create("asteroid-temp", 12345);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(1f);
            gm.SetDevMode(true);
            foreach (var s in FindObjectsByType<GoblinSpawner>(FindObjectsSortMode.None)) s.enabled = false;
            day = FindAnyObjectByType<DayNightCycle>(); day.paused = true;
            FindAnyObjectByType<WeatherSystem>().Set(WeatherSystem.Kind.Clear);

            // counting
            Check(Asteroid.DaysLeft == 240, "a new normal world has 240 days (" + Asteroid.DaysLeft + ")");
            Check(Asteroid.LeftAfter(240, 0.94) == 240 && Asteroid.LeftAfter(240, 0.96) == 239 && Asteroid.LeftAfter(240, 1.96) == 238, "a day goes at every sunrise");
            Check(Asteroid.LeftAfter(240, 239.96) == 0 && Asteroid.LeftAfter(240, 900) == 0, "it stops at zero");
            Check(Asteroid.Text(300) == "300 days until impact" && Asteroid.Text(1) == "1 day until impact" && Asteroid.Text(0) == "Impact today", "the texts");
            bool grows = true;
            for (int d = 1; d <= 240; d++) grows &= Asteroid.RadiusAt(d / 240f) > Asteroid.RadiusAt((d - 1) / 240f) * 1.01f;
            Check(grows, "it is larger every single day");

            // a night slept through is a day gone
            var p0 = Vector3Int.FloorToInt(gm.Player.transform.position); int Y = p0.y + 50;
            for (int x = -2; x < 5; x++) for (int z = -2; z < 5; z++) gm.World.SetBlock(p0.x + x, Y - 1, p0.z + z, BlockType.Stone);
            var bed = new Vector3Int(p0.x + 2, Y, p0.z + 1);
            gm.World.SetHome(bed, HomeBlocks.State(HomeBlocks.BedStart, 0, 0)); gm.World.SetHome(bed + Vector3Int.forward, HomeBlocks.State(HomeBlocks.BedStart, 0, 1));
            gm.Player.Teleport(new Vector3(p0.x + .5f, Y + .01f, p0.z + .5f));
            SetDay(0.6); day.timeOfDay = 0.9f; yield return null;
            int before = Asteroid.DaysLeft;
            gm.Player.GetComponent<BlockInteraction>().TestUse(bed, bed + Vector3Int.back);
            for (float t = 0; t < 15f && Sleep.Lying; t += Time.deltaTime) yield return null;
            Check(!Sleep.Lying && Asteroid.DaysLeft == before - 1 && Mathf.Abs((float)Asteroid.Elapsed - 0.96f) < 0.02f, "sleeping brings it a day closer (" + before + " to " + Asteroid.DaysLeft + ", " + Asteroid.Elapsed.ToString("0.000") + ")");

            // saving
            SharedClock.Seconds = 5000; SharedClock.Slept = 70000; int left = Asteroid.DaysLeft;
            gm.SaveNow(false); gm.ExitToTitle(); yield return null; yield return null;
            SharedClock.Seconds = SharedClock.Slept = 0;
            gm.OpenWorld(SaveSystem.List().Find(i => i.Folder == info.Folder)); yield return new WaitForSeconds(1f);
            Check(Asteroid.DaysLeft == left && left == 190, "the count survives saving (" + left + " / " + Asteroid.DaysLeft + ")");
            foreach (var s in FindObjectsByType<GoblinSpawner>(FindObjectsSortMode.None)) s.enabled = false;
            day.paused = true;

            // looking at it
            var a = Asteroid.Direction;
            float toYaw = Mathf.Atan2(a.x, a.z) * Mathf.Rad2Deg, toPitch = -Mathf.Asin(a.y) * Mathf.Rad2Deg;
            at = new Vector3(p0.x + .5f, Y + 1.7f, p0.z + .5f); fov = 70f;
            SetDay(0); yaw = toYaw; pitch = toPitch; yield return new WaitForSeconds(0.5f);
            Check(Asteroid.LookedAt, "the countdown shows when you look at it");
            yaw = toYaw + 12; yield return new WaitForSeconds(0.4f);
            Check(!Asteroid.LookedAt, "and not when you look beside it");
            SetDay(230); yield return new WaitForSeconds(0.4f);
            Check(Asteroid.LookedAt, "near the end it is so large that the same look hits it");
            yaw = toYaw; SetDay(0);
            var over = Vector3Int.FloorToInt(at + a * 3f); gm.World.SetBlock(over.x, over.y, over.z, BlockType.Stone); yield return new WaitForSeconds(0.4f);
            Check(!Asteroid.LookedAt, "a block in the way hides the countdown");
            gm.World.SetBlock(over.x, over.y, over.z, BlockType.Air);

            // pictures
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                pitch = toPitch + 14f; yaw = toYaw - 6f;
                foreach (bool fancy in Application.isBatchMode ? new[] { true, false } : new bool[0])
                {
                    GameSettings.FancyLook = fancy;
                    string look = fancy ? "" : "plain-";
                    foreach (int d in fancy ? new[] { 0, 3, 40, 100, 150, 200, 239 } : new[] { 0, 150, 239 })
                    {
                        yield return Shot(look + "night-" + d.ToString("000"), d, 0.02f);
                        yield return Shot(look + "day-" + d.ToString("000"), d, 0.45f);
                    }
                }
                GameSettings.FancyLook = true;
                fov = 20f; pitch = toPitch; yaw = toYaw;
                yield return Shot("zoom-night-000", 0, 0.02f);
                yield return Shot("zoom-day-000", 0, 0.45f);
                yield return Shot("zoom-night-150", 150, 0.02f);
            }
            GameSettings.FancyLook = had; GameSettings.ShowDebug = debug;
            gm.ExitToTitle(); yield return null;
            SaveSystem.Delete(info);
            Debug.Log($"[Asteroid] FINISHED passed={passed} failures={failed}");
            Application.Quit(failed == 0 ? 0 : 1);
        }

        IEnumerator Shot(string name, double days, float time)
        {
            SetDay(days); day.timeOfDay = time;
            yield return new WaitForSeconds(0.6f);
            yield return new WaitForEndOfFrame();
            string file = Path.Combine(Folder, name + ".png");
            if (!Application.isBatchMode) { ScreenCapture.CaptureScreenshot(file); yield return null; yield return null; yield break; }
            var cam = Camera.main;
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32) { antiAliasing = 2 };
            var active = RenderTexture.active;
            cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            cam.targetTexture = null; RenderTexture.active = active;
            File.WriteAllBytes(file, tex.EncodeToPNG());
            Destroy(tex); rt.Release(); Destroy(rt);
        }

        // After the player's own camera code, before the asteroid looks where the camera points.
        void LateUpdate()
        {
            if (gm == null || !gm.InGame || at == Vector3.zero) return;
            var cam = Camera.main; cam.fieldOfView = fov;
            cam.transform.SetPositionAndRotation(at, Quaternion.Euler(pitch, yaw, 0));
        }
    }
}
