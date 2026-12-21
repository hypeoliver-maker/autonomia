using UnityEngine;
using static Autonomia.Workshop;

namespace Autonomia
{
    /// <summary>Transport controls and storage readouts within the shared workshop panel.</summary>
    public static class TransportUI
    {
        public static bool Handles(BlockType t) => t == BlockType.ItemPump || t == BlockType.FluidPump || t == BlockType.FluidTank ||
                                                   t == BlockType.GroundPump || t == BlockType.ChunkTotem ||
                                                   t == BlockType.AutoTreeTap;   // the refinery has its own panel (UI/ContainerUI.cs)

        static string Fluid(BlockType f) => f == BlockType.Air ? "Empty" : ItemInfo.Name((ushort)f);

        static string Litres(float l) => Mathf.RoundToInt(l).ToString("N0");

        static void Storage(Rect area, BlockType fluid, float amount, float capacity, string label)
        {
            float fraction = capacity > 0 ? Mathf.Clamp01(amount / capacity) : 0;
            Text(At(area,10,5,210,28),label,16,Ink,-1,true);
            Text(At(area,220,5,238,28),$"{Litres(amount)} / {Litres(capacity)} L",16,Ink,1,true);

            // Give dark oil a warm meniscus so the fill level stays legible.
            var bar = At(area,10,42,448,27);
            Bevel(bar,Dark,true);
            var well = Inset(bar,3);
            bool oil = fluid == BlockType.Oil, rubber = fluid == BlockType.LiquidRubber;
            var body = oil ? Hex(0x201c2b) : rubber ? Hex(0xd9cda6) : Hex(0x387aab);
            var surface = oil ? Gold : rubber ? Hex(0xf7f1da) : Hex(0x89d7ee);
            well.width *= fraction;
            if (well.width > 0)
            {
                Fill(well,body);
                Fill(new Rect(well.x,well.y,well.width,well.height*.22f),surface);
                Fill(new Rect(well.xMax-Mathf.Min(2*Scale,well.width),well.y,Mathf.Min(2*Scale,well.width),well.height),surface);
            }
            Text(At(area,10,79,216,25),fraction.ToString("P0")+" full",14,Muted,-1);
            Text(At(area,178,79,280,25),Litres(Mathf.Max(0,capacity-amount))+" L free",14,Muted,1);
        }

        static void Rating(Rect area,float flow,float watts)
        {
            Text(At(area,10,107,225,25),$"Rated flow   {flow:0.#} L/s",14,Muted,-1);
            Text(At(area,236,107,222,25),$"Rated draw   {watts:0} W",14,Moss,1,true);
        }

