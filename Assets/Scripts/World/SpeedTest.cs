using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Autonomia
{
    /// <summary>
    /// Speed measurements and the "same land as before" check: Autonomia.exe -speedtest OUTFILE [-speedpart land|walk|dig|factory|all].
    /// land works with -nographics; walk only says something about the graphics card in a real window. Works in throwaway worlds.
    /// The checksums must stay the same from version to version: saved worlds only keep what players changed, the rest is made again.
    /// </summary>
    public sealed class SpeedTest : MonoBehaviour
    {
        static string Arg(string name) { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, name); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install() { if (Arg("-speedtest") != null) new GameObject("Speed test").AddComponent<SpeedTest>(); }

        readonly StringBuilder report = new StringBuilder();
        void Say(string s) { report.AppendLine(s); Debug.Log("[SpeedTest] " + s); }

        GameManager gm;

        IEnumerator Start()
        {
            yield return null; yield return null;
            Application.runInBackground = true;
            AudioListener.volume = 0f;
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
            string part = Arg("-speedpart") ?? "all";
            GameSettings.Trial = true;
            if (int.TryParse(Arg("-speedview"), out int view)) GameSettings.ViewChunks = view;
            if (System.Enum.TryParse(Arg("-speedpreset"), out GraphicsPreset preset)) GameSettings.Preset = preset;
            // Any setting by name, for example -speedset Shadows=0,DetailChunks=3
            foreach (var one in (Arg("-speedset") ?? "").Split(new[] { ',' }, System.StringSplitOptions.RemoveEmptyEntries)) Set(one.Split('=')[0], one.Split('=')[1]);
            Say("processor threads " + SystemInfo.processorCount + ", " + SystemInfo.graphicsDeviceName);
            gm = GameManager.Instance;
            foreach (int seed in new[] { 12345, 777 })
            {
                var info = SaveSystem.Create("speedtest-" + part + "-" + seed + "-temp" + Process.GetCurrentProcess().Id, seed);
                if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-oldtrees") >= 0) info.Data.treeLayout = "none";   // land: compare with a build from before the new trees
                gm.OpenWorld(info);
                yield return new WaitForSeconds(1f);
                gm.SetDevMode(true);
                foreach (var s in FindObjectsByType<GoblinSpawner>(FindObjectsSortMode.None)) s.enabled = false;
                if (part == "all" || part == "land") Land(seed);
                if (seed == 12345)
                {
                    if (part == "check") yield return Check();
                    if (part == "all" || part == "walk" || part == "compare") yield return Walk();
                    if (part == "all" || part == "dig") yield return Dig();
                    if (part == "all" || part == "factory") yield return Factory();
                }
                gm.ExitToTitle();
                yield return null;
                SaveSystem.Delete(info);
            }
            File.WriteAllText(Arg("-speedtest"), report.ToString());
            Debug.Log("[SpeedTest] FINISHED");
            Application.Quit(report.ToString().Contains("FAIL") ? 1 : 0);
        }

        static void Set(string name, string value)
        {
            var p = typeof(GameSettings).GetProperty(name);
            float f = float.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
            p.SetValue(null, p.PropertyType == typeof(bool) ? f > 0.5f : p.PropertyType.IsEnum ? System.Enum.ToObject(p.PropertyType, (int)f) : p.PropertyType == typeof(int) ? (object)(int)f : f);
        }

        /// <summary>One view, one setting after the other changed and put back: what does each cost?</summary>
        IEnumerator Compare(Vector3 from)
        {
            var t = gm.Player.transform;
            long corners = 0; int parts = 0;
            foreach (var c in gm.World.Built) foreach (var m in c.Meshes) { corners += m.vertexCount; parts++; }
            var far = gm.World.FarCount;
            Say($"{parts} near meshes, {corners / 1000}k corners; {far.meshes} far meshes, {far.corners / 1000}k corners");
            foreach (var what in new[] { "", "Shadows=0", "FancyLook=0", "", "GrassDistance=0", "AntiAliasing=0", "WaterMirror=0", "" })
            {
                object was = null; System.Reflection.PropertyInfo p = null;
                if (what != "") { p = typeof(GameSettings).GetProperty(what.Split('=')[0]); was = p.GetValue(null); Set(what.Split('=')[0], what.Split('=')[1]); }
                for (float s = 0; s < .6f; s += Time.unscaledDeltaTime) { t.position = from; yield return null; }
                var ms = new List<float>();
                for (float s = 0; s < 1.5f; s += Time.unscaledDeltaTime) { t.position = from; yield return null; ms.Add(Time.unscaledDeltaTime * 1000f); }
                Frames(what == "" ? "as set" : what, ms);
                p?.SetValue(null, was);
            }
            var picture = Arg("-speedshot");
            if (picture != null) { ScreenCapture.CaptureScreenshot(picture); yield return new WaitForSeconds(1f); }
        }

        // ---- land ----

        static ulong Hash(ulong h, byte[] b) { foreach (byte v in b) h = (h ^ v) * 1099511628211UL; return h; }

        void Land(int seed)
        {
            var w = gm.World;
            var spots = new List<Vector2Int>();
            // Four far apart patches: every one makes its neighbours too, as in the game.
            foreach (var at in new[] { new Vector2Int(60, 60), new Vector2Int(180, 330), new Vector2Int(330, 140), new Vector2Int(420, 420) })
                for (int x = 0; x < 6; x++) for (int z = 0; z < 6; z++) spots.Add(at + new Vector2Int(x, z));
            var clock = Stopwatch.StartNew();
            foreach (var p in spots) w.Generator.Fill(new Chunk(p.x, p.y));
            double fill = clock.Elapsed.TotalMilliseconds;
            clock.Restart();
            ulong land = 14695981039346656037UL;
            foreach (var p in spots) w.GetChunk(p.x, p.y);
            double whole = clock.Elapsed.TotalMilliseconds;
            foreach (var p in spots) land = Hash(land, w.GetChunk(p.x, p.y).Blocks);
            Say($"land seed {seed}: checksum {land:x16}, fill {fill / spots.Count:0.00} ms a chunk, with structures and details {whole / spots.Count:0.00} ms");
        }

        // ---- frames ----

        void Frames(string name, List<float> ms)
        {
            ms.Sort();
            float middle = ms[ms.Count / 2], sum = 0; foreach (float f in ms) sum += f;
            int slow = 0; foreach (float f in ms) if (f > 33.4f) slow++;
            Say($"{name}: {ms.Count} frames, middle {middle:0.00} ms, average {sum / ms.Count:0.00} ms ({1000f * ms.Count / sum:0} fps), 99% under {ms[(int)(ms.Count * .99f)]:0.0} ms, worst {ms[ms.Count - 1]:0.0} ms, over 33 ms: {slow}");
        }

        IEnumerator Walk()
        {
            var t = gm.Player.transform;
            gm.Player.enabled = false;
            var from = t.position + Vector3.up * 25f;
            t.position = from;
            float wait = Time.realtimeSinceStartup; int last = -1, still = 0;
            while (Time.realtimeSinceStartup - wait < 50f && still < 200) { int n = gm.World.LoadedMeshCount; still = n == last ? still + 1 : 0; last = n; yield return null; }
            Say($"view {GameSettings.ViewChunks} chunks: {last} meshes, ready after {Time.realtimeSinceStartup - wait:0.0} s, memory {System.GC.GetTotalMemory(false) / 1048576} MB managed, {UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576} MB Unity, {OptionsMenu.MemoryInUse() / 1048576} MB in all");
            if (Arg("-speedpart") == "compare") { yield return Compare(from); gm.Player.enabled = true; yield break; }
            var ms = new List<float>();
            for (float s = 0; s < 8f; s += Time.unscaledDeltaTime) { t.position = from; yield return null; ms.Add(Time.unscaledDeltaTime * 1000f); }
            Frames("standing still", ms);
            ms = new List<float>();
            for (float s = 0; s < 20f; s += Time.unscaledDeltaTime) { t.position = from + Vector3.right * (s * 15f); yield return null; ms.Add(Time.unscaledDeltaTime * 1000f); }
            Frames("flying 15 blocks a second", ms);
            ms = new List<float>();
            var there = t.position;
            for (float s = 0; s < 20f; s += Time.unscaledDeltaTime) { t.position = there + Vector3.down * (s * 20f); yield return null; ms.Add(Time.unscaledDeltaTime * 1000f); }
            Frames("falling 400 blocks through the ground", ms);
            t.position = from;
            var picture = Arg("-speedshot");
            if (picture != null) { yield return new WaitForSeconds(3f); ScreenCapture.CaptureScreenshot(picture); yield return new WaitForSeconds(1f); }
            gm.Player.enabled = true;
        }

        // ---- is the picture right? ----

        IEnumerator Look(string after)
        {
            float from = Time.realtimeSinceStartup, still = 0f;
            while (Time.realtimeSinceStartup - from < 40f && still < 1f) { yield return null; still = gm.World.Quiet ? still + Time.unscaledDeltaTime : 0f; }
            string bad = still < 1f ? "never finished" : gm.World.Faults(out int looked) ?? null;
            Say((bad == null ? "PASS " : "FAIL ") + after + (bad == null ? "" : ": " + bad) + $" ({Time.realtimeSinceStartup - from:0.0} s)");
        }

        /// <summary>Flies, digs and builds near and far, turns the settings, and each time compares the screen with the blocks.</summary>
        IEnumerator Check()
        {
            var t = gm.Player.transform; var w = gm.World;
            gm.Player.enabled = false;
            GameSettings.ViewChunks = 18; GameSettings.DistantLand = 8;
            var home = t.position + Vector3.up * 20f;
            t.position = home;
            yield return Look("at the start");
            for (float s = 0; s < 6f; s += Time.unscaledDeltaTime) { t.position = home + new Vector3(s * 60f, 0f, s * 25f); yield return null; }
            yield return Look("after flying 390 blocks");
            for (float s = 0; s < 6f; s += Time.unscaledDeltaTime) { t.position = home + new Vector3((6f - s) * 60f, -s * 70f, (6f - s) * 25f); yield return null; }
            yield return Look("deep under the start");
            t.position = home;
            yield return Look("back up");
            // To land far off and home again before its near pictures are ready, longer every time. Then nothing may be drawn near and far at once.
            for (int i = 0; i < 24; i++)
            {
                var there = home + Quaternion.Euler(0f, i * 75f, 0f) * Vector3.forward * (Chunk.S * 7);
                for (float s = 0; s < .02f + i * .015f; s += Time.unscaledDeltaTime) { t.position = there; yield return null; }
                for (float s = 0; s < .05f + i % 5 * .1f; s += Time.unscaledDeltaTime) { t.position = home; yield return null; }
            }
            yield return Look("after turning round 24 times");
            int x0 = Mathf.FloorToInt(home.x) / Chunk.S * Chunk.S, z0 = Mathf.FloorToInt(home.z) / Chunk.S * Chunk.S;
            for (int i = 0; i < 60; i++)   // along a corner of four chunks, down through two sections
            {
                int x = x0 + i % 3 - 1, z = z0 + i / 3 % 3 - 1, y = w.Generator.Height(x, z) - i;
                w.SetBlock(x, y, z, i % 7 == 3 ? BlockType.Torch : BlockType.Air);
                if (i % 5 == 0) w.SetBlock(x + 4, w.Generator.Height(x + 4, z) + 1 + i / 5, z, BlockType.Planks);
                if (i % 2 == 0) yield return null;
            }
            yield return Look("after digging and building");
            int fx = x0 + 11 * Chunk.S + 5, fz = z0 + 3;
            for (int i = 1; i < 40; i++) w.SetBlock(fx, w.Generator.Height(fx, fz) + i, fz, BlockType.Stone);
            yield return Look("after building far away");
            w.BeginBatch();
            for (int i = 0; i < 400; i++) w.SetBlock(x0 + 30 + i % 20, w.Generator.Height(x0 + 30 + i % 20, z0 + i / 20) + 3, z0 + i / 20, BlockType.Planks);
            w.EndBatch();
            t.position = new Vector3(fx, home.y, fz);
            yield return Look("at what was built far away");
            GameSettings.DetailChunks = 2; GameSettings.CaveChunks = 3; GameSettings.DistantLand = 0; GameSettings.ViewChunks = 10;
            yield return Look("with other settings");
            foreach (var p in new[] { GraphicsPreset.Potato, GraphicsPreset.Standard }) { GameSettings.Preset = p; yield return Look("preset " + p); }
            gm.Player.enabled = true;
        }

        IEnumerator Dig()
        {
            var p = gm.Player.transform.position;
            int x = Mathf.FloorToInt(p.x), z = Mathf.FloorToInt(p.z), top = gm.World.Generator.Height(x, z);
            var ms = new List<float>();
            var clock = new Stopwatch();
            for (int y = top; y > top - 60; y--)
            {
                clock.Restart();
                gm.World.SetBlock(x, y, z, BlockType.Air);
                ms.Add((float)clock.Elapsed.TotalMilliseconds);
                yield return null;
            }
            Frames("digging one block", ms);
            Say("sections made on the spot: " + string.Join(", ", gm.World.DrawTimes()));
        }

        // ---- machines ----

        IEnumerator Factory()
        {
            var p = gm.Player.transform.position;
            int bx = Mathf.FloorToInt(p.x) + 3, bz = Mathf.FloorToInt(p.z) + 3, y = Mathf.Min(gm.World.Generator.Height(bx, bz) + 30, Chunk.H - 8);
            // 1200 machines in lines: generator, wire, furnace, item pump, pipe, crate. Then the same number of idle crates and crops.
            gm.World.BeginBatch();
            int machines = 0;
            for (int row = 0; row < 40; row++)
                for (int i = 0; i < 10; i++)
                {
                    int x = bx + i * 6, z = bz + row * 2;
                    BlockEntity Put(int dx, BlockType b) { gm.World.SetBlock(x + dx, y, z, b); return Machines.Instance.Get(new Vector3Int(x + dx, y, z)); }
                    var g = Put(0, BlockType.Generator); if (g != null) { g.Slots[0] = ItemStack.Of(ItemId.Coal, 64); machines++; }
                    Put(1, BlockType.CopperWire);
                    var f = Put(2, BlockType.ElectricFurnace); if (f != null) { f.Slots[0] = ItemStack.Of(ItemId.CopperOreChunk, 64); machines++; }
                    Put(3, BlockType.ItemPump); Put(4, BlockType.TransportPipe); Put(5, BlockType.Crate); machines += 2;
                    gm.World.SetBlock(x, y + 3, z, BlockType.Torch); gm.World.SetBlock(x + 1, y + 3, z, BlockType.Crate); machines += 2;
                }
            gm.World.EndBatch();
            yield return new WaitForSeconds(1f);
            var ms = new List<float>();
            var clock = new Stopwatch();
            for (int i = 0; i < 100; i++) { clock.Restart(); Machines.Instance.Step(0.1f); ms.Add((float)clock.Elapsed.TotalMilliseconds); yield return null; }
            Frames($"one tick of {machines} machines", ms);
            ms = new List<float>();
            for (float s = 0; s < 6f; s += Time.unscaledDeltaTime) { yield return null; ms.Add(Time.unscaledDeltaTime * 1000f); }
            Frames("standing in the factory", ms);
        }
    }
}
