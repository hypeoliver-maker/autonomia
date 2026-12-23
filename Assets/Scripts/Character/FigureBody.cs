using UnityEngine;
using static Autonomia.FigurePaint;

namespace Autonomia
{
    /// <summary>
    /// The body of a figure and what each class wears on it. Measured in texels (64 to a metre). A whole figure is 118 tall:
    /// legs to 52, body to 92, head to 118. Every part is built around its own joint, see Joints.
    /// </summary>
    static class FigureBody
    {
        /// <summary>How wide and deep the parts are (half widths).</summary>
        public struct Build
        {
            public float Chest, Waist, Hip, Deep, Arm, Leg;
            public static Build Of(bool female) => female
                ? new Build { Chest = 12.6f, Waist = 10.2f, Hip = 13f, Deep = 7f, Arm = 4.6f, Leg = 6f }
                : new Build { Chest = 15f, Waist = 13f, Hip = 13.6f, Deep = 7.8f, Arm = 5.4f, Leg = 6.4f };
        }

        // Joints, from the ground up.
        public const float HipY = 52f, KneeY = 28f, WaistY = 54f, NeckY = 91f, ShoulderY = 86f, ElbowDown = 19f;
        public static float ShoulderX(Build b) => b.Chest + b.Arm + 0.2f;
        public static float LegX(Build b) => b.Leg + 0.3f;

        /// <summary>The parts of a body that are built separately. Arm and shin [0] is the left one (-x), [1] the right one.</summary>
        public sealed class Parts
        {
            public FigureMesh Torso, Hips;
            public readonly FigureMesh[] Arm = new FigureMesh[2], Fore = new FigureMesh[2], Thigh = new FigureMesh[2], Shin = new FigureMesh[2];
            public FigureMesh Hair;       // things worn on the head go with the hair
        }

        static readonly int[] Sides = { -1, 1 };
        static int I(int side) => side < 0 ? 0 : 1;

        // ---- shared pieces ------------------------------------------------------------------------------------------

        /// <summary>Hips, waist, chest, shoulders and neck, covered by one paint. Drawn from the waist joint.</summary>
        static void Trunk(Parts p, Build b, Paint top, Paint pants, Color skin, bool female)
        {
            float d = b.Deep;
            p.Hips.Box(-b.Hip, -4f, -d, b.Hip, 5f, d, pants);                                                   // from the hip joint
            var t = p.Torso;
            t.Box(-b.Waist, 0f, -d + 0.4f, b.Waist, 17f, d - 0.4f, top);
            t.Box(-b.Chest, 16f, -d, b.Chest, 34.5f, d, top);
            t.Box(-b.Chest + 5f, 34.5f, -d + 1.4f, b.Chest - 5f, 37f, d - 2f, top);                             // up to the neck
            if (female) t.Box(-b.Chest + 1.4f, 20f, d, b.Chest - 1.4f, 29.5f, d + 1.9f, top, 1 << 5);
            t.Box(-5.4f, 33f, -5.4f, 5.4f, 40f, 4.6f, x => Lit(Skin(skin, x), x.Across ? 0.80f + 0.012f * x.V : 0.8f));   // neck
        }

        static void Arms(Parts p, Build b, Paint upper, Paint lower, Paint hand)
        {
            foreach (int s in Sides)
            {
                float w = b.Arm;
                p.Arm[I(s)].Box(-w, -ElbowDown - 0.5f, -w - 0.3f, w, 5f, w + 0.3f, upper);
                var f = p.Fore[I(s)];
                float n = w - 0.5f;
                f.Box(-n, -17.5f, -n - 0.2f, n, 1.5f, n + 0.2f, lower);
                f.Box(-n + 0.5f, -24.5f, -n + 0.1f, n - 0.5f, -17f, n + 0.4f, hand);
                f.Box(-1.6f, -22f, n + 0.3f, 1.4f, -17.2f, n + 2f, hand);                                       // thumb, in front
            }
        }

        static Paint HandOf(Color skin) => t =>
        {
            Color c = Skin(skin, t);
            // Fingers: thin dark lines on the lower half.
            if (t.Across && t.V < 4 && t.W > 5 && t.U % 3 == 2 && t.U < t.W - 1) return Lit(c, 0.90f);
            return Lit(c, t.Side == 1 ? 0.8f : 1f);
        };

        static void Legs(Parts p, Build b, Paint thigh, Paint shin)
        {
            foreach (int s in Sides)
            {
                float w = b.Leg, n = w - 0.4f;
                p.Thigh[I(s)].Box(-w, -24.6f, -w - 0.5f, w, 1f, w + 0.5f, thigh);
                p.Shin[I(s)].Box(-n, -28f, -n - 0.4f, n, 1.4f, n + 0.4f, shin);
            }
        }

