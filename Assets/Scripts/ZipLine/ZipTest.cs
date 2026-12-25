using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// "-ziptest FOLDER": the zip line in the running game: stringing it, down a staircase mine and back up, letting go, braking, going on
    /// round a corner, saving, breaking an anchor. Watches that your eyes are never inside rock. "-ziptest FOLDER -zippart shots" takes
    /// pictures as well (a graphics card, not a window). "-mptest ziphost -ziprun FOLDER" and "-mptest zipclient -ziprun FOLDER": a
    /// friend strings one and rides it.
    /// </summary>
    public sealed class ZipTest : MonoBehaviour
    {
        static string folder;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var args = System.Environment.GetCommandLineArgs();
            bool net = MultiplayerTest.Mode == "ziphost" || MultiplayerTest.Mode == "zipclient";
            int at = System.Array.IndexOf(args, net ? "-ziprun" : "-ziptest");
            if (at < 0 || at + 1 >= args.Length) return;
            folder = args[at + 1];
            Directory.CreateDirectory(folder);
            new GameObject("Zip test").AddComponent<ZipTest>();
        }

        GameManager gm;
        VoxelWorld world;
        BlockInteraction hands;
        int passed, failed;
        bool shots;

        // the mine: a room at the top, a staircase down 'Deep' steps (3 blocks of air over each), a room at the bottom
        const int X = 4000, Z = 4000, Deep = 40;
        static int Y => Mathf.Min(Chunk.H - 8, 140);
        static readonly Vector3Int TopAnchor = new Vector3Int(X + 3, Y, Z), LowAnchor = new Vector3Int(X + 3 + Deep, Y - Deep, Z);
        static readonly Vector3Int FarAnchor = new Vector3Int(X + 3 + Deep + 3, Y - Deep, Z + 14);

        void Check(bool ok, string label)
        {
            if (ok) passed++; else failed++;
            Debug.Log("[Zip] " + (ok ? "PASS " : "FAIL ") + label);
        }

        static IEnumerator Until(System.Func<bool> done, float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < end) yield return null;
        }

        Vector3 Me => gm.Player.transform.position;
        static Vector3 Floor(Vector3Int c) => c + new Vector3(0.5f, 0.02f, 0.5f);

        void Box(int x0, int y0, int z0, int x1, int y1, int z1, BlockType t)
        {
            for (int x = x0; x <= x1; x++) for (int y = y0; y <= y1; y++) for (int z = z0; z <= z1; z++) world.SetBlock(x, y, z, t);
        }

        void Mine()
        {
            world.BeginBatch();
            Box(X - 2, Y - Deep - 3, Z - 3, X + Deep + 10, Y + 5, Z + 18, BlockType.Stone);
            Box(X, Y, Z - 1, X + 3, Y + 2, Z + 1, BlockType.Air);                                          // the room at the top
            for (int i = 1; i <= Deep; i++) Box(X + 3 + i, Y - i, Z, X + 3 + i, Y - i + 2, Z, BlockType.Air);   // the stairs, one wide
            Box(X + Deep + 2, Y - Deep, Z - 1, X + Deep + 7, Y - Deep + 2, Z + 1, BlockType.Air);              // the room at the bottom
            Box(X + Deep + 2, Y - Deep, Z, X + Deep + 7, Y - Deep + 2, Z + 15, BlockType.Air);                 // a gallery off to the side
            world.EndBatch();
        }

        /// <summary>Right click with what is in your hand on the floor under 'at', as a friend's click reaches the host.</summary>
        IEnumerator Place(Vector3Int at, Vector3 standing)
        {
            gm.Player.Teleport(standing);
            yield return new WaitForSeconds(0.3f);   // the game has to see you there first
            if (Net.IsClient) NetClient.SendAct(ActKind.UseOrPlace, at + Vector3Int.down, at, false);
            else hands.RunRemote(gm.Local, ActKind.UseOrPlace, at + Vector3Int.down, at, false);
            yield return null;
        }

        void Look(Vector3 lookAt)
        {
            var d = lookAt - (Me + Vector3.up * 1.62f);
            gm.Player.Yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            gm.Player.Pitch = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
        }

        bool Grab(Vector3Int anchor, Vector3 standing, Vector3 lookAt)
        {
            gm.Player.Teleport(standing);
            Look(lookAt);
            gm.Inventory.Selected = 1;
            var eye = Me + Vector3.up * 1.62f;
            return ZipRide.Instance.TryGrab(world, eye, (anchor + new Vector3(0.5f, 0.8f, 0.5f) - eye).normalized, true, anchor, 2f) && ZipRide.Riding;
        }

        // what a ride was like
        float top, seconds, early;
        int inRock, frames;

        IEnumerator Watch(float limit, System.Action<float> meanwhile = null)
        {
            top = seconds = early = 0f; inRock = frames = 0;
            var cam = gm.Player.CameraPivot;
            float give = Time.realtimeSinceStartup + limit * 3f;
            while (ZipRide.Riding && seconds < limit && Time.realtimeSinceStartup < give)
            {
                yield return null;
                seconds += Time.deltaTime;
                top = Mathf.Max(top, ZipRide.Speed);
                if (early == 0f && seconds >= 0.3f) early = ZipRide.Speed;
                frames++;
                if (ZipLines.SolidAt(world, cam.position)) inRock++;
                meanwhile?.Invoke(seconds);
            }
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
            var run = MultiplayerTest.Mode == "ziphost" ? Host() : MultiplayerTest.Mode == "zipclient" ? Client() : Alone();
            while (true)
            {
                bool more;
                try { more = run.MoveNext(); }
                catch (System.Exception e) { Debug.LogException(e); failed++; break; }
                if (!more) break;
                yield return run.Current;
            }
            Debug.Log($"[Zip] FINISHED passed={passed} failures={failed}");
            Application.Quit(failed == 0 ? 0 : 1);
        }

        void Quiet()
        {
            foreach (var c in new MonoBehaviour[] { gm.GetComponent<GoblinSpawner>(), gm.GetComponent<WildlifeDirector>(), gm.GetComponent<WildlifeSpawner>(), gm.GetComponent<NatureManager>(), gm.GetComponent<AnimalSpawner>(), gm.GetComponent<GolemSpawner>(), gm.GetComponent<LavaFrogs>(), gm.GetComponent<Blindhorns>() })
                if (c != null) c.enabled = false;
        }

        IEnumerator Ready(string name)
        {
            foreach (var old in SaveSystem.List()) if (old.Name == name) SaveSystem.Delete(old);
            var info = SaveSystem.Create(name, 4242);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(2f);
            world = gm.World;
            Quiet();
            gm.SetDevMode(true);
            gm.Player.Teleport(Floor(TopAnchor) + Vector3.up * 20f);
            yield return new WaitForSeconds(3f);
            Mine();
            if (shots)
            {
                world.BeginBatch();
                for (int i = 4; i < Deep; i += 6) world.SetBlock(X + 3 + i, Y - i, Z, BlockType.Torch);
                world.SetBlock(X, Y, Z - 1, BlockType.Torch); world.SetBlock(X + 1, Y, Z + 1, BlockType.Torch);
                world.SetBlock(X + Deep + 7, Y - Deep, Z - 1, BlockType.Torch); world.SetBlock(X + Deep + 2, Y - Deep, Z + 1, BlockType.Torch);
                world.EndBatch();
            }
            yield return new WaitForSeconds(2f);
        }

        IEnumerator Alone()
        {
            yield return Ready("ziptest-temp" + System.Diagnostics.Process.GetCurrentProcess().Id);
            var info = gm.CurrentWorld;
            if (shots) yield return Factory();
            gm.SetDevMode(false);
            yield return Stringing();
            yield return Riding();
            yield return Keeping(info);
            gm.ExitToTitle();
            yield return null; yield return null;
            Check(!ZipRide.Riding, "nobody is left hanging after leaving");
            SaveSystem.Delete(info);
        }

        /// <summary>A little hall of the factory and laboratory pieces, up in the daylight, for a picture.</summary>
        IEnumerator Factory()
        {
            // on the open surface, some way from the mine
            int z = Z + 120, y = 0;
            gm.Player.Teleport(new Vector3(X + 6.5f, Chunk.H - 4f, z - 5.5f));
            yield return new WaitForSeconds(4f);
            for (int x = -6; x <= 18; x += 2)
                for (int dz = -14; dz <= 6; dz += 2)
                    for (int up = Chunk.H - 1; up > y; up--)
                        if (BlockInfo.IsSolid(world.GetBlock(X + x, up, z + dz))) { y = up; break; }
            y = Mathf.Min(y + 1, Chunk.H - 12);
            gm.Player.Teleport(new Vector3(X + 6.5f, y + 1.02f, z - 5.5f));
            yield return new WaitForSeconds(1f);
            var sky = FindAnyObjectByType<DayNightCycle>();
            sky.timeOfDay = 0.45f; sky.paused = true;
            void Put(int id, int x, int up, int dz, int rot = 0, int flag = 0) => world.SetHome(new Vector3Int(X + x, y + up, z + dz), HomeBlocks.State(id, rot, flag));
            world.BeginBatch();
            for (int x = 0; x <= 13; x++)
                for (int dz = -9; dz <= 3; dz++) Put(dz < -5 ? HomeBlocks.Concrete : x < 7 ? HomeBlocks.HazardFloor : HomeBlocks.LabTile, x, 0, dz);
            for (int x = 0; x <= 13; x++)
                for (int up = 1; up <= 4; up++)
                {
                    int id = x == 0 || x == 6 || x == 7 || x == 13 ? HomeBlocks.SteelColumn : up >= 2 && up <= 3 ? HomeBlocks.FactoryWindow : x < 7 ? HomeBlocks.StoneOf(8, 0) : HomeBlocks.SteelPlating;
                    Put(id, x, up, 3);
                }
            for (int x = 0; x <= 13; x++) Put(HomeBlocks.SteelGirder, x, 5, 3);
            Put(HomeBlocks.SteelDoor, 3, 1, 3); Put(HomeBlocks.SteelDoor, 3, 2, 3, 0, 1);
            for (int up = 6; up <= 8; up++) Put(HomeBlocks.FactoryChimney, 1, up, 3);
            for (int up = 1; up <= 2; up++) { Put(HomeBlocks.GlassTank, 12, up, 1); Put(HomeBlocks.GlassTank, 10, up, 1); }
            Put(HomeBlocks.LabBench, 8, 1, 2); Put(HomeBlocks.LabBench, 9, 1, 2);
            for (int up = 1; up <= 3; up++) Put(HomeBlocks.SteelLadder, 5, up, 2);
            Put(HomeBlocks.SteelStairs, 1, 1, -1); Put(HomeBlocks.Catwalk, 1, 1, 0, 0, 1); Put(HomeBlocks.Catwalk, 1, 1, 1, 0, 1); Put(HomeBlocks.Catwalk, 1, 1, 2, 0, 1);
            for (int dz = 0; dz <= 2; dz++) Put(HomeBlocks.SteelRailing, 2, 1, dz);
            Put(HomeBlocks.FactoryLamp, 7, 3, 2); Put(HomeBlocks.FactoryLamp, 4, 3, 2);
            Put(HomeBlocks.ZipAnchor, 6, 1, -3, 1);
            world.EndBatch();
            yield return new WaitForSeconds(2f);
            gm.Player.Teleport(new Vector3(X - 3f, y + 1.02f, z - 8f));
            Look(new Vector3(X - 8f, y + 1f, z - 12f));
            yield return new WaitForSeconds(1.5f);
            Shoot("factory", new Vector3(X + 9.5f, y + 4.6f, z - 8.5f), new Vector3(X + 6f, y + 2.6f, z + 1f), 70f);
            Shoot("laboratory", new Vector3(X + 8.5f, y + 2.6f, z - 2.5f), new Vector3(X + 10.5f, y + 1.8f, z + 2f), 65f);
        }

        IEnumerator Stringing()
        {
            Check(Anvil.Plate((ushort)ItemId.SteelIngot) == ItemId.SteelPlate, "the anvil beats a steel ingot into a plate");
            Check(HomeBlocks.ById(HomeBlocks.ZipAnchor)?.Shape == HomeShape.ZipAnchor, "there is an anchor piece");
            ushort anchors = HomeBlocks.ItemOf(HomeBlocks.ZipAnchor);
            gm.Inventory.Slots[0] = ItemStack.Of(anchors, 8);
            gm.Inventory.Slots[1] = default;
            gm.Inventory.Selected = 0;

            yield return Place(TopAnchor, Floor(TopAnchor) + Vector3.left * 2f);
            Check(ZipLines.IsAnchor(TopAnchor) && gm.Local.ZipStart == TopAnchor && gm.Inventory.Slots[0].count == 7, "the first anchor stands at the top of the stairs and waits");

            // a rock half way down: no cable through it
            var rock = new Vector3Int(X + 3 + Deep / 2, Y - Deep / 2 + 1, Z);
            world.SetBlock(rock.x, rock.y, rock.z, BlockType.Stone);
            yield return Place(LowAnchor, Floor(LowAnchor) + Vector3.right * 2f);
            Check(!ZipLines.IsAnchor(LowAnchor) && ZipLines.All.Count == 0 && gm.Inventory.Slots[0].count == 7, "with a rock in the way nothing is placed and nothing used up: " + ZipLines.Check(world, TopAnchor, LowAnchor));
            world.SetBlock(rock.x, rock.y, rock.z, BlockType.Air);

            yield return Place(LowAnchor, Floor(LowAnchor) + Vector3.right * 2f);
            Check(ZipLines.IsAnchor(LowAnchor) && ZipLines.Joined(TopAnchor, LowAnchor) && gm.Inventory.Slots[0].count == 6 && gm.Local.ZipStart == null,
                $"the second anchor strings {Vector3.Distance(TopAnchor, LowAnchor):0} blocks of cable down {Deep} layers of stairs");
        }

        IEnumerator Riding()
        {
            int life = gm.Player.Health.Current;
            if (shots)
            {
                // you stand out of sight so your hand is not in the picture, near enough for the torches to burn
                gm.Player.Teleport(Floor(TopAnchor) + Vector3.left * 3f);
                Look(Floor(TopAnchor) + Vector3.left * 6f);
                yield return new WaitForSeconds(1.5f);
                Shoot("zip-top", new Vector3(X + 0.7f, Y + 2.2f, Z - 0.5f), ZipLines.Point(TopAnchor) + Vector3.right * 1.5f + Vector3.down * 1.4f, 70f);
                gm.Player.Teleport(Floor(LowAnchor) + Vector3.right * 4f);
                Look(Floor(LowAnchor) + Vector3.right * 8f);
                yield return new WaitForSeconds(1.5f);
                Shoot("zip-bottom", new Vector3(X + Deep + 6.6f, Y - Deep + 2.1f, Z + 1.4f), ZipLines.Point(LowAnchor) + Vector3.down * 0.9f + Vector3.left * 1.5f, 70f);
            }

            // ---- down ----
            Check(Grab(TopAnchor, Floor(TopAnchor) + Vector3.left, ZipLines.Point(LowAnchor)), "right click on the top anchor takes hold");
            bool taken = false;
            yield return Watch(20f, t => { if (shots && !taken && t > 1.4f) { taken = true; Ride("zip-riding"); } });
            float length = Vector3.Distance(ZipLines.Point(TopAnchor), ZipLines.Point(LowAnchor));
            Check(!ZipRide.Riding && Vector3.Distance(Me, Floor(LowAnchor)) < 0.6f, $"it sets you down at the bottom ({Vector3.Distance(Me, Floor(LowAnchor)):0.00} off)");
            Check(seconds > 2.5f && seconds < 9f, $"{length:0} blocks take {seconds:0.0} s");
            Check(top > 12f && top <= ZipSettings.SteepSpeed + 0.1f && early < top * 0.5f, $"it gathers speed: {early:0.0} after 0.3 s, {top:0.0} at the fastest");
            Check(inRock == 0, $"your eyes are never inside rock ({inRock} of {frames} frames)");
            yield return new WaitForSeconds(1f);
            Check(gm.Player.Health.Current == life && Vector3.Distance(Me, Floor(LowAnchor)) < 0.6f, "and you stand there unhurt");

            // ---- up ----
            Check(Grab(LowAnchor, Floor(LowAnchor) + Vector3.right, ZipLines.Point(TopAnchor)), "the bottom anchor takes you back up");
            yield return Watch(20f);
            Check(!ZipRide.Riding && Vector3.Distance(Me, Floor(TopAnchor)) < 0.6f && inRock == 0, $"up in {seconds:0.0} s, {top:0.0} at the fastest, without touching rock");

            // ---- the brake ----
            Grab(TopAnchor, Floor(TopAnchor) + Vector3.left, ZipLines.Point(LowAnchor));
            float braked = 100f;
            yield return Watch(40f, t => { ZipRide.TestBrake = t > 1.5f && t < 3.5f; if (t > 3f && t < 3.5f) braked = Mathf.Min(braked, ZipRide.Speed); });
            ZipRide.TestBrake = false;
            Check(braked <= ZipSettings.BrakedSpeed + 0.2f, $"the brake slows you to {braked:0.0}");

            // ---- letting go half way ----
            life = gm.Player.Health.Current;
            Grab(TopAnchor, Floor(TopAnchor) + Vector3.left, ZipLines.Point(LowAnchor));
            yield return Watch(20f, t => { if (t > 1.6f) ZipRide.TestJump = true; });
            ZipRide.TestJump = false;
            var let = Me;
            Check(!ZipRide.Riding && let.y > LowAnchor.y + 4f && let.y < TopAnchor.y - 2f, "Space lets go half way down at " + let);
            yield return new WaitForSeconds(2.5f);
            int fx = Mathf.FloorToInt(Me.x), fz = Mathf.FloorToInt(Me.z);
            Check(fz == Z && !ZipLines.SolidAt(world, Me + Vector3.up * 0.5f) && ZipLines.SolidAt(world, Me + Vector3.down * 0.15f), $"you land on the stairs ({Me}), not in the rock");
            Check(life - gm.Player.Health.Current <= 2, $"without much harm ({life} to {gm.Player.Health.Current})");

            // ---- grabbing the cable itself, half way ----
            var mid = Vector3.Lerp(ZipLines.Point(TopAnchor), ZipLines.Point(LowAnchor), 0.5f);
            var step = new Vector3(Mathf.Floor(mid.x) + 0.5f, 0f, Z + 0.5f); step.y = Y - (Mathf.FloorToInt(mid.x) - X - 3) + 0.05f;
            gm.Player.Health.Respawn();
            gm.Player.Teleport(step);
            var eyes = step + Vector3.up * 1.62f;
            gm.Inventory.Selected = 1;
            var near = Vector3.Lerp(ZipLines.Point(TopAnchor), ZipLines.Point(LowAnchor), 0.53f);
            bool got = ZipRide.Instance.TryGrab(world, eyes, (near - eyes).normalized, false, default, 6f);
            Check(got && ZipRide.Riding, "you can take hold of the cable itself on the stairs");
            yield return Watch(20f);
            Check(!ZipRide.Riding && Vector3.Distance(Me, Floor(LowAnchor)) < 0.6f && inRock == 0, "and ride on to the bottom");

            // ---- on round a corner ----
            gm.Inventory.Selected = 0;
            gm.Player.Teleport(Floor(LowAnchor) + Vector3.right);
            yield return new WaitForSeconds(0.3f);
            hands.RunRemote(gm.Local, ActKind.UseOrPlace, LowAnchor, LowAnchor + Vector3Int.up, false);   // an anchor in hand: the next cable starts here
            Check(gm.Local.ZipStart == LowAnchor, "right click with an anchor in hand starts another cable from the bottom one");
            yield return Place(FarAnchor, Floor(FarAnchor) + Vector3.back * 2f);
            Check(ZipLines.Joined(LowAnchor, FarAnchor) && ZipLines.All.Count == 2, "a second cable runs on into the gallery: " + (ZipLines.Check(world, LowAnchor, FarAnchor) ?? "strung"));
            Grab(TopAnchor, Floor(TopAnchor) + Vector3.left, ZipLines.Point(LowAnchor));
            float through = 100f;
            yield return Watch(30f, t => { var d = ZipRide.Cable - ZipLines.Point(LowAnchor); if (d.magnitude < 1f) through = Mathf.Min(through, ZipRide.Speed); });
            Check(!ZipRide.Riding && Vector3.Distance(Me, Floor(FarAnchor)) < 0.6f, "one click takes you down the stairs and along the gallery");
            Check(through > 5f && through < 100f && inRock == 0, $"without stopping at the middle anchor ({through:0.0} there)");
        }

        IEnumerator Keeping(WorldInfo info)
        {
            gm.ExitToTitle();
            yield return null; yield return null;
            Check(ZipLines.All.Count == 0 || !gm.InGame, "left the world");
            gm.OpenWorld(info);
            yield return new WaitForSeconds(3f);
            world = gm.World;
            Quiet();
            Check(ZipLines.All.Count == 2 && ZipLines.Joined(TopAnchor, LowAnchor) && ZipLines.IsAnchor(TopAnchor), "the cables are still there after saving and loading");

            gm.SetDevMode(true);
            gm.Player.Teleport(Floor(LowAnchor) + Vector3.right * 2f);
            yield return new WaitForSeconds(2f);
            world.SetBlock(LowAnchor.x, LowAnchor.y, LowAnchor.z, BlockType.Air);
            yield return null;
            Check(ZipLines.All.Count == 0 && ZipLines.IsAnchor(TopAnchor), "breaking an anchor takes its cables down, the others stand");
        }

        // ---- two games ------------------------------------------------------------------------------------------------

        static string Flag(string name) => Path.Combine(folder, name);
        static void Mark(string name) => File.WriteAllText(Flag(name), "1");
        static IEnumerator Marked(string name, float wait) { yield return Until(() => File.Exists(Flag(name)), wait); }

        IEnumerator Host()
        {
            foreach (var f in new[] { "host-ready", "strung", "saw-ride", "client-done" }) if (File.Exists(Flag(f))) File.Delete(Flag(f));
            yield return Ready("ziptest-host-temp");
            var info = gm.CurrentWorld;
            gm.Player.Teleport(Floor(TopAnchor) + Vector3.left * 3f);
            NetSession.Instance.Host(false);
            yield return Until(() => Net.IsHost, 10f);
            Mark("host-ready");
            yield return Until(() => NetServer.Instance != null && NetServer.Instance.Players.Any(p => p.Welcomed), 120f);
            Check(NetServer.Instance.Players.Any(p => p.Welcomed), "a friend joined");
            var friend = NetServer.Instance.Players.First(p => p.Welcomed);
            friend.DevMode = false;
            friend.Inventory.Slots[0] = ItemStack.Of(HomeBlocks.ItemOf(HomeBlocks.ZipAnchor), 4);
            friend.Inventory.Selected = 0;
            yield return Marked("strung", 60f);
            Check(ZipLines.Joined(TopAnchor, LowAnchor) && friend.Inventory.Slots[0].count == 2, "the friend strung a cable, on the host");
            yield return Until(() => friend.Ride == 3, 30f);
            Check(friend.Ride == 3, "and hangs from it");
            yield return Marked("client-done", 60f);
            gm.ExitToTitle();
            yield return null; yield return null;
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
            while (Time.realtimeSinceStartup < until) { gm.Player.Teleport(Floor(TopAnchor) + Vector3.left); yield return null; }
            gm.SetDevMode(false);
            yield return new WaitForSeconds(1f);
            Check(gm.Inventory.SelectedId == HomeBlocks.ItemOf(HomeBlocks.ZipAnchor), "has anchors in hand");

            yield return Place(TopAnchor, Floor(TopAnchor) + Vector3.left * 2f);
            yield return Until(() => ZipLines.Pending == TopAnchor, 8f);
            Check(ZipLines.Pending == TopAnchor, "is told where the cable starts");
            float end = Time.realtimeSinceStartup + 4f;
            while (Time.realtimeSinceStartup < end) { gm.Player.Teleport(Floor(LowAnchor) + Vector3.right * 2f); yield return null; }
            yield return Place(LowAnchor, Floor(LowAnchor) + Vector3.right * 2f);
            yield return Until(() => ZipLines.Joined(TopAnchor, LowAnchor), 8f);
            Check(ZipLines.Joined(TopAnchor, LowAnchor) && ZipLines.Pending == null, "sees the cable strung");
            Mark("strung");

            gm.Player.Teleport(Floor(TopAnchor) + Vector3.left);
            yield return new WaitForSeconds(2f);
            Check(Grab(TopAnchor, Floor(TopAnchor) + Vector3.left, ZipLines.Point(LowAnchor)), "takes hold");
            yield return Watch(20f);
            Check(!ZipRide.Riding && Vector3.Distance(Me, Floor(LowAnchor)) < 0.8f && inRock == 0, "rides to the bottom");
            yield return new WaitForSeconds(1f);
            Check(Vector3.Distance(Me, Floor(LowAnchor)) < 0.8f, "and the host leaves it there");
            Mark("client-done");
            yield return new WaitForSeconds(1f);
        }

        // ---- pictures -------------------------------------------------------------------------------------------------

        /// <summary>What the rider sees, looking the way you go.</summary>
        void Ride(string name)
        {
            var c = gm.Player.CameraPivot;
            Shoot(name, c.position, c.position + ZipRide.Along * 5f + Vector3.up * 1.2f, GameSettings.Fov + ZipRide.Widen);
        }

        void Shoot(string name, Vector3 from, Vector3 at, float fov)
        {
            const int W = 1100, H = 700;
            var go = new GameObject("Shot");
            var cam = go.AddComponent<Camera>();
            cam.CopyFrom(Camera.main);
            cam.fieldOfView = fov;
            go.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
            var rt = new RenderTexture(W, H, 24) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var pic = new Texture2D(W, H, TextureFormat.RGB24, false);
            pic.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), pic.EncodeToPNG());
            RenderTexture.active = null; cam.targetTexture = null; rt.Release();
            Destroy(rt); DestroyImmediate(go);
        }
    }
}
