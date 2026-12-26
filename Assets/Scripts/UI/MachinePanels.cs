using UnityEngine;
using static Autonomia.Workshop;

namespace Autonomia
{
    /// <summary>
    /// What stands above the backpack for every kind of machine (Oliver, 26 Dec 2026): in on the left, the machine's own picture
    /// filling up red in the middle, out on the right, its power under it. The parts are in MachineFace.cs, the pictures in PanelArt.cs.
    /// Numbers stay few and explanations are only told when the mouse is over something.
    /// </summary>
    public static partial class ContainerUI
    {
        static bool Over(Rect r) => r.Contains(Event.current.mousePosition);

        static void DrawMachine(GameManager gm, Rect top, ref ItemStack held, float s)
        {
            var m=machine;
            if (gm.World.GetBlock(m.Pos.x,m.Pos.y,m.Pos.z)!=m.Type)
            {
                Text(top,"This block is gone.");
                return;
            }
            switch (m.Type)
            {
                case BlockType.Crate: case BlockType.IronCrate: case BlockType.BronzeCrate: case BlockType.TitaniumCrate: case BlockType.GoldCrate:
                    DrawCrate(m,top,ref held,s);
                    break;
                case BlockType.ClayKiln:
                {
                    // The fire stands between what goes in and what burns, and goes down with the heat.
                    Slot(At(top,24,4,54,54),m.Slots,0,ref held,s);
                    var fuel=At(top,24,130,54,54);
                    Slot(fuel,m.Slots,1,ref held,s);
                    MachineFace.Ghost(fuel,m.Slots[1],(ushort)ItemId.Coal,"Something that burns");
                    var fire=MachineFace.Picture(At(top,24,66,54,56),PanelArt.Flame,m.FuelMax>0?m.Fuel/m.FuelMax:0,Machines.Works(m));
                    if (Over(fire)) Hint(m.Fuel>0?"Heat left":"No fire");
                    MachineFace.Picture(At(top,112,40,244,110),PanelArt.Arrow,Machines.SmeltProgress(m),Machines.Works(m));
                    var made=At(top,384,65,60,60);
                    Slot(made,m.Slots,2,ref held,s);
                    if (Recipes.SmeltFor(m.Slots[0].id)!=null && !Machines.HasWork(m) && !m.Slots[2].IsEmpty) MachineFace.Stuck(made,"Full: take it out");
                    break;
                }
                case BlockType.ElectricFurnace:
                case BlockType.TitaniumFurnace: case BlockType.IndustrialElectricFurnace: case BlockType.BlastFurnace:
                    DrawWork(m,top,Machines.SmeltProgress(m),!m.Slots[0].IsEmpty && Recipes.SmeltFor(m.Slots[0].id)!=null,ref held,s);
                    break;
                case BlockType.Macerator:
                case BlockType.TitaniumMacerator: case BlockType.IndustrialMacerator:
                case BlockType.TitaniumSmasher: case BlockType.IngotSmasher:
                    DrawWork(m,top,m.Progress/Machines.ProcessSeconds(m.Type),!m.Slots[0].IsEmpty && Machines.ProcessResult(m.Type,m.Slots[0].id,out _,out _),ref held,s);
                    break;
                case BlockType.Grinder:
                {
                    // Turned by the crank on top of it (Machines/Processing.cs), so that is where the crank is drawn.
                    Slot(At(top,24,84,60,60),m.Slots,0,ref held,s);
                    Slot(At(top,384,84,60,60),m.Slots,1,ref held,s);
                    MachineFace.Picture(At(top,164,58,140,136),PanelArt.Millstone,m.Progress/Machines.GrindClicks,m.Progress>0f);
                    bool fitted=gm.World.GetBlock(m.Pos.x,m.Pos.y+1,m.Pos.z)==BlockType.Crank;
                    var crank=At(top,209,2,50,50);
                    var keep=GUI.color;
                    if (!fitted) GUI.color=new Color(1f,1f,1f,.3f);
                    Icon(Inset(crank,4),(ushort)BlockType.Crank);
                    GUI.color=keep;
                    if (!fitted) MachineFace.Stuck(crank,"Fit a crank on top of the grinder");
                    else if (Over(crank)) Hint($"Right-click the crank to turn it\n{Machines.GrindClicks} times for one");
                    break;
                }
                case BlockType.Generator:
                case BlockType.TitaniumGenerator: case BlockType.GasolineGenerator: case BlockType.UraniumReactor:
                {
                    float genW=Machines.GeneratorOutputW(m.Type);
                    var burns=At(top,24,64,60,60);
                    Slot(burns,m.Slots,0,ref held,s);
                    MachineFace.Ghost(burns,m.Slots[0],(ushort)(m.Type==BlockType.Generator?ItemId.Coal:m.Type==BlockType.UraniumReactor?ItemId.UraniumRod:ItemId.Gasoline));
                    // The picture is the fuel that is burning: full when it was lit, empty when it is gone.
                    var burning=MachineFace.Picture(At(top,104,20,150,148),PanelArt.Of(m.Type),m.FuelMax>0?m.Fuel/m.FuelMax:0,m.Fuel>0);
                    if (Over(burning)) Hint(m.Fuel>0?$"Burns {m.Fuel:0} s more":"Not burning");
                    MachineFace.Output(At(top,280,50,176,92),m.Fuel>0?genW:0,genW);
                    break;
                }
                case BlockType.SolarPanel:
                case BlockType.IndustrialSolarPanel:
                case BlockType.TitaniumSolarPanel: case BlockType.AdvancedIndustrialSolarPanel:
                {
                    float peak=Machines.PeakSolarW(m.Type);
                    var sun=MachineFace.Picture(At(top,30,10,190,174),PanelArt.SunDisc,m.PowerW/peak,m.PowerW>0);
                    if (Over(sun)) Hint("Most at noon under a clear sky, nothing at night");
                    MachineFace.Output(At(top,260,50,196,92),m.PowerW,peak);
                    break;
                }
                case BlockType.Windmill:
                    var hub=At(top,24,64,60,60);
                    Slot(hub,m.Slots,Machines.TurbineSlot,ref held,s);
                    MachineFace.Ghost(hub,m.Slots[Machines.TurbineSlot],(ushort)ItemId.WindTurbine);
                    WindmillPanel.Draw(m,top);
                    break;
                case BlockType.BatteryBox:
                case BlockType.IndustrialBatteryBox:
                case BlockType.TitaniumBatteryBox: case BlockType.AdvancedIndustrialBatteryBox:
                case BlockType.ChargingTable:
                case BlockType.IndustrialChargingTable:
                case BlockType.TitaniumChargingTable: case BlockType.AdvancedChargingTable:
                {
                    var tool=At(top,16,62,60,60);
                    Slot(tool,m.Slots,0,ref held,s);
                    MachineFace.Ghost(tool,m.Slots[0],(ushort)ItemId.BasicDrill,"Charges what you put here");
                    ChargingPanel.Draw(m,At(top,104,28,360,150));
                    break;
                }
                case BlockType.ItemPump:
                case BlockType.FluidPump:
                case BlockType.FluidTank:
                case BlockType.GroundPump:   // tier 2 pump (Machines/GroundPump.cs)
                case BlockType.AutoTreeTap:  // automatic tree tap (Machines/RubberLine.cs)
                case BlockType.ChunkTotem:   // chunk totem screen (Machines/ChunkTotem.cs)
                case BlockType.ValvePipe: case BlockType.SortingPipe: case BlockType.TeleportPipe: case BlockType.TeleportCable:   // the tier 2 pipes (Machines/PipeUI.cs)
                    TransportUI.Draw(m,At(top,0,5,468,184),s,text,held);
                    break;
                case BlockType.TitaniumRefinery: case BlockType.Refinery:   // oil in from the waterproof pipes, gasoline out (Machines/Industrial.cs)
                    DrawStill(m,top,Tier2Settings.RefineryLitres,IndustrialSettings.RefineryOilPerBatch,m.Progress/Machines.RefinerySeconds(m.Type),
                        $"{IndustrialSettings.RefineryOilPerBatch:0} L of oil make {Machines.RefineryGasoline(m.Type)} gasoline\nThe oil comes in through waterproof pipes",ref held,s);
                    break;
                case BlockType.TitaniumExtractor: case BlockType.RubberExtractor:   // liquid rubber in from its tanks, rubber out (Machines/RubberLine.cs)
                    DrawStill(m,top,RubberSettings.ExtractorLitres,RubberSettings.ExtractorLitresPerBatch,m.Progress/Machines.ExtractorSeconds(m.Type),
                        $"{RubberSettings.ExtractorLitresPerBatch:0} L of liquid rubber make {RubberSettings.ExtractorRubberPerBatch} rubber\nIt comes in from a tank",ref held,s);
                    break;
                case BlockType.AutoFarm:
                case BlockType.IndustrialAutoFarm:
                case BlockType.AdvancedAutoFarm:
                    DrawFarm(m,top,ref held,s);
                    break;
                case BlockType.AutoCraftingTable: case BlockType.AutoCraftingTable4: case BlockType.AutoCraftingTable5: DrawAutoTable(m,top,ref held,s); break;
                case BlockType.ResearchTable: DrawResearch(m,top,ref held,s); break;
                case BlockType.ServerRack: DrawRack(m,top,ref held,s); break;
                case BlockType.ArmorWorkbench: DrawArmorBench(m,top,ref held,s); break;
                case BlockType.Quarry: case BlockType.TitaniumQuarry:
                case BlockType.AdvancedQuarry:
                    DrawQuarry(m,top,ref held,s);
                    break;
            }
        }