        /// <summary>Boots up to 'high' texels above the ground, with a sole and a toe cap.</summary>
        static void Boots(Parts p, Build b, float high, Color leather, Color sole, Color toe, bool cuff)
        {
            foreach (int s in Sides)
            {
                var m = p.Shin[I(s)];
                float w = b.Leg + 0.5f, g = -28f;
                m.Box(-w, g + 1.5f, -w - 0.4f, w, g + high, w + 0.4f, t =>
                {
                    Color c = Leather(leather, t);
                    if (t.Front && Mathf.Abs(t.Mid) < 2.6f && t.V > 5 && t.V < t.H - 2) return t.V % 3 == 0 ? Rgb(0xb9a27c) : Lit(c, 0.66f);   // laces
                    return t.Across && t.V < 1 ? Lit(c, 0.7f) : c;
                });
                m.Box(-w - 0.2f, g + 1.5f, w + 0.4f, w + 0.2f, g + 7f, w + 5.6f, t =>
                {
                    Color c = Leather(toe, t);
                    return t.Side == 0 && t.V < 1 ? Lit(c, 0.75f) : c;
                });
                m.Box(-w - 0.5f, g, -w - 0.8f, w + 0.5f, g + 1.8f, w + 6f, t => Lit(sole, t.Across && t.U % 3 == 0 ? 0.72f : 1f));
                if (cuff) m.Box(-w - 0.7f, g + high - 3f, -w - 1f, w + 0.7f, g + high + 0.4f, w + 1f, OfLeather(Lit(leather, 1.16f)));
            }
        }

        static void Belt(Parts p, Build b, Color leather, Color buckle, float y = 0f, float tall = 4.2f)
        {
            float w = b.Hip + 0.9f, d = b.Deep + 0.9f;
            p.Torso.Box(-w, y - 1.6f, -d, w, y - 1.6f + tall, d, t =>
            {
                Color c = Leather(leather, t);
                if (t.Across && (t.V == 0 || t.V == t.H - 1)) return t.U % 2 == 0 ? Lit(leather, 1.35f) : Lit(c, 0.78f);   // stitching
                return c;
            });
            if (buckle.a > 0f)
                p.Torso.Box(-3.2f, y - 2.2f, d, 3.2f, y - 1f + tall, d + 1f, t => t.Edge || t.W < 4 ? Metal(buckle, t) : t.U == t.W / 2 ? Metal(Lit(buckle, 0.9f), t) : Lit(leather, 0.55f), 1 << 5);
        }

        /// <summary>A bag on the belt: x to the side, facing forward (or out, if it hangs at the hip).</summary>
        static void Pouch(FigureMesh m, float x, float y, float z, float w, float h, float d, Color leather, Color clasp)
        {
            m.Box(x - w, y - h, z, x + w, y, z + d, OfLeather(leather));
            m.Box(x - w - 0.4f, y - h * 0.45f, z - 0.2f, x + w + 0.4f, y + 0.6f, z + d + 0.6f, OfLeather(Lit(leather, 1.14f)));
            m.Box(x - 0.9f, y - h * 0.62f, z + d + 0.5f, x + 0.9f, y - h * 0.36f, z + d + 1.2f, OfMetal(clasp));
        }

        // ---- the four outfits ---------------------------------------------------------------------------------------

        public static void Dress(Parts p, Appearance a, PlayerClass cls)
        {
            var b = Build.Of(a.Female);
            switch (cls)
            {
                case PlayerClass.Engineer: Engineer(p, a, b); break;
                case PlayerClass.Miner: Miner(p, a, b); break;
                case PlayerClass.Brawler: Brawler(p, a, b); break;
                default: Survivor(p, a, b); break;
            }
        }

