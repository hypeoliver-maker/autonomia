using UnityEngine;
using static Autonomia.FigurePaint;

namespace Autonomia
{
    /// <summary>
    /// The head of a figure: face, expression, hair and beard. Measured in texels from the bottom of the head: it is 26 wide,
    /// 26 tall and 25 deep, the face is the side at z 13. Hair and beard are boxes of their own on top of it.
    /// </summary>
    static class FigureHead
    {
        const float W = 13f, Top = 26f, Front = 13f, Back = -12f;

        public static void Build(Appearance a, FigureMesh head, FigureMesh hair, FigureMesh tail, FigureMesh lids)
        {
            Color skin = a.SkinColour, tint = a.HairTint;
            Skull(a, head, skin, tint);
            Hair(a, hair, tail, tint);
            Beard(a, head, tail, tint);
            // Closed eyes: shown for a moment when the figure blinks.
            Color lid = Mix(Lit(skin, 0.86f), Rgb(0x8a4a3a), 0.10f);
            foreach (int s in Sides)
                lids.Box(s * 3f, 12f, Front, s * 9f, 17f, Front + 0.25f, t => t.V == 1 ? Lit(lid, 0.45f) : Lit(lid, 1f), ~(1 << 4) & 63);
        }

        static readonly int[] Sides = { -1, 1 };

        // ---- the skull and the face --------------------------------------------------------------------------------

        static void Skull(Appearance a, FigureMesh m, Color skin, Color hair)
        {
            bool shaved = a.Hair == HairStyle.Buzzcut || a.Hair == HairStyle.Mohawk;
            m.Box(-W, 0f, Back, W, Top, Front, t =>
            {
                Color c = Skin(skin, t);
                if (t.Side == 1) return Lit(c, 0.72f);
                if (t.Across) c = Lit(c, t.V < 2 ? 0.88f : t.V < 4 ? 0.95f : 1f);
                if (t.Front) return Face(a, t, c, skin, hair);
                if (a.Hair == HairStyle.Bald) return c;
                // The scalp under the hair, so nothing shines through it.
                float line = t.Side == 0 ? -1f : t.Back ? 7f : t.P.z > 6f ? 16f : t.P.z > -3f ? 13f : 9f;
                if (t.V < line) return c;
                float thick = shaved ? (a.Hair == HairStyle.Buzzcut ? 0.72f : 0.42f) : 0.9f;
                if (t.V < line + 2f && t.Side != 0) thick *= 0.6f;
                return Mix(c, FigurePaint.Hair(hair, t), thick * (0.82f + 0.18f * Hash(t.U, t.V, 5)));
            });

            // Nose: a bridge and a rounder tip.
            float wide = a.Female ? 1.6f : 2f, far = a.Female ? 1.9f : 2.5f;
            m.Box(-wide, 10f, Front, wide, 15f, Front + far * 0.6f, t => Lit(Skin(skin, t), t.Front ? 1.03f : 0.93f), 1 << 5);
            m.Box(-wide - 0.6f, 8.4f, Front, wide + 0.6f, 11f, Front + far, t =>
            {
                Color c = Mix(Skin(skin, t), Rgb(0xc0563e), 0.10f);
                if (t.Side == 1) return Lit(c, 0.62f);
                return Lit(c, t.Front && t.V == t.H - 1 ? 1.07f : t.Front ? 1f : 0.90f);
            }, 1 << 5);
            // Ears.
            foreach (int s in Sides)
                m.Box(s * W, 8f, -2.5f, s * (W + 1.8f), 15f, 2f, t =>
                {
                    Color c = Mix(Skin(skin, t), Rgb(0xc0563e), 0.07f);
                    if (t.Side == 2 || t.Side == 3) return t.Edge ? c : Lit(c, 0.78f);
                    return Lit(c, 0.93f);
                });
        }

        struct Look { public float Open, BrowY, Tilt; public int Mouth; }

