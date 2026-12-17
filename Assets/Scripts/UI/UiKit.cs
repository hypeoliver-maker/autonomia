using UnityEngine;

namespace Autonomia
{
    /// <summary>Shared look and small widgets (IMGUI): panels, buttons, sliders, toggles and the click sound.</summary>
    public static class UiKit
    {
        public static float S = 1f;   // UI scale for this frame

        public static readonly Color Dim = new Color(0.02f, 0.04f, 0.09f, 0.62f);
        public static readonly Color PanelFill = new Color(0.09f, 0.11f, 0.15f, 0.96f);
        public static readonly Color PanelEdge = new Color(0.33f, 0.40f, 0.52f, 1f);
        public static readonly Color Accent = new Color(0.36f, 0.72f, 0.38f, 1f);
        public static readonly Color TextDim = new Color(0.68f, 0.72f, 0.78f, 1f);

        static bool ready;
        static Texture2D btnNormal, btnHover, btnActive, btnOff, btnSel;
        static GUIStyle button, buttonSel, buttonOff, title, heading, left, center, dim;
        static AudioClip click;

        public static GUIStyle Title => title;
        public static GUIStyle Heading => heading;
        public static GUIStyle Left => left;
        public static GUIStyle Center => center;
        public static GUIStyle Dimmed => dim;

        static Texture2D Solid(Color c)
        {
            var t = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            t.SetPixel(0, 0, c); t.Apply();
            return t;
        }

        public static void Begin()
        {
            S = Mathf.Clamp(Screen.height / 900f, 0.75f, 2.5f);
            if (!ready)
            {
                ready = true;
                btnNormal = Solid(new Color(0.20f, 0.24f, 0.31f, 1f));
                btnHover = Solid(new Color(0.27f, 0.33f, 0.43f, 1f));
                btnActive = Solid(new Color(0.15f, 0.18f, 0.24f, 1f));
                btnOff = Solid(new Color(0.14f, 0.15f, 0.18f, 1f));
                btnSel = Solid(new Color(0.24f, 0.46f, 0.30f, 1f));

                button = new GUIStyle(GUI.skin.button) { alignment = TextAnchor.MiddleCenter, border = new RectOffset(0, 0, 0, 0), margin = new RectOffset(0, 0, 0, 0) };
                foreach (var st in new[] { button.normal, button.focused }) { st.background = btnNormal; st.textColor = Color.white; }
                button.hover.background = btnHover; button.hover.textColor = Color.white;
                button.active.background = btnActive; button.active.textColor = Color.white;
    
                buttonSel = new GUIStyle(button);
                foreach (var st in new[] { buttonSel.normal, buttonSel.hover, buttonSel.active, buttonSel.focused }) { st.background = btnSel; st.textColor = Color.white; }
                buttonOff = new GUIStyle(button);
                foreach (var st in new[] { buttonOff.normal, buttonOff.hover, buttonOff.active, buttonOff.focused }) { st.background = btnOff; st.textColor = TextDim; }

                title = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, richText = true };
                heading = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, richText = true };
                left = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, richText = true };
                center = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, richText = true };
                dim = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, richText = true };
                foreach (var st in new[] { title, heading, left, center }) st.normal.textColor = Color.white;
                dim.normal.textColor = TextDim;

                int rate = 22050, n = rate / 30;
                var d = new float[n];
                for (int i = 0; i < n; i++) d[i] = Mathf.Sin(2f * Mathf.PI * 880f * i / rate) * (1f - (float)i / n) * 0.35f;
                click = AudioClip.Create("click", n, 1, rate, false);
                click.SetData(d, 0);
            }
            title.fontSize = Mathf.RoundToInt(64 * S);
            heading.fontSize = Mathf.RoundToInt(28 * S);
            left.fontSize = Mathf.RoundToInt(17 * S);
            center.fontSize = Mathf.RoundToInt(17 * S);
            dim.fontSize = Mathf.RoundToInt(14 * S);
            button.fontSize = buttonSel.fontSize = buttonOff.fontSize = Mathf.RoundToInt(18 * S);
            GUI.skin.textField.fontSize = Mathf.RoundToInt(18 * S);
            GUI.skin.textField.alignment = TextAnchor.MiddleLeft;
        }

        public static void PlayClick()
        {
            if (click == null) return;
            var cam = Camera.main;
            AudioSource.PlayClipAtPoint(click, cam != null ? cam.transform.position : Vector3.zero, GameSettings.SfxVolume);
        }

        public static void Fill(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        public static void Dimmer() => Fill(new Rect(0, 0, Screen.width, Screen.height), Dim);

        public static void Panel(Rect r)
        {
            float b = 2f * S;
            Fill(r, PanelEdge);
            Fill(new Rect(r.x + b, r.y + b, r.width - 2 * b, r.height - 2 * b), PanelFill);
        }

        public static bool Button(Rect r, string text, bool enabled = true, bool selected = false)
        {
            bool old = GUI.enabled;
            GUI.enabled = enabled;
            bool hit = GUI.Button(r, text, !enabled ? buttonOff : selected ? buttonSel : button);
            GUI.enabled = old;
            if (hit) PlayClick();
            return hit;
        }

        public static bool Toggle(Rect r, string label, bool value)
        {
            GUI.Label(new Rect(r.x, r.y, r.width * 0.5f, r.height), label, left);
            var b = new Rect(r.x + r.width * 0.44f, r.y, r.width * 0.56f, r.height);
            if (GUI.Button(b, value ? "ON" : "OFF", button) )
            {
                PlayClick();
                return !value;
            }
            return value;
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
            Fill(track, new Color(0.04f, 0.05f, 0.07f, 1f));
            Fill(new Rect(track.x, track.y, track.width * t, track.height), Accent);
            float hw = 12f * S;
            Fill(new Rect(track.x + track.width * t - hw / 2f, r.y + r.height * 0.5f - 12f * S, hw, 24f * S), GUIUtility.hotControl == id ? Color.white : new Color(0.85f, 0.88f, 0.92f));
            GUI.Label(new Rect(track.xMax + 14f * S, r.y, r.xMax - track.xMax - 14f * S, r.height), valueText, left);
            return v;
        }

        static float FromX(Rect track, float x, float min, float max) => Mathf.Lerp(min, max, Mathf.Clamp01((x - track.x) / track.width));
    }
}
