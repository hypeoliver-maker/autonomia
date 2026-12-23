using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The sound of the place you are in. Outside: the wind, as loud as it blows (Look/Wind.cs, the same gusts that bend the grass),
    /// with rustling grass near the ground. Under the ground: a little echo on everything, water drips and now and then a few small stones falling.
    /// </summary>
    public sealed class Ambience : MonoBehaviour
    {
        const float WindLevel = 0.42f, RustleLevel = 0.17f, DripLevel = 0.34f, StoneLevel = 0.40f;

        /// <summary>0 outside, 1 well inside a cave: how much echo there is.</summary>
        public static float Cave { get; private set; }
        /// <summary>How loud the wind sounds now, 0..1 (tests read it).</summary>
        public static float WindVolume { get; private set; }
        public static int Drips, Stones;

        GameManager gm;
        AudioSource wind, rustle;
        AudioReverbFilter echo;
        AudioListener ear;
        readonly AudioClip[] drips = new AudioClip[6], stones = new AudioClip[4];
        float nextDrip, nextStone, nextLook;
        bool grassy;

        void Start()
        {
            gm = GameManager.Instance;
            wind = Loop("Wind", NatureSounds.WindLoop(false));
            rustle = Loop("Rustle", NatureSounds.WindLoop(true));
            for (int i = 0; i < drips.Length; i++) drips[i] = NatureSounds.Drip(i);
            for (int i = 0; i < stones.Length; i++) stones[i] = NatureSounds.StoneFall(i);
        }

        AudioSource Loop(string name, AudioClip clip)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var a = go.AddComponent<AudioSource>();
            a.clip = clip; a.loop = true; a.playOnAwake = false; a.spatialBlend = 0f; a.volume = 0f;
            return a;
        }

        static void Level(AudioSource a, float v)
        {
            a.volume = v;
            if (v > 0.002f) { if (!a.isPlaying) a.Play(); }
            else if (a.isPlaying) a.Stop();
        }

        void Update()
        {
            bool on = gm != null && gm.InGame && !gm.Paused && gm.Player != null && Look.MoonSky == false;
            float dt = Time.deltaTime;
            var eye = on ? gm.Player.CameraPivot.position : Vector3.zero;
            if (on && Time.time >= nextLook)
            {
                nextLook = Time.time + 0.4f;
                int x = Mathf.FloorToInt(eye.x), z = Mathf.FloorToInt(eye.z);
                grassy = false;
                for (int k = 0; k < 9 && !grassy; k++)
                    for (int y = Mathf.FloorToInt(eye.y) - 4; y < eye.y && !grassy; y++)
                        grassy = gm.World.GetBlock(x + k % 3 * 3 - 3, y, z + k / 3 * 3 - 3) == BlockType.Grass;
            }

            // Echo: on the listener, so steps, tools and creatures all get it.
            Cave = Mathf.MoveTowards(Cave, on ? 1f - Look.Outdoors : 0f, dt * 0.8f);
            if (ear == null) ear = FindAnyObjectByType<AudioListener>();
            if (ear != null && echo == null && Cave > 0.02f)
            {
                echo = ear.gameObject.AddComponent<AudioReverbFilter>();
                echo.reverbPreset = AudioReverbPreset.User;
                echo.dryLevel = 0f; echo.roomHF = -1100f; echo.decayTime = 1.7f; echo.decayHFRatio = 0.55f;
                echo.reflectionsLevel = -900f; echo.reflectionsDelay = 0.035f; echo.reverbLevel = -350f; echo.reverbDelay = 0.055f;
                echo.diffusion = 75f; echo.density = 80f;
            }
            if (echo != null)
            {
                echo.enabled = Cave > 0.02f;
                echo.room = Mathf.Lerp(-5000f, -1500f, Mathf.Sqrt(Cave));   // a little: the dry sound stays much louder
            }

            // Wind: heard outside, through the same gusts that run over the grass.
            float open = on ? Look.Outdoors * Mathf.Lerp(0.25f, 1f, WeatherSystem.Exposure) : 0f;
            float gust = on ? Wind.Gust(eye, SharedClock.Seconds) : 0f;
            float strong = Mathf.InverseLerp(0.12f, 0.95f, Wind.Strength);
            float want = open * strong * (0.45f + 0.75f * gust * gust);
            WindVolume = Mathf.MoveTowards(WindVolume, Mathf.Clamp01(want), dt * 0.7f);
            float sfx = GameSettings.Volume(SoundGroup.Weather);
            Level(wind, WindVolume * WindLevel * sfx);
            wind.pitch = 0.86f + 0.30f * strong + 0.10f * gust;
            Level(rustle, grassy ? WindVolume * RustleLevel * sfx * (0.4f + 0.6f * gust) : Mathf.MoveTowards(rustle.volume, 0f, dt * 0.2f));

            if (!on || Cave < 0.6f || gm.World.Generator == null) { nextDrip = Time.time + 3f; nextStone = Mathf.Max(nextStone, Time.time + 12f); return; }
            if (Time.time >= nextDrip)
            {
                nextDrip = Time.time + Random.Range(3.5f, 14f);
                if (Spot(eye, 4f, 15f, out var at)) { SoundManager.Instance?.PlayClipAt(drips[Random.Range(0, drips.Length)], at, DripLevel, Random.Range(0.86f, 1.18f)); Drips++; }
            }
            if (Time.time >= nextStone)
            {
                nextStone = Time.time + Random.Range(28f, 85f);
                if (Spot(eye, 7f, 20f, out var at)) { SoundManager.Instance?.PlayClipAt(stones[Random.Range(0, stones.Length)], at, StoneLevel, Random.Range(0.85f, 1.12f)); Stones++; }
            }
        }

        /// <summary>A cave floor somewhere near, so the sound comes from a real place.</summary>
        bool Spot(Vector3 eye, float near, float far, out Vector3 at)
        {
            var w = gm.World;
            for (int k = 0; k < 24; k++)
            {
                var d = Random.onUnitSphere * Random.Range(near, far); d.y *= 0.45f;
                int x = Mathf.FloorToInt(eye.x + d.x), y = Mathf.FloorToInt(eye.y + d.y), z = Mathf.FloorToInt(eye.z + d.z);
                if (x < 0 || z < 0 || x >= WorldSettings.SizeBlocks || z >= WorldSettings.SizeBlocks || !w.IsLoaded(x / Chunk.S, z / Chunk.S)) continue;
                if (w.GetBlock(x, y, z) != BlockType.Air) continue;
                for (int down = 1; down < 10; down++)
                    if (w.GetBlock(x, y - down, z) != BlockType.Air) { at = new Vector3(x + .5f, y - down + 1.1f, z + .5f); return true; }
            }
            at = default;
            return false;
        }
    }
}
