using System;
using UnityEngine;

namespace Autonomia
{
    public enum SfxMat { Stone, Wood, Dirt, Grass, Sand, Snow, Glass, Metal, Leaves, Water, SoftStone, Clay, Ore }
    public enum SfxKind { Step, Hit, Break, Place }

    /// <summary>One-off sounds that are not tied to a material.</summary>
    public enum SfxId
    {
        Pickup, Click, InvOpen, InvClose, HotbarTick, Eat, Hurt, Death, ToolBreak, Craft, Land, LandHard, Splash, Jump,
        TreeFall, GoblinHurt, GoblinDie, GoblinGrowl, ChickenCluck, ChickenHurt, Drink,
    }

    /// <summary>
    /// Makes every sound of the game in code (the project holds no audio files): a click on top for the
    /// moment of impact, a low thump for weight, filtered noise for the material, and ringing tones for wood,
    /// glass and metal. Each call makes a slightly different variant, so nothing sounds the same twice.
    /// </summary>
    public static class SoundLib
    {
        public const int Rate = 44100;

        // ------------------------------------------------------------------ a little synth

        public sealed class Wave
        {
            public readonly float[] D;
            readonly System.Random r;

            public Wave(float seconds, int seed)
            {
                D = new float[Mathf.Max(16, (int)(seconds * Rate))];
                r = new System.Random(seed);
            }

            public float Rnd(float a, float b) => a + (b - a) * (float)r.NextDouble();
            public float Noise() => (float)(r.NextDouble() * 2.0 - 1.0);
            static float Coef(float hz) => 1f - Mathf.Exp(-2f * Mathf.PI * hz / Rate);

            /// <summary>Band-limited noise that fades out: lp and hp are the cutoffs in Hz (hp 0 = none).</summary>
            public void NoiseBurst(float t, float len, float gain, float lp, float hp, float decay)
            {
                int s = (int)(t * Rate), n = (int)(len * Rate);
                float a1 = Coef(lp), a2 = hp > 0f ? Coef(hp) : 0f, l = 0f, l2 = 0f, h = 0f;
                int attack = Mathf.Max(1, (int)(0.0012f * Rate));
                for (int i = 0; i < n && s + i < D.Length; i++)
                {
                    float x = Noise();
                    l += a1 * (x - l);
                    l2 += a1 * (l - l2);                       // two poles: a steeper, less hissy top end
                    float y = l2;
                    if (hp > 0f) { h += a2 * (y - h); y -= h; }
                    float env = Mathf.Exp(-(float)i / Rate * decay) * Mathf.Min(1f, (float)i / attack);
                    D[s + i] += y * gain * env * 2.2f;
                }
            }

            /// <summary>A ringing tone that fades out (wood knock, glass ping, metal clank).</summary>
            public void Tone(float t, float hz, float gain, float decay)
            {
                int s = (int)(t * Rate);
                float ph = 0f, w = 2f * Mathf.PI * hz / Rate;
                for (int i = 0; s + i < D.Length; i++)
                {
                    float time = (float)i / Rate;
                    float env = Mathf.Exp(-time * decay);
                    if (env < 0.002f) break;
                    D[s + i] += Mathf.Sin(ph) * gain * env * Mathf.Min(1f, i / 24f);
                    ph += w;
                }
            }

            /// <summary>A sine that starts at f0 and falls (or rises) to f1: the weight of an impact.</summary>
            public void Thump(float t, float f0, float f1, float gain, float decay)
            {
                int s = (int)(t * Rate);
                float ph = 0f;
                for (int i = 0; s + i < D.Length; i++)
                {
                    float time = (float)i / Rate;
                    float env = Mathf.Exp(-time * decay);
                    if (env < 0.002f) break;
                    float f = f1 + (f0 - f1) * Mathf.Exp(-time * 38f);
                    D[s + i] += Mathf.Sin(ph) * gain * env * Mathf.Min(1f, i / 18f);
                    ph += 2f * Mathf.PI * f / Rate;
                }
            }

