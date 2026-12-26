using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Items lying on the ground (Vintage Story style): a broken block pops out as a small cube, any
    /// other item as a flat pixel sprite. It falls, lands and then just lies there - no hovering or
    /// spinning. Walk over it to pick it up. What you mined or chopped yourself (rock and wood) pops out and
    /// then flies to you, if you are near and have room for it (numbers in Player/MineFeel.cs).
    ///
    /// Kept cheap on purpose:
    /// - no physics engine: one manager moves every drop with a few block lookups, and a drop that
    ///   has landed only checks every quarter second that the block under it is still there;
    /// - meshes are shared per item (and per light level), all drops use two materials;
    /// - equal drops that land close together merge into one stack;
    /// - drops vanish after 10 minutes, and past 300 ordinary drops the oldest goes first.
    /// Crate spills are exempt from count eviction so breaking a second full chest cannot erase the first.
    /// Drops are not saved: they are cleared when you leave the world.
    /// </summary>
    public sealed class DroppedItems : MonoBehaviour
    {
        public const int MaxDrops = 300;
        public const float Lifetime = 600f;

        const float Gravity = 22f;
        const float PickupRadius = 1.4f;     // around the middle of the player's body
        const float PickupDelay = 0.5f;      // seconds before a fresh drop can be picked up
        const float MergeRadius = 0.9f;
        const float CubeHalf = 0.14f;        // a dropped block is a 0.28 m cube
        const float SpriteSize = 0.5f;       // a dropped item is a 0.5 m flat sprite
        const float SpriteHalf = 0.01f;
        const int LightLevels = 4;           // 0 = open sky ... 3 = deep in a cave

        static readonly Color CaveTint = new Color(0.22f, 0.22f, 0.27f);
        static readonly float[] Shade = { 1f, 0.5f, 0.8f, 0.8f, 0.65f, 0.65f };

        sealed class Drop
        {
            public ItemStack stack;
            public Vector3 pos, vel;
            public bool resting, fromCrate;
            public float age;
            public float half;
            public int light = -1;
            public MeshFilter filter;
            public GameObject go;
            public int netId;   // the host's number for this drop (multiplayer: friends get the changes, see NetServer)
            public Interp path; // a friend's game: the host's positions, drawn smoothly
            public PlayerState to;       // who broke it: it flies to them
            public bool flying, arriving;  // on its way; a friend's game: the host has handed it over, only the last bit is drawn
            public float speed, look;    // how fast it flies, and when to look again whether it can
            public Vector3 moved;        // a friend's game: how it moved in the last frame, blocks a second
        }

        static DroppedItems instance;
        int nextNetId = 1;
        readonly Dictionary<int, Drop> byNetId = new Dictionary<int, Drop>();   // a friend's game
        /// <summary>A friend's game: draw time minus the host time of the latest update (debugging; about -0.1 s is right).</summary>
        public static double Lead;
        /// <summary>The moment (real time) a friend's game last worked out where the drops are.</summary>
        internal static double DrawnAt;

        // ---- multiplayer (Assets/Scripts/Net/) ----------------------------------------------------

        /// <summary>Host: the drops near a point, to send to a friend standing there (each friend's own position).</summary>
        public static void Near(Vector3 at, float radius, List<(int id, ItemStack stack, Vector3 pos)> into)
        {
            into.Clear();
            if (instance == null) return;
            foreach (var d in instance.drops)
                if ((d.pos - at).sqrMagnitude <= radius * radius) into.Add((d.netId, d.stack, d.pos));
        }

        /// <summary>
        /// A friend's game: the host's changes to the drops near us at host time t (new and moved ones, and the ones that
        /// are gone or out of range). They are drawn smoothly between the host's updates; they don't fall or get picked up here.
        /// </summary>
        public static void ApplyRemote(double t, List<(int id, ItemStack stack, Vector3 pos)> changed, List<int> removed)
        {
            if (instance == null) instance = new GameObject("DroppedItems").AddComponent<DroppedItems>();
            instance.Mirror(t, changed, removed);
        }

        /// <summary>
        /// A friend's game: where falling drops are now (sent unreliably, so one may be missing or come before the drop's
        /// own reliable "new drop" message: then it starts here). A drop the host said is gone never comes back this way.
        /// </summary>
        public static void MoveRemote(double t, List<(int id, ushort item, Vector3 pos)> moves)
        {
            if (instance == null) instance = new GameObject("DroppedItems").AddComponent<DroppedItems>();
            var self = instance;
            if (self.world == null && GameManager.Instance != null) self.world = GameManager.Instance.World;
            foreach (var m in moves)
            {
                if (self.goneIds.Contains(m.id)) continue;
                if (!self.byNetId.TryGetValue(m.id, out var d)) d = self.AddRemote(m.id, new ItemStack { id = m.item, count = 1 }, m.pos);
                d.path.Add(t, m.pos);
            }
        }

        readonly HashSet<int> goneIds = new HashSet<int>();   // a friend's game: drops the host removed

        Drop AddRemote(int id, ItemStack stack, Vector3 pos)
        {
            Add(stack, pos, true);
            var d = drops[drops.Count - 1];
            d.netId = id;
            d.vel = Vector3.zero;
            d.resting = true;
            d.path = new Interp();
            byNetId[id] = d;
            return d;
        }

        void Mirror(double t, List<(int id, ItemStack stack, Vector3 pos)> changed, List<int> removed)
        {
            Lead = NetClient.RenderTime - t;   // debugging: how far the drawing is ahead of (+) or behind (-) this update
            if (world == null && GameManager.Instance != null) world = GameManager.Instance.World;
            foreach (var id in removed)
            {
                goneIds.Add(id);
                if (!byNetId.TryGetValue(id, out var gone)) continue;
                // It flew to you and the host has put it in your bag: here it is drawn a moment late, so let it arrive.
                var me = GameManager.Instance != null ? GameManager.Instance.Player : null;
                Vector3 way = me != null ? me.transform.position + Vector3.up * .9f - gone.pos : Vector3.zero;
                if (me != null && gone.moved.magnitude > 2.5f && way.magnitude < 4f && Vector3.Dot(gone.moved, way) > 0f) { byNetId.Remove(id); gone.path = null; gone.arriving = true; gone.age = 0f; }
                else Remove(drops.IndexOf(gone));
            }
            foreach (var e in changed)
            {
                goneIds.Remove(e.id);   // back in range
                if (byNetId.TryGetValue(e.id, out var d) && d.stack.id != e.stack.id) { Remove(drops.IndexOf(d)); d = null; }
                if (d == null) d = AddRemote(e.id, e.stack, e.pos);
                d.stack = e.stack;
                d.path.Add(t, e.pos);
            }
        }

        readonly List<Drop> drops = new List<Drop>();
        readonly Dictionary<int, Mesh> meshes = new Dictionary<int, Mesh>();
        VoxelWorld world;
        Material blockMat, itemMat;
        Color32[] iconPx;
        int iconW;
        float restCheck;

        /// <summary>Tests: drops that flew to somebody and arrived, and how many are on their way now.</summary>
        internal static int Arrived { get; private set; }
        internal static int OnTheirWay { get { int n = 0; if (instance != null) foreach (var d in instance.drops) if (d.flying || d.arriving) n++; return n; } }

        /// <summary>How many drops are lying around (for tests and debugging).</summary>
        public static int Count => instance == null ? 0 : instance.drops.Count;

        /// <summary>Where the drop nearest to a point is drawn right now (for tests).</summary>
        public static bool DrawnNear(Vector3 at, float radius, out Vector3 pos)
        {
            pos = default;
            if (instance == null) return false;
            float best = radius * radius;
            bool found = false;
            foreach (var d in instance.drops)
            {
                if (d.go == null) continue;
                float sq = (d.go.transform.position - at).sqrMagnitude;
                if (sq <= best) { best = sq; pos = d.go.transform.position; found = true; }
            }
            return found;
        }

        /// <summary>Drops a stack at a world position: it pops up a little, scatters and falls.</summary>
        public static void Spawn(ItemStack st, Vector3 at, bool fromCrate = false, PlayerState to = null)
        {
            if (st.IsEmpty || Net.IsClient) return;   // a friend's game only shows the host's drops (ApplyRemote)
            if (instance == null) instance = new GameObject("DroppedItems").AddComponent<DroppedItems>();
            instance.Add(st, at, fromCrate || (ItemInfo.IsBlock(st.id) && Crates.IsCrate((BlockType)st.id)));
            if (to != null) { var d = instance.drops[instance.drops.Count - 1]; d.to = to; d.look = MineFeel.FlyAfter; PopOut(d); }
            Blindhorn.Noise(at, Blindhorn.ItemHeard);
        }

        /// <summary>Drops a list of stacks at one place, joining equal items into as few drops as possible.</summary>
        public static void SpawnAll(List<ItemStack> stacks, Vector3 at, bool fromCrate = false, PlayerState to = null)
        {
            var joined = new List<ItemStack>();
            foreach (var st in stacks)
            {
                if (st.IsEmpty) continue;
                int left = st.count, max = ItemInfo.MaxStackOf(st.id);
                for (int i = 0; i < joined.Count && left > 0 && max > 1; i++)
                {
                    var j = joined[i];
                    if (j.id != st.id || j.wear != st.wear || j.count >= max) continue;
                    int n = Mathf.Min(left, max - j.count);
                    j.count += n; left -= n; joined[i] = j;
                }
                while (left > 0)
                {
                    int n = Mathf.Min(left, Mathf.Max(1, max));
                    joined.Add(new ItemStack { id = st.id, count = n, wear = st.wear, mods = st.mods });
                    left -= n;
                }
            }
            foreach (var st in joined) Spawn(st, at, fromCrate, to);
        }

        /// <summary>Removes every drop (leaving a world).</summary>
        public static void ClearAll()
        {
            if (instance != null) instance.Clear();
        }

        // ---- adding and removing ------------------------------------------------------------------

        int ordinaryCount;

        void Add(ItemStack st, Vector3 at, bool fromCrate)
        {
            if (world == null && GameManager.Instance != null) world = GameManager.Instance.World;
            if (!fromCrate)
            {
                if (ordinaryCount >= MaxDrops) Remove(drops.FindIndex(d => !d.fromCrate));
                ordinaryCount++;
            }

            bool piece = HomeBlocks.OfItem(st.id) != null, cube = piece || IsCube(st.id);
            var d = new Drop
            {
                stack = st, fromCrate = fromCrate,
                pos = at, netId = nextNetId++,
                half = cube ? CubeHalf : SpriteHalf,
                vel = st.id == (ushort)ItemId.RawFish ? Vector3.down : new Vector3(Random.Range(-1.6f, 1.6f), Random.Range(2.5f, 4f), Random.Range(-1.6f, 1.6f)),
            };
            d.go = new GameObject("Drop " + ItemInfo.Name(st.id));
            d.go.transform.SetParent(transform, false);
            d.go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            d.filter = d.go.AddComponent<MeshFilter>();
            var mr = d.go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = piece ? HomeArt.ItemMaterial : cube ? BlockMaterial() : ItemMaterial();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            drops.Add(d);
            Relight(d);
        }

        void Remove(int i)
        {
            if (i < 0) return;
            if (drops[i].path != null) byNetId.Remove(drops[i].netId);
            if (!drops[i].fromCrate) ordinaryCount--;
            Destroy(drops[i].go);
            drops.RemoveAt(i);
        }

        void Clear()
        {
            for (int i = drops.Count - 1; i >= 0; i--) Remove(i);
            goneIds.Clear();
        }

        void OnDestroy()
        {
            foreach (var m in meshes.Values) Destroy(m);
            if (blockMat != null) { Destroy(blockMat.mainTexture); Destroy(blockMat); }
            if (itemMat != null) Destroy(itemMat);
            if (instance == this) instance = null;
        }

        // ---- the update loop --------------------------------------------------------------------

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || !gm.InGame || gm.World == null) { if (drops.Count > 0) Clear(); world = null; return; }
            if (gm.World != world) { Clear(); world = gm.World; }
            if (Net.IsClient)
            {
                // A friend's game: the host moves the drops and hands them out; here they are drawn a moment in
                // the past, between the host's updates (Net/Interp.cs), so they fall smoothly.
                double at = NetClient.RenderTime, now = Time.realtimeSinceStartupAsDouble;
                float took = Mathf.Clamp((float)(now - DrawnAt), .0001f, .25f);   // not the length of the frame: a hitch inside it counts too
                DrawnAt = now;
                bool relight = Time.frameCount % 8 == 0;
                Vector3 me = gm.Player != null ? gm.Player.transform.position + Vector3.up * .9f : Vector3.zero;
                for (int i = drops.Count - 1; i >= 0; i--)
                {
                    var m = drops[i];
                    if (m.arriving)
                    {
                        m.age += Time.deltaTime;
                        m.pos = Vector3.MoveTowards(m.pos, me, MineFeel.FlySpeed * Time.deltaTime);
                        m.go.transform.position = m.pos;
                        if (m.age > .5f || (m.pos - me).sqrMagnitude < MineFeel.FlyTouch * MineFeel.FlyTouch) { Arrived++; Remove(i); }
                        continue;
                    }
                    if (m.path == null) continue;
                    Vector3 p = Steady(m, at, took);
                    m.moved = Vector3.Lerp(m.moved, (p - m.pos) / took, .5f);
                    m.pos = p;
                    m.go.transform.position = p;
                    if (relight) Relight(m);
                }
                return;
            }
            if ((gm.Paused && !Net.Online) || drops.Count == 0) return;

            // A slow frame (the host generating a far friend's chunks, say) is caught up in steps rather than
            // played in slow motion: falling is moved in steps of at most 50 ms.
            float dt = Mathf.Min(Time.deltaTime, 0.25f);
            int steps = Mathf.Max(1, Mathf.CeilToInt(dt / 0.05f));
            restCheck -= dt;
            bool checkRest = restCheck <= 0f;
            if (checkRest) restCheck = 0.25f;

            bool canPick = gm.Player != null && !gm.Dead;
            Vector3 body = canPick ? gm.Player.transform.position + Vector3.up * 0.9f : Vector3.zero;

            for (int i = drops.Count - 1; i >= 0; i--)
            {
                var d = drops[i];
                d.age += dt;
                if (d.age > Lifetime) { Remove(i); continue; }

                if (d.to != null && Fly(d, dt))
                {
                    if (d.stack.count <= 0) Remove(i);
                    continue;
                }
                if (d.resting)
                {
                    if (checkRest && !Supported(d)) d.resting = false;
                }
                if (!d.resting)
                {
                    bool landed = false;
                    for (int s = 0; s < steps && !landed; s++) landed = Fall(d, dt / steps);
                    if (landed) Blindhorn.Noise(d.pos, Blindhorn.ItemHeard);
                    if (landed && Merge(i)) continue; // landed and joined another drop
                }

                if (canPick && d.age > PickupDelay && (d.pos - body).sqrMagnitude < PickupRadius * PickupRadius)
                {
                    int before = d.stack.count;
                    int left = gm.Inventory.Add(d.stack);
                    if (left < before) Sfx.Pickup();
                    if (left <= 0) { Remove(i); continue; }
                    d.stack.count = left; // inventory full: the rest stays on the ground
                }
                // Host: joined friends walking over it pick it up into their inventory (Net/NetServer.cs).
                if (d.age > PickupDelay && NetServer.Instance != null && NetServer.Instance.TryPickup(d.pos, ref d.stack))
                {
                    if (d.stack.count <= 0) { Remove(i); continue; }
                }
            }
        }

        /// <summary>
        /// A friend's game: where to draw a drop now. Our idea of the host's clock can leap forward and a message can come late; then the place on
        /// its path leaps (a third of a block for one that flies to you). The drop itself hurries after it, a quarter faster than it really goes.
        /// </summary>
        static Vector3 Steady(Drop m, double at, float took)
        {
            m.path.Sample(at, out var p, out _);
            float off = (p - m.pos).sqrMagnitude;
            if (off < 1e-8f || off > 9f) return p;   // lying still, or far off: there at once
            m.path.Sample(at - .05, out var before, out _);
            return Vector3.MoveTowards(m.pos, p, Mathf.Max(8f, (p - before).magnitude / .05f * 1.25f) * took);
        }

        // ---- flying to whoever broke it (Player/MineFeel.cs) --------------------------------------

        /// <summary>The middle of the body of the player this drop belongs to, if they are here, alive and have room.</summary>
        static bool Owner(Drop d, out Vector3 body)
        {
            body = default;
            var gm = GameManager.Instance;
            if (d.to.IsLocal) { if (gm.Player == null || gm.Dead) return false; body = gm.Player.transform.position + Vector3.up * .9f; }
            else { if (NetServer.Instance == null || !NetServer.Instance.CanCollect(d.to)) return false; body = d.to.Position + Vector3.up * .9f; }
            return d.to.Inventory.HasRoom(d.stack);
        }

        /// <summary>Out of the hole and a little towards whoever broke the block.</summary>
        static void PopOut(Drop d)
        {
            Vector3 way = Owner(d, out var body) ? body - d.pos : Vector3.zero; way.y = 0f;
            Vector2 stray = Random.insideUnitCircle * MineFeel.PopStray;
            d.vel = (way.sqrMagnitude > .01f ? way.normalized * MineFeel.PopOut : Vector3.zero) + new Vector3(stray.x, Random.Range(MineFeel.PopUp * .85f, MineFeel.PopUp * 1.1f), stray.y);
        }

        /// <summary>Tests: where the newest drop is.</summary>
        internal static Vector3 Newest => instance != null && instance.drops.Count > 0 ? instance.drops[instance.drops.Count - 1].pos : Vector3.zero;

        /// <summary>Moves a drop on its way to its owner. False: it is not flying, so it falls and lies there like any other.</summary>
        bool Fly(Drop d, float dt)
        {
            if (!d.flying)
            {
                if (d.age < d.look) return false;
                d.look = d.age + .3f;   // not now: look again in a moment
                if (!Owner(d, out var there) || (there - d.pos).sqrMagnitude > MineFeel.FlyReach * MineFeel.FlyReach) return false;
                d.flying = true; d.resting = false; d.speed = MineFeel.FlyStart;
            }
            if (!Owner(d, out var body) || (body - d.pos).sqrMagnitude > MineFeel.FlyReach * MineFeel.FlyReach * 1.7f)
            {
                d.flying = false; d.vel = Vector3.zero; d.look = d.age + 1f;   // too far, dead or full: it drops where it is
                return false;
            }
            d.speed = Mathf.Min(MineFeel.FlySpeed, d.speed + MineFeel.FlyGain * dt);
            d.pos = Vector3.MoveTowards(d.pos, body, d.speed * dt);
            d.go.transform.position = d.pos;
            if (Time.frameCount % 8 == 0) Relight(d);
            if ((d.pos - body).sqrMagnitude > MineFeel.FlyTouch * MineFeel.FlyTouch) return true;
            if (d.to.IsLocal)
            {
                int left = d.to.Inventory.Add(d.stack);
                if (left < d.stack.count) { Sfx.Gather(); Arrived++; }
                d.stack.count = left;
            }
            else if (NetServer.Instance.Collect(d.to, ref d.stack)) Arrived++;
            if (d.stack.count > 0) { d.flying = false; d.vel = Vector3.zero; d.look = d.age + 1f; }   // the bag is full: the rest stays on the ground
            return true;
        }

        // ---- falling ----------------------------------------------------------------------------

        bool Solid(float x, float y, float z) =>
            HalfBlocks.Blocks(world.GetBlock(Mathf.FloorToInt(x), Mathf.FloorToInt(y), Mathf.FloorToInt(z)), Mathf.FloorToInt(y), y);

        /// <summary>The top of the block this point is in.</summary>
        float TopOf(float x, float y, float z) =>
            Mathf.Floor(y) + HalfBlocks.Fill(world.GetBlock(Mathf.FloorToInt(x), Mathf.FloorToInt(y), Mathf.FloorToInt(z)));

        bool Supported(Drop d) =>
            !Solid(d.pos.x, d.pos.y, d.pos.z) && Solid(d.pos.x, d.pos.y - d.half - 0.05f, d.pos.z);

        /// <summary>Moves a falling drop. Returns true on the frame it lands.</summary>
        bool Fall(Drop d, float dt)
        {
            // Stuck inside a block (something was placed on it): pop up on top.
            if (Solid(d.pos.x, d.pos.y, d.pos.z)) d.pos.y = TopOf(d.pos.x, d.pos.y, d.pos.z) + d.half;

            d.vel.y = Mathf.Max(d.vel.y - (Moon.Contains(d.pos) ? Moon.Gravity : Gravity) * dt, -18f); // never more than a block per frame, so it cannot fall through
            if (BlockInfo.IsLiquid(world.GetBlock(Mathf.FloorToInt(d.pos.x), Mathf.FloorToInt(d.pos.y), Mathf.FloorToInt(d.pos.z))))
            {
                // Sinks slowly through water and lava.
                d.vel.x *= 1f - Mathf.Min(1f, 4f * dt);
                d.vel.z *= 1f - Mathf.Min(1f, 4f * dt);
                d.vel.y = Mathf.Max(d.vel.y, -1.5f);
            }

            var next = d.pos + d.vel * dt;
            float low = d.pos.y - d.half + 0.02f;
            if (Solid(next.x, low, d.pos.z)) { next.x = d.pos.x; d.vel.x = 0f; }
            if (Solid(next.x, low, next.z)) { next.z = d.pos.z; d.vel.z = 0f; }

            bool landed = false;
            if (d.vel.y <= 0f && Solid(next.x, next.y - d.half, next.z))
            {
                next.y = TopOf(next.x, next.y - d.half, next.z) + d.half;
                d.vel = Vector3.zero;
                d.resting = landed = true;
            }
            else if (d.vel.y > 0f && Solid(next.x, next.y + d.half, next.z))
            {
                next.y = d.pos.y;
                d.vel.y = 0f;
            }

            d.pos = next;
            d.go.transform.position = d.pos;
            if (landed || Time.frameCount % 8 == 0) Relight(d);
            return landed;
        }

        /// <summary>Joins drop i into a resting drop of the same item close by. True if drop i is gone.</summary>
        bool Merge(int i)
        {
            var d = drops[i];
            int max = ItemInfo.MaxStackOf(d.stack.id);
            if (max <= 1) return false;
            for (int j = 0; j < drops.Count; j++)
            {
                var o = drops[j];
                if (j == i || !o.resting || o.fromCrate != d.fromCrate || o.stack.wear != d.stack.wear || o.stack.id != d.stack.id || o.stack.count >= max) continue;
                if ((o.pos - d.pos).sqrMagnitude > MergeRadius * MergeRadius) continue;
                int n = Mathf.Min(d.stack.count, max - o.stack.count);
                o.stack.count += n;
                d.stack.count -= n;
                if (d.stack.count <= 0) { Remove(i); return true; }
            }
            return false;
        }

        // ---- looks ------------------------------------------------------------------------------

        /// <summary>Blocks drop as little cubes; pebbles, fittings and all other items as flat sprites.</summary>
        static bool IsCube(ushort id) =>
            ItemInfo.IsBlock(id) && (BlockInfo.IsOpaque((BlockType)id) || HalfBlocks.IsHalf((BlockType)id)) && !BlockInfo.IsLiquid((BlockType)id);

        /// <summary>Picks the cave light level for where the drop lies and swaps to that mesh.</summary>
        void Relight(Drop d)
        {
            int light = 0;
            int x = Mathf.FloorToInt(d.pos.x), y = Mathf.FloorToInt(d.pos.y), z = Mathf.FloorToInt(d.pos.z);
            var chunk = world != null ? world.GetChunk(Mathf.FloorToInt(x / (float)Chunk.S), Mathf.FloorToInt(z / (float)Chunk.S)) : null;
            if (chunk != null)
            {
                int depth = chunk.GroundAt(x - chunk.X * Chunk.S, z - chunk.Z * Chunk.S) - y;
                light = Mathf.Clamp(Mathf.CeilToInt(depth / 2f), 0, LightLevels - 1);
            }
            if (light == d.light) return;
            d.light = light;
            d.filter.sharedMesh = MeshFor(d.stack.id, light);
        }

        Material BlockMaterial()
        {
            if (blockMat == null)
                blockMat = new Material(Resources.Load<Shader>("VoxelUnlit")) { mainTexture = BlockAtlas.Create(), name = "DropBlocks" };
            return blockMat;
        }

        Material ItemMaterial()
        {
            if (itemMat == null)
                itemMat = new Material(Resources.Load<Shader>("VoxelUnlit")) { mainTexture = ItemIcons.Atlas, name = "DropItems" };
            return itemMat;
        }

        static Color32 Lit(float shade, int light)
        {
            float under = light / (float)(LightLevels - 1);
            Color c = Color.Lerp(Color.white, CaveTint, under) * shade;
            return new Color32((byte)(Mathf.Clamp01(c.r) * 255f), (byte)(Mathf.Clamp01(c.g) * 255f), (byte)(Mathf.Clamp01(c.b) * 255f), (byte)((1f - under) * 255f));
        }

        Mesh MeshFor(ushort id, int light)
        {
            int key = id * LightLevels + light;
            if (meshes.TryGetValue(key, out var m)) return m;
            m = HomeBlocks.OfItem(id) != null ? HomeModel(id, light) : IsCube(id) ? CubeMesh((BlockType)id, light) : SpriteMesh(id, light);
            meshes[key] = m;
            return m;
        }

        /// <summary>A building piece or piece of furniture drops as a small copy of itself.</summary>
        static Mesh HomeModel(ushort id, int light)
        {
            var from = HomeArt.Model(id);
            var v = from.vertices; var c = from.colors32;
            var tint = Lit(1f, light);
            for (int i = 0; i < v.Length; i++)
            {
                v[i] *= CubeHalf * 2.6f;
                if (c[i].a != 0) c[i] = new Color32((byte)(c[i].r * tint.r / 255), (byte)(c[i].g * tint.g / 255), (byte)(c[i].b * tint.b / 255), tint.a);
            }
            var m = new Mesh { name = from.name };
            m.vertices = v; m.uv = from.uv; m.colors32 = c; m.triangles = from.triangles;
            m.RecalculateBounds();
            return m;
        }

        // Face order and corners as in World/ChunkMesher.cs: 0 top, 1 bottom, 2 +x, 3 -x, 4 +z, 5 -z.
        static readonly int[,,] Corners =
        {
            { { 0, 1, 0 }, { 0, 1, 1 }, { 1, 1, 1 }, { 1, 1, 0 } },
            { { 0, 0, 0 }, { 1, 0, 0 }, { 1, 0, 1 }, { 0, 0, 1 } },
            { { 1, 0, 0 }, { 1, 1, 0 }, { 1, 1, 1 }, { 1, 0, 1 } },
            { { 0, 0, 1 }, { 0, 1, 1 }, { 0, 1, 0 }, { 0, 0, 0 } },
            { { 1, 0, 1 }, { 1, 1, 1 }, { 0, 1, 1 }, { 0, 0, 1 } },
            { { 0, 0, 0 }, { 0, 1, 0 }, { 1, 1, 0 }, { 1, 0, 0 } },
        };
        static readonly Vector2[] QuadUv = { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };

        static Mesh CubeMesh(BlockType type, int light)
        {
            var verts = new List<Vector3>(24);
            var uvs = new List<Vector2>(24);
            var cols = new List<Color32>(24);
            var tris = new List<int>(36);
            const float pad = 0.02f;
            float tileW = 1f / BlockInfo.TileCount;
            for (int f = 0; f < 6; f++)
            {
                int tile = BlockInfo.Tile(type, f == 0 ? 0 : f == 1 ? 1 : 2);
                float u0 = tile * tileW + pad * tileW, u1 = (tile + 1) * tileW - pad * tileW;
                var col = Lit(Shade[f], light);
                int start = verts.Count;
                for (int k = 0; k < 4; k++)
                {
                    float high = Corners[f, k, 1] * HalfBlocks.Fill(type);   // a half block is a flat little box on the same floor
                    verts.Add(new Vector3((Corners[f, k, 0] * 2 - 1) * CubeHalf, (high * 2 - 1) * CubeHalf, (Corners[f, k, 2] * 2 - 1) * CubeHalf));
                    uvs.Add(BlockAtlas.PlainPlace(new Vector2(Mathf.Lerp(u0, u1, QuadUv[k].x), Mathf.Lerp(f >= 2 && HalfBlocks.IsHalf(type) ? HalfBlocks.Height : pad, 1f - pad, QuadUv[k].y))));
                    cols.Add(col);
                }
                tris.Add(start); tris.Add(start + 1); tris.Add(start + 2);
                tris.Add(start); tris.Add(start + 2); tris.Add(start + 3);
            }
            var m = new Mesh { name = "Drop " + type };
            m.SetVertices(verts); m.SetUVs(0, uvs); m.SetColors(cols); m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }

        /// <summary>
        /// A flat sprite lying on the ground, built only from the icon's solid pixels: one quad per
        /// horizontal run of pixels, so no see-through shader is needed and it stays a few dozen quads.
        /// </summary>
        Mesh SpriteMesh(ushort id, int light)
        {
            if (iconPx == null) { iconPx = ItemIcons.Atlas.GetPixels32(); iconW = ItemIcons.Atlas.width; }
            ItemIcons.TryGet(id, out Rect tc);
            int cx = Mathf.RoundToInt(tc.x * iconW), cy = Mathf.RoundToInt(tc.y * ItemIcons.Atlas.height);
            const int n = ItemIcons.Cell;
            float px = SpriteSize / n;
            var col = Lit(1f, light);

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var cols = new List<Color32>();
            var tris = new List<int>();
            for (int y = 0; y < n; y++)
            {
                int x = 0;
                while (x < n)
                {
                    while (x < n && iconPx[(cy + y) * iconW + cx + x].a < 128) x++;
                    if (x >= n) break;
                    int x0 = x;
                    while (x < n && iconPx[(cy + y) * iconW + cx + x].a >= 128) x++;
                    // Pixels x0..x-1 of row y. Sprite x -> world x, sprite y -> world z, lying at height 0.
                    float wx0 = x0 * px - SpriteSize / 2f, wx1 = x * px - SpriteSize / 2f;
                    float wz0 = y * px - SpriteSize / 2f, wz1 = (y + 1) * px - SpriteSize / 2f;
                    // Sample the middle of each pixel row so point filtering never picks the neighbour.
                    float u0 = (cx + x0 + 0.02f) / iconW, u1 = (cx + x - 0.02f) / iconW;
                    float vMid = (cy + y + 0.5f) / ItemIcons.Atlas.height;
                    int start = verts.Count;
                    verts.Add(new Vector3(wx0, 0f, wz0)); verts.Add(new Vector3(wx0, 0f, wz1));
                    verts.Add(new Vector3(wx1, 0f, wz1)); verts.Add(new Vector3(wx1, 0f, wz0));
                    uvs.Add(new Vector2(u0, vMid)); uvs.Add(new Vector2(u0, vMid));
                    uvs.Add(new Vector2(u1, vMid)); uvs.Add(new Vector2(u1, vMid));
                    for (int k = 0; k < 4; k++) cols.Add(col);
                    tris.Add(start); tris.Add(start + 1); tris.Add(start + 2);
                    tris.Add(start); tris.Add(start + 2); tris.Add(start + 3);
                }
            }
            var m = new Mesh { name = "Drop " + ItemInfo.Name(id) };
            m.SetVertices(verts); m.SetUVs(0, uvs); m.SetColors(cols); m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
