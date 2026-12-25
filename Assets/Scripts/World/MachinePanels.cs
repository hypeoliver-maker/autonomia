using UnityEngine;

namespace Autonomia
{
    // Original 32 px artwork. The atlas is baked once. No new materials or per-frame painting.
    internal static class MachinePanels
    {
        public const int ExtraTiles = 19; // one lid and service panel per design, plus the shared base
        const int Start = BlockInfo.BaseTileCount;
        const int N = BlockAtlas.Size;
        static readonly int[] Fronts = { 26, 27, 28, 29, 37, 42, 46, 36, 17 };
        public static bool IsFront(int tile) => System.Array.IndexOf(Fronts, tile) >= 0;

        // Designs of the power pass machines (BlockInfo.PowerFace): 1000 + a design = that design in bronze.
        // Industrial battery box = the battery box in bronze, macerator = the grinder in bronze, 101 = the ingot
        // smasher's own press, industrial solar panel = the solar panel in a bronze frame.
        const int Bronze = 1000, Smasher = 101, Monitor = 105;   // 105: the grid monitor (BlockInfo.MonitorTileStart)
        // Industrial tier 2 (21 Dec 2026): 2000 + a design = that design in gold (the advanced industrial machines);
        // 106 and 107 are the two work surfaces, 108 the flat gold of the golden power cable.
        const int Gold = 2000, LargeTable = 106, AutoTable = 107, GoldWire = 108, Extractor = 109;   // 109: the rubber extractor's front
        // The automatic farming blocks (Farming/FarmMachine.cs), after every other tile: the same design in green steel, bronze and gold.
        const int Farm = 120;
        // Tier 3 (24 Dec 2026): 3000 + a design = that design in titanium, with violet and ice blue for the brass and teal.
        const int Titan = 3000, Refinery = 110, Reactor = 111;
        // Order = the blocks from TitaniumFurnace on: furnace, macerator, smasher, battery box, solar panel, turbine, refinery, rubber extractor.
        static readonly int[] TitaniumDesigns = { Titan + 27, Titan + 42, Titan + Smasher, Titan + 37, Titan + 29, Titan + 26, Titan + Refinery, Titan + Extractor };
        // Order = BlockInfo.PowerFace designs: 0 industrial battery box, 1 macerator, 2 ingot smasher, 3 industrial solar panel,
        // 4 advanced battery box, 5 industrial furnace, 6 advanced solar panel, 7 gasoline generator (a red-lit bronze
        // generator), 8 industrial macerator, 9 golden power cable, 10 large crafting table, 11 automatic crafting table.
        static readonly int[] PowerDesigns =
        {
            Bronze + 37, Bronze + 42, Smasher, Bronze + 29,
            Gold + 37, Bronze + 27, Gold + 29, Bronze + 26, Gold + 42, GoldWire, LargeTable, AutoTable,
        };

        // Preserve the original front indices. The icon renderer also uses faces 0 and 2.
        public static int Face(int design, int face)
        {
            if (face == 0) return Start + design * 2;
            if (face == 3) return Start + design * 2 + 1;
            if (face == 1)
            {
                if (Fronts[design] == 36) return Start + design * 2;     // plain crate boards
                if (Fronts[design] == 17) return Start + design * 2 + 1; // kiln brickwork
                return Start + ExtraTiles - 1;
            }
            return Fronts[design];
        }

