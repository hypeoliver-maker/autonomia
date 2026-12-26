using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The drill you hold, in first person: a heavy two-handed power drill (body, motor, battery, a stepped
    /// steel bit and a grip for each hand). It is lifted slowly when you pick it up, lags behind when you
    /// turn, sways with your steps and dips when you jump or land. When you hold the mouse button the bit
    /// spins up (slowly, it is heavy), the whole drill shudders as it bites, and it kicks back when the block
    /// gives way. Reads the game, changes nothing in it. The ordinary hand (BreakEffects) is hidden meanwhile.
    /// </summary>
    public sealed partial class DrillView : MonoBehaviour
    {
        /// <summary>True while the drill is drawn (the plain first-person hand stays hidden then).</summary>
        public static bool Showing { get; private set; }

        const float MaxSpin = 1800f;   // degrees per second at full speed

        GameManager gm;
        BlockInteraction blocks;
        PlayerController player;
        Transform rig, spinner, teeth;   // the chainsaw: spinner carries the teeth on top of the bar, teeth the ones below
        MeshFilter bodyFilter, bitFilter, teethFilter;
        Material mat;

        ushort builtFor;
        DrillMode builtMode = (DrillMode)(-1);
        int builtHands = -1;

        FreeHand left, right;
        // where the hands hold on, and how they are turned (of the drill or of the chainsaw)
        Vector3 gripL, gripR; Quaternion turnL, turnR;
        float spin, angle, equip, press, lastVy, lastProgress, calm = 1f;
        Vector2 sway, swayVel;
        float dip, dipVel, kick, kickVel;

        AudioSource motor;
        AudioClip motorClip;

        static readonly Vector3 BasePos = new Vector3(0.15f, -0.27f, 0.50f);

        internal FreeHand LeftHand => left;
        internal FreeHand RightHand => right;
        /// <summary>Tests and pictures: the button is held.</summary>
        internal static bool TestPull;

        void Start()
        {
            gm = GameManager.Instance;
            blocks = GetComponent<BlockInteraction>();
            player = GetComponent<PlayerController>();
            var cam = Camera.main;
            if (cam == null) return;
            mat = BoxMesh.WhiteMaterial();

            rig = new GameObject("HeldDrill").transform;
            rig.SetParent(cam.transform, false);
            rig.localPosition = BasePos;
            bodyFilter = rig.gameObject.AddComponent<MeshFilter>();
            rig.gameObject.AddComponent<MeshRenderer>().sharedMaterial = mat;

            spinner = new GameObject("DrillBit").transform;
            spinner.SetParent(rig, false);
            spinner.localPosition = new Vector3(0f, 0f, 0.35f);
            bitFilter = spinner.gameObject.AddComponent<MeshFilter>();
            spinner.gameObject.AddComponent<MeshRenderer>().sharedMaterial = mat;
            teeth = new GameObject("SawTeeth").transform;
            teeth.SetParent(rig, false);
            teethFilter = teeth.gameObject.AddComponent<MeshFilter>();
            teeth.gameObject.AddComponent<MeshRenderer>().sharedMaterial = mat;
            rig.gameObject.SetActive(false);
            left = new FreeHand("DrillHandLeft", cam.transform, mat, true);
            right = new FreeHand("DrillHandRight", cam.transform, mat, false);

            var go = new GameObject("DrillMotor");
            go.transform.SetParent(transform, false);
            motor = go.AddComponent<AudioSource>();
            motor.loop = true; motor.playOnAwake = false; motor.spatialBlend = 0f;
        }

        // ---------------------------------------------------------------- the model

        struct Style { public Color Body, Trim, Accent, Steel, SteelDark; }

        static Style StyleOf(ushort id)
        {
            if (id == (ushort)ItemId.IndustrialDrill)
                return new Style { Body = new Color(0.30f, 0.45f, 0.78f), Trim = new Color(0.13f, 0.15f, 0.20f), Accent = new Color(0.96f, 0.78f, 0.20f), Steel = new Color(0.70f, 0.72f, 0.76f), SteelDark = new Color(0.26f, 0.28f, 0.32f) };
            if (id == (ushort)ItemId.DiamondDrill)   // titanium body, violet trim, a diamond bit
                return new Style { Body = new Color(0.72f, 0.77f, 0.88f), Trim = new Color(0.36f, 0.31f, 0.68f), Accent = new Color(0.62f, 0.93f, 1f), Steel = new Color(0.66f, 0.92f, 0.98f), SteelDark = new Color(0.28f, 0.50f, 0.60f) };
            if (id == (ushort)ItemId.VoltiteDrill)   // tier 3: white with pale blue crystal trim
                return new Style { Body = new Color(0.86f, 0.89f, 0.93f), Trim = new Color(0.16f, 0.18f, 0.24f), Accent = new Color(0.62f, 0.86f, 1f), Steel = new Color(0.74f, 0.77f, 0.82f), SteelDark = new Color(0.24f, 0.26f, 0.32f) };
            if (id == (ushort)ItemId.QuantumDrill)
                return new Style { Body = new Color(0.55f, 0.28f, 0.88f), Trim = new Color(0.15f, 0.09f, 0.25f), Accent = new Color(0.45f, 0.95f, 1f), Steel = new Color(0.78f, 0.80f, 0.92f), SteelDark = new Color(0.25f, 0.24f, 0.36f) };
            return new Style { Body = new Color(0.90f, 0.52f, 0.14f), Trim = new Color(0.30f, 0.17f, 0.09f), Accent = new Color(0.98f, 0.80f, 0.25f), Steel = new Color(0.66f, 0.67f, 0.70f), SteelDark = new Color(0.26f, 0.27f, 0.30f) };
        }

        static Color ModeLight(DrillMode m) => m == DrillMode.Single ? new Color(0.40f, 0.95f, 0.40f) : m == DrillMode.Wide3x3 ? new Color(1f, 0.75f, 0.20f) : m == DrillMode.Vein ? new Color(0.75f, 0.45f, 1f) : new Color(1f, 0.35f, 0.25f);

        void Rebuild(ushort id, DrillMode mode)
        {
            builtFor = id; builtMode = mode;
            teeth.gameObject.SetActive(id == (ushort)ItemId.Chainsaw || PowerSuit.IsClaw(id));
            teeth.localRotation = Quaternion.identity;
            spinner.localPosition = id == (ushort)ItemId.Chainsaw ? new Vector3(0f, BarHalf, 0.22f) : new Vector3(0f, 0f, 0.35f);
            spinner.localRotation = Quaternion.identity;
            if (id == (ushort)ItemId.Chainsaw) { BuildSaw(); return; }
            if (PowerSuit.IsClaw(id)) { BuildClaw(mode); return; }   // DeepDark/ClawModel.cs
            var s = StyleOf(id);
            var rubber = new Color(0.13f, 0.13f, 0.14f);

            // body: the main housing, a trim cap, side stripes, the motor at the back and the battery underneath
            var m = new ModelBuilder();
            m.Box(new Vector3(0f, 0f, 0.10f), new Vector3(0.17f, 0.19f, 0.34f), s.Body);
            m.Box(new Vector3(0f, 0.108f, 0.10f), new Vector3(0.12f, 0.03f, 0.30f), s.Trim);
            m.Box(new Vector3(0.088f, 0f, 0.10f), new Vector3(0.012f, 0.07f, 0.26f), s.Accent);
            m.Box(new Vector3(-0.088f, 0f, 0.10f), new Vector3(0.012f, 0.07f, 0.26f), s.Accent);
            m.Box(new Vector3(0f, -0.098f, 0.12f), new Vector3(0.14f, 0.012f, 0.26f), s.Trim);
            m.Box(new Vector3(0f, 0.01f, -0.14f), new Vector3(0.14f, 0.15f, 0.18f), s.Trim);
            m.Box(new Vector3(0f, 0.01f, -0.245f), new Vector3(0.10f, 0.11f, 0.03f), s.SteelDark);
            for (int i = 0; i < 3; i++) m.Box(new Vector3(0f, 0.092f, -0.20f + i * 0.055f), new Vector3(0.12f, 0.016f, 0.03f), s.SteelDark);   // cooling fins
            m.Box(new Vector3(0f, -0.135f, -0.05f), new Vector3(0.12f, 0.07f, 0.20f), s.SteelDark);                                          // battery
            m.Box(new Vector3(0f, -0.135f, 0.02f), new Vector3(0.126f, 0.03f, 0.05f), s.Accent);
            m.Box(new Vector3(0f, 0.125f, -0.02f), new Vector3(0.05f, 0.012f, 0.05f), ModeLight(mode));                                      // mode light
            // the chuck that holds the bit
            m.Box(new Vector3(0f, 0f, 0.30f), new Vector3(0.14f, 0.14f, 0.06f), s.SteelDark);
            m.Box(new Vector3(0f, 0f, 0.335f), new Vector3(0.115f, 0.115f, 0.02f), s.Accent);

            // rear grip (right hand) and side handle (left hand)
            gripR = new Vector3(0f, -0.20f, -0.13f); gripL = new Vector3(-0.23f, -0.10f, 0.16f);
            turnL = Quaternion.Euler(0f, 24f, 0f); turnR = Quaternion.identity;
            m.Box(new Vector3(0f, -0.20f, -0.13f), new Vector3(0.055f, 0.17f, 0.06f), rubber);
            m.Box(new Vector3(0f, -0.28f, -0.13f), new Vector3(0.07f, 0.025f, 0.075f), s.Trim);
            m.Box(new Vector3(-0.10f, -0.02f, 0.16f), new Vector3(0.16f, 0.04f, 0.04f), s.Steel);
            m.Box(new Vector3(-0.23f, -0.10f, 0.16f), new Vector3(0.05f, 0.16f, 0.05f), rubber);
            m.Box(new Vector3(-0.23f, -0.19f, 0.16f), new Vector3(0.065f, 0.025f, 0.065f), s.Trim);

            var old = bodyFilter.sharedMesh;
            bodyFilter.sharedMesh = m.ToMesh("DrillBody");
            if (old != null) Destroy(old);

            // the bit: stepped steel cone, each step turned a little further, with a fin you can see spinning
            var b = new ModelBuilder();
            float[] half = { 0.075f, 0.062f, 0.048f, 0.034f, 0.02f };
            float z = 0f;
            for (int i = 0; i < half.Length; i++)
            {
                float len = i == half.Length - 1 ? 0.06f : 0.085f;
                var col = i % 2 == 0 ? s.Steel : s.SteelDark;
                float twist = i * 17f;
                b.Box(new Vector3(0f, 0f, z + len / 2f), new Vector3(half[i] * 2f, half[i] * 2f, len), Quaternion.Euler(0f, 0f, twist), col);
                b.Box(new Vector3(0f, 0f, z + len / 2f), new Vector3(half[i] * 2f, half[i] * 2f, len), Quaternion.Euler(0f, 0f, twist + 45f), col);
                if (i < 4) b.Box(new Vector3(0f, 0f, z + len / 2f), new Vector3(0.012f, half[i] * 2.7f, len * 0.9f), Quaternion.Euler(0f, 0f, twist + 20f), s.Accent);
                z += len;
            }
            var oldBit = bitFilter.sharedMesh;
            bitFilter.sharedMesh = b.ToMesh("DrillBit");
            if (oldBit != null) Destroy(oldBit);
        }

        static readonly Vector3 SawPos = new Vector3(0.27f, -0.25f, 0.40f);
        static readonly Quaternion SawTurn = Quaternion.Euler(-9f, -27f, 10f);   // turned in, so you see the bar and the chain
        const float ToothGap = 0.055f, BarHalf = 0.052f, BarLong = 0.55f;
        float chain;

        /// <summary>The chainsaw: an orange body with a front handle, a pull cord and vents, and a long steel bar with a chain running round it.</summary>
        void BuildSaw()
        {
            Color body = new Color(0.88f, 0.34f, 0.15f), dark = new Color(0.62f, 0.17f, 0.13f), light = new Color(0.98f, 0.52f, 0.28f);
            Color steel = new Color(0.62f, 0.66f, 0.74f), steelDark = new Color(0.30f, 0.33f, 0.40f), grip = new Color(0.25f, 0.31f, 0.39f), black = new Color(0.12f, 0.12f, 0.14f);
            var m = new ModelBuilder();
            m.Box(new Vector3(0.01f, -0.005f, 0.03f), new Vector3(0.17f, 0.17f, 0.32f), body);
            m.Box(new Vector3(0.01f, 0.085f, 0.03f), new Vector3(0.13f, 0.03f, 0.28f), light);
            m.Box(new Vector3(0.01f, -0.095f, 0.03f), new Vector3(0.15f, 0.03f, 0.30f), dark);
            m.Box(new Vector3(0.10f, 0.0f, 0.02f), new Vector3(0.02f, 0.10f, 0.11f), grip);          // the starter with its pull cord
            m.Box(new Vector3(0.113f, 0.0f, 0.02f), new Vector3(0.012f, 0.045f, 0.05f), black);
            for (int i = 0; i < 3; i++) m.Box(new Vector3(-0.078f, 0.02f, -0.06f + i * 0.05f), new Vector3(0.012f, 0.07f, 0.025f), dark);   // vents
            m.Box(new Vector3(0.01f, 0.03f, -0.145f), new Vector3(0.10f, 0.06f, 0.03f), new Color(0.35f, 0.72f, 0.80f));   // the battery
            m.Box(new Vector3(0f, 0f, 0.205f), new Vector3(0.12f, 0.15f, 0.04f), steelDark);
            // the bar with a groove, and a rounded nose
            m.Box(new Vector3(0f, 0f, 0.22f + BarLong * 0.5f), new Vector3(0.022f, BarHalf * 2f, BarLong), steel);
            m.Box(new Vector3(0f, 0f, 0.22f + BarLong * 0.48f), new Vector3(0.026f, BarHalf * 0.9f, BarLong * 0.80f), steelDark);
            m.Box(new Vector3(0f, 0f, 0.22f + BarLong + 0.018f), new Vector3(0.022f, BarHalf * 1.4f, 0.036f), steel);
            m.Box(new Vector3(0f, 0f, 0.22f + BarLong + 0.045f), new Vector3(0.030f, BarHalf * 0.9f, 0.020f), steelDark);
            // front handle over the top, rear grip
            gripL = new Vector3(-0.02f, 0.175f, 0.10f); gripR = new Vector3(0.01f, 0.035f, -0.25f);
            turnL = Quaternion.Euler(0f, 0f, 90f); turnR = Quaternion.Euler(-90f, 0f, 0f);
            m.Box(new Vector3(-0.095f, 0.09f, 0.10f), new Vector3(0.03f, 0.19f, 0.035f), grip);
            m.Box(new Vector3(0.095f, 0.09f, 0.10f), new Vector3(0.03f, 0.19f, 0.035f), grip);
            m.Box(new Vector3(0f, 0.175f, 0.10f), new Vector3(0.22f, 0.035f, 0.04f), grip);
            m.Box(new Vector3(0.01f, 0.04f, -0.24f), new Vector3(0.05f, 0.04f, 0.18f), grip);
            m.Box(new Vector3(0.01f, -0.03f, -0.32f), new Vector3(0.05f, 0.16f, 0.04f), grip);
            m.Box(new Vector3(0.01f, -0.10f, -0.24f), new Vector3(0.05f, 0.035f, 0.18f), grip);
            var old = bodyFilter.sharedMesh;
            bodyFilter.sharedMesh = m.ToMesh("SawBody");
            if (old != null) Destroy(old);

            Mesh Teeth(float up)
            {
                var b = new ModelBuilder();
                int n = Mathf.FloorToInt((BarLong - ToothGap) / ToothGap);
                for (int i = 0; i <= n; i++)
                {
                    float z = i * ToothGap;
                    b.Box(new Vector3(0f, 0f, z), new Vector3(0.030f, 0.012f, ToothGap * 0.80f), steelDark);
                    b.Box(new Vector3(i % 2 == 0 ? 0.004f : -0.004f, up * 0.014f, z + up * 0.006f), new Vector3(0.024f, 0.022f, ToothGap * 0.42f), steel);
                }
                return b.ToMesh("SawTeeth");
            }
            var oldBit = bitFilter.sharedMesh; bitFilter.sharedMesh = Teeth(1f); if (oldBit != null) Destroy(oldBit);
            var oldTeeth = teethFilter.sharedMesh; teethFilter.sharedMesh = Teeth(-1f); if (oldTeeth != null) Destroy(oldTeeth);
        }

        // ---------------------------------------------------------------- each frame

        static float Ease(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

        bool CanRun(ushort held)
        {
            if (player.DevMode) return true;
            float cost = PowerSuit.IsClaw(held) ? Mining.DrillCost(gm.Inventory.SelectedStack, DrillMode.Single) : ItemInfo.MiningCostWh(held);
            return cost == 0 || gm.Inventory.SelectedStack.ChargeWh >= cost;
        }

        void LateUpdate()
        {
            var m = HandMotion.Instance;
            if (gm == null || rig == null || blocks == null || m == null) return;
            float dt = Time.deltaTime;
            bool playing = gm.InGame && !gm.Paused && !gm.InventoryOpen && !gm.Dead && !RocketRide.Riding && !ZipRide.Riding;
            ushort held = m.Held;
            bool saw = held == (ushort)ItemId.Chainsaw, claw = PowerSuit.IsClaw(held);
            var mode = held == gm.Inventory.SelectedId ? DrillModes.For(gm.Inventory.SelectedStack) : builtMode;   // while it is put away: as it was
            bool show = playing && (saw || DrillModes.IsDrill(held));
            Showing = show;
            bool drawn = show && m.Climb <= 0.5f;
            if (rig.gameObject.activeSelf != drawn) rig.gameObject.SetActive(drawn);
            right.Covered = claw;   // that hand is in the gauntlet (DeepDark/ClawModel.cs)
            left.Shown = right.Shown = drawn;
            if (!show)
            {
                equip = 0f; spin = 0f; press = 0f; lastVy = 0f;
                if (motor != null && motor.isPlaying) motor.Stop();
                return;
            }
            if (dt <= 0f) return;
            if (held != builtFor || mode != builtMode || builtHands != HandColours.Version) { builtHands = HandColours.Version; Rebuild(held, mode); }

            // how the vertical speed changes (steps, jumps, landings)
            dipVel -= Mathf.Clamp(m.Vy - lastVy, -25f, 25f) * 0.010f; lastVy = m.Vy;

            // lifting it into your hands takes a moment
            equip = Mathf.MoveTowards(equip, 1f, dt / 0.6f);
            float lift = 1f - Mathf.Pow(1f - equip, 3f);

            // the heavy head lags behind when you turn
            float mx = Input.GetAxisRaw("Mouse X") * GameSettings.HandSway, my = Input.GetAxisRaw("Mouse Y") * GameSettings.HandSway;
            swayVel.x -= mx * 34f;
            swayVel.y -= my * 34f;
            swayVel += (-34f * sway - 6.5f * swayVel) * dt;
            sway += swayVel * dt;
            sway = Vector2.ClampMagnitude(sway, 13f);

            dipVel += (-60f * dip - 8f * dipVel) * dt;
            dip = Mathf.Clamp(dip + dipVel * dt, -0.12f, 0.12f);

            kickVel += (-95f * kick - 11f * kickVel) * dt;
            kick += kickVel * dt;

            // the trigger: spin up while the button is held (slowly, then spin down even slower)
            bool trigger = (Input.GetMouseButton(0) || TestPull || BlockInteraction.TestDig) && CanRun(held) && !player.Frozen;
            bool biting = blocks.BreakProgress > 0f || blocks.Waiting;
            float target = trigger ? (biting ? MaxSpin : MaxSpin * 0.6f) : saw && CanRun(held) ? MaxSpin * 0.10f : 0f;   // a chainsaw idles
            // Bored: look at its side, wipe it off, and two short turns to hear if it still runs.
            float idle = m.Idle == Fidget.Wipe ? Ease(m.IdleWeight) : 0f, it = m.IdleTime;
            bool blip = idle > 0.9f && CanRun(held) && (it > 2.35f && it < 2.60f || it > 2.80f && it < 3.05f);
            if (blip) target = MaxSpin * 0.45f;
            float accel = target > spin ? 3600f : 1300f;
            spin = Mathf.MoveTowards(spin, target, accel * dt);
            angle = (angle + spin * dt) % 360f;
            if (saw)
            {
                // The chain runs forward along the top and back along the bottom; every tooth looks the same, so it can jump back a step.
                chain = Mathf.Repeat(chain + spin / MaxSpin * 1.9f * dt, ToothGap);
                spinner.localPosition = new Vector3(0f, BarHalf, 0.22f + chain);
                teeth.localPosition = new Vector3(0f, -BarHalf, 0.22f + ToothGap - chain);
            }
            else if (claw) Swipe(dt, trigger, biting);
            else spinner.localRotation = Quaternion.Euler(0f, 0f, angle);

            press = Mathf.MoveTowards(press, biting && trigger ? 1f : 0f, dt * 5f);
            if (lastProgress > 0.5f && blocks.BreakProgress == 0f && trigger) kickVel -= 1.6f;   // the block gives way
            lastProgress = blocks.BreakProgress;

            // walking: a slow, heavy roll, in step with the footsteps
            bool still = !trigger && !(claw && blocks.SwingTimer > 0f);
            calm = Mathf.MoveTowards(calm, still ? 1f : 0f, dt * (still ? 3f : 10f));
            float run = Ease(m.Run) * Ease(calm), beat = Mathf.Sin(m.Stride) * run * GameSettings.HandSway;
            float walk = Mathf.Clamp01(m.Speed / 4f) * (Mathf.Abs(m.Vy) < 1.5f ? 1f : 0.2f) * GameSettings.HandSway;
            Vector3 bob = new Vector3(Mathf.Sin(m.Stride * 0.5f) * 0.016f * walk, -Mathf.Abs(Mathf.Sin(m.Stride)) * 0.022f * walk, 0f);
            float breath = Mathf.Sin(Time.time * 1.2f) * 0.003f;

            Vector3 shudder = Vector3.zero;
            if (biting && spin > 300f) shudder = Random.insideUnitSphere * 0.0035f * (spin / MaxSpin);

            Vector3 pos = (saw ? SawPos : claw ? ClawPos + clawAt : BasePos) + bob + shudder
                + new Vector3(-sway.x * 0.0035f, sway.y * 0.003f + dip + breath - (1f - lift) * 0.45f, kick * 0.12f + press * 0.045f);
            var rot = (saw ? SawTurn : claw ? clawTurn : Quaternion.identity) * Quaternion.Euler(3f + sway.y + kick * 18f + press * 2f + (1f - lift) * 38f + bob.y * 40f,
                                                 -4f + sway.x + bob.x * 30f, -sway.x * 0.45f + bob.x * 25f);
            // Running: held low across the body, swinging from side to side with your steps.
            if (run > 0f && claw) { pos += new Vector3(0.03f * beat, -0.045f * beat - 0.03f * run, -0.085f * beat); rot = Quaternion.Euler(10f * beat, 0f, 3f * beat) * rot; }
            else if (run > 0f)
            {
                pos += new Vector3(-0.02f + 0.045f * beat / Mathf.Max(run, 0.01f), -0.055f, -0.05f) * run;
                rot = Quaternion.Euler(9f * run, -20f * run + 5f * beat, 7f * run + 5f * beat) * rot;
            }
            if (m.Fall > 0f) pos += new Vector3(0f, 0.07f, -0.02f) * Ease(m.Fall);
            if (m.Land > 0f) { pos += new Vector3(0f, -0.10f, 0f) * m.Land; rot = Quaternion.Euler(9f * m.Land, 0f, 0f) * rot; }
            float wipe = 0f, along = 0f;
            if (idle > 0f)
            {
                float turn = Ease(it / 0.6f) * (1f - Ease((it - 3.1f) / 0.5f)) * idle;
                pos += (saw ? new Vector3(0.02f, 0.06f, 0.04f) : claw ? new Vector3(-0.05f, 0.075f, 0.05f) : new Vector3(0.10f, 0.065f, 0.06f)) * turn;
                rot = Quaternion.Slerp(Quaternion.identity, saw ? Quaternion.Euler(4f, -16f, 6f) : claw ? Quaternion.Euler(-10f, -34f, 14f) : Quaternion.Euler(6f, -52f, -8f), turn) * rot;
                wipe = Ease((it - 0.55f) / 0.35f) * (1f - Ease((it - 1.95f) / 0.35f)) * idle;
                along = 0.5f - 0.5f * Mathf.Cos((it - 0.7f) * 5.4f);
                if (blip) pos += Random.insideUnitSphere * 0.002f;
            }
            float away = Mathf.Max(Ease(m.Stow), Ease(m.Climb * 2f));
            if (away > 0f) { pos += new Vector3(0.03f, -0.50f, -0.05f) * away; rot = Quaternion.Euler(30f * away, 0f, 0f) * rot; }
            rig.localPosition = pos;
            rig.localRotation = rot;
            if (drawn)
            {
                Vector3 lean = bob * 0.5f;
                var hold = new HandReach { At = pos + rot * gripL, Turn = rot * turnL, Shape = HandShape.Fist, Weight = 1f };
                right.Place(new HandReach { At = pos + rot * gripR, Turn = rot * turnR, Shape = HandShape.Fist, Weight = 1f }, lean);
                if (claw)   // worn on one hand: the other one is free
                {
                    CuffOn(right.Arm, pos, rot);
                    hold = HandReach.Away(true);
                    float swing = Mathf.Sin(m.Stride) * Mathf.Lerp(0.25f, 1f, GameSettings.HandSway);
                    hold.Lay(HandView.Pump(true, swing), HandView.PumpTurn(true, swing), HandShape.Fist, run);
                    hold.At += bob;
                }
                if (wipe > 0f)
                {
                    Vector3 top = pos + rot * new Vector3(-0.02f, saw ? 0.105f : claw ? 0.080f : 0.128f, claw ? Mathf.Lerp(-0.08f, 0.06f, along) : Mathf.Lerp(-0.05f, 0.22f, along)), fingers = rot * (saw ? new Vector3(0.75f, 0.10f, 0.45f) : new Vector3(0.90f, 0.05f, 0.10f));
                    hold.Lay(top - fingers.normalized * 0.09f + rot * Vector3.up * 0.022f, fingers, rot * Vector3.down, HandShape.Open, wipe);
                }
                left.Place(hold, lean);
            }

            // the motor
            if (motor != null)
            {
                float k = Mathf.Clamp01(spin / MaxSpin);
                if (k > 0.02f)
                {
                    if (motorClip == null) motorClip = SoundLib.MakeLoop(SoundLib.LoopKind.Drill);
                    if (motor.clip != motorClip) motor.clip = motorClip;
                    if (!motor.isPlaying) motor.Play();
                    motor.pitch = claw ? 1.1f + 0.7f * k : saw ? 0.42f + 0.75f * k : 0.55f + 0.85f * k;
                    motor.volume = Mathf.Clamp01(k * (claw ? 0.22f : 0.55f) * GameSettings.Volume(SoundGroup.Player));
                }
                else if (motor.isPlaying) motor.Stop();
            }
        }

        void OnDestroy()
        {
            Showing = false;
            if (rig != null) Destroy(rig.gameObject);
            left?.Destroy(); right?.Destroy();
        }
    }
}
