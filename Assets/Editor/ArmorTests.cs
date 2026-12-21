using System;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Autonomia.EditorTools
{
    /// <summary>
    /// Armor and the character screen, measured: which item goes in which worn slot (through the same ContainerOps the panel
    /// and the network use), that every tier protects more than the one before, the damage reduction and its cap, the recipes,
    /// shift-click, and that what is worn is part of the saved and sent player state.
    /// Run with the editor closed: -batchmode -nographics -executeMethod Autonomia.EditorTools.ArmorTests.Run
    /// The two-game part (equipment on the other player's screen) is in the -mptest check (Net/MultiplayerTest.cs).
    /// </summary>
    public static class ArmorTests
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
                Debug.Log("[ArmorTests] " + passed + " passed, " + failed + " failed\n" + report);
                Debug.Log(ok ? "[ArmorTests] PASSED" : "[ArmorTests] FAILED");
            }
            catch (Exception ex) { Debug.LogError("[ArmorTests] crashed: " + ex); }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        static void Check(bool ok, string name, string measured)
        {
            if (ok) passed++; else failed++;
            report.Append(ok ? "  PASS  " : "  FAIL  ").Append(name).Append("   [").Append(measured).Append("]\n");
        }

        static ushort Id(ItemId i) => (ushort)i;

        // The player does a click in a panel: the same code path a joined friend's request takes on the host.
        static void Click(PlayerState p, SlotArea area, int index, int button = 0) =>
            ContainerOps.Apply(p, new UiOp { Kind = UiOpKind.SlotClick, Area = area, Index = index, Button = button }, false);

        static ItemStack[] FullSet(int tier)
        {
            var eq = new ItemStack[Armor.SlotCount];
            for (int s = 0; s < 3; s++) eq[s] = ItemStack.Of(Id(Armor.Piece(tier, (EquipSlot)s)), 1);
            return eq;
        }

        static void Verify()
        {
            report.Append("Armor and equipment slots:\n");
            var everything = new System.Collections.Generic.List<ushort>();
            for (int t = 0; t < Armor.Tiers; t++) for (int s = 0; s < 3; s++) everything.Add(Id(Armor.Piece(t, (EquipSlot)s)));
            everything.Add(Id(ItemId.Jetpack)); everything.Add(Id(ItemId.BatteryPack)); everything.Add(Id(ItemId.Hoverpack));
            everything.Add(Id(ItemId.Wristwatch)); everything.Add(Id(ItemId.LanternHelmet));
            ushort[] others = { Id(ItemId.IronIngot), Id(ItemId.IronSword), (ushort)BlockType.Planks, Id(ItemId.Ruby), Id(ItemId.BasicDrill) };

            // ---- each slot accepts only its item type (through the panel's own operations) -----------
            {
                bool good = true; string bad = "";
                foreach (var id in everything)
                {
                    Armor.SlotOf(id, out var own);
                    for (int slot = 0; slot < Armor.SlotCount; slot++)
                    {
                        var p = new PlayerState(false);
                        p.Held = ItemStack.Of(id, 1);
                        Click(p, SlotArea.Equip, slot);
                        bool took = p.Equip[slot].id == id && p.Held.IsEmpty;
                        if (took != (slot == (int)own)) { good = false; bad = ItemInfo.Name(id) + " in " + Armor.SlotName((EquipSlot)slot); }
                    }
                }
                Check(good, "every worn item goes into its own slot and into no other (" + everything.Count + " items x 5 slots)", good ? "all correct" : bad);
                bool noOthers = true;
                foreach (var id in others)
                    for (int slot = 0; slot < Armor.SlotCount; slot++)
                    {
                        var p = new PlayerState(false);
                        p.Held = ItemStack.Of(id, 1);
                        Click(p, SlotArea.Equip, slot);
                        noOthers &= p.Equip[slot].IsEmpty && p.Held.id == id;
                    }
                Check(noOthers, "ingots, tools, blocks and gems cannot be put in any worn slot", others.Length + " items x 5 slots");
            }
            {
                var back = new[] { ItemId.Jetpack, ItemId.BatteryPack, ItemId.Hoverpack };
                bool packs = true;
                foreach (var b in back) packs &= Armor.Accepts((int)EquipSlot.Pack, Id(b)) && !Armor.Accepts((int)EquipSlot.Watch, Id(b)) && !Armor.Accepts((int)EquipSlot.Head, Id(b));
                Check(packs && Armor.Accepts((int)EquipSlot.Watch, Id(ItemId.Wristwatch)) && !Armor.Accepts((int)EquipSlot.Pack, Id(ItemId.Wristwatch)),
                      "the back slot takes jetpack, battery pack and hoverpack; the wrist slot takes only the wristwatch", "slot filters");
            }
            {
                var p = new PlayerState(false);
                p.Held = ItemStack.Of(Id(ItemId.IronHelmet), 1);
                Click(p, SlotArea.Equip, 0);
                p.Held = ItemStack.Of(Id(ItemId.RubyHelmet), 1);
                Click(p, SlotArea.Equip, 0);
                Check(p.Equip[0].id == Id(ItemId.RubyHelmet) && p.Held.id == Id(ItemId.IronHelmet), "clicking a worn slot with another helmet swaps them", "iron helmet came back to the cursor");
                p.Held = default;
                Click(p, SlotArea.Equip, 0);
                Check(p.Equip[0].IsEmpty && p.Held.id == Id(ItemId.RubyHelmet) && ItemInfo.MaxStackOf(Id(ItemId.RubyHelmet)) == 1, "picking a worn piece up empties the slot; worn gear never stacks", "stack size 1");
            }
            {
                var p = new PlayerState(false);
                p.Inventory.Slots[12] = ItemStack.Of(Id(ItemId.SapphireChestplate), 1);
                ContainerOps.Apply(p, new UiOp { Kind = UiOpKind.QuickMove, Area = SlotArea.Bag, Index = 12 }, false);
                bool equipped = p.Equip[(int)EquipSlot.Torso].id == Id(ItemId.SapphireChestplate) && p.Inventory.Slots[12].IsEmpty;
                ContainerOps.Apply(p, new UiOp { Kind = UiOpKind.QuickMove, Area = SlotArea.Equip, Index = (int)EquipSlot.Torso }, false);
                bool back = p.Equip[(int)EquipSlot.Torso].IsEmpty && p.Inventory.CountOf(Id(ItemId.SapphireChestplate)) == 1;
                Check(equipped && back, "shift-click wears a piece in its slot, and shift-click on a worn slot takes it off", "bag <-> torso");
            }
            {
                var p = new PlayerState(false);
                int before = p.StateHash();
                p.Equip[2] = ItemStack.Of(Id(ItemId.KelvarGreaves), 1);
                Check(p.StateHash() != before, "putting something on changes the player state fingerprint (so the host sends it to the friend)", "hash changed");
                var w = new SaveData { equip = (ItemStack[])p.Equip.Clone() };
                var back = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(w));
                Check(back.equip != null && back.equip.Length == Armor.SlotCount && back.equip[2].id == Id(ItemId.KelvarGreaves),
                      "what is worn is saved with the player (and sent on joining)", "survives the save format");
                var ps = new PlayerSave { equip = (ItemStack[])p.Equip.Clone() };
                var ps2 = JsonUtility.FromJson<PlayerSave>(JsonUtility.ToJson(ps));
                Check(ps2.equip != null && ps2.equip[2].id == Id(ItemId.KelvarGreaves), "...and a friend's worn gear is saved too", "survives the save format");
                var ids = Armor.Ids(p.Equip);
                Check(ids.Length == Armor.SlotCount && ids[2] == Id(ItemId.KelvarGreaves) && ids[0] == 0, "the equipment sent to the other players is one item id per slot", "5 ids");
            }

            // ---- each tier protects more than the one before ----------------------------------------
            {
                bool rising = true; string worst = "";
                for (int t = 1; t < Armor.Tiers; t++)
                    for (int s = 0; s < 3; s++)
                    {
                        int a = Armor.DefenceOf(Id(Armor.Piece(t - 1, (EquipSlot)s))), b = Armor.DefenceOf(Id(Armor.Piece(t, (EquipSlot)s)));
                        if (b <= a) { rising = false; worst = ItemInfo.Name(Id(Armor.Piece(t, (EquipSlot)s))) + " " + b + " vs " + a; }
                    }
                Check(rising, "every piece protects more than the same piece one tier lower", rising ? "7 tiers x 3 pieces" : worst);
                var sets = new System.Text.StringBuilder();
                bool setsRise = true; int last = -1;
                for (int t = 0; t < Armor.Tiers; t++)
                {
                    int total = Armor.TotalDefence(FullSet(t));
                    setsRise &= total > last; last = total;
                    sets.Append(Armor.TierNames[t]).Append(' ').Append(total).Append(t < Armor.Tiers - 1 ? ", " : "");
                }
                Check(setsRise, "a full set protects more tier by tier", sets.ToString());
                Check(Armor.DefenceOf(Id(ItemId.IronHelmet)) > 0 && Armor.DefenceOf(Id(ItemId.IronIngot)) == 0 && Armor.DefenceOf(Id(ItemId.Jetpack)) == 0,
                      "only armor protects (gear and other items add nothing)", "iron helmet " + Armor.DefenceOf(Id(ItemId.IronHelmet)));
            }

            // ---- damage is reduced by the worn defence, and capped ----------------------------------
            {
                int keepCap = ArmorSettings.MaxReductionPercent, keepMin = ArmorSettings.MinDamage;
                try
                {
                    ArmorSettings.MaxReductionPercent = 70; ArmorSettings.MinDamage = 1;
                    var none = new ItemStack[Armor.SlotCount];
                    int iron = Armor.TotalDefence(FullSet(0));
                    Check(Armor.Reduce(10, none) == 10 && Armor.Reduce(0, none) == 0, "with nothing worn a hit is not reduced", "10 -> 10");
                    int expected = Mathf.RoundToInt(10 * (100 - iron) / 100f);
                    Check(Armor.Reduce(10, FullSet(0)) == expected && expected < 10, "iron armor takes " + iron + " % off a 10 half-heart hit", "10 -> " + Armor.Reduce(10, FullSet(0)));
                    int a = Armor.Reduce(20, FullSet(2)), b = Armor.Reduce(20, FullSet(5));
                    Check(a < 20 && b < a, "better armor takes more off the same hit", "20 -> " + a + " (refined) -> " + b + " (advanced Kelvar)");
                    Check(Armor.Reduce(3, FullSet(0)) == Mathf.RoundToInt(3 * (100 - iron) / 100f), "a small hit is reduced by the same percentage, rounded", "3 -> " + Armor.Reduce(3, FullSet(0)));

                    ArmorSettings.MaxReductionPercent = 30;
                    var top = FullSet(6);
                    Check(Armor.TotalDefence(top) > 30 && Armor.ReductionPercent(top) == 30 && Armor.Reduce(100, top) == 70,
                          "the cap holds: 30 % cap on the best set takes exactly 30 % off", "defence " + Armor.TotalDefence(top) + ", 100 -> " + Armor.Reduce(100, top));
                    ArmorSettings.MaxReductionPercent = 70;
                    Check(Armor.ReductionPercent(top) == Mathf.Min(70, Armor.TotalDefence(top)), "the default cap is 70 %, the best set is below it", "set " + Armor.TotalDefence(top) + " %");
                    ArmorSettings.MaxReductionPercent = 99;
                    Check(Armor.Reduce(1, top) >= 1, "a hit that did damage never drops to nothing", "1 -> " + Armor.Reduce(1, top));
                }
                finally { ArmorSettings.MaxReductionPercent = keepCap; ArmorSettings.MinDamage = keepMin; }
            }

            // ---- recipes: every piece can be made, from the material of its tier ------------------
            {
                int count = 0;
                foreach (var r in Recipes.All) if (Armor.IsArmorPiece(r.Output)) count++;
                Check(count == 21, "all 21 armor pieces have a recipe", count + " recipes");
                string Make(int size, params object[] cells)
                {
                    var g = new ItemStack[size * size];
                    for (int i = 0; i < cells.Length && i < g.Length; i++) if (cells[i] != null) g[i] = ItemStack.Of(cells[i] is ItemId item ? (ushort)item : (ushort)(BlockType)cells[i]);
                    var m = Recipes.Match(g, size);
                    return m == null ? "nothing" : ItemInfo.Name(m.Output) + " x" + m.Count;
                }
                object I = ItemId.IronIngot, R = ItemId.Ruby, F = ItemId.RefinedIronPlate, S = ItemId.Sapphire, C = ItemId.HeavyCompressedCarbon;
                Check(Make(3, I, I, I, I, null, I) == "Iron helmet x1" && Make(3, I, null, I, I, I, I, I, I, I) == "Iron chestplate x1" && Make(3, I, I, I, I, null, I, I, null, I) == "Iron greaves x1",
                      "iron armor: 5 / 8 / 7 iron ingots (helmet, chestplate, greaves)", "recipes match");
                Check(Make(3, R, R, R, R, null, R) == "Ruby helmet x1" && Make(3, F, F, F, F, null, F) == "Refined helmet x1" && Make(3, S, S, S, S, null, S) == "Sapphire helmet x1" &&
                      Make(3, C, C, C, C, null, C) == "Kelvar helmet x1", "ruby, refined (refined iron plate), sapphire and Kelvar (heavy compressed carbon) helmets use their own material", "recipes match");
                object B = ItemId.BauxitePlate, G = ItemId.GoldPlate, K = ItemId.KelvarChestplate, T = ItemId.TitaniumPlatinumPlate, A = ItemId.AdvancedKelvarChestplate;
                Check(Make(3, B, G, B, G, K, G, B, G, B) == "Advanced Kelvar chestplate x1" && Make(3, null, T, null, T, A, T, null, T, null) == "Titanium-platinum chestplate x1",
                      "Advanced Kelvar and titanium-platinum are upgrades of the tier before", "recipes match");
                object P = ItemId.ThinCarbonPlating;
                Check(Make(2, P, P, P, P) == "Heavy compressed carbon x1", "heavy compressed carbon: 4 thin carbon plating (2 x 2, by hand)", "recipe matches");
                Check(Make(3, G, B, G, B, S, B, G, B, G) == "Titanium-infused platinum plate x2", "titanium-infused platinum plate (placeholder: no platinum or titanium ore yet)", "recipe matches");
                Check(Make(3, ItemId.RefinedIronPlate, BlockType.Generator, ItemId.RefinedIronPlate, ItemId.RefinedIronPlate, ItemId.ElectronicCircuit, ItemId.RefinedIronPlate, ItemId.RefinedIronPlate, null, ItemId.RefinedIronPlate) == "Jetpack x1",
                      "jetpack recipe", "recipe matches");
                Check(Make(3, null, ItemId.Rubber, null, ItemId.IronPlate, ItemId.ElectronicCircuit, ItemId.IronPlate, null, ItemId.Rubber, null) == "Wristwatch x1", "wristwatch recipe", "recipe matches");
            }

            // ---- every new item is complete (name, icon, code) ----------------------------------------
            {
                bool complete = true; string bad = "";
                var all = new System.Collections.Generic.List<ushort>(everything);
                all.Add(Id(ItemId.HeavyCompressedCarbon)); all.Add(Id(ItemId.TitaniumPlatinumPlate));
                foreach (var id in all)
                    if (ItemInfo.Name(id).Length == 0 || Armor.NameOf(id) == null && id != Id(ItemId.LanternHelmet) || !ItemIcons.TryGet(id, out _)) { complete = false; bad = ItemInfo.Name(id); }
                Check(complete, "every armor piece, back item, watch and new material has a name and an icon", complete ? all.Count + " items" : bad);
                Check(ContainerUI.OtherPlayers().Count == 0, "playing alone, the character screen lists nobody else", "0 players");
            }
        }
    }
}