        /// <summary>A linen shirt with the sleeves rolled up, an open brown vest, a teal scarf, a rope for a belt and patched trousers.</summary>
        static void Survivor(Parts p, Appearance a, Build b)
        {
            Color skin = a.SkinColour, linen = Rgb(0xd3c4a0), vest = Rgb(0x6b4a2e), trousers = Rgb(0x5a5140), scarf = Rgb(0x2f8f8c), rope = Rgb(0xb99a62), patch = Rgb(0x8a6b45);
            Paint shirt = t =>
            {
                Color c = Cloth(linen, t);
                float y = t.P.y;
                if (t.Front && Mathf.Abs(t.P.x) < 0.6f && y < 30f) return Lit(c, 0.84f);
                return c;
            };
            Paint pants = t =>
            {
                Color c = Cloth(trousers, t);
                if ((t.Side == 2 || t.Side == 3) && t.U == t.W / 2) c = Lit(c, 0.84f);   // the seam
                return c;
            };
            Trunk(p, b, shirt, pants, skin, a.Female);
            var m = p.Torso;
            float d = b.Deep, out_ = a.Female ? 2.6f : 0f;
            // The vest: two fronts and a back.
            Paint cloth = t =>
            {
                Color c = Cloth(vest, t, 0.8f);
                if (t.Across && (t.U == 1 || t.U == t.W - 2 || t.V == 1)) return (t.U + t.V) % 2 == 0 ? Lit(vest, 1.42f) : c;
                return t.V == t.H - 1 ? Lit(c, 1.12f) : c;
            };
            foreach (int s in Sides)
            {
                m.Box(s * 5.5f, 1.8f, d - 1f, s * (b.Waist + 0.9f), 17f, d + 0.8f, cloth);
                m.Box(s * (a.Female ? 6f : 6.5f), 16.4f, d - 1f, s * (b.Chest + 0.8f), 35f, d + 0.9f + out_, cloth);
                m.Box(s * b.Waist, 1.8f, -d, s * (b.Waist + 0.9f), 17f, d, cloth);
                m.Box(s * (b.Chest - 0.2f), 16.4f, -d - 0.8f, s * (b.Chest + 0.8f), 25f, d + 0.4f, cloth);
                m.Box(s * (b.Chest - 6f), 34.5f, -d - 0.8f, s * (b.Chest + 0.8f), 35.6f, d + 0.8f, cloth);
            }
            m.Box(-b.Waist - 0.6f, 1.8f, -d - 0.6f, b.Waist + 0.6f, 17f, -d + 0.6f, cloth);
            m.Box(-b.Chest - 0.6f, 16.4f, -d - 0.9f, b.Chest + 0.6f, 35.4f, -d + 0.4f, cloth);
            foreach (float y in new[] { 7f, 13f }) m.Box(-6.8f, y, d + 0.7f, -5.4f, y + 1.6f, d + 1.5f, OfMetal(Rgb(0xb08a4a)));   // two buttons
            // The scarf, with one end hanging in front.
            Paint wool = t => Lit(Cloth(scarf, t, 1.3f), (Mathf.FloorToInt(t.P.y) & 1) == 0 ? 1.05f : 0.93f);
            m.Box(-9f, 34f, -8.2f, 9f, 39.4f, 8.2f, wool);
            m.Box(-8f, 33f, 5f, 8f, 36.6f, 9.6f + out_ * 0.4f, wool);
            m.Turn(4.6f, 34.5f, d + 1.4f + out_, 0f, 0f, 6f);
            m.Box(-2.8f, -13f, -0.8f, 2.8f, 0f, 0.9f, t => t.Across && t.V < 2 ? (t.U % 2 == 0 ? Hole : wool(t)) : t.V == 3 || t.V == 4 ? Lit(wool(t), 1.35f) : wool(t));
            m.Frame = Matrix4x4.identity;

            // Rope belt with a knot, and a pouch.
            m.Box(-b.Hip - 0.8f, -1f, -d - 0.8f, b.Hip + 0.8f, 1.9f, d + 0.8f, t => Lit(Cloth(rope, t, 0.3f), (t.U + t.V) % 3 == 0 ? 0.74f : 1.05f));
            m.Box(-4.6f, -2f, d + 0.4f, -1.4f, 2.4f, d + 2.4f, t => Lit(rope, (t.U + t.V) % 2 == 0 ? 0.82f : 1.06f));
            m.Box(-3.8f, -8f, d + 0.8f, -2.4f, -1.4f, d + 1.9f, t => Lit(rope, t.V % 2 == 0 ? 0.80f : 1f));
            Pouch(m, b.Hip - 4.5f, 0.4f, d + 0.6f, 3.6f, 7.4f, 3f, Rgb(0x77502f), Rgb(0xc9b48a));

            Paint sleeve = t => t.Side == 1 ? Lit(linen, 0.7f) : Cloth(linen, t, 1.2f);
            Arms(p, b, sleeve, t => Skin(skin, t), HandOf(skin));
            foreach (int s in Sides)
            {
                float w = b.Arm + 0.6f;
                p.Arm[I(s)].Box(-w, -ElbowDown + 0.6f, -w - 0.4f, w, -ElbowDown + 5f, w + 0.4f, t => Lit(Cloth(linen, t, 0.6f), t.V % 2 == 0 ? 0.92f : 1.08f));   // rolled up
            }
            p.Fore[1].Box(-b.Arm, -16.6f, -b.Arm - 0.2f, b.Arm, -13.4f, b.Arm + 0.2f, OfLeather(Rgb(0x57391f)));   // a leather band round the right wrist

            Legs(p, b, pants, pants);
            p.Thigh[1].Box(-4.6f, -23f, b.Leg + 0.3f, 4f, -13f, b.Leg + 1f, t =>
                t.Edge ? ((t.U + t.V) % 2 == 0 ? Rgb(0xd9c79a) : Lit(patch, 0.8f)) : Cloth(patch, t), 1 << 5);
            Boots(p, b, 13f, Rgb(0x63432a), Rgb(0x2c211a), Rgb(0x6d4b30), true);
        }

