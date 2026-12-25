using UnityEngine;

namespace Autonomia
{
    // How each goblin kind fights (goblin AI phase 1a). Goblin.cs keeps the body: seeing, walking, block collision,
    // striking, shooting, exploding. A brain only decides, each frame, which way to walk and when to use an attack.
    // Every number a brain uses is in its settings class below, so a kind can be tuned without touching the logic; its attack
// (wind-up, damage, reach) is in CombatSettings.cs.
    //
    // - Spearman (GoblinKind.Warrior): chases and thrusts, quickly, again and again. At low health it backs off and throws rocks.
    // - Bowman (GoblinKind.Bowman, and GoblinKind.Crossbowman, who only hits harder): keeps 8-12 blocks away, strafes, backs off when you come close, shoots bolts.
    // - TNT goblin (GoblinKind.Bomber): stops, gets ready, then charges and lights its fuse next to you.
    // - Elite (GoblinKind.Elite): closes in, circles you (clockwise or anticlockwise), then comes in from a new angle, lifts its sword
//   over its head and brings it down: slow, but it hurts.
    // - Wizard (GoblinKind.Wizard): keeps its distance, shields the others, slows you. In GoblinWizard.cs.
    // - Brute and beast master: only in dungeons. In GoblinBrute.cs and BeastMaster.cs.
    //
    // How goblins live and hunt together is in GoblinBand.cs; it bends a brain's step a little (Goblin.Step).

    /// <summary>What a goblin knows about its target this frame (Goblin.Step fills it in).</summary>
    public struct GoblinSense
    {
        /// <summary>It can see the target now (attacks need this). False while it only remembers where you were.</summary>
        public bool Sees;
        public WorldPlayer Prey;
        /// <summary>The target's feet, or the last place it saw them.</summary>
        public Vector3 Target;
        /// <summary>Flat direction and distance to Target.</summary>
        public Vector3 Dir;
        public float Dist;
        /// <summary>Target height minus the goblin's.</summary>
        public float Rise;
        /// <summary>Health left, 0..1.</summary>
        public float Health;
        /// <summary>The goblin's own clock (seconds, advances with its updates).</summary>
        public float Now;
        /// <summary>Right-hand side of Dir.</summary>
        public Vector3 Side => new Vector3(Dir.z, 0f, -Dir.x);
    }

    /// <summary>A brain's decision for this frame.</summary>
    public struct GoblinIntent
    {
        /// <summary>Flat walking direction; length is a share of the kind's speed (0 = stand, 1 = full, more = sprint).</summary>
        public Vector3 Wish;
        /// <summary>True for moves that are not straight at the target (backing off, strafing, circling): it won't step off
        /// a drop of 3 blocks or more.</summary>
        public bool Careful;
    }

    public abstract class GoblinBrain
    {
        /// <summary>Current state, for tests and debugging (constant strings, no garbage).</summary>
        public string State { get; protected set; } = "idle";

        public abstract void Think(Goblin g, in GoblinSense s, ref GoblinIntent i, float dt);
        /// <summary>The target is gone (out of sight and memory): back to idle.</summary>
        public virtual void Reset(Goblin g) => State = "idle";
        /// <summary>A player hit it.</summary>
        public virtual void OnHurt(Goblin g) { }
        /// <summary>The detour around something it was stuck on just started (circlers turn the other way).</summary>
        public virtual void OnStuck(Goblin g) { }

        public static GoblinBrain For(GoblinKind kind)
        {
            switch (kind)
            {
                case GoblinKind.Warrior: return new SpearmanBrain(SpearmanBrain.Defaults);
                case GoblinKind.Crossbowman: case GoblinKind.Bowman: return new BowmanBrain(BowmanBrain.Defaults);
                case GoblinKind.Bomber: return new TntBrain(TntBrain.Defaults);
                case GoblinKind.Wizard: return new WizardBrain(WizardBrain.Defaults);
                case GoblinKind.Brute: return new BruteBrain(BruteBrain.Defaults);
                case GoblinKind.BeastMaster: return new BeastMasterBrain(BeastMasterBrain.Defaults);
                default: return new EliteBrain(EliteBrain.Defaults);
            }
        }

