using UnityEngine;

namespace Autonomia
{
    /// <summary>Shared look and small widgets (IMGUI): panels, buttons, sliders, toggles and the click sound.</summary>
    public static class UiKit
    {
        public static float S = 1f;   // UI scale for this frame

        public static readonly Color Dim = new Color(0.01f, 0.04f, 0.10f, 0.36f);
        public static readonly Color PanelFill = Glass.Fill;
        public static readonly Color PanelEdge = Glass.Edge;
        public static readonly Color Accent = Glass.Cyan;
        public static readonly Color TextDim = Glass.Soft;

        static bool ready;
        static GUIStyle button, title, heading, left, center, dim, field;

        public static GUIStyle Title => title;
        public static GUIStyle Heading => heading;
        public static GUIStyle Left => left;
        public static GUIStyle Center => center;
        public static GUIStyle Dimmed => dim;

        public static void Begin()
        {
            S = Mathf.Clamp(Screen.height / 900f, 0.75f, 2.5f);
            if (!ready)
            {
                ready = true;
                // The buttons are drawn as glass (below); this style only places their text and catches the click.
                button = new GUIStyle { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, richText = true };
                button.normal.textColor = button.hover.textColor = button.active.textColor = button.focused.textColor = Glass.Text;

                title = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, richText = true };
                heading = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, richText = true };
                left = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, richText = true };
                center = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, richText = true };
                dim = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, richText = true };
                foreach (var st in new[] { title, heading, left, center }) st.normal.textColor = Glass.Text;
                dim.normal.textColor = TextDim;
                field = new GUIStyle { alignment = TextAnchor.MiddleLeft, padding = new RectOffset(12, 12, 0, 0), clipping = TextClipping.Clip };
                field.normal.textColor = field.hover.textColor = field.focused.textColor = field.active.textColor = Glass.Text;
            }
            title.fontSize = Mathf.RoundToInt(64 * S);
            heading.fontSize = Mathf.RoundToInt(28 * S);
            left.fontSize = Mathf.RoundToInt(17 * S);
            center.fontSize = Mathf.RoundToInt(17 * S);
            dim.fontSize = Mathf.RoundToInt(14 * S);
            button.fontSize = field.fontSize = Mathf.RoundToInt(18 * S);
        }

        public static void PlayClick() => Sfx.Click();

        public static void Fill(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        public static void Dimmer() => Fill(new Rect(0, 0, Screen.width, Screen.height), Dim);

        public static void Panel(Rect r) => Glass.Panel(r, Glass.Cyan, S);

        /// <summary>The glass body of a button, a switch or a list row.</summary>
        public static void Surface(Rect r, bool enabled, bool selected, bool hover)
        {
            float radius = Mathf.Min(12f * S, r.height * 0.4f);
            Glass.Box(r, !enabled ? new Color(1f, 1f, 1f, 0.04f) : selected ? Glass.A(Glass.Cyan, 0.40f) : hover ? Glass.A(Glass.Cyan, 0.24f) : new Color(0.04f, 0.14f, 0.24f, 0.62f), radius);
            Glass.Ring(r, !enabled ? new Color(0.6f, 0.8f, 1f, 0.16f) : selected || hover ? Glass.Cyan : new Color(0.55f, 0.83f, 1f, 0.40f), Mathf.Max(1f, 1.3f * S), radius);
        }

        public static bool Button(Rect r, string text, bool enabled = true, bool selected = false)
        {
            bool old = GUI.enabled;
            GUI.enabled = enabled;
            Surface(r, enabled, selected, enabled && r.Contains(Event.current.mousePosition));
            var c = GUI.color;
            if (!enabled) GUI.color = new Color(c.r, c.g, c.b, 0.55f);
            bool hit = GUI.Button(r, text, button);
            GUI.color = c;
            GUI.enabled = old;
            if (hit) PlayClick();
            return hit;
        }

        /// <summary>A text box on glass.</summary>
        public static string TextField(Rect r, string value, int maxLength)
        {
            float radius = 10f * S;
            Glass.Box(r, new Color(0f, 0.05f, 0.11f, 0.66f), radius);
            Glass.Ring(r, new Color(0.55f, 0.83f, 1f, 0.45f), Mathf.Max(1f, 1.3f * S), radius);
            return GUI.TextField(r, value, maxLength, field);
        }

        public static bool Toggle(Rect r, string label, bool value)
        {
            GUI.Label(new Rect(r.x, r.y, r.width * 0.5f, r.height), label, left);
            var b = new Rect(r.x + r.width * 0.44f, r.y, r.width * 0.56f, r.height);
            return Button(b, value ? "ON" : "OFF", true, value) ? !value : value;
        }

        /// <summary>Labelled slider. valueText is shown at the right, e.g. "80%".</summary>
        public static float Slider(Rect r, string label, float v, float min, float max, string valueText)
        {
            GUI.Label(new Rect(r.x, r.y, r.width * 0.4f, r.height), label, left);
            var track = new Rect(r.x + r.width * 0.44f, r.y + r.height * 0.5f - 4f * S, r.width * 0.42f, 8f * S);
            var hit = new Rect(track.x - 10f * S, r.y, track.width + 20f * S, r.height);
            int id = GUIUtility.GetControlID(FocusType.Passive);
            Event e = Event.current;
            switch (e.GetTypeForControl(id))
            {
                case EventType.MouseDown:
                    if (e.button == 0 && hit.Contains(e.mousePosition)) { GUIUtility.hotControl = id; v = FromX(track, e.mousePosition.x, min, max); e.Use(); }
                    break;
                case EventType.MouseDrag:
                    if (GUIUtility.hotControl == id) { v = FromX(track, e.mousePosition.x, min, max); e.Use(); }
                    break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl == id) { GUIUtility.hotControl = 0; e.Use(); PlayClick(); }
                    break;
            }
            float t = Mathf.InverseLerp(min, max, v);
            Glass.Box(track, new Color(0f, 0.05f, 0.11f, 0.75f), track.height / 2f);
            Glass.Box(new Rect(track.x, track.y, track.width * t, track.height), Accent, track.height / 2f);
            float hw = 20f * S;
            Glass.Box(new Rect(track.x + track.width * t - hw / 2f, track.center.y - hw / 2f, hw, hw), GUIUtility.hotControl == id ? Color.white : Glass.Text, hw / 2f);
            Glass.Ring(new Rect(track.x + track.width * t - hw / 2f, track.center.y - hw / 2f, hw, hw), Accent, 2f * S, hw / 2f);
            GUI.Label(new Rect(track.xMax + 14f * S, r.y, r.xMax - track.xMax - 14f * S, r.height), valueText, left);
            return v;
        }

        static float FromX(Rect track, float x, float min, float max) => Mathf.Lerp(min, max, Mathf.Clamp01((x - track.x) / track.width));
    }
}