        /// <summary>A blue work shirt, a leather apron with tools in its pocket, brass goggles pushed up on the forehead, gloves.</summary>
        static void Engineer(Parts p, Appearance a, Build b)
        {
            Color skin = a.SkinColour, blue = Rgb(0x48627e), apron = Rgb(0x8a5a34), brass = Rgb(0xd1a03f), trousers = Rgb(0x3f434d), glove = Rgb(0xb07a43), steel = Rgb(0xa9b0b8);
            Paint shirt = t =>
            {
                Color c = Cloth(blue, t);
                if (t.Back && Mathf.Abs(t.Mid) < 0.6f) return Lit(c, 0.88f);
                return c;
            };
            Paint pants = OfCloth(trousers);
            Trunk(p, b, shirt, pants, skin, a.Female);
            var m = p.Torso;
            float d = b.Deep, bust = a.Female ? 1.9f : 0f;
            m.Box(-8.4f, 34f, -7f, 8.4f, 37.6f, 6.6f, t => Lit(Cloth(blue, t, 0.4f), 1.12f));                      // collar
            foreach (int s in Sides) m.Box(s * 0.8f, 32.4f, d - 1.6f + bust * 0.5f, s * 7.4f, 36.6f, d + 1f + bust * 0.6f, t => Lit(Cloth(blue, t, 0.4f), 1.16f));
            // The apron: bib, straps over the shoulders and crossed behind, a skirt on each thigh.
            Paint hide = t =>
            {
                Color c = Leather(apron, t);
                if (t.Across && t.W > 6 && (t.U == 1 || t.U == t.W - 2 || t.V == t.H - 2)) return t.U % 2 + t.V % 2 == 1 ? Lit(apron, 1.5f) : Lit(c, 0.92f);
                return c;
            };
            m.Box(-9.4f, 14f, d - 0.6f, 9.4f, 30f, d + 1f + bust, hide);
            m.Box(-b.Waist - 0.4f, -1f, d - 0.6f, b.Waist + 0.4f, 15f, d + 1f, hide);
            foreach (int s in Sides)
            {
                m.Box(s * 6f, 29f, d - 0.4f, s * 9f, 35.4f, d + 0.8f + bust * 0.4f, OfLeather(Lit(apron, 0.82f)));
                m.Box(s * 6f, 34.6f, -d - 0.7f, s * 9f, 36f, d + 0.7f, OfLeather(Lit(apron, 0.82f)));
                m.Turn(s * 7.5f, 35f, -d - 0.5f, 0f, 0f, s * -24f);
                m.Box(-1.5f, -36f, -0.6f, 1.5f, 1f, 0.5f, OfLeather(Lit(apron, 0.82f)));
                m.Frame = Matrix4x4.identity;
                m.Box(s * 6.4f, 27f, d + 0.8f + bust, s * 8.6f, 29.2f, d + 1.7f + bust, OfMetal(brass));
            }
            // A pocket on the bib with a pencil and a folding rule, and a small gear badge.
            m.Box(-7f, 16f, d + 0.8f + bust, 1f, 23f, d + 1.8f + bust, t => t.V == t.H - 1 ? Lit(apron, 1.28f) : Leather(Lit(apron, 0.86f), t));
            m.Box(-5.6f, 21f, d + 1.1f + bust, -4.4f, 26.6f, d + 2f + bust, t => t.V >= t.H - 1 ? Rgb(0xe9c9a0) : Rgb(0xd9a727));
            m.Box(-3f, 21f, d + 1.1f + bust, -0.8f, 25f, d + 2f + bust, t => t.V % 2 == 0 ? Rgb(0xe6d3a0) : Rgb(0x9c7a40));
            m.Box(2.6f, 18f, d + 0.8f + bust, 8f, 23.4f, d + 1.5f + bust, t =>
            {
                float r = new Vector2(t.Mid, t.V + 0.5f - t.H * 0.5f).magnitude;
                bool tooth = (t.U == t.W / 2 || t.V == t.H / 2);
                return !t.Front ? Lit(brass, 0.7f) : r < 0.9f ? Lit(apron, 0.5f) : r < 2.2f || tooth ? Metal(brass, t) : Leather(apron, t);
            });
            Belt(p, b, Rgb(0x4a3220), brass);
            float side = b.Hip + 0.6f;
            Pouch(m, b.Hip - 3.4f, 0.8f, d + 1f, 3.2f, 8f, 3.2f, Rgb(0x6f4a2c), brass);
            Pouch(m, -b.Hip + 3f, 0.8f, d + 1f, 2.8f, 7f, 2.8f, Rgb(0x6f4a2c), brass);
            // A spanner in a loop at the right hip, a hammer's handle at the left.
            m.Box(side, -11f, -1.4f, side + 1.6f, 0f, 1.4f, OfMetal(steel));
            m.Box(side - 0.2f, -14.5f, -2.8f, side + 1.8f, -10.6f, 2.8f, t => t.Side == 2 && Mathf.Abs(t.Mid) < 1.2f && t.V < 2 ? Hole : Metal(steel, t));
            m.Box(side - 0.3f, -3.4f, -2.2f, side + 2.2f, -1f, 2.2f, OfLeather(Rgb(0x4a3220)));
            m.Box(-side - 1.8f, -13f, -1f, -side, 0f, 1f, OfLeather(Rgb(0x8d6237)));
            m.Box(-side - 2.6f, -1.6f, -3.4f, -side + 0.4f, 2f, 3.4f, OfMetal(Lit(steel, 0.8f)));

            Paint sleeve = OfCloth(blue, 1.2f);
            Arms(p, b, sleeve, sleeve, t => Lit(Leather(glove, t), t.Across && t.V < 4 && t.U % 3 == 2 && t.U < t.W - 1 ? 0.88f : 1f));
            foreach (int s in Sides)
            {
                float w = b.Arm + 0.5f;
                p.Fore[I(s)].Box(-w, -17.6f, -w - 0.2f, w, -12.4f, w + 0.2f, t => t.V == t.H - 1 ? Lit(glove, 1.2f) : t.V == t.H - 3 ? Lit(glove, 0.7f) : Leather(glove, t));   // glove cuffs
                p.Arm[I(s)].Box(-w, -13f, -w - 0.4f, w, -10.6f, w + 0.4f, OfLeather(Rgb(0x4a3220)));                                                                              // a band round the arm
            }
            Legs(p, b, pants, pants);
            foreach (int s in Sides)
            {
                float w = b.Leg + 0.3f;
                p.Thigh[I(s)].Box(-w, -16f, w - 0.3f, w, 1.6f, w + 1.5f, hide);                                       // the apron's skirt, split so the legs can move
            }
            Boots(p, b, 14f, Rgb(0x4b3728), Rgb(0x211a16), Rgb(0x55402f), true);

            // Goggles: a strap round the hair and two brass-rimmed glasses above the brow.
            var h = p.Hair;
            h.Box(-15f, 20.4f, -14.2f, 15f, 23.2f, 14.9f, t => Leather(Rgb(0x4a3220), t), 3);
            foreach (int s in Sides)
            {
                h.Box(s * 1.2f, 18.6f, 14.2f, s * 9.2f, 25.6f, 16.8f, t =>
                {
                    if (!t.Front) return Metal(Lit(brass, 0.85f), t);
                    bool corner = (t.U == 0 || t.U == t.W - 1) && (t.V == 0 || t.V == t.H - 1);
                    if (corner) return Lit(brass, 0.55f);
                    if (t.Edge) return Metal(brass, t);
                    float k = 0.62f + 0.09f * t.V + (t.U + t.V >= 7 && t.U + t.V <= 8 ? 0.55f : 0f);
                    return Lit(Rgb(0x3fb7c4), k);
                });
            }
            h.Box(-1.4f, 21f, 14.6f, 1.4f, 23f, 16f, OfMetal(brass));
        }