        /// <summary>Speed and how far it sees: the same for every brain.</summary>
        public static GoblinBody Body(GoblinKind kind)
        {
            switch (kind)
            {
                case GoblinKind.Warrior: return SpearmanBrain.Defaults.Body;
                case GoblinKind.Crossbowman: case GoblinKind.Bowman: return BowmanBrain.Defaults.Body;
                case GoblinKind.Bomber: return TntBrain.Defaults.Body;
                case GoblinKind.Wizard: return WizardBrain.Defaults.Body;
                case GoblinKind.Brute: return BruteBrain.Defaults.Body;
                case GoblinKind.BeastMaster: return BeastMasterBrain.Defaults.Body;
                default: return EliteBrain.Defaults.Body;
            }
        }

        protected static float Range(float min, float max) => Random.Range(min, max);
    }

    [System.Serializable]
    public sealed class GoblinBody
    {
        public float Speed = 3.1f;          // blocks a second at Wish length 1
        public float Notice = 10f;          // sees you this far away when calm
        public float Pursuit = 16f;         // keeps hunting you this far once it has seen you
        public float Memory = 3f;           // seconds it goes on to where it last saw you
    }

    // ---- 1. Spearman -------------------------------------------------------------------------------

    public sealed class SpearmanBrain : GoblinBrain
    {
        [System.Serializable]
        public sealed class Settings
        {
            public GoblinBody Body = new GoblinBody { Speed = 3.1f, Notice = 10f, Pursuit = 16f };
            public float StopAt = 1.8f;
            public EnemyStrike Strike => CombatSettings.Spear;
            /// <summary>Health share at or below which it stops fighting up close.</summary>
            public float LowHealth = 0.35f;
            /// <summary>Wounded: backs off inside this distance, walks closer past KeepFar, strafes in between. Once it has
            /// started backing off or closing in it carries on for Settle blocks more, so it doesn't switch every step.</summary>
            public float KeepNear = 6f, KeepFar = 10f, Settle = 1.5f;
            public float ThrowMin = 3f, ThrowMax = 14f;
            public float ThrowCooldownMin = 2.8f, ThrowCooldownMax = 3.8f;
            /// <summary>Arm up before the rock leaves: the warning.</summary>
            public float ThrowWindup = 0.6f;
            public float RockSpeed = 10f;
        }
        public static readonly Settings Defaults = new Settings();

        readonly Settings set;
        float throwTimer, windup = -1f, strafeTimer, strafeSide = 1f;
        const int Hold = 0, BackOff = 1, CloseIn = 2;
        int move;
        public SpearmanBrain(Settings s) { set = s; }

        public bool Wounded(in GoblinSense s) => s.Health <= set.LowHealth;

        public override void Think(Goblin g, in GoblinSense s, ref GoblinIntent i, float dt)
        {
            if (!Wounded(s))
            {
                State = s.Dist > set.StopAt ? "chase" : "fight";
                if (s.Dist > set.StopAt) i.Wish = s.Dir;
                if (g.Striking) i.Wish = s.Dist > 1.2f ? s.Dir * (g.WindingUp ? CombatSettings.SpearPace : 0.5f) : Vector3.zero;   // presses on while it draws back
                g.Strike(s, set.Strike);
                return;
            }

            // Wounded: keep away and throw rocks instead.
            if (State == "idle" || State == "chase" || State == "fight") throwTimer = Mathf.Max(throwTimer, 0.8f);   // first rock after a moment
            throwTimer -= dt;
            strafeTimer -= dt;
            if (strafeTimer <= 0f) { strafeTimer = Range(1.5f, 3f); strafeSide = -strafeSide; }

            if (s.Dist < set.KeepNear) move = BackOff;
            else if (s.Dist > set.KeepFar) move = CloseIn;
            else if (move == BackOff && s.Dist >= set.KeepNear + set.Settle || move == CloseIn && s.Dist <= set.KeepFar - set.Settle) move = Hold;
            if (move == BackOff) { i.Wish = -s.Dir + s.Side * (0.3f * strafeSide); i.Careful = true; }
            else if (move == CloseIn) i.Wish = s.Dir * 0.6f;
            else { i.Wish = s.Side * (0.45f * strafeSide); i.Careful = true; }

            // Cornered (you caught up): it still thrusts back.
            if (s.Dist < set.StopAt) g.Strike(s, set.Strike);

            if (windup >= 0f)
            {
                State = "throw";
                windup -= dt;
                i.Wish *= 0.3f;                                       // slows down while it aims
                g.Windup = windup;
                if (windup < 0f)
                {
                    if (s.Sees && s.Dist <= set.ThrowMax + 2f) g.ThrowRock(s, set.RockSpeed, CombatSettings.RockDamage);
                    throwTimer = Range(set.ThrowCooldownMin, set.ThrowCooldownMax);
                }
                return;
            }
            State = move == BackOff ? "back off" : move == CloseIn ? "close in" : "hold";
            if (throwTimer <= 0f && s.Sees && s.Dist >= set.ThrowMin && s.Dist <= set.ThrowMax)
            {
                windup = set.ThrowWindup;
                g.Windup = windup;
            }
        }

