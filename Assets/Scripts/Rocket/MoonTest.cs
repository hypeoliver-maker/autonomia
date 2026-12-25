using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Checks the rocket, the moon and the aliens in the running game: Autonomia.exe -batchmode -nographics -moontest [flight|odd|aliens] -logFile log.txt
    /// With -moonshots FOLDER (in a window) it takes pictures of them instead.
    /// </summary>
    public sealed class MoonTest : MonoBehaviour
    {
        static string Arg(string name) { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, name); return i < 0 ? null : i + 1 < a.Length && !a[i + 1].StartsWith("-") ? a[i + 1] : ""; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install() { if (Arg("-moontest") != null || Arg("-moonshots") != null) new GameObject("Moon test").AddComponent<MoonTest>(); }

        int failed;
        GameManager gm;
        VoxelWorld world;
        string worldName;
        Vector3Int pad;
        void Check(bool ok, string what) { if (!ok) failed++; Debug.Log("[Moon] " + (ok ? "PASS " : "FAIL ") + what); }
        BlockType At(Vector3Int c) => world.GetBlock(c.x, c.y, c.z);
        Vector3 Me => gm.Player.transform.position;
        static Vector3 Mid(Vector3Int c) => c + new Vector3(0.5f, 0.02f, 0.5f);

        IEnumerator Start()
        {
            yield return null; yield return null;
            gm = GameManager.Instance;
            string part = Arg("-moontest") ?? "shots";
            worldName = "moon-temp-" + part + "-" + System.Diagnostics.Process.GetCurrentProcess().Id;
            var info = SaveSystem.Create(worldName, 12345);
            gm.OpenWorld(info);
            world = gm.World;
            yield return new WaitForSeconds(1f);
            gm.SetDevMode(false);
            foreach (var s in FindObjectsByType<GoblinSpawner>(FindObjectsSortMode.None)) s.enabled = part == "aliens";
            gm.GetComponent<MoonDanger>().enabled = false;   // air, meteors and guards: DeepDark/DeepDarkTest.cs
            FindAnyObjectByType<WeatherSystem>().Set(WeatherSystem.Kind.Clear);
            yield return MakePad();
            if (part == "shots") yield return Shots();
            else
            {
                Time.timeScale = 2f;
                if (part == "flight" || part == "") yield return Flight();
                if (part == "odd" || part == "") yield return Odd();
                if (part == "aliens" || part == "") yield return Aliens();
                if (part == "fuzz") yield return Fuzz();
            }
            Time.timeScale = 1f;
            gm.ExitToTitle();
            foreach (var w in SaveSystem.List()) if (w.Data.name == worldName) SaveSystem.Delete(w);
            Debug.Log("[Moon] FINISHED failures=" + failed);
            Application.Quit(failed == 0 ? 0 : 1);
        }

        /// <summary>A flat place near the start, with a platform and a rocket put down the way a player does it.</summary>
        IEnumerator MakePad()
        {
            var s = world.SpawnPoint();
            pad = new Vector3Int(Mathf.FloorToInt(s.x) + 6, 0, Mathf.FloorToInt(s.z) + 6);
            pad.y = world.Generator.Height(pad.x, pad.z) + 2;
            for (int x = -3; x <= 3; x++) for (int z = -3; z <= 3; z++) for (int y = 0; y < 60; y++) if (pad.y + y < Chunk.H) world.SetBlock(pad.x + x, pad.y + y, pad.z + z, BlockType.Air);
            for (int x = -3; x <= 3; x++) for (int z = -3; z <= 3; z++) world.SetBlock(pad.x + x, pad.y - 1, pad.z + z, BlockType.Dirt);
            var hands = gm.Player.GetComponent<BlockInteraction>();
            gm.Player.Teleport(new Vector3(pad.x - 2.5f, pad.y + 0.01f, pad.z - 2.5f));
            gm.Inventory.Slots[0] = ItemStack.Of(BlockType.Rocket);
            gm.Inventory.Slots[1] = ItemStack.Of(BlockType.RocketPad, 9);
            gm.Inventory.Selected = 0;
            hands.TestPlace(pad + Vector3Int.down, pad);
            Check(At(pad) == BlockType.Air && !gm.Inventory.Slots[0].IsEmpty, "a rocket needs its platform");
            gm.Inventory.Selected = 1;
            for (int x = -1; x <= 1; x++) for (int z = -1; z <= 1; z++) { var c = new Vector3Int(pad.x + x, pad.y - 1, pad.z + z); world.SetBlock(c.x, c.y, c.z, BlockType.Air); hands.TestPlace(c + Vector3Int.down, c); }
            Check(Rockets.OnPlatform(world, pad) && gm.Inventory.Slots[1].IsEmpty, "nine platform blocks make a platform");
            gm.Inventory.Selected = 0;
            hands.TestPlace(pad + Vector3Int.down, pad);
            Check(Standing(pad) && gm.Inventory.Slots[0].IsEmpty, "the rocket stands on it");
            yield return new WaitForSeconds(0.5f);
        }

        bool Standing(Vector3Int c)
        {
            for (int y = 0; y < Rockets.Tall; y++) if (At(c + Vector3Int.up * y) != (y == 0 ? BlockType.Rocket : BlockType.RocketHull)) return false;
            return !Rockets.IsRocket(At(c + Vector3Int.up * Rockets.Tall));
        }

        Vector3Int? Find(bool moon)
        {
            foreach (var c in world.EditedCells(BlockType.Rocket)) if (Moon.Contains(c.x, c.z) == moon) return c;
            return null;
        }

        IEnumerator Wait(System.Func<bool> until, float most) { float end = Time.time + most; while (!until() && Time.time < end) yield return null; }

        IEnumerator Fly(Vector3Int from)
        {
            RocketRide.Instance.Board(world, from + Vector3Int.up * 2);
            Check(RocketRide.Riding && !RocketRide.Flying, "a click on the hull gets you in");
            yield return new WaitForSeconds(0.3f);
            RocketRide.TestLaunch = true;
            yield return Wait(() => RocketRide.Flying, 40f);   // the countdown runs slowly on a busy computer
            Check(RocketRide.Flying, "it takes off" + (RocketRide.Flying ? "" : $" (seated {RocketRide.Riding}, dead {gm.Dead}, health {gm.Player.Health.Current}, paused {gm.Paused}, launch waiting {RocketRide.TestLaunch}, says {Rockets.CannotLaunch(world, from)}, near: {string.Join(", ", WildAnimal.All.Where(a => (a.transform.position - Me).magnitude < 12f).Select(a => a.name))} {string.Join(", ", Goblin.All.Select(g => g.Kind))})"));
        }

        IEnumerator Land() { yield return Wait(() => !RocketRide.Flying, 60f); yield return new WaitForSeconds(0.3f); }
        IEnumerator GetOut() { RocketRide.TestLeave = true; yield return Wait(() => !RocketRide.Riding, 3f); yield return new WaitForSeconds(0.7f); }

        IEnumerator Flight()
        {
            float high = 0f; int health = gm.Player.Health.Current;
            yield return Fly(pad);
            Check(At(pad) == BlockType.Air && Find(false) == null && Find(true) is Vector3Int, "the rocket has left the platform and waits at the landing place");
            gm.Player.Health.Damage(6); Check(gm.Player.Health.Current == health, "nothing hurts you in the air");
            yield return Wait(() => { if (!Moon.Contains(Me)) high = Mathf.Max(high, Me.y); return !RocketRide.Flying; }, 60f);
            yield return new WaitForSeconds(0.3f);
            Check(high > pad.y + 450f, $"it flew really high ({high - pad.y:0} blocks)");
            Check(Moon.Contains(Me) && RocketRide.Riding && Look.MoonSky, "it lands on the moon, with the moon's sky");
            var there = Find(true) ?? default;
            Check(Standing(there) && Vector3.Distance(Me, Mid(there)) < 0.2f, "you sit in the rocket where it stands");
            yield return GetOut();
            Check(!RocketRide.Riding && gm.Player.Health.Current == health && Me.y > there.y - 5f && Me.y < there.y + 5f, "out, unhurt, next to it");

            // Jumping: about seven blocks high, and landing does not hurt.
            float ground = Me.y, top = ground;
            PlayerController.TestHeld = new System.Collections.Generic.HashSet<KeyCode> { KeyCode.Space };
            yield return new WaitForSeconds(0.2f);
            PlayerController.TestHeld.Clear();
            yield return Wait(() => { top = Mathf.Max(top, Me.y); return Me.y <= ground + 0.01f && top > ground + 1f; }, 12f);
            Check(top - ground > 5.5f && top - ground < 9f, $"a jump goes {top - ground:0.0} blocks up");
            yield return new WaitForSeconds(0.3f);
            Check(gm.Player.Health.Current == health, "and the landing does not hurt");
            PlayerController.TestHeld = null;

            // Dig, build, save there, come back.
            int bx = Mathf.FloorToInt(Me.x) + 3, bz = Mathf.FloorToInt(Me.z) + 3, by = world.Generator.Height(bx, bz);
            Check(world.GetBlock(bx, by, bz) == BlockType.MoonDust && world.GetBlock(bx, by - 6, bz) == BlockType.MoonRock, "dust on top, rock below");
            var drops = new System.Collections.Generic.List<ItemStack>();
            Mining.Drops(BlockType.MoonDust, bx, by, bz, drops);
            Check(drops.Count == 1 && drops[0].id == (ushort)BlockType.MoonDust && Mining.BreakTime(BlockType.MoonRock, 0, out _, out _) | true, "moon dust can be dug and taken home");
            world.SetBlock(bx, by, bz, BlockType.Air); world.SetBlock(bx, by + 1, bz, BlockType.Planks);
            var stood = Me;
            yield return Reopen();
            Check(Vector3.Distance(Me, stood) < 0.6f && Look.MoonSky, "a world saved on the moon opens on the moon");
            Check(world.GetBlock(bx, by, bz) == BlockType.Air && world.GetBlock(bx, by + 1, bz) == BlockType.Planks && Standing(there), "digging, building and the rocket are saved");
            Check(!world.EditedCells(BlockType.Rocket).Any(c => !Moon.Contains(c.x, c.z)), "still one rocket");

            // Home, to the same platform, also after the reload.
            yield return Fly(there);
            yield return Land();
            Check(Standing(pad) && Vector3.Distance(Me, Mid(pad)) < 0.2f && !Look.MoonSky, "it flies home to its own platform");
            Check(At(there) == BlockType.Air, "and is gone from the moon");
            yield return GetOut();
            Check(gm.Player.Health.Current == health && !Moon.Contains(Me), "home and unhurt");
        }

        IEnumerator Reopen()
        {
            Time.timeScale = 1f;
            gm.ExitToTitle();
            yield return null; yield return null;
            var w = SaveSystem.List().First(i => i.Data.name == worldName);
            gm.OpenWorld(w);
            world = gm.World;
            foreach (var s in FindObjectsByType<GoblinSpawner>(FindObjectsSortMode.None)) s.enabled = false;
            Time.timeScale = 2f;
            yield return new WaitForSeconds(2f);
        }

        IEnumerator Odd()
        {
            // The platform breaks while you sit in it: no launch. The rocket breaks: you stand beside it, one rocket on the ground.
            RocketRide.Instance.Board(world, pad);
            world.SetBlock(pad.x + 1, pad.y - 1, pad.z, BlockType.Air);
            RocketRide.TestLaunch = true;
            yield return new WaitForSeconds(5f);
            Check(RocketRide.Riding && !RocketRide.Flying && Standing(pad), "no launch from a broken platform");
            int dropped = Rocketstacks();
            world.SetBlock(pad.x, pad.y + 3, pad.z, BlockType.Air);
            yield return new WaitForSeconds(0.2f);
            Check(!RocketRide.Riding && !Rockets.IsRocket(At(pad)) && !Rockets.IsRocket(At(pad + Vector3Int.up * 4)), "a broken rocket comes down whole and puts you out");
            Check(Rocketstacks() - dropped == 1, $"and gives back one rocket ({Rocketstacks() - dropped})");
            world.SetBlock(pad.x + 1, pad.y - 1, pad.z, BlockType.RocketPad);
            Rockets.Put(world, pad);

            // Something built over it.
            world.SetBlock(pad.x, pad.y + 20, pad.z, BlockType.Stone);
            Check(Rockets.CannotLaunch(world, pad) != null, "no launch through a roof");
            world.SetBlock(pad.x, pad.y + 20, pad.z, BlockType.Air);

            // Quitting while you sit in it: beside it, not inside it.
            RocketRide.Instance.Board(world, pad);
            yield return Reopen();
            Check(!Rockets.IsRocket(At(Vector3Int.FloorToInt(Me + Vector3.up * 0.1f))) && Vector3.Distance(Me, Mid(pad)) < 7f && Standing(pad), "quit while sitting in it: the world opens beside the rocket");

            // Quitting in the middle of the launch.
            yield return Fly(pad);
            yield return Wait(() => Me.y > pad.y + 9f, 30f);
            Check(Me.y > pad.y + 8f, "in the air...");
            yield return Reopen();
            var there = Find(true) ?? default;
            Check(!RocketRide.Riding && Moon.Contains(Me) && Vector3.Distance(Me, Mid(there)) < 7f && !gm.Dead && gm.Player.Health.Current == PlayerHealth.Max, "...quit: the world opens beside the rocket, alive");
            Check(Standing(there) && world.EditedCells(BlockType.Rocket).Count == 1, "with exactly one rocket");

            // Dying on the moon: home, the rocket stays there.
            gm.Player.Health.Damage(100);
            yield return new WaitForSeconds(0.5f);
            Check(gm.Dead, "dead on the moon");
            gm.Respawn();
            yield return new WaitForSeconds(1f);
            Check(!gm.Dead && !Moon.Contains(Me) && !Look.MoonSky && Standing(there), "you wake up on Earth and the rocket stays on the moon");

            // Dying while sitting in it.
            gm.Player.Teleport(Mid(there) + Vector3.back * 2f + Vector3.up);
            yield return new WaitForSeconds(1.5f);
            RocketRide.Instance.Board(world, there);
            Check(RocketRide.Riding, "back in the rocket");
            gm.Player.Health.Damage(100);
            yield return new WaitForSeconds(0.5f);
            Check(gm.Dead && !RocketRide.Riding, "dying in the seat ends the ride");
            gm.Respawn();
            yield return new WaitForSeconds(0.5f);

            // Quitting on the way home, with no platform left: it lands on open ground near the start.
            for (int x = -1; x <= 1; x++) for (int z = -1; z <= 1; z++) world.SetBlock(pad.x + x, pad.y - 1, pad.z + z, BlockType.Dirt);
            gm.Player.Teleport(Mid(there) + Vector3.back * 2f + Vector3.up);
            yield return new WaitForSeconds(1.5f);
            yield return Fly(there);
            yield return new WaitForSeconds(1f);
            yield return Reopen();
            var back = Find(false) ?? default;
            Check(Standing(back) && !Moon.Contains(Me) && Vector3.Distance(Me, Mid(back)) < 7f && !gm.Dead, "without a platform it lands on open ground near the start");
            Check(world.Generator.WaterTop(back.x, back.z) < 0 && Vector3.Distance(back, world.SpawnPoint()) < 160f, "dry, and not far away");
            RocketRide.Instance.Board(world, back);
            RocketRide.TestLaunch = true;
            yield return new WaitForSeconds(5f);
            Check(!RocketRide.Flying && Standing(back), "from there it needs a platform again");
            yield return GetOut();

            // Dev mode, teleporting away while seated.
            RocketRide.Instance.Board(world, back);
            gm.Player.Teleport(world.SpawnPoint());
            yield return null;
            Check(!RocketRide.Riding, "teleporting away takes you out of the rocket");

            // Walking: nobody gets into the moon's corner of the map, or off the moon.
            gm.SetDevMode(true);
            gm.Player.Teleport(new Vector3(8629.9f, 600f, 9000f));
            PlayerController.TestHeld = new System.Collections.Generic.HashSet<KeyCode> { KeyCode.W, KeyCode.LeftShift };
            gm.Player.Yaw = 90f;
            yield return new WaitForSeconds(4f);
            Check(!Moon.Contains(Me) && Me.x < 8640f, $"you cannot walk to the moon ({Me.x:0})");
            gm.Player.Teleport(new Vector3(Moon.WalkMax - 5f, 200f, Moon.Middle));
            yield return new WaitForSeconds(3f);
            Check(Me.x <= Moon.WalkMax && Moon.Contains(Me), "or off its edge");
            PlayerController.TestHeld = null;
        }

        int Rocketstacks() { int n = 0; var near = new System.Collections.Generic.List<(int id, ItemStack stack, Vector3 pos)>(); DroppedItems.Near(Mid(pad), 48f, near); foreach (var d in near) if (d.stack.id == (ushort)BlockType.Rocket) n += d.stack.count; return n; }

        /// <summary>Anything in any order (another order every run; -seed N repeats one): there is always exactly one rocket and you are never stuck.</summary>
        IEnumerator Fuzz()
        {
            int seed = int.TryParse(Arg("-seed"), out int given) ? given : System.Environment.TickCount;
            var rng = new System.Random(seed);
            Debug.Log("[Moon] seed " + seed);
            var counts = new int[10]; int trips = 0, lost = 0, stuck = 0, dead = 0;
            float end = Time.realtimeSinceStartup + 75f;
            string trail = "";
            while (Time.realtimeSinceStartup < end)
            {
                int what = rng.Next(10); counts[what]++; trail += what;
                var rocket = Find(true) ?? Find(false);
                switch (what)
                {
                    case 0: case 1:                     // fly, all the way or not
                        if (rocket == null || RocketRide.Riding) break;
                        gm.Player.Teleport(Rockets.Beside(world, rocket.Value));
                        yield return new WaitForSeconds(0.6f);
                        RocketRide.Instance.Board(world, rocket.Value + Vector3Int.up * rng.Next(5));
                        RocketRide.TestLaunch = true;
                        yield return new WaitForSeconds(what == 0 ? 34f : (float)rng.NextDouble() * 24f);
                        RocketRide.TestLaunch = false;
                        if (!RocketRide.Flying) trips++;
                        break;
                    case 2: if (RocketRide.Riding && !RocketRide.Flying) yield return GetOut(); break;
                    case 3: yield return Reopen(); break;
                    case 4:                             // die
                        gm.Player.Health.Damage(1000);
                        yield return new WaitForSeconds(0.3f);
                        if (gm.Dead) { dead++; gm.Respawn(); yield return new WaitForSeconds(0.5f); }
                        break;
                    case 5:                             // break any piece of it
                        if (rocket != null) { var c = rocket.Value + Vector3Int.up * rng.Next(5); world.SetBlock(c.x, c.y, c.z, BlockType.Air); }
                        break;
                    case 6:                             // break a platform block, or mend the platform
                        bool whole = Rockets.OnPlatform(world, pad);
                        if (whole) world.SetBlock(pad.x + rng.Next(-1, 2), pad.y - 1, pad.z + rng.Next(-1, 2), BlockType.Dirt);
                        else for (int x = -1; x <= 1; x++) for (int z = -1; z <= 1; z++) world.SetBlock(pad.x + x, pad.y - 1, pad.z + z, BlockType.RocketPad);
                        break;
                    case 7: gm.Player.Teleport(world.SpawnPoint()); break;
                    case 8:                             // a roof over it, or away with it
                        if (rocket == null) break;
                        var r = rocket.Value + Vector3Int.up * 12;
                        world.SetBlock(r.x, r.y, r.z, world.GetBlock(r.x, r.y, r.z) == BlockType.Air ? BlockType.Stone : BlockType.Air);
                        break;
                    case 9: gm.SetDevMode(rng.Next(2) == 0); break;
                }
                yield return new WaitForSeconds(0.4f);
                int standing = world.EditedCells(BlockType.Rocket).Count, hulls = world.EditedCells(BlockType.RocketHull).Count;
                if (standing > 1 || hulls != standing * 4) { lost++; Debug.Log($"[Moon] wrong: {standing} rockets with {hulls} hulls after {trail}"); }
                if (standing == 0)                      // it came down: put it up again somewhere allowed, from nothing (drops may lie in unloaded land)
                {
                    if (rng.Next(2) == 0) { var m = Rockets.FindLanding(world, true, rng); if (m != null) Rockets.Put(world, m.Value); }
                    else { for (int x = -1; x <= 1; x++) for (int z = -1; z <= 1; z++) world.SetBlock(pad.x + x, pad.y - 1, pad.z + z, BlockType.RocketPad); if (Rockets.CannotStand(world, pad) == null) Rockets.Put(world, pad); }
                }
                if (!RocketRide.Riding && !gm.Dead)
                {
                    var f = Vector3Int.FloorToInt(Me + Vector3.up * 0.1f);
                    if (Rockets.IsRocket(At(f)) || BlockInfo.IsSolid(At(f + Vector3Int.up)) || Me.y < 1f) { stuck++; Debug.Log($"[Moon] stuck in {At(f)} at {Me} after {trail}"); gm.Player.Teleport(world.SpawnPoint()); }
                }
            }
            Check(lost == 0, $"always one whole rocket ({trail.Length} things done, {trips} flights, {dead} deaths, {counts[3]} times closed and opened)");
            Check(stuck == 0, "never stuck in anything");
        }

        IEnumerator Aliens()
        {
            var spawner = FindAnyObjectByType<GoblinSpawner>();
            var foot = Rockets.FindLanding(world, true, new System.Random(5)).Value;
            gm.Player.Teleport(Rockets.Beside(world, foot) + Vector3.up * 0.5f);
            yield return new WaitForSeconds(3f);
            int kinds = 0, wrong = 0, seen = 0, most = 0; float closest = 999f;
            var met = new System.Collections.Generic.HashSet<Goblin>();
            for (int round = 0; round < 8; round++)
            {
                spawner.AlienWait = 0.1f;
                yield return new WaitForSeconds(8f);
                foreach (var g in Goblin.All)
                {
                    if (g.SiteGuard || !Moon.Contains(g.transform.position)) { continue; }
                    if (met.Add(g)) { seen++; kinds |= 1 << (int)g.Kind; if (!g.Alien || g.Kind == GoblinKind.Bomber || g.Kind == GoblinKind.Elite) wrong++; }
                }
                most = Mathf.Max(most, Goblin.All.Count(g => g.Alien));
                if (round % 2 == 1) { foreach (var g in Goblin.All.ToArray()) if (g.Alien) Destroy(g.gameObject); }   // make room for others
                gm.Player.Health.SetCurrent(PlayerHealth.Max);
            }
            Check(seen > 0 && wrong == 0, $"aliens come over the hills ({seen} seen)");
            Check(kinds == 3, $"(kinds {kinds}) with energy swords and with lasers");
            Check(most <= 8, $"never too many at once ({most})");
            foreach (var g in Goblin.All.ToArray()) Destroy(g.gameObject);
            spawner.enabled = false;
            yield return null;
            // One of each, close by: do they come and hurt you?
            foreach (var kind in new[] { GoblinKind.Crossbowman, GoblinKind.Warrior })
            {
                gm.Player.Health.SetCurrent(PlayerHealth.Max);
                GoblinPath.Ground(world, Me + new Vector3(9f, 0f, 0f), 8, out var c);
                var g = Goblin.Spawn(kind, GoblinPath.Feet(c));
                int least = PlayerHealth.Max; bool laser = false;
                yield return Wait(() =>
                {
                    least = Mathf.Min(least, gm.Player.Health.Current); laser |= Bolt.All.Any(b => b != null && b.name == "Laser");
                    if (g != null) closest = Mathf.Min(closest, Vector3.Distance(g.transform.position, Me));
                    return least < PlayerHealth.Max;
                }, 40f);
                Check(least < PlayerHealth.Max && (kind == GoblinKind.Warrior || laser), kind == GoblinKind.Warrior ? "the energy sword hurts" : "the laser hits");
                if (g != null) { g.Hurt(1000, Vector3.zero); yield return new WaitForSeconds(0.5f); Check(g == null || g.Health <= 0, "and an alien can be killed"); }
                gm.Player.Health.SetCurrent(PlayerHealth.Max);
            }
            // None on Earth.
            var e = Goblin.Spawn(GoblinKind.Warrior, world.SpawnPoint());
            Check(!e.Alien, "goblins on Earth are still goblins");
            Destroy(e.gameObject);
        }

        // ---- pictures -------------------------------------------------------------------------------------------

        IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(Arg("-moonshots"), name + ".png"));
            yield return null; yield return null;
        }

        void Aim(float yaw, float pitch) { gm.Player.Yaw = yaw; typeof(PlayerController).GetField("pitch", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(gm.Player, pitch); }

        IEnumerator Shots()
        {
            Directory.CreateDirectory(Arg("-moonshots"));
            GameSettings.ShowDebug = false;
            FindAnyObjectByType<DayNightCycle>().timeOfDay = 0.40f;
            gm.Player.Teleport(new Vector3(pad.x - 4.5f, pad.y + 1f, pad.z - 6.5f));
            Aim(32f, -6f);
            yield return new WaitForSeconds(3f);
            yield return Shot("1-rocket");
            RocketRide.Instance.Board(world, pad);
            Aim(20f, 12f);
            yield return new WaitForSeconds(0.5f);
            yield return Shot("2-seated");
            RocketRide.TestLaunch = true;
            yield return Wait(() => RocketRide.Flying, 10f);
            yield return new WaitForSeconds(2.2f); yield return Shot("3-liftoff");
            yield return new WaitForSeconds(3f); Aim(20f, 30f); yield return null; yield return Shot("4-high");
            yield return Wait(() => Moon.Contains(Me), 20f);
            yield return Wait(() => Me.y < 220f, 25f); yield return Shot("5-moon-down");
            yield return Wait(() => !RocketRide.Flying, 20f);
            Aim(-60f, 8f); yield return new WaitForSeconds(3f); yield return Shot("6-landed");
            yield return GetOut();
            var there = Find(true).Value;
            foreach (int yaw in new[] { 0, 90, 180, 270 }) { Aim(yaw, -4f); yield return new WaitForSeconds(0.5f); yield return Shot("7-moon-" + yaw); }
            gm.Player.Frozen = false;
            foreach (int k in new[] { 0, 1 })
            {
                Vector3 at = Me + Quaternion.Euler(0, 270f + (k == 0 ? -14f : 14f), 0) * Vector3.forward * 4f;
                GoblinPath.Ground(world, at, 6, out var c);
                var g = Goblin.Spawn(k == 0 ? GoblinKind.Warrior : GoblinKind.Crossbowman, GoblinPath.Feet(c));
                g.transform.rotation = Quaternion.LookRotation(new Vector3(Me.x - at.x, 0, Me.z - at.z)); g.enabled = false;
            }
            Bolt.Fire(Me + Vector3.up * 1.6f + Quaternion.Euler(0, 270f, 0) * Vector3.forward * 3f, Quaternion.Euler(0, 200f, 0) * Vector3.forward * 0.01f, 10);
            Aim(270f, 4f);
            yield return new WaitForSeconds(0.4f);
            yield return Shot("8-aliens");
            var show = new[] { ItemStack.Of(BlockType.Rocket), ItemStack.Of(BlockType.RocketPad, 9), ItemStack.Of(BlockType.MoonDust, 5), ItemStack.Of(BlockType.MoonRock, 5), ItemStack.Of(ItemId.Chainsaw, 1), ItemStack.Of(ItemId.Motor, 1) };
            for (int i = 0; i < show.Length; i++) gm.Inventory.Slots[i] = show[i];
            gm.SetInventoryOpen(true); yield return new WaitForSeconds(1f); yield return Shot("10-icons"); gm.SetInventoryOpen(false);
            GameSettings.FancyLook = false; yield return new WaitForSeconds(1f); yield return Shot("9-plain"); GameSettings.FancyLook = true;
        }
    }
}
