using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The hammer, pickaxe and axes you hold, in first person: heavy two-handed tools with a wooden haft, an iron (or
    /// flint) head and both hands on the grip. Lifted slowly when picked up, lagging when you turn, rolling with
    /// your steps. While you dig, each hit is a real swing: a slow wind-up over the shoulder, a fast accelerating
    /// strike, a short stop on impact with a little recoil, then the next wind-up. The mining sound plays on the
    /// impact (BlockInteraction leaves it to us while Showing). A hammer strike asks BlockInteraction to validate the target at impact.
    /// The ordinary hand (BreakEffects) is hidden meanwhile.
    /// </summary>
    public sealed class ToolView : MonoBehaviour
    {
        /// <summary>True while a swing tool is drawn (the plain hand stays hidden, the hit sound is ours).</summary>
        public static bool Showing { get; private set; }

        public static bool IsSwingTool(ushort id) =>
            id == (ushort)ItemId.Hammer || id == (ushort)ItemId.IronPickaxe || id == (ushort)ItemId.IronAxe || id == (ushort)ItemId.FlintAxe ||
            id == (ushort)ItemId.RubyPickaxe || id == (ushort)ItemId.RubyAxe || id == (ushort)ItemId.Hoe;

        // Tool space: the haft runs up +y from the right hand (at the origin), the head's working side faces +z.
        public static readonly Vector3 GripRight = Vector3.zero, GripLeft = new Vector3(0f, 0.20f, 0f);
        /// <summary>How much of each arm is drawn back from the hand (the rest is out of the picture).</summary>
        public const float ForearmRight = 0.30f, ForearmLeft = 0.45f;
        // Camera space, below and just behind the eyes: where the arms come from.
        public static readonly Vector3 ShoulderRight = new Vector3(0.40f, -0.55f, -0.05f), ShoulderLeft = new Vector3(-0.10f, -0.50f, 0.00f);   // the body turns into the swing

        // Your own hands: the skin, or the gloves, and the sleeve of the character you play (Character/HandColours.cs).
        static Color Skin => HandColours.Hand;
        static Color SkinDark => HandColours.Knuckles;
        static Color Sleeve => HandColours.Sleeve;

        GameManager gm;
        BlockInteraction blocks;
        PlayerController player;
        Transform rig, armR, armL;
        MeshFilter toolFilter;
        Material mat;
        ushort builtFor;
        int handsVersion = -1;

        // swing: s is the pose, -1 wound up, 0 at rest, 1 at impact
        enum Stage { Idle, Raise, Hang, Strike, Hit }
        Stage stage;
        float s, stageT, fromS, raiseTime;
        bool single, digging;
        float lastSwingTimer;

        float equip, bobPhase, speed, lastVy, shake;
        Vector2 sway, swayVel;
        float dip, dipVel, kick, kickVel;
        Vector3 lastPos;
        bool haveLast;

        void Start()
        {
            gm = GameManager.Instance;
            blocks = GetComponent<BlockInteraction>();
            player = GetComponent<PlayerController>();
            var cam = Camera.main;
            if (cam == null) return;
            mat = BoxMesh.WhiteMaterial();

            rig = new GameObject("HeldTool").transform;
            rig.SetParent(cam.transform, false);
            rig.localScale = Vector3.one * Scale;
            toolFilter = rig.gameObject.AddComponent<MeshFilter>();
            rig.gameObject.AddComponent<MeshRenderer>().sharedMaterial = mat;

            var arm = ArmMesh();
            armR = MakeArm("ToolArmRight", cam.transform, arm);
            armL = MakeArm("ToolArmLeft", cam.transform, arm);
            SetVisible(false);
        }

        Transform MakeArm(string name, Transform parent, Mesh mesh)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return t;
        }

        void SetVisible(bool on)
        {
            if (rig.gameObject.activeSelf == on) return;
            rig.gameObject.SetActive(on); armR.gameObject.SetActive(on); armL.gameObject.SetActive(on);
        }

        // ---------------------------------------------------------------- the models

        static readonly Color Wood = new Color(0.50f, 0.34f, 0.19f), WoodDark = new Color(0.37f, 0.24f, 0.13f);
        static readonly Color Leather = new Color(0.24f, 0.15f, 0.09f);
        static readonly Color Iron = new Color(0.55f, 0.57f, 0.61f), IronDark = new Color(0.29f, 0.30f, 0.33f), Edge = new Color(0.82f, 0.84f, 0.87f);
        static readonly Color Flint = new Color(0.27f, 0.28f, 0.31f), FlintLight = new Color(0.43f, 0.44f, 0.48f), Cord = new Color(0.66f, 0.55f, 0.36f);
        // Ruby tools: the iron models and swings, in deep red with pink highlights.
        static readonly Color RubyMetal = new Color(0.62f, 0.07f, 0.15f), RubyDark = new Color(0.34f, 0.03f, 0.08f), RubyEdge = new Color(0.95f, 0.42f, 0.50f);

        /// <summary>A bar from a to b with a w × h cross-section (h measured toward 'up').</summary>
        internal static void Seg(ModelBuilder m, Vector3 a, Vector3 b, float w, float h, Color col, float overlap = 0.006f)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            if (len < 0.0001f) return;
            m.Box((a + b) * 0.5f, new Vector3(w, h, len + overlap), Quaternion.LookRotation(d / len, Vector3.up), col);
        }

        internal static void Fist(ModelBuilder m, Vector3 at, bool left)
        {
            m.Box(at, new Vector3(0.078f, 0.082f, 0.080f), Skin);
            m.Box(at + new Vector3(0f, 0f, 0.036f), new Vector3(0.082f, 0.070f, 0.022f), SkinDark);           // knuckles over the haft
            m.Box(at + new Vector3(left ? 0.036f : -0.036f, 0.028f, 0.012f), new Vector3(0.022f, 0.030f, 0.050f), Skin);   // thumb
        }

        static void Haft(ModelBuilder m, float top, Color wood, Color dark)
        {
            m.Box(new Vector3(0f, (top - 0.07f) * 0.5f, 0f), new Vector3(0.036f, top + 0.07f, 0.036f), wood);
            m.Box(new Vector3(0.0105f, (top - 0.07f) * 0.5f, 0f), new Vector3(0.016f, top + 0.07f, 0.0372f), dark);   // grain
            m.Box(new Vector3(0f, -0.08f, 0f), new Vector3(0.048f, 0.022f, 0.048f), dark);                         // swelled end
            m.Box(new Vector3(0f, -0.005f, 0f), new Vector3(0.041f, 0.13f, 0.041f), Leather);                       // grip wrap
            m.Box(new Vector3(0f, 0.075f, 0f), new Vector3(0.044f, 0.014f, 0.044f), Leather);
        }

        /// <summary>The held model of a swing tool (tool space, see GripRight). hands: with both fists on the haft, as you see your own.</summary>
        public static Mesh BuildTool(ushort id, bool hands = true)
        {
            var m = new ModelBuilder();
            bool ruby = id == (ushort)ItemId.RubyPickaxe || id == (ushort)ItemId.RubyAxe;
            Color iron = ruby ? RubyMetal : Iron, ironDark = ruby ? RubyDark : IronDark, edge = ruby ? RubyEdge : Edge;
            if (id == (ushort)ItemId.Hammer)
            {
                Haft(m,.52f,Wood,WoodDark);
                var copper = new Color(.78f,.39f,.17f);
                m.Box(new Vector3(0,.39f,0),new Vector3(.052f,.052f,.052f),IronDark);
                m.Box(new Vector3(0,.367f,0),new Vector3(.055f,.017f,.055f),copper);
                m.Box(new Vector3(0,.47f,0),new Vector3(.125f,.137f,.183f),IronDark);
                m.Box(new Vector3(0,.47f,.103f),new Vector3(.116f,.12f,.048f),Iron);
                m.Box(new Vector3(0,.47f,.135f),new Vector3(.107f,.112f,.018f),Edge);
                m.Box(new Vector3(0,.47f,-.112f),new Vector3(.115f,.096f,.044f),Iron);
                m.Box(new Vector3(0,.47f,-.15f),new Vector3(.11f,.058f,.034f),Edge);
                m.Box(new Vector3(0,.54f,0),new Vector3(.045f,.014f,.043f),WoodDark);
                m.Box(new Vector3(0,.47f,0),new Vector3(.136f,.043f,.043f),copper);
                m.Box(new Vector3(0,.523f,.038f),new Vector3(.127f,.009f,.084f),Iron);
                m.Box(new Vector3(0,.43f,-.066f),new Vector3(.127f,.008f,.034f),Iron);
                m.Box(new Vector3(0,.47f,0),new Vector3(.14f,.023f,.023f),Iron);
            }
            else if (id == (ushort)ItemId.IronPickaxe || id == (ushort)ItemId.RubyPickaxe)
            {
                const float top = 0.62f;
                Haft(m, top, Wood, WoodDark);
                m.Box(new Vector3(0f, 0.60f, 0f), new Vector3(0.060f, 0.088f, 0.072f), ironDark);                  // the eye
                m.Box(new Vector3(0f, 0.648f, 0f), new Vector3(0.022f, 0.012f, 0.034f), edge);                     // wedge
                // the pick: a long point curving down to the front, a shorter flat chisel to the back
                Vector3[] front = { new Vector3(0f, 0.603f, 0.03f), new Vector3(0f, 0.607f, 0.10f), new Vector3(0f, 0.594f, 0.17f), new Vector3(0f, 0.567f, 0.23f), new Vector3(0f, 0.528f, 0.276f) };
                float[] fw = { 0.052f, 0.045f, 0.036f, 0.026f }, fh = { 0.054f, 0.046f, 0.036f, 0.024f };
                for (int i = 0; i < 4; i++) Seg(m, front[i], front[i + 1], fw[i], fh[i], i == 3 ? edge : iron);
                for (int i = 0; i < 3; i++) Seg(m, front[i] + new Vector3(0f, fh[i] * 0.5f, 0f), front[i + 1] + new Vector3(0f, fh[i + 1] * 0.5f, 0f), fw[i] * 0.6f, 0.006f, edge, 0f);
                Vector3[] back = { new Vector3(0f, 0.603f, -0.03f), new Vector3(0f, 0.606f, -0.09f), new Vector3(0f, 0.594f, -0.15f), new Vector3(0f, 0.572f, -0.20f) };
                float[] bw = { 0.052f, 0.050f, 0.046f }, bh = { 0.052f, 0.040f, 0.026f };
                for (int i = 0; i < 3; i++) Seg(m, back[i], back[i + 1], bw[i], bh[i], i == 2 ? edge : iron);
                m.Box(new Vector3(0f, 0.58f, 0f), new Vector3(0.064f, 0.012f, 0.076f), ironDark);                  // collar under the eye
            }
            else if (id == (ushort)ItemId.IronAxe || id == (ushort)ItemId.RubyAxe)
            {
                const float top = 0.58f;
                Haft(m, top, Wood, WoodDark);
                const float y = 0.53f;
                m.Box(new Vector3(0f, y, 0f), new Vector3(0.058f, 0.112f, 0.076f), ironDark);                      // the eye
                m.Box(new Vector3(0f, y, -0.056f), new Vector3(0.054f, 0.084f, 0.042f), iron);                     // poll
                m.Box(new Vector3(0f, y, -0.079f), new Vector3(0.048f, 0.074f, 0.008f), ironDark);
                // the bit flares out toward the edge and grows a beard downward
                for (int i = 0; i < 10; i++)
                {
                    float t = i / 9f, z = 0.045f + 0.155f * t, w = 0.050f - 0.034f * t, h = 0.096f + 0.15f * t, cy = y - 0.05f * t;
                    m.Box(new Vector3(0f, cy, z), new Vector3(w, h, 0.024f), i < 2 ? iron * 0.85f : iron);
                }
                m.Box(new Vector3(0f, y - 0.050f, 0.207f), new Vector3(0.011f, 0.250f, 0.016f), edge);             // ground edge
                m.Box(new Vector3(0f, y + 0.058f, 0.11f), new Vector3(0.030f, 0.008f, 0.15f), edge * 0.9f);         // top bevel
                m.Box(new Vector3(0f, top + 0.003f, 0f), new Vector3(0.022f, 0.012f, 0.034f), edge);               // wedge
            }
            else if (id == (ushort)ItemId.Hoe) // a long rough haft with a wide flint blade lashed across it, its edge toward the ground
            {
                const float top = 0.66f, y = 0.61f;
                Haft(m, top, new Color(0.56f, 0.42f, 0.26f), new Color(0.43f, 0.31f, 0.18f));
                m.Box(new Vector3(0f, y, 0.036f), new Vector3(0.062f, 0.060f, 0.080f), Flint);                                              // the neck
                m.Box(new Vector3(0f, y - 0.006f, 0.100f), new Vector3(0.118f, 0.040f, 0.060f), Quaternion.Euler(16f, 0f, 0f), FlintLight);  // shoulders
                m.Box(new Vector3(0f, y - 0.036f, 0.148f), new Vector3(0.150f, 0.032f, 0.070f), Quaternion.Euler(38f, 0f, 0f), Flint);       // the blade
                m.Box(new Vector3(0.034f, y - 0.030f, 0.146f), new Vector3(0.060f, 0.030f, 0.062f), Quaternion.Euler(38f, 6f, 0f), FlintLight);
                m.Box(new Vector3(0f, y - 0.066f, 0.180f), new Vector3(0.156f, 0.016f, 0.026f), Quaternion.Euler(46f, 0f, 0f), new Color(0.62f, 0.63f, 0.67f));   // the edge
                m.Box(new Vector3(0f, y, -0.030f), new Vector3(0.050f, 0.050f, 0.026f), Flint);
                m.Box(new Vector3(0f, y - 0.044f, 0f), new Vector3(0.050f, 0.016f, 0.050f), Cord);
                m.Box(new Vector3(0f, y - 0.064f, 0f), new Vector3(0.048f, 0.014f, 0.048f), Cord * 0.85f);
                m.Box(new Vector3(0f, y + 0.040f, 0f), new Vector3(0.050f, 0.014f, 0.050f), Cord);
                m.Box(new Vector3(0.034f, y, 0.004f), new Vector3(0.008f, 0.11f, 0.016f), Quaternion.Euler(32f, 0f, 0f), Cord);
                m.Box(new Vector3(-0.034f, y, 0.004f), new Vector3(0.008f, 0.11f, 0.016f), Quaternion.Euler(-32f, 0f, 0f), Cord * 0.9f);
            }
            else // flint axe: a knapped stone head lashed to a rough haft
            {
                const float top = 0.56f;
                Haft(m, top, new Color(0.56f, 0.42f, 0.26f), new Color(0.43f, 0.31f, 0.18f));
                const float y = 0.50f;
                m.Box(new Vector3(0f, y, 0.0f), new Vector3(0.060f, 0.10f, 0.070f), Flint);
                m.Box(new Vector3(0f, y + 0.004f, 0.055f), new Vector3(0.048f, 0.12f, 0.05f), Quaternion.Euler(4f, 0f, 3f), FlintLight);
                m.Box(new Vector3(0f, y - 0.006f, 0.095f), new Vector3(0.036f, 0.15f, 0.045f), Quaternion.Euler(-5f, 0f, -4f), Flint);
                m.Box(new Vector3(0f, y - 0.010f, 0.130f), new Vector3(0.022f, 0.165f, 0.035f), Quaternion.Euler(3f, 0f, 2f), FlintLight);
                m.Box(new Vector3(0f, y - 0.012f, 0.150f), new Vector3(0.010f, 0.160f, 0.012f), new Color(0.58f, 0.59f, 0.63f));
                m.Box(new Vector3(0f, y, -0.045f), new Vector3(0.050f, 0.07f, 0.03f), Quaternion.Euler(0f, 0f, -6f), Flint);
                // lashing: bands round the haft above and below, straps crossing the head
                m.Box(new Vector3(0f, y - 0.065f, 0f), new Vector3(0.050f, 0.016f, 0.050f), Cord);
                m.Box(new Vector3(0f, y - 0.085f, 0f), new Vector3(0.048f, 0.014f, 0.048f), Cord * 0.85f);
                m.Box(new Vector3(0f, y + 0.062f, 0f), new Vector3(0.050f, 0.016f, 0.050f), Cord);
                m.Box(new Vector3(0.033f, y, 0f), new Vector3(0.008f, 0.15f, 0.016f), Quaternion.Euler(30f, 0f, 0f), Cord * 0.9f);
                m.Box(new Vector3(0.033f, y, 0f), new Vector3(0.008f, 0.15f, 0.016f), Quaternion.Euler(-30f, 0f, 0f), Cord);
                m.Box(new Vector3(-0.033f, y, 0f), new Vector3(0.008f, 0.15f, 0.016f), Quaternion.Euler(30f, 0f, 0f), Cord);
                m.Box(new Vector3(-0.033f, y, 0f), new Vector3(0.008f, 0.15f, 0.016f), Quaternion.Euler(-30f, 0f, 0f), Cord * 0.9f);
            }
            if (hands) { Fist(m, GripRight, false); Fist(m, GripLeft, true); }
            return m.ToMesh("HeldTool");
        }

        /// <summary>A unit sleeve (1 × 1 × 1 around the origin), stretched between shoulder and hand by PlaceArm.</summary>
        public static Mesh ArmMesh()
        {
            var m = new ModelBuilder();
            m.Box(Vector3.zero, Vector3.one, Sleeve);
            m.Box(new Vector3(0f, 0f, 0.47f), new Vector3(1.04f, 1.04f, 0.06f), HandColours.Cuff);
            if (HandColours.Wrapped)   // the turns of the bandage
                for (int i = 0; i < 6; i++) m.Box(new Vector3(0f, 0f, 0.34f - i * 0.13f), new Vector3(1.03f, 1.03f, 0.022f), HandColours.Cuff);
            return m.ToMesh("ToolArm");
        }

        public static void PlaceArm(Transform arm, Vector3 shoulder, Vector3 hand, float forearm)
        {
            Vector3 d = hand - shoulder;
            float len = d.magnitude;
            if (len < 0.001f) return;
            // only the forearm, aimed at the shoulder (the upper arm would sweep through the eyes on the wind-up);
            // it stops just short of the fist so the cuff meets the wrist
            Vector3 dir = d / len;
            Vector3 end = hand - dir * 0.045f, start = len > forearm ? hand - dir * forearm : shoulder;
            arm.localPosition = (start + end) * 0.5f;
            arm.localRotation = Quaternion.LookRotation(dir, Vector3.up);
            arm.localScale = new Vector3(0.072f, 0.072f, (end - start).magnitude);
        }

        // ---------------------------------------------------------------- poses

        /// <summary>The held tools are drawn a little larger than life so the head reads as heavy.</summary>
        public const float Scale = 1.15f;

        // A pose: where the right hand is (camera space), which way the haft points from it and which way the
        // head's working side (pick point, axe edge) faces.
        internal readonly struct Pose
        {
            public readonly Vector3 Hand; public readonly Quaternion Rot;
            public Pose(Vector3 hand, Vector3 haft, Vector3 face)
            {
                Hand = hand;
                Vector3 up = haft.normalized;
                Vector3 f = (face - up * Vector3.Dot(face, up)).normalized;
                Rot = Quaternion.LookRotation(f, up);
            }
        }

        // Wound up over the right shoulder, at rest, at impact. The swing runs diagonally from the upper right
        // to the crosshair, so you see the head from the side; at impact the point is just under the crosshair.
        static readonly Pose[] HammerPoses =
        {
            new Pose(new Vector3(.21f,-.035f,.43f),new Vector3(.24f,.94f,-.27f),new Vector3(-.25f,.28f,.9f)),
            new Pose(new Vector3(.30f,-.31f,.44f),new Vector3(-.12f,.92f,.33f),new Vector3(-.87f,-.25f,.55f)),
            new Pose(new Vector3(.13f,-.164f,.44f),new Vector3(-.22f,.62f,.76f),new Vector3(-.08f,-.79f,.62f)),
        };
        static readonly Pose[] PickPoses =
        {
            new Pose(new Vector3(0.26f, -0.03f, 0.48f), new Vector3(0.30f, 0.85f, -0.42f), new Vector3(-0.40f, 0.50f, 0.75f)),
            new Pose(new Vector3(0.30f, -0.30f, 0.44f), new Vector3(-0.16f, 0.94f, 0.28f), new Vector3(-0.85f, -0.15f, 0.50f)),
            new Pose(new Vector3(0.13f, -0.30f, 0.45f), new Vector3(-0.22f, 0.58f, 0.78f), new Vector3(-0.10f, -0.85f, 0.50f)),
        };
        static readonly Pose[] AxePoses =   // a more diagonal chop
        {
            new Pose(new Vector3(0.29f, -0.02f, 0.48f), new Vector3(0.45f, 0.77f, -0.40f), new Vector3(-0.45f, 0.55f, 0.70f)),
            new Pose(new Vector3(0.30f, -0.30f, 0.44f), new Vector3(-0.18f, 0.93f, 0.28f), new Vector3(-0.85f, -0.10f, 0.50f)),
            new Pose(new Vector3(0.13f, -0.30f, 0.45f), new Vector3(-0.32f, 0.52f, 0.78f), new Vector3(-0.30f, -0.85f, 0.40f)),
        };

        /// <summary>Where the tool is for pose s (-1 wound up, 0 at rest, 1 at impact), in camera space.</summary>
        public static void PoseOf(ushort id, float s, out Vector3 pos, out Quaternion rot)
        {
            var poses = id == (ushort)ItemId.Hammer ? HammerPoses : id == (ushort)ItemId.IronPickaxe || id == (ushort)ItemId.RubyPickaxe || id == (ushort)ItemId.Hoe ? PickPoses : AxePoses;
            Pose a, b; float t;
            if (s < 0f) { a = poses[0]; b = poses[1]; t = s + 1f; }
            else { a = poses[1]; b = poses[2]; t = s; }
            pos = Vector3.LerpUnclamped(a.Hand, b.Hand, t);
            rot = Quaternion.SlerpUnclamped(a.Rot, b.Rot, t);
        }

        /// <summary>Camera-space position of a point given in tool space (see GripRight), for a tool at pos / rot.</summary>
        public static Vector3 ToolPoint(Vector3 pos, Quaternion rot, Vector3 local) => pos + rot * (local * Scale);

        // ---------------------------------------------------------------- each frame

        const float FullRaise = 0.36f, FirstRaise = 0.17f, HangTime = 0.05f, StrikeTime = 0.11f, HitTime = 0.07f;

        void Begin(Stage st) { stage = st; stageT = 0f; }

        // Keep one follow-up click during the backswing. Each impact still needs
        // a fresh aim check and a live workpiece on the same station.
        BlockEntity queued, striking;
        public void HammerAt(BlockEntity bench) => queued = bench;

        void Impact(bool real)
        {
            shake = 0.09f;
            kickVel += real ? 1.25f : 0.8f;
            if (striking != null)
            {
                var target = striking;
                striking = null;
                if (blocks.ForgeImpact(target)) { shake = .115f; kickVel += 1.65f; }
                return;
            }
            if (!real) return;
            var world = VoxelWorld.Instance;
            if (world == null || blocks.BreakProgress <= 0f) return;
            var cell = blocks.BreakingCell;
            var type = world.GetBlock(cell.x, cell.y, cell.z);
            if (type != BlockType.Air && !player.DevMode) Sfx.Mining(type, cell, blocks.BreakProgress);
        }

        void StepSwing(float dt)
        {
            float slow = builtFor == (ushort)ItemId.Hammer ? .88f : builtFor == (ushort)ItemId.IronPickaxe || builtFor == (ushort)ItemId.RubyPickaxe ? 1f : 1.06f;   // axes are a touch slower to bring round
            stageT += dt;
            switch (stage)
            {
                case Stage.Idle:
                    s = Mathf.Lerp(s, 0f, 1f - Mathf.Exp(-5f * dt));
                    if (digging) { fromS = s; raiseTime = FirstRaise; single = false; Begin(Stage.Raise); }
                    break;
                case Stage.Raise:
                {
                    float u = Mathf.Clamp01(stageT / (raiseTime * slow));
                    s = Mathf.Lerp(fromS, -1f, u * u * (3f - 2f * u));
                    if (u >= 1f) Begin(Stage.Hang);
                    else if (!digging && !single) Begin(Stage.Idle);
                    break;
                }
                case Stage.Hang:
                    s = -1f - 0.04f * Mathf.Sin(Mathf.Clamp01(stageT / HangTime) * Mathf.PI);
                    if (stageT >= HangTime * slow) Begin(Stage.Strike);
                    break;
                case Stage.Strike:
                {
                    float u = Mathf.Clamp01(stageT / (StrikeTime * slow));
                    s = Mathf.Lerp(-1.04f, 1f, Mathf.Pow(u, 2.3f));     // gathering speed all the way down
                    if (u >= 1f) { Begin(Stage.Hit); Impact(!single); }
                    break;
                }
                case Stage.Hit:
                    s = 1f;
                    if (stageT >= HitTime)
                    {
                        if (digging && !single) { fromS = 1f; raiseTime = FullRaise; Begin(Stage.Raise); }
                        else { single = false; Begin(Stage.Idle); }
                    }
                    break;
            }
        }

        void LateUpdate()
        {
            if (gm == null || rig == null || blocks == null) return;
            float dt = Time.deltaTime;
            bool playing = gm.InGame && !gm.Paused && !gm.InventoryOpen && !gm.Dead && !RocketRide.Riding && !ZipRide.Riding;
            ushort held = gm.Inventory.SelectedId;
            bool show = playing && IsSwingTool(held);
            Showing = show;
            SetVisible(show);
            if (!show || held != (ushort)ItemId.Hammer) queued = striking = null;
            if (!show) { equip = 0f; s = 0f; stage = Stage.Idle; haveLast = false; return; }
            if (dt <= 0f) return;
            if (held != builtFor || toolFilter.sharedMesh == null || handsVersion != HandColours.Version)
            {
                if (handsVersion != HandColours.Version)
                {
                    handsVersion = HandColours.Version;
                    var sleeve = armR.GetComponent<MeshFilter>();
                    if (sleeve.sharedMesh != null) Destroy(sleeve.sharedMesh);
                    sleeve.sharedMesh = armL.GetComponent<MeshFilter>().sharedMesh = ArmMesh();
                }
                builtFor = held;
                var old = toolFilter.sharedMesh;
                toolFilter.sharedMesh = BuildTool(held);
                if (old != null) Destroy(old);
                equip = 0f; stage = Stage.Idle; s = 0f;
            }

            // movement: speed for the walking roll, vertical jolts for the dip
            Vector3 p = player.transform.position;
            float vy = 0f;
            if (haveLast)
            {
                Vector3 d = p - lastPos;
                if (d.sqrMagnitude < 25f)
                {
                    speed = Mathf.Lerp(speed, Mathf.Sqrt(d.x * d.x + d.z * d.z) / dt, 1f - Mathf.Exp(-8f * dt));
                    vy = d.y / dt;
                    dipVel -= Mathf.Clamp(vy - lastVy, -25f, 25f) * 0.010f;
                }
            }
            lastPos = p; haveLast = true; lastVy = vy;

            equip = Mathf.MoveTowards(equip, 1f, dt / 0.55f);
            float lift = 1f - Mathf.Pow(1f - equip, 3f);

            float mx = Input.GetAxisRaw("Mouse X") * GameSettings.HandSway, my = Input.GetAxisRaw("Mouse Y") * GameSettings.HandSway;
            swayVel.x -= mx * 30f; swayVel.y -= my * 30f;
            swayVel += (-32f * sway - 6.5f * swayVel) * dt;
            sway = Vector2.ClampMagnitude(sway + swayVel * dt, 12f);
            dipVel += (-60f * dip - 8f * dipVel) * dt;
            dip = Mathf.Clamp(dip + dipVel * dt, -0.12f, 0.12f);
            kickVel += (-130f * kick - 14f * kickVel) * dt;
            kick += kickVel * dt;

            // dig while the button is held on something that is breaking; a click (hit, use) is one swing
            digging = Input.GetMouseButton(0) && blocks.BreakProgress > 0f && !player.Frozen && equip > 0.6f;
            float sw = blocks.SwingTimer;
            if (queued != null && stage == Stage.Idle && equip >= .55f)
            {
                striking = queued;
                queued = null;
                single = true;
                fromS = s;
                raiseTime = .19f;
                Begin(Stage.Raise);
            }
            else if (!digging && sw > 0f && lastSwingTimer <= 0f && stage == Stage.Idle && equip > 0.6f)
            { single = true; fromS = s; raiseTime = FirstRaise; Begin(Stage.Raise); }
            lastSwingTimer = sw;
            StepSwing(dt);

            // walking: a slow, heavy roll; less of it mid-swing
            float walk = Mathf.Clamp01(speed / 4f) * (Mathf.Abs(vy) < 1.5f ? 1f : 0.2f) * (stage == Stage.Idle ? 1f : 0.4f) * GameSettings.HandSway;
            bobPhase += speed * 1.45f * dt;
            Vector3 bob = new Vector3(Mathf.Sin(bobPhase * 0.5f) * 0.016f * walk, -Mathf.Abs(Mathf.Sin(bobPhase)) * 0.022f * walk, 0f);
            float breath = Mathf.Sin(Time.time * 1.2f) * 0.003f;

            shake = Mathf.Max(0f, shake - dt);
            Vector3 jolt = shake > 0f ? Random.insideUnitSphere * 0.0045f * (shake / 0.09f) : Vector3.zero;

            PoseOf(held, s, out Vector3 pos, out Quaternion rot);
            pos += bob + jolt + new Vector3(-sway.x * 0.0032f, sway.y * 0.0028f + dip + breath - (1f - lift) * 0.5f + kick * 0.035f, -kick * 0.045f);
            var offset = Quaternion.Euler(sway.y + (1f - lift) * 40f + bob.y * 40f - kick * 9f, sway.x + bob.x * 30f, -sway.x * 0.4f + bob.x * 25f);
            rot = offset * rot;
            rig.localPosition = pos;
            rig.localRotation = rot;

            Vector3 lean = bob * 0.5f + new Vector3(0f, (1f - lift) * -0.3f, 0f);
            PlaceArm(armR, ShoulderRight + lean, ToolPoint(pos, rot, GripRight), ForearmRight);
            PlaceArm(armL, ShoulderLeft + lean, ToolPoint(pos, rot, GripLeft), ForearmLeft);
        }

        void OnDestroy()
        {
            Showing = false;
            if (rig != null) Destroy(rig.gameObject);
            if (armR != null) Destroy(armR.gameObject);
            if (armL != null) Destroy(armL.gameObject);
        }
    }
}
