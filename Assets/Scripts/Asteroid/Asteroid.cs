using UnityEngine;

namespace Autonomia
{
    /// <summary>Every number of the asteroid.</summary>
    public static class AsteroidSettings
    {
        /// <summary>Days from a new world to the impact (README, Difficulty and timer). 0: no asteroid.</summary>
        public static int Days(Difficulty d) => d == Difficulty.Peaceful ? 0 : d == Difficulty.Easy ? 365 : d == Difficulty.Hard ? 180 : 240;

        // Its radius in the sky (tangent of the angle; the moon is 0.070). It grows by the same share every day,
        // so each day it is a little larger than the day before, all the way from a shooting star to a wall of rock.
        public const float FirstRadius = 0.0036f, LastRadius = 0.36f;

        /// <summary>It always hangs in the same place, well away from the paths of the sun and the moon.</summary>
        public const float Yaw = 115f, Height = 38f;

        /// <summary>How close to it (degrees from its edge) you have to look to read the countdown.</summary>
        public const float AimDegrees = 3f;
    }

    /// <summary>
    /// The asteroid that hits the world when the timer runs out: how many days are left, how big it looks, and the countdown you read
    /// when you look at it. It is drawn by the sky shader (Resources/Asteroid.cginc). The days come from the shared clock and the
    /// world's difficulty, so everybody in a world sees the same and it survives saving. Nothing happens at zero yet.
    /// (Nature/AsteroidField.cs is something else: small rocks that fly past now and then, only for show.)
    /// </summary>
    [DefaultExecutionOrder(790)]
    public sealed class Asteroid : MonoBehaviour
    {
        public static readonly Vector3 Direction = Quaternion.Euler(-AsteroidSettings.Height, AsteroidSettings.Yaw, 0f) * Vector3.forward;

        /// <summary>Days this world has from start to impact; 0 without an asteroid (or without a world).</summary>
        public static int TotalDays
        {
            get { var gm = GameManager.Instance; return gm != null && gm.InGame ? AsteroidSettings.Days(Difficulties.Of(gm.CurrentWorld.Data)) : 0; }
        }

        /// <summary>Days gone since the world was new, slept nights included.</summary>
        public static double Elapsed => (SharedClock.Seconds + SharedClock.Slept) / DayNightCycle.DaySeconds;

        /// <summary>A world begins a little after sunrise (0.30); the number changes at sunrise (0.25).</summary>
        public static int DaysLeft => LeftAfter(TotalDays, Elapsed);
        public static int LeftAfter(int total, double elapsed) => Mathf.Max(0, total - (int)System.Math.Floor(elapsed + 0.05));

        /// <summary>0 in a new world, 1 at the impact.</summary>
        public static float Progress => TotalDays > 0 ? Mathf.Clamp01((float)(Elapsed / TotalDays)) : 0f;
        public static float RadiusAt(float progress) => AsteroidSettings.FirstRadius * Mathf.Pow(AsteroidSettings.LastRadius / AsteroidSettings.FirstRadius, progress);

        public static string Text(int left) => left <= 0 ? "Impact today" : left == 1 ? "1 day until impact" : left + " days until impact";

        /// <summary>The player looks at it and nothing is in the way.</summary>
        public static bool LookedAt { get; private set; }

        DayNightCycle day;
        Camera cam;
        Texture3D rock;
        float nextLook, shown;
        GUIStyle style;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install() => new GameObject("The asteroid").AddComponent<Asteroid>();

        void Start()
        {
            rock = MakeRock();
            Shader.SetGlobalTexture("_AsteroidRock", rock);
        }

        void OnDestroy() { if (rock != null) Destroy(rock); Shader.SetGlobalVector("_AsteroidLook", Vector4.zero); LookedAt = false; }

        void LateUpdate()
        {
            if (day == null) day = FindAnyObjectByType<DayNightCycle>();
            if (cam == null) cam = Camera.main;
            if (TotalDays == 0 || day == null || cam == null)
            {
                Shader.SetGlobalVector("_AsteroidLook", Vector4.zero);
                LookedAt = false; shown = 0f;
                return;
            }
            float progress = Progress, radius = RadiusAt(progress);
            bool moon = Moon.Contains(cam.transform.position);   // black sky up there, also by day
            Shader.SetGlobalVector("_AsteroidDir", new Vector4(Direction.x, Direction.y, Direction.z, radius));
            Shader.SetGlobalVector("_AsteroidLook", new Vector4(1f, moon ? 1f : day.Night, 0.15f + radius * 3f, progress));

            // It tumbles very slowly, tilted so that you always see several sides of the blocks.
            var turn = Quaternion.Euler(24f, 0f, 14f) * Quaternion.Euler(0f, (float)(SharedClock.Seconds * 1.5 % 360.0), 0f);
            Shader.SetGlobalMatrix("_AsteroidTurn", Matrix4x4.Rotate(Quaternion.Inverse(turn)));

            if (Time.unscaledTime >= nextLook)
            {
                nextLook = Time.unscaledTime + 0.1f;
                LookedAt = Aimed(radius, moon);
            }
            shown = Mathf.MoveTowards(shown, LookedAt ? 1f : 0f, Time.unscaledDeltaTime * 6f);
        }

