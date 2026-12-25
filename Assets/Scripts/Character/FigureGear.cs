using UnityEngine;
using static Autonomia.FigurePaint;

namespace Autonomia
{
    /// <summary>
    /// What a figure wears on top of its clothes: the armor pieces of every tier, the lantern helmet, the packs and the
    /// wristwatch (PlayerState.Equip). Same measures as FigureBody.
    /// </summary>
    static class FigureGear
    {
        struct Style { public Color Plate, Trim, Gem, Under; public bool Woven, Glow, Power; }

        static Style Of(int tier)
        {
            switch (tier)
            {
                case 1: return new Style { Plate = Rgb(0x9c1f33), Trim = Rgb(0xd9a548), Gem = Rgb(0xff5a72), Under = Rgb(0x3a1a1c) };
                case 2: return new Style { Plate = Rgb(0x7f93ad), Trim = Rgb(0x4a5668), Gem = Rgb(0xc7d6e8), Under = Rgb(0x2c323c) };
                case 3: return new Style { Plate = Rgb(0x2a55a8), Trim = Rgb(0xc9d3df), Gem = Rgb(0x6cb8ff), Under = Rgb(0x1a2238) };
                case 4: return new Style { Plate = Rgb(0x343a45), Trim = Rgb(0x596272), Gem = Rgb(0x8c98aa), Under = Rgb(0x1f2329), Woven = true };
                case 5: return new Style { Plate = Rgb(0x55637c), Trim = Rgb(0x262c38), Gem = Rgb(0x45d6c8), Under = Rgb(0x1f2530), Woven = true, Glow = true };
                case 6: return new Style { Plate = Rgb(0xd5dfea), Trim = Rgb(0x8d9bad), Gem = Rgb(0x59e6ff), Under = Rgb(0x39424f), Glow = true };
                case Armor.PowerTier: return new Style { Plate = Rgb(0x35425a), Trim = Rgb(0x151b26), Gem = Rgb(0x6ff0ff), Under = Rgb(0x10141c), Glow = true, Power = true };
                default: return new Style { Plate = Rgb(0xa3a9b3), Trim = Rgb(0x6a4a30), Gem = Rgb(0xd3d8de), Under = Rgb(0x4a4038) };
            }
        }

        /// <summary>A plate: metal, or a woven vest for the kelvar tiers, with a trimmed edge and rivets.</summary>
        static Paint Plate(Style s) => t =>
        {
            Color c = s.Woven ? Lit(Cloth(s.Plate, t, 0.3f), (t.U / 2 + t.V / 2) % 2 == 0 ? 0.92f : 1.06f) : Metal(s.Plate, t);
            if (!t.Across || t.W < 8 || t.H < 5) return c;
            if (t.Edge) return Metal(s.Trim, t);
            if (s.Power) return t.V == t.H / 2 && t.W > 10 ? Lit(s.Trim, 1f) : t.V == t.H - 2 ? Lit(c, 1.35f) : c;   // clean panels with one seam
            if ((t.U == 2 || t.U == t.W - 3) && (t.V == 2 || t.V == t.H - 3)) return Lit(s.Gem, 1.05f);
            return c;
        };

        static readonly int[] Sides = { -1, 1 };
        static int I(int side) => side < 0 ? 0 : 1;

        public static void Wear(FigureBody.Parts p, FigureMesh head, bool female, ushort[] equip)
        {
            if (equip == null) return;
            var b = FigureBody.Build.Of(female);
            ushort At(EquipSlot s) => (int)s < equip.Length ? equip[(int)s] : (ushort)0;

            ushort hat = At(EquipSlot.Head);
            if (hat == (ushort)ItemId.LanternHelmet) LampHelmet(head);
            else if (Armor.IsArmorPiece(hat)) Helmet(head, Armor.TierOf(hat));
            if (Armor.IsArmorPiece(At(EquipSlot.Torso))) Chest(p, b, Armor.TierOf(At(EquipSlot.Torso)), female);
            if (Armor.IsArmorPiece(At(EquipSlot.Legs))) Greaves(p, b, Armor.TierOf(At(EquipSlot.Legs)));
            if (At(EquipSlot.Watch) != 0) Watch(p, b);
            switch ((ItemId)At(EquipSlot.Pack))
            {
                case ItemId.Jetpack: Jetpack(p.Torso, b); break;
                case ItemId.BatteryPack: BatteryPack(p.Torso, b); break;
                case ItemId.Hoverpack: Hoverpack(p.Torso, b); break;
            }
        }

        public static bool HidesHair(ushort[] equip) => equip != null && equip.Length > 0 && equip[0] != 0;

