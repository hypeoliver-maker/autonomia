using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>Title menu: Play (world list with create / delete), Options, Quit.</summary>
    public sealed class TitleScreen
    {
        enum Page { Main, Worlds, Create, Options, Join }

        // Multiplayer (Assets/Scripts/Net/): join a friend's world by code, or host one of your own worlds.
        string joinCode = "", playerName;
        bool hostOnEnter;

        Page page = Page.Main;
        List<WorldInfo> worlds = new List<WorldInfo>();
        int selected = -1;
        int confirmDelete = -1;
        Vector2 scroll;
        string newName = "", newSeed = "", error = "";

        void Go(Page p)
        {
            page = p;
            error = "";
            confirmDelete = -1;
            if (p == Page.Worlds) Refresh();
            if (p == Page.Options) OptionsMenu.Reset();
        }

        void Refresh()
        {
            try { worlds = SaveSystem.List(); }
            catch (System.Exception e) { worlds = new List<WorldInfo>(); error = "Could not read worlds: " + e.Message; }
            selected = worlds.Count > 0 ? 0 : -1;
        }

        /// <summary>Esc on a sub page goes back one step.</summary>
        void HandleEscape()
        {
            var e = Event.current;
            if (e.type != EventType.KeyDown || e.keyCode != KeyCode.Escape) return;
            if (page == Page.Create) Go(Page.Worlds);
            else if (page != Page.Main) Go(Page.Main);
            e.Use();
        }

        public void Draw(GameManager gm)
        {
            float s = UiKit.S;
            UiKit.Dimmer();
            HandleEscape();
            switch (page)
            {
                case Page.Main: DrawMain(s); break;
                case Page.Worlds: DrawWorlds(gm, s); break;
                case Page.Create: DrawCreate(gm, s); break;
                case Page.Options: if (OptionsMenu.Draw()) Go(Page.Main); break;
                case Page.Join: DrawJoin(s); break;
            }
        }

        /// <summary>Join game: your name and the friend's join code (or IP address). Minimal on purpose; styled later.</summary>
        void DrawJoin(float s)
        {
            var net = NetSession.Instance;
            playerName ??= NetSession.PlayerName;
            float w = Mathf.Min(560f * s, Screen.width - 40f), h = 420f * s;
            var r = new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f, w, h);
            UiKit.Panel(r);
            float pad = 28f * s, x = r.x + pad, cw = w - 2 * pad, y = r.y + 14f * s, fh = 40f * s;
            GUI.Label(new Rect(x, y, cw, 44f * s), "Join game", UiKit.Heading);
            y += 62f * s;
            GUI.Label(new Rect(x, y, cw, 26f * s), "Your name", UiKit.Left);
            y += 28f * s;
            playerName = UiKit.TextField(new Rect(x, y, cw, fh), playerName, 20);
            y += fh + 14f * s;
            GUI.Label(new Rect(x, y, cw, 26f * s), "Join code from the host (or their IP address)", UiKit.Left);
            y += 28f * s;
            joinCode = UiKit.TextField(new Rect(x, y, cw, fh), joinCode, 40);
            y += fh + 18f * s;
            float bw = (cw - 10f * s) / 2f, bh = 46f * s;
            bool busy = net != null && net.Busy;
            if (UiKit.Button(new Rect(x, y, bw, bh), busy ? "Joining..." : "Join", net != null && !busy && joinCode.Trim().Length > 0))
            {
                NetSession.PlayerName = playerName;
                net.Join(joinCode);
            }
            if (UiKit.Button(new Rect(x + bw + 10f * s, y, bw, bh), busy ? "Cancel" : "Back"))
            {
                if (busy) net.Stop();
                Go(Page.Main);
            }
            string status = net != null ? net.Status : "Multiplayer is not available";
            if (status.Length > 0) GUI.Label(new Rect(x, r.yMax - 44f * s, cw, 32f * s), status, UiKit.Dimmed);
        }

        void DrawMain(float s)
        {
            float cx = Screen.width / 2f;
            var shade = GUI.color;
            GUI.color = new Color(0f, 0.04f, 0.10f, 0.55f);
            GUI.Label(new Rect(4f * s, Screen.height * 0.16f + 5f * s, Screen.width, 100f * s), "AUTONOMIA", UiKit.Title);
            GUI.color = shade;
            GUI.Label(new Rect(0, Screen.height * 0.16f, Screen.width, 100f * s), "AUTONOMIA", UiKit.Title);
            Glass.Box(new Rect(cx - 90f * s, Screen.height * 0.16f + 88f * s, 180f * s, 4f * s), Glass.Cyan, 2f * s);
            GUI.Label(new Rect(0, Screen.height * 0.16f + 92f * s, Screen.width, 30f * s), "a voxel world", UiKit.Center);

            float bw = 360f * s, bh = 54f * s, gap = 14f * s;
            float y = Screen.height * 0.40f;
            if (UiKit.Button(new Rect(cx - bw / 2f, y, bw, bh), "Play")) Go(Page.Worlds);
            y += bh + gap;
            if (UiKit.Button(new Rect(cx - bw / 2f, y, bw, bh), "Join game")) Go(Page.Join);   // a friend's world (Net/)
            y += bh + gap;
            if (UiKit.Button(new Rect(cx - bw / 2f, y, bw, bh), "Options")) Go(Page.Options);
            y += bh + gap;
            if (UiKit.Button(new Rect(cx - bw / 2f, y, bw, bh), "Quit game"))
            {
                GameSettings.Save();
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }
            GUI.Label(new Rect(0, Screen.height - 34f * s, Screen.width, 26f * s), "Worlds are saved in " + SaveSystem.Root, UiKit.Center);
        }

        void DrawWorlds(GameManager gm, float s)
        {
            float w = Mathf.Min(760f * s, Screen.width - 40f), h = Mathf.Min(640f * s, Screen.height - 40f);
            var r = new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f, w, h);
            UiKit.Panel(r);
            float pad = 28f * s, x = r.x + pad, cw = w - 2 * pad;
            GUI.Label(new Rect(x, r.y + 14f * s, cw, 44f * s), "Select world", UiKit.Heading);

            float listTop = r.y + 70f * s, bh = 46f * s;
            float listH = r.yMax - listTop - pad - 2 * bh - 28f * s;
            var view = new Rect(x, listTop, cw, listH);
            Glass.Box(view, new Color(0f, 0.05f, 0.11f, 0.55f), 12f * s);

            float item = 66f * s;
            if (worlds.Count == 0)
            {
                GUI.Label(view, "No worlds yet.", UiKit.Center);
            }
            else
            {
                scroll = GUI.BeginScrollView(view, scroll, new Rect(0, 0, cw - 18f * s, worlds.Count * item));
                for (int i = 0; i < worlds.Count; i++)
                {
                    var ir = new Rect(4f * s, i * item + 4f * s, cw - 26f * s, item - 6f * s);
                    bool sel = i == selected;
                    UiKit.Surface(ir, true, sel, ir.Contains(Event.current.mousePosition));
                    GUI.Label(new Rect(ir.x + 12f * s, ir.y + 4f * s, ir.width - 24f * s, 28f * s), "<b>" + Escape(worlds[i].Name) + "</b>", UiKit.Left);
                    string info = worlds[i].Data.hasPlayer ? "Last played " + worlds[i].LastPlayed.ToString("yyyy-MM-dd HH:mm") : "New world, not entered yet";
                    GUI.Label(new Rect(ir.x + 12f * s, ir.y + 30f * s, ir.width - 24f * s, 24f * s), info + "   -   Seed " + worlds[i].Data.seed, UiKit.Dimmed);
                    var e = Event.current;
                    if (e.type == EventType.MouseDown && e.button == 0 && ir.Contains(e.mousePosition))
                    {
                        selected = i; confirmDelete = -1;
                        UiKit.PlayClick();
                        if (e.clickCount == 2) { Enter(gm, worlds[i]); GUIUtility.ExitGUI(); }
                        e.Use();
                    }
                }
                GUI.EndScrollView();
            }

            float y = view.yMax + 14f * s;
            bool has = selected >= 0 && selected < worlds.Count;
            float third = (cw - 2 * 10f * s) / 3f;
            if (UiKit.Button(new Rect(x, y, third * 1.5f + 5f * s, bh), "Play selected world", has)) { Enter(gm, worlds[selected]); GUIUtility.ExitGUI(); }
            if (UiKit.Button(new Rect(x + third * 1.5f + 15f * s, y, third * 1.5f - 5f * s, bh), "Create new world")) { newName = ""; newSeed = ""; Go(Page.Create); }
            y += bh + 10f * s;
            if (confirmDelete >= 0 && confirmDelete == selected && has)
            {
                if (UiKit.Button(new Rect(x, y, third, bh), "Really delete")) { DeleteSelected(); }
                if (UiKit.Button(new Rect(x + third + 10f * s, y, third, bh), "Keep it")) confirmDelete = -1;
            }
            else
            {
                if (UiKit.Button(new Rect(x, y, third, bh), "Delete", has)) confirmDelete = selected;
                // Host: play the world and open it to friends at once (they join with the code shown in the game menu).
                if (UiKit.Button(new Rect(x + third + 10f * s, y, third, bh), "Host selected world", has))
                {
                    hostOnEnter = true;
                    Enter(gm, worlds[selected]);
                    GUIUtility.ExitGUI();
                }
            }
            if (UiKit.Button(new Rect(x + 2 * (third + 10f * s), y, third, bh), "Back")) Go(Page.Main);
            if (error.Length > 0) GUI.Label(new Rect(x, r.yMax - pad - 4f * s, cw, 24f * s), error, UiKit.Dimmed);
        }

        void DrawCreate(GameManager gm, float s)
        {
            float w = Mathf.Min(560f * s, Screen.width - 40f), h = 380f * s;
            var r = new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f, w, h);
            UiKit.Panel(r);
            float pad = 28f * s, x = r.x + pad, cw = w - 2 * pad, y = r.y + 14f * s, fh = 40f * s;
            GUI.Label(new Rect(x, y, cw, 44f * s), "Create new world", UiKit.Heading);
            y += 62f * s;
            GUI.Label(new Rect(x, y, cw, 26f * s), "World name", UiKit.Left);
            y += 28f * s;
            newName = UiKit.TextField(new Rect(x, y, cw, fh), newName, 32);
            y += fh + 14f * s;
            GUI.Label(new Rect(x, y, cw, 26f * s), "Seed (empty = random; a word works too)", UiKit.Left);
            y += 28f * s;
            newSeed = UiKit.TextField(new Rect(x, y, cw, fh), newSeed, 24);
            y += fh + 18f * s;
            float bw = (cw - 10f * s) / 2f, bh = 46f * s;
            if (UiKit.Button(new Rect(x, y, bw, bh), "Create and play"))
            {
                try
                {
                    var info = SaveSystem.Create(newName, SaveSystem.ParseSeed(newSeed));
                    Enter(gm, info);
                    GUIUtility.ExitGUI();
                }
                catch (System.Exception e) when (!(e is ExitGUIException)) { error = "Could not create world: " + e.Message; }
            }
            if (UiKit.Button(new Rect(x + bw + 10f * s, y, bw, bh), "Cancel")) Go(Page.Worlds);
            if (error.Length > 0) GUI.Label(new Rect(x, r.yMax - 40f * s, cw, 28f * s), error, UiKit.Dimmed);
        }

        void Enter(GameManager gm, WorldInfo info)
        {
            page = Page.Main;
            gm.OpenWorld(info);
            if (hostOnEnter) NetSession.Instance?.Host();
            hostOnEnter = false;
        }

        void DeleteSelected()
        {
            try { SaveSystem.Delete(worlds[selected]); error = ""; }
            catch (System.Exception e) { error = "Could not delete: " + e.Message; }
            confirmDelete = -1;
            Refresh();
        }

        static string Escape(string t) => t.Replace("<", "<​");
    }
}