        // Supply native panels to the same bake as the landscape and inventory art.
        public static void PaintInto(Color32[] pixels)
        {
            int width = N * BlockInfo.TileCount;
            var panel = new Panel();
            for (int i = 0; i < Fronts.Length; i++)
            {
                Paint(Face(i, 2), Fronts[i], 2);
                Paint(Face(i, 0), Fronts[i], 0);
                Paint(Face(i, 3), Fronts[i], 3);
            }
            Paint(Face(0, 1), 26, 1);
            // Power pass machines, after every other tile (BlockInfo.PowerTileStart): lid, side, front each.
            for (int d = 0; d < BlockInfo.PowerDesigns; d++)
            {
                int start = BlockInfo.PowerTileStart + d * 3;
                Paint(start, PowerDesigns[d], 0);
                Paint(start + 1, PowerDesigns[d], 3);
                Paint(start + 2, PowerDesigns[d], 2);
            }
            for (int tier=0; tier<3; tier++)
            {
                int start=BlockInfo.CrateTileStart + 2*tier;
                Paint(start, 102+tier, 0);
                Paint(start+1, 102+tier, 2);
            }
            for (int d = 0; d < TitaniumDesigns.Length; d++)
            {
                int start = BlockInfo.TitaniumTileStart + d * 3;
                Paint(start, TitaniumDesigns[d], 0);
                Paint(start + 1, TitaniumDesigns[d], 3);
                Paint(start + 2, TitaniumDesigns[d], 2);
            }
            Paint(BlockInfo.TitaniumCableTile, Titan + GoldWire, 2);
            Paint(BlockInfo.TitaniumCrateTile, Titan + 102, 0);
            Paint(BlockInfo.TitaniumCrateTile + 1, Titan + 102, 2);
            Paint(BlockInfo.ReactorTile, Titan + Reactor, 0);
            Paint(BlockInfo.ReactorTile + 1, Titan + Reactor, 3);
            Paint(BlockInfo.ReactorTile + 2, Titan + Reactor, 2);
            Paint(BlockInfo.ExtractorTile, Extractor, 2);
            Paint(BlockInfo.MonitorTileStart, Monitor, 0);
            Paint(BlockInfo.MonitorTileStart + 1, Monitor, 3);
            Paint(BlockInfo.MonitorTileStart + 2, Monitor, 2);
            for (int tier = 0; tier < 3; tier++)
            {
                int start = BlockInfo.AutoFarmTileStart + tier * 3, design = Farm + tier * Bronze;
                Paint(start, design, 0);
                Paint(start + 1, design, 3);
                Paint(start + 2, design, 2);
            }
            void Paint(int tile, int design, int face)
            {
                panel.Draw(design, face);
                for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                    pixels[(N - y - 1) * width + tile * N + x] = panel.art[x,y];
            }
        }

        // Coordinates start at the upper left. All rectangles have inclusive endpoints.
        sealed class Panel
        {
            internal readonly Color[,] art = new Color[N, N];
            static Color Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
            static readonly Color Ink = Hex(0x171d22), Black = Hex(0x0b1014), Lip = Hex(0x48525a),
                Edge = Hex(0x5e6a6b), Steel = Hex(0xa6aca4), Light = Hex(0xd4d3bd), Oxide = Hex(0x995634),
                Brass = Hex(0xdd9446), Amber = Hex(0xffbe55), Teal = Hex(0x65cfbf), Red = Hex(0xb34732);

            void Rect(int x, int y, int r, int b, Color c)
            {
                for (int j = y; j <= b; j++)
                    for (int i = x; i <= r; i++) art[i, j] = c;
            }

            void Rim(int x, int y, int r, int b, Color high, Color low)
            {
                Rect(x, y, x, b, high); Rect(x, y, r, y, high);
                Rect(r, y, r, b, low); Rect(x, b, r, b, low);
            }

            void Port(int x, int y, int r, int b)
            {
                Rect(x, y, r, b, Ink);
                Rim(x, y, r, b, Lip, Light);
                Rim(x+1, y+1, r-1, b-1, Black, Edge);
            }

            void Bolt(int x, int y)
            {
                Rect(x, y, x+1, y+1, Lip);
                art[x, y] = Light;
                art[x+1, y] = Edge;
            }

            void Lamp(int x, int y, Color tint)
            {
                Rect(x, y, x+3, y+3, Ink);
                Rect(x+1, y+1, x+2, y+2, tint);
                art[x+1, y+1] = Color.Lerp(tint, Light, 0.6f);
            }

            void Slots(int x, int y, int width, int rows)
            {
                for (int i = 0; i < rows; i++, y += 3)
                {
                    Rect(x, y, x+width-1, y, Lip);
                    Rect(x, y+1, x+width-1, y+1, Ink);
                    Rect(x, y+2, x+width-1, y+2, Steel);
                }
            }

