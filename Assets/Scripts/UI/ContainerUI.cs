using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Every panel with slots: the inventory (with a 2 x 2 crafting grid), the crafting table (3 x 3),
    /// crates, the clay kiln, generator, electric furnace, battery box, solar panel, and the recipe
    /// book. Deliberately rough (IMGUI, coloured squares with a two-letter code) but fully playable.
    /// Left click picks up / puts down / swaps, right click splits or puts down one. Clicking a
    /// crafting output crafts once (and costs a little food).
    /// </summary>
    public static class ContainerUI
    {
        static readonly ItemStack[] grid2 = new ItemStack[4];
        static readonly ItemStack[] grid3 = new ItemStack[9];
        static int bookTab, bookPage;
        static string tooltip;

        static GUIStyle text, small, centre, tiny;

        static void Styles(float s)
        {
            if (text == null)
            {
                text = new GUIStyle(GUI.skin.label) { richText = true, wordWrap = true };
                text.normal.textColor = Color.white;
                small = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.LowerRight, fontStyle = FontStyle.Bold };
                small.normal.textColor = Color.white;
                centre = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
                centre.normal.textColor = new Color(1f, 1f, 1f, 0.9f);
                tiny = new GUIStyle(centre);
            }
            text.fontSize = Mathf.RoundToInt(14 * s);
            small.fontSize = Mathf.RoundToInt(13 * s);
            centre.fontSize = Mathf.RoundToInt(13 * s);
            tiny.fontSize = Mathf.RoundToInt(9 * s);
        }

        /// <summary>Move both grids into this world's pending returns before closing or saving.</summary>
        public static void CollectGrids(System.Collections.Generic.List<ItemStack> pending)
        {
            drag.Clear();
            ItemBook.ReleaseKeyboard();
            Collect(grid2);
            Collect(grid3);

            void Collect(ItemStack[] grid)
            {
                for (int i = 0; i < grid.Length; i++)
                {
                    if (!grid[i].IsEmpty) pending.Add(grid[i]);
                    grid[i] = default;
                }
            }
        }

        // ---- slots -------------------------------------------------------------------------------

        /// <summary>Draws one slot: background, coloured icon, two-letter code, count, tool wear bar.</summary>
        public static void DrawSlot(Rect r, ItemStack st, bool selected, float s)
        {
            Styles(s);
            GUI.color = selected ? new Color(1f, 1f, 1f, 0.95f) : new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = selected ? new Color(0.25f, 0.25f, 0.25f, 1f) : new Color(0.12f, 0.12f, 0.12f, 0.9f);
            float b = Mathf.Max(1f, 3f * s * r.width / (50f * s));
            GUI.DrawTexture(new Rect(r.x + b, r.y + b, r.width - 2 * b, r.height - 2 * b), Texture2D.whiteTexture);
            if (!st.IsEmpty)
            {
                float p = r.width * 0.12f;
                var icon = new Rect(r.x + p, r.y + p, r.width - 2 * p, r.height - 2 * p);
                if (ItemIcons.TryGet(st.id, out Rect tc))
                {
                    // Pixel-art icon (Scripts/Icons/ItemIcons.cs).
                    GUI.color = Color.white;
                    GUI.DrawTextureWithTexCoords(icon, ItemIcons.Atlas, tc);
                }
                else
                {
                    GUI.color = ItemInfo.Colour(st.id);
                    GUI.DrawTexture(icon, Texture2D.whiteTexture);
                    GUI.color = Color.white;
                    string code = ItemInfo.Code(st.id);
                    if (code.Length > 0) GUI.Label(icon, code, r.width < 40f * s ? tiny : centre);
                }
                if (st.count > 1)
                {
                    var cr = new Rect(r.x, r.y, r.width - 3f * s, r.height - 1f * s);
                    var keep = small.normal.textColor;
                    small.normal.textColor = Color.black; // shadow, so the count reads on light icons
                    GUI.Label(new Rect(cr.x + 1f, cr.y + 1f, cr.width, cr.height), st.count.ToString(), small);
                    small.normal.textColor = keep;
                    GUI.Label(cr, st.count.ToString(), small);
                }
                int dur = ItemInfo.Durability(st.id);
                int capacity = ItemInfo.CapacityWh(st.id);
                if (capacity > 0 || dur > 0 && st.wear > 0)
                {
                    float left = capacity > 0 ? st.ChargeWh / capacity : 1f - st.wear / (float)dur;
                    GUI.color = Color.black;
                    GUI.DrawTexture(new Rect(icon.x, icon.yMax - 4f * s, icon.width, 3f * s), Texture2D.whiteTexture);
                    GUI.color = Color.Lerp(Color.red, Color.green, left);
                    GUI.DrawTexture(new Rect(icon.x, icon.yMax - 4f * s, icon.width * left, 3f * s), Texture2D.whiteTexture);
                }
                if (r.Contains(Event.current.mousePosition))
                {
                    tooltip = ItemInfo.Name(st.id);
                    if (capacity > 0) tooltip += $"  ({st.ChargeWh:0.0}/{capacity} Wh)";
                    if (dur > 0) tooltip += $"  ({dur - st.wear}/{dur} uses left)";
                }
            }
            GUI.color = Color.white;
        }

        static readonly System.Collections.Generic.List<(ItemStack[] slots, int index)> drag =
            new System.Collections.Generic.List<(ItemStack[], int)>();
        static int dragButton;
        static BlockEntity machine;
        static ItemStack[] activeGrid;

        static void Slot(Rect r, ItemStack[] arr, int i, ref ItemStack held, float s, bool selected = false)
        {
            DrawSlot(r, arr[i], selected, s);
            var e = Event.current;
            if (!r.Contains(e.mousePosition)) return;
            var bag = GameManager.Instance.Inventory;
            if (arr == bag.Slots && i == Inventory.BookSlot) return;
            var owner = machine != null && arr == machine.Slots ? machine : null;
            if (e.type == EventType.KeyDown && !ItemBook.TextFocused && drag.Count == 0 &&
                e.keyCode >= KeyCode.Alpha1 && e.keyCode <= KeyCode.Alpha9)
            {
                int hot = e.keyCode - KeyCode.Alpha1;
                if (hot != Inventory.BookSlot && (bag.Slots[hot].IsEmpty || Inventory.Accepts(owner, i, bag.Slots[hot].id)))
                    (arr[i], bag.Slots[hot]) = (bag.Slots[hot], arr[i]);
                e.Use();
                return;
            }
            if (e.type != EventType.MouseDown && e.type != EventType.MouseDrag || e.button > 1) return;
            if (e.type == EventType.MouseDrag)
            {
                if (drag.Count == 0 || dragButton != e.button || drag.Count >= held.count ||
                    !Inventory.Accepts(owner, i, held.id) || drag.Contains((arr, i))) return;
                var st = arr[i];
                if (st.IsEmpty || (st.id == held.id && st.wear == held.wear && st.count < ItemInfo.MaxStackOf(st.id)))
                    drag.Add((arr, i));
            }
            else if (e.shift && e.button == 0) bag.QuickMove(arr, i, machine);
            else if (e.button == 0 && e.clickCount >= 2 && !held.IsEmpty &&
                     (arr[i].IsEmpty || arr[i].id == held.id))
            {
                Gather(bag.Slots, 1, ref held);
                Gather(activeGrid, 0, ref held);
                Gather(machine?.Slots, 0, ref held);
            }
            else if (held.IsEmpty) Inventory.SlotClick(arr, i, ref held, e.button);
            else if (Inventory.Accepts(owner, i, held.id))
            {
                // Commit on release so a drag never needs to undo an earlier placement.
                dragButton = e.button;
                drag.Add((arr, i));
            }
            e.Use();
        }

        static void Gather(ItemStack[] slots, int start, ref ItemStack held)
        {
            if (slots == null) return;
            for (int i = start; i < slots.Length; i++)
                Inventory.Move(ref slots[i], ref held, int.MaxValue);
        }

        static void ReleaseDrag(ref ItemStack held)
        {
            if (drag.Count == 1)
                Inventory.SlotClick(drag[0].slots, drag[0].index, ref held, dragButton);
            else if (drag.Count > 1)
            {
                int share = dragButton == 1 ? 1 : held.count / drag.Count;
                foreach (var target in drag)
                    Inventory.Move(ref held, ref target.slots[target.index], share);
            }
            drag.Clear();
        }

        static void Bar(Rect r, float fraction, Color c)
        {
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = c;
            GUI.DrawTexture(new Rect(r.x, r.y, r.width * Mathf.Clamp01(fraction), r.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        // ---- main entry -------------------------------------------------------------------------

        public static void Draw(GameManager gm, ref ItemStack held, float s)
        {
            float screenHeight = gm.ScreenEntity?.Type == BlockType.Quarry ? 628f : 540f;
            s = Mathf.Min(s, Mathf.Min(Screen.width / 1010f, Screen.height / screenHeight));
            Styles(s);
            tooltip = null;
            var input = Event.current;
            var entity = gm.ScreenEntity;
            machine = gm.Screen == UiScreen.Machine && entity != null && Machines.Instance?.Get(entity.Pos) == entity ? entity : null;
            activeGrid = gm.Screen == UiScreen.CraftingTable ? grid3 : gm.Screen == UiScreen.Inventory ? grid2 : null;
            if (input.type == EventType.MouseDown) drag.Clear();
            if (gm.Screen == UiScreen.Machine && machine == null) { gm.SetInventoryOpen(false); return; }
            if (gm.Screen == UiScreen.RecipeBook) { DrawBook(gm, s); DrawTooltip(s); return; }

            float slot = 52f * s, pad = 16f * s;
            float topH = TopHeight(gm, slot);
            float w = 9 * slot + 2 * pad, h = topH + 4 * slot + 2 * pad + 54f * s;
            // Keep the catalogue beside both crafting grids.
            bool book = ItemBook.Available(gm);
            float bookGap = book ? 14f * s : 0f, bookW = book ? ItemBook.Width(s) : 0f;
            if (book && w + bookGap + bookW > Screen.width - 16f * s) bookW = Mathf.Max(300f * s, Screen.width - 16f * s - w - bookGap);
            var r = new Rect((Screen.width - (w + bookGap + bookW)) / 2f, (Screen.height - h) / 2f, w, h);
            UiKit.Panel(r);
            if (book) ItemBook.Draw(new Rect(r.xMax + bookGap, r.y, bookW, h), gm, s, activeGrid);
            else ItemBook.ReleaseKeyboard();
            var top = new Rect(r.x + pad, r.y + 8f * s, w - 2 * pad, topH);

            switch (gm.Screen)
            {
                case UiScreen.CraftingTable: DrawCrafting(gm, top, grid3, 3, ref held, s, "Crafting table"); break;
                case UiScreen.Machine: DrawMachine(gm, top, ref held, s); break;
                default: DrawCrafting(gm, top, grid2, 2, ref held, s, "Inventory"); break;
            }

            // The player's inventory underneath: main rows first, hotbar last (slot 0 is the recipe book).
            var inv = gm.Inventory;
            float gx = r.x + pad, gy = top.yMax + 14f * s;
            var e = Event.current;
            for (int i = 0; i < Inventory.Size; i++)
            {
                int row, col;
                if (i < 9) { row = 3; col = i; } else { row = (i - 9) / 9; col = (i - 9) % 9; }
                float yy = gy + row * slot + (row == 3 ? 10f * s : 0f);
                var sr = new Rect(gx + col * slot, yy, slot - 2f * s, slot - 2f * s);
                Slot(sr, inv.Slots, i, ref held, s, i == inv.Selected && i < 9);
            }
            if (e.rawType == EventType.MouseUp && e.button == dragButton && drag.Count > 0)
                ReleaseDrag(ref held);

            if (!held.IsEmpty)
            {
                var mp = Event.current.mousePosition;
                DrawSlot(new Rect(mp.x - slot / 2f, mp.y - slot / 2f, slot - 2f * s, slot - 2f * s), held, false, s);
            }
            DrawTooltip(s);
        }

        static void DrawTooltip(float s)
        {
            if (string.IsNullOrEmpty(tooltip)) return;
            var mp = Event.current.mousePosition;
            var size = text.CalcSize(new GUIContent(tooltip));
            var tr = new Rect(mp.x + 14f * s, mp.y + 10f * s, size.x + 12f * s, size.y + 6f * s);
            GUI.color = new Color(0.05f, 0.02f, 0.1f, 0.92f);
            GUI.DrawTexture(tr, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(tr.x + 6f * s, tr.y + 3f * s, size.x + 4f * s, size.y), tooltip, text);
        }

        static float TopHeight(GameManager gm, float slot)
        {
            switch (gm.Screen)
            {
                case UiScreen.CraftingTable: return 3 * slot + 40f;
                case UiScreen.Machine: return gm.ScreenEntity?.Type == BlockType.Quarry ? 6 * slot : 2 * slot + 70f;
                default: return 2 * slot + 40f;
            }
        }

        // ---- crafting ------------------------------------------------------------------------

        static void DrawCrafting(GameManager gm, Rect top, ItemStack[] grid, int size, ref ItemStack held, float s, string title)
        {
            float slot = 52f * s;
            GUI.Label(new Rect(top.x, top.y, top.width, 26f * s), "<b>" + title + "</b>", text);
            float gx = top.x + top.width / 2f - (size * slot + 2 * slot) / 2f, gy = top.y + 30f * s;
            for (int i = 0; i < size * size; i++)
                Slot(new Rect(gx + (i % size) * slot, gy + (i / size) * slot, slot - 2f * s, slot - 2f * s), grid, i, ref held, s);

            var recipe = Recipes.Match(grid, size);
            float ox = gx + size * slot + slot * 0.4f, oy = gy + (size - 1) * slot / 2f;
            GUI.Label(new Rect(ox - slot * 0.4f, oy, slot * 0.4f, slot), "=", centre);
            var output = recipe == null ? default : ItemStack.Of(recipe.Output, recipe.Count);
            var orect = new Rect(ox + 8f * s, oy, slot - 2f * s, slot - 2f * s);
            DrawSlot(orect, output, false, s);
            var e = Event.current;
            if (recipe != null && e.type == EventType.MouseDown && e.button <= 1 && orect.Contains(e.mousePosition))
            {
                int crafts = e.shift && e.button == 0 ? Recipes.CraftAll(grid, size, gm.Inventory)
                    : Recipes.TryCraft(grid, size, ref held) ? 1 : 0;
                e.Use();
                if (crafts == 0) return;
                Sfx.Craft();
                if (!gm.Player.DevMode) gm.Player.Hunger.Exhaust(0.5f * crafts);
            }
        }

        static void DrawMachine(GameManager gm, Rect top, ref ItemStack held, float s)
        {
            var m = gm.ScreenEntity;
            float slot = 52f * s;
            if (m == null || VoxelWorld.Instance == null || VoxelWorld.Instance.GetBlock(m.Pos.x, m.Pos.y, m.Pos.z) != m.Type)
            {
                GUI.Label(top, "This block is gone.", text);
                return;
            }
            GUI.Label(new Rect(top.x, top.y, top.width, 26f * s), "<b>" + ItemInfo.Name((ushort)m.Type) + "</b>", text);
            float y = top.y + 34f * s, cx = top.x + top.width / 2f;

            switch (m.Type)
            {
                case BlockType.Crate:
                    for (int i = 0; i < 9; i++)
                        Slot(new Rect(cx - 4.5f * slot + i * slot, y + 10f * s, slot - 2f * s, slot - 2f * s), m.Slots, i, ref held, s);
                    break;

                case BlockType.ClayKiln:
                    GUI.Label(new Rect(cx - 3.4f * slot, y - 4f * s, slot * 1.2f, 20f * s), "Smelt", text);
                    Slot(new Rect(cx - 3.4f * slot, y + 16f * s, slot - 2f * s, slot - 2f * s), m.Slots, 0, ref held, s);
                    GUI.Label(new Rect(cx - 3.4f * slot, y + slot + 18f * s, slot * 1.2f, 20f * s), "Fuel", text);
                    Slot(new Rect(cx - 2.2f * slot, y + slot + 12f * s, slot - 2f * s, slot - 2f * s), m.Slots, 1, ref held, s);
                    Bar(new Rect(cx - 2f * slot, y + 30f * s, slot * 2.6f, 12f * s), m.Progress / Machines.SmeltTime(m.Slots[0]), new Color(1f, 0.8f, 0.3f));
                    Bar(new Rect(cx - 1f * slot, y + slot + 30f * s, slot * 1.6f, 8f * s), m.FuelMax > 0f ? m.Fuel / m.FuelMax : 0f, new Color(1f, 0.4f, 0.1f));
                    Slot(new Rect(cx + 1.2f * slot, y + 16f * s, slot - 2f * s, slot - 2f * s), m.Slots, 2, ref held, s);
                    break;

                case BlockType.Generator:
                    GUI.Label(new Rect(cx - 3.4f * slot, y - 4f * s, slot * 1.2f, 20f * s), "Fuel", text);
                    Slot(new Rect(cx - 3.4f * slot, y + 16f * s, slot - 2f * s, slot - 2f * s), m.Slots, 0, ref held, s);
                    Bar(new Rect(cx - 2.2f * slot, y + 36f * s, slot * 2f, 10f * s), m.FuelMax > 0f ? m.Fuel / m.FuelMax : 0f, new Color(1f, 0.4f, 0.1f));
                    break;

                case BlockType.ElectricFurnace:
                    GUI.Label(new Rect(cx - 3.4f * slot, y - 4f * s, slot * 1.2f, 20f * s), "Smelt", text);
                    Slot(new Rect(cx - 3.4f * slot, y + 16f * s, slot - 2f * s, slot - 2f * s), m.Slots, 0, ref held, s);
                    Bar(new Rect(cx - 2.2f * slot, y + 36f * s, slot * 2f, 12f * s), m.Progress / Machines.ElectricSmeltTime(m.Slots[0]), new Color(1f, 0.8f, 0.3f));
                    Slot(new Rect(cx - 0.1f * slot, y + 16f * s, slot - 2f * s, slot - 2f * s), m.Slots, 1, ref held, s);
                    break;

                case BlockType.Quarry:
                    var q = m.Quarry;
                    if (q == null) { GUI.Label(new Rect(top.x,y,top.width,24*s),"Missing survey",text); break; }
                    if (!q.Complete && UiKit.Button(new Rect(top.xMax-110*s,top.y,110*s,30*s),
                        !q.Started ? "Start" : q.Paused ? "Resume" : "Pause"))
                    {
                        q.Paused = q.Started && !q.Paused;
                        q.Started = true;
                    }
                    var target = q.Target;
                    string status = q.Complete ? "Complete" : q.Paused ? "Paused" : q.Status;
                    GUI.Label(new Rect(top.x,y,top.width,90*s),
                        $"<b><color=#ffc375>{status}</color></b>     Mining tier {Quarry.MiningTier}     Depth {Mathf.Max(0,q.StartY-q.Layer)}     Mined {q.Mined}\n" +
                        $"Input {q.InputW:0} W   •   Available {q.AvailableW:0} W   •   Buffer {m.Energy:0.00}/{Quarry.BufferWh:0} Wh\n" +
                        $"Target  {target.x}, {target.y}, {target.z}     •     Survey {q.Fraction:P1}     •     Up to {q.RemainingEstimate} left\n" +
                        $"{Quarry.Watts:0} W required     •     Output only",text);
                    Bar(new Rect(top.x,top.y+127*s,top.width,8*s),q.Fraction,new Color(.89f,.55f,.21f));
                    for (int i=0; i<m.Slots.Length; i++)
                        Slot(new Rect(top.x+i%9*slot,top.y+149*s+i/9*slot,slot-2*s,slot-2*s),m.Slots,i,ref held,s);
                    break;
                case BlockType.ItemPump:
                case BlockType.FluidPump:
                case BlockType.FluidTank:
                case BlockType.GroundPump:   // tier 2 pump and refinery (Machines/GroundPump.cs)
                case BlockType.Refinery:
                    TransportUI.Draw(m, new Rect(top.x, y, top.width, top.yMax - y), s, text);   // Machines/TransportUI.cs
                    break;
                case BlockType.BatteryBox:
                    Slot(new Rect(cx - 4.4f * slot, y + 12f * s, slot, slot), m.Slots, 0, ref held, s);
                    Bar(new Rect(cx - 3f * slot, y + 16f * s, slot * 6f, 20f * s), m.Energy / Machines.BatteryWh, new Color(0.3f, 0.9f, 0.35f));
                    GUI.Label(new Rect(cx - 3f * slot, y + 44f * s, slot * 7f, slot * 1.6f),
                        $"<b>{m.Energy:0} / {Machines.BatteryWh:0} Wh</b>", text);
                    break;

                case BlockType.SolarPanel:
                    GUI.Label(new Rect(cx - 4f * slot, y + 10f * s, slot * 8f, slot * 2f),
                        $"Up to {Machines.SolarW:0} W in sunlight", text);
                    break;
            }
        }

        // ---- recipe book ---------------------------------------------------------------------

        static readonly string[] Tabs = { "Tier 0", "Tier 1", "Tier 2" };

        /// <summary>Dev mode: clicking an entry puts it straight into the inventory (left 1, right 10, shift = full stack).</summary>
        static void DevTake(ushort id, Rect r)
        {
            var e = Event.current;
            if (e.type != EventType.MouseDown || !r.Contains(e.mousePosition)) return;
            var gm = GameManager.Instance;
            if (gm == null || !gm.Player.DevMode) return;
            int max = ItemInfo.MaxStackOf(id);
            int n = e.shift ? max : (e.button == 1 ? Mathf.Min(10, max) : 1);
            int left = gm.Inventory.Add(ItemStack.Of(id, n));
            gm.ShowToast(left >= n ? "Inventory full" : "Took " + (n - left) + " x " + ItemInfo.Name(id));
            e.Use();
        }

        static void DrawBook(GameManager gm, float s)
        {
            bool dev = gm.Player.DevMode;
            float w = 860f * s, h = 600f * s;
            var r = new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f, w, h);
            UiKit.Panel(r);
            GUI.Label(new Rect(r.x + 20f * s, r.y + 10f * s, w, 30f * s),
                "<b>Recipe book</b>   (Esc to close)" + (dev ? "   <color=#ffd24a><b>DEV MODE: click an item to take it. Left 1, right 10, shift full stack. No ingredients needed.</b></color>" : ""), text);

            int tabCount = Tabs.Length;
            if (bookTab >= tabCount) { bookTab = 0; bookPage = 0; }
            for (int t = 0; t < tabCount; t++)
            {
                var tr = new Rect(r.x + 20f * s + t * 140f * s, r.y + 44f * s, 130f * s, 34f * s);
                if (UiKit.Button(tr, (bookTab == t ? "> " : "") + Tabs[t])) { bookTab = t; bookPage = 0; }
            }

            float y0 = r.y + 92f * s, cellW = (w - 40f * s) / 2f, cellH = 150f * s;

            var list = new System.Collections.Generic.List<Recipe>();
            foreach (var rec in Recipes.All) if (rec.Tier == bookTab) list.Add(rec);
            const int perPage = 6;
            int pages = Mathf.Max(1, (list.Count + perPage - 1) / perPage);
            bookPage = Mathf.Clamp(bookPage, 0, pages - 1);
            for (int k = 0; k < perPage; k++)
            {
                int idx = bookPage * perPage + k;
                if (idx >= list.Count) break;
                var cell = new Rect(r.x + 20f * s + (k % 2) * cellW, y0 + (k / 2) * cellH, cellW - 10f * s, cellH - 10f * s);
                DrawRecipe(list[idx], cell, s);
            }
            if (pages > 1)
            {
                float by = r.yMax - 46f * s;
                if (bookPage > 0 && UiKit.Button(new Rect(r.x + 20f * s, by, 120f * s, 34f * s), "< Back")) bookPage--;
                GUI.Label(new Rect(r.x + w / 2f - 60f * s, by + 6f * s, 120f * s, 24f * s), $"Page {bookPage + 1} / {pages}", centre);
                if (bookPage < pages - 1 && UiKit.Button(new Rect(r.xMax - 140f * s, by, 120f * s, 34f * s), "Next >")) bookPage++;
            }
        }

        static void DrawRecipe(Recipe rec, Rect cell, float s)
        {
            GUI.color = new Color(0f, 0f, 0f, 0.25f);
            GUI.DrawTexture(cell, Texture2D.whiteTexture);
            GUI.color = Color.white;
            float slot = 36f * s;
            float gx = cell.x + 8f * s, gy = cell.y + 8f * s;
            if (rec.Pattern != null)
            {
                for (int y = 0; y < 3; y++)
                    for (int x = 0; x < 3; x++)
                    {
                        var st = default(ItemStack);
                        if (y < rec.Height && x < rec.Width && rec.Pattern[y][x] != '.') st = ItemStack.Of(rec.Key[rec.Pattern[y][x]]);
                        DrawSlot(new Rect(gx + x * slot, gy + y * slot, slot - 2f * s, slot - 2f * s), st, false, s);
                    }
            }
            else
            {
                for (int i = 0; i < 9; i++)
                {
                    var st = i < rec.Ingredients.Length ? ItemStack.Of(rec.Ingredients[i]) : default;
                    DrawSlot(new Rect(gx + (i % 3) * slot, gy + (i / 3) * slot, slot - 2f * s, slot - 2f * s), st, false, s);
                }
            }
            float ox = gx + 3 * slot + 24f * s;
            GUI.Label(new Rect(ox - 22f * s, gy + slot, 20f * s, slot), "=", centre);
            var outRect = new Rect(ox, gy + slot, slot + 6f * s, slot + 6f * s);
            DrawSlot(outRect, ItemStack.Of(rec.Output, rec.Count), false, s);
            DevTake(rec.Output, outRect);
            string where = rec.FitsInInventory ? "inventory or crafting table" : "crafting table";
            string how = rec.Pattern == null ? "any order" : "this shape";
            GUI.Label(new Rect(ox + slot + 14f * s, gy, cell.xMax - ox - slot - 18f * s, cell.height - 12f * s),
                $"<b>{ItemInfo.Name(rec.Output)}</b>{(rec.Count > 1 ? " x" + rec.Count : "")}\n{where}, {how}", text);
        }
    }
}
