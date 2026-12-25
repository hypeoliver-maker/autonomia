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
        int builtHands;
        DrillMode builtMode = (DrillMode)(-1);

        float spin, angle, equip, bobPhase, press, speed, lastVy, lastProgress;
        Vector2 sway, swayVel;
        float dip, dipVel, kick, kickVel;
        Vector3 lastPos;
        bool haveLast;

        AudioSource motor;
        AudioClip motorClip;

        static readonly Vector3 BasePos = new Vector3(0.15f, -0.27f, 0.50f);
        static Color Skin => HandColours.Hand;
        static Color Sleeve => HandColours.Sleeve;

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
            teeth.gameObject.SetActive(id == (ushort)ItemId.Chainsaw);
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
            Vector3 gripR = new Vector3(0f, -0.20f, -0.13f), gripL = new Vector3(-0.23f, -0.10f, 0.16f);
            m.Box(new Vector3(0f, -0.20f, -0.13f), new Vector3(0.055f, 0.17f, 0.06f), rubber);
            m.Box(new Vector3(0f, -0.28f, -0.13f), new Vector3(0.07f, 0.025f, 0.075f), s.Trim);
            m.Box(new Vector3(-0.10f, -0.02f, 0.16f), new Vector3(0.16f, 0.04f, 0.04f), s.Steel);
            m.Box(new Vector3(-0.23f, -0.10f, 0.16f), new Vector3(0.05f, 0.16f, 0.05f), rubber);
            m.Box(new Vector3(-0.23f, -0.19f, 0.16f), new Vector3(0.065f, 0.025f, 0.065f), s.Trim);

            // hands wrapped round the grips, and the arms running back out of the picture
            m.Box(gripR, new Vector3(0.078f, 0.07f, 0.078f), Skin);
            m.Box(gripR + new Vector3(0f, 0f, 0.05f), new Vector3(0.07f, 0.05f, 0.03f), Skin);
            m.Limb(gripR + new Vector3(0f, 0f, -0.04f), new Vector3(0.30f, -0.58f, -0.74f), 0.09f, Sleeve);
            m.Box(gripL, new Vector3(0.078f, 0.07f, 0.078f), Skin);
            m.Box(gripL + new Vector3(0.05f, 0f, 0f), new Vector3(0.03f, 0.05f, 0.07f), Skin);
            m.Limb(gripL + new Vector3(-0.03f, -0.03f, -0.03f), new Vector3(-0.50f, -0.58f, -0.55f), 0.09f, Sleeve);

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
        float run;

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
            Vector3 gripL = new Vector3(-0.02f, 0.17f, 0.10f), gripR = new Vector3(0.01f, -0.03f, -0.24f);
            m.Box(new Vector3(-0.095f, 0.09f, 0.10f), new Vector3(0.03f, 0.19f, 0.035f), grip);
            m.Box(new Vector3(0.095f, 0.09f, 0.10f), new Vector3(0.03f, 0.19f, 0.035f), grip);
            m.Box(new Vector3(0f, 0.175f, 0.10f), new Vector3(0.22f, 0.035f, 0.04f), grip);
            m.Box(new Vector3(0.01f, 0.04f, -0.24f), new Vector3(0.05f, 0.04f, 0.18f), grip);
            m.Box(new Vector3(0.01f, -0.03f, -0.32f), new Vector3(0.05f, 0.16f, 0.04f), grip);
            m.Box(new Vector3(0.01f, -0.10f, -0.24f), new Vector3(0.05f, 0.035f, 0.18f), grip);
            // hands and arms
            m.Box(gripL, new Vector3(0.085f, 0.07f, 0.08f), Skin);
            m.Limb(gripL + new Vector3(-0.05f, -0.01f, -0.01f), new Vector3(-0.30f, -0.55f, 0.02f), 0.075f, Sleeve);
            m.Box(new Vector3(0.01f, 0.03f, -0.25f), new Vector3(0.08f, 0.075f, 0.085f), Skin);
            m.Limb(new Vector3(0.03f, 0.0f, -0.29f), new Vector3(0.32f, -0.56f, -0.80f), 0.09f, Sleeve);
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

        bool CanRun(ushort held)
        {
            if (player.DevMode) return true;
            float cost = PowerSuit.IsClaw(held) ? Mining.DrillCost(gm.Inventory.SelectedStack, DrillMode.Single) : ItemInfo.MiningCostWh(held);
            return cost == 0 || gm.Inventory.SelectedStack.ChargeWh >= cost;
        }

        void LateUpdate()
        {
            if (gm == null || rig == null || blocks == null) return;
            float dt = Time.deltaTime;
            bool playing = gm.InGame && !gm.Paused && !gm.InventoryOpen && !gm.Dead && !RocketRide.Riding && !ZipRide.Riding;
            ushort held = gm.Inventory.SelectedId;
            bool saw = held == (ushort)ItemId.Chainsaw, claw = PowerSuit.IsClaw(held);
            var mode = DrillModes.For(gm.Inventory.SelectedStack);
            bool show = playing && (saw || DrillModes.IsDrill(held));
            Showing = show;
            if (rig.gameObject.activeSelf != show) rig.gameObject.SetActive(show);
            if (!show)
            {
                equip = 0f; spin = 0f; press = 0f; haveLast = false;
                if (motor != null && motor.isPlaying) motor.Stop();
                return;
            }
            if (dt <= 0f) return;
            if (held != builtFor || mode != builtMode || builtHands != HandColours.Version) { builtHands = HandColours.Version; Rebuild(held, mode); }

            // how fast we are moving and how the vertical speed changes (steps, jumps, landings)
            Vector3 p = player.transform.position;
            float vy = 0f;
            if (haveLast)
            {
                Vector3 d = p - lastPos;
                if (d.sqrMagnitude < 25f)
                {
                    float horizontal = Mathf.Sqrt(d.x * d.x + d.z * d.z) / dt;
                    speed = Mathf.Lerp(speed, horizontal, 1f - Mathf.Exp(-8f * dt));
                    vy = d.y / dt;
                    dipVel -= Mathf.Clamp(vy - lastVy, -25f, 25f) * 0.010f;
                }
            }
            lastPos = p; haveLast = true; lastVy = vy;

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
            bool trigger = Input.GetMouseButton(0) && CanRun(held) && !player.Frozen;
            bool biting = blocks.BreakProgress > 0f;
            float target = trigger ? (biting ? MaxSpin : MaxSpin * 0.6f) : saw && CanRun(held) ? MaxSpin * 0.10f : 0f;   // a chainsaw idles
            float accel = target > spin ? 3600f : 1300f;
            spin = Mathf.MoveTowards(spin, target, accel * dt);
            angle = (angle + spin * dt) % 360f;
            if (saw)
            {
                // The chain runs forward along the top and back along the bottom; every tooth looks the same, so it can jump back a step.
                run = Mathf.Repeat(run + spin / MaxSpin * 1.9f * dt, ToothGap);
                spinner.localPosition = new Vector3(0f, BarHalf, 0.22f + run);
                teeth.localPosition = new Vector3(0f, -BarHalf, 0.22f + ToothGap - run);
            }
            else if (claw) Swipe(dt, trigger, biting);
            else spinner.localRotation = Quaternion.Euler(0f, 0f, angle);

            press = Mathf.MoveTowards(press, biting && trigger ? 1f : 0f, dt * 5f);
            if (lastProgress > 0.5f && blocks.BreakProgress == 0f && trigger) kickVel -= 1.6f;   // the block gives way
            lastProgress = blocks.BreakProgress;

            // walking: a slow, heavy roll, in step with the footsteps
            float walk = Mathf.Clamp01(speed / 4f) * (Mathf.Abs(vy) < 1.5f ? 1f : 0.2f) * GameSettings.HandSway;
            bobPhase += speed * 1.45f * dt;
            Vector3 bob = new Vector3(Mathf.Sin(bobPhase * 0.5f) * 0.016f * walk, -Mathf.Abs(Mathf.Sin(bobPhase)) * 0.022f * walk, 0f);
            float breath = Mathf.Sin(Time.time * 1.2f) * 0.003f;

            Vector3 shudder = Vector3.zero;
            if (biting && spin > 300f) shudder = Random.insideUnitSphere * 0.0035f * (spin / MaxSpin);

            Vector3 pos = (saw ? SawPos : claw ? ClawPos + clawAt : BasePos) + bob + shudder
                + new Vector3(-sway.x * 0.0035f, sway.y * 0.003f + dip + breath - (1f - lift) * 0.45f, kick * 0.12f + press * 0.045f);
            rig.localPosition = pos;
            rig.localRotation = (saw ? SawTurn : claw ? clawTurn : Quaternion.identity) * Quaternion.Euler(3f + sway.y + kick * 18f + press * 2f + (1f - lift) * 38f + bob.y * 40f,
                                                 -4f + sway.x + bob.x * 30f, -sway.x * 0.45f + bob.x * 25f);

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
        }
    }
}
