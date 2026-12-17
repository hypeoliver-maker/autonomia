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
        float nextReturnCheck;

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
            if (gm.InGame && !gm.InventoryOpen && !gm.Paused && Time.time >= nextReturnCheck &&
                gm.CurrentWorld.Data.pendingReturns?.Count > 0)
            {
                nextReturnCheck = Time.time + 0.5f;
                RestorePendingItems();
            }
        }

        public void ReturnItems()
        {
            var pending = gm.CurrentWorld.Data.pendingReturns ??= new System.Collections.Generic.List<ItemStack>();
            if (!held.IsEmpty) { pending.Add(held); held = default; }
            ContainerUI.CollectGrids(pending);
            RestorePendingItems();
            if (pending.Count > 0) gm.ShowToast("Inventory full. Items will return when space opens.");
        }

        void RestorePendingItems()
        {
            var pending = gm.CurrentWorld.Data.pendingReturns;
            int remaining = 0;
            for (int i = 0; i < pending.Count; i++)
            {
                var stack = pending[i];
                stack.count = gm.Inventory.Add(stack);
                if (stack.count > 0) pending[remaining++] = stack;
            }
            pending.RemoveRange(remaining, pending.Count - remaining);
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
            if (gm.Screen != UiScreen.Map) MapSystem.Instance?.DrawMini(s);

            if (!gm.Paused && !gm.Dead && !gm.InventoryOpen)
            {
                float cx = Screen.width / 2f, cy = Screen.height / 2f, len = 8f * s, th = 2f * s;
                GUI.color = new Color(1, 1, 1, 0.8f);
                GUI.DrawTexture(new Rect(cx - len, cy - th / 2f, len * 2f, th), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(cx - th / 2f, cy - len, th, len * 2f), Texture2D.whiteTexture);
                GUI.color = Color.white;
                var bi = gm.Player.GetComponent<BlockInteraction>();
                if (bi != null && bi.BreakProgress > 0f)
                {
                    var br = new Rect(cx - 30f * s, cy + 16f * s, 60f * s, 6f * s);
                    GUI.color = new Color(0f, 0f, 0f, 0.6f);
                    GUI.DrawTexture(br, Texture2D.whiteTexture);
                    GUI.color = new Color(1f, 1f, 1f, 0.9f);
                    GUI.DrawTexture(new Rect(br.x, br.y, br.width * bi.BreakProgress, br.height), Texture2D.whiteTexture);
                    GUI.color = Color.white;
                }
            }

            if (GameSettings.ShowDebug) DrawInfo(s);

            if (Time.unscaledTime < gm.ToastUntil)
                GUI.Label(new Rect(0, Screen.height * 0.12f, Screen.width, 40f * s), gm.Toast, new GUIStyle(big) { fontSize = Mathf.RoundToInt(22 * s) });

            if (gm.Dead) DrawDeath(s);
            else if (gm.Paused) DrawPause(s);
            else if (gm.InventoryOpen && gm.Screen == UiScreen.Map) MapSystem.Instance?.DrawFull(s);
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

        void DrawSlot(Rect r, ItemStack st, bool selected, float s) => ContainerUI.DrawSlot(r, st, selected, s);

        void DrawHotbar(float s)
        {
            float slot = 50f * s, w = Inventory.HotbarSize * slot;
            float x0 = (Screen.width - w) / 2f, y = Screen.height - slot - 14f * s;
            for (int i = 0; i < Inventory.HotbarSize; i++)
                DrawSlot(new Rect(x0 + i * slot, y, slot - 2f * s, slot - 2f * s), gm.Inventory.Slots[i], i == gm.Inventory.Selected, s);
            var sel = gm.Inventory.Slots[gm.Inventory.Selected];
            if (!sel.IsEmpty)
                GUI.Label(new Rect(0, y - 70f * s, Screen.width, 20f * s), ItemInfo.Name(sel.id) + (gm.Inventory.Selected == Inventory.BookSlot ? "  (right click to open)" : ""), new GUIStyle(label) { alignment = TextAnchor.MiddleCenter });
        }

        // ---------- inventory ----------

        void DrawInventory(float s) => ContainerUI.Draw(gm, ref held, s);

        // ---------- info / pause / death ----------

        void DrawInfo(float s)
        {
            Vector3 p = gm.Player.transform.position;
            string mode = gm.Player.DevMode ? "<color=#ffd24a>DEV MODE: creative / fly (Space up, Ctrl down, Shift fast)</color>" : "Survival";
            string text =
                $"{gm.CurrentWorld.Name}\n{mode}\nSeed {gm.World.Seed}   World {WorldSettings.SizeBlocks}x{WorldSettings.SizeBlocks}\n" +
                $"XYZ {p.x:0.0} / {p.y:0.0} / {p.z:0.0}   {fps:0} fps   chunks {gm.World.LoadedMeshCount}\n" +
                "1-9 hotbar   E inventory   M map   F1 dev mode   F2 dev kit (in dev mode)   LMB hold to break   RMB use / place   Esc menu";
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

            float w = 440f * s, h = (gm.Player.DevMode ? 532f : 470f) * s;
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
            y += bh + gap;
            if (dev && UiKit.Button(new Rect(x, y, bw, bh), "Dev kit: 64 cheeseburgers + quantum drill")) gm.GiveDevKit();
            if (dev) y += bh + gap;
            y += 10f * s;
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
