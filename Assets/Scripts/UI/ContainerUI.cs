using UnityEngine;
using static Autonomia.Workshop;

namespace Autonomia
{
    /// <summary>
    /// Every panel with slots: the inventory (with a 2 x 2 crafting grid), the crafting table (3 x 3),
    /// crates, the clay kiln, generator, electric furnace, battery box, solar panel, and the recipe
    /// book. The workshop and recipe panels share the existing inventory interactions.
    /// Left click picks up / puts down / swaps, right click splits or puts down one. Clicking a
    /// crafting output crafts once (and costs a little food).
    /// </summary>
    public static class ContainerUI
    {
        // The crafting grids belong to the local player (Net/PlayerState.cs); every slot change goes through ContainerOps,
        // so in multiplayer the host does it too, for the real inventory.
        static ItemStack[] grid2 => GameManager.Instance?.Local?.Grid2;   // null with no game (the batch checks)
        static ItemStack[] grid3 => GameManager.Instance?.Local?.Grid3;
        static ItemStack[] grid4 => GameManager.Instance?.Local?.Grid4;
        static ItemStack[] worn => GameManager.Instance?.Local?.Equip;   // the character screen' slots (head, torso, legs and feet, back pack, wristwatch)

        /// <summary>The panel's view of ContainerOps.Accepts: also gasoline onto a worn jetpack (it pours in, see Packs.Refuel).</summary>
        static bool SlotAccepts(ItemStack[] arr, int i, ushort id) =>
            ContainerOps.Accepts(AreaOf(arr), machine, i, id) ||
            arr == worn && i == (int)EquipSlot.Pack && id == (ushort)ItemId.Gasoline && Packs.KindOf(arr[i]) == PackKind.Jetpack;

        static SlotArea AreaOf(ItemStack[] arr) =>
            arr == grid2 ? SlotArea.Grid2 : arr == grid3 ? SlotArea.Grid3 : arr == grid4 ? SlotArea.Grid4 : arr == worn ? SlotArea.Equip : machine != null && arr == machine.Slots ? SlotArea.Machine : SlotArea.Bag;
        static int bookTab, bookPage;
        static string tooltip;
        public static void Hint(string message) => tooltip=message;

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
            text.normal.textColor = Ink;
            small.fontSize = Mathf.RoundToInt(13 * s);
            centre.fontSize = Mathf.RoundToInt(13 * s);
            tiny.fontSize = Mathf.RoundToInt(9 * s);
        }

        /// <summary>Move both grids into this world's pending returns before closing or saving.</summary>
        public static void CollectGrids(System.Collections.Generic.List<ItemStack> pending)
        {
            drag.Clear();
            // The recipe window stays as it was (no auto-close on closing the inventory or on an autosave).
            Collect(grid2);
            Collect(grid3);
            Collect(grid4);

            void Collect(ItemStack[] grid)
            {
                if (grid == null) return;
                for (int i = 0; i < grid.Length; i++)
                {
                    if (!grid[i].IsEmpty) pending.Add(grid[i]);
                    grid[i] = default;
                }
            }
        }

        // ---- slots -------------------------------------------------------------------------------