        public static void Draw(BlockEntity m, Rect area, float s, GUIStyle text)
        {
            switch (m.Type)
            {
                case BlockType.ItemPump:
                {
                    var rates = Machines.PumpIntervals;
                    int i = System.Array.IndexOf(rates,Machines.PumpInterval(m));
                    if (i < 0) i = System.Array.IndexOf(rates,Machines.DefaultPumpInterval);
                    Text(At(area,10,4,270,24),"Transfer interval",15,Ink,-1,true);
                    int was = i;
                    if (Button(At(area,10,37,42,34),"<",false,i>0)) i--;
                    if (Button(At(area,248,37,42,34),">",false,i<rates.Length-1)) i++;
                    if (i != was) ContainerOps.Run(new UiOp { Kind = UiOpKind.PumpInterval, Value = rates[Mathf.Clamp(i,0,rates.Length-1)] });   // through the host in multiplayer
                    Text(At(area,54,37,192,34),$"1 item / {Machines.PumpInterval(m):0.#} s",16,Ink,0,true);
                    Text(At(area,296,37,162,34),$"{Machines.ItemPumpW(Machines.PumpInterval(m)):0} W",16,Moss,1,true);
                    Text(At(area,10,90,116,24),"Transfer",14,Muted,-1);
                    Meter(At(area,108,95,350,16),m.Progress/Machines.PumpInterval(m),false);
                    break;
                }
                case BlockType.FluidPump:
                    Text(At(area,10,5,230,28),"Fluid buffer",16,Ink,-1,true);
                    Text(At(area,246,5,212,28),m.Running ? "Pumping" : "Idle",15,m.Running?Moss:Muted,1,true);
                    Bevel(At(area,10,41,448,42),Paper,true);
                    Text(At(area,23,41,240,42),Fluid(m.Fluid),16,Ink,-1,true);
                    Text(At(area,263,41,182,42),Litres(m.FluidAmount)+" L",16,Ink,1,true);
                    Rating(area,Machines.FluidPumpLps,Machines.FluidPumpW);
                    break;
                case BlockType.FluidTank:
                    Storage(area,m.Fluid,m.FluidAmount,Machines.TankLitres,Fluid(m.Fluid));
                    break;
                case BlockType.AutoTreeTap:
                {
                    // Automatic tree tap (Machines/RubberLine.cs): its own small canister and what it is doing.
                    Storage(area,BlockType.LiquidRubber,m.FluidAmount,RubberSettings.TapLitres,"Liquid rubber");
                    bool tree = Machines.Instance != null && Machines.Instance.OnRubberTree(m);
                    string doing = !tree ? "No rubber tree here" : m.Running ? "Tapping" : "Join a tank with room (waterproof pipes)";
                    Text(At(area,10,107,285,25),doing,14,m.Running ? Moss : tree ? Ink : Red,-1,true);
                    Text(At(area,296,107,162,25),$"{RubberSettings.TapLitresPerDay:0} L a day",14,Muted,1);
                    break;
                }
                case BlockType.GroundPump:
                {
                    var info = Machines.Instance?.PumpStatus(m.Pos);
                    int depth = info?.LiquidDepth ?? -1;
                    string found = info == null ? "Checking below pump" : depth < 0 ?
                        $"No liquid within {Tier2Settings.PumpDepth} blocks" : $"{Fluid(info.Liquid)} at depth {depth}";
                    Text(At(area,10,0,292,27),found,16,Ink,-1,true);
                    Text(At(area,298,0,160,27),$"Pipe length   {info?.Pipe ?? 0}",14,Muted,1);
                    // The last block is the liquid itself, so the pipe ends one block above it.
                    float fraction = info?.Reached == true ? 1f : depth > 1 ? info.Pipe/(depth-1f) : 0f;
                    Meter(At(area,10,32,448,14),fraction,false);
                    string status = info?.Blocked ?? (m.Running ? "Pumping" : info?.Reached == true ?
                        "Pipe in liquid" : depth >= 0 ? "Laying pipe" : "Idle");
                    Text(At(area,10,50,448,26),status,14,info?.Blocked!=null?Red:Ink,-1,true);
                    Text(At(area,10,77,448,24),"Pumped this session   "+Litres(info?.Pumped ?? 0f)+" L",14,Muted,-1);
                    Rating(area,Tier2Settings.PumpLps,Tier2Settings.PumpW);
                    break;
                }
                case BlockType.ChunkTotem:
                {
                    // Chunk totem (Machines/ChunkTotem.cs): click a chunk to keep it loaded; north (+z) is up, the totem in the middle.
                    var home = Machines.ChunkOf(m.Pos);
                    for (int row = 0; row < 3; row++)
                        for (int col = 0; col < 3; col++)
                        {
                            int dx = col - 1, dz = 1 - row;
                            var cell = At(area,10+col*47,1+row*47,44,44);
                            bool inside = Machines.InWorld(home + new Vector2Int(dx,dz));
                            bool kept = inside && Machines.Keeps(m,dx,dz);
                            if (Button(cell,"",kept,inside)) ContainerOps.Run(new UiOp { Kind = UiOpKind.TotemToggle, Index = dx, Extra = dz });
                            if (kept) Fill(Inset(cell,9),Green);
                            if (dx == 0 && dz == 0) Icon(Inset(cell,kept?11:7),(ushort)BlockType.ChunkTotem);
                        }
                    int n = Machines.Instance != null ? Machines.Instance.KeptCount(m) : 0;
                    Text(At(area,172,4,286,30),n == 1 ? "1 chunk loaded" : $"{n} chunks loaded",17,Ink,-1,true);
                    if (Button(At(area,172,46,286,40),"Show loaded chunks",Machines.ShowKeptChunks)) Machines.ShowKeptChunks = !Machines.ShowKeptChunks;
                    Text(At(area,172,104,286,24),"North is up",13,Muted,-1);
                    break;
                }
            }
        }
    }
}
