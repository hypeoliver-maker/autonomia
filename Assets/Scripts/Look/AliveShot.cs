using System.Collections;
using System.IO;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Pictures and checks of the "alive" update: Autonomia.exe -batchmode -aliveshot FOLDER [-alivepart water, plants, huts or hands].
    /// Works in a throwaway world and is silent. No part given: all of them.
    /// </summary>
    public sealed partial class AliveShot : MonoBehaviour
    {
        static string Arg(string name) { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, name); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        static string Folder => Arg("-aliveshot");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install() { if (Folder != null) new GameObject("Alive shot").AddComponent<AliveShot>(); }

        GameManager gm; DayNightCycle day; WeatherSystem weather;
        Vector3 at; float yaw, pitch;
        bool hold = true;
        int failed;

        void Check(bool ok, string what) { if (!ok) failed++; Debug.Log($"[Alive] {(ok ? "PASS" : "FAIL ")} {what}"); }

        IEnumerator Start()
        {
            yield return null; yield return null;
            AudioListener.volume = 0f;
            Directory.CreateDirectory(Folder);
            bool had = GameSettings.FancyLook, debug = GameSettings.ShowDebug;
            GameSettings.FancyLook = true; GameSettings.ShowDebug = false;
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = 60;
            gm = GameManager.Instance;
            var info = SaveSystem.Create("aliveshot-temp", 12345);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(1f);
            gm.SetDevMode(true);
            foreach (var s in FindObjectsByType<GoblinSpawner>(FindObjectsSortMode.None)) s.enabled = false;
            day = FindAnyObjectByType<DayNightCycle>(); weather = FindAnyObjectByType<WeatherSystem>();
            day.paused = true;
            weather.Set(WeatherSystem.Kind.Clear);
            string part = Arg("-alivepart");
            if (part == null || part == "water") yield return Water();
            if (part == null || part == "plants") yield return Plants();
            if (part == null || part == "huts") yield return Huts();
            if (part == null || part == "hands") yield return Hands();
            if (part == "trees") yield return Trees();
            if (part == "moves") yield return Moves();
            GameSettings.FancyLook = had; GameSettings.ShowDebug = debug; GameSettings.Save();
            gm.ExitToTitle(); SaveSystem.Delete(info);
            Debug.Log("[Alive] FINISHED, failed " + failed);
            Application.Quit(failed == 0 ? 0 : 1);
        }

        void LateUpdate()
        {
            if (!hold || gm == null || !gm.InGame || at == Vector3.zero) return;
            var cam = Camera.main.transform;
            cam.position = at; cam.rotation = Quaternion.Euler(pitch, yaw, 0);
        }

        IEnumerator Shot(string name, Vector3 where, float y, float p, float time, float wait)
        {
            at = where; yaw = y; pitch = p; day.timeOfDay = time;
            gm.Player.Teleport(where);
            yield return new WaitForSeconds(wait);
            yield return new WaitForEndOfFrame();
            Draw(name);
            yield return null;
        }

        /// <summary>Another angle of view for the pictures (0: the game's own).</summary>
        static float Lens;

        static void Draw(string name)
        {
            var cam = Camera.main;
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32) { antiAliasing = 2 };
            var was = cam.targetTexture; var active = RenderTexture.active;
            float wide = cam.fieldOfView; if (Lens > 0f) cam.fieldOfView = Lens;
            cam.targetTexture = rt; cam.Render(); cam.fieldOfView = wide;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            cam.targetTexture = was; RenderTexture.active = active;
            File.WriteAllBytes(Path.Combine(Folder, name + ".png"), tex.EncodeToPNG());
            Destroy(tex); rt.Release(); Destroy(rt);
        }

        /// <summary>Flat open grass near here, at least 'half' blocks each way.</summary>
        bool Meadow(int half, out Vector3Int spot)
        {
            var start = gm.Player.transform.position;
            var g = gm.World.Generator;
            for (int r = 0; r < 1500; r += 14)
            for (int a = 0; a < 360; a += 15)
            {
                int x = Mathf.FloorToInt(start.x + Mathf.Cos(a * Mathf.Deg2Rad) * r), z = Mathf.FloorToInt(start.z + Mathf.Sin(a * Mathf.Deg2Rad) * r);
                if (x < 200 || z < 200 || x > WorldSettings.SizeBlocks - 200 || z > WorldSettings.SizeBlocks - 200) continue;
                var c = g.Sample(x, z);
                if (c.Biome != Biome.Plains || c.Water >= 0) continue;
                bool ok = true;
                for (int k = 0; k < 9 && ok; k++) { var s = g.Sample(x + (k % 3 - 1) * half, z + (k / 3 - 1) * half); ok = s.Biome == Biome.Plains && s.Water < 0 && Mathf.Abs(s.Ground - c.Ground) <= 2; }
                if (!ok) continue;
                spot = new Vector3Int(x, c.Ground, z);
                return true;
            }
            spot = default;
            return false;
        }

        IEnumerator Water()
        {
            if (!Meadow(16, out var m)) { Check(false, "a meadow for the water pictures"); yield break; }
            var w = gm.World;
            gm.Player.Teleport(new Vector3(m.x, m.y + 6, m.z));
            yield return new WaitForSeconds(2f);
            // A stepped hill with a source of oil and one of water on top, and a trench like the one in Oliver's picture.
            for (int x = -14; x <= 14; x++) for (int z = -14; z <= 14; z++)
            {
                for (int y = 1; y < 9; y++) w.SetBlock(m.x + x, m.y + y, m.z + z, BlockType.Air);
                int step = z < 2 ? 0 : z < 5 ? 1 : z < 8 ? 2 : 4;
                for (int y = -2; y <= step; y++) w.SetBlock(m.x + x, m.y + y, m.z + z, y == step ? BlockType.Grass : BlockType.Dirt);
                if ((x == -9 || x == 7) && z > -10 && z < 2) w.SetBlock(m.x + x, m.y, m.z + z, BlockType.Air);
            }
            yield return new WaitForSeconds(1.5f);
            var eye = new Vector3(m.x + .5f, m.y + 6.2f, m.z - 9.5f);
            LiquidSystem.Instance.PlaceSource(m.x + 6, m.y + 5, m.z + 10, BlockType.Water);
            LiquidSystem.Instance.PlaceSource(m.x - 7, m.y + 5, m.z + 10, BlockType.Oil);
            for (int k = 0; k < 4; k++) yield return Shot("water-0" + k, eye, 0, 22, 0.42f, k == 0 ? 0.9f : 0.9f);
            yield return Shot("water-10", eye, 0, 22, 0.42f, 12f);
            yield return Shot("water-11-oil", new Vector3(m.x - 5.5f, m.y + 3.6f, m.z - 4.5f), -12, 30, 0.42f, 6f);
            yield return Shot("water-12-close", new Vector3(m.x + 5.5f, m.y + 2.6f, m.z - 1.5f), 18, 16, 0.42f, 1f);
            yield return Shot("water-13-down", new Vector3(m.x + 7.5f, m.y + 4.5f, m.z - 7.5f), 0, 62, 0.42f, 1f);
            GameSettings.FancyLook = false;
            yield return Shot("water-14-plain", new Vector3(m.x + 5.5f, m.y + 2.6f, m.z - 1.5f), 18, 16, 0.42f, 1f);
            GameSettings.FancyLook = true;
            LiquidSystem.Instance.PlaceSource(m.x, m.y + 1, m.z - 6, BlockType.Lava);
            yield return Shot("water-15-lava", new Vector3(m.x + .5f, m.y + 3.4f, m.z - 11.5f), 0, 26, 0.42f, 9f);
        }

        IEnumerator Plants()
        {
            if (!Meadow(18, out var m)) { Check(false, "a meadow for the plant pictures"); yield break; }
            var w = gm.World;
            var eye = new Vector3(m.x + .5f, m.y + 2.7f, m.z + .5f);
            yield return Shot("plants-1-meadow", eye, 40, 8, 0.42f, 5f);
            yield return Shot("plants-2-meadow", eye, 160, 22, 0.42f, 1f);
            // Every flower side by side, tall grass, wheat, beans and reeds.
            for (int x = -7; x <= 7; x++) for (int z = 1; z <= 9; z++)
            {
                for (int y = 1; y < 7; y++) w.SetBlock(m.x + x, m.y + y, m.z + z, BlockType.Air);
                w.SetBlock(m.x + x, m.y, m.z + z, BlockType.Grass);
            }
            var seen = new System.Collections.Generic.HashSet<FlowerKind>();
            for (int r = 0; r < 60 && seen.Count < MeadowPlants.Flowers; r++)
                for (int x = -r; x <= r; x++) { var k = MeadowPlants.KindAt(m.x + x, m.z + r); if (seen.Add(k)) Debug.Log("[Alive] " + k + " at " + (m.x + x) + "," + (m.z + r)); }
            Check(seen.Count == MeadowPlants.Flowers, "all five flowers grow within 60 blocks");
            for (int i = 0; i < 5; i++) { w.SetBlock(m.x - 4 + i * 2, m.y + 1, m.z + 4, BlockType.Flower); w.SetBlock(m.x - 3 + i * 2, m.y + 1, m.z + 5, i % 2 == 0 ? BlockType.TallGrass : BlockType.Flower); }
            for (int i = 0; i < 6; i++) w.SetBlock(m.x - 6 + i, m.y + 1, m.z + 8, BlockType.Wheat3);
            for (int i = 0; i < 6; i++) w.SetBlock(m.x + 1 + i, m.y + 1, m.z + 8, i < 2 ? BlockType.Beans3 : i < 4 ? BlockType.Kale3 : BlockType.Reeds);
            for (int f = 0; f < MeadowPlants.Flowers; f++)
            {
                MeadowPlants.Only = (FlowerKind)f;
                w.SetBlock(m.x, m.y + 2, m.z + 4, BlockType.Stone); w.SetBlock(m.x, m.y + 2, m.z + 4, BlockType.Air);   // draws the patch again
                yield return Shot("plants-3-" + MeadowPlants.Only, new Vector3(m.x + .5f, m.y + 1.95f, m.z + 1.6f), 0, 18, 0.42f, 1.2f);
            }
            MeadowPlants.Only = null;
            yield return Shot("plants-4-wheat", new Vector3(m.x - 3f, m.y + 2.3f, m.z + 5.2f), 0, 16, 0.42f, 1f);
            yield return Shot("plants-5-wheat", new Vector3(m.x - 3f, m.y + 2.3f, m.z + 5.2f), 0, 16, 0.42f, 0.7f);

            // Planted in a room far under the ground: drawn there too, and as dark as the room.
            int hard = 0; { var c = w.GetChunk(m.x / Chunk.S, m.z / Chunk.S); hard = c.HardTop[m.x % Chunk.S + m.z % Chunk.S * Chunk.S]; }
            foreach (var (name, floor) in new[] { ("6-cellar", m.y - 40), ("7-hard-stone", hard - 40) })
            {
                for (int x = -4; x <= 4; x++) for (int z = -4; z <= 4; z++) for (int y = 0; y <= 5; y++) w.SetBlock(m.x + x, floor + y, m.z + z, y == 0 || y == 5 || x == -4 || x == 4 || z == -4 || z == 4 ? BlockType.Planks : BlockType.Air);
                var pot = new Vector3Int(m.x, floor + 1, m.z);
                w.SetBlock(pot.x, pot.y, pot.z, BlockType.Flower); w.SetBlock(pot.x + 1, pot.y, pot.z, BlockType.TallGrass); w.SetBlock(pot.x - 2, pot.y, pot.z + 1, BlockType.Torch);
                yield return Shot("plants-" + name, new Vector3(m.x + .5f, floor + 2.3f, m.z - 2.5f), 0, 14, 0.42f, 2.5f);
                var (corners, sky) = FindAnyObjectByType<GrassField>().Drawn(pot);
                Check(corners > 10 && sky < 30, $"{name}: the flower is drawn ({corners} corners) without daylight ({sky})");
            }

            // You aim at the plant, not at the whole block.
            var tuft = new Vector3Int(m.x - 3, m.y + 1, m.z + 5);
            bool Aim(Vector3 from, Vector3 to, out Vector3Int hit) => BlockInteraction.Raycast(w, from, (to - from).normalized, 6f, out hit, out _);
            Check(Aim(tuft + new Vector3(.5f, 1.4f, -1.5f), tuft + new Vector3(.5f, .3f, .5f), out var got) && got == tuft, "looking at the middle of tall grass hits it");
            Check(Aim(tuft + new Vector3(.05f, 1.6f, .05f), tuft + new Vector3(.05f, 0f, .06f), out got) && got == tuft + Vector3Int.down, "the empty corner of its block does not");
            Check(Aim(tuft + new Vector3(.5f, .9f, -1.5f), tuft + new Vector3(.5f, .9f, 1.5f), out got) == false || got != tuft, "you look over it");
        }
    }
}
