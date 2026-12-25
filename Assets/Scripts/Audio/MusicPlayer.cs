using UnityEngine;

namespace Autonomia
{
    /// <summary>The places that have their own music. None = no music (title screen, the moon).</summary>
    public enum MusicArea { None = -1, Above, Tier1, Tier2, Tier3 }

    /// <summary>
    /// The music follows the player: happy above ground, curious in the soft stone, tense in the regular stone, nearly silent in the hard stone.
    /// Going to another area fades the old song out while the new one fades in. Every song and number is at the top of this file.
    /// </summary>
    public sealed class MusicPlayer : MonoBehaviour
    {
        /// <summary>The songs of each area (Assets/Resources/Music), played in turn. To drop a song, take its name out here.</summary>
        static readonly string[][] Songs =
        {
            new[] { "opensky", "slowclouds" },
            new[] { "firstswing", "firstdark" },
            new[] { "nowayup", "lantern" },
            new[] { "hardstone", "breathing" },
        };
        /// <summary>How loud each area is at full music volume. The tier 3 songs are recorded much quieter, so they are not turned down.</summary>
        static readonly float[] Loud = { 0.7f, 0.7f, 0.75f, 1f };
        /// <summary>Silence between two songs in the same area, seconds.</summary>
        static readonly Vector2[] Pause = { new Vector2(12f, 30f), new Vector2(12f, 30f), new Vector2(10f, 25f), new Vector2(20f, 45f) };

        public const float FadeSeconds = 5f;      // one song out, the other in
        const float SettleSeconds = 1.2f;         // stay this long in a new area before the music follows
        const float ResumeSeconds = 90f;          // back within this time: the song goes on where it was
        const int Deep = 8, Shallow = 3;          // blocks under the ground where tier 1 starts, and where above ground starts again
        const int Border = 4;                     // blocks past a stone border before the area changes, so digging along it does not flip the music

        sealed class Voice
        {
            public AudioSource Source;
            public int Song = -1;
            public float Level, NextAt, LeftAt = -1000f;
            public bool Playing;                  // a song is under way (maybe paused)
            public ResourceRequest Loading;
        }

        public static MusicPlayer Instance { get; private set; }
        /// <summary>The area whose music plays now.</summary>
        public MusicArea Area { get; private set; } = MusicArea.None;

        readonly Voice[] voices = new Voice[4];
        GameManager gm;
        MusicArea seen = MusicArea.None;
        float seenAt, nextLook;

        void Awake()
        {
            Instance = this;
            gm = GetComponent<GameManager>();
            for (int i = 0; i < voices.Length; i++)
            {
                var go = new GameObject("Music " + (MusicArea)i);
                go.transform.SetParent(transform, false);
                var a = go.AddComponent<AudioSource>();
                a.playOnAwake = false; a.loop = false; a.spatialBlend = 0f; a.volume = 0f; a.priority = 0;
                a.bypassListenerEffects = true;   // no cave echo on the music
                voices[i] = new Voice { Source = a, Song = Random.Range(0, Songs[i].Length) - 1 };
            }
        }

        /// <summary>
        /// Which area a height belongs to. ground, softBottom and hardTop are the column's own (WorldGenerator.Height and StoneLayers).
        /// The area you come from (now) keeps you a few blocks longer.
        /// </summary>
        public static MusicArea AreaAt(MusicArea now, float y, int ground, int hardTop, int softBottom)
        {
            float under = ground - y;
            if (under < (now >= MusicArea.Tier1 ? Shallow : Deep)) return MusicArea.Above;
            if (y < hardTop + (now == MusicArea.Tier3 ? Border : -Border)) return MusicArea.Tier3;
            if (y < softBottom + (now >= MusicArea.Tier2 ? Border : -Border)) return MusicArea.Tier2;
            return MusicArea.Tier1;
        }

        MusicArea LookAround()
        {
            if (gm == null || !gm.InGame || gm.Player == null || gm.World == null || gm.World.Generator == null || Look.MoonSky) return MusicArea.None;
            var p = gm.Player.transform.position;
            int x = Mathf.FloorToInt(p.x), z = Mathf.FloorToInt(p.z);
            gm.World.Generator.StoneLayers(x, z, out int hardTop, out int softBottom);
            return AreaAt(Area, p.y, gm.World.Generator.Height(x, z), hardTop, softBottom);
        }

        void Update()
        {
            float now = Time.unscaledTime, dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);   // the pause menu stops game time, not the music
            if (now >= nextLook)
            {
                nextLook = now + 0.25f;
                var at = LookAround();
                if (at != seen) { seen = at; seenAt = now; }
                if (seen != Area && (now - seenAt >= SettleSeconds || Area == MusicArea.None || seen == MusicArea.None)) Go(seen, now);
            }
            for (int i = 0; i < voices.Length; i++) Run(i, now, dt);
        }

        void Go(MusicArea to, float now)
        {
            if (Area != MusicArea.None) voices[(int)Area].LeftAt = now;
            Area = to;
            if (to == MusicArea.None) return;
            var v = voices[(int)to];
            if (v.Level <= 0f && now - v.LeftAt > ResumeSeconds) { v.Source.Stop(); v.Playing = false; }
            if (!v.Playing) v.NextAt = now;       // a new place starts with music, not with a pause
        }

        void Run(int i, float now, float dt)
        {
            var v = voices[i];
            bool here = (int)Area == i;
            v.Level = Mathf.MoveTowards(v.Level, here ? 1f : 0f, dt / FadeSeconds);
            // Sine curves: the two songs together stay equally loud all the way through the fade.
            v.Source.volume = Mathf.Sin(v.Level * Mathf.PI * 0.5f) * Loud[i] * GameSettings.MusicVolume;

            if (!here)
            {
                if (v.Level <= 0f && v.Source.isPlaying) v.Source.Pause();
                return;
            }
            if (v.Loading != null)
            {
                if (!v.Loading.isDone) return;
                v.Source.clip = v.Loading.asset as AudioClip;
                v.Loading = null;
                if (v.Source.clip == null) { Debug.LogWarning("[Music] missing song " + Songs[i][v.Song]); v.NextAt = now + 30f; return; }
                v.Source.time = 0f; v.Source.Play(); v.Playing = true;
                return;
            }
            if (v.Playing)
            {
                if (v.Source.isPlaying) return;
                v.Source.UnPause();               // paused by an earlier fade: go on. Nothing to go on with: the song is over.
                if (v.Source.isPlaying) return;
                v.Playing = false;
                v.NextAt = now + Random.Range(Pause[i].x, Pause[i].y);
            }
            else if (now >= v.NextAt)
            {
                v.Song = (v.Song + 1) % Songs[i].Length;
                v.Loading = Resources.LoadAsync<AudioClip>("Music/" + Songs[i][v.Song]);
            }
        }

        // ---- for the checks ----
        public float Level(MusicArea a) => voices[(int)a].Level;
        public AudioSource Source(MusicArea a) => voices[(int)a].Source;
        public static string[] AllSongs { get { var l = new System.Collections.Generic.List<string>(); foreach (var s in Songs) l.AddRange(s); return l.ToArray(); } }
    }
}
