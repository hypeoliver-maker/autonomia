using UnityEngine;
using static Autonomia.Workshop;

namespace Autonomia
{
    /// <summary>Transport controls and storage readouts within the shared workshop panel.</summary>
    public static class TransportUI
    {
        public static bool Handles(BlockType t) => t == BlockType.ItemPump || t == BlockType.FluidPump || t == BlockType.FluidTank ||
                                                   t == BlockType.GroundPump || t == BlockType.ChunkTotem || Machines.IsPipeEntity(t) ||   // valve, sorting, teleport pipes (Machines/PipeUI.cs)
                                                   t == BlockType.AutoTreeTap;   // the refinery has its own panel (UI/ContainerUI.cs)

        static bool Over(Rect r) => r.Contains(Event.current.mousePosition);
        static string Fluid(BlockType f) => f == BlockType.Air ? "Empty" : ItemInfo.Name((ushort)f);

        /// <summary>What is in it and how much, beside its picture.</summary>
        static void Amount(Rect area, BlockType fluid, float litres, float most)
        {
            bool any = litres > 0f && fluid != BlockType.Air;
            TextToFit(At(area,230,38,230,34),any ? ItemInfo.Name((ushort)fluid) : "Empty",22,any ? Ink : Muted,-1,true);
            TextToFit(At(area,230,72,230,26),most > 0f ? $"{Mathf.RoundToInt(litres)} / {Mathf.RoundToInt(most)} L" : $"{Mathf.RoundToInt(litres)} L",17,Muted,-1);
        }

        public static void Draw(BlockEntity m, Rect area, float s, GUIStyle text, ItemStack held = default)
        {
            switch (m.Type)
            {
                case BlockType.ItemPump: PipeUI.Pump(m,area); break;   // no power: a switch, a speed and a front (Machines/PipeUI.cs)
                case BlockType.ValvePipe: PipeUI.Valve(m,area); break;
                case BlockType.SortingPipe: PipeUI.Sorting(m,area,held); break;
                case BlockType.TeleportPipe:
                case BlockType.TeleportCable: PipeUI.Teleport(m,area); break;
                case BlockType.FluidPump:
                {
                    var drop = MachineFace.Picture(At(area,60,0,140,134),PanelArt.Drop,m.Running ? 1f : 0f,m.Running);
                    if (Over(drop)) ContainerUI.Hint(m.Running ? "Pumping" : "Nothing to pump, or nowhere to pump it");
                    Amount(area,m.Fluid,m.FluidAmount,0f);
                    MachineFace.Power(At(area,24,151,420,26),m.PowerW,Machines.FluidPumpW,m.PowerWantW > 0f);
                    break;
                }
                case BlockType.FluidTank:
                    MachineFace.Tank(At(area,74,2,130,176),m.Fluid,m.FluidAmount,Machines.TankLitres);
                    Amount(area,m.Fluid,m.FluidAmount,Machines.TankLitres);
                    break;
                case BlockType.AutoTreeTap:
                {
                    // Automatic tree tap (Machines/RubberLine.cs): its own small canister.
                    MachineFace.Tank(At(area,74,2,130,140),BlockType.LiquidRubber,m.FluidAmount,RubberSettings.TapLitres);
                    Amount(area,BlockType.LiquidRubber,m.FluidAmount,RubberSettings.TapLitres);
                    bool tree = Machines.Instance != null && Machines.Instance.OnRubberTree(m);
                    if (!tree || !m.Running) Text(At(area,10,152,448,25),tree ? "Join it to a tank with room" : "No rubber tree here",15,tree ? Muted : Red,0,true);
                    if (Over(At(area,230,40,230,80))) ContainerUI.Hint($"{RubberSettings.TapLitresPerDay:0} L a day\nWaterproof pipes take it to a tank");
                    break;
                }
                case BlockType.GroundPump:
                {
                    // The pipe goes down until its end is in the liquid; the picture is how far it is.
                    var info = Machines.Instance?.PumpStatus(m.Pos);
                    int depth = info?.LiquidDepth ?? -1, pipe = info?.Pipe ?? 0;
                    // The last block is the liquid itself, so the pipe ends one block above it.
                    float fraction = info?.Reached == true ? 1f : depth > 1 ? pipe/(depth-1f) : 0f;
                    var hole = At(area,84,0,104,140);
                    Glass.Box(hole,new Color(0f,.05f,.10f,.66f),9*Scale);
                    var inside = Inset(hole,4);
                    if (depth >= 0) Glass.Box(new Rect(inside.x,inside.yMax-26*Scale,inside.width,26*Scale),info.Liquid==BlockType.Oil ? Hex(0x3a2f1a) : Hex(0x2f7fb8),6*Scale);
                    for (int i = 0; i < 12; i++)
                    {
                        bool laid = (i+.5f)/12f < fraction;
                        Fill(At(hole,43,8+i*9.6f,18,8.2f),laid ? PanelArt.Ember(m.Running ? Mathf.Repeat(i/12f-Time.unscaledTime,1f) : .5f) : new Color(.6f,.82f,.96f,.12f));
                    }
                    Glass.Ring(hole,new Color(.62f,.86f,1f,.42f),Mathf.Max(1f,1.4f*Scale),9*Scale);
                    if (Over(hole)) ContainerUI.Hint(info?.Reached == true ? $"{Fluid(info.Liquid)}, {depth} blocks down\n{Mathf.RoundToInt(info.Pumped)} L pumped since you came" : depth >= 0 ? $"{pipe} blocks of pipe laid" : "It looks for liquid below");
                    Text(At(area,212,30,250,34),depth >= 0 ? Fluid(info.Liquid) : info == null ? "" : "Nothing below",22,depth >= 0 ? Ink : Red,-1,true);
                    Text(At(area,212,64,250,26),depth >= 0 ? $"{Mathf.Min(pipe,depth)} / {Mathf.Max(0,depth-1)} deep" : "",17,Muted,-1);
                    if (info?.Blocked != null) TextToFit(At(area,212,94,250,26),info.Blocked,15,Red,-1,true);
                    MachineFace.Power(At(area,24,151,420,26),m.PowerW,Tier2Settings.PumpW,m.PowerWantW > 0f);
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
                    break;
                }
            }
        }
    }
}
