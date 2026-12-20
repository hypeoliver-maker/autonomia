using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Automatic two-game check of multiplayer. Start one game with "-mptest host" and a second with
    /// "-mptest client" (same computer, direct IP, no Relay). The host makes a throwaway world with a flat
    /// stone yard, a crate and a clay kiln; the client joins and then, only through requests to the host:
    /// moves, places and breaks a block, picks the drop up, puts planks in the crate, smelts a log in the kiln and
    /// takes the charcoal out, compares the clock and the host's position with the host's own numbers, leaves and
    /// rejoins (inventory restored). Both log "[MPTest] PASS ..." / "FAIL ..." and a RESULT line, then quit.
    /// </summary>
    public sealed class MultiplayerTest : MonoBehaviour
    {
        public static string Mode
        {
            get
            {
                var args = System.Environment.GetCommandLineArgs();
                for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-mptest") return args[i + 1];
                return null;
            }
        }

        static string Dir => Path.Combine(Application.persistentDataPath, "mptest");
        static string HostFile => Path.Combine(Dir, "host.txt");
        static string DoneFile => Path.Combine(Dir, "client-done.txt");

        readonly List<string> passed = new List<string>(), failed = new List<string>();
        GameManager gm;
        Vector3Int S;     // the spawn block both games agree on
        int L;            // the yard's walking level
        Vector3Int Crate => new Vector3Int(S.x + 4, L, S.z);
        Vector3Int Kiln => new Vector3Int(S.x - 4, L, S.z);
        Vector3Int Target => new Vector3Int(S.x, L, S.z + 3);

        void Pass(string what) { passed.Add(what); Debug.Log("[MPTest] PASS " + what); }
        void Fail(string what) { failed.Add(what); Debug.Log("[MPTest] FAIL " + what); }
        void Check(bool ok, string what) { if (ok) Pass(what); else Fail(what); }

        static IEnumerator Until(System.Func<bool> cond, float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!cond() && Time.realtimeSinceStartup < end) yield return null;
        }

        void Start()
        {
            gm = GameManager.Instance;
            Directory.CreateDirectory(Dir);
            if (Mode == "host") StartCoroutine(RunHost());
            else if (Mode == "client") StartCoroutine(RunClient());
        }

        void Locate()
        {
            var sp = gm.World.SpawnPoint();
            S = new Vector3Int(Mathf.FloorToInt(sp.x), Mathf.FloorToInt(sp.y), Mathf.FloorToInt(sp.z));
            L = S.y;
        }

        // ---- host -------------------------------------------------------------------------------------

        IEnumerator RunHost()
        {
            yield return null;
            if (File.Exists(DoneFile)) File.Delete(DoneFile);
            if (File.Exists(HostFile)) File.Delete(HostFile);
            foreach (var old in SaveSystem.List().Where(w => w.Name == "mptest-temp")) SaveSystem.Delete(old);
            var info = SaveSystem.Create("mptest-temp", 4242);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(1f);
            Locate();
            var world = gm.World;
            // A flat stone yard with room above it, a crate and a clay kiln.
            world.BeginBatch();
            for (int dx = -7; dx <= 7; dx++)
                for (int dz = -7; dz <= 7; dz++)
                {
                    world.SetBlock(S.x + dx, L - 1, S.z + dz, BlockType.Stone);
                    for (int dy = 0; dy < 5; dy++) world.SetBlock(S.x + dx, L + dy, S.z + dz, BlockType.Air);
                }
            world.SetBlock(Crate.x, Crate.y, Crate.z, BlockType.Crate);
            world.SetBlock(Kiln.x, Kiln.y, Kiln.z, BlockType.ClayKiln);
            world.EndBatch();
            gm.Player.Teleport(S + new Vector3(0.5f, 0.01f, 0.5f));

            NetSession.Instance.Host(false);
            yield return Until(() => Net.IsHost, 10f);
            Check(Net.IsHost, "host started on " + NetSession.Instance.JoinCode);
            Debug.Log("[MPTest] host ready");
            WriteHostFile();   // the client starts joining once this file exists

            yield return Until(() => NetServer.Instance != null && NetServer.Instance.Players.Any(p => p.Welcomed), 120f);
            var friend = NetServer.Instance?.Players.FirstOrDefault(p => p.Welcomed);
            if (friend == null) { Fail("a client joined"); Finish(); yield break; }
            Pass("a client joined: " + friend.Name);
            friend.Inventory.Add(BlockType.Planks, 10);   // the test kit (sent to the client by the normal inventory sync)
            friend.Inventory.Add(BlockType.Log, 2);
            friend.Inventory.Add(ItemId.Coal, 2);
            string friendId = friend.Id;
            var spawn = friend.Position;

            bool sawMove = false, sawPlace = false, sawBreak = false, sawCrate = false, sawKilnRun = false, sawAvatar = false, sawLeave = false, sawRejoin = false;
            float end = Time.realtimeSinceStartup + 240f;
            while (!File.Exists(DoneFile) && Time.realtimeSinceStartup < end)
            {
                WriteHostFile();
                var p = NetServer.Instance.Players.FirstOrDefault(x => x.Id == friendId && x.Welcomed);
                if (p != null)
                {
                    if (!sawMove && (p.Position - spawn).magnitude > 1f) { sawMove = true; Pass("host sees the client move to " + p.Position); }
                    if (!sawAvatar && NetServer.Instance.Avatars.Any(a => a != null && (a.transform.position - p.Position).magnitude < 1.5f)) { sawAvatar = true; Pass("host shows the client's avatar"); }
                    if (sawLeave && !sawRejoin) { sawRejoin = true; Pass("client rejoined"); }
                }
                else if (sawKilnRun && !sawLeave)
                {
                    var saved = gm.CurrentWorld.Data.players?.Find(s => s.id == friendId);
                    if (saved != null) { sawLeave = true; Check(saved.items.Any(s => s.id == (ushort)ItemId.Charcoal), "host kept the client's inventory when it left (charcoal)"); }
                }
                var t = world.GetBlock(Target.x, Target.y, Target.z);
                if (!sawPlace && t == BlockType.Planks) { sawPlace = true; Pass("client's block placed in the host's world"); }
                if (sawPlace && !sawBreak && t == BlockType.Air) { sawBreak = true; Pass("client's block broken in the host's world"); }
                var crate = Machines.Instance.Get(Crate);
                if (!sawCrate && crate != null && crate.Slots.Any(s => s.id == (ushort)BlockType.Planks)) { sawCrate = true; Pass("planks in the host's crate"); }
                var kiln = Machines.Instance.Get(Kiln);
                if (!sawKilnRun && kiln != null && (kiln.Progress > 0f || !kiln.Slots[2].IsEmpty)) { sawKilnRun = true; Pass("the host's kiln smelts the client's log"); }
                yield return new WaitForSeconds(0.2f);
            }
            if (!sawMove) Fail("host sees the client move");
            if (!sawAvatar) Fail("host shows the client's avatar");
            if (!sawPlace) Fail("client's block placed in the host's world");
            if (!sawBreak) Fail("client's block broken in the host's world");
            if (!sawCrate) Fail("planks in the host's crate");
            if (!sawKilnRun) Fail("the host's kiln smelts the client's log");
            if (!sawLeave) Fail("host kept the client's inventory when it left");
            if (!sawRejoin) Fail("client rejoined");
            if (File.Exists(DoneFile)) Debug.Log("[MPTest] client says: " + File.ReadAllText(DoneFile).Trim());

            gm.SaveNow(false);
            string json = File.ReadAllText(Path.Combine(SaveSystem.Root, info.Folder, "world.json"));
            Check(json.Contains(friendId), "the saved world holds the client's player data");
            gm.ExitToTitle();
            SaveSystem.Delete(info);
            Finish();
        }

        void WriteHostFile()
        {
            var sky = FindAnyObjectByType<DayNightCycle>();
            var p = gm.Player.transform.position;
            File.WriteAllText(HostFile, string.Join(";", Time.realtimeSinceStartup.ToString("R"), SharedClock.Seconds.ToString("R"),
                (sky != null ? sky.timeOfDay : -1f).ToString("R"), p.x.ToString("R"), p.y.ToString("R"), p.z.ToString("R")));
        }

        // ---- client -----------------------------------------------------------------------------------

        IEnumerator RunClient()
        {
            yield return null;
            yield return Until(() => File.Exists(HostFile), 90f);   // the host writes it once a client is in
            yield return new WaitForSeconds(1f);
            for (int attempt = 0; attempt < 10 && !gm.InGame; attempt++)
            {
                NetSession.Instance.Join("127.0.0.1");
                yield return Until(() => gm.InGame || !NetSession.Instance.Busy, 30f);
                if (!gm.InGame) { Debug.Log("[MPTest] join attempt failed: " + NetSession.Instance.Status); yield return new WaitForSeconds(2f); }
            }
            Check(gm.InGame && Net.IsClient, "client joined the host's world");
            if (!gm.InGame) { Done(); yield break; }
            Locate();
            yield return new WaitForSeconds(1f);
            var world = gm.World;
            Check(world.GetBlock(Crate.x, Crate.y, Crate.z) == BlockType.Crate && world.GetBlock(Kiln.x, Kiln.y, Kiln.z) == BlockType.ClayKiln,
                "client's copy of the world has the host's crate and kiln");

            // The host's avatar, where the host really is.
            yield return Until(() => NetClient.Instance.Avatars.Any(), 10f);
            yield return new WaitForSeconds(0.5f);
            var host = ReadHost();
            var avatar = NetClient.Instance.Avatars.FirstOrDefault();
            Check(avatar != null && host != null && (avatar.transform.position - host.Value.pos).magnitude < 1.5f, "client sees the host where the host stands");

            // The kit from the host arrives through the inventory sync.
            var inv = gm.Local.Inventory;
            yield return Until(() => inv.CountOf((ushort)BlockType.Planks) == 10, 10f);
            Check(inv.CountOf((ushort)BlockType.Planks) == 10, "client got items from the host");

            // Move.
            gm.Player.Teleport(new Vector3(S.x + 0.5f, L + 0.01f, S.z - 1.5f));
            yield return new WaitForSeconds(1f);

            // Place a block (through the host).
            Select(inv, (ushort)BlockType.Planks);
            NetClient.SendAct(ActKind.UseOrPlace, Target + Vector3Int.down, Target, false);
            yield return Until(() => world.GetBlock(Target.x, Target.y, Target.z) == BlockType.Planks, 5f);
            Check(world.GetBlock(Target.x, Target.y, Target.z) == BlockType.Planks, "client placed a block");
            yield return Until(() => inv.CountOf((ushort)BlockType.Planks) == 9, 5f);
            Check(inv.CountOf((ushort)BlockType.Planks) == 9, "the host took the placed plank from the client's inventory");

            // Break it.
            NetClient.SendAct(ActKind.Break, Target, Target + Vector3Int.up, false);
            yield return Until(() => world.GetBlock(Target.x, Target.y, Target.z) == BlockType.Air, 5f);
            Check(world.GetBlock(Target.x, Target.y, Target.z) == BlockType.Air, "client broke a block");
            yield return Until(() => DroppedItems.Count > 0, 5f);
            Check(DroppedItems.Count > 0, "client sees the drop");
            gm.Player.Teleport(new Vector3(Target.x + 0.5f, L + 0.01f, Target.z + 0.5f));
            yield return Until(() => inv.CountOf((ushort)BlockType.Planks) == 10, 8f);
            Check(inv.CountOf((ushort)BlockType.Planks) == 10, "client picked the drop up");
            gm.Player.Teleport(new Vector3(S.x + 0.5f, L + 0.01f, S.z - 1.5f));
            yield return new WaitForSeconds(1f);

            // Crate: open it through the host, move the planks in.
            NetClient.SendAct(ActKind.UseOrPlace, Crate, Crate + Vector3Int.up, false);
            yield return Until(() => gm.Screen == UiScreen.Machine, 5f);
            Check(gm.Screen == UiScreen.Machine && gm.ScreenEntity?.Type == BlockType.Crate, "the host opened the crate for the client");
            MoveToMachine(inv, (ushort)BlockType.Planks, 0);
            yield return Until(() => !NetClient.Instance.Pending, 5f);
            yield return new WaitForSeconds(0.5f);
            Check(inv.CountOf((ushort)BlockType.Planks) == 0 && Machines.Instance.Get(Crate).Slots[0].id == (ushort)BlockType.Planks,
                "planks moved into the crate (inventory " + inv.CountOf((ushort)BlockType.Planks) + ")");
            gm.SetInventoryOpen(false);
            yield return new WaitForSeconds(0.5f);

            // Kiln: a log to smelt and coal to burn; the host runs it; take the charcoal out.
            NetClient.SendAct(ActKind.UseOrPlace, Kiln, Kiln + Vector3Int.up, false);
            yield return Until(() => gm.Screen == UiScreen.Machine && gm.ScreenEntity?.Type == BlockType.ClayKiln, 5f);
            Check(gm.ScreenEntity?.Type == BlockType.ClayKiln, "the host opened the kiln for the client");
            MoveToMachine(inv, (ushort)BlockType.Log, 0);
            yield return new WaitForSeconds(0.3f);
            MoveToMachine(inv, (ushort)ItemId.Coal, 1);
            var kiln = Machines.Instance.Get(Kiln);
            yield return Until(() => kiln.Slots[2].id == (ushort)ItemId.Charcoal, 40f);
            Check(kiln.Slots[2].id == (ushort)ItemId.Charcoal, "client sees the host's kiln make charcoal");
            ContainerOps.Run(new UiOp { Kind = UiOpKind.QuickMove, Area = SlotArea.Machine, Index = 2 });
            yield return Until(() => !NetClient.Instance.Pending && inv.CountOf((ushort)ItemId.Charcoal) > 0, 5f);
            Check(inv.CountOf((ushort)ItemId.Charcoal) > 0, "client took the charcoal out");
            gm.SetInventoryOpen(false);
            yield return new WaitForSeconds(0.5f);

            // One clock: the host's world seconds and time of day.
            yield return new WaitForSeconds(1.2f);
            host = ReadHost();
            if (host != null)
            {
                Check(System.Math.Abs(SharedClock.Seconds - host.Value.seconds) < 2.5, $"world clock matches the host ({SharedClock.Seconds:0.0} s here, {host.Value.seconds:0.0} s on the host)");
                var sky = FindAnyObjectByType<DayNightCycle>();
                Check(sky != null && Mathf.Abs(sky.timeOfDay - host.Value.time) < 0.01f, $"time of day matches the host ({sky?.timeOfDay:0.0000} / {host.Value.time:0.0000})");
            }
            else Fail("read the host's clock");

            yield return Screenshot();

            // Leave and come back: the host gives the inventory and position back.
            int charcoal = inv.CountOf((ushort)ItemId.Charcoal);
            var before = gm.Player.transform.position;
            gm.ExitToTitle();
            yield return new WaitForSeconds(3f);
            NetSession.Instance.Join("127.0.0.1");
            yield return Until(() => gm.InGame, 30f);
            yield return Until(() => gm.Local.Inventory.CountOf((ushort)ItemId.Charcoal) == charcoal, 5f);
            Check(gm.InGame && gm.Local.Inventory.CountOf((ushort)ItemId.Charcoal) == charcoal && (gm.Player.transform.position - before).magnitude < 2f,
                "rejoined with the same inventory and position");
            yield return new WaitForSeconds(1f);
            Done();
        }

        static void Select(Inventory inv, ushort id)
        {
            for (int i = 0; i < Inventory.HotbarSize; i++) if (inv.Slots[i].id == id) { inv.Selected = i; return; }
        }

        static void MoveToMachine(Inventory inv, ushort id, int slot)
        {
            int from = System.Array.FindIndex(inv.Slots, s => !s.IsEmpty && s.id == id);
            if (from < 0) return;
            ContainerOps.Run(new UiOp { Kind = UiOpKind.SlotClick, Area = SlotArea.Bag, Index = from, Button = 0 });
            ContainerOps.Run(new UiOp { Kind = UiOpKind.SlotClick, Area = SlotArea.Machine, Index = slot, Button = 0 });
        }

        /// <summary>The client looks at the host and saves what its camera sees (also works with -batchmode, without -nographics).</summary>
        IEnumerator Screenshot()
        {
            var avatar = NetClient.Instance.Avatars.FirstOrDefault();
            if (avatar == null || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) yield break;
            gm.Player.Teleport(avatar.transform.position + new Vector3(2.5f, 0.01f, -3.5f));
            var d = avatar.transform.position - gm.Player.transform.position;
            gm.Player.Yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            gm.Player.transform.rotation = Quaternion.Euler(0f, gm.Player.Yaw, 0f);
            yield return new WaitForSeconds(2f);
            var cam = Camera.main;
            var rt = new RenderTexture(1280, 720, 24);
            var old = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = old;
            RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            string path = Path.Combine(Dir, "client-view.png");
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Destroy(tex); rt.Release(); Destroy(rt);
            Debug.Log("[MPTest] screenshot " + path);
        }

        (float stamp, double seconds, float time, Vector3 pos)? ReadHost()
        {
            try
            {
                var f = File.ReadAllText(HostFile).Split(';');
                return (float.Parse(f[0]), double.Parse(f[1]), float.Parse(f[2]), new Vector3(float.Parse(f[3]), float.Parse(f[4]), float.Parse(f[5])));
            }
            catch { return null; }
        }

        void Done()
        {
            File.WriteAllText(DoneFile, failed.Count == 0 ? "all passed" : "failed: " + string.Join(", ", failed));
            if (gm.InGame) gm.ExitToTitle();
            Finish();
        }

        void Finish()
        {
            Debug.Log($"[MPTest] RESULT {(failed.Count == 0 ? "OK" : "FAILED")}: {passed.Count} passed, {failed.Count} failed");
            foreach (var f in failed) Debug.Log("[MPTest]   failed: " + f);
            Debug.Log("[MPTest] FINISHED");
            Application.Quit(failed.Count == 0 ? 0 : 1);
        }
    }
}