        /// <summary>One thing in, one thing out, on power: furnaces, macerators and smashers. takes: it can do something with what is in it.</summary>
        static void DrawWork(BlockEntity m, Rect top, float done, bool takes, ref ItemStack held, float s)
        {
            var into=At(top,24,44,60,60);
            var made=At(top,384,44,60,60);
            Slot(into,m.Slots,0,ref held,s);
            Slot(made,m.Slots,1,ref held,s);
            MachineFace.Picture(At(top,98,6,272,136),PanelArt.Of(m.Type),done,m.PowerW>0f);
            if (takes && !Machines.HasWork(m)) MachineFace.Stuck(made,"Full: take it out");
            else if (!takes && !m.Slots[0].IsEmpty) MachineFace.Stuck(into,m.Type==BlockType.BlastFurnace || !Machines.IsElectricFurnace(m.Type)?"It can do nothing with this":"This needs a hotter furnace");
            MachineFace.Power(m,At(top,24,156,420,26));
        }

        /// <summary>A liquid in, pieces out, on power: the refinery and the rubber extractor.</summary>
        static void DrawStill(BlockEntity m, Rect top, float litres, float batch, float done, string about, ref ItemStack held, float s)
        {
            MachineFace.Tank(At(top,24,6,60,136),m.Fluid,m.FluidAmount,litres);
            var made=At(top,384,44,60,60);
            Slot(made,m.Slots,0,ref held,s);
            var picture=MachineFace.Picture(At(top,98,6,272,136),PanelArt.Of(m.Type),done,m.PowerW>0f);
            if (Over(picture)) Hint(about);
            if (!Machines.HasWork(m) && m.FluidAmount>=batch && !m.Slots[0].IsEmpty) MachineFace.Stuck(made,"Full: take it out");
            MachineFace.Power(m,At(top,24,156,420,26));
        }

