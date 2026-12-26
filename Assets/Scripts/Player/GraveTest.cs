using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Automatic check of graves, the skills lost on dying and the countdown home.
    /// "-gravetest FOLDER" (add "shots" for pictures; that needs a window).
    /// "-mptest gravehost -graverun FOLDER" and "-mptest graveclient -graverun FOLDER": a friend dies, gets their own grave and takes it back.
    /// </summary>
    public sealed class GraveTest : MonoBehaviour
    {
        static string folder;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var args = System.Environment.GetCommandLineArgs();
            bool net = MultiplayerTest.Mode == "gravehost" || MultiplayerTest.Mode == "graveclient";
            int at = System.Array.IndexOf(args, net ? "-graverun" : "-gravetest");
            if (at < 0 || at + 1 >= args.Length) return;
            folder = args[at + 1];
            Directory.CreateDirectory(folder);
            new GameObject("Grave test").AddComponent<GraveTest>();
        }

        GameManager gm;
        VoxelWorld world;
        BlockInteraction hands;
        int passed, failed;
        bool shots;

        // a stone floor high up, so nothing of the world gets in the way
        const int X = 4000, Z = 4000;
        static int Y => Mathf.Min(Chunk.H - 8, 140);
        static readonly ushort Stone = (ushort)BlockType.Stone, Torch = (ushort)BlockType.Torch, Planks = (ushort)BlockType.Planks, Dirt = (ushort)BlockType.Dirt;
        static Vector3 Spot(float x, float z) => new Vector3(X + x + 0.5f, Y + 0.02f, Z + z + 0.5f);

        void Check(bool ok, string label)
        {
            if (ok) passed++; else failed++;
            Debug.Log("[Grave] " + (ok ? "PASS " : "FAIL ") + label);
        }

        static IEnumerator Until(System.Func<bool> done, float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < end) yield return null;
        }

        Vector3 Me => gm.Player.transform.position;
        GraveSystem Graves => GraveSystem.Instance;

        void Look(Vector3 lookAt)
        {
            var d = lookAt - (Me + Vector3.up * 1.62f);
            gm.Player.Yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            gm.Player.Pitch = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
        }

        /// <summary>Right click at a spot, from where you stand.</summary>
        bool Click(Vector3 lookAt)
        {
            var eye = Me + Vector3.up * 1.62f;
            return hands.TryGrave(eye, (lookAt - eye).normalized, 100f);
        }

        static Vector3 Heart(Vector3 grave) => grave + Vector3.up * 0.55f;

        static int Total(Grave g, ushort id) => g == null ? 0 : new[] { g.items, g.equip, g.extra }.Where(a => a != null).Sum(a => a.Where(s => !s.IsEmpty && s.id == id).Sum(s => s.count));

        void Quiet()
        {
            foreach (var c in new MonoBehaviour[] { gm.GetComponent<GoblinSpawner>(), gm.GetComponent<WildlifeDirector>(), gm.GetComponent<WildlifeSpawner>(), gm.GetComponent<NatureManager>(), gm.GetComponent<AnimalSpawner>(), gm.GetComponent<GolemSpawner>(), gm.GetComponent<LavaFrogs>(), gm.GetComponent<Blindhorns>() })
                if (c != null) c.enabled = false;
        }

        void Floor()
        {
            world.BeginBatch();
            for (int x = -8; x <= 30; x++)
                for (int z = -8; z <= 8; z++)
                {
                    world.SetBlock(X + x, Y - 1, Z + z, BlockType.Stone);
                    for (int y = 0; y < 5; y++) world.SetBlock(X + x, Y + y, Z + z, BlockType.Air);
                }
            world.EndBatch();
        }

        IEnumerator Start()
        {
            while (GameManager.Instance == null) yield return null;
            yield return null;
            gm = GameManager.Instance;
            hands = FindAnyObjectByType<BlockInteraction>();
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
            shots = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "shots") >= 0;
            var run = MultiplayerTest.Mode == "gravehost" ? Host() : MultiplayerTest.Mode == "graveclient" ? Client() : Alone();
            var stack = new Stack<IEnumerator>();
            stack.Push(run);
            while (stack.Count > 0)   // steps of its own, so that a mistake anywhere ends the check instead of leaving the game open
            {
                bool more;
                try { more = stack.Peek().MoveNext(); }
                catch (System.Exception e) { Debug.LogException(e); failed++; break; }
                if (!more) { stack.Pop(); continue; }
                if (stack.Peek().Current is IEnumerator inner) stack.Push(inner);
                else yield return stack.Peek().Current;
            }
            Debug.Log($"[Grave] FINISHED passed={passed} failures={failed}");
            Application.Quit(failed == 0 ? 0 : 1);
        }

        IEnumerator Ready(string name, Difficulty difficulty)
        {
            foreach (var old in SaveSystem.List()) if (old.Name == name) SaveSystem.Delete(old);
            var info = SaveSystem.Create(name, 4242, difficulty);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(2f);
            world = gm.World;
            Quiet();
            gm.SetDevMode(true);
            gm.Player.Teleport(Spot(0, 0));
            yield return new WaitForSeconds(3f);
            Floor();
            yield return new WaitForSeconds(1f);
            gm.Player.Teleport(Spot(0, 0));
            yield return new WaitForSeconds(0.5f);
            gm.SetDevMode(false);
        }

        void Empty()
        {
            gm.Inventory.Clear();
            System.Array.Clear(gm.Local.Equip, 0, gm.Local.Equip.Length);
        }

        IEnumerator Die()
        {
            if (!Net.IsClient && Mathf.Abs(Me.z - (Z + 0.5f)) > 2f && Mathf.Abs(Me.z - (Z + 4.5f)) > 0.5f)
            {
                gm.Player.Teleport(Spot(0, 0));   // every death in the middle of the floor: each waking is three steps further back
                yield return new WaitForSeconds(0.3f);
            }
            gm.Player.Health.Damage(100000);
            yield return new WaitForSeconds(0.5f);
        }

        IEnumerator Up(Vector3 at)
        {
            gm.Respawn();
            gm.Player.Teleport(at);
            yield return new WaitForSeconds(0.4f);
        }

        void Difficult(Difficulty d) => gm.CurrentWorld.Data.difficulty = Difficulties.Pack(d);

        IEnumerator Alone()
        {
            yield return Ready("gravetest-temp" + System.Diagnostics.Process.GetCurrentProcess().Id, Difficulty.Normal);
            var info = gm.CurrentWorld;
            var skills = gm.Local.Skills;

            // ---- skills ----
            Check(skills.Export().All(v => v == 0f) && Enumerable.Range(0, SkillSet.Count).All(i => skills.Level((Skill)i) == 0), "a new player starts at level 0 in every skill");
            skills.SetLevel(Skill.Combat, 10);
            skills.SetLevel(Skill.Mining, 20);
            skills.Add(Skill.Mining, SkillSettings.ToNext(20) * 0.5f);
            Check(skills.Level(Skill.Mining) == 20 && Mathf.Abs(skills.Progress(Skill.Mining) - 0.5f) < 0.01f, "the bar shows half way to the next level (" + skills.Progress(Skill.Mining).ToString("0.00") + ")");

            // ---- dying on Normal ----
            Empty();
            gm.Inventory.Slots[0] = ItemStack.Of(Stone, 10);
            gm.Inventory.Slots[1] = ItemStack.Of(Torch, 40);
            gm.Inventory.Slots[20] = new ItemStack { id = (ushort)ItemId.IronSword, count = 1, wear = 7 };
            gm.Local.Equip[(int)EquipSlot.Head] = ItemStack.Of((ushort)ItemId.PlatinumHelmet, 1);
            gm.SetInventoryOpen(true);
            gm.Local.Held = ItemStack.Of(Planks, 8);   // on the mouse when the blow lands
            var before = skills.Export();
            Vector3 fell = Me;
            yield return Die();
            Check(gm.Dead && !gm.InventoryOpen, "dead, and the inventory shut");
            Check(gm.Inventory.Slots.All(s => s.IsEmpty) && gm.Local.Equip.All(s => s.IsEmpty) && gm.Local.Held.IsEmpty, "nothing is carried any more");
            Check(Graves.All.Count == 1 && Graves.Mine.Count == 1, "one grave");
            var g = Graves.All.FirstOrDefault();
            Check(g != null && Vector3.Distance(g.At, fell) < 1.2f && Mathf.Abs(g.y - Y) < 0.01f, "it stands on the floor where you fell");
            Check(Total(g, Stone) == 5 && Total(g, Torch) == 20 && Total(g, Planks) == 4, $"Normal keeps half: {Total(g, Stone)} stone of 10, {Total(g, Torch)} torches of 40, {Total(g, Planks)} planks of 8");
            var after = skills.Export();
            Check(Mathf.Abs(after[(int)Skill.Mining] - before[(int)Skill.Mining] * 0.67f) < 0.5f && Mathf.Abs(after[(int)Skill.Combat] - before[(int)Skill.Combat] * 0.67f) < 0.5f,
                $"a third of the skill experience is gone (mining {before[(int)Skill.Mining]:0} to {after[(int)Skill.Mining]:0})");
            yield return new WaitForSeconds(1f);
            Check(skills.Export()[(int)Skill.Mining] == after[(int)Skill.Mining] && Graves.All.Count == 1, "lost once, not again for lying there");
            if (shots) yield return Shot("1-death-screen");

            // ---- taking it back ----
            Vector3 stone = g.At;
            yield return Up(stone + new Vector3(0f, 0f, -3f));
            Check(gm.Inventory.Slots.All(s => s.IsEmpty), "woken with empty hands");
            Look(Heart(stone));
            yield return null;
            if (shots) yield return Shot("2-grave");
            Check(!Click(Me + new Vector3(0f, 1.6f, -5f)) && Graves.All.Count == 1, "clicking away from it does nothing");
            Check(Click(Heart(stone)), "right-click on the grave");
            yield return null;
            Check(gm.Inventory.Slots[0].id == Stone && gm.Inventory.Slots[0].count == 5 && gm.Inventory.Slots[1].id == Torch && gm.Inventory.Slots[1].count == 20, "stone and torches back in the slots they were in");
            Check(gm.Inventory.CountOf(Planks) == 4, "and what was on the mouse");
            Check(Graves.All.Count == 0 && Graves.Mine.Count == 0, "the empty grave is gone");

            // ---- no room ----
            Difficult(Difficulty.Easy);
            Empty();
            gm.Inventory.Slots[0] = ItemStack.Of(Stone, 12);
            yield return Die();
            stone = Graves.All[0].At;
            yield return Up(stone + new Vector3(0f, 0f, -3f));
            for (int i = 0; i < Inventory.Size; i++) gm.Inventory.Slots[i] = ItemStack.Of(Dirt, ItemInfo.MaxStackOf(Dirt));
            Click(Heart(stone));
            Check(Graves.All.Count == 1 && Total(Graves.All[0], Stone) == 12, "with no room the things stay in the grave");
            gm.Inventory.Slots[30] = default;
            Click(Heart(stone));
            Check(Graves.All.Count == 0 && gm.Inventory.Slots[30].id == Stone && gm.Inventory.Slots[30].count == 12, "and come back once there is room");

            // ---- Hard, Easy, and nothing to lose ----
            Difficult(Difficulty.Hard);
            Empty();
            gm.Inventory.Slots[0] = ItemStack.Of(Stone, 60);
            yield return Die();
            Check(Graves.All.Count == 1 && Total(Graves.All[0], Stone) == 6, "Hard keeps a tenth: " + (Graves.All.Count > 0 ? Total(Graves.All[0], Stone) : 0) + " of 60");
            yield return Up(Graves.All[0].At + new Vector3(0f, 0f, -3f));
            Click(Heart(Graves.All[0].At));
            float kept = 0f;
            for (int i = 0; i < 4000; i++) kept += GraveSystem.Keep(ItemStack.Of(Stone, 1), 0.1f).count;
            Check(Mathf.Abs(kept / 4000f - 0.1f) < 0.025f, "single things on Hard come back about one time in ten (" + (kept / 4000f).ToString("0.000") + ")");

            Difficult(Difficulty.Easy);
            Empty();
            gm.Inventory.Slots[3] = new ItemStack { id = (ushort)ItemId.IronSword, count = 1, wear = 7 };
            gm.Local.Equip[(int)EquipSlot.Head] = ItemStack.Of((ushort)ItemId.PlatinumHelmet, 1);
            yield return Die();
            yield return Up(Graves.All[0].At + new Vector3(0f, 0f, -3f));
            Click(Heart(Graves.All[0].At));
            Check(gm.Inventory.Slots[3].id == (ushort)ItemId.IronSword && gm.Inventory.Slots[3].wear == 7 && gm.Local.Equip[(int)EquipSlot.Head].id == (ushort)ItemId.PlatinumHelmet,
                "Easy gives everything back: the worn sword in its slot, the helmet on your head");

            Empty();
            yield return Die();
            Check(Graves.All.Count == 0, "nothing carried, no grave");
            yield return Up(Spot(0, 0));

            // ---- saved with the world ----
            Empty();
            gm.Inventory.Slots[0] = ItemStack.Of(Stone, 8);
            yield return Die();
            float mining = gm.Local.Skills.Export()[(int)Skill.Mining];
            stone = Graves.All[0].At;
            gm.SaveNow(false);
            Check(info.Data.graves != null && info.Data.graves.Count == 1 && info.Data.health == PlayerHealth.Max && Vector3.Distance(new Vector3(info.Data.x, info.Data.y, info.Data.z), stone) > 3f,
                "leaving from the death screen saves the grave, and you where you would wake");
            gm.ExitToTitle();
            yield return new WaitForSeconds(1.5f);
            Check(Graves.All.Count == 0 && Graves.Mine.Count == 0, "no graves on the title screen");
            info = SaveSystem.List().First(w => w.Folder == info.Folder);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(3f);
            world = gm.World;
            Quiet();
            Check(Graves.All.Count == 1 && Total(Graves.All[0], Stone) == 8 && Vector3.Distance(Graves.All[0].At, stone) < 0.01f, "the grave is still there after loading");
            Check(!gm.Dead && Mathf.Approximately(gm.Local.Skills.Export()[(int)Skill.Mining], mining), "awake, and nothing more was lost");

            yield return Walls();
            yield return HomeCountdown();

            gm.ExitToTitle();
            yield return null; yield return null;
            SaveSystem.Delete(info);
        }

        /// <summary>Pictures: a grave behind a wall and far off, and the skill bars.</summary>
        IEnumerator Walls()
        {
            if (!shots) yield break;
            var g = Graves.All[0];
            Vector3 at = g.At;
            world.BeginBatch();
            for (int x = -4; x <= 4; x++)
                for (int y = 0; y < 4; y++) world.SetBlock(Mathf.FloorToInt(at.x) + x, Y + y, Mathf.FloorToInt(at.z) - 2, BlockType.Stone);
            world.EndBatch();
            gm.Player.Teleport(at + new Vector3(0f, 0f, -7f));
            yield return new WaitForSeconds(1f);
            Look(Heart(at));
            yield return Shot("3-through-wall");
            gm.Player.Teleport(at + new Vector3(16f, 0f, -6f));
            yield return new WaitForSeconds(1f);
            Look(Me + new Vector3(0f, 1.6f, -10f));
            yield return Shot("4-behind-you");
            gm.SetInventoryOpen(true);
            SkillsPanel.Open = true;
            yield return new WaitForSeconds(0.5f);
            yield return Shot("5-skills");
            SkillsPanel.Open = false;
            gm.SetInventoryOpen(false);
        }

        IEnumerator HomeCountdown()
        {
            var map = MapSystem.Instance;
            gm.Player.Teleport(Spot(20, 0));
            yield return new WaitForSeconds(0.6f);
            map.SetHome();
            Vector3 home = Me;
            gm.Player.Teleport(Spot(-4, 4));
            yield return new WaitForSeconds(0.6f);
            Vector3 away = Me;

            map.GoHome();
            Check(map.GoingHome > 2.9f && Vector3.Distance(Me, away) < 0.3f, "Go home counts down before anything happens");
            yield return new WaitForSeconds(1.4f);
            Check(map.GoingHome > 1f && map.GoingHome < 2f && Vector3.Distance(Me, away) < 0.3f, "still counting after a second and a half");
            if (shots) yield return Shot("6-going-home");
            gm.Player.Teleport(away + new Vector3(0.8f, 0f, 0f));   // a step
            yield return new WaitForSeconds(0.4f);
            Check(map.GoingHome == 0f, "a step stops it");
            yield return new WaitForSeconds(2.5f);
            Check(Vector3.Distance(Me, home) > 10f, "and you are not taken home");

            map.GoHome();
            yield return new WaitForSeconds(3.5f);
            Check(map.GoingHome == 0f && Vector3.Distance(Me, home) < 1f, "standing still for three seconds takes you home");

            gm.Player.Teleport(Spot(-4, 4));
            yield return new WaitForSeconds(0.6f);
            Empty();
            map.GoHome();
            yield return Die();
            Check(map.GoingHome == 0f, "dying stops it");
            yield return Up(Spot(0, 0));
        }

        IEnumerator Shot(string name)
        {
            yield return new WaitForSeconds(0.3f);
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
            yield return new WaitForSeconds(0.5f);
        }

        // ---- two games ------------------------------------------------------------------------------------------------

        static string Flag(string name) => Path.Combine(folder, name);
        static void Mark(string name) => File.WriteAllText(Flag(name), "1");
        static IEnumerator Marked(string name, float wait) { yield return Until(() => File.Exists(Flag(name)), wait); }

        IEnumerator Host()
        {
            foreach (var f in new[] { "host-ready", "given", "died", "took", "away", "died-again", "client-done" }) if (File.Exists(Flag(f))) File.Delete(Flag(f));
            yield return Ready("gravetest-host-temp", Difficulty.Normal);
            var info = gm.CurrentWorld;
            gm.SetDevMode(true);
            gm.Player.Teleport(Spot(-6, 0));
            NetSession.Instance.Host(false);
            yield return Until(() => Net.IsHost, 10f);
            Mark("host-ready");
            yield return Until(() => NetServer.Instance != null && NetServer.Instance.Players.Any(p => p.Welcomed), 120f);
            Check(NetServer.Instance.Players.Any(p => p.Welcomed), "a friend joined");
            var friend = NetServer.Instance.Players.First(p => p.Welcomed);
            yield return new WaitForSeconds(6f);
            friend.DevMode = false;
            friend.Inventory.Clear();
            friend.Inventory.Slots[0] = ItemStack.Of(Stone, 10);
            friend.Inventory.Slots[4] = ItemStack.Of(Torch, 30);
            friend.Equip[(int)EquipSlot.Head] = ItemStack.Of((ushort)ItemId.PlatinumHelmet, 1);
            friend.Skills.SetLevel(Skill.Mining, 20);
            float mining = friend.Skills.Export()[(int)Skill.Mining];
            Mark("given");
            yield return Marked("died", 60f);
            yield return Until(() => Graves.All.Count == 1, 8f);
            var g = Graves.All.FirstOrDefault();
            Check(g != null && g.owner == friend.Id && Total(g, Stone) == 5 && Total(g, Torch) == 15, "the friend's grave holds half, on the host");
            Check(Graves.Mine.Count == 0, "and it is not shown to the host");
            Check(Mathf.Abs(friend.Skills.Export()[(int)Skill.Mining] - mining * 0.67f) < 1f, "the friend lost a third of their skill experience");
            yield return Marked("took", 60f);
            yield return Until(() => Graves.All.Count == 0, 8f);
            Check(Graves.All.Count == 0 && friend.Inventory.Slots[0].count == 5 && friend.Inventory.Slots[4].count == 15, "the friend took it back, on the host");

            // A second death, then the friend leaves and the world is opened again: the grave waits.
            yield return Marked("died-again", 60f);
            yield return Until(() => Graves.All.Count == 1, 8f);
            Check(Graves.All.Count == 1, "a second grave");
            string owner = friend.Id;
            yield return Marked("client-done", 60f);
            yield return new WaitForSeconds(2f);
            gm.SaveNow(false);
            gm.ExitToTitle();
            yield return new WaitForSeconds(1.5f);
            info = SaveSystem.List().First(w => w.Folder == info.Folder);
            var saved = info.Data.players?.Find(p => p.id == owner);
            Check(info.Data.graves != null && info.Data.graves.Count == 1 && info.Data.graves[0].owner == owner && saved != null, "the friend's grave is saved with the world");
            SaveSystem.Delete(info);
        }

        IEnumerator Client()
        {
            yield return Marked("host-ready", 120f);
            for (int i = 0; i < 6 && !gm.InGame; i++)
            {
                NetSession.Instance.Join("127.0.0.1");
                yield return Until(() => gm.InGame || !NetSession.Instance.Busy, 20f);
                if (!gm.InGame) yield return new WaitForSeconds(1f);
            }
            Check(gm.InGame && Net.IsClient, "joined");
            if (!gm.InGame) yield break;
            world = gm.World;
            gm.SetDevMode(true);
            float until = Time.realtimeSinceStartup + 6f;
            while (Time.realtimeSinceStartup < until) { gm.Player.Teleport(Spot(0, 0)); yield return null; }
            gm.SetDevMode(false);
            yield return Marked("given", 40f);
            yield return Until(() => gm.Inventory.Slots[0].count == 10 && gm.Local.Skills.Level(Skill.Mining) == 20, 10f);
            Check(gm.Inventory.Slots[0].count == 10 && gm.Local.Skills.Level(Skill.Mining) == 20, "has things and a skill from the host");
            yield return new WaitForSeconds(1f);

            yield return Die();
            Check(gm.Dead, "dies");
            yield return Until(() => Graves.Mine.Count == 1 && gm.Inventory.Slots.All(s => s.IsEmpty), 8f);
            Check(Graves.Mine.Count == 1 && gm.Inventory.Slots.All(s => s.IsEmpty) && gm.Local.Equip.All(s => s.IsEmpty), "is told of its grave and carries nothing");
            yield return Until(() => gm.Local.Skills.Level(Skill.Mining) < 20, 8f);
            Check(gm.Local.Skills.Level(Skill.Mining) < 20 && gm.Local.Skills.Level(Skill.Mining) >= 14, "sees its skill go down: level " + gm.Local.Skills.Level(Skill.Mining));
            Mark("died");
            if (Graves.Mine.Count != 1) yield break;
            Vector3 stone = Graves.Mine[0].at;
            gm.Respawn();
            float near = Time.realtimeSinceStartup + 2f;
            while (Time.realtimeSinceStartup < near) { gm.Player.Teleport(stone + new Vector3(0f, 0f, -3f)); yield return null; }
            Look(Heart(stone));
            Check(Click(Heart(stone)), "right-clicks the grave");
            yield return Until(() => Graves.Mine.Count == 0 && gm.Inventory.Slots[0].count == 5, 8f);
            Check(Graves.Mine.Count == 0 && gm.Inventory.Slots[0].count == 5 && gm.Inventory.Slots[4].count == 15, "has half back, in the same slots");
            Mark("took");
            yield return new WaitForSeconds(1.5f);

            yield return Die();
            yield return Until(() => Graves.Mine.Count == 1, 8f);
            Check(Graves.Mine.Count == 1, "dies again: a new grave");
            Mark("died-again");
            yield return new WaitForSeconds(1.5f);
            Mark("client-done");
            yield return new WaitForSeconds(1f);
        }
    }
}
