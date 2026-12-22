using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Every fifth level of a skill: a bubbling sound and a small notification at the top of the screen. It only watches your
    /// own levels (PlayerState.Skills), so it works the same alone, as the host and in a friend's world.
    /// </summary>
    public sealed class LevelUps : MonoBehaviour
    {
        const float SlideIn = 0.35f, Stay = 3.6f, SlideOut = 0.45f;

        readonly int[] known = new int[SkillSet.Count];
        readonly Queue<(Skill skill, int level)> waiting = new Queue<(Skill, int)>();
        WorldInfo world;
        int version = -1;
        (Skill skill, int level) shown;
        float shownAt = -100f;

        /// <summary>How many notifications this game has shown (tests).</summary>
        public static int Count { get; private set; }

        /// <summary>The milestone reached by going from one level to another, or 0.</summary>
        public static int Milestone(int from, int to)
        {
            int m = to / SkillSettings.Milestone * SkillSettings.Milestone;
            return m > from ? m : 0;
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            var skills = gm.Local.Skills;
            if (gm.CurrentWorld != world)
            {
                // Another world: what you already know there is no news.
                world = gm.CurrentWorld;
                version = skills.Version;
                for (int i = 0; i < known.Length; i++) known[i] = skills.Level((Skill)i);
                waiting.Clear();
                shownAt = -100f;
                return;
            }
            if (world == null) return;
            if (skills.Version != version)
            {
                version = skills.Version;
                for (int i = 0; i < known.Length; i++)
                {
                    int now = skills.Level((Skill)i), reached = Milestone(known[i], now);
                    known[i] = now;
                    if (reached > 0) waiting.Enqueue(((Skill)i, reached));
                }
            }
            if (waiting.Count == 0 || Time.unscaledTime - shownAt < SlideIn + Stay + SlideOut) return;
            shown = waiting.Dequeue();
            shownAt = Time.unscaledTime;
            Count++;
            SoundManager.Instance?.PlayClip(Bubbles(), 0.55f);
        }

        void OnGUI()
        {
            float t = Time.unscaledTime - shownAt;
            if (world == null || t < 0f || t > SlideIn + Stay + SlideOut || Event.current.type != EventType.Repaint) return;
            GUI.depth = -10;
            float s = Mathf.Clamp(Screen.height / 900f, 0.75f, 2.5f);
            float k = t < SlideIn ? 1f - Mathf.Pow(1f - t / SlideIn, 3f) : t < SlideIn + Stay ? 1f : 1f - Mathf.Pow((t - SlideIn - Stay) / SlideOut, 2f);
            float w = 264f * s, h = 64f * s;
            var r = new Rect(Mathf.Round((Screen.width - w) / 2f), Mathf.Round(Mathf.Lerp(-h - 10f * s, 18f * s, k)), w, h);
            UiKit.Fill(new Rect(r.x + 3f * s, r.y + 4f * s, w, h), new Color(0f, 0f, 0f, 0.35f));
            UiKit.Fill(r, Workshop.Gold);
            UiKit.Fill(new Rect(r.x + 2f * s, r.y + 2f * s, w - 4f * s, h - 4f * s), Workshop.Dark);
            var box = new Rect(r.x + 10f * s, r.y + 10f * s, 44f * s, 44f * s);
            UiKit.Fill(box, Workshop.Edge);
            // The picture lands with a small bounce.
            float pop = 1f + 0.35f * Mathf.Exp(-6f * t) * Mathf.Cos(14f * t), size = 30f * s * pop;
            GUI.color = Workshop.Gold;
            GUI.DrawTexture(new Rect(box.center.x - size / 2f, box.center.y - size / 2f, size, size), SkillsPanel.Glyph(shown.skill));
            GUI.color = Color.white;
            var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold, fontSize = Mathf.RoundToInt(18f * s) };
            style.normal.textColor = Workshop.Ivory;
            GUI.Label(new Rect(r.x + 68f * s, r.y + 7f * s, w - 76f * s, 27f * s), SkillsPanel.Name(shown.skill), style);
            style.fontSize = Mathf.RoundToInt(15f * s);
            style.normal.textColor = Workshop.Gold;
            GUI.Label(new Rect(r.x + 68f * s, r.y + 31f * s, w - 76f * s, 25f * s), "Level " + shown.level, style);
        }

        // ---- the sound ---------------------------------------------------------------------------------------------

        static AudioClip bubbles;

        /// <summary>Our own: seven bubbles rising out of water, each a tone that sweeps up as it pops, over a soft warm glow.</summary>
        public static AudioClip Bubbles()
        {
            if (bubbles != null) return bubbles;
            const int rate = 44100;
            var x = new float[(int)(rate * 1.35f)];
            float[] at = { 0f, 0.085f, 0.15f, 0.25f, 0.315f, 0.42f, 0.53f };
            float[] tone = { 392f, 523f, 466f, 587f, 698f, 784f, 1047f };
            for (int b = 0; b < at.Length; b++)
            {
                int start = (int)(at[b] * rate);
                float phase = 0f, loud = 0.20f + 0.025f * b, length = b == at.Length - 1 ? 0.22f : 0.12f;
                for (int i = start; i < x.Length; i++)
                {
                    float t = (i - start) / (float)rate;
                    if (t > length * 4f) break;
                    phase += 2f * Mathf.PI * tone[b] * (1f + 0.55f * (1f - Mathf.Exp(-t * 16f))) / rate;
                    float env = Mathf.Min(1f, t / 0.006f) * Mathf.Exp(-t / length * 2.6f);
                    x[i] += loud * env * (Mathf.Sin(phase) + 0.18f * Mathf.Sin(2f * phase));
                }
            }
            float[] glow = { 261.6f, 392f, 587.3f };
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate, env = Mathf.Clamp01(t / 0.3f) * Mathf.Clamp01((1.35f - t) / 0.8f) * 0.045f;
                foreach (float f in glow) x[i] += env * Mathf.Sin(2f * Mathf.PI * f * t + 0.4f * Mathf.Sin(2f * Mathf.PI * 5f * t));
                x[i] = (float)System.Math.Tanh(x[i] * 1.2f);
            }
            bubbles = AudioClip.Create("LevelUp", x.Length, 1, rate, false);
            bubbles.SetData(x, 0);
            return bubbles;
        }
    }
}