            /// <summary>A tone that glides between two pitches (bubbles, chirps, voices).</summary>
            public void Glide(float t, float f0, float f1, float dur, float gain, float decay, float saw = 0f)
            {
                int s = (int)(t * Rate), n = (int)(dur * Rate);
                float ph = 0f;
                for (int i = 0; i < n && s + i < D.Length; i++)
                {
                    float u = (float)i / n;
                    float f = Mathf.Lerp(f0, f1, u);
                    float env = Mathf.Exp(-(float)i / Rate * decay) * Mathf.Min(1f, i / 40f) * Mathf.Min(1f, (n - i) / 120f);
                    float sine = Mathf.Sin(ph);
                    float sawv = ((ph / (2f * Mathf.PI)) % 1f) * 2f - 1f;
                    D[s + i] += Mathf.Lerp(sine, sawv, saw) * gain * env;
                    ph += 2f * Mathf.PI * f / Rate;
                }
            }

            /// <summary>The very short tick that makes an impact feel sharp.</summary>
            public void Click(float t, float gain, float hp = 2500f) => NoiseBurst(t, 0.006f, gain, 12000f, hp, 400f);

            public AudioClip Finish(string name, float peak = 0.9f, float drive = 1.6f)
            {
                float max = 0.0001f;
                for (int i = 0; i < D.Length; i++) max = Mathf.Max(max, Mathf.Abs(D[i]));
                float k = 1f / max;
                int fade = Mathf.Min(D.Length / 4, (int)(0.006f * Rate));
                float norm = (float)Math.Tanh(drive);
                for (int i = 0; i < D.Length; i++)
                {
                    float v = (float)Math.Tanh(D[i] * k * drive) / norm * peak;
                    int fromEnd = D.Length - 1 - i;
                    if (fromEnd < fade) v *= (float)fromEnd / fade;
                    D[i] = v;
                }
                var clip = AudioClip.Create(name, D.Length, 1, Rate, false);
                clip.SetData(D, 0);
                return clip;
            }
        }

        static int Seed(int a, int b, int c) => unchecked((a * 73856093) ^ (b * 19349663) ^ (c * 83492791) ^ 0x2545F491);

        // ------------------------------------------------------------------ materials

        public static AudioClip Make(SfxMat mat, SfxKind kind, int variant)
        {
            bool broken = kind == SfxKind.Break, foot = kind == SfxKind.Step;
            var w = new Wave(broken ? .48f : .23f, Seed((int)mat, (int)kind, variant));
            switch (mat)
            {
                case SfxMat.Snow: Snow(w, kind); break;
                case SfxMat.Leaves: Leaves(w, kind); break;
                case SfxMat.Water: Water(w, kind); break;
                // Body weight, friction band, fragment count and short hollow resonance.
                case SfxMat.Wood: Contact(w,kind,145,1450,5,355); break;
                case SfxMat.Dirt: Contact(w,kind,93,920,7,0); break;
                case SfxMat.Grass: Contact(w,kind,88,2250,12,0); break;
                case SfxMat.Sand: Contact(w,kind,68,1780,19,0); break;
                case SfxMat.Clay: Contact(w,kind,108,590,4,0); break;
                case SfxMat.SoftStone: Contact(w,kind,125,1240,11,220); break;
                case SfxMat.Ore: Contact(w,kind,162,2100,7,610); break;
                case SfxMat.Metal: Contact(w,kind,198,1580,3,480); break;
                case SfxMat.Glass: Contact(w,kind,215,2820,12,950); break;
                default: Contact(w,kind,137,1900,8,290); break;
            }
            float peak = foot ? .39f : broken ? .71f : kind == SfxKind.Place ? .54f : .48f;
            return w.Finish(mat + "_" + kind + "_" + variant, peak, .68f);
        }

