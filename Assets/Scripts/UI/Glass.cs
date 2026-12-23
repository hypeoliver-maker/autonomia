using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The look of the whole UI (Oliver, 22 Dec 2026: see-through like Subnautica, vibrant colours, minimal like Minecraft):
    /// dark see-through glass with rounded corners, a thin bright edge and one accent colour per kind of screen.
    /// Everything is drawn with these few shapes, so a change here changes every screen.
    /// </summary>
    public static class Glass
    {
        public static readonly Color Fill = new Color(0.035f, 0.11f, 0.19f, 0.72f);      // panel body: the world shows through
        public static readonly Color Edge = new Color(0.36f, 0.83f, 1.00f, 0.55f);       // thin bright rim
        public static readonly Color Glow = new Color(0.20f, 0.72f, 1.00f, 0.13f);       // soft halo round a panel
        public static readonly Color Cyan = new Color(0.20f, 0.83f, 1.00f, 1f);
        public static readonly Color Orange = new Color(1.00f, 0.60f, 0.20f, 1f);
        public static readonly Color Green = new Color(0.24f, 0.95f, 0.55f, 1f);
        public static readonly Color Violet = new Color(0.68f, 0.50f, 1.00f, 1f);
        public static readonly Color Gold = new Color(1.00f, 0.82f, 0.28f, 1f);
        public static readonly Color Pink = new Color(1.00f, 0.33f, 0.50f, 1f);
        public static readonly Color Red = new Color(1.00f, 0.38f, 0.34f, 1f);
        public static readonly Color Text = new Color(0.95f, 0.98f, 1.00f, 1f);
        public static readonly Color Soft = new Color(0.66f, 0.80f, 0.90f, 1f);

        public static Color A(Color c, float alpha) => new Color(c.r, c.g, c.b, alpha);

        /// <summary>A filled box with rounded corners.</summary>
        public static void Box(Rect r, Color c, float radius)
        {
            if (Event.current.type != EventType.Repaint || r.width <= 0f || r.height <= 0f) return;
            c.a *= GUI.color.a;   // a screen that fades in or a greyed-out part
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, c, 0f, Mathf.Min(radius, Mathf.Min(r.width, r.height) * 0.5f));
        }

        /// <summary>Only the rim of a rounded box.</summary>
        public static void Ring(Rect r, Color c, float width, float radius)
        {
            if (Event.current.type != EventType.Repaint || r.width <= 0f || r.height <= 0f) return;
            c.a *= GUI.color.a;
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, c, width, Mathf.Min(radius, Mathf.Min(r.width, r.height) * 0.5f));
        }

        static Rect Grow(Rect r, float d) => new Rect(r.x - d, r.y - d, r.width + 2f * d, r.height + 2f * d);

        /// <summary>A window: halo, glass body, a light sheen at the top, the rim and a short accent line on the top edge.</summary>
        public static void Panel(Rect r, Color accent, float s)
        {
            float radius = 16f * s;
            Ring(Grow(r, 4f * s), Glow, 4f * s, radius + 4f * s);
            Box(r, Fill, radius);
            Box(new Rect(r.x + 2f * s, r.y + 2f * s, r.width - 4f * s, Mathf.Min(54f * s, r.height * 0.5f)), new Color(0.45f, 0.78f, 1f, 0.07f), radius);
            Ring(r, Edge, Mathf.Max(1f, 1.4f * s), radius);
            float w = Mathf.Min(r.width * 0.34f, 180f * s);
            Box(new Rect(r.center.x - w / 2f, r.y - 1.5f * s, w, 4f * s), accent, 2f * s);
        }
    }
}
