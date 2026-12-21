using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Automatic check of the rubber line in the running game: Autonomia.exe -batchmode -nographics -rubbertest -logFile log.txt.
    /// As a survival player (not dev mode) it puts the automatic tree tap on a rubber tree with the same Use the mouse calls,
    /// lets the game run a line to a crate, opens the panels, leaves the world, opens it again and checks that it goes on.
    /// Logs "[RubberTest] PASS/FAIL ..." and "RUBBERTEST FINISHED", deletes its world and quits.
    /// </summary>
    public sealed class RubberGameTest : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-rubbertest") >= 0)
                DontDestroyOnLoad(new GameObject("RubberGameTest").AddComponent<RubberGameTest>().gameObject);
        }

        int failed;
        void Check(bool ok, string what)
        {
            if (!ok) failed++;
            Debug.Log("[RubberTest] " + (ok ? "PASS " : "FAIL ") + what);
        }

        static int Rubber(BlockEntity e)
        {
            int n = 0;
            if (e != null) foreach (var s in e.Slots) if (s.id == (ushort)ItemId.Rubber) n += s.count;
            return n;
        }

        IEnumerator Start()
        {
            GameManager gm;
            while ((gm = GameManager.Instance) == null) yield return null;
            yield return null;
            var info = SaveSystem.Create("rubbertest-temp", 12345);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(2f);
            var world = gm.World;
            var inv = gm.Local.Inventory;
            gm.Player.DevMode = false;
            inv.Clear();
            var bi = gm.Player.GetComponent<BlockInteraction>();
            void Heal() => gm.Player.Health.Heal(PlayerHealth.Max);   // wolves find a player who stands still for days
            var o = Vector3Int.FloorToInt(gm.Player.transform.position) + new Vector3Int(2, 1, 3);
            void Put(int x, int y, BlockType t) => world.SetBlock(o.x + x, o.y + y, o.z, t);
            Vector3Int At(int x) => o + new Vector3Int(x, 0, 0);
            for (int x = -1; x <= 10; x++) for (int y = 0; y < 4; y++) Put(x, y, BlockType.Air);
            for (int y = 0; y < 3; y++) Put(0, y, BlockType.RubberLog);
            Put(5, 1, BlockType.Planks);

            // ---- placing the tap ----
            inv.Slots[0] = ItemStack.Of(BlockType.AutoTreeTap, 2);
            inv.Selected = 0;
            bi.TestUse(At(5) + Vector3Int.up, At(4) + Vector3Int.up);
            Check(world.GetBlock(o.x + 4, o.y + 1, o.z) == BlockType.Air && inv.Slots[0].count == 2, "the tap does not go on planks");
            bi.TestUse(At(0), At(1));
            var tap = Machines.Instance.Get(At(1));
            Check(tap != null && tap.Type == BlockType.AutoTreeTap && tap.TapSupport == Vector3Int.left && inv.Slots[0].count == 1, "it goes on the side of a rubber log and is used up");
            bi.TestUse(At(0) + Vector3Int.up, At(1) + Vector3Int.up);
            Check(world.GetBlock(o.x + 1, o.y + 1, o.z) == BlockType.Air && inv.Slots[0].count == 1, "a second tap on the same tree is refused");
            Put(5, 1, BlockType.Air);

            // ---- the line ----
            Put(2, 0, BlockType.FluidPipe); Put(3, 0, BlockType.FluidTank); Put(4, 0, BlockType.FluidPipe);
            Put(5, 0, BlockType.RubberExtractor); Put(5, 1, BlockType.Generator);
            Put(6, 0, BlockType.ItemPump); Put(7, 0, BlockType.TransportPipe); Put(8, 0, BlockType.Crate);
            Machines.Instance.Get(At(5) + Vector3Int.up).Slots[0] = ItemStack.Of(ItemId.Coal, 20);
            Time.timeScale = 20f;
            float start = Time.time;
            while (Time.time - start < 900f && Rubber(Machines.Instance.Get(At(8))) < 2) { Heal(); yield return null; }
            Time.timeScale = 1f;
            int made = Rubber(Machines.Instance.Get(At(8)));
            Check(made >= 2, $"nobody touches it and {made} rubber arrives in the crate after {Time.time - start:0} s of game time");

            // ---- panels ----
            foreach (int x in new[] { 1, 3, 5 })
            {
                Heal();
                var e = Machines.Instance.Get(At(x));
                bi.TestUse(At(x), At(x) + Vector3Int.back);
                yield return new WaitForSeconds(0.3f);
                Check(gm.Screen == UiScreen.Machine && gm.ScreenEntity == e, ItemInfo.Name((ushort)e.Type) + " opens its panel");
                if (!Application.isBatchMode)   // run in a window: a picture of each panel next to the game
                {
                    ScreenCapture.CaptureScreenshot("rubber-panel-" + x + ".png");
                    yield return new WaitForSeconds(0.3f);
                }
                gm.SetInventoryOpen(false);
                yield return null;
            }

            // ---- leave and come back ----
            gm.ExitToTitle();
            yield return new WaitForSeconds(1f);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(2f);
            tap = Machines.Instance.Get(At(1));
            var crate = Machines.Instance.Get(At(8));
            Check(tap != null && tap.Type == BlockType.AutoTreeTap && tap.TapSupport == Vector3Int.left && Rubber(crate) >= made, $"after leaving and opening the world the line is there ({Rubber(crate)} rubber)");
            Time.timeScale = 20f;
            start = Time.time;
            int had = Rubber(crate);
            while (Time.time - start < 600f && Rubber(crate) <= had) { Heal(); yield return null; }
            Time.timeScale = 1f;
            Check(Rubber(crate) > had, $"and it goes on by itself ({Rubber(crate)} rubber)");

            gm.ExitToTitle();
            yield return null;
            SaveSystem.Delete(info);
            Debug.Log("[RubberTest] RUBBERTEST FINISHED failures=" + failed);
            Application.Quit(failed == 0 ? 0 : 1);
        }
    }
}