        static void Shell(FigureMesh m, Paint plate, float brow, float cheek)
        {
            m.Box(-15f, 24.6f, -14.4f, 15f, 28.4f, 15f, plate, 1 << 1);
            m.Box(-12f, 28.4f, -11.4f, 12f, 30f, 12f, plate, 1 << 1);
            m.Box(-15f, brow, 13f, 15f, 25f, 15f, plate);
            foreach (int s in Sides)
            {
                m.Box(s * 13f, 9f, -14.4f, s * 15f, 25f, 5f, plate);
                m.Box(s * 13f, cheek, 5f, s * 15f, 25f, 13.4f, plate);
            }
            m.Box(-15f, 5f, -14.6f, 15f, 25f, -12f, plate);
        }

        static void Helmet(FigureMesh m, int tier)
        {
            var s = Of(tier);
            var plate = Plate(s);
            Shell(m, plate, 19.6f, tier >= 2 ? 3f : 7f);
            // A ridge over the top, a rim over the brow, and a stone or lamp in the middle of it.
            m.Box(-1.8f, 29.4f, -12f, 1.8f, 32f, 13f, OfMetal(s.Trim));
            m.Box(-15.8f, 18.8f, 12.6f, 15.8f, 21f, 16.2f, OfMetal(s.Trim));
            m.Box(-1.8f, 21.4f, 15f, 1.8f, 25f, 16.4f, t => Lit(s.Gem, t.V > t.H / 2 ? 1.15f : 0.85f));
            foreach (int k in Sides) m.Box(k * 15f, 13f, -5f, k * 16.4f, 19f, 1f, OfMetal(s.Trim));
            if (tier == 1 || tier == 3)   // a crest for the gem tiers
                for (int i = 0; i < 5; i++) m.Box(-1.1f, 31f, 8f - i * 4.6f, 1.1f, 35.5f - Mathf.Abs(i - 1.5f) * 1.1f, 11f - i * 4.6f, t => Lit(s.Gem, 0.7f + 0.09f * t.V));
            if (s.Power)                 // one closed visor that glows, lamps at the temples and a fin on both sides
            {
                m.Box(-13.8f, 9.6f, 14.4f, 13.8f, 18.4f, 16.2f, t => t.Edge ? Lit(s.Trim, 1f) : Lit(s.Gem, t.V > t.H * 0.6f ? 1.15f : 0.72f + 0.02f * (t.U % 5)));
                m.Box(-11f, 3f, 13.4f, 11f, 9.6f, 15.8f, Plate(s));
                foreach (int k in Sides)
                {
                    m.Box(k * 15f, 11f, -7f, k * 17.6f, 21f, 3f, OfMetal(s.Trim));
                    m.Box(k * 17.2f, 13f, -4.6f, k * 18.2f, 19f, 0.6f, t => Lit(s.Gem, t.Edge ? 0.7f : 1.1f));
                    m.Box(k * 15.4f, 20f, -11f, k * 17f, 32f, -5f, Plate(s));
                }
                return;
            }
            if (tier >= 5)               // a see-through visor across the eyes
                m.Box(-13.6f, 11f, 14.6f, 13.6f, 18f, 15.8f, t => t.Front && !t.Edge && (t.U + t.V) % 9 > 1 && t.V > 0 && t.V < t.H - 1 ? ((t.U + t.V) % 2 == 0 ? Hole : Lit(s.Gem, 0.75f)) : Lit(s.Trim, 0.8f));
        }

        static void LampHelmet(FigureMesh m)
        {
            Color shell = Rgb(0xd9a62e), dark = Rgb(0x4a3a24);
            Shell(m, OfMetal(shell), 21f, 13f);
            m.Box(-15.8f, 20f, 13f, 15.8f, 21.4f, 17.4f, OfMetal(Lit(shell, 0.86f)));
            m.Box(-4f, 21f, 15f, 4f, 28f, 17.6f, OfMetal(dark));
            m.Box(-2.8f, 22.2f, 17.6f, 2.8f, 26.8f, 18.6f, t => Lit(Rgb(0xfff0b8), t.Edge ? 0.85f : 1.1f));
        }

