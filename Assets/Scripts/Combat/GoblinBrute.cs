using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The orc brute (Oliver, 25 Dec 2026): a head taller than any goblin and twice as wide, in horns and spikes, with a spiked iron ball
    /// on a chain. It takes a great many hits and nothing moves it. It walks at you slowly, lifts the ball for a long moment, moans with
    /// the effort and brings it down on everybody in front of it. Then it needs a breath: that is your turn.
    /// Now and then it is not done: the ball comes back from the side at once (CombatSettings.BruteAgain), so wait a moment before you go in.
    /// Only in dungeons (Kingdom/GoblinFortress.cs, the totem room of the goblin mine): GoblinSpawner never makes one.
    /// Its blow and health are in CombatSettings.
    /// </summary>
    public sealed class BruteBrain : GoblinBrain
    {
        [System.Serializable]
        public sealed class Settings
        {
            public GoblinBody Body = new GoblinBody { Speed = 2.2f, Notice = 12f, Pursuit = 20f, Memory = 6f };
            /// <summary>Stops this near. While the ball is up it still comes on, at this share of its speed.</summary>
            public float StopAt = 1.9f, StrikePace = 0.45f, BackhandPace = 1.3f, StepTo = 1.3f;
        }
        public static readonly Settings Defaults = new Settings();
        readonly Settings set;
        public BruteBrain(Settings s) { set = s; }

        public override void Think(Goblin g, in GoblinSense s, ref GoblinIntent i, float dt)
        {
            State = g.Striking ? g.WindingUp ? "lift" : "breath" : s.Dist > set.StopAt ? "stalk" : "wait";
            if (g.Striding) { if (s.Dist > set.StepTo) i.Wish = new Vector3(g.transform.forward.x, 0f, g.transform.forward.z).normalized * CombatSettings.BruteStep; return; }
            if (g.Striking) { if (g.WindingUp && s.Dist > set.StopAt) i.Wish = s.Dir * (g.SecondSwing ? set.BackhandPace : set.StrikePace); return; }
            if (s.Dist > set.StopAt) i.Wish = s.Dir;
            g.Strike(s, CombatSettings.Brute);
        }
    }

    /// <summary>The brute's voice, made in code: a growl as it lifts the ball, and the long moan as it heaves it down.</summary>
    public static class BruteSound
    {
        const int Rate = 22050;
        static AudioClip moan, thud;

        public static void Moan(Vector3 at)
        {
            if (SoundManager.Instance == null) return;
            if (moan == null) moan = Throat();
            SoundManager.Instance.PlayClipAt(moan, at, 1f, Random.Range(0.9f, 1.05f), SoundGroup.Creatures);
        }

        /// <summary>The ball meets the floor.</summary>
        public static void Thud(Vector3 at)
        {
            if (SoundManager.Instance == null) return;
            if (thud == null)
            {
                var d = new float[(int)(Rate * 0.6f)];
                var rng = new System.Random(90); float low = 0f, phase = 0f;
                for (int i = 0; i < d.Length; i++)
                {
                    float t = i / (float)Rate; phase += Mathf.Lerp(95f, 38f, Mathf.Min(1f, t * 7f)) / Rate; low += ((float)rng.NextDouble() * 2f - 1f - low) * 0.13f;
                    d[i] = Mathf.Clamp(Mathf.Sin(phase * 2f * Mathf.PI) * Mathf.Exp(-t * 9f) * 0.9f + low * 2.2f * Mathf.Exp(-t * 13f) + Mathf.Sin(2f * Mathf.PI * 1310f * t) * Mathf.Exp(-t * 22f) * 0.10f, -1f, 1f);
                }
                thud = AudioClip.Create("Brute thud", d.Length, 1, Rate, false); thud.SetData(d, 0);
            }
            SoundManager.Instance.PlayClipAt(thud, at, 0.9f, Random.Range(0.93f, 1.06f), SoundGroup.Creatures);
        }

        // "Uuhh-RAAAHhh": a rough low voice whose mouth opens as the ball comes down. Two filters make the vowel.
        static AudioClip Throat()
        {
            const float Long = 1.25f;
            var d = new float[(int)(Rate * Long)];
            var rng = new System.Random(77);
            float phase = 0f, sub = 0f, a1 = 0f, a2 = 0f, b1 = 0f, b2 = 0f, drift = 0f, top = 0.01f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate, k = t / Long, noise = (float)rng.NextDouble() * 2f - 1f;
                float open = Mathf.SmoothStep(0f, 1f, (t - 0.22f) / 0.22f) * (1f - 0.55f * Mathf.SmoothStep(0f, 1f, (t - 0.75f) / 0.45f));
                drift += (noise - drift) * 0.004f;
                float f = Mathf.Lerp(74f, 118f, open) * (1f + drift * 2.2f) * (k > 0.7f ? 1f - (k - 0.7f) * 0.7f : 1f);
                phase = Mathf.Repeat(phase + f / Rate, 1f); sub = Mathf.Repeat(sub + f * 0.5f / Rate, 1f);
                float buzz = (1f - 2f * phase) * 0.75f + (sub < 0.5f ? 0.35f : -0.35f) + noise * (0.18f + 0.25f * open);
                // first and second formant: from "u" to "a" and back
                float w1 = 2f * Mathf.PI * Mathf.Lerp(300f, 690f, open) / Rate, w2 = 2f * Mathf.PI * Mathf.Lerp(720f, 1150f, open) / Rate;
                const float R = 0.975f;
                float y1 = buzz * 0.05f + 2f * R * Mathf.Cos(w1) * a1 - R * R * a2; a2 = a1; a1 = y1;
                float y2 = buzz * 0.05f + 2f * R * Mathf.Cos(w2) * b1 - R * R * b2; b2 = b1; b1 = y2;
                float rattle = 0.72f + 0.28f * Mathf.Sin(2f * Mathf.PI * 31f * t);
                d[i] = (y1 + y2 * 0.55f + buzz * 0.03f) * rattle * Mathf.Min(1f, t * 14f) * Mathf.Pow(1f - k, 0.7f) * Mathf.Lerp(0.55f, 1f, open);
                top = Mathf.Max(top, Mathf.Abs(d[i]));
            }
            for (int i = 0; i < d.Length; i++) d[i] = (float)System.Math.Tanh(d[i] / top * 1.7f) * 0.95f;
            var c = AudioClip.Create("Brute moan", d.Length, 1, Rate, false);
            c.SetData(d, 0);
            return c;
        }
    }
}
