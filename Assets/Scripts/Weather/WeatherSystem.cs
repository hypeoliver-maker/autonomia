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

        // Percent per automatic weather change. Leave the remainder for clear skies.
        public const int RainPercent = 5;
        public const int StormPercent = 2;
        public const int FogPercent = 3;
        const float ShowerStrength = .55f;

        /// <summary>0 = open sun, 1 = heavy cloud. Solar panels read it.</summary>
        public static float Overcast { get; private set; }
        /// <summary>1 outdoors, 0 under a roof or in a cave (smoothed).</summary>
        public static float Exposure { get; private set; } = 1f;

        public Kind Current { get; private set; } = Kind.Clear;
        /// <summary>Tests and screenshots: set the weather now.</summary>
        public void Set(Kind k) { Current = k; nextChange = Time.time + 600f; }

        GameManager gm;
        DayNightCycle sky;
        Renderer domeRenderer;
        Camera cam;

        float rain, storm, fog;       // current strengths 0..1
        float exposure = 1f;          // 1 outdoors, 0 under a roof or in a cave
        float nextChange, exposureTimer;


        ParticleSystem rainFx;
        AudioSource rainAudio, thunderAudio;
        AudioLowPassFilter shelterFilter;
        readonly AudioClip[] strikes = new AudioClip[4];
        float boltDelay;
        int previousStrike = -1;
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

            if (Net.IsClient) { if (Remote.HasValue) Current = Remote.Value; }   // the host decides the weather (Net/NetClient.cs)
            else if (Time.time >= nextChange) PickNext();
            if (gm.Player.DevMode && Net.IsAuthority && Input.GetKeyDown(KeyCode.F6)) { Current = (Kind)(((int)Current + 1) % 4); nextChange = Time.time + 240f; gm.ShowToast("Weather: " + Current); }
            Fade(Current, 0.25f);

            exposureTimer -= Time.deltaTime;
            if (exposureTimer <= 0f) { exposureTimer = 0.3f; exposureTarget = SkyOpen() ? 1f : 0f; }
            if (Look.MoonSky) exposure = exposureTarget = 0f;   // no weather on the moon
            exposure = Mathf.MoveTowards(exposure, exposureTarget, Time.deltaTime * 1.2f);

            Exposure = exposure;
            float wet = rain;
            Overcast = Mathf.Clamp01(rain * 0.7f + storm * 0.85f + fog * 0.3f);

            UpdateRain(wet);
            UpdateLightning();
        }

        float exposureTarget = 1f;

        /// <summary>A joined friend's game: the weather the host has (null until the first clock message).</summary>
        public static Kind? Remote;

        void PickNext()
        {
            Current = WeatherForRoll(Random.Range(0, 100));
            nextChange = Time.time + (Current == Kind.Rain ? Random.Range(45f, 90f) : Random.Range(120f, 300f));
        }

        public static Kind WeatherForRoll(int roll)
        {
            if (roll < RainPercent) return Kind.Rain;
            if (roll < RainPercent + StormPercent) return Kind.Storm;
            if (roll < RainPercent + StormPercent + FogPercent) return Kind.Fog;
            return Kind.Clear;
        }

        void Fade(Kind k, float speed)
        {
            float dt = Time.deltaTime * speed * 0.5f;
            rain = Mathf.MoveTowards(rain, k == Kind.Rain ? ShowerStrength : 0f, dt);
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
            float baseFogStart = VideoSettings.FogStart, baseFogEnd = VideoSettings.FogEnd;   // view distance and fog setting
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
            if (Classes.NightEyes && gm.InGame) dim *= 1f - ClassSettings.SightNight;   // the Miner sees at night
            if (MenuScenes.Running) dim *= MenuScenes.Dim;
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
            em.rateOverTime = 700f * amount * GameSettings.Particles;
            if (rainAudio != null)
            {
                // The listener already applies the master setting.
                float v = Mathf.Clamp01(amount) * .26f * GameSettings.Volume(SoundGroup.Weather);
                rainAudio.volume = v;
                if (v > .001f && !rainAudio.isPlaying) rainAudio.Play();
                else if (v <= .001f && rainAudio.isPlaying) rainAudio.Stop();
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

            rainAudio = go.AddComponent<AudioSource>();
            rainAudio.clip = SoundLib.Rain();
            rainAudio.loop = true;
            rainAudio.spatialBlend = 0f;
            rainAudio.playOnAwake = false;
        }

        // Longer gaps between a flash and its sound select distant rolling thunder.
        // Overlapping tails share a dedicated stereo source, separate from rain.
        void UpdateLightning()
        {
            flash = Mathf.MoveTowards(flash,0f,Time.deltaTime*4f);
            if (Current == Kind.Storm && thunderAudio == null)
            {
                var go = new GameObject("Thunder");
                go.transform.SetParent(transform,false);
                thunderAudio = go.AddComponent<AudioSource>();
                thunderAudio.playOnAwake = false;
                thunderAudio.spatialBlend = 0f;
                shelterFilter = go.AddComponent<AudioLowPassFilter>();
                shelterFilter.lowpassResonanceQ = 1f;
                for (int i=0;i<strikes.Length;i++) strikes[i] = SoundLib.Thunder(i);
            }
            if (thunderAudio != null)
            {
                thunderAudio.volume = Mathf.Lerp(.14f,.70f,exposure)*storm*GameSettings.Volume(SoundGroup.Weather);
                shelterFilter.cutoffFrequency = Mathf.Lerp(570f,15500f,exposure*exposure);
            }
            if (Current != Kind.Storm) { thunderAt = -1f; return; }
            if (storm > .6f && Time.time >= nextBolt)
            {
                bool outside = storm*exposure > .6f;
                nextBolt = Time.time + (outside ? Random.Range(5f,18f) : Random.Range(6f,20f));
                if (outside) flash = 1f;
                boltDelay = Random.Range(.4f,3.5f);
                thunderAt = Time.time + boltDelay;
            }
            if (thunderAt < 0 || Time.time < thunderAt) return;
            thunderAt = -1;
            int index = (boltDelay < 1.8f ? 0 : 2) + Random.Range(0,2);
            if (index == previousStrike) index ^= 1;
            previousStrike = index;
            if (strikes[index] != null)
                thunderAudio.PlayOneShot(strikes[index],Mathf.Lerp(1f,.58f,boltDelay/3.5f));
        }
    }
}
