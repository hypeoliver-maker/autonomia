using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The goblin wizard (Oliver, 22 Dec 2026): it supports the others. It keeps away from you, and
    /// - gives a shield to the goblin nearest to you (never itself): the shield swallows one attack, however hard, and breaks;
    /// - now and then casts a slow ball of magic: little damage, but it slows you for a second.
    /// It lifts its staff before each spell. Shields come first. Every number is in Settings.
    /// </summary>
    public sealed class WizardBrain : GoblinBrain
    {
        [System.Serializable]
        public sealed class Settings
        {
            public GoblinBody Body = new GoblinBody { MaxHealth = 14, Speed = 2.6f, Notice = 13f, Pursuit = 20f };
            /// <summary>Backs off inside TooClose, walks closer past Far, strafes in between (Settle: see BowmanBrain).</summary>
            public float TooClose = 7f, Near = 9f, Far = 13f, Settle = 1.5f;
            public float BackOffSpeed = 1.15f, StrafeSpeed = 0.5f;
            /// <summary>Staff up before the spell leaves, and how much slower it walks meanwhile.</summary>
            public float Windup = 0.7f, CastPace = 0.25f;

            /// <summary>The ball: blocks a second (you walk 4.5), half-hearts, seconds between two.</summary>
            public float BallSpeed = 6.5f, BallEvery = 4f, BallMin = 2f, BallMax = 18f;
            public int BallDamage = 2;
            /// <summary>You walk at SlowPace of your speed for this long. A second ball never adds to the first.</summary>
            public float SlowTime = 1f;

            /// <summary>Seconds between two shields, and how far away the goblin it protects may be.</summary>
            public float ShieldEvery = 7f, ShieldFirst = 1.2f, ShieldRange = 16f;
        }
        public static readonly Settings Defaults = new Settings();
        /// <summary>The share of your speed that is left while you are slowed.</summary>
        public const float SlowPace = 0.45f;

        readonly Settings set;
        float ballWait, shieldWait, strafeTimer, side = 1f, windup = -1f;
        Goblin ward;            // who the shield it is casting is for (null: it is casting a ball)
        string move = "idle";
        public WizardBrain(Settings s) { set = s; Ready(); }

        void Ready() { ballWait = set.BallEvery * 0.5f; shieldWait = set.ShieldFirst; windup = -1f; ward = null; move = "idle"; }

        public override void Think(Goblin g, in GoblinSense s, ref GoblinIntent i, float dt)
        {
            strafeTimer -= dt; ballWait -= dt; shieldWait -= dt;
            if (strafeTimer <= 0f) { strafeTimer = Range(1.2f, 2.8f); if (Random.value < 0.6f) side = -side; }

            if (s.Dist < set.TooClose) move = "backoff";
            else if (s.Dist > set.Far) move = "close in";
            else if (move == "backoff" && s.Dist >= set.TooClose + set.Settle || move == "close in" && s.Dist <= set.Far - set.Settle || move == "idle") move = "strafe";
            Vector3 strafe = s.Side * side;
            if (move == "backoff") i.Wish = (-s.Dir + strafe * 0.35f).normalized * set.BackOffSpeed;
            else if (move == "close in") i.Wish = (s.Dir + strafe * 0.3f).normalized;
            else i.Wish = strafe * set.StrafeSpeed + s.Dir * Mathf.Clamp((s.Dist - (set.Near + set.Far) * 0.5f) * 0.15f, -0.3f, 0.3f);
            i.Careful = s.Dist <= set.Far;

            if (windup >= 0f)
            {
                State = ward != null ? "shield" : "cast";
                i.Wish *= set.CastPace;
                windup -= dt;
                g.Casting = Mathf.Max(0f, windup);
                if (windup >= 0f) return;
                g.Casting = -1f;
                if (ward != null) { ward.GiveShield(g); ward = null; }
                else if (s.Sees) g.CastBall(s, set.BallSpeed, set.BallDamage, set.SlowTime);
                return;
            }
            State = move;
            if (!s.Sees) return;
            if (shieldWait <= 0f && (ward = Front(g, s.Target)) != null) { shieldWait = set.ShieldEvery; Begin(g); }
            else if (ballWait <= 0f && s.Dist >= set.BallMin && s.Dist <= set.BallMax) { ballWait = set.BallEvery; Begin(g); }
        }

        void Begin(Goblin g) { windup = set.Windup; g.Casting = windup; MagicSound.Cast(g.transform.position + Vector3.up * 1.4f); }

        /// <summary>The goblin nearest to the player, of those the wizard can see and reach. Null if that one has a shield already.</summary>
        Goblin Front(Goblin g, Vector3 player)
        {
            Goblin best = null; float near = float.MaxValue;
            Vector3 me = g.transform.position;
            foreach (var o in Goblin.All)
            {
                if (o == null || o == g || o.Remote || o.Alien || o.Health <= 0) continue;
                Vector3 at = o.transform.position;
                float d = (at - player).sqrMagnitude;
                if (d >= near || (at - me).sqrMagnitude > set.ShieldRange * set.ShieldRange) continue;
                if (!Goblin.Sees(VoxelWorld.Instance, me + Vector3.up * 1.45f, at + Vector3.up * o.BodyHeight * 0.7f)) continue;
                best = o; near = d;
            }
            return best != null && !best.Shield ? best : null;
        }

        public override void Reset(Goblin g) { base.Reset(g); Ready(); g.Casting = -1f; }
        public override void OnStuck(Goblin g) { side = -side; strafeTimer = Range(1.2f, 2.8f); }
    }
}