        static Look Of(Expression e)
        {
            switch (e)
            {
                case Expression.Smile: return new Look { Open = 4f, BrowY = 18.6f, Tilt = -0.10f };
                case Expression.Grin: return new Look { Open = 3.6f, BrowY = 19.2f, Tilt = -0.18f };
                case Expression.Determined: return new Look { Open = 3.4f, BrowY = 17.7f, Tilt = 0.30f };
                case Expression.Grumpy: return new Look { Open = 3f, BrowY = 17.4f, Tilt = 0.45f };
                case Expression.Surprised: return new Look { Open = 5.4f, BrowY = 21f, Tilt = -0.15f };
                case Expression.Sleepy: return new Look { Open = 2.2f, BrowY = 18.4f, Tilt = -0.22f };
                case Expression.Smirk: return new Look { Open = 3.6f, BrowY = 18.4f, Tilt = 0.05f };
                default: return new Look { Open = 4f, BrowY = 18.4f, Tilt = 0f };
            }
        }

        static Color Face(Appearance a, Texel t, Color c, Color skin, Color hair)
        {
            float m = t.Mid, side = Mathf.Abs(m), y = t.V;
            var e = Of(a.Face);
            Color flush = Rgb(0xb8483a);

            // Cheeks, the shade under the brow and under the lower lip.
            float cheek = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(side, y), new Vector2(8.6f, 8.6f)) / 4f);
            c = Mix(c, flush, cheek * (a.Female ? 0.20f : 0.13f) + (a.Face == Expression.Grin || a.Face == Expression.Smile ? cheek * 0.08f : 0f));
            if (side > 2f && side < 10f && y >= 16f && y < 18f) c = Lit(c, 0.95f);
            if (side < 4f && y == 3) c = Lit(c, 0.93f);
            if (!a.Female && side > 9f && y < 6f) c = Lit(c, 0.93f);

            // Hairline and stubble.
            if (a.Hair != HairStyle.Bald)
            {
                float line = a.Hair == HairStyle.Mohawk && side > 4f ? 24f : (a.Hair == HairStyle.SideParting ? 23f : 21f) + (side < 4f ? 1f : 0f) - (side > 10.5f ? 6f : 0f);
                if (y >= line)
                {
                    float thick = a.Hair == HairStyle.Buzzcut ? 0.68f : a.Hair == HairStyle.Mohawk && side > 4f ? 0.40f : 0.88f;
                    return Mix(c, FigurePaint.Hair(hair, t), y == Mathf.Ceil(line) ? thick * 0.6f : thick);
                }
            }
            if (a.Beard != FacialHair.None && a.Beard != FacialHair.Moustache)
            {
                bool jaw = y < 5f || side > 9.5f && y < 13f || y < 9f && y > 6f && side < 6f && a.Beard != FacialHair.Sideburns;
                if (a.Beard == FacialHair.Goatee) jaw = side < 5f && y < 9f;
                if (a.Beard == FacialHair.Sideburns) jaw = side > 9f && y < 14f;
                if (jaw) c = Mix(c, Lit(hair, 0.75f), 0.22f + 0.26f * Hash(t.U, t.V, 9));
            }

            // Eyes: 3 to 9 texels out from the middle.
            float bottom = 12f, open = e.Open, shut = a.Face == Expression.Smirk && m > 0f ? 0.6f : 0f;
            open -= shut;
            if (side > 3f && side < 9f)
            {
                float inX = side - 3f;   // 0 at the nose
                if (y >= bottom && y < bottom + Mathf.Ceil(open))
                {
                    float up = y - bottom;
                    bool corner = (inX < 1f || inX > 5f) && (up < 1f || up >= Mathf.Ceil(open) - 1f && open > 3f);
                    if (corner) return Mix(Lit(c, 0.84f), flush, 0.10f);
                    Color white = Rgb(0xf3f0ea);
                    if (up >= Mathf.Ceil(open) - 1f) white = Lit(white, 0.80f);   // the lid's shadow
                    float centre = 2.9f, fromIris = Mathf.Abs(inX - centre);
                    if (fromIris < 1.6f && (open < 5f || up > 0.5f))
                    {
                        if (inX > 2f && inX < 3f && up >= Mathf.Ceil(open) - 2f && m > 0f || inX > 3f && inX < 4f && up >= Mathf.Ceil(open) - 2f && m < 0f)
                            if (up < Mathf.Ceil(open) - 1f) return Rgb(0xffffff);   // a glint, on the same side in both eyes
                        if (fromIris < 0.7f && up < Mathf.Ceil(open) - 0f && up >= Mathf.Max(0f, Mathf.Ceil(open) - 3f)) return Rgb(0x120d0b);
                        return Lit(a.EyeColour, up < 1f ? 1.25f : up < 2f ? 1.10f : 0.80f);
                    }
                    return white;
                }
                if (y == bottom + Mathf.Ceil(open) && (!a.Female || inX > 0.9f)) return a.Female ? Rgb(0x2a1c18) : Lit(Mix(skin, hair, 0.35f), 0.48f);   // upper lashes
                if (y == bottom - 1f && inX > 0.9f && inX < 5.1f) return Lit(c, 0.86f);
                if (a.Face == Expression.Sleepy && y > bottom + 2f && y < bottom + 5f) return Lit(c, 0.90f);
            }
            if (a.Female && side > 9f && side < 10.1f && y == bottom + Mathf.Ceil(open) - 1f) return Rgb(0x2a1c18);   // the lashes' end

