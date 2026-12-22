using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Automatic check of farming in the running game, used when the built game is started with "-farmtest"
    /// (Autonomia.exe -batchmode -nographics -farmtest -logFile log.txt). Opens a throwaway world and, as a survival player
    /// through the game's own code paths: crafts a hoe, tills grass, picks a wild crop, plants its seeds, waits for them to
    /// grow, picks them; then runs an automatic farming block, tries every way a panel has to get the locked seeds out,
    /// takes the harvest, breaks the block, and saves and opens the world again.
    /// With "-farmshots folder" (in a window, not batch mode) it also saves pictures of the three panels.
    /// Logs "[FarmTest] PASS/FAIL ...", a RESULT line and "FARMTEST FINISHED", deletes the world and quits.
    /// </summary>
    public sealed class FarmGameTest : MonoBehaviour
    {
        static bool Requested => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-farmtest") >= 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Requested) new GameObject("FarmGameTest").AddComponent<FarmGameTest>();
        }

        readonly List<string> failed = new List<string>();
        int passed;
        void Check(bool ok, string what)
        {
            if (ok) passed++; else failed.Add(what);
            Debug.Log("[FarmTest] " + (ok ? "PASS " : "FAIL ") + what);
        }

        GameManager gm;
        BlockInteraction bi;
        Vector3Int o;   // the grass block in front of the player's feet
        Inventory Inv => gm.Local.Inventory;
        BlockType At(Vector3Int p) => gm.World.GetBlock(p.x, p.y, p.z);
        void Put(Vector3Int p, BlockType b) => gm.World.SetBlock(p.x, p.y, p.z, b);
        int Has(ItemId id) => Inv.CountOf((ushort)id);

        IEnumerator Start()
        {
            while ((gm = GameManager.Instance) == null) yield return null;
            yield return null;
            var info = SaveSystem.Create("farmtest-temp", 12345);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(2f);
            // A coroutine that throws just stops: run it by hand so an exception is a failure and the test still ends.
            var steps = new Stack<IEnumerator>();
            steps.Push(Run(info));
            while (steps.Count > 0)
            {
                bool more;
                try { more = steps.Peek().MoveNext(); }
                catch (System.Exception ex) { Check(false, "crashed: " + ex); break; }
                if (!more) { steps.Pop(); continue; }
                if (steps.Peek().Current is IEnumerator inner) steps.Push(inner); else yield return steps.Peek().Current;
            }
            Time.timeScale = 1f;
            Debug.Log($"[FarmTest] RESULT {(failed.Count == 0 ? "OK" : "FAILED")}: {passed} passed, {failed.Count} failed");
            foreach (var f in failed) Debug.Log("[FarmTest]   failed: " + f);
            if (gm.InGame) gm.ExitToTitle();
            SaveSystem.Delete(info);
            Debug.Log("[FarmTest] FARMTEST FINISHED");
            Application.Quit(failed.Count == 0 ? 0 : 1);
        }

        void Select(ItemId id)
        {
            for (int i = 0; i < Inventory.Size; i++)
            {
                if (Inv.Slots[i].id != (ushort)id) continue;
                if (i >= Inventory.HotbarSize) { (Inv.Slots[0], Inv.Slots[i]) = (Inv.Slots[i], Inv.Slots[0]); i = 0; }
                Inv.Selected = i;
                return;
            }
        }

        bool Use(Vector3Int cell) => bi.TestUse(cell, cell + Vector3Int.up);

        // Wolves and hunger must not end the test while the time runs faster.
        void Update()
        {
            if (gm == null || !gm.InGame) return;
            gm.Player.Health.SetCurrent(PlayerHealth.Max);
            gm.Player.Hunger.Set(PlayerHunger.Max);
        }

        IEnumerator Run(WorldInfo info)
        {
            gm.Player.DevMode = false;
            Inv.Clear();
            bi = gm.Player.GetComponent<BlockInteraction>();
            var feet = Vector3Int.FloorToInt(gm.Player.transform.position + Vector3.up * 0.1f);
            o = feet + new Vector3Int(0, -1, 2);
            gm.World.BeginBatch();
            for (int z = -8; z <= 8; z++)
                for (int x = -6; x <= 6; x++)
                {
                    Put(o + new Vector3Int(x, 0, z), BlockType.Grass);
                    for (int y = 1; y <= 5; y++) Put(o + new Vector3Int(x, y, z), BlockType.Air);
                }
            Put(o + new Vector3Int(1, 1, 0), BlockType.TallGrass);
            Put(o + new Vector3Int(2, 1, 0), BlockType.Stone);
            Put(o + new Vector3Int(-2, 1, 0), BlockType.Onion3);   // a wild one, on grass
            gm.World.EndBatch();
            yield return null;

            // ---- the hoe ----
            Inv.Add(ItemId.Flint, 2); Inv.Add(ItemId.Stick, 1);
            gm.SetInventoryOpen(true);
            yield return null;
            var g = gm.Local.Grid2;
            g[0] = ItemStack.Of(ItemId.Flint); g[1] = ItemStack.Of(ItemId.Flint); g[3] = ItemStack.Of(ItemId.Stick);
            for (int i = 0; i < Inventory.Size; i++) if (Inv.Slots[i].id == (ushort)ItemId.Flint || Inv.Slots[i].id == (ushort)ItemId.Stick) Inv.Slots[i] = default;
            ContainerOps.Run(new UiOp { Kind = UiOpKind.Craft, Extra = 2, Shift = true });
            gm.SetInventoryOpen(false);
            yield return null;
            Check(Has(ItemId.Hoe) == 1, "two flint and a stick make a hoe in the inventory");
            Select(ItemId.Hoe);
            Use(o);
            Check(At(o) == BlockType.TilledSoil, "right click with the hoe tills grass");
            Use(o + Vector3Int.right + Vector3Int.up);
            Check(At(o + Vector3Int.right) == BlockType.TilledSoil && At(o + Vector3Int.right + Vector3Int.up) == BlockType.Air, "tilling through a tuft of grass clears it");
            Use(o + Vector3Int.right * 2);
            Check(At(o + Vector3Int.right * 2) == BlockType.Grass, "ground with a block on top cannot be tilled");
            Check(Inv.SelectedStack.id == (ushort)ItemId.Hoe && Inv.SelectedStack.wear == 2, $"two blocks tilled cost two of its {ItemInfo.Durability((ushort)ItemId.Hoe)} uses ({Inv.SelectedStack.wear})");

            // ---- a wild crop gives its seed ----
            var wild = o + new Vector3Int(-2, 1, 0);
            Use(wild);
            int seeds = Has(ItemId.OnionSeeds);
            Check(At(wild) == BlockType.Air && Has(ItemId.Onion) >= 1 && seeds >= 1, $"picking a wild onion gives onions and seeds ({Has(ItemId.Onion)} and {seeds})");
            Select(ItemId.OnionSeeds);
            Use(o + Vector3Int.left);
            Check(At(o + Vector3Int.left + Vector3Int.up) == BlockType.Air && Has(ItemId.OnionSeeds) == seeds, "a seed does not go into untilled grass and is not lost");
            Use(o);
            Check(At(o + Vector3Int.up) == BlockType.Onion1 && Has(ItemId.OnionSeeds) == seeds - 1, "it goes into tilled soil and one seed is used");
            Inv.Add(ItemId.WheatSeeds, 1);
            Select(ItemId.WheatSeeds);
            Use(o + Vector3Int.right);
            Check(At(o + Vector3Int.right + Vector3Int.up) == BlockType.Wheat1, "wheat next to it");

            // ---- it grows by itself, in the real loop (time runs faster) ----
            Time.timeScale = 12f;
            bool middle = false;
            float until = Time.time + 420f, start = Time.time;
            while (Time.time < until && !(At(o + Vector3Int.up) == BlockType.Onion3 && At(o + Vector3Int.right + Vector3Int.up) == BlockType.Wheat3))
            {
                middle |= At(o + Vector3Int.up) == BlockType.Onion2;
                yield return null;
            }
            float took = Time.time - start;
            Time.timeScale = 1f;
            Check(middle && At(o + Vector3Int.up) == BlockType.Onion3 && At(o + Vector3Int.right + Vector3Int.up) == BlockType.Wheat3, $"both grow through their stages and are ripe ({took:0} s for the slower one)");
            int onions = Has(ItemId.Onion);
            Use(o + Vector3Int.up);
            Check(At(o + Vector3Int.up) == BlockType.Air && At(o) == BlockType.TilledSoil && Has(ItemId.Onion) > onions, "picking it leaves the soil tilled for the next seed");
            // Digging the soil away drops the crop.
            var under = o + Vector3Int.right;
            Put(under, BlockType.Air);
            yield return new WaitForSeconds(0.5f);
            Check(At(under + Vector3Int.up) == BlockType.Air && DroppedItems.Count >= 1, "a crop whose soil is dug away drops");
            Put(under, BlockType.TilledSoil);

            // ---- the automatic farming blocks ----
            var types = new[] { BlockType.AutoFarm, BlockType.IndustrialAutoFarm, BlockType.AdvancedAutoFarm };
            var farm = o + new Vector3Int(0, 1, 3);
            var sky = FindAnyObjectByType<DayNightCycle>();
            if (sky != null) sky.timeOfDay = 0.42f;
            for (int k = 0; k < 5; k++)
                for (int st = 1; st <= 3; st++)
                {
                    Put(o + new Vector3Int(k - 2, 0, 5 + st), BlockType.TilledSoil);
                    Put(o + new Vector3Int(k - 2, 1, 5 + st), Crops.Block((CropKind)k, st));
                }
            Put(o + new Vector3Int(2, 1, 0), BlockType.Air);
            gm.Player.Teleport(o + new Vector3(0.5f, 1.01f, 3.6f));
            gm.Player.Yaw = 0f;
            Inv.Selected = 5;
            yield return Shot("game-field");
            gm.Player.Teleport(o + new Vector3(0.5f, 1.01f, -0.5f));
            for (int k = 0; k < 5; k++)
                for (int st = 1; st <= 3; st++) Put(o + new Vector3Int(k - 2, 1, 5 + st), BlockType.Air);   // out of the farming blocks' way
            for (int t = 0; t < 3; t++)
            {
                Put(farm + Vector3Int.down, BlockType.AdvancedIndustrialBatteryBox);
                Machines.Instance.Get(farm + Vector3Int.down).Energy = 2000f;
                for (int k = 0; k < 5; k++)
                {
                    Put(farm + new Vector3Int(k - 2, -1, 1), BlockType.TilledSoil);
                    Put(farm + new Vector3Int(k - 2, 0, 1), Crops.Block((CropKind)k, 3));
                }
                Inv.Clear();
                Inv.Selected = 0;
                Inv.Add(types[t], 1);
                Select((ItemId)(ushort)types[t]);
                bi.TestUse(farm + Vector3Int.down, farm);
                if (At(farm) != types[t]) Put(farm, types[t]);   // TestUse is Use alone: placing is the click after it
                yield return null;
                var e = Machines.Instance.Get(farm);
                yield return new WaitForSeconds(FarmSettings.SecondsPerCrop[t] * 5f + 2f);
                int young = 0;
                for (int k = 0; k < 5; k++) if (At(farm + new Vector3Int(k - 2, 0, 1)) == Crops.Block((CropKind)k, 1)) young++;
                gm.SetInventoryOpen(false);   // the click opened the battery under it
                Inv.Selected = 5;             // empty hands: nothing in front of the picture
                yield return Shot("game-farm-" + (t + 1));
                Check(young == 5 && e.Slots[Machines.SeedSlots].count > 0, $"{ItemInfo.Name((ushort)types[t])}: picked and replanted all five crops ({young})");
                for (int k = 0; k < 5; k++) e.Slots[k] = ItemStack.Of(Crops.Seed((CropKind)k), 6 + k);
                Use(farm);
                yield return null;
                Check(gm.Screen == UiScreen.Machine && gm.ScreenEntity == e, "right click opens its panel");
                yield return Shot("panel-" + (t + 1));

                // Every way a panel can move items, on every seed slot.
                Inv.Clear();
                for (int k = 0; k < 5; k++)
                {
                    foreach (var op in new[]
                    {
                        new UiOp { Kind = UiOpKind.QuickMove, Area = SlotArea.Machine, Index = k },
                        new UiOp { Kind = UiOpKind.SlotClick, Area = SlotArea.Machine, Index = k, Button = 0 },
                        new UiOp { Kind = UiOpKind.SlotClick, Area = SlotArea.Machine, Index = k, Button = 1 },
                        new UiOp { Kind = UiOpKind.HotbarSwap, Area = SlotArea.Machine, Index = k, Extra = 3 },
                        new UiOp { Kind = UiOpKind.DragRelease, Targets = new List<(SlotArea, int)> { (SlotArea.Machine, k) } },
                        new UiOp { Kind = UiOpKind.QuickStack }, new UiOp { Kind = UiOpKind.SortCrate },
                    }) ContainerOps.Run(op);
                    gm.Local.Held = ItemStack.Of(Crops.Seed((CropKind)k), 1);   // double click gathers what matches the hand
                    ContainerOps.Run(new UiOp { Kind = UiOpKind.Gather });
                    gm.Local.Held = default;
                }
                bool kept = true;
                for (int k = 0; k < 5; k++) kept &= e.Slots[k].count == 6 + k;
                int inBag = 0;
                for (int k = 0; k < 5; k++) inBag += Has(Crops.Seed((CropKind)k));
                Check(kept && inBag == 0, "no click, shift click, number key, drag or double click takes the locked seeds out");
                gm.Local.Held = ItemStack.Of(ItemId.WheatSeeds, 3);
                ContainerOps.Run(new UiOp { Kind = UiOpKind.SlotClick, Area = SlotArea.Machine, Index = (int)CropKind.Wheat, Button = 0 });
                Check(e.Slots[(int)CropKind.Wheat].count == 13 && gm.Local.Held.IsEmpty, "but you can put more in");
                for (int i = Machines.SeedSlots; i < e.Slots.Length; i++) ContainerOps.Run(new UiOp { Kind = UiOpKind.QuickMove, Area = SlotArea.Machine, Index = i });
                Check(Has(ItemId.Beetroot) > 0 && Has(ItemId.Kale) > 0 && Has(ItemId.Onion) > 0 && Has(ItemId.Beans) > 0 && Has(ItemId.Wheat) > 0, "the harvest comes out");
                gm.SetInventoryOpen(false);
                yield return null;
                if (t < 2) { Put(farm, BlockType.Air); yield return null; }
            }

            // ---- save, leave, come back ----
            var last = Machines.Instance.Get(farm);
            int had = last.Slots[1].count;
            Inv.Clear();
            gm.ExitToTitle();
            yield return new WaitForSeconds(1f);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(2f);
            var again = Machines.Instance.Get(farm);
            Check(again != null && again.Type == BlockType.AdvancedAutoFarm && again.Slots[1].count == had && had > 0, $"after loading the world the farm still has its seeds ({had} kale)");
            Check(Crops.IsCrop(At(farm + new Vector3Int(0, 0, 1))) && At(o) == BlockType.TilledSoil, "and the field is still there");
        }

        IEnumerator Shot(string name)
        {
            var args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, "-farmshots");
            if (i < 0 || i + 1 >= args.Length || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) yield break;
            Directory.CreateDirectory(args[i + 1]);
            yield return new WaitForSeconds(0.4f);
            ScreenCapture.CaptureScreenshot(Path.Combine(args[i + 1], name + ".png"));
            yield return new WaitForSeconds(0.4f);
        }
    }
}
