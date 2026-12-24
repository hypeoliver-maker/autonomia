using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Puts the picture settings (Save/GameSettings.cs) to work on the camera: view distance and fog, smooth edges, frame limit, render scale,
    /// clouds and wind. Shadows, water and bloom are Look/Look.cs, grass is Nature/GrassField.cs. Sits on the main camera.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public sealed class VideoSettings : MonoBehaviour
    {
        /// <summary>How far you see, in blocks.</summary>
        public static float View => GameSettings.ViewChunks * WorldSettings.ChunkSize;
        static readonly float[] start = { 0.80f, 0.55f, 0.18f }, end = { 0.99f, 0.97f, 0.74f };
        /// <summary>Where the haze begins and where it hides everything, in clear weather (the weather and caves bring it closer).</summary>
        public static float FogStart => View * start[(int)GameSettings.Fog];
        public static float FogEnd => View * end[(int)GameSettings.Fog];

        Camera cam, stretch;
        RenderTexture small;
        int applied = -1;

        void Awake() => cam = GetComponent<Camera>();

        void OnEnable() => Apply();

        void Apply()
        {
            applied = GameSettings.VideoVersion;
            cam.farClipPlane = View * 1.6f;
            RenderSettings.fogStartDistance = FogStart;
            RenderSettings.fogEndDistance = FogEnd;
            QualitySettings.vSyncCount = GameSettings.VSync ? 1 : 0;
            Application.targetFrameRate = GameSettings.VSync || GameSettings.FpsLimit == 0 ? -1 : GameSettings.FpsLimit;
            QualitySettings.antiAliasing = GameSettings.AntiAliasing;
            QualitySettings.anisotropicFiltering = GameSettings.SlantTextures ? AnisotropicFiltering.ForceEnable : AnisotropicFiltering.Disable;
            cam.allowMSAA = GameSettings.AntiAliasing > 1;
            Shader.SetGlobalFloat("_CloudsOff", GameSettings.Clouds == CloudLevel.Off ? 1f : GameSettings.Clouds == CloudLevel.Simple ? 0.5f : 0f);
            Shader.SetGlobalFloat("_StandStill", GameSettings.Sway ? 0f : 1f);
        }

        // Render scale: the world is drawn into a smaller picture, and an empty second camera stretches that over the screen.
        // Outside the drawing itself the main camera has no picture of its own, so its screen positions (name tags) stay right.
        void LateUpdate()
        {
            if (applied != GameSettings.VideoVersion) Apply();
            float k = GameSettings.RenderScale;
            if (k > 0.99f || cam.pixelWidth < 64)
            {
                if (stretch != null) { stretch.enabled = false; Drop(); }
                return;
            }
            int w = Mathf.Max(64, Mathf.RoundToInt(Screen.width * k)), h = Mathf.Max(64, Mathf.RoundToInt(Screen.height * k)), aa = Mathf.Max(1, GameSettings.AntiAliasing);
            if (small == null || small.width != w || small.height != h || small.antiAliasing != aa)
            {
                Drop();
                small = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = aa, filterMode = FilterMode.Bilinear, name = "Render scale" };
            }
            if (stretch == null)
            {
                stretch = new GameObject("Render scale").AddComponent<Camera>();
                stretch.cullingMask = 0;
                stretch.clearFlags = CameraClearFlags.Nothing;
                stretch.depth = cam.depth + 5f;
                stretch.allowHDR = stretch.allowMSAA = false;
                stretch.gameObject.AddComponent<Stretch>().Owner = this;
            }
            stretch.enabled = true;
            cam.targetTexture = small;
        }

        void Drop()
        {
            if (small == null) return;
            if (cam != null && cam.targetTexture == small) cam.targetTexture = null;
            small.Release(); Destroy(small); small = null;
        }

        void OnDestroy() => Drop();

        void OnApplicationFocus(bool front) => AudioListener.volume = front || !GameSettings.MuteAway ? GameSettings.MasterVolume : 0f;

        sealed class Stretch : MonoBehaviour
        {
            public VideoSettings Owner;
            void OnPreCull() { if (Owner != null) Owner.cam.targetTexture = null; }
            void OnPostRender() { if (Owner != null && Owner.small != null) Graphics.Blit(Owner.small, (RenderTexture)null); }
        }
    }
}
