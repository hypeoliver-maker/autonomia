using UnityEngine;

namespace Autonomia
{
    /// <summary>All user options, stored in PlayerPrefs. Music has no tracks yet; its volume is kept for later.</summary>
    public static class GameSettings
    {
        static float F(string key, float def) => PlayerPrefs.GetFloat(key, def);
        static void SetF(string key, float v) => PlayerPrefs.SetFloat(key, v);
        static bool B(string key, bool def) => PlayerPrefs.GetInt(key, def ? 1 : 0) == 1;
        static void SetB(string key, bool v) => PlayerPrefs.SetInt(key, v ? 1 : 0);

        // ---- sound ----
        public static float MasterVolume { get => F("vol.master", 0.8f); set { SetF("vol.master", Mathf.Clamp01(value)); AudioListener.volume = Mathf.Clamp01(value); } }
        public static float SfxVolume { get => F("vol.sfx", 1f); set => SetF("vol.sfx", Mathf.Clamp01(value)); }
        public static float MusicVolume { get => F("vol.music", 0.6f); set => SetF("vol.music", Mathf.Clamp01(value)); }

        // ---- video ----
        /// <summary>Field of view (POV) in degrees.</summary>
        public static float Fov { get => F("video.fov", 70f); set => SetF("video.fov", Mathf.Clamp(value, 50f, 110f)); }
        public static bool Fullscreen
        {
#if UNITY_EDITOR
            get => B("video.fullscreen", false);   // the editor Game view cannot go fullscreen; use Maximize On Play there
#else
            get => Screen.fullScreen;
#endif
            set
            {
                SetB("video.fullscreen", value);
#if !UNITY_EDITOR
                Screen.fullScreenMode = value ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
                if (!value && Screen.width >= Screen.currentResolution.width) Screen.SetResolution(1280, 720, false);
#endif
            }
        }
        public static bool VSync { get => B("video.vsync", true); set { SetB("video.vsync", value); QualitySettings.vSyncCount = value ? 1 : 0; } }
        /// <summary>Sun shadows, clouds, mirroring water, bloom and longer grass (Look/). Off = the light, plain look for slower computers.</summary>
        public static bool FancyLook { get => B("video.fancy", true); set => SetB("video.fancy", value); }
        public static bool ShowDebug { get => B("video.debug", true); set => SetB("video.debug", value); }

        // ---- controls ----
        public static float Sensitivity { get => F("ctl.sens", 2.5f); set => SetF("ctl.sens", Mathf.Clamp(value, 0.5f, 6f)); }
        public static bool InvertY { get => B("ctl.invertY", false); set => SetB("ctl.invertY", value); }

        public static void Apply()
        {
            AudioListener.volume = MasterVolume;
            QualitySettings.vSyncCount = VSync ? 1 : 0;
            if (PlayerPrefs.HasKey("video.fullscreen") && PlayerPrefs.GetInt("video.fullscreen") == 1) Fullscreen = true;
        }

        public static void ResetAll()
        {
            foreach (var k in new[] { "vol.master", "vol.sfx", "vol.music", "video.fov", "video.fullscreen", "video.vsync", "video.debug", "video.fancy", "ctl.sens", "ctl.invertY" })
                PlayerPrefs.DeleteKey(k);
            Apply();
            Save();
        }

        public static void Save() => PlayerPrefs.Save();
    }
}