            void Ring(int cx, int cy, int r, Color fill)
            {
                for (int y = -r; y <= r; y++)
                for (int x = -r; x <= r; x++)
                {
                    float d = Mathf.Sqrt(x*x + y*y);
                    if (d > r + 0.25f) continue;
                    bool lit = x + y < 0;
                    art[cx+x, cy+y] = d > r - 1 ? (lit ? Light : Lip) :
                        d > r - 2 ? Edge : d > r - 3 ? (lit ? Black : Steel) : fill;
                }
            }

            void Shell(Color tint)
            {
                Rect(0, 0, 31, 31, tint);
                Rim(0, 0, 31, 31, Lip, Ink);
                Rim(1, 1, 30, 30, Light, Edge);
                Rim(2, 2, 29, 29, Color.Lerp(tint, Light, 0.38f), Color.Lerp(tint, Lip, 0.42f));
                // Recessed rails, dark iron feet and short oxidised copper straps.
                for (int i = 0; i <= 25; i += 25)
                {
                    Rect(i+1, 2, i+5, 6, Lip);
                    Rect(i+1, 25, i+5, 30, Ink);
                    Rect(i+1, 25, i+5, 28, Lip);
                    Rect(i+1, 6, i+5, 6, Oxide);
                    Rect(i+2, 6, i+4, 6, Brass);
                    Rect(i+2, 25, i+4, 25, Edge);
                }
                Bolt(3,3); Bolt(27,3); Bolt(3,27); Bolt(27,27);
            }

            // A little plant for the farming panels: a stalk with pairs of leaves, h pixels high from the ground row.
            void Sprout(int x, int ground, int h, Color leaf, Color light)
            {
                Rect(x, ground - h, x, ground, leaf);
                for (int y = ground - 2; y > ground - h; y -= 3)
                {
                    art[x-1,y] = leaf; art[x-2,y-1] = light;
                    art[x+1,y] = leaf; art[x+2,y-1] = light;
                }
                art[x,ground-h] = light;
            }

            void Lid(int tile)
            {
                if (tile == Farm)
                {
                    // A round hatch with the harvest arms folded over a planted bed.
                    Ring(15,15,11,Hex(0x3a2417));
                    for (int y = 10; y <= 20; y += 5)
                        for (int x = 9; x <= 21; x += 4) { Rect(x,y,x+1,y+1,Hex(0x5fa83c)); art[x,y] = Hex(0x9fd65f); }
                    Rect(15,5,16,25,Edge); Rect(15,5,15,25,Steel);
                    Rect(5,15,25,16,Edge); Rect(5,15,25,15,Steel);
                    Rect(13,13,18,18,Lip); Rim(13,13,18,18,Light,Ink); Rect(15,15,16,16,Hex(0x7ad05a));
                    return;
                }
                if (tile == Reactor)
                {
                    // The cap over the core, with the four fuel rod ports round it.
                    Ring(15,15,8,Hex(0x6fe0ff));
                    Ring(15,15,3,Hex(0xe8fbff));
                    for (int x=5; x<=22; x+=17)
                    for (int y=5; y<=22; y+=17) { Rect(x,y,x+4,y+4,Ink); Rect(x+1,y+1,x+3,y+3,Hex(0x8fbf45)); }
                    return;
                }
                if (tile == LargeTable || tile == AutoTable)
                {
                    // A work surface: a wooden top with a 4 x 4 (large) or 3 x 3 (automatic) grid cut into it.
                    int n = tile == LargeTable ? 4 : 3;
                    Rect(4,4,27,27,Hex(0x8a6a44)); Rim(4,4,27,27,Hex(0xb08a5a),Hex(0x4e3822));
                    for (int i = 0; i <= n; i++)
                    {
                        int p = 5 + i * 21 / n;
                        Rect(p,5,p,26,Hex(0x3b2a18)); Rect(5,p,26,p,Hex(0x3b2a18));
                    }
                    return;
                }
                if (tile == 29)
                {
                    Port(2,2,29,29);
                    for (int y = 4; y <= 27; y++)
                    for (int x = 4; x <= 27; x++)
                        art[x,y] = x % 6 == 3 || y % 8 == 3 ? Edge :
                            (x+y)%11 < 2 ? Hex(0x476988) : Hex(0x233d61);
                    return;
                }
                if (tile == 28)
                {
                    Ring(15,15,12,Lip);
                    Ring(15,15,8,Black);
                    for (int x=11; x<=19; x+=4) Rect(x,14,x,17,Oxide);
                    return;
                }
                if (tile == 26 || tile == 42)
                {
                    Ring(15,15,11,Black);
                    for (int j = -5; j <= 5; j += 2)
                    {
                        int half = Mathf.RoundToInt(Mathf.Sqrt(49 - j*j));
                        Rect(15-half, 15+j, 15+half, 15+j, tile == 42 ? Edge : Lip);
                    }
                    if (tile == 26) { Rect(14,9,16,21,Ink); Ring(15,15,4,Edge); }
                    return;
                }
                Rim(5,5,26,26,Edge,Light);
                Rim(6,6,25,25,Light,Edge);
                if (tile == 37)
                {
                    Ring(10,15,5,Red); Ring(21,15,5,Ink);
                    Rect(9,14,11,16,Brass); Rect(20,14,22,16,Brass);
                    Rect(9,22,11,22,Lip); Rect(10,21,10,23,Lip); Rect(20,22,22,22,Lip);
                }
                else if (tile == 46) Ring(16,16,8,Ink);
                else
                {
                    Rect(10,10,21,21,Edge);
                    Rim(10,10,21,21,Lip,Light);
                    Rect(12,12,19,19,Steel);
                    for (int x=7; x<=22; x+=15)
                    for (int y=7; y<=22; y+=15) Bolt(x,y);
                }
            }

