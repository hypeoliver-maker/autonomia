using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// "-golemtest FOLDER": checks the golems in the running game and takes pictures of them into FOLDER (leave out
    /// -nographics for the pictures). "-mptest golemhost -golemrun FOLDER" and "-mptest golemclient -golemrun FOLDER":
    /// two games, the joined one watches a golem peek, hides it by looking and frightens it off.
    /// </summary>
    public sealed class GolemTest : MonoBehaviour
    {
        static string folder;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var args = System.Environment.GetCommandLineArgs();
            int at = System.Array.IndexOf(args, "-golemtest");
            bool net = MultiplayerTest.Mode == "golemhost" || MultiplayerTest.Mode == "golemclient";
            if (net) at = System.Array.IndexOf(args, "-golemrun");
            if (at < 0 || at + 1 >= args.Length) return;
            folder = args[at + 1];
            Directory.CreateDirectory(folder);
            new GameObject("Golem test").AddComponent<GolemTest>();
        }

        GameManager gm;
        int passed, failed;
        void Check(bool ok, string label)
        {
            if (ok) passed++; else failed++;
            Debug.Log("[Golem] " + (ok ? "PASS " : "FAIL ") + label);
        }

        static IEnumerator Until(System.Func<bool> done, float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < end) yield return null;
        }

        const int X = WildlifeArena.X, Y = WildlifeArena.Y, Z = WildlifeArena.Z;
        static Vector3Int Cell(int x, int z, int y = 0) => new Vector3Int(X + x, Y + y, Z + z);
        static Vector3 Mid(Vector3Int c) => new Vector3(c.x + .5f, c.y, c.z + .5f);

        // A flat meadow with a tree at (0, 0), a rock outcrop at (14, 0) and a second tree and rock further off to flee to.
        void BuildYard()
        {
            var w = gm.World;
            WildlifeArena.Build(w, false);
            w.BeginBatch();
            foreach (var (tx, tz) in new[] { (0, 0), (-18, 16), (4, -22), (-24, -10) })
            {
                for (int y = 0; y < 4; y++) w.SetBlock(X + tx, Y + y, Z + tz, BlockType.Log);
                for (int x = -2; x <= 2; x++)
                    for (int z = -2; z <= 2; z++)
                        for (int y = 3; y <= 5; y++)
                            if ((x != 0 || z != 0 || y > 3) && Mathf.Abs(x) + Mathf.Abs(z) + (y - 3) < 4) w.SetBlock(X + tx + x, Y + y, Z + tz + z, BlockType.Leaves);
            }
            foreach (var (rx, rz) in new[] { (14, 0), (22, 18), (20, -20) })
            {
                for (int x = -4; x <= 4; x++)
                    for (int z = -3; z <= 3; z++) w.SetBlock(X + rx + x, Y - 1, Z + rz + z, BlockType.Stone);
                for (int x = 0; x < 2; x++)
                    for (int y = 0; y < 2; y++) w.SetBlock(X + rx + x, Y + y, Z + rz, BlockType.Stone);
            }
            w.EndBatch();
            GolemSpot.Anywhere = true;
        }

        void Stand(Vector3 at, Vector3 lookAt)
        {
            gm.Player.Teleport(at + Vector3.up * .02f);
            var d = lookAt - (at + Vector3.up * 1.62f);
            gm.Player.Yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            gm.Player.Pitch = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
        }

        // Turned this many degrees away from it.
        void Turned(Golem g, float degrees)
        {
            var d = g.transform.position - gm.Player.transform.position;
            gm.Player.Yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg + degrees;
            gm.Player.Pitch = 10f;
        }

        static void Clear()
        {
            foreach (var g in Golem.All.ToArray()) { g.gameObject.SetActive(false); Destroy(g.gameObject); }
        }

        void Quiet()
        {
            foreach (var c in new MonoBehaviour[] { gm.GetComponent<GoblinSpawner>(), gm.GetComponent<WildlifeDirector>(), gm.GetComponent<WildlifeSpawner>(), gm.GetComponent<NatureManager>(), gm.GetComponent<AnimalSpawner>(), gm.GetComponent<GolemSpawner>() })
                if (c != null) c.enabled = false;
        }

        IEnumerator Start()
        {
            VoxelWorld.KeepReadable = true;
            while (GameManager.Instance == null) yield return null;
            yield return null;
            gm = GameManager.Instance;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
            var run = MultiplayerTest.Mode == "golemhost" ? Host() : MultiplayerTest.Mode == "golemclient" ? Client() : Alone();
            // An exception must end the run with a failure, not leave it hanging.
            while (true)
            {
                bool more;
                try { more = run.MoveNext(); }
                catch (System.Exception e) { Debug.LogException(e); failed++; break; }
                if (!more) break;
                yield return run.Current;
            }
            Debug.Log($"[Golem] FINISHED passed={passed} failures={failed}");
            Application.Quit(failed == 0 ? 0 : 1);
        }

        IEnumerator Alone()
        {
            var info = SaveSystem.Create("golemtest-temp", 4242);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(2f);
            Quiet();
            gm.SetDevMode(true);
            gm.Player.Teleport(WildlifeArena.At(8, 8));
            yield return new WaitForSeconds(1.5f);
            BuildYard();
            yield return new WaitForSeconds(1f);
            var world = gm.World;

            // ---- hiding places ----------------------------------------------------------------------------------
            var byTree = Cell(1, 0);
            var byRock = Cell(13, 0);
            Check(GolemSpot.Hiding(world, byTree, GolemKind.Wood, out var wood) && wood == BlockType.Log, "a wood golem hides against a tree, as a log");
            Check(GolemSpot.Hiding(world, byRock, GolemKind.Stone, out var stone) && stone == BlockType.Stone, "a stone golem hides against rock, as rock");
            Check(!GolemSpot.Hiding(world, byRock, GolemKind.Wood, out _) && !GolemSpot.Hiding(world, byTree, GolemKind.Stone, out _), "each sort only by its own");
            Check(!GolemSpot.Hiding(world, Cell(8, 8), GolemKind.Wood, out _) && !GolemSpot.Hiding(world, Cell(8, 8), GolemKind.Stone, out _), "neither in the open meadow");

            // ---- a hidden one is exactly a block ----------------------------------------------------------------
            foreach (var type in new[] { BlockType.Log, BlockType.Stone, BlockType.SoftStone, BlockType.HardStone })
                yield return Exact(Cell(8, 4), type, "in the open");
            yield return Exact(byTree, BlockType.Log, "against a trunk");

            // ---- shy --------------------------------------------------------------------------------------------
            var golem = Golem.Spawn(GolemKind.Wood, byTree, BlockType.Log);
            var away = Mid(Cell(7, 0));
            Stand(away, away + Vector3.right * 5f);
            yield return new WaitForSeconds(.5f);
            Check(golem.State == GolemState.Hidden && golem.Rise == 0f && golem.GetComponentsInChildren<MeshRenderer>().Count() == 1,
                "hidden, nothing of it but the block");
            float began = Time.time;
            yield return Until(() => golem.State == GolemState.Peeking, 12f);
            float waited = Time.time - began;
            Check(golem.State == GolemState.Peeking && waited > 2.5f, $"left alone with my back to it, it peeks after a while ({waited:0.0} s)");
            Check(golem.Side == 2, "with its face towards me");
            yield return new WaitForSeconds(GolemSettings.RiseSeconds + .8f);
            Check(golem.Rise > .99f && golem.Open > .5f && (golem.transform.position - Mid(byTree)).magnitude < .01f,
                $"it lifts itself and opens its eyes, without going anywhere (rise {golem.Rise:0.00}, eyes {golem.Open:0.00})");

            Turned(golem, 48f);
            yield return new WaitForSeconds(.6f);
            Check(golem.State == GolemState.Peeking, "seen from the corner of the eye, it stays up");
            Turned(golem, 22f);
            began = Time.time;
            yield return Until(() => golem.Rise <= 0f, 2f);
            Check(golem.State == GolemState.Hidden && golem.Rise <= 0f && Time.time - began < .5f, $"turn towards it and it drops ({Time.time - began:0.00} s)");
            yield return new WaitForSeconds(3f);
            Check(golem.State == GolemState.Hidden && golem.Rise == 0f, "and stays a block while watched");

            Stand(away, golem.transform.position + Vector3.up * .5f);
            golem.PeekNow();
            yield return new WaitForSeconds(.4f);
            Check(golem.State == GolemState.Hidden, "no peeking while I stare at it");

            // ---- too close --------------------------------------------------------------------------------------
            Stand(Mid(Cell(5, 0)), golem.transform.position);
            yield return new WaitForSeconds(.3f);
            Check(golem.State == GolemState.Hidden, "four blocks off is still fine");
            Vector3 start = golem.transform.position;
            Stand(Mid(Cell(3, 1)), golem.transform.position);
            yield return Until(() => golem.State == GolemState.Running, 1f);
            Check(golem.State == GolemState.Running, "walk up to it and it runs");
            began = Time.time;
            yield return new WaitForSeconds(.5f);
            float went = (golem.transform.position - start).magnitude;
            Check(went > 2f && golem.Rise > .9f, $"sprinting on its legs ({went:0.0} blocks in half a second)");
            yield return Until(() => golem.State == GolemState.Hidden, 12f);
            var me = gm.Player.transform.position;
            float gap = (golem.transform.position - me).magnitude;
            bool good = GolemSpot.Hiding(world, golem.Cell, GolemKind.Wood, out var now);
            Check(golem.State == GolemState.Hidden && good && golem.Disguise == now && gap >= 6f,
                $"it finds a new hiding place by a tree, {gap:0} blocks from me, in {Time.time - began:0.0} s ({golem.Cell - Cell(0, 0)})");
            Check(golem.Rise == 0f && Quaternion.Angle(golem.transform.rotation, Quaternion.identity) < .1f && (golem.transform.position - Mid(golem.Cell)).magnitude < .01f,
                "and is a square block again there");

            // ---- clicking, and digging it up --------------------------------------------------------------------
            Stand(golem.transform.position + new Vector3(12f, 0f, 12f), golem.transform.position);
            golem.Scare();
            Check(golem.State == GolemState.Running, "a swing at it makes it run (nothing can hurt it)");
            yield return Until(() => golem.State == GolemState.Hidden, 12f);
            var on = golem.Cell + Vector3Int.down;
            var ground = world.GetBlock(on.x, on.y, on.z);
            Stand(Mid(Cell(30, 30)), Mid(Cell(33, 30)));
            start = golem.transform.position;
            world.SetBlock(on.x, on.y, on.z, BlockType.Air);
            yield return Until(() => golem.State == GolemState.Running, 2f);
            yield return Until(() => golem.State == GolemState.Hidden, 12f);
            Check((golem.transform.position - start).magnitude > 2f && GolemSpot.Stand(world, golem.Cell), "dig it up and it moves on");
            world.SetBlock(on.x, on.y, on.z, ground);
            Clear();

            // ---- the stone one -----------------------------------------------------------------------------------
            var rocky = Golem.Spawn(GolemKind.Stone, byRock, BlockType.Stone);
            var back = Mid(Cell(7, 0));
            Stand(back, back + Vector3.left * 5f);
            yield return Until(() => rocky.State == GolemState.Peeking, 12f);
            Check(rocky.State == GolemState.Peeking && rocky.Side == 3, "the stone golem peeks too, facing me");
            Stand(Mid(Cell(11, 0)), rocky.transform.position);
            yield return Until(() => rocky.State == GolemState.Running, 1f);
            yield return Until(() => rocky.State == GolemState.Hidden, 12f);
            good = GolemSpot.Hiding(world, rocky.Cell, GolemKind.Stone, out now);
            Check(good && rocky.Disguise == now, $"and runs to other rock ({rocky.Cell - Cell(0, 0)})");
            Clear();

            GolemSpot.Anywhere = false;
            yield return Wild();

            gm.ExitToTitle();
            yield return null; yield return null;
            Check(Golem.All.Count == 0, "leaving the world removes them");
            SaveSystem.Delete(info);
        }

        // Is a golem hidden in this cell drawn exactly as a real block of its disguise would be?
        IEnumerator Exact(Vector3Int spot, BlockType type, string where)
        {
            var world = gm.World;
            var g = Golem.Spawn(GolemKind.Stone, spot, type);
            g.enabled = false;
            var mine = g.GetComponentsInChildren<MeshFilter>().First(f => f.name == "Block").sharedMesh;
            var mv = mine.vertices; var mu = mine.uv; var mc = mine.colors32;
            g.gameObject.SetActive(false); Destroy(g.gameObject);
            var was = world.GetBlock(spot.x, spot.y, spot.z);
            world.SetBlock(spot.x, spot.y, spot.z, type);
            yield return new WaitForSeconds(.3f);
            var chunk = world.GetChunk(spot.x / Chunk.S, spot.z / Chunk.S);
            var meshes = chunk.Meshes.ToList();
            var cv = meshes.SelectMany(m => m.vertices).ToArray(); var cu = meshes.SelectMany(m => m.uv).ToArray(); var cc = meshes.SelectMany(m => m.colors32).ToArray();
            var at = new Vector3(spot.x - chunk.X * Chunk.S + .5f, spot.y, spot.z - chunk.Z * Chunk.S + .5f);
            int same = 0, drawn = 0;
            for (int f = 0; f < 6; f++)
            {
                if (f == 1) continue;   // the underside is never drawn on the ground
                var side = f == 0 ? Vector3Int.up : GolemSpot.Sides[f - 2];
                if (BlockInfo.IsOpaque(world.GetBlock(spot.x + side.x, spot.y + side.y, spot.z + side.z))) continue;
                drawn++;
                for (int q = 0; q + 3 < cv.Length; q += 4)
                {
                    bool match = true;
                    for (int k = 0; k < 4 && match; k++)
                    {
                        var a = mc[f * 4 + k]; var b = cc[q + k];
                        match = (cv[q + k] - at - mv[f * 4 + k]).sqrMagnitude < 1e-6f && (cu[q + k] - mu[f * 4 + k]).sqrMagnitude < 1e-9f &&
                            Mathf.Abs(a.r - b.r) <= 1 && Mathf.Abs(a.g - b.g) <= 1 && Mathf.Abs(a.b - b.b) <= 1 && a.a == b.a;
                    }
                    if (match) { same++; break; }
                }
            }
            Check(drawn >= 2 && same == drawn, $"hidden as {type} {where}: {same} of {drawn} faces drawn exactly as the real block");
            world.SetBlock(spot.x, spot.y, spot.z, was);
            yield return null;
        }

        Vector3 LandOf(Biome want)
        {
            var world = gm.World;
            var spawn = world.SpawnPoint();
            for (int r = 0; r < 4000; r += 48)
                for (int a = 0; a < 24; a++)
                {
                    var p = spawn + Quaternion.Euler(0f, a * 15f, 0f) * Vector3.forward * r;
                    int x = (int)p.x, z = (int)p.z;
                    if (x < 100 || z < 100 || x > WorldSettings.SizeBlocks - 100 || z > WorldSettings.SizeBlocks - 100) continue;
                    if (world.Generator.Biomes.At(x, z) == want && world.Generator.Biomes.At(x + 20, z) == want && world.Generator.Biomes.At(x, z + 20) == want)
                        return new Vector3(x + .5f, world.Generator.Height(x, z) + 2f, z + .5f);
                }
            return default;
        }

        IEnumerator Visit(Vector3 feet)
        {
            gm.Player.Teleport(feet);
            gm.Player.Frozen = true;
            yield return new WaitForSeconds(5f);
        }

        // In the world as it grows: wood golems in the woods, stone golems in the caves, and nowhere else.
        IEnumerator Wild()
        {
            var world = gm.World;
            bool shots = SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;

            // ---- the woods ---------------------------------------------------------------------------------------
            foreach (var forest in new[] { Biome.OakForest, Biome.SpruceForest })
            {
                var at = LandOf(forest);
                yield return Visit(at + Vector3.up * 3f);
                var players = WorldPlayers.All();
                int wood = 0, stone = 0;
                var spot = default(Vector3Int);
                var like = BlockType.Air;
                float best = float.MaxValue;
                for (int x = -40; x <= 40; x++)
                    for (int z = -40; z <= 40; z++)
                    {
                        int cx = (int)at.x + x, cz = (int)at.z + z;
                        if (GolemSpawner.Column(world, cx, cz, at.y, false, GolemKind.Stone, out _, out _)) stone++;
                        if (!GolemSpawner.Column(world, cx, cz, at.y, false, GolemKind.Wood, out var c, out var d)) continue;
                        wood++;
                        float far = x * x + z * z + (OpenSide(c) >= 0 ? 0 : 100000);
                        if (far < best) { best = far; spot = c; like = d; }
                    }
                int found = 0;
                for (int i = 0; i < 4; i++) if (GolemSpawner.FindNew(world, players, at, GolemKind.Wood, out _, out _)) found++;
                Check(wood >= 20 && found > 0 && BlockInfo.IsLog(like), $"{forest}: trees to hide by ({wood} places, the game found {found} of 4)");
                Check(stone == 0, $"{forest}: no stone golem above ground ({stone} places)");
                if (shots && forest == Biome.OakForest) yield return Pictures(GolemKind.Wood, spot, like);
            }

            // ---- away from the woods ------------------------------------------------------------------------------
            foreach (var open in new[] { Biome.Plains, Biome.Mountains })
            {
                var at = LandOf(open);
                if (at == default) continue;
                yield return Visit(at + Vector3.up * 3f);
                int wood = 0, stone = 0;
                for (int x = -30; x <= 30; x++)
                    for (int z = -30; z <= 30; z++)
                    {
                        int cx = (int)at.x + x, cz = (int)at.z + z;
                        var land = world.Generator.Biomes.At(cx, cz);
                        if (land != Biome.OakForest && land != Biome.SpruceForest && GolemSpawner.Column(world, cx, cz, at.y, false, GolemKind.Wood, out _, out _)) wood++;
                        if (GolemSpawner.Column(world, cx, cz, at.y, false, GolemKind.Stone, out _, out _)) stone++;
                    }
                Check(wood == 0 && stone == 0, $"{open}: no golem out in the open ({wood} wood, {stone} stone places)");
            }

            // ---- a cave -------------------------------------------------------------------------------------------
            Vector3Int cave = default;
            var rock = BlockType.Air;
            var start = world.SpawnPoint();
            for (int tryAt = 0; tryAt < 12 && rock == BlockType.Air; tryAt++)
            {
                var from = start + Quaternion.Euler(0f, tryAt * 67f, 0f) * Vector3.forward * (tryAt * 90f);
                yield return Visit(new Vector3(from.x, world.Generator.Height((int)from.x, (int)from.z) + 3f, from.z));
                float best = float.MaxValue;
                for (int x = -60; x <= 60; x++)
                    for (int z = -60; z <= 60; z++)
                    {
                        int cx = (int)from.x + x, cz = (int)from.z + z, h = world.Generator.Height(cx, cz);
                        for (int y = h - 8; y > h - 80 && y > 2; y--)
                        {
                            var c = new Vector3Int(cx, y, cz);
                            if (!GolemSpot.Hiding(world, c, GolemKind.Stone, out var d) || OpenSide(c) < 0) continue;
                            float far = x * x + z * z + (h - y) * 4;
                            if (far < best) { best = far; cave = c; rock = d; }
                        }
                    }
            }
            Check(rock != BlockType.Air, $"a cave with a place to hide ({rock} at {world.Generator.Height(cave.x, cave.z) - cave.y} blocks down)");
            if (rock != BlockType.Air)
            {
                var side = GolemSpot.Sides[OpenSide(cave) - 2];
                yield return Visit(Mid(cave + side * 2));
                Check(GolemSpot.InCave(world, cave) && !GolemSpot.Hiding(world, cave, GolemKind.Wood, out _), "no wood golem down there");
                int spots = 0;
                for (int x = -40; x <= 40; x++)
                    for (int z = -40; z <= 40; z++)
                        if (GolemSpawner.Column(world, cave.x + x, cave.z + z, cave.y, true, GolemKind.Stone, out _, out _)) spots++;
                Check(spots >= 10, $"stone golems find the rock of caves ({spots} places)");
                yield return Exact(cave, rock, "down in the cave");
                if (shots) yield return Pictures(GolemKind.Stone, cave, rock);
            }

            var spawner = gm.GetComponent<GolemSpawner>();
            var oak = LandOf(Biome.OakForest);
            yield return Visit(oak);
            spawner.enabled = true;
            yield return new WaitForSeconds(30f);
            var feet = gm.Player.transform.position;
            Debug.Log("[Golem] in the forest: " + string.Join(", ", Golem.All.Select(g => $"{g.Kind} {(g.transform.position - feet).magnitude:0} as {g.Disguise}")));
            Check(Golem.All.Count > 0 && Golem.All.Count <= GolemSettings.WoodEach && Golem.All.All(g => g.Kind == GolemKind.Wood), $"the game hides wood golems round you in the forest ({Golem.All.Count})");
            gm.Player.Frozen = false;
            spawner.enabled = false;
            Clear();
        }

        // A side of the cell with room to look at it from, or -1.
        int OpenSide(Vector3Int c)
        {
            for (int f = 2; f < 6; f++)
            {
                var s = GolemSpot.Sides[f - 2];
                bool clear = true;
                for (int i = 1; i <= 2; i++) clear &= GolemSpot.Open(gm.World, c + s * i) && GolemSpot.Open(gm.World, c + s * i + Vector3Int.up);
                if (clear) return f;
            }
            return -1;
        }

        // ---- pictures -------------------------------------------------------------------------------------------------

        const int W = 640, H = 480;
        Texture2D sheet;
        int slot;

        // Where it lives: as a block, coming up, looking at you, and on the run.
        IEnumerator Pictures(GolemKind kind, Vector3Int cell, BlockType type)
        {
            var world = gm.World;
            int face = OpenSide(cell);
            Vector3 front = Quaternion.Euler(0f, GolemModel.SideYaw(face), 0f) * Vector3.forward, right = Vector3.Cross(Vector3.up, front);
            yield return Visit(Mid(cell) + front * 2.3f);
            var torch = Vector3Int.FloorToInt(Mid(cell) + front * 2f + Vector3.up * .5f);
            bool dark = kind == GolemKind.Stone;
            if (dark) world.SetBlock(torch.x, torch.y, torch.z, BlockType.Torch);
            yield return new WaitForSeconds(1.5f);
            var g = Golem.Spawn(kind, cell, type);
            g.enabled = false;
            var model = typeof(Golem).GetField("model", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(g) as GolemModel;
            model.Face(face);
            Vector3 mid = Mid(cell) + Vector3.up * .6f;
            Sheet(2, 2);
            float wide = dark ? .3f : .9f;
            foreach (var (rise, open, stride, from) in new[]
            {
                (0f, 0f, 0f, front * 2.3f + right * wide + Vector3.up * .8f),
                (1f, 1f, 0f, front * 2.3f + right * wide + Vector3.up * .8f),
                (1f, 1f, 0f, front * 2.1f + Vector3.up * .25f),
                (1f, 1.15f, 1f, front * 2.1f - right * wide + Vector3.up * .4f),
            })
            {
                model.Pose(rise, open, 1.2f, stride);
                yield return new WaitForSeconds(.3f);
                Shoot(mid + from, mid, 50f);
            }
            File.WriteAllBytes(Path.Combine(folder, kind.ToString().ToLowerInvariant() + ".png"), sheet.EncodeToPNG());
            g.gameObject.SetActive(false); Destroy(g.gameObject);
            if (dark) world.SetBlock(torch.x, torch.y, torch.z, BlockType.Air);
            yield return null;
        }

        void Sheet(int columns, int rows) { sheet = new Texture2D(W * columns, H * rows, TextureFormat.RGB24, false); slot = 0; }

        void Shoot(Vector3 from, Vector3 at, float fov)
        {
            var go = new GameObject("Shot");
            var cam = go.AddComponent<Camera>();
            cam.CopyFrom(Camera.main);
            cam.fieldOfView = fov;
            go.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
            var rt = new RenderTexture(W, H, 24) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            int columns = sheet.width / W, rows = sheet.height / H;
            sheet.ReadPixels(new Rect(0, 0, W, H), slot % columns * W, (rows - 1 - slot / columns) * H);
            slot++;
            RenderTexture.active = null;
            cam.targetTexture = null;
            rt.Release();
            Destroy(rt); DestroyImmediate(go);
        }

        // ---- two games ------------------------------------------------------------------------------------------------

        static string WorldName => "golemmp-temp" + MultiplayerTest.Slot;
        string Note(string f) => Path.Combine(folder, f);
        void Mark(string f) => File.WriteAllText(Note(f), "");
        IEnumerator Marked(string f, float seconds) => Until(() => File.Exists(Note(f)), seconds);

        IEnumerator Host()
        {
            foreach (var old in SaveSystem.List()) if (old.Name == WorldName) SaveSystem.Delete(old);
            var info = SaveSystem.Create(WorldName, 4242);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(2f);
            Quiet();
            gm.SetDevMode(true);
            gm.Player.Teleport(WildlifeArena.At(8, 8));
            yield return new WaitForSeconds(1.5f);
            BuildYard();
            gm.Player.Teleport(WildlifeArena.At(30, 30));
            NetSession.Instance.Host(false);
            yield return Until(() => Net.IsHost, 10f);
            Mark("host-ready");
            yield return Until(() => NetServer.Instance != null && NetServer.Instance.Players.Any(p => p.Welcomed), 90f);
            Check(NetServer.Instance.Players.Any(p => p.Welcomed), "a friend joined");
            yield return Marked("in-place", 40f);
            var golem = Golem.Spawn(GolemKind.Wood, Cell(1, 0), BlockType.Log);
            yield return Until(() => golem.State == GolemState.Peeking, 20f);
            Check(golem.State == GolemState.Peeking, "it peeks at the friend");
            yield return Marked("saw-peek", 20f);
            yield return Until(() => golem.State == GolemState.Hidden, 10f);
            Check(golem.State == GolemState.Hidden, "it drops when the friend looks");
            yield return Until(() => golem.State == GolemState.Running, 30f);
            Check(golem.State == GolemState.Running, "it runs from the friend's swing or step");
            yield return Marked("client-done", 40f);
            yield return Marked("client-left", 20f);
            gm.ExitToTitle();
            yield return null; yield return null;
            SaveSystem.Delete(info);
        }

        IEnumerator Client()
        {
            yield return Marked("host-ready", 90f);
            for (int i = 0; i < 6 && !gm.InGame; i++)
            {
                NetSession.Instance.Join("127.0.0.1");
                yield return Until(() => gm.InGame || !NetSession.Instance.Busy, 20f);
                if (!gm.InGame) yield return new WaitForSeconds(1f);
            }
            Check(gm.InGame && Net.IsClient, "joined");
            if (!gm.InGame) yield break;
            Vector3 spot = Mid(Cell(7, 0)), lookAt = spot + Vector3.right * 5f + Vector3.up * 1.6f;
            IEnumerator While(System.Func<bool> done, float seconds)
            {
                float end = Time.realtimeSinceStartup + seconds;
                while (!done() && Time.realtimeSinceStartup < end) { Stand(spot, lookAt); yield return null; }
            }
            yield return While(() => false, 5f);
            Mark("in-place");
            Golem Copy() => Golem.All.FirstOrDefault();
            yield return While(() => Copy() != null, 10f);
            Check(Copy() != null && Copy().Remote && Copy().Disguise == BlockType.Log, "sees the hidden golem as a log");
            yield return While(() => Copy().State == GolemState.Peeking && Copy().Rise > .98f && Copy().Open > .5f, 20f);
            Check(Copy().State == GolemState.Peeking && Copy().Rise > .98f && Copy().Open > .5f && Copy().Side == 2, $"sees it peek at them (rise {Copy().Rise:0.00})");
            Mark("saw-peek");
            lookAt = Copy().transform.position + Vector3.up * .5f;
            yield return While(() => Copy().State == GolemState.Hidden && Copy().Rise <= 0f, 6f);
            Check(Copy().State == GolemState.Hidden && Copy().Rise <= 0f, "looks, and sees it drop");
            yield return While(() => false, 1f);
            var home = Copy().transform.position;
            spot = Mid(Cell(3, 0));
            yield return While(() => Copy().State == GolemState.Running, 10f);
            Check(Copy().State == GolemState.Running, "walks up, and sees it run");
            spot = Mid(Cell(7, 0));
            yield return While(() => Copy().State == GolemState.Hidden, 15f);
            yield return While(() => false, .5f);
            Check(Copy().State == GolemState.Hidden && (Copy().transform.position - home).magnitude > 3f && Copy().Rise <= 0f,
                $"and sees it hide somewhere else ({(Copy().transform.position - home).magnitude:0} blocks on)");
            Mark("client-done");
            gm.ExitToTitle();
            yield return new WaitForSeconds(.5f);
            Check(Golem.All.Count == 0, "nothing is left behind after leaving");
            Mark("client-left");
        }
    }
}