        static void Chest(FigureBody.Parts p, FigureBody.Build b, int tier, bool female)
        {
            var s = Of(tier);
            var plate = Plate(s);
            var m = p.Torso;
            float w = b.Chest + 1.9f, d = b.Deep + 1.8f, front = d + (female ? 1.9f : 0f);
            m.Box(-w, 16f, -d, w, 35.8f, d, plate);
            m.Box(-w + 2f, 18f, d, w - 2f, 33f, front + 1f, plate, 1 << 5);                                           // the breastplate stands out
            m.Box(-b.Waist - 1.7f, 9.5f, -d + 0.2f, b.Waist + 1.7f, 16.4f, d - 0.2f, t => t.V % 4 == 0 ? Lit(s.Trim, 0.7f) : Metal(Lit(s.Plate, 0.88f), t));
            m.Box(-b.Waist - 1.4f, 3f, -d + 0.6f, b.Waist + 1.4f, 10f, d - 0.6f, t => t.V % 4 == 0 ? Lit(s.Trim, 0.7f) : Metal(Lit(s.Plate, 0.80f), t));
            m.Box(-9.4f, 34.8f, -d + 1f, 9.4f, 38.2f, d - 1f, OfMetal(s.Trim));                                        // gorget
            m.Box(-2.6f, 25f, front + 0.8f, 2.6f, 30.4f, front + 2f, t => Lit(s.Gem, t.Edge ? 0.7f : 1.15f));
            if (s.Glow) foreach (int k in Sides) m.Box(k * 6f, 20f, front + 0.8f, k * 7.4f, 31f, front + 1.4f, t => Lit(s.Gem, 1.1f));
            if (s.Power)   // the round core on the breast, and two jets on the back
            {
                m.Box(-4.6f, 23f, front + 0.8f, 4.6f, 32.2f, front + 2.2f, OfMetal(s.Trim));
                m.Box(-3.2f, 24.4f, front + 2f, 3.2f, 30.8f, front + 3.2f, t => Lit(s.Gem, t.Edge ? 0.75f : 1.2f));
                foreach (int k in Sides)
                {
                    m.Box(k * 2.4f, 14f, -d - 6f, k * 10f, 33f, -d, plate);
                    m.Box(k * 3.4f, 10.4f, -d - 5.4f, k * 9f, 14f, -d - 0.8f, OfMetal(s.Trim));
                    m.Box(k * 4f, 9.4f, -d - 5f, k * 8.4f, 10.6f, -d - 1.2f, t => Lit(s.Gem, 1.1f));
                    m.Box(k * 5.6f, 17f, -d - 6.8f, k * 6.8f, 30f, -d - 5.8f, t => Lit(s.Gem, 1f));
                }
            }
            foreach (int k in Sides)
            {
                // Shoulders in two layers, and a plate on the lower arm.
                var arm = p.Arm[I(k)];
                float a = b.Arm;
                arm.Turn(0f, 5f, 0f, 0f, 0f, k * -8f);
                arm.Box(k * (-a - 0.4f), -8.6f, -a - 1.9f, k * (a + 2.4f), -3f, a + 1.9f, t => Metal(Lit(s.Plate, 0.84f), t));
                arm.Box(k * (-a - 0.8f), -4f, -a - 2.5f, k * (a + 3f), 2.4f, a + 2.5f, plate);
                arm.Frame = Matrix4x4.identity;
                p.Fore[I(k)].Box(-a - 0.9f, -16f, -a - 1.1f, a + 0.9f, -4f, a + 1.1f, plate);
            }
        }

        static void Greaves(FigureBody.Parts p, FigureBody.Build b, int tier)
        {
            var s = Of(tier);
            var plate = Plate(s);
            foreach (int k in Sides)
            {
                float w = b.Leg;
                p.Thigh[I(k)].Box(-w - 0.7f, -17f, -w - 1.2f, w + 0.7f, 0f, w + 1.6f, plate);
                var shin = p.Shin[I(k)];
                shin.Box(-w - 1.3f, -21f, -w - 1.8f, w + 1.4f, -5f, w + 2f, plate);
                shin.Box(-w - 0.6f, -5f, w - 0.4f, w + 0.6f, 4.4f, w + 3f, OfMetal(s.Trim));                                        // knee
                shin.Box(-2f, -2.4f, w + 2.8f, 2f, 1.8f, w + 3.8f, t => Lit(s.Gem, t.Edge ? 0.75f : 1.1f));
                shin.Box(-w - 1.4f, -28f, -w - 1.6f, w + 1.4f, -20f, w + 7.4f, plate);                                                // foot
                if (s.Power)   // a strip of light down the shin, and the motor at the back of the knee
                {
                    shin.Box(-0.9f, -19f, w + 1.6f, 0.9f, -7f, w + 2.6f, t => Lit(s.Gem, 1.05f));
                    shin.Box(-w - 0.4f, -12f, -w - 4f, w + 0.4f, -2f, -w - 1.4f, OfMetal(s.Trim));
                }
            }
            // A skirt of plates round the hips.
            float hip = b.Hip + 1.4f, d = b.Deep + 1.4f;
            foreach (int z in Sides) p.Hips.Box(-hip, -4f, z * (d - 1.6f), hip, 3.4f, z * d, t => t.U % 7 == 0 ? Lit(s.Trim, 0.7f) : Metal(s.Plate, t));
            foreach (int k in Sides) p.Hips.Box(k * (hip - 1.4f), -4f, -d, k * hip, 3.4f, d, t => t.U % 6 == 0 ? Lit(s.Trim, 0.7f) : Metal(s.Plate, t));
        }

