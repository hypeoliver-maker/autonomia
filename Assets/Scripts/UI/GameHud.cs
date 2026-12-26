using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// In-game HUD (hearts, stamina, what you ate, hotbar, inventory, crosshair, debug text), pause menu with options, death screen,
    /// and the title screen while no world is open. Uses IMGUI so no UI assets are needed.
    /// </summary>
    public sealed class GameHud : MonoBehaviour
    {
        GameManager gm;
        Texture2D heartFull, heartHalf, heartEmpty, heartRim;
        GUIStyle label, big, small, centred;
        float fps;

        // pause menu
        bool showOptions;
        readonly TitleScreen title = new TitleScreen();
        readonly CharacterScreen character = new CharacterScreen();
        bool newLook, wasChoosing, wasInGame;
        // inventory: the cursor stack belongs to the local player (gm.Local.Held, Net/PlayerState.cs)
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

        void Awake()
        {
            gm = GetComponent<GameManager>();
            var red = Glass.Pink;
            var dark = new Color(0.03f, 0.12f, 0.20f, 0.72f);
            heartFull = MakeIcon(HeartRows, 9, red, red);
            heartHalf = MakeIcon(HeartRows, 4, red, dark);
            heartEmpty = MakeIcon(HeartRows, 0, red, dark);
            heartRim = MakeRim(HeartRows, new Color(0.86f, 0.91f, 0.98f, 1f));
        }

        // The outline one pixel outside a shape: what worn armor puts round the hearts.
        static Texture2D MakeRim(string[] rows, Color colour)
        {
            int w = rows[0].Length, h = rows.Length;
            bool On(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && rows[y][x] == '#';
            var tex = new Texture2D(w + 2, h + 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            for (int y = -1; y <= h; y++)
                for (int x = -1; x <= w; x++)
                {
                    bool edge = !On(x, y) && (On(x - 1, y) || On(x + 1, y) || On(x, y - 1) || On(x, y + 1));
                    tex.SetPixel(x + 1, h - y, edge ? colour : Color.clear);
                }
            tex.Apply();
            return tex;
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
            if (!gm.Paused) showOptions = newLook = false;
            if (gm.InGame != wasInGame) { wasInGame = gm.InGame; if (!gm.InGame) title.Left(); }
            if (gm.InGame && !gm.InventoryOpen && !gm.Paused && Time.time >= nextReturnCheck &&
                gm.CurrentWorld.Data.pendingReturns?.Count > 0)
            {
                nextReturnCheck = Time.time + 0.5f;
                RestorePendingItems();
            }
        }

        public void ReturnItems()
        {
            // A joined friend: the host puts the cursor stack and grids back into the real inventory (Net/ContainerOps.cs).
            if (Net.IsClient) { ContainerOps.Run(new UiOp { Kind = UiOpKind.ReturnItems }); return; }
            var pending = gm.CurrentWorld.Data.pendingReturns ??= new System.Collections.Generic.List<ItemStack>();
            ref var held = ref gm.Local.Held;
            if (!held.IsEmpty) { pending.Add(held); held = default; }
            ContainerUI.CollectGrids(pending);
            RestorePendingItems();
            if (pending.Count > 0) gm.ShowToast("Inventory full");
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
            if (newLook) { newLook = false; return true; }
            if (!showOptions) return false;
            if (OptionsMenu.StopWaiting()) return true;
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
                centred = new GUIStyle(small) { alignment = TextAnchor.MiddleCenter };
            }
            label.fontSize = Mathf.RoundToInt(14 * s);
            big.fontSize = Mathf.RoundToInt(36 * s);
            small.fontSize = Mathf.RoundToInt(13 * s);
            centred.fontSize = Mathf.RoundToInt(12 * s);
        }

        void OnGUI()
        {
            if (gm == null || gm.Player == null) return;
            UiKit.Begin();
            float s = UiKit.S;
            EnsureStyles(s);

            if (!gm.InGame) { title.Draw(gm); return; }

            if (gm.Choosing) { DrawChoosing(); return; }

            if (!gm.InventoryOpen)
            {
                float k = s * GameSettings.HudScale;
                DrawBars(k);
                DrawHotbar(k);
                MapSystem.Instance?.DrawMini(k);
            }

            if (!gm.Paused && !gm.Dead && !gm.InventoryOpen && GameSettings.Crosshair)
            {
                float cx = Screen.width / 2f, cy = Screen.height / 2f, len = 8f * s, th = 2f * s;
                var soft = new Color(0f, 0.05f, 0.1f, 0.45f);
                Glass.Box(new Rect(cx - len - 1f, cy - th / 2f - 1f, len * 2f + 2f, th + 2f), soft, th);
                Glass.Box(new Rect(cx - th / 2f - 1f, cy - len - 1f, th + 2f, len * 2f + 2f), soft, th);
                Glass.Box(new Rect(cx - len, cy - th / 2f, len * 2f, th), Color.white, th / 2f);
                Glass.Box(new Rect(cx - th / 2f, cy - len, th, len * 2f), Color.white, th / 2f);
                // No mining progress bar under the crosshair (Oliver, 20 Dec 2026): the cracks on the block show it.
            }

            if (GameSettings.ShowDebug && !gm.InventoryOpen) DrawInfo(s);
            if (!gm.Dead && !gm.Paused) MapSystem.Instance?.DrawHomeWait(s);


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

            // Ten hearts to a row; a strong class and food add more, stacked upwards.
            int hp = gm.Player.Health.Current, hearts = (gm.Player.Health.Cap + 1) / 2;
            // Worn armor shows on the health bar: a steel edge round as many of the first ten hearts as it takes off a hit.
            int steel = Mathf.CeilToInt(Armor.ReductionPercent(gm.Local.Equip) / 10f);
            for (int i = 0; i < hearts; i++)
            {
                int left = hp - i * 2;
                Texture2D tex = left >= 2 ? heartFull : left == 1 ? heartHalf : heartEmpty;
                var heart = new Rect(x0 + i % 10 * (size + gap), y - i / 10 * 20f * s, size, size * 8f / 9f);
                GUI.DrawTexture(heart, tex);
                float edge = size / 9f;
                if (i < steel) GUI.DrawTexture(new Rect(heart.x - edge, heart.y - edge, heart.width + 2f * edge, heart.height + 2f * edge), heartRim);
            }

            float wide = 10 * size + 9 * gap, xr = x0 + hotW - wide - 2f * s;
            DrawStamina(new Rect(xr, y + 1f * s, wide, size * 8f / 9f - 2f * s), s);
            DrawMeals(xr + wide, y - 5f * s, s);
        }

        int HeartRowCount => ((gm.Player.Health.Cap + 1) / 2 + 9) / 10;

        /// <summary>A yellow bar with the number in it. It blinks red when you were too tired for a blow or a dash.</summary>
        void DrawStamina(Rect r, float s)
        {
            var st = gm.Player.Stamina;
            bool tired = Time.time - st.TiredAt < 0.6f && Mathf.Repeat(Time.time - st.TiredAt, 0.2f) < 0.1f;
            float round = r.height * 0.5f;
            Glass.Box(r, tired ? Glass.A(Glass.Red, 0.9f) : Glass.A(Glass.Fill, 0.8f), round);
            float b = 2f * s, w = (r.width - 2f * b) * Mathf.Clamp01(st.Current / Mathf.Max(1f, st.Cap));
            Glass.Box(new Rect(r.x + b, r.y + b, w, r.height - 2f * b), Glass.Gold, round - b);
            Glass.Ring(r, Glass.A(Glass.Gold, 0.5f), Mathf.Max(1f, 1.2f * s), round);
            Shadowed(new Rect(r.x, r.y - 4f * s, r.width, r.height + 8f * s), Mathf.FloorToInt(st.Current) + " / " + Mathf.RoundToInt(st.Cap), centred);
        }

        /// <summary>The three foods in you with the minutes they last. One you can eat again blinks slowly.</summary>
        void DrawMeals(float right, float bottom, float s)
        {
            float size = 30f * s, gap = 4f * s;
            var meals = gm.Player.Food.Meals;
            for (int i = 0; i < meals.Length; i++)
            {
                var r = new Rect(right - (meals.Length - i) * (size + gap) + gap, bottom - size, size, size);
                Glass.Box(r, Glass.A(Glass.Fill, 0.55f), 7f * s);
                Glass.Ring(r, Glass.A(Glass.Cyan, meals[i].left > 0f ? 0.45f : 0.2f), Mathf.Max(1f, 1.1f * s), 7f * s);
                if (meals[i].left <= 0f) continue;
                float share = Meals.Share(meals[i]);
                GUI.color = new Color(1f, 1f, 1f, share < Meals.EatAgain && Mathf.Repeat(Time.time, 1.2f) < 0.6f ? 0.35f : 1f);
                if (ItemIcons.TryGet(meals[i].id, out var uv)) GUI.DrawTextureWithTexCoords(new Rect(r.x + 2f * s, r.y + 1f * s, size - 4f * s, size - 4f * s), ItemIcons.Atlas, uv);
                GUI.color = Color.white;
                Glass.Box(new Rect(r.x + 3f * s, r.yMax - 4f * s, (size - 6f * s) * share, 2.5f * s), Glass.Gold, 1.2f * s);
                Shadowed(new Rect(r.x - 10f * s, r.y, size + 9f * s, size), meals[i].left >= 60f ? Mathf.CeilToInt(meals[i].left / 60f) + "m" : Mathf.CeilToInt(meals[i].left) + "s", small);
            }
        }

        static void Shadowed(Rect r, string text, GUIStyle style)
        {
            var c = style.normal.textColor;
            style.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
            GUI.Label(new Rect(r.x + 1f, r.y + 1f, r.width, r.height), text, style);
            style.normal.textColor = c;
            GUI.Label(r, text, style);
        }

        void DrawSlot(Rect r, ItemStack st, bool selected, float s) => ContainerUI.DrawSlot(r, st, selected, s);

        void DrawHotbar(float s)
        {
            float slot = 50f * s, w = Inventory.HotbarSize * slot;
            float x0 = (Screen.width - w) / 2f, y = Screen.height - slot - 14f * s;
            var strip = new Rect(x0 - 7f * s, y - 7f * s, w + 12f * s, slot + 12f * s);
            Glass.Box(strip, Glass.A(Glass.Fill, 0.46f), 14f * s);
            Glass.Ring(strip, Glass.A(Glass.Cyan, 0.38f), Mathf.Max(1f, 1.3f * s), 14f * s);
            for (int i = 0; i < Inventory.HotbarSize; i++)
                DrawSlot(new Rect(x0 + i * slot, y, slot - 2f * s, slot - 2f * s), gm.Inventory.Slots[i], i == gm.Inventory.Selected, s);
            var sel = gm.Inventory.Slots[gm.Inventory.Selected];
            if (!sel.IsEmpty)
                GUI.Label(new Rect(0, y - (30f + 20f * Mathf.Max(2, HeartRowCount)) * s, Screen.width, 20f * s), ItemInfo.Name(sel.id), new GUIStyle(label) { alignment = TextAnchor.MiddleCenter });
        }

        // ---------- inventory ----------

        void DrawInventory(float s) => ContainerUI.Draw(gm, ref gm.Local.Held, s);

        // ---------- info / pause / death ----------

        void DrawInfo(float s)
        {
            Vector3 p = gm.Player.transform.position;
            string text = $"XYZ {p.x:0.0} / {p.y:0.0} / {p.z:0.0}   {fps:0} fps";
            GUI.Label(new Rect(10f * s, 8f * s, 900f * s, 140f * s), text, label);
        }

        /// <summary>The first time in a friend's world: who are you? (Menu/CharacterScreen.cs)</summary>
        void DrawChoosing()
        {
            UiKit.Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0.01f, 0.02f, 0.05f, 0.55f));
            if (!wasChoosing) { wasChoosing = true; character.Open(); character.Trail = new[] { "Character", "Class" }; character.TrailFrom = 0; character.BackName = "Leave"; character.Finish = "Join the world"; }
            var got = character.Draw();
            if (got == CharacterScreen.Result.None) return;
            wasChoosing = false;
            if (got == CharacterScreen.Result.Done) gm.ChooseCharacter(character.Look, character.Class);
            else gm.ExitToTitle();
            GUIUtility.ExitGUI();
        }

        void DrawPause(float s)
        {
            UiKit.Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0.01f, 0.02f, 0.05f, 0.45f));
            if (showOptions)
            {
                if (OptionsMenu.Draw()) showOptions = false;
                return;
            }
            if (newLook)
            {
                var got = character.Draw();
                if (got == CharacterScreen.Result.Done) gm.ChangeLook(character.Look);
                if (got != CharacterScreen.Result.None) newLook = false;
                return;
            }

            float w = 400f * s, h = (gm.Player.DevMode ? 522f : 472f) * s + (Net.Online ? 50f : 0f) * s;
            var r = new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f, w, h);
            MenuKit.Sheet(r);
            float x = r.x + 32f * s, y = r.y + 24f * s, bw = w - 64f * s, bh = 42f * s, gap = 8f * s;
            MenuKit.Text(new Rect(x, y, bw, 36f * s), gm.CurrentWorld.Name, 23f, Glass.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            MenuKit.Text(new Rect(x, y + 34f * s, bw, 22f * s), Classes.Info(gm.Local.Class).Name + (Net.IsClient ? "" : "     " + Difficulties.Names[(int)Difficulties.Of(gm.CurrentWorld.Data)]), 14.5f, Glass.Soft, TextAnchor.MiddleCenter);
            y += 74f * s;

            if (MenuKit.Button(new Rect(x, y, bw, bh), "Back to game", true)) gm.SetPaused(false);
            y += bh + gap;
            if (MenuKit.Button(new Rect(x, y, bw, bh), "Settings")) { OptionsMenu.Reset(); showOptions = true; }
            y += bh + gap;
            if (MenuKit.Button(new Rect(x, y, bw, bh), "Change look")) { character.Open(true); character.Look = gm.Local.Appearance; character.Class = gm.Local.Class; character.Trail = null; newLook = true; }
            y += bh + gap;
            // Multiplayer (Assets/Scripts/Net/): open this world to friends, or show the code they join with.
            var net = NetSession.Instance;
            if (Net.IsClient) MenuKit.Text(new Rect(x, y, bw, bh), "A friend's world: the host saves it", 15f, Glass.Soft, TextAnchor.MiddleCenter);
            else if (Net.IsHost && net != null)
                GUI.Label(new Rect(x, y, bw, bh), (net.UsingRelay ? "Join code:  <b>" : "Friends join with IP:  <b>") + net.JoinCode + "</b>   (" + (NetServer.Instance?.Count ?? 0) + " joined)", UiKit.Center);
            else if (net != null && MenuKit.Button(new Rect(x, y, bw, bh), net.Busy ? "Opening to friends..." : "Open to friends", false, !net.Busy)) net.Host();
            y += bh + gap;
            // Debugging: make this game's connection slow and lossy (Net/NetSim.cs). Off, 80 ms 2%, 200 ms 5%.
            if (Net.Online)
            {
                if (MenuKit.Button(new Rect(x, y, bw, bh), NetSim.Label)) NetSim.Cycle();
                y += bh + gap;
            }
            if (MenuKit.Button(new Rect(x, y, bw, bh), "Save", false, !Net.IsClient)) gm.SaveNow();
            y += bh + gap;
            bool dev = gm.Player.DevMode;
            if (MenuKit.Button(new Rect(x, y, bw, bh), dev ? "Dev mode: on" : "Dev mode: off", false, true, dev)) gm.SetDevMode(!dev);
            y += bh + gap;
            if (dev && MenuKit.Button(new Rect(x, y, bw, bh), "Dev kit: 64 cheeseburgers, quantum drill", false, true, false, 15f)) gm.GiveDevKit();
            if (dev) y += bh + gap;
            if (MenuKit.Button(new Rect(x, y, bw, bh), Net.IsClient ? "Leave world" : "Save and go to the main menu")) gm.ExitToTitle();
            DrawSaveError(y + bh + 6f * s, s);
        }

        void DrawDeath(float s)
        {
            GUI.color = new Color(0.32f, 0.01f, 0.08f, 0.52f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(0, Screen.height * 0.3f, Screen.width, 70f * s), "You died", big);
            float bw = 300f * s, bh = 50f * s, bx = (Screen.width - bw) / 2f, by = Screen.height * 0.3f + 90f * s;
            if (MenuKit.Button(new Rect(bx, by, bw, bh), "Respawn", true)) gm.Respawn();
            if (MenuKit.Button(new Rect(bx, by + bh + 12f * s, bw, bh), "Save and go to the main menu")) gm.ExitToTitle();
            int kept = Mathf.RoundToInt(GraveSystem.Share(Difficulties.Of(gm.CurrentWorld.Data)) * 100f), lost = Mathf.RoundToInt(SkillSettings.LostOnDeath * 100f);
            GUI.Label(new Rect(0, by + 2f * bh + 22f * s, Screen.width, 44f * s),
                (kept >= 100 ? "Your things wait in a grave where you fell." : "A grave where you fell holds " + kept + "% of your things.") + "\nYou lost " + lost + "% of your skill experience.", UiKit.Center);
            DrawSaveError(by + 2f * bh + 70f * s, s);
        }

        void DrawSaveError(float y, float s)
        {
            if (!gm.SaveFailed) return;
            GUI.Label(new Rect(0, y, Screen.width, 52f * s),
                "<color=#ffce90>Save failed. Your world is still open.\nCheck disk space and permissions, then retry.</color>", UiKit.Center);
        }

    }
}