            void Service(int tile)
            {
                Rim(4,6,27,25,Lip,Light);
                Rim(5,7,26,24,Light,Edge);
                if (tile == Farm)
                {
                    // the seed hopper: five little windows, one for each crop
                    int[] seed = { 0xae8560, 0x5f9c74, 0x3d424e, 0xc98468, 0xe5bb5e };
                    for (int i = 0; i < 5; i++)
                    {
                        Rect(7+i*4,9,9+i*4,18,Ink);
                        Rect(7+i*4,12+i*3%5,9+i*4,18,Hex(seed[i]));
                        art[7+i*4,12+i*3%5] = Color.Lerp(Hex(seed[i]),Light,.5f);
                    }
                }
                else if (tile == 27 || tile == 42)
                {
                    Rect(10,9,21,19,Lip);
                    for (int x=11; x<=19; x+=3)
                    for (int y=10; y<=16; y+=3)
                        Rect(x,y,x+1,y+1,Ink);
                }
                else if (tile == Reactor)
                {
                    // a yellow and black warning band over the cooling slots
                    for (int y=8; y<=12; y++)
                    for (int x=7; x<=24; x++) art[x,y] = (x+y)/3%2==0 ? Hex(0xe8c830) : Ink;
                    Slots(8,14,16,2);
                }
                else Slots(8,10,16,3);
                Rect(8,21,15,22,Edge);
                Rect(17,21,20,22, tile == 46 ? Teal : Brass);
                Bolt(22,21);
            }

