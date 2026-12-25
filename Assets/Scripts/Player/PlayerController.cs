using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// First-person walking with simple voxel collision. WASD to walk, mouse to look, Space to jump
    /// (needed to climb the hills), Shift to sprint, hold Left Ctrl to crouch. In dev mode you fly: Space up, Left Ctrl down.
    /// With a sword in hand, hold the right mouse button to block; walk and press Space while you do to dodge: a big step with a
    /// little jump, the way you walk, and nothing can hit you while you are in it (numbers in Combat/CombatSettings.cs).
    /// Crouching (Oliver, 20 Dec 2026): lower eyes, slow walk, you do not step off an edge, and no screen opens
    /// (GameManager.OpenScreen): right click with a block in hand places it, even against a kiln or a machine.
    /// </summary>
    [RequireComponent(typeof(PlayerHealth), typeof(PlayerFood), typeof(PlayerStamina))]
    public sealed class PlayerController : MonoBehaviour
    {
        const float HalfWidth = 0.3f;
        const float BodyHeight = 1.8f;
        const float EyeHeight = 1.62f;
        const float CrouchEyeHeight = 1.27f;
        const float CrouchSpeed = 1.6f;
        public const KeyCode CrouchKey = KeyCode.LeftControl;
        const float Eps = 0.001f;

        /// <summary>Test hook (FlightTest, MultiplayerTest): keys "pressed" by a script instead of the keyboard. Null in a real game.</summary>
        public static System.Collections.Generic.HashSet<KeyCode> TestHeld, TestDown;
        static bool Held(KeyCode k) => TestHeld != null ? TestHeld.Contains(k) : Input.GetKey(Keys.Of(k));
        static bool Down(KeyCode k) => TestDown != null ? TestDown.Contains(k) : Input.GetKeyDown(Keys.Of(k));

        public Transform CameraPivot;
        public bool DevMode;
        public bool Frozen;

        /// <summary>Left Ctrl held while playing. While crouched no screen opens and right click places the held block.</summary>
        public bool Crouching { get; private set; }
        /// <summary>Running this frame (Shift and a direction, not crouched, not in dev mode).</summary>
        public bool Sprinting { get; private set; }
        float eye = EyeHeight;

        public PlayerHealth Health { get; private set; }
        public PlayerFood Food { get; private set; }
        public PlayerStamina Stamina { get; private set; }
        /// <summary>In the safe part of a step dodge: nothing hits you.</summary>
        public bool Dodging => Time.time < dashSafeUntil;
        /// <summary>Does a blow miss you that you could see coming for this long? Yes if you have stepped aside since it began.</summary>
        public bool Dodged(float age) => Dodging || age > 0f && Time.time - DashedAt <= age;
        /// <summary>A sword in hand and the right mouse button held: hits hurt a little less, you walk slower.</summary>
        public bool Blocking { get; private set; }
        /// <summary>When the last dodge began.</summary>
        public float DashedAt { get; private set; } = -10f;
        float dashLeft, dashSafeUntil = -10f;   // blocks still to go
        float dashAsked = -10f, groundedAt = -10f;   // when Space was last pressed for a dodge, and when you last stood on something
        Vector3 dashDir;

        /// <summary>How far through the look of a dodge you are, 0 to 1 and back to 0: the view leans into it and widens a little.</summary>
        float DashSwing => Mathf.Sin(Mathf.PI * Mathf.Clamp01((Time.time - DashedAt) / (CombatSettings.DashTime * 1.4f)));
        /// <summary>Degrees added to the field of view while you dodge (GameManager sets the camera).</summary>
        public float DashWiden => DashSwing * 9f;
        public float Yaw { get => yaw; set => yaw = value; }
        public float Pitch { get => pitch; internal set => pitch = value; }   // up/down look, for other players to see (Net/)

        /// <summary>The jetpack is thrusting or the hoverpack is hovering this frame (the pack burns fuel or power; sent to the host in the pose).</summary>
        public bool Thrusting { get; private set; }
        bool hovering;   // hoverpack engaged: Space again in the air switches it on and off

        Vector3 velocity;
        float yaw, pitch;
        bool grounded;
        /// <summary>For the hands (Models/HandMotion.cs): what the body is doing.</summary>
        public bool OnGround => grounded;
        public bool Climbing => climbing && !DevMode && !Wet;
        public bool Wet { get; private set; }
        bool wasGrounded = true;
        float fallStartY;

        void Awake() { Health = GetComponent<PlayerHealth>(); Food = GetComponent<PlayerFood>(); Stamina = GetComponent<PlayerStamina>(); }

        public void Teleport(Vector3 p)
        {
            RocketRide.Instance?.Cancel();   // moved away some other way: no longer in the rocket
            ZipRide.Instance?.Cancel();      // nor on the zip line
            seat = null;
            Sleep.Interrupted();
            transform.position = p;
            velocity = Vector3.zero;
            stepped = 0f;
            dashLeft = 0f;
            fallStartY = p.y;
            wasGrounded = true;
        }

        /// <summary>On a zip line (ZipLine/ZipRide.cs): it says where you are, no falling is counted.</summary>
        public void Carry(Vector3 p)
        {
            transform.position = p;
            velocity = push = pushed = Vector3.zero;
            dashLeft = 0f; stepped = 0f;
            fallStartY = p.y;
            wasGrounded = false; grounded = false;
        }

        /// <summary>Letting go with speed: you fly on for a moment.</summary>
        public void Fling(Vector3 v) { push = new Vector3(v.x, 0f, v.z); velocity = v; }

        /// <summary>In a rocket (Rocket/RocketRide.cs): it says where you are, walking and falling stop.</summary>
        public void Sit(Vector3 p)
        {
            transform.position = p;
            velocity = push = Vector3.zero;
            fallStartY = p.y;
            wasGrounded = true; grounded = true;
        }

        Vector3Int? seat;
        Vector3 stoodAt;
        /// <summary>On a chair (Home/): you stay there until you walk or jump.</summary>
        public bool Seated => seat != null;

        public void SitOn(Vector3Int chair)
        {
            if (seat == null) stoodAt = transform.position;
            seat = chair;
            int rot = HomeBlocks.RotOf(Home.Get(chair));
            Sit(new Vector3(chair.x + 0.5f, chair.y + 0.02f, chair.z + 0.5f) - (Vector3)Home.Forward(rot) * 0.1f);
            yaw = rot * 90f + 180f;   // your back to the back of the chair
        }

        /// <summary>Sitting or lying: only looking round. True while you do.</summary>
        bool Resting()
        {
            bool up = Held(KeyCode.W) || Held(KeyCode.A) || Held(KeyCode.S) || Held(KeyCode.D) || Held(KeyCode.Space);
            if (Sleep.Lying)
            {
                if (up && Time.time - Sleep.Since > 0.5f || Health.Current < restedHealth) Sleep.GetUp();
                restedHealth = Health.Current;
                return Sleep.Lying;
            }
            restedHealth = 0;
            if (seat == null) return false;
            var shape = Home.DefAt(seat.Value)?.Shape;
            if (!up && (shape == HomeShape.Chair || shape == HomeShape.Armchair)) { Sit(transform.position); return true; }
            Teleport(stoodAt);
            return false;
        }
        int restedHealth;

        /// <summary>A push (from a hit or a blast). Fades out with friction over a moment.</summary>
        public void Knockback(Vector3 v) { push = new Vector3(v.x, 0f, v.z); if (v.y > velocity.y) velocity.y = v.y; }

        /// <summary>A goblin wizard's magic: you walk slower for this long. Another one starts the time again, it never adds up.</summary>
        public void Slow(float seconds)
        {
            if (seconds <= 0f || DevMode) return;
            slowUntil = Time.time + seconds;
            SlowView.On(this);
        }
        float slowUntil = -10f;
        public bool Slowed => Time.time < slowUntil;
        public float SlowLeft => Mathf.Max(0f, slowUntil - Time.time);

        Vector3 push;
        Vector3 pushed;   // the part of the speed that was a push, last frame: not the player's own momentum

        public void SetDevMode(bool on)
        {
            DevMode = on;
            velocity = Vector3.zero;
            fallStartY = transform.position.y;
            wasGrounded = false;
        }

        void Update()
        {
            var world = VoxelWorld.Instance;
            Crouching = !Frozen && world != null && Held(CrouchKey);
            Thrusting = Sprinting = Blocking = false;
            if (Frozen || world == null) return;

            float dt = Mathf.Min(Time.deltaTime, 0.05f);

            yaw += Input.GetAxis("Mouse X") * GameSettings.Sensitivity;
            pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * GameSettings.Sensitivity * (GameSettings.InvertY ? -1f : 1f), -89f, 89f);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (CameraPivot != null)
            {
                eye = Mathf.MoveTowards(eye, Sleep.Lying ? 0.28f : seat != null ? 1.2f : Crouching && !DevMode ? CrouchEyeHeight : EyeHeight, (Sleep.Lying || seat != null ? 5f : 3f) * Time.deltaTime);
                stepped = Mathf.MoveTowards(stepped, 0f, (2.5f + Mathf.Abs(stepped) * 6f) * Time.deltaTime);
                CameraPivot.localPosition = new Vector3(0f, eye + stepped + HandMotion.Drop, 0f);
                float lean = DashSwing * -7f * Vector3.Dot(dashDir, transform.right);   // into a dodge to the side
                CameraPivot.localRotation = Quaternion.Euler(pitch + HandMotion.Pitch, 0f, lean + ZipRide.Roll + HandMotion.Roll);
            }

            if (RocketRide.Riding || ZipRide.Riding) return;   // you only look round; the rocket (or the zip line) does the rest

            if (Resting()) return;
            Blocking = !DevMode && Held(KeyCode.Mouse1) && GameManager.Instance?.Local != null && CombatSettings.CanBlock(GameManager.Instance.Local.Inventory.SelectedId);

            float fwd = (Held(KeyCode.W) ? 1f : 0f) - (Held(KeyCode.S) ? 1f : 0f);
            float right = (Held(KeyCode.D) ? 1f : 0f) - (Held(KeyCode.A) ? 1f : 0f);
            Vector3 wish = transform.forward * fwd + transform.right * right;
            if (wish.sqrMagnitude > 1f) wish.Normalize();
            bool sprint = Held(KeyCode.LeftShift) && !(Crouching && !DevMode);
            Sprinting = sprint && !DevMode && !Blocking && wish != Vector3.zero && Stamina.Sprint(dt);

            if (DevMode)
            {
                Wet = climbing = false;
                float speed = sprint ? 40f : 12f;
                float up = (Held(KeyCode.Space) ? 1f : 0f) - (Held(KeyCode.LeftControl) ? 1f : 0f);
                velocity = wish * speed + Vector3.up * (up * speed * 0.7f);
                pushed = Vector3.zero;
            }
            else
            {
                var worn = GameManager.Instance != null ? GameManager.Instance.Local?.Equip : null;   // power armor (DeepDark/PowerSuit.cs)
                float speed = Crouching ? CrouchSpeed : (Sprinting ? 6.5f * Skills.RunSpeed * Classes.RunSpeed : 4.5f) * PowerSuit.Pace(worn);
                if (Slowed) speed *= WizardBrain.SlowPace;
                if (Blocking) speed = Mathf.Min(speed, 4.5f * CombatSettings.BlockPace);
                // The jetpack keeps its own sideways speed. Without the push in it: that is added fresh each frame, and kept as well it
                // grew every frame, so a hit in the air threw you a hundred blocks away.
                float keepX = velocity.x == 0f ? 0f : velocity.x - pushed.x, keepZ = velocity.z == 0f ? 0f : velocity.z - pushed.z;
                var liquid = LiquidAt(world, transform.position);
                Wet = liquid != BlockType.Air;
                var kind = LiquidSettings.For(liquid);   // Liquids/LiquidSettings.cs: water, oil, lava
                if (kind != null) speed *= kind.PlayerSpeed;
                velocity.x = wish.x * speed + push.x;
                velocity.z = wish.z * speed + push.z;
                pushed = push;
                bool stepping = Blocking && wish != Vector3.zero;   // Space is a dodge now, not a jump
                if (grounded) groundedAt = Time.time;
                if (stepping && Down(KeyCode.Space)) dashAsked = Time.time;
                bool hop = false;
                if (stepping && liquid == BlockType.Air && Time.time - dashAsked <= CombatSettings.DashEarly && Time.time - groundedAt <= CombatSettings.DashLate &&
                    Time.time - DashedAt >= CombatSettings.DashEvery)
                {
                    hop = TryDash(wish);
                    dashAsked = -10f;   // once for each press, too tired or not
                }
                if (dashLeft > 0f)
                {
                    float step = Mathf.Min(dashLeft, CombatSettings.DashDistance / CombatSettings.DashTime * dt);
                    dashLeft = liquid != BlockType.Air ? 0f : dashLeft - step;
                    velocity.x = dashDir.x * step / dt;
                    velocity.z = dashDir.z * step / dt;
                    pushed = Vector3.zero;
                }
                push = Vector3.MoveTowards(push, Vector3.zero, 20f * dt);
                if (liquid != BlockType.Air)
                {
                    hovering = false;
                    // Swimming: sink slowly, Space swims up.
                    velocity.y = Mathf.Max(velocity.y - 9f * dt, -2.5f);
                    if (Held(KeyCode.Space)) velocity.y = liquid == BlockType.Water ? 3.2f : 1.5f; // lava and oil are thick
                    fallStartY = transform.position.y; // water breaks a fall
                }
                else if (Climb(fwd)) { }
                else
                {
                    velocity.y = Mathf.Max(velocity.y - Moon.GravityAt(transform.position) * dt, -60f);   // the moon pulls far less: jumps go seven blocks up
                    if (grounded && !Crouching && !stepping && dashLeft <= 0f && Held(KeyCode.Space)) velocity.y = 8.6f + PowerSuit.Jump(worn);
                    if (hop) velocity.y = CombatSettings.DashHop;
                    if (dashLeft <= 0f) FlyWithPack(dt, wish, speed, keepX, keepZ);
                }
                float burn = kind != null ? kind.PlayerDamagePerSecond : 0f;
                if (InFire(world, transform.position)) burn = Mathf.Max(burn, LiquidSettings.FireDamagePerSecond);
                if (burn > 0f)
                {
                    lavaTimer -= dt;
                    // Lava burns three half-hearts at a time: ten hearts are gone in three seconds.
                    int bite = burn > 4f ? 3 : 1;
                    if (lavaTimer <= 0f) { lavaTimer = bite / burn; Health.Damage(bite, true); if (bite > 1) Sfx.Sizzle(); }
                }
            }

            canStep = !DevMode && (wasGrounded || climbing);
            edgeGuard = Crouching && !DevMode && grounded && LiquidAt(world, transform.position) == BlockType.Air;
            Move(world, velocity * dt);
            KeepInsideWorld();
            HandleFallDamage();
        }

        bool climbing;
        /// <summary>
        /// On a ladder or ivy (Home/): walk towards the wall to climb, look steeply down while you walk to climb down, Space also climbs, crouch holds
        /// on, and otherwise you slide down gently. No fall is counted from up there.
        /// </summary>
        bool Climb(float fwd)
        {
            climbing = false;
            var p = transform.position;
            var at = Vector3Int.FloorToInt(p + Vector3.up * 0.1f);
            if (!Home.Climbable(p + Vector3.up * 0.1f)) { at = Vector3Int.FloorToInt(p + Vector3.up * 0.9f); if (!Home.Climbable(p + Vector3.up * 0.9f)) return false; }
            bool towards = Vector3.Dot(transform.forward, Home.Forward(HomeBlocks.RotOf(Home.Get(at)))) > 0.25f;
            float way = Held(KeyCode.Space) ? 1f : fwd > 0f && pitch > 50f ? -1f : fwd > 0f && towards ? 1f : fwd < 0f && !wasGrounded && towards ? -1f : 0f;
            if (way == 0f && wasGrounded) return false;   // just walking past
            climbing = true;
            hovering = false;
            velocity.y = way != 0f ? way * 3.2f : Crouching ? 0f : Mathf.Max(velocity.y - 20f * Time.deltaTime, -1.5f);
            if (velocity.y > 3.2f) velocity.y = 3.2f;
            fallStartY = p.y;
            return true;
        }

        /// <summary>
        /// Back pack flight (Items/Packs.cs, numbers in PackSettings). Jetpack: hold Space in the air to thrust, and the sideways speed carries
        /// on (momentum), so you have to steer. Hoverpack: press Space again in the air to hang still (it keeps you up), Space climbs, Left Ctrl
        /// sinks, and the sideways walking is as easy as on the ground; press Space again or land to switch it off.
        /// </summary>
        void FlyWithPack(float dt, Vector3 wish, float speed, float keepX, float keepZ)
        {
            var local = GameManager.Instance != null ? GameManager.Instance.Local : null;
            if (local == null) return;
            if (FlyWithSuit(local.Equip, dt, wish, speed, keepX, keepZ)) return;
            var kind = Packs.KindOf(local.Equip[(int)EquipSlot.Pack]);
            if (kind != PackKind.Hoverpack) hovering = false;
            if (kind == PackKind.Jetpack && !grounded)
            {
                // Momentum: the sideways speed can only change slowly while you are in the air with the jetpack on.
                float top = speed * PackSettings.JetpackSpeedFactor;
                velocity.x = Mathf.MoveTowards(keepX, wish.x * top, PackSettings.JetpackAirControl * dt) + push.x;
                velocity.z = Mathf.MoveTowards(keepZ, wish.z * top, PackSettings.JetpackAirControl * dt) + push.z;
                pushed = push;
                if (Held(KeyCode.Space) && Packs.CanFly(local))
                {
                    velocity.y = Mathf.Min(velocity.y + PackSettings.JetpackThrust * dt, PackSettings.JetpackMaxClimb);
                    Thrusting = true;
                }
            }
            else if (kind == PackKind.Hoverpack)
            {
                if (grounded || !Packs.CanFly(local)) hovering = false;
                else if (Down(KeyCode.Space)) hovering = !hovering;
                if (hovering)
                {
                    velocity.y = (Held(KeyCode.Space) ? PackSettings.HoverpackClimb : 0f) - (Held(CrouchKey) ? PackSettings.HoverpackDescend : 0f);
                    Thrusting = true;
                }
            }
        }

        float airTime;      // since the ground was left
        bool suitFlight;    // the jets or the glide were used since then: you steer now, you do not walk on air
        /// <summary>The wings of the power armor are out (DeepHud).</summary>
        public bool Gliding { get; private set; }

        /// <summary>
        /// The jets of the power armor (DeepDark/PowerSuit.cs): hold Space in the air to climb; from level 2 hold the crouch key while you fall
        /// to glide. True if the chestplate has jets: then the pack on your back does not fly.
        /// </summary>
        bool FlyWithSuit(ItemStack[] equip, float dt, Vector3 wish, float speed, float keepX, float keepZ)
        {
            Gliding = false;
            int jets = PowerSuit.Worn(equip, Upgrade.Jets);
            if (jets == 0) return false;
            hovering = false;
            if (grounded) { airTime = 0f; suitFlight = false; return true; }
            airTime += dt;
            bool climb = Held(KeyCode.Space) && airTime > PowerSuit.JetsAfter;
            Gliding = !climb && jets >= 2 && Held(CrouchKey) && velocity.y < 0f;
            if (climb)
            {
                velocity.y = Mathf.Min(velocity.y + PowerSuit.JetsThrust * dt, PowerSuit.JetsClimb + PowerSuit.JetsClimbMore * (jets - 1));
                Thrusting = suitFlight = true;
            }
            else if (Gliding)
            {
                velocity.y = Mathf.MoveTowards(velocity.y, -PowerSuit.GlideSink, 60f * dt);
                fallStartY = transform.position.y;   // that is no fall
                suitFlight = true;
            }
            if (!suitFlight) return true;
            float top = Gliding ? 4.5f * PowerSuit.Pace(equip) * PowerSuit.GlidePace : speed * (PowerSuit.JetsPace + PowerSuit.JetsPaceMore * (jets - 1));
            velocity.x = Mathf.MoveTowards(keepX, wish.x * top, PowerSuit.JetsControl * dt) + push.x;
            velocity.z = Mathf.MoveTowards(keepZ, wish.z * top, PowerSuit.JetsControl * dt) + push.z;
            pushed = push;
            return true;
        }

        /// <summary>The dodge: a big step the way you are walking.</summary>
        bool TryDash(Vector3 wish)
        {
            if (!Stamina.TrySpend(CombatSettings.DashStamina)) return false;   // the bar blinks
            dashDir = wish.normalized;
            dashLeft = CombatSettings.DashDistance;
            DashedAt = Time.time;
            groundedAt = -10f;
            dashSafeUntil = Time.time + CombatSettings.DashSafe;
            Sfx.Dash();
            return true;
        }

        void HandleFallDamage()
        {
            float y = transform.position.y;
            if (DevMode || Thrusting)   // creative flight, or the pack is holding you up: the fall starts from here
            {
                fallStartY = y;
                wasGrounded = false;
                return;
            }
            if (!grounded)
            {
                fallStartY = wasGrounded ? y : Mathf.Max(fallStartY, y);
            }
            else if (!wasGrounded)
            {
                float dist = fallStartY - y;
                if (Moon.Contains(transform.position)) dist = 3f + (dist - Moon.SafeFall) * 0.3f;
                float safe = 3f + PowerSuit.SafeFall(GameManager.Instance != null ? GameManager.Instance.Local?.Equip : null);
                if (dist > safe) Health.Damage(Mathf.FloorToInt(dist - safe), true);
            }
            wasGrounded = grounded;
        }

        void KeepInsideWorld()
        {
            // The world has a fixed size: an invisible wall keeps the player inside it.
            Vector3 p = transform.position;
            float max = WorldSettings.SizeBlocks - HalfWidth - Eps;
            p.x = Mathf.Clamp(p.x, HalfWidth + Eps, max);
            p.z = Mathf.Clamp(p.z, HalfWidth + Eps, max);
            transform.position = Moon.KeepIn(p, Moon.Contains(p));
        }

        // ---- collision against the block grid ----

        void Move(VoxelWorld world, Vector3 delta)
        {
            onFloor = grounded && velocity.y <= 0f;
            grounded = false;
            float biggest = Mathf.Max(Mathf.Abs(delta.x), Mathf.Abs(delta.y), Mathf.Abs(delta.z));
            int steps = Mathf.Max(1, Mathf.CeilToInt(biggest / 0.4f)); // small steps so fast falls never skip a floor
            Vector3 sub = delta / steps;
            for (int i = 0; i < steps; i++)
            {
                MoveX(world, sub.x);
                MoveZ(world, sub.z);
                MoveY(world, sub.y);
            }
            StepDown(world);
        }

        // ---- half blocks and stairs: walked up and down without a jump (World/HalfBlocks.cs, Home/) ----

        bool onFloor;      // stood on something when this move began

        // Off the edge of a half step: straight down onto the ground below it, not half a second in the air.
        void StepDown(VoxelWorld world)
        {
            if (!onFloor || grounded || climbing || velocity.y > 0f || DevMode || Thrusting) return;
            Vector3 p = transform.position;
            float y = Mathf.Ceil(p.y * 2f - 4f * Eps) / 2f - HalfBlocks.Height + Eps;   // the next half level below the one it came off
            var down = new Vector3(p.x, y, p.z);
            if (p.y - y > HalfBlocks.Height + 2f * Eps || Collides(world, down) || !Collides(world, down + Vector3.down * (3f * Eps))) return;
            Glide(y - p.y);
            transform.position = down;
            velocity.y = 0f;
            grounded = true;
        }

        // The eyes follow such a step (up or down) a moment later.
        void Glide(float rise)
        {
            stepped = Mathf.Clamp(stepped - rise, -1f, 1f);
            if (CameraPivot != null) CameraPivot.localPosition = new Vector3(0f, eye + stepped + HandMotion.Drop, 0f);   // in this very frame, or the view jumps up and back
        }

        bool edgeGuard;

        // What the body touches. Ordinary blocks are whole; stairs, slabs, tables and so on are a few boxes each (Home.Solids).
        static readonly System.Collections.Generic.List<Bounds> boxes = new System.Collections.Generic.List<Bounds>(), touched = new System.Collections.Generic.List<Bounds>();
        bool canStep;
        float stepped;                  // the eyes glide after the body when it steps up
        const float StepHeight = 0.6f;

        /// <summary>Crouched on the ground: something solid is under some part of the feet at p (so you never step off an edge).</summary>
        static bool HasFloor(VoxelWorld world, Vector3 p) => Collides(world, p + Vector3.down * 0.05f);

        static bool Overlap(Bounds b, Vector3 p) =>
            b.min.x < p.x + HalfWidth && b.max.x > p.x - HalfWidth && b.min.z < p.z + HalfWidth && b.max.z > p.z - HalfWidth && b.min.y < p.y + BodyHeight && b.max.y > p.y;

        /// <summary>
        /// Everything solid the body would be in at p, coming from 'from'. A piece you already stand in (a door that closed on you)
        /// does not count, or you would never get out.
        /// </summary>
        static bool Touch(VoxelWorld world, Vector3 p, Vector3 from)
        {
            touched.Clear();
            int x0 = Mathf.FloorToInt(p.x - HalfWidth), x1 = Mathf.FloorToInt(p.x + HalfWidth);
            int y0 = Mathf.FloorToInt(p.y), y1 = Mathf.FloorToInt(p.y + BodyHeight);
            int z0 = Mathf.FloorToInt(p.z - HalfWidth), z1 = Mathf.FloorToInt(p.z + HalfWidth);
            for (int y = y0; y <= y1; y++)
                for (int z = z0; z <= z1; z++)
                    for (int x = x0; x <= x1; x++)
                    {
                        var t = world.GetBlock(x, y, z);
                        if (!BlockInfo.IsSolid(t)) continue;
                        if (t != BlockType.HomeShape)
                        {
                            float fill = HalfBlocks.Fill(t);
                            var whole = new Bounds(new Vector3(x + 0.5f, y + fill / 2f, z + 0.5f), new Vector3(1f, fill, 1f));
                            if (fill == 1f || Overlap(whole, p)) touched.Add(whole);
                            continue;
                        }
                        boxes.Clear();
                        Home.Solids(world, x, y, z, boxes);
                        foreach (var b in boxes) if (Overlap(b, p) && !Overlap(b, from)) touched.Add(b);
                    }
            return touched.Count > 0;
        }

        /// <summary>Up a stair, slab or other low edge without jumping. True if the body now stands on it at p.</summary>
        bool StepUp(VoxelWorld world, Vector3 p)
        {
            if (!canStep) return false;
            float top = p.y;
            foreach (var b in touched) top = Mathf.Max(top, b.max.y);
            float rise = top + Eps - p.y;
            if (rise > StepHeight) return false;
            var up = new Vector3(p.x, p.y + rise, p.z);
            var here = transform.position;
            if (Touch(world, here + Vector3.up * rise, here) || Touch(world, up, here)) return false;
            transform.position = up;
            Glide(rise);
            return true;
        }

        void MoveX(VoxelWorld world, float dx) => MoveSide(world, 0, dx);
        void MoveZ(VoxelWorld world, float dz) => MoveSide(world, 2, dz);

        void MoveSide(VoxelWorld world, int axis, float d)
        {
            if (d == 0f) return;
            Vector3 from = transform.position, p = from;
            p[axis] += d;
            bool hit = Touch(world, p, from);
            if (edgeGuard && !hit && !HasFloor(world, p)) { velocity[axis] = 0f; return; }   // crouched: stay on the edge
            if (hit)
            {
                if (StepUp(world, p)) return;
                Touch(world, p, from);
                float edge = d > 0f ? float.MaxValue : float.MinValue;
                foreach (var b in touched) edge = d > 0f ? Mathf.Min(edge, b.min[axis]) : Mathf.Max(edge, b.max[axis]);
                p[axis] = d > 0f ? edge - HalfWidth - Eps : edge + HalfWidth + Eps;
                velocity[axis] = 0f;
            }
            transform.position = p;
        }

        void MoveY(VoxelWorld world, float dy)
        {
            if (dy == 0f) return;
            Vector3 from = transform.position, p = from;
            p.y += dy;
            if (Touch(world, p, from))
            {
                float edge = dy > 0f ? float.MaxValue : float.MinValue;
                foreach (var b in touched) edge = dy > 0f ? Mathf.Min(edge, b.min.y) : Mathf.Max(edge, b.max.y);
                if (dy > 0f) p.y = edge - BodyHeight - Eps;
                else { p.y = edge + Eps; grounded = true; }
                velocity.y = 0f;
            }
            transform.position = p;
        }

        float lavaTimer;

        static bool InFire(VoxelWorld world, Vector3 p)
        {
            int x = Mathf.FloorToInt(p.x), z = Mathf.FloorToInt(p.z);
            for (int y = Mathf.FloorToInt(p.y + 0.1f); y <= Mathf.FloorToInt(p.y + 1.2f); y++)
                if (world.GetBlock(x, y, z) == BlockType.Fire) return true;
            return false;
        }

        /// <summary>Water, oil or lava the body is in (lava wins, then oil), or Air.</summary>
        static BlockType LiquidAt(VoxelWorld world, Vector3 p)
        {
            var result = BlockType.Air;
            int x = Mathf.FloorToInt(p.x), z = Mathf.FloorToInt(p.z);
            for (int y = Mathf.FloorToInt(p.y + 0.1f); y <= Mathf.FloorToInt(p.y + 1.2f); y++)
            {
                var b = world.GetBlock(x, y, z);
                if (b == BlockType.Lava) return BlockType.Lava;
                if (b == BlockType.Oil) result = BlockType.Oil;
                else if (b == BlockType.Water && result == BlockType.Air) result = BlockType.Water;
            }
            return result;
        }

        static bool Collides(VoxelWorld world, Vector3 p) => Touch(world, p, new Vector3(0f, -1000f, 0f));
    }
}
