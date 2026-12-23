using UnityEngine;

namespace Autonomia
{
    /// <summary>The few widgets of the title menu, the character and class screens and the settings: plain words, thin lines, one gold accent.</summary>
    public static class MenuKit
    {
        public static readonly Color Accent = GameLogo.Gold;
        public static readonly Color Line = new Color(0.75f, 0.88f, 1f, 0.16f);
        static readonly Color Body = new Color(0.030f, 0.055f, 0.095f, 0.84f);

        static GUIStyle entry, text;
        static GUIStyle Entry => entry ??= new GUIStyle { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };

        /// <summary>A label in any size and colour.</summary>
        public static void Text(Rect r, string t, float size, Color c, TextAnchor at = TextAnchor.MiddleLeft, FontStyle style = FontStyle.Normal, bool wrap = false)
        {
            text ??= new GUIStyle { richText = false };
            text.alignment = at; text.fontStyle = style; text.wordWrap = wrap; text.clipping = wrap ? TextClipping.Overflow : TextClipping.Clip;
            text.fontSize = Mathf.RoundToInt(size * UiKit.S);
            text.normal.textColor = c;
            GUI.Label(r, t, text);
        }

        public static float WideOf(string t, float size, FontStyle style = FontStyle.Normal)
        {
            text ??= new GUIStyle { richText = false };
            text.fontStyle = style; text.wordWrap = false; text.fontSize = Mathf.RoundToInt(size * UiKit.S);
            return text.CalcSize(new GUIContent(t)).x;
        }

        public static float HighOf(string t, float size, float wide)
        {
            text ??= new GUIStyle { richText = false };
            text.fontStyle = FontStyle.Normal; text.wordWrap = true; text.fontSize = Mathf.RoundToInt(size * UiKit.S);
            return text.CalcHeight(new GUIContent(t), wide);
        }

        /// <summary>Hovering, and nothing else is being dragged.</summary>
        public static bool Over(Rect r) => GUI.enabled && GUIUtility.hotControl == 0 && r.Contains(Event.current.mousePosition);

        /// <summary>One line of the main menu: only the word, gold with a short line under it when the mouse is on it.</summary>
        public static bool Word(Rect r, string t, float size, bool first = false, bool enabled = true)
        {
            float s = UiKit.S;
            bool old = GUI.enabled; GUI.enabled = enabled;
            bool over = Over(r);
            var style = Entry;
            style.fontSize = Mathf.RoundToInt(size * s);
            style.normal.textColor = new Color(0.01f, 0.02f, 0.05f, 0.75f);
            float o = Mathf.Max(1f, 1.6f * s);
            GUI.Label(new Rect(r.x + o * 0.6f, r.y + o, r.width, r.height), t, style);
            style.normal.textColor = !enabled ? new Color(1f, 1f, 1f, 0.35f) : over || first ? Accent : new Color(0.96f, 0.97f, 0.99f);
            bool hit = GUI.Button(r, t, style);
            if (over)
            {
                float w = style.CalcSize(new GUIContent(t)).x * 0.5f;
                Glass.Box(new Rect(r.center.x - w / 2f, r.yMax - 3f * s, w, Mathf.Max(1f, 2.4f * s)), Accent, 2f * s);
            }
            GUI.enabled = old;
            if (hit) UiKit.PlayClick();
            return hit;
        }

        /// <summary>A dark see-through sheet with a thin rim.</summary>
        public static void Sheet(Rect r)
        {
            float s = UiKit.S;
            Glass.Box(r, Body, 14f * s);
            Glass.Ring(r, Line, Mathf.Max(1f, 1.2f * s), 14f * s);
        }

        public static void Rule(float x, float y, float w) => UiKit.Fill(new Rect(x, y, w, Mathf.Max(1f, UiKit.S)), Line);

        /// <summary>A button. main: the gold one that leads on.</summary>
        public static bool Button(Rect r, string t, bool main = false, bool enabled = true, bool chosen = false, float size = 17f)
        {
            float s = UiKit.S, round = 9f * s;
            bool old = GUI.enabled; GUI.enabled = enabled;
            bool over = Over(r);
            Color ink = Glass.Text;
            if (main)
            {
                Glass.Box(r, !enabled ? new Color(0.94f, 0.69f, 0.2f, 0.25f) : over ? new Color(1f, 0.79f, 0.34f) : Accent, round);
                ink = new Color(0.10f, 0.08f, 0.03f, enabled ? 1f : 0.6f);
            }
            else
            {
                Glass.Box(r, chosen ? Glass.A(Accent, 0.20f) : over ? new Color(0.75f, 0.88f, 1f, 0.15f) : new Color(0.75f, 0.88f, 1f, 0.06f), round);
                Glass.Ring(r, chosen ? Accent : over ? new Color(0.85f, 0.93f, 1f, 0.45f) : Line, Mathf.Max(1f, 1.3f * s), round);
                if (!enabled) ink.a = 0.35f; else if (chosen) ink = Accent;
            }
            var style = Entry;
            style.fontSize = Mathf.RoundToInt(size * s);
            style.normal.textColor = ink;
            bool hit = GUI.Button(r, t, style);
            GUI.enabled = old;
            if (hit) UiKit.PlayClick();
            return hit;
        }