        public override void Reset(Goblin g) { base.Reset(g); windup = -1f; g.Windup = -1f; move = Hold; }
    }

    // ---- 2. Bowman ---------------------------------------------------------------------------------

    public sealed class BowmanBrain : GoblinBrain
    {
        [System.Serializable]
        public sealed class Settings
        {
            public GoblinBody Body = new GoblinBody { Speed = 2.7f, Notice = 13f, Pursuit = 20f };
            /// <summary>Backs off inside TooClose, keeps between Near and Far, walks closer past Far. Once it has started
            /// backing off or closing in it carries on for Settle blocks more, so it doesn't switch every step.</summary>
            public float TooClose = 6f, Near = 8f, Far = 12f, Settle = 1.5f;
            public float BackOffSpeed = 1.15f, StrafeSpeed = 0.7f;
            public float StrafeMin = 0.9f, StrafeMax = 2.4f;
            public float ShootMin = 2f, ShootMax = 22f;
            /// <summary>Walks this much slower while it aims.</summary>
            public float AimPace = 0.35f;
        }
        public static readonly Settings Defaults = new Settings();

        readonly Settings set;
        float strafeTimer, side = 1f;
        public BowmanBrain(Settings s) { set = s; }

        public override void Think(Goblin g, in GoblinSense s, ref GoblinIntent i, float dt)
        {
            strafeTimer -= dt;
            if (strafeTimer <= 0f)
            {
                strafeTimer = Range(set.StrafeMin, set.StrafeMax);
                if (Random.value < 0.6f) side = -side;              // usually swaps, sometimes keeps going
            }
            Vector3 strafe = s.Side * side;
            if (s.Dist < set.TooClose) State = "backoff";
            else if (s.Dist > set.Far) State = "close in";
            else if (State == "backoff" && s.Dist >= set.TooClose + set.Settle || State == "close in" && s.Dist <= set.Far - set.Settle || State == "idle") State = "strafe";
            if (State == "backoff")
            {
                i.Wish = (-s.Dir + strafe * 0.35f).normalized * set.BackOffSpeed;
            }
            else if (State == "close in")
            {
                i.Wish = (s.Dir + strafe * 0.3f).normalized;
            }
            else
            {
                // a little in or out towards the middle of the band, mostly sideways
                float mid = (set.Near + set.Far) * 0.5f;
                i.Wish = strafe * set.StrafeSpeed + s.Dir * Mathf.Clamp((s.Dist - mid) * 0.15f, -0.3f, 0.3f);
            }
            i.Careful = s.Dist <= set.Far;
            if (s.Sees && s.Dist >= set.ShootMin && s.Dist <= set.ShootMax) g.Shoot(s, CombatSettings.Of(g.Kind));
            if (g.Striking) i.Wish *= set.AimPace;
        }

        /// <summary>Its sidestep ran into something: go the other way.</summary>
        public override void OnStuck(Goblin g) { side = -side; strafeTimer = Range(set.StrafeMin, set.StrafeMax); }
    }

    // ---- 3. TNT goblin -----------------------------------------------------------------------------

