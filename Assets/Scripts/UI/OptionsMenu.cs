using System;
using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>The settings screen, shared by the title menu and the in-game menu. Everything on it works at once and is remembered (Save/GameSettings.cs).</summary>
    public static class OptionsMenu
    {
        public enum Page { Graphics, Optimization, Screen, Sound, Controls, Interface }
        static readonly string[] Tabs = { "Graphics", "Optimization", "Screen", "Sound", "Controls", "Interface" };
        /// <summary>The page that is open (the screenshots turn it).</summary>
        public static Page Tab;
        public static Vector2 Scroll;
        static float content;
        static KeyCode? waiting;     // the action that gets the next key you press
        static bool sureReset;

        public static void Reset() { Tab = Page.Graphics; Scroll = Vector2.zero; waiting = null; sureReset = false; }

        /// <summary>The next key pressed is being chosen for an action, so it does nothing else.</summary>
        public static bool WaitingForKey => waiting != null;

        /// <summary>Esc: stops waiting for a key first. Returns true if it did.</summary>
        public static bool StopWaiting() { if (waiting == null) return false; waiting = null; return true; }

        static readonly string[] Off_On = { "Off", "On" };
        static readonly int[] Views = { 4, 5, 6, 7, 8, 10, 12, 14, 16, 20, 24, 32, 40, 48 }, Edges = { 0, 2, 4, 8 }, Limits = { 0, 30, 60, 75, 90, 120, 144, 165, 240 };
        static readonly string[] ViewNames = Array.ConvertAll(Views, v => v + " chunks"), EdgeNames = { "Off", "2x", "4x", "8x" },
            LimitNames = Array.ConvertAll(Limits, v => v == 0 ? "No limit" : v + " fps");

        static int Near(int[] list, int v) { int best = 0; for (int i = 1; i < list.Length; i++) if (Mathf.Abs(list[i] - v) < Mathf.Abs(list[best] - v)) best = i; return best; }
        static string Pct(float v) => Mathf.RoundToInt(v * 100f) + "%";
        static float Step(float v, float by) => Mathf.Round(v / by) * by;

        /// <summary>Draws the settings. Returns true when the player is done.</summary>
        public static bool Draw()
        {
            float s = UiKit.S;
            TakeKey();
            float w = Mathf.Min(1000f * s, UnityEngine.Screen.width - 40f), h = Mathf.Min(720f * s, UnityEngine.Screen.height - 40f);
            var r = new Rect((UnityEngine.Screen.width - w) / 2f, (UnityEngine.Screen.height - h) / 2f, w, h);
            MenuKit.Sheet(r);

            // The pages at the left.
            float side = 210f * s, pad = 28f * s;
            MenuKit.Text(new Rect(r.x + pad, r.y + 22f * s, side, 40f * s), "Settings", 27f, Glass.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            float y = r.y + 86f * s;
            for (int i = 0; i < Tabs.Length; i++, y += 46f * s)
            {
                var b = new Rect(r.x + 16f * s, y, side - 20f * s, 40f * s);
                bool here = (int)Tab == i, over = MenuKit.Over(b);
                if (here || over) Glass.Box(b, here ? Glass.A(MenuKit.Accent, 0.14f) : new Color(0.75f, 0.88f, 1f, 0.07f), 8f * s);
                if (here) Glass.Box(new Rect(b.x, b.y + 9f * s, 3f * s, b.height - 18f * s), MenuKit.Accent, 1.5f * s);
                MenuKit.Text(new Rect(b.x + 14f * s, b.y, b.width, b.height), Tabs[i], 17f, here ? MenuKit.Accent : Glass.Text, TextAnchor.MiddleLeft, here ? FontStyle.Bold : FontStyle.Normal);
                if (GUI.Button(b, GUIContent.none, GUIStyle.none) && !here) { Tab = (Page)i; Scroll = Vector2.zero; waiting = null; UiKit.PlayClick(); }
            }
            float bh = 42f * s;
            if (MenuKit.Button(new Rect(r.x + 16f * s, r.yMax - pad - bh, side - 20f * s, bh), sureReset ? "Yes, reset all" : "Reset all", false, true, sureReset, 15f))
            {
                if (sureReset) GameSettings.ResetAll();
                sureReset = !sureReset;
            }

            // The settings at the right, on a page that scrolls.
            UiKit.Fill(new Rect(r.x + side + 8f * s, r.y + 22f * s, Mathf.Max(1f, s), h - 44f * s), MenuKit.Line);
            float x = r.x + side + 8f * s + pad, cw = r.xMax - pad - x;
            var view = new Rect(x, r.y + 24f * s, cw, h - 24f * s - pad - bh - 16f * s);
            bool scrolls = content > view.height + 1f;
            float lw = cw - (scrolls ? 22f * s : 0f);
            var e = Event.current;
            if (e.type == EventType.ScrollWheel && view.Contains(e.mousePosition)) { Scroll.y += e.delta.y * 18f * s; e.Use(); }
            Scroll.y = Mathf.Clamp(Scroll.y, 0f, Mathf.Max(0f, content - view.height));
            GUI.BeginClip(view);
            var line = new Rect(0f, -Scroll.y, lw, 46f * s);
            switch (Tab)
            {
                case Page.Graphics: Graphics(ref line); break;
                case Page.Optimization: Optimization(ref line); break;
                case Page.Screen: Picture(ref line); break;
                case Page.Sound: Sound(ref line); break;
                case Page.Controls: Controls(ref line); break;
                case Page.Interface: Interface(ref line); break;
            }
            content = line.y + Scroll.y;
            GUI.EndClip();
            if (scrolls) Bar(new Rect(view.xMax - 6f * s, view.y, 6f * s, view.height), view.height);

            bool done = MenuKit.Button(new Rect(r.xMax - pad - 170f * s, r.yMax - pad - bh, 170f * s, bh), "Done", true);
            if (done) { waiting = null; sureReset = false; GameSettings.Save(); }
            return done;
        }

        static void Bar(Rect r, float seen)
        {
            float s = UiKit.S, h = Mathf.Max(30f * s, r.height * seen / content), room = r.height - h, max = content - seen;
            int id = GUIUtility.GetControlID(FocusType.Passive);
            var e = Event.current;
            var hit = new Rect(r.x - 8f * s, r.y, r.width + 16f * s, r.height);
            void To(float y) => Scroll.y = Mathf.Clamp01((y - r.y - h / 2f) / Mathf.Max(1f, room)) * max;
            switch (e.GetTypeForControl(id))
            {
                case EventType.MouseDown: if (e.button == 0 && hit.Contains(e.mousePosition)) { GUIUtility.hotControl = id; To(e.mousePosition.y); e.Use(); } break;
                case EventType.MouseDrag: if (GUIUtility.hotControl == id) { To(e.mousePosition.y); e.Use(); } break;
                case EventType.MouseUp: if (GUIUtility.hotControl == id) { GUIUtility.hotControl = 0; e.Use(); } break;
            }
            Glass.Box(r, new Color(0.75f, 0.88f, 1f, 0.07f), 3f * s);
            Glass.Box(new Rect(r.x, r.y + room * Scroll.y / Mathf.Max(1f, max), r.width, h), GUIUtility.hotControl == id ? MenuKit.Accent : new Color(0.75f, 0.88f, 1f, 0.35f), 3f * s);
        }

        // ---- lines ----

        static Rect Next(ref Rect line, float high = 46f)
        {
            var r = line; r.height = high * UiKit.S;
            line.y += r.height + 4f * UiKit.S;
            return r;
        }

        static void Head(ref Rect line, string t)
        {
            float s = UiKit.S;
            if (line.y + Scroll.y > 1f) line.y += 14f * s;
            MenuKit.Text(new Rect(line.x, line.y, line.width, 24f * s), t, 13.5f, MenuKit.Accent, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuKit.Rule(line.x, line.y + 28f * s, line.width);
            line.y += 34f * s;
        }

        static void Note(ref Rect line, string t)
        {
            float s = UiKit.S, h = MenuKit.HighOf(t, 13.5f, line.width) + 4f * s;
            MenuKit.Text(new Rect(line.x, line.y + 4f * s, line.width, h), t, 13.5f, Glass.A(Glass.Soft, 0.85f), TextAnchor.UpperLeft, FontStyle.Normal, true);
            line.y += h + 8f * s;
        }

        // ---- pages ----

        /// <summary>Potato, Standard, NASA Database: on top of both pages they change.</summary>
        static void Presets(ref Rect line)
        {
            float s = UiKit.S;
            Head(ref line, "PRESET");
            var row = Next(ref line, 44f);
            var now = GameSettings.Preset;
            float bw = (row.width - 2f * 10f * s) / 3f;
            for (int i = 0; i < 3; i++)
                if (MenuKit.Button(new Rect(row.x + i * (bw + 10f * s), row.y, bw, 40f * s), GameSettings.PresetNames[i], false, true, (int)now == i, 16f)) GameSettings.Preset = (GraphicsPreset)i;
            Note(ref line, now == GraphicsPreset.Custom ? "Custom: your own mix. A preset sets everything on the pages Graphics and Optimization at once." :
                now == GraphicsPreset.Potato ? "For slow computers: a short view and no shadows, but still grass, clouds and a sharp picture." :
                now == GraphicsPreset.Standard ? "How the game is meant to look." : "For the strongest computers: 48 chunks of view, 960 blocks each way. Filling it takes a while, and about 1 GB of memory.");
        }

        static void Graphics(ref Rect line)
        {
            Presets(ref line);

            Head(ref line, "WORLD");
            GameSettings.ViewChunks = Views[MenuKit.Option(Next(ref line), "View distance", ViewNames, Near(Views, GameSettings.ViewChunks), GameSettings.ViewChunks * WorldSettings.ChunkSize + " blocks each way. Costs the most of all.")];
            GameSettings.Fog = (FogLevel)MenuKit.Option(Next(ref line), "Haze", new[] { "Far away", "Normal", "Close" }, (int)GameSettings.Fog, "Where the distance fades out in clear weather");
            GameSettings.AntiAliasing = Edges[MenuKit.Option(Next(ref line), "Smooth edges", EdgeNames, Near(Edges, GameSettings.AntiAliasing), "Anti-aliasing (MSAA)")];
            GameSettings.GrassDistance = Step(MenuKit.Slider(Next(ref line), "Grass distance", GameSettings.GrassDistance, 0f, 100f, GameSettings.GrassDistance < 10f ? "None" : Mathf.RoundToInt(GameSettings.GrassDistance) + " blocks"), 4f);
            GameSettings.GrassDensity = Step(MenuKit.Slider(Next(ref line), "Grass thickness", GameSettings.GrassDensity, 0.25f, 1f, Pct(GameSettings.GrassDensity)), 0.05f);
            GameSettings.Sway = MenuKit.Switch(Next(ref line), "Plants move in the wind", GameSettings.Sway);
            GameSettings.Particles = Step(MenuKit.Slider(Next(ref line), "Particles", GameSettings.Particles, 0f, 1f, Pct(GameSettings.Particles), "Rain, sparks, dust and flying chips"), 0.05f);

            Head(ref line, "LIGHT");
            bool fancy = GameSettings.FancyLook = MenuKit.Switch(Next(ref line), "Fancy light", GameSettings.FancyLook, "Sunlight and shade, evening colours, the starry sky. Off = flat light.");
            bool old = GUI.enabled;
            var tint = GUI.color;
            if (!fancy) { GUI.enabled = false; GUI.color = new Color(1f, 1f, 1f, 0.4f); }
            GameSettings.Shadows = (ShadowLevel)MenuKit.Option(Next(ref line), "Shadows", new[] { "Off", "Low", "Medium", "High" }, (int)GameSettings.Shadows);
            GameSettings.ShadowDistance = Step(MenuKit.Slider(Next(ref line), "Shadow distance", GameSettings.ShadowDistance, 40f, 240f, Mathf.RoundToInt(GameSettings.ShadowDistance) + " blocks"), 10f);
            GameSettings.SoftShadows = MenuKit.Switch(Next(ref line), "Soft shadow edges", GameSettings.SoftShadows);
            GameSettings.Clouds = (CloudLevel)MenuKit.Option(Next(ref line), "Clouds", new[] { "Off", "Simple", "Full" }, (int)GameSettings.Clouds);
            GameSettings.WaterMirror = MenuKit.Switch(Next(ref line), "Water mirrors the sky", GameSettings.WaterMirror);
            GameSettings.Bloom = Step(MenuKit.Slider(Next(ref line), "Glow", GameSettings.Bloom, 0f, 2f, Pct(GameSettings.Bloom), "Light spilling out round bright things (bloom)"), 0.05f);
            GUI.enabled = old; GUI.color = tint;
        }

        static readonly int[] Distant = { 0, 8, 12, 16, 24, 32 }, Crew = { 0, 1, 2, 3, 4, 6, 8, 12, 16 };
        static readonly string[] DistantNames = Array.ConvertAll(Distant, v => v == 0 ? "Never" : "From " + v + " chunks"), CrewNames = Array.ConvertAll(Crew, v => v == 0 ? "Automatic" : v == 1 ? "1 thread" : v + " threads");
        static string stats = ""; static float statsAt; static int statsFrame;

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct ProcessMemory { public uint size, faults; public UIntPtr peakWorkingSet, workingSet, peakPaged, paged, peakNonPaged, nonPaged, pageFile, peakPageFile; }
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool K32GetProcessMemoryInfo(IntPtr process, ref ProcessMemory memory, uint size);

        /// <summary>Bytes of RAM the whole game is using now, as Windows counts it. GC.GetTotalMemory is only what the game's own scripts hold, a small part of it.</summary>
        public static long MemoryInUse()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            var m = new ProcessMemory { size = (uint)System.Runtime.InteropServices.Marshal.SizeOf<ProcessMemory>() };
            if (K32GetProcessMemoryInfo(GetCurrentProcess(), ref m, m.size)) return (long)m.workingSet;
#endif
            return GC.GetTotalMemory(false);
        }

        /// <summary>What the game is doing right now, renewed twice a second.</summary>
        static string Stats()
        {
            float now = Time.realtimeSinceStartup;
            if (now - statsAt < 0.5f) return stats;
            float fps = (Time.frameCount - statsFrame) / Mathf.Max(0.001f, now - statsAt);
            bool first = now - statsAt > 2f;   // the page was closed for a while
            statsAt = now; statsFrame = Time.frameCount;
            var world = VoxelWorld.Instance;
            stats = (first ? "" : Mathf.RoundToInt(fps) + " frames a second.  ") + "Memory: " + MemoryInUse() / 1048576 + " MB.";
            if (world != null) stats += "  Pieces of land drawn: " + world.LoadedMeshCount + " near, " + world.FarCount.meshes + " far.  Being made: " + world.WaitingJobs + ".";
            return stats;
        }

        static void Optimization(ref Rect line)
        {
            static int Chunks(Rect r, string name, int v, int min, int max, string hint) => Mathf.RoundToInt(MenuKit.Slider(r, name, v, min, max, v + (v == 1 ? " chunk" : " chunks"), hint));
            Presets(ref line);
            Head(ref line, "RIGHT NOW");
            Note(ref line, Stats());

            Head(ref line, "DISTANCES");
            GameSettings.ViewChunks = Views[MenuKit.Option(Next(ref line), "View distance", ViewNames, Near(Views, GameSettings.ViewChunks), GameSettings.ViewChunks * WorldSettings.ChunkSize + " blocks each way")];
            GameSettings.DistantLand = Distant[MenuKit.Option(Next(ref line), "Simpler land", DistantNames, Near(Distant, GameSettings.DistantLand), "Far land in coarser steps. Never = every block, much slower")];
            GameSettings.CaveChunks = Chunks(Next(ref line), "Caves", GameSettings.CaveChunks, 2, 24, "How far away caves under the ground are drawn");
            GameSettings.DetailChunks = Chunks(Next(ref line), "Small details", GameSettings.DetailChunks, 1, 24, "Lumps on ore, bark, pebbles, the shape of machines");
            GameSettings.GrassDistance = Step(MenuKit.Slider(Next(ref line), "Grass", GameSettings.GrassDistance, 0f, 100f, GameSettings.GrassDistance < 10f ? "None" : Mathf.RoundToInt(GameSettings.GrassDistance) + " blocks"), 4f);
            GameSettings.MachineRange = Step(MenuKit.Slider(Next(ref line), "Moving machines", GameSettings.MachineRange, 6f, 60f, Mathf.RoundToInt(GameSettings.MachineRange) + " blocks", "Fans, flames, items in pipes. Machines work at any distance"), 2f);

            Head(ref line, "WORK");
            GameSettings.SimulationChunks = Chunks(Next(ref line), "Living world", GameSettings.SimulationChunks, 4, 16, "How far round you the world is kept ready");
            GameSettings.BuildTime = Step(MenuKit.Slider(Next(ref line), "Building land", GameSettings.BuildTime, 1f, 12f, GameSettings.BuildTime.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " ms", "Per frame. More = land sooner, less = smoother"), 0.5f);
            GameSettings.Workers = Crew[MenuKit.Option(Next(ref line), "Background workers", CrewNames, Near(Crew, GameSettings.Workers), "Make the land. Now " + ChunkWorkers.Wanted + "; counts from the next world you open")];

            Head(ref line, "PICTURE");
            GameSettings.SlantTextures = MenuKit.Switch(Next(ref line), "Sharp ground", GameSettings.SlantTextures, "Textures seen at a slant (anisotropic filtering)");
            GameSettings.Particles = Step(MenuKit.Slider(Next(ref line), "Particles", GameSettings.Particles, 0f, 1f, Pct(GameSettings.Particles), "Rain, sparks, dust and flying chips"), 0.05f);
            GameSettings.RenderScale = Step(MenuKit.Slider(Next(ref line), "Render scale", GameSettings.RenderScale, 0.5f, 1f, Pct(GameSettings.RenderScale), "Below 100%: faster, less sharp. Not part of the presets"), 0.05f);
            Note(ref line, "Slow picture? Lower Shadows and Smooth edges on the page Graphics first, then the view distance. Stutter while exploring? Lower Building land.");
        }

        static List<Vector2Int> sizes;
        static string[] sizeNames;

        static void Picture(ref Rect line)
        {
            Head(ref line, "WINDOW");
            int mode = Application.isEditor ? GameSettings.ScreenMode : UnityEngine.Screen.fullScreenMode == FullScreenMode.Windowed ? 0 : UnityEngine.Screen.fullScreenMode == FullScreenMode.ExclusiveFullScreen ? 2 : 1;
            int to = MenuKit.Option(Next(ref line), "Window", new[] { "In a window", "Full screen", "Full screen, exclusive" }, mode, Keys.Name(Keys.Of(KeyCode.F11)) + " turns full screen on and off");
            if (to != mode) GameSettings.ScreenMode = to;
            if (sizes == null)
            {
                sizes = new List<Vector2Int> { Vector2Int.zero };
                foreach (var m in UnityEngine.Screen.resolutions) { var z = new Vector2Int(m.width, m.height); if (m.width >= 960 && !sizes.Contains(z)) sizes.Add(z); }
                sizes.Sort((a, b) => a == Vector2Int.zero ? -1 : b == Vector2Int.zero ? 1 : a.x != b.x ? b.x - a.x : b.y - a.y);
                sizeNames = sizes.ConvertAll(z => z == Vector2Int.zero ? "Automatic" : z.x + " x " + z.y).ToArray();
            }
            int was = Mathf.Max(0, sizes.IndexOf(GameSettings.Resolution)), pick = MenuKit.Option(Next(ref line), "Resolution", sizeNames, was, "Now " + UnityEngine.Screen.width + " x " + UnityEngine.Screen.height);
            if (pick != was) GameSettings.Resolution = sizes[pick];
            GameSettings.RenderScale = Step(MenuKit.Slider(Next(ref line), "Render scale", GameSettings.RenderScale, 0.5f, 1f, Pct(GameSettings.RenderScale), "Below 100% the world is drawn smaller: faster, less sharp"), 0.05f);

            Head(ref line, "SPEED");
            GameSettings.VSync = MenuKit.Switch(Next(ref line), "VSync", GameSettings.VSync, "Keeps step with the screen, no torn pictures");
            bool old = GUI.enabled; var tint = GUI.color;
            if (GameSettings.VSync) { GUI.enabled = false; GUI.color = new Color(1f, 1f, 1f, 0.4f); }
            GameSettings.FpsLimit = Limits[MenuKit.Option(Next(ref line), "Frame limit", LimitNames, Near(Limits, GameSettings.FpsLimit), "Without VSync")];
            GUI.enabled = old; GUI.color = tint;

            Head(ref line, "PICTURE");
            GameSettings.Fov = Mathf.Round(MenuKit.Slider(Next(ref line), "Field of view", GameSettings.Fov, 50f, 110f, Mathf.RoundToInt(GameSettings.Fov) + "°"));
            GameSettings.Brightness = Step(MenuKit.Slider(Next(ref line), "Brightness", GameSettings.Brightness, 0.6f, 1.6f, Pct(GameSettings.Brightness)), 0.02f);
            GameSettings.Contrast = Step(MenuKit.Slider(Next(ref line), "Contrast", GameSettings.Contrast, 0.7f, 1.4f, Pct(GameSettings.Contrast)), 0.02f);
            GameSettings.Saturation = Step(MenuKit.Slider(Next(ref line), "Colour", GameSettings.Saturation, 0f, 1.6f, Pct(GameSettings.Saturation)), 0.02f);
        }

        static void Sound(ref Rect line)
        {
            float Volume(Rect r, string name, float v, string hint = null) => Step(MenuKit.Slider(r, name, v, 0f, 1f, Pct(v), hint), 0.01f);
            Head(ref line, "VOLUME");
            GameSettings.MasterVolume = Volume(Next(ref line), "Everything", GameSettings.MasterVolume);
            GameSettings.SfxVolume = Volume(Next(ref line), "All sound effects", GameSettings.SfxVolume);
            GameSettings.MusicVolume = Volume(Next(ref line), "Music", GameSettings.MusicVolume, "Changes with how deep you are");
            Head(ref line, "EFFECTS");
            void Group(ref Rect l, SoundGroup g, string name, string hint) => GameSettings.SetGroupVolume(g, Volume(Next(ref l), name, GameSettings.GroupVolume(g), hint));
            Group(ref line, SoundGroup.Player, "You", "Steps, tools, blocks, getting hurt");
            Group(ref line, SoundGroup.Creatures, "Creatures", "Goblins, spiders and animals");
            Group(ref line, SoundGroup.Machines, "Machines", "Furnaces, generators, pumps, drills");
            Group(ref line, SoundGroup.Weather, "Wind and weather", "Rain, thunder, wind, dripping caves");
            Group(ref line, SoundGroup.Interface, "Menus", "Clicks, pickups, crafting");
            Head(ref line, "OTHER");
            GameSettings.MuteAway = MenuKit.Switch(Next(ref line), "Quiet in the background", GameSettings.MuteAway, "No sound while another window is in front");
        }

        static void Controls(ref Rect line)
        {
            float s = UiKit.S;
            Head(ref line, "MOUSE");
            GameSettings.Sensitivity = Step(MenuKit.Slider(Next(ref line), "Sensitivity", GameSettings.Sensitivity, 0.5f, 6f, GameSettings.Sensitivity.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)), 0.1f);
            GameSettings.InvertY = MenuKit.Switch(Next(ref line), "Upside down", GameSettings.InvertY, "Mouse up looks down");
            Head(ref line, "KEYS");
            Note(ref line, "Click a key, then press the new one. If another action has it, the two swap.");
            foreach (var (made, name) in Keys.All)
            {
                var r = Next(ref line, 40f);
                bool wait = waiting == made, own = Keys.Of(made) != made;
                MenuKit.Text(r, name, 16f, Glass.Text);
                if (MenuKit.Button(new Rect(r.xMax - 190f * s, r.y + 2f * s, 190f * s, r.height - 4f * s), wait ? "Press a key..." : Keys.Name(Keys.Of(made)), false, true, wait || own, 15f)) waiting = wait ? (KeyCode?)null : made;
            }
            if (MenuKit.Button(new Rect(line.xMax - 190f * s, line.y + 8f * s, 190f * s, 36f * s), "Standard keys", false, true, false, 15f)) { Keys.ResetAll(); waiting = null; }
            line.y += 54f * s;
            Head(ref line, "ALWAYS THE SAME");
            foreach (var (key, what) in new[] { ("Left mouse", "Dig, hit"), ("Right mouse", "Place, use, eat, block with a sword"), ("Block + walk + jump", "Dodge"), ("1 - 9 and the wheel", "Choose what you hold"), ("Esc", "Menu, back"), ("F2, F5 - F10", "Dev mode tools") })
            {
                var r = Next(ref line, 30f);
                MenuKit.Text(r, what, 15f, Glass.Soft);
                MenuKit.Text(r, key, 15f, Glass.Text, TextAnchor.MiddleRight);
            }
        }

        static void Interface(ref Rect line)
        {
            Head(ref line, "WHILE YOU PLAY");
            GameSettings.HudScale = Step(MenuKit.Slider(Next(ref line), "Size of hearts, hotbar and minimap", GameSettings.HudScale, 0.7f, 1.4f, Pct(GameSettings.HudScale)), 0.05f);
            GameSettings.Crosshair = MenuKit.Switch(Next(ref line), "Crosshair", GameSettings.Crosshair);
            var map = MapSystem.Instance;
            if (map != null)
            {
                bool mini = MenuKit.Switch(Next(ref line), "Minimap", map.ShowMinimap);
                if (mini != map.ShowMinimap) { map.ShowMinimap = mini; PlayerPrefs.SetInt("Autonomia.Minimap", mini ? 1 : 0); }
            }
            GameSettings.ShowDebug = MenuKit.Switch(Next(ref line), "Position and frames per second", GameSettings.ShowDebug, "At the top left");
            GameSettings.HandSway = Step(MenuKit.Slider(Next(ref line), "Hand movement", GameSettings.HandSway, 0f, 1f, GameSettings.HandSway < 0.03f ? "Off" : Pct(GameSettings.HandSway), "How much your hands swing while you walk and turn. Off: they also keep still when you do"), 0.05f);
            GameSettings.CameraMotion = Step(MenuKit.Slider(Next(ref line), "Camera movement", GameSettings.CameraMotion, 0f, 1f, GameSettings.CameraMotion < 0.03f ? "Off" : Pct(GameSettings.CameraMotion), "How much the view leans when you strike, run and land"), 0.05f);
        }

        // The next key or mouse button after a click on an action.
        static void TakeKey()
        {
            if (waiting == null) return;
            var e = Event.current;
            KeyCode k = KeyCode.None;
            if (e.type == EventType.KeyDown) k = e.keyCode;
            else if (e.type == EventType.MouseDown && e.button >= 2) k = KeyCode.Mouse0 + e.button;
            else if (e.type == EventType.Repaint)   // Shift alone sends no key event
                foreach (var held in new[] { KeyCode.LeftShift, KeyCode.RightShift, KeyCode.LeftControl, KeyCode.RightControl, KeyCode.LeftAlt, KeyCode.RightAlt }) if (Input.GetKeyDown(held)) k = held;
            if (k == KeyCode.None) return;
            if (k == KeyCode.Escape) waiting = null;
            else if (Keys.Allowed(k)) { Keys.Set(waiting.Value, k); waiting = null; UiKit.PlayClick(); }
            if (e.type != EventType.Repaint) e.Use();
        }
    }
}
