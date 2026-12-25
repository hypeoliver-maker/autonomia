using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The shapes of everything you hold in one hand (the two-handed tools are in ToolView, the drills and the chainsaw in
    /// DrillView). Hand space as there: the fist is at the origin, the thing points up +y out of it, its working side (the
    /// edge of a blade) faces +z, so you mostly see its flat side (x).
    /// Things with a model of their own are built here from boxes; full blocks are held as a small block; anything else is
    /// its icon with real thickness.
    /// </summary>
    public static class HeldModels
    {
        static readonly Color Wood = new Color(0.50f, 0.34f, 0.19f), WoodDark = new Color(0.37f, 0.24f, 0.13f), WoodPale = new Color(0.62f, 0.47f, 0.29f);
        static readonly Color Leather = new Color(0.27f, 0.16f, 0.09f), LeatherDark = new Color(0.17f, 0.10f, 0.06f);
        static readonly Color Iron = new Color(0.60f, 0.62f, 0.66f), IronDark = new Color(0.33f, 0.34f, 0.38f), IronEdge = new Color(0.88f, 0.90f, 0.93f);
        static readonly Color Gold = new Color(0.90f, 0.66f, 0.22f), GoldDark = new Color(0.58f, 0.38f, 0.11f);
        static readonly Color Ruby = new Color(0.66f, 0.06f, 0.15f), RubyDark = new Color(0.36f, 0.02f, 0.08f), RubyEdge = new Color(1f, 0.45f, 0.52f);
        static readonly Color Flint = new Color(0.25f, 0.26f, 0.29f), FlintLight = new Color(0.42f, 0.43f, 0.47f), FlintEdge = new Color(0.66f, 0.67f, 0.71f), Cord = new Color(0.66f, 0.55f, 0.36f);

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        public static bool IsBlade(ushort id) => id == (ushort)ItemId.IronSword || id == (ushort)ItemId.RubySword || id == (ushort)ItemId.DiamondSword;
        public static bool IsKnife(ushort id) => id == (ushort)ItemId.FlintKnife;

        /// <summary>Builds a model of its own for this item into m. False if it has none (then: a block, or its icon).</summary>
        public static bool Build(ModelBuilder m, ushort id)
        {
            switch (id < 256 ? ItemId.None : (ItemId)id)
            {
                case ItemId.IronSword: IronSword(m); return true;
                case ItemId.RubySword: GemSword(m, Ruby, RubyDark, RubyEdge, Gold, GoldDark, new Color(1f, 0.70f, 0.74f)); return true;
                case ItemId.DiamondSword:   // the same blade, clear as ice, in titanium
                    GemSword(m, new Color(0.45f, 0.80f, 0.88f), new Color(0.20f, 0.48f, 0.60f), new Color(0.82f, 0.98f, 1f), new Color(0.72f, 0.77f, 0.88f), new Color(0.37f, 0.32f, 0.69f), Color.white);
                    return true;
                case ItemId.PowerClaw: Claw(m); return true;
                case ItemId.SilverIngot: Ingot(m, new Color(0.90f, 0.93f, 0.96f)); return true;
                case ItemId.TungstenIngot: Ingot(m, new Color(0.30f, 0.37f, 0.33f)); return true;
                case ItemId.LithiumIngot: Ingot(m, new Color(0.86f, 0.78f, 0.83f)); return true;
                case ItemId.PlatinumIngot: Ingot(m, new Color(0.92f, 0.91f, 0.85f)); return true;
                case ItemId.IridiumIngot: Ingot(m, new Color(0.72f, 0.69f, 0.90f)); return true;
                case ItemId.TitaniumIngot: Ingot(m, new Color(0.72f, 0.77f, 0.88f)); return true;
                case ItemId.FlintKnife: FlintKnife(m); return true;
                case ItemId.FlintSaw: FlintSaw(m); return true;
                case ItemId.IronSaw: Saw(m, Iron, IronDark, IronEdge); return true;
                case ItemId.SapphireSaw: Saw(m, new Color(0.13f, 0.32f, 0.78f), new Color(0.06f, 0.13f, 0.40f), new Color(0.55f, 0.78f, 1f)); return true;
                case ItemId.RubySaw: Saw(m, Ruby, RubyDark, RubyEdge); return true;
                case ItemId.Chisel: Chisel(m); return true;
                case ItemId.TreeTap: TreeTap(m); return true;
                case ItemId.Stick: Stick(m); return true;
                case ItemId.ExplosiveCharge: Charge(m); return true;
                case ItemId.RecipeBook: Book(m); return true;
                case ItemId.RawChicken: Drumstick(m, new Color(0.93f, 0.68f, 0.60f), new Color(0.85f, 0.55f, 0.48f)); return true;
                case ItemId.CookedChicken: Drumstick(m, new Color(0.74f, 0.42f, 0.16f), new Color(0.52f, 0.27f, 0.09f)); return true;
                case ItemId.RawMeat: Steak(m, new Color(0.72f, 0.16f, 0.16f), new Color(0.93f, 0.78f, 0.70f)); return true;
                case ItemId.CookedMeat: Steak(m, new Color(0.40f, 0.20f, 0.10f), new Color(0.66f, 0.43f, 0.22f)); return true;
                case ItemId.RawFish: Fish(m, new Color(0.76f, 0.45f, 0.24f), new Color(0.90f, 0.78f, 0.62f)); return true;
                case ItemId.CookedFish: Fish(m, new Color(0.48f, 0.27f, 0.12f), new Color(0.72f, 0.50f, 0.27f)); return true;
                case ItemId.Cheeseburger: Burger(m); return true;
                case ItemId.IronIngot: Ingot(m, Iron); return true;
                case ItemId.CopperIngot: Ingot(m, new Color(0.80f, 0.42f, 0.20f)); return true;
                case ItemId.TinIngot: Ingot(m, new Color(0.74f, 0.78f, 0.80f)); return true;
                case ItemId.GoldIngot: Ingot(m, Gold); return true;
                case ItemId.BronzeIngot: Ingot(m, new Color(0.70f, 0.47f, 0.20f)); return true;
                case ItemId.RefinedIronIngot: Ingot(m, new Color(0.80f, 0.83f, 0.88f)); return true;
                case ItemId.NickelIngot: Ingot(m, new Color(0.72f, 0.70f, 0.58f)); return true;
                case ItemId.BauxiteIngot: Ingot(m, new Color(0.72f, 0.42f, 0.32f)); return true;
            }
            switch ((BlockType)id)
            {
                case BlockType.Torch: Torch(m); return id < 256;
                case BlockType.Lantern: Lantern(m); return id < 256;
            }
            return false;
        }

        /// <summary>The power claw as others see it: the gauntlet round the fist, the blades out over the knuckles (DeepDark/ClawModel.cs).</summary>
        static void Claw(ModelBuilder m)
        {
            m.Box(V(0f, -0.10f, 0f), V(0.125f, 0.20f, 0.125f), DrillView.ClawPlate);
            m.Box(V(0f, -0.21f, 0f), V(0.14f, 0.05f, 0.14f), DrillView.ClawDark);
            m.Box(V(0f, 0.01f, 0f), V(0.13f, 0.085f, 0.13f), DrillView.ClawPlate);
            m.Box(V(0.068f, -0.06f, 0f), V(0.012f, 0.14f, 0.05f), DrillView.ClawGlow);
            m.Box(V(-0.068f, -0.06f, 0f), V(0.012f, 0.14f, 0.05f), DrillView.ClawGlow);
            m.Box(V(0f, 0.058f, 0f), V(0.135f, 0.028f, 0.075f), DrillView.ClawDark);
            DrillView.Blades(m, V(0f, 0.06f, 0f), Quaternion.Euler(-90f, 0f, 0f) * Quaternion.Euler(0f, 0f, 180f), 1.05f);
        }

        // ---- weapons -----------------------------------------------------------------------------------------------

        static void Grip(ModelBuilder m, Color wrap, Color band, Color metal)
        {
            m.Box(V(0f, -0.010f, 0f), V(0.034f, 0.170f, 0.044f), wrap);
            for (int i = 0; i < 6; i++) m.Box(V(0f, -0.080f + i * 0.030f, 0f), V(0.038f, 0.008f, 0.048f), Quaternion.Euler(14f, 0f, 0f), band);
            m.Box(V(0f, 0.074f, 0f), V(0.040f, 0.012f, 0.052f), metal);
        }

        /// <summary>A plain, honest sword: a straight double-edged blade with a fuller, a cross guard with turned-up ends, a round pommel.</summary>
        static void IronSword(ModelBuilder m)
        {
            Grip(m, Leather, LeatherDark, IronDark);
            m.Box(V(0f, -0.112f, 0f), V(0.044f, 0.040f, 0.052f), IronDark);
            m.Box(V(0f, -0.112f, 0f), V(0.050f, 0.026f, 0.038f), Iron);
            m.Box(V(0f, -0.137f, 0f), V(0.022f, 0.014f, 0.026f), Iron);
            // the guard
            m.Box(V(0f, 0.096f, 0f), V(0.046f, 0.032f, 0.076f), IronDark);
            foreach (int k in new[] { -1, 1 })
            {
                ToolView.Seg(m, V(0f, 0.096f, 0.030f * k), V(0f, 0.099f, 0.090f * k), 0.032f, 0.026f, IronDark);
                ToolView.Seg(m, V(0f, 0.099f, 0.088f * k), V(0f, 0.116f, 0.122f * k), 0.028f, 0.024f, Iron);
                m.Box(V(0f, 0.121f, 0.127f * k), V(0.033f, 0.030f, 0.020f), Quaternion.Euler(-26f * k, 0f, 0f), IronDark);
            }
            Blade(m, 0.112f, 0.640f, 0.062f, 0.040f, 0.016f, Iron, IronDark, IronEdge, 0.70f);
            m.Box(V(0f, 0.127f, 0f), V(0.022f, 0.034f, 0.054f), IronDark);   // the strong of the blade
        }

        /// <summary>A straight blade from y0 up: core, dark fuller, bright ground edges, narrowing to a point.</summary>
        static void Blade(ModelBuilder m, float y0, float length, float wide, float narrow, float thick, Color core, Color fuller, Color edge, float fullerShare)
        {
            const int parts = 8;
            float part = length * 0.88f / parts;
            for (int i = 0; i < parts; i++)
            {
                float t = (i + 0.5f) / parts, w = Mathf.Lerp(wide, narrow, t), y = y0 + (i + 0.5f) * part, th = Mathf.Lerp(thick, thick * 0.7f, t);
                m.Box(V(0f, y, 0f), V(th, part + 0.002f, w * 0.72f), core);
                foreach (int k in new[] { -1, 1 })
                {
                    m.Box(V(0f, y, k * w * 0.42f), V(th * 0.55f, part + 0.002f, w * 0.18f), edge);
                    m.Box(V(0f, y, k * w * 0.27f), V(th * 1.06f, part + 0.002f, w * 0.05f), edge * 0.86f);   // where the bevel begins
                }
            }
            m.Box(V(0f, y0 + length * fullerShare * 0.5f, 0f), V(thick * 1.12f, length * fullerShare, wide * 0.15f), fuller);
            // the point: three shrinking steps and a turned tip
            float ty = y0 + length * 0.88f;
            for (int i = 0; i < 4; i++)
            {
                float w = narrow * (1f - i * 0.23f), h = length * 0.030f;
                m.Box(V(0f, ty + (i + 0.5f) * h, 0f), V(thick * (0.60f - i * 0.08f), h + 0.002f, w), i == 0 ? core : edge);
            }
            m.Box(V(0f, ty + length * 0.120f, 0f), V(thick * 0.30f, narrow * 0.24f, narrow * 0.24f), Quaternion.Euler(45f, 0f, 0f), edge);
        }

        /// <summary>Cut from one great gem: a broad leaf-shaped blade in facets, set in a gold guard like a pair of wings.</summary>
        static void GemSword(ModelBuilder m, Color Ruby, Color RubyDark, Color RubyEdge, Color Gold, Color GoldDark, Color glint)
        {
            Grip(m, new Color(0.16f, 0.09f, 0.13f), Gold, GoldDark);
            m.Box(V(0f, -0.110f, 0f), V(0.040f, 0.026f, 0.046f), GoldDark);
            m.Box(V(0f, -0.136f, 0f), V(0.036f, 0.036f, 0.036f), Quaternion.Euler(45f, 0f, 0f), Ruby);
            m.Box(V(0f, -0.136f, 0f), V(0.042f, 0.014f, 0.014f), RubyEdge);
            m.Box(V(0f, 0.096f, 0f), V(0.050f, 0.040f, 0.070f), Gold);
            m.Box(V(0f, 0.096f, 0f), V(0.058f, 0.024f, 0.024f), Quaternion.Euler(45f, 0f, 0f), Ruby);   // the stone in the guard
            foreach (int k in new[] { -1, 1 })
            {
                ToolView.Seg(m, V(0f, 0.094f, 0.028f * k), V(0f, 0.108f, 0.080f * k), 0.036f, 0.032f, Gold);
                ToolView.Seg(m, V(0f, 0.108f, 0.076f * k), V(0f, 0.142f, 0.118f * k), 0.030f, 0.026f, Gold);
                ToolView.Seg(m, V(0f, 0.142f, 0.115f * k), V(0f, 0.178f, 0.128f * k), 0.022f, 0.018f, GoldDark);
                ToolView.Seg(m, V(0f, 0.080f, 0.030f * k), V(0f, 0.084f, 0.074f * k), 0.026f, 0.014f, GoldDark);
            }
            // half widths of the leaf from guard to point
            float[] half = { 0.030f, 0.027f, 0.029f, 0.034f, 0.039f, 0.041f, 0.039f, 0.034f, 0.026f, 0.015f, 0.006f };
            const float y0 = 0.112f, part = 0.0585f;
            for (int i = 0; i + 1 < half.Length; i++)
            {
                float a = half[i], b = half[i + 1], w = (a + b) * 0.5f, y = y0 + (i + 0.5f) * part;
                float th = Mathf.Lerp(0.020f, 0.010f, i / 9f);
                m.Box(V(0f, y, 0f), V(th, part + 0.002f, w * 1.40f), i % 2 == 0 ? Ruby : Ruby * 1.14f);
                m.Box(V(0f, y, 0f), V(th * 1.25f, part + 0.002f, w * 0.34f), i % 2 == 0 ? RubyDark : RubyDark * 1.35f);   // the dark heart
                foreach (int k in new[] { -1, 1 })
                    ToolView.Seg(m, V(0f, y - part * 0.5f, k * a * 0.86f), V(0f, y + part * 0.5f, k * b * 0.86f), th * 0.60f, Mathf.Max(0.006f, w * 0.30f), RubyEdge, 0.004f);
                if (i % 3 == 1) m.Box(V(0f, y, w * 0.38f), V(th * 1.15f, part * 0.62f, 0.008f), Quaternion.Euler(24f, 0f, 0f), glint);   // light caught in a facet
            }
            m.Box(V(0f, y0 + part * 10.05f, 0f), V(0.005f, 0.011f, 0.011f), Quaternion.Euler(45f, 0f, 0f), RubyEdge);
        }

        /// <summary>The first weapon: a knapped flint blade, one side chipped to an edge, lashed into a split stick.</summary>
        static void FlintKnife(ModelBuilder m)
        {
            m.Box(V(0f, -0.018f, 0f), V(0.034f, 0.165f, 0.040f), WoodPale);
            m.Box(V(0.010f, -0.018f, 0.004f), V(0.016f, 0.166f, 0.014f), Wood);
            m.Box(V(0f, -0.102f, 0f), V(0.040f, 0.016f, 0.046f), Wood);
            for (int i = 0; i < 4; i++) m.Box(V(0f, 0.050f + i * 0.013f, 0f), V(0.041f + (i & 1) * 0.004f, 0.011f, 0.047f), Quaternion.Euler((i & 1) * 10f - 5f, 0f, 0f), i % 2 == 0 ? Cord : Cord * 0.82f);
            m.Box(V(0.022f, 0.062f, 0.020f), V(0.008f, 0.046f, 0.008f), Quaternion.Euler(24f, 0f, -12f), Cord * 0.9f);   // a loose end
            // the blade: six facets that wander a little, as knapped stone does
            float[] w = { 0.056f, 0.072f, 0.078f, 0.072f, 0.056f, 0.034f }, off = { 0.004f, 0.010f, 0.011f, 0.007f, -0.001f, -0.011f };
            float y = 0.092f;
            for (int i = 0; i < 6; i++)
            {
                float h = i == 5 ? 0.034f : 0.040f, th = 0.015f - i * 0.0014f;
                m.Box(V(0f, y + h * 0.5f, off[i]), V(th, h + 0.004f, w[i]), Flint * (1f + (i & 1) * 0.12f));
                m.Box(V((i & 1) * 0.006f - 0.003f, y + h * 0.5f, off[i] - w[i] * 0.16f), V(th * 1.05f, h * 0.80f, w[i] * 0.36f), Quaternion.Euler((i & 1) * 44f - 22f, 0f, 0f), (i & 1) == 0 ? FlintLight : Flint * 0.80f);
                m.Box(V(0f, y + h * 0.5f, off[i] + w[i] * 0.34f), V(th * 1.03f, h * 0.90f, 0.012f), Quaternion.Euler((i & 1) * 16f - 8f, 0f, 0f), FlintLight);
                m.Box(V(0f, y + h * 0.5f, off[i] + w[i] * 0.50f), V(th * 0.50f, h * 0.90f, 0.013f), Quaternion.Euler((i & 1) * 12f - 6f, 0f, 0f), FlintEdge);
                y += h;
            }
            m.Box(V(0f, y + 0.004f, -0.014f), V(0.006f, 0.022f, 0.018f), Quaternion.Euler(24f, 0f, 0f), FlintEdge);
        }

        // ---- things you work with ----------------------------------------------------------------------------------

        static void FlintSaw(ModelBuilder m)
        {
            // Held by one end of its back stick; the toothed blades are set along the front.
            m.Box(V(0f, 0.150f, -0.004f), V(0.030f, 0.500f, 0.034f), WoodPale);
            m.Box(V(0.009f, 0.150f, -0.010f), V(0.015f, 0.501f, 0.012f), Wood);
            for (int i = 0; i < 7; i++)
            {
                float y = 0.090f + i * 0.048f;
                m.Box(V(0f, y, 0.028f), V(0.013f, 0.045f, 0.038f), Quaternion.Euler((i & 1) * 6f - 3f, 0f, 0f), (i & 1) == 0 ? Flint : FlintLight);
                m.Box(V(0f, y, 0.049f), V(0.007f, 0.021f, 0.021f), Quaternion.Euler(45f, 0f, 0f), FlintEdge);
            }
            foreach (float y in new[] { 0.062f, 0.232f, 0.405f }) m.Box(V(0f, y, 0.008f), V(0.036f, 0.014f, 0.060f), Cord);
        }

        /// <summary>A carpenter's saw: a wooden grip and a long blade that narrows, its teeth to the front.</summary>
        static void Saw(ModelBuilder m, Color blade, Color back, Color teeth)
        {
            m.Box(V(0f, 0f, 0f), V(0.034f, 0.120f, 0.036f), Wood);
            m.Box(V(0.009f, 0f, 0f), V(0.018f, 0.121f, 0.037f), WoodDark);
            foreach (float y in new[] { -0.062f, 0.072f }) m.Box(V(0f, y, 0.020f), V(0.034f, 0.026f, 0.090f), Wood);
            for (int i = 0; i < 9; i++)
            {
                float y = 0.105f + i * 0.044f, deep = 0.108f - i * 0.0065f;
                m.Box(V(0f, y, -0.018f + deep * 0.5f), V(0.009f, 0.045f, deep), blade);
                foreach (float t in new[] { -0.011f, 0.011f }) m.Box(V(0f, y + t, -0.018f + deep), V(0.007f, 0.015f, 0.015f), Quaternion.Euler(45f, 0f, 0f), teeth);
            }
            m.Box(V(0f, 0.285f, -0.021f), V(0.016f, 0.410f, 0.014f), back);
        }

        static void Chisel(ModelBuilder m)
        {
            m.Box(V(0f, 0.004f, 0f), V(0.036f, 0.170f, 0.036f), Wood);
            m.Box(V(0.010f, 0.004f, 0f), V(0.018f, 0.171f, 0.037f), WoodDark);
            m.Box(V(0f, -0.086f, 0f), V(0.042f, 0.016f, 0.042f), IronDark);
            m.Box(V(0f, 0.092f, 0f), V(0.040f, 0.018f, 0.040f), IronDark);
            m.Box(V(0f, 0.165f, 0f), V(0.018f, 0.140f, 0.026f), Iron);
            m.Box(V(0f, 0.250f, 0f), V(0.014f, 0.046f, 0.044f), Iron);
            m.Box(V(0f, 0.282f, 0f), V(0.007f, 0.022f, 0.046f), IronEdge);
        }

        static void TreeTap(ModelBuilder m)
        {
            m.Box(V(0f, 0.045f, 0f), V(0.030f, 0.17f, 0.030f), Wood);
            m.Box(V(0f, 0.140f, 0.030f), V(0.036f, 0.034f, 0.130f), WoodPale);                                  // the spout
            m.Box(V(0f, 0.150f, 0.050f), V(0.016f, 0.020f, 0.092f), WoodDark);                                  // its channel
            m.Box(V(0f, 0.140f, -0.052f), V(0.022f, 0.022f, 0.044f), Iron);                                     // the spike for the bark
            m.Box(V(0f, 0.140f, -0.080f), V(0.012f, 0.012f, 0.022f), IronEdge);
            m.Box(V(0f, 0.140f, -0.018f), V(0.042f, 0.040f, 0.016f), IronDark);
        }

        static void Stick(ModelBuilder m)
        {
            m.Box(V(0f, 0.07f, 0f), V(0.026f, 0.30f, 0.026f), Wood);
            m.Box(V(0.004f, 0.31f, 0.003f), V(0.022f, 0.20f, 0.022f), Quaternion.Euler(4f, 0f, -3f), WoodDark);
            m.Box(V(0f, 0.20f, 0.022f), V(0.014f, 0.050f, 0.014f), Quaternion.Euler(48f, 0f, 0f), Wood);
        }

        static void Charge(ModelBuilder m)
        {
            Color red = new Color(0.74f, 0.13f, 0.10f), pale = new Color(0.86f, 0.74f, 0.52f);
            foreach (var at in new[] { V(-0.027f, 0.12f, 0.016f), V(0.027f, 0.12f, 0.016f), V(0f, 0.12f, -0.030f) })
            {
                m.Box(at, V(0.050f, 0.20f, 0.044f), red);
                m.Box(at + V(0f, 0.102f, 0f), V(0.040f, 0.008f, 0.034f), pale);
            }
            m.Box(V(0f, 0.080f, -0.004f), V(0.112f, 0.022f, 0.100f), new Color(0.13f, 0.14f, 0.16f));
            m.Box(V(0f, 0.165f, -0.004f), V(0.112f, 0.022f, 0.100f), new Color(0.13f, 0.14f, 0.16f));
            m.Box(V(0f, 0.122f, -0.056f), V(0.060f, 0.050f, 0.014f), IronDark);
            ToolView.Seg(m, V(0f, 0.22f, -0.028f), V(0.012f, 0.265f, -0.034f), 0.010f, 0.010f, Cord);
            ToolView.Seg(m, V(0.012f, 0.262f, -0.034f), V(0.032f, 0.292f, -0.030f), 0.010f, 0.010f, Cord);
            m.Box(V(0.034f, 0.298f, -0.030f), V(0.018f, 0.018f, 0.018f), Quaternion.Euler(30f, 40f, 0f), new Color(1f, 0.74f, 0.25f));
        }

        static void Book(ModelBuilder m)
        {
            Color cover = new Color(0.36f, 0.16f, 0.12f), page = new Color(0.90f, 0.85f, 0.70f);
            m.Box(V(0f, 0.13f, 0.03f), V(0.034f, 0.215f, 0.160f), page);
            foreach (int k in new[] { -1, 1 })
            {
                m.Box(V(k * 0.021f, 0.13f, 0.028f), V(0.009f, 0.235f, 0.176f), cover);
                m.Box(V(k * 0.027f, 0.13f, 0.034f), V(0.005f, 0.070f, 0.070f), Quaternion.Euler(45f, 0f, 0f), Gold);
                foreach (float y in new[] { 0.026f, 0.234f }) m.Box(V(k * 0.026f, y, 0.106f), V(0.005f, 0.026f, 0.022f), GoldDark);
            }
            m.Box(V(0f, 0.13f, -0.060f), V(0.050f, 0.235f, 0.012f), cover * 0.8f);
            m.Box(V(0f, 0.13f, 0.114f), V(0.052f, 0.028f, 0.010f), Leather);
        }

        static void Torch(ModelBuilder m)
        {
            m.Box(V(0f, 0.09f, 0f), V(0.036f, 0.34f, 0.036f), Wood);
            m.Box(V(0.010f, 0.09f, 0f), V(0.018f, 0.341f, 0.037f), WoodDark);
            m.Box(V(0f, 0.275f, 0f), V(0.054f, 0.060f, 0.054f), new Color(0.20f, 0.14f, 0.10f));
            m.Box(V(0f, 0.320f, 0f), V(0.062f, 0.050f, 0.062f), new Color(1f, 0.52f, 0.12f) * 1.5f);
            m.Box(V(0.004f, 0.355f, 0f), V(0.042f, 0.050f, 0.042f), Quaternion.Euler(0f, 30f, 0f), new Color(1f, 0.74f, 0.22f) * 1.6f);
            m.Box(V(0f, 0.390f, 0.003f), V(0.022f, 0.040f, 0.022f), Quaternion.Euler(8f, 45f, 0f), new Color(1f, 0.94f, 0.60f) * 1.7f);
        }

        static void Lantern(ModelBuilder m)
        {
            // Hangs from the fist by its ring.
            m.Box(V(0f, -0.062f, 0f), V(0.012f, 0.050f, 0.046f), IronDark);
            m.Box(V(0f, -0.096f, 0f), V(0.078f, 0.018f, 0.078f), IronDark);
            m.Box(V(0f, -0.112f, 0f), V(0.118f, 0.016f, 0.118f), Iron);
            m.Box(V(0f, -0.180f, 0f), V(0.078f, 0.122f, 0.078f), new Color(1f, 0.80f, 0.36f) * 1.6f);
            foreach (int x in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 }) m.Box(V(x * 0.047f, -0.180f, z * 0.047f), V(0.014f, 0.124f, 0.014f), IronDark);
            m.Box(V(0f, -0.250f, 0f), V(0.122f, 0.020f, 0.122f), Iron);
        }

        static void Ingot(ModelBuilder m, Color c)
        {
            m.Box(V(0f, 0.056f, 0.03f), V(0.092f, 0.026f, 0.220f), c * 0.82f);
            m.Box(V(0f, 0.076f, 0.03f), V(0.078f, 0.022f, 0.202f), c);
            m.Box(V(0f, 0.089f, 0.03f), V(0.062f, 0.008f, 0.184f), Color.Lerp(c, Color.white, 0.30f));
            m.Box(V(0f, 0.094f, 0.03f), V(0.030f, 0.004f, 0.080f), c * 0.75f);
        }

        // ---- food --------------------------------------------------------------------------------------------------

        static void Drumstick(ModelBuilder m, Color meat, Color dark)
        {
            Color bone = new Color(0.93f, 0.90f, 0.82f);
            m.Box(V(0f, 0.02f, 0f), V(0.024f, 0.16f, 0.024f), bone);
            m.Box(V(0f, -0.062f, 0.012f), V(0.030f, 0.026f, 0.026f), bone); m.Box(V(0f, -0.062f, -0.012f), V(0.030f, 0.022f, 0.024f), bone * 0.95f);
            m.Box(V(0f, 0.100f, 0f), V(0.052f, 0.050f, 0.052f), dark);
            m.Box(V(0f, 0.150f, 0f), V(0.088f, 0.070f, 0.088f), meat);
            m.Box(V(0f, 0.198f, 0f), V(0.104f, 0.062f, 0.100f), Quaternion.Euler(0f, 12f, 0f), meat * 1.05f);
            m.Box(V(0f, 0.238f, 0f), V(0.074f, 0.030f, 0.072f), meat);
            m.Box(V(-0.046f, 0.180f, 0.018f), V(0.014f, 0.050f, 0.040f), dark);
        }

        static void Steak(ModelBuilder m, Color meat, Color fat)
        {
            m.Box(V(0f, 0.125f, 0.010f), V(0.040f, 0.150f, 0.180f), fat);
            m.Box(V(0f, 0.125f, 0.014f), V(0.045f, 0.128f, 0.156f), meat);
            m.Box(V(0f, 0.195f, 0.048f), V(0.038f, 0.050f, 0.090f), Quaternion.Euler(18f, 0f, 0f), meat * 0.94f);
            m.Box(V(0f, 0.145f, -0.018f), V(0.049f, 0.034f, 0.034f), new Color(0.93f, 0.90f, 0.82f));
            m.Box(V(0f, 0.100f, 0.044f), V(0.049f, 0.012f, 0.070f), Quaternion.Euler(24f, 0f, 0f), fat);
            m.Box(V(0f, 0.158f, 0.050f), V(0.049f, 0.010f, 0.056f), Quaternion.Euler(-14f, 0f, 0f), fat);
        }

        static void Fish(ModelBuilder m, Color back, Color belly)
        {
            // Held by the tail, head up.
            m.Box(V(0f, -0.075f, 0.024f), V(0.012f, 0.070f, 0.030f), Quaternion.Euler(-24f, 0f, 0f), back); m.Box(V(0f, -0.075f, -0.024f), V(0.012f, 0.070f, 0.030f), Quaternion.Euler(24f, 0f, 0f), back);
            float[] w = { 0.040f, 0.066f, 0.092f, 0.104f, 0.098f, 0.078f };
            for (int i = 0; i < w.Length; i++)
            {
                float y = 0.050f + i * 0.044f;
                m.Box(V(0f, y, -0.012f), V(0.026f + w[i] * 0.22f, 0.046f, w[i] * 0.74f), i % 2 == 0 ? back : back * 1.1f);
                m.Box(V(0f, y, w[i] * 0.36f - 0.004f), V(0.020f + w[i] * 0.18f, 0.046f, w[i] * 0.30f), belly);
            }
            m.Box(V(0f, 0.302f, 0.002f), V(0.034f, 0.036f, 0.048f), belly * 0.9f);
            foreach (int k in new[] { -1, 1 }) m.Box(V(k * 0.023f, 0.268f, -0.010f), V(0.008f, 0.014f, 0.014f), new Color(0.06f, 0.06f, 0.08f));
            m.Box(V(0f, 0.160f, -0.066f), V(0.010f, 0.100f, 0.034f), Quaternion.Euler(8f, 0f, 0f), back * 0.8f);
        }

        static void Burger(ModelBuilder m)
        {
            Color bun = new Color(0.84f, 0.56f, 0.25f);
            m.Box(V(0f, 0.062f, 0.02f), V(0.160f, 0.034f, 0.160f), bun * 0.92f);
            m.Box(V(0f, 0.088f, 0.02f), V(0.172f, 0.026f, 0.172f), new Color(0.36f, 0.19f, 0.10f));
            m.Box(V(0f, 0.106f, 0.02f), V(0.166f, 0.010f, 0.166f), Quaternion.Euler(0f, 24f, 0f), new Color(1f, 0.76f, 0.20f));
            m.Box(V(0f, 0.117f, 0.02f), V(0.180f, 0.012f, 0.176f), Quaternion.Euler(0f, 8f, 0f), new Color(0.38f, 0.66f, 0.22f));
            m.Box(V(0f, 0.140f, 0.02f), V(0.164f, 0.036f, 0.164f), bun);
            m.Box(V(0f, 0.163f, 0.02f), V(0.124f, 0.020f, 0.124f), bun * 1.08f);
            foreach (var s in new[] { V(-0.03f, 0.174f, 0f), V(0.03f, 0.174f, 0.05f), V(0.01f, 0.174f, -0.02f), V(-0.035f, 0.174f, 0.055f), V(0.045f, 0.174f, 0.005f) }) m.Box(s, V(0.009f, 0.005f, 0.014f), new Color(0.98f, 0.92f, 0.74f));
        }

        // ---- everything else: a small block, or the icon with thickness ---------------------------------------------

        /// <summary>Held as a small block with its own pictures (otherwise: the icon).</summary>
        public static bool IsBlockShape(ushort id) =>
            ItemInfo.IsBlock(id) && BlockInfo.IsOpaque((BlockType)id) && !BlockInfo.IsLiquid((BlockType)id);

        static Color32[] iconPixels;
        static readonly float[] Shade = { 1f, 0.5f, 0.8f, 0.8f, 0.65f, 0.65f };

        /// <summary>
        /// An icon as a solid thing: its pixels on both flat sides and a rim wherever the picture ends. Stands on the fist
        /// with its picture seen from the side (x); uses the icon texture.
        /// </summary>
        public static Mesh IconMesh(ushort id)
        {
            var atlas = ItemIcons.Atlas;
            if (!ItemIcons.TryGet(id, out Rect tc)) return null;
            iconPixels ??= atlas.GetPixels32();
            const int n = ItemIcons.Cell;
            int cx = Mathf.RoundToInt(tc.x * atlas.width), cy = Mathf.RoundToInt(tc.y * atlas.height);
            bool Solid(int x, int y) => x >= 0 && y >= 0 && x < n && y < n && iconPixels[(cy + y) * atlas.width + cx + x].a >= 128;
            int low = n, left = n, right = -1;
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) if (Solid(x, y)) { low = Mathf.Min(low, y); left = Mathf.Min(left, x); right = Mathf.Max(right, x); }
            if (right < 0) return null;

            const float size = 0.27f, px = size / n, half = 0.011f;
            float z0 = -(left + right + 1) * 0.5f * px, y0 = 0.030f - low * px;
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var cols = new List<Color32>(); var tris = new List<int>();
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int x, int y, int run, float shade)
            {
                byte k = (byte)(shade * 255f);
                float u0 = (cx + x + 0.02f) / atlas.width, u1 = (cx + x + run - 0.02f) / atlas.width, v = (cy + y + 0.5f) / atlas.height;
                int s = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
                uvs.Add(new Vector2(u0, v)); uvs.Add(new Vector2(u0, v)); uvs.Add(new Vector2(u1, v)); uvs.Add(new Vector2(u1, v));
                for (int i = 0; i < 4; i++) cols.Add(new Color32(k, k, k, 255));
                tris.Add(s); tris.Add(s + 1); tris.Add(s + 2); tris.Add(s); tris.Add(s + 2); tris.Add(s + 3);
            }
            // The picture runs along -z .. +z; you look at its -x side, where the icon's left is on +z (the far end leans left).
            for (int y = 0; y < n; y++)
            {
                float ya = y0 + y * px, yb = ya + px;
                for (int x = 0; x < n; x++)
                {
                    if (!Solid(x, y)) continue;
                    if (!Solid(x - 1, y))
                    {
                        int run = 1; while (Solid(x + run, y)) run++;
                        float a = -(z0 + x * px), b = -(z0 + (x + run) * px);
                        Quad(V(-half, ya, a), V(-half, yb, a), V(-half, yb, b), V(-half, ya, b), x, y, run, 0.97f);
                        Quad(V(half, yb, a), V(half, ya, a), V(half, ya, b), V(half, yb, b), x, y, run, 0.78f);
                    }
                    float l = -(z0 + x * px), r = l - px;
                    if (!Solid(x, y + 1)) Quad(V(-half, yb, l), V(half, yb, l), V(half, yb, r), V(-half, yb, r), x, y, 1, 0.90f);
                    if (!Solid(x, y - 1)) Quad(V(half, ya, l), V(-half, ya, l), V(-half, ya, r), V(half, ya, r), x, y, 1, 0.50f);
                    if (!Solid(x - 1, y)) Quad(V(half, ya, l), V(half, yb, l), V(-half, yb, l), V(-half, ya, l), x, y, 1, 0.70f);
                    if (!Solid(x + 1, y)) Quad(V(-half, ya, r), V(-half, yb, r), V(half, yb, r), V(half, ya, r), x, y, 1, 0.62f);
                }
            }
            var mesh = new Mesh { name = "Held " + ItemInfo.Name(id) };
            mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetColors(cols); mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        // Corners and faces as in World/ChunkMesher.cs: 0 top, 1 bottom, 2 +x, 3 -x, 4 +z, 5 -z.
        static readonly int[,,] Corners =
        {
            { { 0, 1, 0 }, { 0, 1, 1 }, { 1, 1, 1 }, { 1, 1, 0 } },
            { { 0, 0, 0 }, { 1, 0, 0 }, { 1, 0, 1 }, { 0, 0, 1 } },
            { { 1, 0, 0 }, { 1, 1, 0 }, { 1, 1, 1 }, { 1, 0, 1 } },
            { { 0, 0, 1 }, { 0, 1, 1 }, { 0, 1, 0 }, { 0, 0, 0 } },
            { { 1, 0, 1 }, { 1, 1, 1 }, { 0, 1, 1 }, { 0, 0, 1 } },
            { { 0, 0, 0 }, { 0, 1, 0 }, { 1, 1, 0 }, { 1, 0, 0 } },
        };
        static readonly Vector2[] QuadUv = { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };

        /// <summary>A small block standing on the fist; uses the plain block texture (BlockAtlas.Create()).</summary>
        public static Mesh BlockMesh(ushort id)
        {
            const float half = 0.088f, pad = 0.02f;
            var centre = V(0f, 0.125f, 0.02f);
            var verts = new List<Vector3>(24); var uvs = new List<Vector2>(24); var cols = new List<Color32>(24); var tris = new List<int>(36);
            float tileW = 1f / BlockInfo.TileCount;
            for (int f = 0; f < 6; f++)
            {
                int tile = BlockInfo.Tile((BlockType)id, f == 0 ? 0 : f == 1 ? 1 : 2), s = verts.Count;
                float u0 = (tile + pad) * tileW, u1 = (tile + 1 - pad) * tileW;
                byte k = (byte)(Shade[f] * 255f);
                for (int i = 0; i < 4; i++)
                {
                    verts.Add(centre + V(Corners[f, i, 0] * 2 - 1, Corners[f, i, 1] * 2 - 1, Corners[f, i, 2] * 2 - 1) * half);
                    uvs.Add(BlockAtlas.PlainPlace(new Vector2(Mathf.Lerp(u0, u1, QuadUv[i].x), Mathf.Lerp(pad, 1f - pad, QuadUv[i].y))));
                    cols.Add(new Color32(k, k, k, 255));
                }
                tris.Add(s); tris.Add(s + 1); tris.Add(s + 2); tris.Add(s); tris.Add(s + 2); tris.Add(s + 3);
            }
            var mesh = new Mesh { name = "Held " + (BlockType)id };
            mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetColors(cols); mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
