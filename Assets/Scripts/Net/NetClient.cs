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
    /// A joined friend's side of a session. It keeps a copy of the host's world for drawing and aiming, sends what the
    /// player does (NetClient.SendAct, SendUi, the pose 20 times a second) and applies what the host sends back.
    /// Panels change the local copy at once (ContainerOps) and the host's answer (with the number of the last operation
    /// it did) replaces it, so nothing can be duplicated or lost by a slow connection.
    /// </summary>
    public sealed class NetClient
    {
        public static NetClient Instance { get; private set; }

        readonly NetworkManager nm;
        readonly Dictionary<ulong, RemoteAvatar> avatars = new Dictionary<ulong, RemoteAvatar>();
        readonly HashSet<ulong> seenThisPose = new HashSet<ulong>();
        readonly List<(int id, ItemStack stack, Vector3 pos)> dropBuffer = new List<(int, ItemStack, Vector3)>();
        byte[][] worldParts;
        int partsLeft;
        bool inWorld;
        int seq, acked;
        float poseTimer;
        DayNightCycle sky;

        /// <summary>The other players as shown here (for tests).</summary>
        public IEnumerable<RemoteAvatar> Avatars => avatars.Values;

        /// <summary>Operations sent that the host has not answered yet.</summary>
        public bool Pending => seq != acked;

        public NetClient(NetworkManager nm)
        {
            this.nm = nm;
            Instance = this;
            clockKnown = false;
            var m = nm.CustomMessagingManager;
            Register(m, Msg.World, OnWorld);
            Register(m, Msg.Blocks, OnBlocks);
            Register(m, Msg.Guards, r => VoxelWorld.Instance.Sites?.Guards.Receive(r.ReadInt32(), r.ReadInt32()));
            Register(m, Msg.Ents, OnEnts);
            Register(m, Msg.Inv, OnInv);
            Register(m, Msg.Poses, OnPoses);
            Register(m, Msg.Toast, r => GameManager.Instance.ShowToast(r.ReadString()));
            Register(m, Msg.Tier, r => TierProgress.Hear(r.ReadByte()));
            Register(m, Msg.Research, Research.Hear);
            Register(m, Msg.Open, OnOpen);
            Register(m, Msg.Vitals, OnVitals);
            Register(m, Msg.Clock, OnClock);
            Register(m, Msg.Drops, OnDrops);
            Register(m, Msg.DropMoves, OnDropMoves);
            Register(m, Msg.Mobs, OnMobs);
            Register(m, Msg.MobEvent, OnMobEvent);
            Register(m, Msg.Webs, OnWebs);
            Register(m, Msg.Zips, OnZips);
            Register(m, Msg.Graves, r =>
            {
                var list = new System.Collections.Generic.List<(int, Vector3)>();
                for (int n = r.ReadInt32(); n > 0; n--) { int id = r.ReadInt32(); list.Add((id, r.ReadVector3())); }
                GraveSystem.Instance?.Received(list);
            });
            Register(m, Msg.MachineComplete, r => Sfx.MachineCompleteAt(r.ReadVector3()));
            Register(m, Msg.Hurt, OnHurt);
            Register(m, Msg.Bolts, OnBolts);
            Register(m, Msg.Pipes, r => { double t = r.ReadDouble(); SeeHostTime(t); Machines.Instance?.ApplyPipeChanges(t, r); });
            Register(m, Msg.Looks, r => { int n = r.ReadInt32(); Machines.Instance?.ApplyLooks(r, n); });
            Register(m, Msg.Levels, OnLevels);
            Register(m, Msg.Sleep, r => Sleep.OnMessage(r.ReadBoolean(), r.ReadVector3Int(), r.ReadInt32(), r.ReadInt32()));
            Register(m, Msg.Skills, r => { var x = new float[SkillSet.Count]; for (int i = 0; i < x.Length; i++) x[i] = r.ReadSingle(); GameManager.Instance.Local.Skills.Import(x); });
            Register(m, Msg.Sound, r => Sfx.PlayOwn((SfxId)r.ReadByte()));
        }

        static readonly string[] Names = { Msg.Sleep, Msg.World, Msg.Guards, Msg.Blocks, Msg.Ents, Msg.Inv, Msg.Poses, Msg.Toast, Msg.Open, Msg.Vitals, Msg.Clock, Msg.Drops, Msg.DropMoves, Msg.Mobs, Msg.MobEvent, Msg.Hurt, Msg.Bolts, Msg.Pipes, Msg.Looks, Msg.Levels, Msg.MachineComplete, Msg.Sound, Msg.Skills, Msg.Webs, Msg.Tier, Msg.Research, Msg.Graves };

        void Register(CustomMessagingManager m, string name, Action<BinaryReader> handle)
        {
            bool reliable = name != Msg.Poses && name != Msg.Mobs && name != Msg.DropMoves && name != Msg.Bolts;   // these travel unreliably (a newer one follows)
            m.RegisterNamedMessageHandler(name, (sender, reader) =>
            {
                if (Instance != this) return;
                reader.ReadValueSafe(out byte[] data);
                NetSim.In(() =>   // at once, or later while the lag test is on
                {
                    if (Instance != this) return;
                    if (!inWorld && name != Msg.World) return;   // nothing applies before the world has arrived
                    NetStats.Count(name, data.Length);
                    try { using (var r = new BinaryReader(new MemoryStream(data))) handle(r); }
                    catch (Exception e) { Debug.LogWarning("[Net] bad " + name + " message: " + e.Message); }
                }, reliable);
            });
        }

        public void Stop()
        {
            var m = nm != null ? nm.CustomMessagingManager : null;
            if (m != null) foreach (var n in Names) m.UnregisterNamedMessageHandler(n);
            foreach (var a in avatars.Values) if (a != null) UnityEngine.Object.Destroy(a.gameObject);
            avatars.Clear();
            ClearMobs();
            ClearBolts();
            if (Instance == this) Instance = null;
        }

        // ---- sending ----------------------------------------------------------------------------------

        static void Send(string msg, Action<BinaryWriter> write, NetworkDelivery delivery = NetworkDelivery.ReliableFragmentedSequenced)
        {
            var c = Instance;
            if (c == null || c.nm == null || !c.nm.IsConnectedClient) return;
            byte[] data;
            using (var ms = new MemoryStream())
            {
                using (var w = new BinaryWriter(ms)) write(w);
                data = ms.ToArray();
            }
            bool reliable = delivery != NetworkDelivery.Unreliable && delivery != NetworkDelivery.UnreliableSequenced;
            NetSim.Out(() =>   // at once, or later while the lag test is on
            {
                if (Instance != c || c.nm == null || !c.nm.IsConnectedClient) return;
                using (var fw = new FastBufferWriter(data.Length + 16, Allocator.Temp, data.Length + 64))
                {
                    fw.WriteValueSafe(data);
                    c.nm.CustomMessagingManager.SendNamedMessage(msg, NetworkManager.ServerClientId, fw, delivery);
                }
            }, reliable);
        }

        static void WritePose(BinaryWriter w)
        {
            var gm = GameManager.Instance;
            var me = gm.Local;
            w.Write(me.Position); w.Write(me.Yaw); w.Write(me.Pitch);
            w.Write((byte)((me.Crouching ? 1 : 0) | (me.DevMode ? 2 : 0) | (me.Dead ? 4 : 0) | (me.Thrusting ? 8 : 0) | ZipRide.State << 4 | (me.Sprinting ? 64 : 0) | (me.Swinging ? 128 : 0)));
            w.Write((byte)Mathf.Clamp(me.Health, 0, 255));
            foreach (var m in me.Meals) { w.Write(m.id); w.Write((ushort)Mathf.CeilToInt(m.left)); }
            w.Write((byte)gm.Local.Inventory.Selected);
            w.Write((byte)DrillModes.Current);
            w.Write(me.StaminaUsed);
            w.Write((byte)((gm.Player != null && gm.Player.Blocking ? 1 : 0) | (me.NightSight ? 2 : 0)));
        }

        /// <summary>Asks the host to break, use or place at a block (BlockInteraction on a joined game).</summary>
        public static void SendAct(ActKind kind, Vector3Int cell, Vector3Int before, bool crouchPlace)
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            // The pose the click was made from (the regular pose message may be a frame old).
            gm.Local.Position = gm.Player.transform.position;
            gm.Local.Yaw = gm.Player.Yaw;
            gm.Local.Pitch = gm.Player.Pitch;
            Send(Msg.Act, w => { w.Write((byte)kind); w.Write(cell); w.Write(before); w.Write(crouchPlace); WritePose(w); });
        }

        /// <summary>Tells the host who we are in this world.</summary>
        public static void SendWho(int look, PlayerClass cls) => Send(Msg.Who, w => { w.Write(look); w.Write((byte)cls); });

        /// <summary>Sends a panel operation (already done on the local copy by ContainerOps.Run).</summary>
        public static void SendUi(UiOp op)
        {
            var c = Instance;
            if (c == null) return;
            int n = ++c.seq;
            Send(Msg.Ui, w => { w.Write(n); op.Write(w); });
        }

        public void Tick()
        {
            var gm = GameManager.Instance;
            if (!inWorld || gm == null || !gm.InGame) return;
            ApplyHurts();
            if ((poseTimer -= Time.unscaledDeltaTime) <= 0f)
            {
                poseTimer = 0.05f;
                Send(Msg.Pose, WritePose, NetworkDelivery.UnreliableSequenced);
            }
        }

        // ---- receiving --------------------------------------------------------------------------------

        void OnWorld(BinaryReader r)
        {
            int index = r.ReadInt32(), total = r.ReadInt32(), n = r.ReadInt32();
            byte[] piece = r.ReadBytes(n);
            if (worldParts == null || worldParts.Length != total) { worldParts = new byte[total][]; partsLeft = total; }
            if (worldParts[index] == null) partsLeft--;
            worldParts[index] = piece;
            if (partsLeft > 0) return;

            int size = 0;
            foreach (var p in worldParts) size += p.Length;
            var packed = new byte[size];
            int at = 0;
            foreach (var p in worldParts) { Buffer.BlockCopy(p, 0, packed, at, p.Length); at += p.Length; }
            worldParts = null;
            var d = JsonUtility.FromJson<SaveData>(Encoding.UTF8.GetString(NetIO.Gunzip(packed)));
            Debug.Log($"[Net] joined world '{d.name}' (seed {d.seed}, {d.edits?.Length ?? 0} edits, {d.machines?.Length ?? 0} entities)");
            GameManager.Instance.EnterRemoteWorld(d);
            inWorld = true;
            seq = acked = 0;
            NetSession.Instance?.Joined();
        }

        void OnBlocks(BinaryReader r)
        {
            var world = VoxelWorld.Instance;
            if (world == null) return;
            int n = r.ReadInt32();
            int sounds = 0;
            world.BeginBatch();
            try
            {
                for (int i = 0; i < n; i++)
                {
                    int x = r.ReadInt32(), y = r.ReadInt16(), z = r.ReadInt32();
                    var t = (BlockType)r.ReadByte();
                    var was = world.GetBlock(x, y, z);
                    if (HomeBlocks.IsHome(t))
                    {
                        ushort state = r.ReadUInt16();
                        if (was == t && Home.Get(x, y, z) == state) continue;
                        world.SetHome(x, y, z, state);
                        if (HomeBlocks.IsHome(was)) continue;   // turned, opened, lit: HomeLive makes those sounds
                    }
                    else
                    {
                        if (was == t) continue;
                        world.SetBlock(x, y, z, t);
                    }
                    // The host's game makes these sounds itself; here they follow the blocks (a few per message).
                    if (sounds >= 2) continue;
                    if (t == BlockType.TilledSoil) { BlockInteraction.TillEffects(new Vector3Int(x, y, z)); sounds++; continue; }
                    var at = new Vector3(x + 0.5f, y + 0.5f, z + 0.5f);
                    if (t == BlockType.Air && !BlockInfo.IsLiquid(was))
                    {
                        var c = new Vector3Int(x, y, z);
                        if (BlockInteraction.AlreadyHeard(c)) continue;   // your own last blow made its sound and chips at once
                        var like = Home.Like(was, c);
                        if (MineFeel.KindOf(like) != MineKind.None) BreakEffects.Burst(c, like, n > 1 ? MineFeel.ExtraChips : MineFeel.BreakChips);
                        Sfx.Break(was, at); sounds++;
                    }
                    else if (was == BlockType.Air && !BlockInfo.IsLiquid(t)) { Sfx.Place(t, at); sounds++; }
                }
            }
            finally { world.EndBatch(); }
        }

        void OnEnts(BinaryReader r)
        {
            int n = r.ReadInt32();
            var batch = JsonUtility.FromJson<EntityBatch>(Encoding.UTF8.GetString(r.ReadBytes(n)));
            var m = Machines.Instance;
            var gm = GameManager.Instance;
            if (m == null || batch?.list == null) return;
            foreach (var s in batch.list)
            {
                // While an operation on the open panel is on its way, keep showing our own guess.
                if (Pending && gm.ScreenEntity != null && gm.ScreenEntity.Pos == new Vector3Int(s.x, s.y, s.z)) continue;
                m.ApplySnapshot(s);
            }
            if (batch.grids != null) foreach (var g in batch.grids) m.ApplyGridReport(g);   // grid monitor and power panels
        }

        void OnInv(BinaryReader r)
        {
            var me = GameManager.Instance.Local;
            int ack = r.ReadInt32();
            acked = Mathf.Max(acked, ack);
            if (ack != seq) return;   // more operations are on their way; the answer to the last one will follow
            int selected = me.Inventory.Selected;
            r.ReadStacksInto(me.Inventory.Slots);
            me.Inventory.Selected = selected;
            me.Held = r.ReadStack();
            r.ReadStacksInto(me.Grid2);
            r.ReadStacksInto(me.Grid3);
            r.ReadStacksInto(me.Grid4);
            r.ReadStacksInto(me.Grid5);
            r.ReadStacksInto(me.Equip);
        }

        void OnPoses(BinaryReader r)
        {
            SeeHostTime(r.ReadDouble());
            int n = r.ReadInt32();
            seenThisPose.Clear();
            for (int i = 0; i < n; i++)
            {
                ulong key = r.ReadUInt64();
                string name = r.ReadString(), id = r.ReadString();
                var pos = r.ReadVector3();
                float yaw = r.ReadSingle(), pitch = r.ReadSingle();
                byte flags = r.ReadByte();
                var worn = new ushort[Armor.SlotCount];
                for (int e = 0; e < worn.Length; e++) worn[e] = r.ReadUInt16();
                int look = r.ReadInt32();
                var cls = Classes.From(r.ReadByte());
                ushort held = r.ReadUInt16();
                if (key == nm.LocalClientId) continue;
                seenThisPose.Add(key);
                if (!avatars.TryGetValue(key, out var a) || a == null) avatars[key] = a = RemoteAvatar.Create(name, id);
                a.Set(pos, yaw, pitch, (flags & 1) != 0, (flags & 4) != 0, (flags & 2) != 0);
                a.Equip = worn;
                a.Ride = (byte)(flags >> 4 & 3);
                a.Show(look, cls, held, (flags & 128) != 0);
            }
            List<ulong> gone = null;
            foreach (var k in avatars.Keys) if (!seenThisPose.Contains(k)) (gone ??= new List<ulong>()).Add(k);
            if (gone != null)
                foreach (var k in gone) { if (avatars[k] != null) UnityEngine.Object.Destroy(avatars[k].gameObject); avatars.Remove(k); }
        }

        void OnOpen(BinaryReader r)
        {
            var gm = GameManager.Instance;
            var screen = (UiScreen)r.ReadByte();
            var pos = r.ReadVector3Int();
            if (gm.InventoryOpen && gm.Screen == screen) return;
            var entity = screen == UiScreen.Machine ? Machines.Instance?.Get(pos) : null;
            if (screen == UiScreen.Machine && entity == null) return;
            if (gm.InventoryOpen) gm.SetInventoryOpen(false);
            gm.OpenScreen(screen, entity);
        }

        void OnVitals(BinaryReader r)
        {
            var player = GameManager.Instance.Player;
            // The host took the food from our inventory: it works from here on.
            ushort food = r.ReadUInt16();
            if (player.Food.Eat(food)) { Sfx.Eat(); HandMotion.Ate(food); }
            if (food == (ushort)ItemId.Cheeseburger) player.Health.Heal(999);
        }

        void OnClock(BinaryReader r)
        {
            float time = r.ReadSingle();
            var kind = (WeatherSystem.Kind)r.ReadByte();
            double seconds = r.ReadDouble(), slept = r.ReadDouble();
            if (sky == null) sky = UnityEngine.Object.FindAnyObjectByType<DayNightCycle>();
            if (sky != null) sky.timeOfDay = time;
            WeatherSystem.Remote = kind;
            SharedClock.Seconds = seconds; SharedClock.Slept = slept;
        }

        readonly List<int> dropGone = new List<int>();

        void OnDrops(BinaryReader r)
        {
            double t = r.ReadDouble();
            SeeHostTime(t);
            int n = r.ReadInt32();
            dropBuffer.Clear();
            for (int i = 0; i < n; i++)
            {
                int id = r.ReadInt32();
                var st = r.ReadStack();
                var pos = r.ReadVector3();
                dropBuffer.Add((id, st, pos));
            }
            dropGone.Clear();
            int gone = r.ReadInt32();
            for (int i = 0; i < gone; i++) dropGone.Add(r.ReadInt32());
            DroppedItems.ApplyRemote(t, dropBuffer, dropGone);
        }

        readonly List<(int id, ushort item, Vector3 pos)> dropMoves = new List<(int, ushort, Vector3)>();

        void OnDropMoves(BinaryReader r)
        {
            double t = r.ReadDouble();
            SeeHostTime(t);
            int n = r.ReadByte();
            dropMoves.Clear();
            for (int i = 0; i < n; i++) dropMoves.Add((r.ReadInt32(), r.ReadUInt16(), r.ReadVector3()));
            DroppedItems.MoveRemote(t, dropMoves);
        }

        // ---- the host's clock -------------------------------------------------------------------------

        /// <summary>How far behind the host's clock things are drawn: room for two late updates at 20 a second.</summary>
        public const double DrawDelay = 0.12;
        static double clockOffset;
        static bool clockKnown;

        /// <summary>The host's clock as it is now here (NetServer.Now plus the quickest trip a message made).</summary>
        public static double HostNow => Time.realtimeSinceStartupAsDouble + clockOffset;
        /// <summary>The moment things the host moves are drawn at (a little in the past, between two updates).</summary>
        public static double RenderTime => HostNow - DrawDelay;

        /// <summary>Every message with the host's clock in it keeps the estimate up to date.</summary>
        public static void SeeHostTime(double hostTime)
        {
            double off = hostTime - Time.realtimeSinceStartupAsDouble;
            // The quickest message tells the truth (a slow one only arrived late). Drift down a little all the time so a
            // lucky early estimate cannot stay too far ahead.
            if (!clockKnown || off > clockOffset) { clockOffset = off; clockKnown = true; }
            else clockOffset = System.Math.Max(off, clockOffset - 0.0005);
        }


        // ---- creatures -----------------------------------------------------------------------

        readonly Dictionary<int, Component> mobs = new Dictionary<int, Component>();
        readonly HashSet<int> mobsSeen = new HashSet<int>();
        readonly List<int> mobsGone = new List<int>();
        readonly Dictionary<int, int> mobMisses = new Dictionary<int, int>();

        /// <summary>Creatures shown here (copies of the host's; for tests).</summary>
        public int MobCount => mobs.Count;

        void OnMobs(BinaryReader r)
        {
            double t = r.ReadDouble();
            SeeHostTime(t);
            int n = r.ReadByte();
            mobsSeen.Clear();
            for (int i = 0; i < n; i++)
            {
                int id = r.ReadInt32();
                byte kind = r.ReadByte();
                var pos = r.ReadVector3();
                bool spider = kind == NetServer.MobHunter || kind == NetServer.MobWeaver || kind == NetServer.MobScout;
                float yaw = 0f;
                var turn = Quaternion.identity;
                if (spider) turn = NetIO.UnpackTurn(r.ReadUInt32()); else yaw = r.ReadSingle();
                byte flags = r.ReadByte(), health = r.ReadByte(), fuse = r.ReadByte();
                mobsSeen.Add(id);
                mobs.TryGetValue(id, out var m);
                // An older update can come in after the news of its death: that must not bring it back.
                if (m == null && mobsDead.TryGetValue(id, out float died) && Time.realtimeSinceStartup - died < 3f) continue;
                if (m == null)
                {
                    if (kind == NetServer.MobWoodGolem || kind == NetServer.MobStoneGolem)   // first: their numbers are above the animals'
                        m = Golem.SpawnRemote(id, kind == NetServer.MobWoodGolem ? GolemKind.Wood : GolemKind.Stone, pos, (BlockType)health);
                    else if (kind == NetServer.MobFrog) m = LavaFrog.SpawnRemote(id, pos, yaw);
                    else if (DeepMob.IsKind(kind)) m = DeepMob.SpawnRemote(kind, id, pos, yaw, fuse);
                    else if (kind == NetServer.MobBlind) m = Blindhorn.SpawnRemote(id, pos, yaw);
                    else if (kind >= NetServer.MobAnimal && kind != NetServer.MobDire && kind != NetServer.MobPolar)
                        m = Animal.SpawnRemote(id, (AnimalKind)Mathf.Min(kind - NetServer.MobAnimal, (int)AnimalKind.Rabbit), pos);
                    else if (kind == NetServer.MobNest) m = SpiderNestView.CreateRemote(id, pos, flags);
                    else if (kind == NetServer.MobFire) m = Campfire.Create(pos, id);
                    else if (kind == NetServer.MobBear || kind == NetServer.MobPolar || kind == NetServer.MobWolf || kind == NetServer.MobDire || kind == NetServer.MobFish || spider)
                        m = WildAnimal.SpawnRemote(id, kind == NetServer.MobBear || kind == NetServer.MobPolar, pos,
                            kind == NetServer.MobHunter ? SpiderKind.Hunter :
                            kind == NetServer.MobWeaver ? SpiderKind.Weaver : kind == NetServer.MobScout ? SpiderKind.Scout : SpiderKind.None, kind == NetServer.MobFish, kind == NetServer.MobDire, kind == NetServer.MobPolar);
                    else m = kind == NetServer.MobChicken ? (Component)Chicken.SpawnRemote(id, pos) : Goblin.SpawnRemote((GoblinKind)Mathf.Min(kind, (int)GoblinKind.BeastMaster), id, pos);
                    mobs[id] = m;
                }
                if (m is Goblin g) g.ApplyRemote(t, pos, yaw, (flags & 1) != 0, (flags & 2) != 0, (flags & 4) != 0, health, fuse >= 254 ? -1f : fuse / 100f, flags, fuse >= 254 ? fuse == 254 : (bool?)null);
                else if (m is SpiderNestView || m is Campfire) { }
                else if (m is Golem golem) golem.ApplyRemote(t, pos, yaw, flags, health, fuse);
                else if (m is LavaFrog frog) frog.ApplyRemote(t, pos, yaw, health, fuse);
                else if (m is DeepMob deep) deep.ApplyRemote(t, pos, yaw, flags, health, fuse);
                else if (m is Blindhorn horn) horn.ApplyRemote(t, pos, yaw, flags, health);
                else if (m is WildAnimal climber && spider) climber.ApplyRemoteSpider(t, pos, turn, flags, health, fuse);
                else if (m is WildAnimal animal) animal.ApplyRemote(t, pos, yaw, flags, health, fuse);
                else if (m is Animal beast) beast.ApplyRemote(t, pos, yaw, (flags & 1) != 0, (flags & 2) != 0, (flags & 4) != 0, health);
                else ((Chicken)m).ApplyRemote(t, pos, yaw, (flags & 1) != 0, (flags & 4) != 0);
            }
            // Out of range, despawned or killed on the host: gone here too.
            mobsGone.Clear();
            foreach (var kv in mobs) if (!mobsSeen.Contains(kv.Key)) mobsGone.Add(kv.Key);
            foreach (var id in mobsGone)
            {
                // Out of range or despawned (a death comes as its own message): gone once three updates in a row leave it
                // out, so one odd update never replaces it with a fresh copy.
                mobMisses.TryGetValue(id, out int missed);
                if (++missed < 3) { mobMisses[id] = missed; continue; }
                if (MultiplayerTest.Mode != null) Debug.Log($"[Net] mob {id} left (t={t:0.000}, {n} listed)");
                RemoveMob(id);
            }
            foreach (var id in mobsSeen) mobMisses.Remove(id);
        }

        static void OnZips(BinaryReader r)
        {
            var all = new int[r.ReadInt32()];
            for (int i = 0; i < all.Length; i++) all[i] = r.ReadInt32();
            ZipLines.Import(all);
            ZipLines.Told = r.ReadBoolean() ? new Vector3Int(r.ReadInt32(), r.ReadInt32(), r.ReadInt32()) : (Vector3Int?)null;
        }

        void OnWebs(BinaryReader r)
        {
            var home = new Vector3Int(r.ReadInt32(), r.ReadInt32(), r.ReadInt32());
            for (int n = r.ReadUInt16(); n > 0; n--) SpiderNestView.Mark(home, r.ReadInt32());
        }

        readonly Dictionary<int, float> mobsDead = new Dictionary<int, float>();

        void RemoveMob(int id)
        {
            if (mobs.TryGetValue(id, out var m) && m != null) UnityEngine.Object.Destroy(m.gameObject);
            mobs.Remove(id);
            mobMisses.Remove(id);
        }

        void ClearMobs()
        {
            foreach (var m in mobs.Values) if (m != null) UnityEngine.Object.Destroy(m.gameObject);
            mobs.Clear();
            mobsDead.Clear();
            SpiderNestView.Forget();
        }

        void OnMobEvent(BinaryReader r)
        {
            var kind = (MobEv)r.ReadByte();
            int id = r.ReadInt32();
            var at = r.ReadVector3();
            var extra = r.ReadVector3();
            mobs.TryGetValue(id, out var m);
            if (kind == MobEv.Died || kind == MobEv.Blast)
            {
                if (mobsDead.Count > 200) mobsDead.Clear();
                mobsDead[id] = Time.realtimeSinceStartup;
            }
            switch (kind)
            {
                case MobEv.Hurt:
                    if (m is Goblin g) g.RemoteHurt();
                    else if (m is Chicken c) c.RemoteHurt();
                    else if (m is LavaFrog sore) sore.Ouch();
                    else if (m is DeepMob sting) sting.Ouch();
                    else if (m is Blindhorn struck) struck.Ouch();
                    else if (m is Animal hurt) hurt.HurtSound();
                    else if (m is WildAnimal beast) { beast.Flinch(); beast.Splat(false); }
                    break;
                case MobEv.Died:
                    if (m is Goblin gone) { Sfx.GoblinDie(at + Vector3.up); gone.Splat(true); }
                    else if (m is LavaFrog lost) lost.Gone();
                    else if (m is DeepMob slain) slain.Gone();
                    else if (m is Blindhorn fallen) fallen.Gone();
                    else if (m is WildAnimal dead) { dead.Splat(true); dead.DropCorpse(); }
                    else if (m is Animal beastDead) beastDead.HurtSound();
                    else Sfx.ChickenHurt(at + Vector3.up * 0.3f);
                    if (MultiplayerTest.Mode != null) Debug.Log($"[Net] mob {id} died at {at}"); RemoveMob(id);
                    break;
                case NetServer.WebShot:
                    SpiderWeb.Fire(at,extra);
                    break;
                case NetServer.MeteorComes:
                    Meteor.Fall(at, false);
                    break;
                case NetServer.DeepVoice:
                    DeepSound.Say((DeepNoise)Mathf.Clamp((int)extra.x, 0, (int)DeepNoise.Alarm), at);
                    break;
                case NetServer.WolfHowl:
                    WildHowl.Play(at, extra.x, extra.y);
                    break;
                case NetServer.FrogTongue:
                    if (m is LavaFrog frog) frog.Shoot(extra);
                    break;
                case NetServer.SpiderVoice:
                    SpiderSound.Play((SpiderCry)Mathf.Clamp((int)extra.x, 0, 2), at);
                    break;
                case MobEv.Blast:
                    Blast.Show(at);
                    RemoveMob(id);
                    break;
            }
        }

        readonly List<(double t, float wait, int points, Vector3 from, float push, float slow, float age)> hurts = new List<(double, float, int, Vector3, float, float, float)>();

        /// <summary>
        /// An enemy hit us (the host decided). It is shown when this game draws that moment (enemies and bolts are drawn a
        /// little in the past, RenderTime), so a bolt is seen arriving as it hurts and a sword hurts as it swings.
        /// </summary>
        void OnHurt(BinaryReader r)
        {
            double t = r.ReadDouble();
            int points = r.ReadInt32();
            var from = r.ReadVector3();
            float push = r.ReadSingle(), slow = r.ReadSingle(), age = r.ReadSingle();
            hurts.Add((t, Time.realtimeSinceStartup + 0.5f, points, from, push, slow, age));
        }

        void ApplyHurts()
        {
            for (int i = 0; i < hurts.Count; i++)
            {
                var h = hurts[i];
                if (RenderTime < h.t && Time.realtimeSinceStartup < h.wait) continue;   // never later than half a second
                var me = GameManager.Instance.Player;
                if (me != null && h.points == 0) { if (!me.Dodged(h.age)) me.Health.Blocked(); }   // the host: our class blocked it
                else if (me != null && me.Health.Hit(h.points, h.from, h.push, true, h.age)) me.Slow(h.slow);
                hurts.RemoveAt(i--);
            }
        }


        /// <summary>Liquid levels near us: chunks that came into range (all their levels), then changes.</summary>
        void OnLevels(BinaryReader r)
        {
            var liquids = LiquidSystem.Instance;
            if (liquids == null) return;
            int chunks = r.ReadInt32();
            for (int i = 0; i < chunks; i++) liquids.ClearChunkLevels(r.ReadInt32());
            for (int pass = 0; pass < 2; pass++)
            {
                int n = r.ReadInt32();
                for (int i = 0; i < n; i++)
                {
                    int x = r.ReadInt32(), y = r.ReadInt16(), z = r.ReadInt32();
                    liquids.ApplyRemoteLevel(x, y, z, r.ReadByte());
                }
            }
        }
        // ---- crossbow bolts -----------------------------------------------------------------------------

        readonly Dictionary<int, Bolt> bolts = new Dictionary<int, Bolt>();
        readonly HashSet<int> boltsSeen = new HashSet<int>(), boltsEnded = new HashSet<int>();
        readonly List<int> boltsGone = new List<int>();

        /// <summary>The bolts shown here (copies of the host's; for tests).</summary>
        public IEnumerable<Bolt> Bolts => bolts.Values;

        void OnBolts(BinaryReader r)
        {
            double t = r.ReadDouble();
            SeeHostTime(t);
            boltsSeen.Clear();
            int live = r.ReadByte();
            for (int i = 0; i < live; i++)
            {
                int id = r.ReadInt32();
                var kind = (BoltKind)r.ReadByte();
                var pos = r.ReadVector3();
                var vel = r.ReadVector3();
                boltsSeen.Add(id);
                if (boltsEnded.Contains(id)) continue;
                if (!bolts.TryGetValue(id, out var b) || b == null) bolts[id] = b = Bolt.SpawnRemote(id, pos, vel, kind);
                b.ApplyRemote(t, pos, vel);
            }
            int ended = r.ReadByte();
            for (int i = 0; i < ended; i++)
            {
                int id = r.ReadInt32();
                var pos = r.ReadVector3();
                double at = r.ReadDouble();
                boltsSeen.Add(id);
                if (boltsEnded.Add(id) && bolts.TryGetValue(id, out var b) && b != null) b.EndRemote(at, pos);
            }
            // Not mentioned any more (its end got lost): it ends where it was last seen.
            boltsGone.Clear();
            foreach (var kv in bolts) if (kv.Value == null || !boltsSeen.Contains(kv.Key)) boltsGone.Add(kv.Key);
            foreach (var id in boltsGone) { if (bolts[id] != null) bolts[id].LostRemote(); else bolts.Remove(id); }
            if (boltsEnded.Count > 500) boltsEnded.Clear();
        }

        void ClearBolts()
        {
            foreach (var b in bolts.Values) if (b != null) UnityEngine.Object.Destroy(b.gameObject);
            bolts.Clear();
        }

        /// <summary>Names over the other players' heads.</summary>
        public void DrawNames() { foreach (var a in avatars.Values) if (a != null) a.DrawName(); }
    }
}