        bool Aimed(float radius, bool moon)
        {
            var eye = cam.transform;
            if (Vector3.Angle(eye.forward, Direction) > Mathf.Atan(radius) * Mathf.Rad2Deg + AsteroidSettings.AimDegrees) return false;
            if (!moon && WeatherSystem.Overcast > 0.6f) return false;   // rain clouds hide it
            return Clear(GameManager.Instance.World, eye.position, eye.forward);
        }

        /// <summary>The rock as 16 x 16 x 16 blocks: a lumpy ball of dark stone with veins of glowing ones. Always the same rock.</summary>
        public static Texture3D MakeRock()
        {
            const int n = 16;
            var px = new Color[n * n * n];
            float Rough(Vector3 p, float f, float o) => (Mathf.PerlinNoise(p.x * f + o, p.y * f + o + 3f) + Mathf.PerlinNoise(p.y * f + o + 17f, p.z * f + o + 5f) + Mathf.PerlinNoise(p.z * f + o + 31f, p.x * f + o + 11f)) / 3f;
            for (int z = 0; z < n; z++)
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                var c = (new Vector3(x, y, z) - Vector3.one * 7.5f) / 8f;
                float size = 0.99f - Mathf.Clamp01((Rough(c, 1.9f, 40f) - 0.36f) * 2.2f) * 0.42f;
                var stretched = new Vector3(c.x, c.y * 1.10f, c.z * 1.04f);
                if (stretched.magnitude > size) continue;   // empty
                float vein = Mathf.Abs(Rough(c, 2.3f, 90f) - 0.5f), shade = Rough(c, 4.7f, 7f);
                bool hot = vein < 0.022f;
                var stone = shade > 0.56f ? new Color(0.40f, 0.34f, 0.30f) : shade > 0.46f ? new Color(0.29f, 0.245f, 0.225f) : new Color(0.19f, 0.16f, 0.155f);
                var glow = vein < 0.010f ? new Color(1f, 0.62f, 0.20f) : new Color(0.95f, 0.36f, 0.08f);
                var v = hot ? glow : stone;
                px[(z * n + y) * n + x] = new Color(v.r, v.g, v.b, hot ? 1f : 0.5f);
            }
            var t = new Texture3D(n, n, n, TextureFormat.RGBA32, false) { name = "Asteroid rock", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            t.SetPixels(px);
            t.Apply(false, false);
            return t;
        }

        /// <summary>No rock, leaves or roof between here and the sky (glass and grass do not count).</summary>
        static bool Clear(VoxelWorld world, Vector3 from, Vector3 dir)
        {
            var last = new Vector3Int(int.MinValue, 0, 0);
            for (float d = 0.3f; d < 160f; d += 0.4f)
            {
                var c = Vector3Int.FloorToInt(from + dir * d);
                if (c == last) continue;
                last = c;
                var b = world.GetBlock(c.x, c.y, c.z);
                if (BlockInfo.IsOpaque(b) || BlockInfo.IsLiquid(b)) return false;
            }
            return true;
        }

        void OnGUI()
        {
            if (shown <= 0f || Event.current.type != EventType.Repaint) return;
            var gm = GameManager.Instance;
            if (gm == null || !gm.InGame || gm.Paused || gm.Dead || gm.InventoryOpen || gm.Choosing) return;
            UiKit.Begin();
            float s = UiKit.S;
            if (style == null) style = new GUIStyle(UiKit.Center) { fontStyle = FontStyle.Bold, wordWrap = false };
            style.fontSize = Mathf.RoundToInt(18f * s);
            string text = Text(DaysLeft);
            float w = style.CalcSize(new GUIContent(text)).x + 32f * s, h = 34f * s;
            var r = new Rect((Screen.width - w) / 2f, Screen.height / 2f + 30f * s, w, h);
            var was = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, shown);
            Glass.Box(r, Glass.Fill, 10f * s);
            Glass.Ring(r, Glass.A(Glass.Orange, 0.7f), Mathf.Max(1f, 1.4f * s), 10f * s);
            GUI.Label(r, text, style);
            GUI.color = was;
        }
    }
}