        /// <summary>A checked flannel shirt under heavy bib overalls, an ochre neckerchief, knee pads, steel toe caps and coal dust.</summary>
        static void Miner(Parts p, Appearance a, Build b)
        {
            Color skin = a.SkinColour, red = Rgb(0x8e3b2c), denim = Rgb(0x3d4652), cloth = Rgb(0xd39a35), pad = Rgb(0x6a4a30), steel = Rgb(0x9aa0a6), brass = Rgb(0xc08f3c);
            Color Check(Texel t)
            {
                int gx = Mathf.FloorToInt(t.P.x + t.P.z + 200f) % 7, gy = Mathf.FloorToInt(t.P.y + 200f) % 7;
                float k = (gx < 3 ? 0.70f : 1f) * (gy < 3 ? 0.70f : 1f);
                if (gx == 5 || gy == 5) k *= 1.22f;
                return Lit(Cloth(red, t, 1f), k);
            }
            Color Dust(Color c, Texel t, float how) => Mix(c, Rgb(0x1d1b1a), Mathf.Clamp01(Noise(t.P.x * 0.19f + 3f, t.P.y * 0.19f, t.P.z * 0.19f) - 0.52f) * 2.2f * how);
            Paint work = t =>
            {
                Color c = Dust(Cloth(denim, t), t, 0.5f);
                if ((t.Side == 2 || t.Side == 3) && Mathf.Abs(t.U - t.W / 2) == 1) return t.V % 2 == 0 ? Rgb(0xc99a4e) : c;   // the double seam
                return c;
            };
            Trunk(p, b, t => t.P.y < 12f ? work(t) : Check(t), work, skin, a.Female);
            var m = p.Torso;
            float d = b.Deep, bust = a.Female ? 1.9f : 0f;
            // The bib and its straps.
            Paint bib = t =>
            {
                Color c = Dust(Cloth(denim, t, 0.7f), t, 0.6f);
                return t.Across && t.W > 5 && (t.U == 1 || t.U == t.W - 2 || t.V == t.H - 2) && (t.U + t.V) % 2 == 0 ? Rgb(0xc99a4e) : c;
            };
            m.Box(-b.Waist - 0.7f, -1f, -d - 0.5f, b.Waist + 0.7f, 13f, d + 0.6f, bib);
            m.Box(-8.6f, 12f, d - 0.6f, 8.6f, 27f, d + 0.9f + bust, bib);
            m.Box(-7.6f, 12f, -d - 0.8f, 7.6f, 20f, -d + 0.6f, bib);
            m.Box(-4.6f, 16f, d + 0.8f + bust, 4.6f, 23f, d + 1.7f + bust, t => t.V == t.H - 1 ? Lit(denim, 1.4f) : t.U == t.W / 2 ? Lit(denim, 0.7f) : Dust(Cloth(Lit(denim, 1.12f), t), t, 0.7f));
            foreach (int s in Sides)
            {
                m.Box(s * 5.4f, 26f, d - 0.6f, s * 8.6f, 35.2f, d + 0.8f + bust * 0.5f, OfCloth(Lit(denim, 1.15f), 0.4f));
                m.Box(s * 5.4f, 34.6f, -d - 0.7f, s * 8.6f, 35.8f, d + 0.7f, OfCloth(Lit(denim, 1.15f), 0.4f));
                m.Turn(s * 7f, 35f, -d - 0.5f, 0f, 0f, s * -10f);
                m.Box(-1.6f, -17f, -0.5f, 1.6f, 0.6f, 0.6f, OfCloth(Lit(denim, 1.15f), 0.4f));
                m.Frame = Matrix4x4.identity;
                m.Box(s * 5.6f, 24f, d + 0.8f + bust, s * 8.4f, 27f, d + 1.7f + bust, OfMetal(brass));
            }
            // The neckerchief, knotted in front.
            m.Box(-8.4f, 34.6f, -7.4f, 8.4f, 38.6f, 7.2f, t => Lit(Cloth(cloth, t, 1.2f), (t.U + t.V) % 5 == 0 ? 1.30f : 1f));
            m.Box(-6.4f, 31.4f, d - 1f + bust * 0.3f, 6.4f, 35.4f, d + 1.5f + bust, t => t.Across && Mathf.Abs(t.Mid) > t.V * 1.7f + 1.4f ? Hole : Lit(Cloth(cloth, t), (t.U + t.V) % 5 == 0 ? 1.30f : 1f));
            m.Box(-2f, 34f, d + 0.6f + bust * 0.6f, 2f, 37f, d + 2.6f + bust * 0.6f, t => Lit(Cloth(cloth, t), 0.86f));
            // A belt low on the hips, a coil of rope at the side and a bag for finds.
            Belt(p, b, Rgb(0x3f2b1c), steel);
            float side = b.Hip + 0.8f;
            Paint coil = t => Lit(Rgb(0xb99a62), (t.U + t.V * 2) % 3 == 0 ? 0.70f : 1.04f);
            m.Box(side, -11f, -5f, side + 2.6f, 1f, 5f, t => (t.Side == 2 || t.Side == 3) && Mathf.Abs(t.Mid) < 2.4f && t.V > 2 && t.V < t.H - 3 ? Hole : coil(t));
            Pouch(m, -b.Hip + 3.6f, 0.4f, d + 0.9f, 3.8f, 8.6f, 3.4f, Rgb(0x6a4a30), brass);

            Paint sleeve = t => Dust(Check(t), t, 0.3f);
            Arms(p, b, sleeve, sleeve, t => t.V > t.H - 5 || !t.Across ? Dust(Leather(Rgb(0x5c4330), t), t, 0.8f) : Dust(HandOf(skin)(t), t, 0.9f));   // fingerless gloves
            foreach (int s in Sides)
            {
                float w = b.Arm + 0.3f;
                p.Fore[I(s)].Box(-w, -17.8f, -w, w, -14.6f, w, OfLeather(Rgb(0x5c4330)));
            }
            Legs(p, b, work, work);
            foreach (int s in Sides)
            {
                float w = b.Leg;
                p.Shin[I(s)].Box(-w - 0.2f, -5f, w - 0.4f, w + 0.2f, 4f, w + 2f, t => t.Front && (t.V == 2 || t.V == t.H - 3) ? Lit(pad, 0.62f) : Leather(pad, t));     // knee pads
                p.Shin[I(s)].Box(-w - 0.5f, -2f, -w - 0.7f, w + 0.5f, 0f, w + 0.4f, OfLeather(Lit(pad, 0.7f)));
            }
            Boots(p, b, 12f, Rgb(0x3f3128), Rgb(0x1b1714), steel, true);
            // A smudge of coal across the cheek and the brow.
            p.Hair.Box(4.6f, 6.6f, 13f, 10.4f, 10.4f, 13.12f, t => Hash(t.U, t.V, 77) > 0.42f && t.Front ? Mix(skin, Rgb(0x241f1d), 0.55f) : Hole, ~(1 << 4) & 63);
        }