        // A damped contact followed by surface friction. A step rolls onto the toe,
        // a strike stops short and a fracture scatters increasingly quiet debris.
        static void Contact(Wave w, SfxKind kind, float body, float band, int grit, float hollow)
        {
            bool foot = kind == SfxKind.Step, broken = kind == SfxKind.Break;
            bool loose = hollow == 0;
            float weight = w.Rnd(.92f,1.08f) * (foot ? .78f : kind == SfxKind.Place ? .85f : 1f);
            float cutoff = band*w.Rnd(.86f,1.1f)*(foot ? .74f : 1f);
            float tail = broken ? .36f : .19f;
            float contact = w.Rnd(.004f,.012f);
            w.NoiseBurst(0,tail,.64f,body*3,45,broken ? 17 : 30);
            w.Thump(contact,body*weight,body*.55f*weight,loose ? .085f : .21f,foot ? 44 : 52);
            w.NoiseBurst(contact,tail,loose ? .58f : .36f,cutoff,body,loose ? 23 : 52);
            if (!loose)
            {
                w.Tone(contact,hollow*weight,foot ? .035f : .10f,broken ? 35 : 59);
                w.NoiseBurst(contact+.003f,.075f,.38f,cutoff*1.35f,cutoff*.48f,78);
            }
            if (foot)
            {
                float toe = w.Rnd(.052f,.092f);
                w.NoiseBurst(toe,.125f,.34f,cutoff,120,28);
                w.NoiseBurst(toe+.01f,.09f,.23f,body*3,35,39);
            }
            if (kind == SfxKind.Place)
                w.NoiseBurst(.039f,.13f,.36f,650,55,33);
            int particles = broken ? grit+3 : loose ? grit/2 : 2;
            for (int i=0;i<particles;i++)
            {
                float t = (i+w.Rnd(.2f,1f))/particles;
                float at = contact+t*(broken ? .308f : foot ? .118f : .069f);
                float gain = (1f-.76f*t)*w.Rnd(.18f,.42f);
                w.NoiseBurst(at,.088f,gain,cutoff*w.Rnd(.62f,1.45f),body*1.7f,w.Rnd(36,85));
                if (broken && !loose)
                    w.Thump(at,body*w.Rnd(1.4f,2.4f),body,gain*.32f,61);
            }
        }

        static void Snow(Wave w, SfxKind k)
        {
            int n = k == SfxKind.Break ? 8 : 3;
            for (int i = 0; i < n; i++)
            {
                float t = i * (k == SfxKind.Break ? 0.035f : 0.022f) + w.Rnd(0f, 0.01f);
                w.NoiseBurst(t, 0.05f, w.Rnd(0.5f, 0.9f), w.Rnd(2100, 3250), 630, 55);
            }
            w.Thump(0, 90, 60, k == SfxKind.Step ? 0.2f : 0.55f, 35);
        }

        static void Leaves(Wave w, SfxKind k)
        {
            float len = k == SfxKind.Break ? 0.45f : 0.2f;
            w.NoiseBurst(0, len, 0.7f, w.Rnd(2250, 3380), 580, k == SfxKind.Break ? 8f : 16f);
            int n = k == SfxKind.Break ? 9 : 3;
            for (int i = 0; i < n; i++) w.NoiseBurst(w.Rnd(0f, len), 0.025f, w.Rnd(0.2f, 0.6f), 3460, 850, 75);
            w.Thump(0, 85, 60, 0.15f, 60);
        }

        static void Water(Wave w, SfxKind k)
        {
            float scale = k == SfxKind.Step ? 0.6f : 1f;
            w.NoiseBurst(0, 0.28f, 0.7f * scale, w.Rnd(2600, 3200), 350, 13);
            for (int i = 0; i < 3; i++)
            {
                float t = w.Rnd(0.01f, 0.18f), f = w.Rnd(280, 520);
                w.Glide(t, f, f * w.Rnd(2.2f, 3f), 0.07f, 0.25f * scale, 25);   // bubbles pop upward
            }
            w.Thump(0, 120, 70, 0.4f * scale, 24);
        }

