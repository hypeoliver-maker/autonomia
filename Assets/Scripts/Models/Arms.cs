using UnityEngine;

namespace Autonomia
{
    public enum HandShape : byte { Fist, Open, Loose }

    /// <summary>
    /// Your own arms in first person: an upper arm from the shoulder, an elbow that bends the right way, a forearm with its sleeve and
    /// cuff, and a hand (closed, open or half open). The shoulder stays on the body, below and behind the eyes, so an arm always runs
    /// out of the picture and never ends in the air. All in camera space. ToolView, HandView and DrillView hold things with them.
    /// </summary>
    public static class Arms
    {
        public const float ForeLength = 0.34f, UpperLength = 0.33f;
        /// <summary>Hands are drawn this much larger than their model, like the tools they hold (ToolView.Scale).</summary>
        public const float Scale = 1.15f;

        public static Vector3 Shoulder(bool left) => new Vector3(left ? -0.24f : 0.24f, -0.42f, -0.10f);
        public static Vector3 Pole(bool left) => new Vector3(left ? -0.55f : 0.55f, -1f, -0.20f);

        /// <summary>A far reach may make an arm this much longer; nobody sees it.</summary>
        public const float Stretch = 1.16f;

        /// <summary>Where the elbow goes. If the hand is further than the arm is long, it stretches a little, and then the shoulder comes along (the body turns into the reach).</summary>
        public static Vector3 Elbow(ref Vector3 shoulder, Vector3 hand, Vector3 pole)
        {
            float k = Mathf.Clamp((hand - shoulder).magnitude / ((ForeLength + UpperLength) * 0.985f), 1f, Stretch), Fore = ForeLength * k, Upper = UpperLength * k;
            Vector3 d = hand - shoulder;
            float len = d.magnitude, most = (Fore + Upper) * 0.985f;
            if (len < 0.02f) { shoulder += Vector3.down * 0.1f; d = hand - shoulder; len = d.magnitude; }
            Vector3 dir = d / len;
            if (len > most) { shoulder += dir * (len - most); len = most; }
            float along = Mathf.Clamp((Upper * Upper - Fore * Fore + len * len) / (2f * len), -Upper, Upper);
            Vector3 side = (pole - dir * Vector3.Dot(pole, dir)).normalized;
            return shoulder + dir * along + side * Mathf.Sqrt(Mathf.Max(0f, Upper * Upper - along * along));
        }

        // ---- the meshes ----

        static Color Skin => HandColours.Hand;
        static Color Sleeve => HandColours.Sleeve;

        /// <summary>From the elbow (the origin) along +z to the wrist.</summary>
        public static Mesh ForeMesh()
        {
            var m = new ModelBuilder();
            Color fold = Dim(Sleeve, 0.90f);
            bool bare = Mathf.Abs(Sleeve.r - Skin.r) + Mathf.Abs(Sleeve.g - Skin.g) + Mathf.Abs(Sleeve.b - Skin.b) < 0.15f;   // rolled up: no folds on skin
            m.Box(new Vector3(0f, 0f, 0.058f), new Vector3(0.108f, 0.108f, 0.225f), Sleeve);   // a little past the elbow, so the joint is closed
            m.Box(new Vector3(0f, 0f, 0.205f), new Vector3(0.097f, 0.097f, 0.09f), Sleeve);
            if (HandColours.Wrapped) for (int i = 0; i < 6; i++) m.Box(new Vector3(0f, 0f, 0.235f - i * 0.038f), new Vector3(i < 2 ? 0.100f : 0.111f, i < 2 ? 0.100f : 0.111f, 0.008f), Quaternion.Euler(0f, 7f, 0f), HandColours.Cuff);
            else if (!bare) foreach (float z in new[] { 0.062f, 0.128f }) m.Box(new Vector3(0f, 0f, z), new Vector3(0.1095f, 0.1095f, 0.007f), Quaternion.Euler(4f, 5f, 0f), fold);
            m.Box(new Vector3(0f, 0f, 0.262f), new Vector3(0.103f, 0.103f, 0.030f), HandColours.Cuff);
            m.Box(new Vector3(0f, 0f, 0.290f), new Vector3(0.070f, 0.070f, 0.050f), Skin);
            return m.ToMesh("Forearm");
        }

        /// <summary>From the shoulder (the origin) along +z to the elbow.</summary>
        public static Mesh UpperMesh()
        {
            var m = new ModelBuilder();
            m.Box(new Vector3(0f, 0f, 0.06f), new Vector3(0.135f, 0.135f, 0.16f), Sleeve);
            m.Box(new Vector3(0f, 0f, 0.22f), new Vector3(0.110f, 0.110f, 0.20f), Sleeve);
            return m.ToMesh("Upper arm");
        }

        static Color Dim(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, 1f);

