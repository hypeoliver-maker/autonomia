using UnityEngine;
using static Autonomia.Workshop;

namespace Autonomia
{
    /// <summary>The screens of the tier 3 update: automatic crafting tables, the research table, server racks and the power armor workbench.</summary>
    public static partial class ContainerUI
    {
        /// <summary>How tall a panel of this block is, or 0: the usual height.</summary>
        static float DeepHeight(BlockType t)
        {
            int size = DeepItems.AutoSize(t);
            if (size > 0) return 380 + size * 52 + 34;
            switch (t)
            {
                case BlockType.ResearchTable: return 380 + 62 + Research.Projects.Length * 42;
                case BlockType.ArmorWorkbench: return 380 + 74 + 7 * 46;
                default: return 0;
            }
        }

        static void DrawAutoTable(BlockEntity m, Rect top, ref ItemStack held, float s)
        {
            int size = DeepItems.AutoSize(m.Type), last = size * size;
            var recipe = Machines.AutoRecipe(m);
            float gx = 4;
            for (int i = 0; i < last; i++)
            {
                var r = At(top, gx + i % size * 52, i / size * 52, 50, 50);
                Slot(r, m.Slots, i, ref held, s);
                if (recipe == null || m.Filter[i] == 0 || !m.Slots[i].IsEmpty) continue;
                var keep = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, 0.30f);   // what belongs here
                Icon(Inset(r, 7), (ushort)m.Filter[i]);
                GUI.color = keep;
                if (r.Contains(Event.current.mousePosition)) Hint(ItemInfo.Name((ushort)m.Filter[i]) + "\nPipes bring it here, or put it in yourself");
            }
            float x = gx + size * 52 + 12, wide = 466 - x, mid = size * 26 - 40;
            var made = At(top, x + wide / 2 + 12, mid, 60, 60);
            Slot(made, m.Slots, last, ref held, s);
            MachineFace.Picture(At(top, x + wide / 2 - 72, mid - 4, 72, 68), PanelArt.Cog, m.Progress / Machines.AutoSeconds(m.Type), m.PowerW > 0f);
            var laid = recipe;
            if (laid == null)
            {
                var grid = new ItemStack[last];
                System.Array.Copy(m.Slots, grid, last);
                laid = Recipes.Match(grid, size);
            }
            if (laid != null && m.Slots[last].IsEmpty)
            {
                var keep = GUI.color; GUI.color = new Color(1f, 1f, 1f, 0.35f);
                Icon(Inset(made, 8), laid.Output); GUI.color = keep;
            }
            TextToFit(At(top, x, mid + 62, wide, 20), laid == null ? "" : (laid.Count > 1 ? laid.Count + " x " : "") + ItemInfo.Name(laid.Output), 14, Ink, 0, true);
            var button = At(top, x + wide / 2 - 52, mid + 86, 104, 28);
            if (recipe == null)
            {
                if (button.Contains(Event.current.mousePosition)) Hint("Makes this over and over\nOr click a recipe in the item panel and press Craft");
                if (Button(button, "Start", true, laid != null)) ContainerOps.Run(new UiOp { Kind = UiOpKind.AutoButton, Extra = -1 });
            }
            else if (Button(button, "Clear")) ContainerOps.Run(new UiOp { Kind = UiOpKind.AutoButton, Index = 1 });
            MachineFace.Power(m, At(top, 4, size * 52 + 8, 462, 24));
            bool locked = recipe != null && !Research.Allows(recipe.Output);
            if (locked) TextToFit(At(top, x - 8, mid - 34, wide + 16, 22), "Needs research: " + Research.Needs(recipe.Output).Name, 13, Red, 0, true);
            else if (recipe != null && !Machines.CanAutoCraft(m) && !m.Slots[last].IsEmpty && m.Slots[last].count >= ItemInfo.MaxStackOf(m.Slots[last].id)) MachineFace.Stuck(made, "Full: take it out");
        }

