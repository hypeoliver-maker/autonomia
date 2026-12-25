using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The beast master (Oliver, 25 Dec 2026): an orc under a bear's skin, its hood the bear's own head; in its shadow only two eyes.
    /// It walks slowly and always keeps a few blocks away from you. It
    /// - lifts its staff high and calls a dire wolf, never more than one at a time. Kill it, and a few seconds later comes the next;
    /// - points its staff at you and lets fly a weak bolt of magic.
    /// So the way to beat it is to get past the wolf to the master. Only in dungeons: GoblinSpawner never makes one.
    /// The wolf is a WildAnimal with wits of its own (WildlifeGroup.Dire); its numbers are in CombatSettings.
    /// </summary>
    public sealed class BeastMasterBrain : GoblinBrain
    {
        [System.Serializable]
        public sealed class Settings
        {
            public GoblinBody Body = new GoblinBody { Speed = 2.1f, Notice = 14f, Pursuit = 22f, Memory = 6f };
            /// <summary>Backs off inside TooClose, comes nearer past Far, moves about in between (Settle: see BowmanBrain).</summary>
            public float TooClose = 6f, Near = 7.5f, Far = 12f, Settle = 1.5f, StrafeSpeed = 0.45f;
            /// <summary>The staff points at you this long before the shot, and stands up this long before the wolf comes.</summary>
            public float ShotWindup = 0.65f, CallWindup = 1.3f, CastPace = 0.2f;
            /// <summary>Blocks a second, half-hearts, seconds between two.</summary>
            public float ShotSpeed = 11f, ShotEvery = 2.8f, ShotMin = 1.5f, ShotMax = 20f;
            public int ShotDamage = 3;
            /// <summary>The first wolf comes this soon after it has seen you.</summary>
            public float FirstCall = 0.5f;
        }
        public static readonly Settings Defaults = new Settings();

        readonly Settings set;
        float shotWait, strafeTimer, side = 1f, windup = -1f, fellAt = -100f;
        bool calling, had;
        string move = "idle";
        WildAnimal wolf;
        /// <summary>Its wolf, or null (tests).</summary>
        public WildAnimal Wolf => wolf != null && wolf.Health > 0 ? wolf : null;
        /// <summary>How many it has called (tests).</summary>
        public int Called { get; private set; }

        public BeastMasterBrain(Settings s) { set = s; shotWait = s.ShotEvery * 0.6f; }

        public override void Think(Goblin g, in GoblinSense s, ref GoblinIntent i, float dt)
        {
            strafeTimer -= dt; shotWait -= dt;
            if (strafeTimer <= 0f) { strafeTimer = Range(1.6f, 3.4f); if (Random.value < 0.6f) side = -side; }
            if (had && Wolf == null) { had = false; fellAt = s.Now; }

            if (s.Dist < set.TooClose) move = "backoff";
            else if (s.Dist > set.Far) move = "close in";
            else if (move == "backoff" && s.Dist >= set.TooClose + set.Settle || move == "close in" && s.Dist <= set.Far - set.Settle || move == "idle") move = "strafe";
            Vector3 strafe = s.Side * side;
            if (move == "backoff") i.Wish = (-s.Dir + strafe * 0.4f).normalized;
            else if (move == "close in") i.Wish = (s.Dir + strafe * 0.3f).normalized * 0.8f;
            else i.Wish = strafe * set.StrafeSpeed;
            i.Careful = s.Dist <= set.Far;

            if (windup >= 0f)
            {
                State = calling ? "call" : "shoot";
                i.Wish *= set.CastPace;
                windup -= dt;
                g.Casting = Mathf.Max(0f, windup);
                if (windup >= 0f) return;
                g.Casting = -1f; g.Summoning = false;
                if (calling) Call(g, s);
                else if (s.Sees) g.CastBall(s, set.ShotSpeed, set.ShotDamage, 0f);
                return;
            }
            State = move;
            if (!s.Sees) return;
            if (Wolf == null && s.Now - fellAt >= (Called == 0 ? 0f : KingdomSettings.WolfBack - set.CallWindup))
            {
                if (Called == 0 && fellAt < -50f) { fellAt = s.Now + set.FirstCall; return; }   // a moment first
                if (s.Now >= fellAt) Begin(g, true);
            }
            else if (shotWait <= 0f && s.Dist >= set.ShotMin && s.Dist <= set.ShotMax) { shotWait = set.ShotEvery; Begin(g, false); }
        }

        void Begin(Goblin g, bool call)
        {
            calling = call;
            windup = call ? set.CallWindup : set.ShotWindup;
            g.Summoning = call; g.Casting = windup;
            MagicSound.Cast(g.transform.position + Vector3.up * 1.4f);
        }

        // Out of the ground between it and you, or wherever there is room.
        void Call(Goblin g, in GoblinSense s)
        {
            var world = VoxelWorld.Instance;
            Vector3 me = g.transform.position;
            float ahead = Mathf.Atan2(s.Dir.x, s.Dir.z) * Mathf.Rad2Deg;
            for (int k = 0; k < 24; k++)
            {
                float turn = ahead + (k % 2 == 0 ? 1f : -1f) * (k % 12) * 15f, far = k < 12 ? 2.2f : 1.3f;
                if (!WildAnimal.FitsWolf(world, me + Quaternion.Euler(0f, turn, 0f) * Vector3.forward * far, me.y, out var feet)) continue;
                var pack = new WildlifeGroup(false, false) { Master = g, Home = feet };
                wolf = WildAnimal.Spawn(pack, feet);
                wolf.transform.rotation = Quaternion.LookRotation(s.Dir);
                pack.Set(s.Prey, Time.time);
                GameManager.Instance?.GetComponentInChildren<WildlifeSpawner>()?.Adopt(pack);
                Called++; had = true;
                return;
            }
            fellAt = s.Now - KingdomSettings.WolfBack + 1.5f; if (Called == 0) { Called = 1; }   // no room here: tries again in a moment
        }

        public override void Reset(Goblin g) { base.Reset(g); windup = -1f; g.Casting = -1f; g.Summoning = false; move = "idle"; }
        public override void OnStuck(Goblin g) { side = -side; strafeTimer = Range(1.6f, 3.4f); }
    }
}