        /// <summary>An automatic farming block (Farming/FarmMachine.cs): the locked seed store, what is ripe, and the harvest.</summary>
        static void DrawFarm(BlockEntity m, Rect top, ref ItemStack held, float s)
        {
            int tier=Machines.FarmTier(m.Type), field=2*FarmSettings.Radius[tier]+1;
            for (int i=0;i<Machines.SeedSlots;i++)
            {
                var r=At(top,1+i*52,4,50,50);
                Slot(r,m.Slots,i,ref held,s);
                ushort seed=(ushort)Crops.Seed((CropKind)i);
                MachineFace.Ghost(r,m.Slots[i],seed);
                // a little padlock in the corner
                Fill(At(r,38,8,6,1),Ink); Fill(At(r,38,8,1,4),Ink); Fill(At(r,43,8,1,4),Ink);
                Fill(At(r,36,11,10,7),Ink); Fill(At(r,37,12,8,5),Gold); Fill(At(r,40,13,2,3),Ink);
                if (Over(r)) Hint((m.Slots[i].IsEmpty?"":m.Slots[i].count+" x ")+ItemInfo.Name(seed)+"\nIt plants these. They stay in until you break the block");
            }
            var state=Machines.StateOf(m);
            int crops=Mathf.RoundToInt(m.FuelMax), ripe=Mathf.RoundToInt(m.Fuel);
            var plant=MachineFace.Picture(At(top,286,0,66,62),PanelArt.Plant,crops>0?ripe/(float)crops:0f,m.Running);
            Text(At(top,362,4,104,30),$"{ripe} / {crops}",20,crops>0?Ink:Muted,-1,true);
            Text(At(top,362,32,104,20),$"{field} x {field}",13,Muted,-1);
            if (Over(plant) || Over(At(top,362,4,104,48))) Hint($"{ripe} of {crops} crops are ripe\nIt tends {field} x {field} blocks");
            MachineFace.Power(At(top,1,66,466,26),m.PowerW,Machines.DrawW(m),state==Machines.FarmState.Working);
            for (int i=Machines.SeedSlots;i<m.Slots.Length;i++)
            {
                int n=i-Machines.SeedSlots;
                Slot(At(top,1+n%9*52,109+n/9*52,50,50),m.Slots,i,ref held,s);
            }
            int rows=(m.Slots.Length-Machines.SeedSlots+8)/9;
            if (state==Machines.FarmState.OutputFull) MachineFace.Stuck(At(top,-3,105,474,rows*52+6),"Full: take the harvest out");
        }

