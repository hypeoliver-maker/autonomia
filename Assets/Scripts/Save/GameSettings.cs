using System;
using UnityEngine;

namespace Autonomia
{
    public enum ShadowLevel { Off, Low, Medium, High }
    public enum CloudLevel { Off, Simple, Full }
    public enum FogLevel { Far, Normal, Near }
    /// <summary>Potato: slow computers. Standard: how the game is meant to look. NASA Database: the strongest ones.</summary>
    public enum GraphicsPreset { Potato, Standard, NasaDatabase, Custom }
    /// <summary>What kind of sound something is: each has its own volume (Settings, Sound).</summary>
    public enum SoundGroup { Player, Creatures, Machines, Weather, Interface }

    /// <summary>
    /// Everything on the settings screen (UI/OptionsMenu.cs), kept in PlayerPrefs. Read here, a value costs nothing: it is remembered.
    /// The settings that need the graphics card told (VideoVersion) are put to work by Menu/VideoSettings.cs.
    /// </summary>
    public static class GameSettings
    {
        /// <summary>Goes up whenever a picture setting changed.</summary>
        public static int VideoVersion { get; private set; } = 1;
        static Action forget;
        /// <summary>For speed tests: changes count, but are not kept, so the player's own settings stay as they are.</summary>
        public static bool Trial;

        /// <summary>One remembered number (switches are 0 and 1, lists are their position).</summary>
        sealed class Value
        {
            readonly string key; readonly Func<float> first; readonly float min, max; readonly bool video;
            float now; bool read;
            public Value(string key, float first, float min, float max, bool video = false) : this(key, () => first, min, max, video) { }
            public Value(string key, Func<float> first, float min, float max, bool video)
            {
                this.key = key; this.first = first; this.min = min; this.max = max; this.video = video;
                forget += () => { PlayerPrefs.DeleteKey(key); read = false; };
            }
            // Switches were whole numbers before there were so many settings: both kinds are read.
            float Load() { float f = PlayerPrefs.GetFloat(key, float.NaN); if (float.IsNaN(f)) { int i = PlayerPrefs.GetInt(key, int.MinValue); f = i == int.MinValue ? first() : i; } return Mathf.Clamp(f, min, max); }
            public float V
            {
                get { if (!read) { now = Load(); read = true; } return now; }
                set
                {
                    value = Mathf.Clamp(value, min, max);
                    if (read && value == now) return;
                    now = value; read = true;
                    if (!Trial) { PlayerPrefs.DeleteKey(key); PlayerPrefs.SetFloat(key, value); }   // deleted first: it may be there as the other kind
                    if (video) VideoVersion++;
                }
            }
            public bool On { get => V > 0.5f; set => V = value ? 1f : 0f; }
            public int I { get => Mathf.RoundToInt(V); set => V = value; }
        }

        // ---- sound ----
        static readonly Value master = new Value("vol.master", 0.8f, 0f, 1f), sfx = new Value("vol.sfx", 1f, 0f, 1f), music = new Value("vol.music", 0.6f, 0f, 1f);
        static readonly Value[] groups =
        {
            new Value("vol.player", 1f, 0f, 1f), new Value("vol.creatures", 1f, 0f, 1f), new Value("vol.machines", 1f, 0f, 1f), new Value("vol.weather", 1f, 0f, 1f), new Value("vol.interface", 1f, 0f, 1f),
        };
        static readonly Value muteAway = new Value("vol.muteAway", 0f, 0f, 1f);
        public static float MasterVolume { get => master.V; set { master.V = value; AudioListener.volume = master.V; } }
        /// <summary>All sound effects together.</summary>
        public static float SfxVolume { get => sfx.V; set => sfx.V = value; }
        /// <summary>The music alone (Audio/MusicPlayer.cs).</summary>
        public static float MusicVolume { get => music.V; set => music.V = value; }
        /// <summary>One kind of sound alone, as set on the settings screen.</summary>
        public static float GroupVolume(SoundGroup g) => groups[(int)g].V;
        public static void SetGroupVolume(SoundGroup g, float v) => groups[(int)g].V = v;
        /// <summary>What a sound of this kind is multiplied with (the master volume comes on top, in the listener).</summary>
        public static float Volume(SoundGroup g) => sfx.V * groups[(int)g].V;
        /// <summary>No sound while another window is in front.</summary>
        public static bool MuteAway { get => muteAway.On; set => muteAway.On = value; }