            void Front(int tile)
            {
                switch (tile)
                {
                    case 26: // Fuel generator, pressure dial and fire grate.
                        Port(6,4,25,12);
                        for (int x=8; x<23; x++)
                        {
                            Rect(x,7,x,9, x<18 ? Brass : Red);
                            if (x%3==0) art[x,7] = Ink;
                        }
                        Rect(15,6,16,10,Light);
                        Port(4,14,27,27);
                        for (int x=7; x<=24; x++)
                        {
                            int height = 3 + (x*13 + x*x*3) % 7;
                            Rect(x,25-height,x,25,Hex(0xe65a23));
                            Rect(x,25-height/2,x,25,Amber);
                            Rect(x,25-height/4,x,25,Hex(0xffed96));
                        }
                        for (int x=9;x<24;x+=4) Rect(x,16,x,25,Black);
                        break;
                    case 28: // Reinforced blast chamber, hazard band and hot crucible.
                        Port(5,5,26,11);
                        for (int y=7;y<=9;y++)
                        for (int x=7;x<=24;x++)
                            if ((x+y)%6<3) art[x,y]=Brass;
                        Port(4,13,27,26);
                        Rect(6,15,25,24,Black);
                        for (int x=7;x<=24;x++)
                        {
                            int h = 2 + Mathf.Abs(16-x)/3;
                            Rect(x,23-h,x,24,Red);
                            Rect(x,25-h,x,24,Amber);
                            art[x,24] = Hex(0xffed96);
                        }
                        Rect(6,15,7,23,Oxide); Rect(24,15,25,23,Oxide);
                        Rect(9,27,22,28,Ink); Rect(11,28,20,28,Edge);
                        break;
                    case 27: // Twin refractory chambers and illuminated heating elements.
                        Port(4,5,27,14); Port(4,16,27,26);
                        Rect(7,8,24,11,Black);
                        Rect(7,12,24,12,Lip);
                        for (int i=0;i<4;i++)
                        {
                            int x=7+i*5;
                            Rect(x,19,x+2,23,Oxide);
                            Rect(x,20,x+2,22,Hex(0xdf5723));
                            Rect(x+1,20,x+1,22,Hex(0xffea86));
                        }
                        Rect(8,28,16,28,Lip); Rect(21,28,24,28,Teal);
                        break;
                    case 37:
                        Port(5,6,26,17);
                        for (int x=8; x<=22; x+=4)
                            Rect(x,9,x+2,14,x<20 ? Teal : Lip);
                        Slots(6,20,12,2); Lamp(21,21,Brass);
                        break;
                    case 46:
                        Ring(15,15,11,Ink);
                        for (int i=0;i<4;i++)
                        for (int j=0;j<5;j++)
                        {
                            int a=j+2, b=j/2;
                            for (int k=0;k<3;k++)
                            {
                                int x=i==0?a:i==1?-b:i==2?-a:b;
                                int y=i==0?b:i==1?a:i==2?-b:-a;
                                art[15+x,15+y]=k==0 ? Amber : Oxide;
                                b++;
                            }
                        }
                        Ring(15,15,3,Lip); Lamp(23,23,Teal);
                        break;
                    case 29:
                        Slots(5,6,22,3); Port(6,18,25,25);
                        Rect(9,21,22,22,Hex(0x537797)); Rect(9,21,13,22,Teal);
                        break;
                    case 42:
                        Port(4,6,27,20);
                        for(int x=7;x<25;x+=4)
                        {
                            Rect(x,8,x+1,12,Steel); Rect(x+1,14,x+2,17,Edge);
                        }
                        Slots(7,23,12,1); Lamp(21,23,bronze ? Teal : Red);
                        break;
                    case Smasher: // Ingot smasher: a heavy ram on a piston over an anvil bed with a glowing ingot.
                        Port(4,3,27,27);
                        Rect(6,5,25,25,Black);
                        Rect(14,5,17,9,Steel); Rect(15,5,15,9,Light);
                        Rect(8,10,23,15,Steel); Rim(8,10,23,15,Light,Lip);
                        for (int x=9;x<=22;x++) if ((x/2)%2==0) art[x,15]=Brass;
                        Rect(9,19,22,20,Hex(0xe65a23)); Rect(11,19,20,19,Amber);
                        Rect(7,21,24,24,Lip); Rim(7,21,24,24,Edge,Ink);
                        Rect(10,25,21,25,Edge);
                        Rect(7,28,16,28,Lip); Lamp(21,27,Amber);
                        break;
                    case LargeTable:
                    case AutoTable: // A tool rack under the work surface; the automatic one has a teal lamp.
                        Port(4,6,27,24);
                        Rect(7,9,24,10,Steel); Rect(7,14,24,15,Steel);
                        for (int x=9;x<=22;x+=4) Rect(x,17,x+1,22,Edge);
                        Slots(7,26,12,1); Lamp(22,26,tile == AutoTable ? Teal : Brass);
                        break;
                    case Refinery: // Two columns of oil getting lighter towards the top, pipes between them, a gauge under them.
                        for (int k = 0; k < 2; k++)
                        {
                            int x = 5 + k * 13;
                            Port(x,4,x+8,21);
                            for (int y = 6; y <= 19; y++) Rect(x+2,y,x+6,y,Color.Lerp(Hex(0xe8b04a),Hex(0x1a1512),(y-6)/13f));
                            Rect(x+2,6,x+2,19,Hex(0xffe0a0));
                        }
                        Rect(14,7,17,8,Brass); Rect(14,13,17,14,Brass);
                        Port(6,23,18,28); for (int x = 8; x <= 16; x += 2) Rect(x,25,x,26,x < 14 ? Teal : Red);
                        Lamp(22,24,Teal);
                        break;
                    case Reactor: // Uranium reactor: a thick window on the glowing core, the fuel rods standing in it.
                        Port(4,3,27,24);
                        Rect(6,5,25,22,Hex(0x0e2b3d));
                        Rect(8,8,23,20,Hex(0x1f6f96));
                        for (int x=9;x<=21;x+=4) { Rect(x,6,x+1,19,Hex(0x8fbf45)); Rect(x,6,x,19,Hex(0xd6f29a)); }
                        Rect(8,20,23,21,Hex(0x9deeff)); Rect(10,20,21,20,Hex(0xe8fbff));
                        Slots(7,26,12,1); Lamp(22,26,Hex(0x8fbf45));
                        break;
                    case Extractor: // Rubber extractor: a sight glass of liquid rubber over two rollers and a dark sheet of rubber.
                        Port(5,4,26,14);
                        Rect(7,6,24,12,Hex(0x3a3830));
                        for (int x=7;x<=24;x++)
                        {
                            int level = 8 + (x/4)%2;
                            Rect(x,level,x,12,Hex(0xe2d8b4)); art[x,level]=Hex(0xf7f1da);
                        }
                        Port(4,16,27,27);
                        Ring(10,21,4,Lip); Ring(21,21,4,Lip);
                        Rect(6,25,25,26,Hex(0x24221f)); Rect(7,25,24,25,Hex(0x4a4640));
                        Rect(8,29,16,29,Lip); Rect(21,29,24,29,Teal);
                        break;
                    case Farm: // Automatic farming block: a lit window onto a row of crops, a cutter rail above, the hatch below.
                        Port(3,4,28,21);
                        Rect(5,6,26,19,Hex(0x16302b));
                        Rect(5,6,26,6,Hex(0x2b5a4e));
                        Rect(5,7,26,8,Lip); Rect(5,7,26,7,Steel);
                        Rect(13,9,18,10,Brass); for (int x=13;x<=18;x+=2) art[x,11]=Light;
                        Rect(5,18,26,19,Hex(0x4a2f1c)); for (int x=6;x<=26;x+=3) art[x,18]=Hex(0x7a5233);
                        Sprout(8,17,4,Hex(0x4f9a35),Hex(0x9fd65f));
                        Sprout(15,17,5,Hex(0x4f9a35),Hex(0x9fd65f));
                        Sprout(23,17,8,Hex(0xcf9b33),Hex(0xffe07a));
                        Port(6,23,18,27); Rect(8,25,16,25,Edge);
                        Lamp(21,23,Hex(0x7ad05a));
                        break;
                    case Monitor: // Grid monitor: a dark screen with three bar charts (made, stored, used) over a grid trace.
                        Port(3,3,28,24);
                        Rect(5,5,26,22,Hex(0x0d1a17));
                        for (int x=6;x<=25;x+=4) Rect(x,5,x,22,Hex(0x14271f));
                        for (int y=9;y<=21;y+=4) Rect(5,y,26,y,Hex(0x14271f));
                        int[] bars = { 9, 13, 6, 11, 8, 12, 4, 10, 7 };
                        for (int i=0;i<9;i++)
                        {
                            int x=6+i*2+(i/3)*2;
                            Color bar = i<3 ? Hex(0x63d67c) : i<6 ? Teal : Amber;
                            Rect(x,20-bars[i],x,20,bar);
                            art[x,20-bars[i]] = Color.Lerp(bar,Light,0.5f);
                        }
                        Rect(6,21,25,21,Hex(0x2f5f46));
                        Slots(5,26,14,1); Lamp(22,26,Hex(0x63d67c));
                        break;
                }
            }

