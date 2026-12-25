using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>Sent to joined games as a number.</summary>
    public enum BoltKind : byte { Bolt, Rock, Magic, Hex }

    /// <summary>
    /// A crossbow bolt from a goblin crossbowman: flies fast with a little drop, so you can see it and
    /// step aside. Hits the player (damage: CombatSettings.Crossbow), or sticks in a block for a few seconds.
    ///
    /// Multiplayer: the host runs the real bolt (flight, collision, damage). Joined games get each bolt near them 20 times
    /// a second, unreliably (NetServer.SendBolts), and draw it between updates (Remote copies). When the host's bolt ends,
    /// its last spot and time are sent a few more times; the copy flies to that spot and vanishes there, so a hit is seen
    /// as a hit and a miss as a miss.
    ///
    /// Rocks (Throw: the wounded goblin spearman's) use the same code: slower, a high arc, less damage, and they break on
    /// the first block they hit instead of sticking.
    /// The goblin wizard's ball (Cast) too: slow, straight, glowing; it hurts a little and slows whoever it hits.
    /// </summary>
    public sealed class Bolt : MonoBehaviour
    {
        public const float BoltGravity = 4f, RockGravity = 14f;
        int damage;
        float gravity = BoltGravity;
        Vector3 velocity;
        float life = 5f;
        bool stuck;

        /// <summary>What it is, also sent to joined games.</summary>
        public BoltKind Kind { get; private set; }
        /// <summary>A thrown rock rather than a crossbow bolt.</summary>
        public bool Rock => Kind == BoltKind.Rock;
        /// <summary>A ball of magic: the wizard's, or the beast master's (Hex: smaller, faster, and it does not slow you).</summary>
        bool Glowing => Kind == BoltKind.Magic || Kind == BoltKind.Hex;
        Color Hue => Kind == BoltKind.Hex ? GoblinLook.Wild : GoblinLook.Magic;
        float slow, trail;

        static Mesh mesh, rockMesh;
        static Material material;

        /// <summary>Host (and single player): every bolt in flight or stuck.</summary>
        public static readonly List<Bolt> All = new List<Bolt>();
        /// <summary>Host: bolts that ended in the last moments, where and when (sent to friends a few more times).</summary>
        public static readonly List<(int id, Vector3 pos, double t)> Ended = new List<(int, Vector3, double)>();
        static int nextId = 1;

        public int NetId { get; private set; }
        public Vector3 Velocity => velocity;
        public bool Remote { get; private set; }
        Interp path;
        double endAt = -1;

        static Mesh beam;
        static Material beamMaterial;

        static Bolt Make(Vector3 from, Vector3 velocity)
        {
            if (Moon.Contains(from))
            {
                // On the moon only the aliens shoot: a glowing streak that flies straight.
                if (beam == null)
                {
                    var l = new BoxMesh();
                    l.Add(new Vector3(-0.045f, -0.045f, -0.55f), new Vector3(0.045f, 0.045f, 0.45f), Color.white, false);
                    beam = l.ToMesh("Laser");
                    beamMaterial = new Material(Resources.Load<Shader>("Glow")) { color = new Color(0.45f, 1f, 0.95f) };
                }
                var b = Make(from, velocity, beam, "Laser");
                b.GetComponent<MeshRenderer>().sharedMaterial = beamMaterial;
                b.gravity = 0f;
                return b;
            }
            if (mesh == null)
            {
                var b = new BoxMesh();
                b.Add(new Vector3(-0.025f, -0.025f, -0.3f), new Vector3(0.025f, 0.025f, 0.22f), new Color(0.5f, 0.34f, 0.18f));
                b.Add(new Vector3(-0.04f, -0.04f, 0.22f), new Vector3(0.04f, 0.04f, 0.3f), new Color(0.62f, 0.63f, 0.66f));
                b.Add(new Vector3(-0.06f, -0.005f, -0.3f), new Vector3(0.06f, 0.005f, -0.2f), new Color(0.85f, 0.85f, 0.8f));
                mesh = b.ToMesh("Bolt");
                material = BoxMesh.WhiteMaterial();
            }
            return Make(from, velocity, mesh, "Bolt");
        }

        static Bolt Make(Vector3 from, Vector3 velocity, Mesh shape, string name)
        {
            var go = new GameObject(name);
            go.transform.SetPositionAndRotation(from, Quaternion.LookRotation(velocity.sqrMagnitude > 0f ? velocity : Vector3.forward));
            go.AddComponent<MeshFilter>().sharedMesh = shape;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            var bolt = go.AddComponent<Bolt>();
            bolt.velocity = velocity;
            return bolt;
        }

        /// <summary>Shoots a real bolt (single player or host): it hurts whoever it hits.</summary>
        public static Bolt Fire(Vector3 from, Vector3 velocity, int damage)
        {
            var b = Make(from, velocity);
            b.damage = damage;
            b.NetId = nextId++;
            All.Add(b);
            return b;
        }

        /// <summary>Throws a real rock (single player or host): a grey lump in a high arc that breaks where it lands.</summary>
        public static Bolt Throw(Vector3 from, Vector3 velocity, int damage)
        {
            var b = MakeRock(from, velocity);
            b.damage = damage;
            b.NetId = nextId++;
            All.Add(b);
            return b;
        }

        public const float TossSpeed = 15f;
        ItemStack tossed;   // what a player threw: it lies there afterwards
        bool toss;

        /// <summary>A player throws something small (single player or host). It hardly hurts, but it makes a noise where it lands.</summary>
        public static Bolt Toss(Vector3 from, Vector3 velocity, ItemStack what)
        {
            var b = MakeRock(from, velocity);
            b.transform.localScale = Vector3.one * .6f;
            b.toss = true;
            b.tossed = what;
            b.NetId = nextId++;
            All.Add(b);
            return b;
        }

        /// <summary>A thrown thing meets a creature.</summary>
        bool Bumps(Vector3 q)
        {
            foreach (var g in Goblin.All)
                if (g != null && g.Health > 0 && (g.transform.position + Vector3.up * .8f - q).sqrMagnitude < .64f) { g.Hurt(1, velocity.normalized * 2f); return true; }
            foreach (var a in WildAnimal.All)
                if (a != null && a.Health > 0 && a.Fish == null && (a.transform.position + Vector3.up * .5f - q).sqrMagnitude < .5f) { a.Hurt(1); return true; }
            foreach (var h in Blindhorn.All)
                if ((h.transform.position + Vector3.up * .8f - q).sqrMagnitude < .9f) return true;
            return false;
        }

        void Land(Vector3 q)
        {
            transform.position = q;
            Sfx.Break(BlockType.SoftStone, q);
            Blindhorn.Noise(q, Blindhorn.ItemHeard);
            if (!tossed.IsEmpty) DroppedItems.Spawn(tossed, q - velocity.normalized * .3f);
            Destroy(gameObject);
        }

        /// <summary>Casts a real ball of magic (single player or host): whoever it hits is slowed for 'slow' seconds.</summary>
        public static Bolt Cast(Vector3 from, Vector3 velocity, int damage, float slow, BoltKind kind = BoltKind.Magic)
        {
            var b = MakeBall(from, velocity, kind);
            b.damage = damage;
            b.slow = slow;
            b.NetId = nextId++;
            All.Add(b);
            return b;
        }

        static Mesh ball;
        static Bolt MakeBall(Vector3 from, Vector3 velocity, BoltKind kind)
        {
            if (ball == null)
            {
                var m = new PixelMesh(61);
                Color pale = new Color(1f, 0.92f, 1f), deep = new Color(0.72f, 0.60f, 0.80f);
                m.Flat(0f, 0f, 0f, 0.20f, 0.20f, 0.20f, pale);
                m.Flat(0f, 0f, 0f, 0.30f, 0.13f, 0.13f, deep); m.Flat(0f, 0f, 0f, 0.13f, 0.30f, 0.13f, deep); m.Flat(0f, 0f, 0f, 0.13f, 0.13f, 0.30f, deep);
                ball = m.ToMesh("Magic");
            }
            var b = Make(from, velocity, ball, "Magic");
            b.GetComponent<MeshRenderer>().sharedMaterial = Spark.Glow(kind == BoltKind.Hex ? GoblinLook.Wild : GoblinLook.Magic);
            if (kind == BoltKind.Hex) b.transform.localScale = Vector3.one * 0.7f;
            b.Kind = kind;
            b.gravity = 0f;
            return b;
        }

        /// <summary>The ball tumbles and leaves sparks behind.</summary>
        void Tumble()
        {
            transform.rotation = Quaternion.Euler(Time.time * 170f, Time.time * 230f, 0f);
            if ((trail -= Time.deltaTime) > 0f) return;
            trail = 0.05f;
            Spark.At(transform.position + Random.insideUnitSphere * 0.08f, Random.insideUnitSphere * 0.4f, Hue, 0.12f, 0.45f);
        }

        static Bolt MakeRock(Vector3 from, Vector3 velocity)
        {
            if (rockMesh == null)
            {
                if (material == null) material = BoxMesh.WhiteMaterial();
                var r = new BoxMesh();
                r.Add(new Vector3(-0.11f, -0.1f, -0.12f), new Vector3(0.11f, 0.1f, 0.12f), new Color(0.48f, 0.47f, 0.45f));
                r.Add(new Vector3(-0.07f, 0.1f, -0.06f), new Vector3(0.06f, 0.14f, 0.07f), new Color(0.4f, 0.39f, 0.37f));
                rockMesh = r.ToMesh("Rock");
            }
            var b = Make(from, velocity, rockMesh, "Rock");
            b.Kind = BoltKind.Rock;
            b.gravity = RockGravity;
            return b;
        }

        /// <summary>A joined game: the copy of host bolt number id.</summary>
        public static Bolt SpawnRemote(int id, Vector3 at, Vector3 velocity, BoltKind kind = BoltKind.Bolt)
        {
            var b = kind == BoltKind.Magic || kind == BoltKind.Hex ? MakeBall(at, velocity, kind) : kind == BoltKind.Rock ? MakeRock(at, velocity) : Make(at, velocity);
            b.Remote = true;
            b.NetId = id;
            b.path = new Interp();
            return b;
        }

        /// <summary>A joined game: where the host's bolt is at host time t.</summary>
        public void ApplyRemote(double t, Vector3 pos, Vector3 vel)
        {
            if (endAt >= 0) return;
            path.Add(t, pos);
            if (vel.sqrMagnitude > 0.01f) velocity = vel;
        }

        /// <summary>A joined game: the host's bolt ended at this spot at host time t (hit someone, or ran out of time).</summary>
        public void EndRemote(double t, Vector3 pos)
        {
            if (endAt >= 0) return;
            path.Add(t, pos);
            endAt = t;
        }

        /// <summary>A joined game: the host stopped mentioning it (an end that got lost): it ends at its last known spot.</summary>
        public void LostRemote() { if (endAt < 0) endAt = path.NewestTime; }

        void OnDestroy()
        {
            All.Remove(this);
            if (!Remote && NetId > 0 && NetServer.Instance != null) Ended.Add((NetId, transform.position, NetServer.Now));
        }

        void UpdateRemote()
        {
            double at = NetClient.RenderTime;
            path.Sample(at, out var p, out _);
            var move = p - transform.position;
            transform.SetPositionAndRotation(p, Quaternion.LookRotation(move.sqrMagnitude > 1e-6f ? move : velocity));
            if (Glowing) Tumble();
            if (endAt >= 0 && at >= endAt) { if (Glowing) Spark.Burst(p, Hue, 12, 2.5f); Destroy(gameObject); }
            if (endAt < 0 && at - path.NewestTime > 0.6) endAt = path.NewestTime;   // the host went quiet about it (lost messages): it ends where it was last seen
        }

        void Update()
        {
            var gm = GameManager.Instance;
            var world = VoxelWorld.Instance;
            if (gm == null || world == null || !gm.InGame) { Destroy(gameObject); return; }
            if (Remote) { UpdateRemote(); return; }
            float dt = Time.deltaTime;
            life -= dt;
            if (life <= 0f) { Destroy(gameObject); return; }
            if (stuck) return;

            velocity.y -= gravity * dt;
            Vector3 p = transform.position, step = velocity * dt;
            int n = Mathf.Max(1, Mathf.CeilToInt(step.magnitude / 0.25f));
            for (int i = 1; i <= n; i++)
            {
                Vector3 q = p + step * (i / (float)n);
                if (HalfBlocks.Blocks(world.GetBlock(Mathf.FloorToInt(q.x), Mathf.FloorToInt(q.y), Mathf.FloorToInt(q.z)), Mathf.FloorToInt(q.y), q.y))
                {
                    if (toss) { Land(p + step * ((i - 1) / (float)n)); return; }
                    transform.position = q;
                    if (Glowing) Spark.Burst(q - velocity.normalized * 0.2f, Hue, 12, 2.5f);
                    if (Rock || gravity == 0f) { Destroy(gameObject); return; }   // a rock breaks where it lands
                    stuck = true;
                    velocity = velocity.normalized * 0.001f;   // still points the way it flew
                    life = Mathf.Min(life, 3f);
                    return;
                }
                if (toss) { if (Bumps(q)) { Land(q); return; } continue; }
                if (HitsPlayer(q)) { transform.position = q; if (Glowing) Spark.Burst(q, Hue, 12, 2.5f); Destroy(gameObject); return; }
            }
            transform.position = p + step;
            transform.rotation = Quaternion.LookRotation(velocity);
            if (Glowing) Tumble();
        }

        /// <summary>Did it reach a player (the host's own or a joined friend)? Then it hurts them.</summary>
        bool HitsPlayer(Vector3 q)
        {
            foreach (var who in WorldPlayers.All())
                if (Inside(q, who.Feet)) { WorldPlayers.Hit(who, damage, q - velocity.normalized, Glowing ? 1f : 3f, slow); return true; }
            return false;
        }

        static bool Inside(Vector3 q, Vector3 feet) =>
            q.x > feet.x - 0.35f && q.x < feet.x + 0.35f && q.z > feet.z - 0.35f && q.z < feet.z + 0.35f && q.y > feet.y && q.y < feet.y + 1.85f;
    }

    /// <summary>The bomber's explosion: a quick orange ball that swells and fades, and a few sparks. Breaks no blocks.</summary>
    public sealed class Blast : MonoBehaviour
    {
        float t;
        static Mesh mesh;
        static Material material;

        public static void Show(Vector3 at)
        {
            if (mesh == null)
            {
                var b = new BoxMesh();
                b.Add(new Vector3(-0.5f, -0.5f, -0.5f), new Vector3(0.5f, 0.5f, 0.5f), new Color(1f, 0.62f, 0.2f), false);
                mesh = b.ToMesh("Blast");
                material = BoxMesh.WhiteMaterial();
            }
            for (int i = 0; i < 5; i++)
            {
                var go = new GameObject("Blast");
                go.transform.position = at + Random.insideUnitSphere * 0.8f;
                go.transform.rotation = Random.rotation;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = material;
                go.AddComponent<Blast>().t = -i * 0.03f;
            }
        }

        void Update()
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / 0.45f);
            transform.localScale = Vector3.one * Mathf.Lerp(0.6f, 3.6f, k) * (1f - k * 0.6f);
            transform.Rotate(Vector3.one * 90f * Time.deltaTime);
            if (t >= 0.45f) Destroy(gameObject);
        }
    }
}
