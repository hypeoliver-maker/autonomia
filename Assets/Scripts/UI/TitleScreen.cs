using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The title menu: the logo in the middle with its gear turning slowly, a few words under it, and scenes from the game behind it (Menu/MenuScenes.cs).
    /// New game goes world, character, class; the world is only made at the very end, so turning back leaves nothing behind.
    /// </summary>
    public sealed class TitleScreen
    {
        enum Page { Main, Worlds, Create, Options, Join, Character }

        Page page = Page.Main;
        List<WorldInfo> worlds;            // null until they have been read
        Task<List<WorldInfo>> reading;
        int selected = -1, confirmDelete = -1;
        float scroll;
        string newName = "", newSeed = "", error = "";
        Difficulty difficulty = Difficulty.Normal;
        string joinCode = "", playerName;
        bool hostOnEnter;
        readonly CharacterScreen character = new CharacterScreen();
        WorldInfo unborn;                  // a world from an older version that nobody has entered: its player is made first
        float shown = 1f;                  // the main page fades in

        /// <summary>The logo and the menu are on the screen (not a page with a sheet).</summary>
        public bool OnMain => page == Page.Main;

        void Go(Page p)
        {
            page = p;
            error = "";
            confirmDelete = -1;
            if (p == Page.Worlds || p == Page.Main) Refresh();
            if (p == Page.Options) OptionsMenu.Reset();
            if (p == Page.Main) { shown = 0f; unborn = null; }
        }

        // The list is read beside the game: worlds can be many megabytes.
        void Refresh()
        {
            string root = SaveSystem.Root;
            reading = Task.Run(() => SaveSystem.List(root));
        }

        void TakeList()
        {
            if (reading == null) { if (worlds == null) Refresh(); return; }
            if (!reading.IsCompleted) return;
            if (reading.IsFaulted) { worlds = new List<WorldInfo>(); error = "Could not read worlds: " + reading.Exception?.GetBaseException().Message; }
            else worlds = reading.Result;
            reading = null;
            if (selected < 0 || selected >= worlds.Count) selected = worlds.Count > 0 ? 0 : -1;
        }

        /// <summary>Back at the title after a world: the list is old now.</summary>
        public void Left() { page = Page.Main; worlds = null; reading = null; selected = -1; hostOnEnter = false; shown = 0f; }

        /// <summary>Esc goes back one step.</summary>
        void HandleEscape()
        {
            var e = Event.current;
            if (e.type != EventType.KeyDown || e.keyCode != KeyCode.Escape) return;
            switch (page)
            {
                case Page.Character: if (!character.Back()) Go(unborn != null ? Page.Worlds : Page.Create); break;
                case Page.Options: if (!OptionsMenu.StopWaiting()) { GameSettings.Save(); Go(Page.Main); } break;
                case Page.Main: return;
                default: Go(Page.Main); break;
            }
            e.Use();
        }

        public void Draw(GameManager gm)
        {
            float s = UiKit.S;
            if (Event.current.type == EventType.Repaint) shown = Mathf.MoveTowards(shown, 1f, Time.unscaledDeltaTime * 2.5f);
            if (Event.current.type == EventType.Layout) TakeList();
            HandleEscape();
            MenuScenes.DrawFade();
            if (page != Page.Main) UiKit.Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0.01f, 0.02f, 0.05f, 0.34f));
            switch (page)
            {
                case Page.Main: DrawMain(gm, s); break;
                case Page.Worlds: DrawWorlds(gm, s); break;
                case Page.Create: DrawCreate(s); break;
                case Page.Options: if (OptionsMenu.Draw()) Go(Page.Main); break;
                case Page.Join: DrawJoin(s); break;
                case Page.Character: DrawCharacter(gm); break;
            }
        }


        // ---- the main page ----

        static Texture2D shade;
        /// <summary>A soft dark cloud behind the logo and the words, so they can be read on any scene.</summary>
        static void Shade(float s)
        {
            if (shade == null)
            {
                const int n = 64;
                shade = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
                var px = new Color[n * n];
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f, k = Mathf.Clamp01(1f - Mathf.Sqrt(u * u + v * v));
                    px[y * n + x] = new Color(1f, 1f, 1f, k * k * (3f - 2f * k));
                }
                shade.SetPixels(px); shade.Apply(false, true);
            }
            var c = GUI.color;
            GUI.color = new Color(0.01f, 0.02f, 0.05f, 0.62f * c.a);
            float w = 1150f * s, h = 1120f * s;
            GUI.DrawTexture(new Rect((Screen.width - w) / 2f, Screen.height * 0.54f - h / 2f, w, h), shade);
            GUI.color = c;
        }

        void DrawMain(GameManager gm, float s)
        {
            float cx = Screen.width / 2f, fade = Mathf.SmoothStep(0f, 1f, shown);
            GUI.color = new Color(1f, 1f, 1f, fade);
            Shade(s);
            float letter = Mathf.Min(96f * s, Screen.width * 0.80f / GameLogo.Width(1f));
            GameLogo.Draw(new Vector2(cx, 268f * s), letter, 392f * s, fade);

            float bw = 330f * s, bh = 45f * s, y = 502f * s;
            bool Line(string t, bool first = false, bool enabled = true) { var r = new Rect(cx - bw / 2f, y, bw, bh); y += bh + 4f * s; return MenuKit.Word(r, t, 23f, first, enabled); }
            var last = worlds?.Find(w => w.Data.hasPlayer);   // the newest one somebody has really played
            if (last != null)
            {
                float at = y;
                if (Line("Continue", true)) { Enter(gm, last); GUIUtility.ExitGUI(); }
                y = at + bh - 6f * s;
                MenuKit.Text(new Rect(cx - bw / 2f, y, bw, 20f * s), last.Name, 14f, new Color(1f, 1f, 1f, 0.72f * fade), TextAnchor.MiddleCenter);
                y += 26f * s;
            }
            if (Line("New game")) { newName = ""; newSeed = ""; difficulty = Difficulty.Normal; Go(Page.Create); }
            if (worlds != null && worlds.Count > 0 && Line("Load game")) Go(Page.Worlds);
            if (Line("Join multiplayer")) Go(Page.Join);
            if (Line("Settings")) Go(Page.Options);
            if (Line("Leave game"))
            {
                GameSettings.Save();
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }
            if (error.Length > 0) MenuKit.Text(new Rect(0, Screen.height - 40f * s, Screen.width, 26f * s), error, 14f, Glass.Red, TextAnchor.MiddleCenter);
            GUI.color = Color.white;
        }

        // ---- your worlds ----

        static Rect Middle(float w, float h, float s)
        {
            w = Mathf.Min(w * s, Screen.width - 40f); h = Mathf.Min(h * s, Screen.height - 40f);
            var r = new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f, w, h);
            MenuKit.Sheet(r);
            return r;
        }

        static void Heading(Rect r, string t, float s) => MenuKit.Text(new Rect(r.x + 32f * s, r.y + 20f * s, r.width - 64f * s, 40f * s), t, 26f, Glass.Text, TextAnchor.MiddleLeft, FontStyle.Bold);

        static string When(System.DateTime t)
        {
            int days = (System.DateTime.Now.Date - t.Date).Days;
            return (days == 0 ? "today" : days == 1 ? "yesterday" : t.ToString("d MMM yyyy", System.Globalization.CultureInfo.InvariantCulture)) + " " + t.ToString("HH:mm");
        }

        void DrawWorlds(GameManager gm, float s)
        {
            var r = Middle(780f, 660f, s);
            Heading(r, "Load game", s);
            float pad = 32f * s, x = r.x + pad, cw = r.width - 2 * pad, bh = 44f * s, item = 70f * s;
            var view = new Rect(x, r.y + 78f * s, cw, r.height - 78f * s - pad - bh - 22f * s);
            var list = worlds ?? new List<WorldInfo>();
            if (list.Count == 0) MenuKit.Text(view, reading != null || worlds == null ? "Reading your worlds..." : "No worlds yet.", 17f, Glass.Soft, TextAnchor.MiddleCenter);

            float all = list.Count * item, most = Mathf.Max(0f, all - view.height);
            var e = Event.current;
            if (e.type == EventType.ScrollWheel && view.Contains(e.mousePosition)) { scroll += e.delta.y * 20f * s; e.Use(); }
            scroll = Mathf.Clamp(scroll, 0f, most);
            WorldInfo open = null;
            GUI.BeginClip(view);
            for (int i = 0; i < list.Count; i++)
            {
                var ir = new Rect(0f, i * item - scroll, cw - (most > 0f ? 16f * s : 0f), item - 8f * s);
                if (ir.yMax < 0f || ir.y > view.height) continue;
                bool sel = i == selected, over = MenuKit.Over(ir);
                Glass.Box(ir, sel ? Glass.A(MenuKit.Accent, 0.13f) : over ? new Color(0.75f, 0.88f, 1f, 0.10f) : new Color(0.75f, 0.88f, 1f, 0.045f), 9f * s);
                if (sel) Glass.Ring(ir, Glass.A(MenuKit.Accent, 0.8f), Mathf.Max(1f, 1.3f * s), 9f * s);
                var d = list[i].Data;
                MenuKit.Text(new Rect(ir.x + 16f * s, ir.y + 7f * s, ir.width - 32f * s, 26f * s), list[i].Name, 18f, sel ? MenuKit.Accent : Glass.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                string line = (d.hasPlayer ? "Played " + When(list[i].LastPlayed) : "Not entered yet") + "     " + Classes.Info(Classes.From(d.playerClass)).Name + "     " + Difficulties.Names[(int)Difficulties.Of(d)];
                MenuKit.Text(new Rect(ir.x + 16f * s, ir.y + 33f * s, ir.width - 32f * s, 22f * s), line, 14f, Glass.Soft);
                MenuKit.Text(new Rect(ir.x + 16f * s, ir.y + 33f * s, ir.width - 32f * s, 22f * s), "Seed " + d.seed, 13f, Glass.A(Glass.Soft, 0.55f), TextAnchor.MiddleRight);
                if (e.type == EventType.MouseDown && e.button == 0 && ir.Contains(e.mousePosition))
                {
                    selected = i; confirmDelete = -1;
                    UiKit.PlayClick();
                    if (e.clickCount == 2) open = list[i];
                    e.Use();
                }
            }
            GUI.EndClip();
            if (most > 0f)
            {
                float h = view.height * view.height / all;
                Glass.Box(new Rect(view.xMax - 5f * s, view.y + (view.height - h) * scroll / most, 5f * s, h), new Color(0.75f, 0.88f, 1f, 0.35f), 2.5f * s);
            }

            float y = r.yMax - pad - bh, gap = 10f * s;
            bool has = selected >= 0 && selected < list.Count;
            if (MenuKit.Button(new Rect(x, y, 110f * s, bh), "Back")) Go(Page.Main);
            if (confirmDelete >= 0 && confirmDelete == selected && has)
            {
                MenuKit.Text(new Rect(x + 130f * s, y, cw - 390f * s, bh), "Delete this world for good?", 16f, Glass.Text);
                if (MenuKit.Button(new Rect(r.xMax - pad - 250f * s, y, 120f * s, bh), "Delete", false, true, true)) DeleteSelected();
                if (MenuKit.Button(new Rect(r.xMax - pad - 120f * s, y, 120f * s, bh), "Keep it", true)) confirmDelete = -1;
            }
            else
            {
                if (MenuKit.Button(new Rect(x + 110f * s + gap, y, 110f * s, bh), "Delete", false, has)) confirmDelete = selected;
                // Host: play the world and open it to friends at once (they join with the code shown in the game menu).
                if (MenuKit.Button(new Rect(r.xMax - pad - 170f * s - gap - 200f * s, y, 200f * s, bh), "Open to friends", false, has)) { hostOnEnter = true; open = list[selected]; }
                if (MenuKit.Button(new Rect(r.xMax - pad - 170f * s, y, 170f * s, bh), "Play", true, has)) open = list[selected];
            }
            if (error.Length > 0) MenuKit.Text(new Rect(x + 190f * s, r.y + 28f * s, cw - 190f * s, 24f * s), error, 14f, Glass.Red, TextAnchor.MiddleRight);
            if (open != null) { Enter(gm, open); GUIUtility.ExitGUI(); }
        }

        void DeleteSelected()
        {
            try { SaveSystem.Delete(worlds[selected]); worlds.RemoveAt(selected); error = ""; }
            catch (System.Exception e) { error = "Could not delete: " + e.Message; }
            confirmDelete = -1;
            selected = Mathf.Min(selected, worlds.Count - 1);
        }

        // ---- a new world ----

        static readonly string[] Steps = { "World", "Character", "Class" };

        void DrawCreate(float s)
        {
            var r = Middle(600f, 520f, s);
            CharacterScreen.DrawTrail(Steps, 0, r.y - 38f * s);
            Heading(r, "New world", s);
            float pad = 32f * s, x = r.x + pad, cw = r.width - 2 * pad, y = r.y + 80f * s, fh = 44f * s;
            MenuKit.Text(new Rect(x, y, cw, 24f * s), "Name", 15f, Glass.Soft);
            newName = MenuKit.Field(new Rect(x, y + 28f * s, cw, fh), "world name", newName, 32, "New World");
            y += 92f * s;
            MenuKit.Text(new Rect(x, y, cw, 24f * s), "Seed", 15f, Glass.Soft);
            newSeed = MenuKit.Field(new Rect(x, y + 28f * s, cw, fh), "world seed", newSeed, 24, "Random. A number or a word works too.");
            y += 92f * s;
            MenuKit.Text(new Rect(x, y, cw, 24f * s), "Difficulty", 15f, Glass.Soft);
            int many = Difficulties.Names.Length;
            float gap = 8f * s, part = (cw - (many - 1) * gap) / many;
            for (int i = 0; i < many; i++)
                if (MenuKit.Button(new Rect(x + i * (part + gap), y + 28f * s, part, fh), Difficulties.Names[i], false, true, (int)difficulty == i)) difficulty = (Difficulty)i;
            MenuKit.Text(new Rect(x, y + 28f * s + fh + 6f * s, cw, 24f * s), Difficulties.Note, 13.5f, Glass.A(Glass.Soft, 0.8f));

            y = r.yMax - pad - fh;
            if (MenuKit.Button(new Rect(x, y, 130f * s, fh), "Back")) Go(Page.Main);
            var e = Event.current;
            bool enter = e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter);
            if (MenuKit.Button(new Rect(r.xMax - pad - 230f * s, y, 230f * s, fh), "Next: character", true) || enter)
            {
                if (enter) e.Use();
                GUIUtility.keyboardControl = 0;
                character.Open();
                character.Trail = Steps; character.TrailFrom = 1; character.Finish = "Start the game";
                Go(Page.Character);
            }
        }

        void DrawCharacter(GameManager gm)
        {
            var got = character.Draw();
            if (got == CharacterScreen.Result.Back) { Go(unborn != null ? Page.Worlds : Page.Create); return; }
            if (got != CharacterScreen.Result.Done) return;
            try
            {
                var info = unborn ?? SaveSystem.Create(newName, SaveSystem.ParseSeed(newSeed), difficulty);
                unborn = null;
                info.Data.look = character.Look.Pack();
                info.Data.playerClass = (int)character.Class;
                Enter(gm, info);
                GUIUtility.ExitGUI();
            }
            catch (System.Exception e) when (!(e is ExitGUIException)) { Go(Page.Create); error = "Could not create the world: " + e.Message; Debug.LogException(e); }
        }

        void Enter(GameManager gm, WorldInfo info)
        {
            if (!info.Data.hasPlayer && info.Data.look == 0)   // made by an older version and never entered: who are you?
            {
                unborn = info;
                character.Open();
                character.Trail = null; character.Finish = "Start the game";
                page = Page.Character;
                return;
            }
            page = Page.Main;
            gm.OpenWorld(info);
            if (hostOnEnter) NetSession.Instance?.Host();
            hostOnEnter = false;
        }

        // ---- a friend's world ----

        void DrawJoin(float s)
        {
            var net = NetSession.Instance;
            playerName ??= NetSession.PlayerName;
            var r = Middle(600f, 400f, s);
            Heading(r, "Join multiplayer", s);
            float pad = 32f * s, x = r.x + pad, cw = r.width - 2 * pad, y = r.y + 80f * s, fh = 44f * s;
            MenuKit.Text(new Rect(x, y, cw, 24f * s), "Your name", 15f, Glass.Soft);
            playerName = MenuKit.Field(new Rect(x, y + 28f * s, cw, fh), "player name", playerName, 20, "Player");
            y += 92f * s;
            MenuKit.Text(new Rect(x, y, cw, 24f * s), "Join code", 15f, Glass.Soft);
            joinCode = MenuKit.Field(new Rect(x, y + 28f * s, cw, fh), "join code", joinCode, 40, "From your friend's game menu. An IP address works too.");
            bool busy = net != null && net.Busy;
            string status = error.Length > 0 ? error : net != null ? net.Status : "Multiplayer is not available";
            MenuKit.Text(new Rect(x, y + 28f * s + fh + 8f * s, cw, 24f * s), status, 14f, Glass.Soft);

            y = r.yMax - pad - fh;
            if (MenuKit.Button(new Rect(x, y, 130f * s, fh), busy ? "Cancel" : "Back"))
            {
                if (busy) net.Stop();
                else Go(Page.Main);
            }
            if (MenuKit.Button(new Rect(r.xMax - pad - 200f * s, y, 200f * s, fh), busy ? "Joining..." : "Join", true, net != null && !busy && joinCode.Trim().Length > 0))
            {
                NetSession.PlayerName = playerName;
                net.Join(joinCode);
            }
        }
    }
}
