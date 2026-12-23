using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// What is seen behind the title menu: short scenes from the game itself, one after the other (Menu/MenuShots.cs has the scenes). They
    /// play in a world that is never saved. While one is running, the land for the next is built out of sight, and the
    /// change is a slow dissolve. Never any player in them. It stops the moment a world is entered.
    /// </summary>
    [DefaultExecutionOrder(-90)]
    public sealed class MenuScenes : MonoBehaviour
    {
        /// <summary>The world all scenes are in. Each scene has its place in it noted down (MenuScene.Hint); should the land there ever change, the scene looks for another place itself.</summary>
        public const int Seed = 4711;
        const float Dissolve = 1.8f;

        static MenuScenes me;
        /// <summary>A scene is on (or being built): grass, light and actors work as in a game.</summary>
        public static bool Running => me != null && me.on;
        /// <summary>The time the clouds and the wind go by.</summary>
        public static double Clock => me != null ? me.clock : 0;
        /// <summary>How much of the sky is clouds (Look/Look.cs), and how dark the night is on the land (Weather/WeatherSystem.cs; 1 is the game's own).</summary>
        public static float Cover => me != null && me.now != null ? me.now.Cover : 0.3f;
        public static float Dim => me != null && me.now != null ? me.now.Dim : 1f;
        /// <summary>Extra lamps of the scene (Lighting/LightSystem.cs).</summary>
        public static readonly List<(Vector3 at, float radius, Color colour)> Lamps = new List<(Vector3, float, Color)>();

        bool on;
        double clock;
        MenuScene[] scenes;
        MenuScene now, next;
        int nextIndex;
        bool ready;                    // the next scene has its place and its land
        Coroutine work;
        RenderTexture last;            // the last picture of the scene before
        float lastAlpha, dark = 1f;
        DayNightCycle day;
        float tilt;                    // what the sky was before
        Camera cam;
        GameManager gm;

        /// <summary>Only for the picture tool: stays on one scene.</summary>
        internal static bool Hold;

        public static void Begin(GameManager gm)
        {
            if (me == null) me = gm.gameObject.AddComponent<MenuScenes>();
            me.StartUp(gm);
        }

        /// <summary>A world is about to be entered: all actors and lamps go, the sky and the camera are put back.</summary>
        public static void End()
        {
            if (me != null && me.on) me.ShutDown();
        }

        void StartUp(GameManager game)
        {
            gm = game;
            if (on) ShutDown();
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;   // the automatic checks have no screen
            on = true;
            dark = 1f; lastAlpha = 0f;
            clock = 0;
            scenes = MenuScene.All();
            nextIndex = 0;
            now = next = null;
            VoxelWorld.Boost = 5;      // nobody sees anything yet: build fast
        }

        void ShutDown()
        {
            on = false;
            if (work != null) StopCoroutine(work);
            work = null;
            now?.Leave(); next?.Leave();
            now = next = null;
            Lamps.Clear();
            VoxelWorld.Ahead = null;
            VoxelWorld.Boost = 0;
            Shader.SetGlobalFloat("_MoonGrow", 0f);
            if (day != null) { day.paused = false; day.pathTilt = 25f; day.timeOfDay = 0.30f; }
            if (cam != null) { cam.transform.localPosition = Vector3.zero; cam.transform.localRotation = Quaternion.identity; }
            if (last != null) { last.Release(); Destroy(last); last = null; }
        }

        void OnDestroy() { if (me == this) { ShutDown(); me = null; } }

        void Update()
        {
            if (!on) return;
            if (gm.InGame) { ShutDown(); return; }
            if (cam == null) cam = Camera.main;
            if (day == null) day = FindAnyObjectByType<DayNightCycle>();
            if (cam == null || day == null || gm.World.Generator == null) return;
            day.paused = true;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

            if (next == null && work == null && !(Hold && now != null)) work = StartCoroutine(Prepare());
            if (next != null && ready && (now == null || now.T >= now.Length - Dissolve * 0.5f)) Cut();
            if (now == null) return;
            now.T += dt;
            clock = now.CloudsFrom + now.T * now.CloudSpeed;
            now.Tick(gm.World, now.T, dt);
            day.pathTilt = now.Tilt;
            day.timeOfDay = Mathf.Repeat(now.Time + now.TimeSpeed * now.T, 1f);
            Shader.SetGlobalFloat("_MoonGrow", now.MoonGrow);
            if (lastAlpha > 0f) lastAlpha -= dt / Dissolve;
            if (dark > 0f) dark -= dt / 1.6f;
            Place();
        }

        void LateUpdate() { if (on && now != null && !gm.InGame) Place(); }

        // The player stands (unseen, unmoving) where the camera is: land, grass and light are built round it.
        void Place()
        {
            gm.Player.transform.position = now.Eye - Vector3.up * 1.62f;
            cam.transform.SetPositionAndRotation(now.Eye, now.View);
            cam.fieldOfView = now.Fov;
        }

        IEnumerator Prepare()
        {
            ready = false;
            var scene = scenes[nextIndex];
            nextIndex = (nextIndex + 1) % scenes.Length;
            if (scene.Broken) { work = null; if (System.Array.TrueForAll(scenes, s => s.Broken)) { on = false; dark = 0f; } yield break; }
            var world = gm.World;
            scene.T = 0f;
            scene.Lens = cam;
            // Its noted place, once the land there is loaded; else a search round it, a little every frame.
            yield return Load(scene.Hint);
            bool found = scene.Try(world, scene.Hint);
            if (!found)
            {
                Debug.Log($"[Menu] scene {scene.GetType().Name}: looking for a new place");
                var watch = System.Diagnostics.Stopwatch.StartNew();
                foreach (var spot in scene.Around(scene.Hint, 24f, 900))
                {
                    if (watch.ElapsedMilliseconds > 5) { yield return null; watch.Restart(); }
                    if (!scene.Quick(world, spot)) continue;
                    if (scene.Try(world, spot)) { found = true; break; }
                }
            }
            if (!found) { scene.Broken = true; work = null; yield break; }
            yield return Load(new Vector3(scene.Eye.x, scene.Eye.y, scene.Eye.z));
            next = scene;
            scene.Enter(world);
            for (float t = 0f; t < 1.2f && now != null; t += Time.unscaledDeltaTime) yield return null;   // the actors find their feet
            ready = true;
            work = null;
        }

        IEnumerator Load(Vector3 at)
        {
            VoxelWorld.Ahead = at;
            if (now == null) gm.Player.transform.position = at.y > 1f ? at : new Vector3(at.x, gm.World.Generator.Height((int)at.x, (int)at.z) + 3f, at.z);
            yield return null; yield return null;
            while (VoxelWorld.AheadLeft > 0) yield return null;
        }

        /// <summary>The new scene goes on. The last picture of the old one stays on the screen and fades away.</summary>
        void Cut()
        {
            if (now != null)
            {
                int w = Mathf.Max(16, Screen.width), h = Mathf.Max(16, Screen.height);
                if (last == null || last.width != w || last.height != h)
                {
                    if (last != null) { last.Release(); Destroy(last); }
                    last = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { name = "Last scene" };
                }
                var was = cam.targetTexture;
                cam.targetTexture = last;
                cam.Render();
                cam.targetTexture = was;
                lastAlpha = 1f;
                now.Leave();
            }
            now = next;
            next = null;
            ready = false;
            now.T = 0f;
            VoxelWorld.Boost = 0;
            VoxelWorld.Ahead = null;
        }

        /// <summary>Behind the menu, over the world (from OnGUI): the dissolve, and the dark while the first scene is built.</summary>
        public static void DrawFade()
        {
            if (me == null || !me.on || Event.current.type != EventType.Repaint) return;
            var all = new Rect(0, 0, Screen.width, Screen.height);
            var keep = GUI.color;
            if (me.lastAlpha > 0f && me.last != null)
            {
                GUI.color = new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, me.lastAlpha));
                GUI.DrawTexture(all, me.last, ScaleMode.StretchToFill, false);
            }
            if (me.dark > 0f) UiKit.Fill(all, new Color(0.018f, 0.028f, 0.055f, Mathf.SmoothStep(0f, 1f, me.dark)));
            GUI.color = keep;
        }

        // ---- the picture tool (Menu/MenuShot.cs) ----

        /// <summary>Goes to this scene now and stays there.</summary>
        internal static IEnumerator Show(MenuScene scene)
        {
            Hold = true;
            if (me.work != null) me.StopCoroutine(me.work);
            me.work = null;
            me.next?.Leave(); me.next = null;
            VoxelWorld.Boost = 6;
            int at = System.Array.FindIndex(me.scenes, s => s.GetType() == scene.GetType());
            me.scenes[at] = scene;
            me.nextIndex = at;
            me.now?.Leave(); me.now = null;
            scene.Broken = false;
            while (me.now != scene && !scene.Broken) yield return null;
            me.dark = me.lastAlpha = 0f;
        }
        internal static MenuScene Now => me != null ? me.now : null;
        internal static void PlaceNow() { if (me != null && me.on && me.now != null) me.Place(); }
    }
}
