using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Two real games on this computer: "-mptest moonhost -bandrun FOLDER" and "-mptest moonclient -bandrun FOLDER" (a new folder each
    /// time; add -netsim 80,2 for a bad line). The friend flies to the moon while the host stays on Earth, digs and is shot at there,
    /// quits on the way home and comes back; then both want the same rocket, and the host flies while the friend stays.
    /// </summary>
    public sealed class MoonNetTest : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { if (MultiplayerTest.Mode == "moonhost" || MultiplayerTest.Mode == "moonclient") new GameObject("Moon net test").AddComponent<MoonNetTest>(); }

        string dir;
        int passed, failed;
        GameManager gm;
        VoxelWorld World => gm.World;
        Vector3 Me => gm.Player.transform.position;
        string File_(string f) => Path.Combine(dir, f);
        void Mark(string f) { Debug.Log("[MoonNet] -- " + f); File.WriteAllText(File_(f), ""); }
        bool Has(string f) => File.Exists(File_(f));
        void Check(bool ok, string label) { if (ok) passed++; else failed++; Debug.Log("[MoonNet] " + (ok ? "PASS " : "FAIL ") + label); }
        static IEnumerator Until(System.Func<bool> done, float seconds) { float end = Time.realtimeSinceStartup + seconds; while (!done() && Time.realtimeSinceStartup < end) yield return null; }

        const int PadY = 600;   // on a stage in the air: the same for both games, nothing in the way
        static readonly Vector3Int A = new Vector3Int(5010, PadY, 5010), B = new Vector3Int(5022, PadY, 5010);
        static Vector3 By(Vector3Int pad) => new Vector3(pad.x + 0.5f, pad.y + 0.02f, pad.z - 2.5f);
        BlockType At(Vector3Int c) => World.GetBlock(c.x, c.y, c.z);
        Vector3Int[] RocketsOn(bool moon) => World.EditedCells(BlockType.Rocket).Where(c => Moon.Contains(c.x, c.z) == moon).ToArray();

        IEnumerator Start()
        {
            var args = System.Environment.GetCommandLineArgs();
            dir = args[System.Array.IndexOf(args, "-bandrun") + 1];
            Directory.CreateDirectory(dir);
            while (GameManager.Instance == null) yield return null;
            yield return null;
            gm = GameManager.Instance;
            Application.targetFrameRate = 60;
            if (MultiplayerTest.Mode == "moonhost") yield return Host(); else yield return Client();
            Debug.Log($"[MoonNet] FINISHED passed={passed} failures={failed}");
            Application.Quit(failed == 0 ? 0 : 1);
        }

        PlayerState Friend => NetServer.Instance?.Players.FirstOrDefault(p => p.Welcomed);

        IEnumerator Host()
        {
            foreach (var old in SaveSystem.List()) if (old.Name == "moonmp-temp") SaveSystem.Delete(old);
            var info = SaveSystem.Create("moonmp-temp", 4242);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(2f);
            gm.GetComponent<GoblinSpawner>().enabled = false;
            gm.GetComponent<MoonDanger>().enabled = false;   // air, meteors and guards: DeepDark/DeepDarkTest.cs
            gm.GetComponent<WildlifeSpawner>().enabled = false;
            World.BeginBatch();
            for (int x = -6; x <= 18; x++) for (int z = -6; z <= 6; z++) World.SetBlock(A.x + x, A.y - 1, A.z + z, BlockType.Stone);
            World.SetBlock(A.x - 4, A.y - 1, A.z, BlockType.Dirt);
            foreach (var p in new[] { A, B }) for (int x = -1; x <= 1; x++) for (int z = -1; z <= 1; z++) World.SetBlock(p.x + x, p.y - 1, p.z + z, BlockType.RocketPad);
            World.EndBatch();
            Rockets.Put(World, A); Rockets.Put(World, B);
            gm.SetDevMode(false);
            gm.Player.Teleport(By(B));
            NetSession.Instance.Host(false);
            yield return Until(() => Net.IsHost, 10f);
            Mark("host-ready");
            yield return Until(() => Friend != null, 60f);
            Check(Friend != null, "a friend joined");
            if (Friend == null) yield break;

            yield return Until(() => Friend.Ride == 1, 40f);
            Check(Friend.Ride == 1, "sees the friend sit in the rocket");
            yield return Until(() => Friend.Ride == 2, 20f);
            Check(Friend.Ride == 2 && Friend.FlightTo != null && At(A) == BlockType.Air && RocketsOn(true).Length == 1, "sees them take off; the rocket waits on the moon");
            yield return new WaitForSeconds(1f);
            var body = RemoteAvatar.All.FirstOrDefault();
            Check(body != null && body.Ride == 2 && body.GetComponentsInChildren<MeshRenderer>().Length >= 1 && body.transform.Find("Rocket") != null, "with a rocket round them");
            yield return Until(() => Has("on-moon"), 60f);
            yield return new WaitForSeconds(0.5f);
            Check(Moon.Contains(Friend.Position) && Friend.FlightTo == null && Friend.Ride == 0, "they are on the moon and out of the rocket");
            Check(!Look.MoonSky && !Moon.Contains(Me), "while the host stays on Earth");
            Check(At(new Vector3Int(A.x, A.y - 1, A.z + 3)) == BlockType.Stone, "and nothing here changed");

            yield return Until(() => Has("dug"), 20f);
            var dug = World.EditedCells(BlockType.Air).Where(c => Moon.Contains(c.x, c.z) && c.y <= World.Generator.Height(c.x, c.z)).ToArray();
            Check(dug.Length == 1, $"their digging on the moon arrives ({dug.Length} block)");
            // An alien with a laser near them, run by the host.
            int health = Friend.Health;
            Vector3 there = Friend.Position;
            int sx = Mathf.FloorToInt(there.x) + 8, sz = Mathf.FloorToInt(there.z); var spot = new Vector3Int(sx, World.Generator.Height(sx, sz) + 1, sz);
            var alien = Goblin.Spawn(GoblinKind.Crossbowman, GoblinPath.Feet(spot));
            Check(alien.Alien, "an alien appears there");
            yield return Until(() => Has("shot"), 45f);
            yield return Until(() => Friend.Health < health, 3f);
            Check(Friend.Health < health, "its laser hits them");
            if (alien != null) Destroy(alien.gameObject);
            Mark("alien-gone");

            yield return Until(() => Friend != null && Friend.Ride == 2, 40f);
            yield return Until(() => Friend == null, 30f);
            Check(Friend == null, "they leave the game in the middle of the flight home");
            var kept = gm.CurrentWorld.Data.players?.FirstOrDefault();
            Check(At(A) == BlockType.Rocket && kept != null && Vector3.Distance(new Vector3(kept.x, kept.y, kept.z), A) < 6f, "the rocket stands on its platform and they are saved beside it");
            Mark("gone-seen");
            yield return Until(() => Friend != null, 60f);
            yield return Until(() => Has("back"), 30f);
            Check(Friend != null && Vector3.Distance(Friend.Position, A) < 7f && !Friend.Dead, "they come back beside the rocket");

            // They sit in it, the world is saved, and then the host breaks it.
            yield return Until(() => Friend.Ride == 1, 15f);
            NetServer.Store(gm.CurrentWorld.Data, Friend);
            kept = gm.CurrentWorld.Data.players.First();
            Check(Friend.Ride == 1 && !Rockets.IsRocket(At(Vector3Int.FloorToInt(new Vector3(kept.x, kept.y + 0.1f, kept.z)))) && Vector3.Distance(new Vector3(kept.x, kept.y, kept.z), A) < 6f, "a friend who sits in it is saved beside it");
            World.SetBlock(A.x, A.y + 2, A.z, BlockType.Air);
            yield return Until(() => Has("thrown-out"), 15f);
            yield return Until(() => Friend.Ride == 0, 3f);
            Check(Friend.Ride == 0 && At(A) == BlockType.Air && !Friend.Dead, "breaking it puts them out");

            // The host takes the other one.
            RocketRide.Instance.Board(World, B);
            Mark("host-in");
            yield return Until(() => Has("refused"), 20f);
            RocketRide.TestLaunch = true;
            yield return Until(() => RocketRide.Flying, 10f);
            yield return Until(() => !RocketRide.Flying, 60f);
            Check(RocketRide.Riding && Moon.Contains(Me) && Look.MoonSky, "the host lands on the moon");
            RocketRide.TestLeave = true;
            Mark("host-on-moon");
            yield return Until(() => Has("client-left"), 60f);
            Check(At(new Vector3Int(A.x - 4, A.y - 1, A.z)) == BlockType.Air, "the friend can go on digging on Earth");
            gm.ExitToTitle();
            yield return null;
            SaveSystem.Delete(info);
        }

        IEnumerator Join()
        {
            for (int i = 0; i < 6 && !gm.InGame; i++)
            {
                NetSession.Instance.Join("127.0.0.1");
                yield return Until(() => gm.InGame || !NetSession.Instance.Busy, 20f);
                if (!gm.InGame) yield return new WaitForSeconds(1f);
            }
            Check(gm.InGame && Net.IsClient, "joined");
        }

        IEnumerator Client()
        {
            yield return Until(() => Has("host-ready"), 60f);
            yield return Join();
            if (!gm.InGame) yield break;
            gm.Player.Teleport(By(A));
            yield return new WaitForSeconds(2f);
            Check(At(A) == BlockType.Rocket && At(B) == BlockType.Rocket, "sees both rockets");
            RocketRide.Instance.Board(World, A);
            yield return new WaitForSeconds(1.5f);
            RocketRide.TestLaunch = true;
            yield return Until(() => RocketRide.Flying, 12f);
            Check(RocketRide.Flying && At(A) == BlockType.Air, "takes off when the host says so");
            yield return Until(() => !RocketRide.Flying, 60f);
            yield return new WaitForSeconds(0.5f);
            var foot = RocketsOn(true).FirstOrDefault();
            Check(Moon.Contains(Me) && Look.MoonSky && foot != default && Mathf.Abs(Me.x - foot.x - 0.5f) < 0.1f, "lands on the moon in the rocket");
            RocketRide.TestLeave = true;
            yield return Until(() => !RocketRide.Riding, 3f);
            yield return new WaitForSeconds(1.5f);
            Check(gm.Player.Health.Current == PlayerHealth.Max && Vector3.Distance(Me, foot) < 7f, "gets out unhurt");
            Mark("on-moon");

            int x = Mathf.FloorToInt(Me.x) - 1, z = Mathf.FloorToInt(Me.z) - 1; var cell = new Vector3Int(x, World.Generator.Height(x, z), z);
            NetClient.SendAct(ActKind.Break, cell, cell + Vector3Int.up, false);
            yield return Until(() => At(cell) == BlockType.Air, 5f);
            Check(At(cell) == BlockType.Air, "digs on the moon");
            Mark("dug");
            bool alien = false, laser = false; var stand = Me;
            yield return Until(() =>
            {
                alien |= Goblin.All.Any(g => g.Remote && g.Alien);
                laser |= FindObjectsByType<Bolt>(FindObjectsSortMode.None).Any(b => b.name == "Laser");
                return gm.Player.Health.Current < PlayerHealth.Max && alien && laser;
            }, 40f);
            Check(alien, "sees a blue alien"); Check(laser, "sees its laser"); Check(gm.Player.Health.Current < PlayerHealth.Max, "is hit by it");
            Mark("shot");
            yield return Until(() => Has("alien-gone"), 10f);

            RocketRide.Instance.Board(World, foot);
            RocketRide.TestLaunch = true;
            yield return Until(() => RocketRide.Flying, 12f);
            Check(RocketRide.Flying, "takes off for home");
            yield return new WaitForSeconds(4f);
            gm.ExitToTitle();
            yield return Until(() => Has("gone-seen"), 40f);
            Check(!RocketRide.Riding && !gm.InGame && !Look.MoonSky, "leaves in mid flight");
            yield return Join();
            if (!gm.InGame) yield break;
            yield return new WaitForSeconds(2f);
            Check(!Moon.Contains(Me) && Vector3.Distance(Me, A) < 7f && !gm.Dead && At(A) == BlockType.Rocket, "comes back beside the rocket on Earth");
            Mark("back");

            int before = gm.Player.Health.Current;
            RocketRide.Instance.Board(World, A);
            Check(RocketRide.Riding, "sits in it again");
            yield return Until(() => !RocketRide.Riding, 12f);
            yield return new WaitForSeconds(0.5f);
            Check(!RocketRide.Riding && gm.Player.Health.Current >= before && Vector3.Distance(Me, A) < 7f, $"the host breaks it: out, unhurt (riding {RocketRide.Riding}, health {before} -> {gm.Player.Health.Current}, {Vector3.Distance(Me, A):0.0} away)");
            Mark("thrown-out");

            // The host sits in the other one: it is taken.
            yield return Until(() => Has("host-in") && RemoteAvatar.All.Any(a => a.Ride == 1), 20f);
            yield return new WaitForSeconds(0.5f);
            RocketRide.Instance.Board(World, B);
            Check(!RocketRide.Riding, "cannot get into a rocket with somebody in it");
            Mark("refused");
            yield return Until(() => RemoteAvatar.All.Any(a => a.Ride == 2), 15f);
            Check(RemoteAvatar.All.Any(a => a.Ride == 2), "sees the host fly");
            yield return Until(() => Has("host-on-moon"), 60f);
            yield return new WaitForSeconds(1f);
            Check(RemoteAvatar.All.Any(a => Moon.Contains(a.transform.position)) && !Look.MoonSky && At(B) == BlockType.Air, "the host is on the moon, the friend still on Earth");
            gm.Player.Teleport(new Vector3(A.x - 2.5f, A.y + 0.02f, A.z - 1.5f));
            yield return new WaitForSeconds(0.5f);
            var floor = new Vector3Int(A.x - 4, A.y - 1, A.z);
            NetClient.SendAct(ActKind.Break, floor, floor + Vector3Int.up, false);
            yield return Until(() => At(floor) == BlockType.Air, 5f);
            Check(At(floor) == BlockType.Air, "and digs there, far from the host");
            Mark("client-left");
            yield return new WaitForSeconds(1f);
            if (gm.InGame) gm.ExitToTitle();
        }
    }
}
