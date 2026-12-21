using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Automatic check of tier 3 in the running game, used when the built game is started with "-tier3test"
    /// (Autonomia.exe -batchmode -nographics -tier3test -logFile log.txt). Opens a throwaway world and, as a survival player
    /// (not dev mode), through the game's own code paths:
    ///   - lets a refinery powered by a generator turn oil into gasoline, takes it out through the panel, crafts two
    ///     explosive charges from it in the inventory grid;
    ///   - right-clicks a charge against a vein of four Voltite (the same Use the mouse calls): the Voltite lands in the
    ///     inventory, the blocks around it go, blocks outside the small area stay; a second charge clears the vein;
    ///   - crafts the Voltite drill at the crafting table from the 4 Voltite's first 3, the industrial drill and an
    ///     industrial circuit, finds its recipe on the book's Tier 3 tab;
    ///   - holds the drills to hard stone frame by frame (the same HoldBreak the mouse drives): the Voltite drill breaks it
    ///     in about Tier3Settings.DrillHardStoneSeconds, the industrial drill and the iron pickaxe do not in that time,
    ///     and nothing breaks Voltite.
    /// Logs "[Tier3Test] PASS/FAIL ...", a RESULT line and "TIER3TEST FINISHED", deletes the world and quits.
    /// Starts by itself (no hook in GameManager): RuntimeInitializeOnLoadMethod.
    /// </summary>
    public sealed class Tier3GameTest : MonoBehaviour
    {
        public static bool Requested => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tier3test") >= 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Requested) new GameObject("Tier3GameTest").AddComponent<Tier3GameTest>();
        }

        readonly List<string> failed = new List<string>();
        int passed;
        void Check(bool ok, string what)
        {
            if (ok) passed++; else failed.Add(what);
            Debug.Log("[Tier3Test] " + (ok ? "PASS " : "FAIL ") + what);
        }

        GameManager gm;
        Inventory Inv => gm.Local.Inventory;

        void Select(ushort id)
        {
            for (int i = 0; i < Inventory.Size; i++)
                if (Inv.Slots[i].id == id)
                {
                    if (i >= Inventory.HotbarSize) { var t = Inv.Slots[0]; Inv.Slots[0] = Inv.Slots[i]; Inv.Slots[i] = t; i = 0; }
                    Inv.Selected = i;
                    return;
                }
        }

        IEnumerator Start()
        {
            while ((gm = GameManager.Instance) == null) yield return null;
            yield return null;
            var info = SaveSystem.Create("tier3test-temp", 12345);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(2f);
            try { Prepare(); }
            catch (System.Exception ex) { Check(false, "set up: " + ex); }
            if (failed.Count == 0) yield return Run();
            Debug.Log($"[Tier3Test] RESULT {(failed.Count == 0 ? "OK" : "FAILED")}: {passed} passed, {failed.Count} failed");
            foreach (var f in failed) Debug.Log("[Tier3Test]   failed: " + f);
            gm.ExitToTitle();
            SaveSystem.Delete(info);
            Debug.Log("[Tier3Test] TIER3TEST FINISHED");
            Application.Quit(failed.Count == 0 ? 0 : 1);
        }

        Vector3Int site;   // centre of the test rock, in front of the player

        void Prepare()
        {
            var world = gm.World;
            gm.Player.DevMode = false;
            Inv.Clear();
            var feet = Vector3Int.FloorToInt(gm.Player.transform.position);
            site = feet + new Vector3Int(0, 1, 4);
            // A 7 x 7 x 7 block of regular stone right in front of the player (its near face one block ahead), with a vein of
            // four Voltite along x in it.
            world.BeginBatch();
            try
            {
                for (int y = -3; y <= 3; y++)
                    for (int z = -3; z <= 3; z++)
                        for (int x = -3; x <= 3; x++)
                            world.SetBlock(site.x + x, site.y + y, site.z + z, BlockType.Stone);
                for (int x = -1; x <= 2; x++) world.SetBlock(site.x + x, site.y, site.z, BlockType.Voltite);
                // Hard stone to drill, beside it.
                for (int i = 0; i < 3; i++) world.SetBlock(site.x + 5, site.y + i, site.z, BlockType.HardStone);
            }
            finally { world.EndBatch(); }
        }

        IEnumerator Run()
        {
            var world = gm.World;
            var bi = gm.Player.GetComponent<BlockInteraction>();
            bi.enabled = false;   // its Update would reset the breaking every frame (no mouse button held); the test drives it

            // ---- tier 2 feeds tier 3: a powered refinery turns oil into gasoline; take it out through its panel ----
            var refPos = site + new Vector3Int(-5, 0, 0);
            world.SetBlock(refPos.x, refPos.y, refPos.z, BlockType.Refinery);
            world.SetBlock(refPos.x - 1, refPos.y, refPos.z, BlockType.Generator);
            yield return null;
            var refinery = Machines.Instance.Get(refPos);
            var generator = Machines.Instance.Get(refPos + Vector3Int.left);
            Check(refinery != null && generator != null, "a refinery and a generator were placed");
            if (refinery == null || generator == null) yield break;
            generator.Slots[0] = ItemStack.Of(ItemId.Coal, 10);
            refinery.Fluid = BlockType.Oil;
            refinery.FluidAmount = IndustrialSettings.RefineryOilPerBatch;
            float until = Time.time + IndustrialSettings.RefinerySeconds * 3f;
            while (Time.time < until && refinery.Slots[0].id != (ushort)ItemId.Gasoline) yield return null;
            Check(refinery.Slots[0].id == (ushort)ItemId.Gasoline, $"the powered refinery made {refinery.Slots[0].count} gasoline from the oil");
            gm.OpenScreen(UiScreen.Machine, refinery);
            yield return null;
            ContainerOps.Run(new UiOp { Kind = UiOpKind.QuickMove, Area = SlotArea.Machine, Index = 0 });
            Check(Inv.CountOf((ushort)ItemId.Gasoline) > 0, $"the gasoline came out of the refinery's panel ({Inv.CountOf((ushort)ItemId.Gasoline)})");
            gm.SetInventoryOpen(false);
            yield return null;
            if (Inv.CountOf((ushort)ItemId.Gasoline) == 0) yield break;

            // ---- two charges, crafted in the inventory grid ----
            Inv.Add(ItemId.MachineCasing, 1);
            gm.SetInventoryOpen(true);
            yield return null;
            var g2 = gm.Local.Grid2;
            g2[0] = ItemStack.Of(ItemId.Gasoline); g2[2] = ItemStack.Of(ItemId.MachineCasing);
            Inv.Slots[FindSlot(ItemId.Gasoline)].count--;
            Inv.Slots[FindSlot(ItemId.MachineCasing)].count--;
            Tidy();
            ContainerOps.Run(new UiOp { Kind = UiOpKind.Craft, Extra = 2, Shift = true });
            Check(Inv.CountOf((ushort)ItemId.ExplosiveCharge) == Tier3Settings.ChargesPerCraft,
                $"gasoline on a machine casing in the inventory grid crafts {Inv.CountOf((ushort)ItemId.ExplosiveCharge)} explosive charges");
            gm.SetInventoryOpen(false);
            yield return null;

            // ---- nothing mines Voltite ----
            foreach (var tool in new[] { ItemId.IronPickaxe, ItemId.IndustrialDrill })
            {
                Inv.Add(ItemStack.Of(tool));
                if (tool == ItemId.IndustrialDrill) Inv.Slots[FindSlot(tool)].ChargeWh = ItemInfo.CapacityWh((ushort)tool);
            }
            foreach (var tool in new[] { ItemId.IronPickaxe, ItemId.IndustrialDrill })
            {
                Select((ushort)tool);
                yield return Hold(bi, site, 3f);
                Check(world.GetBlock(site.x, site.y, site.z) == BlockType.Voltite, $"{ItemInfo.Name((ushort)tool)} held to Voltite for 3 s: it stays");
            }

            // ---- the charges ----
            var before = new Dictionary<Vector3Int, BlockType>();
            for (int y = -3; y <= 3; y++)
                for (int z = -3; z <= 3; z++)
                    for (int x = -3; x <= 3; x++)
                    {
                        var p = site + new Vector3Int(x, y, z);
                        before[p] = world.GetBlock(p.x, p.y, p.z);
                    }
            Select((ushort)ItemId.ExplosiveCharge);
            bool used = bi.TestUse(site, site + Vector3Int.back);
            yield return null;
            var area = new HashSet<Vector3Int>();
            var cells = new List<Vector3Int>();
            ExplosiveCharge.Cells(site, Tier3Settings.BlastRadius, cells);
            foreach (var c in cells) area.Add(c);
            int outside = 0, inside = 0;
            foreach (var kv in before)
            {
                var now = world.GetBlock(kv.Key.x, kv.Key.y, kv.Key.z);
                if (area.Contains(kv.Key)) { if (now == BlockType.Air) inside++; }
                else if (now != kv.Value) outside++;
            }
            Check(used && Inv.CountOf((ushort)ItemId.Voltite) == 3, $"a charge right-clicked against Voltite frees it clean: 3 Voltite in the inventory ({Inv.CountOf((ushort)ItemId.Voltite)})");
            Check(Inv.CountOf((ushort)ItemId.ExplosiveCharge) == Tier3Settings.ChargesPerCraft - 1, "the charge is used up");
            Check(inside == cells.Count && outside == 0, $"the blast took the {inside} blocks of its small area and no other block ({outside} changed outside)");
            Check(Inv.CountOf((ushort)BlockType.Stone) == 0, "the stone around it is shattered: no stone in the inventory");
            Check(FindObjectsByType<Blast>(FindObjectsSortMode.None).Length > 0, "the blast's flash shows");
            var last = site + new Vector3Int(2, 0, 0);
            Check(world.GetBlock(last.x, last.y, last.z) == BlockType.Voltite, "the Voltite two blocks away is still there");
            bi.TestUse(last, last + Vector3Int.back);
            yield return null;
            int left = 0;
            for (int x = -1; x <= 2; x++) if (world.GetBlock(site.x + x, site.y, site.z) == BlockType.Voltite) left++;
            Check(left == 0 && Inv.CountOf((ushort)ItemId.Voltite) == 4, $"two charges cleared the vein of four ({Inv.CountOf((ushort)ItemId.Voltite)} Voltite, {left} left)");

            // ---- the Voltite drill, crafted at the crafting table ----
            bool inBook = false;
            foreach (var r in Recipes.All) if (r.Tier == 3 && r.Output == (ushort)ItemId.VoltiteDrill) inBook = true;
            Check(inBook, "the recipe book's Tier 3 tab lists the Voltite drill");
            Inv.Add(ItemId.IndustrialCircuit, 1);
            gm.OpenScreen(UiScreen.CraftingTable, null);
            yield return null;
            var g3 = gm.Local.Grid3;
            for (int i = 0; i < 3; i++) { g3[i] = ItemStack.Of(ItemId.Voltite); Inv.Slots[FindSlot(ItemId.Voltite)].count--; Tidy(); }
            int ds = FindSlot(ItemId.IndustrialDrill);
            g3[4] = Inv.Slots[ds]; Inv.Slots[ds] = default;
            g3[7] = ItemStack.Of(ItemId.IndustrialCircuit); Inv.Slots[FindSlot(ItemId.IndustrialCircuit)].count--; Tidy();
            ContainerOps.Run(new UiOp { Kind = UiOpKind.Craft, Extra = 3, Shift = true });
            int vd = FindSlot(ItemId.VoltiteDrill);
            Check(vd >= 0 && Inv.Slots[vd].ChargeWh > 0f, "3 Voltite, the industrial drill and an industrial circuit at the crafting table craft the Voltite drill (charged: " +
                  (vd >= 0 ? Inv.Slots[vd].ChargeWh.ToString("0") : "-") + " Wh)");
            gm.SetInventoryOpen(false);
            yield return null;
            if (vd < 0) yield break;

            // ---- hard stone: only the Voltite drill digs it at the normal speed ----
            DrillModes.Current = DrillMode.Single;   // not saved: Cycle is what saves the mode
            var h0 = site + new Vector3Int(5, 0, 0);
            Inv.Add(ItemStack.Of(ItemId.IndustrialDrill));
            Inv.Slots[FindSlot(ItemId.IndustrialDrill)].ChargeWh = ItemInfo.CapacityWh((ushort)ItemId.IndustrialDrill);
            foreach (var tool in new[] { ItemId.IndustrialDrill, ItemId.IronPickaxe })
            {
                Select((ushort)tool);
                yield return Hold(bi, h0, Tier3Settings.DrillHardStoneSeconds * 2.5f);
                Check(world.GetBlock(h0.x, h0.y, h0.z) == BlockType.HardStone,
                    $"{ItemInfo.Name((ushort)tool)} held to hard stone for {Tier3Settings.DrillHardStoneSeconds * 2.5f:0.#} s: it does not break (not the normal speed)");
            }
            Select((ushort)ItemId.VoltiteDrill);
            float charge = Inv.SelectedStack.ChargeWh;
            yield return Hold(bi, h0, 6f);
            Check(world.GetBlock(h0.x, h0.y, h0.z) == BlockType.Air && Mathf.Abs(lastHold - Tier3Settings.DrillHardStoneSeconds) < 0.35f,
                $"the Voltite drill breaks hard stone in {lastHold:0.00} s (normal speed {Tier3Settings.DrillHardStoneSeconds:0.0} s)");
            Check(Inv.SelectedStack.ChargeWh < charge, $"the Voltite drill uses its battery ({charge:0.0} -> {Inv.SelectedStack.ChargeWh:0.0} Wh)");
            Check(Inv.CountOf((ushort)BlockType.HardStone) > 0 || DroppedCount() > 0, "the hard stone drops");
            var h1 = h0 + Vector3Int.up;
            yield return Hold(bi, h1, 6f);
            Check(world.GetBlock(h1.x, h1.y, h1.z) == BlockType.Air, $"and the next one ({lastHold:0.00} s)");
            bi.enabled = true;
        }

        float lastHold;

        /// <summary>Holds the left button on 'cell' with the tool in hand for up to 'seconds' (as the mouse would), frame by frame.</summary>
        IEnumerator Hold(BlockInteraction bi, Vector3Int cell, float seconds)
        {
            float start = Time.time;
            while (Time.time - start < seconds)
            {
                if (bi.TestHoldBreak(cell)) { lastHold = Time.time - start; yield break; }
                yield return null;
            }
            lastHold = Time.time - start;   // the next Hold, with another tool or on another block, starts from nothing
        }

        int FindSlot(ItemId id)
        {
            for (int i = 0; i < Inventory.Size; i++) if (Inv.Slots[i].id == (ushort)id && Inv.Slots[i].count > 0) return i;
            return -1;
        }

        void Tidy()
        {
            for (int i = 0; i < Inventory.Size; i++) if (Inv.Slots[i].count <= 0) Inv.Slots[i] = default;
        }

        static int DroppedCount() => DroppedItems.Count;
    }
}
