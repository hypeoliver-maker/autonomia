using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Golem noises, made in code and quiet: a little creak as it lifts itself to peek, a startled squeak, and the patter of
    /// its feet as it runs. Wood ones sound lighter than stone ones.
    /// </summary>
    static class GolemSound
    {
        const int Rate = 22050;
        static AudioClip creak, squeak, patter;

        public static void Creak(Vector3 at, GolemKind kind) => Play(creak != null ? creak : creak = MakeCreak(), at, .22f, kind == GolemKind.Wood ? 1.35f : .8f, 14f);
        public static void Squeak(Vector3 at, GolemKind kind) => Play(squeak != null ? squeak : squeak = MakeSqueak(), at, .45f, kind == GolemKind.Wood ? 1.15f : .9f, 26f);
        public static void Patter(Vector3 at) => Play(patter != null ? patter : patter = MakePatter(), at, .35f, Random.Range(.85f, 1.15f), 18f);

        static void Play(AudioClip clip, Vector3 at, float loud, float pitch, float far)
        {
            float volume = GameSettings.Volume(SoundGroup.Creatures);   // the Creatures slider on the settings screen
            if (volume <= 0f) return;
            var go = new GameObject("Golem noise");
            go.transform.position = at;
            var s = go.AddComponent<AudioSource>();
            s.clip = clip;
            s.volume = volume * loud;
            s.pitch = pitch;
            s.spatialBlend = 1f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = 1.5f;
            s.maxDistance = far;
            s.dopplerLevel = 0f;
            s.Play();
            Object.Destroy(go, clip.length / pitch + .1f);
        }

        static AudioClip Clip(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // Grit scraping: soft noise in little bursts.
        static AudioClip MakeCreak()
        {
            var data = new float[(int)(.7f * Rate)];
            var rng = new System.Random(7);
            float low = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float k = i / (float)data.Length, noise = (float)rng.NextDouble() * 2f - 1f;
                low += (noise - low) * .08f;
                float grain = Mathf.Pow(.5f + .5f * Mathf.Sin(k * Mathf.PI * 34f), 3f);
                data[i] = Mathf.Clamp(low * 3f * grain * Mathf.Sin(k * Mathf.PI), -1f, 1f);
            }
            return Clip("Golem creak", data);
        }

        // "eep-eep": two short rising chirps.
        static AudioClip MakeSqueak()
        {
            var data = new float[(int)(.34f * Rate)];
            float phase = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate, k = t < .17f ? t / .13f : (t - .17f) / .17f;
                if (k > 1f) continue;
                phase += Mathf.Lerp(620f, t < .17f ? 1050f : 1350f, k) / Rate;
                float a = phase * 2f * Mathf.PI;
                data[i] = (Mathf.Sin(a) * .7f + Mathf.Sin(a * 2f) * .2f) * Mathf.Sin(k * Mathf.PI);
            }
            return Clip("Golem squeak", data);
        }

        static AudioClip MakePatter()
        {
            var data = new float[(int)(.09f * Rate)];
            var rng = new System.Random(3);
            float low = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float k = i / (float)data.Length, noise = (float)rng.NextDouble() * 2f - 1f;
                low += (noise - low) * .12f;
                data[i] = Mathf.Clamp((low * 1.6f + Mathf.Sin(i * 2f * Mathf.PI * 110f / Rate) * .6f) * Mathf.Exp(-k * 6f), -1f, 1f);
            }
            return Clip("Golem step", data);
        }
    }
}
