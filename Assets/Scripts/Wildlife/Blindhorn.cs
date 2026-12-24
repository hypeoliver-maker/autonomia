using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    public enum BlindMood : byte { Roam, Follow, Windup, Charge, Stunned, Listen }

    /// <summary>
    /// The blindhorn (24 Dec 2026): the special enemy of the tier 1 caves, and of no other place. A heavy, pale beast with stone plates, a horn, two big
    /// ears and no eyes: it hunts by what it hears. Sprinting, walking, digging and things that fall on the floor are loud; sneaking is
    /// nearly silent, and somebody who stands still is not there at all. What it hears it charges, in a straight line. On its plates your
    /// blows hardly count. But let it run into a wall and its horn is stuck: the plates stand open and every hit counts double.
    /// Throw something and it charges that instead; goblins and spiders in its way are run over too.
    /// The host runs it; joined games show copies. Where they live: Blindhorns below.
    /// </summary>
    public sealed class Blindhorn : MonoBehaviour
    {
        public static readonly List<Blindhorn> All = new List<Blindhorn>();

        // ---- the numbers ------------------------------------------------------------------------------------------------
        public const int FullHealth = 80;                                  // half-hearts
        public const float Plated = 0.2f, Open = 2f;                       // what your blows count for on the plates, and while it is stuck
        public const float SneakHeard = 2.2f, WalkHeard = 10f, SprintHeard = 18f, ItemHeard = 14f;   // blocks
        public const float Quiet = 0.5f, SneakPace = 2.6f, WalkPace = 5.2f;                          // blocks a second: slower than this is ...
        public const float Windup = 1f, AimUntil = 0.7f;                   // it scrapes the floor this long; until AimUntil it still turns to new sounds
        public const float ChargeSpeed = 11f, ChargeLong = 17f, Past = 4f; // it runs on this far past the place it heard
        public const float StunTime = 3.6f, ShortStun = 1.2f;              // stuck in a wall; after a run of less than two blocks only a moment
        public const float ListenTime = 1.6f;
        public const int Damage = 14; public const float Push = 11f;
        public const float RoamPace = 1f, FollowPace = 2.5f;
        const float HalfWidth = 0.55f, Tall = 1.4f, Eps = 0.001f;

        public int Health { get; private set; } = FullHealth;
        public int NetId;
        public BlindMood Mood { get; private set; }
        /// <summary>Seconds in this mood.</summary>
        public float Since { get; private set; }
        public Vector3 Home;
        public Vector3 Target { get; private set; }
        public System.Action Died;
        public bool Remote => path != null;
        public bool Soft => Mood == BlindMood.Stunned;
        /// <summary>Seconds until it is on you, or -1 (the fighting bot of the tests).</summary>
        public float ContactIn(Vector3 you) => Mood == BlindMood.Windup ? Windup - Since + Flat(you - transform.position) / ChargeSpeed : Mood == BlindMood.Charge ? Flat(you - transform.position) / ChargeSpeed : -1f;

        Interp path;
        Vector3 velocity, way, last;
        float ran, goal, stun, rest, hearing, burn, stride, flash, open, lower, clock, wasYaw;
        bool grounded, soundBefore;
        readonly HashSet<Object> struck = new HashSet<Object>();
        readonly HashSet<PlayerState> friends = new HashSet<PlayerState>();
        bool struckMe;
        struct Trail { public Vector3 At; public float Pace; }
        readonly Dictionary<object, Trail> trails = new Dictionary<object, Trail>();
        static readonly object Me = new object();

        static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        // ---- making one ---------------------------------------------------------------------------------------------------

        public static Blindhorn Spawn(Vector3 feet)
        {
            var b = new GameObject("Blindhorn").AddComponent<Blindhorn>();
            b.transform.SetPositionAndRotation(feet, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            b.Home = b.last = feet;
            b.way = b.transform.forward;
            b.Build();
            b.clock = Random.value * 9f;
            return b;
        }

        public static Blindhorn SpawnRemote(int id, Vector3 at, float yaw)
        {
            var b = Spawn(at);
            b.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            b.path = new Interp();
            b.NetId = id;
            return b;
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        // ---- hearing --------------------------------------------------------------------------------------------------------

        /// <summary>Something made a sound here that carries this far (host).</summary>
        public static void Noise(Vector3 at, float carries)
        {
            for (int i = 0; i < All.Count; i++) if (!All[i].Remote) All[i].Hear(at, carries);
        }

        void Hear(Vector3 at, float carries)
        {
            float far = (at - transform.position).magnitude;
            if (far > carries || Mood == BlindMood.Charge || Mood == BlindMood.Stunned) return;
            if (Mood == BlindMood.Windup) { if (Since < AimUntil) Target = at; return; }
            if (Mood == BlindMood.Listen && Since < .35f) return;   // its own hooves were still ringing
            Target = at;
            var world = VoxelWorld.Instance;
            bool straight = world != null && Mathf.Abs(at.y - transform.position.y) < 4f && GolemSpot.Sees(world, transform.position + Vector3.up * .9f, at + Vector3.up * .5f);
            if (straight) Turn(BlindMood.Windup);
            else if (Mood != BlindMood.Follow) Turn(BlindMood.Follow);
            else Since = 0f;
        }

        void Turn(BlindMood mood)
        {
            Mood = mood; Since = 0f;
            if (mood == BlindMood.Windup) BlindSound.Snort(Mouth);
            if (mood != BlindMood.Charge) return;
            way = Target - transform.position; way.y = 0f;
            goal = Mathf.Min(ChargeLong, way.magnitude + Past);
            way = way.sqrMagnitude < .01f ? transform.forward : way.normalized;
            ran = 0f; struck.Clear(); friends.Clear(); struckMe = false;
        }

        // How loud every player is: by how fast they go. Joined friends arrive in steps, so over a third of a second.
        void Players(float dt)
        {
            hearing += dt;
            if (hearing < .15f) return;
            float share = Mathf.Clamp01(hearing / .3f);
            foreach (var who in WorldPlayers.All())
            {
                object key = who.Remote ?? Me;
                bool known = trails.TryGetValue(key, out var t);
                float pace = known ? (who.Feet - t.At).magnitude / hearing : 0f;
                if (pace > 40f) pace = 0f;   // a teleport
                t.Pace = Mathf.Lerp(t.Pace, pace, share); t.At = who.Feet;
                trails[key] = t;
                if (who.Ignored || t.Pace < Quiet) continue;
                float loud = t.Pace < SneakPace ? SneakHeard : t.Pace < WalkPace ? WalkHeard : SprintHeard;
                Hear(who.Feet, loud);
            }
            hearing = 0f;
        }

        // ---- every frame ----------------------------------------------------------------------------------------------------

        Vector3 Mouth => transform.position + transform.forward * 1.1f + Vector3.up * .8f;

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, .1f);
            var world = VoxelWorld.Instance;
            if (dt <= 0f || world == null) return;
            Since += dt;
            if (Remote)
            {
                if (path.Empty) return;
                path.Sample(NetClient.RenderTime, out var at, out float yaw);
                transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            }
            else
            {
                if (!world.IsLoaded(Mathf.FloorToInt(transform.position.x) / Chunk.S, Mathf.FloorToInt(transform.position.z) / Chunk.S)) return;
                Players(dt);
                Think(world, dt);
                if (this == null || Health <= 0) return;
            }
            Pose(dt);
        }

        void Think(VoxelWorld world, float dt)
        {
            Vector3 go = Vector3.zero; float pace = 0f;
            switch (Mood)
            {
                case BlindMood.Roam:
                    // A few steps, then it stands and turns its ears.
                    rest -= dt;
                    if (rest < -3.5f || rest < 0f && Blocked(world, way))
                    {
                        rest = Random.Range(1.5f, 4f);
                        var home = Home - transform.position; home.y = 0f;
                        way = home.magnitude > 9f ? home.normalized : Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
                        for (int i = 0; i < 8 && Blocked(world, way); i++) way = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
                    }
                    if (rest < 0f && !Blocked(world, way)) { go = way; pace = RoamPace; }
                    break;
                case BlindMood.Follow:
                    // It heard something round a corner: closer, slowly.
                    go = Target - transform.position; go.y = 0f;
                    if (go.magnitude < 1.5f || Since > 5f) { Turn(BlindMood.Listen); go = Vector3.zero; break; }
                    go = go.normalized; pace = FollowPace;
                    if (Blocked(world, go))
                    {
                        Vector3 left = Quaternion.Euler(0f, -60f, 0f) * go, right = Quaternion.Euler(0f, 60f, 0f) * go;
                        if (!Blocked(world, left)) go = left; else if (!Blocked(world, right)) go = right; else pace = 0f;
                    }
                    break;
                case BlindMood.Windup:
                    go = Target - transform.position; go.y = 0f; go = go.sqrMagnitude < .01f ? transform.forward : go.normalized;
                    if (Since >= Windup) Turn(BlindMood.Charge);
                    break;
                case BlindMood.Charge:
                    go = way; pace = ChargeSpeed * Mathf.Clamp01(.35f + Since * 2.6f);
                    break;
                case BlindMood.Stunned:
                    if (Since >= stun) Turn(BlindMood.Listen);
                    break;
                case BlindMood.Listen:
                    if (Since >= ListenTime) { Turn(BlindMood.Roam); rest = 1f; }
                    break;
            }
            if (go != Vector3.zero)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(go), (Mood == BlindMood.Charge ? 900f : Mood == BlindMood.Windup ? 420f : 150f) * dt);

            bool running = Mood == BlindMood.Charge;
            var want = go * pace;
            velocity.x = Mathf.MoveTowards(velocity.x, want.x, (running ? 90f : 30f) * dt);
            velocity.z = Mathf.MoveTowards(velocity.z, want.z, (running ? 90f : 30f) * dt);
            velocity.y = Mathf.Max(velocity.y - 24f * dt, -30f);
            var from = transform.position;
            var asked = velocity * dt;
            Move(world, asked);
            var went = transform.position - from; went.y = 0f; asked.y = 0f;
            if (running)
            {
                ran += went.magnitude;
                RunOver(from);
                if (Since > .12f && Vector3.Dot(went, way) < asked.magnitude * .35f) Crash();
                else if (ran >= goal || Since > 3f) Turn(BlindMood.Listen);
            }
            // Lava does to it what it does to you: another way to be rid of one.
            var feet = Vector3Int.FloorToInt(transform.position + Vector3.up * .2f);
            burn -= dt;
            if (burn <= 0f && world.TryGetBlock(feet.x, feet.y, feet.z, out var wet) && wet == BlockType.Lava) { burn = .5f; Lose(12); }
        }

        void Crash()
        {
            stun = ran < 2f ? ShortStun : StunTime;
            velocity = Vector3.zero;
            Turn(BlindMood.Stunned);
            BlindSound.Boom(Mouth);
            HitSplat.Show(Mouth, Dust, true);
        }
        static readonly Color Dust = new Color(.62f, .60f, .58f);

        // Whoever is in its way, each once a run.
        void RunOver(Vector3 from)
        {
            Vector3 a = from, b = transform.position + way * .9f;
            bool Hit(Vector3 at, float wide, float tall)
            {
                if (at.y > transform.position.y + 1.5f || at.y + tall < transform.position.y) return false;
                Vector3 ab = b - a, ap = at - a; ab.y = ap.y = 0f;
                float t = Mathf.Clamp01(Vector3.Dot(ap, ab) / Mathf.Max(.0001f, ab.sqrMagnitude));
                return (ap - ab * t).magnitude < .6f + wide;
            }
            foreach (var who in WorldPlayers.All())
            {
                if (who.Ignored || (who.Remote == null ? struckMe : friends.Contains(who.Remote)) || !Hit(who.Feet, .35f, 1.7f)) continue;
                if (who.Remote == null) struckMe = true; else friends.Add(who.Remote);
                WorldPlayers.Hit(who, Damage, who.Feet - way * 2f, Push, 0f, Windup + Since);
            }
            for (int i = Goblin.All.Count - 1; i >= 0; i--)
            {
                var g = Goblin.All[i];
                if (g == null || g.Health <= 0 || struck.Contains(g) || !Hit(g.transform.position, .35f, g.BodyHeight)) continue;
                struck.Add(g); g.Hurt(Damage, way * 9f + Vector3.up * 5f);
            }
            for (int i = WildAnimal.All.Count - 1; i >= 0; i--)
            {
                var w = WildAnimal.All[i];
                if (w == null || w.Health <= 0 || w.Fish != null || struck.Contains(w) || !Hit(w.transform.position, .4f, .8f)) continue;
                struck.Add(w); w.Hurt(Damage);
            }
        }

        // ---- moving in the block grid (as Goblin does) ------------------------------------------------------------------------

        void Move(VoxelWorld world, Vector3 delta)
        {
            bool floor = grounded; grounded = false;
            int steps = Mathf.Max(1, Mathf.CeilToInt(Mathf.Max(Mathf.Abs(delta.x), Mathf.Abs(delta.y), Mathf.Abs(delta.z)) / .4f));
            var sub = delta / steps;
            for (int i = 0; i < steps; i++) { Side(world, 0, sub.x, floor); Side(world, 2, sub.z, floor); Fall(world, sub.y); }
        }

        void Side(VoxelWorld world, int axis, float d, bool floor)
        {
            if (d == 0f) return;
            var p = transform.position; p[axis] += d;
            if (Collides(world, p))
            {
                if (!floor) return;
                // Up a half block or a whole one, not more: that is a wall.
                var up = p; up.y = Mathf.Floor((p.y + 2f * Eps) * 2f) / 2f + HalfBlocks.Height + Eps;
                if (Collides(world, up)) { up.y += HalfBlocks.Height; if (Collides(world, up) || up.y - p.y > 1.05f) return; }
                lift -= up.y - p.y;
                p = up;
            }
            transform.position = p;
        }
        float lift;   // the body drawn lower than it is for a moment: a step, not a jump

        void Fall(VoxelWorld world, float d)
        {
            var p = transform.position; p.y += d;
            if (Collides(world, p))
            {
                if (d > 0f) return;
                p.y = Mathf.Floor(p.y * 2f) / 2f + HalfBlocks.Height + Eps;
                if (Collides(world, p)) p.y = Mathf.Floor(p.y) + 1f + Eps;
                if (Collides(world, p)) return;
                grounded = true; velocity.y = 0f;
            }
            transform.position = p;
        }

        static bool Collides(VoxelWorld world, Vector3 p)
        {
            int y1 = Mathf.FloorToInt(p.y + Tall), z1 = Mathf.FloorToInt(p.z + HalfWidth), x1 = Mathf.FloorToInt(p.x + HalfWidth);
            for (int y = Mathf.FloorToInt(p.y); y <= y1; y++)
                for (int z = Mathf.FloorToInt(p.z - HalfWidth); z <= z1; z++)
                    for (int x = Mathf.FloorToInt(p.x - HalfWidth); x <= x1; x++)
                        if (HalfBlocks.Blocks(world.GetBlock(x, y, z), y, p.y)) return true;
            return false;
        }

        // At peace it does not walk into walls, off ledges or into liquids.
        bool Blocked(VoxelWorld world, Vector3 to)
        {
            var at = transform.position + to * 1.2f;
            if (Collides(world, at) && Collides(world, at + Vector3.up * 1.02f)) return true;
            int x = Mathf.FloorToInt(at.x), z = Mathf.FloorToInt(at.z), y = Mathf.FloorToInt(at.y + .1f);
            for (int k = 1; k >= -2; k--)
            {
                var b = world.GetBlock(x, y + k, z);
                if (BlockInfo.IsLiquid(b) || b == BlockType.Fire) return true;
                if (BlockInfo.IsSolid(b)) return false;
            }
            return true;
        }

        // ---- being hit --------------------------------------------------------------------------------------------------------

        /// <summary>How far along this ray it is, or -1.</summary>
        public float RayHit(Vector3 origin, Vector3 dir)
        {
            var back = Quaternion.Inverse(transform.rotation);
            return Combat.RayBox(back * (origin - transform.position), back * dir, new Vector3(-.68f, 0f, -1.05f), new Vector3(.68f, 1.5f, 1.45f));
        }

        /// <summary>A blow from somebody who stands here. On the plates it hardly counts, and now it knows where you are.</summary>
        public void Hurt(int amount, Vector3 from)
        {
            if (Health <= 0 || Remote) return;
            Lose(Soft ? Mathf.RoundToInt(amount * Open) : Mathf.Max(1, Mathf.RoundToInt(amount * Plated)));
            if (Health > 0) Hear(from, 99f);
        }

        void Lose(int amount)
        {
            Health -= amount;
            NetServer.Instance?.MobEvent(Health > 0 ? MobEv.Hurt : MobEv.Died, NetId, transform.position, Vector3.zero);
            if (Health > 0) { Ouch(); return; }
            Gone();
            // What it scraped off the walls all its life was stuck between the plates.
            var at = transform.position + Vector3.up * .7f;
            DroppedItems.Spawn(ItemStack.Of(ItemId.RawMeat, Random.Range(3, 5)), at);
            DroppedItems.Spawn(ItemStack.Of(ItemId.IronOreChunk, Random.Range(4, 8)), at);
            DroppedItems.Spawn(ItemStack.Of(Random.value < .5f ? ItemId.CopperOreChunk : ItemId.TinOreChunk, Random.Range(3, 7)), at);
            DroppedItems.Spawn(ItemStack.Of(ItemId.Ruby, Random.Range(1, 3)), at);
            Died?.Invoke();
            Destroy(gameObject);
        }

        /// <summary>It was hit (every game shows this for itself): grey sparks off the plates, or red bits from the soft side.</summary>
        public void Ouch()
        {
            flash = 1f;
            if (Soft) BlindSound.Squeal(Mouth); else BlindSound.Clang(Mouth);
            HitSplat.Show(transform.position + Vector3.up * .9f, Soft ? HitSplat.Red : Dust, false);
        }
        public void Gone() { BlindSound.Squeal(Mouth, .7f); HitSplat.Show(transform.position + Vector3.up * .8f, HitSplat.Red, true); }

        public void ApplyRemote(double time, Vector3 at, float yaw, byte mood, byte health)
        {
            path.Add(time, at, yaw);
            Health = health;
            var now = (BlindMood)Mathf.Min(mood, (int)BlindMood.Listen);
            if (now == Mood) return;
            Mood = now; Since = 0f;
            if (now == BlindMood.Windup) BlindSound.Snort(Mouth);
            if (now == BlindMood.Stunned) { BlindSound.Boom(Mouth); HitSplat.Show(Mouth, Dust, true); }
        }

        // ---- the look -----------------------------------------------------------------------------------------------------------

        static Mesh bodyMesh, plateMesh, headMesh, earMesh, legMesh;
        static Material skin;
        Transform body, head;
        readonly Transform[] plates = new Transform[4];
        readonly Transform[] ears = new Transform[2], legs = new Transform[4];

        void Build()
        {
            if (skin == null) skin = BoxMesh.WhiteMaterial();
            if (bodyMesh == null) Meshes();
            body = new GameObject("Body").transform; body.SetParent(transform, false);
            Part(body, bodyMesh, Vector3.zero);
            for (int i = 0; i < 4; i++) { plates[i] = Part(body, plateMesh, PlateAt(i)); plates[i].localScale = new Vector3(1f - i * .06f, 1f, 1f); }
            head = Part(body, headMesh, new Vector3(0f, .82f, .78f));
            for (int i = 0; i < 2; i++) ears[i] = Part(head, earMesh, new Vector3(i == 0 ? -.3f : .3f, .26f, .1f));
            for (int i = 0; i < 4; i++) legs[i] = Part(transform, legMesh, new Vector3(i % 2 == 0 ? -.42f : .42f, .46f, i < 2 ? .5f : -.62f));
            Pose(0f);
        }

        static Vector3 PlateAt(int i) => new Vector3(0f, 1.17f - i * .045f, .66f - i * .37f);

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
            Color pale = C(0xD8C0AE), pale2 = C(0xC2A594), raw = C(0xE0596B), raw2 = C(0xB8323F), stone = C(0x7B756C), dark = C(0x57524C), edge = C(0xA8A196), bone = C(0xF0E6CF), tip = C(0xB99F72), ear = C(0xE79A98), black = C(0x3A2A28);
            // The body: heavy shoulders, a smaller behind, pale skin, and a raw red back that you only see when the plates stand open.
            var m = new PixelMesh(41);
            m.Box(0f, .76f, .28f, 1.06f, .72f, .74f, pale);
            m.Box(0f, .70f, -.42f, .94f, .62f, .82f, pale);
            m.Box(0f, .66f, -.90f, .74f, .48f, .22f, pale2);
            m.Box(0f, .84f, -1.06f, .1f, .1f, .2f, pale2);                      // a stump of a tail
            m.Box(0f, .78f, .72f, .62f, .5f, .3f, pale2);                      // the neck
            m.Box(0f, 1.13f, .2f, .78f, .06f, .8f, raw); m.Box(0f, 1.03f, -.45f, .72f, .06f, .72f, raw);
            for (int i = 0; i < 6; i++) m.Box(0f, i < 3 ? 1.165f : 1.065f, .48f - i * .23f, .56f, .03f, .07f, raw2);   // ribs
            foreach (int s in new[] { -1, 1 })
            {
                m.Box(s * .555f, .86f, .3f, .09f, .46f, .6f, stone); m.Box(s * .61f, .9f, .32f, .06f, .3f, .42f, edge);
                m.Box(s * .495f, .8f, -.4f, .09f, .38f, .56f, dark); m.Box(s * .545f, .83f, -.38f, .05f, .22f, .38f, stone);
            }
            bodyMesh = m.ToMesh("Blindhorn body");
            // One plate of its back; four of them lie one behind the other like roof tiles. The root is its front edge.
            m = new PixelMesh(42);
            m.Box(0f, .05f, -.21f, 1.1f, .12f, .46f, stone);
            m.Box(0f, .11f, -.24f, .86f, .06f, .34f, dark);
            m.Box(0f, .06f, -.43f, 1.02f, .09f, .07f, edge);
            m.Box(0f, .17f, -.24f, .2f, .12f, .22f, edge); m.Box(0f, .25f, -.27f, .1f, .08f, .12f, bone);
            foreach (int s in new[] { -1, 1 }) m.Box(s * .53f, -.03f, -.21f, .08f, .12f, .4f, dark);
            plateMesh = m.ToMesh("Blindhorn plate");
            // The head: a thick shield of a forehead, a horn, a wet nose. Where its eyes should be there is only skin.
            m = new PixelMesh(43);
            m.Box(0f, -.03f, .24f, .64f, .52f, .56f, pale);
            m.Box(0f, .21f, .3f, .8f, .2f, .62f, stone); m.Box(0f, .33f, .26f, .56f, .08f, .4f, edge);
            m.Box(0f, .1f, .59f, .66f, .28f, .1f, stone); m.Box(0f, .12f, .65f, .42f, .2f, .05f, dark);
            m.Box(0f, -.17f, .60f, .46f, .24f, .22f, pale2);
            m.Box(0f, -.09f, .72f, .36f, .12f, .06f, ear);                     // the nose
            foreach (int s in new[] { -1, 1 })
            {
                m.Flat(s * .15f, -.115f, .752f, .05f, .035f, .01f, black);      // small nostrils far apart, low on the nose
                m.Box(s * .325f, .02f, .36f, .03f, .12f, .16f, pale2); m.Flat(s * .342f, .02f, .36f, .01f, .02f, .13f, black);   // an eyelid that has grown shut
            }
            m.Flat(0f, -.25f, .715f, .30f, .02f, .01f, black);
            m.Turn(0f, .2f, .6f, -34f, 0f, 0f);
            m.Box(0f, 0f, .1f, .28f, .28f, .26f, bone); m.Box(0f, .03f, .3f, .2f, .2f, .22f, bone); m.Box(0f, .07f, .47f, .13f, .13f, .18f, tip); m.Box(0f, .1f, .59f, .07f, .07f, .12f, tip);
            headMesh = m.ToMesh("Blindhorn head");
            // Ears like dishes.
            m = new PixelMesh(44);
            m.Box(0f, .06f, 0f, .16f, .14f, .1f, pale2);
            m.Box(0f, .3f, 0f, .36f, .4f, .08f, pale); m.Box(0f, .53f, 0f, .22f, .1f, .07f, pale);
            m.Box(0f, .3f, .035f, .24f, .32f, .04f, ear);
            earMesh = m.ToMesh("Blindhorn ear");
            m = new PixelMesh(45);
            m.Box(0f, -.14f, 0f, .32f, .4f, .36f, pale2); m.Box(0f, -.36f, .03f, .28f, .14f, .32f, pale); m.Box(0f, -.42f, .06f, .34f, .09f, .38f, dark);
            foreach (int k in new[] { -1, 0, 1 }) m.Flat(k * .11f, -.425f, .26f, .08f, .07f, .05f, bone);   // claws
            legMesh = m.ToMesh("Blindhorn leg");
        }

        void Pose(float dt)
        {
            clock += dt;
            var moved = transform.position - last; last = transform.position; moved.y = 0f;
            if (moved.magnitude < 2f) stride += moved.magnitude;
            float pace = dt > 0f ? moved.magnitude / dt : 0f;
            bool charging = Mood == BlindMood.Charge, stuck = Mood == BlindMood.Stunned, scrape = Mood == BlindMood.Windup;
            open = Mathf.MoveTowards(open, stuck ? 1f : 0f, dt * (stuck ? 7f : 3f));
            lower = Mathf.MoveTowards(lower, scrape || charging || stuck ? 1f : 0f, dt * 4f);
            flash = Mathf.MoveTowards(flash, 0f, dt * 5f);
            lift = Mathf.MoveTowards(lift, 0f, dt * 6f);

            float beat = stride * (charging ? 1.5f : 3f), swing = Mathf.Clamp01(pace / 1.2f) * (charging ? 48f : 26f);
            for (int i = 0; i < 4; i++)
            {
                float a = Mathf.Sin(beat + (i == 0 || i == 3 ? 0f : Mathf.PI)) * swing;
                if (scrape && i == 1) a = -35f + Mathf.Repeat(Since * 2.6f, 1f) * 75f;   // one foot scrapes the floor
                legs[i].localRotation = Quaternion.Euler(a, 0f, 0f);
            }
            // The sound of its feet follows the steps it takes.
            bool step = Mathf.Sin(beat) > 0f;
            if (step != soundBefore && pace > .4f) BlindSound.Step(transform.position, charging ? 1f : .35f);
            soundBefore = step;

            float shake = stuck ? Mathf.Sin(clock * 17f) * 3f * open : scrape ? Mathf.Sin(clock * 30f) * 1.2f : 0f;
            body.localPosition = new Vector3(0f, Mathf.Abs(Mathf.Sin(beat)) * (charging ? .09f : .03f) + Mathf.Sin(clock * 1.6f) * .012f + lift, scrape ? -.12f * lower : 0f);
            body.localRotation = Quaternion.Euler(charging ? Mathf.Sin(beat) * 5f : stuck ? 5f : 0f, shake, 0f);
            head.localRotation = Quaternion.Euler(30f * lower + flash * 10f, Mood == BlindMood.Roam || Mood == BlindMood.Listen ? Mathf.Sin(clock * .9f) * 16f : 0f, 0f);
            // Stuck: they stand up one after the other, the last one highest, and shiver.
            for (int i = 0; i < 4; i++) plates[i].localRotation = Quaternion.Euler((38f + i * 9f) * Mathf.Clamp01(open * 1.6f - i * .2f) - flash * 5f + (stuck ? Mathf.Sin(clock * 23f + i) * 2f : 0f), 0f, 0f);
            // Its ears never stop looking for you; before a charge they point straight at the sound.
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -1f : 1f, turn = lower > .5f ? 0f : Mathf.Sin(clock * (1.3f + i * .47f) + i * 2f) * 48f;
                ears[i].localRotation = Quaternion.Euler(stuck ? 60f : charging ? -55f : 0f, turn, -s * (Mood == BlindMood.Listen ? 12f : 24f));
            }
        }
    }

    /// <summary>
    /// Where the blindhorns live. The world is cut into squares of 60 blocks; about one in six has one, always the same ones, if there is a cave in
    /// its soft stone (tier 1) with room to run in. It is there when somebody comes near. One that was killed stays away for half an hour.
    /// </summary>
    public sealed class Blindhorns : MonoBehaviour
    {
        public const int Size = 60;                       // three chunks
        public const float Chance = 0.16f, Near = 48f, Far = 84f, Unseen = 20f, Back = 1800f;
        public const int Room = 8;                        // blocks it can run in some direction

        WorldInfo active;
        float next;
        readonly Dictionary<Vector2Int, Vector3Int?> known = new Dictionary<Vector2Int, Vector3Int?>();
        readonly Dictionary<Vector2Int, float> killed = new Dictionary<Vector2Int, float>();
        readonly Dictionary<Vector2Int, Blindhorn> living = new Dictionary<Vector2Int, Blindhorn>();

        void Clear()
        {
            foreach (var b in Blindhorn.All.ToArray()) if (b != null && !b.Remote) Destroy(b.gameObject);
            known.Clear(); killed.Clear(); living.Clear();
        }

        void Update()
        {
            var gm = GameManager.Instance;
            var current = gm != null && Net.IsAuthority ? gm.CurrentWorld : null;
            if (active != current) { Clear(); active = current; next = Time.time + 3.3f; }
            if (current == null || Time.deltaTime <= 0f || Time.time < next) return;
            next = Time.time + .8f;
            var world = gm.World;
            var players = WorldPlayers.All();
            if (players.Count == 0) return;
            for (int i = Blindhorn.All.Count - 1; i >= 0; i--)
            {
                var b = Blindhorn.All[i];
                if (!b.Remote && WorldPlayers.Nearest(players, b.transform.position) > Far) Destroy(b.gameObject);
            }
            foreach (var who in players)
            {
                int cx = Mathf.FloorToInt(who.Feet.x / Size), cz = Mathf.FloorToInt(who.Feet.z / Size);
                for (int x = -1; x <= 1; x++) for (int z = -1; z <= 1; z++) if (Settle(world, players, new Vector2Int(cx + x, cz + z))) return;   // one search a turn
            }
        }

        // True if it had to search.
        bool Settle(VoxelWorld world, List<WorldPlayer> players, Vector2Int square)
        {
            if (!Lives(world.Generator.Seed, square) || living.TryGetValue(square, out var there) && there != null) return false;
            if (killed.TryGetValue(square, out float when) && Time.time - when < Back) return false;
            bool searched = false;
            if (!known.TryGetValue(square, out var spot))
            {
                for (int x = 0; x < Size / Chunk.S; x++) for (int z = 0; z < Size / Chunk.S; z++)
                    if (!world.IsStreamed(square.x * Size / Chunk.S + x, square.y * Size / Chunk.S + z)) return false;
                // A few milliseconds a frame, until this square is done.
                if (looking != square) { looking = square; looked = 0; }
                if (!Find(world, square, ref looked, 1.5f, out spot)) { next = 0f; return true; }
                known[square] = spot; looking = new Vector2Int(-1, -1); searched = true;
            }
            if (spot == null) return searched;
            var c = spot.Value; var at = new Vector3(c.x + .5f, c.y + .01f, c.z + .5f);
            float near = WorldPlayers.Nearest(players, at);
            if (near > Near || !Fits(world, c) || Lit(world, c)) return searched;   // built over, or somebody lives here now
            if (near < Unseen) foreach (var p in players) if (near < 8f || GolemSpot.Sees(world, p.Eye, at + Vector3.up)) return searched;
            var b = Blindhorn.Spawn(at);
            b.Died = () => killed[square] = Time.time;
            living[square] = b;
            return searched;
        }

        public static bool Lives(int seed, Vector2Int square)
        {
            if (square.x < 0 || square.y < 0 || (square.x + 1) * Size > WorldSettings.SizeBlocks || (square.y + 1) * Size > WorldSettings.SizeBlocks) return false;
            return Roll(seed, square) % 10000u < Chance * 10000f;
        }

        static uint Roll(int seed, Vector2Int s) => Noise.Mix(Noise.SubSeed(seed, 239) ^ Noise.Mix((uint)s.x * 0x9e3779b1u ^ (uint)s.y * 0x85ebca77u));

        static BlockType At(VoxelWorld w, int x, int y, int z) => w.TryGetBlock(x, y, z, out var b) ? b : BlockType.Stone;
        static bool Natural(BlockType b) => b == BlockType.SoftStone || b == BlockType.SoftStoneHalf || b == BlockType.Dirt || BlockInfo.IsOre(b);

        /// <summary>A cell it can stand in: three by three of cave floor with air two high above it.</summary>
        internal static bool Fits(VoxelWorld w, Vector3Int c)
        {
            for (int x = -1; x <= 1; x++) for (int z = -1; z <= 1; z++)
            {
                if (!Natural(At(w, c.x + x, c.y - 1, c.z + z))) return false;
                for (int y = 0; y < 2; y++) { var b = At(w, c.x + x, c.y + y, c.z + z); if (BlockInfo.IsSolid(b) || BlockInfo.IsLiquid(b)) return false; }
            }
            return true;
        }

        // From the chunk alone: asking the generator how high the ground is takes many milliseconds the first time.
        static bool Roofed(Chunk c, int x, int y, int z)
        {
            for (int up = 2; up <= 24; up++) if (BlockInfo.IsSolid((BlockType)c.Blocks[Chunk.Index(x, y + up, z)])) return true;
            return false;
        }

        static bool Lit(VoxelWorld w, Vector3Int c)
        {
            for (int x = -7; x <= 7; x++) for (int z = -7; z <= 7; z++) for (int y = -2; y <= 5; y++)
            { var b = At(w, c.x + x, c.y + y, c.z + z); if (b == BlockType.Torch || b == BlockType.Lantern) return true; }
            return false;
        }

        // Straight on, a block up or down at a time, with room for it.
        static int Run(VoxelWorld w, Vector3Int c, Vector3Int d)
        {
            int n = 0;
            for (; n < Room; n++)
            {
                c += d;
                bool Clear(int y) => !BlockInfo.IsSolid(At(w, c.x, y, c.z)) && !BlockInfo.IsSolid(At(w, c.x, y + 1, c.z)) && !BlockInfo.IsLiquid(At(w, c.x, y, c.z)) && BlockInfo.IsSolid(At(w, c.x, y - 1, c.z));
                if (Clear(c.y)) continue;
                if (Clear(c.y + 1)) c.y++; else if (Clear(c.y - 1)) c.y--; else break;
            }
            return n;
        }

        /// <summary>The spot of this square: deep enough in a tier 1 cave, with room to charge. Its chunks must be loaded.</summary>
        internal static Vector3Int? Find(VoxelWorld w, Vector2Int square) { int from = 0; Find(w, square, ref from, 9999f, out var spot); return spot; }

        Vector2Int looking = new Vector2Int(-1, -1);
        int looked;

        /// <summary>The same in bits of so many milliseconds: false while it is not done, 'at' is how far it got.</summary>
        internal static bool Find(VoxelWorld w, Vector2Int square, ref int at, float milliseconds, out Vector3Int? spot)
        {
            spot = null;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            int began = at;
            int all = Size * Size, first = (int)(Roll(w.Generator.Seed + 91, square) % (uint)all);
            for (; at < all; at++)
            {
                if ((at & 7) == 0 && at != began && clock.Elapsed.TotalMilliseconds > milliseconds) return false;
                int k = (first + at * 7) % all;
                int x = square.x * Size + k % Size, z = square.y * Size + k / Size;
                var chunk = w.GetChunk(x / Chunk.S, z / Chunk.S);
                int col = x % Chunk.S + z % Chunk.S * Chunk.S, bottom = chunk.SoftBottom[col] + 2, top = chunk.GroundAt(x % Chunk.S, z % Chunk.S) - 9;
                for (int y = bottom; y < top; y++)
                {
                    if (chunk.Blocks[Chunk.Index(x % Chunk.S, y, z % Chunk.S)] != 0 || chunk.Blocks[Chunk.Index(x % Chunk.S, y - 1, z % Chunk.S)] == 0) continue;
                    var c = new Vector3Int(x, y, z);
                    if (!Fits(w, c) || !Roofed(chunk, x % Chunk.S, y, z % Chunk.S)) continue;
                    foreach (var d in GolemSpot.Sides) if (Run(w, c, d) >= Room) { spot = c; return true; }
                }
            }
            return true;
        }
    }

    /// <summary>Its voice and its weight, made in code.</summary>
    static class BlindSound
    {
        const int Rate = 22050;
        static AudioClip snort, boom, clang, squeal, step;
        static readonly System.Random rng = new System.Random(8);
        static float White => (float)rng.NextDouble() * 2f - 1f;

        public static void Snort(Vector3 at) => Play(snort != null ? snort : snort = Make("Snort", .8f, MakeSnort), at, .9f, 1f, 30f);
        public static void Boom(Vector3 at) => Play(boom != null ? boom : boom = Make("Boom", .7f, MakeBoom), at, 1f, 1f, 46f);
        public static void Clang(Vector3 at) => Play(clang != null ? clang : clang = Make("Clang", .35f, MakeClang), at, .6f, 1f, 26f);
        public static void Squeal(Vector3 at, float pitch = 1f) => Play(squeal != null ? squeal : squeal = Make("Squeal", .55f, MakeSqueal), at, .75f, pitch, 34f);
        public static void Step(Vector3 at, float loud) => Play(step != null ? step : step = Make("Hoof", .16f, MakeStep), at, .8f * loud, 1f, 12f + 24f * loud);

        static void Play(AudioClip clip, Vector3 at, float loud, float pitch, float far)
        {
            float volume = GameSettings.Volume(SoundGroup.Creatures);
            if (volume <= 0f) return;
            var go = new GameObject("Blindhorn voice");
            go.transform.position = at;
            var s = go.AddComponent<AudioSource>();
            s.clip = clip; s.volume = volume * loud; s.pitch = pitch * Random.Range(.93f, 1.07f);
            s.spatialBlend = 1f; s.rolloffMode = AudioRolloffMode.Linear; s.minDistance = 2f; s.maxDistance = far; s.dopplerLevel = 0f;
            s.Play();
            Object.Destroy(go, clip.length / s.pitch + .1f);
        }

        delegate float Wave(float t, float k, ref float phase, ref float low);
        static AudioClip Make(string name, float seconds, Wave wave)
        {
            var data = new float[(int)(seconds * Rate)];
            float phase = 0f, low = 0f;
            for (int i = 0; i < data.Length; i++) data[i] = Mathf.Clamp(wave(i / (float)Rate, i / (float)data.Length, ref phase, ref low), -1f, 1f);
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static float Sin(float turns) => Mathf.Sin(2f * Mathf.PI * turns);

        // Two hard breaths through a wide nose, with a growl under them.
        static float MakeSnort(float t, float k, ref float phase, ref float low)
        {
            low += (White - low) * .16f;
            phase += Mathf.Lerp(74f, 52f, k) / Rate;
            float puff = Mathf.Pow(Mathf.Max(0f, Sin(k * 1f + (k > .5f ? -.5f : 0f))), .6f);
            return (low * 2.4f + (Mathf.Repeat(phase, 1f) - .5f) * .7f) * puff * .9f;
        }
        static float MakeBoom(float t, float k, ref float phase, ref float low)
        {
            low += (White - low) * Mathf.Lerp(.3f, .04f, k);
            phase += Mathf.Lerp(95f, 34f, Mathf.Sqrt(k)) / Rate;
            return (Sin(phase) * .9f + low * 1.6f) * Mathf.Pow(1f - k, 2.2f) * Mathf.Min(1f, t * 400f);
        }
        static float MakeClang(float t, float k, ref float phase, ref float low) =>
            (Sin(t * 1130f) * .35f + Sin(t * 1742f) * .28f + Sin(t * 2616f) * .2f + White * .25f * Mathf.Max(0f, 1f - k * 9f)) * Mathf.Pow(1f - k, 3f);
        static float MakeSqueal(float t, float k, ref float phase, ref float low)
        {
            phase += (Mathf.Lerp(310f, 190f, k) + Sin(t * 13f) * 26f) / Rate;
            low += (White - low) * .3f;
            return ((Mathf.Repeat(phase, 1f) - .5f) * .8f + Sin(phase * 2f) * .3f + low * .25f) * Sin(Mathf.Pow(k, .55f) * .5f) * .9f;
        }
        static float MakeStep(float t, float k, ref float phase, ref float low)
        {
            low += (White - low) * .12f;
            phase += Mathf.Lerp(88f, 44f, k) / Rate;
            return (Sin(phase) * .8f + low * 1.2f) * Mathf.Pow(1f - k, 2f) * Mathf.Min(1f, t * 300f);
        }
    }
}
