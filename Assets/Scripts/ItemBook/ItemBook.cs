using System;
using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Shared catalogue. Survival can inspect and fill recipes. Only developers can take items.
    /// </summary>
    public static class ItemBook
    {
        /// <summary>True while the search box has the keyboard (so E must not close the inventory).</summary>
        public static bool TextFocused { get; private set; }

        static readonly string[] Tabs = { "All", "Blocks", "Machines", "Materials", "Tools", "Food" };

        static readonly Color Leather = new Color(0.30f, 0.17f, 0.09f), LeatherDark = new Color(0.19f, 0.10f, 0.05f),
            Gold = new Color(0.78f, 0.62f, 0.28f), Page = new Color(0.91f, 0.84f, 0.67f), PageEdge = new Color(0.78f, 0.70f, 0.52f),
            Ink = new Color(0.22f, 0.13f, 0.07f), InkSoft = new Color(0.45f, 0.33f, 0.20f);

        static List<ushort> all;
        static readonly List<ushort> shown = new List<ushort>();
        static string shownSearch;
        static int shownTab = -1;
        static int tab, page;
        static string search = "";
        static Rect searchRect;
        static GUIStyle title, ink, inkSmall, field, tabStyle;
        static Texture2D fieldBg;

        static ushort inspecting;
        static int variant;
        public static bool Available(GameManager gm) => gm.Player != null &&
            (gm.Player.DevMode || gm.Screen == UiScreen.Inventory || gm.Screen == UiScreen.CraftingTable);

        public static float Width(float s) => 470f * s;

        public static void ReleaseKeyboard() => TextFocused = false;

        /// <summary>Every block and item the book lists (used by the checks).</summary>
        public static List<ushort> Catalogue() { if (all == null) Build(); return all; }

        // ---------------------------------------------------------------- the catalogue

        static void Build()
        {
            all = new List<ushort>();
            var seen = new HashSet<ushort>();
            foreach (BlockType b in Enum.GetValues(typeof(BlockType)))
            {
                if (b == BlockType.Air || b == BlockType.Water || b == BlockType.Lava || BlockInfo.IsPebble(b) || b == BlockType.TreeTapBlock) continue;
                if (seen.Add((ushort)b)) all.Add((ushort)b);
            }
            foreach (ItemId i in Enum.GetValues(typeof(ItemId)))
            {
                if (i == ItemId.RecipeBook || i == ItemId.None) continue;
                if (seen.Add((ushort)i)) all.Add((ushort)i);
            }
        }

        static bool IsMachine(ushort id)
        {
            switch ((BlockType)id)
            {
                case BlockType.ClayKiln: case BlockType.Generator: case BlockType.ElectricFurnace: case BlockType.BlastFurnace:
                case BlockType.Anvil: case BlockType.Quarry: case BlockType.SolarPanel: case BlockType.BatteryBox: case BlockType.Grinder: case BlockType.ItemPump:
                case BlockType.CopperWire: case BlockType.InsulatedCopperWire: case BlockType.TransportPipe:
                case BlockType.CraftingTable: case BlockType.Crate: case BlockType.Torch: case BlockType.Lantern:
                    return true;
                default: return false;
            }
        }

        static bool InTab(ushort id, int t)
        {
            switch (t)
            {
                case 0: return true;
                case 1: return ItemInfo.IsBlock(id) && !IsMachine(id);
                case 2: return ItemInfo.IsBlock(id) && IsMachine(id);
                case 3: return !ItemInfo.IsBlock(id) && !ItemInfo.IsTool(id) && !ItemInfo.IsPoweredTool(id) && ItemInfo.Food(id) <= 0;
                case 4: return !ItemInfo.IsBlock(id) && (ItemInfo.IsTool(id) || ItemInfo.IsPoweredTool(id));
                default: return !ItemInfo.IsBlock(id) && ItemInfo.Food(id) > 0;
            }
        }

        static void Refresh()
        {
            if (all == null) Build();
            if (shownTab == tab && shownSearch == search) return;
            shownTab = tab; shownSearch = search; page = 0;
            shown.Clear();
            string q = search.Trim().ToLowerInvariant();
            foreach (var id in all)
                if (InTab(id, tab) && (q.Length == 0 || ItemInfo.Name(id).ToLowerInvariant().Contains(q))) shown.Add(id);
        }

        // ---------------------------------------------------------------- drawing

        static Texture2D Solid(Color c)
        {
            var t = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            t.SetPixel(0, 0, c); t.Apply();
            return t;
        }

        static void Styles(float s)
        {
            if (title == null)
            {
                title = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.BoldAndItalic };
                title.normal.textColor = Ink;
                ink = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
                ink.normal.textColor = Ink;
                inkSmall = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Italic };
                inkSmall.normal.textColor = InkSoft;
                fieldBg = Solid(new Color(0.96f, 0.91f, 0.78f));
                field = new GUIStyle(GUI.skin.textField) { alignment = TextAnchor.MiddleLeft, border = new RectOffset(0, 0, 0, 0), padding = new RectOffset(8, 8, 2, 2) };
                foreach (var st in new[] { field.normal, field.hover, field.active, field.focused }) { st.background = fieldBg; st.textColor = Ink; }
                tabStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            }
            title.fontSize = Mathf.RoundToInt(22 * s);
            ink.fontSize = Mathf.RoundToInt(15 * s);
            inkSmall.fontSize = Mathf.RoundToInt(12 * s);
            field.fontSize = Mathf.RoundToInt(15 * s);
            tabStyle.fontSize = Mathf.RoundToInt(12 * s);
        }

        /// <summary>A button in the book's style: returns true when clicked.</summary>
        static bool BookButton(Rect r, string label, bool selected, bool enabled = true)
        {
            Color fill = !enabled ? new Color(0.78f, 0.72f, 0.58f, 0.6f) : selected ? Ink : new Color(0.80f, 0.70f, 0.50f);
            UiKit.Fill(new Rect(r.x - 1f, r.y - 1f, r.width + 2f, r.height + 2f), LeatherDark);
            UiKit.Fill(r, fill);
            tabStyle.normal.textColor = selected ? Page : enabled ? Ink : InkSoft;
            GUI.Label(r, label, tabStyle);
            var e = Event.current;
            if (enabled && e.type == EventType.MouseDown && e.button == 0 && r.Contains(e.mousePosition))
            {
                e.Use();
                UiKit.PlayClick();
                return true;
            }
            return false;
        }

        static void Detail(GameManager gm, ItemStack[] grid, Rect area, float s)
        {
            float x = area.x, y = area.y, w = area.width;
            ushort id = inspecting;
            if (BookButton(new Rect(x, y, 65*s, 25*s), "< Items", false)) { inspecting = 0; return; }
            GUI.Label(new Rect(x+66*s, y, w-66*s, 25*s), ItemInfo.Name(id), ink);
            int total = 0;
            Recipe recipe = null;
            SmeltRecipe smelt = null;
            foreach (var r in Recipes.All)
                if (r.Output == id && total++ == variant) recipe = r;
            foreach (var r in Recipes.Smelting)
                if (r.Output == id && total++ == variant) smelt = r;
            if (Anvil.Ingot(id) != ItemId.None)
            {
                GUI.Label(new Rect(x,y+30*s,w,24*s),"Forged on an anvil",ink);
                void Part(ushort item, int row, string label)
                {
                    var icon = new Rect(x+6*s,y+(61+row*48)*s,43*s,43*s);
                    ContainerUI.DrawSlot(icon,ItemStack.Of(item),false,s);
                    GUI.Label(new Rect(icon.xMax+10*s,icon.y+8*s,w-60*s,25*s),label,inkSmall);
                    if (item != id && Event.current.type == EventType.MouseDown && icon.Contains(Event.current.mousePosition))
                    {
                        inspecting = item;
                        variant = 0;
                        Event.current.Use();
                    }
                }
                Part((ushort)BlockType.Anvil,0,"Place an anvil on the ground.");
                Part((ushort)Anvil.Ingot(id),1,"Right-click it with one " + ItemInfo.Name((ushort)Anvil.Ingot(id)).ToLowerInvariant() + ".");
                Part((ushort)ItemId.Hammer,2,"Aim at the anvil and left-click three times.");
                Part(id,3,"Right-click to collect your plate.");
                return;
            }
            if (total == 0)
            {
                ContainerUI.DrawSlot(new Rect(x+w/2-30*s,y+56*s,60*s,60*s), ItemStack.Of(id), false, s);
                GUI.Label(new Rect(x,y+128*s,w,24*s), "No crafting or smelting recipe", ink);
                return;
            }
            if (total > 1 && BookButton(new Rect(x+w-110*s,y+31*s,110*s,23*s), $"Recipe {variant+1}/{total}  >", false))
                variant = (variant+1)%total;
            bool table = recipe != null && !recipe.FitsInInventory;
            string station = smelt != null ? (smelt.ElectricOnly ? "Electric furnace" : "Kiln or electric furnace")
                : table ? "Crafting table" : "Hand crafting";
            GUI.Label(new Rect(x,y+31*s,w-112*s,23*s), station, inkSmall);
            float slot = 43*s;
            bool missing = false;
            int line = 0;
            for (int i=0; i<9; i++)
            {
                ushort part = smelt == null ? Recipes.Ingredient(recipe,i,3) : i == 4 ? smelt.Input : (ushort)0;
                var cell = new Rect(x+6*s+i%3*slot, y+62*s+i/3*slot, slot-3*s, slot-3*s);
                int have = 0, need = 1;
                if (part != 0)
                {
                    have = gm.Inventory.CountOf(part);
                    if (grid != null) foreach (var st in grid) if (st.id == part) have += st.count;
                    if (recipe != null) for (int j=0; j<i; j++) if (Recipes.Ingredient(recipe,j,3)==part) need++;
                }
                if (part != 0 && need == 1)
                {
                    int required = 1;
                    if (recipe != null) for (int j=i+1; j<9; j++)
                        if (Recipes.Ingredient(recipe,j,3)==part) required++;
                    var label = new Rect(x+241*s,y+(57+line*25)*s,w-241*s,25*s);
                    inkSmall.normal.textColor = have < required ? new Color(.65f,.14f,.07f) : Ink;
                    GUI.Label(label, $"{Mathf.Min(have,required)}/{required}  {ItemInfo.Name(part)}", inkSmall);
                    inkSmall.normal.textColor = InkSoft;
                    line++;
                }
                bool shortfall = part != 0 && have < need;
                missing |= shortfall;
                if (shortfall) UiKit.Fill(new Rect(cell.x-2*s,cell.y-2*s,slot+s,slot+s), new Color(.82f,.19f,.09f));
                ContainerUI.DrawSlot(cell, ItemStack.Of(part), false, s);
                if (part != 0 && Event.current.type == EventType.MouseDown && cell.Contains(Event.current.mousePosition))
                {
                    inspecting = part; variant = 0; Event.current.Use();
                }
            }
            GUI.Label(new Rect(x+141*s,y+100*s,38*s,36*s), ">", title);
            ContainerUI.DrawSlot(new Rect(x+184*s,y+97*s,52*s,52*s), ItemStack.Of(id,recipe?.Count ?? smelt.Count), false, s);
            GUI.Label(new Rect(x,y+197*s,w,23*s), missing ? "Red outlines mark missing ingredients" : "Ingredients available", inkSmall);
            bool fits = grid != null && (!table || grid.Length == 9);
            string action = smelt != null ? station : !fits ? "Use a crafting table" : "Fill crafting grid";
            if (BookButton(new Rect(x+50*s,y+226*s,w-100*s,31*s), action, false, !missing && fits && recipe != null))
            {
                if (!Recipes.Fill(recipe, grid, grid.Length == 4 ? 2 : 3, gm.Inventory))
                    gm.ShowToast("Make room for the previous ingredients");
            }
        }

        public static void Draw(Rect rect, GameManager gm, float s, ItemStack[] grid)
        {
            Styles(s);
            Refresh();
            Event e = Event.current;
            if (e.type == EventType.MouseDown && !searchRect.Contains(e.mousePosition)) GUI.FocusControl(null);

            // cover with a soft shadow, a stitched spine on the left and gold edging
            UiKit.Fill(new Rect(rect.x + 5f * s, rect.y + 6f * s, rect.width, rect.height), new Color(0f, 0f, 0f, 0.35f));
            UiKit.Fill(rect, Leather);
            UiKit.Fill(new Rect(rect.x, rect.y, 16f * s, rect.height), LeatherDark);
            for (float y = rect.y + 12f * s; y < rect.yMax - 8f * s; y += 16f * s)
                UiKit.Fill(new Rect(rect.x + 7f * s, y, 2f * s, 8f * s), Gold);
            var edge = new Rect(rect.x + 20f * s, rect.y + 5f * s, rect.width - 25f * s, rect.height - 10f * s);
            UiKit.Fill(new Rect(edge.x - 1f, edge.y - 1f, edge.width + 2f, edge.height + 2f), Gold);

            // the pages: a few darker strips on the right and bottom make a stack of paper
            var pages = new Rect(edge.x + 1f, edge.y + 1f, edge.width - 2f, edge.height - 2f);
            UiKit.Fill(pages, PageEdge);
            UiKit.Fill(new Rect(pages.x, pages.y, pages.width - 5f * s, pages.height - 5f * s), new Color(0.84f, 0.77f, 0.60f));
            var pg = new Rect(pages.x, pages.y, pages.width - 8f * s, pages.height - 8f * s);
            UiKit.Fill(pg, Page);
            for (int i = 0; i < 3; i++)   // paper edges on the right side
                UiKit.Fill(new Rect(pg.xMax + i * 2.2f * s, pg.y + (i + 1) * 2f * s, 1f, pg.height - 4f * s), new Color(0.6f, 0.52f, 0.36f, 0.6f));

            float px = pg.x + 14f * s, pw = pg.width - 28f * s, y0 = pg.y + 8f * s;

            // heading with a thin rule and a small diamond
            GUI.Label(new Rect(px, y0, pw, 30f * s), "Compendium of Items", title);
            float ry = y0 + 32f * s;
            UiKit.Fill(new Rect(px + 20f * s, ry, pw / 2f - 36f * s, 1.5f * s), InkSoft);
            UiKit.Fill(new Rect(px + pw / 2f + 16f * s, ry, pw / 2f - 36f * s, 1.5f * s), InkSoft);
            var diamond = new Rect(px + pw / 2f - 4f * s, ry - 3f * s, 8f * s, 8f * s);
            UiKit.Fill(diamond, Gold);

            // tabs
            float tx = px, ty = ry + 10f * s, th = 24f * s, gap = 3f * s;
            float tw = (pw - gap * (Tabs.Length - 1)) / Tabs.Length;
            for (int t = 0; t < Tabs.Length; t++)
                if (BookButton(new Rect(tx + t * (tw + gap), ty, tw, th), Tabs[t], tab == t)) { tab = t; inspecting = 0; }

            // search
            searchRect = new Rect(px, ty + th + 8f * s, pw, 26f * s);
            GUI.SetNextControlName("itembooksearch");
            string query = GUI.TextField(searchRect, search, 40, field);
            if (query != search) { search = query; inspecting = 0; }
            TextFocused = GUI.GetNameOfFocusedControl() == "itembooksearch";
            if (search.Length == 0 && !TextFocused)
                GUI.Label(searchRect, "Search by name...", new GUIStyle(inkSmall) { alignment = TextAnchor.MiddleLeft, padding = new RectOffset(9, 0, 0, 0), fontSize = Mathf.RoundToInt(13 * s) });
            Refresh();   // the tab or the search may just have changed

            // item grid
            float gy = searchRect.yMax + 10f * s;
            if (inspecting != 0)
            {
                Detail(gm, grid, new Rect(px,gy,pw,pg.yMax-gy),s);
                return;
            }
            if (e.type == EventType.ScrollWheel && rect.Contains(e.mousePosition))
            {
                page += e.delta.y > 0 ? 1 : -1;
                e.Use();
            }
            float footerH = 52f * s;
            float availH = pg.yMax - footerH - gy;
            int cols = Mathf.Clamp(Mathf.FloorToInt(pw / (48f * s)), 4, 10);
            float slot = Mathf.Floor(pw / cols);
            int rows = Mathf.Max(1, Mathf.FloorToInt(availH / slot));
            int perPage = cols * rows;
            int pageCount = Mathf.Max(1, (shown.Count + perPage - 1) / perPage);
            page = Mathf.Clamp(page, 0, pageCount - 1);
            float gx = px + (pw - cols * slot) / 2f;

            for (int k = 0; k < perPage; k++)
            {
                int idx = page * perPage + k;
                var sr = new Rect(gx + (k % cols) * slot, gy + (k / cols) * slot, slot - 3f * s, slot - 3f * s);
                UiKit.Fill(new Rect(sr.x - 2f, sr.y - 2f, sr.width + 4f, sr.height + 4f), new Color(0.50f, 0.36f, 0.20f, idx < shown.Count ? 1f : 0.35f));
                if (idx >= shown.Count) { UiKit.Fill(sr, new Color(0.80f, 0.72f, 0.54f)); continue; }
                ushort id = shown[idx];
                ContainerUI.DrawSlot(sr, ItemStack.Of(id, 1), false, s);
                if (e.type == EventType.MouseDown && sr.Contains(e.mousePosition))
                {
                    if (!gm.Player.DevMode || e.control)
                    {
                        inspecting = id; variant = 0; e.Use(); return;
                    }
                    int max = ItemInfo.MaxStackOf(id);
                    int n = e.shift ? max : (e.button == 1 ? Mathf.Min(10, max) : 1);
                    int left = gm.Inventory.Add(ItemStack.Of(id, n));
                    if (left >= n) gm.ShowToast("Inventory full");
                    else { gm.ShowToast("Took " + (n - left) + " x " + ItemInfo.Name(id)); Sfx.Pickup(); }
                    e.Use();
                }
            }
            if (shown.Count == 0)
                GUI.Label(new Rect(px, gy + 20f * s, pw, 40f * s), "Nothing by that name in the book.", inkSmall);

            // footer: page turning and a hint
            float fy = pg.yMax - footerH + 6f * s;
            float bw = 76f * s, bh = 24f * s;
            if (BookButton(new Rect(px, fy, bw, bh), "< Prev", false, page > 0)) page--;
            GUI.Label(new Rect(px + bw, fy, pw - 2f * bw, bh), $"Page {page + 1} of {pageCount}   ({shown.Count} entries)", ink);
            if (BookButton(new Rect(px + pw - bw, fy, bw, bh), "Next >", false, page < pageCount - 1)) page++;
            GUI.Label(new Rect(px, fy + bh + 2f * s, pw, 18f * s), gm.Player.DevMode ? "Take 1   •   Right 10   •   Shift stack   •   Ctrl recipe" : "Click to inspect   •   Scroll to turn pages", inkSmall);

            // a folded corner
            for (int i = 0; i < 10; i++)
            {
                float u = i * 1.6f * s;
                UiKit.Fill(new Rect(pg.xMax - 16f * s + u, pg.yMax - 16f * s + u, 16f * s - u, 1.6f * s), new Color(0.72f, 0.63f, 0.44f));
            }
        }
    }
}
