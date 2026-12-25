using UnityEngine;

namespace Autonomia
{
    // Which tile shows which machine, and the 32 px artwork of the crates, the clay kiln and the gold cable. The machines
    // themselves are painted by World/MachineArt.cs. The atlas is baked once. No new materials or per-frame painting.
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
        const int Titan = 3000, Refinery = 110;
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
                if (LookOf(design % Bronze, face, out var look))   // a machine: World/MachineArt.cs, at 64 px
                {
                    if (design == 42 && face == 0) look = MachineArt.Look.Plain;                 // shared by the grinder, quarry, refinery and extractor
                    if (design == Bronze + 26 || design == Titan + 26) look = MachineArt.Look.GasEngine;
                    if (design == Bronze + 27) look = MachineArt.Look.BigFurnace;
                    MachineArt.Paint(tile, look, design >= Titan ? MachineArt.Tier.Titanium : design >= Gold ? MachineArt.Tier.Gold : design >= Bronze ? MachineArt.Tier.Bronze :
                        design == Farm ? MachineArt.Tier.Green : MachineArt.Tier.Basic, face);
                    return;
                }
                panel.Draw(design, face);
                for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                    pixels[(N - y - 1) * width + tile * N + x] = panel.art[x,y];
            }
        }

        static bool LookOf(int design, int face, out MachineArt.Look look)
        {
            look = MachineArt.Look.Plain;
            switch (design)
            {
                case 26: look = MachineArt.Look.Generator; return true;
                case 27: look = MachineArt.Look.Furnace; return true;
                case 28: look = MachineArt.Look.Blast; return true;
                case 29: look = MachineArt.Look.Solar; return true;
                case 37: look = MachineArt.Look.Battery; return true;
                case 42: look = MachineArt.Look.Crusher; return true;
                case 46: look = MachineArt.Look.ItemPump; return true;
                case Smasher: look = MachineArt.Look.Smasher; return true;
                case Monitor: look = MachineArt.Look.Monitor; return true;
                case LargeTable: look = MachineArt.Look.Bench; return true;
                case AutoTable: look = MachineArt.Look.AutoBench; return true;
                case Extractor: look = MachineArt.Look.Extractor; return true;
                case Refinery: look = MachineArt.Look.TwinRefinery; return true;
                case Farm: look = MachineArt.Look.Farm; return true;
                default: return false;   // crates, kiln, gold cable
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

            void Bolt(int x, int y)
            {
                Rect(x, y, x+1, y+1, Lip);
                art[x, y] = Light;
                art[x+1, y] = Edge;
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
                Rect(5,7,26,23,Ink); Rim(5,7,26,23,Lip,Light); Rim(6,8,25,22,Black,Edge);
                Rect(8,10,23,20,Black); Rect(8,19,23,20,Oxide);
                Rect(10,19,16,19,Brass); Rect(18,18,21,19,Red);
            }

            bool titan;    // drawing a tier 3 titanium design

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
                titan = design >= Titan;
                int tile = design % Bronze;
                if (tile >= 102 && tile <= 104) ReinforcedCrate(titan ? 3 : tile-102,face);
                else if (tile == 36) Crate(face);
                else if (tile == 17) Kiln(face);
                else GoldWireTile();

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