        // ---- screen ----
        static readonly Value fov = new Value("video.fov", 70f, 50f, 110f);
        static readonly Value mode = new Value("video.fullscreen", 0f, 0f, 2f), wide = new Value("video.w", 0f, 0f, 16384f), high = new Value("video.h", 0f, 0f, 16384f);
        static readonly Value vsync = new Value("video.vsync", 1f, 0f, 1f, true), fps = new Value("video.fps", 0f, 0f, 1000f, true), scale = new Value("video.scale", 1f, 0.5f, 1f, true);
        static readonly Value bright = new Value("video.bright", 1f, 0.6f, 1.6f, true), contrast = new Value("video.contrast", 1f, 0.7f, 1.4f, true), colour = new Value("video.colour", 1f, 0f, 1.6f, true);

        /// <summary>Field of view (POV) in degrees.</summary>
        public static float Fov { get => fov.V; set => fov.V = value; }
        /// <summary>0 in a window, 1 fullscreen without a frame, 2 fullscreen alone on the screen.</summary>
        public static int ScreenMode { get => mode.I; set { mode.I = value; ApplyScreen(); } }
        /// <summary>F11: between fullscreen and a window.</summary>
        public static bool Fullscreen
        {
#if UNITY_EDITOR
            get => mode.I != 0;   // the editor Game view cannot go fullscreen; use Maximize On Play there
#else
            get => Screen.fullScreen;
#endif
            set => ScreenMode = value ? 1 : 0;
        }
        /// <summary>The picture size (0 x 0 = as big as the screen, or 1280 x 720 in a window).</summary>
        public static Vector2Int Resolution { get => new Vector2Int(wide.I, high.I); set { wide.I = value.x; high.I = value.y; ApplyScreen(); } }
        public static bool VSync { get => vsync.On; set => vsync.On = value; }
        /// <summary>0 = no limit. Counts only without VSync.</summary>
        public static int FpsLimit { get => fps.I; set => fps.I = value; }
        /// <summary>The world is drawn at this share of the picture size and stretched; the menus stay sharp.</summary>
        public static float RenderScale { get => scale.V; set => scale.V = value; }
        public static float Brightness { get => bright.V; set => bright.V = value; }
        public static float Contrast { get => contrast.V; set => contrast.V = value; }
        public static float Saturation { get => colour.V; set => colour.V = value; }

        // ---- graphics ----
        static readonly Value fancy = new Value("video.fancy", 1f, 0f, 1f, true);
        static readonly Value view = new Value("video.view", 8f, 4f, 48f, true), msaa = new Value("video.msaa", 2f, 0f, 8f, true);
        static readonly Value shadows = new Value("video.shadows", 3f, 0f, 3f, true), shadowFar = new Value("video.shadowFar", 110f, 40f, 240f, true), shadowSoft = new Value("video.shadowSoft", 1f, 0f, 1f, true);
        static readonly Value clouds = new Value("video.clouds", 2f, 0f, 2f, true), bloom = new Value("video.bloom", 1f, 0f, 2f, true), water = new Value("video.water", 1f, 0f, 1f, true);
        static readonly Value grass = new Value("video.grass", () => fancy.On ? 56f : 30f, 0f, 100f, true), grassThick = new Value("video.grassThick", 1f, 0.25f, 1f, true), sway = new Value("video.sway", 1f, 0f, 1f, true);
        static readonly Value fog = new Value("video.fog", 1f, 0f, 2f, true), bits = new Value("video.particles", 1f, 0f, 1f, true);

