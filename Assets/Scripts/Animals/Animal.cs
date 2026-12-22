using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    // Sent to joined games as a number (NetServer.MobAnimal + kind): only add at the end.
    public enum AnimalKind { Goat, Pig, Deer, Fox, Rabbit }

    /// <summary>The numbers of one kind of animal. The player walks 4.5 blocks a second and sprints 6.5.</summary>
    public sealed class AnimalTraits
    {
        public string Name;
        public bool Farm;              // likes berries, and only runs when you are really close
        public int Health;             // half-hearts: a fist does 2, a flint knife 5
        public float Walk, Run, Scare; // blocks a second; Scare = how close you can come before it runs
        public float HalfWidth, Height, Back, Front;   // the hit box, facing +z
        public int MinMeat, MaxMeat;

        static readonly AnimalTraits[] all =
        {
            new AnimalTraits { Name = "Goat", Farm = true, Health = 10, Walk = 1.3f, Run = 3.8f, Scare = 2.6f, HalfWidth = .32f, Height = 1.25f, Back = .55f, Front = .85f, MinMeat = 1, MaxMeat = 2 },
            new AnimalTraits { Name = "Pig",  Farm = true, Health = 10, Walk = 1.1f, Run = 3.4f, Scare = 2.4f, HalfWidth = .36f, Height = .95f,  Back = .6f,  Front = .85f, MinMeat = 1, MaxMeat = 3 },
            // Faster than a walk, a little slower than a sprint: a hunt is a chase you can win.
            new AnimalTraits { Name = "Deer", Health = 12, Walk = 1.4f, Run = 5.8f, Scare = 12f, HalfWidth = .34f, Height = 1.7f, Back = .65f, Front = .95f, MinMeat = 2, MaxMeat = 3 },
            new AnimalTraits { Name = "Fox",  Health = 6,  Walk = 1.5f, Run = 5.9f, Scare = 10f, HalfWidth = .28f, Height = .8f,  Back = .7f,  Front = .75f, MinMeat = 1, MaxMeat = 1 },
            // Lets you come closer than a deer does, then darts off. The hit box is a bit generous: it is a small target.
            new AnimalTraits { Name = "Rabbit", Health = 4, Walk = 1.2f, Run = 5.6f, Scare = 6f, HalfWidth = .24f, Height = .6f, Back = .35f, Front = .45f, MinMeat = 1, MaxMeat = 1 },
        };
        public static AnimalTraits Of(AnimalKind kind) => all[(int)kind];
    }

    /// <summary>
    /// A goat, pig, deer, fox or rabbit. Deliberately simple: it wanders and grazes, runs away from players (AnimalMind) and,
    /// if it is a farm animal, follows berries. It steps up and down single blocks, stays out of water and cannot climb
    /// fences. The host runs it; joined games show copies.
    /// </summary>
    public sealed class Animal : MonoBehaviour, IFarmAnimal
    {
        public static readonly List<Animal> All = new List<Animal>();

        public AnimalKind Kind { get; private set; }
        public AnimalTraits Traits { get; private set; }
        public int Health { get; private set; }
        public bool Running { get; private set; }
        public bool Following { get; private set; }
        public AnimalMood Mood => mind.Mood;
        /// <summary>Yours or wild, baby or grown (AnimalFarm; only used for goats and pigs).</summary>
        public FarmLife Farm { get; } = new FarmLife();
        public int FarmKind => (int)Kind;
        public int FarmHealth { get => Health; set => Health = Mathf.Min(value, Traits.Health); }
        public Transform Body => transform;

        readonly AnimalMind mind = new AnimalMind();
        AnimalModel model;
        /// <summary>Where a wild one lives: at peace it stays around here.</summary>
        public Vector3? Home;
        float ground;     // the height its feet belong at: whole, or half a block on a half block
        bool wandering;
        float timer, heading, detourTime, detourAngle, nextFloor;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        public static Animal Spawn(AnimalKind kind, Vector3 feet)
        {
            var a = new GameObject(AnimalTraits.Of(kind).Name).AddComponent<Animal>();
            a.Kind = kind;
            a.Traits = AnimalTraits.Of(kind);
            a.Health = a.Traits.Health;
            a.ground = Mathf.Round(feet.y * 2f) / 2f;
            a.timer = Random.Range(0.5f, 4f);
            a.transform.SetPositionAndRotation(feet, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            a.model = new AnimalModel(a.transform, kind);
            return a;
        }

        // ---- being hit --------------------------------------------------------------------------------

        /// <summary>Hit by a player (on the host for a friend's hit). Returns true when this hit killed it.</summary>
        public bool Hurt(int damage)
        {
            if (Remote || Health <= 0) return false;
            Health = Mathf.Max(0, Health - damage);
            HurtSound();
            NetServer.Instance?.MobEvent(Health > 0 ? MobEv.Hurt : MobEv.Died, NetId, transform.position, Vector3.zero);
            if (Health > 0) { mind.Panic(); return false; }
            Destroy(gameObject);
            return true;
        }

        public void HurtSound() => Sfx.AnimalHurt(Kind, transform.position + Vector3.up * 0.6f);

        public ItemStack Drop() => ItemStack.Of(ItemId.RawMeat, Random.Range(Traits.MinMeat, Traits.MaxMeat + 1));

        /// <summary>Distance along the ray to its (turned) hit box, or -1.</summary>
        public float RayHit(Vector3 origin, Vector3 dir) =>
            Combat.RayBox(transform.InverseTransformPoint(origin), transform.InverseTransformVector(dir),   // Vector: babies are scaled down
                new Vector3(-Traits.HalfWidth, 0f, -Traits.Back), new Vector3(Traits.HalfWidth, Traits.Height, Traits.Front));

        // ---- multiplayer --------------------------------------------------------------------------------

        public int NetId { get; set; }
        public bool Remote => path != null;
        Interp path;

        public static Animal SpawnRemote(int id, AnimalKind kind, Vector3 feet)
        {
            var a = Spawn(kind, feet);
            a.path = new Interp();
            a.NetId = id;
            return a;
        }

        public void ApplyRemote(double time, Vector3 feet, float yaw, bool running, bool following, bool baby, byte health)
        {
            transform.localScale = Vector3.one * (baby ? 0.55f : 1f);
            path.Add(time, feet, yaw);
            Running = running;
            Following = following;
            Health = health;
        }

        // ---- moving -------------------------------------------------------------------------------------

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            if (Remote)
            {
                if (path.Empty) return;
                path.Sample(NetClient.RenderTime, out var feet, out float yaw);
                Vector3 moved = feet - transform.position;
                moved.y = 0f;
                transform.SetPositionAndRotation(feet, Quaternion.Euler(0f, yaw, 0f));
                model.Pose(moved.magnitude, Running, Following, dt);
                return;
            }
            var world = VoxelWorld.Instance;
            if (world != null && Health > 0) Tick(world, dt);
        }

        void Tick(VoxelWorld world, float dt)
        {
            Vector3 p = transform.position;
            mind.Think(p, Traits.Scare, Traits.Farm, Traits.Farm ? this : null);
            Running = mind.Mood == AnimalMood.Flee;
            Following = mind.Mood == AnimalMood.Follow;
            if (Following) Farm.Followed(dt);
            if (transform.localScale.x != Farm.Scale) transform.localScale = Vector3.one * Farm.Scale;

            Vector3 wish = Vector3.zero;
            float speed = Traits.Walk;
            bool move = true;
            if (mind.Mood == AnimalMood.Calm)
            {
                timer -= dt;
                if (timer <= 0f)
                {
                    wandering = !wandering;
                    timer = wandering ? Random.Range(1.5f, 4.5f) : Random.Range(2f, 7f);
                    heading = Random.Range(0f, 360f);
                    if (Home is Vector3 home && !Farm.Kept && new Vector2(home.x - p.x, home.z - p.z).magnitude > WildlifeSettings.Leash)
                        heading = Mathf.Atan2(home.x - p.x, home.z - p.z) * Mathf.Rad2Deg + Random.Range(-35f, 35f);
                }
                move = wandering;
                if (move) wish = Quaternion.Euler(0f, heading, 0f) * Vector3.forward;
            }
            else
            {
                wish = mind.Player - p;
                wish.y = 0f;
                if (Running)
                {
                    wish = -wish;
                    speed = Traits.Run;
                }
                else
                {
                    move = wish.magnitude > AnimalMind.FollowStop;
                    speed = Traits.Walk * 1.7f;
                }
                wish = wish.sqrMagnitude < 0.0001f ? transform.forward : wish.normalized;
            }

            // Something in the way: head off to one side for a moment.
            detourTime -= dt;
            if (move && detourTime > 0f) wish = Quaternion.Euler(0f, detourAngle, 0f) * wish;

            if (wish != Vector3.zero)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(wish), dt * (Running ? 480f : 200f));

            float travelled = 0f;
            if (move && Vector3.Dot(transform.forward, wish) > 0.8f)
            {
                float step = Mathf.Min(0.3f, speed * dt);
                var next = p + transform.forward * step;
                // Blocked while running or following: slide along the wall or fence (that is how it finds an open gate).
                if (Step(world, next) || mind.Mood != AnimalMood.Calm && detourTime <= 0f && Slide(world, p, wish, step, out next))
                { travelled = Vector3.Distance(p, next); p = next; }
                else if (mind.Mood == AnimalMood.Calm) { wandering = false; timer = Random.Range(0.5f, 2f); }
                else if (detourTime <= 0f)
                {
                    detourTime = Random.Range(0.4f, 0.8f);
                    detourAngle = (Random.value < 0.5f ? -1f : 1f) * Random.Range(60f, 120f);
                }
            }

            // The ground can change under it (somebody digs or builds).
            if (Time.time >= nextFloor)
            {
                nextFloor = Time.time + 0.25f;
                if (Floor(world, p, 12, out float floor, out _)) ground = floor;
            }
            p.y = Mathf.MoveTowards(p.y, ground, dt * 8f);
            transform.position = p;
            model.Pose(travelled, Running, Following, dt);
        }

        const float Radius = 0.3f;
        /// <summary>The highest step up: a block, not the block and a half from a half block onto a whole one.</summary>
        const float MostRise = 1.05f;

        /// <summary>
        /// The highest ground under its feet, looking from one block up to 'depth' blocks down. False if there is none.
        /// 'open' is false if any part of it would stand in water, over a drop or on a fence.
        /// </summary>
        bool Floor(VoxelWorld world, Vector3 at, int depth, out float floor, out bool open)
        {
            floor = float.MinValue;
            open = true;
            int cell = Mathf.CeilToInt(ground - 0.01f);
            for (int x = Mathf.FloorToInt(at.x - Radius); x <= Mathf.FloorToInt(at.x + Radius); x++)
                for (int z = Mathf.FloorToInt(at.z - Radius); z <= Mathf.FloorToInt(at.z + Radius); z++)
                {
                    // TryGetBlock first: never make the world generate a missing chunk just for an animal.
                    if (!world.TryGetBlock(x, cell, z, out var b) || BlockInfo.IsLiquid(b) || b == BlockType.Fire ||
                        !NatureGround.TryGround(world, x, z, cell, depth, out float top)) { open = false; continue; }
                    if (NatureGround.IsFence(world, x, Mathf.CeilToInt(top) - 1, z)) open = false;
                    floor = Mathf.Max(floor, top);
                }
            return floor != float.MinValue;
        }

        // Only sideways or only forwards, whichever goes most the way it wants.
        bool Slide(VoxelWorld world, Vector3 p, Vector3 wish, float step, out Vector3 next)
        {
            var x = new Vector3(wish.x, 0f, 0f);
            var z = new Vector3(0f, 0f, wish.z);
            bool xFirst = Mathf.Abs(wish.x) > Mathf.Abs(wish.z);
            for (int i = 0; i < 2; i++)
            {
                var way = (i == 0) == xFirst ? x : z;
                next = p + way.normalized * (step * Mathf.Max(0.4f, way.magnitude));
                if (way.magnitude > 0.05f && Step(world, next)) return true;
            }
            next = p;
            return false;
        }

        bool Step(VoxelWorld world, Vector3 next)
        {
            if (!Floor(world, next, 2, out float floor, out bool open) || !open || floor - ground > MostRise) return false;
            int low = Mathf.CeilToInt(floor), head = Mathf.CeilToInt(floor + Mathf.CeilToInt(Traits.Height));
            for (int x = Mathf.FloorToInt(next.x - Radius); x <= Mathf.FloorToInt(next.x + Radius); x++)
                for (int z = Mathf.FloorToInt(next.z - Radius); z <= Mathf.FloorToInt(next.z + Radius); z++)
                    for (int y = low; y < head; y++)
                        if (!world.TryGetBlock(x, y, z, out var b) || BlockInfo.IsSolid(b) || BlockInfo.IsLiquid(b) || b == BlockType.Fire) return false;
            ground = floor;
            return true;
        }
    }
}
