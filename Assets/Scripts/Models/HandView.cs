using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Your right hand in first person and what it holds: the swords, the flint knife, food, torches, blocks and everything
    /// else that is not a two-handed tool (ToolView) or a powered one (DrillView). A sword cuts across the view, left and
    /// right in turn; the knife stabs; the rest gives a short push. Reads the game, changes nothing in it.
    /// </summary>
    public sealed class HandView : MonoBehaviour
    {
        GameManager gm;
        BlockInteraction blocks;
        PlayerController player;
        Transform rig, arm, picture;
        MeshFilter shape, pictureShape;
        MeshRenderer pictureLook;
        Material plain, blockLook, iconLook;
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
            SwordGuard = new ToolView.Pose(new Vector3(0.17f, -0.25f, 0.46f), new Vector3(-0.66f, 0.74f, 0.10f), new Vector3(-0.15f, -0.25f, 0.95f)),
            KnifeRest = new ToolView.Pose(new Vector3(0.28f, -0.25f, 0.46f), new Vector3(-0.34f, 0.88f, 0.34f), new Vector3(-0.88f, -0.30f, 0.30f)),
            KnifeBack = new ToolView.Pose(new Vector3(0.33f, -0.24f, 0.34f), new Vector3(-0.28f, 0.42f, 0.86f), new Vector3(-0.55f, -0.70f, 0.30f)),
            KnifeOut = new ToolView.Pose(new Vector3(0.11f, -0.17f, 0.66f), new Vector3(-0.20f, 0.16f, 0.97f), new Vector3(-0.60f, -0.78f, 0.00f)),
            HoldRest = new ToolView.Pose(new Vector3(0.31f, -0.31f, 0.48f), new Vector3(-0.12f, 0.94f, 0.30f), new Vector3(-0.72f, -0.10f, 0.66f)),
            HoldOut = new ToolView.Pose(new Vector3(0.17f, -0.25f, 0.60f), new Vector3(-0.22f, 0.62f, 0.76f), new Vector3(-0.60f, -0.60f, 0.50f)),
            FistRest = new ToolView.Pose(new Vector3(0.31f, -0.30f, 0.46f), new Vector3(-0.45f, 0.80f, 0.10f), new Vector3(-0.30f, -0.10f, 0.95f)),
            FistOut = new ToolView.Pose(new Vector3(0.12f, -0.17f, 0.66f), new Vector3(-0.80f, 0.58f, 0.10f), new Vector3(-0.20f, -0.10f, 0.97f)),
            // a lantern hangs, whatever the hand does
            LanternRest = new ToolView.Pose(new Vector3(0.29f, 0.02f, 0.62f), Vector3.up, new Vector3(-0.35f, 0f, 0.94f)),
            LanternOut = new ToolView.Pose(new Vector3(0.21f, 0.04f, 0.70f), new Vector3(0f, 0.94f, -0.30f), new Vector3(-0.35f, 0f, 0.94f));

        float blow = -1f;       // seconds into the blow, -1 = none
        bool backhand;
        float guard;            // 1 = the sword is up across the view (blocking)
        int handsVersion = -1;
        float equip, bobPhase, speed, lastSwing, dip, dipVel, lastVy;
        Vector2 sway, swayVel;
        Vector3 lastPos;
        bool haveLast;

        static Move MoveOf(ushort id) => HeldModels.IsBlade(id) ? Move.Slash : HeldModels.IsKnife(id) ? Move.Stab : Move.Push;
        static float LengthOf(Move m) => m == Move.Slash ? 0.38f : m == Move.Stab ? 0.28f : 0.25f;

        void Start()
        {
            gm = GameManager.Instance;
            blocks = GetComponent<BlockInteraction>();
            player = GetComponent<PlayerController>();
            var cam = Camera.main;
            if (cam == null) return;
            plain = BoxMesh.WhiteMaterial();
            rig = Part("HeldThing", cam.transform, plain, out shape, out _);
            rig.localScale = Vector3.one * ToolView.Scale;
            picture = Part("HeldPicture", rig, plain, out pictureShape, out pictureLook);
            arm = Part("HandArm", cam.transform, plain, out var sleeve, out _);
            sleeve.sharedMesh = ToolView.ArmMesh();
            rig.gameObject.SetActive(false);
            arm.gameObject.SetActive(false);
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

        /// <summary>The fist and, if it has one, the item's own model. 'picture' gets a mesh for a block or an icon instead.</summary>
        public static Mesh BuildShape(ushort id, out Mesh picture, out bool block)
        {
            var m = new ModelBuilder();
            ToolView.Fist(m, Vector3.zero, false);
            picture = null;
            block = false;
            if (id != 0 && !HeldModels.Build(m, id))
            {
                block = HeldModels.IsBlockShape(id);
                picture = HomeBlocks.OfItem(id) != null ? HomeArt.HeldMesh(id) : block ? HeldModels.BlockMesh(id) : HeldModels.IconMesh(id);
            }
            return m.ToMesh("Held " + id);
        }

        public static Material BlockLook() => new Material(Resources.Load<Shader>("VoxelUnlit")) { mainTexture = BlockAtlas.Create(), name = "HeldBlocks" };
        public static Material IconLook() => new Material(Resources.Load<Shader>("VoxelUnlit")) { mainTexture = ItemIcons.Atlas, name = "HeldIcons" };

        /// <summary>The hand at 't' (0..1) of a blow, or at rest (t &lt; 0).</summary>
        public static void PoseOf(ushort id, float t, bool backhand, out Vector3 pos, out Quaternion rot)
        {
            var move = MoveOf(id);
            bool lantern = id == (ushort)BlockType.Lantern;
            ToolView.Pose rest = lantern ? LanternRest : move == Move.Slash ? SwordRest : move == Move.Stab ? KnifeRest : id == 0 ? FistRest : HoldRest;
            pos = rest.Hand; rot = rest.Rot;
            if (t < 0f || t >= 1f) return;
            if (move == Move.Push)
            {
                var push = lantern ? LanternOut : id == 0 ? FistOut : HoldOut;
                float k = t < 0.35f ? Ease(t / 0.35f) : 1f - Ease((t - 0.35f) / 0.65f);
                pos = Vector3.Lerp(rest.Hand, push.Hand, k); rot = Quaternion.Slerp(rest.Rot, push.Rot, k);
                return;
            }
            var back = move == Move.Stab ? KnifeBack : backhand ? BackUp : SlashUp;
            var end = move == Move.Stab ? KnifeOut : backhand ? BackDown : SlashDown;
            const float wound = 0.20f, struck = 0.46f, held = 0.56f;
            if (t < wound) Between(rest, back, Ease(t / wound), 0f, out pos, out rot);
            else if (t < struck) Between(back, end, Mathf.Pow((t - wound) / (struck - wound), 1.6f), move == Move.Slash ? 0.10f : 0f, out pos, out rot);
            else if (t < held) Between(back, end, 1f, 0f, out pos, out rot);
            else Between(end, rest, Ease((t - held) / (1f - held)), 0f, out pos, out rot);
        }

        /// <summary>From one pose to another; 'arc' pushes the hand out in front halfway, so a cut runs in a curve.</summary>
        static void Between(ToolView.Pose a, ToolView.Pose b, float k, float arc, out Vector3 pos, out Quaternion rot)
        {
            pos = Vector3.Lerp(a.Hand, b.Hand, k) + Vector3.forward * (arc * Mathf.Sin(k * Mathf.PI));
            rot = Quaternion.Slerp(a.Rot, b.Rot, k);
        }

        public static Vector3 ShoulderFor(ushort id) => id == (ushort)BlockType.Lantern ? new Vector3(0.66f, -0.60f, 0.30f) : ToolView.ShoulderRight;

        static float Ease(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

        void Rebuild(ushort id)
        {
            builtFor = id;
            if (shape.sharedMesh != null) Destroy(shape.sharedMesh);
            if (pictureShape.sharedMesh != null) Destroy(pictureShape.sharedMesh);
            shape.sharedMesh = BuildShape(id, out var mesh, out bool block);
            pictureShape.sharedMesh = mesh;
            if (mesh != null) pictureLook.sharedMaterial = HomeBlocks.OfItem(id) != null ? HomeArt.ItemMaterial : block ? blockLook ??= BlockLook() : iconLook ??= IconLook();
            picture.gameObject.SetActive(mesh != null);
            equip = 0f; blow = -1f; backhand = false;
        }

        void LateUpdate()
        {
            if (gm == null || rig == null || blocks == null) return;
            float dt = Time.deltaTime;
            ushort held = gm.Inventory.SelectedId;
            bool playing = gm.InGame && !gm.Paused && !gm.InventoryOpen && !gm.Dead && !RocketRide.Riding && !ZipRide.Riding;
            bool show = playing && !ToolView.IsSwingTool(held) && held != (ushort)ItemId.Chainsaw && !DrillModes.IsDrill(held);
            if (rig.gameObject.activeSelf != show) { rig.gameObject.SetActive(show); arm.gameObject.SetActive(show); }
            if (!show) { equip = 0f; blow = -1f; haveLast = false; lastSwing = 0f; return; }
            if (handsVersion != HandColours.Version)   // another skin or sleeve: another player's hands
            {
                handsVersion = HandColours.Version;
                var sleeve = arm.GetComponent<MeshFilter>();
                if (sleeve.sharedMesh != null) Destroy(sleeve.sharedMesh);
                sleeve.sharedMesh = ToolView.ArmMesh();
                float was = equip;
                Rebuild(held);
                equip = was;
            }
            if (held != builtFor) Rebuild(held);
            if (dt <= 0f) return;

            // How you move: a roll with your steps, a dip when you land.
            Vector3 p = player.transform.position;
            float vy = 0f;
            if (haveLast && (p - lastPos).sqrMagnitude < 25f)
            {
                Vector3 d = p - lastPos;
                speed = Mathf.Lerp(speed, Mathf.Sqrt(d.x * d.x + d.z * d.z) / dt, 1f - Mathf.Exp(-8f * dt));
                vy = d.y / dt;
                dipVel -= Mathf.Clamp(vy - lastVy, -25f, 25f) * 0.008f;
            }
            lastPos = p; lastVy = vy; haveLast = true;
            float step = Mathf.Min(dt, 0.04f);   // the springs stay calm through a slow frame
            dipVel += (-70f * dip - 9f * dipVel) * step;
            dip = Mathf.Clamp(dip + dipVel * step, -0.10f, 0.10f);
            swayVel.x -= Input.GetAxisRaw("Mouse X") * 22f * GameSettings.HandSway; swayVel.y -= Input.GetAxisRaw("Mouse Y") * 22f * GameSettings.HandSway;
            swayVel += (-45f * sway - 9f * swayVel) * step;
            sway = Vector2.ClampMagnitude(sway + swayVel * step, 9f);
            equip = Mathf.MoveTowards(equip, 1f, dt / 0.32f);
            float lift = 1f - Mathf.Pow(1f - equip, 3f);

            // A blow: when the game says so (a hit, a use), again and again while digging, and for a weapon on any click.
            var move = MoveOf(held);
            float length = LengthOf(move), swing = blocks.SwingTimer;
            bool digging = blocks.BreakProgress > 0f;
            bool start = swing > lastSwing + 0.01f || move != Move.Push && !player.Frozen && Input.GetMouseButtonDown(0);
            lastSwing = swing;
            if (blow >= 0f) { blow += dt; if (blow >= length) blow = -1f; }
            if (start && (blow < 0f || blow > length * 0.6f) || digging && blow < 0f)
            {
                // A swing at nothing makes its sound too; a hit has already made its own (BlockInteraction).
                if (move != Move.Push && !digging && swing <= 0f) HitSound.Swing(held, 0.5f);
                backhand = move == Move.Slash && !backhand;
                blow = 0f;
            }

            PoseOf(held, blow < 0f ? -1f : blow / length, !backhand, out var pos, out var rot);
            guard = Mathf.MoveTowards(guard, player.Blocking && blow < 0f ? 1f : 0f, dt * 9f);
            if (guard > 0f) { pos = Vector3.Lerp(pos, SwordGuard.Hand, Ease(guard)); rot = Quaternion.Slerp(rot, SwordGuard.Rot, Ease(guard)); }
            float walk = Mathf.Clamp01(speed / 4f) * (Mathf.Abs(vy) < 1.5f ? 1f : 0.2f) * (blow < 0f ? 1f : 0.4f) * GameSettings.HandSway;
            bobPhase += speed * 1.45f * dt;
            var bob = new Vector3(Mathf.Sin(bobPhase * 0.5f) * 0.013f * walk, -Mathf.Abs(Mathf.Sin(bobPhase)) * 0.017f * walk, 0f);
            pos += bob + new Vector3(-sway.x * 0.0026f, sway.y * 0.0024f + dip + Mathf.Sin(Time.time * 1.3f) * 0.003f - (1f - lift) * 0.42f, 0f);
            rot = Quaternion.Euler(sway.y * 0.8f + (1f - lift) * 35f, sway.x * 0.8f + bob.x * 30f, -sway.x * 0.4f + bob.x * 25f) * rot;
            rig.localPosition = pos;
            rig.localRotation = rot;
            // A raised lantern hangs on this side of the arm: that comes in from further out.
            ToolView.PlaceArm(arm, ShoulderFor(held) + bob * 0.5f + Vector3.down * ((1f - lift) * 0.3f), pos, ToolView.ForearmRight);
        }

        void OnDestroy()
        {
            if (rig != null) Destroy(rig.gameObject);
            if (arm != null) Destroy(arm.gameObject);
        }
    }
}
