using System;
using UnityEngine;

namespace Autonomia
{
    public enum SfxMat { Stone, Wood, Dirt, Grass, Sand, Snow, Glass, Metal, Leaves, Water }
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
            var w = new Wave(kind == SfxKind.Break ? 0.7f : 0.34f, Seed((int)mat, (int)kind, variant));
            switch (mat)
            {
                case SfxMat.Stone: Stone(w, kind); break;
                case SfxMat.Wood: Wood(w, kind); break;
                case SfxMat.Dirt: Dirt(w, kind); break;
                case SfxMat.Grass: Grass(w, kind); break;
                case SfxMat.Sand: Sand(w, kind); break;
                case SfxMat.Snow: Snow(w, kind); break;
                case SfxMat.Glass: Glass(w, kind); break;
                case SfxMat.Metal: Metal(w, kind); break;
                case SfxMat.Leaves: Leaves(w, kind); break;
                default: Water(w, kind); break;
            }
            return w.Finish(mat + "_" + kind + "_" + variant, kind == SfxKind.Step ? 0.55f : 0.9f);
        }

        static void Stone(Wave w, SfxKind k)
        {
            switch (k)
            {
                case SfxKind.Step:
                    w.Thump(0, w.Rnd(110, 140), 65, 0.6f, 55);
                    w.NoiseBurst(0, 0.06f, 0.6f, w.Rnd(2800, 3600), 500, 70);
                    w.Click(0, 0.35f);
                    break;
                case SfxKind.Hit:
                case SfxKind.Place:
                    w.Thump(0, w.Rnd(150, 190), 70, 1.0f, 30);
                    w.NoiseBurst(0, 0.1f, 0.8f, w.Rnd(3500, 5000), 300, 42);
                    w.Tone(0, w.Rnd(900, 1300), 0.22f, 60);
                    w.Tone(0, w.Rnd(1900, 2600), 0.1f, 90);
                    w.Click(0, 0.8f);
                    if (k == SfxKind.Place) w.Thump(0.004f, 95, 55, 0.7f, 25);
                    break;
                default:
                    w.Thump(0, w.Rnd(110, 140), 48, 1.1f, 15);
                    w.NoiseBurst(0, 0.28f, 0.9f, w.Rnd(4000, 5200), 250, 13);
                    w.Click(0, 1f, 1800f);
                    int grains = 6 + (int)w.Rnd(0, 4);
                    for (int i = 0; i < grains; i++)
                    {
                        float t = w.Rnd(0.02f, 0.32f);
                        w.NoiseBurst(t, 0.035f, w.Rnd(0.25f, 0.6f), w.Rnd(2500, 6000), 800, 65);
                        w.Tone(t, w.Rnd(1200, 3200), 0.1f, 130);
                    }
                    break;
            }
        }

        static void Wood(Wave w, SfxKind k)
        {
            switch (k)
            {
                case SfxKind.Step:
                    w.Thump(0, w.Rnd(160, 200), 110, 0.5f, 55);
                    w.Tone(0, w.Rnd(380, 450), 0.3f, 52);
                    w.NoiseBurst(0, 0.025f, 0.4f, 2500, 700, 120);
                    break;
                case SfxKind.Hit:
                case SfxKind.Place:
                    w.Thump(0, w.Rnd(200, 240), 115, 0.7f, 34);
                    w.Tone(0, w.Rnd(360, 430), 0.55f, 36);     // the hollow knock
                    w.Tone(0, w.Rnd(720, 840), 0.3f, 52);
                    w.Tone(0, w.Rnd(1250, 1500), 0.12f, 80);
                    w.NoiseBurst(0, 0.03f, 0.55f, 2600, 600, 110);
                    w.Click(0, 0.7f, 1800f);
                    break;
                default:
                    w.NoiseBurst(0, 0.08f, 1f, 7000, 1100, 38);    // the crack
                    w.Thump(0, w.Rnd(170, 210), 85, 0.9f, 20);
                    w.Tone(0.004f, w.Rnd(320, 380), 0.5f, 22);
                    w.Tone(0.004f, w.Rnd(690, 790), 0.3f, 30);
                    for (int i = 0; i < 6; i++)                    // splinters
                    {
                        float t = w.Rnd(0.03f, 0.3f);
                        w.NoiseBurst(t, 0.02f, w.Rnd(0.2f, 0.5f), w.Rnd(3000, 6500), 1500, 140);
                        w.Tone(t, w.Rnd(500, 1500), 0.12f, 110);
                    }
                    break;
            }
        }

        static void Dirt(Wave w, SfxKind k)
        {
            switch (k)
            {
                case SfxKind.Step:
                    w.NoiseBurst(0, 0.1f, 0.7f, w.Rnd(900, 1300), 80, 42);
                    w.Thump(0, 95, 60, 0.45f, 60);
                    break;
                case SfxKind.Hit:
                case SfxKind.Place:
                    w.Thump(0, w.Rnd(100, 130), 58, 1.0f, 26);
                    w.NoiseBurst(0, 0.12f, 0.8f, w.Rnd(1000, 1600), 80, 30);
                    w.Click(0, 0.25f, 800f);
                    break;
                default:
                    w.Thump(0, 100, 45, 1f, 14);
                    w.NoiseBurst(0, 0.32f, 0.9f, 1800, 90, 10);
                    for (int i = 0; i < 6; i++) w.NoiseBurst(w.Rnd(0.03f, 0.3f), 0.04f, w.Rnd(0.2f, 0.45f), w.Rnd(900, 1800), 100, 60);
                    break;
            }
        }

        static void Grass(Wave w, SfxKind k)
        {
            switch (k)
            {
                case SfxKind.Step:
                    w.NoiseBurst(0, 0.14f, 0.7f, w.Rnd(6000, 7500), 2000, 28);
                    w.Thump(0, 90, 65, 0.22f, 60);
                    break;
                case SfxKind.Hit:
                case SfxKind.Place:
                    w.Thump(0, w.Rnd(100, 120), 60, 0.55f, 30);
                    w.NoiseBurst(0, 0.16f, 0.8f, 6500, 1800, 24);
                    w.NoiseBurst(0, 0.1f, 0.5f, 1200, 80, 40);
                    break;
                default:
                    w.Thump(0, 100, 50, 0.7f, 18);
                    w.NoiseBurst(0, 0.35f, 0.9f, 6500, 1500, 11);
                    for (int i = 0; i < 5; i++) w.NoiseBurst(w.Rnd(0.03f, 0.3f), 0.05f, w.Rnd(0.2f, 0.4f), 7000, 2500, 50);
                    break;
            }
        }

        static void Sand(Wave w, SfxKind k)
        {
            float len = k == SfxKind.Break ? 0.4f : 0.16f;
            w.NoiseBurst(0, len, 0.8f, w.Rnd(4500, 5600), 1200, k == SfxKind.Break ? 9f : 22f);
            w.Thump(0, 85, 58, k == SfxKind.Step ? 0.25f : 0.7f, 30);
            if (k == SfxKind.Break) for (int i = 0; i < 5; i++) w.NoiseBurst(w.Rnd(0.03f, 0.3f), 0.04f, 0.3f, 5500, 1500, 60);
        }

        static void Snow(Wave w, SfxKind k)
        {
            int n = k == SfxKind.Break ? 8 : 3;
            for (int i = 0; i < n; i++)
            {
                float t = i * (k == SfxKind.Break ? 0.035f : 0.022f) + w.Rnd(0f, 0.01f);
                w.NoiseBurst(t, 0.05f, w.Rnd(0.5f, 0.9f), w.Rnd(7500, 10000), 3200, 55);
            }
            w.Thump(0, 90, 60, k == SfxKind.Step ? 0.2f : 0.55f, 35);
        }

        static void Glass(Wave w, SfxKind k)
        {
            float f = w.Rnd(2300, 2900);
            switch (k)
            {
                case SfxKind.Step:
                    w.Tone(0, f * 1.2f, 0.35f, 60);
                    w.Click(0, 0.5f, 4000f);
                    break;
                case SfxKind.Hit:
                case SfxKind.Place:
                    w.Tone(0, f, 0.55f, 26);
                    w.Tone(0, f * 1.55f, 0.35f, 38);
                    w.Tone(0, f * 2.25f, 0.2f, 55);
                    w.Click(0, 0.8f, 4000f);
                    w.Thump(0, 220, 150, 0.2f, 60);
                    break;
                default:
                    for (int i = 0; i < 18; i++)
                    {
                        float t = w.Rnd(0f, 0.45f) * w.Rnd(0.3f, 1f);
                        float g = w.Rnd(0.2f, 0.7f);
                        w.NoiseBurst(t, 0.025f, g, 11000, 2500, 150);
                        w.Tone(t, w.Rnd(2500, 7200), g * 0.4f, w.Rnd(45, 120));
                    }
                    w.Click(0, 1f, 3000f);
                    w.Tone(0, f, 0.4f, 18);
                    break;
            }
        }

        static void Metal(Wave w, SfxKind k)
        {
            float f = w.Rnd(480, 560);
            float soft = k == SfxKind.Step ? 0.45f : 1f;
            w.Tone(0, f, 0.5f * soft, 14);
            w.Tone(0, f * 2.34f, 0.4f * soft, 18);
            w.Tone(0, f * 3.9f, 0.3f * soft, 26);
            w.Tone(0, f * 5.5f, 0.18f * soft, 34);
            w.Thump(0, 200, 95, 0.55f * soft, 45);
            w.Click(0, 0.8f * soft, 3000f);
            if (k == SfxKind.Break)
            {
                for (int i = 0; i < 5; i++)
                {
                    float t = w.Rnd(0.05f, 0.4f);
                    w.Tone(t, w.Rnd(700, 3000), 0.18f, w.Rnd(14, 30));
                    w.Click(t, 0.3f);
                }
                w.Thump(0, 130, 50, 0.9f, 14);
            }
        }

        static void Leaves(Wave w, SfxKind k)
        {
            float len = k == SfxKind.Break ? 0.45f : 0.2f;
            w.NoiseBurst(0, len, 0.7f, w.Rnd(7000, 8500), 2500, k == SfxKind.Break ? 8f : 16f);
            int n = k == SfxKind.Break ? 9 : 3;
            for (int i = 0; i < n; i++) w.NoiseBurst(w.Rnd(0f, len), 0.025f, w.Rnd(0.2f, 0.6f), 9000, 3500, 90);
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
                    {
                        // a bright rising "pop": it should feel like a small reward
                        float f = w.Rnd(620, 700);
                        w.Glide(0, f, f * 1.9f, 0.075f, 0.8f, 28);
                        w.Tone(0.012f, f * 3f, 0.18f, 60);
                        w.Click(0, 0.5f, 3500f);
                        break;
                    }
                case SfxId.Click:
                    w.Tone(0, 1900, 0.4f, 90);
                    w.Click(0, 0.6f, 3000f);
                    break;
                case SfxId.HotbarTick:
                    w.Tone(0, 1500, 0.3f, 120);
                    w.Click(0, 0.4f, 3500f);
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
                        w.NoiseBurst(t, 0.07f, 0.9f, w.Rnd(2200, 3000), 500, 38);
                        w.Thump(t, 140, 90, 0.5f, 45);
                        w.Click(t, 0.6f, 2000f);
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
                    w.Click(0, 1f, 1500f);
                    w.NoiseBurst(0, 0.1f, 0.9f, 7000, 1200, 40);
                    w.Tone(0.01f, 1650, 0.4f, 16);
                    w.Tone(0.01f, 2800, 0.25f, 24);
                    w.Thump(0, 200, 90, 0.7f, 30);
                    break;
                case SfxId.Craft:
                    {
                        // two soft bell notes, the second a fifth up
                        float f = 523.25f;
                        w.Tone(0, f, 0.5f, 7); w.Tone(0, f * 2f, 0.15f, 10);
                        w.Tone(0.09f, f * 1.5f, 0.5f, 6.5f); w.Tone(0.09f, f * 3f, 0.14f, 9);
                        w.Click(0, 0.3f, 3000f);
                        break;
                    }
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
            return w.Finish(id + "_" + variant);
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
