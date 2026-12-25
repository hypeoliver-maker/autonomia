using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The game's own "shader pack": sun shadows, warm sunlight, sunset colours, clouds, the starry sky, water reflections and bloom.
    /// This component works out the sun, sky and cloud values once a frame (after DayNightCycle and WeatherSystem) and hands them to
    /// the shaders (Resources/Look.cginc). Options > Video > "Fancy graphics" turns the heavy parts off.
    /// Underground nothing changes: the cave darkness and mist keep their own look.
    /// </summary>
    [DefaultExecutionOrder(800)]
    public sealed class Look : MonoBehaviour
    {
        /// <summary>1 under the open sky, 0 a few blocks under the ground. Bloom and light curves fade out with it.</summary>
        public static float Outdoors { get; private set; } = 1f;
        /// <summary>Set on the moon: black sky with the Earth, no clouds or sunset.</summary>
        public static bool MoonSky;
        internal static bool TestMoon;

        Light sun;
        Camera cam;
        LookEffects effects;
        DayNightCycle day;
        WeatherSystem weather;
        Renderer dome;
        float find;
        int applied = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install() => new GameObject("Look").AddComponent<Look>();

        void Start()
        {
            sun = new GameObject("Sunlight").AddComponent<Light>();
            sun.transform.SetParent(transform, false);
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 1f;
            sun.shadowBias = 0.06f;
            sun.shadowNormalBias = 0f;     // the block meshes have no normals
            sun.enabled = false;
            Shader.SetGlobalTexture("_LookNoise", CloudNoise(256));
            // The crops and the reeds: they bend over like the grass, most at the top.
            Shader.SetGlobalVector("_SwayCrops", new Vector4(BlockInfo.Tile(BlockType.Beetroot1, 0), BlockInfo.Tile(BlockType.Wheat1, 0), BlockInfo.ForestTile, 0f));
            Shader.SetGlobalVector("_SwayTiles", new Vector4(BlockInfo.Tile(BlockType.Leaves, 2), BlockInfo.Tile(BlockType.LeavesLight, 2), BlockInfo.Tile(BlockType.PineNeedles, 2), BlockInfo.Tile(BlockType.Flower, 0)));
        }

        void OnDestroy() { Shader.SetGlobalFloat("_Look", 0f); }

        /// <summary>How much of the open sky reaches a camera at this point: 1 on the ground or in a house, 0 from about nine blocks down.</summary>
        static float Open(VoxelWorld w, Vector3 p)
        {
            int x = Mathf.FloorToInt(p.x), z = Mathf.FloorToInt(p.z);
            if (w == null || w.Generator == null || (uint)x >= WorldSettings.SizeBlocks || (uint)z >= WorldSettings.SizeBlocks || !w.IsLoaded(x / Chunk.S, z / Chunk.S)) return 1f;
            float ground = w.GetChunk(x / Chunk.S, z / Chunk.S).GroundAt(x % Chunk.S, z % Chunk.S);
            return 1f - Mathf.InverseLerp(2f, 9f, ground - p.y);
        }

        float deepAt, deep;
        /// <summary>1 far under the ground with rock overhead: no sky can be seen there, so none may shine through the hairline seams between blocks.</summary>
        float Deep(VoxelWorld w, Vector3 p)
        {
            if (Time.unscaledTime < deepAt) return deep;
            deepAt = Time.unscaledTime + 0.25f; deep = 0f;
            int x = Mathf.FloorToInt(p.x), z = Mathf.FloorToInt(p.z), y = Mathf.FloorToInt(p.y);
            if (w == null || w.Generator == null || (uint)x >= WorldSettings.SizeBlocks || (uint)z >= WorldSettings.SizeBlocks || !w.IsLoaded(x / Chunk.S, z / Chunk.S)) return 0f;
            float under = w.GetChunk(x / Chunk.S, z / Chunk.S).GroundAt(x % Chunk.S, z % Chunk.S) - p.y;
            if (under < 24f) return 0f;
            for (int k = 1; k < under; k++) if (w.GetBlock(x, y + k, z) != BlockType.Air) return deep = Mathf.InverseLerp(24f, 34f, under);
            return 0f;   // an open shaft or pit: the sky is up there
        }

        void LateUpdate()
        {
            if (Time.unscaledTime >= find && (cam == null || day == null || dome == null || weather == null))
            {
                find = Time.unscaledTime + 0.5f;
                cam = Camera.main;
                day = FindAnyObjectByType<DayNightCycle>();
                weather = FindAnyObjectByType<WeatherSystem>();
                var d = GameObject.Find("SkyDome");
                dome = d != null ? d.GetComponent<Renderer>() : null;
            }
            if (cam == null || day == null) return;
            var gm = GameManager.Instance;
            bool fancy = GameSettings.FancyLook, inGame = gm != null && (gm.InGame || MenuScenes.Running);
            if (applied != GameSettings.VideoVersion) Switch(fancy);
            MoonSky = TestMoon || inGame && Moon.Contains(cam.transform.position);

            double now = MenuScenes.Running ? MenuScenes.Clock : inGame ? SharedClock.Seconds : Time.timeAsDouble;
            Wind.Tick(now, weather != null ? weather.Current : WeatherSystem.Kind.Clear, Time.deltaTime);

            float open = inGame && !MoonSky ? Open(gm.World, cam.transform.position) : 1f;
            Outdoors = Mathf.MoveTowards(Outdoors, open, Time.deltaTime * 1.5f);

            Shader.SetGlobalFloat("_LookOut", Outdoors);
            Shader.SetGlobalFloat("_SkyDeep", inGame && !MoonSky ? Deep(gm.World, cam.transform.position) : 0f);
            Vector3 to = day.SunDirection;
            float up = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.0f, 0.16f, to.y));
            float low = 1f - Mathf.Clamp01(Mathf.Abs(to.y - 0.04f) / 0.34f);
            float grey = MoonSky ? 0f : Mathf.Clamp01(WeatherSystem.Overcast * 1.15f) * WeatherSystem.Exposure;
            low = low * low * (3f - 2f * low) * (1f - grey);
            var light = Color.Lerp(new Color(1f, 0.90f, 0.70f), new Color(1f, 0.58f, 0.28f), low);
            float strength = up * (1f - 0.85f * grey);
            if (MoonSky) { light = new Color(0.80f, 0.80f, 0.85f); strength = 0.30f; }
            Shader.SetGlobalVector("_SunLight", new Vector4(light.r, light.g, light.b, strength));
            var glow = Color.Lerp(new Color(1f, 0.62f, 0.30f), new Color(0.98f, 0.36f, 0.22f), Mathf.InverseLerp(0.12f, -0.12f, to.y));
            Shader.SetGlobalVector("_SkyGlow", new Vector4(glow.r, glow.g, glow.b, MoonSky ? 0f : low));
            Shader.SetGlobalMatrix("_SkySpin", day.SkySpin);
            Shader.SetGlobalFloat("_SkyNight", MoonSky ? 0f : day.Night);
            Shader.SetGlobalFloat("_MoonWorld", MoonSky ? 1f : 0f);
            if (dome != null)
            {
                var m = dome.sharedMaterial;
                Shader.SetGlobalColor("_SkyHor", m.GetColor("_Horizon"));
                Shader.SetGlobalColor("_SkyZen", m.GetColor("_Zenith"));
            }
            // Clouds drift the same for everyone: the shared clock again. The drift is wrapped to one picture width.
            float cover = 0.30f + 0.28f * (float)System.Math.Sin(now / 530.0) + 0.14f * (float)System.Math.Sin(now / 171.0 + 2.0);
            if (MenuScenes.Running) cover = MenuScenes.Cover;
            Shader.SetGlobalVector("_CloudMove", new Vector4(Wrap(now * 0.00110), Wrap(now * 0.00055), Mathf.Clamp01(Mathf.Max(cover, grey * 1.1f)), grey));

            sun.enabled = fancy && GameSettings.Shadows != ShadowLevel.Off && strength > 0.02f && Outdoors > 0.01f;
            if (sun.enabled) sun.transform.rotation = Quaternion.LookRotation(-(MoonSky ? new Vector3(0.45f, 0.5f, -0.35f) : to), Vector3.up);
            if (effects != null) effects.enabled = fancy || LookEffects.OwnColours;
        }

        static float Wrap(double v) => (float)(v - System.Math.Floor(v));

        void Switch(bool fancy)
        {
            applied = GameSettings.VideoVersion;
            Shader.SetGlobalFloat("_Look", fancy ? 1f : 0f);
            var shade = GameSettings.Shadows;
            QualitySettings.shadows = !fancy || shade == ShadowLevel.Off ? ShadowQuality.Disable : GameSettings.SoftShadows ? ShadowQuality.All : ShadowQuality.HardOnly;
            sun.shadows = GameSettings.SoftShadows ? LightShadows.Soft : LightShadows.Hard;
            QualitySettings.shadowDistance = GameSettings.ShadowDistance;
            QualitySettings.shadowCascades = shade == ShadowLevel.Low ? 2 : 4;
            QualitySettings.shadowResolution = shade == ShadowLevel.Low ? ShadowResolution.Medium : shade == ShadowLevel.Medium ? ShadowResolution.High : ShadowResolution.VeryHigh;
            QualitySettings.shadowProjection = ShadowProjection.StableFit;
            cam.allowHDR = fancy;
            cam.depthTextureMode = fancy ? cam.depthTextureMode | DepthTextureMode.Depth : DepthTextureMode.None;
            if (effects == null) effects = cam.gameObject.AddComponent<LookEffects>();
            VoxelWorld.ApplyWaterLook(fancy && GameSettings.WaterMirror);
        }

        /// <summary>A picture of soft noise that repeats without a seam. Red: big cloud shapes, green: fine wisps, blue: ripples.</summary>
        public static Texture2D CloudNoise(int n)
        {
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = x / (float)n, v = y / (float)n;
                float big = Billow(u, v, 4, 5, 11), fine = Billow(u, v, 16, 4, 71), ripple = Billow(u, v, 8, 4, 131);
                px[y * n + x] = new Color(big, fine, ripple, 1f);
            }
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false, true) { name = "Look noise", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        static float Billow(float u, float v, int cells, int octaves, int salt)
        {
            float s = 0f, a = 0.5f, all = 0f;
            for (int o = 0; o < octaves; o++) { s += a * Value(u * cells, v * cells, cells, salt + o); all += a; a *= 0.5f; cells *= 2; }
            return Mathf.Clamp01((s / all - 0.5f) * 1.45f + 0.5f);
        }

        static float Value(float x, float y, int wrap, int salt)
        {
            int x0 = (int)x, y0 = (int)y;
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            float H(int a, int b) => (Noise.Mix((uint)(a % wrap) * 73856093u ^ (uint)(b % wrap) * 19349663u ^ (uint)salt * 83492791u) & 0xFFFF) / 65535f;
            return Mathf.Lerp(Mathf.Lerp(H(x0, y0), H(x0 + 1, y0), fx), Mathf.Lerp(H(x0, y0 + 1), H(x0 + 1, y0 + 1), fx), fy);
        }
    }
}
