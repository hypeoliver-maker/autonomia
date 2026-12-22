using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Day and night cycle with a simple sky: a gradient dome, a square sun, a square moon with a
    /// crater face, stars and now and then an asteroid (AsteroidField). Everything in it is built at
    /// runtime. The sky objects follow the camera so they always look infinitely far away.
    /// The terrain is unlit, so night is done by a global shader value (_NightDim) that darkens
    /// everything and by the fog and sky colours.
    ///
    /// timeOfDay: 0 = midnight, 0.25 = sunrise, 0.5 = noon, 0.75 = sunset.
    /// </summary>
    public class DayNightCycle : MonoBehaviour
    {
        // Real minutes of unpaused play from sunrise to the next sunrise.
        public const float DayMinutes = 25f;
        public const float DaySeconds = DayMinutes * 60f;
        double clockRemainder;
        [Range(0f, 1f)] public float timeOfDay = 0.30f;
        public bool paused;
        [Tooltip("Tilts the sun's path so it is not straight overhead.")]
        public float pathTilt = 25f;
        public int starCount = 300;
        [Tooltip("Now and then an asteroid appears far away and flies closer and closer.")]
        public bool asteroids = true;
        public float asteroidMinDelay = 90f;
        public float asteroidMaxDelay = 240f;
        public int seed = 7;

        /// <summary>0 = full day, 1 = deep night. Read by anything that wants to react to the time.</summary>
        public float Night { get; private set; }

        /// <summary>Towards the sun in the world (y < 0 at night). The same maths as the sky pivot.</summary>
        public Vector3 SunDirection
        {
            get { float a = (timeOfDay - 0.25f) * Mathf.PI * 2f; return Quaternion.Euler(0f, pathTilt, 0f) * new Vector3(0f, Mathf.Sin(a), Mathf.Cos(a)); }
        }
        /// <summary>World direction to the turning star sky (sun at +z, moon at -z), for the sky shader.</summary>
        public Matrix4x4 SkySpin => Matrix4x4.Rotate(Quaternion.Inverse(Quaternion.Euler(0f, pathTilt, 0f) * Quaternion.Euler(-(timeOfDay - 0.25f) * 360f, 0f, 0f)));

        // The sky is built at this size, then the whole root is scaled to fit inside the camera's far plane.
        const float SkyRadius = 450f;

        Camera cam;
        Material domeMat;
        Transform sky;        // follows the camera
        Transform pivot;      // rotates once per day; sun, moon and stars hang on it
        Transform sunQuad, moonQuad;
        Transform[] stars;
        float[] starSize;

        static readonly Color DayHorizon = new Color(0.62f, 0.78f, 0.95f);
        static readonly Color DayZenith = new Color(0.25f, 0.50f, 0.90f);
        static readonly Color NightHorizon = new Color(0.04f, 0.05f, 0.11f);
        static readonly Color NightZenith = new Color(0.01f, 0.015f, 0.05f);
        static readonly Color DuskHorizon = new Color(0.95f, 0.52f, 0.28f);
        static readonly Color DuskZenith = new Color(0.30f, 0.30f, 0.55f);
        static readonly Color FancyDuskHorizon = new Color(0.86f, 0.50f, 0.36f);   // the sun side gets its gold from the sky shader
        static readonly Color FancyDuskZenith = new Color(0.27f, 0.25f, 0.50f);

        void Start()
        {
            cam = Camera.main;
            if (cam == null) cam = FindFirstObjectByType<Camera>();
            BuildSky();
            Apply();
        }

        void OnDestroy()
        {
            Shader.SetGlobalFloat("_NightDim", 0f);
            if (sky != null) Destroy(sky.gameObject);
        }

        static Transform Slab(string name, Transform parent, Vector3 pos, float size, Color c, Texture tex = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = new Vector3(size, size, size * 0.1f); // flat square slab
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = BlockMesh.MakeSkyMaterial(c, tex);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go.transform;
        }

        // A 16x16 pixel moon face: pale grey with a few darker crater patches. It is still a square.
        static Texture2D MakeMoonTexture()
        {
            const int n = 16;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var craters = new[] { new Vector3(5, 10, 2.5f), new Vector3(11, 5, 3f), new Vector3(10, 12, 1.6f), new Vector3(4, 3, 1.6f), new Vector3(8, 8, 1.2f) };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float v = 0.90f;
                    foreach (var c in craters)
                    {
                        float d = Mathf.Sqrt((x - c.x) * (x - c.x) + (y - c.y) * (y - c.y));
                        if (d < c.z) v = 0.70f;
                        else if (d < c.z + 1f) v = 0.97f; // lighter rim
                    }
                    tex.SetPixel(x, y, new Color(v, v, v, 1f));
                }
            // Round: the corners take the night sky colour (the sky shader has no see-through).
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) if ((x - 7.5f) * (x - 7.5f) + (y - 7.5f) * (y - 7.5f) > 64f) tex.SetPixel(x, y, new Color(0.012f, 0.017f, 0.055f, 1f));
            tex.Apply();
            return tex;
        }

        void BuildSky()
        {
            sky = new GameObject("Sky").transform;
            pivot = new GameObject("SkyPivot").transform;
            pivot.SetParent(sky, false);

            // Gradient dome (a sphere seen from the inside).
            var dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dome.name = "SkyDome";
            Destroy(dome.GetComponent<Collider>());
            dome.transform.SetParent(sky, false);
            dome.transform.localScale = Vector3.one * (SkyRadius * 2f * 1.02f);
            var dr = dome.GetComponent<Renderer>();
            var shader = Resources.Load<Shader>("SkyGradient");
            domeMat = new Material(shader != null ? shader : Shader.Find("Sprites/Default"));
            dr.sharedMaterial = domeMat;
            dr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            dr.receiveShadows = false;

            // Sun at +Y of the pivot (the pivot turns about X, so it rises, crosses and sets); moon opposite.
            // At angle 0 the sun is on the horizon (+Z); turning the pivot lifts it up and over.
            sunQuad = Slab("Sun", pivot, new Vector3(0f, 0f, SkyRadius), 60f, new Color(1f, 0.95f, 0.65f));
            moonQuad = Slab("Moon", pivot, new Vector3(0f, 0f, -SkyRadius), 45f, Color.white, MakeMoonTexture());
            // Squares face the centre (the camera).
            sunQuad.rotation = Quaternion.LookRotation(-sunQuad.position.normalized, Vector3.up);
            moonQuad.rotation = Quaternion.LookRotation(-moonQuad.position.normalized, Vector3.up);

            var rng = new System.Random(seed);
            stars = new Transform[starCount];
            starSize = new float[starCount];
            for (int i = 0; i < starCount; i++)
            {
                var d = new Vector3((float)rng.NextDouble() * 2f - 1f, (float)rng.NextDouble() * 2f - 1f, (float)rng.NextDouble() * 2f - 1f);
                if (d.sqrMagnitude < 0.01f) d = Vector3.up;
                d.Normalize();
                starSize[i] = 1.2f + (float)rng.NextDouble() * 1.8f;
                stars[i] = Slab("Star", pivot, d * (SkyRadius - 20f), starSize[i], Color.white);
                stars[i].rotation = Quaternion.LookRotation(-d);
            }

            if (asteroids) AsteroidField.Create(sky, asteroidMinDelay, asteroidMaxDelay, seed);
        }

        void Update()
        {
            if (!paused)
            {
                // Carry the sub-float fraction so long days don't drift at high frame rates.
                double phase = timeOfDay + clockRemainder + (double)Time.deltaTime / DaySeconds;
                phase -= System.Math.Floor(phase);
                timeOfDay = (float)phase;
                clockRemainder = phase - timeOfDay;
            }
            Apply();
        }

        void LateUpdate()
        {
            if (cam == null || sky == null) return;
            sky.position = cam.transform.position;
            // Fit the whole sky inside the camera's far plane.
            sky.localScale = Vector3.one * (cam.farClipPlane * 0.85f / SkyRadius);
        }

        void Apply()
        {
            if (sky == null) return;

            // Sun angle: 0.25 -> on the horizon rising, 0.5 -> straight up.
            pivot.localRotation = Quaternion.Euler(-(timeOfDay - 0.25f) * 360f, 0f, 0f);
            sky.rotation = Quaternion.Euler(0f, pathTilt, 0f);

            // How high is the sun (-1..1). 'day' fades in over a little above and below the horizon.
            float height = Mathf.Sin((timeOfDay - 0.25f) * Mathf.PI * 2f);
            float day = Mathf.Clamp01(height * 4f + 0.5f);
            Night = 1f - day;
            // Dawn/dusk colour: strongest when the sun is close to the horizon.
            float horizon = Mathf.Clamp01(1f - Mathf.Abs(height) * 4f);

            bool fancy = GameSettings.FancyLook, moonWorld = Look.MoonSky;
            Color hor = Color.Lerp(NightHorizon, DayHorizon, day);
            Color zen = Color.Lerp(NightZenith, DayZenith, day);
            hor = Color.Lerp(hor, fancy ? FancyDuskHorizon : DuskHorizon, horizon * (fancy ? 0.80f : 0.75f));
            zen = Color.Lerp(zen, fancy ? FancyDuskZenith : DuskZenith, horizon * (fancy ? 0.65f : 0.5f));
            if (moonWorld) { hor = zen = new Color(0.004f, 0.005f, 0.009f); Night = 0f; }

            domeMat.SetColor("_Horizon", hor);
            domeMat.SetColor("_Zenith", zen);
            Shader.SetGlobalFloat("_NightDim", moonWorld && !fancy ? 0.62f : Night);

            // The far terrain fades into the horizon colour, so it blends into the sky.
            RenderSettings.fogColor = hor;
            if (cam != null) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = hor; }

            // The fancy sky shader draws its own sun, moon and stars.
            bool old = !fancy && !moonWorld;
            if (sunQuad.gameObject.activeSelf != old) { sunQuad.gameObject.SetActive(old); moonQuad.gameObject.SetActive(old); foreach (var st in stars) st.gameObject.SetActive(old); }
            if (!old) return;
            // Stars fade in by growing; hidden by day.
            float s = Mathf.Clamp01((Night - 0.35f) / 0.65f);
            for (int i = 0; i < stars.Length; i++)
                stars[i].localScale = new Vector3(starSize[i] * s, starSize[i] * s, 0.1f * starSize[i] * s);
        }
    }
}