        /// <summary>A sleeveless leather jerkin with a fur collar, bandaged forearms, an iron shoulder plate and a wide fighter's belt.</summary>
        static void Brawler(Parts p, Appearance a, Build b)
        {
            Color skin = a.SkinColour, hide = Rgb(0x6d3324), dark = Rgb(0x3a2a22), fur = Rgb(0x9a7d5a), iron = Rgb(0x8d939b), wrap = Rgb(0xd8ccb2), trousers = Rgb(0x35312f), red = Rgb(0xa8322a);
            Paint jerkin = t =>
            {
                Color c = Leather(hide, t);
                float y = t.P.y;
                if (t.Front && Mathf.Abs(t.P.x) < 1.4f && y < 31f) return Mathf.FloorToInt(y) % 4 == 0 ? wrap : Lit(dark, 0.7f);            // laced up the front
                if (t.Front && Mathf.Abs(Mathf.Abs(t.P.x) - 2.6f) < 0.7f && y < 31f) return Mathf.FloorToInt(y) % 4 == 0 ? wrap : Lit(c, 0.8f);
                if (t.Across && (Mathf.FloorToInt(t.P.x + 100f) % 9 == 0 && Mathf.Abs(t.P.x) > 4f)) return Lit(c, 0.78f);                     // panels
                return c;
            };
            Paint pants = OfCloth(trousers);
            Trunk(p, b, jerkin, pants, skin, a.Female);
            var m = p.Torso;
            float d = b.Deep, bust = a.Female ? 1.9f : 0f;
            // Fur round the neck.
            m.Box(-10.5f, 33.4f, -d - 1.2f, 10.5f, 37.6f, d + 0.2f, OfFur(fur));
            foreach (int s in Sides)
            {
                m.Turn(s * 6.6f, 32.4f, d + 0.4f + bust * 0.5f, 0f, 0f, s * 32f);
                m.Box(-2.4f, -5.4f, -1f, 2.4f, 5f, 1.6f, OfFur(fur));
                m.Frame = Matrix4x4.identity;
                m.Box(s * (b.Chest - 0.6f), 28f, -d + 0.8f, s * (b.Chest + 0.9f), 35.4f, d - 0.8f, OfLeather(Lit(hide, 0.8f)));                  // the arm holes' edge
            }
            // The strap of the shoulder plate, from the left shoulder to the right hip.
            foreach (int z in Sides)
            {
                m.Turn(0f, 17.5f, z * (d + 0.6f + (z > 0 ? bust * 0.7f : 0f)), 0f, 0f, 38f);
                m.Box(-2f, -20f, -0.7f, 2f, 20f, 0.7f, t => t.Across && t.V % 6 == 3 && Mathf.Abs(t.Mid) < 1f ? Metal(iron, t) : Leather(dark, t));
                m.Frame = Matrix4x4.identity;
            }
            // Belt: wide, with an iron plate in front, and two flaps of hide.
            Belt(p, b, dark, new Color(0f, 0f, 0f, 0f), 0f, 7f);
            m.Box(-5f, -2.4f, d + 0.8f, 5f, 6f, d + 2f, t =>
            {
                bool rivet = (t.U == 1 || t.U == t.W - 2) && (t.V == 1 || t.V == t.H - 2);
                float r = new Vector2(t.Mid, t.V + 0.5f - t.H * 0.5f).magnitude;
                return rivet ? Lit(iron, 1.35f) : t.Front && r < 2.6f && r > 1.4f ? Lit(iron, 0.62f) : Metal(iron, t);
            });
            p.Hips.Box(-5.4f, -13f, d + 0.3f, 5.4f, 3f, d + 1.4f, t => t.Across && t.V < Hash(t.U / 2, 4, 4) * 3f ? Hole : t.V < 4 ? Lit(Leather(red, t), 0.8f) : Leather(red, t));
            p.Hips.Box(-6.4f, -12f, -d - 1.4f, 6.4f, 3f, -d - 0.3f, t => t.Across && t.V < Hash(t.U / 2, 6, 4) * 3f ? Hole : Leather(red, t));

            // Bare arms, bandaged from the wrist to under the elbow.
            Paint bandage = t =>
            {
                int turn = Mathf.FloorToInt(t.P.y + (t.P.x + t.P.z) * 0.24f + 100f) % 4;
                return Lit(Cloth(wrap, t, 0.6f), turn == 0 ? 0.70f : turn == 1 ? 1.06f : 0.97f);
            };
            Arms(p, b, t =>
            {
                Color c = Skin(skin, t);
                // Muscle: a light swell and a shadow under it.
                float y = t.P.y;
                if (t.Across) c = Lit(c, 1f + 0.06f * Mathf.Sin((y + 14f) * 0.34f) - (y < -14f && y > -16f ? 0.06f : 0f));
                return c;
            }, t => t.P.y > -4f ? Skin(skin, t) : bandage(t), t => t.V > t.H - 5 && t.Across ? bandage(t) : HandOf(skin)(t));
            var right = p.Arm[1];
            right.Box(-b.Arm - 0.5f, -10f, -b.Arm - 0.8f, b.Arm + 0.5f, -7.4f, b.Arm + 0.8f, OfLeather(dark));
            // The iron shoulder on the left: three plates over each other.
            var left = p.Arm[0];
            float w = b.Arm;
            left.Turn(0f, 5f, 0f, 0f, 0f, 9f);
            left.Box(-w - 3.2f, -10.4f, -w - 1.6f, w - 0.6f, -5.4f, w + 1.6f, OfMetal(Lit(iron, 0.80f)));
            left.Box(-w - 3f, -6.6f, -w - 2.2f, w, -1.4f, w + 2.2f, OfMetal(Lit(iron, 0.92f)));
            left.Box(-w - 2f, -2.6f, -w - 2.6f, w + 1f, 2.6f, w + 2.6f, t =>
                t.Across && t.V == 1 && t.U % 4 == 1 ? Lit(iron, 1.4f) : Metal(iron, t));
            left.Box(-w - 0.6f, 2.4f, -2.2f, w - 1f, 4.6f, 2.2f, OfMetal(Lit(iron, 1.05f)));
            left.Frame = Matrix4x4.identity;

            Legs(p, b, pants, pants);
            Boots(p, b, 16f, dark, Rgb(0x1b1714), Rgb(0x46342a), false);
            foreach (int s in Sides)
            {
                float g = b.Leg + 0.5f;
                var shin = p.Shin[I(s)];
                shin.Box(-g - 0.8f, -13.6f, -g - 1.2f, g + 0.8f, -10f, g + 1.2f, OfFur(fur));                                  // fur round the top of the boots
                shin.Box(-3.6f, -24f, g + 0.2f, 3.6f, -11f, g + 1.6f, OfMetal(Lit(iron, 0.9f)));                               // shin plates
                shin.Box(-4.6f, -3f, g - 0.8f, 4.6f, 4f, g + 1.2f, OfLeather(Rgb(0x4d3529)));
            }
        }
    }
}
