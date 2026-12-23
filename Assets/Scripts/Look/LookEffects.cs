using UnityEngine;

namespace Autonomia
{
    /// <summary>Bloom and a gentle light curve over the finished picture (Resources/LookPost.shader). Both fade to nothing underground, so caves
    /// look exactly as before. Last come the player's own brightness, contrast and colour (Settings), which count everywhere.</summary>
    public sealed class LookEffects : MonoBehaviour
    {
        Material post;
        readonly RenderTexture[] step = new RenderTexture[5];

        /// <summary>The player changed brightness, contrast or colour.</summary>
        public static bool OwnColours => Mathf.Abs(GameSettings.Brightness - 1f) > 0.005f || Mathf.Abs(GameSettings.Contrast - 1f) > 0.005f || Mathf.Abs(GameSettings.Saturation - 1f) > 0.005f;

        void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            if (post == null || !OwnColours) { Glow(src, dst); return; }
            var before = RenderTexture.GetTemporary(src.width, src.height, 0, src.format);
            Glow(src, before);
            post.SetVector("_Own", new Vector4(GameSettings.Brightness, GameSettings.Contrast, GameSettings.Saturation, 0f));
            Graphics.Blit(before, dst, post, 4);
            RenderTexture.ReleaseTemporary(before);
        }

        void Glow(RenderTexture src, RenderTexture dst)
        {
            if (post == null) { var s = Resources.Load<Shader>("LookPost"); if (s == null || !s.isSupported) { Graphics.Blit(src, dst); enabled = false; return; } post = new Material(s); }
            float amount = Look.Outdoors * (1f - CaveFog.Current);
            if (amount <= 0.01f || !GameSettings.FancyLook) { Graphics.Blit(src, dst); return; }
            int w = src.width / 2, h = src.height / 2, n = 0;
            var from = src;
            for (; n < step.Length && h > 8 && GameSettings.Bloom > 0.01f; n++, w /= 2, h /= 2)
            {
                step[n] = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.DefaultHDR);
                step[n].filterMode = FilterMode.Bilinear;
                Graphics.Blit(from, step[n], post, n == 0 ? 0 : 1);
                from = step[n];
            }
            for (int k = n - 1; k > 0; k--) Graphics.Blit(step[k], step[k - 1], post, 2);   // adds the wider glow to the narrower one
            post.SetFloat("_Amount", amount);
            post.SetFloat("_Glow", n == 0 ? 0f : GameSettings.Bloom);
            post.SetTexture("_Bloom", n == 0 ? (Texture)Texture2D.blackTexture : step[0]);
            Graphics.Blit(src, dst, post, 3);
            for (int k = 0; k < n; k++) { RenderTexture.ReleaseTemporary(step[k]); step[k] = null; }
        }

        void OnDestroy() { if (post != null) Destroy(post); }
    }
}
