using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    // One encounter is a bear, a shy wolf, or a pack. A pack shares only a
    // wandering destination and the player seen by any surviving member.
    public sealed class WildlifeGroup
    {
        public readonly List<WildAnimal> Members = new List<WildAnimal>(4);
        public readonly bool Bear, Pack;
        public bool Alert { get; private set; }
        public WorldPlayer Target { get; private set; }
        public Vector3 Destination { get; private set; }
        public bool Moving { get; private set; }
        float nextChange;

        public WildlifeGroup(bool bear, bool pack)
        {
            Bear = bear;
            Pack = pack;
        }

        public void Think(VoxelWorld world, List<WorldPlayer> players, float now)
        {
            float notice = Bear ? 2.8f : Pack ? 13f : 9f;
            float best = float.MaxValue;
            bool found = false;
            var previous = Target.Remote;
            foreach (var who in players)
            {
                if (who.Ignored) continue;
                float range = Alert && previous == who.Remote ? (Bear ? 16f : 22f) : notice;
                foreach (var a in Members)
                {
                    Vector3 feet = a.transform.position;
                    float d = (feet - who.Feet).sqrMagnitude;
                    if (d >= best || d > range * range || !a.CanSee(world, who.Eye)) continue;
                    best = d;
                    Target = who;
                    found = true;
                }
            }
            if (Alert != found) nextChange = 0f;
            Alert = found;
            if (found || now < nextChange) return;

            Moving = !Moving;
            nextChange = now + (Moving ? Random.Range(4f, 7f) : Random.Range(1.2f, 3f));
            var center = Vector3.zero;
            foreach (var a in Members) center += a.transform.position;
            center /= Members.Count;
            Destination = center;
            if (Moving) Destination += Quaternion.Euler(0, Random.Range(0f,360f), 0) * Vector3.forward * Random.Range(4f,8f);
            foreach (var a in Members) a.PickOffset(Pack);
        }
    }

    public sealed class WildAnimal : MonoBehaviour
    {
        public static readonly List<WildAnimal> All = new List<WildAnimal>();
        public int Health { get; private set; }
        public bool Bear { get; private set; }
        public bool Running { get; internal set; }
        public float Attack { get; internal set; }
        public int NetId;
        Interp path;
        WildlifeModel model;
        SpiderModel spiderModel;
        public PondFish Fish { get; private set; }
        public SpiderKind Spider { get; private set; }
        bool Weaver => Spider == SpiderKind.Weaver;
        int MeleeDamage => Bear ? 8 : 4;   // bears and wolves; a spider bites through its Brain
        /// <summary>What a spider thinks and how it climbs, on the game that owns it (null for bears, wolves and copies).</summary>
        public SpiderBrain Brain { get; private set; }
        /// <summary>Spiders: in mid leap, and the threat pose. Sent to joined games.</summary>
        public bool Flying { get; private set; }
        public bool Rearing { get; private set; }
        SpiderNest nest;
        Vector3 sampled, behind;                 // copies: where the host had it, and how far the drawn one still trails
        WildlifeGroup group;
        Vector3 offset;
        float cooldown, detourTime, detourAngle;
        int ground;

        public static WildAnimal Spawn(WildlifeGroup group, Vector3 feet, bool fish = false)
        {
            var a = new GameObject(fish ? "Copperfin" : group.Bear ? "Brown bear" : group.Pack ? "Pack wolf" : "Lone wolf").AddComponent<WildAnimal>();
            a.group = group;
            group.Members.Add(a);
            a.Bear = group.Bear;
            a.Health = a.Bear ? 60 : 16;
            a.ground = Mathf.RoundToInt(feet.y);
            a.transform.SetPositionAndRotation(feet, Quaternion.Euler(0, Random.Range(0f,360f), 0));
            if (fish) { a.Health = 4; a.Fish = new PondFish(a.transform); }
            else a.model = new WildlifeModel(a.transform, a.Bear);
            return a;
        }

        /// <summary>A spider of a nest, on any face of any block.</summary>
        public static WildAnimal SpawnSpider(SpiderNest nest, SurfaceNode at, SpiderKind kind)
        {
            var a = NewSpider(kind, at.Point, Quaternion.identity);
            a.nest = nest;
            a.Brain = new SpiderBrain(a, nest, at, a.Weaver);
            a.transform.SetPositionAndRotation(a.Brain.Body.DrawnPoint, a.Brain.Body.DrawnTurn);
            return a;
        }

        internal static WildAnimal NewSpider(SpiderKind kind, Vector3 at, Quaternion turn)
        {
            var a = new GameObject(kind == SpiderKind.Weaver ? "Web spider" : "Hunting spider").AddComponent<WildAnimal>();
            a.transform.SetPositionAndRotation(at, turn);
            a.Health = 16;
            a.Spider = kind;
            a.spiderModel = new SpiderModel(a.transform, a.Weaver);
            return a;
        }

        void OnEnable() => All.Add(this);
        void OnDisable()
        {
            All.Remove(this);
            group?.Members.Remove(this);
            nest?.Remove(this);
        }

        public static WildAnimal SpawnRemote(int id, bool bear, Vector3 feet, SpiderKind spider = SpiderKind.None, bool fish = false)
        {
            var a = spider != SpiderKind.None ? NewSpider(spider, feet, Quaternion.identity) : Spawn(new WildlifeGroup(bear, false), feet, fish);
            a.path = new Interp();
            a.NetId = id;
            return a;
        }

        public void ApplyRemote(double time, Vector3 feet, float yaw, bool running, byte health, byte attack)
        {
            path.Add(time, feet, yaw);
            Running = running;
            Health = health;
            Attack = attack / 255f;
        }

        /// <summary>A spider's update: it needs its whole turn, not only a compass direction.</summary>
        public void ApplyRemoteSpider(double time, Vector3 at, Quaternion turn, byte flags, byte health, byte attack)
        {
            path.Add(time, at, 0f, turn);
            Running = (flags & 1) != 0;
            Flying = (flags & 2) != 0;
            Rearing = (flags & 4) != 0;
            if (health < Health) spiderModel.Flinch();
            Health = health;
            Attack = attack / 255f;
        }

        /// <summary>A spider's voice, heard in every game near it.</summary>
        public void Cry(SpiderCry cry)
        {
            SpiderSound.Play(cry, transform.position);
            NetServer.Instance?.MobEvent(NetServer.SpiderVoice, NetId, transform.position, new Vector3((int)cry, 0, 0));
        }

        /// <summary>Leaves a body behind (each game shows its own).</summary>
        public void DropCorpse()
        {
            var push = Brain != null && Brain.Body.Air ? Brain.Body.Velocity * .5f : transform.up * 1.5f;
            SpiderCorpse.Drop(transform.position, transform.rotation, Weaver, push);
        }

        void Update()
        {
            if (path == null || path.Empty) return;
            if (spiderModel != null)
            {
                path.Sample(NetClient.RenderTime, out var at, out _, out var turn);
                // After a lost update the next one is far off: glide there instead of jumping. (Many blocks are a new place.)
                float dt = Time.deltaTime, most = 16f * dt + .02f;
                var step = at - sampled;
                if (step.magnitude > most && step.sqrMagnitude < 36f && sampled != Vector3.zero) behind -= step - step.normalized * most;
                else if (step.sqrMagnitude >= 36f) behind = Vector3.zero;
                sampled = at;
                behind *= Mathf.Exp(-14f * dt);
                transform.SetPositionAndRotation(at + behind, turn);
                spiderModel.Pose(VoxelWorld.Instance, Attack, Rearing, Flying, false, Time.deltaTime);
                return;
            }
            path.Sample(NetClient.RenderTime, out var feet, out float yaw);
            Vector3 delta = feet - transform.position;
            delta.y = 0;
            transform.SetPositionAndRotation(feet, Quaternion.Euler(0, yaw, 0));
            if (Fish != null) Fish.Pose(Time.deltaTime);
            else model.Pose(delta.magnitude, Running, Attack, Time.deltaTime);
        }

        public void Hurt(int damage)
        {
            if (Health <= 0 || !Net.IsAuthority) return;
            Health = Mathf.Max(0, Health - damage);
            if (Brain != null)
            {
                nest.Hurt(this, Time.time);
                NetServer.Instance?.MobEvent(Health > 0 ? MobEv.Hurt : MobEv.Died, NetId, transform.position, Vector3.zero);
                if (Health > 0) { Brain.Knock(NearestPlayer()); spiderModel.Flinch(); }
                else DropCorpse();
            }
            if (Health == 0)
            {
                if (Fish != null) DroppedItems.Spawn(ItemStack.Of(ItemId.RawFish), transform.position);
                Destroy(gameObject);
            }
        }

        Vector3 NearestPlayer()
        {
            var at = transform.position;
            float best = float.MaxValue;
            foreach (var who in WorldPlayers.All())
            {
                float d = (who.Feet - transform.position).sqrMagnitude;
                if (d < best) { best = d; at = who.Feet; }
            }
            return at;
        }

        internal void PoseForTest(VoxelWorld world, bool rearing, float attack, float dt) => spiderModel.Pose(world, attack, rearing, Brain != null && Brain.Body.Air, false, dt);

        // Two local boxes keep shots above a wolf's back and beside the muzzle from counting.
        public float RayHit(Vector3 origin, Vector3 direction)
        {
            Vector3 p = transform.InverseTransformPoint(origin), d = transform.InverseTransformDirection(direction);
            if (Fish != null) return Combat.RayBox(p,d,new Vector3(-.2f,-.2f,-.46f),new Vector3(.2f,.2f,.46f));
            if (spiderModel != null)
            {
                float front = Combat.RayBox(p,d,new Vector3(-.3f,.14f,-.2f),new Vector3(.3f,.68f,.69f));
                float rear = Combat.RayBox(p,d,new Vector3(-.4f,.18f,-.97f),new Vector3(.4f,Weaver ? 1.16f : .83f,-.1f));
                return front < 0 ? rear : rear < 0 ? front : Mathf.Min(front,rear);
            }
            float body = Combat.RayBox(p, d, Bear ? new Vector3(-.6f,0,-.96f) : new Vector3(-.26f,0,-.55f),
                                           Bear ? new Vector3(.6f,1.52f,.8f) : new Vector3(.26f,.89f,.48f));
            float head = Combat.RayBox(p, d, Bear ? new Vector3(-.42f,.9f,.72f) : new Vector3(-.23f,.72f,.42f),
                                           Bear ? new Vector3(.42f,1.7f,1.54f) : new Vector3(.23f,1.17f,1f));
            return body < 0f ? head : head < 0f ? body : Mathf.Min(body, head);
        }

        public bool CanSee(VoxelWorld world, Vector3 eye)
        {
            var start = spiderModel != null ? transform.position + transform.up * .46f : transform.position + Vector3.up * (Fish != null ? 0f : Bear ? 1.3f : .96f);
            Vector3 delta = eye - start;
            int steps = Mathf.CeilToInt(delta.magnitude / .35f);
            for (int i = 1; i < steps; i++)
            {
                var cell = Vector3Int.FloorToInt(start + delta * (i / (float)steps));
                if (!world.TryGetBlock(cell.x, cell.y, cell.z, out var b) || BlockInfo.IsSolid(b)) return false;
            }
            return true;
        }

        public void PickOffset(bool pack)
        {
            var jitter = pack ? Random.insideUnitCircle * 3f : Vector2.zero;
            offset = new Vector3(jitter.x, 0, jitter.y);
        }

        public void Tick(VoxelWorld world, float dt)
        {
            if (Health == 0) return;
            if (Brain != null)
            {
                Brain.Tick(world, dt);
                Flying = Brain.Body.Air;
                Rearing = Brain.Rearing;
                transform.SetPositionAndRotation(Brain.Body.DrawnPoint, Brain.Body.DrawnTurn);
                spiderModel.Pose(world, Attack, Rearing, Flying, false, dt);
                if (Brain.Body.Drowned) { Health = 0; Destroy(gameObject); }
                return;
            }
            Vector3 p = transform.position;
            bool flee = group.Alert && !Bear && !group.Pack;
            Vector3 to = group.Alert ? group.Target.Feet - p : group.Destination + offset - p;
            float rise = Mathf.Abs(to.y);
            to.y = 0;
            float distance = to.magnitude;
            Vector3 wish = flee ? -to.normalized : to.normalized;
            if (flee && distance < .01f) wish = transform.forward;
            float reach = Bear ? 2.05f : 1.52f;
            const float maxRise = 1.35f;
            bool engage = group.Alert && !flee && distance < reach && rise < maxRise;
            bool move = group.Alert ? !engage || distance > reach - .35f :
                        distance > .5f && (group.Moving || (group.Pack && distance > 5f));
            Running = group.Alert;
            cooldown -= dt;
            detourTime -= dt;

            if (move && group.Pack)
            {
                foreach (var other in group.Members)
                {
                    if (other == this) continue;
                    var away = p - other.transform.position;
                    away.y = 0;
                    if (away.sqrMagnitude < 1.1f) wish += away.normalized * (1.05f - away.magnitude) * 1.8f;
                }
            }
            if (move && detourTime > 0) wish = Quaternion.Euler(0, detourAngle, 0) * wish;
            if ((move || engage) && wish.sqrMagnitude > .001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(wish),
                    dt * (Running ? 490f : 155f));

            bool facing = Vector3.Dot(transform.forward, to.normalized) > .65f || distance < .35f;
            if (Attack > 0)
            {
                float old = Attack;
                Attack += dt / (Bear ? .62f : .36f);
                if (old < .55f && Attack >= .55f && engage && facing)
                {
                    // Recheck at contact so a last-moment dodge or disconnect is respected.
                    foreach (var who in WorldPlayers.All())
                    {
                        if (who.Remote != group.Target.Remote || who.Ignored) continue;
                        var delta = who.Feet - p;
                        if (Mathf.Abs(delta.y) < maxRise && delta.x*delta.x + delta.z*delta.z < reach*reach && CanSee(world, who.Eye))
                            WorldPlayers.Hit(who, MeleeDamage, p, Bear ? 7f : 3f);
                        break;
                    }
                }
                if (Attack >= 1) Attack = 0;
            }
            else if (engage && facing && cooldown <= 0 && CanSee(world, group.Target.Eye))
            {
                Attack = .001f;
                cooldown = Bear ? 1.5f : 1.15f;
            }

            float travelled = 0;
            if (move && Attack == 0 && Vector3.Dot(transform.forward, wish.normalized) > .88f)
            {
                float speed = Running ? (Bear ? 5.3f : 6.1f) : (Bear ? .95f : 1.55f);
                var next = p + transform.forward * Mathf.Min(.3f, speed * dt);
                if (Step(world, next))
                {
                    travelled = Vector3.Distance(next, p);
                    p = next;
                }
                else if (detourTime <= 0f)
                {
                    detourTime = Running ? .45f : 1.2f;
                    detourAngle = Random.value < .5f ? -70f : 70f;
                }
            }
            p.y = Mathf.MoveTowards(p.y, ground, dt * 8f);
            transform.position = p;
            model.Pose(travelled, Running, Attack, dt);
        }

        // Same dry, single-block steps as chickens. Check the full width before
        // moving, and never query a missing chunk through a generating accessor.
        bool Step(VoxelWorld world, Vector3 next)
        {
            float r = Bear ? .59f : .28f;
            int high = ground - 1;
            for (int x = Mathf.FloorToInt(next.x-r); x <= Mathf.FloorToInt(next.x+r); x++)
                for (int z = Mathf.FloorToInt(next.z-r); z <= Mathf.FloorToInt(next.z+r); z++)
                {
                    if (!world.TryGetBlock(x, ground, z, out var b) || BlockInfo.IsLiquid(b) ||
                        !NatureGround.TryGround(world, x, z, ground, 2, out float top)) return false;
                    high = Mathf.Max(high, (int)top);
                }
            if (!Clear(world, next, high, r)) return false;
            Vector3 nose = next + transform.forward * (Bear ? 1.36f : .86f);
            // The muzzle can pass over a one-block step before the feet reach it.
            if (!Clear(world, nose, high + 1, Bear ? .21f : .14f, 1)) return false;
            ground = high;
            return true;
        }

        static bool Clear(VoxelWorld world, Vector3 p, int y, float radius, int height = 2)
        {
            for (int x = Mathf.FloorToInt(p.x-radius); x <= Mathf.FloorToInt(p.x+radius); x++)
                for (int z = Mathf.FloorToInt(p.z-radius); z <= Mathf.FloorToInt(p.z+radius); z++)
                    for (int i = y; i < y + height; i++)
                        if (!world.TryGetBlock(x,i,z,out var b) || BlockInfo.IsSolid(b) || BlockInfo.IsLiquid(b) || b == BlockType.Fire) return false;
            return true;
        }
    }
}