        // ------------------------------------------------------------------ single sounds

        public static AudioClip Make(SfxId id, int variant)
        {
            float len = id == SfxId.TreeFall ? 1.9f : id == SfxId.Death ? 0.9f : id == SfxId.Eat ? 0.5f : 0.45f;
            var w = new Wave(len, Seed(1000 + (int)id, 7, variant));
            switch (id)
            {
                case SfxId.Pickup:
                    w.NoiseBurst(0,.15f,.52f,1280,85,29);
                    w.Thump(.012f,w.Rnd(185,225),119,.27f,44);
                    w.NoiseBurst(.041f,.12f,.29f,1750,280,42);
                    break;
                case SfxId.Click:
                case SfxId.HotbarTick:
                    w.NoiseBurst(0,.071f,.51f,id == SfxId.Click ? 1350 : 920,135,84);
                    w.Thump(.002f,w.Rnd(235,280),125,.16f,87);
                    break;
                case SfxId.InvOpen:
                    w.NoiseBurst(0, 0.14f, 0.5f, 4200, 500, 20);     // a pack opening: cloth and a wooden tap
                    w.Thump(0.02f, 170, 110, 0.5f, 40);
                    w.Tone(0.02f, 420, 0.2f, 50);
                    break;
                case SfxId.InvClose:
                    w.NoiseBurst(0, 0.12f, 0.45f, 3800, 500, 24);
                    w.Thump(0.05f, 150, 95, 0.5f, 45);
                    break;
                case SfxId.Eat:
                    for (int i = 0; i < 3; i++)
                    {
                        float t = i * 0.13f;
                        w.NoiseBurst(t, 0.07f, 0.9f, w.Rnd(1620, 2270), 380, 38);
                        w.Thump(t, 140, 90, 0.5f, 45);
                        w.NoiseBurst(t, .031f, .29f, 2450, 780, 90);
                    }
                    break;
                case SfxId.Drink:
                    for (int i = 0; i < 3; i++) w.Glide(i * 0.12f, 300, 700, 0.07f, 0.5f, 30);
                    break;
                case SfxId.Hurt:
                    w.Thump(0, 170, 80, 1f, 14);
                    w.NoiseBurst(0, 0.12f, 0.7f, 2200, 300, 30);
                    w.Glide(0.01f, w.Rnd(210, 250), 130, 0.2f, 0.5f, 11, 0.5f);   // a short "oof"
                    break;
                case SfxId.Death:
                    w.Glide(0, 240, 70, 0.8f, 0.7f, 3.5f, 0.45f);
                    w.Thump(0, 160, 50, 1f, 6);
                    w.NoiseBurst(0, 0.4f, 0.4f, 1800, 200, 8);
                    break;
                case SfxId.ToolBreak:
                    Contact(w,SfxKind.Break,175,2060,7,510);
                    break;
                case SfxId.Craft:
                    Contact(w,SfxKind.Place,152,1120,3,310);
                    w.NoiseBurst(.085f,.115f,.37f,1650,180,34);
                    break;
                case SfxId.Land:
                    w.Thump(0, 120, 55, 1f, 24);
                    w.NoiseBurst(0, 0.1f, 0.7f, 1500, 100, 35);
                    break;
                case SfxId.LandHard:
                    w.Thump(0, 100, 40, 1.2f, 14);
                    w.NoiseBurst(0, 0.2f, 0.9f, 2500, 100, 16);
                    w.Click(0, 0.6f, 1500f);
                    break;
                case SfxId.Splash:
                    w.NoiseBurst(0, 0.4f, 0.9f, 3000, 300, 9);
                    for (int i = 0; i < 5; i++) { float t = w.Rnd(0.02f, 0.25f), f = w.Rnd(250, 500); w.Glide(t, f, f * 2.6f, 0.08f, 0.3f, 22); }
                    w.Thump(0, 110, 55, 0.9f, 16);
                    break;
                case SfxId.Jump:
                    w.NoiseBurst(0, 0.1f, 0.5f, 2500, 300, 28);
                    w.Thump(0, 110, 80, 0.3f, 50);
                    break;
                case SfxId.TreeFall:
                    {
                        // creaking, a rush of leaves, then a heavy thud
                        for (int i = 0; i < 6; i++) { float t = i * 0.13f; w.Glide(t, w.Rnd(180, 260), w.Rnd(110, 170), 0.12f, 0.4f, 12, 0.7f); w.Click(t, 0.4f, 1200f); }
                        w.NoiseBurst(0.2f, 0.9f, 0.55f, 6500, 1800, 3.5f);
                        for (int i = 0; i < 14; i++) w.NoiseBurst(w.Rnd(0.3f, 1.1f), 0.03f, w.Rnd(0.15f, 0.4f), 8000, 3000, 70);
                        w.Thump(1.15f, 95, 38, 1.3f, 8);
                        w.NoiseBurst(1.15f, 0.4f, 0.9f, 1800, 100, 8);
                        w.Click(1.15f, 0.8f, 1000f);
                        break;
                    }
                case SfxId.GoblinHurt:
                    w.Glide(0, w.Rnd(330, 380), 180, 0.22f, 0.7f, 9, 0.8f);
                    w.Glide(0, w.Rnd(660, 760), 360, 0.2f, 0.25f, 11, 0.6f);
                    w.NoiseBurst(0, 0.15f, 0.25f, 3000, 600, 25);
                    break;
                case SfxId.GoblinDie:
                    w.Glide(0, 340, 90, 0.7f, 0.7f, 3.5f, 0.8f);
                    w.Glide(0, 680, 180, 0.6f, 0.2f, 4f, 0.6f);
                    w.Thump(0.55f, 100, 45, 0.7f, 10);
                    break;
                case SfxId.GoblinGrowl:
                    {
                        float f = w.Rnd(110, 150);
                        w.Glide(0, f, f * 0.8f, 0.45f, 0.7f, 4f, 0.9f);
                        w.NoiseBurst(0, 0.4f, 0.22f, 1500, 200, 5);
                        break;
                    }
                case SfxId.ChickenCluck:
                    for (int i = 0; i < 2 + variant % 2; i++)
                    {
                        float t = i * 0.1f, f = w.Rnd(650, 800);
                        w.Glide(t, f, f * 1.35f, 0.06f, 0.6f, 20, 0.35f);
                        w.Glide(t + 0.05f, f * 1.35f, f * 0.9f, 0.05f, 0.45f, 22, 0.35f);
                    }
                    break;
                default: // ChickenHurt
                    w.Glide(0, 900, 1500, 0.1f, 0.6f, 14, 0.6f);
                    w.Glide(0.09f, 1500, 800, 0.14f, 0.55f, 12, 0.6f);
                    w.NoiseBurst(0, 0.12f, 0.2f, 5000, 1500, 30);
                    break;
            }
            return w.Finish(id + "_" + variant, .69f, .82f);
        }

