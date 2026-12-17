using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The game's look: a full-screen filter on the main camera (Resources/IndustrialFilter.shader).
    /// The screen is drawn at 1/pixelScale resolution and blown back up with hard pixel edges, then
    /// greyed, toned, posterized, grained and vignetted. It attaches itself to whatever camera is
    /// Camera.main, so no other code has to set it up. The UI is drawn on top and stays sharp.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class IndustrialFilter : MonoBehaviour
    {
        /// <summary>Turn the whole filter on or off (for an options toggle later).</summary>
        public static bool Enabled = true;

        [Tooltip("Draw the screen at 1/N resolution for chunky pixels. 1 = full resolution.")]
        [Range(1, 6)] public int pixelScale = 2;
        [Range(0f, 1.5f)] public float saturation = 0.62f;
        [Range(0.5f, 2f)] public float contrast = 1.12f;
        [Tooltip("Colour steps per channel. 0 turns it off.")]
        [Range(0, 64)] public int levels = 24;
        [Range(0f, 0.3f)] public float grain = 0.05f;
        [Range(0f, 2f)] public float vignette = 0.75f;
        public Color shadowTint = new Color(0.88f, 0.95f, 1.04f);
        public Color highlightTint = new Color(1.06f, 1.00f, 0.90f);

        Material mat;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook()
        {
            Camera.onPreCull -= AttachTo;
            Camera.onPreCull += AttachTo;
        }

        static Camera lastSeen;

        static void AttachTo(Camera c)
        {
            if (c == lastSeen || c != Camera.main) return;
            lastSeen = c;
            if (c.GetComponent<IndustrialFilter>() == null) c.gameObject.AddComponent<IndustrialFilter>();
        }

        void Awake()
        {
            var shader = Resources.Load<Shader>("IndustrialFilter");
            if (shader == null || !shader.isSupported) { enabled = false; return; }
            mat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        }

        void OnDestroy()
        {
            if (mat != null) Destroy(mat);
        }

        void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            if (!Enabled || mat == null) { Graphics.Blit(src, dst); return; }

            mat.SetFloat("_Saturation", saturation);
            mat.SetFloat("_Contrast", contrast);
            mat.SetFloat("_Levels", levels);
            mat.SetFloat("_Grain", grain);
            mat.SetFloat("_GrainSeed", Mathf.Floor(Time.unscaledTime * 12f) % 97f); // grain changes 12 times a second
            mat.SetFloat("_Vignette", vignette);
            mat.SetColor("_ShadowTint", shadowTint);
            mat.SetColor("_HighlightTint", highlightTint);

            int scale = Mathf.Max(1, pixelScale);
            if (scale == 1) { Graphics.Blit(src, dst, mat); return; }

            var low = RenderTexture.GetTemporary(Mathf.Max(1, src.width / scale), Mathf.Max(1, src.height / scale), 0, src.format);
            low.filterMode = FilterMode.Point;
            Graphics.Blit(src, low, mat);
            Graphics.Blit(low, dst);
            RenderTexture.ReleaseTemporary(low);
        }
    }
}
