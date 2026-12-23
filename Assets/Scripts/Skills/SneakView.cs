using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The screen while you sneak (crouched, Left Ctrl): the edges close in, dark and cool, and the view narrows a little, so
    /// you feel hidden and focused. It breathes slowly while you stay down.
    /// </summary>
    public sealed class SneakView : MonoBehaviour
    {
        const float In = 0.28f, Out = 0.2f, NarrowBy = 5f;

        static float shown;
        /// <summary>Degrees taken off the field of view (GameManager).</summary>
        public static float Narrower => NarrowBy * Smooth(shown);
        /// <summary>0..1, for tests.</summary>
        public static float Shown => shown;

        Texture2D edges;

        static float Smooth(float x) => x * x * (3f - 2f * x);

        void Update()
        {
            var gm = GameManager.Instance;
            bool sneaking = gm != null && gm.InGame && !gm.Dead && gm.Player.Crouching && !gm.Player.DevMode && !RocketRide.Riding;
            shown = Mathf.MoveTowards(shown, sneaking ? 1f : 0f, Time.unscaledDeltaTime / (sneaking ? In : Out));
        }

        void OnGUI()
        {
            if (shown <= 0f || Event.current.type != EventType.Repaint) return;
            GUI.depth = 20;   // behind the hearts and the hotbar
            if (edges == null) edges = MakeEdges();
            float k = Smooth(shown), breath = 1f + 0.03f * Mathf.Sin(Time.unscaledTime * 1.7f), over = (1f - k) * 0.35f + 0.04f * breath;
            GUI.color = new Color(1f, 1f, 1f, k);
            GUI.DrawTexture(new Rect(-Screen.width * over, -Screen.height * over, Screen.width * (1f + 2f * over), Screen.height * (1f + 2f * over)), edges);
            GUI.color = Color.white;
        }

        static Texture2D MakeEdges()
        {
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx * 0.95f + dy * dy * 1.05f);
                    float a = Smooth(Mathf.Clamp01((d - 0.50f) / 0.85f)) * 0.93f + 0.07f;   // the middle gets a touch dimmer too
                    px[y * n + x] = new Color(0.015f, 0.035f, 0.055f, a);
                }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        void OnDestroy() { shown = 0f; if (edges != null) Destroy(edges); }
    }
}
