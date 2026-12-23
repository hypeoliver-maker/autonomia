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

            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-lookpart") is int part && part > 0)
            {
                yield return Part(System.Environment.GetCommandLineArgs()[part + 1]);
                GameSettings.FancyLook = had; GameSettings.ShowDebug = debug; GameSettings.Save();
                gm.ExitToTitle(); SaveSystem.Delete(info);
                Debug.Log("[LookShot] FINISHED"); Application.Quit(0); yield break;
            }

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

        IEnumerator Part(string part)
        {
            weather.Set(WeatherSystem.Kind.Clear);
            var me = gm.Player.transform.position;
            if (part == "tools")
            {
                gm.Inventory.Slots[0] = ItemStack.Of(ItemId.Chainsaw, 1); gm.Inventory.Slots[0].ChargeWh = 80f;
                gm.Inventory.Slots[1] = ItemStack.Of(ItemId.Motor, 3); gm.Inventory.Slots[2] = ItemStack.Of(ItemId.IndustrialDrill, 1); gm.Inventory.Slots[3] = ItemStack.Of(ItemId.NickelBatteryCell, 2);
                gm.Inventory.Selected = 0;
                yield return Shot("chainsaw", me + Vector3.up * 1.7f, 60, 8, 0.42f, 2f);
                gm.Inventory.Selected = 2;
                yield return Shot("drill", me + Vector3.up * 1.7f, 60, 8, 0.42f, 2f);
                gm.Inventory.Selected = 8;
            }
            if (part == "home")
            {
                // The Hearth and Home pieces (Home/HomeShowcase.cs): a house from outside and inside, by day and night, and every material.
                int hx = Mathf.FloorToInt(me.x) + 14, hz = Mathf.FloorToInt(me.z) + 16;
                NatureGround.TopSurface(gm.World, hx, hz, out _, out int ground);
                HomeShowcase.Build(gm.World, new Vector3Int(hx, ground, hz));
                Vector3 V(float x, float y, float z) => new Vector3(hx + x, ground + y, hz + z);
                gm.Inventory.Slots[0] = ItemStack.Of(HomeBlocks.ItemOf(HomeBlocks.Fish)); gm.Inventory.Selected = 0;
                yield return Shot("01-front", V(-1.5f, 3.4f, -11f), 27, 4, 0.40f, 3f);
                yield return Shot("02-corner", V(17f, 6f, -9.5f), -42, 14, 0.62f, 1f);
                yield return Shot("03-inside", V(9.2f, 2.2f, 1.3f), -48, 10, 0.42f, 1f);
                yield return Shot("04-hearth", V(3.4f, 1.8f, 1.6f), 38, 6, 0.42f, 1f);
                yield return Shot("05-inside-night", V(9.2f, 2.4f, 1.3f), -48, 10, 0.95f, 1f);
                yield return Shot("06-hearth-night", V(4.4f, 1.8f, 2.2f), 38, 6, 0.95f, 1f);
                yield return Shot("07-front-night", V(-1.5f, 3f, -11f), 27, 2, 0.92f, 1f);
                yield return Shot("08-samples", V(22f, 4.6f, -9f), 0, 14, 0.42f, 1f);
                yield return Shot("09-stones", V(22f, 4.2f, 1.6f), 0, 22, 0.42f, 1f);
                yield return Shot("10-wall", V(7.6f, 1.7f, 3.4f), -12, -2, 0.42f, 1f);
                yield return Shot("11-garden", V(8f, 1.7f, -8f), -38, 6, 0.36f, 1f);
                gm.Inventory.Slots[0] = ItemStack.Of(ItemId.RubySaw); yield return Shot("12-saw", V(1.8f, 1.8f, 2.4f), 200, 8, 0.42f, 1f);
                gm.Inventory.Slots[0] = ItemStack.Of(HomeBlocks.ItemOf(HomeBlocks.Wood(0, HomeBlocks.Chair))); yield return Shot("13-bed", V(4.6f, 2f, 5.2f), -50, 22, 0.42f, 1f);
                if (!Application.isBatchMode)
                {
                    gm.SetInventoryOpen(true); ItemBook.ShowTab(7); yield return Shot("20-book", V(4.6f, 2f, 5.2f), -50, 22, 0.42f, 1f);
                    ItemBook.Show(HomeBlocks.ItemOf(HomeBlocks.BedStart)); yield return Shot("21-recipe", V(4.6f, 2f, 5.2f), -50, 22, 0.42f, 1f);
                    gm.SetInventoryOpen(false);
                }
                gm.Inventory.Slots[0] = default;
            }
            if (part == "blocks")
            {
                // The block pictures (World/BlockSheets.cs): a yard by daylight, then a torchlit room in each layer of rock with its ores.
                int px = Mathf.FloorToInt(me.x) + 4, pz = Mathf.FloorToInt(me.z) + 4;
                NatureGround.TopSurface(gm.World, px, pz, out _, out int top);
                void Put(int x, int y, int z, BlockType b) => gm.World.SetBlock(px + x, y, pz + z, b);
                for (int x = -1; x < 12; x++) for (int z = -1; z < 12; z++) { for (int y = top; y < top + 9; y++) Put(x, y, z, BlockType.Air); Put(x, top - 1, z, x > 1 && x < 6 && z > 3 && z < 7 ? BlockType.TilledSoil : BlockType.Grass); Put(x, top - 2, z, BlockType.Dirt); }
                for (int x = 1; x < 9; x++) for (int y = 0; y < 3; y++) Put(x, top + y, 10, x == 1 || x == 8 ? BlockType.Log : BlockType.Planks);
                Put(10, top, 7, BlockType.Log); Put(8, top, 7, BlockType.BerryBush); Put(7, top, 5, BlockType.CraftingTable); Put(9, top, 4, BlockType.RubberLog); Put(9, top + 1, 4, BlockType.RubberLog); Put(8, top, 3, BlockType.Dirt); Put(10, top, 3, BlockType.Stone);
                var yard = new Vector3(px + 5.5f, top + 2.4f, pz - .5f);
                yield return Shot("yard", yard, 0, 16, 0.42f, 3f);
                yield return Shot("yard-low", yard + new Vector3(1, -1.1f, 2.5f), 20, 14, 0.62f, 1f);
                GameSettings.FancyLook = false; yield return Shot("yard-plain", yard, 0, 16, 0.42f, 1f); GameSettings.FancyLook = true;
                BlockType[] rocks = { BlockType.SoftStone, BlockType.Stone, BlockType.Stone };     // no ore lies in hard stone
                BlockType[][] ores = { new[] { BlockType.CoalOre, BlockType.IronOre, BlockType.CopperOre, BlockType.TinOre, BlockType.RubyOre }, new[] { BlockType.CoalOreT2, BlockType.IronOreT2, BlockType.CopperOreT2, BlockType.TinOreT2, BlockType.BauxiteOre }, new[] { BlockType.GoldOre, BlockType.NickelOre, BlockType.ZincOre, BlockType.UraniumOre, BlockType.SapphireOre } };
                for (int r = 0; r < 3; r++)
                {
                    int floor = r == 0 ? top - 20 : top - 120 - (r - 1) * 180;
                    for (int x = -2; x < 13; x++) for (int z = -2; z < 12; z++) for (int y = floor - 2; y < floor + 7; y++) Put(x, y, z, x > 0 && x < 10 && z > 0 && z < 9 && y >= floor && y < floor + 4 ? BlockType.Air : rocks[r]);
                    for (int i = 0; i < 5; i++) { Put(1 + i * 2, floor + 1, 9, ores[r][i]); Put(1 + i * 2, floor + 2 - i % 2 * 2, 9, ores[r][i]); Put(0, floor + 1 + i % 2, 1 + i, ores[r][i]); }
                    Put(2, floor, 6, BlockType.Torch); Put(8, floor, 5, BlockType.Torch); Put(5, floor, 3, BlockType.Torch);
                    yield return Shot("room-" + (r + 1), new Vector3(px + 7f, floor + 2.2f, pz + 1.3f), -14, 6, 0.42f, 3f);
                }
            }
            if (part == "walkways")
            {
                int n = 0;
                foreach (var w in new System.Collections.Generic.List<Vector3Int>(gm.World.Sites.Dungeons.Walkways.Near(Mathf.FloorToInt(me.x), Mathf.FloorToInt(me.z), 3)))
                {
                    if (n++ == 3) break;
                    foreach (int yawTo in new[] { 45, 225 })
                    {
                        var back = Quaternion.Euler(0, yawTo, 0) * Vector3.back;
                        var eye = w + new Vector3(.5f, 4.5f, .5f);
                        for (int k = 0; k < 14 && gm.World.GetBlock(Mathf.FloorToInt(eye.x + back.x), Mathf.FloorToInt(eye.y), Mathf.FloorToInt(eye.z + back.z)) == BlockType.Air; k++) eye += back;
                        yield return Shot("walkway-" + n + "-" + yawTo, eye, yawTo, 16, 0.42f, 3f);
                        if (n == 3) { GameSettings.FancyLook = false; yield return Shot("walkway-plain-" + yawTo, eye, yawTo, 16, 0.42f, 1f); GameSettings.FancyLook = true; }
                    }
                    Debug.Log("[LookShot] walkway " + w);
                }
            }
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
            if (Application.isBatchMode) Drawn(name);   // no window to photograph (then without the hotbar and hearts)
            else ScreenCapture.CaptureScreenshot(Path.Combine(Folder, name + ".png"));
            yield return null; yield return null;
        }

        static void Drawn(string name)
        {
            var cam = Camera.main;
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32) { antiAliasing = 2 };
            var was = cam.targetTexture; var active = RenderTexture.active;
            cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            cam.targetTexture = was; RenderTexture.active = active;
            File.WriteAllBytes(Path.Combine(Folder, name + ".png"), tex.EncodeToPNG());
            Destroy(tex); rt.Release(); Destroy(rt);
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
