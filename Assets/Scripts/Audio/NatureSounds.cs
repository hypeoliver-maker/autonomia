using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Sounds worked out in code (no files): grass footsteps, wind, rustling grass, cave drips and small stone falls.
    /// Every clip is made from noise and sine waves with a fixed seed, so it is the same in every game.
    /// </summary>
    public static class NatureSounds
    {
        const int Rate = 44100;

        /// <summary>One-pole low pass (cut in Hz) and the state it needs.</summary>
        struct Low { public float Y; public float Run(float x, float cut) { float a = 1f - Mathf.Exp(-2f * Mathf.PI * cut / Rate); return Y += a * (x - Y); } }

        static AudioClip Clip(string name, float[] d, int channels, float peak)
        {
            float top = 0.0001f;
            foreach (float v in d) top = Mathf.Max(top, Mathf.Abs(v));
            for (int i = 0; i < d.Length; i++) d[i] *= peak / top;
            var c = AudioClip.Create(name, d.Length / channels, channels, Rate, false);
            c.SetData(d, 0);
            return c;
        }

        /// <summary>A foot in grass: a soft press with many tiny blades brushing past, heel first, then the toes.</summary>
        public static AudioClip GrassStep(int variant)
        {
            var rng = new System.Random(900 + variant);
            float N() => (float)rng.NextDouble() * 2f - 1f;
            int n = (int)(Rate * 0.30f);
            var d = new float[n];
            Low a = default, b = default, body = default;
            float second = 0.085f + 0.025f * (float)rng.NextDouble();
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate, w = N();
                float heel = Mathf.Clamp01(t / 0.012f) * Mathf.Exp(-t * 26f);
                float toe = t < second ? 0f : Mathf.Clamp01((t - second) / 0.020f) * Mathf.Exp(-(t - second) * 21f);
                float hiss = a.Run(w, 6200f) - b.Run(w, 1500f);           // the brushing: 1.5 to 6 kHz
                d[i] = hiss * (heel * 0.75f + toe) * 0.9f + body.Run(w, 170f) * heel * 3.2f;
            }
            // Single blades snapping over.
            for (int k = 0; k < 26; k++)
            {
                float at = 0.004f + 0.20f * Mathf.Pow((float)rng.NextDouble(), 1.4f), size = 0.10f + 0.28f * (float)rng.NextDouble();
                int s = (int)(at * Rate), len = 60 + rng.Next(170);
                Low hi = default;
                for (int i = 0; i < len && s + i < n; i++) { float w = N(); d[s + i] += (w - hi.Run(w, 2300f)) * size * Mathf.Exp(-i / (len * 0.28f)) * Mathf.Exp(-at * 7f); }
            }
            for (int i = 0; i < 400; i++) d[n - 1 - i] *= i / 400f;
            return Clip("GrassStep" + variant, d, 1, 0.62f);
        }

        /// <summary>A water drop into a puddle: a quick rising "plip" with a tail, sometimes two.</summary>
        public static AudioClip Drip(int variant)
        {
            var rng = new System.Random(300 + variant);
            int n = (int)(Rate * 0.55f);
            var d = new float[n];
            int drops = variant % 3 == 2 ? 2 : 1;
            for (int k = 0; k < drops; k++)
            {
                int s = (int)(Rate * k * (0.13f + 0.05f * (float)rng.NextDouble()));
                float f0 = 780f + 520f * (float)rng.NextDouble(), phase = 0f, loud = k == 0 ? 1f : 0.5f;
                for (int i = 0; s + i < n; i++)
                {
                    float t = i / (float)Rate;
                    float f = f0 * (1f + 0.75f * (1f - Mathf.Exp(-t * 42f)));
                    phase += 2f * Mathf.PI * f / Rate;
                    float env = Mathf.Clamp01(t / 0.0015f) * (Mathf.Exp(-t * 38f) + 0.10f * Mathf.Exp(-t * 9f));
                    d[s + i] += (Mathf.Sin(phase) + 0.22f * Mathf.Sin(phase * 2.02f)) * env * loud;
                }
            }
            for (int i = 0; i < 800; i++) d[n - 1 - i] *= i / 800f;
            return Clip("Drip" + variant, d, 1, 0.55f);
        }

        /// <summary>A few small stones coming loose and bouncing down.</summary>
        public static AudioClip StoneFall(int variant)
        {
            var rng = new System.Random(700 + variant);
            int n = (int)(Rate * 1.5f);
            var d = new float[n];
            int stones = 3 + rng.Next(3);
            for (int k = 0; k < stones; k++)
            {
                float t0 = 0.04f + 0.55f * (float)rng.NextDouble() * k / stones, gap = 0.16f + 0.10f * (float)rng.NextDouble(), loud = 0.55f + 0.45f * (float)rng.NextDouble();
                float tone = 420f + 900f * (float)rng.NextDouble();
                for (int hop = 0; hop < 6 && t0 < 1.3f; hop++)
                {
                    int s = (int)(t0 * Rate), len = (int)(Rate * 0.06f);
                    Low lp = default;
                    float ph = 0f;
                    for (int i = 0; i < len && s + i < n; i++)
                    {
                        float t = i / (float)Rate, w = (float)rng.NextDouble() * 2f - 1f;
                        ph += 2f * Mathf.PI * tone / Rate;
                        d[s + i] += (lp.Run(w, 2600f) * 1.3f * Mathf.Exp(-t * 130f) + Mathf.Sin(ph) * 0.35f * Mathf.Exp(-t * 95f) + Mathf.Sin(ph * 2.7f) * 0.18f * Mathf.Exp(-t * 150f)) * loud;
                    }
                    t0 += gap; gap *= 0.70f; loud *= 0.62f; tone *= 1.04f;
                }
            }
            for (int i = 0; i < 2000; i++) d[n - 1 - i] *= i / 2000f;
            return Clip("StoneFall" + variant, d, 1, 0.60f);
        }

        static AudioClip rocket, laser;

        /// <summary>The rocket engine: a deep, rough roar with a hiss on top. Loops without a seam.</summary>
        public static AudioClip RocketLoop()
        {
            if (rocket != null) return rocket;
            int n = Rate * 4, fade = Rate / 2;
            var rng = new System.Random(1300);
            var full = new float[n + fade];
            Low a = default, b = default, c = default, h = default;
            for (int i = 0; i < full.Length; i++)
            {
                float t = i / (float)Rate, w = (float)rng.NextDouble() * 2f - 1f;
                float crackle = 0.72f + 0.28f * Mathf.Sin(t * 71f + 2f * Mathf.Sin(t * 13f));
                full[i] = (b.Run(a.Run(w, 140f), 220f) * 7f + c.Run(w, 700f) * 0.9f) * crackle + (w - h.Run(w, 3500f)) * 0.08f;
            }
            var d = new float[n];
            for (int i = 0; i < n; i++) d[i] = i < fade ? full[i] * Mathf.Sqrt(i / (float)fade) + full[n + i] * Mathf.Sqrt(1f - i / (float)fade) : full[i];
            return rocket = Clip("RocketLoop", d, 1, 0.85f);
        }

        /// <summary>A laser: a short falling chirp with a little fizz.</summary>
        public static AudioClip Laser()
        {
            if (laser != null) return laser;
            int n = (int)(Rate * 0.24f);
            var rng = new System.Random(1310);
            var d = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                phase += (380f + 1900f * Mathf.Exp(-t * 17f)) / Rate;
                float s = Mathf.Sin(phase * 2f * Mathf.PI);
                d[i] = (s * 0.7f + 0.25f * Mathf.Sin(phase * 4.02f * Mathf.PI) + 0.10f * ((float)rng.NextDouble() * 2f - 1f)) * Mathf.Clamp01(t / 0.004f) * Mathf.Exp(-t * 13f) * Mathf.Clamp01((n - i) / 300f);
            }
            return laser = Clip("Laser", d, 1, 0.5f);
        }

        /// <summary>Seamless stereo wind. rustle: the thin, high sound of grass and leaves instead of the deep rush of air.</summary>
        public static AudioClip WindLoop(bool rustle)
        {
            int n = Rate * 8, fade = Rate;
            var full = new float[(n + fade) * 2];
            for (int ch = 0; ch < 2; ch++)
            {
                var rng = new System.Random((rustle ? 1200 : 1100) + ch);
                Low a = default, b = default, c = default, whistle = default, whistle2 = default;
                for (int i = 0; i < n + fade; i++)
                {
                    float t = i / (float)Rate, w = (float)rng.NextDouble() * 2f - 1f;
                    float slow = 0.5f + 0.5f * Mathf.Sin(t * 1.7f + ch * 0.8f) * Mathf.Sin(t * 0.61f + 1f);
                    float v;
                    if (rustle)
                    {
                        float grain = 0.55f + 0.45f * Mathf.Sin(t * 23f + 3f * Mathf.Sin(t * 5.3f + ch));
                        v = (a.Run(w, 7800f) - b.Run(w, 2600f)) * (0.45f + 0.55f * slow) * grain;
                    }
                    else
                    {
                        float cut = Mathf.Lerp(190f, 520f, slow);
                        v = c.Run(a.Run(w, cut), cut * 1.4f) * 3.2f;
                        float band = whistle.Run(w, 900f + 260f * slow) - whistle2.Run(w, 640f + 200f * slow);
                        v += band * 0.22f * slow;
                    }
                    full[i * 2 + ch] = v;
                }
            }
            var d = new float[n * 2];
            for (int i = 0; i < n; i++)
                for (int ch = 0; ch < 2; ch++)
                {
                    float v = full[i * 2 + ch];
                    if (i < fade) { float k = i / (float)fade; v = v * Mathf.Sqrt(k) + full[(n + i) * 2 + ch] * Mathf.Sqrt(1f - k); }   // the end runs into the start
                    d[i * 2 + ch] = v;
                }
            return Clip(rustle ? "Rustle" : "Wind", d, 2, 0.7f);
        }
    }
}