        static void DrawResearch(BlockEntity m, Rect top, ref ItemStack held, float s)
        {
            Slot(At(top, 4, 2, 50, 50), m.Slots, 0, ref held, s);
            Slot(At(top, 58, 2, 50, 50), m.Slots, 1, ref held, s);
            for (int i = 0; i < 2; i++)
            {
                if (!m.Slots[i].IsEmpty) continue;
                var r = At(top, 4 + i * 54, 2, 50, 50);
                var id = (ushort)(i == 0 ? ItemId.DataCartridge : ItemId.AdvancedCartridge);
                var keep = GUI.color; GUI.color = new Color(1f, 1f, 1f, 0.25f); Icon(Inset(r, 7), id); GUI.color = keep;
                if (r.Contains(Event.current.mousePosition)) Hint(ItemInfo.Name(id) + (i == 0 ? "\nFor power armor" : "\nFor everything in tier 3"));
            }
            float speed = Machines.Instance != null ? Machines.Instance.ResearchSpeed(m, out int racks) : (racks = 0);
            var now = Research.Current;
            string doing = now == null ? "Pick something to research" : !Research.Wants(m.Slots) ? "Needs " + ItemInfo.Name((ushort)now.Cartridge).ToLowerInvariant() + "s" : m.PowerW <= 0f && !m.Running ? "Needs power" : "Researching";
            TextToFit(At(top, 122, 2, 344, 22), doing, 16, doing == "Researching" || now == null ? Ink : Red, -1, true);
            Icon(At(top, 122, 27, 24, 24), (ushort)BlockType.ServerRack);
            Text(At(top, 150, 27, 40, 24), racks.ToString(), 15, Ink, -1, true);
            Icon(At(top, 196, 27, 24, 24), (ushort)ItemId.ProcessorBlade);
            Text(At(top, 224, 27, 90, 24), $"{speed:0.#}", 15, Ink, -1, true);
            if (At(top, 122, 27, 200, 24).Contains(Event.current.mousePosition)) Hint($"{racks} server racks on this wire\n{speed:0.#} calculations a second");
            for (int i = 0; i < Research.Projects.Length; i++)
            {
                var p = Research.Projects[i];
                var row = At(top, 2, 62 + i * 42, 464, 39);
                bool done = Research.Done(i), active = Research.Active == i;
                Glass.Box(row, active ? Glass.A(Glass.Cyan, .22f) : new Color(.52f, .80f, 1f, .07f), 7 * s);
                if (active) Glass.Ring(row, Glass.Cyan, Mathf.Max(1f, 1.6f * s), 7 * s);
                Icon(At(top, 8, 66 + i * 42, 31, 31), p.Icon);
                Text(At(top, 48, 62 + i * 42, 190, 22), p.Name, 15, Ink, -1, true);
                if (row.Contains(Event.current.mousePosition)) Hint(p.Name + "\n" + p.Does + "\nTakes " + p.Cartridges + " x " + ItemInfo.Name((ushort)p.Cartridge));
                if (done) { Text(At(top, 300, 62 + i * 42, 156, 39), "Done", 15, Moss, 1, true); continue; }
                MachineFace.Bar(At(top, 48, 85 + i * 42, 190, 8), Research.Share(i));
                Icon(At(top, 250, 71 + i * 42, 22, 22), (ushort)p.Cartridge);
                Text(At(top, 274, 62 + i * 42, 70, 39), $"{Research.Loaded(i)} / {p.Cartridges}", 14, Muted, -1, true);
                if (Button(At(top, 350, 67 + i * 42, 108, 29), active ? "Stop" : Research.WorkOf(i) > 0f ? "Go on" : "Research", active))
                    ContainerOps.Run(new UiOp { Kind = UiOpKind.ResearchPick, Index = active ? -1 : i });
            }
        }

        static void DrawRack(BlockEntity m, Rect top, ref ItemStack held, float s)
        {
            float work = Machines.RackWork(m, out float watts);
            for (int i = 0; i < m.Slots.Length; i++)
            {
                var r = At(top, 4 + i * 56, 44, 52, 52);
                Slot(r, m.Slots, i, ref held, s);
                if (!m.Slots[i].IsEmpty) continue;
                var keep = GUI.color; GUI.color = new Color(1f, 1f, 1f, 0.25f); Icon(Inset(r, 8), (ushort)ItemId.ProcessorBlade); GUI.color = keep;
                if (r.Contains(Event.current.mousePosition)) Hint($"Processor blade: {DeepSettings.BladeWork:0.#} calculation a second, {DeepSettings.BladeW:0} W\nSilver processor: {DeepSettings.SilverWork:0.#} a second, {DeepSettings.SilverW:0} W");
            }
            var chip = MachineFace.Picture(At(top, 244, 4, 136, 134), PanelArt.Processor, m.Running ? 1f : 0f, m.Running);
            Text(At(top, 384, 40, 82, 38), $"{work:0.#}", 27, m.Running ? Ink : Muted, 0, true);
            Text(At(top, 384, 76, 82, 20), "a second", 13, Muted);
            if (chip.Contains(Event.current.mousePosition)) Hint(m.Running ? "Working on the research" : "Rests until a research table on the same wire has something to do");
            MachineFace.Power(At(top, 4, 156, 462, 26), m.PowerW, watts, m.PowerWantW > 0f);
        }

