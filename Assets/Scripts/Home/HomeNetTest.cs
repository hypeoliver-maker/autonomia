using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Two real games on this computer: "-mptest homehost -bandrun FOLDER" and "-mptest homeclient -bandrun FOLDER" (a new folder each
    /// time; -netsim 80,2 for a bad line). The friend gets the house, builds, opens a door and sleeps through the night with the host.
    /// </summary>
    public sealed class HomeNetTest : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { if (MultiplayerTest.Mode == "homehost" || MultiplayerTest.Mode == "homeclient") new GameObject("Home net test").AddComponent<HomeNetTest>(); }

        string dir;
        int passed, failed;
        GameManager gm;
        string File_(string f) => Path.Combine(dir, f);
        void Mark(string f, string text = "") { File.WriteAllText(File_(f) + ".part", text); File.Move(File_(f) + ".part", File_(f)); }
        bool Has(string f) => File.Exists(File_(f));
        void Check(bool ok, string label) { if (ok) passed++; else failed++; Debug.Log("[HomeNet] " + (ok ? "PASS " : "FAIL ") + label); }
        static IEnumerator Until(System.Func<bool> done, float seconds) { float end = Time.realtimeSinceStartup + seconds; while (!done() && Time.realtimeSinceStartup < end) yield return null; }

        static Vector3Int At(int x, int y, int z) => new Vector3Int(5010 + x, 600 + y, 5010 + z);   // a stage in the air
        static Vector3 Feet(int x, int z) => At(x, 0, z) + new Vector3(0.5f, 0.02f, 0.5f);
        static readonly Vector3Int Door = At(0, 0, 3), BedA = At(4, 0, 3), BedB = At(7, 0, 3), Slab = At(-3, 0, 3);
        static bool DoorOpen => (HomeBlocks.FlagOf(Home.Get(Door)) & 2) != 0;
        PlayerState Friend => NetServer.Instance?.Players.FirstOrDefault(p => p.Welcomed);

        IEnumerator Start()
        {
            var args = System.Environment.GetCommandLineArgs();
            dir = args[System.Array.IndexOf(args, "-bandrun") + 1];
            Directory.CreateDirectory(dir);
            while (GameManager.Instance == null) yield return null;
            yield return null;
            gm = GameManager.Instance;
            Application.targetFrameRate = 60;
            if (MultiplayerTest.Mode == "homehost") yield return Host(); else yield return Client();
            Debug.Log($"[HomeNet] FINISHED passed={passed} failures={failed}");
            Application.Quit(failed == 0 ? 0 : 1);
        }

        IEnumerator Host()
        {
            foreach (var old in SaveSystem.List()) if (old.Name == "homemp-temp") SaveSystem.Delete(old);
            var info = SaveSystem.Create("homemp-temp", 4242);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(2f);
            foreach (var s in FindObjectsByType<GoblinSpawner>(FindObjectsSortMode.None)) s.enabled = false;
            var world = gm.World; var sky = FindAnyObjectByType<DayNightCycle>();
            world.BeginBatch();
            for (int x = -8; x < 14; x++) for (int z = -4; z < 9; z++) world.SetBlock(At(x, 0, z).x, 599, At(x, 0, z).z, BlockType.Stone);
            void H(Vector3Int p, int id, int flag) => world.SetHome(p, HomeBlocks.State(id, 0, flag));
            H(Door, HomeBlocks.Wood(1, HomeBlocks.Door), 0); H(Door + Vector3Int.up, HomeBlocks.Wood(1, HomeBlocks.Door), 1);
            foreach (var b in new[] { BedA, BedB }) { H(b, HomeBlocks.BedStart, 0); H(b + Vector3Int.forward, HomeBlocks.BedStart, 1); }
            world.EndBatch();
            HomeShowcase.Build(world, At(30, -20, 30));
            sky.timeOfDay = 0.5f;
            gm.SetDevMode(false);
            gm.Player.Teleport(Feet(4, 1));
            NetSession.Instance.Host(false);
            yield return Until(() => Net.IsHost, 10f);
            Mark("host-ready", Home.Count.ToString());
            yield return Until(() => Friend != null, 60f);
            Check(Friend != null, "a friend joined");
            if (Friend == null) yield break;
            Friend.Inventory.Slots[0] = ItemStack.Of(HomeBlocks.ItemOf(HomeBlocks.Wood(2, HomeBlocks.Slab)), 4);
            yield return Until(() => Has("built"), 40f);
            Check(DoorOpen && Home.DefAt(Slab)?.Shape == HomeShape.Slab && Friend.Inventory.Slots[0].count == 2, "the friend's door and slabs arrive, two slabs used up");
            sky.timeOfDay = 0.9f; NetServer.Instance.ClockChanged();
            Mark("night");
            yield return Until(() => Has("lying"), 30f);
            Check(Friend.Sleeping, "the friend is in bed");
            yield return new WaitForSeconds(5f);
            Check(Friend.Sleeping && sky.timeOfDay > 0.88f, "the night does not end while the host is up");
            gm.Player.GetComponent<BlockInteraction>().TestUse(BedA, BedA + Vector3Int.back);
            Check(Sleep.Lying, "the host lies down too");
            yield return Until(() => !Sleep.Lying, 12f);
            Check(sky.timeOfDay > 0.25f && sky.timeOfDay < 0.3f && !Friend.Sleeping, "then it is morning for both");
            NetServer.Store(gm.CurrentWorld.Data, Friend);
            var kept = gm.CurrentWorld.Data.players.First();
            Check(kept.hasBed && new Vector3Int(kept.bedX, kept.bedY, kept.bedZ) == BedB + Vector3Int.forward, "the friend's bed is saved");
            yield return Until(() => Has("awake"), 20f);
            world.SetBlock(BedB.x, BedB.y, BedB.z, BlockType.Air);
            Mark("bed-gone");
            yield return Until(() => Has("done"), 30f);
            gm.ExitToTitle();
            yield return null;
            SaveSystem.Delete(info);
        }

        IEnumerator Client()
        {
            yield return Until(() => Has("host-ready"), 60f);
            for (int i = 0; i < 6 && !gm.InGame; i++)
            {
                NetSession.Instance.Join("127.0.0.1");
                yield return Until(() => gm.InGame || !NetSession.Instance.Busy, 20f);
                if (!gm.InGame) yield return new WaitForSeconds(1f);
            }
            Check(gm.InGame && Net.IsClient, "joined");
            if (!gm.InGame) yield break;
            var me = gm.Player; var bag = gm.Local.Inventory;
            int pieces = int.Parse(File.ReadAllText(File_("host-ready")));
            yield return Until(() => Home.Count == pieces, 15f);
            Check(Home.Count == pieces, $"every piece of the house arrives ({Home.Count} of {pieces})");
            me.Teleport(Feet(-2, 1)); me.Yaw = 0;
            yield return Until(() => bag.Slots[0].count == 4, 15f);
            yield return new WaitForSeconds(1f);
            NetClient.SendAct(ActKind.Place, Slab + Vector3Int.down, Slab, false);
            yield return Until(() => Home.DefAt(Slab) != null, 10f);
            Check(Home.DefAt(Slab)?.Shape == HomeShape.Slab, "puts down a slab");
            yield return new WaitForSeconds(0.6f);
            NetClient.SendAct(ActKind.UseOrPlace, Slab, Slab + Vector3Int.up, false);
            yield return Until(() => HomeBlocks.FlagOf(Home.Get(Slab)) == 2, 10f);
            Check(HomeBlocks.FlagOf(Home.Get(Slab)) == 2, "a second one makes it whole");
            yield return new WaitForSeconds(0.6f);
            NetClient.SendAct(ActKind.UseOrPlace, Door, Door + Vector3Int.back, false);
            yield return Until(() => DoorOpen, 10f);
            Check(DoorOpen && (HomeBlocks.FlagOf(Home.Get(Door + Vector3Int.up)) & 2) != 0, "opens both halves of the door");
            yield return Until(() => bag.Slots[0].count == 2, 5f);
            Mark("built");

            yield return Until(() => Has("night") && Sleep.Night, 20f);
            me.Teleport(Feet(7, 1));
            me.Health.Damage(12);
            int hurt = me.Health.Current;
            yield return new WaitForSeconds(1f);
            NetClient.SendAct(ActKind.UseOrPlace, BedB, BedB + Vector3Int.back, false);
            yield return Until(() => Sleep.Lying, 10f);
            Check(Sleep.Lying, "lies down in the other bed");
            Mark("lying");
            yield return Until(() => !Sleep.Lying, 30f);
            yield return new WaitForSeconds(0.5f);
            var sky = FindAnyObjectByType<DayNightCycle>();
            Check(sky.timeOfDay > 0.25f && sky.timeOfDay < 0.32f, "wakes up in the morning (" + sky.timeOfDay.ToString("0.000") + ")");
            Check(SharedClock.Slept > 300 && Asteroid.TotalDays == 240 && Asteroid.DaysLeft <= 240, "the slept night counts for the asteroid here too (" + SharedClock.Slept.ToString("0") + " s, " + Asteroid.DaysLeft + " days left)");
            Check(me.Health.Current >= Mathf.Min(PlayerHealth.Max, hurt + 8), $"rested ({hurt} -> {me.Health.Current})");
            Check(Sleep.WakePoint() != null && me.transform.position.y < 600.3f, "beside a bed that is theirs");
            Mark("awake");
            yield return Until(() => Has("bed-gone"), 10f);
            yield return Until(() => Home.DefAt(BedB + Vector3Int.forward) == null, 10f);
            Check(Home.DefAt(BedB) == null && Home.DefAt(BedB + Vector3Int.forward) == null && Sleep.WakePoint() == null, "when the host breaks the bed both halves go");
            Mark("done");
            yield return new WaitForSeconds(1f);
        }
    }
}