        /// <summary>Shared item art, stacks, wear and charge for the HUD and containers.</summary>
        public static void DrawSlot(Rect r, ItemStack st, bool selected, float s)
        {
            Styles(s);
            Workshop.Begin(s);
            var pointer = Event.current.mousePosition;
            bool hover = r.Contains(pointer) && GameManager.Instance != null && GameManager.Instance.InventoryOpen;
            if (selected) Fill(r,Gold);
            var well = selected ? Inset(r,3) : r;
            Bevel(well,hover ? Hex(0xe2dfc8) : selected ? Hex(0xa6ada3) : Hex(0x909a9d),true);
            if (!st.IsEmpty)
            {
                float p = Mathf.Max(3,r.width * .095f);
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
                    GUI.color = capacity>0 ? Green : Color.Lerp(Color.red, Color.green, left);
                    GUI.DrawTexture(new Rect(icon.x, icon.yMax - 4f * s, icon.width * left, 3f * s), Texture2D.whiteTexture);
                }
                if (st.id == (ushort)ItemId.Jetpack)
                {
                    float fuel = Mathf.Clamp01(Packs.FuelSeconds(st) / Mathf.Max(0.01f, PackSettings.JetpackFuelSeconds));
                    GUI.color = Color.black;
                    GUI.DrawTexture(new Rect(icon.x, icon.yMax - 4f * s, icon.width, 3f * s), Texture2D.whiteTexture);
                    GUI.color = new Color(1f, 0.65f, 0.2f);
                    GUI.DrawTexture(new Rect(icon.x, icon.yMax - 4f * s, icon.width * fuel, 3f * s), Texture2D.whiteTexture);
                }
                if (r.Contains(Event.current.mousePosition))
                {
                    tooltip = ItemInfo.Name(st.id);
                    if (ItemInfo.IsBlock(st.id) && Crates.IsCrate((BlockType)st.id))
                        tooltip += $"  /  {Crates.Capacity((BlockType)st.id)} slots";
                    if (Crates.IsKit(st.id))
                        foreach (var tier in Crates.Upgrades)
                            if ((ushort)tier.Kit==st.id)
                                tooltip += "  /  Right-click a placed " + ItemInfo.Name((ushort)tier.From).ToLowerInvariant();
                    ItemBook.Hover(st.id);
                    var extra = ItemInfo.ExtraInfo(st.id);
                    if (extra != null) tooltip += "\n" + extra;
                    int defence = Armor.DefenceOf(st.id);
                    if (defence > 0) tooltip += $"  (defence {defence})";
                    if (capacity > 0) tooltip += $"  ({st.ChargeWh:0.0}/{capacity} Wh)";
                    if (st.id == (ushort)ItemId.Jetpack) tooltip += $"  (fuel {Packs.FuelSeconds(st):0}/{PackSettings.JetpackFuelSeconds:0} s)  -  put gasoline on it to refuel";
                    if (dur > 0) tooltip += $"  ({dur - st.wear}/{dur} uses left)";
                }
            }
            GUI.color = Color.white;
        }

        static readonly System.Collections.Generic.List<(ItemStack[] slots, int index)> drag =
            new System.Collections.Generic.List<(ItemStack[], int)>();
        static int dragButton;
        static BlockEntity machine;
        const int GoldColumns = 27, GoldPitch = 44;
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
                if (hot != Inventory.BookSlot && (bag.Slots[hot].IsEmpty || ContainerOps.Accepts(AreaOf(arr), machine, i, bag.Slots[hot].id)))
                    ContainerOps.Run(new UiOp { Kind = UiOpKind.HotbarSwap, Area = AreaOf(arr), Index = i, Extra = hot });
                e.Use();
                return;
            }
            if (e.type != EventType.MouseDown && e.type != EventType.MouseDrag || e.button > 1) return;
            if (e.type == EventType.MouseDrag)
            {
                if (drag.Count == 0 || dragButton != e.button || drag.Count >= held.count ||
                    !SlotAccepts(arr, i, held.id) || drag.Contains((arr, i))) return;
                var st = arr[i];
                if (st.IsEmpty || (st.id == held.id && st.wear == held.wear && st.count < ItemInfo.MaxStackOf(st.id)))
                    drag.Add((arr, i));
            }
            else if (e.shift && e.button == 0) ContainerOps.Run(new UiOp { Kind = UiOpKind.QuickMove, Area = AreaOf(arr), Index = i });
            else if (e.button == 0 && e.clickCount >= 2 && !held.IsEmpty &&
                     (arr[i].IsEmpty || arr[i].id == held.id))
                ContainerOps.Run(new UiOp { Kind = UiOpKind.Gather });
            else if (held.IsEmpty) ContainerOps.Run(new UiOp { Kind = UiOpKind.SlotClick, Area = AreaOf(arr), Index = i, Button = e.button });
            else if (SlotAccepts(arr, i, held.id))
            {
                // Commit on release so a drag never needs to undo an earlier placement.
                dragButton = e.button;
                drag.Add((arr, i));
            }
            e.Use();
        }

        static void ReleaseDrag(ref ItemStack held)
        {
            if (drag.Count > 0)
            {
                var targets = new System.Collections.Generic.List<(SlotArea, int)>(drag.Count);
                foreach (var target in drag) targets.Add((AreaOf(target.slots), target.index));
                ContainerOps.Run(new UiOp { Kind = UiOpKind.DragRelease, Button = dragButton, Targets = targets });
            }
            drag.Clear();
        }

        // Keep the workstation fixed. Both side panels fit in the reserved margins.
        public static void Draw(GameManager gm, ref ItemStack held, float s)
        {
            // The largest crate fits in nine complete rows. Only the recipe browser
            // needs extra side space, so give the grid the full width when it is closed.
            var type = gm.Screen == UiScreen.Machine ? gm.ScreenEntity?.Type : null;
            bool wide = type == BlockType.GoldCrate;
            float width = wide ? GoldColumns * GoldPitch + 40 : 508;
            float h = wide ? 378 + 9 * GoldPitch : type == BlockType.BronzeCrate ? 846 : gm.Screen == UiScreen.CraftingTable4 ? 582 :
                type == BlockType.Quarry ? 666 : type == BlockType.GridMonitor ? 846 : 542;
            float sideSpace = wide && !ItemBook.Open ? 32 : 748;
            s = Mathf.Min(Screen.width / (width + sideSpace), Screen.height / Mathf.Max(766,h+32), 2.6f);
            Workshop.Begin(s);
            Styles(s);
            tooltip = null;
            var input = Event.current;
            var entity = gm.ScreenEntity;
            machine = gm.Screen == UiScreen.Machine && entity != null && Machines.Instance?.Get(entity.Pos) == entity ? entity : null;
            activeGrid = gm.Screen == UiScreen.CraftingTable ? grid3 : gm.Screen == UiScreen.CraftingTable4 ? grid4 : gm.Screen == UiScreen.Inventory ? grid2 : null;
            if (input.type == EventType.MouseDown) drag.Clear();
            if (gm.Screen == UiScreen.Machine && machine == null) { gm.SetInventoryOpen(false); return; }
            if (gm.Screen == UiScreen.RecipeBook) { text.normal.textColor=Color.white; DrawBook(gm, s); DrawTooltip(s); return; }

            bool quarry = machine?.Type == BlockType.Quarry;
            bool advanced = quarry || machine?.Type == BlockType.IndustrialBatteryBox ||
                machine?.Type == BlockType.IndustrialSolarPanel || machine?.Type == BlockType.Macerator ||
                machine?.Type == BlockType.GroundPump || machine?.Type == BlockType.Refinery ||
                machine?.Type == BlockType.FluidPump || machine?.Type == BlockType.GridMonitor ||
                machine?.Type == BlockType.AdvancedIndustrialBatteryBox || machine?.Type == BlockType.AdvancedIndustrialSolarPanel ||
                machine?.Type == BlockType.IndustrialElectricFurnace || machine?.Type == BlockType.IndustrialMacerator ||
                machine?.Type == BlockType.GasolineGenerator;   // industrial tier 2
            bool powered = machine != null && Machines.IsPowerBlock(machine.Type);
            var accent = advanced ? Hex(0x865131) : powered ? Moss : Copper;
            if (machine?.Type==BlockType.IronCrate) accent=Hex(0x6985a2);
            if (machine?.Type==BlockType.BronzeCrate) accent=Hex(0xc0773a);
            if (machine?.Type==BlockType.GoldCrate) accent=Hex(0xe9b33a);
            var shell = advanced ? Hex(0xa6b1b5) : powered ? Hex(0xbcc9ce) : Hex(0xd2d1c9);
            var r = new Rect(Mathf.Round((Screen.width-width*s)/2), Mathf.Round((Screen.height-h*s)/2),width*s,h*s);
            float invY=h-268;
            var backpack=At(r,(width-508)/2,invY,508,268);
            Fill(new Rect(0,0,Screen.width,Screen.height),new Color(.06f,.085f,.09f,.48f));
            if (wide)
            {
                // Join the full-width storage panel to the centered nine-column backpack.
                Panel(At(backpack,0,-10,508,278),shell,accent);
                Panel(At(r,0,0,width,invY),shell,accent);
                Fill(At(backpack,4,-10,500,18),shell);
            }
            else Panel(r,shell,accent);
            var header = At(r,8,10,width-16,48);
            Fill(header,advanced ? Hex(0x28383f) : powered ? Hex(0x32484e) : Hex(0x4a4640));
            string name = machine!=null ? ItemInfo.Name((ushort)machine.Type) :
                gm.Screen==UiScreen.CraftingTable4 ? "4x4 crafting table" : gm.Screen==UiScreen.CraftingTable ? "Crafting table" : "Inventory";
            if (machine!=null || gm.Screen==UiScreen.CraftingTable || gm.Screen==UiScreen.CraftingTable4)
                Icon(At(r,19,17,34,34),(ushort)(machine?.Type ?? (gm.Screen==UiScreen.CraftingTable4 ? BlockType.LargeCraftingTable : BlockType.CraftingTable)));
            else
                Icon(At(r,19,17,34,34),(ushort)BlockType.Crate);
            Text(At(r,64,10,286,48),name,21,Ivory,-1,true);
            var toggle=At(r,width-138,15,122,38);
            if (Button(toggle,"",ItemBook.Open)) ItemBook.Toggle();
            Icon(At(toggle,8,4,30,30),(ushort)ItemId.RecipeBook);
            Text(At(toggle,41,0,74,38),"Recipes",15,ItemBook.Open?Gold:Ink,0,true);

            var top=At(r,20,69,width-40,invY-80);
            if (machine!=null) DrawMachine(gm,top,ref held,s);
            else DrawCrafting(gm,top,activeGrid,activeGrid==grid4?4:activeGrid==grid3?3:2,ref held,s);

            var inv=gm.Inventory;
            Fill(At(backpack,20,-2,468,1),Shadow);
            Fill(At(backpack,20,-1,468,1),Ivory);
            Text(At(backpack,20,1,132,28),"Backpack",16,Ink,-1,true);
            Text(At(backpack,152,1,240,28),"Shift + click to quick move",13,Muted,1);
            if (SortButton(At(backpack,404,2,84,26),"Sort backpack   /   Hotbar stays fixed"))
                ContainerOps.Run(new UiOp { Kind = UiOpKind.SortBackpack });
            for (int i=0; i<Inventory.Size; i++)
            {
                int row = i<9 ? 3 : (i-9)/9;
                var sr=At(backpack,21+i%9*52,31+row*52+(row==3?9:0),50,50);
                Slot(sr,inv.Slots,i,ref held,s,i==inv.Selected && i<9);
            }
            if (gm.Screen==UiScreen.Inventory && machine==null) DrawCharacter(gm,r,width,h,ref held,s);
            if (input.rawType==EventType.MouseUp && input.button==dragButton && drag.Count>0) ReleaseDrag(ref held);
            if (ItemBook.Open) ItemBook.Draw(r,gm,s,activeGrid);
            if (!held.IsEmpty)
            {
                var mp=input.mousePosition;
                DrawSlot(new Rect(mp.x-24*s,mp.y-24*s,48*s,48*s),held,false,s);
            }
            else DrawTooltip(s);
        }

        // ---- the character screen: worn armor and gear (Items/Armor.cs) ----------------------------------------

        static readonly string[] WornLabel = { "Head", "Torso", "Legs+feet", "Pack", "Watch" };
        static readonly string[] WornHint =
        {
            "helmets", "chestplates", "greaves (legs and feet)", "jetpack, battery pack or hoverpack", "wristwatch",
        };
        static readonly Vector2[] WornAt = { new Vector2(18,70), new Vector2(18,146), new Vector2(18,222), new Vector2(172,70), new Vector2(172,146) };

        /// <summary>The other players in the session and what each wears (names and item ids by slot). Empty when playing alone.</summary>
        public static System.Collections.Generic.List<(string name, ushort[] ids)> OtherPlayers()
        {
            var list = new System.Collections.Generic.List<(string, ushort[])>();
            if (NetServer.Instance != null)
                foreach (var p in NetServer.Instance.Players) if (p.Welcomed) list.Add((p.Name, Armor.Ids(p.Equip)));
            if (Net.IsClient && NetClient.Instance != null)
                foreach (var a in NetClient.Instance.Avatars) if (a != null) list.Add((a.DisplayName, a.Equip));
            return list;
        }

        static void FigurePart(Rect pr, float x, float y, float w, float h, Color c)
        {
            Fill(At(pr,x-2,y-2,w+4,h+4),Edge);
            Fill(At(pr,x,y,w,h),c);
        }

        static void DrawCharacter(GameManager gm, Rect r, float width, float h, ref ItemStack held, float s)
        {
            var eq = worn;
            if (eq == null) return;
            var pr = At(r,width+14,0,240,h);   // beside the inventory (the recipe browser is on the other side)
            Panel(pr,Hex(0xbcc9ce),Hex(0x6985a2));
            Fill(At(pr,8,10,224,48),Hex(0x32484e));
            Text(At(pr,18,10,204,48),"Character",21,Ivory,-1,true);

            // A simple player: the worn pieces colour it (this preview is the only place the armor shows; the 3D player is unchanged).
            Color Tint(int slot, Color plain) => eq[slot].IsEmpty ? plain : ItemInfo.Colour(eq[slot].id);
            FigurePart(pr,100,72,40,40,Tint((int)EquipSlot.Head,Hex(0xd9a77c)));
            FigurePart(pr,96,114,48,66,Tint((int)EquipSlot.Torso,Hex(0x4a7a9b)));
            FigurePart(pr,80,114,14,60,Tint((int)EquipSlot.Torso,Hex(0x4a7a9b)));
            FigurePart(pr,146,114,14,60,Tint((int)EquipSlot.Torso,Hex(0x4a7a9b)));
            FigurePart(pr,100,180,19,70,Tint((int)EquipSlot.Legs,Hex(0x3c4a8c)));
            FigurePart(pr,121,180,19,70,Tint((int)EquipSlot.Legs,Hex(0x3c4a8c)));
            if (eq[(int)EquipSlot.Head].IsEmpty) { Fill(At(pr,107,86,5,5),Hex(0x202c30)); Fill(At(pr,128,86,5,5),Hex(0x202c30)); }

            for (int i=0; i<Armor.SlotCount; i++)
            {
                var sr = At(pr,WornAt[i].x,WornAt[i].y,50,50);
                Slot(sr,eq,i,ref held,s);
                Text(At(pr,WornAt[i].x-6,WornAt[i].y+51,62,14),WornLabel[i],10,Muted,0,true);
                if (eq[i].IsEmpty && sr.Contains(Event.current.mousePosition))
                    tooltip = Armor.SlotName((EquipSlot)i) + ": " + WornHint[i];
            }

            int total = Armor.TotalDefence(eq), cut = Armor.ReductionPercent(eq), cap = ArmorSettings.MaxReductionPercent;
            Text(At(pr,18,286,204,24),"Defence  " + total,18,Ink,-1,true);
            Text(At(pr,18,310,204,20),"Damage taken  " + (100-cut) + " %",15,Ink,-1);
            Text(At(pr,18,330,204,18),"At most " + cap + " % is taken off" + (total >= cap ? "  (reached)" : ""),12,Muted,-1);
            string packText = Packs.Describe(eq[(int)EquipSlot.Pack], out float packLeft);
            if (packText != null)
            {
                Text(At(pr,18,348,204,18),packText,12,Ink,-1,true);
                Fill(At(pr,18,366,204,5),Edge);
                Fill(At(pr,19,367,202*Mathf.Clamp01(packLeft),3),Hex(0xe0a423));
            }

            Fill(At(pr,16,378,208,1),Shadow);
            Text(At(pr,18,382,204,22),"Other players",15,Ink,-1,true);
            var others = OtherPlayers();
            if (others.Count == 0) Text(At(pr,18,406,204,20),"Nobody else is here",13,Muted,-1);
            for (int n=0; n<others.Count && n<3; n++)
            {
                float y = 404 + n*36;
                Text(At(pr,18,y,204,16),others[n].name,13,Ink,-1,true);
                for (int k=0; k<Armor.SlotCount; k++)
                {
                    var mr = At(pr,18+k*40,y+16,34,18);
                    Fill(mr,Hex(0x909a9d));
                    ushort id = others[n].ids[k];
                    if (id != 0)
                    {
                        Icon(new Rect(mr.x+mr.width/2-mr.height/2,mr.y,mr.height,mr.height),id);
                        if (mr.Contains(Event.current.mousePosition)) tooltip = others[n].name + ": " + ItemInfo.Name(id);
                    }
                }
            }
        }

        static void DrawTooltip(float s)
        {
            if (string.IsNullOrEmpty(tooltip)) return;
            var mp=Event.current.mousePosition;
            var size=text.CalcSize(new GUIContent(tooltip));
            float w=Mathf.Min(Screen.width-8,size.x+22*s), h=size.y+12*s;
            var tr=new Rect(Mathf.Clamp(mp.x+15*s,4,Screen.width-w-4),
                mp.y+h+20*s<Screen.height ? mp.y+14*s : mp.y-h-8*s,w,h);
            Fill(tr,Hex(0x161e23));
            Fill(Inset(tr,2),Dark);
            Text(tr,tooltip,14,Ivory);
        }

        static void DrawCrafting(GameManager gm, Rect top, ItemStack[] grid, int size, ref ItemStack held, float s)
        {
            Text(At(top,0,0,220,23),size==2?"Hand crafting":size==4?"Large workbench":"Workbench",16,Ink,-1,true);
            Text(At(top,248,0,218,23),size==2?"2 × 2":size==4?"4 × 4":"3 × 3",14,Muted,1,true);
            // The 4 x 4 panel is 40 taller (Draw), so its grid and result sit 8 lower than the others'.
            float dy=size==4?8:0;
            float gx=234-size*26-67, gy=109+dy-size*26;
            for (int i=0; i<size*size; i++)
                Slot(At(top,gx+i%size*52,gy+i/size*52,50,50),grid,i,ref held,s);
            float end=gx+size*52;
            Arrow(At(top,end+18,90+dy,42,36));
            var recipe=Recipes.Match(grid,size);
            var output=recipe==null ? default : ItemStack.Of(recipe.Output,recipe.Count);
            var orect=At(top,end+80,76+dy,64,64);
            DrawSlot(orect,output,false,s);
            Text(At(top,end+62,141+dy,100,23),"Result",14,Muted);
            var e=Event.current;
            if (recipe != null && e.type == EventType.MouseDown && e.button <= 1 && orect.Contains(e.mousePosition))
            {
                // Crafting sound and the little food it costs happen in ContainerOps (for whoever crafts).
                ContainerOps.Run(new UiOp { Kind = UiOpKind.Craft, Extra = size, Shift = e.shift && e.button == 0 });
                e.Use();
            }
        }

        static bool SortButton(Rect rect, string hint)
        {
            if (rect.Contains(Event.current.mousePosition)) Hint(hint);
            return Button(rect,"Sort",false,drag.Count==0);
        }

        static void DrawCrate(BlockEntity crate, Rect area, ref ItemStack held, float s)
        {
            var slots = crate.Slots;
            bool wide = crate.Type==BlockType.GoldCrate;
            int columns = wide ? GoldColumns : 9;
            int pitch = wide ? GoldPitch : 52;
            var deposit=At(area,columns*pitch-216,1,124,27);
            if (deposit.Contains(Event.current.mousePosition)) Hint("Deposit matching backpack items   /   Hotbar stays fixed");
            if (Button(deposit,"Quick Stack",false,drag.Count==0))
                ContainerOps.Run(new UiOp { Kind = UiOpKind.QuickStack });
            if (SortButton(At(area,columns*pitch-84,1,84,27),"Sort crate   /   Merge matching stacks"))
                ContainerOps.Run(new UiOp { Kind = UiOpKind.SortCrate });

            int used=0;
            foreach (var stack in slots) if (!stack.IsEmpty) used++;
            Text(At(area,1,1,242,29),$"Storage   {used} / {slots.Length} slots",15,Ink,-1,true);
            float y = slots.Length==9 ? 57 : 36;
            for (int i=0;i<slots.Length;i++)
                Slot(At(area,1+i%columns*pitch,y+i/columns*pitch,pitch-2,pitch-2),slots,i,ref held,s);
        }

        // ---- power: a machine's own power, and the grid monitor (Machines/GridMonitor.cs) -------------------
        // The grid line (supply, demand, delivered) is only on the grid monitor; other power panels show their own power.

        static void OwnPower(BlockEntity m,Rect r)
        {
            float want=m.PowerWantW>0?m.PowerWantW:Machines.IsProcessor(m.Type)?Machines.ProcessW(m.Type):m.Type==BlockType.Refinery?IndustrialSettings.RefineryW:Machines.FurnaceDrawW(m.Type);
            Text(At(r,0,0,160,24),m.PowerWantW>0?$"Power in   {m.PowerW:0} W":"Power in   idle",14,Muted,-1);
            Meter(At(r,160,5,r.width/Workshop.Scale-160,14),m.PowerW/want);
        }

        static void GridLine(GridReport g,Rect r)
        {
            Fill(r,Dark);
            Text(At(r,11,0,92,34),"GRID",13,Green,-1,true);
            Text(At(r,60,0,397,34),$"Supply {g.supplyW:0} W    Demand {g.demandW:0} W    Delivered {g.deliveredW:0} W",14,Ivory,1);
        }

        const int MonitorRows=5;   // lines per section; past that the last line sums up the rest

        static void DrawGridMonitor(BlockEntity m,Rect top)
        {
            var g=Machines.Instance?.GridReportFor(m,true);
            if (g==null) { Fill(At(top,0,0,468,34),Dark); Text(At(top,0,0,468,34),"Waiting for the host's grid...",14,Ivory); return; }
            GridLine(g,At(top,0,0,468,34));
            if (!g.connected)
            {
                Text(At(top,0,44,468,24),"Not connected to any machine",16,Red,-1,true);
                Text(At(top,0,70,468,22),"Join it to generators, batteries and machines",14,Muted,-1);
                Text(At(top,0,92,468,22),"with copper wire to see their power.",14,Muted,-1);
                return;
            }
            Text(At(top,0,38,468,22),$"Wires carry up to {g.capacityW:0} W   /   the monitor only reads the grid",13,Muted,-1);
            float y=62;
            y=Section(top,y,"Production",$"{g.ProducedW:0} W",g.producers,e=>$"{e.w:0} / {e.wantW:0} W",
                e=>e.w<=0.5f?Muted:Ink);
            y=Section(top,y,"Storage",$"{g.HeldWh:0.#} / {g.HoldableWh:0} Wh",g.storage,
                e=>$"{e.wh:0.#} / {e.capacityWh:0} Wh"+(e.w>0.5f?$"   +{e.w:0} W":e.w<-0.5f?$"   -{-e.w:0} W":""),e=>Ink);
            Section(top,y,"Consumption",$"{g.UsedW:0} W",g.consumers,
                e=>e.wantW<=0.5f?"idle":e.w+0.5f<e.wantW?$"{e.w:0} W of {e.wantW:0} W":$"{e.w:0} W",e=>e.wantW<=0.5f?Muted:Ink);
        }

        static float Section(Rect top,float y,string title,string total,System.Collections.Generic.List<GridEntry> lines,
            System.Func<GridEntry,string> value,System.Func<GridEntry,Color> colour)
        {
            Fill(At(top,0,y,468,1),Shadow);
            Text(At(top,0,y+2,240,26),title,16,Ink,-1,true);
            Text(At(top,228,y+2,240,26),total,16,Moss,1,true);
            y+=30;
            if (lines.Count==0) { Text(At(top,30,y,438,21),"none",14,Muted,-1); return y+21+8; }
            int shown=lines.Count>MonitorRows?MonitorRows-1:lines.Count;
            for (int i=0;i<shown;i++)
            {
                var e=lines[i];
                Icon(At(top,4,y+1,19,19),e.type);
                string name=ItemInfo.Name(e.type)+(e.count>1?$"  x {e.count}":"");
                Text(At(top,30,y,220,21),name,14,colour(e),-1);
                Text(At(top,228,y,240,21),value(e),14,colour(e),1);
                y+=21;
            }
            if (shown<lines.Count)
            {
                int more=0; float w=0f, wh=0f;
                for (int i=shown;i<lines.Count;i++) { more+=lines[i].count; w+=lines[i].w; wh+=lines[i].wh; }
                bool batteries=lines[shown].capacityWh>0;
                Text(At(top,30,y,220,21),$"and {more} more",14,Muted,-1);
                Text(At(top,228,y,240,21),batteries?$"{wh:0.#} Wh":$"{w:0} W",14,Muted,1);
                y+=21;
            }
            return y+8;
        }

        static void DrawMachine(GameManager gm, Rect top, ref ItemStack held, float s)
        {
            var m=machine;
            if (gm.World.GetBlock(m.Pos.x,m.Pos.y,m.Pos.z)!=m.Type)
            {
                Text(top,"This block is gone.");
                return;
            }
            switch (m.Type)
            {
                case BlockType.Crate: case BlockType.IronCrate: case BlockType.BronzeCrate: case BlockType.GoldCrate:
                    DrawCrate(m,top,ref held,s);
                    break;
                case BlockType.ClayKiln:
                case BlockType.ElectricFurnace:
                case BlockType.IndustrialElectricFurnace:
                    bool electric=Machines.IsElectricFurnace(m.Type);
                    float speed=Machines.FurnaceSpeedOf(m.Type);
                    float time=electric?Machines.ElectricSmeltTime(m.Slots[0])/speed:Machines.SmeltTime(m.Slots[0]);
                    Text(At(top,6,6,80,22),"Input",14,Ink,0,true);
                    Text(At(top,382,6,80,22),"Output",14,Ink,0,true);
                    Slot(At(top,21,32,50,50),m.Slots,0,ref held,s);
                    Slot(At(top,397,32,50,50),m.Slots,electric?1:2,ref held,s);
                    float progress=Mathf.Clamp01(m.Progress/time);   // bars only: no progress or stored-heat text (Oliver, 20 Dec 2026)
                    Meter(At(top,101,47,215,18),progress,false);
                    Arrow(At(top,330,38,38,36));
                    if (electric)
                    {
                        Text(At(top,4,94,460,24),$"Rated draw   {Machines.FurnaceDrawW(m.Type):0} W   /   smelts {(PowerSettings.FurnaceSpeed*speed-1)*100:0}% faster",16,Moss,0,true);
                        OwnPower(m,At(top,21,118,426,24));
                    }
                    else
                    {
                        Text(At(top,6,94,80,22),"Fuel",14,Ink,0,true);
                        Slot(At(top,21,119,50,50),m.Slots,1,ref held,s);
                        Meter(At(top,101,138,267,13),m.FuelMax>0?m.Fuel/m.FuelMax:0,false);
                    }
                    break;
                case BlockType.Generator:
                case BlockType.GasolineGenerator:
                    float genW=Machines.GeneratorOutputW(m.Type);
                    Text(At(top,9,13,80,24),"Fuel",14,Ink,0,true);
                    Slot(At(top,24,44,50,50),m.Slots,0,ref held,s);
                    Text(At(top,110,15,338,28),$"Output   {(m.Fuel>0?genW:0):0} / {genW:0} W",17,Ink,-1,true);
                    Meter(At(top,110,51,329,20),m.Fuel>0?1:0);
                    Text(At(top,110,80,329,22),$"Fuel remaining   {Mathf.Max(0,m.Fuel):0.0} s",14,Muted,-1);
                    Meter(At(top,110,109,329,10),m.FuelMax>0?m.Fuel/m.FuelMax:0,false);
                    Text(At(top,110,124,338,22),m.Type==BlockType.GasolineGenerator ? $"Burns gasoline only   /   1 gasoline = {IndustrialSettings.GasolineSeconds:0} s" :
                        $"Electric furnace speed   +{(PowerSettings.FurnaceSpeed-1)*100:0}%",14,Moss,-1);
                    break;
                case BlockType.Grinder:
                case BlockType.Macerator:
                case BlockType.IndustrialMacerator:
                case BlockType.IngotSmasher:
                {
                    // Machines/Processing.cs. The grinder is turned by its crank; the other two run on power.
                    bool grinder=m.Type==BlockType.Grinder;
                    float done=grinder?m.Progress/Machines.GrindClicks:m.Progress/Machines.ProcessSeconds(m.Type);
                    Text(At(top,6,6,80,22),"Input",14,Ink,0,true);
                    Text(At(top,382,6,80,22),"Output",14,Ink,0,true);
                    Slot(At(top,21,32,50,50),m.Slots,0,ref held,s);
                    Slot(At(top,397,32,50,50),m.Slots,1,ref held,s);
                    Meter(At(top,101,47,215,18),Mathf.Clamp01(done),false);
                    Arrow(At(top,330,38,38,36));
                    if (grinder)
                    {
                        bool fitted=gm.World.GetBlock(m.Pos.x,m.Pos.y+1,m.Pos.z)==BlockType.Crank;
                        Icon(At(top,23,110,46,46),(ushort)BlockType.Crank);
                        Text(At(top,95,105,365,25),fitted?"Right-click the crank to grind":"Fit a crank on top of the grinder",15,fitted?Moss:Red,-1,true);
                        Text(At(top,95,132,365,24),$"Ingot or coal to dust   /   {Machines.GrindClicks} clicks per item",14,Muted,-1);
                    }
                    else
                    {
                        string yieldText=m.Type==BlockType.IndustrialMacerator ? $"1 ore to {IndustrialSettings.IndustrialMaceratorDust} dust" :
                            m.Type==BlockType.Macerator ? $"1 ore to {PowerSettings.MaceratorDust} dust" :
                            $"1 ingot to {PowerSettings.SmasherPlates} plate";
                        Text(At(top,4,94,460,24),$"{yieldText}   /   {Machines.ProcessSeconds(m.Type):0.#} s at {Machines.ProcessW(m.Type):0} W",14,Moss,0,true);
                        OwnPower(m,At(top,21,118,426,24));
                    }
                    break;
                }
                case BlockType.BatteryBox:
                case BlockType.IndustrialBatteryBox:
                case BlockType.AdvancedIndustrialBatteryBox:
                    float boxWh=Machines.CapacityWh(m.Type);
                    Text(At(top,0,8,106,23),"Charge tool",14,Ink,0,true);
                    Slot(At(top,26,38,54,54),m.Slots,0,ref held,s);
                    Text(At(top,120,7,335,28),"Stored energy",16,Ink,-1,true);
                    Text(At(top,120,7,335,28),$"{m.Energy:0.##} / {boxWh:0} Wh",16,Moss,1,true);
                    Meter(At(top,120,42,335,25),m.Energy/boxWh);
                    Text(At(top,120,73,335,25),$"Charge / discharge limit   {Machines.RateW(m.Type):0} W",14,Muted,-1);
                    Text(At(top,14,142,441,24),m.PowerW>0.05f?$"Charging   {m.PowerW:0} W":m.PowerW<-0.05f?$"Discharging   {-m.PowerW:0} W":"Idle",14,Moss,-1,true);
                    int capacity=ItemInfo.CapacityWh(m.Slots[0].id);
                    if (capacity>0)
                    {
                        Text(At(top,14,108,236,24),$"Tool   {m.Slots[0].ChargeWh:0.##} / {capacity} Wh",14,Moss,-1,true);
                        Meter(At(top,251,112,204,14),m.Slots[0].ChargeWh/capacity);
                    }
                    break;
                case BlockType.SolarPanel:
                case BlockType.IndustrialSolarPanel:
                case BlockType.AdvancedIndustrialSolarPanel:
                    Icon(At(top,23,26,80,80),(ushort)m.Type);
                    Text(At(top,122,22,330,30),$"Peak generation   {Machines.PeakSolarW(m.Type):0} W",18,Ink,-1,true);
                    Text(At(top,122,60,330,30),"Output varies with daylight and cloud cover.",14,Muted,-1);
                    Text(At(top,122,91,330,22),$"Generating now   {m.PowerW:0} W",14,Moss,-1,true);
                    Meter(At(top,122,118,330,14),m.PowerW/Machines.PeakSolarW(m.Type));
                    break;
                case BlockType.ItemPump:
                case BlockType.FluidPump:
                case BlockType.FluidTank:
                case BlockType.GroundPump:   // tier 2 pump (Machines/GroundPump.cs)
                case BlockType.ChunkTotem:   // chunk totem screen (Machines/ChunkTotem.cs)
                    TransportUI.Draw(m,At(top,0,5,468,144),s,text);
                    break;
                case BlockType.Refinery:
                {
                    // Oil in from the waterproof pipes, gasoline out (Machines/Industrial.cs).
                    Text(At(top,6,4,300,22),$"Oil   {Mathf.RoundToInt(m.FluidAmount):N0} / {Tier2Settings.RefineryLitres:N0} L",14,Ink,-1,true);
                    Text(At(top,382,6,80,22),"Gasoline",14,Ink,0,true);
                    Meter(At(top,21,34,280,18),Mathf.Clamp01(m.FluidAmount/Tier2Settings.RefineryLitres),false);
                    Arrow(At(top,315,34,38,36));
                    Slot(At(top,397,32,50,50),m.Slots,0,ref held,s);
                    Meter(At(top,21,62,280,12),Mathf.Clamp01(m.Progress/IndustrialSettings.RefinerySeconds),false);
                    Text(At(top,4,90,460,24),$"{IndustrialSettings.RefineryOilPerBatch:0} L oil to {IndustrialSettings.RefineryGasolinePerBatch} gasoline   /   {IndustrialSettings.RefinerySeconds:0.#} s at {IndustrialSettings.RefineryW:0} W",14,Moss,0,true);
                    OwnPower(m,At(top,21,118,426,24));
                    string state=Machines.CanRefine(m)?"Refining":m.Fluid!=BlockType.Oil||m.FluidAmount<IndustrialSettings.RefineryOilPerBatch?"Needs oil from waterproof pipes":"Take the gasoline out: the output is full";
                    Text(At(top,4,146,460,22),state,14,Muted,0);
                    break;
                }
                case BlockType.GridMonitor:
                    DrawGridMonitor(m,top);
                    break;
                case BlockType.Quarry:
                    var q=m.Quarry;
                    if(q==null) { Text(top,"Missing survey"); break; }
                    if(!q.Complete && Button(At(top,352,0,116,32),!q.Started?"Start":q.Paused?"Resume":"Pause",true))
                        ContainerOps.Run(new UiOp { Kind = UiOpKind.QuarryButton });
                    var target=q.Target;
                    string status=q.Complete?"Complete":q.Paused?"Paused":q.Status;
                    Text(At(top,1,0,340,31),status,17,Ink,-1,true);
                    Text(At(top,1,34,466,23),$"Tier {Quarry.MiningTier}   /   Depth {Mathf.Max(0,q.StartY-q.Layer)}   /   Mined {q.Mined}   /   Up to {q.RemainingEstimate} left",14,Muted,-1);
                    Text(At(top,1,57,466,23),$"Target   {target.x}, {target.y}, {target.z}      Survey   {q.Fraction:P1}",14,Ink,-1,true);
                    Meter(At(top,1,83,466,10),q.Fraction,false);
                    Text(At(top,1,97,466,23),$"Input {q.InputW:0} W     Available {q.AvailableW:0} W     Required {Quarry.Watts:0} W",14,Ink,-1);
                    Text(At(top,1,121,286,23),$"Buffer   {m.Energy:0.##} / {Quarry.BufferWh:0} Wh",14,Moss,-1,true);
                    Meter(At(top,260,126,207,14),m.Energy/Quarry.BufferWh);
                    Text(At(top,1,146,466,20),"Output only",13,Muted,-1,true);
                    for(int i=0;i<m.Slots.Length;i++)
                        Slot(At(top,1+i%9*52,168+i/9*52,50,50),m.Slots,i,ref held,s);
                    break;
            }
        }

        // ---- recipe book ---------------------------------------------------------------------

        static readonly string[] Tabs = { "Tier 0", "Tier 1", "Tier 2", "Tier 3" };   // a recipe's Tier picks its tab (tier 3: Items/Recipes.cs)

        /// <summary>Dev mode: clicking an entry puts it straight into the inventory (left 1, right 10, shift = full stack).</summary>
        static void DevTake(ushort id, Rect r)
        {
            var e = Event.current;
            if (e.type != EventType.MouseDown || !r.Contains(e.mousePosition)) return;
            var gm = GameManager.Instance;
            if (gm == null || !gm.Player.DevMode) return;
            int max = ItemInfo.MaxStackOf(id);
            int n = e.shift ? max : (e.button == 1 ? Mathf.Min(10, max) : 1);
            ContainerOps.Run(new UiOp { Kind = UiOpKind.DevTake, Extra = id, Index = n });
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
                // A recipe for the 4x4 table is drawn 4 x 4 in the same space (smaller slots).
                int n = rec.Width > 3 || rec.Height > 3 ? 4 : 3;
                float cellSize = slot * 3f / n;
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        var st = default(ItemStack);
                        if (y < rec.Height && x < rec.Width && rec.Pattern[y][x] != '.') st = ItemStack.Of(rec.Key[rec.Pattern[y][x]]);
                        DrawSlot(new Rect(gx + x * cellSize, gy + y * cellSize, cellSize - 2f * s, cellSize - 2f * s), st, false, s);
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
            string where = rec.FitsInInventory ? "inventory or crafting table" : rec.Width > 3 || rec.Height > 3 ? "4x4 crafting table" : "crafting table";
            string how = rec.Pattern == null ? "any order" : "this shape";
            GUI.Label(new Rect(ox + slot + 14f * s, gy, cell.xMax - ox - slot - 18f * s, cell.height - 12f * s),
                $"<b>{ItemInfo.Name(rec.Output)}</b>{(rec.Count > 1 ? " x" + rec.Count : "")}\n{where}, {how}", text);
        }
    }
}