        /// <summary>Sunlight, shade and sky colours of the game's own look (Look/). Off = flat light, the light version for slower computers.</summary>
        public static bool FancyLook { get => fancy.On; set => fancy.On = value; }
        /// <summary>How many chunks of 20 blocks you see each way.</summary>
        public static int ViewChunks { get => view.I; set => view.I = value; }
        /// <summary>Smooth edges: 0, 2, 4 or 8 samples.</summary>
        public static int AntiAliasing { get => msaa.I; set => msaa.I = value; }
        public static ShadowLevel Shadows { get => (ShadowLevel)shadows.I; set => shadows.I = (int)value; }
        public static float ShadowDistance { get => shadowFar.V; set => shadowFar.V = value; }
        public static bool SoftShadows { get => shadowSoft.On; set => shadowSoft.On = value; }
        public static CloudLevel Clouds { get => (CloudLevel)clouds.I; set => clouds.I = (int)value; }
        /// <summary>The glow round bright things: 1 as the game was made, 0 none.</summary>
        public static float Bloom { get => bloom.V; set => bloom.V = value; }
        public static bool WaterMirror { get => water.On; set => water.On = value; }
        /// <summary>Tufts of grass this many blocks round you; below 10 there are none.</summary>
        public static float GrassDistance { get => grass.V; set => grass.V = value; }
        public static float GrassDensity { get => grassThick.V; set => grassThick.V = value; }
        /// <summary>Grass, flowers and leaves move in the wind.</summary>
        public static bool Sway { get => sway.On; set => sway.On = value; }
        public static FogLevel Fog { get => (FogLevel)fog.I; set => fog.I = (int)value; }
        /// <summary>Rain drops, chips, smoke and sparks: how many of them.</summary>
        public static float Particles { get => bits.V; set => bits.V = value; }

        // ---- how the world is brought in (World/VoxelWorldStream.cs) ----
        static readonly Value simulation = new Value("perf.simulation", 8f, 4f, 16f, true), caveFar = new Value("perf.caves", 8f, 2f, 24f, true), detail = new Value("perf.detail", 6f, 1f, 24f, true), distant = new Value("perf.distant", 16f, 0f, 48f, true);
        static readonly Value buildTime = new Value("perf.buildTime", 3f, 1f, 12f, true), workerCount = new Value("perf.workers", 0f, 0f, 16f);
        /// <summary>Machines, crops and liquids run this many chunks round every player, also when the view goes further.</summary>
        public static int SimulationChunks { get => simulation.I; set => simulation.I = value; }
        /// <summary>Caves are drawn this many chunks away.</summary>
        public static int CaveChunks { get => caveFar.I; set => caveFar.I = value; }
        /// <summary>Ore lumps, raised machine parts, pebbles and sticks are drawn this many chunks away.</summary>
        public static int DetailChunks { get => detail.I; set => detail.I = value; }
        /// <summary>From this many chunks on land is drawn in steps of 2 blocks, and from twice as far in steps of 4. 0 = every block, however far.</summary>
        public static int DistantLand { get => distant.I; set => distant.I = value; }
        /// <summary>At most this many milliseconds of a frame go to putting finished chunks into the world.</summary>
        public static float BuildTime { get => buildTime.V; set => buildTime.V = value; }
        /// <summary>Threads that make land in the background, 0 = as many as suits this computer. Counts from the next world on.</summary>
        public static int Workers { get => workerCount.I; set => workerCount.I = value; }

        static readonly Value machineFar = new Value("perf.machines", 30f, 6f, 60f, true), slant = new Value("perf.slant", 1f, 0f, 1f, true);
        /// <summary>Fans, flames and hammers of machines move, and items show in pipes, this many blocks away (the items 1.6 times as far). The machines work everywhere.</summary>
        public static float MachineRange { get => machineFar.V; set => machineFar.V = value; }
        /// <summary>Textures seen at a slant stay sharp (anisotropic filtering).</summary>
        public static bool SlantTextures { get => slant.On; set => slant.On = value; }