        static void Watch(FigureBody.Parts p, FigureBody.Build b)
        {
            float w = b.Arm + 0.4f;
            var m = p.Fore[0];
            m.Box(-w, -16.6f, -w - 0.2f, w, -13.6f, w + 0.4f, OfLeather(Rgb(0x3f2b1c)));
            m.Box(-w - 1.4f, -17.4f, -2.6f, -w, -12.6f, 2.6f, t => t.Side == 3 ? (t.Edge ? Rgb(0xd9b04a) : t.U == t.W / 2 && t.V >= t.H / 2 || t.V == t.H / 2 && t.U > t.W / 2 ? Rgb(0x2a2320) : Rgb(0xf0ead6)) : Metal(Rgb(0xb8923a), t));
        }

        static void Straps(FigureMesh m, FigureBody.Build b)
        {
            float d = b.Deep + 2.2f;
            foreach (int s in Sides)
            {
                m.Box(s * 9f, 18f, d - 1f, s * 12f, 36.6f, d + 0.4f, OfLeather(Rgb(0x3a2a20)));
                m.Box(s * 9f, 35.8f, -d, s * 12f, 37.2f, d + 0.4f, OfLeather(Rgb(0x3a2a20)));
            }
        }

        static void Jetpack(FigureMesh m, FigureBody.Build b)
        {
            Straps(m, b);
            Color red = Rgb(0xb5482f), steel = Rgb(0x9ba2ab), dark = Rgb(0x3a3d44);
            float z = -b.Deep - 2f;
            m.Box(-4f, 10f, z - 5f, 4f, 32f, z, OfMetal(dark));
            foreach (int s in Sides)
            {
                m.Box(s * 3f, 9f, z - 8.6f, s * 11.6f, 31f, z - 0.6f, t => t.Across && (t.V == 4 || t.V == t.H - 5) ? Lit(steel, 0.8f) : Metal(red, t));
                m.Box(s * 4.4f, 31f, z - 7.2f, s * 10.2f, 34.4f, z - 2f, OfMetal(steel));
                m.Box(s * 4f, 4.6f, z - 7.8f, s * 10.6f, 9f, z - 1.4f, OfMetal(dark));
                m.Box(s * 3f, 2f, z - 8.8f, s * 11.6f, 5f, z - 0.6f, t => t.Side == 1 ? Lit(Rgb(0xff9a3c), 0.9f) : Metal(steel, t));
            }
        }

        static void BatteryPack(FigureMesh m, FigureBody.Build b)
        {
            Straps(m, b);
            Color green = Rgb(0x3d7a48), dark = Rgb(0x2e3338);
            float z = -b.Deep - 1.8f;
            m.Box(-10.6f, 6f, z - 8f, 10.6f, 33f, z, t => t.Edge ? Metal(dark, t) : Metal(green, t));
            for (int i = 0; i < 3; i++)
                m.Box(-7f, 10f + i * 7f, z - 9f, 7f, 14.4f + i * 7f, z - 8f, t => t.Edge ? Lit(dark, 0.8f) : t.U < t.W * (0.9f - i * 0.25f) ? Rgb(0x8df07a) : Lit(dark, 1.3f));
            foreach (int s in Sides) m.Box(s * 4f, 33f, z - 5.6f, s * 8f, 36f, z - 2f, OfMetal(Rgb(0xc58a3a)));
        }

        static void Hoverpack(FigureMesh m, FigureBody.Build b)
        {
            Straps(m, b);
            Color blue = Rgb(0x3f82b8), white = Rgb(0xd5dfea), dark = Rgb(0x2a3340);
            float z = -b.Deep - 2f;
            m.Box(-7.4f, 8f, z - 6f, 7.4f, 34f, z, OfMetal(white));
            m.Box(-4f, 14f, z - 7.4f, 4f, 28f, z - 6f, t => t.Edge ? Lit(dark, 1f) : Lit(Rgb(0x59e6ff), 0.75f + 0.03f * t.V));
            foreach (int s in Sides)
            {
                m.Turn(s * 7f, 30f, z - 3f, 0f, 0f, s * 16f);
                m.Box(0f, -3.4f, -3f, s * 13f, 1f, 3f, OfMetal(blue));
                m.Box(s * 7f, -5f, -4.6f, s * 16f, -3f, 4.6f, t => t.Side == 1 ? Rgb(0x59e6ff) : Metal(dark, t));
                m.Frame = Matrix4x4.identity;
            }
        }
    }
}
