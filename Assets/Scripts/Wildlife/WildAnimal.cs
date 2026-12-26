using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    public sealed class WildAnimal : MonoBehaviour
    {
        public static readonly List<WildAnimal> All = new List<WildAnimal>();
        public int Health { get; private set; }
        public bool Bear { get; private set; }
        /// <summary>The beast master's wolf: bigger, greyer, bites harder, falls sooner.</summary>
        public bool Dire => group != null && group.Dire;
        /// <summary>The bear of the snowy north: larger, stronger and quick to anger.</summary>
        public bool Polar => group != null && group.Polar;
        /// <summary>Its size, a brown bear and a common wolf being 1.</summary>
        float Size => Polar ? WildlifeSettings.PolarSize : 1f;
        public bool Running { get; internal set; }
        public float Attack { get; internal set; }
        public int NetId;
        Interp path;
        WildlifeModel model;
        SpiderModel spiderModel;
        public PondFish Fish { get; private set; }
        public SpiderKind Spider { get; private set; }
        bool Weaver => Spider == SpiderKind.Weaver;
        internal int BiteDamage => Spider == SpiderKind.Scout ? CombatSettings.ScoutDamage : CombatSettings.Spider.Damage;
        internal int LeapDamage => Spider == SpiderKind.Scout ? CombatSettings.ScoutLeapDamage : CombatSettings.SpiderLeapDamage;
        /// <summary>How it attacks (Combat/CombatSettings.cs). A web spider shoots instead: see SpiderBrain.</summary>
        EnemyStrike Blow => Spider != SpiderKind.None ? CombatSettings.Spider : Polar ? CombatSettings.PolarBear : Bear ? CombatSettings.Bear : Dire ? CombatSettings.DireWolf : CombatSettings.Wolf;
        /// <summary>Seconds until its blow lands, or -1 (tests).</summary>
        internal float ContactIn => Attack > 0f && Attack < CombatSettings.Contact ? (CombatSettings.Contact - Attack) * AttackSeconds : -1f;
        float AttackSeconds => Weaver ? SpiderBrain.WebSeconds : CombatSettings.ClockSeconds(Blow);
        /// <summary>What a spider thinks and how it climbs, on the game that owns it (null for bears, wolves and copies).</summary>
        public SpiderBrain Brain { get; private set; }
        /// <summary>Spiders: in mid leap, and the threat pose. Sent to joined games.</summary>
        public bool Flying { get; private set; }
        public bool Rearing { get; private set; }
        /// <summary>The hunting spider, low before its long leap.</summary>
        public bool Crouching { get; private set; }
        SpiderNest nest;
        Vector3 sampled, behind;                 // copies: where the host had it, and how far the drawn one still trails
        WildlifeGroup group;
        Vector3 place;                           // its own spot round the group's destination
        float cooldown, backOff, pace, yawSpeed, nextFloor;
        float steer, steerLeft, sideLeft;        // the way round something, and how long it keeps to it
        float walked, checkLeft;
        Vector3 checkedAt;
        float ground;     // the height its feet belong at: whole, or half a block on a half block
        bool growled, hunted;
        float voiceLeft;
        double attackBegan = -1;                 // copies: the host time its attack began (-1: none)

        /// <summary>For the picture and the sounds, in every game: warning, lying down, after somebody.</summary>
        public bool Warning { get; private set; }
        public bool Resting { get; private set; }
        public bool Hunting { get; private set; }
        public byte Flags => (byte)((Running ? 1 : 0) | (Warning ? 2 : 0) | (Resting ? 4 : 0) | (Hunting ? 8 : 0));
        /// <summary>Seconds it has wanted to move without getting anywhere.</summary>
        public float Stuck { get; private set; }
        /// <summary>At its spot (a walk), or on its side of the player (a pack).</summary>
        public bool Arrived { get; private set; }
        public bool InPlace { get; private set; }
        /// <summary>Pack: which side of the player is its own, in degrees.</summary>
        internal float Side;
        internal WildlifeGroup Group => group;
        /// <summary>It is busy with somebody. Until then it notices people this far away.</summary>
        public bool Aware => group != null ? group.Alert : nest != null && nest.Mood != SpiderMood.Calm;
        public float NoticeRange => group != null ? group.NoticeRange : nest != null ? nest.NoticeRange(this) : 0f;
        /// <summary>Its health when nothing has hit it.</summary>
        public int Full => Spider == SpiderKind.Scout ? CombatSettings.ScoutHealth : Spider != SpiderKind.None ? CombatSettings.SpiderHealth : Polar ? CombatSettings.PolarBearHealth : Bear ? CombatSettings.BearHealth : Dire ? CombatSettings.DireWolfHealth : CombatSettings.WolfHealth;
        internal void SetPlace(Vector3 at) { place = at; Arrived = false; Stuck = 0f; }
        internal void SetHealth(int value) => Health = Mathf.Clamp(value, 1, Full);

        public static WildAnimal Spawn(WildlifeGroup group, Vector3 feet, bool fish = false)
        {
            var a = new GameObject(fish ? "Copperfin" : group.Polar ? "Polar bear" : group.Bear ? "Brown bear" : group.Dire ? "Dire wolf" : group.Pack ? "Pack wolf" : "Lone wolf").AddComponent<WildAnimal>();
            a.group = group;
            group.Members.Add(a);
            a.Bear = group.Bear;
            a.Health = a.Full;
            a.ground = Mathf.Round(feet.y * 2f) / 2f;
            a.transform.SetPositionAndRotation(feet, Quaternion.Euler(0, Random.Range(0f,360f), 0));
            if (fish) { a.Health = 4; a.Fish = new PondFish(a.transform); }
            else a.model = new WildlifeModel(a.transform, a.Bear, a.Dire, a.Polar);
            if (a.Dire) a.Smoke();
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
            var a = new GameObject(kind == SpiderKind.Weaver ? "Web spider" : kind == SpiderKind.Scout ? "Hunting spider" : "Cave spider").AddComponent<WildAnimal>();
            a.transform.SetPositionAndRotation(at, turn);
            a.Spider = kind;
            a.Health = a.Full;
            a.spiderModel = new SpiderModel(a.transform, kind);
            return a;
        }

        void OnEnable() => All.Add(this);
        void OnDisable()
        {
            All.Remove(this);
            group?.Members.Remove(this);
            nest?.Remove(this);
        }

        public static WildAnimal SpawnRemote(int id, bool bear, Vector3 feet, SpiderKind spider = SpiderKind.None, bool fish = false, bool dire = false, bool polar = false)
        {
            var a = spider != SpiderKind.None ? NewSpider(spider, feet, Quaternion.identity) : Spawn(new WildlifeGroup(bear, false, polar) { Dire = dire }, feet, fish);
            a.path = new Interp();
            a.NetId = id;
            return a;
        }

        /// <summary>An actor behind the title menu takes its pose at once.</summary>
        internal void Settle(float dt) => model?.Pose(0f, false, 0f, Warning, Resting, false, dt);

        public void ApplyRemote(double time, Vector3 feet, float yaw, byte flags, byte health, byte attack)
        {
            path.Add(time, feet, yaw);
            Show(flags);
            Health = health;
            HearAttack(time, attack / 255f);
        }

        /// <summary>Bits fly off it: red, green for a spider.</summary>
        public void Splat(bool dead)
        {
            if (Fish != null) return;
            HitSplat.Show(transform.position + transform.up * (Spider != SpiderKind.None ? .45f : Bear ? 1.1f * Size : .7f), Spider != SpiderKind.None ? HitSplat.Green : HitSplat.Red, dead);
        }

        // Copies draw the attack at the moment it belongs to (RenderTime), as the hit itself is, so you can judge your dash.
        void HearAttack(double time, float attack)
        {
            Attack = attack;
            if (attack > 0f) attackBegan = time - attack * AttackSeconds;
        }

        float ShownAttack
        {
            get
            {
                float at = attackBegan < 0 ? 0f : (float)((NetClient.RenderTime - attackBegan) / AttackSeconds);
                return at > 0f && at < 1f ? at : 0f;
            }
        }

        void Show(int flags)
        {
            Running = (flags & 1) != 0;
            Warning = (flags & 2) != 0;
            Resting = (flags & 4) != 0;
            Hunting = (flags & 8) != 0;
        }

        /// <summary>A spider's update: it needs its whole turn, not only a compass direction.</summary>
        public void ApplyRemoteSpider(double time, Vector3 at, Quaternion turn, byte flags, byte health, byte attack)
        {
            path.Add(time, at, 0f, turn);
            Running = (flags & 1) != 0;
            Flying = (flags & 2) != 0;
            Rearing = (flags & 4) != 0;
            Crouching = (flags & 8) != 0;
            if (health < Health) spiderModel.Flinch();
            Health = health;
            HearAttack(time, attack / 255f);
        }

        /// <summary>A spider's voice, heard in every game near it.</summary>
        public void Cry(SpiderCry cry)
        {
            SpiderSound.Play(cry, transform.position);
            NetServer.Instance?.MobEvent(NetServer.SpiderVoice, NetId, transform.position, new Vector3((int)cry, 0, 0));
        }

        /// <summary>It was hit (every game shows and hears its own).</summary>
        public void Flinch()
        {
            if (model == null) return;
            model.Flinch();
            Say(Bear ? WildCry.BearHurt : WildCry.WolfHurt);
        }

        // The same voices; a polar bear's is deeper and carries further.
        void Say(WildCry cry) => WildSound.Play(cry, transform.position + Vector3.up, Polar ? .78f : 1f, Polar ? 1.35f : 1f);

        /// <summary>How far away a joined friend is told about it. The larger animals are, or they would pop up in plain view.</summary>
        internal float NetRange => Spider == SpiderKind.None && !Dire ? Mathf.Max(NetServer.MobRange, WildlifeSettings.SeenFromAfar) : NetServer.MobRange;

        /// <summary>Leaves a body behind (each game shows its own).</summary>
        public void DropCorpse()
        {
            if (model != null)
            {
                WildCorpse.Drop(transform.position, transform.rotation, Bear, Dire, Polar);
                foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = false;   // a joined game hears a moment later that it is gone
                return;
            }
            var push = Brain != null && Brain.Body.Air ? Brain.Body.Velocity * .5f : transform.up * 1.5f;
            SpiderCorpse.Drop(transform.position, transform.rotation, Spider, push);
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
                spiderModel.Pose(VoxelWorld.Instance, ShownAttack, Rearing, Flying, false, Time.deltaTime, Crouching);
                return;
            }
            path.Sample(NetClient.RenderTime, out var feet, out float yaw);
            Vector3 delta = feet - transform.position;
            delta.y = 0;
            float turned = Mathf.DeltaAngle(transform.eulerAngles.y, yaw);
            transform.SetPositionAndRotation(feet, Quaternion.Euler(0, yaw, 0));
            if (Fish != null) { Fish.Pose(Time.deltaTime); return; }
            Show(VoxelWorld.Instance, delta.magnitude, turned, ShownAttack, Time.deltaTime);
        }

        public void Hurt(int damage)
        {
            if (Health <= 0 || !Net.IsAuthority) return;
            Health = Mathf.Max(0, Health - damage);
            Splat(Health == 0);
            if (Brain != null)
            {
                nest.Hurt(this, Time.time);
                NetServer.Instance?.MobEvent(Health > 0 ? MobEv.Hurt : MobEv.Died, NetId, transform.position, Vector3.zero);
                if (Health > 0) { Brain.Knock(NearestPlayer()); spiderModel.Flinch(); }
                else DropCorpse();
            }
            else if (Fish == null)
            {
                NetServer.Instance?.MobEvent(Health > 0 ? MobEv.Hurt : MobEv.Died, NetId, transform.position, Vector3.zero, NetRange);
                group.Provoked(this, Health == 0, Time.time);
                if (Health > 0) Flinch(); else DropCorpse();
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

        internal void PoseForTest(VoxelWorld world, bool rearing, float attack, float dt, bool crouch = false) => spiderModel.Pose(world, attack, rearing, Brain != null && Brain.Body.Air, false, dt, crouch);

        // Two local boxes keep shots above a wolf's back and beside the muzzle from counting.
        public float RayHit(Vector3 origin, Vector3 direction)
        {
            Vector3 p = transform.InverseTransformPoint(origin), d = transform.InverseTransformVector(direction);   // (a dire wolf is drawn larger)
            if (Fish != null) return Combat.RayBox(p,d,new Vector3(-.2f,-.2f,-.46f),new Vector3(.2f,.2f,.46f));
            if (spiderModel != null)
            {
                // The little one gets a slightly roomier box than it looks: it is hard enough to hit.
                float k = Spider == SpiderKind.Scout ? .78f : 1f;
                float front = Combat.RayBox(p,d,new Vector3(-.3f,.14f,-.2f) * k,new Vector3(.3f,.68f,.69f) * k);
                float rear = Combat.RayBox(p,d,new Vector3(-.4f,.18f,-.97f) * k,new Vector3(.4f,Weaver ? 1.16f : .83f,-.1f) * k);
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
            var start = spiderModel != null ? transform.position + transform.up * (.46f * SpiderModel.SizeOf(Spider)) : transform.position + Vector3.up * (Fish != null ? 0f : Bear ? 1.3f * Size : .96f);
            Vector3 delta = eye - start;
            int steps = Mathf.CeilToInt(delta.magnitude / .35f);
            for (int i = 1; i < steps; i++)
            {
                var cell = Vector3Int.FloorToInt(start + delta * (i / (float)steps));
                if (!world.TryGetBlock(cell.x, cell.y, cell.z, out var b) || BlockInfo.IsSolid(b)) return false;
            }
            return true;
        }

        public void Tick(VoxelWorld world, float dt)
        {
            if (Health == 0) return;
            if (Brain != null)
            {
                Brain.Tick(world, dt);
                Flying = Brain.Body.Air;
                Rearing = Brain.Rearing;
                Crouching = Brain.Crouching;
                transform.SetPositionAndRotation(Brain.Body.DrawnPoint, Brain.Body.DrawnTurn);
                spiderModel.Pose(world, Attack, Rearing, Flying, false, dt, Crouching);
                if (Brain.Body.Drowned) { Health = 0; Destroy(gameObject); }
                return;
            }
            Beast(world, Mathf.Min(dt, .1f));
        }

        // ---- bears and wolves ----------------------------------------------------------------------------------------

        const float MaxRise = 1.35f;
        float Reach => Blow.Start;
        float Girth => Bear ? .8f * Size : .48f;
        float Half => Bear ? .59f * Size : .28f;        // half the width of the ground it needs
        int Tall => Polar ? 3 : 2;

        void Beast(VoxelWorld world, float dt)
        {
            Vector3 p = transform.position;
            var mood = group.Mood;
            Vector3 to = group.Alert ? group.Target.Feet - p : group.Destination + place - p;
            float rise = Mathf.Abs(to.y);
            to.y = 0f;
            float distance = to.magnitude;
            Vector3 toPlayer = to, wish = Vector3.zero, face = Vector3.zero;
            bool engage = false, run = false;
            cooldown -= dt;
            backOff -= dt;

            switch (mood)
            {
                case WildMood.Walk:
                    if (distance < .55f || Stuck > 3f) Arrived = true;
                    if (!Arrived) wish = to / distance;
                    break;
                case WildMood.Warn:
                    face = to;
                    break;
                case WildMood.Flee:
                    wish = distance < .01f ? transform.forward : -to / distance;
                    run = true;
                    break;
                case WildMood.Attack:
                    run = true;
                    face = to;
                    engage = distance < Reach && rise < MaxRise;
                    if (group.Pack && !engage && (!group.Closing || backOff > 0f)) to = Around(p, distance, dt);
                    else if (engage && distance <= Reach - .35f || distance < .05f) to = Vector3.zero;
                    if (to.sqrMagnitude > .09f) wish = to.normalized;
                    break;
            }

            // Room for each other, also when they stand still.
            Vector3 push = Vector3.zero;
            foreach (var o in All)
            {
                if (o == this || o.model == null) continue;
                var away = p - o.transform.position;
                float room = Girth + o.Girth + .12f, d = new Vector2(away.x, away.z).magnitude;
                if (Mathf.Abs(away.y) > 2f || d >= room) continue;
                away.y = 0f;
                push += (d < .01f ? Quaternion.Euler(0f, Side, 0f) * Vector3.right : away / d) * (room - d) / room;
            }
            if (wish != Vector3.zero) { wish += push * 2.2f; wish = wish.sqrMagnitude < .01f ? Vector3.zero : wish.normalized; }
            else if (push.sqrMagnitude > .02f && !engage && mood != WildMood.Rest && mood != WildMood.Warn) { wish = push.normalized; run = false; }

            Vector3 way = wish == Vector3.zero ? Vector3.zero : Steer(world, p, wish, dt);
            if (way != Vector3.zero) face = way;
            if (Bear && Attack > .36f && Attack < .62f) face = Vector3.zero;   // the paw is coming down: it no longer turns after you

            // Turn with a soft start and stop.
            float before = transform.eulerAngles.y, yaw = before;
            if (face.sqrMagnitude > .001f)
                yaw = Mathf.SmoothDampAngle(before, Quaternion.LookRotation(face).eulerAngles.y, ref yawSpeed, run ? .07f : .22f, run ? 520f : 170f, dt);
            else yawSpeed = 0f;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            Bite(world, p, toPlayer, distance, engage, dt);

            // Speed up, slow down, and slower through a sharp turn.
            float along = way == Vector3.zero ? 0f : Mathf.Clamp01((Vector3.Dot(transform.forward, way) - .45f) / .4f);
            float top = run ? (Polar ? WildlifeSettings.PolarRun : Bear ? WildlifeSettings.BearRun : WildlifeSettings.WolfRun) : (Polar ? WildlifeSettings.PolarWalk : Bear ? WildlifeSettings.BearWalk : WildlifeSettings.WolfWalk);
            if (backOff > 0f && run) top *= .55f;
            pace = Mathf.MoveTowards(pace, (Attack > 0f && Bear ? .3f : 1f) * top * along, dt * (run ? 22f : 5f));
            float travelled = 0f;
            if (pace > .02f)
            {
                var next = p + transform.forward * Mathf.Min(.3f, pace * dt);
                if (!Crowded(p, next) && Step(world, next, transform.forward, ground, out float floor))
                {
                    travelled = Vector3.Distance(next, p);
                    p = next;
                    ground = floor;
                }
                else { pace = 0f; steerLeft = 0f; }
            }
            // Drawing back for the blow it eases away a little, so that you see the paw or the crouch and not just a nose. Still well in reach.
            if (Attack > 0f && Attack < CombatSettings.Contact && distance < Blow.Reach - .3f)
            {
                var back = p - transform.forward * (Mathf.Min(Blow.Reach - .3f - distance, 1.3f * dt));
                if (!Crowded(p, back) && Step(world, back, -transform.forward, ground, out float under)) { p = back; ground = under; }
            }
            Progress(p, way != Vector3.zero && Attack <= 0f, travelled, top, dt);

            // The ground can change under it (somebody digs or builds).
            nextFloor -= dt;
            if (nextFloor <= 0f)
            {
                nextFloor = .25f;
                if (!Footing(world, p, Half, ground, 12, out float floor, out _)) { }
                else if (floor < ground) ground = floor;
            }
            p.y = Mathf.MoveTowards(p.y, ground, dt * 8f);
            transform.position = p;

            Running = run && pace > (Bear ? 2f : 2.4f);
            Warning = mood == WildMood.Warn;
            Resting = mood == WildMood.Rest;
            Hunting = mood == WildMood.Attack;
            Show(world, travelled, Mathf.DeltaAngle(before, yaw), Attack, dt);
        }

        // Along the ring to its own side of the player, never straight through the middle.
        Vector3 Around(Vector3 p, float distance, float dt)
        {
            float mine = group.Angle(p), left = Mathf.DeltaAngle(mine, Side), ring = WildlifeSettings.PackRing;
            InPlace = Mathf.Abs(left) < 22f && Mathf.Abs(distance - ring) < 1.6f;
            if (InPlace) return Vector3.zero;
            float next = mine + Mathf.Clamp(left, -40f, 40f);
            return new Vector3(group.Target.Feet.x + Mathf.Sin(next * Mathf.Deg2Rad) * ring - p.x, 0f, group.Target.Feet.z + Mathf.Cos(next * Mathf.Deg2Rad) * ring - p.z);
        }

        void Bite(VoxelWorld world, Vector3 p, Vector3 to, float distance, bool engage, float dt)
        {
            bool facing = Vector3.Dot(transform.forward, to.normalized) > .65f || distance < .35f;
            if (Attack > 0)
            {
                float old = Attack;
                Attack += dt / AttackSeconds;
                if (old < CombatSettings.Contact && Attack >= CombatSettings.Contact && facing)
                {
                    // Recheck at contact so a last-moment dodge or disconnect is respected.
                    foreach (var who in WorldPlayers.All())
                    {
                        if (who.Remote != group.Target.Remote || who.Ignored) continue;
                        var delta = who.Feet - p;
                        if (Mathf.Abs(delta.y) < MaxRise && delta.x*delta.x + delta.z*delta.z < Blow.Reach*Blow.Reach && CanSee(world, who.Eye) &&
                            WorldPlayers.Hit(who, Blow.Damage, p, Blow.Push, 0f, Blow.Windup, Blow.Pierce)) group.Contact(Time.time);
                        break;
                    }
                }
                if (Attack >= 1)
                {
                    Attack = 0;
                    if (group.Pack && group.Members.Count > 1) backOff = Random.Range(.5f, 1.1f);   // makes room for the next one
                }
            }
            else if (engage && facing && cooldown <= 0 && CanSee(world, group.Target.Eye))
            {
                Attack = .001f;
                cooldown = Blow.Every;
                Say(Bear ? WildCry.BearGrowl : WildCry.WolfGrowl);
            }
        }

        // Would this step push into another one? Walking apart is always allowed.
        bool Crowded(Vector3 from, Vector3 to)
        {
            foreach (var o in All)
            {
                if (o == this || o.model == null) continue;
                var at = o.transform.position;
                if (Mathf.Abs(at.y - from.y) > 2f) continue;
                float room = (Girth + o.Girth) * .82f, a = (at.x - from.x) * (at.x - from.x) + (at.z - from.z) * (at.z - from.z), b = (at.x - to.x) * (at.x - to.x) + (at.z - to.z) * (at.z - to.z);
                if (b < room * room && b < a) return true;
            }
            return false;
        }

        // Straight there if the next bit is open, else the smallest way round, and it keeps to the side it chose.
        Vector3 Steer(VoxelWorld world, Vector3 p, Vector3 wish, float dt)
        {
            sideLeft -= dt;
            steerLeft -= dt;
            if (steerLeft > 0f) return Quaternion.Euler(0f, steer, 0f) * wish;
            steerLeft = .12f;
            if (Open(world, p, wish)) { steer = 0f; return wish; }
            float side = sideLeft > 0f && steer != 0f ? Mathf.Sign(steer) : Random.value < .5f ? -1f : 1f;
            for (int a = 30; a <= 150; a += 30)
                for (int s = 0; s < 2; s++)
                {
                    float angle = a * (s == 0 ? side : -side);
                    if (!Open(world, p, Quaternion.Euler(0f, angle, 0f) * wish)) continue;
                    steer = angle;
                    steerLeft = .3f;
                    sideLeft = 2f;
                    return Quaternion.Euler(0f, angle, 0f) * wish;
                }
            return wish;
        }

        bool Open(VoxelWorld world, Vector3 p, Vector3 way)
        {
            float level = ground;
            float stride = Bear ? .7f * Size : .5f;
            for (int i = 1; i <= 2; i++)
                if (!Step(world, p + way * (stride * i), way, level, out level)) return false;
            return true;
        }

        // Wants to move and gets nowhere: try another way, and let the group know.
        void Progress(Vector3 p, bool wants, float travelled, float top, float dt)
        {
            if (!wants) { if (group.Mood != WildMood.Walk) Stuck = 0f; walked = 0f; checkLeft = 1f; checkedAt = p; return; }
            walked += travelled;
            checkLeft -= dt;
            if (checkLeft > 0f) return;
            checkLeft = 1f;
            var gone = p - checkedAt;
            gone.y = 0f;
            checkedAt = p;
            if (gone.magnitude > top * .22f) { Stuck = 0f; return; }
            Stuck += 1f;
            steer = (Random.value < .5f ? -1f : 1f) * Random.Range(80f, 160f);
            steerLeft = .7f;
        }

        // The highest ground under it. 'open' is false over water, a drop or a fence.
        static bool Footing(VoxelWorld world, Vector3 at, float r, float from, int depth, out float floor, out bool open)
        {
            floor = float.MinValue;
            open = true;
            int cell = Mathf.CeilToInt(from - .01f);
            for (int x = Mathf.FloorToInt(at.x-r); x <= Mathf.FloorToInt(at.x+r); x++)
                for (int z = Mathf.FloorToInt(at.z-r); z <= Mathf.FloorToInt(at.z+r); z++)
                {
                    // Never query a missing chunk through a generating accessor.
                    if (!world.TryGetBlock(x, cell, z, out var b) || BlockInfo.IsLiquid(b) ||
                        !NatureGround.TryGround(world, x, z, cell, depth, out float top)) { open = false; continue; }
                    if (NatureGround.IsFence(world, x, Mathf.CeilToInt(top) - 1, z)) open = false;
                    floor = Mathf.Max(floor, top);
                }
            return floor != float.MinValue;
        }

        /// <summary>Dry, open ground there, not much higher or lower than here.</summary>
        internal bool CanStand(VoxelWorld world, Vector3 at, out Vector3 feet)
        {
            feet = new Vector3(Mathf.Floor(at.x) + .5f, 0f, Mathf.Floor(at.z) + .5f);
            for (int up = 4; up >= -4; up--)
            {
                if (!Footing(world, feet, Half, Mathf.Ceil(ground) + up, 1, out float floor, out bool open) || !open || !Clear(world, feet, floor, Half, Tall)) continue;
                feet.y = floor;
                return true;
            }
            return false;
        }

        /// <summary>Room for a wolf to stand at this spot, on a floor at most two blocks higher or lower than 'level'.</summary>
        internal static bool FitsWolf(VoxelWorld world, Vector3 at, float level, out Vector3 feet)
        {
            feet = new Vector3(Mathf.Floor(at.x) + .5f, 0f, Mathf.Floor(at.z) + .5f);
            for (int k = 0; k < 5; k++)
            {
                int up = (k + 1) / 2 * (k % 2 == 0 ? 1 : -1);
                if (!Footing(world, feet, .28f, Mathf.Ceil(level) + up, 1, out float floor, out bool open) || !open || !Clear(world, feet, floor, .28f)) continue;
                feet.y = floor;
                return true;
            }
            return false;
        }

        /// <summary>It comes and goes in a puff of its master's magic.</summary>
        internal void Smoke() => Spark.Burst(transform.position + Vector3.up * .6f, GoblinLook.Wild, 24, 3f);

        internal WildlifeModel Model => model;
        internal bool Flinching => model != null && model.Flinching;

        // Dry, single-block steps. Check the full width before moving.
        bool Step(VoxelWorld world, Vector3 next, Vector3 way, float from, out float floor)
        {
            float r = Half;
            if (!Footing(world, next, r, from, 2, out floor, out bool open) || !open || floor - from > 1.05f) { floor = from; return false; }   // a block up at most: not a block and a half, from a half block onto a whole one
            if (!Clear(world, next, floor, r, Tall)) return false;
            // The muzzle can pass over a one-block step before the feet reach it.
            return Clear(world, next + way * (Bear ? 1.36f * Size : .86f), floor + 1, Bear ? .21f * Size : .14f, Tall - 1);
        }

        // ---- the picture and the voice, the same in every game --------------------------------------------------------

        void Show(VoxelWorld world, float travelled, float turned, float attack, float dt)
        {
            if (model.Ground == null && world != null) model.Ground = at => GroundUnder(world, at);
            // Turning on the spot takes little steps too.
            model.Pose(travelled + Mathf.Abs(turned) * Mathf.Deg2Rad * (Bear ? .5f : .34f), Running, attack, Warning, Resting, Hunting, dt);

            voiceLeft -= dt;
            if (Warning && (!growled || voiceLeft <= 0f)) { voiceLeft = 2.4f; Say(WildCry.BearGrowl); }
            if (Hunting && !hunted) { voiceLeft = 3f; Say(Bear ? WildCry.BearRoar : WildCry.WolfGrowl); }
            growled = Warning;
            hunted = Hunting;
        }

        // The top of the ground there, at most a block higher or lower than the animal.
        static float GroundUnder(VoxelWorld world, Vector3 at)
        {
            if (world == null) return at.y;
            int x = Mathf.FloorToInt(at.x), z = Mathf.FloorToInt(at.z), y = Mathf.FloorToInt(at.y + .02f);
            bool Solid(int h) => world.TryGetBlock(x, h, z, out var b) && BlockInfo.IsSolid(b) && !NatureGround.IsFoliage(b);
            if (Solid(y) && Solid(y + 1)) return at.y;   // a wall or a trunk, not a step
            for (int i = 0; i >= -3; i--) if (Solid(y + i)) return y + i + (world.TryGetBlock(x, y + i, z, out var top) ? HalfBlocks.Fill(top) : 1f);
            return at.y;
        }

        static bool Clear(VoxelWorld world, Vector3 p, float floor, float radius, int height = 2)
        {
            int y = Mathf.CeilToInt(floor);
            for (int x = Mathf.FloorToInt(p.x-radius); x <= Mathf.FloorToInt(p.x+radius); x++)
                for (int z = Mathf.FloorToInt(p.z-radius); z <= Mathf.FloorToInt(p.z+radius); z++)
                    for (int i = y; i < y + height; i++)
                        if (!world.TryGetBlock(x,i,z,out var b) || BlockInfo.IsSolid(b) || BlockInfo.IsLiquid(b) || b == BlockType.Fire) return false;
            return true;
        }
    }
}