        // Potato, Standard, NASA Database (Oliver, 24 Dec 2026). Standard is how the game was made to look.
        static readonly (Value v, float[] at)[] presets =
        {
            (fancy, new[] { 1f, 1f, 1f }), (view, new[] { 5f, 8f, 48f }), (msaa, new[] { 0f, 2f, 4f }),
            (shadows, new[] { 0f, 3f, 3f }), (shadowFar, new[] { 60f, 110f, 240f }), (shadowSoft, new[] { 0f, 1f, 1f }),
            (clouds, new[] { 1f, 2f, 2f }), (bloom, new[] { 0f, 1f, 1f }), (water, new[] { 0f, 1f, 1f }),
            (grass, new[] { 24f, 56f, 100f }), (grassThick, new[] { 0.5f, 1f, 1f }), (sway, new[] { 0f, 1f, 1f }), (bits, new[] { 0.4f, 1f, 1f }),
            (simulation, new[] { 5f, 8f, 10f }), (caveFar, new[] { 3f, 8f, 16f }), (detail, new[] { 2f, 6f, 12f }), (distant, new[] { 16f, 16f, 24f }),
            (buildTime, new[] { 2f, 3f, 4f }), (machineFar, new[] { 14f, 30f, 60f }), (slant, new[] { 1f, 1f, 1f }),
        };
        const int PresetCount = 3;
        public static readonly string[] PresetNames = { "Potato", "Standard", "NASA Database", "Custom" };

        public static GraphicsPreset Preset
        {
            get
            {
                for (int p = 0; p < PresetCount; p++) if (Array.TrueForAll(presets, x => Mathf.Abs(x.v.V - x.at[p]) < 0.01f)) return (GraphicsPreset)p;
                return GraphicsPreset.Custom;
            }
            set { if (value != GraphicsPreset.Custom) foreach (var x in presets) x.v.V = x.at[(int)value]; }
        }

        // ---- interface ----
        static readonly Value debug = new Value("video.debug", 1f, 0f, 1f), hud = new Value("ui.hud", 1f, 0.7f, 1.4f), cross = new Value("ui.crosshair", 1f, 0f, 1f), bob = new Value("ui.bob", 1f, 0f, 1f), tilt = new Value("ui.tilt", 0.5f, 0f, 1f);
        /// <summary>Where you are and the frames per second, at the top left.</summary>
        public static bool ShowDebug { get => debug.On; set => debug.On = value; }
        /// <summary>Hearts, hotbar and minimap: their size.</summary>
        public static float HudScale { get => hud.V; set => hud.V = value; }
        public static bool Crosshair { get => cross.On; set => cross.On = value; }
        /// <summary>How much the hand and what it holds swing while you walk and look round.</summary>
        public static float HandSway { get => bob.V; set => bob.V = value; }
        /// <summary>How much the camera leans with a blow, with your run and when you land. 0 = it never does.</summary>
        public static float CameraMotion { get => tilt.V; set => tilt.V = value; }

        // ---- controls ----
        static readonly Value sens = new Value("ctl.sens", 2.5f, 0.5f, 6f), invert = new Value("ctl.invertY", 0f, 0f, 1f);
        public static float Sensitivity { get => sens.V; set => sens.V = value; }
        public static bool InvertY { get => invert.On; set => invert.On = value; }

        static void ApplyScreen()
        {
#if !UNITY_EDITOR
            var native = Display.main;
            int w = wide.I, h = high.I;
            if (mode.I == 0)
            {
                if (w == 0 || h == 0 || w >= native.systemWidth && h >= native.systemHeight) { w = Mathf.Min(1280, native.systemWidth); h = Mathf.Min(720, native.systemHeight); }
            }
            else if (w == 0 || h == 0) { w = native.systemWidth; h = native.systemHeight; }
            Screen.SetResolution(w, h, mode.I == 0 ? FullScreenMode.Windowed : mode.I == 2 ? FullScreenMode.ExclusiveFullScreen : FullScreenMode.FullScreenWindow);
#endif
        }

        public static void Apply()
        {
            AudioListener.volume = MasterVolume;
            VideoVersion++;
            if (PlayerPrefs.HasKey("video.fullscreen") && mode.I != 0 || wide.I > 0) ApplyScreen();   // never chosen: as the game started
        }

        public static void ResetAll()
        {
            forget();
            Keys.ResetAll();
            Apply();
            Save();
        }

        public static void Save() => PlayerPrefs.Save();
    }
}
