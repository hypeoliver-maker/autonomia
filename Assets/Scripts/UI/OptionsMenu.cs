using UnityEngine;

namespace Autonomia
{
    /// <summary>The options screen, shared by the title screen and the in-game pause menu.</summary>
    public static class OptionsMenu
    {
        static readonly string[] Tabs = { "Video", "Sound", "Music", "Controls" };
        static int tab;

        public static void Reset() => tab = 0;

        /// <summary>Draws the options panel. Returns true when the player pressed Done.</summary>
        public static bool Draw()
        {
            float s = UiKit.S;
            float w = Mathf.Min(760f * s, Screen.width - 40f), h = Mathf.Min(600f * s, Screen.height - 40f);
            var r = new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f, w, h);
            UiKit.Panel(r);

            float pad = 28f * s, x = r.x + pad, cw = w - 2 * pad;
            float y = r.y + 16f * s;
            GUI.Label(new Rect(x, y, cw, 44f * s), "Options", UiKit.Heading);
            y += 54f * s;

            // tabs
            float tw = cw / Tabs.Length, th = 40f * s;
            for (int i = 0; i < Tabs.Length; i++)
                if (UiKit.Button(new Rect(x + i * tw, y, tw - 4f * s, th), Tabs[i], true, i == tab)) tab = i;
            y += th + 22f * s;

            float row = 44f * s, gap = 12f * s;
            var line = new Rect(x, y, cw, row);
            switch (tab)
            {
                case 0: // Video
                    GameSettings.Fov = UiKit.Slider(Next(ref line, row, gap), "Field of view (POV)", GameSettings.Fov, 50f, 110f, Mathf.RoundToInt(GameSettings.Fov) + "°");
                    { bool v = UiKit.Toggle(Next(ref line, row, gap), "Fullscreen", GameSettings.Fullscreen); if (v != GameSettings.Fullscreen) GameSettings.Fullscreen = v; }
                    { bool v = UiKit.Toggle(Next(ref line, row, gap), "VSync", GameSettings.VSync); if (v != GameSettings.VSync) GameSettings.VSync = v; }
                    { bool v = UiKit.Toggle(Next(ref line, row, gap), "Fancy graphics (shadows, clouds, water, bloom)", GameSettings.FancyLook); if (v != GameSettings.FancyLook) GameSettings.FancyLook = v; }
                    GameSettings.ShowDebug = UiKit.Toggle(Next(ref line, row, gap), "Show debug info", GameSettings.ShowDebug);
                    GUI.Label(Next(ref line, row, gap), "Fullscreen also on F11. It works in a built game; in the Unity editor use Maximize On Play.", UiKit.Dimmed);
                    break;
                case 1: // Sound
                    GameSettings.MasterVolume = UiKit.Slider(Next(ref line, row, gap), "Master volume", GameSettings.MasterVolume, 0f, 1f, Pct(GameSettings.MasterVolume));
                    GameSettings.SfxVolume = UiKit.Slider(Next(ref line, row, gap), "Sound effects", GameSettings.SfxVolume, 0f, 1f, Pct(GameSettings.SfxVolume));
                    GUI.Label(Next(ref line, row, gap), "Volume of steps, tools, creatures, wind and caves", UiKit.Dimmed);
                    break;
                case 2: // Music
                    GameSettings.MusicVolume = UiKit.Slider(Next(ref line, row, gap), "Music volume", GameSettings.MusicVolume, 0f, 1f, Pct(GameSettings.MusicVolume));
                    GUI.Label(Next(ref line, row, gap), "There is no music yet. This volume is saved for when it is added.", UiKit.Dimmed);
                    break;
                case 3: // Controls
                    GameSettings.Sensitivity = UiKit.Slider(Next(ref line, row, gap), "Mouse sensitivity", GameSettings.Sensitivity, 0.5f, 6f, GameSettings.Sensitivity.ToString("0.0"));
                    GameSettings.InvertY = UiKit.Toggle(Next(ref line, row, gap), "Invert mouse Y", GameSettings.InvertY);
                    var keys = new Rect(line.x, line.y, cw, row * 3.2f);
                    GUI.Label(keys, "WASD move   Space jump   Shift sprint\n1-9 / scroll wheel hotbar   E inventory\nLeft mouse break   Right mouse place\nF1 dev mode (fly)   F11 fullscreen   Esc menu", UiKit.Dimmed);
                    break;
            }

            float bh = 44f * s, by = r.yMax - pad - bh + 8f * s;
            if (UiKit.Button(new Rect(x, by, cw * 0.3f, bh), "Reset to defaults")) GameSettings.ResetAll();
            bool done = UiKit.Button(new Rect(x + cw * 0.62f, by, cw * 0.38f, bh), "Done");
            if (done) GameSettings.Save();
            return done;
        }

        static Rect Next(ref Rect line, float row, float gap)
        {
            var r = line;
            line.y += row + gap;
            return r;
        }

        static string Pct(float v) => Mathf.RoundToInt(v * 100f) + "%";
    }
}