        static void DrawQuarry(BlockEntity m, Rect top, ref ItemStack held, float s)
        {
            var q=m.Quarry;
            if (q==null) { Text(top,"Missing survey"); return; }
            // The drill is as far down as the quarry is.
            var bit=MachineFace.Picture(At(top,0,0,96,130),PanelArt.DrillBit,q.Fraction,q.Moving);
            var target=q.Target;
            if (Over(bit)) Hint($"{q.Fraction:P1} done, up to {q.RemainingEstimate} blocks left"+(q.Skipped>0?$"\n{q.Skipped} columns left alone":"")+$"\nNow at {target.x}, {target.y}, {target.z}");
            string status=q.Complete?"Complete":!q.Started?"Ready":q.Paused?"Paused":q.Status;
            bool runs=status=="Running" || status=="Surveying", trouble=q.Started && !q.Complete && !q.Paused && !runs && status!="Idle";
            TextToFit(At(top,112,2,226,30),status,19,trouble?Red:Ink,-1,true);
            if (!q.Complete && Button(At(top,352,0,116,34),!q.Started?"Start":q.Paused?"Resume":"Pause",true))
                ContainerOps.Run(new UiOp { Kind = UiOpKind.QuarryButton });
            Figure(At(top,112,38,110,52),Mathf.Max(0,q.StartY-q.Layer).ToString(),"deep");
            Figure(At(top,232,38,110,52),q.Mined.ToString(),"mined");
            Figure(At(top,352,38,116,52),$"{q.Fraction:P0}","done");
            MachineFace.Power(At(top,112,98,356,26),q.InputW,q.PowerDraw,q.Started && !q.Paused && !q.Complete);
            if (m.Energy>0.01f && m.Energy<Quarry.BufferWh && Over(At(top,112,98,356,26))) Hint($"Saves up for the next block: {m.Energy:0.##} / {Quarry.BufferWh:0} Wh\nNeeds {q.PowerDraw:0} W, there is {q.AvailableW:0} W");
            for (int i=0;i<m.Slots.Length;i++)
                Slot(At(top,1+i%9*52,142+i/9*52,50,50),m.Slots,i,ref held,s);
            if (status=="Storage full") MachineFace.Stuck(At(top,-3,138,474,(m.Slots.Length+8)/9*52+6),"Full: take something out, or join a pipe");
        }

        /// <summary>A big number with one small word under it.</summary>
        static void Figure(Rect r, string number, string word)
        {
            float wide=r.width/Scale;
            TextToFit(At(r,0,0,wide,30),number,22,Ink,-1,true);
            Text(At(r,0,28,wide,20),word,13,Muted,-1);
        }
    }
}
