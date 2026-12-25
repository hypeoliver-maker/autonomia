using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Autonomia.EditorTools
{
    /// <summary>
    /// The item panel: panel IDs by material, tiers, what the panel lists, and opening tiers.
    /// Run with the editor closed: -batchmode -nographics -executeMethod Autonomia.EditorTools.ItemPanelTests.Run
    /// The log also gets the whole list (ID, tier, name), to read through.
    /// </summary>
    public static class ItemPanelTests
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
                Debug.Log("[ItemPanelTests] " + passed + " passed, " + failed + " failed\n" + report);
                Debug.Log(ok ? "[ItemPanelTests] PASSED" : "[ItemPanelTests] FAILED");
            }
            catch (Exception ex) { Debug.LogError("[ItemPanelTests] crashed: " + ex); }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        static void Check(bool ok, string name, string measured = "")
        {
            if (ok) passed++; else failed++;
            report.Append(ok ? "  PASS  " : "  FAIL  ").Append(name).Append("   [").Append(measured).Append("]\n");
        }

        static string Names(IEnumerable<ushort> ids) => string.Join(", ", ids.Take(30).Select(i => ItemInfo.Name(i)));

        static void Verify()
        {
            var all = ItemBook.Catalogue();

            // ---- panel IDs ------------------------------------------------------------------------------
            var entries = ItemCatalog.Materials.SelectMany(m => m.items.Select(ItemCatalog.IdOf)).ToList();
            var twice = entries.GroupBy(i => i).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
            Check(twice.Count == 0, "no item is in two material lists", Names(twice));
            var missing = all.Where(i => HomeBlocks.OfItem(i) == null && ItemCatalog.Number(i) >= ItemCatalog.Unlisted).ToList();
            Check(missing.Count == 0, "every item has a place in a material's list", Names(missing));
            var gone = entries.Where(i => !all.Contains(i)).ToList();
            Check(gone.Count == 0, "every list entry is an item the panel has", Names(gone));
            Check(ItemCatalog.Materials.All(m => m.start % ItemCatalog.BlockSize == 0 && m.items.Length <= ItemCatalog.BlockSize) &&
                  ItemCatalog.Materials.Select(m => m.start).Distinct().Count() == ItemCatalog.Materials.Length,
                  "each material has its own block of 100 IDs", ItemCatalog.Materials.Length + " materials");
            Check(ItemCatalog.Number((ushort)ItemId.IronIngot) / 100 == 1 && ItemCatalog.Number((ushort)ItemId.CopperIngot) / 100 == 2,
                  "iron is 100-199 and copper 200-299");
            Check(all.Zip(all.Skip(1), (a, b) => ItemCatalog.Number(a) < ItemCatalog.Number(b)).All(x => x), "the panel is in ID order", all.Count + " items");
            Check((int)BlockType.TitaniumCrate == 212 && (int)ItemId.RecipeBook == 256 && (int)ItemId.IronIngot == 271,
                  "the numbers saved in worlds are the old ones");

            // ---- tiers ----------------------------------------------------------------------------------
            var untiered = all.Where(i => !ItemCatalog.HasTier(i) && !ItemCatalog.DevOnly(i)).ToList();
            Check(untiered.Count == 0, "every item has a tier that something decides", Names(untiered));
            void Tier(int tier, params object[] items)
            {
                foreach (var o in items)
                {
                    ushort id = ItemCatalog.IdOf(o);
                    Check(ItemCatalog.TierOf(id) == tier, ItemInfo.Name(id) + " is tier " + tier, "tier " + ItemCatalog.TierOf(id));
                }
            }
            Tier(0, ItemId.FlintAxe, BlockType.ClayKiln, ItemId.IronIngot, ItemId.IronPickaxe, BlockType.Crate);
            Tier(1, BlockType.SoftStone, ItemId.CopperIngot, BlockType.Generator, ItemId.IndustrialDrill, BlockType.BatteryBox);
            Tier(2, BlockType.Stone, ItemId.GoldIngot, BlockType.Quarry, ItemId.Voltite, ItemId.VoltiteDrill, ItemId.ExplosiveCharge, BlockType.LithiumOre, ItemId.LithiumCell, BlockType.ResearchTable, BlockType.ServerRack, ItemId.PowerChestplate, BlockType.ArmorWorkbench);
            Tier(3, BlockType.HardStone, ItemId.TitaniumIngot, ItemId.DiamondDrill, BlockType.TitaniumCrate, ItemId.SilverIngot, ItemId.TungstenPlate, ItemId.PowerClaw, BlockType.Rocket, BlockType.TitaniumQuarry, BlockType.HugeCraftingTable, BlockType.AutoCraftingTable4);
            Tier(4, BlockType.MoonRock, BlockType.MoonDust, BlockType.PlatinumOre, ItemId.LuniteCrystal, ItemId.HeliumCell, ItemId.IridiumPlate, BlockType.AutoCraftingTable5);
            bool OfTheMoon(ushort i) => i == (ushort)BlockType.MoonRock || i == (ushort)BlockType.MoonDust || i >= (ushort)BlockType.PlatinumOre && i <= (ushort)BlockType.IridiumOre || i == (ushort)BlockType.AutoCraftingTable5 ||
                i >= (ushort)ItemId.PlatinumOreChunk && i <= (ushort)ItemId.IridiumPlate;
            Tier(1, BlockType.PolishedMarble, BlockType.MarbleBricks);
            Check(all.Where(i => ItemCatalog.TierOf(i) == 4).All(i => OfTheMoon(i) || HomeBlocks.OfItem(i) != null),
                  "only the moon's own things are tier 4", Names(all.Where(i => ItemCatalog.TierOf(i) == 4)));
            // Nobody may need a thing from a tier they have not reached to open the next one.
            Check(ItemCatalog.TierOf((ushort)ItemId.IronPickaxe) <= 0 && ItemCatalog.TierOf((ushort)ItemId.IndustrialDrill) <= 1 &&
                  ItemCatalog.TierOf((ushort)ItemId.VoltiteDrill) <= 2 && ItemCatalog.TierOf((ushort)BlockType.Rocket) <= 3,
                  "the key to each tier belongs to the tier before it");

            // ---- what the panel lists, and opening tiers --------------------------------------------------
            var save = new SaveData();
            TierProgress.Load(save);
            Check(TierProgress.Reached == 0, "a new world starts at tier 0", TierProgress.Reached.ToString());
            var mine = ItemBook.Listed(ItemBook.MyTier, "", false);
            Check(mine.Count > 0 && mine.All(i => ItemCatalog.TierOf(i) == 0), "My tier shows tier 0 only", mine.Count + " items");
            var every = ItemBook.Listed(ItemBook.AllTiers, "", false);
            Check(every.Count == all.Count(i => !ItemCatalog.DevOnly(i)), "All shows every item, locked ones too", every.Count.ToString());
            Check(ItemBook.Listed(ItemBook.FirstTier + 2, "", false).All(i => ItemCatalog.TierOf(i) == 2), "Tier 2 shows tier 2");
            Check(ItemBook.Listed(ItemBook.AllTiers, "titanium", false).Count == 0, "search does not find what is locked");
            Check(ItemBook.Listed(ItemBook.AllTiers, "titanium", true).Count > 10, "in dev mode it does");
            Check(ItemBook.Listed(ItemBook.FirstTier + 3, "planks", false).Contains((ushort)BlockType.Planks), "search looks through every opened tier, whatever the button says");

            TierProgress.Hear(2);
            Check(TierProgress.Reached == 2 && ItemBook.Listed(ItemBook.MyTier, "", false).All(i => ItemCatalog.TierOf(i) == 2), "a friend hears of tier 2 and My tier follows");
            TierProgress.Hear(1);
            Check(TierProgress.Reached == 2, "a tier never closes again");
            TierProgress.Store(save);
            TierProgress.Load(new SaveData());
            TierProgress.Load(save);
            Check(TierProgress.Reached == 2, "the opened tier is saved with the world", save.tierReached.ToString());

            Check(ItemCatalog.StoneTier((ushort)BlockType.SoftStone) == 1 && ItemCatalog.StoneTier((ushort)BlockType.Stone) == 2 &&
                  ItemCatalog.StoneTier((ushort)BlockType.HardStone) == 3 && ItemCatalog.StoneTier((ushort)BlockType.MoonRock) == 4 &&
                  ItemCatalog.StoneTier((ushort)BlockType.Dirt) == 0 && ItemCatalog.StoneTier((ushort)ItemId.IronIngot) == 0, "each tier's stone opens it");

            // ---- worlds from before ----------------------------------------------------------------------
            var old = new SaveData { items = new ItemStack[Inventory.Size] };
            old.items[3] = ItemStack.Of(ItemId.CopperIngot, 5);
            TierProgress.Load(old);
            Check(TierProgress.Reached == 1, "an old world with copper in the bag is at tier 1", TierProgress.Reached.ToString());
            old.machines = new[] { new EntitySave { type = (byte)BlockType.TitaniumFurnace } };
            TierProgress.Load(old);
            Check(TierProgress.Reached == 3, "an old world with a titanium furnace is at tier 3", TierProgress.Reached.ToString());
            var loot = new SaveData { machines = new[] { new EntitySave { type = (byte)BlockType.Crate, slots = new[] { ItemStack.Of(ItemId.TitaniumIngot, 1) } } } };
            TierProgress.Load(loot);
            Check(TierProgress.Reached == 0, "loot waiting in a plain crate opens nothing", TierProgress.Reached.ToString());

            // ---- the list, to read through ----------------------------------------------------------------
            var list = new StringBuilder("[ItemPanelTests] the panel\n");
            foreach (var id in all)
                if (HomeBlocks.OfItem(id) == null) list.Append(ItemCatalog.Number(id).ToString("0000")).Append("  tier ").Append(ItemCatalog.TierOf(id)).Append("  ").Append(ItemInfo.Name(id)).Append('\n');
            var pieces = all.Where(i => HomeBlocks.OfItem(i) != null).ToList();
            list.Append("building pieces by tier: ").Append(string.Join(", ", pieces.GroupBy(ItemCatalog.TierOf).OrderBy(g => g.Key).Select(g => "tier " + g.Key + ": " + g.Count())));
            list.Append("\nbuilding pieces without a way to know: ").Append(Names(pieces.Where(i => !ItemCatalog.HasTier(i))));
            Debug.Log(list.ToString());
        }
    }
}
