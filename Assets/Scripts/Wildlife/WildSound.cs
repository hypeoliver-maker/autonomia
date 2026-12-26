using UnityEngine;

namespace Autonomia
{
    public enum WildCry : byte { BearGrowl, BearRoar, BearHurt, BearDeath, WolfGrowl, WolfHurt, WolfDeath }

    /// <summary>The voices of bears and wolves, made in code. Every game plays its own, from what it sees them do.</summary>
    static class WildSound
    {
        const int Rate = 22050;
        static readonly AudioClip[] clips = new AudioClip[7];
        //                                   growl roar  hurt  death growl hurt  death
        static readonly float[] Length = {   1.5f, 1.3f, .5f,  1.6f, .8f,  .35f, .8f };
        static readonly float[] From =   {   62f,  105f, 150f, 120f, 118f, 620f, 560f };
        static readonly float[] To =     {   54f,  72f,  95f,  48f,  98f,  380f, 210f };
        static readonly float[] Rough =  {   .75f, .6f,  .45f, .5f,  .7f,  .1f,  .15f };
        static readonly float[] Loud =   {   .8f,  1f,   .75f, .8f,  .55f, .55f, .6f };
        static readonly float[] Far =    {   30f,  48f,  32f,  36f,  26f,  30f,  34f };

        public static void Play(WildCry cry, Vector3 at, float pitch = 1f, float reach = 1f)
        {
            if (GameSettings.Volume(SoundGroup.Creatures) <= 0f) return;
            int i = (int)cry;
            if (clips[i] == null) clips[i] = Make(i);
            var go = new GameObject("Animal voice");
            go.transform.position = at;
            var s = go.AddComponent<AudioSource>();
            s.clip = clips[i];
            s.volume = GameSettings.Volume(SoundGroup.Creatures) * Loud[i];
            s.pitch = Random.Range(.92f, 1.08f) * pitch;
            s.spatialBlend = 1f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = 2.5f;
            s.maxDistance = Far[i] * reach;
            s.dopplerLevel = 0f;
            s.Play();
            Object.Destroy(go, clips[i].length / s.pitch + .1f);
        }

        // A throat: a buzzing tone with overtones, a flutter in the loudness, and breath noise through a soft filter.
        static AudioClip Make(int n)
        {
            var data = new float[(int)(Length[n] * Rate)];
            var rng = new System.Random(31 + n);
            float phase = 0f, flutter = 0f, breath = 0f, smooth = 0f, drift = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate, k = t / Length[n], noise = (float)rng.NextDouble() * 2f - 1f;
                drift += (noise - drift) * .002f;
                phase += Mathf.Lerp(From[n], To[n], Mathf.Sqrt(k)) * (1f + drift * 3f) / Rate;
                flutter += Mathf.Lerp(27f, 19f, k) / Rate;
                breath += (noise - breath) * .16f;
                float a = 2f * Mathf.PI * phase;
                float voice = Mathf.Sin(a) * .5f + Mathf.Sin(a * 2f + .7f) * .3f + Mathf.Sin(a * 3f + 1.9f) * .2f + Mathf.Sin(a * 5f) * .1f;
                float rattle = Mathf.Lerp(1f, Mathf.Pow(.5f + .5f * Mathf.Sin(2f * Mathf.PI * flutter), 1.6f), Rough[n]);
                float shape = Mathf.Min(1f, k * 9f) * Mathf.Pow(1f - k, .8f);
                float v = (voice * .75f + breath * 1.5f * Rough[n]) * rattle * shape;
                smooth += (v - smooth) * .55f;
                data[i] = Mathf.Clamp(smooth * 1.15f, -1f, 1f);
            }
            var clip = AudioClip.Create("Animal " + (WildCry)n, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }

    /// <summary>A dead bear or wolf: falls on its side, lies there a moment and sinks away. Only looks; every game makes its own.</summary>
    sealed class WildCorpse : MonoBehaviour
    {
        WildlifeModel model;
        Vector3 at;
        Quaternion from;
        float age, side, half;

        public static WildCorpse Drop(Vector3 feet, Quaternion turn, bool bear, bool dire = false, bool polar = false)
        {
            var c = new GameObject(polar ? "Dead polar bear" : bear ? "Dead bear" : "Dead wolf").AddComponent<WildCorpse>();
            c.transform.SetPositionAndRotation(feet, turn);
            c.model = new WildlifeModel(c.transform, bear, dire, polar);
            c.at = feet;
            c.from = turn;
            c.side = Random.value < .5f ? -1f : 1f;
            c.half = polar ? .56f * WildlifeSettings.PolarSize : bear ? .56f : .24f;
            WildSound.Play(bear ? WildCry.BearDeath : WildCry.WolfDeath, feet + Vector3.up * .6f, polar ? .78f : 1f, polar ? 1.35f : 1f);
            return c;
        }

        void Update()
        {
            var gm = GameManager.Instance;
            age += Time.deltaTime;
            if (gm == null || !gm.InGame || age > 5.2f) { Destroy(gameObject); return; }
            // Tips over slowly and lands with a small bounce.
            float k = Mathf.Clamp01(age / .55f), fall = k * k + (age > .55f ? -.06f * Mathf.Exp(-(age - .55f) * 9f) * Mathf.Abs(Mathf.Sin((age - .55f) * 16f)) : 0f);
            transform.rotation = from * Quaternion.Euler(0f, 0f, 90f * side * fall);
            float sink = age > 4f ? (age - 4f) * .9f : 0f;
            transform.position = at + Vector3.up * (half * Mathf.Sin(fall * Mathf.PI * .5f) - sink) - from * Vector3.right * (-side * half * .6f * fall);
            model.Limp(Mathf.Clamp01(age / .8f));
        }
    }
}