        static void DrawArmorBench(BlockEntity m, Rect top, ref ItemStack held, float s)
        {
            Slot(At(top, 4, 2, 56, 56), m.Slots, 0, ref held, s);
            var piece = m.Slots[0];
            if (piece.IsEmpty)
            {
                var keep = GUI.color; GUI.color = new Color(1f, 1f, 1f, 0.25f); Icon(At(top, 12, 10, 40, 40), (ushort)ItemId.PowerChestplate); GUI.color = keep;
                if (At(top, 4, 2, 56, 56).Contains(Event.current.mousePosition)) Hint("Put it here to upgrade it");
                Text(At(top, 74, 2, 390, 56), "Power armor or power claw", 15, Muted, -1);
                return;
            }
            int capacity = ItemInfo.CapacityWh(piece);
            Text(At(top, 74, 0, 390, 24), ItemInfo.Name(piece.id), 17, Ink, -1, true);
            string what = PowerSuit.IsArmor(piece.id) ? $"Defence {PowerSuit.Defence(piece)}" : $"Damage {PowerSuit.Damage(piece, true)}   /   specials on {PowerSuit.SpecialsOn(piece)} of {PowerSuit.ClawFits}";
            Text(At(top, 74, 22, 390, 20), what + $"   /   {piece.ChargeWh:0} of {capacity} Wh", 13, Muted, -1);
            MachineFace.Bar(At(top, 74, 46, 390, 8), piece.ChargeWh / Mathf.Max(1, capacity));
            var bag = GameManager.Instance.Inventory;
            bool dev = GameManager.Instance.Player.DevMode;
            var all = PowerSuit.Upgrades(piece.id);
            for (int i = 0; i < all.Length; i++)
            {
                var u = all[i];
                int level = PowerSuit.Level(piece, i);
                float y = 68 + i * 46;
                var row = At(top, 2, y, 464, 43);
                Glass.Box(row, new Color(.52f, .80f, 1f, level > 0 ? .13f : .06f), 7 * s);
                if (row.Contains(Event.current.mousePosition)) Hint(u.Name + "\n" + u.Does);
                Text(At(top, 12, y + 1, 150, 22), u.Name, 14, Ink, -1, true);
                for (int k = 0; k < u.Max; k++) Fill(At(top, 12 + k * 17, y + 27, 14, 7), k < level ? Moss : Shadow);   // the level, as little blocks
                if (u.Special && level > 0)
                {
                    bool on = PowerSuit.On(piece, i);
                    if (Button(At(top, 112, y + 8, 48, 27), on ? "On" : "Off", on, on || PowerSuit.SpecialsOn(piece) < PowerSuit.ClawFits, 13))
                        ContainerOps.Run(new UiOp { Kind = UiOpKind.ModuleSwitch, Index = i });
                }
                if (level >= u.Max) { continue; }
                var cost = u.Costs[level];
                for (int k = 0; k < cost.Length; k++)
                {
                    int have = bag.CountOf(cost[k].id);
                    var at = At(top, 168 + k * 66, y + 7, 28, 28);
                    Icon(at, cost[k].id);
                    Text(At(top, 197 + k * 66, y + 7, 38, 28), cost[k].n.ToString(), 14, have >= cost[k].n ? Moss : Red, -1, true);
                    if (at.Contains(Event.current.mousePosition)) { Hint($"{ItemInfo.Name(cost[k].id)}   {have} / {cost[k].n}"); ItemBook.Hover(cost[k].id); }
                }
                if (Button(At(top, 372, y + 7, 86, 29), level == 0 ? "Install" : "Upgrade", false, dev || PowerSuit.CanPay(bag, cost), 14))
                    ContainerOps.Run(new UiOp { Kind = UiOpKind.ModuleBuy, Index = i });
            }
        }
    }
}
