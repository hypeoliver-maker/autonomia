using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Flowing water, oil and lava, Minecraft style. Every liquid block has a level: 0 is a source,
    /// 1..Spread is flowing (further from the source = lower). Falling liquid is always full strength.
    ///
    /// Nothing scans the world: a block is only updated when it, or a block next to it, has just
    /// changed. Those blocks wait in a queue, each liquid with its own delay (LiquidSettings), and at
    /// most LiquidSettings.MaxUpdatesPerFrame are handled per frame. Blocks whose neighbourhood is not
    /// loaded wait (parked) until their chunk comes back. The level of every non-source block lives
    /// here (sources need none, so generated lakes cost nothing) and is saved with the world.
    ///
    /// Interactions: water + lava = stone, lava (or fire, or a torch) + oil = fire, water puts fire out,
    /// oil floats on water (water above oil swaps places with it).
    /// </summary>
    public sealed class LiquidSystem : MonoBehaviour
    {
        public static LiquidSystem Instance { get; private set; }

        const int S = WorldSettings.ChunkSize;
        const byte Falling = 0x80;

        readonly Dictionary<long, byte> levels = new Dictionary<long, byte>();
        // Cells that were untouched (no player edit) before liquid ran in: when it drains away, the
        // edit is forgotten again, so flowing liquid does not leave a trail of edits in the save.
        readonly HashSet<long> fresh = new HashSet<long>();
        const long FreshFlag = 0x40;
        readonly Dictionary<long, List<long>> due = new Dictionary<long, List<long>>();
        readonly HashSet<long> queued = new HashSet<long>();
        readonly Dictionary<int, List<long>> parked = new Dictionary<int, List<long>>();
        readonly System.Random rng = new System.Random();

        long tick;          // game ticks done
        long nextTick = 1;  // next tick whose queue is still to be handled
        float clock;        // seconds of unpaused play
        VoxelWorld world;

        /// <summary>Updates done in the last frame (for the debug overlay).</summary>
        public int LastFrameUpdates { get; private set; }
        public int Queued => queued.Count;

        // Blocks whose level has just changed: how high they stood before (-1 = a stream that fell into them) and when. Only for the
        // picture: World/LiquidSurface.cs lets the surface glide from the old height to the new one.
        readonly Dictionary<long, (float from, float at)> moved = new Dictionary<long, (float, float)>();
        readonly List<long> still = new List<long>();
        float tidy;
        const float FallsIn = -1f, Remembered = 3f;

        /// <summary>Any thread: did this block's level change a moment ago?</summary>
        public static bool Moved(int x, int y, int z, out float from, out float at)
        {
            from = at = 0f;
            var me = Instance;
            if (me == null || me.moved.Count == 0) return false;
            lock (me.moved) { if (!me.moved.TryGetValue(Pack(x, y, z), out var m)) return false; from = m.from; at = m.at; return true; }
        }

        void Glide(long k, float from) { lock (moved) moved[k] = (from, Time.timeSinceLevelLoad); }

        void ForgetStill()
        {
            if (moved.Count == 0 || Time.unscaledTime < tidy) return;
            tidy = Time.unscaledTime + 1f;
            still.Clear();
            foreach (var kv in moved) if (Time.timeSinceLevelLoad - kv.Value.at > Remembered) still.Add(kv.Key);
            lock (moved) foreach (var k in still) moved.Remove(k);
        }

        static float Stands(BlockType t, byte raw)
        {
            var kind = LiquidSettings.For(t);
            return kind == null ? 0f : raw == 0 || (raw & Falling) != 0 ? 0.875f : 0.875f * (kind.Spread + 1 - Mathf.Min(raw & 15, kind.Spread)) / (kind.Spread + 1f);
        }

        void Awake() => Instance = this;
        void OnDestroy() { if (Instance == this) Instance = null; }

        public void Clear()
        {
            lock (levels) levels.Clear(); lock (moved) moved.Clear(); fresh.Clear(); due.Clear(); queued.Clear(); parked.Clear();
            tick = 0; nextTick = 1; clock = 0f;
        }

        // ---- positions --------------------------------------------------------------------------

        static long Pack(int x, int y, int z) => ((long)x << 24) | ((long)z << 10) | (long)y;
        static void Unpack(long k, out int x, out int y, out int z) { x = (int)(k >> 24); z = (int)((k >> 10) & 0x3FFF); y = (int)(k & 0x3FF); }
        static int ChunkKey(int x, int z) => (x / S) * WorldSettings.ChunksPerSide + z / S;

        /// <summary>The level of a liquid block: 0 = source (or not a liquid), 1..7 flowing, +128 when falling.</summary>
        public static byte LevelAt(int x, int y, int z)
        {
            var me = Instance;
            if (me == null || me.levels.Count == 0) return 0;
            lock (me.levels) return me.levels.TryGetValue(Pack(x, y, z), out var v) ? v : (byte)0;   // the mesh workers ask too (World/ChunkWorkers.cs)
        }

        /// <summary>How high the top of a liquid block is drawn (0..1), when no liquid of its kind is above it.</summary>
        public static float SurfaceHeight(BlockType type, int x, int y, int z, float full)
        {
            byte raw = LevelAt(x, y, z);
            if (raw == 0 || (raw & Falling) != 0) return full;
            var kind = LiquidSettings.For(type);
            int spread = kind != null ? kind.Spread : 7;
            return full * (spread + 1 - Mathf.Min(raw & 15, spread)) / (spread + 1f);
        }

        /// <summary>True for a flowing (not falling) liquid block: it is drawn lower than a full block.</summary>
        public static bool IsLowered(int x, int y, int z)
        {
            byte raw = LevelAt(x, y, z);
            return raw != 0 && (raw & Falling) == 0;
        }

        BlockType Get(int x, int y, int z)
        {
            if (y < 0) return BlockType.Stone;
            if (y >= WorldSettings.Height) return BlockType.Air;
            if (x < 0 || z < 0 || x >= WorldSettings.SizeBlocks || z >= WorldSettings.SizeBlocks) return BlockType.Stone; // the world edge holds liquid in
            return world.TryGetBlock(x, y, z, out var b) ? b : BlockType.Stone;
        }

        bool Drop(long k) { lock (levels) return levels.Remove(k); }
        byte Raw(int x, int y, int z) => levels.TryGetValue(Pack(x, y, z), out var v) ? v : (byte)0;

        // ---- queue ------------------------------------------------------------------------------

        /// <summary>Called by VoxelWorld.SetBlock for every block change: wakes the block and its neighbours.</summary>
        public void OnBlockChanged(int x, int y, int z, BlockType before, BlockType after)
        {
            if (world == null) world = VoxelWorld.Instance;
            if (!BlockInfo.IsLiquid(after))
            {
                long k = Pack(x, y, z);
                Drop(k);
                if (fresh.Remove(k) && after == BlockType.Air) world?.ForgetEdit(x, y, z); // back to the generated air
            }
            if (Net.IsClient)   // a friend's copy never flows itself: the host sends the levels
            {
                if (BlockInfo.IsLiquid(after) && before != after) Glide(Pack(x, y, z), 0f);
                return;
            }
            ScheduleAround(x, y, z);
        }

        void ScheduleAround(int x, int y, int z)
        {
            Schedule(x, y, z);
            Schedule(x + 1, y, z); Schedule(x - 1, y, z);
            Schedule(x, y + 1, z); Schedule(x, y - 1, z);
            Schedule(x, y, z + 1); Schedule(x, y, z - 1);
        }

        void Schedule(int x, int y, int z)
        {
            if (world == null) world = VoxelWorld.Instance;
            if (world == null || y < 0 || y >= WorldSettings.Height || x < 0 || z < 0 || x >= WorldSettings.SizeBlocks || z >= WorldSettings.SizeBlocks) return;
            if (!world.TryGetBlock(x, y, z, out var b)) return; // not loaded: it gets woken when something next to it changes again
            int delay;
            if (b == BlockType.Fire) delay = rng.Next(LiquidSettings.FireMinTicks, LiquidSettings.FireMaxTicks + 1);
            else
            {
                var kind = LiquidSettings.For(b);
                if (kind == null) return;
                delay = kind.TickDelay;
            }
            Enqueue(Pack(x, y, z), delay);
        }

        void Enqueue(long k, int delay)
        {
            if (!queued.Add(k)) return;
            long t = tick + Mathf.Max(1, delay);
            if (t < nextTick) t = nextTick;
            if (!due.TryGetValue(t, out var list)) due[t] = list = new List<long>();
            list.Add(k);
        }

        /// <summary>Called by VoxelWorld when a chunk is loaded: blocks that waited for it go back in the queue.</summary>
        public void OnChunkLoaded(int cx, int cz)
        {
            int key = cx * WorldSettings.ChunksPerSide + cz;
            if (!parked.TryGetValue(key, out var list)) return;
            parked.Remove(key);
            foreach (var k in list) Enqueue(k, 1);
        }

        /// <summary>True when every chunk the update of (x, z) may look at is loaded; otherwise parks it on a missing one.</summary>
        bool Ready(long k, int x, int z)
        {
            int r = LiquidSettings.DropSearch + 1;
            for (int i = 0; i < 4; i++)
            {
                int px = Mathf.Clamp(x + ((i & 1) == 0 ? -r : r), 0, WorldSettings.SizeBlocks - 1);
                int pz = Mathf.Clamp(z + ((i & 2) == 0 ? -r : r), 0, WorldSettings.SizeBlocks - 1);
                if (world.IsLoaded(px / S, pz / S)) continue;
                int key = ChunkKey(px, pz);
                if (!parked.TryGetValue(key, out var list)) parked[key] = list = new List<long>();
                list.Add(k);
                return false;
            }
            return true;
        }

        // ---- per frame --------------------------------------------------------------------------

        void Update()
        {
            var gm = GameManager.Instance;
            world = VoxelWorld.Instance;
            LastFrameUpdates = 0;
            ForgetStill();
            if (gm == null || world == null || !gm.InGame || (gm.Paused && !Net.Online) || Net.IsClient) return;   // liquids flow on the host only (Net/)

            clock += Time.deltaTime;
            long target = (long)(clock * LiquidSettings.TicksPerSecond);
            tick = System.Math.Max(tick, target); // the queue is worked off at most MaxUpdatesPerFrame per frame

            LastFrameUpdates = Process(LiquidSettings.MaxUpdatesPerFrame);
        }

        /// <summary>For tests: makes this the running system and plays this many game ticks at once (no update limit).</summary>
        public int RunTicks(int ticks)
        {
            Instance = this;
            world = VoxelWorld.Instance;
            tick += ticks;
            return Process(int.MaxValue);
        }

        int Process(int budget)
        {
            int done = 0;
            world.BeginBatch(); // every touched chunk is re-meshed once, at the end
            try
            {
                while (nextTick <= tick && budget > 0)
                {
                    if (!due.TryGetValue(nextTick, out var list)) { nextTick++; continue; }
                    // handle from the end so a half-done list can stay for the next frame
                    while (list.Count > 0 && budget > 0)
                    {
                        long k = list[list.Count - 1];
                        list.RemoveAt(list.Count - 1);
                        queued.Remove(k);
                        Unpack(k, out int x, out int y, out int z);
                        if (!Ready(k, x, z)) continue;
                        budget--;
                        done++;
                        UpdateBlock(x, y, z);
                    }
                    if (list.Count == 0) { due.Remove(nextTick); nextTick++; }
                }
            }
            finally { world.EndBatch(); }
            return done;
        }

        // ---- the rules --------------------------------------------------------------------------

        static readonly int[] Hx = { 1, -1, 0, 0 }, Hz = { 0, 0, 1, -1 };

        void Set(int x, int y, int z, BlockType t, byte raw)
        {
            long k = Pack(x, y, z);
            byte old = levels.TryGetValue(k, out var o) ? o : (byte)0;
            var before = Get(x, y, z);
            if (BlockInfo.IsLiquid(t) && raw != 0) lock (levels) levels[k] = raw; else Drop(k);
            byte now = BlockInfo.IsLiquid(t) ? raw : (byte)0;
            if (BlockInfo.IsLiquid(t) && (before != t || old != now))
                Glide(k, (now & Falling) != 0 && before != t ? FallsIn : before == t ? Stands(t, old) : 0f);
            if (old != now) LevelSet?.Invoke(x, y, z, now);   // host: joined friends near it get the new level (Net/NetServer.cs)
            if (before == BlockType.Air && BlockInfo.IsLiquid(t) && !world.HasEdit(new Vector3Int(x, y, z))) fresh.Add(k);
            if (before != t) world.SetBlock(x, y, z, t);   // wakes the neighbours through OnBlockChanged
            else if (old != raw) { world.MarkChanged(x, y, z); ScheduleAround(x, y, z); }
            if (before != t || old != raw) world.TouchCorner(x, y, z);
        }

        /// <summary>Small plants the flow carries off, so it does not stop at every tuft of grass.</summary>
        static bool Washes(BlockType n) => MeadowPlants.Is(n);

        void UpdateBlock(int x, int y, int z)
        {
            var t = Get(x, y, z);
            if (t == BlockType.Fire) { world.SetBlock(x, y, z, BlockType.Air); return; } // burnt out
            var kind = LiquidSettings.For(t);
            if (kind == null) return;

            // 1. What it touches.
            for (int f = 0; f < 6; f++)
            {
                int nx = x + (f == 0 ? 1 : f == 1 ? -1 : 0), ny = y + (f == 2 ? 1 : f == 3 ? -1 : 0), nz = z + (f == 4 ? 1 : f == 5 ? -1 : 0);
                var n = Get(nx, ny, nz);
                if (t == BlockType.Lava && n == BlockType.Water) { Set(x, y, z, BlockType.Stone, 0); return; }
                if (t == BlockType.Water && n == BlockType.Lava) Set(nx, ny, nz, BlockType.Stone, 0);
                if (t == BlockType.Water && n == BlockType.Fire) Set(nx, ny, nz, BlockType.Air, 0);
                if (t == BlockType.Lava && n == BlockType.Oil) Set(nx, ny, nz, BlockType.Fire, 0);
                if (kind.Flammable && (n == BlockType.Lava || n == BlockType.Fire || n == BlockType.Torch)) { Set(x, y, z, BlockType.Fire, 0); return; }
            }
            // Oil floats: water sitting on oil swaps places with it.
            if (t == BlockType.Water && Get(x, y - 1, z) == BlockType.Oil)
            {
                byte waterRaw = Raw(x, y, z), oilRaw = Raw(x, y - 1, z);
                Set(x, y, z, BlockType.Oil, oilRaw);
                Set(x, y - 1, z, BlockType.Water, waterRaw);
                return;
            }

            // 2. A flowing block works out its level again from what feeds it, or drains away.
            byte raw = Raw(x, y, z);
            if (raw != 0)
            {
                byte want;
                if (Get(x, y + 1, z) == t) want = (byte)(Falling | 1);
                else
                {
                    int best = 99, sources = 0;
                    for (int d = 0; d < 4; d++)
                    {
                        if (Get(x + Hx[d], y, z + Hz[d]) != t) continue;
                        byte r = Raw(x + Hx[d], y, z + Hz[d]);
                        if (r == 0) sources++;
                        int eff = r == 0 || (r & Falling) != 0 ? 0 : r & 15;
                        best = Mathf.Min(best, eff + 1);
                    }
                    var below = Get(x, y - 1, z);
                    bool floor = BlockInfo.IsSolid(below) || (below == t && Raw(x, y - 1, z) == 0);
                    if (kind.InfiniteSources && sources >= 2 && floor) want = 0;
                    else if (best > kind.Spread) { Set(x, y, z, BlockType.Air, 0); return; } // lost its supply
                    else want = (byte)best;
                }
                if (want != raw) { Set(x, y, z, t, want); raw = want; }
            }

            // 3. Flow: down first, sideways only when it can't fall.
            var under = Get(x, y - 1, z);
            if (TryEnter(t, x, y - 1, z, under)) { Set(x, y - 1, z, t, (byte)(Falling | 1)); return; }
            if (under == t)
            {
                byte ru = Raw(x, y - 1, z);
                if (ru != 0 && (ru & Falling) == 0) Set(x, y - 1, z, t, (byte)(Falling | 1));
                return;
            }
            int level = (raw & Falling) != 0 ? 0 : raw & 15;
            int next = level + 1;
            if (next > kind.Spread) return;

            int mask = FlowDirections(t, x, y, z);
            for (int d = 0; d < 4; d++)
            {
                if ((mask & (1 << d)) == 0) continue;
                int nx = x + Hx[d], nz = z + Hz[d];
                var n = Get(nx, y, nz);
                if (TryEnter(t, nx, y, nz, n)) Set(nx, y, nz, t, (byte)next);
                else if (n == t)
                {
                    byte rn = Raw(nx, y, nz);
                    if (rn != 0 && (rn & Falling) == 0 && (rn & 15) > next) Set(nx, y, nz, t, (byte)next);
                }
            }
        }

        /// <summary>Can liquid t run into this cell? Also does what happens when liquids meet there.</summary>
        bool TryEnter(BlockType t, int x, int y, int z, BlockType n)
        {
            if (n == BlockType.Air || Washes(n)) return true;
            if (n == BlockType.Fire) return t != BlockType.Oil;                            // water puts it out, lava runs over it
            if (t == BlockType.Lava && n == BlockType.Water) { Set(x, y, z, BlockType.Stone, 0); return false; }
            if (t == BlockType.Water && n == BlockType.Lava) { Set(x, y, z, BlockType.Stone, 0); return false; }
            if (t == BlockType.Lava && n == BlockType.Oil) { Set(x, y, z, BlockType.Fire, 0); return false; }
            return false;
        }

        bool Passable(BlockType t, BlockType n) => n == BlockType.Air || Washes(n) || n == t || (n == BlockType.Fire && t != BlockType.Oil);

        /// <summary>Which sideways directions to flow in: towards the nearest drop within DropSearch blocks, or all ways.</summary>
        int FlowDirections(BlockType t, int x, int y, int z)
        {
            int best = int.MaxValue, mask = 0, open = 0;
            for (int d = 0; d < 4; d++)
            {
                int nx = x + Hx[d], nz = z + Hz[d];
                var n = Get(nx, y, nz);
                if (!Passable(t, n) || (n == t && Raw(nx, y, nz) == 0)) continue;
                open |= 1 << d;
                int dist = DropDistance(t, nx, y, nz, 1, d ^ 1);
                if (dist < best) { best = dist; mask = 1 << d; }
                else if (dist == best) mask |= 1 << d;
            }
            return best >= 1000 ? open : mask;
        }

        int DropDistance(BlockType t, int x, int y, int z, int depth, int cameFrom)
        {
            var below = Get(x, y - 1, z);
            if (below == BlockType.Air || below == t || Washes(below)) return depth;
            if (depth >= LiquidSettings.DropSearch) return 1000;
            int best = 1000;
            for (int d = 0; d < 4; d++)
            {
                if (d == cameFrom) continue;
                int nx = x + Hx[d], nz = z + Hz[d];
                if (!Passable(t, Get(nx, y, nz))) continue;
                best = Mathf.Min(best, DropDistance(t, nx, y, nz, depth + 1, d ^ 1));
            }
            return best;
        }

        // ---- debug and saving -------------------------------------------------------------------

        /// <summary>Places a source of a liquid (dev mode testing).</summary>
        public void PlaceSource(int x, int y, int z, BlockType t)
        {
            world = VoxelWorld.Instance;
            if (world == null) return;
            if (Drop(Pack(x, y, z))) LevelSet?.Invoke(x, y, z, 0);
            if (world.GetBlock(x, y, z) == BlockType.Air && !world.HasEdit(new Vector3Int(x, y, z))) fresh.Add(Pack(x, y, z));
            world.SetBlock(x, y, z, t);
            ScheduleAround(x, y, z);
        }

        /// <summary>Removes a liquid block (a future bucket or pump). Returns what was there.</summary>
        public BlockType TakeSource(int x, int y, int z)
        {
            world = VoxelWorld.Instance;
            var t = Get(x, y, z);
            if (!BlockInfo.IsLiquid(t)) return BlockType.Air;
            Drop(Pack(x, y, z));
            world.SetBlock(x, y, z, BlockType.Air);
            return t;
        }

        // ---- multiplayer (Assets/Scripts/Net/) ------------------------------------------------------
        // Liquids flow on the host only. Joined friends get the blocks like any other block change, and the levels (how
        // high flowing liquid stands) for the chunks near their own player: every change, and all of a chunk's levels
        // when it comes into their range.

        /// <summary>Host: a liquid block's level changed (0 = a source, or no longer a liquid).</summary>
        public static event System.Action<int, int, int, byte> LevelSet;

        public static int ChunkKeyOf(int x, int z) => ChunkKey(x, z);

        /// <summary>Host: every level in these chunks (for a friend who just came near them).</summary>
        public void LevelsIn(HashSet<int> chunkKeys, List<(int x, int y, int z, byte raw)> into)
        {
            into.Clear();
            foreach (var kv in levels)
            {
                Unpack(kv.Key, out int x, out int y, out int z);
                if (chunkKeys.Contains(ChunkKey(x, z))) into.Add((x, y, z, kv.Value));
            }
        }

        /// <summary>A friend's game: forgets the levels of a chunk (the host's full list for it follows).</summary>
        public void ClearChunkLevels(int chunkKey)
        {
            List<long> drop = null;
            foreach (var k in levels.Keys)
            {
                Unpack(k, out int x, out _, out int z);
                if (ChunkKey(x, z) == chunkKey) (drop ??= new List<long>()).Add(k);
            }
            if (drop == null) return;
            if (world == null) world = VoxelWorld.Instance;
            foreach (var k in drop)
            {
                Drop(k);
                Unpack(k, out int x, out int y, out int z);
                world?.MarkChanged(x, y, z);
            }
        }

        /// <summary>A friend's game: the host's level for one liquid block; it is drawn again at that height.</summary>
        public void ApplyRemoteLevel(int x, int y, int z, byte raw)
        {
            if (world == null) world = VoxelWorld.Instance;
            if (world == null || !world.TryGetBlock(x, y, z, out var b)) return;
            long k = Pack(x, y, z);
            byte old = levels.TryGetValue(k, out var o) ? o : (byte)0;
            if (raw != 0 && BlockInfo.IsLiquid(b)) lock (levels) levels[k] = raw; else Drop(k);
            byte now = levels.TryGetValue(k, out var v) ? v : (byte)0;
            if (old == now) return;
            // The block itself came just before its first level.
            bool young = Moved(x, y, z, out _, out float at) && Time.timeSinceLevelLoad - at < 0.1f;
            if (young) { if ((now & Falling) != 0) Glide(k, FallsIn); }
            else if (BlockInfo.IsLiquid(b)) Glide(k, Stands(b, old));
            world.MarkChanged(x, y, z);
            world.TouchCorner(x, y, z);
        }

        public long[] ExportLevels()
        {
            // value byte: the level, plus 0x40 for a cell that was untouched before the liquid came
            var a = new List<long>(levels.Count + fresh.Count);
            foreach (var kv in levels) a.Add((kv.Key << 8) | kv.Value | (fresh.Contains(kv.Key) ? FreshFlag : 0));
            foreach (var k in fresh) if (!levels.ContainsKey(k)) a.Add((k << 8) | FreshFlag);
            return a.ToArray();
        }

        public long[] ExportQueue()
        {
            var a = new List<long>(queued);
            foreach (var p in parked.Values) a.AddRange(p);
            return a.ToArray();
        }

        public void Import(long[] savedLevels, long[] savedQueue)
        {
            Clear();
            if (savedLevels != null)
                foreach (var v in savedLevels)
                {
                    byte raw = (byte)(v & 0xBF);
                    if (raw != 0) lock (levels) levels[v >> 8] = raw;
                    if ((v & FreshFlag) != 0) fresh.Add(v >> 8);
                }
            if (savedQueue != null) foreach (var k in savedQueue) Enqueue(k, 1);
        }
    }
}
