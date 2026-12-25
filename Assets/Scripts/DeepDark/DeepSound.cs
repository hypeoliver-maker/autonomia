using UnityEngine;

namespace Autonomia
{
    /// <summary>Sounds the host decides on and every game plays (Net: NetServer.DeepVoice).</summary>
    public enum DeepNoise { Gone, Whisper, Steps, Sigh, Scratch, MeteorFall, MeteorHit, Alarm }

    /// <summary>The voices of the deep dark and the moon's meteors, all made in code (like BlindSound).</summary>
    static class DeepSound
    {
        const int Rate = 22050;
        static readonly System.Random rng = new System.Random(21);
        static float White => (float)rng.NextDouble() * 2f - 1f;
        static float Sin(float turns) => Mathf.Sin(2f * Mathf.PI * turns);
        static float Saw(float turns) => Mathf.Repeat(turns, 1f) * 2f - 1f;

        static AudioClip punch, moan, breath, screech, hiss, gone, whisper, steps, scratch, fall, hit, alarm, growl, bite, chirp;

        public static void Punch(Vector3 at) => Play(punch ??= Make("Power punch", .55f, MakePunch), at, 1f, 1f, 40f);
        public static void Moan(Vector3 at, float pitch) => Play(moan ??= Make("Glowback", 1.3f, MakeMoan), at, .55f, pitch, 30f);
        public static void Breath(Vector3 at, float loud) => Play(breath ??= Make("Breath", 1.7f, MakeBreath), at, .9f * loud, 1f, 16f);
        public static void Screech(Vector3 at, float pitch, float loud = 1f) => Play(screech ??= Make("Screech", 1.1f, MakeScreech), at, loud, pitch, 60f);
        public static void Hiss(Vector3 at) => Play(hiss ??= Make("Hiss", .6f, MakeHiss), at, .8f, 1f, 26f);
        public static void Growl(Vector3 at, float pitch = 1f) => Play(growl ??= Make("Rotjaw growl", .8f, MakeGrowl), at, .75f, pitch, 30f);
        public static void Bite(Vector3 at) => Play(bite ??= Make("Rotjaw bite", .22f, MakeBite), at, .9f, 1f, 24f);
        public static void Chirp(Vector3 at) => Play(chirp ??= Make("Jungle insect", .9f, MakeChirp), at, .28f, Random.Range(.8f, 1.3f), 30f);

        /// <summary>The host: this sound here, for everybody near it.</summary>
        public static void Out(DeepNoise noise, Vector3 at)
        {
            Say(noise, at);
            NetServer.Instance?.MobEvent(NetServer.DeepVoice, -1, at, new Vector3((float)noise, 0f, 0f));
        }

        public static void Say(DeepNoise noise, Vector3 at)
        {
            switch (noise)
            {
                case DeepNoise.Gone: Play(gone ??= Make("Gone", .7f, MakeGone), at, .55f, 1f, 30f); break;
                case DeepNoise.Whisper: Play(whisper ??= Make("Whisper", 1.9f, MakeWhisper), at, .7f, 1f, 34f); break;
                case DeepNoise.Steps: Play(steps ??= Make("Steps", 1.5f, MakeSteps), at, .8f, 1f, 20f); break;
                case DeepNoise.Sigh: Breath(at, .8f); break;
                case DeepNoise.Scratch: Play(scratch ??= Make("Scratch", 1.1f, MakeScratch), at, .6f, 1f, 20f); break;
                case DeepNoise.MeteorFall: Play(fall ??= Make("Meteor", 1.6f, MakeFall), at, .8f, 1f, 90f); break;
                case DeepNoise.MeteorHit: Play(hit ??= Make("Impact", 1.2f, MakeHit), at, 1f, 1f, 110f); break;
                case DeepNoise.Alarm: Play(alarm ??= Make("Meteor alarm", 1.6f, MakeAlarm), at, .5f, 1f, 400f); break;
            }
        }

