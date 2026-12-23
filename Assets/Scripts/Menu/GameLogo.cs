using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The logo (Oliver, 22 Dec 2026): AUTONOMIA in big letters in the middle, and behind it the gear of the game's icon, turning slowly.
    /// Both are drawn in code at start: the letters are thick strokes with cut corners, the gear is the one on the desktop icon.
    /// </summary>
    public static class GameLogo
    {
        /// <summary>Degrees the gear turns in a second.</summary>
        public const float Spin = 7f;
        public static readonly Color Gold = new Color32(0xF0, 0xB0, 0x33, 255);
        const string Word = "AUTONOMIA";
        const float Stroke = 0.215f, Gap = 0.20f;      // letters are 1 high
        const int LetterPx = 200, Edge = 26;           // pixels per letter height; room round the word for its shadow

        static Texture2D letters, shadow, gear;
        static float wide;                              // of the word, in letter heights

        /// <summary>How wide the word is at this letter height.</summary>
        public static float Width(float letterHigh) { Make(); return wide * letterHigh; }

        /// <summary>Draws the logo round 'middle' (of the word). gearSize: how wide the gear is.</summary>
        public static void Draw(Vector2 middle, float letterHigh, float gearSize, float alpha = 1f)
        {
            if (Event.current.type != EventType.Repaint) return;
            Make();
            var tint = GUI.color;
            var turn = GUI.matrix;
            var g = new Rect(middle.x - gearSize / 2f, middle.y - gearSize / 2f, gearSize, gearSize);
            // The shadow does not turn: light comes from above.
            float angle = Time.unscaledTime * Spin % 360f;
            GUIUtility.RotateAroundPivot(angle, new Vector2(middle.x, middle.y + gearSize * 0.018f));
            GUI.color = new Color(0.02f, 0.03f, 0.06f, 0.45f * alpha);
            GUI.DrawTexture(new Rect(g.x, g.y + gearSize * 0.018f, g.width, g.height), gear);
            GUI.matrix = turn;
            GUIUtility.RotateAroundPivot(angle, middle);
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTexture(g, gear);
            GUI.matrix = turn;

            float k = letterHigh / LetterPx, w = letters.width * k, h = letters.height * k;
            var r = new Rect(middle.x - w / 2f, middle.y - h / 2f, w, h);
            GUI.color = new Color(0.035f, 0.05f, 0.09f, 0.92f * alpha);
            GUI.DrawTexture(r, shadow);
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTexture(r, letters);
            GUI.color = tint;
        }

        static void Make()
        {
            if (letters != null) return;
            gear = PaintGear(512);
            PaintWord();
        }

        // ---- the gear ----

        /// <summary>The icon's gear: eight broad teeth with slanted sides and a round hole. Gold, with a slightly darker rim round the hole.</summary>
        public static Texture2D PaintGear(int n)
        {
            var px = new Color32[n * n];
            const float tip = 0.985f, root = 0.755f, hole = 0.295f, tipHalf = 7.6f, rootHalf = 13.2f;   // radii, and half a tooth in degrees
            float soft = 2.2f / n;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f, r = Mathf.Sqrt(u * u + v * v);
                float a = Mathf.Abs(Mathf.Repeat(Mathf.Atan2(v, u) * Mathf.Rad2Deg, 45f) - 22.5f);          // degrees from the middle of the nearest tooth
                float across = r * Mathf.Sin(a * Mathf.Deg2Rad), up = r * Mathf.Cos(a * Mathf.Deg2Rad);
                // The tooth is a straight-sided wedge from the body to a flat tip.
                float low = root * Mathf.Sin(rootHalf * Mathf.Deg2Rad), high = tip * Mathf.Sin(tipHalf * Mathf.Deg2Rad);
                float t = Mathf.InverseLerp(root * 0.97f, tip, up);
                float tooth = Mathf.Min(Mathf.Lerp(low, high, t) - across, tip * Mathf.Cos(tipHalf * Mathf.Deg2Rad) - up);
                float inside = Mathf.Min(Mathf.Max(root - r, up > root * 0.9f ? tooth : -1f), r - hole);
                float cover = Mathf.Clamp01(inside / soft + 0.5f);
                var c = Color.Lerp(Gold, new Color(0.80f, 0.55f, 0.13f), 1f - Mathf.Clamp01((r - hole - 0.035f) / soft + 0.5f));
                c.a = cover;
                px[y * n + x] = c;
            }
            return Picture(px, n, n, "Gear");
        }

        // ---- the word ----

        static Vector2[][] Shape(char c, out float w)
        {
            const float s = Stroke / 2f, cut = 0.24f;
            w = c == 'I' ? Stroke : c == 'M' ? 0.94f : c == 'T' ? 0.74f : 0.78f;
            float l = s, r = w - s, b = s, t = 1f - s, m = w / 2f;
            Vector2 P(float x, float y) => new Vector2(x, y);
            switch (c)
            {
                case 'A': return new[] { new[] { P(l, -1f), P(l, t - cut), P(l + cut, t), P(r - cut, t), P(r, t - cut), P(r, -1f) }, new[] { P(l, 0.40f), P(r, 0.40f) } };
                case 'U': return new[] { new[] { P(l, 2f), P(l, b + 0.13f), P(l + 0.13f, b), P(r - 0.13f, b), P(r, b + 0.13f), P(r, 2f) } };
                case 'O': return new[] { new[] { P(l, t - cut), P(l + cut, t), P(r - cut, t), P(r, t - cut), P(r, b + cut), P(r - cut, b), P(l + cut, b), P(l, b + cut), P(l, t - cut) } };
                case 'T': return new[] { new[] { P(-1f, t), P(2f, t) }, new[] { P(m, -1f), P(m, t) } };
                case 'N': return new[] { new[] { P(l, -1f), P(l, 2f) }, new[] { P(r, -1f), P(r, 2f) }, new[] { P(l, t), P(r, b) } };
                case 'M': return new[] { new[] { P(l, -1f), P(l, 2f) }, new[] { P(r, -1f), P(r, 2f) }, new[] { P(l, t), P(m, 0.42f), P(r, t) } };
                default: return new[] { new[] { P(m, -1f), P(m, 2f) } };
            }
        }

        static void PaintWord()
        {
            wide = -Gap;
            foreach (char c in Word) { Shape(c, out float w); wide += w + Gap; }
            int W = Mathf.CeilToInt(wide * LetterPx) + 2 * Edge, H = LetterPx + 2 * Edge;
            var front = new Color32[W * H]; var back = new Color32[W * H];
            for (int i = 0; i < front.Length; i++) { front[i] = new Color32(255, 255, 255, 0); back[i] = new Color32(255, 255, 255, 0); }
            float x0 = 0f, reach = Edge / (float)LetterPx;
            foreach (char c in Word)
            {
                var lines = Shape(c, out float w);
                int from = Mathf.FloorToInt((x0 - reach) * LetterPx) + Edge, to = Mathf.CeilToInt((x0 + w + reach) * LetterPx) + Edge;
                for (int py = 0; py < H; py++)
                for (int px = Mathf.Max(0, from); px < Mathf.Min(W, to); px++)
                {
                    var p = new Vector2((px + 0.5f - Edge) / LetterPx - x0, (py + 0.5f - Edge) / LetterPx);
                    float d = 9f;
                    foreach (var line in lines) for (int k = 0; k + 1 < line.Length; k++) d = Mathf.Min(d, Away(p, line[k], line[k + 1]));
                    // The strokes run on past the letter and are cut off straight by its box.
                    float box = Mathf.Max(Mathf.Max(-p.x, p.x - w), Mathf.Max(-p.y, p.y - 1f));
                    d = Mathf.Max(d - Stroke / 2f, box);
                    int at = py * W + px;
                    byte ink = (byte)(255f * Mathf.Clamp01(0.5f - d * LetterPx));
                    if (ink > front[at].a) { float shade = Mathf.Lerp(0.86f, 1f, Mathf.Clamp01(p.y * 1.4f)); byte g = (byte)(255f * shade); front[at] = new Color32(g, g, (byte)Mathf.Min(255f, g + 4), ink); }
                    float far = Mathf.Clamp01(1f - Mathf.Max(0f, d - 0.012f) / (reach - 0.02f));
                    byte dark = (byte)(255f * far * far);
                    if (dark > back[at].a) back[at].a = dark;
                }
                x0 += w + Gap;
            }
            letters = Picture(front, W, H, "Logo letters");
            shadow = Picture(back, W, H, "Logo shadow");
        }

        static float Away(Vector2 p, Vector2 a, Vector2 b)
        {
            var d = b - a;
            return (p - a - d * Mathf.Clamp01(Vector2.Dot(p - a, d) / d.sqrMagnitude)).magnitude;
        }

        static Texture2D Picture(Color32[] px, int w, int h, string name)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = name, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }
    }
}