        /// <summary>◄ or ► , drawn as a small triangle in a square button.</summary>
        public static bool Arrow(Rect r, bool right, bool enabled = true)
        {
            bool old = GUI.enabled; GUI.enabled = enabled;
            bool over = Over(r), hit = GUI.Button(r, GUIContent.none, GUIStyle.none);
            GUI.enabled = old;
            if (Event.current.type == EventType.Repaint)
            {
                float s = UiKit.S, h = Mathf.Min(r.height * 0.42f, 15f * s), w = h * 0.62f;
                Glass.Box(r, over ? new Color(0.75f, 0.88f, 1f, 0.16f) : new Color(0.75f, 0.88f, 1f, 0.05f), 8f * s);
                var c = !enabled ? new Color(1f, 1f, 1f, 0.25f) : over ? Accent : Glass.Text;
                int steps = Mathf.Max(6, Mathf.CeilToInt(w));
                for (int i = 0; i < steps; i++)
                {
                    float k = (i + 0.5f) / steps, tall = h * (right ? 1f - k : k);
                    UiKit.Fill(new Rect(r.center.x - w / 2f + w * i / steps, r.center.y - tall / 2f, w / steps + 0.5f, tall), c);
                }
            }
            if (hit) UiKit.PlayClick();
            return hit;
        }

        /// <summary>A labelled choice from a list: ◄ Short ►. Returns the new position.</summary>
        public static int Choose(Rect r, string label, string[] names, int at)
        {
            float s = UiKit.S, lw = r.width * 0.36f, a = r.height;
            Text(new Rect(r.x, r.y, lw, r.height), label, 16f, Glass.Soft);
            return Pick(new Rect(r.x + lw, r.y, r.width - lw, r.height), names, at);
        }

