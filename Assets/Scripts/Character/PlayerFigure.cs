using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// A player's body, 1.85 m tall: a look (Appearance), the clothes of a class and whatever armor is worn, on a skeleton with
    /// knees and elbows. Used for the other players in the world (Net/RemoteAvatar), for yourself on the inventory screen
    /// and on the character and class screens (FigureStage). Whoever owns it says what it is doing (Move) and calls Animate.
    /// </summary>
    public sealed class PlayerFigure : MonoBehaviour
    {
        /// <summary>What the player is doing right now.</summary>
        public struct Motion
        {
            /// <summary>Metres a second along where they face: x to the right, y ahead.</summary>
            public Vector2 Walk;
            public float Up;            // rising or falling
            public float Pitch;         // looking down is above 0
            public float Turn;          // how far the head is turned from the body (degrees)
            public bool Crouching, Dead;
            /// <summary>A sword held up across the chest.</summary>
            public bool Blocking;
        }

        const float T = FigureMesh.Texel;

        public Appearance Look { get; private set; }
        public PlayerClass Class { get; private set; }

        Transform body, hips, torso, head, tail, lids, hair;
        readonly Transform[] arm = new Transform[2], fore = new Transform[2], thigh = new Transform[2], shin = new Transform[2];
        Transform hand;
        Material skin, gear;
        Mesh[] meshes = new Mesh[0], gearMeshes = new Mesh[0];
        readonly System.Collections.Generic.List<GameObject> gearParts = new System.Collections.Generic.List<GameObject>();
        ushort[] worn = new ushort[Armor.SlotCount];
        bool built, studio;

        MeshFilter thing, thingPicture;
        MeshRenderer pictureLook;
        ushort holding;
        Mesh thingMesh, pictureMesh;
        static Material plain, blockLook, iconLook;

        float phase, pace, sneak, air, swing = 1f, swingLong = 0.35f, tailLean, tailTurn, clock, blinkAt = 2f, dead, lastTurn, guard;
        Vector2 going;

        public static PlayerFigure Create(string name, Transform parent, Appearance look, PlayerClass cls, bool studio = false)
        {
            var go = new GameObject(name) { layer = parent != null ? parent.gameObject.layer : 0 };
            go.transform.SetParent(parent, false);
            var f = go.AddComponent<PlayerFigure>();
            f.studio = studio;
            f.clock = Mathf.Abs(name.GetHashCode() % 100) * 0.13f;   // two figures never blink together
            f.Dress(look, cls);
            return f;
        }

        // ---- building ---------------------------------------------------------------------------------------------

        static Transform Joint(string name, Transform parent, float x, float y, float z)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = new Vector3(x, y, z) * T;
            t.gameObject.layer = parent.gameObject.layer;
            return t;
        }

        static readonly Shader[] shaderCache = new Shader[1];
        static Shader FigureShader => shaderCache[0] != null ? shaderCache[0] : shaderCache[0] = Resources.Load<Shader>("Figure");

        Material MakeMaterial(FigureCanvas canvas)
        {
            var m = new Material(FigureShader) { mainTexture = canvas.ToTexture(), name = "Figure" };
            m.SetFloat("_Studio", studio ? 1f : 0f);
            return m;
        }

        /// <summary>Another look or another class. Builds the body again only if something changed.</summary>
        public void Dress(Appearance look, PlayerClass cls)
        {
            if (built && look.Equals(Look) && cls == Class) return;
            bool resized = !built || look.Female != Look.Female;
            Look = look; Class = cls;
            var b = FigureBody.Build.Of(look.Female);
            if (body == null)
            {
                body = Joint("Body", transform, 0f, 0f, 0f);
                hips = Joint("Hips", body, 0f, FigureBody.HipY, 0f);
                torso = Joint("Torso", hips, 0f, FigureBody.WaistY - FigureBody.HipY, 0f);
                head = Joint("Head", torso, 0f, FigureBody.NeckY + 1f - FigureBody.WaistY, 0f);
                hair = Joint("Hair", head, 0f, 0f, 0f);
                tail = Joint("Tail", head, 0f, 0f, 0f);
                lids = Joint("Lids", head, 0f, 0f, 0f);
                for (int i = 0; i < 2; i++)
                {
                    string side = i == 0 ? "Left" : "Right";
                    arm[i] = Joint("Arm" + side, torso, 0f, 0f, 0f);
                    fore[i] = Joint("Fore" + side, arm[i], 0f, -FigureBody.ElbowDown, 0f);
                    thigh[i] = Joint("Thigh" + side, hips, 0f, 0f, 0f);
                    shin[i] = Joint("Shin" + side, thigh[i], 0f, FigureBody.KneeY - FigureBody.HipY, 0f);
                }
                hand = Joint("Hand", fore[1], 0f, -20.5f, 1f);
            }
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -1f : 1f;
                arm[i].localPosition = new Vector3(s * FigureBody.ShoulderX(b), FigureBody.ShoulderY - FigureBody.WaistY, 0f) * T;
                thigh[i].localPosition = new Vector3(s * FigureBody.LegX(b), 0f, 0f) * T;
            }
            tail.localPosition = FigureHead.TailAt(look) * T;
            body.localScale = Vector3.one * (look.Female ? 0.965f : 1f);

            var canvas = new FigureCanvas(512);
            var p = Blank(canvas);
            FigureMesh headMesh = new FigureMesh(canvas), tailMesh = new FigureMesh(canvas), lidMesh = new FigureMesh(canvas), hatMesh = p.Hair;
            var hairMesh = new FigureMesh(canvas);
            FigureHead.Build(look, headMesh, hairMesh, tailMesh, lidMesh);
            FigureBody.Dress(p, look, cls);

            Clear(ref meshes, ref skin);
            skin = MakeMaterial(canvas);
            var made = new System.Collections.Generic.List<Mesh>();
            Fill(made, head, headMesh, skin, "HeadShape");
            Fill(made, hair, hairMesh, skin, "HairShape");
            Fill(made, hair, hatMesh, skin, "HatShape");
            Fill(made, tail, tailMesh, skin, "TailShape");
            Fill(made, lids, lidMesh, skin, "LidShape");
            FillBody(made, p, skin, "Shape");
            meshes = made.ToArray();
            lids.gameObject.SetActive(false);
            built = true;
            if (resized) { var was = worn; worn = new ushort[Armor.SlotCount]; Wear(was); }
            hair.gameObject.SetActive(!FigureGear.HidesHair(worn));
        }

        static FigureBody.Parts Blank(FigureCanvas canvas)
        {
            var p = new FigureBody.Parts { Torso = new FigureMesh(canvas), Hips = new FigureMesh(canvas), Hair = new FigureMesh(canvas) };
            for (int i = 0; i < 2; i++) { p.Arm[i] = new FigureMesh(canvas); p.Fore[i] = new FigureMesh(canvas); p.Thigh[i] = new FigureMesh(canvas); p.Shin[i] = new FigureMesh(canvas); }
            return p;
        }

        void FillBody(System.Collections.Generic.List<Mesh> made, FigureBody.Parts p, Material look, string name)
        {
            Fill(made, hips, p.Hips, look, name);
            Fill(made, torso, p.Torso, look, name);
            for (int i = 0; i < 2; i++)
            {
                Fill(made, arm[i], p.Arm[i], look, name); Fill(made, fore[i], p.Fore[i], look, name);
                Fill(made, thigh[i], p.Thigh[i], look, name); Fill(made, shin[i], p.Shin[i], look, name);
            }
        }

        GameObject Fill(System.Collections.Generic.List<Mesh> made, Transform joint, FigureMesh shape, Material look, string name)
        {
            var t = joint.Find(name);
            var go = t != null ? t.gameObject : null;
            if (shape.Empty) { if (go != null) go.SetActive(false); return null; }
            if (go == null)
            {
                go = new GameObject(name) { layer = gameObject.layer };
                go.transform.SetParent(joint, false);
                go.AddComponent<MeshFilter>();
                go.AddComponent<MeshRenderer>();
            }
            go.SetActive(true);
            var mesh = shape.ToMesh(name);
            made.Add(mesh);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = look;
            return go;
        }

        static void Clear(ref Mesh[] old, ref Material look)
        {
            foreach (var m in old) if (m != null) Drop(m);
            old = new Mesh[0];
            if (look == null) return;
            Drop(look.mainTexture);
            Drop(look);
            look = null;
        }

        /// <summary>The armor and gear on top (item ids by EquipSlot).</summary>
        public void Wear(ushort[] equip)
        {
            bool same = true;
            for (int i = 0; i < Armor.SlotCount; i++) same &= worn[i] == (equip != null && i < equip.Length ? equip[i] : 0);
            if (same) return;
            for (int i = 0; i < Armor.SlotCount; i++) worn[i] = equip != null && i < equip.Length ? equip[i] : (ushort)0;
            foreach (var go in gearParts) if (go != null) go.SetActive(false);
            gearParts.Clear();
            Clear(ref gearMeshes, ref gear);
            hair.gameObject.SetActive(!FigureGear.HidesHair(worn));
            if (System.Array.TrueForAll(worn, x => x == 0)) return;
            var canvas = new FigureCanvas(512);
            var p = Blank(canvas);
            var headMesh = new FigureMesh(canvas);
            FigureGear.Wear(p, headMesh, Look.Female, worn);
            gear = MakeMaterial(canvas);
            var made = new System.Collections.Generic.List<Mesh>();
            Fill(made, head, headMesh, gear, "Gear");
            FillBody(made, p, gear, "Gear");
            gearMeshes = made.ToArray();
            foreach (var r in GetComponentsInChildren<MeshRenderer>(true)) if (r.name == "Gear" && r.sharedMaterial == gear) gearParts.Add(r.gameObject);
        }

        /// <summary>The item in the right hand (0 = nothing).</summary>
        public void Hold(ushort id)
        {
            if (id == holding || hand == null) return;
            holding = id;
            if (thing == null)
            {
                if (plain == null) plain = BoxMesh.WhiteMaterial();
                thing = Item("Held", plain, out _);
                thingPicture = Item("HeldPicture", plain, out pictureLook);
            }
            if (thingMesh != null) Drop(thingMesh);
            if (pictureMesh != null) Drop(pictureMesh);
            thingMesh = pictureMesh = null;
            if (id != 0)
            {
                bool block = false;
                if (ToolView.IsSwingTool(id)) thingMesh = ToolView.BuildTool(id, false);
                else
                {
                    var m = new ModelBuilder();
                    if (HeldModels.Build(m, id)) thingMesh = m.ToMesh("Held");
                    else { block = HeldModels.IsBlockShape(id); pictureMesh = HomeBlocks.OfItem(id) != null ? HomeArt.HeldMesh(id) : block ? HeldModels.BlockMesh(id) : HeldModels.IconMesh(id); }
                }
                if (pictureMesh != null) pictureLook.sharedMaterial = HomeBlocks.OfItem(id) != null ? HomeArt.ItemMaterial : block ? (blockLook != null ? blockLook : blockLook = HandView.BlockLook()) : (iconLook != null ? iconLook : iconLook = HandView.IconLook());
            }
            thing.sharedMesh = thingMesh;
            thingPicture.sharedMesh = pictureMesh;
            // Out of the fist, forward and a little up, the edge turned down.
            var turn = Quaternion.Euler(72f, 0f, 0f);
            thing.transform.localRotation = thingPicture.transform.localRotation = turn;
        }

        MeshFilter Item(string name, Material look, out MeshRenderer renderer)
        {
            var go = new GameObject(name) { layer = gameObject.layer };
            go.transform.SetParent(hand, false);
            var f = go.AddComponent<MeshFilter>();
            renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = look;
            return f;
        }

        /// <summary>One blow or use of the hand.</summary>
        public void Swing(float seconds = 0.35f) { swing = 0f; swingLong = seconds; }
        public bool Swinging => swing < 1f;

        /// <summary>How much sky reaches the figure (0 deep underground): how dark the night makes it.</summary>
        public void SetSky(float sky) { if (skin != null) skin.SetFloat("_Sky", sky); if (gear != null) gear.SetFloat("_Sky", sky); }

        public Transform HeadJoint => head;
        public Bounds Bounds()
        {
            var all = GetComponentsInChildren<MeshRenderer>();
            var b = new Bounds(transform.position, Vector3.zero);
            for (int i = 0; i < all.Length; i++) if (i == 0) b = all[i].bounds; else b.Encapsulate(all[i].bounds);
            return b;
        }

        // ---- moving -----------------------------------------------------------------------------------------------

        static float Toward(float now, float want, float rate, float dt) => Mathf.Lerp(now, want, 1f - Mathf.Exp(-rate * dt));

        public void Animate(in Motion m, float dt)
        {
            if (body == null) return;
            clock += dt;
            going = Vector2.Lerp(going, m.Walk, 1f - Mathf.Exp(-12f * dt));
            float speed = going.magnitude;
            pace = Toward(pace, Mathf.Clamp01(speed / 3.6f), 12f, dt);
            sneak = Toward(sneak, m.Crouching ? 1f : 0f, 14f, dt);
            guard = Toward(guard, m.Blocking ? 1f : 0f, 16f, dt);
            air = Toward(air, Mathf.Abs(m.Up) > 2.2f ? Mathf.Sign(m.Up) : 0f, 10f, dt);
            dead = Toward(dead, m.Dead ? 1f : 0f, 9f, dt);
            float run = Mathf.InverseLerp(4.8f, 6.4f, speed), rest = (1f - pace) * (1f - Mathf.Abs(air));
            float ahead = going.y < -0.3f && Mathf.Abs(going.y) > Mathf.Abs(going.x) * 0.6f ? -1f : 1f;
            phase += ahead * speed * dt * Mathf.Lerp(3.3f, 2.5f, run);

            // The hips turn toward where the feet go, the chest stays with the eyes.
            float side = speed > 0.4f ? Mathf.Clamp(Mathf.Atan2(going.x * ahead, Mathf.Abs(going.y)) * Mathf.Rad2Deg, -48f, 48f) * pace : 0f;
            float breath = Mathf.Sin(clock * 1.7f), weight = Mathf.Sin(clock * 0.53f);

            // Legs: a swing from the hip, the knee bends while the foot comes forward.
            float legSwing = Mathf.Lerp(33f, 52f, run) * pace * (1f - sneak * 0.25f);
            float lowest = 0f;
            for (int i = 0; i < 2; i++)
            {
                float at = phase + (i == 0 ? 0f : Mathf.PI), s = i == 0 ? -1f : 1f;
                float hip = -Mathf.Sin(at) * legSwing;                                                  // below 0 is forward
                float knee = Mathf.Max(0f, Mathf.Cos(at)) * Mathf.Lerp(42f, 88f, run) * pace + 4f * pace;
                hip -= knee * 0.22f;
                hip += -60f * sneak; knee += 74f * sneak;                                               // crouched: folded
                if (air > 0f) { hip += (i == 0 ? -38f : 8f) * air; knee += (i == 0 ? 62f : 28f) * air; }
                else { hip += (i == 0 ? 14f : -12f) * air; knee -= 24f * air; }
                float spread = s * (1.6f + 1.2f * rest + 2f * sneak);
                thigh[i].localRotation = Quaternion.Euler(hip, 0f, spread);
                shin[i].localRotation = Quaternion.Euler(knee, 0f, -spread * 0.6f);
                // How far down this foot reaches, so the lower one stands on the ground.
                float reach = Mathf.Cos(hip * Mathf.Deg2Rad) * (FigureBody.HipY - FigureBody.KneeY) + Mathf.Cos((hip + knee) * Mathf.Deg2Rad) * FigureBody.KneeY;
                lowest = Mathf.Max(lowest, reach);
            }
            float stand = Mathf.Lerp(FigureBody.HipY, lowest, 1f - Mathf.Abs(air) * 0.5f);
            hips.localPosition = new Vector3(weight * 0.5f * rest, stand + breath * 0.12f * rest, -sneak * 9f) * T;
            float roll = Mathf.Sin(phase) * 2.4f * pace;
            hips.localRotation = Quaternion.Euler(0f, side, roll * 0.5f + weight * 0.7f * rest);

            float lean = Mathf.Lerp(2.5f, 11f, run) * pace * ahead + 27f * sneak + air * -4f;
            float pitch = Mathf.Clamp(m.Pitch, -80f, 80f), turn = Mathf.Clamp(m.Turn, -75f, 75f);
            float strike = swing < 1f ? swing : 1f;
            if (swing < 1f) swing = Mathf.Min(1f, swing + dt / Mathf.Max(0.05f, swingLong));
            float blow = strike < 1f ? (strike < 0.35f ? -Ease(strike / 0.35f) * 0.6f : strike < 0.6f ? Mathf.Lerp(-0.6f, 1f, (strike - 0.35f) / 0.25f) : 1f - Ease((strike - 0.6f) / 0.4f)) : 0f;
            torso.localRotation = Quaternion.Euler(lean + pitch * 0.12f + breath * 0.5f * rest, -side * 0.9f + turn * 0.30f + Mathf.Sin(phase) * 5f * pace - blow * 16f, -roll * 0.9f - weight * 0.9f * rest);
            head.localRotation = Quaternion.Euler(pitch * 0.80f - lean * 0.85f + breath * 0.4f * rest, turn * 0.70f - Mathf.Sin(phase) * 4f * pace + blow * 12f, roll * 0.3f + weight * 0.8f * rest);

            // Arms: against the legs, bent more the faster it goes.
            float armSwing = Mathf.Lerp(26f, 46f, run) * pace;
            bool carries = holding != 0;
            for (int i = 0; i < 2; i++)
            {
                float at = phase + (i == 0 ? Mathf.PI : 0f), s = i == 0 ? -1f : 1f;
                float shoulder = -Mathf.Sin(at) * armSwing + breath * 1.2f * rest - lean * 0.5f;
                float elbow = -Mathf.Lerp(10f, 72f, run) * pace - 7f * rest - Mathf.Max(0f, Mathf.Sin(at)) * 16f * pace;
                float outward = 3.5f + 1.2f * breath * rest + 4f * run;
                shoulder += -24f * sneak; elbow += -34f * sneak;
                shoulder += (air > 0f ? -24f : -58f) * Mathf.Abs(air) * (i == 0 ? 1f : 0.7f); outward += 26f * Mathf.Abs(air);
                if (i == 1 && carries) { shoulder = shoulder * 0.45f - 14f; elbow = elbow * 0.45f - 34f; outward *= 0.6f; }
                if (i == 1 && guard > 0.01f)
                {
                    shoulder = Mathf.Lerp(shoulder, -62f, guard);
                    elbow = Mathf.Lerp(elbow, -58f, guard);
                    outward = Mathf.Lerp(outward, -26f, guard);
                }
                if (i == 1 && strike < 1f)
                {
                    // Over the shoulder, then down in front.
                    float up = blow < 0f ? -blow / 0.6f : 0f, down = Mathf.Max(0f, blow);
                    shoulder = Mathf.Lerp(shoulder, up > 0f ? -138f : -58f, Mathf.Max(up, down));
                    elbow = Mathf.Lerp(elbow, up > 0f ? -78f : -12f, Mathf.Max(up, down));
                    outward = Mathf.Lerp(outward, -8f, down);
                }
                arm[i].localRotation = Quaternion.Euler(shoulder, 0f, s * outward);
                fore[i].localRotation = Quaternion.Euler(elbow, 0f, 0f);
            }

            // Hanging hair and beards stay upright and lag behind.
            float lagTurn = Mathf.Clamp((turn - lastTurn) / Mathf.Max(dt, 0.001f) * 0.05f, -20f, 20f);
            lastTurn = turn;
            tailTurn = Toward(tailTurn, -lagTurn + Mathf.Sin(phase) * 5f * pace, 7f, dt);
            tailLean = Toward(tailLean, Mathf.Clamp(speed * 3f * ahead, -8f, 18f) + Mathf.Abs(Mathf.Sin(phase)) * 5f * pace - air * 20f, 7f, dt);
            float upright = -(pitch * 0.92f + lean * 0.15f);
            bool front = Look.Hair == HairStyle.Braids;
            float hang = front ? Mathf.Clamp(upright, -40f, 14f) : Mathf.Clamp(upright, -16f, 60f);
            tail.localRotation = Quaternion.Euler(hang + (front ? -tailLean * 0.4f : tailLean), 0f, tailTurn * 0.6f);

            // Now and then a blink.
            bool blink = clock > blinkAt;
            if (clock > blinkAt + 0.13f) { blinkAt = clock + 1.6f + FigurePaint.Hash((int)(clock * 10f), 3, 5) * 4f; blink = false; }
            blink |= dead > 0.5f;
            if (lids.gameObject.activeSelf != blink) lids.gameObject.SetActive(blink);

            // Dead: on its back.
            body.localRotation = Quaternion.Euler(-88f * dead, 0f, 0f);
            body.localPosition = new Vector3(0f, 9f * dead, 40f * dead) * T;
        }

        static void Drop(Object o) { if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }

        static float Ease(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

        void OnDestroy()
        {
            Clear(ref meshes, ref skin);
            Clear(ref gearMeshes, ref gear);
            if (thingMesh != null) Drop(thingMesh);
            if (pictureMesh != null) Drop(pictureMesh);
        }
    }
}
