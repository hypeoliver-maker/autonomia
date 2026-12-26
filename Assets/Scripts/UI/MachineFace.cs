using UnityEngine;
using static Autonomia.Workshop;

namespace Autonomia
{
    /// <summary>
    /// The parts every machine panel is put together from, so they all speak the same way (Oliver, 26 Dec 2026: no explaining
    /// text, the picture tells it): a picture that fills up red (PanelArt), an ember bar, a power line with a bolt, a glass tank,
    /// faint pictures of what belongs in an empty slot. Words only when something is wrong; the rest is told when the mouse is over it.
    /// </summary>
    internal static class MachineFace
    {
        static bool Over(Rect r) => r.Contains(Event.current.mousePosition);
        static float Pulse(float speed = 3.2f) => 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * speed);

        /// <summary>No machine picture is taller than this: about an item slot (60) and a little (Oliver, 26 Dec 2026: the fire was far too big).</summary>
        public const float Tallest = 84f;

        /// <summary>A machine's picture in the middle of this space: faint, and red as far as it has come. alive: it glows a little.</summary>
        public static Rect Picture(Rect space, PanelArt art, float done, bool alive = false)
        {
            float square = Mathf.Max(1f, Mathf.Floor(Mathf.Min(space.width / art.W, Mathf.Min(space.height, Tallest * Scale) / art.H)));   // whole pixels: every square the same size
            float w = art.W * square, h = art.H * square;
            var r = new Rect(Mathf.Round(space.center.x - w / 2f), Mathf.Round(space.center.y - h / 2f), w, h);
            if (Event.current.type != EventType.Repaint) return r;
            var keep = GUI.color;
            GUI.DrawTexture(r, art.Dim);
            done = Mathf.Clamp01(done);
            if (done > 0f)
            {
                GUI.color = new Color(1f, 1f, 1f, keep.a * (alive ? 0.86f + 0.14f * Pulse() : 0.95f));
                if (art.Fills == PanelArt.Way.Right) GUI.DrawTextureWithTexCoords(new Rect(r.x, r.y, w * done, h), art.Lit, new Rect(0f, 0f, done, 1f));
                else if (art.Fills == PanelArt.Way.Up) GUI.DrawTextureWithTexCoords(new Rect(r.x, r.yMax - h * done, w, h * done), art.Lit, new Rect(0f, 0f, 1f, done));
                else GUI.DrawTextureWithTexCoords(new Rect(r.x, r.y, w, h * done), art.Lit, new Rect(0f, 1f - done, 1f, done));
            }
            GUI.color = keep;
            return r;
        }

        /// <summary>The bar of the same family: deep red at the start, orange at its end.</summary>
        public static void Bar(Rect r, float fraction)
        {
            float radius = r.height * 0.5f;
            Glass.Box(r, new Color(0f, 0.05f, 0.10f, 0.66f), radius);
            Glass.Ring(r, new Color(0.62f, 0.86f, 1f, 0.28f), Mathf.Max(1f, Scale), radius);
            var well = Inset(r, 2);
            fraction = Mathf.Clamp01(fraction);
            if (fraction <= 0f || well.width <= 0f) return;
            var bar = new Rect(well.x, well.y, Mathf.Max(well.width * fraction, Mathf.Min(well.height, well.width)), well.height);
            Glass.Box(bar, PanelArt.Ember(0f), well.height * 0.5f);
            const int steps = 12;   // the glow grows towards the front
            for (int i = 1; i < steps; i++)
            {
                float x = bar.x + bar.width * i / steps;
                Glass.Box(new Rect(x, bar.y, bar.xMax - x, bar.height), PanelArt.Ember(fraction * i / (steps - 1f)), well.height * 0.5f);
            }
            Glass.Box(new Rect(bar.x + 2 * Scale, bar.y + Scale, Mathf.Max(0f, bar.width - 4 * Scale), bar.height * 0.28f), new Color(1f, 1f, 1f, 0.28f), well.height * 0.2f);
        }

