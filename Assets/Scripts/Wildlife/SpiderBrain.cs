using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>How a spider likes to come at you.</summary>
    public enum SpiderWay : byte { Floor, LeftWall, Ceiling, RightWall }

    /// <summary>What one spider does. The nest decides when; SpiderMover carries it over the blocks.</summary>
    public sealed class SpiderBrain
    {
        public enum Doing : byte { Rest, Scout, Startled, RunHome, Waking, Hunt, GoHome, Watching }

        /// <summary>A web spider: from lifting its abdomen to the end of the shot.</summary>
        public const float WebSeconds = 1.1f;
        const float Run = 6.1f, Calm = 1.6f, Flee = 6.7f, Elbow = 1.35f, WebReach = 9f;

        public readonly SpiderMover Body = new SpiderMover();
        public Doing State { get; private set; }
        public SpiderWay Way { get; private set; }
        public bool Waking => State == Doing.Waking;
        /// <summary>One of the few that are going in to bite (Score: smaller is keener).</summary>
        public bool Closing { get; private set; }
        public float Score { get; private set; } = 99f;
        /// <summary>Low on its legs, about to jump from far off (CombatSettings.PounceCrouch).</summary>
        public bool Crouching => crouchUntil > 0f;
        /// <summary>In the air on a long leap; and how many it has made (tests).</summary>
        public bool Pounced { get; private set; }
        public int Pounces { get; private set; }
        public bool Rearing => Pounced && Body.Air || State == Doing.Startled || State == Doing.Waking && now > rearAt || State == Doing.Watching && peeking;
        /// <summary>How many times it had to be freed after getting nowhere (tests).</summary>
        public int Stuck { get; private set; }
        public static bool Trace;                   // tests: say why

        readonly WildAnimal me;
        readonly SpiderNest nest;
        readonly bool weaver;
        readonly List<SurfaceNode> route = new List<SurfaceNode>();
        SurfaceNode rest;
        int at, seed, sorry;
        float now, until, rearAt, stateAt, nextPath, nextAim, cooldown, leapAt, circle, circleUntil, coolOff, checkAt;
        float crouchUntil, pounceAt, restUntil;
        bool walking, pounce, reached;
        Vector3 aim, checkFrom, goal, wish, look;

        public SpiderBrain(WildAnimal me, SpiderNest nest, SurfaceNode at, bool weaver)
        {
            this.me = me; this.nest = nest; this.weaver = weaver;
            rest = at;
            seed = Random.Range(0, 1 << 20);
            circle = Random.value < .5f ? -1f : 1f;
            now = Time.time;
            var forward = Random.onUnitSphere;
            Body.Place(at, forward);
            Set(Doing.Rest);
            until = now + Random.Range(1f, 7f);
        }

        void Set(Doing d)
        {
            State = d;
            stateAt = now;
            route.Clear();
            at = 0;
            nextPath = 0f;
            Closing = false;
            Score = 99f;
            sorry = 0;
            crouchUntil = 0f;
        }

        public void GoScouting() { now = Time.time; Set(Doing.Scout); until = now + Random.Range(.5f, 2f); walking = false; scared = false; trail.Clear(); trail.Add(nest.Home.Point); }

        // The way it went out, a mark every few blocks, with the loops cut off: the way home however far it has got.
        readonly List<Vector3> trail = new List<Vector3>();
        void Breadcrumb()
        {
            var p = Body.Point;
            for (int i = 0; i < trail.Count; i++)
                if ((trail[i] - p).sqrMagnitude < 16f) { trail.RemoveRange(i + 1, trail.Count - i - 1); return; }
            trail.Add(p);
        }
        float fleeBest, fleeAt;
        public void GoHome() { now = Time.time; Set(Doing.GoHome); }

        /// <summary>The scout sees a player: a start, a curious look (Watching), then home.</summary>
        public void Spot(WorldPlayer who)
        {
            now = Time.time;
            if (State == Doing.RunHome || State == Doing.Startled || State == Doing.Watching) return;
            scared = false;
            Set(Doing.Startled);
            until = now + .55f;
            me.Cry(SpiderCry.Hiss);
        }

        /// <summary>Hurt while it was looking: no more curiosity.</summary>
        public void Alarmed()
        {
            now = Time.time;
            if (State == Doing.Watching) Bolt();
            else scared = true;
        }

        void Bolt()
        {
            Set(Doing.RunHome);
            fleeBest = float.MaxValue;
            fleeAt = now;
            me.Cry(SpiderCry.Hiss);
        }

        public void Wake(float wait, SpiderWay way)
        {
            now = Time.time;
            Way = weaver && way == SpiderWay.Floor ? SpiderWay.Ceiling : way;
            Set(Doing.Waking);
            rearAt = now + wait * .4f;
            until = now + wait + .3f;
            leapAt = until + Random.Range(.4f, 1.6f);
            pounceAt = until + Random.Range(0f, .8f);
            cooldown = Random.Range(0f, .5f);
            if (Random.value < .45f) me.Cry(SpiderCry.Screech);
        }

        /// <summary>Hit by a player: a push that takes it off a wall or the ceiling.</summary>
        public void Knock(Vector3 from)
        {
            // In the middle of its bite it holds on: get away, or kill it.
            if (!weaver && me.Attack > 0f && me.Attack < CombatSettings.Contact && Body.Face == SpiderGrid.Floor && !Body.Air) return;
            var away = Body.Point - from;
            away.y = 0f;
            away = away.sqrMagnitude > .01f ? away.normalized : Vector3.forward;
            Body.Launch(Body.Up * (Body.Face == SpiderGrid.Floor ? 3.2f : 2f) + away * 3f);
            me.Attack = 0f;
            pounce = Pounced = false;
            crouchUntil = 0f;
            coolOff = Time.time + .15f;
        }

        public void Tick(VoxelWorld world, float dt)
        {
            now = Time.time;
            wish = look = Vector3.zero;
            cooldown -= dt;
            me.Running = State == Doing.RunHome || State == Doing.Hunt;
            if (!Body.Air)
            {
                pounce = false;
                if (Pounced) { Pounced = false; restUntil = now + CombatSettings.PounceRest; }
                switch (State)
                {
                    case Doing.Rest: Resting(world); break;
                    case Doing.Scout: Scouting(world); break;
                    case Doing.Startled:
                        look = nest.LastSeen - Body.Point;
                        if (now < until) break;
                        // A hunting spider with a family behind it is curious: it has a good look before it goes to tell them.
                        if (scared || nest.Members.Count < 2) { Bolt(); break; }
                        Set(Doing.Watching);
                        watchUntil = now + Random.Range(SpiderNest.WatchMin, SpiderNest.WatchMax);
                        walking = false; peeking = true;
                        moveUntil = now + Random.Range(.6f, 1.2f);
                        break;
                    case Doing.Watching: Watching(world); break;
                    case Doing.RunHome: Fleeing(world); break;
                    case Doing.Waking:
                        look = nest.LastSeen - Body.Point;
                        if (now > until) { Set(Doing.Hunt); checkAt = now + .8f; checkFrom = Body.Point; }
                        break;
                    case Doing.Hunt: Hunting(world, dt); break;
                    case Doing.GoHome:
                        if (!Travel(world, rest.Point, Calm * 2f, 6000, SpiderTaste.Home(seed))) break;
                        // A long way back from a hunt takes more than one route.
                        if ((Body.Point - rest.Point).sqrMagnitude < 64f || now - stateAt > 60f) { Set(Doing.Rest); until = now + Random.Range(2f, 8f); }
                        else nextPath = Mathf.Min(nextPath, now + .5f);
                        break;
                }
                KeepApart();
                Unstick();
            }
            else if (pounce) Pouncing();
            if (State != Doing.Hunt || Body.Air && !weaver) me.Attack = 0f;
            Body.Tick(world, wish, look, dt);
        }

        // ---- curious -------------------------------------------------------------------------------------------------

        bool scared, peeking;
        float watchUntil, moveUntil;

        // Creeps nearer, stops, stares (now and then up on its hind legs), tries another side. Come at it and it is off.
        void Watching(VoxelWorld world)
        {
            var seen = nest.LastSeen;
            var to = seen - Body.Point;
            look = to;
            if (now > watchUntil || to.sqrMagnitude < SpiderNest.TooNear * SpiderNest.TooNear) { Bolt(); return; }
            if (walking)
            {
                if (Travel(world, goal, Calm * 1.5f, 2000, SpiderTaste.Home(seed)) || now > moveUntil || to.magnitude < SpiderNest.WatchFrom - 1f)
                { walking = false; peeking = Random.value < .5f; moveUntil = now + Random.Range(.5f, 1.3f); }
                return;
            }
            if (now < moveUntil) return;
            var away = -to;
            away.y = 0f;
            float far = away.magnitude;
            if (far < .1f) return;
            float keep = Mathf.Clamp(far - 3f, SpiderNest.WatchFrom, 12f);
            var want = seen + Quaternion.Euler(0f, Random.Range(-50f, 50f), 0f) * (away / far) * keep + Vector3.up * Random.Range(0f, 3f);
            moveUntil = now + .4f;
            if (!SpiderGrid.Nearest(world, want, 2, out var spot) || (spot.Point - seen).magnitude < SpiderNest.TooNear + 1f) return;
            Breadcrumb();
            goal = spot.Point;
            walking = true; peeking = false;
            route.Clear(); at = 0; nextPath = 0f;
            moveUntil = now + 2.5f;
        }

        // ---- at home and on patrol -----------------------------------------------------------------------------------

        void Resting(VoxelWorld world)
        {
            if (walking)
            {
                if (Travel(world, goal, Calm * .8f, 500, SpiderTaste.Home(seed)) || now - stateAt > 9f)
                { Set(Doing.Rest); walking = false; until = now + Random.Range(3f, 10f); }
                return;
            }
            if (now < until || rest.Same(nest.Home)) return;     // the one on the nest keeps watch there
            // Now and then a spider moves to another spot in the nest.
            var spot = nest.AnyRest();
            foreach (var a in nest.Members)
                if (a != me && (a.transform.position - spot.Point).sqrMagnitude < 2f) { until = now + 1f; return; }
            rest = spot;
            goal = spot.Point;
            Set(Doing.Rest);
            walking = true;
        }

        void Scouting(VoxelWorld world)
        {
            Breadcrumb();
            if (walking)
            {
                if (Travel(world, goal, Calm * 1.7f, 3000, SpiderTaste.Home(seed)) || now - stateAt > 22f)
                { Set(Doing.Scout); walking = false; until = now + Random.Range(.5f, 1.6f); circle = Random.value < .5f ? -1 : 1; }
                return;
            }
            var players = WorldPlayers.All();
            // Curious: somebody about, even out of sight (it hears them, less if they sneak), draws it.
            Vector3 sensed = default;
            float nearest = float.MaxValue;
            if (nest.Members.Count > 1)
                foreach (var p in players)
                {
                    if (p.Ignored) continue;
                    float d = (p.Feet - Body.Point).magnitude;
                    if (d < SpiderNest.SenseRange * p.SeenFrom && d < nearest) { nearest = d; sensed = p.Feet; }
                }
            bool senses = nearest < float.MaxValue;
            // Looks round before it goes on; towards them, when it hears somebody.
            look = senses ? sensed - Body.Point : Quaternion.AngleAxis(circle * 50f * Time.deltaTime, Body.Up) * Body.Forward;
            if (senses) until = Mathf.Min(until, stateAt + .8f);
            if (now < until) return;
            // On from where it is, further and further out (RoamRange from home at most), more often than not towards a player.
            float best = float.MaxValue;
            bool found = false;
            for (int i = 0; i < (senses ? 14 : 8); i++)
            {
                var way = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(10f, 22f);
                way.y = Random.Range(-5f, 8f);
                if (!SpiderGrid.Nearest(world, Body.Point + way, 2, out var spot)) continue;
                float gone = (spot.Point - nest.Home.Point).magnitude;
                if (gone > SpiderNest.RoamRange || !world.IsStreamed(spot.Cell.x / Chunk.S, spot.Cell.z / Chunk.S)) continue;
                float score = Random.Range(0f, 14f) + (senses ? (spot.Point - sensed).magnitude * 1.5f : Mathf.Min(WorldPlayers.Nearest(players, spot.Point), 90f) * .5f)
                    - gone * .2f + (spot.Face == SpiderGrid.Floor ? 4f : 0f);
                if (score >= best) continue;
                best = score; goal = spot.Point; found = true;
            }
            if (!found) goal = nest.Home.Point;      // at the very end of its range: back in
            Set(Doing.Scout);
            walking = true;
        }

        void Fleeing(VoxelWorld world)
        {
            var t = SpiderTaste.Even(seed);
            t.Shy = true;
            t.ShyOf = nest.LastSeen;
            var home = nest.Home.Point;
            float left = (Body.Point - home).magnitude;
            if (left < fleeBest - 2f) { fleeBest = left; fleeAt = now; }
            // Home, or cut off from it for good: it shouts from where it is.
            if (left < 3f || now - fleeAt > 12f || now - stateAt > 45f) { me.Cry(SpiderCry.Screech); nest.Raise(nest.Target, now); return; }
            // Back the way it came: the mark nearest home that is close enough to find a way to.
            int mark = trail.FindIndex(p => (p - Body.Point).sqrMagnitude < 28f * 28f);
            if (mark > 0 && (trail[mark] - Body.Point).sqrMagnitude < 9f) { trail.RemoveRange(mark, trail.Count - mark); nextPath = 0f; return; }
            var to = mark > 0 ? trail[mark] : home;
            if (Travel(world, to, Flee, 6000, t)) nextPath = Mathf.Min(nextPath, now + .3f);
        }

        // ---- the hunt ------------------------------------------------------------------------------------------------

        // Distance to the player's body, which stands 1.8 blocks tall.
        static Vector3 NearestOn(Vector3 feet, Vector3 p) => new Vector3(feet.x, Mathf.Clamp(p.y, feet.y + .25f, feet.y + 1.5f), feet.z);

        void Hunting(VoxelWorld world, float dt)
        {
            Vector3 chest = Body.Point + Body.Up * .4f, feet = nest.LastSeen;
            Vector3 to = NearestOn(feet, chest) - chest;
            float dist = to.magnitude;
            bool sees = nest.Sure && dist < 14f && me.CanSee(world, nest.Target.Eye);
            Closing = !weaver && sees && dist < 7f && now > coolOff;
            Score = dist + (Attacking ? -3f : 0f);
            if (now < restUntil) { look = to; return; }          // gets its legs under it again: your turn
            if (Crouching)
            {
                look = to;
                if (now < crouchUntil) return;
                crouchUntil = 0f;
                if (sees && LongLeap(world, feet, true)) return;
                pounceAt = now + 1f;
            }
            else if (sees && me.Spider == SpiderKind.Scout && now > pounceAt && dist > CombatSettings.PounceNear && dist < CombatSettings.PounceFar && Body.Face == SpiderGrid.Floor && !Attacking)
            {
                // Only if there is room to fly; otherwise it runs on and looks again soon.
                if (LongLeap(world, feet, false)) { crouchUntil = now + CombatSettings.PounceCrouch; look = to; route.Clear(); nextPath = 0f; me.Cry(SpiderCry.Hiss); return; }
                pounceAt = now + .3f;
            }

            if (Attacking)
            {
                float old = me.Attack;
                me.Attack += dt / (weaver ? WebSeconds : CombatSettings.ClockSeconds(CombatSettings.Spider));
                look = to;
                // Head up and forelegs back it still creeps after you, until it snaps.
                if (!weaver && dist > .9f && old < CombatSettings.Contact) wish = Vector3.ProjectOnPlane(to, Body.Up).normalized * Run * CombatSettings.SpiderPace;
                if (old < CombatSettings.Contact && me.Attack >= CombatSettings.Contact) Strike(world, chest);
                if (me.Attack >= 1f) me.Attack = 0f;
                return;
            }
            if (weaver) { Shooting(world, chest, to, dist, sees); return; }

            // Beside him, never inside him.
            var gap = Body.Point - feet;
            gap.y = 0f;
            if (sees && Body.Face == SpiderGrid.Floor && Mathf.Abs(Body.Point.y - feet.y) < 1.5f && gap.magnitude < Elbow)
            {
                look = to;
                wish = (gap.sqrMagnitude > .001f ? gap.normalized : -Body.Forward) * Mathf.Lerp(5.5f, 1f, gap.magnitude / Elbow);
                if (gap.magnitude < Elbow * .75f) return;
            }

            bool near = sees && dist < 4.5f;
            bool turn = near && now > coolOff && nest.MayClose(me, Score);
            if (turn && dist < CombatSettings.Spider.Start)
            {
                look = to;
                if (cooldown <= 0f && Vector3.Dot(Body.Forward, Vector3.ProjectOnPlane(to, Body.Up).normalized) > -.2f && nest.TakeBite(now)) { me.Attack = .001f; cooldown = CombatSettings.Spider.Every; me.Cry(SpiderCry.Hiss); }
                return;
            }
            if (sees && now > leapAt && TryLeap(world, chest, feet, dist, turn)) return;
            if (near && Straight(world, feet))
            {
                look = to;
                var flat = Vector3.ProjectOnPlane(to, Body.Up);
                if (turn) { wish = flat.normalized * Run; return; }
                // Waits its turn: runs sideways round the player, facing him, towards its own place in the ring.
                float keep = 2.8f + (seed & 3) * .2f;
                float off = Mathf.DeltaAngle(Mathf.Atan2(-flat.x, -flat.z) * Mathf.Rad2Deg, nest.Slot(me, now));
                if (Mathf.Abs(off) > 25f) circle = Mathf.Sign(off);
                float pace = Mathf.Lerp(.28f, .8f, Mathf.Abs(off) / 70f);
                wish = Vector3.Cross(Body.Up, -flat.normalized) * circle * Run * pace + flat.normalized * Mathf.Clamp((flat.magnitude - keep) * 3f, -4f, 4f);
                return;
            }
            Approach(world, feet);
        }

        bool Attacking => me.Attack > 0f;

        // The floor between here and there is one flat piece.
        bool Straight(VoxelWorld world, Vector3 feet) =>
            Body.Face == SpiderGrid.Floor && Mathf.Abs(feet.y - Body.Point.y) < 1.4f && Clear(world, Body.Point, new Vector3(feet.x, Body.Point.y, feet.z));

        void Approach(VoxelWorld world, Vector3 feet)
        {
            // He is not where he was: spread out and look around there.
            var to = nest.Sure ? feet : feet + Quaternion.Euler(0, seed % 360 + Mathf.Floor(now * .6f) * 97f, 0) * Vector3.forward * 4f;
            if ((to - goal).sqrMagnitude > 4f && now > nextPath - .3f) nextPath = 0f;
            goal = to;
            // From the far end of the hunting spider's range the search has to look further.
            int most = (to - Body.Point).sqrMagnitude > 24f * 24f ? 8000 : 2400;
            Travel(world, to, weaver ? Run * .88f : Run, most, HuntTaste(feet), Way == SpiderWay.Ceiling && !weaver && sorry == 0);
        }

        SpiderTaste HuntTaste(Vector3 feet)
        {
            var t = new SpiderTaste { Seed = seed, SideFrom = feet };
            var line = feet - nest.Home.Point;
            line.y = 0f;
            var right = line.sqrMagnitude > 1f ? Vector3.Cross(Vector3.up, line.normalized) : Vector3.zero;
            switch (Way)
            {
                case SpiderWay.Floor: t.Floor = 1f; t.Wall = 2.2f; t.Ceiling = 4f; break;
                case SpiderWay.LeftWall: t.Floor = 2.1f; t.Wall = 1f; t.Ceiling = 1.9f; t.SideDir = -right; break;
                case SpiderWay.RightWall: t.Floor = 2.1f; t.Wall = 1f; t.Ceiling = 1.9f; t.SideDir = right; break;
                default: t.Floor = 2.8f; t.Wall = 1.15f; t.Ceiling = 1f; break;
            }
            return t;
        }

        void Strike(VoxelWorld world, Vector3 chest)
        {
            foreach (var who in WorldPlayers.All())
            {
                if (who.Remote != nest.Target.Remote || who.Ignored) continue;
                // Checked again at contact, so a last-moment dodge counts.
                if (!me.CanSee(world, who.Eye)) return;
                if (weaver)
                {
                    if ((who.Feet - Body.Point).magnitude > WebReach + 1.5f) return;
                    var start = chest + Body.Up * .5f;
                    var target = who.Feet + Vector3.up;
                    SpiderWeb.Fire(start, target);
                    NetServer.Instance?.MobEvent(NetServer.WebShot, me.NetId, start, target);
                }
                else if ((NearestOn(who.Feet, chest) - chest).magnitude < CombatSettings.Spider.Reach)
                {
                    WorldPlayers.Hit(who, me.BiteDamage, Body.Point, CombatSettings.Spider.Push, 0f, CombatSettings.Spider.Windup);
                    coolOff = now + Random.Range(.3f, .8f);
                }
                return;
            }
        }

        /// <summary>From the floor a jump at him, from a wall a leap across, from the ceiling a drop on his head.</summary>
        bool TryLeap(VoxelWorld world, Vector3 chest, Vector3 feet, float dist, bool turn)
        {
            bool floor = Body.Face == SpiderGrid.Floor;
            if (!turn && floor || dist < 1.6f || dist > (floor ? 4.2f : 7f)) return false;
            float fall = chest.y - (feet.y + 1f);
            if (Body.Face == SpiderGrid.Ceiling && fall < .4f) return false;
            float t = Mathf.Clamp(dist / 9.5f, .22f, .6f);
            var target = feet + Vector3.up * .9f + Vector3.ClampMagnitude(new Vector3(TargetFlat.x, 0, TargetFlat.z), 5f) * t * .7f;
            var from = Body.Point + Body.Up * .4f;
            var v = (target - from) / t + Vector3.up * (SpiderMover.Gravity * t * .5f);
            if (Vector3.Dot(v, Body.Up) < .5f || v.magnitude > 15f) return false;
            // Nothing in the way of the curve.
            for (int i = 1; i < 8; i++)
            {
                float s = t * i / 8f;
                if (!SpiderGrid.Open(world, SpiderGrid.CellOf(from + v * s + Vector3.down * (SpiderMover.Gravity * s * s * .5f)))) return false;
            }
            Body.Launch(v);
            pounce = true;
            leaptAt = now;
            leapAt = now + Random.Range(2.2f, 4.5f);
            route.Clear();
            nextPath = 0f;
            me.Cry(SpiderCry.Hiss);
            return true;
        }

        /// <summary>From far off over the floor in one low curve, at where he is going. False when something is in the way.</summary>
        bool LongLeap(VoxelWorld world, Vector3 feet, bool go)
        {
            var from = Body.Point + Vector3.up * .4f;
            var flat = feet - from;
            flat.y = 0f;
            float t = Mathf.Clamp(flat.magnitude / CombatSettings.PounceSpeed, .4f, .95f);
            var target = feet + Vector3.up * .9f + Vector3.ClampMagnitude(new Vector3(TargetFlat.x, 0, TargetFlat.z), 5f) * t * .6f;
            var v = (target - from) / t + Vector3.up * (SpiderMover.Gravity * t * .5f);
            if (v.y < 1.5f || v.magnitude > 22f) return false;
            var side = Vector3.Cross(Vector3.up, flat.normalized) * SpiderMover.Radius;
            for (int i = 1; i < 14; i++)
            {
                float s = t * i / 14f;
                var p = from + v * s + Vector3.down * (SpiderMover.Gravity * s * s * .5f);
                if (!SpiderGrid.Open(world, SpiderGrid.CellOf(p + side)) || !SpiderGrid.Open(world, SpiderGrid.CellOf(p - side))) return false;
            }
            if (!go) return true;
            Body.Launch(v);
            pounce = Pounced = true;
            Pounces++;
            leaptAt = now;
            pounceAt = now + CombatSettings.PounceEvery * Random.Range(.8f, 1.4f);
            leapAt = now + Random.Range(2.2f, 4.5f);
            route.Clear();
            nextPath = 0f;
            me.Cry(SpiderCry.Screech);
            return true;
        }

        float leaptAt;
        Vector3 TargetFlat => nest.TargetSpeed;

        void Pouncing()
        {
            foreach (var who in WorldPlayers.All())
            {
                if (who.Remote != nest.Target.Remote || who.Ignored) continue;
                var gap = NearestOn(who.Feet, Body.Point) - Body.Point;
                if (gap.magnitude > .85f) return;
                pounce = false;
                if (nest.TakeBite(now)) WorldPlayers.Hit(who, Pounced ? CombatSettings.PounceDamage : me.LeapDamage, Body.Point, Pounced ? 6f : 3f, 0f, now - leaptAt);
                // Lands beside him, not inside him.
                var off = -gap;
                off.y = 0f;
                if (off.sqrMagnitude < .02f) off = Quaternion.Euler(0, seed, 0) * Vector3.forward;
                Body.Launch(off.normalized * 4.2f + Vector3.up * 2.2f);
                coolOff = now + Random.Range(.5f, 1.2f);
                return;
            }
        }

        void Shooting(VoxelWorld world, Vector3 chest, Vector3 to, float dist, bool sees)
        {
            if (!sees || dist > WebReach - .6f) { Approach(world, nest.LastSeen); return; }
            look = to;
            if (cooldown <= 0f) { me.Attack = .001f; cooldown = 2.5f + Random.value * .8f; return; }
            var flat = Vector3.ProjectOnPlane(to, Body.Up);
            if (flat.sqrMagnitude < .01f) return;
            if (dist < 4.5f) wish = -flat.normalized * Run * .7f;
            else
            {
                if (now > circleUntil) { circleUntil = now + Random.Range(1f, 2.6f); circle = Random.Range(-1, 2); }
                wish = Vector3.Cross(Body.Up, flat.normalized) * circle * 2.2f;
            }
        }

        // ---- getting about -------------------------------------------------------------------------------------------

        /// <summary>Walks to a point over any surface. True once there (or as near as it can get).</summary>
        bool Travel(VoxelWorld world, Vector3 to, float speed, int most, in SpiderTaste like, bool above = false)
        {
            if ((Body.Point - to).sqrMagnitude < .5f) return true;
            if (now >= nextPath && SpiderNest.MaySearch())
            {
                bool hunt = State == Doing.Hunt;
                reached = SpiderGrid.Find(world, Body.Node, to, above, like, most, route, hunt ? 1.5f : .3f);
                if (!reached && above) { sorry = 4; nextPath = now + .1f; }       // no roof to run on: over the walls for a while
                else
                {
                    if (sorry > 0 && !above) sorry--;
                    nextPath = now + (reached ? hunt ? Random.Range(.5f, .8f) : 6f : hunt ? 1.1f : 3f);
                }
                at = 1;
                nextAim = 0f;
            }
            if (route.Count == 0) return false;
            var here = Body.Node;
            for (int k = Mathf.Min(at + 6, route.Count) - 1; k >= at; k--) if (route[k].Same(here)) { at = k + 1; nextAim = 0f; break; }
            while (at < route.Count - 1 && route[at].Face == Body.Face && (route[at].Point - Body.Point).sqrMagnitude < .16f) { at++; nextAim = 0f; }
            if (at >= route.Count)
            {
                bool done = !above && ((Body.Point - to).sqrMagnitude < 2f || !reached);
                // Never ask again every frame: the others wait for their turn to search.
                if (!done) nextPath = Mathf.Min(nextPath, now + .25f);
                return done;
            }
            if ((route[at].Point - Body.Point).sqrMagnitude > 12f) { nextPath = 0f; return false; }
            if (now >= nextAim)
            {
                nextAim = now + .09f;
                // Cut corners on open ground: head for the farthest piece of the route in a clear line on this face.
                int k = at;
                if (route[at].Face == Body.Face)
                    while (k + 1 < route.Count && k < at + 7 && route[k + 1].Face == Body.Face && Clear(world, Body.Point, route[k + 1].Point)) k++;
                aim = route[k].Point;
            }
            var way = Vector3.ProjectOnPlane(aim - Body.Point, Body.Up);
            if (route[at].Face != Body.Face)
            {
                // Onto another surface: into the wall ahead, or on over the edge, until it holds on to the new face. (The
                // middle of the new face can lie right on the edge, which must not count as having got there.)
                var on = route[at].Normal;
                if (Mathf.Abs(Vector3.Dot(on, Body.Up)) < .5f)
                {
                    if (Vector3.Dot(route[at].Point - Body.Point, Body.Up) > 0f) on = -on;
                    way = on * .7f + Vector3.ProjectOnPlane(way, on);
                }
            }
            else if (way.sqrMagnitude < .0025f) { nextAim = 0f; at = Mathf.Min(at + 1, route.Count); return false; }
            wish = way.normalized * speed;
            return false;
        }

        // Can it walk in a straight line over this face, with room for its body?
        bool Clear(VoxelWorld world, Vector3 from, Vector3 to)
        {
            Vector3 way = to - from, up = Body.Up;
            float len = way.magnitude;
            if (len < .3f) return true;
            var side = Vector3.Cross(up, way / len) * .3f;
            int n = Mathf.CeilToInt(len / .4f);
            for (int i = 1; i <= n; i++)
            {
                var p = from + way * (i / (float)n) + up * .5f;
                if (!SpiderGrid.Stands(world, SpiderGrid.CellOf(p + side), Body.Face) || !SpiderGrid.Stands(world, SpiderGrid.CellOf(p - side), Body.Face)) return false;
            }
            return true;
        }

        void KeepApart()
        {
            bool still = wish == Vector3.zero;
            if (still && State != Doing.Hunt) return;
            float pace = still ? 2.5f : wish.magnitude;
            var way = still ? Vector3.zero : wish / pace;
            bool before = true;                       // spiders ahead of this one in the family have right of way
            var push = Vector3.zero;
            foreach (var a in nest.Members)
            {
                if (a == me) { before = false; continue; }
                var off = Body.Point - a.Brain.Body.Point;
                float d = off.magnitude;
                if (d > 1.35f || d < .001f) continue;
                var p = Vector3.ProjectOnPlane(off / d, Body.Up) * (1.35f - d);
                // Two that meet at an edge must not hold each other up: only one gives way.
                float against = Vector3.Dot(p, way);
                if (!still && against < 0f && !before) p -= way * against;
                push += p;
            }
            if (push == Vector3.zero) return;
            if (still && look == Vector3.zero) look = Body.Forward;
            wish = Vector3.ClampMagnitude(wish + Vector3.ClampMagnitude(push, .6f) * pace, pace);
        }

        // Wants to walk but gets nowhere: another way, and if that does not help either a hop.
        void Unstick()
        {
            // Jostling for room next to the player is not being stuck.
            if (wish == Vector3.zero || State == Doing.Hunt && nest.Sure && (nest.LastSeen - Body.Point).sqrMagnitude < 20f) { checkAt = now + .8f; checkFrom = Body.Point; tries = 0; return; }
            if (now < checkAt) return;
            checkAt = now + .8f;
            bool moved = (Body.Point - checkFrom).sqrMagnitude > .09f;
            checkFrom = Body.Point;
            if (moved) { tries = 0; return; }
            Stuck++;
            if (Trace) Debug.Log($"[Spider] stuck {me.name} {State} at {Body.Point} face {Body.Face} {Body.Node.Cell} wish {wish} aim {aim} route {at}/{route.Count}{(at < route.Count ? " next " + route[at].Cell + " " + route[at].Face : "")} goal {goal} reached {reached}");
            seed = Random.Range(0, 1 << 20);
            nextPath = 0f;
            if (++tries < 2) return;
            tries = 0;
            Body.Launch(Body.Up * 3f + Random.onUnitSphere * 1.5f);
        }
        int tries;
    }
}
