using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Autonomia
{
    public enum UiOpKind : byte
    {
        HotbarSwap = 1, QuickMove, Gather, SlotClick, DragRelease, Craft, SortBackpack, QuickStack, SortCrate,
        DevTake, DevKit, ReturnItems, PumpInterval, TotemToggle, QuarryButton, SetScreen, FillRecipe,
        CraftRecipe,
        PipeSetting, Trade,
        ResearchPick, AutoButton, ModuleBuy, ModuleSwitch,   // DeepDark/
        // new kinds go last: the byte goes over the network
    }

    /// <summary>Which slot array an operation touches, for the player doing it.</summary>
    public enum SlotArea : byte { Bag, Grid2, Grid3, Machine, Grid4, Equip, Upgrade, Grid5 }   // new areas go last: the byte goes over the network

    /// <summary>One thing done in a panel: click a slot, craft, sort, quick stack, change a pump's speed...</summary>
    public struct UiOp
    {
        public UiOpKind Kind;
        public SlotArea Area;
        public int Index, Button, Extra;
        public bool Shift;
        public float Value;
        public List<(SlotArea area, int index)> Targets;   // DragRelease

        public void Write(BinaryWriter w)
        {
            w.Write((byte)Kind); w.Write((byte)Area); w.Write(Index); w.Write(Button); w.Write(Extra); w.Write(Shift); w.Write(Value);
            int n = Targets?.Count ?? 0;
            w.Write(n);
            for (int i = 0; i < n; i++) { w.Write((byte)Targets[i].area); w.Write(Targets[i].index); }
        }

        public static UiOp Read(BinaryReader r)
        {
            var op = new UiOp
            {
                Kind = (UiOpKind)r.ReadByte(), Area = (SlotArea)r.ReadByte(), Index = r.ReadInt32(), Button = r.ReadInt32(),
                Extra = r.ReadInt32(), Shift = r.ReadBoolean(), Value = r.ReadSingle(),
            };
            int n = Mathf.Clamp(r.ReadInt32(), 0, 128);
            if (n > 0)
            {
                op.Targets = new List<(SlotArea, int)>(n);
                for (int i = 0; i < n; i++) op.Targets.Add(((SlotArea)r.ReadByte(), r.ReadInt32()));
            }
            return op;
        }
    }

    /// <summary>
    /// Every change a panel makes to slots goes through here, for whichever player does it. In single player and on the
    /// host it simply happens. On a joined friend's game it happens at once on the local copy (so the panel feels instant)
    /// and is sent to the host, which does the same thing to the real inventory and machine and sends the result back.
    /// </summary>
    public static class ContainerOps
    {
        /// <summary>The local player does op (from the panel code).</summary>
        public static void Run(UiOp op)
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            if (Net.IsClient)
            {
                Apply(gm.Local, op, true);
                NetClient.SendUi(op);
            }
            else Apply(gm.Local, op, false);
        }

        /// <summary>The panel a player has open, as the host sees it (local player: the GameManager's screen).</summary>
        static BlockEntity MachineOf(PlayerState p)
        {
            var gm = GameManager.Instance;
            if (p.IsLocal)
            {
                var e = gm.ScreenEntity;
                return gm.Screen == UiScreen.Machine && e != null && Machines.Instance?.Get(e.Pos) == e ? e : null;
            }
            if (p.Screen != UiScreen.Machine || Machines.Instance == null) return null;
            if (Vector3.Distance(p.Eye, p.OpenEntity + Vector3.one * 0.5f) > BlockInteraction.Reach + 4f) return null;   // walked away
            return Machines.Instance.Get(p.OpenEntity);
        }

        static UiScreen ScreenOf(PlayerState p) => p.IsLocal ? GameManager.Instance.Screen : p.Screen;

        static ItemStack[] ActiveGrid(PlayerState p)
        {
            var s = ScreenOf(p);
            return s == UiScreen.CraftingTable ? p.Grid3 : s == UiScreen.CraftingTable4 ? p.Grid4 : s == UiScreen.CraftingTable5 ? p.Grid5 : s == UiScreen.Inventory ? p.Grid2 : null;
        }

        static ItemStack[] Slots(PlayerState p, SlotArea a, BlockEntity machine)
        {
            switch (a)
            {
                case SlotArea.Bag: return p.Inventory.Slots;
                case SlotArea.Grid2: return p.Grid2;
                case SlotArea.Grid3: return p.Grid3;
                case SlotArea.Grid4: return p.Grid4;
                case SlotArea.Grid5: return p.Grid5;
                case SlotArea.Equip: return p.Equip;
                case SlotArea.Upgrade: return machine?.Runes;
                default: return machine?.Slots;
            }
        }

        static bool Valid(ItemStack[] arr, int i) => arr != null && i >= 0 && i < arr.Length;

        /// <summary>Can this item go into slot i of this area? Machines have their own filters; worn slots take only their own kind.</summary>
        public static bool Accepts(SlotArea area, BlockEntity machine, int i, ushort id) =>
            area == SlotArea.Equip ? Armor.Accepts(i, id) : area == SlotArea.Upgrade ? machine != null && Runes.Fits(machine.Type, id) : Inventory.Accepts(area == SlotArea.Machine ? machine : null, i, id);

        /// <summary>Does op for player p. predict: a client's own copy (no food, sound only, no messages).</summary>
        public static void Apply(PlayerState p, UiOp op, bool predict)
        {
            var gm = GameManager.Instance;
            var machine = MachineOf(p);
            var bag = p.Inventory;
            var arr = Slots(p, op.Area, machine);
            var owner = op.Area == SlotArea.Machine ? machine : null;
            bool dev = p.IsLocal ? gm.Player.DevMode : p.DevMode;

            switch (op.Kind)
            {
                case UiOpKind.HotbarSwap:
                {
                    int hot = op.Extra;
                    if (!Valid(arr, op.Index) || hot < 0 || hot >= Inventory.HotbarSize || hot == Inventory.BookSlot || op.Area == SlotArea.Upgrade && bag.Slots[hot].count > 1) return;
                    if (Inventory.Locked(owner, op.Index)) { PutInLocked(owner, op.Index, ref bag.Slots[hot], int.MaxValue); break; }
                    if (bag.Slots[hot].IsEmpty || Accepts(op.Area, machine, op.Index, bag.Slots[hot].id))
                        (arr[op.Index], bag.Slots[hot]) = (bag.Slots[hot], arr[op.Index]);
                    break;
                }
                case UiOpKind.QuickMove:
                    if (op.Area == SlotArea.Equip) { if (Valid(arr, op.Index)) Unequip(p, op.Index); }
                    else if (Valid(arr, op.Index) && arr == bag.Slots && Packs.Refuel(ref p.Equip[(int)EquipSlot.Pack], ref bag.Slots[op.Index], int.MaxValue)) { }   // gasoline into a worn jetpack
                    else if (Valid(arr, op.Index) && arr == bag.Slots && Equip(p, op.Index)) { }
                    else if (Valid(arr, op.Index) && arr == bag.Slots && Machines.PutRune(machine, ref bag.Slots[op.Index])) { }
                    else if (op.Area == SlotArea.Upgrade) { if (Valid(arr, op.Index)) bag.QuickMove(arr, op.Index, null); }
                    else if (Valid(arr, op.Index)) bag.QuickMove(arr, op.Index, machine);
                    break;
                case UiOpKind.Gather:
                    Gather(bag.Slots, 0, ref p.Held);
                    Gather(ActiveGrid(p), 0, ref p.Held);
                    Gather(machine?.Slots, machine != null && Machines.IsAutoFarm(machine.Type) ? Machines.SeedSlots : 0, ref p.Held);
                    break;
                case UiOpKind.SlotClick:
                    if (!Valid(arr, op.Index) || (arr == bag.Slots && op.Index == Inventory.BookSlot)) return;
                    if (Inventory.Locked(owner, op.Index)) { PutInLocked(owner, op.Index, ref p.Held, op.Button == 1 ? 1 : int.MaxValue); break; }
                    // Gasoline on the cursor and a jetpack on the back: click the back slot to pour it in (right click: one).
                    if (op.Area == SlotArea.Equip && op.Index == (int)EquipSlot.Pack && p.Held.id == (ushort)ItemId.Gasoline)
                    {
                        Packs.Refuel(ref p.Equip[op.Index], ref p.Held, op.Button == 1 ? 1 : int.MaxValue);
                        return;
                    }
                    if (op.Area == SlotArea.Upgrade) { Machines.ClickRune(machine, op.Index, ref p.Held); break; }
                    if (op.Area == SlotArea.Equip && op.Button == 1) return;   // worn gear is one item: no splitting
                    if (p.Held.IsEmpty || Accepts(op.Area, machine, op.Index, p.Held.id)) Inventory.SlotClick(arr, op.Index, ref p.Held, op.Button);
                    break;
                case UiOpKind.DragRelease:
                {
                    if (op.Targets == null || op.Targets.Count == 0) return;
                    if (op.Targets.Count == 1)
                    {
                        var t = op.Targets[0];
                        var a = Slots(p, t.area, machine);
                        if (t.area == SlotArea.Machine && Inventory.Locked(machine, t.index)) { PutInLocked(machine, t.index, ref p.Held, op.Button == 1 ? 1 : int.MaxValue); break; }
                        if (t.area == SlotArea.Equip && t.index == (int)EquipSlot.Pack && p.Held.id == (ushort)ItemId.Gasoline)
                        {
                            Packs.Refuel(ref p.Equip[t.index], ref p.Held, op.Button == 1 ? 1 : int.MaxValue);
                            break;
                        }
                        if (t.area == SlotArea.Upgrade) { Machines.ClickRune(machine, t.index, ref p.Held); break; }
                        if (Valid(a, t.index) && Accepts(t.area, machine, t.index, p.Held.id))
                            Inventory.SlotClick(a, t.index, ref p.Held, op.Button);
                        break;
                    }
                    int share = op.Button == 1 ? 1 : p.Held.count / op.Targets.Count;
                    foreach (var t in op.Targets)
                    {
                        var a = Slots(p, t.area, machine);
                        if (!Valid(a, t.index) || !Accepts(t.area, machine, t.index, p.Held.id)) continue;
                        if (t.area == SlotArea.Upgrade) { if (a[t.index].IsEmpty) Inventory.Move(ref p.Held, ref a[t.index], 1); }
                        else Inventory.Move(ref p.Held, ref a[t.index], share);
                    }
                    break;
                }
                case UiOpKind.Craft:
                {
                    int size = Mathf.Clamp(op.Extra, 2, 5);
                    var grid = size == 5 ? p.Grid5 : size == 4 ? p.Grid4 : size == 3 ? p.Grid3 : p.Grid2;
                    var recipe = Recipes.Match(grid, size);
                    if (ActiveGrid(p) != grid || recipe == null) return;
                    if (!Known(p, recipe, dev, predict)) return;
                    int crafts = op.Shift ? Recipes.CraftAll(grid, size, bag) : Recipes.TryCraft(grid, size, ref p.Held) ? 1 : 0;
                    if (crafts == 0) return;
                    if (!predict) Lucky(p, recipe, crafts, !op.Shift);
                    if (predict || p.IsLocal) Sfx.Craft();
                    break;
                }
                case UiOpKind.SortBackpack: bag.SortBackpack(); break;
                case UiOpKind.QuickStack: if (machine != null && Crates.IsCrate(machine.Type)) bag.QuickStack(machine); break;
                case UiOpKind.SortCrate: if (machine != null && Crates.IsCrate(machine.Type)) Inventory.SortCrate(machine); break;
                case UiOpKind.DevTake:
                {
                    if (!dev) return;
                    ushort id = (ushort)op.Extra;
                    int n = Mathf.Clamp(op.Index, 1, Mathf.Max(1, ItemInfo.MaxStackOf(id)));
                    int left = bag.Add(ItemStack.Of(id, n));
                    if (!predict) Tell(p, left >= n ? "Inventory full" : "Took " + (n - left) + " x " + ItemInfo.Name(id));
                    break;
                }
                case UiOpKind.DevKit:
                    if (!dev) return;
                    bag.Add(ItemId.Cheeseburger, 64);
                    bag.Add(ItemId.QuantumDrill, 1);
                    bag.Add(BlockType.Grinder, 1);
                    bag.Add(BlockType.Crank, 1);
                    if (!predict) Tell(p, "Dev kit: 64 cheeseburgers and a quantum drill");
                    break;
                case UiOpKind.ReturnItems:
                    ReturnItems(p, predict);
                    break;
                case UiOpKind.PumpInterval:
                    if (machine != null && machine.Type == BlockType.ItemPump && System.Array.IndexOf(Machines.PumpIntervals, op.Value) >= 0)
                        machine.Interval = op.Value;
                    break;
                case UiOpKind.PipeSetting:
                    // Pipes and the item pump (Machines/PipeKinds.cs): index = what, extra = a number or slot, value = an item id.
                    // A friend's game guesses the simple changes at once; the others (a number, a turn) wait for the host's answer.
                    if (machine != null && Machines.Instance != null && (Machines.IsPipeEntity(machine.Type) || machine.Type == BlockType.ItemPump))
                    {
                        bool simple = op.Index == Machines.PipeFilter || op.Index == Machines.PipeMode;
                        if (predict && !simple) break;
                        if (!Machines.Instance.SetPipe(machine, op.Index, op.Extra, op.Value) && !predict && op.Index == Machines.PipeChannel)
                            Tell(p, "Number " + op.Extra + " already has two teleport pipes");
                    }
                    break;
                case UiOpKind.Trade:
                    // The last dwarf (Kingdom/TradePanel.cs). The host looks whether he is there; a friend's game buys at once and hears from the host.
                    if (!predict && !Craftsman.Near(p.IsLocal ? gm.Player.transform.position : p.Position, p.IsLocal ? 1f : 3f)) return;
                    if (TradePanel.Buy(bag, op.Index)) { if (predict || p.IsLocal) Sfx.Coins(); }
                    else if (!predict) Tell(p, bag.CountOf((ushort)ItemId.GoldCoin) < TradePanel.Price(Mathf.Clamp(op.Index, 0, 9)) ? "Not enough gold coins" : "Inventory full");
                    break;
                case UiOpKind.ResearchPick:
                    if (machine == null || machine.Type != BlockType.ResearchTable) return;
                    Research.Pick(op.Index);
                    if (!predict) NetServer.Instance?.SendResearch();
                    break;
                case UiOpKind.AutoButton:
                {
                    // Index 1: let go of the recipe. Else: make recipe Extra, or (-1) what is laid out. The host moves the items.
                    if (machine == null || DeepItems.AutoSize(machine.Type) == 0) return;
                    if (op.Index == 1) { Machines.AutoClear(machine); break; }
                    if (predict || op.Extra >= Recipes.All.Count) return;
                    if (!Machines.AutoStart(machine, op.Extra < 0 ? null : Recipes.All[op.Extra], bag)) Tell(p, op.Extra < 0 ? "That makes nothing" : "Too big for this table");
                    break;
                }
                case UiOpKind.ModuleBuy:
                    if (machine == null || machine.Type != BlockType.ArmorWorkbench) return;
                    if (PowerSuit.Buy(ref machine.Slots[0], op.Index, bag, dev)) { if (predict || p.IsLocal) Sfx.Craft(); }
                    else if (!predict) Tell(p, "Missing material");
                    break;
                case UiOpKind.ModuleSwitch:
                    if (machine == null || machine.Type != BlockType.ArmorWorkbench) return;
                    if (!PowerSuit.Switch(ref machine.Slots[0], op.Index) && !predict) Tell(p, "Only " + PowerSuit.ClawFits + " can be on at once");
                    break;
                case UiOpKind.TotemToggle:
                    if (machine != null && machine.Type == BlockType.ChunkTotem && Mathf.Abs(op.Index) <= 1 && Mathf.Abs(op.Extra) <= 1) Machines.ToggleChunk(machine, op.Index, op.Extra);
                    break;
                case UiOpKind.QuarryButton:
                {
                    var q = machine?.Quarry;
                    if (q == null || q.Complete) return;
                    q.Paused = q.Started && !q.Paused;
                    q.Started = true;
                    break;
                }
                case UiOpKind.FillRecipe:
                {
                    var grid = ActiveGrid(p);
                    if (grid == null || op.Extra < 0 || op.Extra >= Recipes.All.Count || op.Index * op.Index != grid.Length) return;
                    // Shift set: as much material as there is (Ctrl+click in the recipe book).
                    bool ok = op.Shift ? Recipes.FillMax(Recipes.All[op.Extra], grid, op.Index, bag) > 0 : Recipes.Fill(Recipes.All[op.Extra], grid, op.Index, bag);
                    if (!predict) Tell(p, ok ? "Grid filled" : "Make room for the previous ingredients");
                    break;
                }
                case UiOpKind.CraftRecipe:
                {
                    var grid = ActiveGrid(p);
                    if (grid == null || op.Extra < 0 || op.Extra >= Recipes.All.Count || op.Index * op.Index != grid.Length) return;
                    if (!Known(p, Recipes.All[op.Extra], dev, predict)) return;
                    if (!Recipes.CraftFromInventory(Recipes.All[op.Extra], grid, op.Index, bag)) return;
                    if (!predict) Lucky(p, Recipes.All[op.Extra], 1, false);
                    if (predict || p.IsLocal) Sfx.Craft();
                    break;
                }
                case UiOpKind.SetScreen:
                    // A client opened its own inventory or the recipe book (or closed a panel): the host needs to know
                    // which crafting grid it sees. Crafting tables and machines are opened by the host itself.
                    if (!p.IsLocal)
                    {
                        var s = (UiScreen)op.Extra;
                        if (s == UiScreen.Inventory || s == UiScreen.RecipeBook || s == UiScreen.Map || s == UiScreen.Trade || s == UiScreen.None) p.Screen = s;
                    }
                    break;
            }
        }

        /// <summary>
        /// The Engineer's own trait: now and then a craft comes out double (Classes/PlayerClass.cs). The host rolls for everyone.
        /// The extra piece goes to the hand if the craft did and there is room, else to the bag, else to the ground.
        /// </summary>
        static void Lucky(PlayerState p, Recipe recipe, int crafts, bool toHand)
        {
            int extra = Classes.LuckyCrafts(p.Class, recipe, crafts) * recipe.Count;
            if (extra <= 0) return;
            string what = ItemInfo.Name(recipe.Output);
            Tell(p, "Spare parts: " + extra + " extra " + what);
            int left = extra;
            if (toHand && p.Held.id == recipe.Output && !p.Held.IsEmpty)
            {
                int fits = Mathf.Clamp(ItemInfo.MaxStackOf(recipe.Output) - p.Held.count, 0, left);
                p.Held.count += fits; left -= fits;
            }
            for (int most = ItemInfo.MaxStackOf(recipe.Output); left > 0; left -= most)
            {
                var st = ItemStack.Of(recipe.Output, Mathf.Min(left, most));
                st.count = p.Inventory.Add(st);
                if (st.count > 0) DroppedItems.Spawn(st, p.IsLocal ? GameManager.Instance.Player.transform.position + Vector3.up : p.Position + Vector3.up);
            }
            if (p.IsLocal) Sfx.Lucky(); else NetServer.Instance?.SendSound(p, SfxId.MachineComplete);
        }

        /// <summary>A locked slot (the seeds of an automatic farming block) only ever gains items: no picking up, no swapping.</summary>
        static void PutInLocked(BlockEntity machine, int index, ref ItemStack from, int limit)
        {
            if (!from.IsEmpty && Inventory.Accepts(machine, index, from.id)) Inventory.Move(ref from, ref machine.Slots[index], limit);
        }

        /// <summary>Shift-click on a bag slot: a piece of armor or gear goes to its worn slot (swapping with what is there). False if it is not equipment.</summary>
        static bool Equip(PlayerState p, int bagIndex)
        {
            var item = p.Inventory.Slots[bagIndex];
            if (item.IsEmpty || !Armor.SlotOf(item.id, out var slot)) return false;
            int i = (int)slot;
            (p.Equip[i], p.Inventory.Slots[bagIndex]) = (item, p.Equip[i]);
            return true;
        }

        /// <summary>Shift-click on a worn slot: the item goes back into the bag (stays worn if the bag is full).</summary>
        static void Unequip(PlayerState p, int i)
        {
            var item = p.Equip[i];
            if (item.IsEmpty) return;
            int left = p.Inventory.Add(item);
            if (left == 0) p.Equip[i] = default;
        }

        static void Gather(ItemStack[] slots, int start, ref ItemStack held)
        {
            if (slots == null) return;
            for (int i = start; i < slots.Length; i++)
                Inventory.Move(ref slots[i], ref held, int.MaxValue);
        }

        /// <summary>Closing a panel: the cursor stack and both crafting grids go back into the inventory.</summary>
        static void ReturnItems(PlayerState p, bool predict)
        {
            var left = new List<ItemStack>();
            Back(ref p.Held);
            for (int i = 0; i < p.Grid2.Length; i++) Back(ref p.Grid2[i]);
            for (int i = 0; i < p.Grid3.Length; i++) Back(ref p.Grid3[i]);
            for (int i = 0; i < p.Grid4.Length; i++) Back(ref p.Grid4[i]);
            for (int i = 0; i < p.Grid5.Length; i++) Back(ref p.Grid5[i]);
            if (!p.IsLocal) p.Screen = UiScreen.None;
            // What does not fit lands at the player's feet (host only; the local player keeps the old "pending returns").
            if (left.Count > 0 && !predict && !p.IsLocal) DroppedItems.SpawnAll(left, p.Position + Vector3.up);

            void Back(ref ItemStack s)
            {
                if (s.IsEmpty) { s = default; return; }
                s.count = p.Inventory.Add(s);
                if (s.count > 0) left.Add(s);
                s = default;
            }
        }

        /// <summary>Has what this recipe makes been researched (DeepDark/Research.cs)? Says so if not.</summary>
        static bool Known(PlayerState p, Recipe recipe, bool dev, bool predict)
        {
            if (Research.Allows(recipe.Output, dev)) return true;
            if (!predict) Tell(p, "Needs research: " + Research.Needs(recipe.Output).Name);
            return false;
        }

        static void Tell(PlayerState p, string text)
        {
            if (p.IsLocal) GameManager.Instance.ShowToast(text);
            else NetServer.Instance?.SendToast(p, text);
        }
    }
}
