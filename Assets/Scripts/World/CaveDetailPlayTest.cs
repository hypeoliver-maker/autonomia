using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Half blocks and roof spikes in the running game.
    /// "-cavetest": one game: walking, placing, breaking, drops, everything that walks, saving.
    /// "-mptest cavehost -bandrun FOLDER" and "-mptest caveclient -bandrun FOLDER" (a new folder each time; -mpslot for several pairs): both games
    /// have the same caves, and what a joined player places and breaks is right on both sides.
    /// </summary>
    public sealed class CaveDetailPlayTest : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-cavetest") >= 0 || Pair) new GameObject("Cave detail test").AddComponent<CaveDetailPlayTest>();
        }

        static bool Pair => MultiplayerTest.Mode == "cavehost" || MultiplayerTest.Mode == "caveclient";

        const int X = WildlifeArena.X, Y = WildlifeArena.Y, Z = WildlifeArena.Z;
        GameManager gm; VoxelWorld world; BlockInteraction hands;
        int failed;
        void Check(bool ok, string what) { if (!ok) failed++; Debug.Log("[CaveTest] " + (ok ? "PASS " : "FAIL ") + what); }
        static IEnumerator Until(System.Func<bool> done, float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < end) yield return null;
        }
        static Vector3Int C(int x, int y, int z) => new Vector3Int(X + x, Y + y, Z + z);
        BlockType Get(Vector3Int c) => world.GetBlock(c.x, c.y, c.z);
        void Set(Vector3Int c, BlockType b) => world.SetBlock(c.x, c.y, c.z, b);

        IEnumerator Start()
        {
            while (GameManager.Instance == null) yield return null;
            yield return null;
            AudioListener.volume = 0f;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
            gm = GameManager.Instance;
            bool error = false;
            Application.logMessageReceived += (m, s, t) => error |= t == LogType.Exception;
            if (MultiplayerTest.Mode == "cavehost") yield return Host();
            else if (MultiplayerTest.Mode == "caveclient") yield return Client();
            else yield return Alone();
            Check(!error, "no errors");
            Debug.Log("[CaveTest] FINISHED failures=" + failed);
            Application.Quit(failed == 0 ? 0 : 1);
        }

        void Quiet()
        {
            world = gm.World;
            hands = FindAnyObjectByType<BlockInteraction>();
            gm.GetComponent<GoblinSpawner>().enabled = false;
            gm.GetComponent<WildlifeDirector>().enabled = false;
        }

        // ---- one game ----

        IEnumerator Alone()
        {
            var info = SaveSystem.Create("cavetest-temp", 12345);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(1.5f);
            Quiet();
            WildlifeArena.Build(world, false);
            gm.SetDevMode(false);
            yield return Walk();
            yield return Hands();
            yield return Drops();
            yield return Others();
            yield return Nest();

            // Saving: what was placed is still there.
            Set(C(20, 0, 20), BlockType.HardStoneHalf); Set(C(20, 4, 20), BlockType.Stone); Set(C(20, 3, 20), BlockType.RoofSpike);
            gm.ExitToTitle();
            yield return null; yield return null;
            gm.OpenWorld(SaveSystem.List().First(w => w.Folder == info.Folder));
            yield return new WaitForSeconds(1f);
            world = gm.World;
            Check(Get(C(20, 0, 20)) == BlockType.HardStoneHalf && Get(C(20, 3, 20)) == BlockType.RoofSpike, "half blocks and spikes are saved");
            gm.ExitToTitle();
            yield return null;
            SaveSystem.Delete(info);
        }

        IEnumerator Walk()
        {
            // Up two blocks by half steps and down again, then against a whole block. Only W is held.
            var up = new[] { (4, 0, true), (5, 0, false), (6, 0, false), (6, 1, true), (7, 0, false), (7, 1, false), (8, 0, false), (8, 1, true), (9, 0, false), (10, 0, true) };
            foreach (var (z, y, half) in up) for (int x = -1; x <= 1; x++) Set(C(x, y, z), half ? BlockType.StoneHalf : BlockType.Stone);
            for (int x = -1; x <= 1; x++) Set(C(x, 0, 14), BlockType.Stone);
            var me = gm.Player;
            me.Teleport(WildlifeArena.At(0, 0) + Vector3.up * .01f);
            me.Yaw = 0f;
            yield return new WaitForSeconds(.5f);
            PlayerController.TestHeld = new HashSet<KeyCode> { KeyCode.W };
            PlayerController.TestDown = new HashSet<KeyCode>();
            float top = 0f, jump = 0f, was = me.transform.position.y, eye = me.CameraPivot.position.y, took = 0f;
            while (took < 6f && me.transform.position.z < Z + 13f)
            {
                yield return null;
                took += Mathf.Min(Time.deltaTime, .05f);   // as the player counts it: on a busy computer the walk is slower than the clock
                top = Mathf.Max(top, me.transform.position.y - Y);
                jump = Mathf.Max(jump, Mathf.Abs(me.CameraPivot.position.y - eye) / Mathf.Max(Time.deltaTime, .001f)); eye = me.CameraPivot.position.y;
            }
            Check(Mathf.Abs(top - 2f) < .05f && me.transform.position.z >= Z + 13f, $"you walk up and down half blocks without jumping (top {top:0.00}, {took:0.0} s)");
            Check(jump < 9f, $"and the view glides ({jump:0.0} blocks a second at most)");
            yield return new WaitForSeconds(1f);
            Check(me.transform.position.z < Z + 14f && me.transform.position.y < Y + .1f, "a whole block still stops you");
            PlayerController.TestHeld = null; PlayerController.TestDown = null;
            foreach (var (z, y, _) in up) for (int x = -1; x <= 1; x++) Set(C(x, y, z), BlockType.Air);
            for (int x = -1; x <= 1; x++) Set(C(x, 0, 14), BlockType.Air);
        }

        void Act(ActKind kind, Vector3Int cell, Vector3Int before)
        {
            gm.Local.Position = gm.Player.transform.position;
            if (Net.IsClient) NetClient.SendAct(kind, cell, before, true); else hands.RunRemote(gm.Local, kind, cell, before, true);
        }

        void Hold(BlockType b, int n) { gm.Inventory.Slots[0] = ItemStack.Of(b, n); gm.Inventory.Selected = 0; }

        IEnumerator Hands()
        {
            gm.Player.Teleport(WildlifeArena.At(0, 0) + Vector3.up * .01f);
            gm.Player.Frozen = true;
            yield return null;
            Vector3Int floor = C(2, -1, 0), cell = C(2, 0, 0), up = Vector3Int.up;
            Hold(BlockType.SoftStoneHalf, 5);
            Act(ActKind.UseOrPlace, floor, cell);
            Check(Get(cell) == BlockType.SoftStoneHalf && gm.Inventory.Slots[0].count == 4, "a half block is placed");
            // Aim at its top and over it.
            var eye = new Vector3(X + .5f, Y + 1.6f, Z + .5f);
            Check(BlockInteraction.Raycast(world, eye, (new Vector3(X + 2.5f, Y + .5f, Z + .5f) - eye).normalized, 6f, out var hit, out var before) && hit == cell && before == cell + up, "you can aim at its top");
            Check(!BlockInteraction.Raycast(world, new Vector3(X + .5f, Y + .75f, Z + .5f), Vector3.right, 4f, out _, out _), "and look over it");
            Hold(BlockType.Torch, 3);
            Act(ActKind.UseOrPlace, cell, cell + up);
            Check(Get(cell + up) == BlockType.Air, "no torch hangs in the air over it");
            Hold(BlockType.StoneHalf, 5);
            Act(ActKind.UseOrPlace, cell, cell + up);
            Check(Get(cell) == BlockType.SoftStoneHalf && Get(cell + up) == BlockType.StoneHalf, "another kind does not melt into it");
            Set(cell + up, BlockType.Air);
            Hold(BlockType.SoftStoneHalf, 4);
            Act(ActKind.UseOrPlace, cell, cell + up);
            Check(Get(cell) == BlockType.SoftStone && gm.Inventory.Slots[0].count == 3, "two halves make the whole block");
            Set(cell, BlockType.Air);
            // Spikes.
            for (int y = 3; y < 4; y++) Set(C(1, y, 1), BlockType.Stone);
            Hold(BlockType.RoofSpike, 5);
            Act(ActKind.UseOrPlace, C(2, -1, 1), C(2, 0, 1));
            Check(Get(C(2, 0, 1)) == BlockType.Air, "a spike never stands on the ground");
            Act(ActKind.UseOrPlace, C(1, 3, 1), C(1, 2, 1));
            Act(ActKind.UseOrPlace, C(1, 2, 1), C(1, 2, 0));
            Check(Get(C(1, 2, 1)) == BlockType.RoofSpike && Get(C(1, 1, 1)) == BlockType.RoofSpike && gm.Inventory.Slots[0].count == 3, "it hangs from a roof and grows at its tip");
            int health = gm.Player.Health.Current;
            gm.Player.Teleport(WildlifeArena.At(1, 1) + Vector3.up * .01f);
            yield return new WaitForSeconds(.5f);
            Check(gm.Player.Health.Current == health && gm.Player.transform.position.y < Y + .1f, "it neither stops nor hurts you");
            gm.Player.Teleport(WildlifeArena.At(0, 0) + Vector3.up * .01f);
            Set(C(1, 3, 1), BlockType.Air);
            Check(Get(C(1, 2, 1)) == BlockType.Air && Get(C(1, 1, 1)) == BlockType.Air, "without its roof it comes off");
            gm.Inventory.Slots[0] = default;
            gm.Player.Frozen = false;
        }

        IEnumerator Drops()
        {
            DroppedItems.ClearAll();
            gm.Player.Teleport(WildlifeArena.At(-20, -20) + Vector3.up * .01f);
            Set(C(6, 0, 6), BlockType.StoneHalf);
            for (int x = 5; x <= 7; x++) for (int z = 5; z <= 7; z++) if (x != 6 || z != 6) for (int y = 0; y < 3; y++) Set(C(x, y, z), BlockType.Stone);
            DroppedItems.Spawn(ItemStack.Of(BlockType.StoneHalf, 1), C(6, 1, 6) + Vector3.one * .5f);
            yield return new WaitForSeconds(2f);
            bool found = DroppedItems.DrawnNear(C(6, 0, 6) + Vector3.one * .5f, 1.5f, out var lies);
            Check(found && lies.y > Y + .45f && lies.y < Y + .85f, $"a dropped item lies on the half block ({lies.y - Y:0.00})");
            for (int x = 5; x <= 7; x++) for (int z = 5; z <= 7; z++) for (int y = 0; y < 3; y++) Set(C(x, y, z), BlockType.Air);
            // A spike of six, broken two below the roof: the lower five come down as items.
            DroppedItems.ClearAll();
            Set(C(6, 7, 6), BlockType.Stone);
            for (int y = 1; y <= 6; y++) Set(C(6, y, 6), BlockType.RoofSpike);
            Set(C(6, 5, 6), BlockType.Air);
            var near = new List<(int id, ItemStack stack, Vector3 pos)>();
            DroppedItems.Near(C(6, 2, 6), 8f, near);
            Check(near.Sum(n => n.stack.id == (ushort)BlockType.RoofSpike ? n.stack.count : 0) == 4 && Get(C(6, 6, 6)) == BlockType.RoofSpike && Get(C(6, 1, 6)) == BlockType.Air, "the part below a broken piece comes off as items");
            Set(C(6, 7, 6), BlockType.Air);
            DroppedItems.ClearAll();
        }

        IEnumerator Others()
        {
            // A field of half blocks and whole ones, one step at a time: goblins and animals cross it and stand at the right height.
            world.BeginBatch();
            for (int x = -12; x <= 12; x++) for (int z = 0; z <= 4; z++) Set(C(x, 0, z), z == 0 || z == 4 ? BlockType.StoneHalf : z == 2 ? BlockType.GrassHalf : BlockType.Stone);
            for (int x = -12; x <= 12; x++) Set(C(x, 1, 2), BlockType.Air);
            world.EndBatch();
            float Ground(Vector3 p) { int cx = Mathf.FloorToInt(p.x), cz = Mathf.FloorToInt(p.z), y = Y + 3; while (!BlockInfo.IsSolid(world.GetBlock(cx, y, cz))) y--; return y + HalfBlocks.Fill(world.GetBlock(cx, y, cz)); }
            gm.Player.Teleport(WildlifeArena.At(0, 7) + Vector3.up * .01f);   // it notices you from 10 blocks
            gm.Player.Frozen = true;
            var goblin = Goblin.Spawn(GoblinKind.Warrior, WildlifeArena.At(0, -2));
            float highest = 0f;
            yield return Until(() => { gm.Player.Health.SetCurrent(PlayerHealth.Max); if (goblin == null) return true; highest = Mathf.Max(highest, goblin.transform.position.y - Y); return goblin.transform.position.z > Z + 5; }, 20f);
            Check(goblin != null && goblin.transform.position.z > Z + 5 && highest >= .99f, $"a goblin comes over half blocks to you (highest {highest:0.00}, got to {(goblin != null ? goblin.transform.position.z - Z : -99f):0.0})");
            if (goblin != null) Destroy(goblin.gameObject);
            gm.Player.Teleport(WildlifeArena.At(28, 28) + Vector3.up * .01f);

            // Animals set down on it: they keep to the ground they are on for a while of walking about.
            var beasts = new List<(string name, Transform t)>();
            int k = -10;
            foreach (AnimalKind kind in System.Enum.GetValues(typeof(AnimalKind))) { beasts.Add((kind.ToString(), Animal.Spawn(kind, WildlifeArena.At(k, 0) + Vector3.up * .5f).transform)); k += 3; }
            beasts.Add(("Chicken", Chicken.Spawn(WildlifeArena.At(k, 0) + Vector3.up * .5f).transform)); k += 3;
            foreach (bool bear in new[] { true, false })
            {
                var g = new WildlifeGroup(bear, false) { Home = WildlifeArena.At(bear ? -6 : 6, 2) };
                beasts.Add((bear ? "Bear" : "Wolf", WildAnimal.Spawn(g, WildlifeArena.At(bear ? -6 : 6, 2) + Vector3.up * .5f).transform));
                gm.GetComponent<WildlifeSpawner>().Adopt(g);
                g.March(WildlifeArena.At(bear ? -6 : 6, -8));
            }
            var worst = new float[beasts.Count]; var moved = new float[beasts.Count]; var from = beasts.Select(b => b.t.position).ToArray(); var onHalf = 0;
            Time.timeScale = 3f;
            float end = Time.time + 45f;
            while (Time.time < end)
            {
                yield return null;
                for (int i = 0; i < beasts.Count; i++)
                {
                    if (beasts[i].t == null) continue;
                    var p = beasts[i].t.position;
                    float under = Ground(p), sunk = under - p.y;
                    if (under % 1f > .4f) onHalf++;
                    // Wide bodies stand on the higher of two cells, and steps are climbed over some frames: only being IN the ground is wrong.
                    if (Mathf.Abs(sunk) < .02f) worst[i] = 0f; else if (sunk > .1f) worst[i] += Time.deltaTime;
                    if (worst[i] > 1.5f) { Check(false, beasts[i].name + $" is stuck {sunk:0.00} in the ground"); end = 0f; break; }
                    moved[i] = Mathf.Max(moved[i], Vector3.Distance(p, from[i]));
                }
            }
            Time.timeScale = 1f;
            Check(end > 0f && onHalf > 200, $"animals walk over half blocks at the right height ({onHalf} looks on one)");
            Debug.Log("[CaveTest] note: walked " + string.Join(", ", beasts.Select((b, i) => b.name + " " + moved[i].ToString("0"))));
            foreach (var b in beasts) if (b.t != null) Destroy(b.t.gameObject);

            // A golem frightened over the same field: it runs on the half blocks, not in the air above them.
            var golem = Golem.Spawn(GolemKind.Stone, C(0, 1, 0), BlockType.Stone);
            float off = 0f, longest = 0f, ran = 0f; int halves = 0;
            float until = Time.time + 12f;
            for (int turn = 0; Time.time < until; )
            {
                if (golem.State == GolemState.Hidden || golem.State == GolemState.Settling)
                {
                    // From the other side each time, so it crosses back.
                    gm.Player.Teleport(golem.transform.position + new Vector3(turn++ % 2 == 0 ? 2f : -2f, 1.5f, golem.transform.position.z < Z + 2.5f ? -2f : 2f));
                    yield return null;
                    golem.Scare();
                }
                yield return null;
                var p = golem.transform.position;
                float under = Ground(p);
                if (under % 1f > .4f) halves++;
                ran += golem.State == GolemState.Running ? Time.deltaTime : 0f;
                off = Mathf.Abs(p.y - under) > .1f ? off + Time.deltaTime : 0f;
                longest = Mathf.Max(longest, off);
            }
            Check(ran > 1f && halves > 20 && longest < .5f, $"a golem runs over half blocks at the right height (ran {ran:0.0} s, {halves} looks on one, off the ground {longest:0.00} s at most)");
            Destroy(golem.gameObject);
            gm.Player.Teleport(WildlifeArena.At(28, 28) + Vector3.up * .01f);
            gm.Player.Frozen = false;
            yield return null;
        }

        // A spider nest on a roof with spikes, and one on a floor with half blocks: nothing hangs through a spike or over a half block.
        IEnumerator Nest()
        {
            world.BeginBatch();
            for (int x = 14; x <= 26; x++) for (int z = -26; z <= -14; z++)
            {
                Set(C(x, 6, z), BlockType.Stone);
                if ((x + z) % 3 == 0) Set(C(x, 5, z), BlockType.RoofSpike);
                if ((x + 2 * z) % 4 == 0) Set(C(x, 0, z), BlockType.StoneHalf);
            }
            for (int x = 14; x <= 26; x++) for (int y = 0; y < 6; y++) Set(C(x, y, -27), y == 0 ? BlockType.StoneHalf : BlockType.Stone);
            world.EndBatch();
            var middle = C(20, 0, -20);
            Vector3Int roof = middle + Vector3Int.up * 5, floor = middle;
            while (Get(roof) != BlockType.Air) roof.x++;
            while (Get(floor) != BlockType.Air) floor.x++;
            foreach (var home in new[] { new SurfaceNode(roof, SpiderGrid.Ceiling), new SurfaceNode(floor, SpiderGrid.Floor) })
            {
                var v = SpiderNestView.Create(home);
                yield return Until(() => v.Built, 5f);
                int wrong = v.List().Count(p => Get(p.node.Cell) == BlockType.RoofSpike || p.node.Face != SpiderGrid.Ceiling && HalfBlocks.IsHalf(Get(p.node.Cell - SpiderGrid.Dir[p.node.Face])));
                Check(v.Pieces > (home.Face == SpiderGrid.Ceiling ? 8 : 2) && wrong == 0, $"webs and eggs keep clear of spikes and half blocks ({v.Pieces} pieces, {wrong} wrong)");
                if (home.Face == SpiderGrid.Ceiling)
                {
                    var under = v.List().First(p => p.node.Face == SpiderGrid.Ceiling);
                    Set(under.node.Cell, BlockType.RoofSpike);
                    yield return new WaitForSeconds(.6f);
                    Check(v.List().All(p => p.key != under.key), "a spike put where a web hangs takes its place");
                }
                Destroy(v.gameObject);
                yield return null;
            }
            var perch = SpiderCaves.Perch(world, floor, out _);
            Check(Get(perch.Cell) != BlockType.RoofSpike && perch.Face != SpiderGrid.Floor, $"a nest finds a free place between the spikes (face {perch.Face})");
        }

        // ---- two games ----

        static string WorldName => "cavemp-temp" + MultiplayerTest.Slot;
        string dir;
        string File_(string f) => Path.Combine(dir, f);
        bool Has(string f) => File.Exists(File_(f));

        string Folder() { var a = System.Environment.GetCommandLineArgs(); string d = a[System.Array.IndexOf(a, "-bandrun") + 1]; Directory.CreateDirectory(d); return d; }

        // One number for every chunk of a stretch of caves.
        IEnumerator Caves(List<string> into)
        {
            int mid = WorldSettings.SizeBlocks / 2 / Chunk.S + 40;   // the edge of what an older world counts as seen (DungeonLayout.Visited)
            for (int z = -4; z <= 4; z++)
            {
                for (int x = -4; x <= 4; x++)
                {
                    uint h = 2166136261u; int spikes = 0, halves = 0;
                    foreach (byte b in world.GetChunk(mid + x, mid + z).Blocks) { h = unchecked((h ^ b) * 16777619u); if (b == (byte)BlockType.RoofSpike) spikes++; else if (HalfBlocks.IsHalf((BlockType)b)) halves++; }
                    into.Add($"{x} {z} {h} {spikes} {halves}");
                }
                yield return null;
            }
        }

        IEnumerator Host()
        {
            dir = Folder();
            foreach (var old in SaveSystem.List()) if (old.Name == WorldName) SaveSystem.Delete(old);
            var info = SaveSystem.Create(WorldName, 4242);
            if (MultiplayerTest.Slot % 2 == 1)
            {
                // As a world from before the cave details, seen for 40 chunks round its middle.
                var before = new SaveData { hasPlayer = true };
                new DetailLayout(before);
                info.Data.detailLayout = before.detailLayout;
            }
            gm.OpenWorld(info);
            yield return new WaitForSeconds(1.5f);
            Quiet();
            WildlifeArena.Build(world, false);
            for (int x = -1; x <= 1; x++) Set(C(x, 5, 2), BlockType.Stone);
            for (int y = 1; y < 5; y++) Set(C(0, y, 2), BlockType.RoofSpike);
            gm.Player.Teleport(WildlifeArena.At(6, 0) + Vector3.up * .01f);
            var caves = new List<string>();
            yield return Caves(caves);
            File.WriteAllLines(File_("caves.tmp"), caves); File.Move(File_("caves.tmp"), File_("caves"));
            NetSession.Instance.Host(false);
            yield return Until(() => Net.IsHost, 10f);
            File.WriteAllText(File_("host-ready"), "");
            yield return Until(() => NetServer.Instance != null && NetServer.Instance.Players.Any(p => p.Welcomed), 90f);
            var friend = NetServer.Instance?.Players.FirstOrDefault(p => p.Welcomed);
            Check(friend != null, "a friend joined");
            if (friend == null) yield break;
            friend.Inventory.Add(BlockType.StoneHalf, 4);
            File.WriteAllText(File_("kit"), "");
            yield return Until(() => Has("client-done"), 60f);
            Check(Get(C(2, 0, 0)) == BlockType.Stone && Get(C(2, 0, 1)) == BlockType.StoneHalf, "the friend's half blocks are in the host's world");
            Check(Get(C(0, 4, 2)) == BlockType.RoofSpike && Get(C(0, 3, 2)) == BlockType.Air && Get(C(0, 1, 2)) == BlockType.Air, "and the spike they broke is gone from there down");
            yield return Until(() => Has("client-left"), 20f);
            gm.ExitToTitle();
            yield return null;
            SaveSystem.Delete(info);
        }

        IEnumerator Client()
        {
            dir = Folder();
            yield return Until(() => Has("host-ready"), 90f);
            for (int i = 0; i < 6 && !gm.InGame; i++)
            {
                NetSession.Instance.Join("127.0.0.1");
                yield return Until(() => gm.InGame || !NetSession.Instance.Busy, 20f);
                if (!gm.InGame) yield return new WaitForSeconds(1f);
            }
            Check(gm.InGame && Net.IsClient, "joined");
            if (!gm.InGame) yield break;
            Quiet();
            gm.Player.Teleport(WildlifeArena.At(0, 0) + Vector3.up * .01f);
            gm.Player.Frozen = true;
            var mine = new List<string>();
            yield return Caves(mine);
            var hosts = File.ReadAllLines(File_("caves"));
            int same = 0; for (int i = 0; i < hosts.Length; i++) if (hosts[i] == mine[i]) same++;
            int bare = mine.Count(l => l.EndsWith(" 0 0"));
            Check(MultiplayerTest.Slot % 2 == 1 ? bare == 25 : bare == 0, $"an older world keeps its known caves as they were ({bare} chunks without details)");
            Check(same == hosts.Length && mine.Sum(l => int.Parse(l.Split(' ')[3])) > 50, $"the same caves as the host's, block for block ({same} of {hosts.Length} chunks, {mine.Sum(l => int.Parse(l.Split(' ')[3]))} spike blocks, {mine.Sum(l => int.Parse(l.Split(' ')[4]))} halves)");
            ushort half = (ushort)BlockType.StoneHalf;
            yield return Until(() => Has("kit") && gm.Inventory.CountOf(half) == 4, 20f);
            gm.Inventory.Selected = System.Array.FindIndex(gm.Inventory.Slots, s => s.id == half);
            Check(gm.Inventory.Selected >= 0 && gm.Inventory.Selected < 9 && Get(C(0, 1, 2)) == BlockType.RoofSpike, "has the half blocks and sees the spike");
            yield return new WaitForSeconds(.5f);
            Act(ActKind.UseOrPlace, C(2, -1, 0), C(2, 0, 0));
            yield return Until(() => Get(C(2, 0, 0)) == BlockType.StoneHalf, 5f);
            Check(Get(C(2, 0, 0)) == BlockType.StoneHalf, "places a half block");
            Act(ActKind.UseOrPlace, C(2, 0, 0), C(2, 1, 0));
            yield return Until(() => Get(C(2, 0, 0)) == BlockType.Stone, 5f);
            Check(Get(C(2, 0, 0)) == BlockType.Stone && gm.Inventory.CountOf(half) <= 3, "and makes it whole");
            Act(ActKind.UseOrPlace, C(2, -1, 1), C(2, 0, 1));
            yield return Until(() => Get(C(2, 0, 1)) == BlockType.StoneHalf, 5f);
            Act(ActKind.Break, C(0, 3, 2), C(0, 3, 1));
            yield return Until(() => Get(C(0, 1, 2)) == BlockType.Air, 5f);
            Check(Get(C(0, 4, 2)) == BlockType.RoofSpike && Get(C(0, 3, 2)) == BlockType.Air && Get(C(0, 1, 2)) == BlockType.Air, "breaks a spike in the middle and the rest comes off");
            var near = new List<(int id, ItemStack stack, Vector3 pos)>();
            yield return new WaitForSeconds(.5f);
            Check(DroppedItems.Count > 0 || gm.Inventory.CountOf((ushort)BlockType.RoofSpike) > 0, "and it lies there to pick up");
            File.WriteAllText(File_("client-done"), "");
            yield return new WaitForSeconds(1f);
            gm.ExitToTitle();
            yield return null;
            File.WriteAllText(File_("client-left"), "");
        }
    }
}
