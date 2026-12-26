using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// What each goblin looks like (Oliver, 22 Dec 2026). They are one people: the same green, big ears and a longish nose,
    /// from the same head. You tell them apart by the rest:
    /// - Warrior (spear goblin): no shirt, a strap across its chest, a ragged fur skirt, a black topknot and tusks.
    /// - Crossbowman: fully clothed with a hood, a quiver full of arrows, a strapped crossbow and an annoying smirk.
    /// - Bowman: the crossbowman's poorer cousin: a moss green tunic, no hood but a red headband with a feather, a quiver and a plain wooden bow.
    /// - Bomber (TNT goblin): the smallest of them all, with a big bag of dynamite on its back.
    /// - Elite: chain armour from head to knee, a torn red cape and a scar over one blind eye.
    /// - Wizard: old and bent, a long white beard, a purple robe and hat, and a staff to walk with.
    /// - Brute: twice as wide, horned helmet, spiked shoulders, skull belt, a spiked ball on a chain. Beast master: a bear's skin and hood, a staff with a skull.
    /// The meshes are made once per kind and shared. Goblin.cs hangs them on its joints and moves them.
    /// The aliens of the moon have their own body (Goblin.BuildAlien).
    /// </summary>
    public static class GoblinLook
    {
        /// <summary>Leg and arm meshes hang down from their joint (hip, shoulder); Body stands on the ground; Held and Glow
        /// (spear, staff and its crystal) are held at the origin.</summary>
        public sealed class Parts { public Mesh Body, ArmL, ArmR, LegL, LegR, Held, Glow, Eyes; }

        /// <summary>How big it is next to an ordinary goblin.</summary>
        public static float Size(GoblinKind kind)
        {
            switch (kind)
            {
                case GoblinKind.Bomber: return 0.70f;
                case GoblinKind.Elite: return 1.06f;
                case GoblinKind.Wizard: return 0.94f;
                case GoblinKind.Brute: return 1.34f;
                case GoblinKind.BeastMaster: return 1.10f;
                default: return 1f;
            }
        }

        public static readonly Color Skin = new Color(0.40f, 0.61f, 0.23f), DarkSkin = new Color(0.25f, 0.41f, 0.15f);
        static readonly Color InnerEar = new Color(0.50f, 0.42f, 0.24f), Eye = new Color(1f, 0.87f, 0.28f), Black = new Color(0.06f, 0.05f, 0.05f);
        static readonly Color Bone = new Color(0.90f, 0.87f, 0.76f), Leather = new Color(0.40f, 0.25f, 0.14f), DarkLeather = new Color(0.25f, 0.16f, 0.10f);
        static readonly Color Wood = new Color(0.47f, 0.32f, 0.17f), Iron = new Color(0.64f, 0.66f, 0.70f), DarkIron = new Color(0.33f, 0.35f, 0.40f);
        static readonly Color Straw = new Color(0.78f, 0.62f, 0.36f), Red = new Color(0.68f, 0.12f, 0.10f), Mouth = new Color(0.20f, 0.07f, 0.06f);
        static readonly Color White = new Color(0.92f, 0.92f, 0.89f), Robe = new Color(0.33f, 0.18f, 0.47f), Gold = new Color(0.86f, 0.66f, 0.22f);
        static readonly Color Tunic = new Color(0.47f, 0.29f, 0.16f), Hood = new Color(0.23f, 0.29f, 0.31f), Sack = new Color(0.66f, 0.52f, 0.33f);
        public static readonly Color Magic = new Color(0.80f, 0.42f, 1f);

        // ---- the iron of the hardened goblins (tier 2 stone): the same helmet and shoulder plates for all of them ----------------
        public static bool WearsHelm(GoblinKind kind) => kind == GoblinKind.Warrior || kind == GoblinKind.Crossbowman || kind == GoblinKind.Bowman || kind == GoblinKind.Bomber || kind == GoblinKind.Elite;
        static Mesh helm;
        public static Mesh Helm
        {
            get
            {
                if (helm != null) return helm;
                var m = new PixelMesh(97);
                m.Box(0f, 1.655f, -0.015f, 0.53f, 0.15f, 0.50f, DarkIron);                        // the cap
                m.Box(0f, 1.765f, -0.015f, 0.38f, 0.09f, 0.36f, DarkIron);
                m.Box(0f, 1.575f, -0.015f, 0.56f, 0.05f, 0.53f, Iron);                            // its rim
                m.Box(0f, 1.50f, 0.232f, 0.06f, 0.13f, 0.03f, Iron);                              // a bar down over the nose
                m.Box(0f, 1.45f, -0.235f, 0.46f, 0.22f, 0.05f, DarkIron);                         // the neck guard
                foreach (int s in Sides)
                {
                    m.Box(s * 0.32f, 1.215f, 0f, 0.27f, 0.10f, 0.31f, DarkIron);                  // shoulder plates
                    m.Box(s * 0.345f, 1.145f, 0f, 0.26f, 0.05f, 0.29f, Iron);
                    m.Box(s * 0.34f, 1.30f, 0f, 0.06f, 0.09f, 0.06f, Bone);
                }
                return helm = m.ToMesh("Goblin helmet");
            }
        }

        static readonly Dictionary<GoblinKind, Parts> made = new Dictionary<GoblinKind, Parts>();

        public static Parts Of(GoblinKind kind)
        {
            if (made.TryGetValue(kind, out var p) && p.Body != null) return p;
            p = new Parts();
            switch (kind)
            {
                case GoblinKind.Warrior: Spearman(p); break;
                case GoblinKind.Crossbowman: Bowman(p, false); break;
                case GoblinKind.Bowman: Bowman(p, true); break;
                case GoblinKind.Bomber: Bomber(p); break;
                case GoblinKind.Elite: Elite(p); break;
                case GoblinKind.Brute: Brute(p); break;
                case GoblinKind.BeastMaster: BeastMaster(p); break;
                default: Wizard(p); break;
            }
            return made[kind] = p;
        }

        // ---- what they share ---------------------------------------------------------------------------------------

        /// <summary>Skull, jaw, the nose and the ears. Everything on a head is placed for one whose middle is at y 1.4.</summary>
        static void Head(PixelMesh m)
        {
            m.Box(0f, 1.41f, 0f, 0.42f, 0.36f, 0.38f, Skin);
            m.Box(0f, 1.245f, 0.03f, 0.34f, 0.11f, 0.35f, Skin);
            m.Box(0f, 1.17f, -0.02f, 0.18f, 0.08f, 0.18f, DarkSkin);                         // neck
            // The nose: long, bent down at the end.
            var rest = m.Frame;
            m.Box(0f, 1.405f, 0.235f, 0.085f, 0.12f, 0.10f, Skin);
            m.Turn(0f, 1.385f, 0.26f, 24f, 0f, 0f);
            m.Box(0f, 0f, 0.09f, 0.105f, 0.10f, 0.20f, Skin);
            m.Box(0f, -0.015f, 0.205f, 0.085f, 0.075f, 0.05f, DarkSkin);
            m.Frame = rest;
            // The ears: out, up and a little back, in three steps to a point.
            foreach (int s in Sides)
            {
                m.Turn(s * 0.19f, 1.41f, -0.03f, 0f, s * 20f, s * 20f);
                m.Box(s * 0.11f, 0.01f, 0f, 0.22f, 0.21f, 0.06f, Skin);
                m.Box(s * 0.28f, 0.035f, 0f, 0.14f, 0.15f, 0.055f, Skin);
                m.Box(s * 0.40f, 0.065f, 0f, 0.12f, 0.08f, 0.05f, Skin);
                m.Box(s * 0.13f, 0.01f, 0.03f, 0.18f, 0.11f, 0.02f, InnerEar);
                m.Box(s * 0.28f, 0.035f, 0.026f, 0.14f, 0.06f, 0.02f, InnerEar);
                m.Frame = rest;
            }
        }

        static readonly int[] Sides = { -1, 1 };

        /// <summary>One eye. open: 1 = wide. look: where the pupil sits, -1..1.</summary>
        static void EyeAt(PixelMesh m, int s, float open, float look, Color white)
        {
            m.Flat(s * 0.115f, 1.425f, 0.193f, 0.10f, 0.07f * open, 0.02f, white);
            m.Flat(s * 0.115f + look * 0.03f, 1.425f, 0.200f, 0.035f, 0.05f * Mathf.Min(open, 1.1f), 0.014f, Black);
        }

        /// <summary>A brow. tilt above 0 = angry (the inner end down).</summary>
        static void Brow(PixelMesh m, int s, float y, float tilt, Color c, float thick = 0.045f, float deep = 0.05f)
        {
            var rest = m.Frame;
            m.Turn(s * 0.115f, y, 0.195f, 0f, 0f, s * tilt);
            m.Box(0f, 0f, 0f, 0.15f, thick, deep, c);
            m.Frame = rest;
        }

        static void Tusk(PixelMesh m, float x, float y, float tall) => m.Flat(x, y + tall / 2f, 0.213f, 0.03f, tall, 0.03f, Bone);

        /// <summary>Bare arm: thin above, big forearm and hand. Straps: leather round the wrist.</summary>
        static PixelMesh BareArm(Color wrap)
        {
            var a = new PixelMesh(3);
            a.Box(0f, -0.13f, 0f, 0.13f, 0.28f, 0.14f, Skin);
            a.Box(0f, -0.34f, 0f, 0.155f, 0.20f, 0.16f, Skin);
            a.Box(0f, -0.49f, 0.01f, 0.14f, 0.12f, 0.15f, Skin);
            a.Box(0f, -0.39f, 0f, 0.175f, 0.09f, 0.18f, wrap);
            return a;
        }

        static Mesh Leg(Color thigh, Color shin, Color foot, bool toes, Color? weave = null)
        {
            var l = new PixelMesh(5);
            l.Box(0f, -0.16f, 0f, 0.19f, 0.34f, 0.20f, thigh, weave);
            l.Box(0f, -0.46f, 0f, 0.16f, 0.32f, 0.17f, shin);
            l.Box(0f, -0.645f, 0.045f, 0.19f, 0.11f, 0.30f, foot);
            if (toes) foreach (float x in new[] { -0.06f, 0f, 0.06f }) l.Flat(x, -0.675f, 0.20f, 0.035f, 0.04f, 0.02f, Bone);
            return l.ToMesh("Leg");
        }

        // ---- the spear goblin ----------------------------------------------------------------------------------------

        static void Spearman(Parts p)
        {
            var m = new PixelMesh(11);
            m.Box(0f, 1.05f, 0f, 0.46f, 0.26f, 0.27f, Skin);                                  // bare chest and belly
            m.Box(0f, 0.83f, 0.005f, 0.40f, 0.22f, 0.28f, Skin);
            m.Flat(0f, 0.985f, 0.136f, 0.34f, 0.018f, 0.012f, DarkSkin);                       // under the chest
            m.Flat(0f, 1.065f, 0.136f, 0.018f, 0.15f, 0.012f, DarkSkin);
            m.Flat(0f, 0.83f, 0.146f, 0.035f, 0.035f, 0.012f, DarkSkin);                       // belly button
            var rest = m.Frame;
            m.Turn(0f, 0.97f, 0f, 0f, 0f, -40f);                                               // the strap across
            m.Box(0f, 0f, 0f, 0.085f, 0.58f, 0.31f, Leather);
            m.Flat(0f, 0.02f, 0.16f, 0.10f, 0.08f, 0.02f, Iron);
            m.Flat(0f, 0.02f, 0.172f, 0.05f, 0.035f, 0.01f, DarkLeather);
            m.Frame = rest;
            m.Box(0f, 0.715f, 0f, 0.44f, 0.07f, 0.31f, DarkLeather);                           // belt and ragged skirt
            for (int i = 0; i < 6; i++)
            {
                float x = -0.19f + i * 0.076f, tall = i % 2 == 0 ? 0.21f : 0.15f;
                m.Box(x, 0.69f - tall / 2f, 0.145f, 0.06f, tall, 0.03f, i % 2 == 0 ? Straw : Leather);
                m.Box(x, 0.69f - tall / 2f, -0.145f, 0.06f, tall, 0.03f, i % 2 == 1 ? Straw : Leather);
            }
            foreach (int s in Sides) m.Box(s * 0.215f, 0.61f, 0f, 0.03f, 0.17f, 0.26f, Straw);

            Head(m);
            foreach (int s in Sides)
            {
                EyeAt(m, s, 0.85f, -s * 0.4f, Eye);
                Brow(m, s, 1.475f, 18f, DarkSkin);
                m.Flat(s * 0.165f, 1.335f, 0.193f, 0.07f, 0.022f, 0.012f, White);             // war paint
                m.Flat(s * 0.165f, 1.300f, 0.193f, 0.07f, 0.022f, 0.012f, White);
                Tusk(m, s * 0.10f, 1.235f, 0.075f);
            }
            m.Flat(0f, 1.235f, 0.207f, 0.24f, 0.022f, 0.012f, Mouth);
            m.Box(0f, 1.61f, -0.05f, 0.15f, 0.06f, 0.15f, DarkLeather);                        // topknot
            m.Box(0f, 1.67f, -0.06f, 0.09f, 0.05f, 0.09f, Leather);
            m.Turn(0f, 1.69f, -0.06f, -28f, 0f, 0f);
            m.Box(0f, 0.06f, 0f, 0.14f, 0.13f, 0.14f, Black);
            m.Box(0f, 0.15f, -0.02f, 0.09f, 0.08f, 0.09f, Black);
            m.Frame = rest;
            p.Body = m.ToMesh("Spear goblin");

            p.ArmL = p.ArmR = BareArm(Leather).ToMesh("Arm");
            p.LegL = p.LegR = Leg(Skin, Skin, Skin, true);

            var pole = new PixelMesh(13);
            pole.Box(0f, 0f, 0.175f, 0.05f, 0.05f, 1.85f, Wood);
            pole.Box(0f, 0f, 1.04f, 0.075f, 0.075f, 0.12f, Leather);
            pole.Box(0f, 0f, 1.17f, 0.13f, 0.035f, 0.14f, Iron);
            pole.Box(0f, 0f, 1.29f, 0.08f, 0.03f, 0.10f, Iron);
            pole.Box(0f, 0f, 1.37f, 0.035f, 0.025f, 0.08f, Iron);
            pole.Flat(0.05f, -0.07f, 1.02f, 0.02f, 0.12f, 0.04f, Red);                         // a rag on it
            p.Held = pole.ToMesh("Spear");
        }

        // ---- the crossbow goblin and the bow goblin --------------------------------------------------------------------

        static void Bowman(Parts p, bool plain)
        {
            var m = new PixelMesh(plain ? 22 : 21);
            Color Tunic = plain ? new Color(0.34f, 0.40f, 0.17f) : GoblinLook.Tunic, Hood = plain ? new Color(0.36f, 0.27f, 0.16f) : GoblinLook.Hood;
            m.Box(0f, 1.05f, 0f, 0.43f, 0.27f, 0.27f, Tunic);
            m.Box(0f, 0.80f, 0f, 0.45f, 0.24f, 0.30f, Tunic);
            m.Box(0f, 0.63f, 0f, 0.47f, 0.13f, 0.32f, Tunic);                                  // the tunic's hem
            m.Box(0f, 0.565f, 0f, 0.48f, 0.03f, 0.33f, DarkLeather);
            m.Box(0f, 0.80f, 0f, 0.465f, 0.06f, 0.315f, DarkLeather);                          // belt
            m.Flat(0f, 0.80f, 0.163f, 0.08f, 0.075f, 0.015f, Gold);
            m.Flat(0f, 1.04f, 0.138f, 0.02f, 0.22f, 0.012f, DarkLeather);                      // laces
            foreach (float y in new[] { 0.97f, 1.03f, 1.09f }) m.Flat(0f, y, 0.142f, 0.09f, 0.016f, 0.012f, Straw);
            m.Box(0f, 1.19f, 0f, 0.38f, 0.07f, 0.33f, Hood);                                   // collar of the hood
            m.Box(0f, 1.145f, 0.02f, 0.46f, 0.05f, 0.31f, Hood);
            var rest = m.Frame;
            m.Turn(0f, 0.98f, 0f, 0f, 0f, 38f);                                                // the quiver's strap
            m.Box(0f, 0f, 0f, 0.06f, 0.55f, 0.325f, Leather);
            m.Frame = rest;

            // The quiver, slanted over its right shoulder, arrows sticking out.
            m.Turn(0.06f, 1.00f, -0.23f, -6f, 0f, -20f);
            m.Box(0f, 0f, 0f, 0.20f, 0.50f, 0.16f, Leather);
            m.Box(0f, 0.23f, 0f, 0.225f, 0.05f, 0.185f, Gold);
            m.Box(0f, -0.10f, 0f, 0.215f, 0.04f, 0.175f, DarkLeather);
            m.Box(0f, -0.24f, 0f, 0.215f, 0.04f, 0.175f, DarkLeather);
            float[,] arrows = { { -0.06f, -0.03f, 0.40f }, { 0.00f, 0.03f, 0.46f }, { 0.06f, -0.02f, 0.42f }, { -0.03f, 0.04f, 0.36f }, { 0.05f, 0.05f, 0.37f } };
            for (int i = 0; i < 5; i++)
            {
                float x = arrows[i, 0], z = arrows[i, 1], top = arrows[i, 2];
                m.Flat(x, (0.2f + top) / 2f, z, 0.018f, top - 0.2f, 0.018f, Straw);
                var feather = i % 2 == 0 ? White : Red;
                m.Flat(x, top, z, 0.065f, 0.10f, 0.012f, feather);
                m.Flat(x, top, z, 0.012f, 0.10f, 0.065f, feather);
            }
            m.Frame = rest;

            Head(m);
            if (plain)
            {
                // Black hair in tufts, held by a red headband with its ends hanging down, and a feather.
                m.Box(0f, 1.61f, -0.04f, 0.38f, 0.05f, 0.32f, Black);
                foreach (float x in new[] { -0.13f, 0f, 0.13f }) m.Box(x, 1.655f, -0.03f - Mathf.Abs(x) * 0.4f, 0.09f, 0.07f, 0.12f, Black);
                m.Box(0f, 1.535f, 0f, 0.445f, 0.06f, 0.405f, Red);
                foreach (int s in Sides) m.Flat(s * 0.05f, 1.42f, -0.215f, 0.05f, 0.22f, 0.02f, Red);
                m.Turn(0.17f, 1.56f, -0.12f, -24f, 0f, -16f);
                m.Flat(0f, 0.14f, 0f, 0.07f, 0.28f, 0.018f, White);
                m.Flat(0f, 0.25f, 0.004f, 0.05f, 0.07f, 0.018f, Red);
                m.Frame = rest;
            }
            else
            {
            // The hood: over the top, the back and behind the ears.
            m.Box(0f, 1.605f, -0.02f, 0.47f, 0.07f, 0.43f, Hood);
            m.Box(0f, 1.655f, -0.07f, 0.34f, 0.05f, 0.30f, Hood);
            m.Box(0f, 1.41f, -0.21f, 0.47f, 0.40f, 0.05f, Hood);
            foreach (int s in Sides) { m.Box(s * 0.222f, 1.40f, -0.13f, 0.03f, 0.38f, 0.15f, Hood); m.Box(s * 0.222f, 1.55f, 0.06f, 0.03f, 0.08f, 0.24f, Hood); }
            }

            // The smirk: half-closed eyes looking sideways at you, one brow up, a grin pulled up on one side.
            foreach (int s in Sides)
            {
                EyeAt(m, s, 0.95f, 0.65f, Eye);
                m.Flat(s * 0.115f, 1.449f, 0.203f, 0.115f, 0.032f, 0.022f, DarkSkin);          // heavy lids
            }
            Brow(m, -1, 1.485f, 8f, DarkSkin);
            Brow(m, 1, 1.525f, -12f, DarkSkin);
            m.Flat(-0.075f, 1.225f, 0.208f, 0.13f, 0.018f, 0.014f, Mouth);
            for (int i = 0; i < 6; i++)
            {
                float x = 0.005f + i * 0.030f, y = 1.232f + i * i * 0.0030f, tall = i == 5 ? 0.030f : 0.030f + i * 0.007f;
                m.Flat(x, y, i > 4 ? 0.200f : 0.208f, 0.031f, tall, 0.014f, Mouth);
                if (i > 0 && i < 5) m.Flat(x, y + 0.004f, 0.214f, 0.025f, tall * 0.55f, 0.012f, i == 3 ? Gold : Bone);   // an even row of teeth, one of them gold
            }
            m.Flat(0.182f, 1.320f, 0.195f, 0.016f, 0.07f, 0.012f, DarkSkin);                   // the cheek it pushes up
            p.Body = m.ToMesh("Crossbow goblin");

            PixelMesh Sleeve()
            {
                var a = new PixelMesh(23);
                a.Box(0f, -0.15f, 0f, 0.155f, 0.32f, 0.165f, Tunic);
                a.Box(0f, -0.35f, 0f, 0.17f, 0.14f, 0.18f, DarkLeather);                       // bracer
                a.Box(0f, -0.31f, 0f, 0.18f, 0.02f, 0.19f, Straw);
                a.Box(0f, -0.48f, 0.01f, 0.14f, 0.13f, 0.15f, Skin);
                return a;
            }
            if (plain)
            {
                // The bow is held upright when the arm is stretched out: along the arm's z. The string is on the side of the shoulder.
                var hold = Sleeve();
                hold.Box(0f, -0.56f, 0f, 0.055f, 0.055f, 0.24f, Leather);
                foreach (int s in Sides)
                {
                    hold.Box(0f, -0.55f, s * 0.20f, 0.045f, 0.05f, 0.18f, Wood);
                    hold.Box(0f, -0.52f, s * 0.35f, 0.04f, 0.05f, 0.15f, Wood);
                    hold.Box(0f, -0.47f, s * 0.47f, 0.035f, 0.06f, 0.12f, Wood);
                    hold.Box(0f, -0.41f, s * 0.54f, 0.03f, 0.08f, 0.05f, Bone);
                }
                hold.Flat(0f, -0.40f, 0f, 0.012f, 0.012f, 1.06f, Bone);
                p.ArmL = hold.ToMesh("Arm with bow");
                p.ArmR = Sleeve().ToMesh("Arm");
                var shaft = new PixelMesh(27);
                shaft.Flat(0f, -0.58f, 0.05f, 0.022f, 0.62f, 0.022f, Straw);
                shaft.Flat(0f, -0.91f, 0.05f, 0.045f, 0.07f, 0.045f, Iron);
                shaft.Flat(0f, -0.31f, 0.05f, 0.012f, 0.10f, 0.07f, Red);
                p.Held = shaft.ToMesh("Arrow");
                p.LegL = p.LegR = Leg(Hood, Skin, DarkLeather, false);
                return;
            }
            p.ArmL = Sleeve().ToMesh("Arm");
            var bow = Sleeve();
            // It lies along the arm, top side up when the arm is stretched out: it points where the goblin aims.
            bow.Turn(0f, -0.50f, 0.09f, 90f, 0f, 0f);
            bow.Box(0f, -0.01f, 0.20f, 0.065f, 0.085f, 0.62f, Wood);                           // stock
            bow.Box(0f, -0.055f, -0.07f, 0.06f, 0.13f, 0.12f, Wood);
            foreach (float z in new[] { 0.14f, 0.27f, 0.45f }) bow.Box(0f, -0.01f, z, 0.085f, 0.105f, 0.045f, Leather);   // straps round it
            rest = bow.Frame;
            foreach (int s in Sides)
            {
                bow.Turn(0f, 0f, 0.44f, 0f, s * 18f, 0f);
                bow.Box(s * 0.16f, 0f, 0f, 0.30f, 0.05f, 0.055f, DarkIron);                    // the bow, swept back
                bow.Box(s * 0.13f, 0f, 0f, 0.04f, 0.075f, 0.075f, Leather);
                bow.Frame = rest;
                bow.Turn(s * 0.29f, 0f, 0.35f, 0f, s * 38f, 0f);
                bow.Flat(-s * 0.17f, 0f, 0f, 0.36f, 0.012f, 0.012f, Bone);                     // string
                bow.Frame = rest;
            }
            bow.Flat(0f, 0.042f, 0.34f, 0.02f, 0.02f, 0.36f, Straw);                          // a bolt on it
            bow.Flat(0f, 0.042f, 0.54f, 0.035f, 0.03f, 0.05f, Iron);
            p.ArmR = bow.ToMesh("Arm with crossbow");
            p.LegL = p.LegR = Leg(Hood, DarkLeather, DarkLeather, false);
        }

        // ---- the TNT goblin ----------------------------------------------------------------------------------------------

        static void Dynamite(PixelMesh m, float x, float y, float z, float tall)
        {
            m.Box(x, y + tall / 2f, z, 0.085f, tall, 0.085f, new Color(0.80f, 0.13f, 0.10f));
            m.Flat(x, y + tall * 0.62f, z, 0.092f, 0.035f, 0.092f, Bone);                      // paper band
            m.Flat(x, y + tall + 0.03f, z, 0.018f, 0.06f, 0.018f, Black);                      // fuse
            m.Flat(x, y + tall + 0.07f, z, 0.032f, 0.032f, 0.032f, new Color(1f, 0.70f, 0.22f));
        }

        static void Bomber(Parts p)
        {
            var m = new PixelMesh(31);
            m.Box(0f, 1.03f, 0f, 0.42f, 0.30f, 0.27f, Skin);
            m.Box(0f, 0.80f, 0f, 0.44f, 0.22f, 0.31f, Skin);                                   // round belly
            m.Box(0f, 1.00f, -0.01f, 0.44f, 0.30f, 0.255f, DarkLeather);                       // open waistcoat
            m.Box(0f, 1.00f, 0.02f, 0.18f, 0.31f, 0.25f, Skin);
            m.Box(0f, 0.70f, 0f, 0.45f, 0.08f, 0.32f, Sack);
            m.Flat(0.09f, 0.90f, 0.150f, 0.07f, 0.05f, 0.012f, new Color(0.13f, 0.17f, 0.09f)); // soot
            foreach (int s in Sides)
            {
                m.Box(s * 0.145f, 1.02f, 0.135f, 0.05f, 0.34f, 0.03f, Straw);                  // the bag's straps
                Dynamite(m, s * 0.215f, 0.68f, 0.13f, 0.20f);                                  // two sticks in its belt
            }

            // The bag: nearly as big as the goblin, too full to close.
            m.Box(0f, 0.93f, -0.34f, 0.58f, 0.58f, 0.36f, Sack);
            m.Box(0f, 0.63f, -0.34f, 0.48f, 0.06f, 0.30f, Sack);
            m.Box(0f, 1.235f, -0.34f, 0.63f, 0.07f, 0.41f, Straw);                             // rolled edge
            m.Box(0f, 1.03f, -0.34f, 0.595f, 0.035f, 0.375f, Leather);                         // rope
            m.Flat(0.17f, 0.78f, -0.525f, 0.11f, 0.11f, 0.012f, Leather);                      // patch
            float[,] sticks = { { -0.23f, -0.24f, 0.30f }, { -0.13f, -0.36f, 0.36f }, { -0.02f, -0.45f, 0.30f }, { 0.10f, -0.36f, 0.38f }, { 0.23f, -0.25f, 0.33f }, { 0.22f, -0.43f, 0.27f }, { -0.22f, -0.44f, 0.25f }, { 0.01f, -0.27f, 0.42f } };
            for (int i = 0; i < 8; i++) Dynamite(m, sticks[i, 0], 1.22f, sticks[i, 1], sticks[i, 2] + 0.13f);
            // "TNT" on the back and on both sides, in red letters.
            string[] tnt = { "###.#..#.###", ".#..##.#..#.", ".#..#.##..#.", ".#..#..#..#." };
            m.Flat(0f, 0.905f, -0.523f, 0.44f, 0.19f, 0.012f, Bone);
            foreach (int s in Sides) m.Flat(s * 0.293f, 0.905f, -0.34f, 0.012f, 0.17f, 0.32f, Bone);
            for (int r = 0; r < 4; r++)
                for (int c = 0; c < 12; c++)
                {
                    if (tnt[r][c] != '#') continue;
                    float y = 0.955f - r * 0.034f;
                    m.Flat(-0.187f + c * 0.034f, y, -0.530f, 0.034f, 0.034f, 0.012f, Red);
                    foreach (int s in Sides) m.Flat(s * 0.300f, y, -0.34f + s * (-0.132f + c * 0.024f), 0.012f, 0.034f, 0.024f, Red);
                }

            Head(m);
            foreach (int s in Sides)
            {
                EyeAt(m, s, 1.5f, -s * 0.5f, White);                                           // wide, mad eyes
                Brow(m, s, 1.505f, -14f, DarkSkin, 0.035f);
                m.Box(s * 0.10f, 1.585f, 0.165f, 0.16f, 0.12f, 0.10f, Leather);                // goggles pushed up
                m.Flat(s * 0.10f, 1.585f, 0.218f, 0.10f, 0.07f, 0.012f, new Color(0.95f, 0.55f, 0.15f));
            }
            m.Box(0f, 1.575f, -0.01f, 0.45f, 0.06f, 0.41f, DarkLeather);                       // their strap
            m.Flat(0f, 1.245f, 0.207f, 0.28f, 0.065f, 0.012f, Mouth);                          // a grin full of gaps
            foreach (float x in new[] { -0.11f, -0.065f, 0.025f, 0.07f, 0.115f }) m.Flat(x, 1.262f, 0.213f, 0.032f, 0.030f, 0.012f, Bone);
            foreach (float x in new[] { -0.09f, 0f, 0.09f }) m.Flat(x, 1.226f, 0.213f, 0.032f, 0.024f, 0.012f, Bone);
            m.Flat(-0.15f, 1.33f, 0.193f, 0.08f, 0.05f, 0.010f, new Color(0.13f, 0.17f, 0.09f));
            p.Body = m.ToMesh("TNT goblin");

            p.ArmL = p.ArmR = BareArm(Straw).ToMesh("Arm");
            p.LegL = p.LegR = Leg(Sack, Skin, DarkLeather, false);
        }

        // ---- the elite -----------------------------------------------------------------------------------------------------

        static void Elite(Parts p)
        {
            Color a = new Color(0.58f, 0.60f, 0.65f), b = new Color(0.34f, 0.36f, 0.41f);      // the two tones of the chain
            var m = new PixelMesh(41);
            m.Box(0f, 1.05f, 0f, 0.48f, 0.28f, 0.30f, a, b);
            m.Box(0f, 0.81f, 0f, 0.46f, 0.22f, 0.30f, a, b);
            m.Box(0f, 0.59f, 0f, 0.50f, 0.24f, 0.36f, a, b);                                   // down to the thighs
            m.Box(0f, 0.755f, 0f, 0.49f, 0.08f, 0.33f, DarkLeather);
            m.Flat(0f, 0.755f, 0.17f, 0.11f, 0.10f, 0.02f, Gold);
            m.Box(0f, 0.57f, 0.19f, 0.15f, 0.29f, 0.02f, Red);                                 // red cloth from the belt
            m.Box(0f, 1.185f, 0f, 0.42f, 0.09f, 0.34f, a, b);                                  // the coif's collar
            foreach (int s in Sides)
            {
                m.Box(s * 0.315f, 1.20f, 0f, 0.24f, 0.09f, 0.27f, DarkIron);                   // shoulder plates
                m.Box(s * 0.335f, 1.14f, 0f, 0.23f, 0.05f, 0.25f, Iron);
                m.Flat(s * 0.32f, 1.265f, 0f, 0.05f, 0.06f, 0.05f, Bone);
            }
            var rest = m.Frame;
            m.Turn(0f, 1.17f, -0.17f, 7f, 0f, 0f);                                             // the cape, torn at the end
            m.Box(0f, -0.32f, -0.01f, 0.46f, 0.64f, 0.03f, Red);
            for (int i = 0; i < 4; i++) m.Box(-0.17f + i * 0.115f, -0.66f - (i % 2) * 0.035f, -0.01f, 0.08f, 0.09f + (i % 2) * 0.07f, 0.03f, Red);
            m.Frame = rest;

            Head(m);
            m.Box(0f, 1.61f, -0.01f, 0.47f, 0.07f, 0.44f, a, b);                               // chain over the head, the face open
            m.Box(0f, 1.41f, -0.21f, 0.47f, 0.42f, 0.05f, a, b);
            foreach (int s in Sides) { m.Box(s * 0.222f, 1.39f, -0.14f, 0.03f, 0.42f, 0.14f, a, b); m.Box(s * 0.222f, 1.28f, 0.03f, 0.03f, 0.20f, 0.24f, a, b); m.Box(s * 0.222f, 1.55f, 0.07f, 0.03f, 0.08f, 0.26f, a, b); }
            m.Box(0f, 1.565f, 0.205f, 0.47f, 0.045f, 0.03f, Iron);

            EyeAt(m, -1, 0.85f, 0.35f, Eye);
            Brow(m, -1, 1.475f, 20f, DarkSkin, 0.05f);
            // The blind eye, and the scar from the brow down over it.
            m.Flat(0.115f, 1.425f, 0.193f, 0.10f, 0.045f, 0.02f, new Color(0.80f, 0.82f, 0.82f));
            Brow(m, 1, 1.475f, 20f, DarkSkin, 0.05f);
            Color cut = new Color(0.70f, 0.13f, 0.12f), edge = new Color(0.62f, 0.44f, 0.30f);
            m.Turn(0.115f, 1.41f, 0.205f, 0f, 0f, -9f);
            m.Flat(0f, 0.005f, 0.008f, 0.062f, 0.285f, 0.030f, edge);
            m.Flat(0f, 0.005f, 0.012f, 0.030f, 0.275f, 0.032f, cut);
            foreach (float y in new[] { -0.085f, -0.03f, 0.085f }) m.Flat(0f, y, 0.014f, 0.095f, 0.016f, 0.030f, cut);   // old stitches
            m.Frame = rest;
            m.Flat(0f, 1.24f, 0.207f, 0.24f, 0.024f, 0.012f, Mouth);
            Tusk(m, -0.105f, 1.24f, 0.09f);
            Tusk(m, 0.105f, 1.24f, 0.055f);
            p.Body = m.ToMesh("Elite goblin");

            PixelMesh Sleeve()
            {
                var arm = new PixelMesh(43);
                arm.Box(0f, -0.15f, 0f, 0.165f, 0.32f, 0.175f, a, b);
                arm.Box(0f, -0.36f, 0f, 0.18f, 0.15f, 0.19f, DarkIron);
                arm.Box(0f, -0.49f, 0.01f, 0.15f, 0.12f, 0.16f, Skin);
                return arm;
            }
            p.ArmL = Sleeve().ToMesh("Arm");
            var sword = Sleeve();
            sword.Box(0f, -0.50f, 0.05f, 0.05f, 0.06f, 0.26f, DarkLeather);
            sword.Box(0f, -0.50f, -0.10f, 0.08f, 0.09f, 0.06f, Gold);
            sword.Box(0f, -0.50f, 0.19f, 0.07f, 0.27f, 0.05f, Gold);
            sword.Box(0f, -0.50f, 0.56f, 0.035f, 0.13f, 0.70f, Iron);
            sword.Box(0f, -0.50f, 0.52f, 0.042f, 0.035f, 0.58f, DarkIron);
            sword.Box(0f, -0.50f, 0.94f, 0.032f, 0.075f, 0.08f, Iron);
            p.ArmR = sword.ToMesh("Arm with sword");
            p.LegL = p.LegR = Leg(DarkLeather, DarkIron, DarkIron, false);
        }

        // ---- the wizard ------------------------------------------------------------------------------------------------------

        static void Wizard(Parts p)
        {
            Color dark = Robe * 0.72f; dark.a = 1f;
            var m = new PixelMesh(51);
            m.Box(0f, 1.05f, 0f, 0.42f, 0.28f, 0.29f, Robe);
            m.Box(0f, 1.10f, -0.16f, 0.32f, 0.26f, 0.12f, Robe);                               // the bent back
            m.Box(0f, 0.80f, 0f, 0.44f, 0.24f, 0.32f, Robe);
            m.Box(0f, 0.52f, 0f, 0.50f, 0.34f, 0.40f, Robe);                                   // the robe, wider to the ground
            m.Box(0f, 0.27f, 0f, 0.54f, 0.18f, 0.45f, Robe);
            m.Box(0f, 0.19f, 0f, 0.56f, 0.05f, 0.47f, Gold);
            m.Box(0f, 0.72f, 0f, 0.46f, 0.055f, 0.345f, Gold);                                 // cord
            m.Box(0.13f, 0.60f, 0.21f, 0.03f, 0.20f, 0.03f, Gold);
            m.Box(-0.20f, 0.60f, 0.19f, 0.11f, 0.13f, 0.09f, Leather);                         // pouch
            m.Flat(0.17f, 0.36f, 0.225f, 0.10f, 0.10f, 0.012f, dark);                          // patches
            m.Flat(-0.12f, 0.40f, -0.206f, 0.12f, 0.11f, 0.012f, Leather);

            // The head hangs forward.
            var rest = m.Frame;
            m.Frame = Matrix4x4.TRS(new Vector3(0f, -0.07f, 0.11f), Quaternion.identity, Vector3.one);
            Head(m);
            foreach (int s in Sides)
            {
                EyeAt(m, s, 0.6f, -s * 0.2f, Eye);
                Brow(m, s, 1.475f, -10f, White, 0.06f, 0.09f);                                 // bushy brows
                m.Box(s * 0.205f, 1.455f, 0.21f, 0.05f, 0.09f, 0.05f, White);
                m.Flat(s * 0.125f, 1.375f, 0.193f, 0.09f, 0.014f, 0.010f, DarkSkin);           // bags and wrinkles
                m.Flat(s * 0.150f, 1.345f, 0.193f, 0.07f, 0.012f, 0.010f, DarkSkin);
                m.Box(s * 0.075f, 1.285f, 0.225f, 0.13f, 0.045f, 0.05f, White);                // moustache, hanging
                m.Box(s * 0.145f, 1.235f, 0.225f, 0.045f, 0.12f, 0.05f, White);
                m.Box(s * 0.195f, 1.30f, 0.05f, 0.05f, 0.22f, 0.16f, White);                   // side whiskers
            }
            m.Box(0f, 1.20f, 0.195f, 0.32f, 0.11f, 0.09f, White);                              // the beard, to its belt
            m.Box(0f, 1.09f, 0.200f, 0.27f, 0.14f, 0.09f, White);
            m.Box(0.005f, 0.96f, 0.200f, 0.20f, 0.14f, 0.08f, White);
            m.Box(-0.005f, 0.84f, 0.195f, 0.13f, 0.13f, 0.07f, White);
            m.Box(0.01f, 0.75f, 0.190f, 0.06f, 0.09f, 0.06f, White);
            // The hat: wide, worn, its point fallen back.
            m.Box(0f, 1.595f, -0.01f, 0.64f, 0.04f, 0.60f, Robe);
            m.Box(0f, 1.655f, -0.01f, 0.41f, 0.10f, 0.39f, Robe);
            m.Box(0f, 1.635f, -0.01f, 0.425f, 0.05f, 0.405f, Gold);
            m.Box(0f, 1.745f, -0.04f, 0.30f, 0.10f, 0.28f, Robe);
            m.Box(0.02f, 1.825f, -0.10f, 0.20f, 0.08f, 0.20f, Robe);
            m.Box(0.05f, 1.850f, -0.21f, 0.13f, 0.08f, 0.16f, Robe);
            m.Box(0.07f, 1.815f, -0.31f, 0.08f, 0.08f, 0.09f, dark);
            m.Flat(-0.09f, 1.70f, 0.188f, 0.09f, 0.07f, 0.012f, dark);
            m.Frame = rest;
            p.Body = m.ToMesh("Goblin wizard");

            var arm = new PixelMesh(53);
            arm.Box(0f, -0.13f, 0f, 0.16f, 0.28f, 0.17f, Robe);
            arm.Box(0f, -0.32f, 0f, 0.20f, 0.14f, 0.22f, Robe);                                // wide sleeves
            arm.Box(0f, -0.39f, 0f, 0.215f, 0.035f, 0.235f, Gold);
            arm.Box(0f, -0.47f, 0.01f, 0.115f, 0.14f, 0.12f, Skin);
            p.ArmL = p.ArmR = arm.ToMesh("Arm");
            p.LegL = p.LegR = Leg(Robe, Skin, Skin, true);

            // The staff: crooked wood, claws at the top round a crystal.
            var staff = new PixelMesh(55);
            staff.Box(0f, -0.48f, 0f, 0.055f, 0.68f, 0.055f, Wood);
            staff.Box(0.012f, -0.02f, 0.008f, 0.065f, 0.30f, 0.065f, Wood);
            staff.Box(-0.006f, 0.33f, 0f, 0.055f, 0.42f, 0.055f, Wood);
            staff.Box(0f, 0.02f, 0f, 0.085f, 0.09f, 0.085f, Leather);
            staff.Box(0f, 0.53f, 0f, 0.12f, 0.06f, 0.12f, Wood);
            staff.Box(0.03f, 0.40f, 0.05f, 0.02f, 0.10f, 0.02f, Bone);
            foreach (int s in Sides)
            {
                staff.Box(s * 0.085f, 0.62f, 0f, 0.04f, 0.16f, 0.05f, Wood);
                staff.Box(s * 0.065f, 0.73f, 0f, 0.035f, 0.08f, 0.04f, Wood);
                staff.Box(0f, 0.60f, s * 0.08f, 0.05f, 0.12f, 0.035f, Wood);
            }
            p.Held = staff.ToMesh("Staff");
            var gem = new PixelMesh(57);
            gem.Flat(0f, 0f, 0f, 0.085f, 0.15f, 0.085f, Color.white);
            gem.Flat(0f, 0f, 0f, 0.115f, 0.08f, 0.115f, new Color(0.86f, 0.80f, 0.92f));
            p.Glow = gem.ToMesh("Crystal");
        }

        // ---- the brute ---------------------------------------------------------------------------------------------------------

        static readonly Color BruteSkin = new Color(0.34f, 0.50f, 0.20f), BruteDark = new Color(0.21f, 0.33f, 0.13f), Horn = new Color(0.80f, 0.72f, 0.55f), HornDark = new Color(0.45f, 0.36f, 0.25f);

        /// <summary>A mountain of muscle: horned iron helmet, spiked shoulders, straps, a belt with a skull, and an angry face with its teeth bare.</summary>
        static void Brute(Parts p)
        {
            var m = new PixelMesh(71);
            m.Box(0f, 1.10f, 0f, 0.74f, 0.34f, 0.44f, BruteSkin);                                                                // chest, hunched shoulders, a hard belly
            m.Box(0f, 1.24f, -0.06f, 0.62f, 0.16f, 0.40f, BruteSkin);
            m.Box(0f, 0.86f, 0.02f, 0.62f, 0.20f, 0.42f, BruteSkin);
            foreach (int s in Sides)
            {
                m.Box(s * 0.175f, 1.12f, 0.215f, 0.32f, 0.20f, 0.07f, BruteSkin);                                                // the breast, two plates of muscle
                m.Flat(s * 0.175f, 1.012f, 0.236f, 0.30f, 0.018f, 0.02f, BruteDark);
                for (int k = 0; k < 2; k++) m.Box(s * 0.095f, 0.935f - k * 0.10f, 0.235f, 0.16f, 0.08f, 0.03f, BruteSkin);
            }
            m.Flat(0f, 1.10f, 0.252f, 0.02f, 0.18f, 0.012f, BruteDark);
            m.Flat(-0.20f, 1.13f, 0.254f, 0.16f, 0.022f, 0.012f, new Color(0.60f, 0.42f, 0.30f));                               // an old scar
            var rest = m.Frame;
            foreach (int s in Sides)                                                                                            // straps crossed over the chest, a ring in the middle
            {
                m.Turn(0f, 1.05f, 0.262f, 0f, 0f, s * 38f);
                m.Box(0f, 0f, 0f, 0.075f, 0.66f, 0.03f, Leather);
                m.Frame = rest;
                m.Turn(0f, 1.05f, -0.265f, 0f, 0f, s * 38f);
                m.Box(0f, 0f, 0f, 0.075f, 0.66f, 0.03f, Leather);
                m.Frame = rest;
            }
            m.Box(0f, 1.05f, 0.285f, 0.12f, 0.12f, 0.03f, DarkIron); m.Flat(0f, 1.05f, 0.302f, 0.05f, 0.05f, 0.01f, Black);
            // the belt, and the skull on it
            m.Box(0f, 0.735f, 0.01f, 0.68f, 0.11f, 0.47f, DarkLeather);
            for (int k = -2; k <= 2; k++) if (k != 0) m.Flat(k * 0.135f, 0.735f, 0.25f, 0.045f, 0.045f, 0.03f, Iron);
            m.Box(0f, 0.745f, 0.265f, 0.17f, 0.14f, 0.07f, Bone); m.Box(0f, 0.665f, 0.262f, 0.11f, 0.05f, 0.06f, Bone);
            foreach (int s in Sides) { m.Flat(s * 0.042f, 0.75f, 0.302f, 0.045f, 0.045f, 0.01f, Black); m.Flat(s * 0.025f, 0.655f, 0.294f, 0.012f, 0.04f, 0.01f, Black); }
            m.Box(0f, 0.55f, 0.20f, 0.30f, 0.32f, 0.05f, Leather); m.Box(0f, 0.55f, -0.20f, 0.36f, 0.32f, 0.05f, Leather);      // a skirt of hide and iron strips
            foreach (int s in Sides) { m.Box(s * 0.24f, 0.60f, 0.17f, 0.13f, 0.22f, 0.06f, DarkIron); m.Box(s * 0.31f, 0.59f, 0f, 0.06f, 0.24f, 0.30f, DarkLeather); }
            // shoulder armour in three plates, with long spikes
            foreach (int s in Sides)
            {
                m.Turn(s * 0.45f, 1.33f, 0f, 0f, 0f, -s * 16f);
                m.Box(0f, 0.02f, 0f, 0.36f, 0.12f, 0.42f, DarkIron);
                m.Box(s * 0.07f, -0.07f, 0f, 0.30f, 0.10f, 0.39f, Iron);
                m.Box(s * 0.12f, -0.15f, 0f, 0.24f, 0.08f, 0.35f, DarkIron);
                for (int k = -1; k <= 1; k++)
                {
                    m.Box(s * 0.05f, 0.12f, k * 0.13f, 0.075f, 0.10f, 0.075f, Horn); m.Box(s * 0.065f, 0.20f, k * 0.13f, 0.05f, 0.09f, 0.05f, Horn); m.Flat(s * 0.08f, 0.27f, k * 0.13f, 0.026f, 0.07f, 0.026f, Bone);
                }
                m.Frame = rest;
            }
            // The head sits low between the shoulders, pushed forward.
            m.Frame = Matrix4x4.TRS(new Vector3(0f, -0.005f, 0.13f), Quaternion.identity, Vector3.one);
            m.Box(0f, 1.44f, 0f, 0.40f, 0.30f, 0.38f, BruteSkin);
            m.Box(0f, 1.285f, 0.055f, 0.42f, 0.16f, 0.36f, BruteSkin);                                                          // the jaw, wider than the head
            m.Box(0f, 1.225f, 0.19f, 0.24f, 0.07f, 0.12f, BruteDark);
            m.Box(0f, 1.40f, 0.215f, 0.12f, 0.09f, 0.07f, BruteSkin); m.Flat(-0.03f, 1.37f, 0.252f, 0.025f, 0.02f, 0.01f, Black); m.Flat(0.03f, 1.37f, 0.252f, 0.025f, 0.02f, 0.01f, Black);
            m.Flat(0f, 1.295f, 0.237f, 0.29f, 0.085f, 0.014f, Mouth);                                                           // roaring: teeth above and below
            for (int k = -3; k <= 3; k++) { m.Flat(k * 0.04f, 1.325f, 0.246f, 0.028f, 0.03f, 0.014f, Bone); if (Mathf.Abs(k) < 3) m.Flat(k * 0.04f + 0.01f, 1.268f, 0.246f, 0.026f, 0.026f, 0.014f, Bone); }
            foreach (int s in Sides)
            {
                m.Box(s * 0.135f, 1.335f, 0.255f, 0.05f, 0.13f, 0.05f, Bone); m.Flat(s * 0.142f, 1.415f, 0.26f, 0.028f, 0.05f, 0.028f, Bone);   // tusks
                m.Flat(s * 0.105f, 1.462f, 0.196f, 0.095f, 0.045f, 0.02f, new Color(1f, 0.55f, 0.14f)); m.Flat(s * 0.088f, 1.462f, 0.203f, 0.03f, 0.045f, 0.016f, Black);
                m.Turn(s * 0.11f, 1.505f, 0.205f, 0f, 0f, s * 27f); m.Box(0f, 0f, 0f, 0.19f, 0.06f, 0.07f, BruteDark); m.Frame = Matrix4x4.TRS(new Vector3(0f, -0.005f, 0.13f), Quaternion.identity, Vector3.one);
                m.Turn(s * 0.21f, 1.42f, -0.02f, 0f, s * 24f, s * 6f); m.Box(s * 0.08f, 0f, 0f, 0.17f, 0.12f, 0.05f, BruteSkin); m.Box(s * 0.18f, 0.01f, 0f, 0.07f, 0.06f, 0.045f, BruteSkin); m.Frame = Matrix4x4.TRS(new Vector3(0f, -0.005f, 0.13f), Quaternion.identity, Vector3.one);
            }
            // The helmet, and two great horns that curl out, up and forward.
            m.Box(0f, 1.60f, -0.01f, 0.45f, 0.11f, 0.43f, DarkIron); m.Box(0f, 1.68f, -0.02f, 0.35f, 0.08f, 0.33f, DarkIron); m.Box(0f, 1.44f, -0.20f, 0.45f, 0.30f, 0.05f, DarkIron);
            m.Box(0f, 1.553f, 0f, 0.47f, 0.04f, 0.45f, Iron); m.Box(0f, 1.52f, 0.215f, 0.06f, 0.13f, 0.04f, Iron); m.Box(0f, 1.73f, 0.02f, 0.05f, 0.05f, 0.30f, Iron);
            foreach (int s in Sides)
            {
                float[] x = { 0.27f, 0.38f, 0.475f, 0.53f, 0.54f, 0.51f }, y = { 1.62f, 1.63f, 1.68f, 1.77f, 1.865f, 1.93f }, z = { -0.02f, -0.02f, 0f, 0.03f, 0.075f, 0.105f }, w = { 0.15f, 0.145f, 0.13f, 0.11f, 0.085f, 0.055f };
                for (int k = 0; k < 6; k++) m.Box(s * x[k], y[k], z[k], w[k] + 0.02f, w[k], w[k], k % 2 == 0 ? Horn : k == 5 ? Bone : HornDark);
            }
            m.Frame = rest;
            p.Body = m.ToMesh("Orc brute");

            PixelMesh Arm(int seed)
            {
                var a = new PixelMesh(seed);
                a.Box(0f, -0.12f, 0f, 0.27f, 0.30f, 0.28f, BruteSkin); a.Box(0f, -0.34f, 0.01f, 0.29f, 0.22f, 0.29f, BruteSkin);
                a.Box(0f, -0.38f, 0.01f, 0.32f, 0.14f, 0.32f, DarkLeather);
                foreach (int q in Sides) { a.Flat(q * 0.175f, -0.38f, 0.01f, 0.05f, 0.04f, 0.04f, Horn); a.Flat(q * 0.08f, -0.38f, 0.185f, 0.04f, 0.04f, 0.05f, Horn); }
                a.Box(0f, -0.52f, 0.02f, 0.24f, 0.16f, 0.24f, BruteSkin); a.Box(0f, -0.50f, 0.15f, 0.20f, 0.10f, 0.05f, BruteDark);
                return a;
            }
            p.ArmL = Arm(73).ToMesh("Arm");
            var right = Arm(75);
            right.Box(0f, -0.53f, 0.30f, 0.075f, 0.075f, 1.05f, Wood);                                                          // the shaft, iron at both ends
            foreach (float at in new[] { -0.22f, 0.10f, 0.28f }) right.Box(0f, -0.53f, at, 0.095f, 0.095f, 0.07f, DarkLeather);
            right.Box(0f, -0.53f, 0.80f, 0.11f, 0.11f, 0.16f, DarkIron); right.Flat(0f, -0.53f, 0.90f, 0.05f, 0.05f, 0.06f, Iron);
            p.ArmR = right.ToMesh("Arm with shaft");

            // Chain and ball: hangs from the end of the shaft.
            var b = new PixelMesh(77);
            for (int k = 0; k < 5; k++) b.Box(0f, -0.045f - k * 0.075f, 0f, k % 2 == 0 ? 0.03f : 0.07f, 0.085f, k % 2 == 0 ? 0.07f : 0.03f, Iron);
            const float Mid = -0.58f;
            b.Box(0f, Mid, 0f, 0.36f, 0.26f, 0.26f, DarkIron); b.Box(0f, Mid, 0f, 0.26f, 0.36f, 0.26f, DarkIron); b.Box(0f, Mid, 0f, 0.26f, 0.26f, 0.36f, DarkIron);
            foreach (var d in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back, Vector3.down, new Vector3(0.7f, 0.7f, 0f), new Vector3(-0.7f, 0.7f, 0f), new Vector3(0f, 0.7f, 0.7f), new Vector3(0f, 0.7f, -0.7f),
                new Vector3(0.7f, -0.7f, 0f), new Vector3(-0.7f, -0.7f, 0f), new Vector3(0f, -0.7f, 0.7f), new Vector3(0f, -0.7f, -0.7f), new Vector3(0.7f, 0f, 0.7f), new Vector3(-0.7f, 0f, 0.7f), new Vector3(0.7f, 0f, -0.7f), new Vector3(-0.7f, 0f, -0.7f) })
            {
                b.Frame = Matrix4x4.TRS(new Vector3(0f, Mid, 0f), Quaternion.FromToRotation(Vector3.up, d), Vector3.one);
                b.Box(0f, 0.20f, 0f, 0.075f, 0.09f, 0.075f, Iron); b.Flat(0f, 0.275f, 0f, 0.035f, 0.08f, 0.035f, Bone);
            }
            p.Held = b.ToMesh("Morning star");

            var leg = new PixelMesh(79);
            leg.Box(0f, -0.15f, 0f, 0.27f, 0.32f, 0.29f, DarkLeather); leg.Box(0f, -0.43f, 0f, 0.24f, 0.28f, 0.26f, BruteSkin);
            leg.Box(0f, -0.50f, 0.01f, 0.28f, 0.16f, 0.30f, Leather); leg.Box(0f, -0.40f, 0.14f, 0.18f, 0.22f, 0.05f, DarkIron);
            leg.Box(0f, -0.635f, 0.05f, 0.28f, 0.13f, 0.40f, DarkLeather); foreach (int s in Sides) leg.Flat(s * 0.07f, -0.66f, 0.26f, 0.06f, 0.06f, 0.05f, Horn);
            p.LegL = p.LegR = leg.ToMesh("Leg");
        }
        /// <summary>The end of the brute's shaft, seen from its right shoulder: the chain hangs there.</summary>
        public static readonly Vector3 ChainAt = new Vector3(0f, -0.53f, 0.91f);

        // ---- the beast master ---------------------------------------------------------------------------------------------------

        /// <summary>The colour of the beast master's magic, and of its eyes.</summary>
        public static readonly Color Wild = new Color(1f, 0.62f, 0.16f);
        static readonly Color Fur = new Color(0.33f, 0.22f, 0.14f), FurDark = new Color(0.22f, 0.145f, 0.09f), FurLight = new Color(0.47f, 0.33f, 0.21f);

        /// <summary>A bear's skin with the bear's head for a hood. Under it a face you hardly see, tusks, bones on a string, and glowing eyes.</summary>
        static void BeastMaster(Parts p)
        {
            var m = new PixelMesh(81);
            m.Box(0f, 1.04f, 0f, 0.44f, 0.30f, 0.30f, FurDark); m.Box(0f, 0.80f, 0.01f, 0.42f, 0.24f, 0.30f, Leather);
            m.Box(0f, 0.50f, 0f, 0.46f, 0.38f, 0.36f, Leather);                                                                 // a long hide skirt with a hem of fur
            m.Box(0f, 0.29f, 0f, 0.52f, 0.12f, 0.42f, FurDark);
            m.Box(0f, 0.715f, 0.01f, 0.47f, 0.07f, 0.34f, DarkLeather); m.Box(0f, 0.715f, 0.18f, 0.10f, 0.09f, 0.03f, Bone);
            foreach (int s in Sides) { m.Box(s * 0.17f, 0.60f, 0.19f, 0.09f, 0.13f, 0.07f, DarkLeather); m.Flat(s * 0.10f, 0.58f, 0.195f, 0.02f, 0.20f, 0.02f, Bone); }
            // the coat: a wide collar, thick on the shoulders, open in front, ragged down the back
            m.Box(0f, 1.20f, -0.02f, 0.62f, 0.15f, 0.42f, Fur, FurLight); m.Box(0f, 1.27f, -0.05f, 0.46f, 0.10f, 0.36f, FurDark, Fur);
            foreach (int s in Sides)
            {
                m.Box(s * 0.29f, 1.16f, 0f, 0.20f, 0.17f, 0.36f, Fur, FurLight); m.Box(s * 0.205f, 0.90f, 0.13f, 0.13f, 0.50f, 0.11f, Fur, FurDark);
                m.Box(s * 0.235f, 0.60f, 0.13f, 0.12f, 0.24f, 0.10f, FurDark, Fur);
                for (int k = 0; k < 3; k++) { m.Flat(s * (0.33f + k * 0.035f), 1.265f - k * 0.02f, -0.10f + k * 0.10f, 0.035f, 0.10f, 0.035f, Bone); }   // claws on the shoulder
            }
            var rest = m.Frame;
            m.Turn(0f, 1.20f, -0.20f, 6f, 0f, 0f);
            m.Box(0f, -0.36f, -0.02f, 0.58f, 0.74f, 0.09f, Fur, FurDark);
            for (int k = 0; k < 6; k++) m.Box(-0.24f + k * 0.096f, -0.76f - k % 2 * 0.05f, -0.02f, 0.085f, 0.12f + k % 3 * 0.05f, 0.08f, k % 2 == 0 ? FurDark : Fur);
            m.Frame = rest;
            // teeth on a string
            for (int k = -3; k <= 3; k++) m.Flat(k * 0.045f, 1.085f - (9 - k * k) * 0.007f, 0.17f, 0.025f, 0.06f, 0.025f, k == 0 ? Horn : Bone);

            // The head, bent forward, in the dark of the hood: only a nose, a jaw and tusks catch the light.
            var head = Matrix4x4.TRS(new Vector3(0f, -0.045f, 0.075f), Quaternion.identity, Vector3.one);
            m.Frame = head;
            Color shade = new Color(0.16f, 0.24f, 0.10f);
            m.Box(0f, 1.40f, 0f, 0.38f, 0.34f, 0.34f, shade); m.Box(0f, 1.255f, 0.045f, 0.32f, 0.12f, 0.33f, Skin * 0.75f + Color.black * 0.25f);
            m.Box(0f, 1.36f, 0.215f, 0.08f, 0.09f, 0.11f, shade); m.Box(0f, 1.335f, 0.275f, 0.085f, 0.055f, 0.05f, DarkSkin);
            m.Flat(0f, 1.285f, 0.212f, 0.20f, 0.02f, 0.012f, Mouth); Tusk(m, -0.085f, 1.27f, 0.10f); Tusk(m, 0.085f, 1.27f, 0.10f);
            // The bear: its skull over the brow, its snout sticks out above the face with the upper teeth hanging down.
            m.Box(0f, 1.60f, -0.02f, 0.50f, 0.18f, 0.48f, Fur, FurLight); m.Box(0f, 1.42f, -0.20f, 0.50f, 0.34f, 0.14f, Fur, FurDark);
            foreach (int s in Sides) { m.Box(s * 0.235f, 1.42f, -0.02f, 0.09f, 0.34f, 0.30f, Fur, FurDark); m.Box(s * 0.225f, 1.30f, 0.12f, 0.07f, 0.16f, 0.12f, FurDark); }
            m.Box(0f, 1.61f, 0.27f, 0.26f, 0.12f, 0.24f, FurLight); m.Box(0f, 1.655f, 0.375f, 0.11f, 0.06f, 0.06f, Black); m.Box(0f, 1.555f, 0.28f, 0.24f, 0.03f, 0.22f, new Color(0.35f, 0.14f, 0.12f));
            for (int k = -2; k <= 2; k++) m.Flat(k * 0.05f, Mathf.Abs(k) == 2 ? 1.515f : 1.53f, 0.375f, 0.028f, Mathf.Abs(k) == 2 ? 0.085f : 0.05f, 0.028f, Bone);
            foreach (int s in Sides)
            {
                m.Box(s * 0.185f, 1.725f, -0.06f, 0.13f, 0.12f, 0.07f, Fur); m.Box(s * 0.185f, 1.72f, -0.022f, 0.07f, 0.07f, 0.02f, FurDark);
                m.Flat(s * 0.12f, 1.655f, 0.225f, 0.05f, 0.03f, 0.02f, Black);
            }
            m.Frame = rest;
            p.Body = m.ToMesh("Beast master");
            var eyes = new PixelMesh(83) { Frame = head };
            foreach (int s in Sides) { eyes.Flat(s * 0.10f, 1.42f, 0.178f, 0.085f, 0.032f, 0.02f, Color.white); eyes.Flat(s * 0.125f, 1.436f, 0.178f, 0.05f, 0.02f, 0.02f, Color.white); }
            p.Eyes = eyes.ToMesh("Eyes");

            var arm = new PixelMesh(85);
            arm.Box(0f, -0.12f, 0f, 0.20f, 0.28f, 0.21f, Fur, FurLight); arm.Box(0f, -0.30f, 0f, 0.215f, 0.14f, 0.225f, FurDark, Fur);
            arm.Box(0f, -0.41f, 0f, 0.13f, 0.12f, 0.14f, Leather); arm.Box(0f, -0.49f, 0.01f, 0.135f, 0.11f, 0.14f, Skin);
            p.ArmL = p.ArmR = arm.ToMesh("Arm");
            var leg = new PixelMesh(87);
            leg.Box(0f, -0.16f, 0f, 0.19f, 0.34f, 0.20f, Leather); leg.Box(0f, -0.48f, 0f, 0.23f, 0.26f, 0.24f, Fur, FurDark); leg.Box(0f, -0.645f, 0.05f, 0.22f, 0.11f, 0.33f, FurDark);
            foreach (float x in new[] { -0.07f, 0f, 0.07f }) leg.Flat(x, -0.67f, 0.225f, 0.035f, 0.05f, 0.05f, Bone);
            p.LegL = p.LegR = leg.ToMesh("Leg");

            // The staff: a crooked branch, a beast's skull on top with a stone burning between its horns, feathers.
            var staff = new PixelMesh(89);
            staff.Box(0f, -0.48f, 0f, 0.06f, 0.68f, 0.06f, Wood); staff.Box(0.014f, -0.02f, 0.006f, 0.07f, 0.30f, 0.07f, Wood); staff.Box(-0.008f, 0.32f, 0f, 0.06f, 0.42f, 0.06f, Wood);
            staff.Box(0f, 0.02f, 0f, 0.09f, 0.10f, 0.09f, FurDark); staff.Box(0f, 0.38f, 0f, 0.09f, 0.05f, 0.09f, Leather);
            staff.Box(0f, 0.52f, 0.02f, 0.14f, 0.12f, 0.14f, Bone); staff.Box(0f, 0.475f, 0.11f, 0.09f, 0.07f, 0.12f, Bone);
            foreach (int s in Sides)
            {
                staff.Flat(s * 0.04f, 0.53f, 0.092f, 0.04f, 0.035f, 0.01f, Black);
                staff.Box(s * 0.10f, 0.58f, 0f, 0.08f, 0.045f, 0.045f, HornDark); staff.Box(s * 0.145f, 0.65f, 0f, 0.045f, 0.12f, 0.045f, Horn); staff.Box(s * 0.115f, 0.74f, 0f, 0.035f, 0.09f, 0.035f, Bone);
                staff.Box(s * 0.05f, 0.27f, 0.03f, 0.03f, 0.16f, 0.012f, s < 0 ? Red : White);
            }
            p.Held = staff.ToMesh("Staff");
            var gem = new PixelMesh(91);
            gem.Flat(0f, 0.03f, 0f, 0.08f, 0.13f, 0.08f, Color.white); gem.Flat(0f, 0.03f, 0f, 0.11f, 0.07f, 0.11f, new Color(1f, 0.85f, 0.7f));
            p.Glow = gem.ToMesh("Crystal");
        }

        /// <summary>Where the wizard's crystal sits on its staff.</summary>
        public static readonly Vector3 CrystalAt = new Vector3(0f, 0.645f, 0f);
    }

    /// <summary>
    /// Boxes whose faces are made of small squares that differ a little in tone, so plain colours look like painted pixel art.
    /// Same shading as BoxMesh. Frame moves and turns what is added after it.
    /// </summary>
    public sealed class PixelMesh
    {
        // Same faces and clockwise corners as BoxMesh: 0 top, 1 bottom, 2 +x, 3 -x, 4 +z, 5 -z.
        static readonly Vector3[,] Corners =
        {
            { new Vector3(0, 1, 0), new Vector3(0, 1, 1), new Vector3(1, 1, 1), new Vector3(1, 1, 0) },
            { new Vector3(0, 0, 0), new Vector3(1, 0, 0), new Vector3(1, 0, 1), new Vector3(0, 0, 1) },
            { new Vector3(1, 0, 0), new Vector3(1, 1, 0), new Vector3(1, 1, 1), new Vector3(1, 0, 1) },
            { new Vector3(0, 0, 1), new Vector3(0, 1, 1), new Vector3(0, 1, 0), new Vector3(0, 0, 0) },
            { new Vector3(1, 0, 1), new Vector3(1, 1, 1), new Vector3(0, 1, 1), new Vector3(0, 0, 1) },
            { new Vector3(0, 0, 0), new Vector3(0, 1, 0), new Vector3(1, 1, 0), new Vector3(1, 0, 0) },
        };
        static readonly float[] Shade = { 1f, 0.55f, 0.82f, 0.82f, 0.72f, 0.68f };
        const float Pixel = 0.058f, Link = 0.042f;

        readonly List<Vector3> verts = new List<Vector3>();
        readonly List<Color32> colors = new List<Color32>();
        readonly List<Vector2> uvs = new List<Vector2>();
        readonly List<int> tris = new List<int>();
        readonly System.Random dice;
        public Matrix4x4 Frame = Matrix4x4.identity;

        public PixelMesh(int seed) { dice = new System.Random(seed); }

        /// <summary>What follows is placed round this point and turned (on top of the present frame).</summary>
        public void Turn(float x, float y, float z, float rx, float ry, float rz) =>
            Frame = Frame * Matrix4x4.TRS(new Vector3(x, y, z), Quaternion.Euler(rx, ry, rz), Vector3.one);

        /// <summary>A box round this middle. weave: every other square gets this colour instead (chain).</summary>
        public void Box(float x, float y, float z, float sx, float sy, float sz, Color c, Color? weave = null) => Add(x, y, z, sx, sy, sz, c, weave, true);
        /// <summary>A box in one plain colour: eyes, teeth and other small things.</summary>
        public void Flat(float x, float y, float z, float sx, float sy, float sz, Color c) => Add(x, y, z, sx, sy, sz, c, null, false);

        void Add(float x, float y, float z, float sx, float sy, float sz, Color color, Color? weave, bool grain)
        {
            Vector3 size = new Vector3(sx, sy, sz), min = new Vector3(x, y, z) - size * 0.5f;
            float cell = weave.HasValue ? Link : Pixel;
            for (int f = 0; f < 6; f++)
            {
                Vector3 o = min + Vector3.Scale(Corners[f, 0], size);
                Vector3 up = Vector3.Scale(Corners[f, 1] - Corners[f, 0], size), side = Vector3.Scale(Corners[f, 3] - Corners[f, 0], size);
                int nu = grain ? Mathf.Max(1, Mathf.RoundToInt(side.magnitude / cell)) : 1, nv = grain ? Mathf.Max(1, Mathf.RoundToInt(up.magnitude / cell)) : 1;
                for (int i = 0; i < nu; i++)
                    for (int j = 0; j < nv; j++)
                    {
                        var c = weave.HasValue && ((i + j) & 1) == 1 ? weave.Value : color;
                        // Four tones, the plain one most often.
                        int tone = grain ? dice.Next(8) : 7;
                        float k = Shade[f] * (tone == 0 ? 0.80f : tone <= 2 ? 0.90f : tone == 3 ? 1.10f : 1f);
                        var c32 = (Color32)new Color(Mathf.Clamp01(c.r * k), Mathf.Clamp01(c.g * k), Mathf.Clamp01(c.b * k), 1f);
                        int start = verts.Count;
                        float u0 = i / (float)nu, u1 = (i + 1) / (float)nu, v0 = j / (float)nv, v1 = (j + 1) / (float)nv;
                        Put(o + side * u0 + up * v0, c32); Put(o + side * u0 + up * v1, c32);
                        Put(o + side * u1 + up * v1, c32); Put(o + side * u1 + up * v0, c32);
                        tris.Add(start); tris.Add(start + 1); tris.Add(start + 2);
                        tris.Add(start); tris.Add(start + 2); tris.Add(start + 3);
                    }
            }
        }

        void Put(Vector3 p, Color32 c) { verts.Add(Frame.MultiplyPoint3x4(p)); colors.Add(c); uvs.Add(new Vector2(0.5f, 0.5f)); }

        public Mesh ToMesh(string name)
        {
            var m = new Mesh { name = name };
            m.SetVertices(verts);
            m.SetUVs(0, uvs);
            m.SetColors(colors);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
