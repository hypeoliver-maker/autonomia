using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Weather: clear, rain, a dry thunderstorm (lightning and thunder, no rain) and fog.
    /// It changes by itself every few minutes and fades smoothly. It sits on top of DayNightCycle:
    /// it runs in LateUpdate, after the sky has set its colours, and bends fog, sky and darkness.
    /// Only active in a world, and only felt outdoors (under a roof or in caves it is muted).
    /// F6 in dev mode switches to the next weather.
    /// </summary>
    public class WeatherSystem : MonoBehaviour
    {
        public enum Kind { Clear, Rain, Storm, Fog }

        /// <summary>0 = open sun, 1 = heavy cloud. Solar panels read it.</summary>
        public static float Overcast { get; private set; }

        public Kind Current { get; private set; } = Kind.Clear;

        GameManager gm;
        DayNightCycle sky;
        Renderer domeRenderer;
        Camera cam;

        float rain, storm, fog;       // current strengths 0..1
        float exposure = 1f;          // 1 outdoors, 0 under a roof or in a cave
        float nextChange, exposureTimer;
        float baseFogStart, baseFogEnd;
        bool haveBase;

        ParticleSystem rainFx;
        AudioSource rainAudio, rainAudio2, thunderAudio;
        AudioClip thunderClip;
        float flash, nextBolt, thunderAt = -1f;

        static readonly Color Grey = new Color(0.45f, 0.48f, 0.52f);
        static readonly Color FogGrey = new Color(0.66f, 0.69f, 0.72f);

        void Start()
        {
            gm = GetComponent<GameManager>();
            nextChange = Time.time + 120f;
        }

        void OnDestroy() { Overcast = 0f; }

        void Update()
        {
            if (gm == null || !gm.InGame)
            {
                Fade(Kind.Clear, 3f);
                Overcast = flash = 0f;
                thunderAt = -1f;
                if (thunderAudio != null && thunderAudio.isPlaying) thunderAudio.Stop();
                if (rainFx != null) SetRain(0f);
                return;
            }

            if (Time.time >= nextChange) PickNext();
            if (gm.Player.DevMode && Input.GetKeyDown(KeyCode.F6)) { Current = (Kind)(((int)Current + 1) % 4); nextChange = Time.time + 240f; gm.ShowToast("Weather: " + Current); }
            Fade(Current, 0.25f);

            exposureTimer -= Time.deltaTime;
            if (exposureTimer <= 0f) { exposureTimer = 0.3f; exposureTarget = SkyOpen() ? 1f : 0f; }
            exposure = Mathf.MoveTowards(exposure, exposureTarget, Time.deltaTime * 1.2f);

            float wet = rain;
            Overcast = Mathf.Clamp01(rain * 0.7f + storm * 0.85f + fog * 0.3f);

            UpdateRain(wet);
            UpdateLightning();
        }

        float exposureTarget = 1f;

        void PickNext()
        {
            // Clear most of the time, the rest is split between the others.
            float r = Random.value;
            Current = r < 0.45f ? Kind.Clear : r < 0.70f ? Kind.Rain : r < 0.85f ? Kind.Storm : Kind.Fog;
            nextChange = Time.time + Random.Range(120f, 300f);
        }

        void Fade(Kind k, float speed)
        {
            float dt = Time.deltaTime * speed * 0.5f;
            rain = Mathf.MoveTowards(rain, k == Kind.Rain ? 1f : 0f, dt);
            storm = Mathf.MoveTowards(storm, k == Kind.Storm ? 1f : 0f, dt);
            fog = Mathf.MoveTowards(fog, k == Kind.Fog ? 1f : 0f, dt);
        }

        // True when nothing solid is above the player for a good way up.
        bool SkyOpen()
        {
            var w = gm.World;
            if (w == null) return true;
            var p = (cam != null ? cam : (cam = Camera.main)).transform.position;
            int x = Mathf.FloorToInt(p.x), z = Mathf.FloorToInt(p.z), y0 = Mathf.FloorToInt(p.y) + 1;
            for (int y = y0; y < y0 + 96; y++)
            {
                var b = w.GetBlock(x, y, z);
                if (b != BlockType.Air && b != BlockType.Water) return false;
            }
            return true;
        }

        void LateUpdate()
        {
            if (gm == null) return;
            if (cam == null) cam = Camera.main;
            if (!haveBase)
            {
                if (!RenderSettings.fog) return;
                baseFogStart = RenderSettings.fogStartDistance;
                baseFogEnd = RenderSettings.fogEndDistance;
                haveBase = true;
            }
            if (sky == null) sky = FindFirstObjectByType<DayNightCycle>();
            if (domeRenderer == null)
            {
                var d = GameObject.Find("SkyDome");
                if (d != null) domeRenderer = d.GetComponent<Renderer>();
            }

            float e = exposure;
            float cloud = Mathf.Clamp01(rain * 0.65f + storm * 0.9f + fog * 0.55f) * e;
            float night = sky != null ? sky.Night : 0f;
            float lightLevel = 1f - night; // grey out by day only; at night the dark is already enough

            // Sky and fog colour move towards grey.
            Color hor = RenderSettings.fogColor;
            Color grey = Color.Lerp(Grey, FogGrey, fog) * Mathf.Lerp(0.18f, 1f, lightLevel);
            Color target = Color.Lerp(hor, grey, cloud);
            if (flash > 0f) target = Color.Lerp(target, new Color(0.9f, 0.93f, 1f), flash);
            RenderSettings.fogColor = target;
            if (cam != null) cam.backgroundColor = target;
            if (domeRenderer != null)
            {
                var m = domeRenderer.sharedMaterial;
                m.SetColor("_Horizon", target);
                m.SetColor("_Zenith", Color.Lerp(m.GetColor("_Zenith"), grey * 0.8f, cloud));
            }

            // Fog closes in: a little in rain and storm, a lot in real fog.
            float close = Mathf.Clamp01(rain * 0.35f + storm * 0.3f) * e;
            float f = fog * e;
            float start = Mathf.Lerp(baseFogStart, baseFogStart * 0.25f, Mathf.Max(close, f));
            float end = Mathf.Lerp(baseFogEnd, baseFogEnd * Mathf.Lerp(0.55f, 0.28f, f), Mathf.Max(close, f));
            RenderSettings.fogStartDistance = Mathf.Max(1f, start * (1f - 0.9f * f));
            RenderSettings.fogEndDistance = Mathf.Max(8f, end);

            // Overcast dims the world a little; lightning lights it up for a blink.
            float dim = Mathf.Max(night, cloud * 0.35f * lightLevel);
            dim = Mathf.Lerp(dim, 0f, flash);
            Shader.SetGlobalFloat("_NightDim", dim);
        }

        // ---- rain ----------------------------------------------------------------------------

        void UpdateRain(float amount)
        {
            if (rainFx == null && amount > 0.01f) BuildRain();
            if (rainFx == null) return;
            SetRain(amount * exposure);
            if (cam != null) rainFx.transform.position = cam.transform.position + Vector3.up * 14f;
        }

        void SetRain(float amount)
        {
            var em = rainFx.emission;
            em.rateOverTime = 700f * amount;
            if (rainAudio != null)
            {
                float v = Mathf.Clamp01(amount) * 0.35f * GameSettings.SfxVolume * GameSettings.MasterVolume;
                rainAudio.volume = v; rainAudio2.volume = v;
                if (v > 0.001f && !rainAudio.isPlaying) { rainAudio.Play(); rainAudio2.Play(); }
                else if (v <= 0.001f && rainAudio.isPlaying) { rainAudio.Pause(); rainAudio2.Pause(); }
            }
        }

        void BuildRain()
        {
            var go = new GameObject("Rain");
            go.transform.SetParent(transform, false);
            rainFx = go.AddComponent<ParticleSystem>();
            var main = rainFx.main;
            main.loop = true;
            main.startLifetime = 1.1f;
            main.startSpeed = 0f;
            main.startSize = 0.06f;
            main.startColor = new Color(0.72f, 0.80f, 0.95f, 0.55f);
            main.gravityModifier = 3.2f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 4000;
            var shape = rainFx.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(26f, 1f, 26f);
            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Stretch;
            rend.lengthScale = 0f;
            rend.velocityScale = 0.06f;
            rend.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;
            var em = rainFx.emission; em.rateOverTime = 0f;

            // Two seamless loops of different lengths play on top of each other, so their seams
            // never line up and the rain sounds endless.
            rainAudio = MakeRainSource(MakeRainLoop(7.3f, 11));
            rainAudio2 = MakeRainSource(MakeRainLoop(11.9f, 29));
            rainAudio2.time = 4.1f;
        }

        // ---- lightning and thunder ---------------------------------------------------------

        // The listener applies master volume. Follow shelter and SFX changes during the rumble.
        float ThunderVolume => Mathf.Lerp(0.12f, 0.65f, exposure) * storm * GameSettings.SfxVolume;

        void UpdateLightning()
        {
            flash = Mathf.MoveTowards(flash, 0f, Time.deltaTime * 4f);
            if (thunderAudio != null && thunderAudio.isPlaying) thunderAudio.volume = ThunderVolume;
            if (Current != Kind.Storm) { thunderAt = -1f; return; }
            if (storm * exposure > 0.6f)
            {
                if (Time.time >= nextBolt)
                {
                    nextBolt = Time.time + Random.Range(5f, 18f);
                    flash = 1f;
                    thunderAt = Time.time + Random.Range(0.4f, 3.5f);
                }
            }
            else if (storm > 0.6f && Time.time >= nextBolt)
            {
                // Indoors you still hear it, only no flash.
                nextBolt = Time.time + Random.Range(6f, 20f);
                thunderAt = Time.time + Random.Range(0.4f, 3.5f);
            }
            if (thunderAt > 0f && Time.time >= thunderAt)
            {
                thunderAt = -1f;
                if (thunderAudio == null)
                {
                    thunderClip = MakeNoise(3.5f, 1f, true);
                    thunderAudio = gameObject.AddComponent<AudioSource>();
                    thunderAudio.clip = thunderClip; thunderAudio.spatialBlend = 0f; thunderAudio.playOnAwake = false;
                }
                thunderAudio.volume = ThunderVolume;
                thunderAudio.Play();
            }
        }

        AudioSource MakeRainSource(AudioClip clip)
        {
            var a = gameObject.AddComponent<AudioSource>();
            a.clip = clip; a.loop = true; a.spatialBlend = 0f; a.playOnAwake = false;
            return a;
        }

        // A hiss of filtered noise whose end is crossfaded into its start (equal power), so when the
        // clip wraps round there is no jump, no dip and no click.
        static AudioClip MakeRainLoop(float seconds, int seed)
        {
            const int rate = 22050;
            int n = (int)(seconds * rate), f = rate * 2;
            var raw = new float[n + f];
            var rng = new System.Random(seed);
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < raw.Length; i++)
            {
                float white = (float)rng.NextDouble() * 2f - 1f;
                lp += (white - lp) * 0.35f;
                lp2 += (lp - lp2) * 0.6f;
                raw[i] = lp2 * 0.9f;
            }
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                if (i < f)
                {
                    float t = (float)i / f;
                    data[i] = raw[i] * Mathf.Sin(t * Mathf.PI * 0.5f) + raw[n + i] * Mathf.Cos(t * Mathf.PI * 0.5f);
                }
                else data[i] = raw[i];
            }
            var clip = AudioClip.Create("Rain", n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // Generated noise: rain is a steady hiss, thunder is a low rumble that dies away.
        static AudioClip MakeNoise(float seconds, float gain, bool rumble)
        {
            const int rate = 22050;
            int n = (int)(seconds * rate);
            var data = new float[n];
            var rng = new System.Random(rumble ? 3 : 5);
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float white = (float)rng.NextDouble() * 2f - 1f;
                float t = (float)i / n;
                if (rumble)
                {
                    lp += (white - lp) * 0.02f;
                    lp2 += (lp - lp2) * 0.1f;
                    float env = (1f - t) * (1f - t) * (0.6f + 0.4f * Mathf.Sin(t * 40f));
                    // Keep the seeded rumble below full scale and soften its onset.
                    data[i] = lp2 * 5f * env * gain * Mathf.Min(1f, i / (rate * 0.03f));
                }
                else
                {
                    lp += (white - lp) * 0.35f;
                    // Fade the loop ends so it repeats without a click.
                    float edge = Mathf.Min(1f, Mathf.Min(t, 1f - t) * 40f);
                    data[i] = lp * 0.5f * gain * edge;
                }
            }
            var clip = AudioClip.Create(rumble ? "Thunder" : "Rain", n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
