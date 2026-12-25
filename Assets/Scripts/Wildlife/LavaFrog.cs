using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The lava frog (Oliver, 23 and 25 Dec 2026): very rare, in the lava lakes of the tier 2 caves. It lies in the lava like a
    /// crocodile, only its face and its big black eyes above it. It sits there for a while and does not always care about you: when
    /// it feels like it, its very long tongue shoots out and pulls you into the lava. After an attack it goes under, and a few
    /// seconds later it comes up somewhere else in the lake, always near enough to a shore that you can get at it.
    /// The host runs it; joined games show copies. Where they live: LavaFrogs below.
    /// </summary>
    public sealed class LavaFrog : MonoBehaviour
    {
        public static readonly List<LavaFrog> All = new List<LavaFrog>();

        // ---- the numbers ------------------------------------------------------------------------------------------------
        public const int FullHealth = 48;                 // half-hearts: four hits with an iron sword
        public const float Range = 18f, TooClose = 1.7f;  // blocks: how far it reaches for you
        public const float Windup = 0.9f;                 // seconds with its mouth open before the tongue comes
        public const float AimUntil = 0.72f;              // it aims until then; step aside after that and it misses
        public const float TongueSpeed = 34f, TongueBack = 40f, TongueLong = 20f, TongueWide = 0.7f;
        public const int TongueDamage = 3;                // half-hearts; the lava does the rest
        // Its temper. With somebody in reach it thinks about it for a while, and then attacks or lies there some more.
        public const float ThinkMin = 2f, ThinkMax = 7f, AttackChance = 0.5f;
        public const float HitThinkMin = 0.8f, HitThinkMax = 1.4f;   // hit while it lies there: it soon licks, or goes under
        public const float Linger = 0.6f;                 // after the tongue is back, before it goes under
        public const float SinkTime = 0.6f, RiseTime = 0.7f;
        public const float UnderMin = 3f, UnderMax = 6f;  // seconds under the lava
        public const float MoveMin = 5f, Swims = 24f;     // it comes up at least this far off (if the lake has room), at most this far

        public int Health { get; private set; } = FullHealth;
        public int NetId;
        /// <summary>The block of lava it lies in, and the shore next to it.</summary>
        public Vector3Int Cell { get; private set; }
        public Vector3 Shore { get; private set; }
        /// <summary>Seconds since it opened its mouth, or -1 (host).</summary>
        public float Attack { get; private set; } = -1f;
        /// <summary>How far its mouth is open, 0 to 1 (what joined games get, and tests).</summary>
        public float Gape { get; private set; }
        public bool TongueOut => tongue > 0f || tongueGoing;
        /// <summary>Under the lava or on the way there: it does nothing, and soon there is nothing to hit.</summary>
        public bool Under => dived;
        bool dived, angry, licked;
        float sunk, mind, under, linger;
        public System.Action Died;
        public bool Remote => path != null;

        Interp path;
        Transform head, upper, lick, tip;
        Vector3 aim, end;
        float tongue, bob, blink = 3f, flinch, wantGape;
        bool tongueGoing, hit;
        WorldPlayer prey;

        // ---- making one ---------------------------------------------------------------------------------------------------

        public static LavaFrog Spawn(Vector3Int cell, Vector3 shore)
        {
            var f = new GameObject("Lava frog").AddComponent<LavaFrog>();
            f.Cell = cell;
            f.Shore = shore;
            f.transform.position = new Vector3(cell.x + .5f, cell.y + 1f, cell.z + .5f);   // on the surface of the lava
            var to = shore - f.transform.position;
            f.transform.rotation = Quaternion.Euler(0f, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 0f);
            f.Build();
            f.bob = Random.value * 6f;
            f.mind = Random.Range(ThinkMin, ThinkMax);
            return f;
        }

        public static LavaFrog SpawnRemote(int id, Vector3 at, float yaw)
        {
            var f = Spawn(Vector3Int.FloorToInt(at - Vector3.up * .5f), at + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * 2f);
            f.path = new Interp();
            f.NetId = id;
            return f;
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        static Mesh bodyMesh, upperMesh, lidMesh, tongueMesh, tipMesh;
        static Material skin;
        readonly Transform[] lids = new Transform[2];

        void Build()
        {
            if (skin == null) skin = BoxMesh.WhiteMaterial();
            if (bodyMesh == null) Meshes();
            head = new GameObject("Head").transform;
            head.SetParent(transform, false);
            Part(head, bodyMesh, Vector3.zero);
            upper = Part(head, upperMesh, new Vector3(0f, .02f, -.38f));   // turns about the back of the jaw
            for (int i = 0; i < 2; i++) lids[i] = Part(upper, lidMesh, new Vector3(i == 0 ? -.31f : .31f, .47f, .27f));
            lick = Part(transform, tongueMesh, Vector3.zero);
            tip = Part(transform, tipMesh, Vector3.zero);
            Draw(0f);
        }

        static Transform Part(Transform parent, Mesh mesh, Vector3 at)
        {
            var go = new GameObject(mesh.name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = skin;
            return go.transform;
        }

        static void Meshes()
        {
            Color C(int rgb) => new Color((rgb >> 16) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f);
            Color orange = C(0xE2601C), red = C(0xB23214), dark = C(0x7E1F0E), glow = C(0xF79A33), black = C(0x0B0708), mouth = C(0x5A0C14), pink = C(0xE0436A);
            // What lies under the surface: a fat body, folded legs, and the lower jaw.
            var m = new PixelMesh(31);
            m.Box(0f, -.16f, .02f, .98f, .28f, .84f, red);
            m.Box(0f, -.03f, .02f, .90f, .06f, .78f, mouth);
            m.Box(0f, -.35f, -.75f, 1.16f, .5f, .95f, red);
            m.Box(0f, -.12f, -.72f, .8f, .14f, .7f, orange, dark);
            foreach (int s in new[] { -1, 1 }) { m.Box(s * .66f, -.36f, -.95f, .34f, .34f, .62f, orange); m.Box(s * .62f, -.42f, -.2f, .22f, .24f, .46f, dark); }
            bodyMesh = m.ToMesh("Frog body");

            // The face: a broad flat snout, warty, in lava colours. The root is the hinge at the back of the jaw.
            m = new PixelMesh(32);
            m.Box(0f, .13f, .40f, 1.02f, .24f, .84f, orange, red);
            m.Box(0f, .11f, .86f, .78f, .18f, .16f, orange);
            m.Flat(0f, .005f, .40f, .88f, .03f, .76f, mouth);       // the roof of its mouth
            m.Flat(0f, .0f, .84f, .98f, .05f, .06f, glow);          // the pale lip
            foreach (int s in new[] { -1, 1 }) m.Flat(s * .49f, .0f, .42f, .06f, .05f, .84f, glow);
            m.Box(0f, .28f, .18f, .74f, .10f, .5f, red, dark);
            m.Flat(-.13f, .205f, .93f, .06f, .04f, .04f, black); m.Flat(.13f, .205f, .93f, .06f, .04f, .04f, black);   // nostrils
            foreach (var (x, z) in new[] { (-.36f, .66f), (.2f, .62f), (-.08f, .74f), (.42f, .5f), (-.44f, .4f), (.05f, .5f) }) m.Flat(x, .265f, z, .08f, .05f, .08f, glow);
            // Big black eyes on top, looking a little apart. A speck of light in each.
            foreach (int s in new[] { -1, 1 })
            {
                m.Box(s * .31f, .33f, .22f, .36f, .20f, .34f, orange, red);
                m.Flat(s * .32f, .40f, .27f, .32f, .30f, .32f, black);
                m.Flat(s * .27f, .48f, .435f, .07f, .07f, .02f, Color.white);
            }
            upperMesh = m.ToMesh("Frog face");

            m = new PixelMesh(33); m.Box(0f, 0f, 0f, .36f, .26f, .36f, orange); lidMesh = m.ToMesh("Eyelid");
            m = new PixelMesh(34); m.Flat(0f, 0f, .5f, .13f, .10f, 1f, pink); tongueMesh = m.ToMesh("Tongue");
            m = new PixelMesh(35); m.Box(0f, 0f, 0f, .27f, .2f, .27f, pink, C(0xF27C97)); tipMesh = m.ToMesh("Tongue tip");
        }

        // ---- every frame --------------------------------------------------------------------------------------------------

        public Vector3 Mouth => transform.position + transform.forward * .55f + Vector3.up * .3f;

        void Update()
        {
            float dt = Time.deltaTime;
            var world = VoxelWorld.Instance;
            if (dt <= 0f || world == null) return;
            if (Remote)
            {
                if (path.Empty) return;
                path.Sample(NetClient.RenderTime, out var at, out float yaw);
                transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
                Gape = Mathf.MoveTowards(Gape, TongueOut ? 1f : wantGape, dt * 6f);
                sunk = Mathf.MoveTowards(sunk, dived ? 1f : 0f, dt / (dived ? SinkTime : RiseTime));
                Lick(world, dt, false);
            }
            else Think(world, dt);
            Draw(dt);
        }

        void Think(VoxelWorld world, float dt)
        {
            if (dived) { Dive(world, dt); return; }
            sunk = Mathf.MoveTowards(sunk, 0f, dt / RiseTime);
            if (Attack < 0f)
            {
                Gape = Mathf.MoveTowards(Gape, 0f, dt * 4f);
                if (licked)   // one attack, and down it goes
                {
                    linger -= dt;
                    if (linger <= 0f) GoUnder();
                    return;
                }
                if (sunk > 0f) return;   // still coming up
                bool sees = FindPrey(world, out var who);
                if (!sees && !angry) return;
                mind -= dt;
                if (mind > 0f) return;
                if (sees && (angry || Random.value < AttackChance)) Begin(who);
                else if (angry) GoUnder();   // nobody it can reach, and somebody is poking it
                else mind = Random.Range(ThinkMin, ThinkMax);
                return;
            }
            float before = Attack;
            Attack += dt;
            if (Attack < Windup)
            {
                Gape = Mathf.SmoothStep(0f, 1f, Attack / (Windup * .7f));
                if (Attack < AimUntil && Again(ref prey)) aim = Chest(prey);
                var to = aim - transform.position;
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.Euler(0f, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 0f), 220f * dt);
                return;
            }
            if (before < Windup)
            {
                var from = Mouth;
                Shoot(from + (aim - from).normalized * Mathf.Min(TongueLong, (aim - from).magnitude + 1f));
                NetServer.Instance?.MobEvent(NetServer.FrogTongue, NetId, transform.position, end);
            }
            Lick(world, dt, true);
            if (!TongueOut) { Attack = -1f; licked = true; linger = Linger; }
        }

        void Begin(WorldPlayer who)
        {
            prey = who;
            Attack = 0f; hit = false; angry = false; aim = Chest(prey);
            FrogSound.Croak(Mouth);
        }

        /// <summary>Tests: it attacks now, if somebody is in reach.</summary>
        internal bool Provoke()
        {
            if (dived || sunk > 0f || Attack >= 0f || licked || VoxelWorld.Instance == null || !FindPrey(VoxelWorld.Instance, out var who)) return false;
            Begin(who);
            return true;
        }

        void GoUnder()
        {
            dived = true; licked = angry = false;
            under = Random.Range(UnderMin, UnderMax);
            Splash();
        }

        void Splash()
        {
            Spark.Burst(transform.position + Vector3.up * .1f, new Color(1f, .55f, .12f), 18, 2.6f);
            FrogSound.Croak(Mouth, .75f);
        }

        // Down, a wait, over to the new place while nothing of it shows, and up again.
        void Dive(VoxelWorld world, float dt)
        {
            Gape = Mathf.MoveTowards(Gape, 0f, dt * 4f);
            sunk = Mathf.MoveTowards(sunk, 1f, dt / SinkTime);
            if (sunk < 1f) return;
            under -= dt;
            if (under > 0f) return;
            MoveOn(world);
            dived = false;
            mind = Random.Range(ThinkMin, ThinkMax);
            Splash();
        }

        /// <summary>Somewhere else in the same lake: open lava two or three blocks from a shore you can walk on.</summary>
        void MoveOn(VoxelWorld world)
        {
            var near = new List<(Vector3Int cell, Vector3 shore)>();   // well away from here
            var any = new List<(Vector3Int cell, Vector3 shore)>();
            var seen = new HashSet<Vector3Int> { Cell };
            var next = new Queue<Vector3Int>();
            next.Enqueue(Cell);
            while (next.Count > 0 && seen.Count < 900)
            {
                var c = next.Dequeue();
                if (c != Cell && LavaFrogs.Fits(world, c) && LavaFrogs.ShoreOf(world, c, out var shore))
                {
                    float gone = (c - Cell).magnitude;
                    if (gone >= MoveMin) near.Add((c, shore)); else if (gone >= 2f) any.Add((c, shore));
                }
                foreach (var d in LavaFrogs.Sides)
                {
                    var n = c + d;
                    if ((n - Cell).sqrMagnitude > Swims * Swims || !seen.Add(n)) continue;
                    if (LavaFrogs.At(world, n.x, n.y, n.z) == BlockType.Lava && !BlockInfo.IsSolid(LavaFrogs.At(world, n.x, n.y + 1, n.z))) next.Enqueue(n);
                }
            }
            var spots = near.Count > 0 ? near : any;
            if (spots.Count == 0) return;   // a puddle: it can only come up where it was
            // Where it can go on bothering whoever is there, if there is such a place.
            var players = WorldPlayers.All();
            var within = spots.FindAll(s =>
            {
                foreach (var p in players)
                {
                    if (p.Ignored) continue;
                    var d = p.Feet - new Vector3(s.cell.x + .5f, s.cell.y + 1f, s.cell.z + .5f);
                    float up = d.y; d.y = 0f;
                    if (up > -1.5f && up < 4f && d.magnitude > TooClose + 1f && d.magnitude < Range - 2f) return true;
                }
                return false;
            });
            if (within.Count > 0) spots = within;
            var pick = spots[Random.Range(0, spots.Count)];
            Cell = pick.cell; Shore = pick.shore;
            transform.position = new Vector3(Cell.x + .5f, Cell.y + 1f, Cell.z + .5f);
            var to = Shore - transform.position;
            transform.rotation = Quaternion.Euler(0f, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 0f);
        }

        /// <summary>The tongue leaves for this point (joined games: the host said so).</summary>
        public void Shoot(Vector3 to)
        {
            end = to; tongue = 0f; tongueGoing = true;
            FrogSound.Tongue(Mouth);
        }

        void Lick(VoxelWorld world, float dt, bool host)
        {
            if (!TongueOut) return;
            Vector3 from = Mouth, dir = (end - from).normalized;
            float far = (end - from).magnitude, was = tongue;
            if (!tongueGoing) { tongue = Mathf.Max(0f, tongue - TongueBack * dt); return; }
            tongue = Mathf.Min(far, tongue + TongueSpeed * dt);
            for (float d = was; d <= tongue; d += .2f)
            {
                var at = from + dir * d; var c = Vector3Int.FloorToInt(at);
                if (world.TryGetBlock(c.x, c.y, c.z, out var b) && BlockInfo.IsSolid(b)) { tongue = d; tongueGoing = false; return; }   // a wall stops it
                if (!host || hit) continue;
                foreach (var who in WorldPlayers.All())
                {
                    if (who.Ignored) continue;
                    // Against the whole height of the player, from the knees up.
                    var body = who.Feet; body.y = Mathf.Clamp(at.y, who.Feet.y + .3f, who.Feet.y + 1.7f);
                    if ((body - at).sqrMagnitude > TongueWide * TongueWide) continue;
                    hit = true;
                    Pull(who, Attack);
                    tongue = d; tongueGoing = false;
                    return;
                }
            }
            if (tongue >= far - .001f) tongueGoing = false;
        }

        /// <summary>Caught: a little damage, and a pull that ends right in front of its nose, in the lava.</summary>
        void Pull(WorldPlayer who, float age)
        {
            var away = who.Feet - transform.position; away.y = 0f;
            float way = Mathf.Max(0f, away.magnitude - .4f);
            // A push fades by 20 blocks a second every second (PlayerController), so it carries you v x v / 40 blocks.
            WorldPlayers.Hit(who, TongueDamage, who.Feet + away.normalized * 2f, Mathf.Sqrt(40f * way), 0f, age);
        }

        static Vector3 Chest(WorldPlayer who) => who.Feet + Vector3.up * 1f;

        bool FindPrey(VoxelWorld world, out WorldPlayer found)
        {
            found = default;
            float best = Range;
            foreach (var who in WorldPlayers.All())
            {
                if (who.Ignored) continue;
                var d = who.Feet - transform.position;
                if (d.y < -1.5f || d.y > 4f) continue;
                d.y = 0f;
                float far = d.magnitude;
                if (far > best || far < TooClose) continue;
                var feet = Vector3Int.FloorToInt(who.Feet + Vector3.up * .1f);
                if (world.TryGetBlock(feet.x, feet.y, feet.z, out var b) && b == BlockType.Lava) continue;   // already where it wants you
                if (!GolemSpot.Sees(world, Mouth + Vector3.up * .15f, Chest(who))) continue;
                best = far; found = who;
            }
            return best < Range;
        }

        // The same player again, where they are now.
        static bool Again(ref WorldPlayer who)
        {
            foreach (var w in WorldPlayers.All()) if (w.Remote == who.Remote) { if (w.Ignored) return false; who = w; return true; }
            return false;
        }

        // ---- the look -------------------------------------------------------------------------------------------------------

        void Draw(float dt)
        {
            bob += dt;
            flinch = Mathf.MoveTowards(flinch, 0f, dt * 4f);
            blink -= dt;
            if (blink < -.16f) blink = Random.Range(2.5f, 7f);
            // At rest it lies deep: the lip is under the surface. Before the tongue comes the whole face rises out.
            head.localPosition = Vector3.up * (-.13f + Mathf.Sin(bob * 1.1f) * .018f + Gape * .3f - flinch * .14f - Mathf.SmoothStep(0f, 1f, sunk) * 1.2f);
            head.gameObject.SetActive(sunk < .99f);
            head.localRotation = Quaternion.Euler(-10f * Gape, 0f, Mathf.Sin(bob * .7f) * 1.2f);
            upper.localRotation = Quaternion.Euler(-38f * Gape, 0f, 0f);
            bool shut = blink < 0f || flinch > .3f;
            foreach (var l in lids) l.gameObject.SetActive(shut);
            bool shown = TongueOut && tongue > .05f;
            lick.gameObject.SetActive(shown); tip.gameObject.SetActive(shown);
            if (!shown) return;
            Vector3 from = Mouth, dir = (end - from).normalized;
            lick.SetPositionAndRotation(from, Quaternion.LookRotation(dir));
            lick.localScale = new Vector3(1f, 1f, tongue);
            tip.SetPositionAndRotation(from + dir * tongue, Quaternion.LookRotation(dir));
        }

        // ---- being hit ------------------------------------------------------------------------------------------------------

        /// <summary>How far along this ray its face is, or -1.</summary>
        public float RayHit(Vector3 origin, Vector3 dir)
        {
            if (sunk > .5f) return -1f;
            var p = transform.position;
            return Combat.RayBox(origin, dir, p + new Vector3(-.6f, -.3f, -.6f), p + new Vector3(.6f, .7f, .6f));
        }

        public void Hurt(int amount)
        {
            if (Health <= 0 || Remote || sunk > .5f) return;
            Health -= amount;
            NetServer.Instance?.MobEvent(Health > 0 ? MobEv.Hurt : MobEv.Died, NetId, transform.position, Vector3.zero);
            if (Health > 0)
            {
                Ouch();
                if (Attack < 0f && !licked && !dived) { angry = true; mind = Random.Range(HitThinkMin, HitThinkMax); }
                return;
            }
            Gone();
            // What it had swallowed lands on the shore, not in the lava.
            var at = Shore + Vector3.up * .6f;
            DroppedItems.Spawn(ItemStack.Of(ItemId.Coal, Random.Range(2, 5)), at);
            if (Random.value < .4f) DroppedItems.Spawn(ItemStack.Of(ItemId.Ruby), at);
            Died?.Invoke();
            Destroy(gameObject);
        }

        /// <summary>It was hit (every game shows this for itself).</summary>
        public void Ouch() { flinch = 1f; FrogSound.Croak(Mouth, 1.5f); HitSplat.Show(Mouth, HitSplat.Orange, false); }
        public void Gone() { FrogSound.Croak(Mouth, .6f); HitSplat.Show(Mouth, HitSplat.Orange, true); }

        /// <summary>What joined games get in place of how far its mouth is open while it is under.</summary>
        public const byte SunkByte = 255;
        public byte NetState => dived ? SunkByte : (byte)Mathf.RoundToInt(Gape * 250f);

        public void ApplyRemote(double time, Vector3 at, float yaw, byte health, byte gape)
        {
            path.Add(time, at, yaw);
            Health = health;
            bool down = gape == SunkByte;
            if (down != dived) { dived = down; Splash(); }
            if (down) gape = 0;
            if (gape > 20 && wantGape < .05f && !TongueOut) FrogSound.Croak(Mouth);
            wantGape = gape / 250f;
        }
    }

    /// <summary>
    /// Where the lava frogs live. The world is cut into squares of 60 blocks; about one in twelve has a frog, always the same ones, if there is
    /// a lava lake with a shore to walk on. It is there when somebody comes near. One that was killed stays away for half an hour.
    /// </summary>
    public sealed class LavaFrogs : MonoBehaviour
    {
        public const int Size = 60;                        // three chunks
        public const float Chance = 0.08f, Near = 56f, Far = 90f, Unseen = 20f, Back = 1800f;

        WorldInfo active;
        float next;
        readonly Dictionary<Vector2Int, (Vector3Int cell, Vector3 shore)?> known = new Dictionary<Vector2Int, (Vector3Int, Vector3)?>();
        readonly Dictionary<Vector2Int, float> killed = new Dictionary<Vector2Int, float>();
        readonly Dictionary<Vector2Int, LavaFrog> living = new Dictionary<Vector2Int, LavaFrog>();

        void Clear()
        {
            foreach (var f in LavaFrog.All.ToArray()) if (f != null && !f.Remote) Destroy(f.gameObject);
            known.Clear(); killed.Clear(); living.Clear();
        }

        void Update()
        {
            var gm = GameManager.Instance;
            var current = gm != null && Net.IsAuthority ? gm.CurrentWorld : null;
            if (active != current) { Clear(); active = current; next = Time.time + 3f; }
            if (current == null || Time.deltaTime <= 0f || Time.time < next) return;
            next = Time.time + .7f;
            var world = gm.World;
            var players = WorldPlayers.All();
            if (players.Count == 0) return;

            for (int i = LavaFrog.All.Count - 1; i >= 0; i--)
            {
                var f = LavaFrog.All[i];
                if (f.Remote) continue;
                if (WorldPlayers.Nearest(players, f.transform.position) > Far || !Fits(world, f.Cell)) Destroy(f.gameObject);   // nobody there, or its lake is gone
            }
            foreach (var who in players)
            {
                if (Mathf.Abs(who.Feet.y - Caves.LavaLevel) > 45f) continue;
                int cx = Mathf.FloorToInt(who.Feet.x / Size), cz = Mathf.FloorToInt(who.Feet.z / Size);
                for (int x = -1; x <= 1; x++) for (int z = -1; z <= 1; z++) Settle(world, players, who, new Vector2Int(cx + x, cz + z));
            }
        }

        void Settle(VoxelWorld world, List<WorldPlayer> players, WorldPlayer who, Vector2Int square)
        {
            if (!Lives(world.Generator.Seed, square) || living.TryGetValue(square, out var there) && there != null) return;
            if (killed.TryGetValue(square, out float when) && Time.time - when < Back) return;
            if (!known.TryGetValue(square, out var spot))
            {
                for (int x = 0; x < Size / Chunk.S; x++) for (int z = 0; z < Size / Chunk.S; z++)
                    if (!world.IsStreamed(square.x * Size / Chunk.S + x, square.y * Size / Chunk.S + z) || !world.IsLoaded(square.x * Size / Chunk.S + x, square.y * Size / Chunk.S + z)) return;
                known[square] = spot = Find(world, square);
            }
            if (spot == null || !Fits(world, spot.Value.cell)) return;
            var at = new Vector3(spot.Value.cell.x + .5f, spot.Value.cell.y + 1.3f, spot.Value.cell.z + .5f);
            float near = WorldPlayers.Nearest(players, at);
            if (near > Near) return;
            // Never out of nothing before somebody's eyes.
            if (near < Unseen) foreach (var p in players) if (GolemSpot.Sees(world, p.Eye, at)) return;
            var frog = LavaFrog.Spawn(spot.Value.cell, spot.Value.shore);
            frog.Died = () => killed[square] = Time.time;
            living[square] = frog;
        }

        public static bool Lives(int seed, Vector2Int square)
        {
            if (square.x < 0 || square.y < 0 || (square.x + 1) * Size > WorldSettings.SizeBlocks || (square.y + 1) * Size > WorldSettings.SizeBlocks) return false;
            return Roll(seed, square) % 10000u < Chance * 10000f;
        }

        static uint Roll(int seed, Vector2Int s) => Noise.Mix(Noise.SubSeed(seed, 219) ^ Noise.Mix((uint)s.x * 0x9e3779b1u ^ (uint)s.y * 0x85ebca77u));

        internal static BlockType At(VoxelWorld w, int x, int y, int z) => w.TryGetBlock(x, y, z, out var b) ? b : BlockType.Stone;

        /// <summary>Lava with lava all round it and air above: room for a frog.</summary>
        internal static bool Fits(VoxelWorld w, Vector3Int c)
        {
            for (int x = -1; x <= 1; x++) for (int z = -1; z <= 1; z++) if (At(w, c.x + x, c.y, c.z + z) != BlockType.Lava || At(w, c.x + x, c.y + 1, c.z + z) != BlockType.Air) return false;
            return At(w, c.x, c.y + 2, c.z) == BlockType.Air;
        }

        internal static readonly Vector3Int[] Sides = { Vector3Int.right, Vector3Int.left, new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1) };

        /// <summary>A shore you can walk on, two or three blocks from this lava: near enough to reach the frog from.</summary>
        internal static bool ShoreOf(VoxelWorld w, Vector3Int c, out Vector3 shore)
        {
            foreach (var d in Sides)
                for (int far = 2; far <= 3; far++)
                {
                    var s = c + d * far;
                    if (BlockInfo.IsSolid(At(w, s.x, s.y, s.z)) && !BlockInfo.IsSolid(At(w, s.x, s.y + 1, s.z)) && At(w, s.x, s.y + 2, s.z) == BlockType.Air)
                    { shore = new Vector3(s.x + .5f, s.y + 1f, s.z + .5f); return true; }
                }
            shore = default;
            return false;
        }

        /// <summary>The spot of this square: in the lava, two blocks from a shore you can walk on. Its chunks must be loaded.</summary>
        internal static (Vector3Int cell, Vector3 shore)? Find(VoxelWorld w, Vector2Int square)
        {
            const int y = Caves.LavaLevel;
            int all = Size * Size, first = (int)(Roll(w.Generator.Seed + 77, square) % (uint)all);
            for (int i = 0; i < all; i++)
            {
                int k = (first + i * 7) % all;   // 7 and 3600 share nothing: every column once
                var c = new Vector3Int(square.x * Size + k % Size, y, square.y * Size + k / Size);
                if (At(w, c.x, y, c.z) != BlockType.Lava || !Fits(w, c)) continue;
                foreach (var d in new[] { Vector3Int.right, Vector3Int.left, new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1) })
                {
                    bool walk = true;
                    for (int far = 2; far <= 4 && walk; far++)
                    {
                        var s = c + d * far;
                        walk = BlockInfo.IsSolid(At(w, s.x, y, s.z)) && !BlockInfo.IsSolid(At(w, s.x, y + 1, s.z)) && At(w, s.x, y + 2, s.z) == BlockType.Air;
                    }
                    if (walk) return (c, new Vector3(c.x + d.x * 2 + .5f, y + 1f, c.z + d.z * 2 + .5f));
                }
            }
            return null;
        }
    }

    /// <summary>The frog's voice, made in code: a deep bubbling croak, and the wet snap of its tongue.</summary>
    static class FrogSound
    {
        const int Rate = 22050;
        static AudioClip croak, snap;

        public static void Croak(Vector3 at, float pitch = 1f) => Play(croak != null ? croak : croak = MakeCroak(), at, .7f, pitch, 26f);
        public static void Tongue(Vector3 at) => Play(snap != null ? snap : snap = MakeSnap(), at, .7f, 1f, 24f);

        static void Play(AudioClip clip, Vector3 at, float loud, float pitch, float far)
        {
            float volume = GameSettings.Volume(SoundGroup.Creatures);   // the Creatures slider on the settings screen
            if (volume <= 0f) return;
            var go = new GameObject("Frog voice");
            go.transform.position = at;
            var s = go.AddComponent<AudioSource>();
            s.clip = clip; s.volume = volume * loud; s.pitch = pitch * Random.Range(.94f, 1.06f);
            s.spatialBlend = 1f; s.rolloffMode = AudioRolloffMode.Linear; s.minDistance = 2f; s.maxDistance = far; s.dopplerLevel = 0f;
            s.Play();
            Object.Destroy(go, clip.length / s.pitch + .1f);
        }

        static AudioClip Clip(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioClip MakeCroak()
        {
            var data = new float[(int)(.75f * Rate)];
            float phase = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float k = i / (float)data.Length, t = i / (float)Rate;
                phase += Mathf.Lerp(96f, 150f, k * k) / Rate;
                float pulse = Mathf.Pow(.5f + .5f * Mathf.Sin(2f * Mathf.PI * 27f * t), 2.5f);   // the ribbit
                float voice = Mathf.Sin(2f * Mathf.PI * phase) * .5f + Mathf.Sin(6f * Mathf.PI * phase) * .3f + Mathf.Sin(10f * Mathf.PI * phase) * .16f;
                data[i] = voice * (.2f + .8f * pulse) * Mathf.Sin(Mathf.PI * Mathf.Pow(k, .6f)) * .9f;
            }
            return Clip("Frog croak", data);
        }

        static AudioClip MakeSnap()
        {
            var data = new float[(int)(.3f * Rate)];
            var rng = new System.Random(5);
            float phase = 0f, low = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float k = i / (float)data.Length;
                phase += Mathf.Lerp(240f, 980f, Mathf.Sqrt(k)) / Rate;
                low += ((float)rng.NextDouble() * 2f - 1f - low) * .35f;
                data[i] = Mathf.Clamp((Mathf.Sin(2f * Mathf.PI * phase) * .5f + low * .7f) * Mathf.Pow(1f - k, 1.8f) * Mathf.Min(1f, k * 30f), -1f, 1f);
            }
            return Clip("Frog tongue", data);
        }
    }
}