        /// <summary>Only the ◄ name ► part. The wheel and a click on the name turn it too.</summary>
        public static int Pick(Rect r, string[] names, int at, float size = 16f)
        {
            float a = r.height; int n = names.Length;
            at = Mathf.Clamp(at, 0, n - 1);
            var mid = new Rect(r.x + a, r.y, r.width - 2f * a, r.height);
            if (Arrow(new Rect(r.x, r.y, a, a), false)) at = (at + n - 1) % n;
            if (Arrow(new Rect(r.xMax - a, r.y, a, a), true)) at = (at + 1) % n;
            Text(mid, names[at], size, Glass.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            var e = Event.current;
            if (GUI.enabled && e.type == EventType.MouseDown && e.button == 0 && mid.Contains(e.mousePosition)) { at = (at + 1) % n; UiKit.PlayClick(); e.Use(); }
            return at;
        }

        /// <summary>A row of colours to click on. Returns the new position; 'under' is the one the mouse is on (or -1).</summary>
        public static int Swatches(Rect r, Color[] colours, int at, int perRow, out int under)
        {
            float s = UiKit.S, gap = 7f * s, size = Mathf.Min((r.width - (perRow - 1) * gap) / perRow, 46f * s);
            under = -1;
            for (int i = 0; i < colours.Length; i++)
            {
                var b = new Rect(r.x + i % perRow * (size + gap), r.y + i / perRow * (size + gap), size, size);
                bool over = Over(b);
                if (over) under = i;
                Glass.Box(b, colours[i], 7f * s);
                if (i == at) Glass.Ring(new Rect(b.x - 3f * s, b.y - 3f * s, b.width + 6f * s, b.height + 6f * s), Accent, 2.2f * s, 9f * s);
                else Glass.Ring(b, over ? Color.white : new Color(1f, 1f, 1f, 0.18f), Mathf.Max(1f, 1.3f * s), 7f * s);
                if (GUI.Button(b, GUIContent.none, GUIStyle.none) && i != at) { at = i; UiKit.PlayClick(); }
            }
            return at;
        }

        public static float SwatchesHigh(float wide, int count, int perRow)
        {
            float s = UiKit.S, gap = 7f * s, size = Mathf.Min((wide - (perRow - 1) * gap) / perRow, 46f * s);
            int rows = (count + perRow - 1) / perRow;
            return rows * size + (rows - 1) * gap;
        }

        /// <summary>A switch: label left, a pill right.</summary>
        public static bool Switch(Rect r, string label, bool on, string hint = null)
        {
            float s = UiKit.S, w = 46f * s, h = 24f * s;
            bool over = Over(r);
            Label(r, label, hint, over);
            var pill = new Rect(r.xMax - w, r.center.y - h / 2f, w, h);
            Glass.Box(pill, on ? Accent : new Color(0.55f, 0.68f, 0.80f, 0.28f), h / 2f);
            if (over) Glass.Ring(pill, new Color(1f, 1f, 1f, 0.5f), Mathf.Max(1f, 1.2f * s), h / 2f);
            float d = h - 6f * s;
            Glass.Box(new Rect(on ? pill.xMax - d - 3f * s : pill.x + 3f * s, pill.y + 3f * s, d, d), on ? new Color(0.12f, 0.09f, 0.03f) : Glass.Text, d / 2f);
            if (GUI.Button(r, GUIContent.none, GUIStyle.none)) { UiKit.PlayClick(); return !on; }
            return on;
        }

        static void Label(Rect r, string label, string hint, bool over)
        {
            float s = UiKit.S;
            if (hint == null) { Text(r, label, 16f, over ? Color.white : Glass.Text); return; }
            Text(new Rect(r.x, r.y + r.height * 0.5f - 20f * s, r.width, 22f * s), label, 16f, over ? Color.white : Glass.Text);
            Text(new Rect(r.x, r.y + r.height * 0.5f + 2f * s, r.width, 18f * s), hint, 12.5f, Glass.A(Glass.Soft, 0.8f));
        }

        /// <summary>A slider: label left, a thin line with a round handle, the value at the right.</summary>
        public static float Slider(Rect r, string label, float v, float min, float max, string value, string hint = null)
        {
            float s = UiKit.S;
            Label(new Rect(r.x, r.y, r.width * 0.48f, r.height), label, hint, false);
            var track = new Rect(r.x + r.width * 0.50f, r.center.y - 2f * s, r.width * 0.36f, 4f * s);
            var hit = new Rect(track.x - 10f * s, r.y, track.width + 20f * s, r.height);
            int id = GUIUtility.GetControlID(FocusType.Passive);
            var e = Event.current;
            float At(float x) => Mathf.Lerp(min, max, Mathf.Clamp01((x - track.x) / track.width));
            switch (e.GetTypeForControl(id))
            {
                case EventType.MouseDown: if (GUI.enabled && e.button == 0 && hit.Contains(e.mousePosition)) { GUIUtility.hotControl = id; v = At(e.mousePosition.x); e.Use(); } break;
                case EventType.MouseDrag: if (GUIUtility.hotControl == id) { v = At(e.mousePosition.x); e.Use(); } break;
                case EventType.MouseUp: if (GUIUtility.hotControl == id) { GUIUtility.hotControl = 0; e.Use(); UiKit.PlayClick(); } break;
            }
            float t = Mathf.InverseLerp(min, max, v), d = (GUIUtility.hotControl == id || Over(hit) ? 18f : 15f) * s;
            Glass.Box(track, new Color(0.55f, 0.68f, 0.80f, 0.30f), 2f * s);
            Glass.Box(new Rect(track.x, track.y, track.width * t, track.height), Accent, 2f * s);
            Glass.Box(new Rect(track.x + track.width * t - d / 2f, track.center.y - d / 2f, d, d), GUIUtility.hotControl == id ? Color.white : Accent, d / 2f);
            Text(new Rect(track.xMax + 14f * s, r.y, r.xMax - track.xMax - 14f * s, r.height), value, 15f, Glass.Text, TextAnchor.MiddleRight);
            return v;
        }

        /// <summary>A settings line with ◄ name ► at the right.</summary>
        public static int Option(Rect r, string label, string[] names, int at, string hint = null)
        {
            Label(new Rect(r.x, r.y, r.width * 0.48f, r.height), label, hint, false);
            float h = Mathf.Min(r.height, 32f * UiKit.S);
            return Pick(new Rect(r.x + r.width * 0.50f, r.center.y - h / 2f, r.width * 0.50f, h), names, at, 15f);
        }

        /// <summary>A line to type in, with a thin gold line under it while it has the keyboard.</summary>
        public static string Field(Rect r, string name, string value, int max, string empty = null)
        {
            float s = UiKit.S;
            field ??= new GUIStyle { alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip };
            field.fontSize = Mathf.RoundToInt(18f * s);
            field.padding = new RectOffset(Mathf.RoundToInt(13f * s), Mathf.RoundToInt(13f * s), 0, 0);
            field.normal.textColor = field.focused.textColor = field.hover.textColor = field.active.textColor = Glass.Text;
            bool on = GUI.GetNameOfFocusedControl() == name;
            Glass.Box(r, new Color(0f, 0.015f, 0.04f, 0.62f), 8f * s);
            Glass.Ring(r, on ? Accent : Line, Mathf.Max(1f, 1.3f * s), 8f * s);
            GUI.SetNextControlName(name);
            value = GUI.TextField(r, value, max, field);
            if (value.Length == 0 && empty != null) Text(new Rect(r.x + 13f * s, r.y, r.width - 20f * s, r.height), empty, 17f, new Color(1f, 1f, 1f, 0.30f));
            return value;
        }
        static GUIStyle field;
    }
}