            void Crate(int face)
            {
                Rect(0,0,31,31,Hex(0x744c32));
                for (int y=2;y<30;y++)
                for (int x=2;x<30;x++)
                {
                    int a = face == 0 ? x : y, b = face == 0 ? y : x;
                    art[x,y] = a%5 == 0 ? Hex(0x523b2b) :
                        Color.Lerp(Hex(0x876142),Hex(0xb38957),BlockAtlas.Hash(a,b/7,37));
                    if (face == 3 && (Mathf.Abs(x-y)<2 || Mathf.Abs(x+y-31)<2)) art[x,y]=Hex(0x62402c);
                }
                for (int x=0;x<=26;x+=26)
                for (int y=0;y<=26;y+=26)
                {
                    Rect(x,y,x+5,y+5,Edge);
                    Rim(x,y,x+5,y+5,Steel,Lip); Bolt(x+2,y+2);
                }
                Rim(0,0,31,31,Edge,Ink);
                if (face == 2) { Rect(12,1,19,9,Lip); Rect(13,1,18,7,Steel); Rect(15,4,16,6,Ink); }
            }

            void ReinforcedCrate(int tier, int face)
            {
                Crate(face);
                Color metal = Hex(tier==0 ? 0x94a7ba : tier==1 ? 0xc0773a : tier==2 ? 0xe9b33a : 0xb9c4da);
                Color high = Color.Lerp(metal,Color.white,.52f);
                Color low = Color.Lerp(metal,Ink,.55f);
                for (int i=0;i<2;i++)
                {
                    int x=2+i*23;
                    Rect(x-1,0,x+5,31,Ink);
                    Rect(x,1,x+4,30,metal);
                    Rim(x,1,x+4,30,high,low);
                }
                for (int i=0;i<2;i++)
                {
                    int y=i*26;
                    Rect(0,y,31,y+5,Ink);
                    Rect(1,y+1,30,y+4,metal);
                    Rim(1,y+1,30,y+4,high,low);
                    Bolt(4,y+2); Bolt(26,y+2);
                }
                if (face==0) return;
                Rect(7,10,24,11,Ink);
                Rect(11,2,20,16,Ink);
                Rect(12,3,19,15,metal);
                Rim(12,3,19,15,high,low);
                Rect(14,7,17,10,Ink); Rect(15,10,16,12,Ink);
                for(int n=0;n<=tier;n++)
                {
                    int x=14-3*tier+6*n;
                    Rect(x,20,x+3,23,low); Rect(x,20,x+3,22,metal);
                    Rect(x,20,x+3,20,high);
                }
            }

