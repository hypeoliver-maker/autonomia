using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Wolves howl from far away or while nobody can see them, so you hear that they are about long before you meet them: once soon after they turn up, and
    /// then now and again. In a pack one begins and one or two others join in. The game that owns the world decides when (WildlifeSpawner);
    /// every game plays the sound itself. The numbers are in WildlifeSettings, the voice is made here in code.
    /// </summary>
    static class WildHowl
    {
        /// <summary>Howls that began in this game, and where and how far away the last one was (for tests).</summary>
        internal static int Count;
        internal static Vector3 LastAt;
        internal static float LastDistance;

        internal static void Think(VoxelWorld world, WildlifeGroup g, List<WorldPlayer> players, float now)
        {
            if (g.Bear || g.Dire || g.Members.Count == 0) return;
            if (g.NextHowl == 0f) g.NextHowl = now + Random.Range(WildlifeSettings.HowlFirstMin, WildlifeSettings.HowlFirstMax);
            if (now < g.NextHowl) return;
            g.NextHowl = now + 3f;   // not now: try again in a moment
            if (g.Alert) return;
            var at = g.Members[0].transform.position;
            float near = WorldPlayers.NearestFlat(players, at);
            if (near < WildlifeSettings.HowlNear || near > WildlifeSettings.HowlHeard) return;
            foreach (var a in g.Members) if (WorldPlayers.NearestFlat(players, a.transform.position) < WildlifeSettings.HowlFar && WildSight.Seen(world, players, a.transform.position, 1.15f, 1.6f)) return;
            g.NextHowl = now + Random.Range(WildlifeSettings.HowlEveryMin, WildlifeSettings.HowlEveryMax);
            float wait = 0f;
            int voices = Mathf.Min(g.Members.Count, Random.Range(2, 4));
            for (int i = 0; i < voices; i++)
            {
                Tell(g.Members[i], i == 0 ? Random.Range(.94f, 1.02f) : Random.Range(.82f, 1.16f), wait);
                wait += Random.Range(.9f, 2.1f);
            }
        }

        static void Tell(WildAnimal who, float pitch, float wait)
        {
            var at = who.transform.position + Vector3.up;
            Play(at, pitch, wait);
            // -1: it is a sound at a place. The friend may not have this wolf yet.
            NetServer.Instance?.MobEvent(NetServer.WolfHowl, -1, at, new Vector3(pitch, wait, 0f), WildlifeSettings.HowlHeard);
        }

        // ---- the sound ------------------------------------------------------------------------------------------------

        const int Rate = 22050;
        const float Voice = 3.1f, Echo = 1.5f;   // seconds of voice, and what still comes back from the hills after it
        static AudioClip clip;

        internal static AudioClip Clip => clip != null ? clip : clip = Make();

        public static void Play(Vector3 at, float pitch, float wait)
        {
            var cam = Camera.main;
            var ear = cam != null ? cam.transform.position : at;
            float far = Vector3.Distance(ear, at);
            Count++; LastAt = at; LastDistance = far;
            float volume = GameSettings.Volume(SoundGroup.Creatures) * Deep(ear);
            if (volume <= 0f) return;
            var go = new GameObject("Wolf howl");
            go.transform.position = at;
            var s = go.AddComponent<AudioSource>();
            s.clip = Clip;
            s.volume = volume * .8f;
            s.pitch = pitch;
            s.spatialBlend = 1f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = 12f;
            s.maxDistance = WildlifeSettings.HowlHeard;
            s.dopplerLevel = 0f;
            s.spread = 40f;
            // The further away, the duller: the high notes get lost on the way.
            var dull = go.AddComponent<AudioLowPassFilter>();
            dull.cutoffFrequency = Mathf.Lerp(5200f, 1100f, Mathf.Clamp01(far / 170f));
            s.PlayDelayed(wait);
            Object.Destroy(go, wait + Clip.length / pitch + .2f);
        }

        // Under the ground it soon fades away.
        static float Deep(Vector3 ear)
        {
            var world = VoxelWorld.Instance;
            if (world == null || world.Generator == null) return 1f;
            float under = world.Generator.Height(Mathf.FloorToInt(ear.x), Mathf.FloorToInt(ear.z)) - ear.y;
            return Mathf.Clamp01(1f - (under - 4f) / 22f);
        }

        // It slides up, breaks into the long note, wavers there and sinks away at the end; then the echo.
        static AudioClip Make()
        {
            int n = (int)((Voice + Echo) * Rate);
            var data = new float[n];
            var rng = new System.Random(2612);
            float phase = 0f, breath = 0f, waver = 0f, smooth = 0f;
            for (int i = 0; i < (int)(Voice * Rate); i++)
            {
                float t = i / (float)Rate, k = t / Voice, noise = (float)rng.NextDouble() * 2f - 1f;
                waver += (noise - waver) * .0009f;
                float up = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k / .17f)), down = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((k - .66f) / .34f));
                float hz = Mathf.Lerp(Mathf.Lerp(265f, 470f, up), 300f, down);
                if (k > .17f) hz += 14f * Mathf.Exp(-(k - .17f) * 26f);
                hz *= 1f + Mathf.Sin(t * 2f * Mathf.PI * 5.1f) * .011f * Mathf.Clamp01((k - .3f) * 4f) + waver * 1.6f;
                phase += hz / Rate;
                breath += (noise - breath) * .22f;
                float a = 2f * Mathf.PI * phase;
                float v = Mathf.Sin(a) * .72f + Mathf.Sin(a * 2f + .4f) * .23f + Mathf.Sin(a * 3f + 1.1f) * .09f + Mathf.Sin(a * 4f) * .03f + breath * .05f;
                float loud = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k / .12f)) * Mathf.Pow(Mathf.Clamp01((1f - k) / .42f), .85f);
                smooth += (v * Mathf.Min(1f, loud) - smooth) * .6f;
                data[i] = smooth * .62f;
            }
            // Hills around: a few late, soft repeats.
            foreach (var (late, much) in new[] { (.31f, .30f), (.53f, .22f), (.86f, .16f), (1.27f, .10f) })
            {
                int d = (int)(late * Rate);
                float soft = 0f;
                for (int i = n - 1; i >= d; i--) { soft += (data[i - d] - soft) * .5f; data[i] += soft * much; }
            }
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(data[i], -1f, 1f) * Mathf.Clamp01((n - i) / (.25f * Rate));
            var c = AudioClip.Create("Wolf howl", n, 1, Rate, false);
            c.SetData(data, 0);
            return c;
        }
    }
}
