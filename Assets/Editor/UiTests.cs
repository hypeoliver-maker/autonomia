using System;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Autonomia.EditorTools
{
    /// <summary>
    /// The recipe book's two quick actions, through the same ContainerOps the panels and the network use:
    /// Shift+click crafts one straight from the backpack, Ctrl+click puts all the material there is into the grid.
    /// Run with the editor closed: -batchmode -nographics -executeMethod Autonomia.EditorTools.UiTests.Run
    /// </summary>
    public static class UiTests
    {
        static readonly StringBuilder report = new StringBuilder();
        static int passed, failed;

        public static void Run()
        {
            if (!Application.isBatchMode || Application.isPlaying) throw new InvalidOperationException("Batch mode only");
            bool ok = false;
            try
            {
                passed = failed = 0;
                report.Clear();
                Verify();
                ok = failed == 0;
                Debug.Log("[UiTests] " + passed + " passed, " + failed + " failed\n" + report);
                Debug.Log(ok ? "[UiTests] PASSED" : "[UiTests] FAILED");
            }
            catch (Exception ex) { Debug.LogError("[UiTests] crashed: " + ex); }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        static void Check(bool ok, string name, string measured)
        {
            if (ok) passed++; else failed++;
            report.Append(ok ? "  PASS  " : "  FAIL  ").Append(name).Append("   [").Append(measured).Append("]\n");
        }

        static int Index(Func<Recipe, bool> pick) => Recipes.All.IndexOf(Recipes.All.First(pick));

        static PlayerState Player(UiScreen screen) => new PlayerState(false) { Screen = screen };

        static void Craft(PlayerState p, int recipe, int size) =>
            ContainerOps.Apply(p, new UiOp { Kind = UiOpKind.CraftRecipe, Extra = recipe, Index = size }, false);

        static void Fill(PlayerState p, int recipe, int size, bool all) =>
            ContainerOps.Apply(p, new UiOp { Kind = UiOpKind.FillRecipe, Extra = recipe, Index = size, Shift = all }, false);

        static int InGrid(ItemStack[] grid, ushort id) => grid.Where(s => s.id == id).Sum(s => s.count);

        static void Verify()
        {
            // The machine pictures: only letters that mean something, and nearly every machine with power has one (UI/PanelArt.cs).
            foreach (var (name, art) in PanelArt.All) Check(art.Sound && art.Squares >= 20 && art.W <= 40 && art.H <= 20, "picture: " + name, art.W + " x " + art.H + ", " + art.Squares + " squares");
            foreach (BlockType t in Enum.GetValues(typeof(BlockType)))
                if (Machines.IsElectricFurnace(t) || Machines.IsProcessor(t) || Machines.IsBattery(t) || Machines.IsSolar(t) || Machines.IsRefinery(t) || Machines.IsExtractor(t) || Machines.GeneratorOutputW(t) > PowerSettings.GeneratorW || Quarry.IsController(t))
                    Check(PanelArt.Of(t) != null, "its screen has a picture", t.ToString());
            ushort log = (ushort)BlockType.Log, planks = (ushort)BlockType.Planks, saw = (ushort)ItemId.FlintSaw, flint = (ushort)ItemId.FlintKnifeHead,
                stick = (ushort)ItemId.Stick, table = (ushort)BlockType.CraftingTable;
            int planksRecipe = Index(r => r.Output == planks && r.Ingredients != null && r.Ingredients.Contains(log));
            var sawRec = Recipes.All.First(r => r.Output == saw);
            int sawRecipe = Recipes.All.IndexOf(sawRec);

            // ---- Shift+click: one craft from the backpack ---------------------------------------------
            {
                var p = Player(UiScreen.Inventory);
                p.Inventory.Add(BlockType.Log, 3);
                p.Inventory.Add(ItemId.FlintSaw, 1);
                Craft(p, planksRecipe, 2);
                var tool = p.Inventory.Slots.First(s => s.id == saw);
                Check(p.Inventory.CountOf(planks) == 4 && p.Inventory.CountOf(log) == 2 && tool.wear == 1 && p.Grid2.All(s => s.IsEmpty),
                    "shift-click crafts once from the backpack: a log gone, 4 planks, the saw worn by one and back, the grid empty",
                    p.Inventory.CountOf(planks) + " planks, " + p.Inventory.CountOf(log) + " logs, saw wear " + tool.wear);

                var none = Player(UiScreen.Inventory);
                none.Inventory.Add(BlockType.Log, 3);
                Craft(none, planksRecipe, 2);
                Check(none.Inventory.CountOf(planks) == 0 && none.Inventory.CountOf(log) == 3 && none.Grid2.All(s => s.IsEmpty),
                    "without the saw nothing is made and nothing moves", none.Inventory.CountOf(log) + " logs kept");

                var full = Player(UiScreen.Inventory);
                full.Inventory.Add(BlockType.Log, 2);
                full.Inventory.Add(ItemId.FlintSaw, 1);
                for (int i = 0; i < Inventory.Size; i++) if (full.Inventory.Slots[i].IsEmpty) full.Inventory.Slots[i] = ItemStack.Of(ItemId.IronSword, 1);
                Craft(full, planksRecipe, 2);
                Check(full.Inventory.CountOf(planks) == 0 && full.Inventory.CountOf(log) == 2,
                    "with no room for the result nothing is used up", full.Inventory.CountOf(log) + " logs kept");

                var closed = Player(UiScreen.Machine);
                closed.Inventory.Add(BlockType.Log, 3);
                closed.Inventory.Add(ItemId.FlintSaw, 1);
                Craft(closed, planksRecipe, 2);
                Check(closed.Inventory.CountOf(planks) == 0, "no crafting without the inventory or a table open", "machine screen");
            }

            // ---- Ctrl+click: all the material into the grid ---------------------------------------------
            {
                var p = Player(UiScreen.CraftingTable);
                p.Inventory.Add(BlockType.Log, 40);
                p.Inventory.Add(ItemId.FlintSaw, 1);
                Fill(p, planksRecipe, 3, true);
                Check(InGrid(p.Grid3, log) == 40 && InGrid(p.Grid3, saw) == 1 && p.Inventory.CountOf(log) == 0,
                    "ctrl-click puts all the logs in the grid and the one saw", InGrid(p.Grid3, log) + " logs in the grid");
                ContainerOps.Apply(p, new UiOp { Kind = UiOpKind.Craft, Extra = 3, Shift = true }, false);
                int made = p.Inventory.CountOf(planks) + InGrid(p.Grid3, planks);
                Check(made > 4, "shift-click on the result then mass produces", made + " planks");

                var one = Player(UiScreen.CraftingTable);
                one.Inventory.Add(BlockType.Log, 40);
                one.Inventory.Add(ItemId.FlintSaw, 1);
                Fill(one, planksRecipe, 3, false);
                Check(InGrid(one.Grid3, log) == 1, "a plain fill still puts one set", InGrid(one.Grid3, log) + " log");

                // A shaped recipe: the same number in every slot, the rest stays in the backpack.
                var s = Player(UiScreen.CraftingTable);
                s.Inventory.Add(ItemId.FlintKnifeHead, 10);
                s.Inventory.Add(ItemId.Stick, 3);
                Fill(s, sawRecipe, 3, true);
                var heads = s.Grid3.Where(x => x.id == flint).Select(x => x.count).ToArray();
                Check(heads.Length == 2 && heads.All(c => c == 3) && InGrid(s.Grid3, stick) == 3 && s.Inventory.CountOf(flint) == 4,
                    "a shaped recipe gets equal sets, limited by the scarcest material", heads.Length + " slots of " + (heads.Length > 0 ? heads[0] : 0) + ", " + s.Inventory.CountOf(flint) + " left");

                var missing = Player(UiScreen.CraftingTable);
                missing.Inventory.Add(ItemId.FlintKnifeHead, 10);
                Fill(missing, sawRecipe, 3, true);
                Check(missing.Grid3.All(x => x.IsEmpty) && missing.Inventory.CountOf(flint) == 10, "with a material missing nothing moves", "grid empty");

                var tables = Player(UiScreen.CraftingTable);
                tables.Inventory.Add(BlockType.Planks, 99);
                tables.Inventory.Add(ItemId.FlintSaw, 1);   
                int tableRecipe = Index(r => r.Output == table);
                Fill(tables, tableRecipe, 3, true);
                int perSlot = tables.Grid3.Where(x => !x.IsEmpty).Select(x => x.count).DefaultIfEmpty(0).Max();
                int total = InGrid(tables.Grid3, planks) + tables.Inventory.CountOf(planks);
                Check(perSlot > 1 && total == 99, "filling never makes or loses material", perSlot + " in a slot, " + total + " planks in all");
            }

            // ---- the book still lists everything ------------------------------------------------------
            {
                var all = ItemBook.Catalogue();
                Check(all.Contains(planks) && all.Contains((ushort)ItemId.IronChestplate) && all.Contains((ushort)ItemId.Jetpack),
                    "the recipe book lists blocks, armor and packs", all.Count + " entries");
            }
        }
    }
}
