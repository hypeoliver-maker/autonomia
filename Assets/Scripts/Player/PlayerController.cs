using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// First-person walking with simple voxel collision. WASD to walk, mouse to look, Space to jump
    /// (needed to climb the hills), Shift to sprint, hold Left Ctrl to crouch. In dev mode you fly: Space up, Left Ctrl down.
    /// Crouch and press Space on the ground: a quick dash of one block the way you walk (backwards if you stand still) that
    /// no enemy can hit (Combat/CombatSettings.cs).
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
        /// <summary>In the safe part of a dash: nothing hits you.</summary>
        public bool Dodging => Time.time < dashSafeUntil;
        /// <summary>When the last dash began.</summary>
        public float DashedAt { get; private set; } = -10f;
        float dashLeft, dashSafeUntil = -10f;   // blocks still to go
        Vector3 dashDir;
        public float Yaw { get => yaw; set => yaw = value; }
        public float Pitch { get => pitch; internal set => pitch = value; }   // up/down look, for other players to see (Net/)

        /// <summary>The jetpack is thrusting or the hoverpack is hovering this frame (the pack burns fuel or power; sent to the host in the pose).</summary>
        public bool Thrusting { get; private set; }
        bool hovering;   // hoverpack engaged: Space again in the air switches it on and off

        Vector3 velocity;
        float yaw, pitch;
        bool grounded;
        bool wasGrounded = true;
        float fallStartY;

        void Awake() { Health = GetComponent<PlayerHealth>(); Food = GetComponent<PlayerFood>(); Stamina = GetComponent<PlayerStamina>(); }

        public void Teleport(Vector3 p)
        {
            RocketRide.Instance?.Cancel();   // moved away some other way: no longer in the rocket
            transform.position = p;
            velocity = Vector3.zero;
            stepLag = 0f;
            dashLeft = 0f;
            fallStartY = p.y;
            wasGrounded = true;
        }

        /// <summary>In a rocket (Rocket/RocketRide.cs): it says where you are, walking and falling stop.</summary>
        public void Sit(Vector3 p)
        {
            transform.position = p;
            velocity = push = Vector3.zero;
            fallStartY = p.y;
            wasGrounded = true; grounded = true;
        }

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
            Thrusting = Sprinting = false;
            if (Frozen || world == null) return;

            float dt = Mathf.Min(Time.deltaTime, 0.05f);

            yaw += Input.GetAxis("Mouse X") * GameSettings.Sensitivity;
            pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * GameSettings.Sensitivity * (GameSettings.InvertY ? -1f : 1f), -89f, 89f);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (CameraPivot != null)
            {
                eye = Mathf.MoveTowards(eye, Crouching && !DevMode ? CrouchEyeHeight : EyeHeight, 3f * Time.deltaTime);
                stepLag = Mathf.MoveTowards(stepLag, 0f, StepGlide * Time.deltaTime);
                CameraPivot.localPosition = new Vector3(0f, eye - stepLag, 0f);
                CameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            }

            if (RocketRide.Riding) return;   // you only look round; the rocket does the rest

            float fwd = (Held(KeyCode.W) ? 1f : 0f) - (Held(KeyCode.S) ? 1f : 0f);
            float right = (Held(KeyCode.D) ? 1f : 0f) - (Held(KeyCode.A) ? 1f : 0f);
            Vector3 wish = transform.forward * fwd + transform.right * right;
            if (wish.sqrMagnitude > 1f) wish.Normalize();
            bool sprint = Held(KeyCode.LeftShift) && !(Crouching && !DevMode);
            Sprinting = sprint && !DevMode && wish != Vector3.zero && Stamina.Sprint(dt);

            if (DevMode)
            {
                float speed = sprint ? 40f : 12f;
                float up = (Held(KeyCode.Space) ? 1f : 0f) - (Held(KeyCode.LeftControl) ? 1f : 0f);
                velocity = wish * speed + Vector3.up * (up * speed * 0.7f);
            }
            else
            {
                float speed = Crouching ? CrouchSpeed : Sprinting ? 6.5f * Skills.RunSpeed * Classes.RunSpeed : 4.5f;
                if (Slowed) speed *= WizardBrain.SlowPace;
                float keepX = velocity.x, keepZ = velocity.z;   // the jetpack keeps its sideways speed
                var liquid = LiquidAt(world, transform.position);
                var kind = LiquidSettings.For(liquid);   // Liquids/LiquidSettings.cs: water, oil, lava
                if (kind != null) speed *= kind.PlayerSpeed;
                velocity.x = wish.x * speed + push.x;
                velocity.z = wish.z * speed + push.z;
                if (Crouching && grounded && liquid == BlockType.Air && Down(KeyCode.Space)) TryDash(wish);
                if (dashLeft > 0f)
                {
                    float step = Mathf.Min(dashLeft, CombatSettings.DashDistance / CombatSettings.DashTime * dt);
                    dashLeft = liquid != BlockType.Air ? 0f : dashLeft - step;
                    velocity.x = dashDir.x * step / dt;
                    velocity.z = dashDir.z * step / dt;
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
                else
                {
                    velocity.y = Mathf.Max(velocity.y - Moon.GravityAt(transform.position) * dt, -60f);   // the moon pulls far less: jumps go seven blocks up
                    if (grounded && !Crouching && Held(KeyCode.Space)) velocity.y = 8.6f;
                    FlyWithPack(dt, wish, speed, keepX, keepZ);
                }
                float burn = kind != null ? kind.PlayerDamagePerSecond : 0f;
                if (InFire(world, transform.position)) burn = Mathf.Max(burn, LiquidSettings.FireDamagePerSecond);
                if (burn > 0f)
                {
                    lavaTimer -= dt;
                    if (lavaTimer <= 0f) { lavaTimer = 1f / burn; Health.Damage(1, true); } // lava: a heart per second
                }
            }

            edgeGuard = Crouching && !DevMode && grounded && LiquidAt(world, transform.position) == BlockType.Air;
            Move(world, velocity * dt);
            KeepInsideWorld();
            HandleFallDamage();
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
            var kind = Packs.KindOf(local.Equip[(int)EquipSlot.Pack]);
            if (kind != PackKind.Hoverpack) hovering = false;
            if (kind == PackKind.Jetpack && !grounded)
            {
                // Momentum: the sideways speed can only change slowly while you are in the air with the jetpack on.
                float top = speed * PackSettings.JetpackSpeedFactor;
                velocity.x = Mathf.MoveTowards(keepX, wish.x * top, PackSettings.JetpackAirControl * dt) + push.x;
                velocity.z = Mathf.MoveTowards(keepZ, wish.z * top, PackSettings.JetpackAirControl * dt) + push.z;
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

        /// <summary>Crouch + jump: one block the way you are walking, or straight back if you stand still.</summary>
        void TryDash(Vector3 wish)
        {
            if (Time.time - DashedAt < CombatSettings.DashEvery || !Stamina.TrySpend(CombatSettings.DashStamina)) return;
            dashDir = wish.sqrMagnitude > 0.01f ? wish.normalized : -transform.forward;
            dashLeft = CombatSettings.DashDistance;
            DashedAt = Time.time;
            dashSafeUntil = Time.time + CombatSettings.DashSafe;
            Sfx.Dash();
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
                if (dist > 3f) Health.Damage(Mathf.FloorToInt(dist - 3f), true);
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

        // ---- half blocks: walked up and down without a jump (World/HalfBlocks.cs) ----

        bool onFloor;      // stood on something when this move began
        float stepLag;     // how much the eyes are still behind the feet after such a step, so the view glides instead of jumping
        const float StepGlide = 4.5f;   // blocks a second

        bool StepUp(VoxelWorld world, ref Vector3 p)
        {
            if (!onFloor) return false;
            var up = p;
            up.y = Mathf.Floor((p.y + 2f * Eps) * 2f) / 2f + HalfBlocks.Height + Eps;
            if (Collides(world, up)) return false;
            Glide(up.y - p.y);
            p = up;
            return true;
        }

        // Off the edge of a half step: straight down onto the ground below it, not half a second in the air.
        void StepDown(VoxelWorld world)
        {
            if (!onFloor || grounded || velocity.y > 0f || DevMode || Thrusting) return;
            Vector3 p = transform.position;
            float y = Mathf.Ceil(p.y * 2f - 4f * Eps) / 2f - HalfBlocks.Height + Eps;   // the next half level below the one it came off
            var down = new Vector3(p.x, y, p.z);
            if (p.y - y > HalfBlocks.Height + 2f * Eps || Collides(world, down) || !Collides(world, down + Vector3.down * (3f * Eps))) return;
            Glide(y - p.y);
            transform.position = down;
            velocity.y = 0f;
            grounded = true;
        }

        void Glide(float rise)
        {
            stepLag = Mathf.Clamp(stepLag + rise, -1f, 1f);
            if (CameraPivot != null) CameraPivot.localPosition = new Vector3(0f, eye - stepLag, 0f);
        }

        bool edgeGuard;

        /// <summary>Crouched on the ground: something solid is under some part of the feet at p (so you never step off an edge).</summary>
        static bool HasFloor(VoxelWorld world, Vector3 p)
        {
            int x0 = Mathf.FloorToInt(p.x - HalfWidth), x1 = Mathf.FloorToInt(p.x + HalfWidth);
            int z0 = Mathf.FloorToInt(p.z - HalfWidth), z1 = Mathf.FloorToInt(p.z + HalfWidth);
            int y = Mathf.FloorToInt(p.y - 0.05f);
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                    if (HalfBlocks.Blocks(world.GetBlock(x, y, z), y, p.y - 0.05f)) return true;
            return false;
        }

        void MoveX(VoxelWorld world, float dx)
        {
            if (dx == 0f) return;
            Vector3 p = transform.position;
            p.x += dx;
            if (edgeGuard && !Collides(world, p) && !HasFloor(world, p)) { velocity.x = 0f; return; }   // crouched: stay on the edge
            if (Collides(world, p) && !StepUp(world, ref p))
            {
                p.x = dx > 0f ? Mathf.Floor(p.x + HalfWidth) - HalfWidth - Eps : Mathf.Floor(p.x - HalfWidth) + 1f + HalfWidth + Eps;
                velocity.x = 0f;
            }
            transform.position = p;
        }

        void MoveZ(VoxelWorld world, float dz)
        {
            if (dz == 0f) return;
            Vector3 p = transform.position;
            p.z += dz;
            if (edgeGuard && !Collides(world, p) && !HasFloor(world, p)) { velocity.z = 0f; return; }   // crouched: stay on the edge
            if (Collides(world, p) && !StepUp(world, ref p))
            {
                p.z = dz > 0f ? Mathf.Floor(p.z + HalfWidth) - HalfWidth - Eps : Mathf.Floor(p.z - HalfWidth) + 1f + HalfWidth + Eps;
                velocity.z = 0f;
            }
            transform.position = p;
        }

        void MoveY(VoxelWorld world, float dy)
        {
            if (dy == 0f) return;
            Vector3 p = transform.position;
            p.y += dy;
            if (Collides(world, p))
            {
                if (dy > 0f)
                {
                    p.y = Mathf.Floor(p.y + BodyHeight) - BodyHeight - Eps;
                }
                else
                {
                    p.y = Mathf.Floor(p.y * 2f) / 2f + HalfBlocks.Height + Eps;   // the top of a half block, or of a whole one
                    if (Collides(world, p)) p.y = Mathf.Floor(p.y) + 1f + Eps;
                    grounded = true;
                }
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

        static bool Collides(VoxelWorld world, Vector3 p)
        {
            int x0 = Mathf.FloorToInt(p.x - HalfWidth), x1 = Mathf.FloorToInt(p.x + HalfWidth);
            int y0 = Mathf.FloorToInt(p.y), y1 = Mathf.FloorToInt(p.y + BodyHeight);
            int z0 = Mathf.FloorToInt(p.z - HalfWidth), z1 = Mathf.FloorToInt(p.z + HalfWidth);
            for (int y = y0; y <= y1; y++)
                for (int z = z0; z <= z1; z++)
                    for (int x = x0; x <= x1; x++)
                        if (HalfBlocks.Blocks(world.GetBlock(x, y, z), y, p.y)) return true;
            return false;
        }
    }
}
