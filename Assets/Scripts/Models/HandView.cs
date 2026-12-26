using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Your hands in first person and what the right one holds: the swords, the flint knife, food, torches, blocks and everything
    /// else that is not a two-handed tool (ToolView) or a powered one (DrillView). A sword cuts in turns of three: across, back,
    /// down from above; the knife stabs; bare fists take turns; the rest gives a short push. The left hand comes in when it has
    /// something to do: running, blocking, eating, climbing, swimming, landing, or a scene from Fidgets.cs. What the body does
    /// comes from HandMotion.cs. Reads the game, changes nothing in it.
    /// </summary>
    public sealed class HandView : MonoBehaviour
    {
        GameManager gm;
        BlockInteraction blocks;
        PlayerController player;
        Transform rig, thing, picture, glint;    // the fist, the model in it, a block or icon in place of a model
        MeshFilter fist, shape, pictureShape;
        MeshRenderer pictureLook;
        ArmRig arm;
        FreeHand left, right;                   // right: only on a ladder, with everything put away
        Material plain, blockLook, iconLook, homeLook;
        int builtFor = -1;

        enum Move { Slash, Stab, Push }

        // Where the hand is (camera space), which way the thing points and which way its working side faces: at rest, wound
        // up, at the end of the blow.
        static readonly ToolView.Pose
            SwordRest = new ToolView.Pose(new Vector3(0.33f, -0.33f, 0.50f), new Vector3(-0.20f, 0.90f, 0.40f), new Vector3(-0.72f, -0.10f, 0.62f)),
            SlashUp = new ToolView.Pose(new Vector3(0.40f, -0.08f, 0.44f), new Vector3(0.62f, 0.76f, 0.05f), new Vector3(-0.72f, 0.40f, 0.55f)),
            SlashDown = new ToolView.Pose(new Vector3(-0.02f, -0.30f, 0.54f), new Vector3(-0.80f, 0.12f, 0.58f), new Vector3(-0.38f, -0.80f, 0.35f)),
            BackUp = new ToolView.Pose(new Vector3(0.02f, -0.20f, 0.46f), new Vector3(-0.78f, 0.55f, 0.28f), new Vector3(0.45f, 0.30f, 0.80f)),
            BackDown = new ToolView.Pose(new Vector3(0.36f, -0.26f, 0.54f), new Vector3(0.66f, 0.30f, 0.68f), new Vector3(0.66f, -0.55f, 0.30f)),
            OverUp = new ToolView.Pose(new Vector3(0.21f, 0.02f, 0.42f), new Vector3(0.12f, 0.88f, -0.46f), new Vector3(-0.12f, 0.45f, 0.86f)),
            OverDown = new ToolView.Pose(new Vector3(0.10f, -0.33f, 0.54f), new Vector3(-0.18f, 0.06f, 0.98f), new Vector3(-0.08f, -0.98f, 0.12f)),
            // drawn from the left hip
            SwordSheath = new ToolView.Pose(new Vector3(-0.12f, -0.50f, 0.42f), new Vector3(-0.86f, -0.34f, 0.10f), new Vector3(-0.25f, 0.55f, 0.80f)),
            SwordGuard = new ToolView.Pose(new Vector3(0.17f, -0.25f, 0.46f), new Vector3(-0.66f, 0.74f, 0.10f), new Vector3(-0.15f, -0.25f, 0.95f)),
            KnifeRest = new ToolView.Pose(new Vector3(0.28f, -0.25f, 0.46f), new Vector3(-0.34f, 0.88f, 0.34f), new Vector3(-0.88f, -0.30f, 0.30f)),
            KnifeBack = new ToolView.Pose(new Vector3(0.33f, -0.24f, 0.34f), new Vector3(-0.28f, 0.42f, 0.86f), new Vector3(-0.55f, -0.70f, 0.30f)),
            KnifeOut = new ToolView.Pose(new Vector3(0.11f, -0.17f, 0.66f), new Vector3(-0.20f, 0.16f, 0.97f), new Vector3(-0.60f, -0.78f, 0.00f)),
            HoldRest = new ToolView.Pose(new Vector3(0.31f, -0.31f, 0.48f), new Vector3(-0.12f, 0.94f, 0.30f), new Vector3(-0.72f, -0.10f, 0.66f)),
            HoldOut = new ToolView.Pose(new Vector3(0.17f, -0.25f, 0.60f), new Vector3(-0.22f, 0.62f, 0.76f), new Vector3(-0.60f, -0.60f, 0.50f)),
            FistRest = new ToolView.Pose(new Vector3(0.31f, -0.30f, 0.46f), new Vector3(-0.45f, 0.80f, 0.10f), new Vector3(-0.30f, -0.10f, 0.95f)),
            FistOut = new ToolView.Pose(new Vector3(0.09f, -0.16f, 0.66f), new Vector3(-0.80f, 0.58f, 0.10f), new Vector3(-0.20f, -0.10f, 0.97f)),
            // running: how the thing is carried when that hand is in front
            RunSword = new ToolView.Pose(new Vector3(0.24f, -0.27f, 0.50f), new Vector3(0.16f, 0.70f, 0.70f), new Vector3(-0.60f, -0.40f, 0.62f)),
            RunHold = new ToolView.Pose(new Vector3(0.23f, -0.26f, 0.50f), new Vector3(-0.10f, 0.90f, 0.42f), new Vector3(-0.72f, -0.20f, 0.62f)),
            EatRest = new ToolView.Pose(new Vector3(0.050f, -0.275f, 0.27f), new Vector3(-0.12f, 0.93f, -0.34f), new Vector3(-0.90f, -0.10f, 0.42f)),
            // a lantern hangs, whatever the hand does
            LanternRest = new ToolView.Pose(new Vector3(0.29f, 0.02f, 0.62f), Vector3.up, new Vector3(-0.35f, 0f, 0.94f)),
            LanternOut = new ToolView.Pose(new Vector3(0.21f, 0.04f, 0.70f), new Vector3(0f, 0.94f, -0.30f), new Vector3(-0.35f, 0f, 0.94f));

        float blow = -1f;       // seconds into the blow, -1 = none
        int cut;                // which one of the three cuts (or which fist)
        bool struck, reach;     // reach: the left hand does it (a door while you hold the knife)
        float guard;            // 1 = the sword is up across the view (blocking)
        float calm = 1f;        // 0 while you strike: no running arms then
        float sinceBlow = 9f;
        int handsVersion = -1;
        float equip, lastSwing, dip, dipVel, lastVy;
        Vector2 sway, swayVel;

        static Move MoveOf(ushort id) => HeldModels.IsBlade(id) ? Move.Slash : HeldModels.IsKnife(id) ? Move.Stab : Move.Push;
        static float LengthOf(Move m) => m == Move.Slash ? 0.38f : m == Move.Stab ? 0.28f : 0.25f;

        /// <summary>Tests and pictures: a click, and the two arms.</summary>
        internal bool StrikeNow;
        internal ArmRig RightArm => arm;
        internal FreeHand LeftHand => left;
        internal int Cut => blow < 0f ? -1 : cut;

        void Start()
        {
            gm = GameManager.Instance;
            blocks = GetComponent<BlockInteraction>();
            player = GetComponent<PlayerController>();
            var cam = Camera.main;
            if (cam == null) return;
            plain = InFront(BoxMesh.WhiteMaterial());
            rig = Part("HeldThing", cam.transform, plain, out fist, out _);
            rig.localScale = Vector3.one * ToolView.Scale;
            thing = Part("HeldModel", rig, plain, out shape, out _);
            picture = Part("HeldPicture", thing, plain, out pictureShape, out pictureLook);
            arm = new ArmRig("HandArm", cam.transform, plain, false);
            left = new FreeHand("LeftHand", cam.transform, plain, true);
            right = new FreeHand("RightHand", cam.transform, plain, false);
            rig.gameObject.SetActive(false);
            arm.Shown = false;
        }

        /// <summary>A little star on whatever shines: 's' is how strong, 0 = none.</summary>
        internal static void Glint(ref Transform star, Transform camera, Material look, float s, Vector3 at, float time)
        {
            if (star == null) { if (s <= 0.02f) return; star = Arms.Part("Glint", camera, look, Star()); }
            if (star.gameObject.activeSelf != s > 0.02f) star.gameObject.SetActive(s > 0.02f);
            if (s <= 0.02f) return;
            star.localPosition = Vector3.MoveTowards(at, Vector3.zero, 0.03f);
            star.localRotation = Quaternion.Euler(0f, 0f, time * 130f);
            star.localScale = Vector3.one * (s * 1.3f);
        }
        internal static void NoGlint(Transform star) { if (star != null && star.gameObject.activeSelf) star.gameObject.SetActive(false); }
        void NoGlint() => NoGlint(glint);
        /// <summary>For the check: is the little star there?</summary>
        public bool Shines => glint != null && glint.gameObject.activeSelf;

        static Mesh Star()
        {
            var m = new ModelBuilder();
            var white = new Color(1.6f, 1.6f, 1.6f);   // bright on every side
            foreach (float a in new[] { 0f, 90f }) m.Box(Vector3.zero, new Vector3(0.052f, 0.0045f, 0.001f), Quaternion.Euler(0f, 0f, a), white);
            foreach (float a in new[] { 45f, 135f }) m.Box(Vector3.zero, new Vector3(0.026f, 0.0040f, 0.001f), Quaternion.Euler(0f, 0f, a), white);
            m.Box(Vector3.zero, new Vector3(0.011f, 0.011f, 0.002f), Quaternion.Euler(0f, 0f, 45f), white);
            return m.ToMesh("Glint");
        }

        static Transform Part(string name, Transform parent, Material look, out MeshFilter filter, out MeshRenderer renderer)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            filter = t.gameObject.AddComponent<MeshFilter>();
            renderer = t.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = look;
            return t;
        }

        /// <summary>The item's own model if it has one, with or without the fist. 'picture' gets a mesh for a block or an icon instead.</summary>
        public static Mesh BuildShape(ushort id, out Mesh picture, out bool block, bool hand = true)
        {
            var m = new ModelBuilder();
            if (hand) ToolView.Fist(m, Vector3.zero, false);
            picture = null;
            block = false;
            if (id != 0 && !HeldModels.Build(m, id))
            {
                block = HeldModels.IsBlockShape(id);
                picture = HomeBlocks.OfItem(id) != null ? HomeArt.HeldMesh(id) : block ? HeldModels.BlockMesh(id) : HeldModels.IconMesh(id);
            }
            return m.ToMesh("Held " + id);
        }

        /// <summary>Drawn in front of the world: hands and what they hold do not vanish into a wall or a ladder you stand against.</summary>
        static Material InFront(Material m) { m.SetFloat("_InFront", 0.95f); return m; }

        public static Material BlockLook() => new Material(Resources.Load<Shader>("VoxelUnlit")) { mainTexture = BlockAtlas.Create(), name = "HeldBlocks" };
        public static Material IconLook() => new Material(Resources.Load<Shader>("VoxelUnlit")) { mainTexture = ItemIcons.Atlas, name = "HeldIcons" };

        public static ToolView.Pose RestOf(ushort id)
        {
            var move = MoveOf(id);
            return id == (ushort)BlockType.Lantern ? LanternRest : move == Move.Slash ? SwordRest : move == Move.Stab ? KnifeRest : id == 0 ? FistRest : HoldRest;
        }

        /// <summary>The hand at 't' (0..1) of a blow, or at rest (t &lt; 0).</summary>
        /// <param name="cut">Swords: 0 across, 1 back again, 2 down from above.</param>
        public static void PoseOf(ushort id, float t, int cut, out Vector3 pos, out Quaternion rot)
        {
            var move = MoveOf(id);
            bool lantern = id == (ushort)BlockType.Lantern;
            var rest = RestOf(id);
            pos = rest.Hand; rot = rest.Rot;
            if (t < 0f || t >= 1f) return;
            if (move == Move.Push)
            {
                var push = lantern ? LanternOut : id == 0 ? FistOut : HoldOut;
                float k = t < 0.35f ? Ease(t / 0.35f) : 1f - Ease((t - 0.35f) / 0.65f);
                pos = Vector3.Lerp(rest.Hand, push.Hand, k); rot = Quaternion.Slerp(rest.Rot, push.Rot, k);
                return;
            }
            var back = move == Move.Stab ? KnifeBack : cut == 1 ? BackUp : cut == 2 ? OverUp : SlashUp;
            var end = move == Move.Stab ? KnifeOut : cut == 1 ? BackDown : cut == 2 ? OverDown : SlashDown;
            const float wound = 0.20f, struck = 0.46f, held = 0.56f;
            if (t < wound) Between(rest, back, Ease(t / wound), 0f, out pos, out rot);
            else if (t < struck) Between(back, end, Mathf.Pow((t - wound) / (struck - wound), 1.6f), move == Move.Slash && cut < 2 ? 0.10f : 0f, out pos, out rot);
            else if (t < held) Between(back, end, 1f, 0f, out pos, out rot);
            else Between(end, rest, Ease((t - held) / (1f - held)), 0f, out pos, out rot);
        }

        /// <summary>From one pose to another; 'arc' pushes the hand out in front halfway, so a cut runs in a curve.</summary>
        static void Between(ToolView.Pose a, ToolView.Pose b, float k, float arc, out Vector3 pos, out Quaternion rot)
        {
            pos = Vector3.Lerp(a.Hand, b.Hand, k) + Vector3.forward * (arc * Mathf.Sin(k * Mathf.PI));
            rot = Quaternion.Slerp(a.Rot, b.Rot, k);
        }

        /// <summary>A raised lantern hangs on this side of the arm: that comes in from further out, less so when the lantern crosses over.</summary>
        public static Vector3 LeanFor(ushort id, float x = 0.29f) => id == (ushort)BlockType.Lantern ? new Vector3(Mathf.Lerp(-0.05f, 0.30f, (x + 0.12f) / 0.41f), 0f, 0.05f) : Vector3.zero;

        static float Ease(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

        void Rebuild(ushort id)
        {
            builtFor = id;
            if (shape.sharedMesh != null) Destroy(shape.sharedMesh);
            if (pictureShape.sharedMesh != null) Destroy(pictureShape.sharedMesh);
            shape.sharedMesh = BuildShape(id, out var mesh, out bool block, false);
            pictureShape.sharedMesh = mesh;
            if (mesh != null) pictureLook.sharedMaterial = HomeBlocks.OfItem(id) != null ? homeLook ??= InFront(new Material(HomeArt.ItemMaterial)) : block ? blockLook ??= InFront(BlockLook()) : iconLook ??= InFront(IconLook());
            picture.gameObject.SetActive(mesh != null);
            equip = 0f; blow = -1f; sinceBlow = 9f;
            thing.localPosition = Vector3.zero; thing.localRotation = Quaternion.identity;
        }

        void Hide()
        {
            if (!rig.gameObject.activeSelf && !left.Shown && !right.Shown && !arm.Shown) return;
            rig.gameObject.SetActive(false); NoGlint();
            arm.Shown = false; left.Shown = false; right.Shown = false;
        }

        void LateUpdate()
        {
            var m = HandMotion.Instance;
            if (gm == null || rig == null || blocks == null || m == null) return;
            float dt = Time.deltaTime;
            ushort held = m.Held;
            bool playing = gm.InGame && !gm.Paused && !gm.InventoryOpen && !gm.Dead && !RocketRide.Riding && !ZipRide.Riding;
            bool other = ToolView.IsSwingTool(held) || held == (ushort)ItemId.Chainsaw || DrillModes.IsDrill(held);   // their own views draw those
            if (!playing || other)
            {
                equip = 0f; blow = -1f; lastSwing = 0f; lastVy = 0f; guard = 0f;
                if (playing && m.Climb > 0.5f) { rig.gameObject.SetActive(false); NoGlint(); arm.Shown = false; Ladder(m); } else Hide();
                return;
            }
            if (handsVersion != HandColours.Version)   // another skin or sleeve: another player's hands
            {
                handsVersion = HandColours.Version;
                fist.sharedMesh = null;
            }
            if (held != builtFor) Rebuild(held);
            if (dt <= 0f) return;

            // How you move: a dip when you jump or land, the hands trailing behind when you look round.
            float step = Mathf.Min(dt, 0.04f);   // the springs stay calm through a slow frame
            dipVel -= Mathf.Clamp(m.Vy - lastVy, -25f, 25f) * 0.008f; lastVy = m.Vy;
            dipVel += (-70f * dip - 9f * dipVel) * step;
            dip = Mathf.Clamp(dip + dipVel * step, -0.10f, 0.10f);
            swayVel.x -= Input.GetAxisRaw("Mouse X") * 22f * GameSettings.HandSway; swayVel.y -= Input.GetAxisRaw("Mouse Y") * 22f * GameSettings.HandSway;
            swayVel += (-45f * sway - 9f * swayVel) * step;
            sway = Vector2.ClampMagnitude(sway + swayVel * step, 9f);

            var rest = RestOf(held);
            Blow(held, dt, m);
            calm = Mathf.MoveTowards(calm, blow < 0f && sinceBlow > 0.25f ? 1f : 0f, dt * (blow < 0f ? 3f : 12f));
            bool fists = held == 0, leftFist = fists && blow >= 0f && cut == 1 || blow >= 0f && reach;
            float t = blow < 0f ? -1f : blow / Length(held);
            PoseOf(held, leftFist ? -1f : t, cut, out var pos, out var rot);
            var spare = HandReach.Away(true);   // the left hand
            var rightShape = HandShape.Fist;
            float swinging = GameSettings.HandSway;

            // Running: both arms go, in step with your feet.
            float run = Ease(m.Run) * Ease(calm) * (1f - guard);
            float beat = Mathf.Sin(m.Stride) * Mathf.Lerp(0.25f, 1f, swinging);
            if (run > 0f)
            {
                var carry = MoveOf(held) == Move.Slash ? RunSword : held == (ushort)BlockType.Lantern ? LanternRest : fists ? FistRest : RunHold;
                float much = held == (ushort)BlockType.Lantern ? 0.25f : MoveOf(held) == Move.Slash ? 0.8f : 1f;
                pos = Vector3.Lerp(pos, held == (ushort)BlockType.Lantern ? carry.Hand + new Vector3(0f, 0.02f, -0.06f) * beat : Pump(false, -beat * much), run);
                rot = Quaternion.Slerp(rot, Quaternion.Euler(beat * 20f * much, 0f, 0f) * (fists ? PumpTurn(false, -beat) : carry.Rot), run);
                spare.Lay(Pump(true, beat), PumpTurn(true, beat), HandShape.Fist, run);
            }
            // Swimming: the free arm pulls, the other keeps what it holds up.
            float swim = Ease(m.Swim) * Ease(calm) * (1f - run);
            if (swim > 0f)
            {
                float k = Mathf.Repeat(Time.time * 0.75f, 1f), pull = k < 0.62f ? Ease(k / 0.62f) : 1f - Ease((k - 0.62f) / 0.38f), wide = Mathf.Sin(k * Mathf.PI * 2f);
                spare.Lay(Vector3.Lerp(new Vector3(-0.09f, -0.20f, 0.58f), new Vector3(-0.46f, -0.36f, 0.26f), pull) + new Vector3(-0.05f, -0.03f, 0f) * wide,
                    Vector3.Lerp(new Vector3(0.10f, 0.45f, 0.88f), new Vector3(-0.55f, 0.60f, 0.58f), pull), Vector3.Lerp(new Vector3(-0.55f, -0.75f, 0.30f), new Vector3(-0.20f, -0.40f, -0.90f), pull), HandShape.Open, swim);
                pos += new Vector3(0.02f, 0.015f, -0.04f) * (swim * pull);
            }
            // A long fall: the arms go up and flutter. A hard landing: a hand to the ground.
            float fall = Ease(m.Fall) * Ease(calm);
            if (fall > 0f)
            {
                float a = Time.time * 13f;
                spare.Lay(new Vector3(-0.33f + 0.012f * Mathf.Sin(a * 0.7f), -0.10f + 0.022f * Mathf.Sin(a), 0.44f), new Vector3(-0.42f + 0.10f * Mathf.Sin(a * 0.8f), 0.86f, 0.20f), new Vector3(0.25f, -0.35f, 0.88f), HandShape.Open, fall);
                pos += new Vector3(0.03f, 0.10f + 0.016f * Mathf.Sin(a + 1.6f), -0.02f) * fall;
            }
            if (m.Land > 0f)
            {
                spare.Lay(new Vector3(-0.20f, -0.33f - 0.03f * m.Land, 0.47f), new Vector3(0.12f, 0.42f, 0.90f), new Vector3(0.05f, -0.92f, 0.36f), HandShape.Open, Mathf.Clamp01(m.Land * 1.6f));
                pos += new Vector3(0.015f, -0.085f, 0.015f) * m.Land;
                rot = Quaternion.Euler(9f * m.Land, 0f, 0f) * rot;
            }
            // Something to do while you stand still.
            float up = 0f, spin = 0f, shine = 0f; Vector3 shineAt = Vector3.zero;
            if (m.Idle != Fidget.None && m.Idle != Fidget.Wipe)
            {
                var f = Fidgets.At(m.Idle, m.IdleTime, rest);
                float w = Ease(m.IdleWeight);
                pos = Vector3.Lerp(pos, f.At, w); rot = Quaternion.Slerp(rot, f.Turn, w);
                spare.Lay(f.Left.At, f.Left.Turn, f.Left.Shape, f.Left.Weight * w);
                up = f.Up * w; spin = w > 0.99f ? f.Spin : Mathf.Lerp(Mathf.Round(f.Spin / 360f) * 360f, f.Spin, w); shine = f.Shine * w; shineAt = f.ShineAt;
                if (fists && w > 0.5f) rightShape = f.Right;
            }
            // Three bites, both hands.
            if (m.Eating >= 0f)
            {
                float e = m.Eating / HandMotion.EatTime, w = Ease(Mathf.Min(e / 0.20f, (1f - e) / 0.24f)), bite = Mathf.Abs(Mathf.Sin(Mathf.Clamp01((e - 0.18f) / 0.60f) * Mathf.PI * 3f));
                pos = Vector3.Lerp(pos, EatRest.Hand + new Vector3(0f, -0.022f, 0.012f) * bite, w);
                rot = Quaternion.Slerp(rot, Quaternion.Euler(-10f * bite, 0f, 5f * bite) * EatRest.Rot, w);
                spare.Lay(new Vector3(-0.125f, -0.335f, 0.29f) + new Vector3(0f, -0.018f, 0.010f) * bite, new Vector3(0.50f, 0.84f, 0.12f), new Vector3(0.82f, -0.30f, -0.20f), HandShape.Loose, w);
                Crumbs(bite, w);
            }
            // The left fist, or a door while the right hand is taken.
            if (leftFist)
            {
                float k = t < 0.35f ? Ease(t / 0.35f) : 1f - Ease((t - 0.35f) / 0.65f);
                if (reach) spare.Lay(new Vector3(-0.09f, -0.20f, 0.60f), new Vector3(0.12f, 0.88f, 0.42f), new Vector3(0.10f, -0.40f, 0.90f), HandShape.Open, k);
                else
                {
                    Vector3 mirror(Vector3 v) => new Vector3(-v.x, v.y, v.z);
                    var from = new ToolView.Pose(mirror(FistRest.Hand), new Vector3(0.45f, 0.80f, 0.10f), new Vector3(0.30f, -0.10f, 0.95f));
                    var to = new ToolView.Pose(mirror(FistOut.Hand), new Vector3(0.80f, 0.58f, 0.10f), new Vector3(0.20f, -0.10f, 0.97f));
                    spare.Lay(Vector3.Lerp(from.Hand, to.Hand, k), Quaternion.Slerp(from.Rot, to.Rot, k), HandShape.Fist, Mathf.Clamp01(k * 2.5f));
                }
            }
            // Behind the raised sword: the other palm against the flat of the blade. A hit pushes both back.
            guard = Mathf.MoveTowards(guard, player.Blocking && blow < 0f ? 1f : 0f, dt * 9f);
            if (guard > 0f)
            {
                float hit = Mathf.Clamp01(1f - (Time.time - m.HurtAt) / 0.28f), g = Ease(guard);
                hit *= hit;
                Vector3 at = SwordGuard.Hand + new Vector3(0.01f, -0.02f, -0.075f) * hit;
                var turn = Quaternion.Euler(-7f * hit, 0f, 4f * hit) * SwordGuard.Rot;
                pos = Vector3.Lerp(pos, at, g); rot = Quaternion.Slerp(rot, turn, g);
                Vector3 fingers = new Vector3(0.30f, 0.93f, 0.12f).normalized;
                spare.Lay(at + turn * new Vector3(0f, 0.43f * ToolView.Scale, 0f) - fingers * 0.075f + Vector3.back * 0.032f, fingers, new Vector3(0.05f, 0f, 1f), HandShape.Open, g);
            }

            // Steps, breath, looking round.
            float walk = Mathf.Clamp01(m.Speed / 4f) * (Mathf.Abs(m.Vy) < 1.5f ? 1f : 0.2f) * (blow < 0f ? 1f : 0.4f) * swinging * (1f - 0.6f * run);
            var bob = new Vector3(Mathf.Sin(m.Stride * 0.5f) * 0.013f * walk, -Mathf.Abs(Mathf.Sin(m.Stride)) * 0.017f * walk, 0f);
            var drift = bob + new Vector3(-sway.x * 0.0026f, sway.y * 0.0024f + dip + Mathf.Sin(Time.time * 1.3f) * 0.003f, 0f);
            pos += drift;
            rot = Quaternion.Euler(sway.y * 0.8f, sway.x * 0.8f + bob.x * 30f, -sway.x * 0.4f + bob.x * 25f) * rot;
            spare.At += drift * 0.8f + new Vector3(0f, 0.002f * Mathf.Sin(Time.time * 1.3f + 0.8f), 0f);

            // Taken out: a sword sweeps up from the left hip, the rest comes up from below, a touch too far and back. Put away: down.
            bool blade = MoveOf(held) == Move.Slash;
            if (equip == 0f && blade) HitSound.Drawn();
            equip = Mathf.MoveTowards(equip, 1f, dt / (blade ? 0.42f : 0.34f));
            if (equip < 1f)
            {
                float e = equip - 1f, lift = 1f + 2.1f * e * e * e + 1.1f * e * e;   // goes a little past 1
                if (blade)
                {
                    float k = Ease(Mathf.Pow(equip, 0.8f));
                    pos = Vector3.Lerp(SwordSheath.Hand, pos, k) + new Vector3(0f, 0.05f, 0.06f) * Mathf.Sin(k * Mathf.PI);
                    rot = Quaternion.Slerp(SwordSheath.Rot, rot, k);
                    if (equip < 0.45f) spare.Lay(new Vector3(-0.22f, -0.46f, 0.40f), new Vector3(0.65f, 0.60f, 0.45f), new Vector3(0.5f, -0.7f, 0.5f), HandShape.Loose, 1f - equip / 0.45f);
                }
                else { pos.y -= (1f - lift) * 0.42f; rot = Quaternion.Euler((1f - lift) * 35f, 0f, 0f) * rot; }
            }
            float away = Mathf.Max(Ease(m.Stow), Ease(m.Climb * 2f));
            if (away > 0f) { pos += new Vector3(0.05f, -0.42f, -0.06f) * away; rot = Quaternion.Euler(30f * away, 0f, 0f) * rot; }

            bool ladder = m.Climb > 0.5f;
            if (rig.gameObject.activeSelf == ladder) rig.gameObject.SetActive(!ladder);
            arm.Shown = !ladder;
            if (ladder) { NoGlint(); Ladder(m); return; }
            right.Shown = false;
            rig.localPosition = pos; rig.localRotation = rot;
            var closed = Arms.Hand(rightShape, false);
            if (fist.sharedMesh != closed) fist.sharedMesh = closed;
            var pivot = m.Idle == Fidget.Twirl ? Vector3.zero : new Vector3(0f, 0.13f, 0f);
            var over = Quaternion.Euler(spin, 0f, 0f);
            thing.localRotation = over;
            thing.localPosition = Quaternion.Inverse(rot) * (Vector3.up * (up / ToolView.Scale)) + pivot - over * pivot;
            arm.Place(rightShape == HandShape.Fist ? pos : pos + rot * new Vector3(0f, -0.004f, 0f), LeanFor(held, pos.x) + bob * 0.5f);
            left.Shown = spare.Weight > 0.02f;
            if (left.Shown) left.Place(spare, bob * 0.5f);
            Glint(ref glint, rig.parent, plain, shine, ToolView.ToolPoint(pos, rot, shineAt), m.IdleTime);
        }

        internal static Vector3 Pump(bool left, float k)
        {
            float u = (k + 1f) * 0.5f, side = left ? -1f : 1f;
            var p = Vector3.Lerp(new Vector3(0.36f, -0.49f, 0.27f), new Vector3(0.21f, -0.245f, 0.52f), u);
            p.y -= 0.045f * Mathf.Sin(u * Mathf.PI);   // an arm hangs from the shoulder: lowest halfway
            return new Vector3(p.x * side, p.y, p.z);
        }

        internal static Quaternion PumpTurn(bool left, float k)
        {
            float side = left ? -1f : 1f;
            return Quaternion.Euler(-14f * k, 0f, 0f) * new ToolView.Pose(Vector3.zero, new Vector3(-0.22f * side, 0.88f, -0.30f), new Vector3(-0.38f * side, 0.24f, 0.90f)).Rot;
        }

        /// <summary>Both hands on the rungs, one after the other: a hand holds on while you go up past it, then reaches for the next.</summary>
        void Ladder(HandMotion m)
        {
            float w = Ease(m.Climb * 2f - 1f);
            for (int i = 0; i < 2; i++)
            {
                bool isLeft = i == 0;
                float k = Mathf.Repeat(m.Rungs + (isLeft ? 0f : 0.5f), 1f), side = isLeft ? -1f : 1f;
                float down = k < 0.62f ? k / 0.62f : 1f - Ease((k - 0.62f) / 0.38f), off = k < 0.62f ? 0f : Mathf.Sin((k - 0.62f) / 0.38f * Mathf.PI);
                var h = HandReach.Away(isLeft);
                h.Lay(new Vector3(side * (0.185f + 0.02f * off), Mathf.Lerp(0.14f, -0.36f, down), 0.47f - 0.09f * off), new Vector3(-side * 0.08f, 0.96f, 0.10f + 0.3f * off), new Vector3(-side * 0.10f, -0.15f, 1f), off > 0.5f ? HandShape.Open : HandShape.Loose, w);
                var hand = isLeft ? left : right;
                hand.Shown = true;
                hand.Place(h, Vector3.zero);
            }
        }

        float Length(ushort id) => reach ? 0.34f : MoveOf(id) == Move.Slash && cut == 2 ? 0.42f : LengthOf(MoveOf(id));

        // A blow: when the game says so (a hit, a use), again and again while digging, and for a weapon on any click.
        void Blow(ushort held, float dt, HandMotion m)
        {
            var move = MoveOf(held);
            float swing = blocks.SwingTimer;
            bool wrong = blocks.WrongTool && move != Move.Slash && move != Move.Stab;   // a weapon does not hammer away at a rock by itself
            bool digging = blocks.BreakProgress > 0f || blocks.Waiting || wrong, timed = digging && (wrong || blocks.BreakingKind != MineKind.None), click = move != Move.Push && !player.Frozen && Input.GetMouseButtonDown(0);
            if (StrikeNow) { StrikeNow = false; click = true; }
            bool start = swing > lastSwing + 0.01f && !timed || click;
            lastSwing = swing;
            if (m.Eating >= 0f || m.Climb > 0.5f) { blow = -1f; return; }
            sinceBlow += dt;
            float length = Length(held);
            if (blow >= 0f)
            {
                // Rock and wood: calmer blows, and one of them lands when the block gives way (Player/MineFeel.cs).
                blow += timed ? dt * Calm * beat.Rate(blocks, (struck ? length * 1.24f - blow : length * 0.24f - blow) / Calm, length / Calm) : dt; sinceBlow = 0f;
                if (!struck && blow > length * 0.24f && !reach)
                {
                    struck = true;   // the camera goes with it
                    if (timed || blocks.WrongTool) { blocks.Blow(); beat.Again(); }
                    if (move == Move.Slash) HandMotion.Kick(cut == 0 ? 0.85f : cut == 1 ? -0.85f : 0.25f, cut == 2 ? 0.9f : 0.2f, cut == 2 ? 0.012f : 0f);
                    else if (move == Move.Stab) HandMotion.Kick(0.3f, -0.25f, 0f);
                    else if (held == 0) HandMotion.Kick(cut == 1 ? -0.3f : 0.3f, 0.1f, 0f);
                }
                if (blow >= length) blow = -1f;
            }
            if (!(start && (blow < 0f || blow > length * 0.6f) || digging && blow < 0f)) return;
            // A swing at nothing makes its sound too; a hit has already made its own (BlockInteraction).
            if (move != Move.Push && !digging && swing <= 0f) HitSound.Swing(held, 0.5f);
            reach = move != Move.Push && !click && !digging && Input.GetMouseButton(1);
            int of = move == Move.Slash ? 3 : 2;
            cut = sinceBlow > 0.75f ? 0 : (cut + 1) % of;
            blow = 0f; struck = false;
        }

        const float Calm = 0.75f;
        Beat beat;

        // ---- crumbs ----

        struct Crumb { public Vector3 At, V; public float Life, Size; }
        readonly Crumb[] crumbs = new Crumb[14];
        int nextCrumb;
        float lastBite;
        Mesh crumbLook;

        void Crumbs(float bite, float w)
        {
            if (bite > 0.75f && lastBite <= 0.75f && w > 0.5f && GameSettings.Particles > 0f)
                for (int i = 0; i < 4; i++)
                    crumbs[nextCrumb++ % crumbs.Length] = new Crumb { At = new Vector3(Random.Range(-0.03f, 0.05f), -0.13f, 0.27f), V = new Vector3(Random.Range(-0.25f, 0.25f), Random.Range(0.05f, 0.4f), Random.Range(-0.05f, 0.2f)), Life = 0.6f, Size = Random.Range(0.006f, 0.012f) };
            lastBite = bite;
        }

        void Update()
        {
            var cam = Camera.main;
            if (cam == null || plain == null) return;
            for (int i = 0; i < crumbs.Length; i++)
            {
                ref var c = ref crumbs[i];
                if (c.Life <= 0f) continue;
                c.Life -= Time.deltaTime; c.V.y -= 2.6f * Time.deltaTime; c.At += c.V * Time.deltaTime;
                if (crumbLook == null) { var b = new ModelBuilder(); b.Box(Vector3.zero, Vector3.one, new Color(0.66f, 0.44f, 0.22f)); crumbLook = b.ToMesh("Crumb"); }
                Graphics.DrawMesh(crumbLook, cam.transform.localToWorldMatrix * Matrix4x4.TRS(c.At, Quaternion.Euler(c.Life * 400f, c.Life * 300f, 0f), Vector3.one * c.Size), plain, 0, null, 0, null, false, false);
            }
        }

        void OnDestroy()
        {
            if (rig != null) Destroy(rig.gameObject);
            if (glint != null) Destroy(glint.gameObject);
            arm?.Destroy(); left?.Destroy(); right?.Destroy();
        }
    }
}