        static void Play(AudioClip clip, Vector3 at, float loud, float pitch, float far)
        {
            float volume = GameSettings.Volume(SoundGroup.Creatures);
            if (volume <= 0f || Application.isBatchMode) return;
            var go = new GameObject("Deep voice");
            go.transform.position = at;
            var s = go.AddComponent<AudioSource>();
            s.clip = clip; s.volume = volume * loud; s.pitch = pitch * Random.Range(.95f, 1.05f);
            s.spatialBlend = 1f; s.rolloffMode = AudioRolloffMode.Linear; s.minDistance = 1.5f; s.maxDistance = far; s.dopplerLevel = 0f;
            s.Play();
            Object.Destroy(go, clip.length / s.pitch + .1f);
        }

        delegate float Wave(float t, float k, ref float phase, ref float low, ref float mid);
        static AudioClip Make(string name, float seconds, Wave wave)
        {
            var data = new float[(int)(seconds * Rate)];
            float phase = 0f, low = 0f, mid = 0f;
            for (int i = 0; i < data.Length; i++) data[i] = Mathf.Clamp(wave(i / (float)Rate, i / (float)data.Length, ref phase, ref low, ref mid), -1f, 1f);
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // A hydraulic thump: a short servo whine, then a deep blow with metal in it.
        static float MakePunch(float t, float k, ref float phase, ref float low, ref float mid)
        {
            low += (White - low) * .12f;
            phase += Mathf.Lerp(120f, 38f, Mathf.Sqrt(k)) / Rate;
            float hitNow = Mathf.Max(0f, 1f - k * 1.6f);
            return Sin(phase) * hitNow * .95f + low * 1.5f * hitNow * hitNow + (Sin(t * 910f) + Sin(t * 1377f)) * .12f * Mathf.Pow(1f - k, 5f);
        }

        // A soft, hollow hum with a slow wobble: friendly.
        static float MakeMoan(float t, float k, ref float phase, ref float low, ref float mid)
        {
            phase += (Mathf.Lerp(150f, 118f, k) + Sin(t * 4.5f) * 5f) / Rate;
            float shape = Sin(Mathf.Pow(k, .7f) * .5f);
            return (Sin(phase) * .6f + Sin(phase * 2f) * .22f + Sin(phase * 3f) * .10f) * shape * shape * .7f;
        }

        static float MakeBreath(float t, float k, ref float phase, ref float low, ref float mid)
        {
            low += (White - low) * .30f; mid += (low - mid) * .22f;
            float inOut = k < .42f ? Sin(k / .42f * .5f) * .7f : Sin((k - .42f) / .58f * .5f);
            float rattle = k > .42f ? .75f + .25f * Sin(t * 27f) : 1f;
            return (low - mid) * 2.6f * inOut * rattle;
        }

        // Several strained voices sliding against each other.
        static float MakeScreech(float t, float k, ref float phase, ref float low, ref float mid)
        {
            low += (White - low) * .5f;
            float f = Mathf.Lerp(560f, 980f, Sin(Mathf.Min(k * 1.6f, 1f) * .25f)) * (1f - .35f * k) + Sin(t * 31f) * 70f;
            phase += f / Rate;
            float body = Saw(phase) * .34f + Saw(phase * 1.503f + .3f) * .26f + Saw(phase * .497f) * .26f + (White - low) * .22f;
            return body * Mathf.Min(1f, t * 60f) * Mathf.Pow(1f - k, .8f);
        }

        static float MakeHiss(float t, float k, ref float phase, ref float low, ref float mid)
        {
            low += (White - low) * .25f; phase += 46f / Rate;
            return (White - low) * .55f * Mathf.Pow(k, .6f) * Mathf.Min(1f, (1f - k) * 12f) * (.7f + .3f * Saw(phase));
        }

        // Air closing where it stood.
        static float MakeGone(float t, float k, ref float phase, ref float low, ref float mid)
        {
            low += (White - low) * Mathf.Lerp(.35f, .03f, k); phase += Mathf.Lerp(90f, 40f, k) / Rate;
            return (low * 2.2f * k * (1f - k) * 3f + Sin(phase) * .3f * (1f - k)) * Mathf.Min(1f, t * 40f);
        }

        static float MakeWhisper(float t, float k, ref float phase, ref float low, ref float mid)
        {
            low += (White - low) * .55f; mid += (low - mid) * .30f;
            float words = Mathf.Max(0f, Sin(t * 3.7f) * .6f + Sin(t * 6.1f + .2f) * .5f);
            return (low - mid) * 1.7f * words * Sin(k * .5f);
        }

        // Five bare steps on stone. They stop.
        static float MakeSteps(float t, float k, ref float phase, ref float low, ref float mid)
        {
            float each = Mathf.Repeat(t, .29f); low += (White - low) * .16f;
            return (low * 2f + Sin(each * 74f) * .6f) * Mathf.Exp(-each * 34f) * (.6f + .4f * k);
        }

        static float MakeScratch(float t, float k, ref float phase, ref float low, ref float mid)
        {
            low += (White - low) * .6f; phase += (1700f - 500f * k + Sin(t * 41f) * 160f) / Rate;
            float drag = Mathf.Abs(Sin(k * 1.5f));
            return ((White - low) * .5f + Saw(phase) * .16f) * drag * (.6f + .4f * Sin(t * 63f)) * Mathf.Min(1f, (1f - k) * 6f);
        }

        static float MakeFall(float t, float k, ref float phase, ref float low, ref float mid)
        {
            low += (White - low) * Mathf.Lerp(.08f, .3f, k); phase += Mathf.Lerp(420f, 130f, k) / Rate;
            return (low * 1.8f + Sin(phase) * .25f) * k * k * Mathf.Min(1f, (1f - k) * 30f);
        }

        static float MakeHit(float t, float k, ref float phase, ref float low, ref float mid)
        {
            low += (White - low) * Mathf.Lerp(.35f, .03f, Mathf.Sqrt(k)); phase += Mathf.Lerp(70f, 26f, Mathf.Sqrt(k)) / Rate;
            return (Sin(phase) * .9f + low * 2.2f) * Mathf.Pow(1f - k, 2f) * Mathf.Min(1f, t * 500f);
        }

        static float MakeAlarm(float t, float k, ref float phase, ref float low, ref float mid)
        {
            phase += (Mathf.Repeat(t, .8f) < .4f ? 620f : 465f) / Rate;
            return (Sin(phase) * .5f + Sin(phase * 2f) * .14f) * Mathf.Min(1f, (1f - k) * 10f) * Mathf.Min(1f, t * 30f);
        }

        static float MakeGrowl(float t, float k, ref float phase, ref float low, ref float mid)
        {
            low += (White - low) * .2f; phase += (Mathf.Lerp(86f, 64f, k) + Sin(t * 19f) * 9f) / Rate;
            return (Saw(phase) * .5f + low * 1.1f) * (.55f + .45f * Saw(t * 23f)) * Sin(Mathf.Pow(k, .6f) * .5f);
        }

        static float MakeBite(float t, float k, ref float phase, ref float low, ref float mid)
        {
            low += (White - low) * .5f;
            float snap = Mathf.Exp(-t * 60f) + .7f * Mathf.Exp(-Mathf.Abs(t - .07f) * 90f);
            return (low * 1.3f + Sin(t * 210f) * .4f) * snap;
        }

        static float MakeChirp(float t, float k, ref float phase, ref float low, ref float mid)
        {
            phase += (2900f + Sin(t * 7f) * 160f) / Rate;
            float trill = Mathf.Max(0f, Sin(t * 26f));
            return Sin(phase) * trill * trill * Sin(k * .5f) * .7f;
        }
    }
}
