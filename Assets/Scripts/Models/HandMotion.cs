using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// What your body does, for the hands and the camera: running, climbing, swimming, falling, landing, eating, putting one thing away and
    /// taking the next, and the little things hands do when you stand still for a while (Fidgets.cs). HandView, ToolView and DrillView
    /// read it each frame and draw. The camera leans a little with it; Settings has a slider for that. Changes nothing in the game.
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public sealed class HandMotion : MonoBehaviour
    {
        public static HandMotion Instance { get; private set; }

        // ---- the numbers ----
        const float FirstWait = 5f, WaitFrom = 11f, WaitTo = 22f;     // seconds of standing still before the hands find something to do
        const float PutAway = 0.10f;                                   // seconds to lower a thing before the next one comes up
        public const float EatTime = 0.85f, LandTime = 0.55f;

        GameManager gm;
        PlayerController player;
        BlockInteraction blocks;

        /// <summary>The thing in your hands as they show it: the old one still while it is being put away, a meal until it is eaten.</summary>
        public ushort Held { get; private set; }
        /// <summary>0 in your hands, 1 put away.</summary>
        public float Stow { get; private set; }
        /// <summary>0..1: how much you run, climb, swim, fall.</summary>
        public float Run { get; private set; }
        public float Climb { get; private set; }
        public float Swim { get; private set; }
        public float Fall { get; private set; }
        /// <summary>A hard landing: 1 at once, then gone in half a second. Bigger falls bend you further.</summary>
        public float Land { get; private set; }
        /// <summary>Your steps: one step for each pi.</summary>
        public float Stride { get; private set; }
        /// <summary>One round (0..1) is both hands on the next rung.</summary>
        public float Rungs { get; private set; }
        public float Speed { get; private set; }
        public float Vy { get; private set; }

        /// <summary>Seconds into a meal, below 0: not eating.</summary>
        public float Eating { get; private set; } = -1f;
        ushort eaten; int eatenSlot;

        /// <summary>What the hands are doing out of boredom, how far they are, and how much of it to show (it fades when you do something).</summary>
        public Fidget Idle { get; private set; }
        public float IdleTime { get; private set; }
        public float IdleWeight { get; private set; }
        float still, wait = FirstWait;
        int turn;
        bool leaving;

        float landPower, landT = 1f, airTime, lastHurt = -10f;
        /// <summary>When a blow last hit you (behind the sword or not): the hands give way for a moment.</summary>
        public float HurtAt { get; private set; } = -10f;
        Vector3 lastPos;
        bool haveLast, wasAir;

        void Awake() { Instance = this; }
        void OnDestroy() { if (Instance == this) Instance = null; }

        void Start()
        {
            gm = GameManager.Instance;
            player = GetComponent<PlayerController>();
            blocks = GetComponent<BlockInteraction>();
        }

        /// <summary>You ate this: it goes to your mouth.</summary>
        public static void Ate(ushort food)
        {
            var m = Instance;
            if (m == null || m.gm == null) return;
            m.eaten = food; m.eatenSlot = m.gm.Inventory.Selected; m.Eating = 0f;
            m.Leave();
        }

        /// <summary>Tests and pictures: do this now.</summary>
        public void Begin(Fidget what) { Idle = what; IdleTime = 0f; IdleWeight = 1f; leaving = false; still = 0f; }
        void Leave() { if (Idle != Fidget.None) leaving = true; still = 0f; }

        static float Ease(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

        void LateUpdate()
        {
            if (gm == null || player == null || blocks == null) return;
            float dt = Time.deltaTime;
            bool playing = gm.InGame && !gm.Paused && !gm.InventoryOpen && !gm.Dead && !RocketRide.Riding && !ZipRide.Riding;
            if (!gm.InGame) { haveLast = false; Held = 0; Eating = -1f; }
            if (dt <= 0f) return;
            Camera(dt);
            Hands(dt, playing);
            Move(dt);
            Bored(dt, playing);
        }

        void Hands(float dt, bool playing)
        {
            if (!gm.InGame) return;
            ushort want = gm.Inventory.SelectedId;
            if (Eating >= 0f)
            {
                Eating += dt;
                if (Eating > EatTime || gm.Inventory.Selected != eatenSlot || !playing) Eating = -1f;
                else { Held = eaten; Stow = 0f; return; }
            }
            if (want == Held) { Stow = Mathf.MoveTowards(Stow, 0f, dt / PutAway); return; }
            Stow += dt / PutAway;
            if (Held == 0 || want == 0 || !playing || Stow >= 1f) { Held = want; Stow = 0f; }   // an empty hand, or the last one placed: at once
        }

        void Move(float dt)
        {
            Vector3 p = player.transform.position;
            float vy = 0f;
            bool jumped = !haveLast || (p - lastPos).sqrMagnitude > 25f;
            if (!jumped)
            {
                Vector3 d = p - lastPos;
                Speed = Mathf.Lerp(Speed, Mathf.Sqrt(d.x * d.x + d.z * d.z) / dt, 1f - Mathf.Exp(-8f * dt));
                vy = d.y / dt;
            }
            lastPos = p; haveLast = true;
            bool air = !player.DevMode && !player.OnGround && !player.Climbing && !player.Wet;
            if (air) airTime += dt;
            else
            {
                if (wasAir && !jumped && player.OnGround && Vy < -7f) { landPower = Mathf.Clamp01((-Vy - 5f) / 13f); landT = 0f; Kick(Random.value < 0.5f ? 0.5f * landPower : -0.5f * landPower, 2.6f * landPower, 0.10f * landPower); }
                airTime = 0f;
            }
            wasAir = air;
            Vy = vy;
            landT += dt / LandTime;
            Land = landT >= 1f ? 0f : landPower * (landT < 0.14f ? Ease(landT / 0.14f) : 1f - Ease((landT - 0.14f) / 0.86f));

            bool working = blocks.Working;
            Run = Mathf.MoveTowards(Run, player.Sprinting && Speed > 3.5f && airTime < 0.25f ? 1f : 0f, dt * 4.5f);
            Climb = Mathf.MoveTowards(Climb, player.Climbing && !working && !Clicked && (Mathf.Abs(vy) > 0.2f || Climb > 0f) ? 1f : 0f, dt * 5f);
            Swim = Mathf.MoveTowards(Swim, player.Wet && !player.OnGround && (Speed > 0.7f || vy > 0.5f) ? 1f : 0f, dt * 3f);
            Fall = Mathf.MoveTowards(Fall, air && airTime > 0.45f && vy < -8f ? 1f : 0f, dt * (vy < -8f ? 3f : 6f));
            Stride += Speed * 1.45f * dt;
            Rungs = Mathf.Repeat(Rungs + vy / 1.9f * dt * (Climb > 0f ? 1f : 0f), 1f);

            float hurt = player.Health.LastHurtTime;
            if (hurt > lastHurt + 0.01f && Time.time - hurt < 0.3f) { HurtAt = Time.time; Kick(Random.value < 0.5f ? 1.5f : -1.5f, player.Blocking ? 0.3f : 0.9f, 0.02f); }
            lastHurt = hurt;
        }

        static bool Clicked => Input.GetMouseButton(0) || Input.GetMouseButton(1);

        void Bored(float dt, bool playing)
        {
            bool busy = !playing || Speed > 0.7f || Clicked || blocks.Working || blocks.SwingTimer > 0f || player.Blocking || Eating >= 0f || Stow > 0f || Climb > 0f || Swim > 0f || Sleep.Lying
                || player.Frozen || Time.time - HurtAt < 4f;
            if (busy) { Leave(); wait = Mathf.Min(wait, FirstWait + 3f); }
            else if (Mathf.Abs(Input.GetAxisRaw("Mouse X")) + Mathf.Abs(Input.GetAxisRaw("Mouse Y")) > 0.5f && Idle == Fidget.None) still = Mathf.Min(still, 2f);   // looking round
            if (Idle == Fidget.None)
            {
                still += dt;
                if (still < wait || GameSettings.HandSway < 0.03f) return;
                var what = Fidgets.For(Held, turn++);
                still = 0f;
                if (what != Fidget.None) Begin(what);
                return;
            }
            IdleTime += dt;
            if (leaving) IdleWeight = Mathf.MoveTowards(IdleWeight, 0f, dt / 0.16f);
            if (IdleTime < Fidgets.Length(Idle) && IdleWeight > 0f) return;
            Idle = Fidget.None; IdleWeight = 0f; leaving = false; still = 0f;
            wait = Random.Range(WaitFrom, WaitTo);
        }

        // ---- the camera: it leans with a blow, sways with your run and gives when you land. The slider makes it less, or nothing. ----

        static float roll, rollVel, pitch, pitchVel, drop, dropVel, runRoll;
        static float Much => GameSettings.CameraMotion * 2f;
        /// <summary>Degrees to lean and nod, blocks to sink: PlayerController adds them to the camera.</summary>
        public static float Roll => (roll + runRoll) * Much;
        public static float Pitch => pitch * Much;
        public static float Drop => -Mathf.Max(0f, drop) * Mathf.Min(1f, Much);

        /// <summary>A push: how far it leans (degrees), nods (degrees) and sinks (blocks) at the most, before it swings back.</summary>
        public static void Kick(float lean, float nod, float sink)
        {
            rollVel += lean * 27f; pitchVel += nod * 27f; dropVel += sink * 27f;
        }

        /// <summary>
        /// A spring that pulls x back to 0: the camera, and the tools and hands that give and trail behind. In steps of a hundredth of a second,
        /// because in one long step (a slow frame, a tenth of a second) it overshoots further each time and the tool flies out of the picture.
        /// </summary>
        internal static void Spring(ref float x, ref float speed, float pull, float brake, float dt)
        {
            for (float left = Mathf.Min(dt, 0.1f); left > 0f; left -= 0.01f)
            {
                float h = Mathf.Min(left, 0.01f);
                speed += (-pull * x - brake * speed) * h; x += speed * h;
            }
        }

        internal static void Spring(ref Vector2 x, ref Vector2 speed, float pull, float brake, float dt)
        {
            Spring(ref x.x, ref speed.x, pull, brake, dt); Spring(ref x.y, ref speed.y, pull, brake, dt);
        }

        void Camera(float dt)
        {
            Spring(ref roll, ref rollVel, 130f, 17f, dt);
            Spring(ref pitch, ref pitchVel, 130f, 17f, dt);
            Spring(ref drop, ref dropVel, 130f, 17f, dt);
            roll = Mathf.Clamp(roll, -4f, 4f); pitch = Mathf.Clamp(pitch, -4f, 4f); drop = Mathf.Clamp(drop, -0.12f, 0.12f);
            runRoll = Mathf.Sin(Stride) * 0.32f * Run;
        }
    }
}