        /// <summary>A closed hand round something that runs along +y, knuckles to +z, its middle at 'at'.</summary>
        public static void Fist(ModelBuilder m, Vector3 at, bool left)
        {
            float s = left ? 1f : -1f;
            Color skin = Skin, dark = HandColours.Knuckles;
            m.Box(at + new Vector3(0f, 0f, -0.007f), new Vector3(0.076f, 0.082f, 0.066f), skin);
            for (int i = 0; i < 4; i++)   // the fingers, wrapped round
            {
                float y = 0.0305f - i * 0.0203f;
                m.Box(at + new Vector3(0f, y, 0.033f), new Vector3(0.084f - (i == 3 ? 0.006f : 0f), 0.0180f, 0.030f), i % 2 == 0 ? skin : Color.Lerp(skin, dark, 0.45f));
                m.Box(at + new Vector3(0f, y, 0.0485f), new Vector3(0.060f, 0.0140f, 0.004f), dark);
            }
            m.Box(at + new Vector3(s * 0.040f, 0.024f, 0.004f), new Vector3(0.022f, 0.030f, 0.046f), skin);
            m.Box(at + new Vector3(s * 0.041f, 0.030f, 0.034f), new Vector3(0.021f, 0.024f, 0.026f), Color.Lerp(skin, dark, 0.3f));
        }

        /// <summary>A flat or half closed hand: the wrist at the origin, fingers along +y, the palm to +z, the thumb on the inside.</summary>
        static void Palm(ModelBuilder m, bool left, float curl)
        {
            float s = left ? 1f : -1f;
            Color skin = Skin, dark = HandColours.Knuckles;
            m.Box(new Vector3(0f, 0.008f, 0f), new Vector3(0.066f, 0.034f, 0.036f), skin);
            m.Box(new Vector3(0f, 0.052f, 0f), new Vector3(0.082f, 0.068f, 0.034f), skin);
            float[] length = { 0.066f, 0.074f, 0.069f, 0.054f };
            for (int i = 0; i < 4; i++)
            {
                float x = s * (0.0305f - i * 0.0203f), a = curl * (0.45f + 0.06f * i) * Mathf.Deg2Rad, b = curl * (1.05f + 0.06f * i) * Mathf.Deg2Rad;
                var root = new Vector3(x, 0.084f, 0f);
                var mid = root + new Vector3(0f, Mathf.Cos(a), Mathf.Sin(a)) * (length[i] * 0.55f);
                var tip = mid + new Vector3(0f, Mathf.Cos(b), Mathf.Sin(b)) * (length[i] * 0.50f);
                Color c = i % 2 == 0 ? skin : Color.Lerp(skin, dark, 0.35f);
                m.Limb(root, mid, 0.0182f, c);
                m.Limb(mid - (tip - mid) * 0.12f, tip, 0.0168f, c);
                m.Box(root + new Vector3(0f, 0f, -0.0145f), new Vector3(0.0160f, 0.0150f, 0.0080f), dark);   // a knuckle on the back
            }
            var t0 = new Vector3(s * 0.034f, 0.026f, 0.004f);
            var t1 = t0 + new Vector3(s * 0.026f, 0.030f, 0.006f + curl * 0.0003f);
            m.Limb(t0, t1, 0.024f, skin);
            m.Limb(t1 - (t1 - t0) * 0.1f, t1 + new Vector3(s * (0.008f - curl * 0.0003f), 0.030f, 0.004f + curl * 0.0003f), 0.021f, Color.Lerp(skin, dark, 0.25f));
        }

        static readonly Mesh[] hands = new Mesh[6];
        static int handsFor = -1;

        public static Mesh Hand(HandShape shape, bool left)
        {
            if (handsFor != HandColours.Version)
            {
                for (int i = 0; i < hands.Length; i++) { if (hands[i] != null) Object.Destroy(hands[i]); hands[i] = null; }
                handsFor = HandColours.Version;
            }
            int n = (int)shape * 2 + (left ? 1 : 0);
            if (hands[n] == null)
            {
                var m = new ModelBuilder();
                if (shape == HandShape.Fist) Fist(m, Vector3.zero, left); else Palm(m, left, shape == HandShape.Open ? 9f : 62f);
                hands[n] = m.ToMesh((left ? "Left " : "Right ") + shape);
            }
            return hands[n];
        }

