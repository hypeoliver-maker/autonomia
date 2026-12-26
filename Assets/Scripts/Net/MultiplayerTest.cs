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
    public sealed partial class MultiplayerTest : MonoBehaviour   // the farming part is in Farming/FarmNetTest.cs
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

        /// <summary>"-mpslot 1": a second pair of games beside the first (its own port, folder and world), 0 without it.</summary>
        public static int Slot
        {
            get
            {
                var args = System.Environment.GetCommandLineArgs();
                for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-mpslot" && int.TryParse(args[i + 1], out int n)) return Mathf.Clamp(n, 0, 99);
                return 0;
            }
        }

        static string WorldName => Slot == 0 ? "mptest-temp" : "mptest-temp" + Slot;
        static string Dir => Path.Combine(Application.persistentDataPath, Slot == 0 ? "mptest" : "mptest" + Slot);
        static string HostFile => Path.Combine(Dir, "host.txt");
        static string DoneFile => Path.Combine(Dir, "client-done.txt");

        readonly List<string> passed = new List<string>(), failed = new List<string>();
        GameManager gm;
        Vector3Int S;     // the spawn block both games agree on
        int L;            // the yard's walking level
        Vector3Int Crate => new Vector3Int(S.x + 4, L, S.z);
        Vector3Int Kiln => new Vector3Int(S.x - 4, L, S.z);
        Vector3Int Target => new Vector3Int(S.x, L, S.z + 3);

        // Real hut in seed 4242, also used by StructureTests. All world changes still go through the host.
        const int HutX = 228, HutZ = 276, HutKey = HutX * WorldSettings.ChunksPerSide + HutZ;
        static string ClearFile => Path.Combine(Dir, "clear-hut.txt");
        Vector3Int Beacon => S + Vector3Int.right * 2;
        Vector3Int DarkBeacon => S + Vector3Int.left * 2;
        static bool Beam(Vector3Int p, bool on)
        {
            var type = VoxelWorld.Instance.GetBlock(p.x, p.y, p.z);
            var beam = Machines.Instance.BeamAt(p);
            if (!on) return type == BlockType.Beacon && beam == null;
            var foot = p + new Vector3(0.5f, 0.45f, 0.5f);
            return type == BlockType.BeaconLit && beam != null && beam.enabled && beam.gameObject.activeInHierarchy &&
                   beam.startColor.r > 0.9f && beam.startColor.g < 0.2f && beam.useWorldSpace &&
                   beam.GetPosition(0) == foot && beam.GetPosition(1) == foot + Vector3.up * 64;
        }

        /// <summary>Armor over the network: the client wears two items through the host, the host's hit is reduced by them, and each side sees what the other wears.</summary>
        IEnumerator ClientArmor(Inventory inv)
        {
            var me = gm.Local;
            ushort helmet = (ushort)ItemId.PlatinumHelmet, watch = (ushort)ItemId.Wristwatch, chest = (ushort)ItemId.KelvarChestplate;
            int Find(ushort id) { for (int i = 0; i < inv.Slots.Length; i++) if (inv.Slots[i].id == id) return i; return -1; }
            yield return Until(() => Find(helmet) >= 0 && Find(watch) >= 0, 10f);
            ContainerOps.Run(new UiOp { Kind = UiOpKind.QuickMove, Area = SlotArea.Bag, Index = Find(helmet) });
            ContainerOps.Run(new UiOp { Kind = UiOpKind.QuickMove, Area = SlotArea.Bag, Index = Find(watch) });
            yield return Until(() => me.Equip[(int)EquipSlot.Head].id == helmet && me.Equip[(int)EquipSlot.Watch].id == watch && !NetClient.Instance.Pending, 8f);
            yield return new WaitForSeconds(0.6f);   // the host's answer must keep it
            Check(me.Equip[(int)EquipSlot.Head].id == helmet && me.Equip[(int)EquipSlot.Watch].id == watch && inv.CountOf(helmet) == 0 && inv.CountOf(watch) == 0,
                "client wore a helmet and a wristwatch (shift-click, kept by the host)");

            int expected = PlayerHealth.Max - Armor.Reduce(12, me.Equip);
            yield return Until(() => gm.Player.Health.Current < PlayerHealth.Max, 8f);
            Check(gm.Player.Health.Current == expected && expected > PlayerHealth.Max - 12, "the hit of 12 that reached the client was reduced by its armor (health " + gm.Player.Health.Current + ", expected " + expected + ")");
            gm.Player.Health.Heal(PlayerHealth.Max);

            yield return Until(() => NetClient.Instance.Avatars.Any(a => a != null && a.Equip[(int)EquipSlot.Torso] == chest), 5f);
            Check(NetClient.Instance.Avatars.Any(a => a != null && a.Equip[(int)EquipSlot.Torso] == chest), "client sees that the host wears a Kelvar chestplate");
            Check(ContainerUI.OtherPlayers().Any(o => o.ids[(int)EquipSlot.Torso] == chest), "the client's character screen lists the host's chestplate");

            // Jetpack over the network: worn and filled through the host, then the host burns the fuel for the thrust the pose reports.
            ushort jet = (ushort)ItemId.Jetpack, gasoline = (ushort)ItemId.Gasoline;
            int back = (int)EquipSlot.Pack;
            yield return Until(() => Find(jet) >= 0 && Find(gasoline) >= 0, 8f);
            ContainerOps.Run(new UiOp { Kind = UiOpKind.QuickMove, Area = SlotArea.Bag, Index = Find(jet) });
            yield return Until(() => me.Equip[back].id == jet && !NetClient.Instance.Pending, 8f);
            ContainerOps.Run(new UiOp { Kind = UiOpKind.QuickMove, Area = SlotArea.Bag, Index = Find(gasoline) });
            yield return Until(() => Packs.FuelSeconds(me.Equip[back]) > 39f && !NetClient.Instance.Pending, 8f);
            Check(me.Equip[back].id == jet && Packs.FuelSeconds(me.Equip[back]) >= PackSettings.JetpackFuelSeconds - 0.01f, "client wore a jetpack and filled it with gasoline (through the host): " + Packs.FuelSeconds(me.Equip[back]) + " s of fuel");
            gm.Player.Teleport(gm.Player.transform.position + Vector3.up * 40f);
            PlayerController.TestHeld = new System.Collections.Generic.HashSet<KeyCode> { KeyCode.Space };
            yield return new WaitForSeconds(1.5f);
            PlayerController.TestHeld = null;
            yield return Until(() => Packs.FuelSeconds(me.Equip[back]) < 39f, 4f);
            float left = Packs.FuelSeconds(me.Equip[back]);
            Check(left < 39f && left > 36f, "the host burnt the client's jetpack fuel for its thrust (" + left.ToString("0.0") + " s left of 40)");
        }

        IEnumerator ClientBeacon(Inventory inv)
        {
            Select(inv, (ushort)BlockType.Beacon);
            NetClient.SendAct(ActKind.UseOrPlace, Beacon + Vector3Int.down, Beacon, false);
            yield return Until(() => Beam(Beacon, true), 5f);
            Check(Beam(Beacon, true), "client sees 64-block red line on placement at " + Beacon);
            foreach (bool on in new[] { false, true })
            {
                yield return new WaitForSeconds(0.7f);
                NetClient.SendAct(ActKind.UseOrPlace, Beacon, Beacon + Vector3Int.up, false);
                yield return Until(() => Beam(Beacon, on), 5f);
                Check(Beam(Beacon, on) && inv.CountOf((ushort)BlockType.Beacon) == 1, "client toggle, line on = " + on);
            }
            NetClient.SendAct(ActKind.UseOrPlace, DarkBeacon + Vector3Int.down, DarkBeacon, false);
            yield return Until(() => Beam(DarkBeacon, true), 5f);
            NetClient.SendAct(ActKind.UseOrPlace, DarkBeacon, DarkBeacon + Vector3Int.up, false);
            yield return Until(() => Beam(DarkBeacon, false), 5f);
            Check(Beam(DarkBeacon, false), "client leaves second beacon off");
        }

        Vector3 HutCentre()
        {
            var c = gm.World.GetChunk(HutX, HutZ);
            return new Vector3(HutX * Chunk.S + 9.5f, c.GroundAt(10, 6) + 1.01f, HutZ * Chunk.S + 9.5f);
        }

        static bool HutGuard(Goblin g) => g != null && g.GuardId >= HutKey * 4 && g.GuardId < HutKey * 4 + 2;

        IEnumerator ClientHut()
        {
            var centre = HutCentre();
            // Join the chunk directly inside the building. A second player must never trigger
            // materialization beside the occupant. Then retreat beyond the old 30-block trigger.
            gm.Player.Teleport(centre);
            yield return Until(() => gm.CurrentWorld.Data.guardRosters.Any(r => r.key == HutKey), 10f);
            yield return new WaitForSeconds(2.5f);
            Check(gm.CurrentWorld.Data.guardRosters.Any(r => r.key == HutKey && r.living == 3) && Seen() == 0,
                  "both guards assigned but none spawned beside the player inside");
            int x = Mathf.FloorToInt(centre.x) + 38, z = Mathf.FloorToInt(centre.z);
            gm.Player.Teleport(new Vector3(x + 0.5f, TopSolid(gm.World, x, z) + 1.01f, z + 0.5f));
            int Seen() => Goblin.All.Count(g => g != null && g.Remote && Vector3.Distance(g.transform.position, centre) < 7f);
            yield return Until(() => Seen() == 2, 15f);
            Check(Seen() == 2 && !gm.World.Sites.Guards.Cleared(HutKey), "client sees both hut guards before approach");
            File.WriteAllText(ClearFile, "ready");
            yield return Until(() => gm.World.Sites.Guards.Cleared(HutKey) && Seen() == 0, 10f);
            Check(gm.World.Sites.Guards.Cleared(HutKey) && Seen() == 0, "client received host hut clear");
            gm.Player.Teleport(centre);
            yield return new WaitForSeconds(3f);
            Check(Seen() == 0, "no guards beside the player inside the cleared hut");
        }

        IEnumerator ReloadHut(WorldInfo info)
        {
            yield return null;
            yield return null;
            var saved = SaveSystem.List().First(w => w.Folder == info.Folder);
            gm.OpenWorld(saved);
            yield return new WaitForSeconds(1f);
            Check(Beam(Beacon, true) && Beam(DarkBeacon, false), "disk reload restores both beacon states");
            var centre = HutCentre();
            gm.Player.Teleport(centre);
            var sky = FindAnyObjectByType<DayNightCycle>();
            foreach (float time in new[] { 0.5f, 0f })
            {
                sky.timeOfDay = time;
                yield return new WaitForSeconds(3f);
                Check((sky.Night > 0.6f) == (time == 0f) &&
                      gm.World.Sites.Guards.Cleared(HutKey) && !Goblin.All.Any(HutGuard) &&
                      !Goblin.All.Any(g => g != null && Vector3.Distance(g.transform.position, centre) < 5f),
                      "cleared hut stays empty after reload at " + (sky.Night > 0.6f ? "night" : "day"));
            }
            gm.Player.Teleport(S + Vector3.up);
            yield return Until(() => !gm.World.IsLoaded(HutX, HutZ), 10f);
            Check(!gm.World.IsLoaded(HutX, HutZ), "hut unloaded");
            gm.Player.Teleport(centre + Vector3.right * 20f + Vector3.up * 3);
            gm.World.GetChunk(HutX, HutZ);
            yield return new WaitForSeconds(3f);
            Check(gm.World.Sites.Guards.Cleared(HutKey) && !Goblin.All.Any(HutGuard), "cleared hut still empty on return");
            gm.ExitToTitle();
        }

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
            else if (Mode == "savehost") StartCoroutine(SaveHost());
            else if (Mode == "saveclient") StartCoroutine(SaveClient());
        }

        // -mptest savehost / saveclient: shut down with a guest still crafting, then reopen from disk.
        IEnumerator SaveHost()
        {
            yield return null;
            if (File.Exists(DoneFile)) File.Delete(DoneFile);
            var info = SaveSystem.Create(WorldName + "-craft", 4242);
            gm.OpenWorld(info);
            gm.SetPaused(true); // "Open to friends" from the pause menu
            for (int round = 0; round < 2; round++)
            {
                NetSession.Instance.Host(false);
                yield return Until(() => NetServer.Instance?.Players.Any() == true, 45f);
                var guest = NetServer.Instance?.Players.FirstOrDefault();
                if (guest == null) { Fail("guest joined round " + round); break; }
                if (round == 0)
                {
                    Check(gm.Paused && Time.timeScale == 1f, "opening a paused world keeps it running for guests");
                    gm.SetPaused(false);
                    guest.Inventory.Add(BlockType.Planks, 10);
                    guest.Inventory.Add(BlockType.Log, 3);
                    yield return Until(() => guest.Grid2[0].count == 10 && guest.Held.count == 3, 15f);
                    // Simulate pickups filling the bag while the panel is open.
                    for (int i = 0; i < Inventory.Size; i++) guest.Inventory.Slots[i] = ItemStack.Of(BlockType.Stone);
                    gm.SaveNow(false);
                    Check(!gm.SaveFailed && guest.Grid2[0].count == 10 && guest.Held.count == 3,
                          "saving leaves the connected guest's grid and cursor alone");
                    gm.ExitToTitle();
                    yield return new WaitForSecondsRealtime(3f);
                    info = SaveSystem.List().First(w => w.Folder == info.Folder);
                    gm.OpenWorld(info);
                }
                else
                {
                    yield return new WaitForSecondsRealtime(1.5f);
                    Check(guest.Inventory.CountOf((ushort)BlockType.Stone) == Inventory.Size, "full bag intact");
                    guest.Inventory.Slots[0] = guest.Inventory.Slots[1] = default;
                    yield return Until(() => File.Exists(DoneFile), 20f);
                    Check(File.Exists(DoneFile) && File.ReadAllText(DoneFile) == "all passed", "guest verified restored stacks");
                }
            }
            gm.ExitToTitle();
            SaveSystem.Delete(info);
            Finish();
        }

        IEnumerator SaveClient()
        {
            yield return null;
            Skills.StaminaUsed(60f); // spent before joining this world
            for (int round = 0; round < 2; round++)
            {
                NetSession.Instance.Join("127.0.0.1");
                yield return Until(() => gm.InGame || !NetSession.Instance.Busy, 30f);
                if (!gm.InGame) { Fail("join round " + round); Done(); yield break; }
                var me = gm.Local;
                var bag = me.Inventory;
                if (round == 0)
                {
                    yield return Until(() => bag.Slots[0].count == 10, 5f);
                    yield return new WaitForSecondsRealtime(1.5f);
                    Check(me.Skills.Export()[(int)Skill.Stamina] == 0f, "no stamina XP from a previous world");
                    Skills.StaminaUsed(20f);
                    yield return new WaitForSecondsRealtime(1.5f);
                    gm.SetInventoryOpen(true);
                    void Click(SlotArea area, int index, int button = 0) =>
                        ContainerOps.Run(new UiOp { Kind = UiOpKind.SlotClick, Area = area, Index = index, Button = button });
                    Click(SlotArea.Bag, 0, 1);
                    ContainerOps.Run(new UiOp { Kind = UiOpKind.Gather });
                    yield return Until(() => !NetClient.Instance.Pending, 5f);
                    Check(me.Held.count == 10 && bag.Slots[0].IsEmpty, "gather includes the first hotbar slot");
                    if (!bag.Slots[0].IsEmpty) { Click(SlotArea.Bag, 0); Click(SlotArea.Bag, 0); }
                    Click(SlotArea.Grid2, 0);
                    Click(SlotArea.Bag, 1);
                    yield return Until(() => !gm.InGame, 25f);
                    if (gm.InGame) { Fail("host ended the session"); Done(); yield break; }
                    yield return new WaitForSecondsRealtime(5f);
                }
                else
                {
                    yield return Until(() => bag.CountOf((ushort)BlockType.Log) == 3, 6f);
                    Check(bag.CountOf((ushort)BlockType.Planks) == 10 && bag.CountOf((ushort)BlockType.Log) == 3 &&
                          bag.CountOf((ushort)BlockType.Stone) == Inventory.Size - 2 && me.Held.IsEmpty && me.Grid2[0].IsEmpty,
                          "cursor and grid returned exactly once when space became available after restart");
                    Check(Mathf.Approximately(me.Skills.Export()[(int)Skill.Stamina], 20f * SkillSettings.PerStamina),
                          "only stamina spent in this world counted, once across rejoin");
                }
            }
            Done();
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
            if (File.Exists(ClearFile)) File.Delete(ClearFile);
            if (File.Exists(HostFile)) File.Delete(HostFile);
            if (File.Exists(MobsFile)) File.Delete(MobsFile);
            if (File.Exists(BoltsFile)) File.Delete(BoltsFile);
            if (File.Exists(WorkshopFile)) File.Delete(WorkshopFile);
            if (File.Exists(LevelsFile)) File.Delete(LevelsFile);
            if (File.Exists(GridFile)) File.Delete(GridFile);
            if (File.Exists(Tier3File)) File.Delete(Tier3File);
            foreach (var old in SaveSystem.List().Where(w => w.Name == WorldName)) SaveSystem.Delete(old);
            var info = SaveSystem.Create(WorldName, 4242);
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
            // Tier 3: a vein of four Voltite along x in the yard's floor, on solid stone, for the client's explosive charges.
            for (int dx = -3; dx <= 4; dx++)
                for (int dz = -3; dz <= 3; dz++)
                    for (int dy = 2; dy <= 4; dy++) world.SetBlock(Vein.x + dx, L - dy, Vein.z + dz, BlockType.Stone);
            for (int dx = -1; dx <= 2; dx++) world.SetBlock(Vein.x + dx, Vein.y, Vein.z, BlockType.Voltite);
            HostFarm(world);
            world.EndBatch();
            gm.Player.Teleport(S + new Vector3(0.5f, 0.01f, 0.5f));
            _ = ItemIcons.Atlas;   // painted here, as the hotbar does on a screen: the first item in a hand froze the host for most of a second, and it missed the beacon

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
            friend.Skills.SetLevel(Skill.Running, 40);   // the client must hear of it (Skills/Skills.cs)
            friend.Inventory.Add(BlockType.Log, 2);
            friend.Inventory.Add(ItemId.Coal, 2);
            friend.Inventory.Add(BlockType.Beacon, 2);
            friend.Inventory.Add(ItemId.Hoe, 1);   // before the armor: the test picks these two from the hotbar
            friend.Inventory.Add(ItemId.ExplosiveCharge, 2);
            friend.Inventory.Add(ItemId.PlatinumHelmet, 1);   // armor: the client wears these, the host wears a chestplate
            friend.Inventory.Add(ItemId.Wristwatch, 1);
            friend.Inventory.Add(ItemId.Jetpack, 1);      // the client fills it with gasoline and flies: the host burns the fuel
            friend.Inventory.Add(ItemId.Gasoline, 4);
            friend.Inventory.Add(BlockType.Stone, 1);     // a tier 2 stone: the whole world hears (ItemBook/TierProgress.cs)
            gm.Local.Equip[(int)EquipSlot.Torso] = ItemStack.Of((ushort)ItemId.KelvarChestplate, 1);
            bool armorHit = false;
            int beamStage = 0;
            bool cleared = false;
            string friendId = friend.Id;
            var spawn = friend.Position;

            bool sawMove = false, sawPlace = false, sawBreak = false, sawCrate = false, sawKilnRun = false, sawAvatar = false, sawLeave = false, sawRejoin = false;
            bool sawFlash = false, sawVoltite = false, comparedBlast = false;
            // Block changes are watched as they happen: the client places and breaks within a fraction of a second.
            var target = Target;
            System.Action<int, int, int, BlockType> watch = (x, y, z, t) =>
            {
                if (x != target.x || y != target.y || z != target.z) return;
                if (!sawPlace && t == BlockType.Planks) { sawPlace = true; Pass("client's block placed in the host's world"); }
                else if (sawPlace && !sawBreak && t == BlockType.Air) { sawBreak = true; Pass("client's block broken in the host's world"); }
            };
            VoxelWorld.BlockSet += watch;
            float end = Time.realtimeSinceStartup + 300f;
            while (!File.Exists(DoneFile) && Time.realtimeSinceStartup < end)
            {
                WriteHostFile();
                var p = NetServer.Instance.Players.FirstOrDefault(x => x.Id == friendId && x.Welcomed);
                if (p != null)
                {
                    if (!sawMove && (p.Position - spawn).magnitude > 1f) { sawMove = true; Pass("host sees the client move to " + p.Position); }
                    if (!sawAvatar && NetServer.Instance.Avatars.Any(a => a != null && (a.transform.position - p.Position).magnitude < 1.5f)) { sawAvatar = true; Pass("host shows the client's avatar"); }
                    if (sawLeave && !sawRejoin) { sawRejoin = true; Pass("client rejoined"); }
                    if (!sawVoltite && p.Inventory.CountOf((ushort)ItemId.Voltite) >= 4) { sawVoltite = true; Pass("the host gave all 4 blasted Voltite to the client who placed the charges"); }
                }
                else if (sawKilnRun && !sawLeave)
                {
                    var saved = gm.CurrentWorld.Data.players?.Find(s => s.id == friendId);
                    if (saved != null) { sawLeave = true; Check(saved.items.Any(s => s.id == (ushort)ItemId.Charcoal), "host kept the client's inventory when it left (charcoal)"); }
                }
                // Tier 3: the client's charges go off here (the goblin fight's bomber starts only later, far away).
                if (!sawFlash && !arena && FindObjectsByType<Blast>(FindObjectsSortMode.None).Length > 0) { sawFlash = true; Pass("the host shows the client's blast"); }
                if (!comparedBlast && File.Exists(Tier3File))
                {
                    comparedBlast = true;
                    string mine = BlastDump(world), theirs = File.ReadAllText(Tier3File).Trim();
                    Check(mine == theirs, "host and client show the same blocks after the blasts" + (mine == theirs ? "" : $" (host {mine} / client {theirs})"));
                }
                var crate = Machines.Instance.Get(Crate);
                if (!sawCrate && crate != null && crate.Slots.Any(s => s.id == (ushort)BlockType.Planks)) { sawCrate = true; Pass("planks in the host's crate"); }
                var kiln = Machines.Instance.Get(Kiln);
                if (!sawKilnRun && kiln != null && (kiln.Progress > 0f || !kiln.Slots[2].IsEmpty)) { sawKilnRun = true; Pass("the host's kiln smelts the client's log"); }
                HostFight(p);
                if (!armorHit && p != null && p.Equip[(int)EquipSlot.Head].id == (ushort)ItemId.PlatinumHelmet && p.Equip[(int)EquipSlot.Watch].id == (ushort)ItemId.Wristwatch)
                {
                    armorHit = true;
                    Pass("host sees what the client wears (titanium-platinum helmet, wristwatch)");
                    Check(ContainerUI.OtherPlayers().Any(o => o.ids[(int)EquipSlot.Head] == (ushort)ItemId.PlatinumHelmet), "the host's character screen lists the client's helmet");
                    int before = p.Health;
                    p.LastHurt = -10f;
                    NetServer.Instance.HitPlayer(p, 12, p.Position + Vector3.right, 0f);   // an enemy hit of 12 half-hearts
                    Check(before - p.Health == Armor.Reduce(12, p.Equip) && Armor.Reduce(12, p.Equip) < 12, "the host took the client's worn armor off a hit of 12 (" + before + " -> " + p.Health + ")");
                    p.Health = PlayerHealth.Max;   // the goblin fight below does its own measuring
                }
                if (beamStage < 3 && Beam(Beacon, beamStage != 1))
                {
                    Pass("host beacon line on = " + (beamStage != 1) + " at " + Beacon);
                    beamStage++;
                }
                if (!cleared && File.Exists(ClearFile))
                {
                    var guards = Goblin.All.Where(HutGuard).ToArray();
                    Check(guards.Length == 2, "both generated guards alive before the fight");
                    foreach (var guard in guards)
                    {
                        guard.Hurt(100, Vector3.zero);
                        if (guard == guards[0]) Check(!world.Sites.Guards.Cleared(HutKey), "first kill does not clear a hut");
                    }
                    cleared = world.Sites.Guards.Cleared(HutKey);
                    Check(cleared, "last kill cleared hut on host");
                    File.Delete(ClearFile);
                }
                yield return new WaitForSeconds(0.2f);
            }
            VoxelWorld.BlockSet -= watch;
            Check(beamStage == 3 && Beam(DarkBeacon, false), "host followed both clicks and second beacon off");
            Check(cleared, "host recorded the clear");
            if (!sawMove) Fail("host sees the client move");
            if (!sawAvatar) Fail("host shows the client's avatar");
            if (!sawPlace) Fail("client's block placed in the host's world");
            if (!sawBreak) Fail("client's block broken in the host's world");
            if (!sawCrate) Fail("planks in the host's crate");
            if (!sawKilnRun) Fail("the host's kiln smelts the client's log");
            if (!sawLeave) Fail("host kept the client's inventory when it left");
            if (!sawRejoin) Fail("client rejoined");
            if (!armorHit) Fail("host sees what the client wears");
            if (!arena) Fail("host built a yard with a goblin and a chicken next to the far client");
            if (!sawHunt) Fail("the host's goblin goes after the client, the nearest player");
            if (!sawHurt) Fail("the host took health off the client");
            if (!sawBoltHurt) Fail("the host's bolt hurt the client");
            if (!workshop) Fail("host built pipes, pumps, a crank, an anvil, a quarry and a water source next to the client");
            if (!sawItemsArrive) Fail("the host's pipe line delivers");
            if (!sawQuarryMine) Fail("the host's quarry mines");
            if (!sawFlash) Fail("the host shows the client's blast");
            if (!sawVoltite) Fail("the host gave all 4 blasted Voltite to the client who placed the charges");
            if (!comparedBlast) Fail("host and client show the same blocks after the blasts");
            if (File.Exists(DoneFile)) Debug.Log("[MPTest] client says: " + File.ReadAllText(DoneFile).Trim());
            LogFrames();

            gm.SaveNow(false);
            string json = File.ReadAllText(Path.Combine(SaveSystem.Root, info.Folder, "world.json"));
            Check(json.Contains(friendId), "the saved world holds the client's player data");
            gm.ExitToTitle();
            yield return ReloadHut(info);
            SaveSystem.Delete(info);
            Finish();
        }

        void WriteHostFile()
        {
            var sky = FindAnyObjectByType<DayNightCycle>();
            var p = gm.Player.transform.position;
            string text = string.Join(";", Time.realtimeSinceStartup.ToString("R"), SharedClock.Seconds.ToString("R"),
                (sky != null ? sky.timeOfDay : -1f).ToString("R"), p.x.ToString("R"), p.y.ToString("R"), p.z.ToString("R"));
            // The other game may just be reading it.
            for (int i = 0; ; i++)
                try { File.WriteAllText(HostFile, text); return; }
                catch (IOException) when (i < 50) { System.Threading.Thread.Sleep(4); }
        }

        // ---- client -----------------------------------------------------------------------------------

        /// <summary>Logs every change of the client's health with what was around, so a failed check can be traced.</summary>
        IEnumerator LogHealth()
        {
            int hp = -1;
            while (true)
            {
                if (gm.InGame && gm.Player.Health.Current != hp)
                {
                    int now = gm.Player.Health.Current;
                    var at = gm.Player.transform.position;
                    var near = WildAnimal.All.Where(a => a != null).Select(a => ("beast " + a.name, a.transform.position))
                        .Concat(Goblin.All.Where(g => g != null).Select(g => ("goblin", g.transform.position)))
                        .Where(m => Vector3.Distance(m.Item2, at) < 12f).Select(m => $"{m.Item1} {Vector3.Distance(m.Item2, at):0.0}");
                    Debug.Log($"[MPTest] health {hp} -> {now} at {at}, near: {string.Join(", ", near)}");
                    hp = now;
                }
                yield return null;
            }
        }

        IEnumerator RunClient()
        {
            StartCoroutine(LogHealth());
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
            yield return Until(() => TierProgress.Reached == 2, 5f);
            Check(TierProgress.Reached == 2, "client heard that the stone in its bag opened tier 2 (tier " + TierProgress.Reached + ")");
            yield return Until(() => gm.Local.Skills.Level(Skill.Running) >= 40, 5f);
            Check(gm.Local.Skills.Level(Skill.Running) >= 40, "client's skills come from the host (running " + gm.Local.Skills.Level(Skill.Running) + ")");

            yield return ClientArmor(inv);

            // Move.
            gm.Player.Teleport(new Vector3(S.x + 0.5f, L + 0.01f, S.z - 1.5f));
            yield return new WaitForSeconds(1f);

            yield return ClientBeacon(inv);
            // Place a block (through the host).
            Select(inv, (ushort)BlockType.Planks);
            NetClient.SendAct(ActKind.UseOrPlace, Target + Vector3Int.down, Target, false);
            yield return Until(() => world.GetBlock(Target.x, Target.y, Target.z) == BlockType.Planks, 5f);
            Check(world.GetBlock(Target.x, Target.y, Target.z) == BlockType.Planks, "client placed a block");
            yield return Until(() => inv.CountOf((ushort)BlockType.Planks) == 9, 5f);
            Check(inv.CountOf((ushort)BlockType.Planks) == 9, "the host took the placed plank from the client's inventory");

            // Break it.
            NetClient.SendAct(ActKind.Break, Target, Target + Vector3Int.up, false);
            yield return MeasureDrop(Target + new Vector3(0.5f, 0.5f, 0.5f), "near the host");
            Check(Smooth, "the drop falls smoothly near the host (" + LastDrop.moves + " drawn steps)");
            yield return Until(() => world.GetBlock(Target.x, Target.y, Target.z) == BlockType.Air, 5f);
            Check(world.GetBlock(Target.x, Target.y, Target.z) == BlockType.Air, "client broke a block");
            Check(LastDrop.frames > 0, "client sees the drop");   // it does not lie there any more: it flies to whoever broke the block (Player/MineFeel.cs)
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
            yield return Until(() => MachineMotion.WarmthAt(Kiln) > 0.9f, 8f);
            Check(kiln.Busy && MachineMotion.WarmthAt(Kiln) > 0.9f, "client sees the fire in the host's kiln");
            yield return Until(() => kiln.Slots[2].id == (ushort)ItemId.Charcoal, 40f);
            Check(kiln.Slots[2].id == (ushort)ItemId.Charcoal, "client sees the host's kiln make charcoal");
            ContainerOps.Run(new UiOp { Kind = UiOpKind.QuickMove, Area = SlotArea.Machine, Index = 2 });
            yield return Until(() => !NetClient.Instance.Pending && inv.CountOf((ushort)ItemId.Charcoal) > 0, 5f);
            Check(inv.CountOf((ushort)ItemId.Charcoal) > 0, "client took the charcoal out");
            gm.SetInventoryOpen(false);
            yield return new WaitForSeconds(0.5f);

            yield return Until(() => MachineMotion.WarmthAt(Kiln) == 0f, 40f);
            Check(!kiln.Busy && MachineMotion.WarmthAt(Kiln) == 0f, "client sees the kiln's fire go out when the logs are done");

            yield return ChargeTest(world, inv);
            yield return ClientFarm(world, inv);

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
            yield return FarAway(world, inv);
            yield return ClientHut();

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
            Check(gm.InGame && gm.World.Sites.Guards.Cleared(HutKey) && Beam(Beacon, true) && Beam(DarkBeacon, false),
                "rejoin restores both beacon states and the cleared hut");
            Check(TierProgress.Reached == 2, "the opened tier is still there after rejoining");
            Done();
        }

        // ---- far from the host ----------------------------------------------------------------------

        /// <summary>The client goes 260 blocks away from the host, breaks a block there and watches the drop fall.</summary>
        IEnumerator FarAway(VoxelWorld world, Inventory inv)
        {
            var cell = FindDiggable(world, S.x + 260, S.z);
            if (cell == null) { Fail("found a grass or dirt block far from the host"); yield break; }
            var c = cell.Value;
            int standY = TopSolid(world, c.x, c.z - 2) + 1;
            gm.Player.Teleport(new Vector3(c.x + 0.5f, standY + 0.01f, c.z - 2 + 0.5f));
            NetStats.Reset();
            yield return new WaitForSeconds(4f);   // the host loads the chunks around the client
            Debug.Log("[MPTest] TRAFFIC in the first 4 s far away: " + NetStats.Report());
            NetStats.Reset();
            NetClient.SendAct(ActKind.Break, c, c + Vector3Int.up, false);
            yield return MeasureDrop(c + new Vector3(0.5f, 0.5f, 0.5f), "260 blocks from the host");
            Debug.Log("[MPTest] TRAFFIC while the drop fell: " + NetStats.Report());
            Check(Smooth, "the drop falls smoothly 260 blocks from the host (" + LastDrop.moves + " drawn steps)");

            // Walk on into new land (the host has to make these chunks while the client walks), 5 blocks a second.
            Vector3 from = gm.Player.transform.position;
            float walkStart = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - walkStart < 12f)
            {
                float x = from.x + (Time.realtimeSinceStartup - walkStart) * 5f;
                int top = TopSolid(world, Mathf.FloorToInt(x), Mathf.FloorToInt(from.z));
                gm.Player.Teleport(new Vector3(x, top + 1.01f, from.z));
                yield return null;
            }
            yield return new WaitForSeconds(1f);
            yield return Fight(world, inv);
            yield return BoltTest();
            yield return WorkshopTest();
        }

        /// <summary>Samples where the drop is drawn every frame while it falls and logs how smooth that was.</summary>
        IEnumerator MeasureDrop(Vector3 at, string label)
        {
            float wait = Time.realtimeSinceStartup + 5f;
            Vector3 pos = default;
            while (!DroppedItems.DrawnNear(at, 2.5f, out pos) && Time.realtimeSinceStartup < wait) yield return null;
            if (!DroppedItems.DrawnNear(at, 2.5f, out pos)) { Fail("a drop appeared " + label); yield break; }
            float start = Time.realtimeSinceStartup, lastMove = start;
            int frames = 0, moves = 0, movingFrames = 0, lastMoveFrame = -1;
            float maxStep = 0f, maxSpeed = 0f;
            Vector3 last = pos;
            double lastAt = DroppedItems.DrawnAt; string worst = ""; float byFrame = 0f;
            while (Time.realtimeSinceStartup - start < 1.5f)
            {
                yield return null;
                if (!DroppedItems.DrawnNear(at, 2.5f, out pos)) break;
                frames++;
                float step = (pos - last).magnitude;
                // By the time between the two drawings, not by the length of the frame: a hitch inside a frame is not in its length yet, and a drop that flies to you (11 m/s) is further by then.
                float took = (float)(DroppedItems.DrawnAt - lastAt), speed = step / Mathf.Max(took, 1f / 60f);
                if (step > 0.0005f)
                {
                    moves++; lastMove = Time.realtimeSinceStartup; lastMoveFrame = frames;
                    if (step > maxStep) { maxStep = step; worst = $"{took * 1000f:0.0} ms between the drawings, a frame of {Time.unscaledDeltaTime * 1000f:0.0} ms"; }
                    maxSpeed = Mathf.Max(maxSpeed, speed); byFrame = Mathf.Max(byFrame, step / Mathf.Max(Time.unscaledDeltaTime, 1f / 60f));
                }
                last = pos; lastAt = DroppedItems.DrawnAt;
            }
            movingFrames = lastMoveFrame + 1;
            LastDrop = (moves, maxSpeed, movingFrames, movingFrames > 0 ? moves / (float)movingFrames : 0f);
            Debug.Log($"[MPTest] DROP {label}: {frames} frames, the drawn position changed in {moves} of them ({LastDrop.share:P0} of the frames while it fell), biggest jump {maxStep:0.000} m ({worst}), top speed {maxSpeed:0.0} m/s (by the frame {byFrame:0.0}), moving for {lastMove - start:0.00} s, drawn {DroppedItems.Lead:0.000} s after the last update");
        }

        (int moves, float maxSpeed, int frames, float share) LastDrop;
        // No big jump, and drawn somewhere new on most frames (a slow game) or on very many (a fast one). Before the fix: 1 or 2 jumps of 0.3 to 0.6 m.
        // By speed, not by the size of a step: with ten games on one computer a frame is long, and so is an honest step in it.
        bool Smooth => LastDrop.maxSpeed < 15f && LastDrop.moves >= Mathf.Min(4, LastDrop.frames - 1) && LastDrop.moves >= 2 && (LastDrop.share > 0.6f || LastDrop.moves >= 100);


        static string MobsFile => Path.Combine(Dir, "mobs.txt");

        /// <summary>What lies about and where, for the log.</summary>
        string AllDrops()
        {
            var all = new List<(int id, ItemStack stack, Vector3 pos)>();
            DroppedItems.Near(gm.Player.transform.position, 60f, all);
            return string.Join("; ", all.Select(d => $"{(ItemId)d.stack.id} x{d.stack.count} at {d.pos}"));
        }

        /// <summary>
        /// Far from the host: the host builds a small stone yard here with a goblin warrior and a chicken. The goblin must
        /// come after the client (the nearest player), hurt it, and the client kills both through the host; the chicken's
        /// meat lands on the ground where the client can see and pick it up.
        /// </summary>
        IEnumerator Fight(VoxelWorld world, Inventory inv)
        {
            var feet = gm.Player.transform.position;
            var c = new Vector3Int(Mathf.FloorToInt(feet.x), Mathf.FloorToInt(feet.y + 0.2f), Mathf.FloorToInt(feet.z));
            File.WriteAllText(MobsFile, c.x + ";" + c.y + ";" + c.z);
            arenaCentre = c;
            yield return Until(() => world.GetBlock(c.x + 6, c.y - 1, c.z + 6) == BlockType.Stone && world.GetBlock(c.x - 6, c.y - 1, c.z - 6) == BlockType.Stone, 10f);
            gm.Player.Teleport(c + new Vector3(0.5f, 0.01f, 0.5f));

            Goblin goblin = null;
            Chicken chicken = null;
            yield return Until(() => (goblin = Goblin.All.FirstOrDefault(g => g != null && g.Remote)) != null &&
                                     (chicken = Chicken.All.Where(x => x != null && x.Remote).OrderBy(x => (x.transform.position - (c + new Vector3(-2.5f, 0f, 3.5f))).sqrMagnitude).FirstOrDefault()) != null, 10f);
            Check(goblin != null && chicken != null, "client sees a goblin and a chicken far from the host");
            if (goblin == null || chicken == null) yield break;
            int goblinId = goblin.NetId, chickenId = chicken.NetId;
            // Looked up by number each time: the copy shown here belongs to this game, the goblin to the host.
            Goblin G() => Goblin.All.FirstOrDefault(g => g != null && g.Remote && g.NetId == goblinId);
            Chicken C() => Chicken.All.FirstOrDefault(x => x != null && x.Remote && x.NetId == chickenId);

            float startDist = Vector3.Distance(goblin.transform.position, gm.Player.transform.position);
            yield return Until(() => (goblin = G()) != null && Vector3.Distance(goblin.transform.position, gm.Player.transform.position) < 2.2f, 10f);
            Check((goblin = G()) != null && Vector3.Distance(goblin.transform.position, gm.Player.transform.position) < 2.2f,
                $"the goblin chases the client (from {startDist:0.0} blocks away)");
            yield return Until(() => gm.Player.Health.Current < PlayerHealth.Max, 6f);
            Check(gm.Player.Health.Current < PlayerHealth.Max, "the goblin hurt the client (health " + gm.Player.Health.Current + " of " + PlayerHealth.Max + ")");
            gm.Player.Health.SetCurrent(PlayerHealth.Max);   // two of its blows kill, and the rest of this check needs you alive

            // Kill it with the sword the host gave us.
            yield return Until(() => inv.CountOf((ushort)ItemId.IronSword) > 0, 5f);
            Select(inv, (ushort)ItemId.IronSword);
            float end = Time.realtimeSinceStartup + 10f;
            while ((goblin = G()) != null && Time.realtimeSinceStartup < end)
            {
                var to = goblin.transform.position - gm.Player.transform.position;
                if (to.magnitude > 2.5f) gm.Player.Teleport(goblin.transform.position - to.normalized * 1.5f);   // pushed back by its hits
                NetClient.SendAct(ActKind.HitMob, new Vector3Int(goblin.NetId, 0, 0), Vector3Int.zero, false);
                yield return new WaitForSeconds(0.5f);
                if (!gm.Dead) gm.Player.Health.SetCurrent(PlayerHealth.Max);
            }
            Check((goblin = G()) == null && !gm.Dead, "client killed the goblin and lives");

            // And the chicken: two hits.
            int meat = inv.CountOf((ushort)ItemId.RawChicken);
            yield return Until(() => (chicken = C()) == null || NetClient.Instance.MobCount > 0, 1f);
            Vector3 lastSeen = (chicken = C()) != null ? chicken.transform.position : Vector3.zero;
            end = Time.realtimeSinceStartup + 10f;
            while ((chicken = C()) != null && Time.realtimeSinceStartup < end)
            {
                lastSeen = chicken.transform.position;
                gm.Player.Teleport(Beside(world, lastSeen));
                yield return new WaitForSeconds(0.2f);
                if ((chicken = C()) == null) break;
                NetClient.SendAct(ActKind.HitMob, new Vector3Int(chicken.NetId, 1, 0), Vector3Int.zero, false);
                // It runs away: follow it with the eyes to where it falls.
                for (float until = Time.time + 0.5f; Time.time < until && (chicken = C()) != null;) { lastSeen = chicken.transform.position; yield return null; }
            }
            Check((chicken = C()) == null && lastSeen != Vector3.zero, "client killed the chicken it saw");
            // The meat lands where it died (the goblin's loot may lie close by too): look there, then walk over it.
            Vector3 drop = default;
            yield return Until(() => DroppedItems.DrawnNear(lastSeen, 1.5f, out drop) || inv.CountOf((ushort)ItemId.RawChicken) > meat, 5f);
            Check(DroppedItems.DrawnNear(lastSeen, 1.5f, out drop) || inv.CountOf((ushort)ItemId.RawChicken) > meat, "the chicken's meat lies on the ground where the client sees it");
            end = Time.realtimeSinceStartup + 8f;
            while (inv.CountOf((ushort)ItemId.RawChicken) <= meat && Time.realtimeSinceStartup < end)
            {
                if (DroppedItems.DrawnNear(lastSeen, 2f, out drop)) gm.Player.Teleport(drop + new Vector3(0f, 0.01f, 0f));
                Debug.Log($"[MPTest] looking for the meat: chicken died near {lastSeen}, nearest drop {(DroppedItems.DrawnNear(lastSeen, 2f, out var dd) ? dd.ToString() : "none")}, standing at {gm.Player.transform.position}, {DroppedItems.Count} drops here: {AllDrops()}");
                yield return new WaitForSeconds(0.5f);
            }
            Check(inv.CountOf((ushort)ItemId.RawChicken) > meat, "client picked up the meat (" + inv.CountOf((ushort)ItemId.RawChicken) + ")");

            // The goat: a copy of the host's, killed through the host.
            Animal Goat() => Animal.All.FirstOrDefault(x => x != null && x.Remote && x.Kind == AnimalKind.Goat && Vector3.Distance(x.transform.position, hostYard) < 30f);
            hostYard = gm.Player.transform.position;
            yield return Until(() => Goat() != null, 3f);
            Check(Goat() != null, "client sees the host's goat");
            int goatId = Goat() != null ? Goat().NetId : 0;
            Animal Same() => Animal.All.FirstOrDefault(x => x != null && x.NetId == goatId);
            end = Time.realtimeSinceStartup + 12f;
            while (goatId != 0 && Same() != null && Time.realtimeSinceStartup < end)
            {
                gm.Player.Teleport(Beside(world, Same().transform.position));
                yield return new WaitForSeconds(0.2f);
                NetClient.SendAct(ActKind.HitMob, new Vector3Int(goatId, 3, 0), Vector3Int.zero, false);
                yield return new WaitForSeconds(0.4f);
            }
            Check(goatId != 0 && Same() == null, "client killed the goat");

            // Two pigs: the client feeds both and sees their baby.
            Select(inv, (ushort)ItemId.Berries);
            int berries = inv.CountOf((ushort)ItemId.Berries);
            yield return new WaitForSeconds(0.5f);   // the host learns what is in hand
            // Only the two the host put in the yard: wild pigs can live near it, too far apart to find each other.
            bool InYard(Animal x) => x != null && x.Remote && x.Kind == AnimalKind.Pig && Vector3.Distance(x.transform.position, arenaCentre) < 20f;
            var pigs = Animal.All.Where(InYard).OrderBy(x => Vector3.Distance(x.transform.position, arenaCentre)).Take(2).Select(x => x.NetId).ToArray();
            Check(pigs.Length == 2, "client sees the two pigs of the yard (" + string.Join(", ", pigs) + ")");
            int soundsBefore = NetStats.CountOf(Msg.Sound);
            foreach (int id in pigs)
            {
                var pig = Animal.All.FirstOrDefault(x => x != null && x.NetId == id);
                if (pig == null) continue;
                gm.Player.Teleport(Beside(world, pig.transform.position));
                yield return new WaitForSeconds(0.3f);
                NetClient.SendAct(ActKind.FeedMob, new Vector3Int(pig.NetId, 0, 0), Vector3Int.zero, false);
                yield return new WaitForSeconds(0.3f);
            }
            bool Piglet() => Animal.All.Any(x => InYard(x) && x.transform.localScale.x < 0.9f);
            yield return Until(() => Piglet() && inv.CountOf((ushort)ItemId.Berries) == berries - 2, 10f);   // they may have to walk up to each other
            Check(Piglet(), "client fed two pigs and sees their baby");
            Check(berries >= 2 && inv.CountOf((ushort)ItemId.Berries) == berries - 2, $"feeding took two berries ({berries} -> {inv.CountOf((ushort)ItemId.Berries)})");
            Check(NetStats.CountOf(Msg.Sound) >= soundsBefore + 2, $"client hears its own feeding ({NetStats.CountOf(Msg.Sound) - soundsBefore} sounds)");
            Select(inv, (ushort)ItemId.IronSword);
        }

        /// <summary>A step beside an animal, on the side with ground to stand on: one that ran to the edge of a cave took the client down with it.</summary>
        static Vector3 Beside(VoxelWorld world, Vector3 at)
        {
            foreach (var side in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
            {
                var p = at + side * 1.2f + Vector3.up * 0.01f;
                int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y), z = Mathf.FloorToInt(p.z);
                if (BlockInfo.IsSolid(world.GetBlock(x, y - 1, z)) && !BlockInfo.IsSolid(world.GetBlock(x, y, z)) && !BlockInfo.IsSolid(world.GetBlock(x, y + 1, z))) return p;
            }
            return at + Vector3.up * 0.01f;
        }

        Vector3 hostYard;

        // Host side of the fight.
        Goblin testGoblin;
        bool arena, sawHunt, sawHurt;
        Vector3Int hostArena;

        void HostFight(PlayerState p)
        {
            if (p == null) return;
            if (!arena && File.Exists(MobsFile))
            {
                arena = true;
                var f = File.ReadAllText(MobsFile).Split(';');
                var c = new Vector3Int(int.Parse(f[0]), int.Parse(f[1]), int.Parse(f[2]));
                hostArena = c;
                var world = gm.World;
                world.BeginBatch();
                for (int dx = -6; dx <= 6; dx++)
                    for (int dz = -6; dz <= 6; dz++)
                    {
                        world.SetBlock(c.x + dx, c.y - 1, c.z + dz, BlockType.Stone);
                        for (int dy = 0; dy < 4; dy++) world.SetBlock(c.x + dx, c.y + dy, c.z + dz, BlockType.Air);
                    }
                // No holes right beside it: the chicken runs to the edge, and its meat (and the client after it) fell into a cave.
                for (int dx = -10; dx <= 10; dx++)
                    for (int dz = -10; dz <= 10; dz++)
                    {
                        if (BlockInfo.IsSolid(world.GetBlock(c.x + dx, c.y - 1, c.z + dz))) continue;
                        world.SetBlock(c.x + dx, c.y - 1, c.z + dz, BlockType.Stone);
                        world.ForgetEdit(c.x + dx, c.y - 1, c.z + dz);   // as untouched land: the quarry refuses player edits
                    }
                world.EndBatch();
                testGoblin = Goblin.Spawn(GoblinKind.Warrior, c + new Vector3(5.5f, 0.01f, 0.5f));
                Chicken.Spawn(c + new Vector3(-2.5f, 0f, 3.5f), 77);
                Animal.Spawn(AnimalKind.Goat, c + new Vector3(-3.5f, 0f, -3.5f));
                Animal.Spawn(AnimalKind.Pig, c + new Vector3(3.5f, 0f, -3.5f));
                Animal.Spawn(AnimalKind.Pig, c + new Vector3(3.5f, 0f, -1.5f));
                p.Inventory.Add(ItemStack.Of(ItemId.Berries, 6));
                p.Inventory.Add(ItemStack.Of(ItemId.IronSword, 1));
                Pass("host built a yard with a goblin and a chicken next to the far client");
            }
            if (!arena || p == null) return;
            float hostDist = Vector3.Distance(testGoblin != null ? testGoblin.transform.position : Vector3.zero, gm.Player.transform.position);
            if (!sawHunt && testGoblin != null && testGoblin.Hunting && Vector3.Distance(testGoblin.transform.position, p.Position) < 2.5f)
            { sawHunt = true; Pass($"the host's goblin goes after the client, the nearest player (the host is {hostDist:0} blocks away)"); }
            if (!sawHurt && p.Health < PlayerHealth.Max) { sawHurt = true; Pass("the host took health off the client (" + p.Health + ")"); }
            if (!boltsFired && File.Exists(BoltsFile)) { boltsFired = true; StartCoroutine(HostBolts(p, hostArena)); }
            if (!workshop && File.Exists(WorkshopFile)) { workshop = true; StartCoroutine(HostWorkshop(hostArena)); }
            if (boltsFired && !sawBoltHurt && p.Health < healthBeforeBolts) { sawBoltHurt = true; Pass("the host's bolt hurt the client (" + healthBeforeBolts + " -> " + p.Health + ")"); }
        }

        // ---- crossbow bolts ---------------------------------------------------------------------------

        static string BoltsFile => Path.Combine(Dir, "bolts.txt");
        Vector3Int arenaCentre;
        static readonly Vector3 BoltFrom = new Vector3(5.5f, 1.3f, 0.5f);   // from the yard's middle

        /// <summary>
        /// The host shoots two bolts at the client standing in the yard: one aimed at its chest, one 2.5 blocks to the side.
        /// What the client draws must match what the host decided: the first is seen reaching the client and vanishing
        /// there as the hit lands, the second never comes close and does no harm.
        /// </summary>
        IEnumerator BoltTest()
        {
            gm.Player.Teleport(arenaCentre + new Vector3(0.5f, 0.01f, 0.5f));
            if (!gm.Dead) gm.Player.Health.SetCurrent(PlayerHealth.Max);   // healed after the goblin: this checks what is seen, not the balance
            yield return new WaitForSeconds(1.5f);
            var start = gm.Player.transform.position;
            Check(!gm.Dead, "client is alive when the bolts fly");   // a dead friend can't be hit or open anything
            File.WriteAllText(BoltsFile, "go");
            var seen = new Dictionary<int, (float closest, Vector3 last, float gone)>();
            var frame = new Dictionary<int, float>();   // how long the frame was in which it vanished
            var hurt = new List<float>();
            int hp = gm.Player.Health.Current;
            float end = Time.realtimeSinceStartup + 7f;
            Vector3 from = arenaCentre + BoltFrom;
            float before = 0f;
            while (Time.realtimeSinceStartup < end)
            {
                var feet = gm.Player.transform.position;
                var live = new HashSet<int>();
                foreach (var b in NetClient.Instance.Bolts)
                {
                    if (b == null) continue;
                    live.Add(b.NetId);
                    var p = b.transform.position;
                    if (!seen.TryGetValue(b.NetId, out var s)) { if ((p - from).magnitude > 6f) continue; s = (float.MaxValue, p, -1f); }
                    seen[b.NetId] = (Mathf.Min(s.closest, BodyDistance(p, feet)), p, -1f);
                }
                foreach (var id in new List<int>(seen.Keys))
                    if (!live.Contains(id) && seen[id].gone < 0f) { seen[id] = (seen[id].closest, seen[id].last, Time.realtimeSinceStartup); frame[id] = Mathf.Max(Time.unscaledDeltaTime, before); }
                if (gm.Player.Health.Current < hp) hurt.Add(Time.realtimeSinceStartup);
                hp = gm.Player.Health.Current;
                before = Time.unscaledDeltaTime;
                yield return null;
            }
            var ids = new List<int>(seen.Keys);
            ids.Sort();
            Check(ids.Count >= 2, "client saw both bolts fly (" + ids.Count + ")");
            if (ids.Count < 2) yield break;
            var hit = seen[ids[0]];
            var miss = seen[ids[1]];
            Debug.Log($"[MPTest] BOLT aimed at the client: closest {hit.closest:0.00} m, last drawn {hit.last}, gone after {(hit.gone > 0 ? "yes" : "no")}; hurt {hurt.Count}x" +
                      (hurt.Count > 0 && hit.gone > 0 ? $", hurt {(hurt[0] - hit.gone) * 1000f:0} ms after it vanished" : ""));
            Debug.Log($"[MPTest] BOLT aimed beside the client: closest {miss.closest:0.00} m");
            // The spot where it ends is in the body, but it is gone before that frame is on the screen: the last one seen is up to a frame of flight (24 m/s) short.
            float flight = 24f * Mathf.Min(frame.TryGetValue(ids[0], out float f) ? f : 0f, 0.1f);
            Debug.Log($"[MPTest] BOLT vanished in a frame of {flight / 24f * 1000f:0} ms, {flight:0.00} m of flight");
            Check(hit.closest < 0.3f + flight && hit.gone > 0f && hurt.Count >= 1 && Mathf.Abs(hurt[0] - hit.gone) < 0.15f,
                "the bolt that hit the client is seen reaching it, vanishing there as the hit lands");
            Check(miss.closest > 1.5f && hurt.Count == 1, "the bolt that missed is seen missing, and does no harm");
        }

        /// <summary>How far a point is from the player's body box (0 inside it).</summary>
        static float BodyDistance(Vector3 p, Vector3 feet)
        {
            float dx = Mathf.Max(0f, Mathf.Abs(p.x - feet.x) - 0.35f), dz = Mathf.Max(0f, Mathf.Abs(p.z - feet.z) - 0.35f);
            float dy = p.y < feet.y ? feet.y - p.y : Mathf.Max(0f, p.y - feet.y - 1.85f);
            return Mathf.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        // Host side: fire the two bolts when the client asks.
        bool boltsFired, sawBoltHurt;
        int healthBeforeBolts;

        IEnumerator HostBolts(PlayerState p, Vector3Int c)
        {
            Vector3 from = c + BoltFrom;
            healthBeforeBolts = p.Health;
            Debug.Log($"[MPTest] bolts: friend at {p.Position}, health {p.Health}, dead {p.Dead}, dev {p.DevMode}");
            Vector3 aim = p.Position + Vector3.up * 1.1f - from;
            aim += Vector3.up * aim.magnitude * 0.04f;
            Bolt.Fire(from, aim.normalized * 24f, 5);
            yield return new WaitForSeconds(1.5f);
            Vector3 beside = p.Position + new Vector3(0f, 1.1f, 2.5f) - from;
            beside += Vector3.up * beside.magnitude * 0.04f;
            Bolt.Fire(from, beside.normalized * 24f, 5);
            Pass("host fired a bolt at the client and one beside it");
        }

        // ---- machines and liquids ---------------------------------------------------------------------

        static string WorkshopFile => Path.Combine(Dir, "workshop.txt");
        static string LevelsFile => Path.Combine(Dir, "levels.txt");
        static string GridFile => Path.Combine(Dir, "grid.txt");   // the host's grid monitor report, for the client to compare
        // Where things stand in the yard (from its middle).
        static readonly Vector3Int ItemCrateA = new Vector3Int(-5, 0, -4), ItemPump = new Vector3Int(-4, 0, -4), ItemGen = new Vector3Int(-4, 0, -5), ItemCrateB = new Vector3Int(3, 0, -4);
        static readonly Vector3Int TankA = new Vector3Int(-5, 0, 4), FluidPumpAt = new Vector3Int(-4, 0, 4), FluidGen = new Vector3Int(-4, 0, 5), TankB = new Vector3Int(3, 0, 4);
        static readonly Vector3Int GrinderAt = new Vector3Int(5, 0, 0), CrankAt = new Vector3Int(5, 1, 0), AnvilAt = new Vector3Int(-5, 0, 0);
        static readonly Vector3Int QuarryAt = new Vector3Int(0, 0, 6), QuarryBattery = new Vector3Int(1, 0, 6), WaterAt = new Vector3Int(3, 0, -1);
        // A grid monitor on its own network: a battery beside it, a furnace on top of it, a solar panel on the battery.
        static readonly Vector3Int MonitorAt = new Vector3Int(-2, 0, 6), GridBattery = new Vector3Int(-3, 0, 6), GridFurnace = new Vector3Int(-2, 1, 6), GridSolar = new Vector3Int(-3, 1, 6);

        /// <summary>
        /// The host builds a small workshop in the far yard: an item pipe line and a fluid pipe line (each with a pump and
        /// a generator), a crank on a grinder it keeps turning, an anvil it keeps striking, a quarry with a battery and a
        /// water source that flows over the floor. The client, standing in the middle, must see all of it working.
        /// </summary>
        IEnumerator WorkshopTest()
        {
            var c = arenaCentre;
            gm.Player.Teleport(c + new Vector3(0.5f, 0.01f, 0.5f));
            NetStats.Reset();
            File.WriteAllText(WorkshopFile, "go");
            var m = Machines.Instance;
            int strikesBefore = AnvilView.Shown;
            bool items = false, itemsMove = false, fluid = false, crank = false, anvil = false, rig = false, quarryWorks = false, hum = false;
            Vector3 firstItem = default;
            float crankStart = -1f;
            int quarryCursor = int.MinValue;
            float end = Time.realtimeSinceStartup + 20f;
            while (Time.realtimeSinceStartup < end && !(itemsMove && fluid && crank && anvil && rig && quarryWorks && hum))
            {
                // The item pump needs no power since the pipes update, so its generator idles: the pump itself is what hums.
                var burner = m.Get(c + ItemPump);
                if (burner != null && SoundManager.LoopFor(burner) >= 0) hum = true;
                if (m.FirstPipeItem(out var pos))
                {
                    if (!items) { items = true; firstItem = pos; }
                    else if ((pos - firstItem).magnitude > 0.5f) itemsMove = true;
                }
                var pump = m.Get(c + FluidPumpAt);
                var tank = m.Get(c + TankB);
                if (!fluid && pump != null && pump.Running && m.FluidVertices > 0 && tank != null && tank.FluidAmount > 0f) fluid = true;
                var ck = m.Get(c + CrankAt);
                if (ck != null && ck.CrankArm != null)
                {
                    if (crankStart < 0f) crankStart = ck.Progress;
                    else if (ck.Progress != crankStart) crank = true;
                }
                if (AnvilView.Shown > strikesBefore + 1) anvil = true;
                var qe = m.Get(c + QuarryAt);
                if (qe?.Quarry != null)
                {
                    if (qe.Quarry.Rig != null) rig = true;
                    if (quarryCursor == int.MinValue) quarryCursor = qe.Quarry.Cursor + qe.Quarry.Layer * 1000;
                    else if (qe.Quarry.Moving && qe.Quarry.Cursor + qe.Quarry.Layer * 1000 != quarryCursor) quarryWorks = true;
                }
                yield return null;
            }
            Check(itemsMove, "client sees items moving through the host's pipes" + (items ? "" : " (none seen)"));
            Check(fluid, "client sees the fluid pump run and water in its pipes and tank");
            Check(hum, "client hears the item pump hum");
            Check(crank, "client sees the crank turning");
            Check(anvil, "client sees the anvil being struck (" + (AnvilView.Shown - strikesBefore) + " strikes)");
            Check(rig, "client sees the quarry rig");
            Check(quarryWorks, "client sees the quarry working (moving on block by block)");

            // Flowing water: the client's levels match the host's latest picture (taken every second while it spreads).
            int same = 0, total = 0, lowered = 0;
            float until = Time.realtimeSinceStartup + 12f;
            while (Time.realtimeSinceStartup < until)
            {
                yield return new WaitForSeconds(0.5f);
                string[] lines;
                try { lines = File.Exists(LevelsFile) ? File.ReadAllLines(LevelsFile) : new string[0]; }
                catch (IOException) { continue; }   // the host is writing it
                same = total = lowered = 0;
                foreach (var line in lines)
                {
                    var f = line.Split(';');
                    if (f.Length < 4) continue;
                    int x = int.Parse(f[0]), y = int.Parse(f[1]), z = int.Parse(f[2]), raw = int.Parse(f[3]);
                    total++;
                    if (LiquidSystem.LevelAt(x, y, z) == raw) same++;
                    if (raw != 0) lowered++;
                }
                if (total >= 4 && lowered >= 3 && same == total) break;
            }
            Check(total >= 4 && lowered >= 3 && same == total, $"flowing water stands as high on the client as on the host ({same} of {total} cells, {lowered} flowing)");
            yield return GridMonitorTest(c);
            Debug.Log("[MPTest] TRAFFIC with the workshop running: " + NetStats.Report());
            File.Delete(WorkshopFile);   // the host stops turning and striking
        }

        /// <summary>
        /// The client opens the host's grid monitor: it must show the same numbers as the host's (the host writes its report
        /// to GridFile), add up to its own grid line, and keep updating while the furnace draws the battery down.
        /// </summary>
        IEnumerator GridMonitorTest(Vector3Int c)
        {
            var m = Machines.Instance;
            var at = c + MonitorAt;
            NetClient.SendAct(ActKind.UseOrPlace, at, at + Vector3Int.back, false);
            yield return Until(() => gm.Screen == UiScreen.Machine && gm.ScreenEntity?.Type == BlockType.GridMonitor, 5f);
            if (gm.ScreenEntity?.Type != BlockType.GridMonitor) { Fail("the host opened the grid monitor for the client"); yield break; }
            var e = gm.ScreenEntity;
            yield return Until(() => m.GridReportFor(e, true) != null && m.GridReportFor(e, true).consumers.Count > 0, 5f);
            var mine = m.GridReportFor(e, true);
            if (mine == null) { Fail("the client gets the host's grid monitor report"); yield break; }
            Pass("the client gets the host's grid monitor report");
            bool same = false;
            string why = "no host report";
            float until = Time.realtimeSinceStartup + 8f;
            while (!same && Time.realtimeSinceStartup < until)
            {
                yield return new WaitForSeconds(0.25f);
                GridReport host = null;
                try { if (File.Exists(GridFile)) host = JsonUtility.FromJson<GridReport>(File.ReadAllText(GridFile)); }
                catch (IOException) { continue; }
                catch (System.ArgumentException) { continue; }   // caught it half written
                if (host == null) continue;
                mine = m.GridReportFor(e, true);
                same = SameGrid(mine, host, out why);
            }
            Check(same, "client's grid monitor shows the host's values: " + why);
            Check(Mathf.Abs(mine.ProducedW - mine.supplyW) < 1f && Mathf.Abs(mine.UsedW - mine.deliveredW) < 1f && Mathf.Abs(mine.HeldWh - mine.storedWh) < 0.05f,
                $"client's grid monitor totals match its grid line (made {mine.ProducedW:0}/{mine.supplyW:0} W, used {mine.UsedW:0}/{mine.deliveredW:0} W, stored {mine.HeldWh:0.00}/{mine.storedWh:0.00} Wh)");
            float before = mine.storedWh;
            yield return new WaitForSeconds(2f);
            float after = m.GridReportFor(e, true).storedWh;
            Check(after < before - 0.05f, $"client's grid monitor updates live (battery {before:0.00} -> {after:0.00} Wh in 2 s)");
            gm.SetInventoryOpen(false);
            yield return new WaitForSeconds(0.3f);
        }

        /// <summary>Same machines, same lines; numbers within what changes in half a second (the battery drains, the sun moves).</summary>
        static bool SameGrid(GridReport a, GridReport b, out string why)
        {
            bool Close(float x, float y, float abs) => Mathf.Abs(x - y) <= abs + 0.02f * Mathf.Abs(y);
            string Lines(List<GridEntry> l) => string.Join(",", l.Select(g => (BlockType)g.type + "x" + g.count));
            why = $"supply {a.supplyW:0}/{b.supplyW:0} W, demand {a.demandW:0}/{b.demandW:0} W, delivered {a.deliveredW:0}/{b.deliveredW:0} W, " +
                  $"stored {a.storedWh:0.00}/{b.storedWh:0.00} of {a.storageWh:0}/{b.storageWh:0} Wh, made [{Lines(a.producers)}]/[{Lines(b.producers)}], " +
                  $"stored [{Lines(a.storage)}]/[{Lines(b.storage)}], used [{Lines(a.consumers)}]/[{Lines(b.consumers)}] (client/host)";
            return a.connected == b.connected && a.storageWh == b.storageWh && a.capacityW == b.capacityW &&
                   Lines(a.producers) == Lines(b.producers) && Lines(a.storage) == Lines(b.storage) && Lines(a.consumers) == Lines(b.consumers) &&
                   Close(a.supplyW, b.supplyW, 1f) && Close(a.demandW, b.demandW, 1f) && Close(a.deliveredW, b.deliveredW, 1f) &&
                   Close(a.storedWh, b.storedWh, 0.5f) && a.consumers.Count > 0 && a.storage.Count > 0;
        }

        // Host side.
        bool workshop;
        int hostCrateBStart = -1;
        bool sawItemsArrive, sawQuarryMine;

        IEnumerator HostWorkshop(Vector3Int c)
        {
            var world = gm.World;
            var m = Machines.Instance;
            void Put(Vector3Int at, BlockType t) => world.SetBlock(c.x + at.x, c.y + at.y, c.z + at.z, t);
            BlockEntity Get(Vector3Int at) => m.Get(c + at);
            Put(ItemCrateA, BlockType.Crate); Put(ItemPump, BlockType.ItemPump); Put(ItemGen, BlockType.Generator);
            for (int x = ItemPump.x + 1; x < ItemCrateB.x; x++) Put(new Vector3Int(x, 0, ItemPump.z), BlockType.TransportPipe);
            Put(ItemCrateB, BlockType.Crate);
            Get(ItemCrateA).Slots[0] = ItemStack.Of(ItemId.IronIngot, 64);
            Get(ItemGen).Slots[0] = ItemStack.Of(ItemId.Coal, 32);
            Get(ItemPump).Interval = 0.5f;
            Put(TankA, BlockType.FluidTank); Put(FluidPumpAt, BlockType.FluidPump); Put(FluidGen, BlockType.Generator);
            for (int x = FluidPumpAt.x + 1; x < TankB.x; x++) Put(new Vector3Int(x, 0, FluidPumpAt.z), BlockType.FluidPipe);
            Put(TankB, BlockType.FluidTank);
            Get(TankA).Fluid = BlockType.Water; Get(TankA).FluidAmount = Machines.TankLitres;
            Get(FluidGen).Slots[0] = ItemStack.Of(ItemId.Coal, 32);
            Put(GrinderAt, BlockType.Grinder); Put(CrankAt, BlockType.Crank);
            Put(AnvilAt, BlockType.Anvil);
            Put(QuarryAt, BlockType.Quarry); Put(QuarryBattery, BlockType.BatteryBox);
            Get(QuarryBattery).Energy = Machines.BatteryWh;
            // The land in front of the quarry may hold plants, trees or a pond it may not take: clear those first (as
            // untouched land, not player edits, which a quarry also refuses), then survey.
            var qe = Get(QuarryAt);
            var area = Quarry.Survey(world, c + QuarryAt, Vector3Int.forward);
            world.BeginBatch();
            for (int i = 0; i < Quarry.Cells; i++)
            {
                var col = area.Cell(i);
                for (int y = Chunk.H - 1; y >= area.Bottom[i]; y--)
                {
                    var t = world.GetBlock(col.x, y, col.z);
                    if (t == BlockType.Air || Quarry.Allowed(t) || t == BlockType.Stone || t == BlockType.HardStone || t == BlockType.OilStone || BlockInfo.IsOre(t)) continue;
                    world.SetBlock(col.x, y, col.z, BlockType.Air);
                    world.ForgetEdit(col.x, y, col.z);
                }
            }
            world.EndBatch();
            qe.Quarry = Quarry.Survey(world, c + QuarryAt, Vector3Int.forward);
            qe.Quarry.Started = true;
            LiquidSystem.Instance.PlaceSource(c.x + WaterAt.x, c.y + WaterAt.y, c.z + WaterAt.z, BlockType.Water);
            Put(MonitorAt, BlockType.GridMonitor); Put(GridBattery, BlockType.BatteryBox); Put(GridFurnace, BlockType.ElectricFurnace); Put(GridSolar, BlockType.SolarPanel);
            Get(GridBattery).Energy = Machines.BatteryWh;
            Get(GridFurnace).Slots[0] = ItemStack.Of(ItemId.CopperOreChunk, 64);
            Pass("host built pipes, pumps, a crank, an anvil, a quarry and a water source next to the client");

            var hammer = new Inventory();
            hammer.Slots[0] = ItemStack.Of(ItemId.Hammer, 1);
            hammer.Selected = 0;
            var anvil = Get(AnvilAt);
            float levelsAt = Time.realtimeSinceStartup + 4f;
            bool levelsWritten = false;
            for (float t = 0f; t < 60f && File.Exists(WorkshopFile); t += 0.4f)
            {
                m.TurnCrank(c + CrankAt);
                CrankView.Turned(Get(CrankAt));
                if (anvil.Slots[0].IsEmpty || Anvil.Plate(anvil.Slots[0].id) == ItemId.None) { anvil.Slots[0] = ItemStack.Of(ItemId.IronIngot, 1); anvil.Progress = 0; }
                else Anvil.Strike(anvil, hammer, true, out _);
                var crateB = Get(ItemCrateB);
                if (!sawItemsArrive && crateB != null && crateB.Slots.Any(s => s.id == (ushort)ItemId.IronIngot)) { sawItemsArrive = true; Pass("the host's pipe line delivers"); }
                if (!sawQuarryMine && qe.Quarry.Mined > 0) { sawQuarryMine = true; Pass("the host's quarry mines (" + qe.Quarry.Status + ")"); }
                try { File.WriteAllText(GridFile, JsonUtility.ToJson(m.BuildGridReport(Get(MonitorAt), true))); } catch (IOException) { }   // the client is reading it
                if (Time.realtimeSinceStartup > levelsAt)   // a fresh picture of the water every second
                {
                    levelsAt = Time.realtimeSinceStartup + 1f;
                    if (!levelsWritten) Debug.Log("[MPTest] host quarry: " + qe.Quarry.Status + ", mined " + qe.Quarry.Mined + "; source now " + world.GetBlock(c.x + WaterAt.x, c.y + WaterAt.y, c.z + WaterAt.z) + ", liquid queue " + LiquidSystem.Instance.Queued);
                    levelsWritten = true;
                    var lines = new List<string>();
                    for (int dz = -6; dz <= 6; dz++)
                        for (int dx = -6; dx <= 6; dx++)
                        {
                            int x = c.x + dx, y = c.y, z = c.z + dz;
                            if (world.GetBlock(x, y, z) == BlockType.Water) lines.Add(x + ";" + y + ";" + z + ";" + LiquidSystem.LevelAt(x, y, z));
                        }
                    File.WriteAllLines(LevelsFile, lines);
                }
                yield return new WaitForSeconds(0.4f);
            }
        }
        static int TopSolid(VoxelWorld world, int x, int z)
        {
            for (int y = WorldSettings.Height - 1; y > 0; y--)
                if (BlockInfo.IsSolid(world.GetBlock(x, y, z))) return y;
            return 0;
        }

        static Vector3Int? FindDiggable(VoxelWorld world, int x0, int z0)
        {
            for (int r = 0; r < 40; r++)
                for (int dz = -r; dz <= r; dz++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != r) continue;
                        int x = x0 + dx, z = z0 + dz, y = TopSolid(world, x, z);
                        var t = world.GetBlock(x, y, z);
                        if ((t == BlockType.Grass || t == BlockType.Dirt || t == BlockType.Sand) && world.GetBlock(x, y + 1, z) == BlockType.Air &&
                            world.GetBlock(x, y + 2, z) == BlockType.Air && BlockInfo.IsSolid(world.GetBlock(x, y - 1, z)) &&
                            Mathf.Abs(TopSolid(world, x, z - 2) - y) <= 1)
                            return new Vector3Int(x, y, z);
                    }
            return null;
        }

        // Host: frame times while the client is near and far (the host also loads the client's chunks).
        float nearSum, farSum, nearMax, farMax;
        int nearSlow, farSlow;   // frames over 33 ms
        int nearFrames, farFrames;

        void Update()
        {
            if (Mode != "host" || NetServer.Instance == null || gm == null || !gm.InGame) return;
            var p = NetServer.Instance.Players.FirstOrDefault(x => x.Welcomed);
            if (p == null) return;
            float dt = Time.unscaledDeltaTime;
            if ((p.Position - gm.Player.transform.position).magnitude > 150f) { farFrames++; farSum += dt; farMax = Mathf.Max(farMax, dt); if (dt > 0.033f) farSlow++; }
            else { nearFrames++; nearSum += dt; nearMax = Mathf.Max(nearMax, dt); if (dt > 0.033f) nearSlow++; }
        }

        void LogFrames()
        {
            if (nearFrames > 0) Debug.Log($"[MPTest] HOST FRAMES client near: {nearFrames} frames, average {nearSum / nearFrames * 1000f:0.0} ms, slowest {nearMax * 1000f:0} ms, {nearSlow} over 33 ms");
            if (farFrames > 0) Debug.Log($"[MPTest] HOST FRAMES client far: {farFrames} frames, average {farSum / farFrames * 1000f:0.0} ms, slowest {farMax * 1000f:0} ms, {farSlow} over 33 ms");
        }

        // ---- tier 3: explosive charges against Voltite (Tier3/ExplosiveCharge.cs) ---------------------------

        static string Tier3File => Path.Combine(Dir, "tier3.txt");   // the client's blocks around the blast, for the host to compare
        /// <summary>The middle of the vein of four Voltite (x - 1 to x + 2) the host puts in the yard's floor.</summary>
        Vector3Int Vein => new Vector3Int(S.x, L - 1, S.z - 4);

        /// <summary>Every block from 3 below to 1 above the vein, 3 to each side: what both games must agree on after the blasts.</summary>
        string BlastDump(VoxelWorld world)
        {
            var b = new System.Text.StringBuilder();
            for (int y = -3; y <= 1; y++)
                for (int z = -3; z <= 3; z++)
                    for (int x = -3; x <= 4; x++)
                        b.Append(((int)world.GetBlock(Vein.x + x, Vein.y + y, Vein.z + z)).ToString("x2"));
            return b.ToString();
        }

        /// <summary>
        /// The client right-clicks two explosive charges (from the host's kit) against the host's Voltite: the host blasts
        /// them, the client sees the flash and the same blocks go, and the Voltite arrives in its own inventory.
        /// </summary>
        IEnumerator ChargeTest(VoxelWorld world, Inventory inv)
        {
            var v = Vein;
            var far = v + new Vector3Int(2, 0, 0);
            yield return Until(() => inv.CountOf((ushort)ItemId.ExplosiveCharge) == 2, 5f);
            Check(world.GetBlock(v.x, v.y, v.z) == BlockType.Voltite && world.GetBlock(far.x, far.y, far.z) == BlockType.Voltite &&
                  inv.CountOf((ushort)ItemId.ExplosiveCharge) == 2, "client's world has the host's Voltite vein, and the client 2 explosive charges");
            gm.Player.Teleport(new Vector3(S.x + 0.5f, L + 0.01f, S.z - 1.5f));
            Select(inv, (ushort)ItemId.ExplosiveCharge);
            yield return new WaitForSeconds(0.5f);   // the host learns the selected slot with the next pose

            NetClient.SendAct(ActKind.UseOrPlace, v, v + Vector3Int.up, false);
            bool flash = false;
            float end = Time.realtimeSinceStartup + 6f;
            while ((!flash || world.GetBlock(v.x, v.y, v.z) != BlockType.Air) && Time.realtimeSinceStartup < end)
            {
                if (FindObjectsByType<Blast>(FindObjectsSortMode.None).Length > 0) flash = true;
                yield return null;
            }
            Check(flash, "client sees the blast's flash");
            bool area = true;
            foreach (var d in new[] { Vector3Int.zero, Vector3Int.left, Vector3Int.right, Vector3Int.down, Vector3Int.forward, Vector3Int.back })
                if (world.GetBlock(v.x + d.x, v.y + d.y, v.z + d.z) != BlockType.Air) area = false;
            bool kept = world.GetBlock(far.x, far.y, far.z) == BlockType.Voltite && world.GetBlock(v.x, v.y - 2, v.z) == BlockType.Stone &&
                        world.GetBlock(v.x + 1, v.y, v.z + 1) == BlockType.Stone && world.GetBlock(v.x - 2, v.y, v.z) == BlockType.Stone;
            Check(area && kept, "client's world lost exactly the blast's small area (the Voltite and the blocks touching it; the rest of the floor and the far Voltite stay)");
            yield return Until(() => inv.CountOf((ushort)ItemId.Voltite) == 3, 5f);
            Check(inv.CountOf((ushort)ItemId.Voltite) == 3 && inv.CountOf((ushort)ItemId.ExplosiveCharge) == 1,
                  $"the 3 Voltite it freed reached the client who placed the charge ({inv.CountOf((ushort)ItemId.Voltite)} Voltite, {inv.CountOf((ushort)ItemId.ExplosiveCharge)} charge left)");

            yield return new WaitForSeconds(0.6f);
            NetClient.SendAct(ActKind.UseOrPlace, far, far + Vector3Int.up, false);
            yield return Until(() => world.GetBlock(far.x, far.y, far.z) == BlockType.Air && inv.CountOf((ushort)ItemId.Voltite) == 4, 6f);
            Check(world.GetBlock(far.x, far.y, far.z) == BlockType.Air && inv.CountOf((ushort)ItemId.Voltite) == 4 && inv.CountOf((ushort)ItemId.ExplosiveCharge) == 0,
                  $"a second charge cleared the vein: 4 Voltite in the client's inventory ({inv.CountOf((ushort)ItemId.Voltite)})");
            yield return new WaitForSeconds(0.5f);
            File.WriteAllText(Tier3File, BlastDump(world));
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
            // The host polls for this file every frame. Publish only after closing the writer.
            string tmp = DoneFile + ".tmp";
            File.WriteAllText(tmp, failed.Count == 0 ? "all passed" : "failed: " + string.Join(", ", failed));
            File.Move(tmp, DoneFile);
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
