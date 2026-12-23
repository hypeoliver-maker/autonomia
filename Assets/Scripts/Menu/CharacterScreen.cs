using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Who you are: first the look (hair, face, colours), then the class with everything it is good and bad at (idea: Vintage Story).
    /// The title menu shows it before a new world is made, GameHud when you enter a friend's world for the first time.
    /// </summary>
    public sealed class CharacterScreen
    {
        public enum Step { Look, Class }
        public enum Result { None, Back, Done }

        public Step At;
        public Appearance Look;
        public PlayerClass Class;
        /// <summary>Only the look (a world you already have a class in).</summary>
        public bool LookOnly;
        /// <summary>The steps written over the sheet, or null.</summary>
        public string[] Trail;
        public int TrailFrom;
        /// <summary>What the last button says, and the first.</summary>
        public string Finish = "Start", BackName = "Back";

        static readonly string[] Genders = { "Male", "Female" };

        /// <summary>Starts with the look you made last time.</summary>
        public void Open(bool lookOnly = false)
        {
            At = Step.Look; LookOnly = lookOnly; Class = PlayerClass.Survivor;
            Look = Appearance.TryUnpack(PlayerPrefs.GetInt("look.last", 0), out var last) ? last : Appearance.Default;
            FigureStage.Reset();
        }

        void Remember() { PlayerPrefs.SetInt("look.last", Look.Pack()); PlayerPrefs.Save(); }

        public static void DrawTrail(string[] names, int at, float y)
        {
            float s = UiKit.S, gap = 34f * s, w = -gap;
            foreach (var n in names) w += MenuKit.WideOf(n, 15f, FontStyle.Bold) + gap;
            float x = (Screen.width - w) / 2f;
            for (int i = 0; i < names.Length; i++)
            {
                float nw = MenuKit.WideOf(names[i], 15f, FontStyle.Bold);
                MenuKit.Text(new Rect(x + 1f, y + 1f, nw + 4f, 24f * s), names[i], 15f, new Color(0f, 0f, 0f, 0.6f), TextAnchor.MiddleLeft, FontStyle.Bold);
                MenuKit.Text(new Rect(x, y, nw + 4f, 24f * s), names[i], 15f, i == at ? MenuKit.Accent : i < at ? Glass.Text : new Color(1f, 1f, 1f, 0.5f), TextAnchor.MiddleLeft, FontStyle.Bold);
                if (i + 1 < names.Length) UiKit.Fill(new Rect(x + nw + 9f * s, y + 12f * s, gap - 18f * s, Mathf.Max(1f, s)), new Color(1f, 1f, 1f, 0.35f));
                x += nw + gap;
            }
        }

        public Result Draw()
        {
            float s = UiKit.S;
            float w = Mathf.Min(1080f * s, Screen.width - 24f), h = Mathf.Min(690f * s, Screen.height - (Trail != null ? 96f * s : 24f));
            var r = new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f + (Trail != null ? 16f * s : 0f), w, h);
            if (Trail != null) DrawTrail(Trail, TrailFrom + (int)At, r.y - 38f * s);
            MenuKit.Sheet(r);
            return At == Step.Look ? DrawLook(r, s) : DrawClass(r, s);
        }

        // ---- the look ------------------------------------------------------------------------------------------------

        static void Name(Rect r, string label, string value = null)
        {
            MenuKit.Text(r, label, 14.5f, Glass.Soft);
            if (value != null) MenuKit.Text(r, value, 14.5f, Glass.Text, TextAnchor.MiddleRight);
        }

        Result DrawLook(Rect r, float s)
        {
            float pad = 32f * s, bh = 44f * s, col = 300f * s;
            MenuKit.Text(new Rect(r.x + pad, r.y + 20f * s, r.width, 40f * s), "Your character", 26f, Glass.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            float top = r.y + 82f * s, x = r.x + pad;

            // Left: the lists.
            float y = top;
            Rect Row(string label) { Name(new Rect(x, y, col, 22f * s), label); var b = new Rect(x, y + 26f * s, col, 42f * s); y += 88f * s; return b; }
            Look.Female = MenuKit.Pick(Row("Gender"), Genders, Look.Female ? 1 : 0) == 1;
            Look.Hair = (HairStyle)MenuKit.Pick(Row("Hair"), Appearance.HairNames, (int)Look.Hair);
            Look.Face = (Expression)MenuKit.Pick(Row("Expression"), Appearance.FaceNames, (int)Look.Face);
            Look.Beard = (FacialHair)MenuKit.Pick(Row("Facial hair"), Appearance.BeardNames, (int)Look.Beard);

            // Right: the colours.
            float rx = r.xMax - pad - col;
            y = top;
            byte Colours(string label, Color[] list, string[] names, byte at, int perRow)
            {
                var name = new Rect(rx, y, col, 22f * s);
                float high = MenuKit.SwatchesHigh(col, list.Length, perRow);
                int now = MenuKit.Swatches(new Rect(rx, y + 28f * s, col, high), list, Mathf.Clamp(at, 0, list.Length - 1), perRow, out int under);
                Name(name, label, names[under >= 0 ? under : now]);
                y += 28f * s + high + 26f * s;
                return (byte)now;
            }
            Look.Skin = Colours("Skin colour", Appearance.SkinTones, Appearance.SkinNames, Look.Skin, 5);
            Look.HairColour = Colours("Hair colour", Appearance.HairColours, Appearance.HairColourNames, Look.HairColour, 5);
            Look.Eyes = Colours("Eye colour", Appearance.EyeColours, Appearance.EyeNames, Look.Eyes, 5);

            // The middle: you.
            var stage = new Rect(x + col + 16f * s, r.y + 24f * s, rx - x - col - 32f * s, r.height - 24f * s - pad - bh - 20f * s);
            Floor(stage, s);
            FigureStage.Draw(stage, Look, LookOnly ? Class : PlayerClass.Survivor);

            // The bottom line.
            y = r.yMax - pad - bh;
            var result = Result.None;
            if (MenuKit.Button(new Rect(x, y, 130f * s, bh), LookOnly ? "Cancel" : BackName)) result = Result.Back;
            if (MenuKit.Button(new Rect(x + 142f * s, y, 158f * s, bh), "Randomize")) { Look = Appearance.Random(); }
            float zw = 104f * s, zx = stage.center.x - zw - 5f * s;
            bool face = FigureStage.Zoom > 0.5f;
            if (MenuKit.Button(new Rect(zx, y + 4f * s, zw, bh - 8f * s), "Body", false, true, !face, 15f)) FigureStage.Zoom = 0f;
            if (MenuKit.Button(new Rect(zx + zw + 10f * s, y + 4f * s, zw, bh - 8f * s), "Face", false, true, face, 15f)) FigureStage.Zoom = 1f;
            if (MenuKit.Button(new Rect(r.xMax - pad - 210f * s, y, 210f * s, bh), LookOnly ? "Save" : "Next: class", true))
            {
                Remember();
                if (LookOnly) result = Result.Done;
                else { At = Step.Class; FigureStage.Zoom = 0f; }
            }
            return result;
        }

        static void Floor(Rect r, float s) => Glass.Box(r, new Color(0.42f, 0.66f, 0.90f, 0.055f), 12f * s);

        // ---- the class -----------------------------------------------------------------------------------------------

        static readonly Color GoodInk = new Color(0.46f, 0.88f, 0.50f), BadInk = new Color(0.96f, 0.45f, 0.40f);

        void Turn(int by)
        {
            int n = Classes.All.Length;
            Class = Classes.All[((int)Class + by + n) % n];
            FigureStage.Swing();
        }

        Result DrawClass(Rect r, float s)
        {
            float pad = 32f * s, bh = 44f * s, left = 360f * s;
            var e = Event.current;
            if (e.type == EventType.KeyDown && (e.keyCode == KeyCode.LeftArrow || e.keyCode == KeyCode.RightArrow)) { Turn(e.keyCode == KeyCode.LeftArrow ? -1 : 1); UiKit.PlayClick(); e.Use(); }

            var stage = new Rect(r.x + pad, r.y + 24f * s, left, r.height - 24f * s - pad - bh - 20f * s);
            Floor(stage, s);
            FigureStage.Draw(stage, Look, Class);

            var info = Classes.Info(Class);
            float x = stage.xMax + 36f * s, w = r.xMax - pad - x, y = r.y + 30f * s, a = 46f * s;
            // The name between two arrows, and a dot for each class.
            if (MenuKit.Arrow(new Rect(x, y, a, a), false)) Turn(-1);
            if (MenuKit.Arrow(new Rect(x + w - a, y, a, a), true)) Turn(1);
            MenuKit.Text(new Rect(x + a, y - 2f * s, w - 2f * a, a), info.Name, 32f, Glass.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            y += a + 8f * s;
            int n = Classes.All.Length;
            for (int i = 0; i < n; i++)
            {
                float d = 9f * s;
                var dot = new Rect(x + w / 2f + (i - (n - 1) / 2f) * 24f * s - d / 2f, y, d, d);
                bool here = i == (int)Class;
                Glass.Box(dot, here ? MenuKit.Accent : new Color(0.75f, 0.88f, 1f, 0.30f), d / 2f);
                if (!here && GUI.Button(new Rect(dot.x - 7f * s, dot.y - 7f * s, d + 14f * s, d + 14f * s), GUIContent.none, GUIStyle.none)) { Class = Classes.All[i]; FigureStage.Swing(); UiKit.PlayClick(); }
            }
            y += 28f * s;
            float ah = 52f * s;
            About(new Rect(x, y, w, ah), info.About, s);
            y += ah + 14f * s;
            MenuKit.Rule(x, y, w);
            y += 16f * s;

            if (info.Traits.Length == 0)
                MenuKit.Text(new Rect(x, y, w, 60f * s), "No bonuses, no penalties and no special traits.", 17f, Glass.Soft, TextAnchor.UpperLeft, FontStyle.Normal, true);
            foreach (var t in info.Traits)
            {
                bool special = t.Type == Trait.Kind.Special;
                var ink = special ? MenuKit.Accent : t.Type == Trait.Kind.Good ? GoodInk : BadInk;
                float high = special ? 74f * s : 38f * s;
                if (special)
                {
                    var box = new Rect(x, y, w, high - 10f * s);
                    Glass.Box(box, Glass.A(MenuKit.Accent, 0.10f), 9f * s);
                    Glass.Ring(box, Glass.A(MenuKit.Accent, 0.55f), Mathf.Max(1f, 1.2f * s), 9f * s);
                    MenuKit.Text(new Rect(x + 16f * s, y + 8f * s, w, 24f * s), t.Name, 18f, ink, TextAnchor.MiddleLeft, FontStyle.Bold);
                    MenuKit.Text(new Rect(x, y + 8f * s, w - 16f * s, 24f * s), "Only this class", 13.5f, Glass.A(ink, 0.85f), TextAnchor.MiddleRight);
                    MenuKit.Text(new Rect(x + 16f * s, y + 32f * s, w - 32f * s, 24f * s), Capital(t.Text), 16f, Glass.Text);
                }
                else
                {
                    float d = 8f * s;
                    Glass.Box(new Rect(x + 4f * s, y + 15f * s - d / 2f, d, d), ink, d / 2f);
                    MenuKit.Text(new Rect(x + 24f * s, y, 160f * s, 30f * s), t.Name, 16f, ink, TextAnchor.MiddleLeft, FontStyle.Bold);
                    MenuKit.Text(new Rect(x + 184f * s, y, w - 184f * s, 30f * s), Capital(t.Text), 16f, Glass.Text);
                }
                y += high;
            }

            y = r.yMax - pad - bh;
            var result = Result.None;
            if (MenuKit.Button(new Rect(r.x + pad, y, 130f * s, bh), "Back")) At = Step.Look;
            MenuKit.Text(new Rect(x, y, w - 230f * s, bh), "You keep your class in this world.", 14.5f, Glass.Soft);
            if (MenuKit.Button(new Rect(r.xMax - pad - 210f * s, y, 210f * s, bh), Finish, true)) result = Result.Done;
            return result;
        }

        static string Capital(string t) => t.Length > 0 && char.IsLower(t[0]) ? char.ToUpperInvariant(t[0]) + t.Substring(1) : t;

        static GUIStyle about;
        static void About(Rect r, string t, float s)
        {
            about ??= new GUIStyle { alignment = TextAnchor.UpperCenter, fontStyle = FontStyle.Italic, wordWrap = true };
            about.fontSize = Mathf.RoundToInt(16.5f * s);
            about.normal.textColor = Glass.Soft;
            GUI.Label(r, t, about);
        }

        /// <summary>Esc: one step back. Returns true if that was inside this screen.</summary>
        public bool Back() { if (At == Step.Class) { At = Step.Look; return true; } return false; }
    }
}