        public static string Watts(float w) => Mathf.RoundToInt(w) + " W";

        /// <summary>
        /// The power line under a machine: a bolt, how much of the power it asks for it gets, and the watts.
        /// needs: it has something to do, so no power is a problem and says so.
        /// </summary>
        public static void Power(Rect r, float got, float full, bool needs)
        {
            float high = r.height / Scale, wide = r.width / Scale;
            bool dry = needs && got <= 0.01f;
            float share = full > 0f ? got / full : 0f;
            var keep = GUI.color;
            if (dry) GUI.color = new Color(1f, 1f, 1f, 0.35f + 0.65f * Pulse(5f));
            Picture(At(r, 0, 0, 20, high), PanelArt.Bolt, dry ? 1f : share);
            GUI.color = keep;
            Bar(At(r, 28, high / 2f - 5f, wide - 28 - 122, 10), share);
            string say = dry ? "No power" : got > 0.01f && share < 0.98f ? $"{got:0} / {full:0} W" : Watts(full);
            TextToFit(At(r, wide - 114, 0, 114, high), say, 15, dry ? Red : got > 0.01f ? Ink : Muted, 1, true);
            if (Over(r)) ContainerUI.Hint(dry ? $"It needs {full:0} W" : $"Uses {full:0} W while it works");
        }

        /// <summary>The line of a machine as it stands: what it draws with its runes, and whether it has work.</summary>
        public static void Power(BlockEntity m, Rect r) => Power(r, m.PowerW, Machines.DrawW(m), Machines.HasWork(m));

        /// <summary>A big number of watts with its bolt, for everything that makes power.</summary>
        public static void Output(Rect r, float now, float most)
        {
            float wide = r.width / Scale;
            bool on = now > 0.5f;
            Picture(At(r, 0, 4, 26, 40), PanelArt.Bolt, most > 0f ? Mathf.Max(now / most, on ? 0.12f : 0f) : 0f, on);
            TextToFit(At(r, 36, 2, wide - 36, 44), Watts(now), 27, on ? Ink : Muted, -1, true);
            Bar(At(r, 0, 56, wide, 10), most > 0f ? now / most : 0f);
            if (now < most * 0.98f) Text(At(r, 0, 70, wide, 20), Watts(most), 13, Muted, 1);   // what it could make
            if (Over(r)) ContainerUI.Hint($"Makes {now:0} of at most {most:0} W");
        }

