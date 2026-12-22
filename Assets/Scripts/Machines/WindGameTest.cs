using System.Collections;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Automatic check of the windmill, the charging tables and the advanced quarry in the running game:
    /// Autonomia.exe -windtest FOLDER -screen-fullscreen 0 -logFile log.txt. Builds them next to the player, lets the game run,
    /// stands on a table, saves pictures of the panels into FOLDER (in a window; not with -batchmode), deletes its world and quits.
    /// Logs "[WindTest] PASS/FAIL ..." and "WINDTEST FINISHED".
    /// </summary>
    public sealed class WindGameTest : MonoBehaviour
    {
        static string Folder
        {
            get { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-windtest"); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Folder != null) DontDestroyOnLoad(new GameObject("WindGameTest").AddComponent<WindGameTest>().gameObject);
        }

        int failed;
        void Check(bool ok, string what)
        {
            if (!ok) failed++;
            Debug.Log("[WindTest] " + (ok ? "PASS " : "FAIL ") + what);
        }

        IEnumerator Shot(string name)
        {
            yield return new WaitForSeconds(0.6f);
            if (Application.isBatchMode) yield break;
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Folder, name + ".png"));
            yield return new WaitForSeconds(0.6f);
        }

        static void Look(PlayerController player, float yaw, float pitch)
        {
            player.Yaw = yaw;
            typeof(PlayerController).GetField("pitch", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.SetValue(player, pitch);
        }

        IEnumerator Start()
        {
            GameManager gm;
            while ((gm = GameManager.Instance) == null) yield return null;
            yield return null;
            System.IO.Directory.CreateDirectory(Folder);
            var info = SaveSystem.Create("windtest-temp", 12345);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(4f);
            var world = gm.World;
            var inv = gm.Local.Inventory;
            var player = gm.Player;
            player.DevMode = true;
            inv.Clear();
            var bi = player.GetComponent<BlockInteraction>();
            var machines = Machines.Instance;
            var feet = Vector3Int.FloorToInt(player.transform.position);

            // A flat stone floor in front of the player, open to the sky.
            for (int x = -6; x <= 6; x++)
                for (int z = 0; z <= 14; z++)
                {
                    for (int y = 0; y < 30; y++) world.SetBlock(feet.x + x, feet.y + y, feet.z + z, BlockType.Air);
                    world.SetBlock(feet.x + x, feet.y - 1, feet.z + z, BlockType.SoftStone);
                }
            void Put(Vector3Int p, BlockType t) { world.SetBlock(p.x, p.y, p.z, t); if (Machines.IsEntityBlock(t)) machines.SetFacing(p, Vector3Int.back); }

            // ---- the windmill on a mast ----
            int up = Machines.WindmillHeight(world, new Vector3Int(feet.x, feet.y, feet.z + 10));
            var mill = new Vector3Int(feet.x, feet.y + Mathf.Max(3, WindmillSettings.FullHeight - up), feet.z + 10);
            for (int y = feet.y; y < mill.y; y++) world.SetBlock(mill.x, y, mill.z, BlockType.Planks);
            Put(mill, BlockType.Windmill);
            Put(mill + Vector3Int.right, BlockType.BatteryBox);
            var e = machines.Get(mill);
            e.Slots[0] = new ItemStack { id = (ushort)ItemId.WindTurbine, count = 1, wear = WindmillSettings.TurbineSeconds / 3 };
            yield return new WaitForSeconds(3f);
            var battery = machines.Get(mill + Vector3Int.right);
            Check(e.PowerW > 0f && battery.Energy > 0f, $"the windmill feeds its battery: {e.PowerW:0} W in a wind of {Wind.Strength:0.00}, {battery.Energy:0.00} Wh stored");
            Check(e.Rotor != null, "the turbine is there to see");

            // ---- the charging tables ----
            var kinds = new[] { BlockType.ChargingTable, BlockType.IndustrialChargingTable, BlockType.AdvancedChargingTable };
            var at = new Vector3Int[3];
            for (int i = 0; i < 3; i++)
            {
                at[i] = new Vector3Int(feet.x - 2 + i * 2, feet.y, feet.z + 4);
                Put(at[i], kinds[i]);
                machines.Get(at[i]).Energy = Machines.CapacityWh(kinds[i]) * 0.8f;
            }
            yield return new WaitForSeconds(0.5f);
            inv.Slots[0] = ItemStack.Of(ItemId.IndustrialDrill, 1);
            inv.Slots[1] = ItemStack.Of(ItemId.WindTurbine, 1);
            var gears = new[] { ItemId.WoodenGear, ItemId.IronGear, ItemId.BronzeGear, ItemId.GoldGear, ItemId.SapphireGear };
            for (int i = 0; i < gears.Length; i++) inv.Slots[2 + i] = ItemStack.Of(gears[i], 4);
            inv.Slots[7] = ItemStack.Of(BlockType.Windmill, 1);
            inv.Slots[8] = ItemStack.Of(BlockType.AdvancedQuarry, 1);
            inv.Selected = 0;
            float before = machines.Get(at[0]).Energy;
            player.Teleport(at[0] + new Vector3(0.5f, 1.05f, 0.5f));
            yield return new WaitForSeconds(2f);
            float got = inv.Slots[0].ChargeWh;
            Check(got > 5f && before - machines.Get(at[0]).Energy >= got - 0.1f, $"standing on the table puts {got:0.0} Wh into the drill in the bag (at {player.transform.position}, table {at[0]})");

            // ---- the panels ----
            player.Teleport(feet + new Vector3(0.5f, 0.05f, 2.5f));
            Look(player, 0f, -18f);
            yield return Shot("1-world");
            bi.TestUse(mill, mill + Vector3Int.back);
            yield return new WaitForSeconds(0.3f);
            Check(gm.Screen == UiScreen.Machine && gm.ScreenEntity == e, "the windmill opens its panel");
            yield return Shot("2-windmill-panel");
            gm.SetInventoryOpen(false);
            yield return null;
            var table = machines.Get(at[2]);
            table.Slots[0] = ItemStack.Of(ItemId.IndustrialDrill, 1);
            bi.TestUse(at[2], at[2] + Vector3Int.back);
            yield return new WaitForSeconds(0.3f);
            Check(gm.Screen == UiScreen.Machine && gm.ScreenEntity == table, "a charging table opens its panel");
            yield return Shot("3-charging-panel");
            gm.SetInventoryOpen(false);
            yield return null;

            // ---- the advanced quarry, behind the windmill ----
            var origin = new Vector3Int(feet.x + 24, feet.y + 12, feet.z + 2);
            player.Teleport(origin + new Vector3(-3f, 0.05f, -1f));
            for (int x = -5; x <= -1; x++) world.SetBlock(origin.x + x, origin.y - 1, origin.z - 1, BlockType.SoftStone);
            yield return new WaitForSeconds(3f);
            var forward = Vector3Int.forward;
            bool fits = Quarry.ValidSite(origin, forward, Quarry.AdvancedWidth) && Quarry.Loaded(world, origin, forward, Quarry.AdvancedWidth);
            Check(fits, "there is room for a 32 x 32 quarry");
            if (fits)
            {
                var survey = Quarry.Survey(world, origin, forward, BlockType.AdvancedQuarry);
                Put(origin, BlockType.AdvancedQuarry);
                var controller = machines.Get(origin);
                controller.Quarry = survey;
                Put(origin + Vector3Int.back, BlockType.AdvancedIndustrialBatteryBox);
                var power = machines.Get(origin + Vector3Int.back);
                survey.Started = true;
                Time.timeScale = 8f;
                float start = Time.time;
                while (Time.time - start < 120f && survey.Mined < 40)
                {
                    power.Energy = Machines.CapacityWh(power.Type);
                    yield return null;
                }
                Time.timeScale = 1f;
                Check(survey.Mined >= 40, $"it mines: {survey.Mined} blocks, {survey.Skipped} columns left alone, \"{survey.Status}\"");
                Look(player, 40f, -20f);
                yield return Shot("4-advanced-quarry");
                bi.TestUse(origin, origin + Vector3Int.back);
                yield return new WaitForSeconds(0.3f);
                yield return Shot("5-quarry-panel");
                gm.SetInventoryOpen(false);
            }

            gm.ExitToTitle();
            yield return null;
            SaveSystem.Delete(info);
            Debug.Log("[WindTest] WINDTEST FINISHED failures=" + failed);
            Application.Quit(failed == 0 ? 0 : 1);
        }
    }
}