        // ------------------------------------------------------------------ machine loops

        public enum LoopKind { Furnace, Generator, Electric, Pump, Drill }

        /// <summary>A loop that joins up with itself (no click when it repeats).</summary>
        public static AudioClip MakeLoop(LoopKind kind)
        {
            const float seconds = 1.0f, fade = 0.12f;
            int n = (int)(seconds * Rate), fn = (int)(fade * Rate);
            var wn = new Wave(seconds + fade, 4242 + (int)kind);   // noise layer, crossfaded
            var tone = new float[n];                               // tonal layer: whole cycles per second, so it loops by itself

            switch (kind)
            {
                case LoopKind.Furnace:
                    wn.NoiseBurst(0, seconds + fade, 0.55f, 380, 40, 0f);                       // the roar of the fire
                    for (int i = 0; i < 26; i++)                                               // crackles and pops
                    {
                        float t = wn.Rnd(0f, seconds + fade - 0.05f);
                        wn.NoiseBurst(t, wn.Rnd(0.006f, 0.02f), wn.Rnd(0.15f, 0.7f), wn.Rnd(3500, 9000), 1500, 90);
                        if (wn.Rnd(0, 1) < 0.25f) wn.Tone(t, wn.Rnd(1800, 4200), 0.07f, 200);
                    }
                    break;
                case LoopKind.Generator:
                    wn.NoiseBurst(0, seconds + fade, 0.35f, 260, 30, 0f);
                    for (int h = 1; h <= 9; h++)
                        for (int i = 0; i < n; i++)
                        {
                            float p = (float)i / Rate;
                            float am = 0.7f + 0.3f * Mathf.Sin(2f * Mathf.PI * 12f * p);          // the engine putt, 12 times a second
                            tone[i] += Mathf.Sin(2f * Mathf.PI * 48f * h * p) / h * am * (h > 5 ? 0.6f : 1f);
                        }
                    break;
                case LoopKind.Electric:
                    wn.NoiseBurst(0, seconds + fade, 0.12f, 900, 200, 0f);
                    for (int i = 0; i < n; i++)
                    {
                        float p = (float)i / Rate;
                        tone[i] = Mathf.Sin(2f * Mathf.PI * 100f * p) * 0.8f + Mathf.Sin(2f * Mathf.PI * 200f * p) * 0.35f
                                + Mathf.Sin(2f * Mathf.PI * 300f * p) * 0.18f + Mathf.Sin(2f * Mathf.PI * 3000f * p) * 0.02f;
                    }
                    break;
                case LoopKind.Drill:
                    wn.NoiseBurst(0, seconds + fade, 0.25f, 2600, 200, 0f);                  // air and metal
                    for (int i = 0; i < n; i++)
                    {
                        float p = (float)i / Rate;
                        float chatter = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * 30f * p);   // the gearbox
                        float buzz = 0f;
                        for (int h = 1; h <= 8; h++) buzz += Mathf.Sin(2f * Mathf.PI * 110f * h * p) / h;
                        tone[i] = buzz * chatter * 0.8f + Mathf.Sin(2f * Mathf.PI * 880f * p) * 0.25f + Mathf.Sin(2f * Mathf.PI * 1320f * p) * 0.1f;
                    }
                    break;
                default: // Pump
                    wn.NoiseBurst(0, seconds + fade, 0.15f, 1400, 300, 0f);
                    for (int i = 0; i < n; i++)
                    {
                        float p = (float)i / Rate;
                        float am = 0.65f + 0.35f * Mathf.Sin(2f * Mathf.PI * 7f * p);
                        tone[i] = (Mathf.Sin(2f * Mathf.PI * 164f * p) + 0.5f * Mathf.Sin(2f * Mathf.PI * 328f * p) + 0.25f * Mathf.Sin(2f * Mathf.PI * 492f * p)) * am;
                    }
                    break;
            }

            var d = new float[n];
            float toneGain = kind == LoopKind.Furnace ? 0f : kind == LoopKind.Generator ? 0.35f : kind == LoopKind.Drill ? 0.6f : 0.3f;
            for (int i = 0; i < n; i++)
            {
                float a = wn.D[i];
                if (i < fn) { float u = (float)i / fn; a = a * u + wn.D[n + i] * (1f - u); }   // tail fades into the head
                d[i] = a + tone[i] * toneGain;
            }
            float max = 0.0001f;
            for (int i = 0; i < n; i++) max = Mathf.Max(max, Mathf.Abs(d[i]));
            float peak = kind == LoopKind.Furnace ? 0.8f : 0.6f;
            for (int i = 0; i < n; i++) d[i] = d[i] / max * peak;
            var clip = AudioClip.Create("Loop_" + kind, n, 1, Rate, false);
            clip.SetData(d, 0);
            return clip;
        }
    }
}
