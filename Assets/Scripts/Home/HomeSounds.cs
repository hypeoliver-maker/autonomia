using UnityEngine;

namespace Autonomia
{
    /// <summary>The voices of the furniture, worked out in code like Audio/NatureSounds.cs: the singing fish, the duck, a crackling fire.</summary>
    public static class HomeSounds
    {
        const int Rate = 44100;
        static AudioClip song, squeak, crackle;

        static AudioClip Clip(string name, float[] d, float peak)
        {
            float top = 0.0001f;
            foreach (float v in d) top = Mathf.Max(top, Mathf.Abs(v));
            for (int i = 0; i < d.Length; i++) d[i] *= peak / top;
            var c = AudioClip.Create(name, d.Length, 1, Rate, false);
            c.SetData(d, 0);
            return c;
        }

        public const float SongSeconds = 4.6f;
        /// <summary>A sea shanty of our own, sung by somebody without lips: "blub" on every note.</summary>
        public static AudioClip Song()
        {
            if (song != null) return song;
            // half tones above A2, and how many beats each lasts
            int[] note = { 0, 7, 7, 5, 4, 5, 7, 12, 9, 7, 4, 5, 2, 0 };
            float[] beats = { 1, .5f, .5f, 1, .5f, .5f, 1, 1, .5f, .5f, .5f, .5f, 1, 2 };
            const float beat = 0.40f;
            var d = new float[(int)(Rate * SongSeconds)];
            float at = 0f, phase = 0f, f1 = 0f, f2 = 0f, b1 = 0f, b2 = 0f;
            for (int k = 0; k < note.Length; k++)
            {
                float hz = 110f * Mathf.Pow(2f, note[k] / 12f), len = beats[k] * beat;
                int from = (int)(at * Rate), n = (int)(len * Rate);
                for (int i = 0; i < n && from + i < d.Length; i++)
                {
                    float t = i / (float)Rate, u = t / len;
                    phase += hz * (1f + 0.012f * Mathf.Sin(t * 36f)) / Rate; phase -= Mathf.Floor(phase);
                    float buzz = phase * 2f - 1f;
                    // the mouth opens and shuts: a low-pass with a ringing edge that sweeps up and back
                    float cut = Mathf.Lerp(260f, 1500f, Mathf.Sin(Mathf.Clamp01(u * 1.15f) * Mathf.PI)), w = 2f * Mathf.Sin(Mathf.PI * cut / Rate);
                    f1 += w * f2; float high = buzz - f1 - 0.28f * f2; f2 += w * high;
                    b1 = f1; b2 += (b1 - b2) * 0.6f;
                    d[from + i] = b2 * Mathf.Clamp01(t / 0.02f) * Mathf.Clamp01((len - t) / 0.06f);
                }
                at += len;
            }
            return song = Clip("FishSong", d, 0.6f);
        }

        public static AudioClip Squeak()
        {
            if (squeak != null) return squeak;
            var d = new float[(int)(Rate * 0.34f)];
            float phase = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                bool back = t > 0.17f;   // squeezed, then air going in again
                float u = back ? (t - 0.17f) / 0.17f : t / 0.15f;
                if (u > 1f) continue;
                phase += (back ? Mathf.Lerp(900f, 1250f, u) : Mathf.Lerp(1050f, 1750f, Mathf.Sin(u * Mathf.PI))) / Rate;
                float s = Mathf.Sin(phase * Mathf.PI * 2f);
                d[i] = (s + 0.35f * Mathf.Sin(phase * Mathf.PI * 4f) + 0.2f * s * s * s) * Mathf.Sin(u * Mathf.PI) * (back ? 0.5f : 1f);
            }
            return squeak = Clip("Squeak", d, 0.5f);
        }

        public const float CrackleSeconds = 3f;
        public static AudioClip Crackle()
        {
            if (crackle != null) return crackle;
            var rng = new System.Random(77);
            var d = new float[(int)(Rate * CrackleSeconds)];
            float low = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float u = i / (float)d.Length;
                low += ((float)rng.NextDouble() * 2f - 1f - low) * 0.03f;
                d[i] = low * 0.5f * Mathf.Sin(u * Mathf.PI);
            }
            for (int k = 0; k < 42; k++)
            {
                int s = rng.Next(d.Length - 2000), len = 60 + rng.Next(500);
                float loud = 0.15f + 0.85f * Mathf.Pow((float)rng.NextDouble(), 3f);
                for (int i = 0; i < len; i++) d[s + i] += ((float)rng.NextDouble() * 2f - 1f) * loud * Mathf.Exp(-i / (len * 0.2f));
            }
            return crackle = Clip("Hearth", d, 0.5f);
        }

        public static void Play(AudioClip c, Vector3 at, float volume, float pitch = 1f)
        {
            if (SoundManager.Instance != null) SoundManager.Instance.PlayClipAt(c, at, volume, pitch);
        }
    }
}