            void Kiln(int face)
            {
                for (int y=0;y<N;y++)
                for (int x=0;x<N;x++)
                {
                    int a=(x+(y/5%2)*6)%12;
                    art[x,y] = y%5==0 || a==0 ? Hex(0x633f32) :
                        Color.Lerp(Hex(0x95543b),Hex(0xc18055),BlockAtlas.Hash((x+6*(y/5%2))/12,y/5,17));
                }
                if (face == 0) Ring(15,15,9,Black);
                if (face != 2) return;
                Port(5,7,26,23);
                Rect(8,10,23,20,Black); Rect(8,19,23,20,Oxide);
                Rect(10,19,16,19,Brass); Rect(18,18,21,19,Red);
            }

            bool titan;    // drawing a tier 3 titanium design

            /// <summary>Titanium: heat colours it violet where the others have rust, copper and brass, and its lamps are ice blue.</summary>
            void Anodise()
            {
                for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    var c = art[x, y];
                    if (c == Oxide) art[x, y] = Hex(0x5e52b0);
                    else if (c == Brass) art[x, y] = Hex(0x9a8cf0);
                    else if (c == Teal || c == Amber) art[x, y] = Hex(0x9deeff);
                }
            }

            bool bronze;   // drawing a power pass bronze design (see PowerDesigns)

