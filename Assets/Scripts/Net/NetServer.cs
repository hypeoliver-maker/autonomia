using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The host's side of a session. The host owns the world: blocks, chunks, machines, pipes, crates, drops, every
    /// player's inventory, the clock and the weather. A friend's game sends requests (break, use, place, panel
    /// operations); the host checks them, runs them with the normal game code "as" that friend (GameManager.ActAs)
    /// and sends back what changed: blocks, machine snapshots, their inventory, positions, time and drops.
    /// </summary>
    public sealed class NetServer
    {
        public static NetServer Instance { get; private set; }

        readonly NetworkManager nm;
        readonly Dictionary<ulong, PlayerState> players = new Dictionary<ulong, PlayerState>();
        readonly Dictionary<ulong, (string id, string name)> expected = new Dictionary<ulong, (string, string)>();
        readonly Dictionary<ulong, RemoteAvatar> avatars = new Dictionary<ulong, RemoteAvatar>();
        readonly List<(int x, int y, int z, BlockType t, ushort home)> changed = new List<(int, int, int, BlockType, ushort)>();
        readonly List<(int id, ItemStack stack, Vector3 pos)> dropBuffer = new List<(int, ItemStack, Vector3)>();
        float poseTimer, clockTimer, dropTimer, entityTimer, mobTimer, pipeTimer, lookTimer, levelChunkTimer;
        DayNightCycle sky;
        WeatherSystem weather;

        /// <summary>The joined friends (not the host's own player).</summary>
        public IEnumerable<PlayerState> Players => players.Values;
        public int Count => players.Count + expected.Count;
        /// <summary>The friends as shown in the host's world (for tests).</summary>
        public IEnumerable<RemoteAvatar> Avatars => avatars.Values;

        public NetServer(NetworkManager nm)
        {
            this.nm = nm;
            Instance = this;
            var m = nm.CustomMessagingManager;
            m.RegisterNamedMessageHandler(Msg.Pose, (s, r) => Receive(s, r, OnPose, false));
            m.RegisterNamedMessageHandler(Msg.Act, (s, r) => Receive(s, r, OnAct, true));
            m.RegisterNamedMessageHandler(Msg.Who, (s, r) => Receive(s, r, OnWho, true));
            m.RegisterNamedMessageHandler(Msg.Ui, (s, r) => Receive(s, r, OnUi, true));
            nm.OnClientConnectedCallback += OnConnected;
            VoxelWorld.BlockSet += OnBlockSet;
            LiquidSystem.LevelSet += OnLevelSet;
        }

        public void Stop()
        {
            var gm = GameManager.Instance;
            if (gm != null && gm.CurrentWorld != null) foreach (var p in players.Values) Store(gm.CurrentWorld.Data, p);
            VoxelWorld.BlockSet -= OnBlockSet;
            LiquidSystem.LevelSet -= OnLevelSet;
            if (nm != null)
            {
                nm.OnClientConnectedCallback -= OnConnected;
                var m = nm.CustomMessagingManager;
                if (m != null) { m.UnregisterNamedMessageHandler(Msg.Pose); m.UnregisterNamedMessageHandler(Msg.Act); m.UnregisterNamedMessageHandler(Msg.Who); m.UnregisterNamedMessageHandler(Msg.Ui); }
            }
            foreach (var a in avatars.Values) if (a != null) UnityEngine.Object.Destroy(a.gameObject);
            avatars.Clear();
            players.Clear();
            VoxelWorld.RemoteViewers.Clear();
            if (Instance == this) Instance = null;
        }

        // ---- joining and leaving ----------------------------------------------------------------------

        internal void Expect(ulong client, string id, string name) => expected[client] = (id, name);

        void OnConnected(ulong client)
        {
            if (client == nm.LocalClientId || !expected.TryGetValue(client, out var who)) return;
            expected.Remove(client);
            var gm = GameManager.Instance;
            if (gm == null || !gm.InGame) { nm.DisconnectClient(client, "The host is not in a world"); return; }

            // Two games on one computer share an id: give the second its own, the same way every time.
            string id = who.id;
            for (int n = 2; id == NetSession.PlayerId || IdTaken(id); n++) id = who.id + "#" + n;
            var p = new PlayerState(false) { ClientId = client, Id = id, Name = who.name };
            var saved = gm.CurrentWorld.Data.players?.Find(s => s.id == id);
            if (saved != null && saved.items != null && saved.items.Length == Inventory.Size)
            {
                p.Position = new Vector3(saved.x, saved.y, saved.z);
                p.Yaw = saved.yaw;
                p.HasBed = saved.hasBed; p.Bed = new Vector3Int(saved.bedX, saved.bedY, saved.bedZ);
                p.LookPacked = saved.look;
                p.Class = Classes.From(saved.playerClass);
                p.Choosing = saved.choosing;
                p.Health = Mathf.Max(1, saved.health);
                Meals.Load(p.Meals, saved.meals);
                p.DevMode = saved.dev;
                saved.items.CopyTo(p.Inventory.Slots, 0);
                p.Inventory.RemoveOldBook();   // the item panel replaced it
                if (saved.pendingReturns != null)
                {
                    p.PendingReturns.AddRange(saved.pendingReturns);
                    RestorePending(p);
                }
                if (saved.equip != null && saved.equip.Length == Armor.SlotCount) saved.equip.CopyTo(p.Equip, 0);
                p.Skills.Import(saved.skills);
                p.Inventory.Selected = Mathf.Clamp(saved.selected, 0, Inventory.HotbarSize - 1);
            }
            else
            {
                p.Position = gm.World.SpawnPoint();
                p.Inventory.GiveStarterItems();
                p.Choosing = true;   // their first visit: they pick a look and a class before anything can happen to them
            }
            players[client] = p;
            Welcome(gm, p);
            avatars[client] = RemoteAvatar.Create(p.Name, p.Id);
            gm.ShowToast(p.Name + " joined");
            Debug.Log($"[Net] {p.Name} ({p.Id}) joined as client {client}{(saved != null ? ", restored" : ", new")}");
        }

        bool IdTaken(string id) { foreach (var p in players.Values) if (p.Id == id) return true; return false; }

        internal void OnDisconnected(ulong client)
        {
            expected.Remove(client);
            if (!players.TryGetValue(client, out var p)) return;
            var gm = GameManager.Instance;
            if (gm != null && gm.CurrentWorld != null)
            {
                // Save even overflow with its owner instead of dropping it into a world they just left.
                Store(gm.CurrentWorld.Data, p);
                gm.ShowToast(p.Name + " left");
            }
            players.Remove(client);
            if (avatars.TryGetValue(client, out var a) && a != null) UnityEngine.Object.Destroy(a.gameObject);
            avatars.Remove(client);
            Debug.Log($"[Net] {p.Name} left");
        }

        /// <summary>Copies a friend's inventory and position into the save (written with the world by SaveSystem).</summary>
        public static void Store(SaveData d, PlayerState p)
        {
            d.players ??= new List<PlayerSave>();
            var s = d.players.Find(x => x.id == p.Id);
            if (s == null) d.players.Add(s = new PlayerSave { id = p.Id });
            s.name = p.Name;
            var at = p.FlightTo ?? p.Position;
            if (p.FlightTo == null && p.Ride != 0 && VoxelWorld.Instance != null && Rockets.BaseOf(VoxelWorld.Instance, Vector3Int.FloorToInt(p.Position), out var foot)) at = Rockets.Beside(VoxelWorld.Instance, foot);   // sitting in a rocket
            s.x = at.x; s.y = at.y; s.z = at.z; s.yaw = p.Yaw;
            s.health = p.Health; s.hunger = 20; s.meals = (Meal[])p.Meals.Clone(); s.dev = p.DevMode;
            if (p.Dead && VoxelWorld.Instance != null)   // left from the death screen: comes back where they would have woken
            {
                var wake = Sleep.WakePoint(p) ?? VoxelWorld.Instance.SpawnPoint();
                s.x = wake.x; s.y = wake.y; s.z = wake.z; s.health = PlayerHealth.Max; s.meals = null;
            }
            s.selected = p.Inventory.Selected;
            s.items = (ItemStack[])p.Inventory.Slots.Clone();
            // Snapshot only. Saving mid-craft must not move anything on the connected player's screen.
            var pending = new List<ItemStack>(p.PendingReturns);
            if (!p.Held.IsEmpty) pending.Add(p.Held);
            foreach (var stack in p.Grid2) if (!stack.IsEmpty) pending.Add(stack);
            foreach (var stack in p.Grid3) if (!stack.IsEmpty) pending.Add(stack);
            foreach (var stack in p.Grid4) if (!stack.IsEmpty) pending.Add(stack);
            foreach (var stack in p.Grid5) if (!stack.IsEmpty) pending.Add(stack);
            s.pendingReturns = pending.ToArray();
            s.equip = (ItemStack[])p.Equip.Clone();
            s.hasBed = p.HasBed; s.bedX = p.Bed.x; s.bedY = p.Bed.y; s.bedZ = p.Bed.z;
            s.skills = p.Skills.Export();
            s.look = p.LookPacked; s.playerClass = (int)p.Class; s.choosing = p.Choosing;
        }

        static void RestorePending(PlayerState p)
        {
            var pending = p.PendingReturns;
            int remaining = 0;
            for (int i = 0; i < pending.Count; i++)
            {
                var stack = pending[i];
                stack.count = p.Inventory.Add(stack);
                if (stack.count > 0) pending[remaining++] = stack;
            }
            pending.RemoveRange(remaining, pending.Count - remaining);
        }

        /// <summary>Saving while friends are connected: their current state goes into the save too.</summary>
        public void StoreAll(SaveData d) { foreach (var p in players.Values) Store(d, p); }

        /// <summary>Sends the whole world (seed, edits, machines) with the friend's own player in it, in pieces.</summary>
        void Welcome(GameManager gm, PlayerState p)
        {
            var src = gm.CurrentWorld.Data;
            var d = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(src));   // a copy: sites, dungeons, name, seed...
            d.seed = gm.World.Seed;
            d.hasPlayer = true;
            d.x = p.Position.x; d.y = p.Position.y; d.z = p.Position.z; d.yaw = p.Yaw;
            d.health = p.Health; d.hunger = 20; d.meals = (Meal[])p.Meals.Clone(); d.dev = p.DevMode; d.selected = p.Inventory.Selected;
            d.items = (ItemStack[])p.Inventory.Slots.Clone();
            d.equip = (ItemStack[])p.Equip.Clone();
            d.skills = p.Skills.Export();
            d.look = p.LookPacked; d.playerClass = (int)p.Class; d.choosing = p.Choosing;
            p.SentSkills = p.Skills.Version;
            d.edits = gm.World.ExportEdits();
            d.home = Home.Export();
            d.zips = ZipLines.Export();
            p.SentZips = ZipLines.Version; p.SentZipStart = p.ZipStart;
            d.hasBed = p.HasBed; d.bedX = p.Bed.x; d.bedY = p.Bed.y; d.bedZ = p.Bed.z;
            d.machines = Machines.Instance != null ? Machines.Instance.Export() : null;
            d.liquidLevels = LiquidSystem.Instance != null ? LiquidSystem.Instance.ExportLevels() : null;
            d.liquidQueue = null;
            d.worldSeconds = SharedClock.Seconds; d.sleptSeconds = SharedClock.Slept;
            TierProgress.Store(d);
            Research.Store(d);
            // The map, home, waypoints and pending items are the host's own.
            d.mapSeen = null; d.waypoints = null; d.hasHome = false; d.pendingReturns = null; d.players = null; d.graves = null;
            d.animals = null;   // creatures arrive as mobs

            byte[] packed = NetIO.Gzip(Encoding.UTF8.GetBytes(JsonUtility.ToJson(d)));
            const int Part = 48 * 1024;
            int total = (packed.Length + Part - 1) / Part;
            for (int i = 0; i < total; i++)
            {
                int n = Mathf.Min(Part, packed.Length - i * Part);
                var piece = new byte[n];
                Buffer.BlockCopy(packed, i * Part, piece, 0, n);
                Send(p.ClientId, Msg.World, w => { w.Write(i); w.Write(total); w.Write(piece.Length); w.Write(piece); });
            }
            p.Welcomed = true;
            p.SentHash = p.StateHash();
            Debug.Log($"[Net] sent the world to {p.Name}: {packed.Length / 1024} KB in {total} pieces, {d.edits.Length} edits");
        }

        // ---- requests from friends --------------------------------------------------------------------

        /// <summary>The zip lines, and the anchor this friend's next cable starts from.</summary>
        void SendGraves(PlayerState p)
        {
            p.SentGraves = GraveSystem.Instance.Version;
            var theirs = GraveSystem.Instance.Of(p.Id);
            Send(p.ClientId, Msg.Graves, w =>
            {
                w.Write(theirs.Count);
                foreach (var g in theirs) { w.Write(g.id); w.Write(g.At); }
            });
        }

        void SendZips(PlayerState p)
        {
            p.SentZips = ZipLines.Version; p.SentZipStart = p.ZipStart;
            var all = ZipLines.Export();
            var at = p.ZipStart;
            Send(p.ClientId, Msg.Zips, w =>
            {
                w.Write(all.Length);
                foreach (int v in all) w.Write(v);
                w.Write(at.HasValue);
                if (at is Vector3Int c) { w.Write(c.x); w.Write(c.y); w.Write(c.z); }
            });
        }

        bool Find(ulong sender, out PlayerState p) => players.TryGetValue(sender, out p) && p.Welcomed;

        static BinaryReader Open(byte[] data) => new BinaryReader(new MemoryStream(data));

        /// <summary>Copies a request out of Netcode's buffer and handles it (later, while the lag test is on: NetSim).</summary>
        void Receive(ulong sender, FastBufferReader reader, Action<ulong, byte[]> handle, bool reliable)
        {
            reader.ReadValueSafe(out byte[] data);
            NetSim.In(() => { if (Instance == this) handle(sender, data); }, reliable);
        }

        static void ReadPose(BinaryReader r, PlayerState p)
        {
            p.Position = r.ReadVector3();
            p.Yaw = r.ReadSingle();
            p.Pitch = r.ReadSingle();
            byte flags = r.ReadByte();
            p.Crouching = (flags & 1) != 0;
            p.Thrusting = (flags & 8) != 0;
            p.DevMode = (flags & 2) != 0;
            p.Dead = (flags & 4) != 0;
            p.Ride = (byte)(flags >> 4 & 3);
            p.Sprinting = (flags & 64) != 0;
            p.Swinging = (flags & 128) != 0;
            if (p.Dead) p.FlightTo = null;
            p.Health = r.ReadByte();
            for (int i = 0; i < Meals.Slots; i++)
            {
                var m = new Meal { id = r.ReadUInt16(), left = r.ReadUInt16() };
                if (Time.unscaledTime >= p.MealsUntil) p.Meals[i] = m;   // else: they have not heard yet that they ate
            }
            p.Inventory.Selected = Mathf.Clamp(r.ReadByte(), 0, Inventory.HotbarSize - 1);
            p.Drill = (DrillMode)Mathf.Clamp(r.ReadByte(), 0, 3);
            p.StaminaUsed = r.ReadSingle();
            byte more = r.ReadByte();
            p.Blocking = (more & 1) != 0;
            p.NightSight = (more & 2) != 0;
        }

        void OnPose(ulong sender, byte[] data)
        {
            if (!Find(sender, out var p)) return;
            using (var r = Open(data)) ReadPose(r, p);
        }

        /// <summary>A friend chose their look and class (the class counts only on their first visit), or only another look later.</summary>
        void OnWho(ulong sender, byte[] data)
        {
            if (!Find(sender, out var p)) return;
            int look; PlayerClass cls;
            using (var r = Open(data)) { look = r.ReadInt32(); cls = Classes.From(r.ReadByte()); }
            if (Appearance.TryUnpack(look, out var clean)) p.LookPacked = clean.Pack();
            if (!p.Choosing) return;
            p.Choosing = false;
            p.Class = cls;
            p.Health = PlayerHealth.Max + Classes.Health(cls);
            Classes.GiveHeadStart(cls, p.Skills);
            Debug.Log($"[Net] {p.Name} is a {Classes.Info(cls).Name}");
        }

        void OnAct(ulong sender, byte[] data)
        {
            if (!Find(sender, out var p)) return;
            var gm = GameManager.Instance;
            if (gm == null || !gm.InGame) return;
            ActKind kind; Vector3Int cell, before; bool crouchPlace;
            using (var r = Open(data))
            {
                kind = (ActKind)r.ReadByte();
                cell = r.ReadVector3Int();
                before = r.ReadVector3Int();
                crouchPlace = r.ReadBoolean();
                ReadPose(r, p);   // where they stood and looked when they clicked
            }
            var hands = gm.Player.GetComponent<BlockInteraction>();
            if (hands != null) hands.RunRemote(p, kind, cell, before, crouchPlace);
        }

        void OnUi(ulong sender, byte[] data)
        {
            if (!Find(sender, out var p)) return;
            var gm = GameManager.Instance;
            if (gm == null || !gm.InGame) return;
            int seq; UiOp op;
            using (var r = Open(data)) { seq = r.ReadInt32(); op = UiOp.Read(r); }
            using (gm.ActAs(p)) ContainerOps.Apply(p, op, false);
            p.AckSeq = seq;
            SendInv(p);   // always answer, so their game knows this operation is done
            if (p.Screen == UiScreen.Machine) SendEntity(p.OpenEntity, true);
        }

        // ---- sending ----------------------------------------------------------------------------------

        void Send(ulong client, string msg, Action<BinaryWriter> write, NetworkDelivery delivery = NetworkDelivery.ReliableFragmentedSequenced)
        {
            byte[] data;
            using (var ms = new MemoryStream())
            {
                using (var w = new BinaryWriter(ms)) write(w);
                data = ms.ToArray();
            }
            bool reliable = delivery != NetworkDelivery.Unreliable && delivery != NetworkDelivery.UnreliableSequenced;
            NetSim.Out(() => SendBytes(client, msg, data, delivery), reliable);
        }

        void SendBytes(ulong client, string msg, byte[] data, NetworkDelivery delivery)
        {
            var m = nm != null ? nm.CustomMessagingManager : null;
            if (m == null || Instance != this || !players.ContainsKey(client)) return;   // left while it waited (lag test)
            using (var fw = new FastBufferWriter(data.Length + 16, Allocator.Temp, data.Length + 64))
            {
                fw.WriteValueSafe(data);
                m.SendNamedMessage(msg, client, fw, delivery);
            }
        }

        void SendInv(PlayerState p)
        {
            p.SentHash = p.StateHash();
            Send(p.ClientId, Msg.Inv, w =>
            {
                w.Write(p.AckSeq);
                w.WriteStacks(p.Inventory.Slots);
                w.Write(p.Held);
                w.WriteStacks(p.Grid2);
                w.WriteStacks(p.Grid3);
                w.WriteStacks(p.Grid4);
                w.WriteStacks(p.Grid5);
                w.WriteStacks(p.Equip);
            });
        }

        /// <summary>Sends one machine's state to everyone who has it open (and, with force, also when nobody does).</summary>
        void SendEntity(Vector3Int pos, bool force)
        {
            var m = Machines.Instance;
            if (m == null) return;
            var e = m.Get(pos);
            if (e == null) return;
            var batch = new EntityBatch();
            batch.list.Add(m.ExportOne(e));
            // Power panels: the grid numbers only the host works out (the grid monitor gets its whole network).
            if (Machines.IsPowerBlock(e.Type)) batch.grids.Add(m.BuildGridReport(e, e.Type == BlockType.GridMonitor));
            byte[] json = Encoding.UTF8.GetBytes(JsonUtility.ToJson(batch));
            foreach (var p in players.Values)
                if (p.Welcomed && (force || (p.Screen == UiScreen.Machine && p.OpenEntity == pos)))
                    Send(p.ClientId, Msg.Ents, w => { w.Write(json.Length); w.Write(json); });
        }

        public void SendToast(PlayerState p, string text) => Send(p.ClientId, Msg.Toast, w => w.Write(text ?? ""));

        /// <summary>A new tier is open (ItemBook/TierProgress.cs): for everyone here.</summary>
        public void SendTier(int tier)
        {
            foreach (var p in players.Values) if (p.Welcomed) Send(p.ClientId, Msg.Tier, w => w.Write((byte)tier));
        }

        /// <summary>How far the research is (DeepDark/Research.cs): for everyone here.</summary>
        public void SendResearch()
        {
            foreach (var p in players.Values) if (p.Welcomed) Send(p.ClientId, Msg.Research, Research.Write);
        }

        /// <summary>A sound only that friend hears (Sfx.Own): what they did happened here, so their game did not make it.</summary>
        public void SendSound(PlayerState p, SfxId id) => Send(p.ClientId, Msg.Sound, w => w.Write((byte)id));

        public void SendOpen(PlayerState p, UiScreen screen, Vector3Int pos)
        {
            if (screen == UiScreen.Machine) SendEntity(pos, false);   // the panel opens with fresh contents
            Send(p.ClientId, Msg.Open, w => { w.Write((byte)screen); w.Write(pos); });
        }

        /// <summary>A friend ate something (the host checked it and takes the item away).</summary>
        public void SendAte(PlayerState p, ushort food)
        {
            p.MealsUntil = Time.unscaledTime + 1f;
            Send(p.ClientId, Msg.Vitals, w => w.Write(food));
        }

        /// <summary>Host: a drop on the ground next to a friend goes into their inventory. True if any of it was taken.</summary>
        public bool TryPickup(Vector3 pos, ref ItemStack stack)
        {
            foreach (var p in players.Values)
            {
                float far = ((p.Position + Vector3.up * 0.9f) - pos).magnitude;
                if (MultiplayerTest.Mode != null && far < 3f && far > 1.4f && Time.frameCount % 120 == 0) Debug.Log($"[Net] drop at {pos} is {far:0.00} from {p.Name} at {p.Position} (dead {p.Dead})");
                if (!p.Welcomed || p.Dead || far > 1.4f) continue;
                int left = p.Inventory.Add(stack);
                if (left >= stack.count) { if (MultiplayerTest.Mode != null && Time.frameCount % 120 == 0) Debug.Log($"[Net] {p.Name} has no room for {stack.count} x {ItemInfo.Name(stack.id)}"); continue; }
                stack.count = left;
                SendSound(p, SfxId.Pickup);
                return true;
            }
            return false;
        }

        /// <summary>Is this friend still here and alive? (Drops only fly to somebody who is.)</summary>
        public bool CanCollect(PlayerState p) => p != null && !p.Dead && p.Welcomed && players.TryGetValue(p.ClientId, out var now) && now == p;

        /// <summary>A drop flew to this friend. False if nothing of it fits any more.</summary>
        public bool Collect(PlayerState p, ref ItemStack stack)
        {
            int left = p.Inventory.Add(stack);
            if (left >= stack.count) return false;
            stack.count = left;
            SendSound(p, SfxId.Gather);
            return true;
        }

        void OnBlockSet(int x, int y, int z, BlockType t)
        {
            if (players.Count > 0) changed.Add((x, y, z, t, HomeBlocks.IsHome(t) ? Home.Get(x, y, z) : (ushort)0));
        }

        // ---- every frame ------------------------------------------------------------------------------

        public void Tick()
        {
            var gm = GameManager.Instance;
            if (gm == null || !gm.InGame) return;
            float dt = Time.unscaledDeltaTime;

            // Chunks around every friend stay loaded and running (VoxelWorld).
            VoxelWorld.RemoteViewers.Clear();
            foreach (var p in players.Values) if (p.Welcomed) VoxelWorld.RemoteViewers.Add(p.Position);

            FlushBlocks();
            FlushLevels();   // after the blocks: a friend's game gives the new liquid blocks their levels

            foreach (var p in players.Values) if (p.Welcomed) Packs.Tick(p, dt);   // their jetpack, hoverpack and battery pack
            foreach (var p in players.Values) if (p.Welcomed && (p.SentZips != ZipLines.Version || p.SentZipStart != p.ZipStart)) SendZips(p);
            if (GraveSystem.Instance != null)
                foreach (var p in players.Values) if (p.Welcomed && p.SentGraves != GraveSystem.Instance.Version) SendGraves(p);
            foreach (var p in players.Values)
                if (p.Welcomed && p.StateHash() != p.SentHash) SendInv(p);   // picked something up, a crafting result...

            if ((entityTimer -= dt) <= 0f)
            {
                foreach (var p in players.Values)
                    if (p.Welcomed && p.Skills.Version != p.SentSkills)
                    {
                        p.SentSkills = p.Skills.Version;
                        Send(p.ClientId, Msg.Skills, w => { foreach (float x in p.Skills.Export()) w.Write(x); });
                    }
                entityTimer = 0.2f;   // open machine panels: furnace progress, crate contents changed by pipes
                foreach (var p in players.Values)
                    if (p.Welcomed && p.Screen == UiScreen.None && p.PendingReturns.Count > 0) RestorePending(p);
                var seen = new HashSet<Vector3Int>();
                foreach (var p in players.Values)
                    if (p.Welcomed && p.Screen == UiScreen.Machine && seen.Add(p.OpenEntity)) SendEntity(p.OpenEntity, false);
            }

            if ((poseTimer -= dt) <= 0f) { poseTimer = 0.05f; SendPoses(gm); }
            if ((clockTimer -= dt) <= 0f) { clockTimer = 1f; SendClock(); }
            if ((dropTimer -= dt) <= 0f) { dropTimer = 0.05f; SendDrops(); }
            if ((mobTimer -= dt) <= 0f) { mobTimer = 0.05f; SendMobs(); SendBolts(); }
            if ((pipeTimer -= dt) <= 0f) { pipeTimer = 0.1f; SendPipes(); }
            if ((lookTimer -= dt) <= 0f) { lookTimer = 0.25f; SendLooks(); SendWebs(); }

            foreach (var kv in avatars)
                if (kv.Value != null && players.TryGetValue(kv.Key, out var p)) Follow(kv.Value, p);
        }

        static void Follow(RemoteAvatar a, PlayerState p)
        {
            if (a.gameObject.activeSelf == p.Choosing) a.gameObject.SetActive(!p.Choosing);   // nobody there yet
            if (p.Choosing) return;
            a.Set(p.Position, p.Yaw, p.Pitch, p.Crouching, p.Dead, p.Blocking);
            a.Ride = p.Ride;
            for (int i = 0; i < a.Equip.Length; i++) a.Equip[i] = p.Equip[i].IsEmpty ? (ushort)0 : p.Equip[i].id;
            a.Show(p.LookPacked, p.Class, p.Inventory.SelectedId, p.Swinging);
        }

        /// <summary>The host's clock, sent with everything that moves so a friend's game can draw it smoothly (Interp).</summary>
        public static double Now => Time.realtimeSinceStartupAsDouble;

        readonly List<(int id, ItemStack stack, Vector3 pos)> dropChanges = new List<(int, ItemStack, Vector3)>();
        readonly List<int> dropGone = new List<int>();
        readonly HashSet<int> dropSeen = new HashSet<int>();

        readonly List<(int id, ItemStack stack, Vector3 pos)> dropMoves = new List<(int, ItemStack, Vector3)>();

        /// <summary>
        /// 20 times a second, each friend hears about the drops near their own player. Drops lying still cost nothing.
        /// Reliable (s.drops): new drops, a changed stack, where a drop came to rest, and the ones that are gone or out of
        /// range. Unreliable (s.dropmv): where falling drops are now. A lost position is simply skipped (the friend's game
        /// draws between the ones it got), so a bad connection never holds the other updates back.
        /// </summary>
        void SendDrops()
        {
            double now = Now;
            foreach (var p in players.Values)
            {
                if (!p.Welcomed) continue;
                DroppedItems.Near(p.Position, 48f, dropBuffer);
                dropChanges.Clear(); dropMoves.Clear(); dropGone.Clear(); dropSeen.Clear();
                foreach (var d in dropBuffer)
                {
                    dropSeen.Add(d.id);
                    bool known = p.SentDrops.TryGetValue(d.id, out var s);
                    bool moved = known && (s.pos - d.pos).sqrMagnitude >= 1e-6f;
                    if (!known || s.count != d.stack.count || s.item != d.stack.id) { dropChanges.Add(d); p.SentDrops[d.id] = (d.pos, d.stack.count, d.stack.id, true); }
                    else if (moved) { dropMoves.Add(d); p.SentDrops[d.id] = (d.pos, d.stack.count, d.stack.id, true); }
                    else if (s.moving) { dropChanges.Add(d); p.SentDrops[d.id] = (d.pos, d.stack.count, d.stack.id, false); }   // came to rest: make sure they have the spot
                }
                foreach (var id in p.SentDrops.Keys) if (!dropSeen.Contains(id)) dropGone.Add(id);
                foreach (var id in dropGone) p.SentDrops.Remove(id);
                if (dropChanges.Count > 0 || dropGone.Count > 0)
                    Send(p.ClientId, Msg.Drops, w =>
                    {
                        w.Write(now);
                        w.Write(dropChanges.Count);
                        foreach (var d in dropChanges) { w.Write(d.id); w.Write(d.stack); w.Write(d.pos); }
                        w.Write(dropGone.Count);
                        foreach (var id in dropGone) w.Write(id);
                    });
                if (dropMoves.Count > 0)
                    Send(p.ClientId, Msg.DropMoves, w =>
                    {
                        w.Write(now);
                        int n = Mathf.Min(dropMoves.Count, 60);   // about 1 KB: one packet
                        w.Write((byte)n);
                        for (int i = 0; i < n; i++) { w.Write(dropMoves[i].id); w.Write(dropMoves[i].stack.id); w.Write(dropMoves[i].pos); }
                    }, NetworkDelivery.UnreliableSequenced);
            }
        }

        // ---- creatures -----------------------------------------------------------------------

        public const float MobRange = 64f;
        const int MobsPerMessage = 48;   // 24 bytes each, about 1170: one unreliable packet holds just under 1300. The nearest ones go first
        int nextMobId = 1;
        readonly List<(float d, Component m)> mobBuffer = new List<(float, Component)>();

        /// <summary>
        /// 20 times a second, each friend gets the creatures near their own player (the nearest 32 within
        /// 64 blocks): where they are, which way they face, walking, swinging, hunting, health and fuse. Unreliable: a lost
        /// one is simply replaced by the next. Clients drop creatures after three consecutive misses.
        /// </summary>
        void SendMobs()
        {
            double now = Now;
            foreach (var p in players.Values)
            {
                if (!p.Welcomed) continue;
                mobBuffer.Clear();
                foreach (var g in Goblin.All)
                {
                    if (g == null || g.Health <= 0) continue;
                    float d = (g.transform.position - p.Position).sqrMagnitude;
                    if (d <= MobRange * MobRange) mobBuffer.Add((d, g));
                }
                foreach (var c in Chicken.All)
                {
                    if (c == null) continue;
                    float d = (c.transform.position - p.Position).sqrMagnitude;
                    if (d <= MobRange * MobRange) mobBuffer.Add((d, c));
                }
                foreach (var animal in WildAnimal.All)
                {
                    if (animal == null || animal.Health <= 0) continue;
                    float d = (animal.transform.position - p.Position).sqrMagnitude, far = animal.NetRange;   // bears, wolves and fish from much further away
                    if (d <= far * far) mobBuffer.Add((d, animal));
                }
                foreach (var fire in Campfire.All)
                {
                    float d = (fire.transform.position - p.Position).sqrMagnitude;
                    if (d <= MobRange * MobRange) mobBuffer.Add((d, fire));
                }
                foreach (var nest in SpiderNestView.All)
                {
                    float d = (nest.transform.position - p.Position).sqrMagnitude;
                    if (d <= MobRange * MobRange) mobBuffer.Add((d, nest));
                }
                foreach (var beast in Animal.All)
                {
                    if (beast == null || beast.Health <= 0) continue;
                    float d = (beast.transform.position - p.Position).sqrMagnitude;
                    if (d <= MobRange * MobRange) mobBuffer.Add((d, beast));
                }
                foreach (var golem in Golem.All)
                {
                    float d = (golem.transform.position - p.Position).sqrMagnitude;
                    if (d <= MobRange * MobRange) mobBuffer.Add((d, golem));
                }
                foreach (var frog in LavaFrog.All)
                {
                    float d = (frog.transform.position - p.Position).sqrMagnitude;
                    if (d <= MobRange * MobRange) mobBuffer.Add((d, frog));
                }
                foreach (var deep in DeepMob.All)
                {
                    if (deep.Health <= 0) continue;
                    float d = (deep.transform.position - p.Position).sqrMagnitude;
                    if (d <= MobRange * MobRange) mobBuffer.Add((d, deep));
                }
                foreach (var horn in Blindhorn.All)
                {
                    float d = (horn.transform.position - p.Position).sqrMagnitude;
                    if (d <= MobRange * MobRange) mobBuffer.Add((d, horn));
                }
                if (mobBuffer.Count > MobsPerMessage) { mobBuffer.Sort((a, b) => a.d.CompareTo(b.d)); mobBuffer.RemoveRange(MobsPerMessage, mobBuffer.Count - MobsPerMessage); }
                Send(p.ClientId, Msg.Mobs, w =>
                {
                    w.Write(now);
                    w.Write((byte)mobBuffer.Count);
                    foreach (var (_, m) in mobBuffer)
                    {
                        var t = m.transform;
                        if (m is Goblin g)
                        {
                            if (g.NetId == 0) g.NetId = nextMobId++;
                            w.Write(g.NetId);
                            w.Write((byte)g.Kind);
                            w.Write(t.position); w.Write(t.eulerAngles.y);
                            w.Write((byte)((g.Walking ? 1 : 0) | (g.Swinging ? 2 : 0) | (g.Hunting ? 4 : 0) | g.Pose));
                            w.Write((byte)Mathf.Clamp(g.Health, 0, 255));
                            w.Write((byte)(g.Fuse < 0f ? g.Hardened ? 254 : 255 : Mathf.Clamp(Mathf.RoundToInt(g.Fuse * 100f), 0, 253)));   // no fuse: 254 = one of the hardened goblins of tier 2
                        }
                        else if (m is Campfire fire)
                        {
                            if (fire.NetId == 0) fire.NetId = nextMobId++;
                            w.Write(fire.NetId);
                            w.Write(MobFire);
                            w.Write(t.position); w.Write(0f);
                            w.Write((byte)0); w.Write((byte)0); w.Write((byte)0);
                        }
                        else if (m is SpiderNestView nest)
                        {
                            if (nest.NetId == 0) nest.NetId = nextMobId++;
                            w.Write(nest.NetId);
                            w.Write(MobNest);
                            w.Write(t.position); w.Write(0f);
                            w.Write((byte)nest.Home.Face); w.Write((byte)0); w.Write((byte)0);   // a floor, wall or roof
                        }
                        else if (m is WildAnimal spider && spider.Spider != SpiderKind.None)
                        {
                            if (spider.NetId == 0) spider.NetId = nextMobId++;
                            w.Write(spider.NetId);
                            w.Write(spider.Spider == SpiderKind.Weaver ? MobWeaver : spider.Spider == SpiderKind.Scout ? MobScout : MobHunter);
                            w.Write(t.position); w.Write(NetIO.PackTurn(t.rotation));   // in place of the yaw: it may hang from a roof
                            w.Write((byte)((spider.Running ? 1 : 0) | (spider.Flying ? 2 : 0) | (spider.Rearing ? 4 : 0) | (spider.Crouching ? 8 : 0)));
                            w.Write((byte)spider.Health);
                            w.Write((byte)Mathf.RoundToInt(spider.Attack * 255f));
                        }
                        else if (m is WildAnimal animal)
                        {
                            if (animal.NetId == 0) animal.NetId = nextMobId++;
                            w.Write(animal.NetId);
                            w.Write(animal.Fish != null ? MobFish : animal.Polar ? MobPolar : animal.Bear ? MobBear : animal.Dire ? MobDire : MobWolf);
                            w.Write(t.position); w.Write(t.eulerAngles.y);
                            w.Write(animal.Flags);
                            w.Write((byte)animal.Health);
                            w.Write((byte)Mathf.RoundToInt(animal.Attack * 255f)); // attack progress in the fuse byte
                        }
                        else if (m is Animal beast)
                        {
                            if (beast.NetId == 0) beast.NetId = nextMobId++;
                            w.Write(beast.NetId);
                            w.Write((byte)(MobAnimal + (int)beast.Kind));
                            w.Write(t.position); w.Write(t.eulerAngles.y);
                            w.Write((byte)((beast.Running ? 1 : 0) | (beast.Following ? 2 : 0) | (beast.Farm.Baby ? 4 : 0)));
                            w.Write((byte)beast.Health); w.Write((byte)255);
                        }
                        else if (m is Golem golem)
                        {
                            if (golem.NetId == 0) golem.NetId = nextMobId++;
                            w.Write(golem.NetId);
                            w.Write(golem.Kind == GolemKind.Wood ? MobWoodGolem : MobStoneGolem);
                            w.Write(t.position); w.Write(t.eulerAngles.y);
                            w.Write(golem.Flags);
                            w.Write((byte)golem.Disguise);   // in the health byte: golems cannot be hurt
                            w.Write((byte)Mathf.RoundToInt(golem.Rise * 250f));
                        }
                        else if (m is LavaFrog frog)
                        {
                            if (frog.NetId == 0) frog.NetId = nextMobId++;
                            w.Write(frog.NetId);
                            w.Write(MobFrog);
                            w.Write(t.position); w.Write(t.eulerAngles.y);
                            w.Write((byte)0);
                            w.Write((byte)Mathf.Clamp(frog.Health, 0, 255));
                            w.Write(frog.NetState);   // how far its mouth is open (or that it is under), in the fuse byte
                        }
                        else if (m is DeepMob deep)
                        {
                            if (deep.NetId == 0) deep.NetId = nextMobId++;
                            w.Write(deep.NetId);
                            w.Write(deep.Kind);
                            w.Write(t.position); w.Write(t.eulerAngles.y);
                            w.Write(deep.State);
                            w.Write((byte)Mathf.Clamp(deep.Health, 0, 255));
                            w.Write(deep.Extra);
                        }
                        else if (m is Blindhorn horn)
                        {
                            if (horn.NetId == 0) horn.NetId = nextMobId++;
                            w.Write(horn.NetId);
                            w.Write(MobBlind);
                            w.Write(t.position); w.Write(t.eulerAngles.y);
                            w.Write((byte)horn.Mood);
                            w.Write((byte)Mathf.Clamp(horn.Health, 0, 255));
                            w.Write((byte)0);
                        }
                        else
                        {
                            var c = (Chicken)m;
                            if (c.NetId == 0) c.NetId = nextMobId++;
                            w.Write(c.NetId);
                            w.Write(MobChicken);
                            w.Write(t.position); w.Write(t.eulerAngles.y);
                            w.Write((byte)((c.Walking ? 1 : 0) | (c.Farm.Baby ? 4 : 0)));
                            w.Write((byte)0); w.Write((byte)255);
                        }
                    }
                }, NetworkDelivery.UnreliableSequenced);
            }
        }

        public const byte MobChicken = 10;   // lower values reserved for goblins
        public const byte MobBear = 11, MobWolf = 12, MobHunter = 13, MobWeaver = 14, MobNest = 15, MobFire = 16, MobFish = 17;
        public const byte MobAnimal = 20;    // 20 and up: Animal, plus its AnimalKind
        public const byte MobWoodGolem = 200, MobStoneGolem = 201;   // far above the animals: Golems/
        public const MobEv WebShot = (MobEv)4, SpiderVoice = (MobEv)5;
        public const byte MobScout = 18;     // the small hunting spider
        public const byte MobDire = 203;     // the beast master's wolf
        public const byte MobPolar = 207;   // the bear of the snowy north (204 to 206: DeepDark/DeepMob.cs)
        public const MobEv WolfHowl = (MobEv)9;   // a wolf howls far away: extra = pitch, seconds to wait (Wildlife/WildHowl.cs)
        public const byte MobFrog = 19;      // the lava frog (Wildlife/LavaFrog.cs)
        public const byte MobBlind = 202;    // the blindhorn (Wildlife/Blindhorn.cs)
        public const MobEv MeteorComes = (MobEv)8;  // a meteor starts to fall towards this place (DeepDark/MoonDanger.cs)
        public const MobEv DeepVoice = (MobEv)7;    // a sound of the deep dark or a meteor; extra.x = DeepNoise (DeepDark/DeepSound.cs)
        public const MobEv FrogTongue = (MobEv)6;   // its tongue shoots out; extra = where to

        /// <summary>What is broken in each spider nest near a friend. State, not news: someone who comes later gets it too.</summary>
        void SendWebs()
        {
            foreach (var nest in SpiderNestView.All)
            {
                var home = nest.Home.Cell;
                if (nest.NetId == 0 || !SpiderNestView.BrokenAt(home, out var keys)) continue;
                foreach (var p in players.Values)
                {
                    if (!p.Welcomed || (p.Position - nest.transform.position).sqrMagnitude > (MobRange + 16f) * (MobRange + 16f)) continue;
                    Send(p.ClientId, Msg.Webs, w =>
                    {
                        w.Write(home.x); w.Write(home.y); w.Write(home.z);
                        w.Write((ushort)keys.Count);
                        foreach (var k in keys) w.Write(k);
                    });
                }
            }
        }



        // ---- machines and liquids near each friend (Machines/MachinesNet.cs, Liquids/LiquidSystem.cs) ----------------

        public const float LookRange = 48f;
        const int LevelChunkRadius = 4;   // chunks around a friend whose liquid levels they get

        /// <summary>10 times a second: items in pipes near each friend that started (or took a new route) or ended.</summary>
        void SendPipes()
        {
            var m = Machines.Instance;
            if (m == null) return;
            double now = Now;
            foreach (var p in players.Values)
            {
                if (!p.Welcomed) continue;
                byte[] body;
                using (var ms = new MemoryStream())
                {
                    using (var w = new BinaryWriter(ms)) { if (!m.WritePipeChanges(p.Position, LookRange, p.SentPipeItems, w)) continue; }
                    body = ms.ToArray();
                }
                Send(p.ClientId, Msg.Pipes, w => { w.Write(now); w.Write(body); });
            }
        }

        /// <summary>4 times a second: the visible state of pumps, tanks, quarries, cranks and anvils near each friend, when it changed.</summary>
        void SendLooks()
        {
            var m = Machines.Instance;
            if (m == null) return;
            foreach (var p in players.Values)
            {
                if (!p.Welcomed) continue;
                byte[] body;
                int n;
                using (var ms = new MemoryStream())
                {
                    using (var w = new BinaryWriter(ms)) n = m.WriteLookChanges(p.Position, LookRange, p.SentLooks, w);
                    body = ms.ToArray();
                }
                if (n == 0) continue;
                Send(p.ClientId, Msg.Looks, w => { w.Write(n); w.Write(body); });
            }
        }

        readonly List<(int x, int y, int z, byte raw)> levelChanges = new List<(int, int, int, byte)>();
        readonly List<(int x, int y, int z, byte raw)> levelBuffer = new List<(int, int, int, byte)>();
        readonly HashSet<int> chunksNow = new HashSet<int>(), chunksNew = new HashSet<int>();

        void OnLevelSet(int x, int y, int z, byte raw) { if (players.Count > 0) levelChanges.Add((x, y, z, raw)); }

        /// <summary>
        /// Liquid levels: every change goes to the friends whose nearby chunks it is in, and twice a second the chunks that
        /// came into a friend's range get all their levels (whatever flowed while they were away).
        /// </summary>
        void FlushLevels()
        {
            var liquids = LiquidSystem.Instance;
            if (liquids == null) return;
            bool recheck = (levelChunkTimer -= Time.unscaledDeltaTime) <= 0f;
            if (recheck) levelChunkTimer = 0.5f;
            foreach (var p in players.Values)
            {
                if (!p.Welcomed) continue;
                chunksNew.Clear();
                if (recheck)
                {
                    chunksNow.Clear();
                    int cx = Mathf.FloorToInt(p.Position.x) / Chunk.S, cz = Mathf.FloorToInt(p.Position.z) / Chunk.S;
                    for (int dz = -LevelChunkRadius; dz <= LevelChunkRadius; dz++)
                        for (int dx = -LevelChunkRadius; dx <= LevelChunkRadius; dx++)
                        {
                            int x = (cx + dx) * Chunk.S, z = (cz + dz) * Chunk.S;
                            if (x < 0 || z < 0 || x >= WorldSettings.SizeBlocks || z >= WorldSettings.SizeBlocks) continue;
                            int key = LiquidSystem.ChunkKeyOf(x, z);
                            chunksNow.Add(key);
                            if (!p.LevelChunks.Contains(key)) chunksNew.Add(key);
                        }
                    p.LevelChunks.IntersectWith(chunksNow);
                    p.LevelChunks.UnionWith(chunksNew);
                }
                bool anyChange = false;
                foreach (var c in levelChanges) if (p.LevelChunks.Contains(LiquidSystem.ChunkKeyOf(c.x, c.z)) && !chunksNew.Contains(LiquidSystem.ChunkKeyOf(c.x, c.z))) { anyChange = true; break; }
                if (chunksNew.Count == 0 && !anyChange) continue;
                if (chunksNew.Count > 0) liquids.LevelsIn(chunksNew, levelBuffer); else levelBuffer.Clear();
                var news = new List<int>(chunksNew);
                Send(p.ClientId, Msg.Levels, w =>
                {
                    // Chunks that just came into range: forget what you had for them, here is all of it.
                    w.Write(news.Count);
                    foreach (var k in news) w.Write(k);
                    w.Write(levelBuffer.Count);
                    foreach (var c in levelBuffer) { w.Write(c.x); w.Write((short)c.y); w.Write(c.z); w.Write(c.raw); }
                    // Changes in chunks they already had.
                    int n = 0;
                    foreach (var c in levelChanges) if (InOld(p, c.x, c.z)) n++;
                    w.Write(n);
                    foreach (var c in levelChanges) if (InOld(p, c.x, c.z)) { w.Write(c.x); w.Write((short)c.y); w.Write(c.z); w.Write(c.raw); }
                });
            }
            levelChanges.Clear();
        }

        bool InOld(PlayerState p, int x, int z) { int k = LiquidSystem.ChunkKeyOf(x, z); return p.LevelChunks.Contains(k) && !chunksNew.Contains(k); }
        // ---- crossbow bolts -----------------------------------------------------------------------------

        const int BoltsPerMessage = 23;   // 29 bytes each and 24 for an ended one: with both lists full it still fits one packet

        /// <summary>
        /// 20 times a second, each friend gets the bolts within 64 blocks of their own player (where, which way) and the ones
        /// that ended in the last 0.3 s (the spot and the host time), unreliably: an end is repeated about six times, so a
        /// lost message only costs one update. Nothing is sent while there are no bolts near them.
        /// </summary>
        void SendBolts()
        {
            double now = Now;
            Bolt.Ended.RemoveAll(e => now - e.t > 0.3);
            foreach (var p in players.Values)
            {
                if (!p.Welcomed) continue;
                boltLive.Clear(); boltEnded.Clear();
                foreach (var b in Bolt.All)
                    if (b != null && boltLive.Count < BoltsPerMessage && (b.transform.position - p.Position).sqrMagnitude <= MobRange * MobRange) boltLive.Add(b);
                foreach (var e in Bolt.Ended)
                    if (boltEnded.Count < BoltsPerMessage && (e.pos - p.Position).sqrMagnitude <= MobRange * MobRange) boltEnded.Add(e);
                bool any = boltLive.Count > 0 || boltEnded.Count > 0;
                if (!any && !p.BoltsShown) continue;
                p.BoltsShown = any;   // one empty message after the last, so their game knows they are all gone
                Send(p.ClientId, Msg.Bolts, w =>
                {
                    w.Write(now);
                    w.Write((byte)boltLive.Count);
                    foreach (var b in boltLive) { w.Write(b.NetId); w.Write((byte)b.Kind); w.Write(b.transform.position); w.Write(b.Velocity); }
                    w.Write((byte)boltEnded.Count);
                    foreach (var e in boltEnded) { w.Write(e.id); w.Write(e.pos); w.Write(e.t); }
                }, NetworkDelivery.UnreliableSequenced);
            }
        }

        readonly List<Bolt> boltLive = new List<Bolt>();
        readonly List<(int id, Vector3 pos, double t)> boltEnded = new List<(int, Vector3, double)>();
        /// <summary>Tells the friends near 'at' that a goblin or chicken was hurt or died, a bomber blew up or a bolt flew.</summary>
        public void MobEvent(MobEv kind, int id, Vector3 at, Vector3 extra, float range = MobRange)
        {
            if (kind != MobEv.Blast && id == 0) return;   // never sent to anyone: nobody has it
            foreach (var p in players.Values)
            {
                if (!p.Welcomed || (p.Position - at).sqrMagnitude > (range + 16f) * (range + 16f)) continue;
                Send(p.ClientId, Msg.MobEvent, w => { w.Write((byte)kind); w.Write(id); w.Write(at); w.Write(extra); });
            }
        }

        public void MachineComplete(Vector3 at)
        {
            foreach (var p in players.Values)
                if (p.Welcomed && (p.Position-at).sqrMagnitude <= 32f*32f)
                    Send(p.ClientId, Msg.MachineComplete, w => w.Write(at));
        }

        /// <summary>
        /// An enemy hit a friend: the host decides (half a second of safety after a hit, nothing in dev mode or when dead),
        /// takes the health off its own copy and tells their game, which shows the hit and the push back.
        /// </summary>
        public bool HitPlayer(PlayerState p, int points, Vector3 from, float push, float slow = 0f, float age = 0f, float pierce = 0f)
        {
            if (!p.Welcomed || p.Dead || p.DevMode || p.Choosing || p.Ride == 2 || points <= 0 || p.Health <= 0) return false;
            if (Time.time - p.LastHurt < 0.5f) return false;
            p.LastHurt = Time.time;
            int cap = PlayerHealth.Max + Classes.Health(p.Class) + Meals.Health(p.Meals);
            if (Classes.Blocks(p.Class, p.Health, cap))   // their class blocked it: 0 points tells them so
            {
                Send(p.ClientId, Msg.Hurt, w => { w.Write(Now); w.Write(0); w.Write(from); w.Write(0f); w.Write(0f); w.Write(age); });
                return false;
            }
            if (p.Blocking && CombatSettings.CanBlock(p.Inventory.SelectedId)) points = PlayerHealth.Behind(points);
            points = PlayerHealth.Survivable(PowerSuit.Shielded(Armor.Reduce(points, p.Equip, ref p.ArmorCarry, pierce), p.Equip), p.Health, cap);   // their worn armor; the friend's game gets the reduced hit
            p.Health = Mathf.Max(0, p.Health - points);
            Send(p.ClientId, Msg.Hurt, w => { w.Write(Now); w.Write(points); w.Write(from); w.Write(push); w.Write(slow); w.Write(age); });
            return true;
        }

        // Joining players already have the full roster in Welcome. Send later changes reliably.
        public void SendGuards(int key, int living)
        {
            foreach (var p in players.Values)
                if (p.Welcomed) Send(p.ClientId, Msg.Guards, w => { w.Write(key); w.Write(living); });
        }

        void FlushBlocks()
        {
            if (changed.Count == 0) return;
            var list = changed.ToArray();
            changed.Clear();
            foreach (var p in players.Values)
            {
                if (!p.Welcomed) continue;
                Send(p.ClientId, Msg.Blocks, w =>
                {
                    w.Write(list.Length);
                    foreach (var c in list) { w.Write(c.x); w.Write((short)c.y); w.Write(c.z); w.Write((byte)c.t); if (HomeBlocks.IsHome(c.t)) w.Write(c.home); }
                });
            }
            // New machines: their facing, tap side and starting contents.
            var m = Machines.Instance;
            if (m == null) return;
            var batch = new EntityBatch();
            var seen = new HashSet<Vector3Int>();
            foreach (var c in list)
            {
                var pos = new Vector3Int(c.x, c.y, c.z);
                if (!Machines.IsEntityBlock(c.t) || Crops.IsGrowing(c.t) || !seen.Add(pos)) continue;   // a crop's age only matters here
                var e = m.Get(pos);
                if (e != null && e.Type == c.t) batch.list.Add(m.ExportOne(e));
            }
            if (batch.list.Count == 0) return;
            byte[] json = Encoding.UTF8.GetBytes(JsonUtility.ToJson(batch));
            foreach (var p in players.Values)
                if (p.Welcomed) Send(p.ClientId, Msg.Ents, w => { w.Write(json.Length); w.Write(json); });
        }

        void SendPoses(GameManager gm)
        {
            var host = gm.Local;
            foreach (var to in players.Values)
            {
                if (!to.Welcomed) continue;
                Send(to.ClientId, Msg.Poses, w =>
                {
                    w.Write(Now);             // the host's clock: keeps the friend's estimate of it fresh (NetClient.SeeHostTime)
                    int seen = 1;   // the host plus every other friend who is really there
                    foreach (var o in players.Values) if (o != to && o.Welcomed && !o.Choosing) seen++;
                    w.Write(seen);
                    WritePose(w, NetworkManager.ServerClientId, NetSession.PlayerName, NetSession.PlayerId, host);
                    foreach (var o in players.Values)
                        if (o != to && o.Welcomed && !o.Choosing) WritePose(w, o.ClientId, o.Name, o.Id, o);
                }, NetworkDelivery.UnreliableSequenced);
            }
        }

        static void WritePose(BinaryWriter w, ulong key, string name, string id, PlayerState p)
        {
            w.Write(key); w.Write(name ?? ""); w.Write(id ?? "");
            w.Write(p.Position); w.Write(p.Yaw); w.Write(p.Pitch);
            w.Write((byte)((p.Crouching ? 1 : 0) | (p.Blocking ? 2 : 0) | (p.Dead ? 4 : 0) | p.Ride << 4 | (p.Swinging ? 128 : 0)));
            foreach (var worn in Armor.Ids(p.Equip)) w.Write(worn);   // what they wear: every game shows it on their figure
            w.Write(p.LookPacked); w.Write((byte)p.Class); w.Write(p.Inventory.SelectedId);
        }

        /// <summary>Tells a friend's game that they lie in this bed, or are up again, and how many of us sleep.</summary>
        public void SendSleep(PlayerState p, bool on, int asleep, int all) =>
            Send(p.ClientId, Msg.Sleep, w => { w.Write(on); w.Write(p.Bed); w.Write(asleep); w.Write(all); });

        /// <summary>The time of day jumped (everybody slept): tell the friends at once.</summary>
        public void ClockChanged() => SendClock();

        void SendClock()
        {
            if (sky == null) sky = UnityEngine.Object.FindAnyObjectByType<DayNightCycle>();
            if (weather == null) weather = UnityEngine.Object.FindAnyObjectByType<WeatherSystem>();
            float time = sky != null ? sky.timeOfDay : 0.3f;
            byte kind = (byte)(weather != null ? weather.Current : WeatherSystem.Kind.Clear);
            foreach (var p in players.Values)
                if (p.Welcomed) Send(p.ClientId, Msg.Clock, w => { w.Write(time); w.Write(kind); w.Write(SharedClock.Seconds); w.Write(SharedClock.Slept); });
        }

        /// <summary>Names over the friends' heads.</summary>
        public void DrawNames() { foreach (var a in avatars.Values) if (a != null) a.DrawName(); }
    }
}