        internal static Transform Part(string name, Transform parent, Material look, Mesh mesh)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = t.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = look;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return t;
        }
    }

    /// <summary>One arm: two bones between a shoulder and a hand.</summary>
    public sealed class ArmRig
    {
        readonly Transform fore, upper;
        readonly bool left;
        int version;

        public ArmRig(string name, Transform parent, Material look, bool left)
        {
            this.left = left;
            fore = Arms.Part(name + " forearm", parent, look, Arms.ForeMesh());
            upper = Arms.Part(name + " upper arm", parent, look, Arms.UpperMesh());
            version = HandColours.Version;
        }

        public bool Shown
        {
            get => fore.gameObject.activeSelf;
            set { if (fore.gameObject.activeSelf != value) { fore.gameObject.SetActive(value); upper.gameObject.SetActive(value); } }
        }

        /// <summary>Tests and pictures: where the elbow and the shoulder ended up.</summary>
        public Vector3 ElbowAt { get; private set; }
        public Vector3 ShoulderAt { get; private set; }

        /// <summary>'wrist' is where the forearm ends; 'lean' moves the shoulder with the body.</summary>
        public void Place(Vector3 wrist, Vector3 lean) => Place(wrist, Arms.Shoulder(left) + lean, Arms.Pole(left));

        public void Place(Vector3 wrist, Vector3 shoulder, Vector3 pole)
        {
            if (version != HandColours.Version)   // another skin or sleeve: another player's arms
            {
                version = HandColours.Version;
                Swap(fore, Arms.ForeMesh()); Swap(upper, Arms.UpperMesh());
            }
            Vector3 elbow = Arms.Elbow(ref shoulder, wrist, pole);
            ElbowAt = elbow; ShoulderAt = shoulder;
            Lay(fore, elbow, wrist, Arms.ForeLength); Lay(upper, shoulder, elbow, Arms.UpperLength);
        }

        static void Lay(Transform bone, Vector3 from, Vector3 to, float length)
        {
            bone.localPosition = from;
            Vector3 d = to - from;
            bone.localScale = new Vector3(1f, 1f, d.magnitude / length);
            if (d.sqrMagnitude > 1e-6f) bone.localRotation = Quaternion.LookRotation(d, Vector3.up);
        }

        static void Swap(Transform bone, Mesh mesh)
        {
            var f = bone.GetComponent<MeshFilter>();
            if (f.sharedMesh != null) Object.Destroy(f.sharedMesh);
            f.sharedMesh = mesh;
        }

        public void Destroy()
        {
            if (fore != null) Object.Destroy(fore.gameObject);
            if (upper != null) Object.Destroy(upper.gameObject);
        }
    }

    /// <summary>Where a free hand wants to be. Reasons are laid over each other, the most important one last.</summary>
    public struct HandReach
    {
        public Vector3 At; public Quaternion Turn; public HandShape Shape; public float Weight;

        /// <summary>Hanging down beside you, out of the picture.</summary>
        public static HandReach Away(bool left) => new HandReach
        {
            At = new Vector3(left ? -0.34f : 0.34f, -0.68f, 0.20f), Turn = Quaternion.LookRotation(new Vector3(0f, -0.6f, 0.8f), new Vector3(0f, 0.8f, 0.6f)), Shape = HandShape.Loose,
        };

        public void Lay(Vector3 at, Quaternion turn, HandShape shape, float w)
        {
            if (w <= 0f) return;
            w = Mathf.Min(w, 1f);
            At = Vector3.Lerp(At, at, w);
            Turn = Quaternion.Slerp(Turn, turn, w);
            if (w >= 0.4f || Weight < 0.05f) Shape = shape;
            Weight = 1f - (1f - Weight) * (1f - w);
        }

        public void Lay(Vector3 at, Vector3 up, Vector3 face, HandShape shape, float w) => Lay(at, new ToolView.Pose(at, up, face).Rot, shape, w);
    }

    /// <summary>A hand that holds nothing (or lets go of it now and then), with its arm.</summary>
    public sealed class FreeHand
    {
        readonly Transform hand;
        readonly MeshFilter look;
        readonly bool left;
        public readonly ArmRig Arm;

        public FreeHand(string name, Transform parent, Material material, bool left)
        {
            this.left = left;
            hand = Arms.Part(name, parent, material, null);
            look = hand.GetComponent<MeshFilter>();
            hand.localScale = Vector3.one * Arms.Scale;
            Arm = new ArmRig(name, parent, material, left);
            Shown = false;
        }

        public bool Shown
        {
            get => Arm.Shown;
            set { bool seen = value && !Covered; if (hand.gameObject.activeSelf != seen) hand.gameObject.SetActive(seen); Arm.Shown = value; }
        }

        /// <summary>Tests: where the hand is, in front of the camera.</summary>
        public Vector3 At => hand.localPosition;

        /// <summary>The hand is inside something (the power claw): only the arm is drawn.</summary>
        public bool Covered;

        public void Place(in HandReach r, Vector3 lean)
        {
            hand.localPosition = r.At; hand.localRotation = r.Turn;
            var mesh = Arms.Hand(r.Shape, left);
            if (look.sharedMesh != mesh) look.sharedMesh = mesh;
            Arm.Place(r.At, lean);
        }

        public void Destroy()
        {
            if (hand != null) Object.Destroy(hand.gameObject);
            Arm.Destroy();
        }
    }
}