        /// <summary>A faint picture of what belongs in an empty slot, with its name when the mouse is on it.</summary>
        public static void Ghost(Rect slot, ItemStack st, ushort id, string hint = null)
        {
            if (!st.IsEmpty) return;
            var keep = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, 0.24f * keep.a);
            Icon(Inset(slot, 7), id);
            GUI.color = keep;
            if (Over(slot)) ContainerUI.Hint(hint ?? ItemInfo.Name(id));
        }

        /// <summary>A red ring that breathes: here is what stops the machine.</summary>
        public static void Stuck(Rect r, string hint)
        {
            Glass.Ring(r, Glass.A(Red, 0.35f + 0.65f * Pulse(5f)), 2.4f * Scale, Mathf.Min(9f * Scale, r.height * 0.24f));
            if (Over(r)) ContainerUI.Hint(hint);
        }

        /// <summary>A glass tank with what is in it, and marks at every quarter.</summary>
        public static void Tank(Rect r, BlockType fluid, float amount, float capacity)
        {
            float radius = 9f * Scale, fraction = capacity > 0f ? Mathf.Clamp01(amount / capacity) : 0f;
            Glass.Box(r, new Color(0f, 0.05f, 0.10f, 0.66f), radius);
            var well = Inset(r, 4);
            if (fraction > 0f && amount > 0f)
            {
                bool oil = fluid == BlockType.Oil, rubber = fluid == BlockType.LiquidRubber, lava = fluid == BlockType.Lava;
                var body = oil ? Hex(0x1d1926) : rubber ? Hex(0xd9cda6) : lava ? Hex(0xd8481c) : Hex(0x2f7fb8);
                var top = oil ? Gold : rubber ? Hex(0xf7f1da) : lava ? Hex(0xffc14d) : Hex(0x9be3f5);
                float h = Mathf.Max(3f * Scale, well.height * fraction);
                var liquid = new Rect(well.x, well.yMax - h, well.width, h);
                Glass.Box(liquid, body, 6f * Scale);
                Glass.Box(new Rect(liquid.x, liquid.y, liquid.width, Mathf.Min(h, 3f * Scale)), top, 1.5f * Scale);
            }
            for (int i = 1; i < 4; i++)
                Fill(new Rect(r.xMax - (i == 2 ? 18 : 12) * Scale, r.y + r.height * i / 4f, (i == 2 ? 14 : 8) * Scale, Mathf.Max(1f, 1.5f * Scale)), new Color(0.8f, 0.94f, 1f, 0.5f));
            Glass.Box(new Rect(r.x + 5 * Scale, r.y + 6 * Scale, 3 * Scale, r.height - 12 * Scale), new Color(1f, 1f, 1f, 0.13f), 1.5f * Scale);   // light on the glass
            Glass.Ring(r, new Color(0.62f, 0.86f, 1f, 0.42f), Mathf.Max(1f, 1.4f * Scale), radius);
            if (Over(r)) ContainerUI.Hint($"{(amount > 0f && fluid != BlockType.Air ? ItemInfo.Name((ushort)fluid) : "Empty")}\n{Mathf.RoundToInt(amount)} / {Mathf.RoundToInt(capacity)} L");
        }

        /// <summary>
        /// A battery: the big picture with the energy in it, and what flows in or out beside it. For battery boxes and charging tables.
        /// </summary>
        public static void Battery(Rect r, BlockEntity m, string hint)
        {
            float full = Machines.CapacityWh(m);
            var picture = Picture(At(r, 0, 0, 250, 108), PanelArt.Cells, full > 0f ? m.Energy / full : 0f, m.PowerW > 0.05f);
            Text(At(r, 0, 112, 250, 28), $"{m.Energy:0} / {full:0} Wh", 19, Ink, 0, true);
            if (Over(picture)) ContainerUI.Hint(hint);
            // In: the marks run towards the battery; out: away from it.
            bool into = m.PowerW > 0.05f, outOf = m.PowerW < -0.05f;
            for (int i = 0; i < 3; i++)
            {
                float step = Mathf.Repeat(Time.unscaledTime * 1.8f, 3f);
                int on = into ? 2 - (int)step : (int)step;
                var c = into || outOf ? PanelArt.Ember(i == on ? 1f : 0.45f) : new Color(0.60f, 0.82f, 0.96f, 0.22f);
                Chevron(At(r, 266 + i * 22, 36, 18, 28), c, into);
            }
            TextToFit(At(r, 258, 72, 82, 24), Watts(Mathf.Abs(m.PowerW)), 16, into || outOf ? Ink : Muted, 0, true);
            if (Over(At(r, 258, 30, 82, 68))) ContainerUI.Hint((into ? "Charging" : outOf ? "Giving power" : "Resting") + $"\nAt most {Machines.RateW(m.Type):0} W in or out");
        }

        /// <summary>A pixel arrow head, to the left or to the right.</summary>
        static void Chevron(Rect r, Color c, bool left)
        {
            float p = Mathf.Max(1f, Mathf.Round(r.height / 9f));
            for (int i = 0; i < 9; i++)
            {
                int d = i < 5 ? i : 8 - i;
                Fill(new Rect(Mathf.Round(left ? r.center.x + (1 - d) * p : r.center.x + (d - 3) * p), Mathf.Round(r.y) + i * p, 2f * p, p), c);
            }
        }
    }
}