            /// <summary>
            /// The golden power cable, read like the insulated wire (BlockAtlas.CableColor, twice the size): x runs along the
            /// cable, the thick core is the middle rows 10..21, the cut end of a dead end is the small square at the bottom.
            /// </summary>
            void GoldWireTile()
            {
                Color rim = Hex(titan ? 0x2f2a5c : 0x6b4a0f), dark = Hex(titan ? 0x5e52b0 : 0xa8740f), mid = Hex(titan ? 0xaab6d2 : 0xd9a42a), bright = Hex(titan ? 0xe6f6ff : 0xffdf6a);
                for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    int bottom = N - 1 - y;   // row counted from the bottom of the tile, as the atlas reads it
                    Color c = mid;
                    if (bottom <= 11 && x >= 10 && x <= 21)   // cut end: bright gold strands in a dark rim
                    {
                        bool edge = x == 10 || x == 21 || bottom == 11 || bottom == 0;
                        c = edge ? rim : (x >= 14 && x <= 17 && bottom >= 4 && bottom <= 7) ? bright : dark;
                    }
                    else if (y >= 10 && y <= 21)
                    {
                        int r = y - 10;
                        if (r == 0 || r == 11) c = rim;
                        else if (x % 16 == 6) c = r < 3 || r > 8 ? dark : mid * 0.8f;   // a binding ring every 16 px
                        else
                        {
                            int wrap = (x + r) % 4;   // diagonal braid
                            c = wrap == 0 ? dark : wrap == 1 ? bright : mid;
                            if (r >= 4 && r <= 7 && wrap == 2) c = bright * 0.9f;
                        }
                    }
                    c.a = 1f;
                    art[x,y] = c;
                }
            }

            public void Draw(int design, int face)
            {
                bronze = design >= Bronze;
                bool gold = design >= Gold;
                titan = design >= Titan;
                int tile = design % Bronze;
                if (tile >= 102 && tile <= 104) ReinforcedCrate(titan ? 3 : tile-102,face);
                else if (tile == 36) Crate(face);
                else if (tile == 17) Kiln(face);
                else if (tile == GoldWire) GoldWireTile();
                else
                {
                    Shell(face == 1 ? Edge : titan ? Hex(0xa9b4cc) : gold ? Hex(0xd9ad42) : tile == Farm && !bronze ? Hex(0x7f9a80) : tile == LargeTable ? Hex(0x7a5c3a) : tile == AutoTable ? Hex(0x6d8587) :
                          bronze ? Hex(0xb27a42) : tile == Smasher ? Hex(0x7f8788) : tile == Monitor ? Hex(0x63777c) : tile == 37 ? Hex(0x85969a) :
                          tile == 28 ? Hex(0x666464) : tile == 46 ? Hex(0x77938b) :
                          tile == 26 ? Hex(0x858c87) : tile == 42 ? Hex(0x898680) : Steel);
                    if (face == 0) Lid(tile);
                    else if (face == 1 || face == 3) Service(tile);
                    else Front(tile);
                    if (titan) Anodise();
                }

                for (int y=0;y<N;y++)
                for (int x=0;x<N;x++)
                {
                    float grain = BlockAtlas.Hash(x,y,tile);
                    Color c = art[x,y];
                    if (c.r > 0.36f && grain > 0.977f && y > 16 && !titan) c = Color.Lerp(c,Oxide,0.45f);
                    if (c.r > 0.48f && x>4 && x<26 && (x+y*2+tile)%29==0) c = Color.Lerp(c,Light,0.33f);
                    float value = 1.04f - y * 0.0045f + (grain-0.5f)*0.055f;
                    art[x,y] = new Color(c.r*value,c.g*value,c.b*value,1f);
                }
            }
        }
    }
}