    public sealed class TntBrain : GoblinBrain
    {
        [System.Serializable]
        public sealed class Settings
        {
            public GoblinBody Body = new GoblinBody { Speed = 2.6f, Notice = 10f, Pursuit = 16f };
            /// <summary>Stops and stares when it first sees you.</summary>
            public float Hesitate = 0.5f;
            /// <summary>Crouches and flashes: the warning before the run.</summary>
            public float Prepare = 0.9f;
            /// <summary>Starts the charge from this close (walks nearer first if further).</summary>
            public float ChargeFrom = 9f;
            /// <summary>Charge speed as a share of Body.Speed (4.7 blocks a second: faster than walking, slower than sprinting).</summary>
            public float ChargeSpeed = 1.8f;
            public float ChargeTimeout = 5f;
            /// <summary>Lights the fuse this close; blows up if you are still within BlastReach when it ends.</summary>
            public float LightAt = 2.2f, Fuse = 1.5f, BlastReach = 4.5f;
            /// <summary>After you escaped its fuse or it ran out of charge: a breather before it gets ready again.</summary>
            public float Recover = 1.4f, Reprepare = 0.5f;
        }
        public static readonly Settings Defaults = new Settings();

        readonly Settings set;
        float timer;
        bool prepared;
        public TntBrain(Settings s) { set = s; }

        public override void Think(Goblin g, in GoblinSense s, ref GoblinIntent i, float dt)
        {
            timer -= dt;
            g.Tell = false;
            switch (State)
            {
                case "idle":
                    State = "hesitate"; timer = set.Hesitate;
                    Sfx.GoblinGrowl(g.transform.position + Vector3.up);
                    break;

                case "hesitate":
                    if (timer <= 0f) { State = "stalk"; }
                    break;

                case "stalk":                                        // walks in until close enough to charge
                    if (s.Dist <= set.ChargeFrom) { State = "prepare"; timer = prepared ? set.Reprepare : set.Prepare; }
                    else i.Wish = s.Dir * 0.8f;
                    break;

                case "prepare":
                    g.Tell = true;
                    if (timer <= 0f) { State = "charge"; timer = set.ChargeTimeout; prepared = true; }
                    break;

                case "charge":
                    i.Wish = s.Dir * set.ChargeSpeed;
                    if (s.Sees && s.Dist <= set.LightAt && Mathf.Abs(s.Rise) < 2f) { State = "fuse"; g.LightFuse(set.Fuse); }
                    else if (timer <= 0f || s.Dist > set.ChargeFrom + 6f) { State = "recover"; timer = set.Recover; }
                    break;

                case "fuse":
                    i.Wish = s.Dist > 1f ? s.Dir * 0.5f : Vector3.zero;   // keeps close while it hisses
                    if (g.Fuse < 0f || s.Dist > set.BlastReach) { g.PutOutFuse(); State = "recover"; timer = set.Recover; break; }
                    if (g.BurnFuse(dt)) { if (s.Dist <= set.BlastReach) g.Explode(); else { State = "recover"; timer = set.Recover; } }
                    break;

                default: // recover
                    i.Wish = s.Dir * 0.5f;
                    if (timer <= 0f) State = "stalk";
                    break;
            }
        }

        public override void Reset(Goblin g) { base.Reset(g); g.PutOutFuse(); g.Tell = false; prepared = false; }

        /// <summary>A hit knocks it out of its fuse (Goblin.Hurt puts it out); it recovers and comes again.</summary>
        public override void OnHurt(Goblin g)
        {
            if (State == "fuse") { State = "recover"; timer = set.Recover; }
        }
    }

    // ---- 4. Elite ----------------------------------------------------------------------------------

    public sealed class EliteBrain : GoblinBrain
    {
        [System.Serializable]
        public sealed class Settings
        {
            public GoblinBody Body = new GoblinBody { Speed = 3.5f, Notice = 12f, Pursuit = 18f };
            public EnemyStrike Strike => CombatSettings.Elite;
            /// <summary>Share of its speed while the sword is over its head: it keeps coming, but you can walk away from it.</summary>
            public float StrikePace = 1.1f;
            /// <summary>Starts circling from this close; circles at Radius.</summary>
            public float CircleFrom = 4.6f, Radius = 3f;
            /// <summary>How long and how far round it circles before it lunges (degrees).</summary>
            public float CircleMin = 0.6f, CircleMax = 1.5f, SweepMin = 60f, SweepMax = 150f;
            /// <summary>Share of approaches where it lunges straight away instead of circling first.</summary>
            public float DirectChance = 0.45f;
            public float LungeSpeed = 1.35f, LungeTime = 1.3f;
            public float BackOff = 0.35f;
            /// <summary>Further than this, it stops circling and closes in again.</summary>
            public float Lost = 7f;
        }
        public static readonly Settings Defaults = new Settings();

