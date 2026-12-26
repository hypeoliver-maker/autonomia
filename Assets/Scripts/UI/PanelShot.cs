using System.Collections;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// A picture of every machine's panel at work, idle and stuck: start with "-panelshot -shotdir FOLDER" (a window, not
    /// -nographics; it quits by itself). The machines stand still while the pictures are taken, so each shows exactly the state it was given.
    /// </summary>
    public sealed class PanelShot : MonoBehaviour
    {
        public static bool Requested => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-panelshot") >= 0;

        string dir = ".";
        Vector3Int at;
        int n;

        void Awake() => Application.runInBackground = true;

        static ItemStack Of(ItemId id, int n = 1) => ItemStack.Of(id, n);

        IEnumerator Shot(BlockType type, string name, System.Action<BlockEntity> state)
        {
            var gm = GameManager.Instance;
            gm.World.SetBlock(at.x, at.y, at.z, BlockType.Air);
            yield return null;
            gm.World.SetBlock(at.x, at.y, at.z, type);
            yield return null;
            var e = Machines.Instance.Get(at);
            if (e == null) { Debug.LogError("[PanelShot] FAIL no machine in " + type); yield break; }
            Machines.Instance.enabled = false;
            state?.Invoke(e);
            gm.OpenScreen(UiScreen.Machine, e);
            yield return new WaitForSecondsRealtime(0.25f);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, $"{++n:00}-{type}{(name.Length > 0 ? "-" + name : "")}.png"));
            yield return new WaitForSecondsRealtime(0.25f);
            gm.SetInventoryOpen(false);
            Machines.Instance.enabled = true;
            yield return null;
        }

        static void Run(BlockEntity e, float share)
        {
            e.PowerWantW = Machines.DrawW(e);
            e.PowerW = e.PowerWantW * share;
            e.Running = share > 0f;
        }

        IEnumerator Start()
        {
            yield return null;
            var gm = GameManager.Instance;
            var args = System.Environment.GetCommandLineArgs();
            int k = System.Array.IndexOf(args, "-shotdir");
            if (k >= 0 && k + 1 < args.Length) dir = args[k + 1];
            System.IO.Directory.CreateDirectory(dir);
            var info = SaveSystem.Create("panelshot-temp", 777);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(3f);
            var p = gm.Player.transform.position;
            at = new Vector3Int(Mathf.FloorToInt(p.x) + 2, Mathf.FloorToInt(p.y) + 3, Mathf.FloorToInt(p.z));
            gm.Inventory.Add(ItemId.IronIngot, 24); gm.Inventory.Add(ItemId.Coal, 8);

            yield return Shot(BlockType.ClayKiln, "", e => { e.Slots[0] = Of(ItemId.IronOreChunk, 12); e.Slots[1] = Of(ItemId.Coal, 5); e.Slots[2] = Of(ItemId.IronIngot, 3); e.Fuel = 5f; e.FuelMax = 8f; e.Progress = 6f; });
            yield return Shot(BlockType.ElectricFurnace, "works", e => { e.Slots[0] = Of(ItemId.IronOreChunk, 12); e.Slots[1] = Of(ItemId.IronIngot, 3); e.Progress = Machines.SmeltTime(e.Slots[0]) * 0.6f; Run(e, 1f); });
            yield return Shot(BlockType.IndustrialElectricFurnace, "no-power", e => { e.Slots[0] = Of(ItemId.IronOreChunk, 12); e.Progress = 1.2f; Run(e, 0f); });
            yield return Shot(BlockType.TitaniumFurnace, "half-power", e => { e.Slots[0] = Of(ItemId.IronOreChunk, 12); e.Progress = 0.9f; Run(e, 0.5f); });
            yield return Shot(BlockType.BlastFurnace, "empty", null);
            yield return Shot(BlockType.Grinder, "no-crank", e => { e.Slots[0] = Of(ItemId.IronIngot, 4); e.Progress = Machines.GrindClicks * 0.6f; });
            yield return Shot(BlockType.Macerator, "works", e => { e.Slots[0] = Of(ItemId.IronOreChunk, 12); e.Slots[1] = Of(ItemId.IronDust, 6); e.Progress = Machines.ProcessSeconds(e.Type) * 0.65f; Run(e, 1f); });
            yield return Shot(BlockType.IngotSmasher, "works", e => { e.Slots[0] = Of(ItemId.IronIngot, 12); e.Slots[1] = Of(ItemId.IronPlate, 6); e.Progress = Machines.ProcessSeconds(e.Type) * 0.6f; Run(e, 1f); });
            yield return Shot(BlockType.TitaniumSmasher, "full", e => { e.Slots[0] = Of(ItemId.IronIngot, 12); e.Slots[1] = Of(ItemId.CopperPlate, 64); Run(e, 0f); });
            yield return Shot(BlockType.Generator, "works", e => { e.Slots[0] = Of(ItemId.Coal, 9); e.FuelMax = 80f; e.Fuel = 52f; });
            yield return Shot(BlockType.GasolineGenerator, "works", e => { e.Slots[0] = Of(ItemId.Gasoline, 9); e.FuelMax = 40f; e.Fuel = 28f; });
            yield return Shot(BlockType.TitaniumGenerator, "idle", null);
            yield return Shot(BlockType.UraniumReactor, "works", e => { e.Slots[0] = Of(ItemId.UraniumRod, 2); e.FuelMax = 400f; e.Fuel = 300f; });
            yield return Shot(BlockType.SolarPanel, "day", e => { e.PowerW = Machines.PeakSolarW(e.Type) * 0.7f; });
            yield return Shot(BlockType.TitaniumSolarPanel, "night", null);
            yield return Shot(BlockType.Windmill, "works", e => { e.Slots[0] = Of(ItemId.WindTurbine); e.PowerW = 420f; });
            yield return Shot(BlockType.BatteryBox, "charging", e => { e.Energy = Machines.CapacityWh(e) * 0.32f; e.PowerW = 640f; });
            yield return Shot(BlockType.AdvancedIndustrialBatteryBox, "giving", e => { e.Energy = Machines.CapacityWh(e) * 0.8f; e.PowerW = -12000f; e.Slots[0] = new ItemStack { id = (ushort)ItemId.BasicDrill, count = 1, wear = 30 }; });
            yield return Shot(BlockType.ChargingTable, "", e => { e.Energy = Machines.CapacityWh(e) * 0.5f; });
            yield return Shot(BlockType.Refinery, "works", e => { e.Fluid = BlockType.Oil; e.FluidAmount = Tier2Settings.RefineryLitres * 0.6f; e.Slots[0] = Of(ItemId.Gasoline, 5); e.Progress = Machines.RefinerySeconds(e.Type) * 0.55f; Run(e, 1f); });
            yield return Shot(BlockType.RubberExtractor, "works", e => { e.Fluid = BlockType.LiquidRubber; e.FluidAmount = RubberSettings.ExtractorLitres * 0.4f; e.Progress = Machines.ExtractorSeconds(e.Type) * 0.7f; Run(e, 1f); });
            yield return Shot(BlockType.FluidTank, "", e => { e.Fluid = BlockType.Oil; e.FluidAmount = Machines.TankLitres * 0.45f; });
            yield return Shot(BlockType.FluidPump, "", e => { e.Fluid = BlockType.Water; e.FluidAmount = 12f; e.Running = true; e.PowerWantW = e.PowerW = Machines.FluidPumpW; });
            yield return Shot(BlockType.GroundPump, "", e => e.PowerWantW = Tier2Settings.PumpW);
            yield return Shot(BlockType.AutoTreeTap, "", e => { e.Fluid = BlockType.LiquidRubber; e.FluidAmount = RubberSettings.TapLitres * 0.7f; });
            yield return Shot(BlockType.ItemPump, "", e => { e.Running = true; e.Progress = Machines.PumpInterval(e) * 0.6f; });
            yield return Shot(BlockType.ValvePipe, "", null);
            yield return Shot(BlockType.SortingPipe, "", null);
            yield return Shot(BlockType.TeleportPipe, "", null);
            yield return Shot(BlockType.AutoFarm, "", e => { e.Slots[0] = ItemStack.Of((ushort)Crops.Seed((CropKind)0), 12); e.FuelMax = 40; e.Fuel = 22; Run(e, 1f); });
            yield return Shot(BlockType.AutoCraftingTable, "works", e => { e.Slots[0] = ItemStack.Of((ushort)BlockType.Log, 5); });
            yield return Shot(BlockType.AutoCraftingTable5, "", null);
            yield return Shot(BlockType.ResearchTable, "", null);
            yield return Shot(BlockType.ServerRack, "works", e => { for (int i = 0; i < 2; i++) e.Slots[i] = Of(ItemId.ProcessorBlade); Run(e, 1f); e.PowerWantW = e.PowerW = 1f; });
            yield return Shot(BlockType.ArmorWorkbench, "", null);
            yield return Shot(BlockType.ArmorWorkbench, "claw", e => e.Slots[0] = Of(ItemId.PowerClaw));
            yield return Shot(BlockType.Quarry, "works", e => { var q = e.Quarry = new Quarry { StartY = 60, Layer = 34, Floor = 10, Started = true, Mined = 5210, Status = "Running", Moving = true }; q.InputW = q.AvailableW = q.PowerDraw; e.Slots[0] = ItemStack.Of((ushort)BlockType.SoftStone, 64); });
            yield return Shot(BlockType.Quarry, "full", e => { e.Quarry = new Quarry { StartY = 60, Layer = 20, Floor = 10, Started = true, Mined = 8210, Status = "Storage full" }; for (int i = 0; i < e.Slots.Length; i++) e.Slots[i] = ItemStack.Of((ushort)BlockType.SoftStone, 64); });
            yield return Shot(BlockType.IronCrate, "", e => e.Slots[0] = Of(ItemId.IronIngot, 9));

            gm.OpenScreen(UiScreen.CraftingTable, null);
            yield return new WaitForSecondsRealtime(0.4f);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "90-crafting.png"));
            yield return new WaitForSecondsRealtime(0.3f);
            gm.SetInventoryOpen(false);
            gm.ExitToTitle();
            SaveSystem.Delete(info);
            Debug.Log("[PanelShot] DONE " + n);
            Application.Quit();
        }
    }
}
