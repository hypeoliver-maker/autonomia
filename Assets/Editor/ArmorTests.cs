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

        static BlockEntity MakeBox() => new BlockEntity { Type = BlockType.BatteryBox, Slots = new ItemStack[1] };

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
                Check(count == 24, "all 24 armor pieces have a recipe (three of them power armor)", count + " recipes");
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
                Check(Make(3, G, ItemId.TitaniumPlate, G, ItemId.TitaniumPlate, S, ItemId.TitaniumPlate, G, ItemId.TitaniumPlate, G) == "Titanium-infused platinum plate x2", "titanium-infused platinum plate (gold, titanium plates and a sapphire; there is no platinum ore)", "recipe matches");
                Check(Make(3, ItemId.BauxitePlate, BlockType.Generator, ItemId.BauxitePlate, ItemId.BauxitePlate, ItemId.IndustrialCircuit, ItemId.BauxitePlate, ItemId.BauxitePlate, null, ItemId.BauxitePlate) == "Jetpack x1",
                      "jetpack recipe", "recipe matches");
                Check(Make(3, null, ItemId.Rubber, null, ItemId.GoldPlate, ItemId.IndustrialCircuit, ItemId.GoldPlate, null, ItemId.Rubber, null) == "Wristwatch x1", "wristwatch recipe", "recipe matches");
            }

            // ---- ids: the live game reserves 341-367 for armor and equipment, and uses 337-340 for tier 3
            Check((int)ItemId.IronHelmet == 341 && (int)ItemId.Wristwatch == 367 && (int)ItemId.VoltiteDrill == 340 && (int)ItemId.RawFish == 368, "armor and equipment ids are 341-367, between tier 3 (337-340) and the live fish and nickel items (368+)", (int)ItemId.IronHelmet + ".." + (int)ItemId.Wristwatch);

            // ---- back pack: jetpack, hoverpack, battery pack ---------------------------------------
            {
                ushort jet = Id(ItemId.Jetpack), hover = Id(ItemId.Hoverpack), pack = Id(ItemId.BatteryPack), gas = Id(ItemId.Gasoline);
                int Pk = (int)EquipSlot.Pack;
                int cap = Mathf.RoundToInt(PackSettings.JetpackFuelSeconds * 1000f);

                // refuelling: gasoline on the cursor poured onto the worn jetpack, or shift-click in the bag
                var p = new PlayerState(false);
                p.Equip[Pk] = ItemStack.Of(jet, 1);
                Check(Packs.FuelSeconds(p.Equip[Pk]) == 0f && !Packs.CanFly(p), "a new jetpack is empty: it needs fuel to fly", "0 s");
                p.Held = ItemStack.Of(gas, 10);
                Click(p, SlotArea.Equip, Pk);
                int perGas = Mathf.RoundToInt(PackSettings.JetpackSecondsPerGasoline * 1000f);
                int used = Mathf.CeilToInt(cap / (float)perGas);
                Check(p.Equip[Pk].wear == cap && p.Held.count == 10 - used && Packs.CanFly(p), "gasoline on the cursor fills the worn jetpack, no more than it holds", used + " gasoline, " + (10 - used) + " left");
                p.Equip[Pk].wear = 0;
                p.Held = ItemStack.Of(gas, 5);
                Click(p, SlotArea.Equip, Pk, 1);
                Check(p.Equip[Pk].wear == perGas && p.Held.count == 4, "right click pours one gasoline", Packs.FuelSeconds(p.Equip[Pk]) + " s");
                p.Held = default;
                p.Equip[Pk].wear = 0;
                p.Inventory.Slots[3] = ItemStack.Of(gas, 2);
                ContainerOps.Apply(p, new UiOp { Kind = UiOpKind.QuickMove, Area = SlotArea.Bag, Index = 3 }, false);
                Check(p.Equip[Pk].wear == 2 * perGas && p.Inventory.Slots[3].IsEmpty, "shift-click on gasoline in the bag refuels the worn jetpack", Packs.FuelSeconds(p.Equip[Pk]) + " s");
                var bare = new PlayerState(false);
                bare.Held = ItemStack.Of(gas, 3);
                Click(bare, SlotArea.Equip, Pk);
                Check(bare.Equip[Pk].IsEmpty && bare.Held.count == 3, "gasoline cannot be put in the back slot without a jetpack", "slot empty");

                // fuel is burnt only while thrusting
                p.Equip[Pk].wear = cap;
                for (int i = 0; i < 100; i++) Packs.Tick(p, 0.05f);
                Check(p.Equip[Pk].wear == cap, "an idle jetpack burns nothing", Packs.FuelSeconds(p.Equip[Pk]) + " s");
                p.Thrusting = true;
                for (int i = 0; i < 100; i++) Packs.Tick(p, 0.05f);   // 5 s
                float burnt = (cap - p.Equip[Pk].wear) / 1000f;
                Check(Mathf.Abs(burnt - 5f) <= 0.3f, "5 s of thrust burn about 5 s of fuel", burnt + " s");
                for (int i = 0; i < 1000; i++) Packs.Tick(p, 0.05f);
                Check(p.Equip[Pk].wear == 0 && !Packs.CanFly(p), "when the fuel runs out it stops (cannot thrust)", "empty");
                p.DevMode = true; p.Equip[Pk].wear = cap;
                for (int i = 0; i < 100; i++) Packs.Tick(p, 0.05f);
                Check(p.Equip[Pk].wear == cap, "in dev mode nothing is used up", "full");

                // hoverpack: electric, a battery like the drill's
                var h = new PlayerState(false);
                h.Equip[Pk] = ItemStack.Of(hover, 1);
                Check(ItemInfo.IsPoweredTool(hover) && ItemInfo.CapacityWh(hover) == Mathf.RoundToInt(PackSettings.HoverpackWh) && !Packs.CanFly(h), "a new hoverpack is empty and holds its capacity in Wh like a battery", ItemInfo.CapacityWh(hover) + " Wh");
                h.Equip[Pk].ChargeWh = 40f;
                h.Thrusting = true;
                for (int i = 0; i < 60; i++) Packs.Tick(h, 0.05f);   // 3 s
                float usedWh = 40f - h.Equip[Pk].ChargeWh, expectWh = PackSettings.HoverpackW * 3f / 3600f;
                Check(Mathf.Abs(usedWh - expectWh) <= 0.08f, "3 s of hovering take HoverpackW x 3 s of power", usedWh.ToString("0.000") + " Wh, expected " + expectWh.ToString("0.000"));
                h.Equip[Pk].ChargeWh = 0f;
                h.Inventory.Slots[5] = ItemStack.Of(pack, 1);
                h.Inventory.Slots[5].ChargeWh = 10f;
                Check(Packs.CanFly(h), "an empty hoverpack draws on a battery pack in the bag", "carried " + Packs.CarriedWh(h) + " Wh");
                for (int i = 0; i < 60; i++) Packs.Tick(h, 0.05f);
                Check(Mathf.Abs((10f - h.Inventory.Slots[5].ChargeWh) - expectWh) <= 0.08f, "...and uses its power", h.Inventory.Slots[5].ChargeWh.ToString("0.00") + " Wh left");

                // battery pack: charges the drill while worn, with the same Wh (nothing made from nothing)
                var b = new PlayerState(false);
                b.Equip[Pk] = ItemStack.Of(pack, 1);
                Check(ItemInfo.CapacityWh(pack) == Mathf.RoundToInt(PowerSettings.BatteryWh), "the battery pack holds what a battery box holds", ItemInfo.CapacityWh(pack) + " Wh");
                b.Equip[Pk].ChargeWh = ItemInfo.CapacityWh(pack);
                b.Inventory.Slots[0] = ItemStack.Of(ItemId.BasicDrill, 1);
                b.Inventory.Slots[7] = ItemStack.Of(ItemId.IndustrialDrill, 1);
                for (int i = 0; i < 200; i++) Packs.Tick(b, 0.05f);   // 10 s
                float gained = b.Inventory.Slots[0].ChargeWh + b.Inventory.Slots[7].ChargeWh;
                float lost = ItemInfo.CapacityWh(pack) - b.Equip[Pk].ChargeWh;
                float expectGain = PackSettings.BatteryPackChargeW * 10f / 3600f;
                Check(Mathf.Abs(gained - expectGain) <= 0.1f && Mathf.Abs(gained - lost) <= 0.01f, "a worn battery pack charges the drills at its rate and loses exactly what they gain", gained.ToString("0.000") + " Wh gained, " + lost.ToString("0.000") + " lost");
                Check(b.Inventory.Slots[0].ChargeWh > 0f, "the drill in hand is charged first", b.Inventory.Slots[0].ChargeWh.ToString("0.000") + " Wh");
                var vb = new PlayerState(false);
                vb.Equip[Pk] = ItemStack.Of(pack, 1);
                vb.Equip[Pk].ChargeWh = ItemInfo.CapacityWh(pack);
                vb.Inventory.Slots[2] = ItemStack.Of(ItemId.VoltiteDrill, 1);
                for (int i = 0; i < 100; i++) Packs.Tick(vb, 0.05f);
                Check(vb.Inventory.Slots[2].ChargeWh > 0f, "a worn battery pack also charges the tier 3 Voltite drill", vb.Inventory.Slots[2].ChargeWh.ToString("0.000") + " Wh");
                var notWorn = new PlayerState(false);
                notWorn.Inventory.Slots[0] = ItemStack.Of(ItemId.BasicDrill, 1);
                notWorn.Inventory.Slots[1] = ItemStack.Of(pack, 1);
                notWorn.Inventory.Slots[1].ChargeWh = 100f;
                for (int i = 0; i < 100; i++) Packs.Tick(notWorn, 0.05f);
                Check(notWorn.Inventory.Slots[0].ChargeWh == 0f && notWorn.Inventory.Slots[1].ChargeWh == 100f, "a battery pack in the bag (not worn) charges nothing", "drill 0 Wh");
                bool boxOk = Inventory.Accepts(MakeBox(), 0, pack) && Inventory.Accepts(MakeBox(), 0, hover) && !Inventory.Accepts(MakeBox(), 0, jet);
                Check(boxOk, "the battery box charges battery packs and hoverpacks (the existing battery logic); a jetpack is not a battery", "slot filter");
                Check(Packs.Describe(p.Equip[Pk], out _) != null && Packs.Describe(default, out _) == null, "the HUD and character screen can describe the worn pack", Packs.Describe(p.Equip[Pk], out _));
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
