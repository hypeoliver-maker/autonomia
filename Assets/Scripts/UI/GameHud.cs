using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// In-game HUD (hearts, hunger, hotbar, inventory, crosshair, debug text), pause menu with options, death screen,
    /// and the title screen while no world is open. Uses IMGUI so no UI assets are needed.
    /// </summary>
    public sealed class GameHud : MonoBehaviour
    {
        GameManager gm;
        Texture2D heartFull, heartHalf, heartEmpty, foodFull, foodHalf, foodEmpty;
        GUIStyle label, big, small;
        float fps;

        // pause menu
        bool showOptions;
        readonly TitleScreen title = new TitleScreen();
        // inventory
        ItemStack held;

        // 9 x 8 heart shape, top row first.
        static readonly string[] HeartRows =
        {
            ".##...##.",
            "####.####",
            "#########",
            "#########",
            ".#######.",
            "..#####..",
            "...###...",
            "....#....",
        };

        // 9 x 8 drumstick shape.
        static readonly string[] FoodRows =
        {
            "...####..",
            "..######.",
            "..######.",
            "..######.",
            "...####..",
            "..##.....",
            ".##......",
            "##.......",
        };

        void Awake()
        {
            gm = GetComponent<GameManager>();
            var red = new Color(0.85f, 0.1f, 0.12f);
            var brown = new Color(0.78f, 0.5f, 0.2f);
            var dark = new Color(0.2f, 0.2f, 0.22f);
            heartFull = MakeIcon(HeartRows, 9, red, red);
            heartHalf = MakeIcon(HeartRows, 4, red, dark);
            heartEmpty = MakeIcon(HeartRows, 0, red, dark);
            foodFull = MakeIcon(FoodRows, 9, brown, brown);
            foodHalf = MakeIcon(FoodRows, 4, brown, dark);
            foodEmpty = MakeIcon(FoodRows, 0, brown, dark);
        }

        static Texture2D MakeIcon(string[] rows, int filledColumns, Color fill, Color empty)
        {
            var tex = new Texture2D(9, 8, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            for (int row = 0; row < 8; row++)
            {
                for (int x = 0; x < 9; x++)
                {
                    bool on = rows[row][x] == '#';
                    Color c = !on ? Color.clear : (x < filledColumns ? fill : empty);
                    tex.SetPixel(x, 7 - row, c);
                }
            }
            tex.Apply(false, true);
            return tex;
        }

        void Update()
        {
            float instant = 1f / Mathf.Max(Time.unscaledDeltaTime, 0.0001f);
            fps = Mathf.Lerp(fps, instant, 0.05f);
            if (!gm.Paused) showOptions = false;
            if (!gm.InventoryOpen && !held.IsEmpty) { gm.Inventory.Add((BlockType)held.block, held.count); held = default; }
        }

        /// <summary>Esc closes the options screen first. Returns true if it did.</summary>
        public bool CloseOptionsOnEscape()
        {
            if (!showOptions) return false;
            showOptions = false;
            GameSettings.Save();
            return true;
        }

        void EnsureStyles(float s)
        {
            if (label == null)
            {
                label = new GUIStyle(GUI.skin.label) { richText = true };
                label.normal.textColor = Color.white;
                big = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, richText = true };
                big.normal.textColor = Color.white;
                small = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.LowerRight, fontStyle = FontStyle.Bold };
                small.normal.textColor = Color.white;
            }
            label.fontSize = Mathf.RoundToInt(14 * s);
            big.fontSize = Mathf.RoundToInt(36 * s);
            small.fontSize = Mathf.RoundToInt(13 * s);
        }

        void OnGUI()
        {
            if (gm == null || gm.Player == null) return;
            UiKit.Begin();
            float s = UiKit.S;
            EnsureStyles(s);

            if (!gm.InGame) { title.Draw(gm); return; }

            DrawBars(s);
            DrawHotbar(s);

            if (!gm.Paused && !gm.Dead && !gm.InventoryOpen)
            {
                float cx = Screen.width / 2f, cy = Screen.height / 2f, len = 8f * s, th = 2f * s;
                GUI.color = new Color(1, 1, 1, 0.8f);
                GUI.DrawTexture(new Rect(cx - len, cy - th / 2f, len * 2f, th), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(cx - th / 2f, cy - len, th, len * 2f), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }

            if (GameSettings.ShowDebug) DrawInfo(s);

            if (Time.unscaledTime < gm.ToastUntil)
                GUI.Label(new Rect(0, Screen.height * 0.12f, Screen.width, 40f * s), gm.Toast, new GUIStyle(big) { fontSize = Mathf.RoundToInt(22 * s) });

            if (gm.Dead) DrawDeath(s);
            else if (gm.Paused) DrawPause(s);
            else if (gm.InventoryOpen) DrawInventory(s);
        }

        // ---------- bars + hotbar ----------

        void DrawBars(float s)
        {
            float size = 20f * s, gap = 2f * s;
            float slot = 50f * s, hotW = Inventory.HotbarSize * slot;
            float x0 = (Screen.width - hotW) / 2f;
            float y = Screen.height - slot - 14f * s - size - 6f * s;

            int hp = gm.Player.Health.Current;
            for (int i = 0; i < 10; i++)
            {
                int left = hp - i * 2;
                Texture2D tex = left >= 2 ? heartFull : left == 1 ? heartHalf : heartEmpty;
                GUI.DrawTexture(new Rect(x0 + i * (size + gap), y, size, size * 8f / 9f), tex);
            }
            int food = gm.Player.Hunger.Current;
            float xr = x0 + hotW - (10 * size + 9 * gap);
            for (int i = 0; i < 10; i++)
            {
                int left = food - (9 - i) * 2; // fills from the right, like Minecraft
                Texture2D tex = left >= 2 ? foodFull : left == 1 ? foodHalf : foodEmpty;
                GUI.DrawTexture(new Rect(xr + i * (size + gap), y, size, size * 8f / 9f), tex);
            }
        }

        static Color BlockColor(byte b)
        {
            switch ((BlockType)b)
            {
                case BlockType.Grass: return new Color(0.35f, 0.65f, 0.2f);
                case BlockType.Dirt: return new Color(0.5f, 0.33f, 0.18f);
                case BlockType.Stone: return new Color(0.5f, 0.5f, 0.52f);
                case BlockType.Water: return new Color(0.2f, 0.42f, 0.78f);
                case BlockType.Sand: return new Color(0.86f, 0.8f, 0.56f);
                case BlockType.Clay: return new Color(0.6f, 0.63f, 0.7f);
                case BlockType.Snow: return new Color(0.94f, 0.96f, 1f);
                default: return Color.magenta;
            }
        }

        static string BlockName(byte b) => ((BlockType)b).ToString();

        void DrawSlot(Rect r, ItemStack st, bool selected, float s)
        {
            GUI.color = selected ? new Color(1f, 1f, 1f, 0.95f) : new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = selected ? new Color(0.25f, 0.25f, 0.25f, 1f) : new Color(0.12f, 0.12f, 0.12f, 0.9f);
            float b = 3f * s;
            GUI.DrawTexture(new Rect(r.x + b, r.y + b, r.width - 2 * b, r.height - 2 * b), Texture2D.whiteTexture);
            if (!st.IsEmpty)
            {
                GUI.color = BlockColor(st.block);
                float p = 9f * s;
                GUI.DrawTexture(new Rect(r.x + p, r.y + p, r.width - 2 * p, r.height - 2 * p), Texture2D.whiteTexture);
                GUI.color = Color.white;
                GUI.Label(new Rect(r.x, r.y, r.width - 4f * s, r.height - 2f * s), st.count.ToString(), small);
            }
            GUI.color = Color.white;
        }

        void DrawHotbar(float s)
        {
            float slot = 50f * s, w = Inventory.HotbarSize * slot;
            float x0 = (Screen.width - w) / 2f, y = Screen.height - slot - 14f * s;
            for (int i = 0; i < Inventory.HotbarSize; i++)
                DrawSlot(new Rect(x0 + i * slot, y, slot - 2f * s, slot - 2f * s), gm.Inventory.Slots[i], i == gm.Inventory.Selected, s);
            var sel = gm.Inventory.Slots[gm.Inventory.Selected];
            if (!sel.IsEmpty)
                GUI.Label(new Rect(0, y - 70f * s, Screen.width, 20f * s), BlockName(sel.block), new GUIStyle(label) { alignment = TextAnchor.MiddleCenter });
        }

        // ---------- inventory ----------

        void DrawInventory(float s)
        {
            float slot = 52f * s, pad = 16f * s;
            float w = 9 * slot + 2 * pad, h = 4 * slot + 2 * pad + 44f * s + 10f * s;
            var r = new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f, w, h);
            UiKit.Panel(r);
            GUI.Label(new Rect(r.x + pad, r.y + 6f * s, w, 28f * s), "<b>Inventory</b>", label);

            var inv = gm.Inventory;
            float gx = r.x + pad, gy = r.y + 40f * s;
            Event e = Event.current;
            for (int i = 0; i < Inventory.Size; i++)
            {
                // main inventory rows first (slots 9-35), hotbar row last (slots 0-8), as in Minecraft
                int row, col;
                if (i < 9) { row = 3; col = i; } else { row = (i - 9) / 9; col = (i - 9) % 9; }
                float yy = gy + row * slot + (row == 3 ? 10f * s : 0f);
                var sr = new Rect(gx + col * slot, yy, slot - 2f * s, slot - 2f * s);
                DrawSlot(sr, inv.Slots[i], i == inv.Selected && i < 9, s);
                if (e.type == EventType.MouseDown && sr.Contains(e.mousePosition))
                {
                    if (e.button == 0) { inv.Swap(ref held, i); }
                    else if (e.button == 1 && !inv.Slots[i].IsEmpty && held.IsEmpty)
                    {
                        // right click picks up half the stack
                        var st = inv.Slots[i]; int half = (st.count + 1) / 2;
                        held = new ItemStack { block = st.block, count = half };
                        st.count -= half; inv.Slots[i] = st.count <= 0 ? default : st;
                    }
                    e.Use();
                }
            }

            if (!held.IsEmpty)
            {
                var mp = Event.current.mousePosition;
                DrawSlot(new Rect(mp.x - slot / 2f, mp.y - slot / 2f, slot - 2f * s, slot - 2f * s), held, false, s);
            }
        }

        // ---------- info / pause / death ----------

        void DrawInfo(float s)
        {
            Vector3 p = gm.Player.transform.position;
            string mode = gm.Player.DevMode ? "<color=#ffd24a>DEV MODE: creative / fly (Space up, Ctrl down, Shift fast)</color>" : "Survival";
            string text =
                $"{gm.CurrentWorld.Name}\n{mode}\nSeed {gm.World.Seed}   World {WorldSettings.SizeBlocks}x{WorldSettings.SizeBlocks}\n" +
                $"XYZ {p.x:0.0} / {p.y:0.0} / {p.z:0.0}   {fps:0} fps   chunks {gm.World.LoadedMeshCount}\n" +
                "1-9 hotbar   E inventory   F1 dev mode   F5 view   LMB break   RMB place   Esc menu";
            GUI.Label(new Rect(10f * s, 8f * s, 900f * s, 140f * s), text, label);
        }

        void DrawPause(float s)
        {
            UiKit.Dimmer();
            if (showOptions)
            {
                if (OptionsMenu.Draw()) showOptions = false;
                return;
            }

            float w = 440f * s, h = 470f * s;
            var r = new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f, w, h);
            UiKit.Panel(r);
            float x = r.x + 30f * s, y = r.y + 18f * s, bw = w - 60f * s, bh = 50f * s, gap = 12f * s;
            GUI.Label(new Rect(x, y, bw, 48f * s), "Game menu", UiKit.Heading);
            y += 62f * s;

            if (UiKit.Button(new Rect(x, y, bw, bh), "Back to game")) gm.SetPaused(false);
            y += bh + gap;
            if (UiKit.Button(new Rect(x, y, bw, bh), "Options")) { OptionsMenu.Reset(); showOptions = true; }
            y += bh + gap;
            if (UiKit.Button(new Rect(x, y, bw, bh), "Save game")) gm.SaveNow();
            y += bh + gap;
            bool dev = gm.Player.DevMode;
            if (UiKit.Button(new Rect(x, y, bw, bh), dev ? "Dev mode: ON" : "Dev mode: OFF")) gm.SetDevMode(!dev);
            y += bh + gap + 10f * s;
            if (UiKit.Button(new Rect(x, y, bw, bh), "Save and quit to title")) gm.ExitToTitle();
        }

        void DrawDeath(float s)
        {
            GUI.color = new Color(0.4f, 0f, 0f, 0.55f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(0, Screen.height * 0.3f, Screen.width, 70f * s), "You died", big);
            float bw = 300f * s, bh = 50f * s, bx = (Screen.width - bw) / 2f, by = Screen.height * 0.3f + 90f * s;
            if (UiKit.Button(new Rect(bx, by, bw, bh), "Respawn")) gm.Respawn();
            if (UiKit.Button(new Rect(bx, by + bh + 12f * s, bw, bh), "Save and quit to title")) gm.ExitToTitle();
        }

    }
}