            // Brows: a bar that leans with the mood, in the colour of the hair (never quite white or yellow).
            float browY = e.BrowY + (a.Face == Expression.Smirk ? (m > 0f ? 2f : -0.6f) : 0f);
            float at = browY + (side - 6f) * e.Tilt, thickBrow = a.Female ? 1f : 1.9f;
            if (side > (a.Female ? 3.4f : 2.8f) && side < 9.8f && y >= at - 0.2f && y < at + thickBrow - (side > 8.6f ? 0.9f : 0f))
                return Lit(Mix(hair, Rgb(0x3a2a1e), 0.35f), 0.72f + 0.16f * Hash(t.U, t.V, 13));

            // Creases of a frown.
            if ((a.Face == Expression.Grumpy || a.Face == Expression.Determined) && side < 1.6f && side > 0.4f && y >= 17f && y < 20f) c = Lit(c, 0.86f);

            // Mouth.
            Color lip = Mix(skin, a.Female ? Rgb(0xb03a48) : Rgb(0x9c4a3c), a.Female ? 0.55f : 0.34f), dark = Rgb(0x4a1c18), line2 = Lit(Mix(skin, dark, 0.60f), 0.80f);
            switch (a.Face)
            {
                case Expression.Smile:
                    if (y == 5f && side < 4f || y == 6f && side >= 4f && side < 5.6f || y == 7f && side >= 5.6f && side < 6.6f) return line2;
                    if (y == 4f && side < 3f) return lip;
                    break;
                case Expression.Grin:
                    if (side < 5.6f && y == 7f || side >= 5.6f && side < 6.7f && y == 8f) return line2;
                    if (y == 6f && side < 5f) return side < 0.6f || Mathf.Abs(side - 2.5f) < 0.1f ? Rgb(0xe2ddd2) : Rgb(0xf6f3ea);
                    if (y == 5f && side < 4f) return Rgb(0x7c2a28);
                    if (y == 4f && side < 3.6f) return lip;
                    break;
                case Expression.Determined:
                    if (y == 6f && side < 4.6f) return line2;
                    if (y == 5f && side >= 3.6f && side < 5.2f) return Lit(c, 0.84f);
                    if (y == 4f && side < 2.6f) return lip;
                    break;
                case Expression.Grumpy:
                    if (y == 6f && side < 3.6f || y == 5f && side >= 3.6f && side < 5.6f || y == 4f && side >= 5.6f && side < 6.4f) return line2;
                    if (y == 5f && side < 2.6f) return lip;
                    break;
                case Expression.Surprised:
                    if (side < 2.6f && y >= 3f && y < 8f)
                        return side < 1.6f && y >= 4f && y < 7f ? (y == 6f ? Lit(dark, 0.6f) : dark) : side > 1.6f && (y == 3f || y == 7f) ? c : lip;
                    break;
                case Expression.Sleepy:
                    if (y == 6f && side < 3.4f) return line2;
                    if (y == 5f && side < 2.4f) return lip;
                    break;
                case Expression.Smirk:
                    if (y == 6f && m > -4.6f && m < 2.6f || y == 7f && m >= 2.6f && m < 4.6f || y == 8f && m >= 4.6f && m < 5.6f) return line2;
                    if (y == 5f && m > -3f && m < 2f) return lip;
                    break;
                default:
                    if (y == 6f && side < 4.6f) return side > 3.6f ? Mix(line2, c, 0.35f) : line2;
                    if (y == 5f && side < 3.1f) return lip;
                    if (a.Female && y == 7f && side < 2.6f) return Mix(lip, c, 0.35f);
                    break;
            }
            return c;
        }

        // ---- hair ---------------------------------------------------------------------------------------------------

        /// <summary>Hair lying round the head. fringe, sides, neck: how far down it reaches in front, at the temples and behind (texels from the bottom of the head).</summary>
        static void Cap(FigureMesh m, Color c, float fringe, float sides, float neck, float thick, int rag, int salt)
        {
            float o = thick;
            m.Box(-W - o, Top - 1f, Back - o, W + o, Top + o + 0.6f, Front + o, OfHair(c, salt), 1 << 1);                         // on top
            if (fringe < Top) m.Box(-W - o, fringe, Front, W + o, Top - 1f, Front + o, Ragged(c, rag, salt + 1), 1 | 1 << 5);      // over the forehead
            foreach (int s in Sides)
            {
                m.Box(s * W, sides, Back - o, s * (W + o), Top - 1f, 3f, Ragged(c, rag, salt + 2), 1);
                m.Box(s * W, sides + 4f, 3f, s * (W + o), Top - 1f, Front, Ragged(c, rag, salt + 3), 1);
            }
            m.Box(-W, neck, Back - o, W, Top - 1f, Back, Ragged(c, rag, salt + 4), 1 | 1 << 4);                                    // behind
        }

        static void Hair(Appearance a, FigureMesh m, FigureMesh tail, Color c)
        {
            var rest = Matrix4x4.identity;
            Color tie = Rgb(0x9c2f2a);
            switch (a.Hair)
            {
                case HairStyle.Bald: case HairStyle.Buzzcut: return;

                case HairStyle.Short:
                    Cap(m, c, 20.5f, 13f, 6f, 1.3f, 3, 1);
                    m.Turn(0f, Top, Front - 3f, -14f, 0f, 0f);   // brushed up at the front
                    m.Box(-12f, 0f, -5f, 12f, 3.4f, 4.6f, OfHair(c, 8));
                    m.Frame = rest;
                    m.Box(-11f, Top + 1.6f, -9f, 11f, Top + 3f, 7f, OfHair(c, 9));
                    return;

                case HairStyle.SideParting:
                    Cap(m, c, Top - 1f, 12f, 6f, 1.4f, 2, 21);
                    // Combed over from the parting: long on one side, short on the other.
                    m.Box(-W - 1.4f, 15f, Front, W + 1.4f, Top - 1f, Front + 1.5f, t =>
                    {
                        float reach = Mathf.Lerp(15.5f, 23f, Mathf.InverseLerp(-13f, 7f, t.P.x));
                        if (t.P.x > 7f) reach = 23f;
                        return t.Side == 1 || t.P.y < reach + Hash(t.U / 2, 3, 3) * 1.6f ? Hole : FigurePaint.Hair(c, t, 22);
                    }, 1 | 1 << 5);
                    m.Turn(-3f, Top + 1.5f, 0f, 0f, 0f, 5f);
                    m.Box(-11.5f, -1f, -11f, 9.5f, 3f, 14f, OfHair(c, 23));
                    m.Frame = rest;
                    m.Box(7.6f, Top + 1.9f, -9f, 8.6f, Top + 2.15f, 14f, OfCloth(Lit(c, 0.55f)));
                    return;

                case HairStyle.Messy:
                    Cap(m, c, 18.5f, 10f, 3f, 1.8f, 5, 31);
                    for (int i = 0; i < 17; i++)
                    {
                        float x = (Hash(i, 1, 1) - 0.5f) * 23f, z = (Hash(i, 2, 1) - 0.5f) * 23f;
                        m.Turn(x, Top + 1f, z, (Hash(i, 3, 1) - 0.5f) * 80f + z * 1.4f, Hash(i, 4, 1) * 90f, (Hash(i, 5, 1) - 0.5f) * 60f - x * 1.4f);
                        float s = 2.4f + Hash(i, 6, 1) * 1.6f;
                        m.Box(-s, -2f, -s * 0.7f, s, 4f + Hash(i, 7, 1) * 2.6f, s * 0.7f, OfHair(Lit(c, 0.92f + Hash(i, 8, 1) * 0.2f), 32 + i));
                        m.Frame = rest;
                    }
                    return;

                case HairStyle.Curly:
                    Cap(m, c, 21f, 11f, 4f, 1.6f, 2, 51);
                    int n = 0;
                    void Curl(float x, float y, float z, float s)
                    {
                        n++;
                        m.Turn(x + (Hash(n, 1, 2) - 0.5f) * 1.6f, y + (Hash(n, 2, 2) - 0.5f) * 1.6f, z + (Hash(n, 3, 2) - 0.5f) * 1.6f, Hash(n, 4, 2) * 50f, Hash(n, 5, 2) * 90f, Hash(n, 6, 2) * 50f);
                        m.Box(-s, -s, -s, s, s, s, OfHair(Lit(c, 0.86f + Hash(n, 7, 2) * 0.30f), 60 + n));
                        m.Frame = rest;
                    }
                    for (int ix = -2; ix <= 2; ix++)
                        for (int iz = -2; iz <= 2; iz++)
                            Curl(ix * 5.8f, Top + 3.2f - (ix * ix + iz * iz) * 0.35f, iz * 5.8f, 3.3f);
                    for (int row = 0; row < 3; row++)
                        for (int k = 0; k < 4; k++)
                        {
                            foreach (int s in Sides) Curl(s * (W + 1.6f), 22f - row * 5f, -10f + k * 5.2f - (row == 2 ? 2f : 0f), 2.9f);
                            Curl(-8.5f + k * 5.7f, 21f - row * 5.4f, Back - 1.6f, 2.9f);
                        }
                    for (int k = 0; k < 5; k++) Curl(-10.8f + k * 5.4f, 22.6f + (k % 2) * 0.8f, Front + 0.6f, 2.6f);
                    return;

                case HairStyle.Mohawk:
                    for (int i = 0; i < 7; i++)
                    {
                        float z = 12f - i * 4f, tall = 8f + Mathf.Sin(i / 6f * Mathf.PI) * 4.5f - (i == 0 ? 1.5f : 0f);
                        m.Turn(0f, Top - 1f, z, 10f - i * 9f, 0f, 0f);
                        m.Box(-2.6f, 0f, -2.4f, 2.6f, tall, 2.4f, OfHair(c, 70 + i));
                        m.Box(-1.5f, tall, -1.6f, 1.5f, tall + 2f, 1.6f, OfHair(Lit(c, 1.12f), 80 + i));
                        m.Frame = rest;
                    }
                    m.Box(-2.6f, 8f, Back - 3f, 2.6f, Top - 2f, Back, Ragged(c, 4, 78));
                    return;

                case HairStyle.Bob:
                    Cap(m, c, 18f, 1f, 0f, 2f, 1, 91);
                    foreach (int s in Sides)
                    {
                        m.Box(s * (W - 0.6f), 0f, 3f, s * (W + 2.2f), 20f, Front + 1.2f, Ragged(c, 2, 92));   // in front of the ears
                        m.Box(s * (W + 1.2f), -1f, Back - 1f, s * (W + 3f), 9f, 11f, Ragged(c, 2, 93));       // turned out at the ends
                    }
                    m.Box(-W - 1f, -1f, Back - 3.4f, W + 1f, 9f, Back - 1f, Ragged(c, 2, 94));
                    m.Box(-11f, Top + 2.4f, -10f, 11f, Top + 3.6f, 9f, OfHair(c, 95));
                    return;

                case HairStyle.Long:
                    Cap(m, c, Top - 1f, 2f, 0f, 1.8f, 1, 111);
                    foreach (int s in Sides)
                    {
                        // Parted in the middle, falling to both sides of the face.
                        m.Turn(s * 1f, Top + 1.2f, Front + 0.5f, 0f, 0f, s * -32f);
                        m.Box(0f, -4.5f, -0.6f, s * 15.6f, 0.6f, 1.5f, OfHair(c, 112));
                        m.Frame = rest;
                        m.Box(s * (W - 2f), -3f, 6f, s * (W + 2.2f), 19f, Front + 1.6f, Ragged(c, 3, 113));
                    }
                    m.Box(-11f, Top + 2f, -10f, 11f, Top + 3.2f, 9f, OfHair(c, 114));
                    tail.Box(-W - 1.7f, -26f, -1.2f, W + 1.7f, 3f, 1.4f, Ragged(c, 5, 115));
                    tail.Box(-W + 2f, -31f, -2f, W - 2f, -4f, -1f, Ragged(c, 6, 116));
                    return;

                case HairStyle.Ponytail:
                    Cap(m, c, 22.5f, 12f, 8f, 1.3f, 2, 131);
                    m.Box(-9f, Top + 1.5f, -11f, 9f, Top + 2.8f, 9f, OfHair(c, 132));
                    m.Box(-3.6f, 18f, Back - 4.6f, 3.6f, 25f, Back - 1f, OfCloth(tie));
                    m.Box(-5f, 19.4f, Back - 3f, 5f, 23.6f, Back - 1f, OfHair(c, 136));
                    // The tail hangs from the pivot: (0, 20, -15) on the head.
                    tail.Turn(0f, 1f, 0f, 34f, 0f, 0f);
                    tail.Box(-3.4f, -7f, -3f, 3.4f, 3f, 2.4f, OfHair(c, 133));
                    tail.Frame = rest;
                    tail.Turn(0f, -4.6f, -4.4f, 8f, 0f, 0f);
                    tail.Box(-4.6f, -14f, -3f, 4.6f, 1f, 2.6f, OfHair(c, 134));
                    tail.Box(-3.4f, -23f, -2.2f, 3.4f, -12f, 1.8f, Ragged(c, 5, 135));
                    tail.Frame = rest;
                    return;

                case HairStyle.Braids:
                    Cap(m, c, Top - 1f, 9f, 6f, 1.4f, 1, 151);
                    foreach (int s in Sides)
                    {
                        m.Turn(s * 0.6f, Top + 0.8f, Front + 0.4f, 0f, 0f, s * -26f);
                        m.Box(0f, -4f, -0.6f, s * 15f, 0.6f, 1.2f, OfHair(c, 152));
                        m.Frame = rest;
                        for (int i = 0; i < 7; i++)
                        {
                            float y = 3f - i * 4.4f, w = 3.1f - i * 0.16f;
                            tail.Turn(s * 12.2f, y, 0f, 0f, 0f, (i % 2 == 0 ? 1f : -1f) * 14f);
                            tail.Box(-w, -2.6f, -w * 0.8f, w, 2.4f, w * 0.8f, OfHair(Lit(c, i % 2 == 0 ? 1.06f : 0.92f), 153 + i));
                            tail.Frame = rest;
                        }
                        tail.Box(s * 12.2f - 2.3f, -29f, -2f, s * 12.2f + 2.3f, -27f, 2f, OfCloth(tie));
                        tail.Box(s * 12.2f - 1.9f, -33f, -1.6f, s * 12.2f + 1.9f, -29f, 1.6f, Ragged(c, 2, 164));
                    }
                    m.Box(-0.5f, Top + 1.9f, -10f, 0.5f, Top + 2.15f, 14f, OfCloth(Lit(c, 0.55f)));
                    return;

                case HairStyle.Bun:
                    Cap(m, c, 22f, 12f, 8f, 1.3f, 2, 171);
                    m.Box(-9f, Top + 1.5f, -11f, 9f, Top + 2.8f, 8f, OfHair(c, 172));
                    m.Box(-6f, Top - 1f, Back - 2.6f, 6f, Top + 10f, Back + 9f, OfHair(c, 173));
                    m.Box(-7.4f, Top + 1.4f, Back - 1.2f, 7.4f, Top + 8.4f, Back + 7.6f, OfHair(c, 174));
                    m.Box(-4.6f, Top + 1.4f, Back - 4f, 4.6f, Top + 8.4f, Back + 10.4f, OfHair(c, 175));
                    m.Box(-6.6f, Top - 0.4f, Back - 3.2f, 6.6f, Top + 1.8f, Back + 9.6f, OfCloth(tie));
                    return;
            }
        }

        /// <summary>Where on the head the hanging part of the hair or beard is fastened.</summary>
        public static Vector3 TailAt(Appearance a)
        {
            switch (a.Hair)
            {
                case HairStyle.Long: return new Vector3(0f, 2f, Back - 1f);
                case HairStyle.Ponytail: return new Vector3(0f, 20f, Back - 3.4f);
                case HairStyle.Braids: return new Vector3(0f, 6f, 5f);
                default: return new Vector3(0f, 2f, Back);
            }
        }

        // ---- beard --------------------------------------------------------------------------------------------------

        static void Moustache(FigureMesh m, Color c, float droop, int salt)
        {
            m.Box(-3.4f, 6.8f, Front, 3.4f, 8.8f, Front + 1.5f, OfHair(c, salt), 1 << 5);
            foreach (int s in Sides)
            {
                m.Box(s * 3.2f, 6.2f, Front, s * 5.4f, 8.2f, Front + 1.3f, OfHair(Lit(c, 0.95f), salt + 1), 1 << 5);
                if (droop > 0f) m.Box(s * 5f, 6.8f - droop, Front, s * 6.8f, 7.6f, Front + 1.1f, OfHair(Lit(c, 0.90f), salt + 2), 1 << 5);
            }
        }

        static void Beard(Appearance a, FigureMesh m, FigureMesh tail, Color c)
        {
            c = Lit(c, 0.92f);
            // From the ears down along the jaw. low: how far under the chin; out: how thick.
            void Jaw(float low, float outward, int rag, int salt)
            {
                m.Box(-W - outward, low, Front, W + outward, 3.6f, Front + outward + 0.4f, Ragged(c, rag, salt), 1 << 5);
                foreach (int s in Sides)
                {
                    m.Box(s * 7f, 3.6f, Front, s * (W + outward), 9.5f, Front + outward, OfHair(c, salt + 1), 1 << 5);
                    m.Box(s * W, low, 1f, s * (W + outward), 9.5f, Front, Ragged(c, rag, salt + 2));
                    m.Box(s * W, 9f, 2f, s * (W + outward * 0.8f), 14f, 6.4f, OfHair(c, salt + 3));
                }
                m.Box(-W, low, 4f, W, 0.5f, Front, OfHair(Lit(c, 0.8f), salt + 4), 1);
            }
            switch (a.Beard)
            {
                case FacialHair.Moustache: Moustache(m, c, 3f, 201); return;
                case FacialHair.Goatee:
                    Moustache(m, c, 3f, 211);
                    m.Box(-4.4f, -3f, Front - 2f, 4.4f, 3.2f, Front + 1.7f, Ragged(c, 2, 214));
                    m.Box(-2.6f, -5f, Front - 1f, 2.6f, -1f, Front + 1.2f, Ragged(c, 2, 215));
                    return;
                case FacialHair.Sideburns:
                    foreach (int s in Sides)
                    {
                        m.Box(s * W, 3f, 1f, s * (W + 1.3f), 14f, 7f, Ragged(c, 2, 221));
                        m.Box(s * W, 2f, 5f, s * (W + 1.4f), 8f, Front, Ragged(c, 2, 222));
                        m.Box(s * 8.4f, 2f, Front, s * (W + 1.4f), 7.6f, Front + 1.2f, Ragged(c, 2, 223), 1 << 5);
                    }
                    return;
                case FacialHair.ShortBeard: Jaw(-1.4f, 1f, 1, 231); Moustache(m, c, 3f, 236); return;
                case FacialHair.FullBeard:
                    Jaw(-4.5f, 1.8f, 3, 241);
                    Moustache(m, c, 3.6f, 246);
                    m.Box(-9f, -7.5f, Front - 6f, 9f, -2f, Front + 1.6f, Ragged(c, 4, 248));
                    return;
                case FacialHair.LongBeard:
                    Jaw(-4.5f, 1.8f, 1, 251);
                    Moustache(m, c, 4.4f, 256);
                    m.Box(-9.4f, -11f, Front - 5f, 9.4f, -2f, Front + 1.9f, OfHair(c, 258));
                    m.Box(-7f, -18f, Front - 4.4f, 7f, -10f, Front + 1.5f, OfHair(c, 259));
                    m.Box(-4.2f, -20.4f, Front - 3.8f, 4.2f, -18f, Front + 1f, OfMetal(Rgb(0xc99a3c)));   // a ring round the end
                    m.Box(-3.4f, -25f, Front - 3.2f, 3.4f, -20.4f, Front + 0.6f, Ragged(c, 3, 260));
                    return;
            }
        }
    }
}