        readonly Settings set;
        float timer, sweepGoal, swept, lastAngle, side = 1f;
        public EliteBrain(Settings s) { set = s; }

        /// <summary>+1 clockwise seen from above, -1 anticlockwise.</summary>
        public float Side => side;
        public float Swept => swept;

        static float AngleAround(Vector3 target, Vector3 me) => Mathf.Atan2(me.x - target.x, me.z - target.z) * Mathf.Rad2Deg;

        void StartCircle(Goblin g, in GoblinSense s)
        {
            State = "circle";
            side = Random.value < 0.5f ? 1f : -1f;                  // clockwise or anticlockwise, picked fresh each time
            timer = Range(set.CircleMin, set.CircleMax);
            sweepGoal = Range(set.SweepMin, set.SweepMax);
            swept = 0f;
            lastAngle = AngleAround(s.Target, g.transform.position);
        }

        public override void Think(Goblin g, in GoblinSense s, ref GoblinIntent i, float dt)
        {
            timer -= dt;
            switch (State)
            {
                case "idle":
                case "approach":
                    State = "approach";
                    i.Wish = s.Dir;
                    if (s.Dist <= set.CircleFrom)
                    {
                        if (Random.value < set.DirectChance) { State = "lunge"; timer = set.LungeTime; }
                        else StartCircle(g, s);
                    }
                    break;

                case "circle":
                {
                    // Tangent round the target plus a pull towards the circle's radius.
                    Vector3 tangent = s.Side * side;
                    float pull = Mathf.Clamp((s.Dist - set.Radius) * 0.9f, -0.8f, 0.8f);
                    i.Wish = (tangent + s.Dir * pull).normalized;
                    i.Careful = true;
                    float a = AngleAround(s.Target, g.transform.position);
                    swept += Mathf.Abs(Mathf.DeltaAngle(lastAngle, a));
                    lastAngle = a;
                    if (s.Dist > set.Lost) State = "approach";
                    else if (g.Strike(s, set.Strike)) State = "strike";
                    else if (timer <= 0f || swept >= sweepGoal) { State = "lunge"; timer = set.LungeTime; }
                    break;
                }

                case "lunge":
                    i.Wish = s.Dir * set.LungeSpeed;
                    if (g.Strike(s, set.Strike)) State = "strike";
                    else if (timer <= 0f) { State = "backoff"; timer = set.BackOff; }
                    else if (s.Dist <= set.Strike.Start - 0.6f) i.Wish = Vector3.zero;   // in reach, waiting for its next blow
                    break;

                case "strike":   // sword up, sword down, and only then away again
                    if (!g.Striking) { State = "backoff"; timer = set.BackOff; }
                    else if (g.WindingUp && s.Dist > 1.3f) i.Wish = s.Dir * set.StrikePace;
                    break;

                default: // backoff: steps out and to the side after a strike, then circles again
                    i.Wish = (-s.Dir * 0.8f + s.Side * (0.5f * side)).normalized;
                    i.Careful = true;
                    if (timer <= 0f) { if (s.Dist > set.CircleFrom + 1.5f) State = "approach"; else StartCircle(g, s); }
                    break;
            }
        }

        /// <summary>Hit while it circles: enough of that, it comes at you.</summary>
        public override void OnHurt(Goblin g) { if (State == "circle" || State == "backoff" && timer < set.BackOff * 0.5f) { State = "lunge"; timer = set.LungeTime; } }

        /// <summary>Its circle ran into a wall: go round the other way.</summary>
        public override void OnStuck(Goblin g) { if (State == "circle") side = -side; }
    }
}
