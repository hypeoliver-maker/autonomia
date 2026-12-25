using UnityEngine;

namespace Autonomia
{
    // Native 32px item art. Coordinates start at the upper left of one atlas cell.
    public static partial class ItemIcons
    {
        sealed partial class Parts
        {
            readonly int[,] ink = new int[Cell, Cell];
            const int Edge = 0x221f25, Glint = 0xfff6d7;

            void Dot(int x, int y, int c)
            {
                if ((uint)x < Cell && (uint)y < Cell) ink[x,y] = c;
            }

            void Box(int x, int y, int w, int h, int c)
            {
                for (int j = y; j < y+h; j++)
                    for (int i = x; i < x+w; i++) Dot(i,j,c);
            }

            // Even-odd fill on pixel centres, keeping the facets sharp at normal HUD scale.
            void Face(int c, params int[] xy)
            {
                for (int y=0; y<Cell; y++)
                for (int x=0; x<Cell; x++)
                {
                    bool inside = false;
                    for (int i=0, j=xy.Length-2; i<xy.Length; j=i,i+=2)
                    {
                        int dy = xy[j+1]-xy[i+1];
                        if ((xy[i+1]>y) != (xy[j+1]>y) &&
                            x+.5f < xy[i]+(y+.5f-xy[i+1])*(xy[j]-xy[i])/dy) inside = !inside;
                    }
                    if (inside) Dot(x,y,c);
                }
            }

            void Metal(bool plate, int dark, int shadow, int mid, int face, int light)
            {
                if (plate)
                {
                    Face(dark, 2,16, 17,6, 30,13, 30,17, 15,27, 2,20);
                    Face(shadow, 2,16, 15,23, 15,26, 2,19);
                    Face(mid, 2,16, 17,6, 30,13, 15,23);
                    Face(face, 2,16, 17,6, 22,9, 8,19);
                    Face(light, 2,16, 17,6, 19,7, 4,17);
                    Face(face, 11,21, 26,11, 28,12, 13,22);
                    Box(4,17,3,1,Glint);
                    return;
                }
                Face(dark, 3,16, 18,4, 27,8, 30,15, 14,29, 2,24);
                Face(shadow, 13,20, 27,8, 29,14, 14,27);
                Face(mid, 3,16, 13,20, 14,27, 2,23);
                Face(face, 3,16, 18,4, 27,8, 13,21);
                Face(light, 3,16, 18,4, 20,5, 6,17);
                Face(light, 7,17, 15,12, 20,13, 12,20);
                Face(mid, 15,7, 18,4, 27,8, 24,11);
                Face(light, 13,20, 27,8, 27,10, 14,22);
                Face(dark, 18,20, 21,17, 24,19, 20,22);
                Face(face, 3,16, 6,17, 4,24, 2,23);
                Box(4,15,4,2,Glint); Box(7,17,3,1,light); Box(13,20,2,2,Glint);
                Box(18,5,3,1,light);
            }

            void Crystal(bool ruby, bool voltite = false)
            {
                int d=ruby?0x68102a:0x162962, m=ruby?0xbe1839:0x2858ba;
                int a=ruby?0xef3351:0x3c95eb, h=ruby?0xff8790:0x81dfff;
                if (voltite) { d=0x52627e; m=0xa9bfdc; a=0xe2ecfb; h=0xffffff; }   // tier 3 Voltite: a white crystal
                Face(d, 5,11, 13,3, 21,3, 27,10, 26,22, 18,29, 10,27, 4,21);
                Face(m, 5,11, 13,3, 21,3, 27,10, 20,17, 10,24, 4,21);
                Face(a, 5,11, 13,3, 21,3, 16,9, 9,15);
                Face(h, 5,11, 13,3, 11,10, 6,18);
                Face(h, 13,3, 21,3, 17,7);
                Face(d, 21,3, 26,10, 19,9);
                Face(a, 11,11, 18,7, 22,12, 20,21, 14,24, 9,20);
                Face(m, 11,16, 20,10, 20,20, 14,23);
                Face(h, 22,12, 27,10, 23,18);
                Face(a, 26,18, 26,22, 18,28, 20,22);
                Face(h, 10,23, 16,26, 10,26);
                Box(9,8,2,6,0xfffcf6); Box(7,10,6,2,0xfffcf6); Box(15,6,3,1,Glint);
            }

            // A broad step cut with a pointed base, distinct from the rounder cobaltine.
            // A dwarf rune: a tablet of green stone in a gold frame, a glowing sign on it, and one to three studs for how strong it is.
            void Tablet(int tier, int deep, int glow, int light, int sign)
            {
                Face(0x2c3a35,8,2,24,2,28,6,28,26,24,30,8,30,4,26,4,6);
                Face(0x5f7a6e,8,3,24,3,27,6,27,26,24,29,8,29,5,26,5,6);
                Face(0x87a596,8,3,24,3,25,5,9,5,7,7,7,25,5,26,5,6);
                Face(0x40564d,9,6,23,6,25,8,25,24,23,26,9,26,7,24,7,8);
                foreach (int x in new[] { 5, 24 }) foreach (int y in new[] { 4, 25 }) Box(x,y,3,3,0xd9a637);
                switch (sign)
                {
                    case 0: Face(deep,17,6,9,17,14,17,12,25,23,13,17,13,20,6); Face(glow,17,7,11,16,16,16,14,22,21,14,16,14,19,7); Box(16,8,2,3,light); break;   // a bolt
                    case 1: Face(deep,8,15,16,6,24,15,20,22,12,22); Face(glow,10,15,16,8,22,15,19,20,13,20); Box(15,10,2,13,light); Box(12,14,3,1,light); Box(17,17,3,1,light); break;   // a leaf
                    case 2: Box(14,7,4,16,deep); Box(8,13,16,4,deep); Box(15,8,2,14,glow); Box(9,14,14,2,glow); Box(15,14,2,2,light); Box(9,8,3,3,glow); Box(20,8,3,3,glow); Box(9,19,3,3,glow); Box(20,19,3,3,glow); break;
                    default: Box(10,8,12,15,deep); Box(11,9,10,13,glow); Box(11,13,10,1,deep); Box(11,17,10,1,deep); Box(14,6,4,2,glow); Box(12,10,2,3,light); break;   // a full box
                }
                for (int i=0;i<tier;i++) { int x=16-tier*2+i*4+1; Box(x,26,2,2,light); }
            }

            void Sapphire(bool diamond = false)
            {
                int deep=diamond?0x1f4f63:0x141254, shade=diamond?0x4f9fb8:0x21248f, blue=diamond?0x86d6e8:0x264ad0, sky=diamond?0xbdf3fc:0x4d8aff, light=diamond?0xf0ffff:0x92d9ff;
                Face(deep, 2,12, 9,5, 23,5, 30,12, 16,29);
                Face(blue, 2,12, 9,5, 23,5, 30,12);
                Face(light, 2,12, 9,5, 15,5, 9,12);
                Face(shade, 9,12, 16,5, 23,12);
                Face(sky, 16,5, 23,5, 23,12);
                Face(blue, 3,13, 9,13, 16,28);
                Face(sky, 3,13, 9,13, 11,21);
                Face(shade, 10,13, 22,13, 16,28);
                Face(blue, 10,13, 18,13, 14,21);
                Face(blue, 22,13, 28,13, 19,23);
                Face(light, 23,13, 28,13, 22,17);
                Box(7,11,17,1,sky); Box(10,5,11,1,light);
                Box(8,8,2,7,0xf5ffff); Box(6,10,6,2,0xf5ffff);
                Box(17,16,2,2,sky);
            }

            void Nugget(int baseC, int shade, int bright, bool ore)
            {
                Face(0x302b2f, 3,18, 9,7, 18,5, 26,12, 29,22, 22,27, 9,26);
                Face(shade, 3,18, 9,7, 18,5, 26,12, 25,22, 16,25, 6,22);
                Face(baseC, 3,18, 9,7, 18,5, 23,10, 12,16, 10,22);
                Face(bright, 6,12, 9,7, 18,5, 13,9);
                Face(baseC, 17,17, 23,12, 26,15, 23,18, 23,22, 18,24);
                Face(shade, 8,18, 12,13, 16,14, 13,19);
                Face(bright, 14,14, 20,10, 16,15);
                if (ore)
                {
                    Face(Edge, 9,11, 17,6, 21,9, 17,15, 11,16);
                    Face(baseC, 10,11, 17,6, 21,9, 17,14, 11,15);
                    Face(bright, 10,11, 17,6, 16,10, 11,13);
                    Box(18,18,4,4,baseC); Box(18,18,3,2,bright); Box(6,19,3,2,bright);
                }
            }

            void CircuitBoard(int board, int track, int lamp)
            {
                Box(3,5,26,22,0x263138); Box(3,5,25,19,board);
                Box(3,5,25,1,track); Box(3,6,1,17,track);
                for (int i=0; i<5; i++)
                {
                    Box(6+i*4,23,2,3,0xe9aa50);
                    Box(9,9+i*3,14,1,track);
                }
                Box(6,9,2,11,track); Box(21,8,5,1,track);
                Box(23,8,1,12,track); Box(5,16,6,1,track);
                Box(11,10,10,10,Edge); Box(12,11,8,7,0x454954);
                Box(12,11,7,1,0x778490); Box(15,13,3,3,lamp);
                Box(5,8,3,3,lamp); Box(23,17,3,3,lamp); Box(5,8,1,1,Glint);
            }

            // Iron by default; the other gears are the same wheel in another material.
            void Gear(int lit=0xc1cccf, int shade=0x84939d, int rimLit=0xe9f1e9, int rimShade=0x525569, int holeShade=0x434456, int holeLit=0xe9eee5)
            {
                for (int y=1;y<31;y++)
                for (int x=1;x<31;x++)
                {
                    float u=x-15.5f,v=y-15.5f,r=Mathf.Sqrt(u*u+v*v);
                    bool tooth=Mathf.Cos(Mathf.Atan2(v,u)*8)>.22f;
                    if (r<4 || r>(tooth?14:11)) continue;
                    int c=u+v<0?lit:shade;
                    if (r<6 || r> (tooth?12:9)) c=u+v<0?rimLit:rimShade;
                    if (r<5) c=u+v<0?holeShade:holeLit;
                    Dot(x,y,c);
                }
            }

            void Winding(bool tin, bool dense, bool gold = false, bool titanium = false)
            {
                int rim=tin?0xb76839:0x767c86;
                int shine=gold?0xffef89:tin?0xf9fcff:dense?0xfbb055:0xffcb89;
                int wire=gold?0xdc9020:tin?0xb9d3dc:dense?0xc25225:0xe37c3f;
                int shade=gold?0x874719:tin?0x647e9c:0x81412c;
                if (titanium) { rim=0x5e52b0; shine=0xf2f6ff; wire=0xa3aecb; shade=0x4b5478; }
                Box(3,8,26,16,Edge);
                Box(4,8,24,14,rim);
                Box(5,8,22,2,0xdfd7bd);
                for (int i=0;i<5;i++)
                {
                    int x=6+4*i;
                    Box(x,6,4,20,shade);
                    Box(x,7,3,16,wire);
                    Box(x,9,3,3,shine);
                    Box(x,13,1,7,shine);
                    if (dense) { Box(x,15,4,3,shade); Box(x,16,4,1,shine); }
                }
                Box(3,10,2,11,0x44424b);
                Box(27,10,2,11,0x44424b);
                Box(8,8,2,2,Glint);
            }

            // Low, asymmetric mound with a broken ridge and individual grains around the foot.
            void Dust(int dark,int baseC,int mid,int glint)
            {
                Face(dark, 3,21, 7,17, 10,16, 15,9, 20,10, 23,15, 26,16, 30,22, 23,25, 12,26, 4,24);
                Face(baseC, 3,21, 8,17, 11,15, 15,9, 20,10, 24,16, 27,21, 21,23, 8,24);
                Face(mid, 4,21, 10,16, 15,9, 19,11, 16,13, 19,16, 13,19, 9,22);
                Face(glint, 8,18, 14,12, 15,9, 18,10, 13,16);
                for (int i=0;i<34;i++)
                {
                    int y=12+i*7%11;
                    int x=16+(i*19+5)%(2*y-17)-(y-9);
                    if (ink[x,y]!=0) Dot(x,y,i%3==0?glint:i%3==1?mid:dark);
                }
                Box(2,25,2,1,baseC); Dot(6,27,mid); Box(25,26,2,1,baseC);
                Dot(29,18,mid); Dot(19,27,glint); Dot(4,17,glint);
            }

            // ---- armor (Items/Armor.cs): helmet, chestplate and greaves painted in the colours of their tier ----
            static readonly string[] ArmorTiers = { "Iron", "Ruby", "Refined", "Sapphire", "Kelvar", "AdvancedKelvar", "Platinum", "Power" };
            static readonly int[][] ArmorPalette =
            {
                new[] { 0x3a3d45, 0x5b606b, 0x858b97, 0xb4bac6, 0xe3e8f0 },   // dark, shadow, mid, face, light
                new[] { 0x5a0f26, 0x8e1a38, 0xbe1839, 0xef3351, 0xff8790 },
                new[] { 0x26344d, 0x3c5174, 0x687ea0, 0x99b0d1, 0xd1e4ff },
                new[] { 0x162962, 0x1f449a, 0x2858ba, 0x3c95eb, 0x81dfff },
                new[] { 0x0e1016, 0x171a20, 0x252930, 0x393e47, 0x505867 },
                new[] { 0x161a22, 0x2b3340, 0x3d4a5e, 0x5a6d86, 0x9fb5d0 },
                new[] { 0x4a5058, 0x7b848f, 0xb5bec9, 0xe6edf4, 0xffffff },
                new[] { 0x12161e, 0x222a36, 0x364254, 0x4e5e76, 0x8fa3bf },
            };

            bool ArmorLook(string name)
            {
                for (int t = 0; t < ArmorTiers.Length; t++)
                {
                    if (!name.StartsWith(ArmorTiers[t])) continue;
                    string rest = name.Substring(ArmorTiers[t].Length);
                    var p = ArmorPalette[t];
                    int trim = t == 5 ? 0xf1c34b : t == 6 ? 0x7fd6ff : t == 7 ? 0x5fe8ff : p[4];
                    if (rest == "Helmet")
                    {
                        Box(8,5,16,3,p[2]); Box(6,8,20,15,p[2]); Box(8,5,16,1,p[4]); Box(6,8,20,2,p[4]);
                        Box(6,10,3,13,p[3]); Box(23,10,3,13,p[1]);
                        Box(10,15,12,7,p[0]); Box(10,15,12,1,p[1]); Box(15,4,2,11,trim);
                        if (t == 7) { Box(10,15,12,4,0x1c6f86); Box(11,16,10,2,0x9df6ff); }   // its visor glows
                        Box(6,22,5,3,p[1]); Box(21,22,5,3,p[1]);
                        return true;
                    }
                    if (rest == "Chestplate")
                    {
                        Box(3,6,9,8,p[2]); Box(20,6,9,8,p[2]); Box(3,6,9,2,p[4]); Box(20,6,9,2,p[4]);
                        Box(7,8,18,19,p[2]); Box(12,6,8,3,0);
                        Box(7,10,4,17,p[3]); Box(21,10,4,17,p[1]); Box(15,10,2,14,trim);
                        if (t == 7) { Box(13,12,6,6,0x1c6f86); Box(14,13,4,4,0x5fe8ff); Box(15,14,2,2,0xeaffff); }   // the core
                        Box(7,24,18,3,p[0]); Box(9,14,4,1,p[4]); Box(19,14,4,1,p[4]);
                        return true;
                    }
                    if (rest == "Greaves")
                    {
                        Box(7,4,18,5,p[2]); Box(7,4,18,1,p[4]); Box(7,8,18,1,p[1]);
                        Box(7,9,8,14,p[2]); Box(17,9,8,14,p[2]);
                        Box(7,9,2,14,p[3]); Box(17,9,2,14,p[3]); Box(13,9,2,14,p[1]); Box(23,9,2,14,p[1]);
                        Box(5,23,10,5,p[1]); Box(17,23,10,5,p[1]); Box(5,23,10,1,p[3]); Box(17,23,10,1,p[3]);
                        Box(15,4,2,4,trim);
                        return true;
                    }
                }
                return false;
            }

            // As with NamedLook, resolve new registrations by name during the parallel power and ore updates.
            bool RegisteredPart(string name)
            {
                if (ArmorLook(name)) return true;
                switch (name)
                {
                    case "Sapphire": Sapphire(); break;
                    // dwarf gold and runes (Kingdom/Runes.cs)
                    case "GoldCoin":
                        Face(0x7a4a12,11,3,21,3,29,11,29,21,21,29,11,29,3,21,3,11);
                        Face(0xe0a52c,12,5,20,5,27,12,27,20,20,27,12,27,5,20,5,12);
                        Face(0xffe08a,12,5,20,5,22,7,13,7,7,13,7,20,5,20,5,12);
                        Face(0xb97c1c,13,9,19,9,23,13,23,19,19,23,13,23,9,19,9,13);
                        Box(15,10,2,12,0xffe9a8); Box(12,12,3,2,0xffe9a8); Box(17,14,4,2,0xffe9a8); Box(12,18,3,2,0xffe9a8);   // the kings' rune
                        Box(9,8,2,1,Glint); break;
                    case "SpeedRune1": case "SpeedRune2": case "SpeedRune3": Tablet(name[9]-'0',0x1d5f8f,0x59c8ff,0xd5f4ff,0); break;
                    case "ThriftRune1": case "ThriftRune2": case "ThriftRune3": Tablet(name[10]-'0',0x2f6b22,0x86e05c,0xe4ffd0,1); break;
                    case "BountyRune1": case "BountyRune2": case "BountyRune3": Tablet(name[10]-'0',0x8f2f1d,0xff8a4d,0xffe2c8,2); break;
                    case "StorageRune": Tablet(0,0x7d5a14,0xffd24a,0xfff4c4,3); break;
                    // tier 3 (Tier3/Titanium.cs)
                    case "Diamond": Sapphire(true); break;
                    case "UraniumOreChunk": Nugget(0x7a9a38,0x2f4418,0xe8ffb0,true); break;
                    case "UraniumDust": Dust(0x35501a,0x5c7a2a,0x9acb4c,0xe8ffb0); break;
                    case "UraniumIngot": Metal(false,0x35501a,0x5c7a2a,0x7a9a38,0x9acb4c,0xe8ffb0); break;
                    case "UraniumRod":   // a titanium tube with a cap at each end and a green window on the fuel
                        Box(11,2,10,4,0x3d4566); Box(12,3,7,1,0xf2f6ff);
                        Box(12,6,8,20,0x7b84a8); Box(13,6,3,20,0xc6cfe6);
                        Box(14,9,4,14,0x35501a); Box(15,10,2,12,0x9acb4c); Box(15,10,1,12,0xe8ffb0);
                        Box(11,26,10,4,0x3d4566); Box(12,27,7,1,0xa3aecb); break;
                    case "TitaniumOreChunk": Nugget(0xa3aecb,0x3b3d55,0xf2f6ff,true); break;
                    case "TitaniumDust": Dust(0x4b5478,0x7b84a8,0xb3bdd8,0xf2f6ff); break;
                    case "TitaniumIngot": case "TitaniumPlate": Metal(name=="TitaniumPlate",0x3d4566,0x7b84a8,0xa3aecb,0xc6cfe6,0xf6f8ff); break;
                    case "TitaniumCircuit": CircuitBoard(0x3d3670,0xb9c4da,0x9deeff); break;
                    case "DiamondCircuit": CircuitBoard(0x1f4f63,0xf0ffff,0x9deeff); break;
                    case "TitaniumCoil": Winding(false,false,false,true); break;
                    case "DiamondDrill": Drill(0x5e52b0,0x9deeff); break;
                    case "TitaniumCrateUpgrade": Upgrade(0x3d4566,0xa3aecb,0xf2f6ff); break;
                    case "TitaniumCasing":
                        Face(0x7b84a8,3,10,16,4,29,10,29,23,16,29,3,23);
                        Face(0xe2e8f8,3,10,16,4,29,10,16,16);
                        Face(0x4b5478,16,16,29,10,29,23,16,29);
                        Face(0x2a2550,6,13,13,16,13,24,6,21);
                        Face(0x7c6cd6,19,17,26,14,26,20,19,23);
                        Box(6,12,3,1,Glint); Box(11,23,2,1,Glint); break;
                    case "TitaniumBatteryCell":
                        Box(12,2,8,4,0x7c6cd6); Box(13,2,5,1,Glint);
                        Box(8,6,16,23,0x4b5478); Box(9,6,13,21,0xb3bdd8);
                        Box(9,7,3,20,0xf2f6ff); Box(8,10,16,14,0x2a2550);
                        Box(10,10,11,12,0x5e52b0); Box(10,10,2,12,0x9deeff);
                        Face(Glint,16,11,20,11,17,15,20,15,14,22,15,17,13,17);
                        Box(10,25,11,1,Glint); break;
                    // the deep dark (DeepDark/DeepItems.cs)
                    case "LithiumOreChunk": Nugget(0xd8b8c8,0x6b6470,0xfff0f8,true); break;
                    case "LithiumDust": Dust(0x7d6874,0xb394a4,0xe0c4d2,0xfff4fa); break;
                    case "LithiumIngot": Metal(false,0x6a5862,0x9d8492,0xc7aebb,0xe6d2dc,0xfffafd); break;
                    case "SilverOreChunk": Nugget(0xd8e2ea,0x3b3d55,0xffffff,true); break;
                    case "SilverDust": Dust(0x6d7884,0xa3b0bc,0xd9e3ea,0xffffff); break;
                    case "SilverIngot": case "SilverPlate": Metal(name=="SilverPlate",0x5c6874,0x94a2b0,0xc3ced8,0xe6eef4,0xffffff); break;
                    case "TungstenOreChunk": Nugget(0x5d7266,0x2a2c3e,0xa9c4b2,true); break;
                    case "TungstenDust": Dust(0x232c28,0x3c4a43,0x5d7266,0x9db8a6); break;
                    case "TungstenIngot": case "TungstenPlate": Metal(name=="TungstenPlate",0x1c2420,0x34413b,0x4c5d54,0x6d8277,0xb4ccbd); break;
                    case "PlatinumOreChunk": Nugget(0xe6e2cf,0x55565e,0xffffff,true); break;
                    case "PlatinumDust": Dust(0x7d7a6a,0xb3af9c,0xe0dcc8,0xffffff); break;
                    case "PlatinumIngot": case "PlatinumPlate": Metal(name=="PlatinumPlate",0x6c695a,0xa19e8a,0xcfcbb8,0xeeeadb,0xffffff); break;
                    case "IridiumOreChunk": Nugget(0xb8b0e6,0x302b3a,0xf2eeff,true); break;
                    case "IridiumDust": Dust(0x4c4568,0x7a72a0,0xb8b0e6,0xf2eeff); break;
                    case "IridiumIngot": case "IridiumPlate": Metal(name=="IridiumPlate",0x3e3858,0x6c6494,0x988fc4,0xc4bdec,0xfaf8ff); break;
                    case "LithiumCell":
                        Box(12,2,8,4,0xb8894a); Box(13,2,5,1,Glint);
                        Box(8,6,16,23,0x5b5560); Box(9,6,13,21,0xb8aeb8); Box(9,7,3,20,0xfff4fa); Box(8,10,16,14,0x4a2340);
                        Box(10,10,11,12,0xa8457e); Box(10,10,2,12,0xf28cc4);
                        Face(Glint,16,11,20,11,17,15,20,15,14,22,15,17,13,17); Box(10,25,11,1,Glint); break;
                    case "SilverWire":
                        Box(4,9,24,5,0x5c6874); Box(5,10,22,3,0xc3ced8); Box(5,10,22,1,0xffffff);
                        Box(4,18,24,5,0x5c6874); Box(5,19,22,3,0xc3ced8); Box(5,19,22,1,0xffffff); break;
                    case "SilverCoil": Coil(0x5c6874,0xc3ced8,0xffffff,0x3a2f4a); break;
                    case "SilverCircuit": CircuitBoard(0x24324d,0xe6eef4,0x7fe7ff); break;
                    case "ProcessorBlade":   // a slim board with two chips under coolers
                        Box(3,12,26,10,0x1b2430); Box(4,13,24,7,0x2f6b55); Box(4,13,24,1,0x58a586);
                        Box(6,14,7,5,0x8b97a5); Box(15,14,7,5,0x8b97a5); for (int i=0;i<3;i++) { Box(7+i*2,14,1,5,0x3a4350); Box(16+i*2,14,1,5,0x3a4350); }
                        Box(24,14,3,2,0x5fe8ff); Box(24,17,3,1,0x7cf29a); Box(6,22,14,2,0xe5a553); break;
                    case "SilverProcessor":
                        for (int i=0;i<5;i++) { Box(7+i*4,3,2,26,0xc3ced8); Box(3,7+i*4,26,2,0xc3ced8); }
                        Box(6,6,20,20,0x161c28); Box(7,7,18,18,0x263247); Box(7,7,18,1,0x4d6285);
                        Box(11,11,10,10,0x1c6f86); Box(12,12,8,8,0x5fe8ff); Box(13,13,3,3,0xeaffff); break;
                    case "TungstenCarbide":
                        Face(0x141a18,16,2,29,11,25,26,8,28,3,13); Face(0x3d4a45,16,4,27,12,23,24,9,26,5,13);
                        Face(0x5f7368,16,4,27,12,17,14,5,13); Face(0x8fa89a,16,4,19,9,14,12,5,13); Face(0x2a332f,17,14,27,12,23,24,14,25); Dot(12,8,Glint); Dot(20,18,0xb4ccbd); break;
                    case "TungstenBlade":   // one blade of the claw
                        Face(0x141a18,4,29,8,17,18,7,30,2,25,12,15,20,10,29); Face(0x5f7368,6,27,10,18,19,9,28,4,23,11,14,18,9,27);
                        Face(0xb4ccbd,10,18,19,9,28,4,18,11,11,19); Box(4,24,6,5,0x3a3d46); Box(5,25,4,2,0xe8a53a); break;
                    case "Servo":
                        Box(6,10,20,16,0x2b313c); Box(7,11,18,14,0x4e5e76); Box(7,11,18,2,0x8fa3bf); Box(3,20,4,4,0x2b313c); Box(25,20,4,4,0x2b313c);
                        Box(12,4,8,7,0xb9a064); Box(13,4,6,1,0xf4dfa0); Box(15,2,2,3,0xd8dde4); Box(10,16,12,5,0x1c222c); Box(11,17,4,3,0x5fe8ff); Box(17,17,4,3,0xe8a53a); break;
                    case "ArmorFrame":   // the bones of a suit
                        Box(14,3,4,26,0x7b84a8); Box(14,3,1,26,0xc6cfe6); Box(5,6,22,4,0x4b5478); Box(5,6,22,1,0xc6cfe6); Box(8,14,16,3,0x4b5478); Box(8,14,16,1,0xa3aecb); Box(9,21,14,3,0x4b5478); Box(9,21,14,1,0xa3aecb);
                        Box(4,6,3,14,0x4b5478); Box(25,6,3,14,0x4b5478); Box(13,11,6,2,0x5fe8ff); break;
                    case "PowerCore":
                        Box(9,2,14,4,0x3d4566); Box(9,26,14,4,0x3d4566); Box(10,2,11,1,0xc6cfe6); Box(7,5,3,22,0x4b5478); Box(22,5,3,22,0x4b5478);
                        Box(10,6,12,20,0x0f3c4a); Box(11,7,10,18,0x1c90ad); Box(13,8,6,16,0x5fe8ff); Box(15,9,2,14,0xf0ffff);
                        for (int i=0;i<3;i++) Box(10,10+i*5,12,1,0x2a2550); break;
                    case "DataCartridge": Cartridge(0x2a3c50,0x47647f,0x3fc6de,0xaef4ff); break;
                    case "AdvancedCartridge": Cartridge(0x3d2f6a,0x6b5ab0,0xc99bff,0xf4e6ff); break;
                    case "PowerClaw":   // a gauntlet with three blades
                        Face(0x141a18,9,14,3,3,7,1,14,12); Face(0x9db8a6,10,13,5,3,7,2,13,12);
                        Face(0x141a18,14,12,14,1,18,1,19,12); Face(0xb4ccbd,15,12,15,2,17,2,18,12);
                        Face(0x141a18,19,12,26,1,30,4,23,14); Face(0x9db8a6,20,12,26,3,28,4,22,13);
                        Box(8,12,16,10,0x222a36); Box(9,13,14,8,0x4e5e76); Box(9,13,14,2,0x8fa3bf); Box(13,15,6,4,0x1c6f86); Box(14,16,4,2,0x9df6ff);
                        Box(10,22,12,8,0x222a36); Box(11,22,10,7,0x364254); Box(11,24,10,1,0xe8a53a); Box(6,15,3,6,0x222a36); break;
                    case "RocketNozzle":
                        Box(12,2,8,6,0x3a3d46); Box(13,2,3,6,0xb5bec9); Face(0x141a18,12,8,20,8,28,29,4,29); Face(0x4c5d54,13,9,19,9,26,27,6,27);
                        Face(0x8fa89a,13,9,15,9,11,27,6,27); Box(9,17,14,1,0x1c2420); Box(7,22,18,1,0x1c2420); Box(8,28,16,2,0xf08a24); break;
                    case "LuniteCrystal":
                        Face(0x2a2f6e,16,1,24,10,21,28,11,28,8,10); Face(0x7c8cf0,16,3,22,11,16,26,10,11); Face(0xb4c4ff,16,3,16,26,10,11); Face(0xeaf0ff,15,5,15,13,12,11);
                        Face(0x2a2f6e,5,16,10,20,9,29,3,28); Face(0x9dacff,5,18,9,21,8,27,4,26); Face(0x2a2f6e,27,15,30,20,28,29,22,29); Face(0x9dacff,27,17,28,21,26,27,24,27); break;
                    case "HeliumCell":
                        Box(11,2,10,4,0x55565e); Box(12,2,7,1,Glint); Box(7,6,18,23,0x3a3d46); Box(8,7,16,21,0x8a8d96); Box(8,7,3,21,0xd8dbe2);
                        Box(11,10,10,14,0x5a4312); Box(12,11,8,12,0xf2b93a); Box(13,12,3,10,0xfff0b0); Box(17,14,2,2,0xffffff); Box(15,19,2,2,0xffffff); break;
                    case "StalkerEye":
                        Face(0x0b0c12,2,16,9,8,16,5,23,8,30,16,23,24,16,27,9,24); Face(0xd9e0c8,5,16,10,10,16,8,22,10,27,16,22,22,16,24,10,22);
                        Face(0xf6faea,8,15,11,11,16,9,20,10,14,16); Box(14,9,4,14,0x0b0c12); Box(15,11,2,10,0x23263a); Box(13,12,1,3,Glint); break;
                    case "CoalDust": Dust(0x171723,0x30303d,0x474853,0x757581); break;
                    case "IronDust": Dust(0x464653,0x767886,0xa2a5af,0xe2dfd7); break;
                    case "TinDust": Dust(0x61788b,0x94b2c7,0xc0d8e3,0xf2ffff); break;
                    case "CopperDust": Dust(0x722d20,0xb8522b,0xe27a39,0xffbb75); break;
                    case "BronzeDust": Dust(0x674023,0xa37032,0xda9c45,0xffdb82); break;
                    case "RefinedIronDust": Dust(0x313949,0x505c74,0x798ca6,0xc4d8ed); break;
                    case "SteelDust": Dust(0x22272b,0x464f55,0x747f86,0xd2dde2); break;
                    case "SteelIngot": case "SteelPlate": Metal(name=="SteelPlate",0x2a3136,0x5b666d,0x8e999f,0xbfc8cc,0xf4fbfd); break;
                    case "BronzeIngot": case "BronzePlate":
                        Metal(name=="BronzePlate",0x63401b,0x915c24,0xc38838,0xe1ac56,0xffdf8b); break;
                    case "RefinedIronIngot": case "RefinedIronPlate":
                        Metal(name=="RefinedIronPlate",0x26344d,0x3c5174,0x687ea0,0x99b0d1,0xd1e4ff); break;
                    case "ThinCarbonPlating": Metal(true,0x171a20,0x252930,0x393e47,0x505867,0x8996a3); break;
                    case "NickelIngot": Metal(false,0x41483c,0x70786a,0x9ca593,0xc3cbbd,0xeaf0df); break;
                    case "NickelWire":
                        Box(5,12,22,8,0x41483c); Box(6,13,20,5,0xa9b3a0); Box(7,13,18,2,0xeaf0df); break;
                    case "NickelWireCoil": Winding(true,false); break;
                    case "CopperCasing":
                        Face(0xa8492a,3,10,16,4,29,10,29,23,16,29,3,23);
                        Face(0xed9155,3,10,16,4,29,10,16,16);
                        Face(0x793020,16,16,29,10,29,23,16,29);
                        Face(0x202734,6,13,13,16,13,24,6,21);
                        Face(0xd66a38,19,17,26,14,26,20,19,23); break;
                    case "CarbonFiber":
                        Box(5,5,22,22,0x171a20);
                        for (int x=7;x<25;x+=4) for (int y=7;y<25;y+=4)
                            Box(x,y,3,3,(x+y)%8==0?0x505867:0x303641);
                        break;
                    case "IndustrialCircuit": CircuitBoard(0x763e27,0xe5a553,0xffdd8d); break;
                    // Grid monitor parts (placeholders in the style of their neighbours).
                    case "BauxiteIngot": case "BauxitePlate":
                        Metal(name=="BauxitePlate",0x5e2a17,0x8c4326,0xb8653a,0xd98a5a,0xf7c29a); break;
                    case "GoldCoil": Winding(false,false,true); break;
                    // Industrial tier 2 parts (placeholders in the style of their neighbours).
                    case "DenseGoldCable": Winding(false,true,true); break;
                    case "AdvancedIndustrialCircuit": CircuitBoard(0x5a4416,0xf1c34b,0xfff2a8); break;
                    case "CarbonSupportCasing":
                        Face(0x252930,3,10,16,4,29,10,29,23,16,29,3,23);
                        Face(0x505867,3,10,16,4,29,10,16,16);
                        Face(0x171a20,16,16,29,10,29,23,16,29);
                        Face(0x0e1016,6,13,13,16,13,24,6,21);
                        Face(0x393e47,19,17,26,14,26,20,19,23);
                        Box(6,12,3,1,Glint); Box(11,23,2,1,Glint); break;
                    case "JungleVine":   // three strands, with leaves to both sides
                        for (int s=0; s<3; s++)
                        {
                            int vx = 7+s*9, end = 29-s*5;
                            Box(vx,1,2,end,0x1d3a27); Box(vx,1,1,end,0x2f5f3f);
                            for (int y=4+s*2; y<end-2; y+=6)
                            {
                                Face(0x24573a, vx,y, vx-5,y+1, vx-5,y+4, vx,y+3); Face(0x3f8a5a, vx,y, vx-5,y+1, vx-4,y+2, vx,y+1);
                                Face(0x24573a, vx+2,y+3, vx+7,y+4, vx+7,y+7, vx+2,y+6); Face(0x3f8a5a, vx+2,y+3, vx+7,y+4, vx+6,y+5, vx+2,y+4);
                            }
                        }
                        break;
                    case "JungleFern":   // fronds that arch over from one foot
                        for (int f=0; f<7; f++)
                        {
                            float lean = (f-3)/3f, tall = 23f-6f*Mathf.Abs(lean);
                            for (int k=0; k<=26; k++)
                            {
                                float t = k/26f, fx = 16f+lean*14f*t, fy = 29f-tall*Mathf.Sin(t*2.2f)*1.02f;
                                int wide = t<.15f ? 1 : Mathf.Max(1,Mathf.RoundToInt(3.4f*(1f-t)));
                                Box(Mathf.RoundToInt(fx),Mathf.RoundToInt(fy),1,wide+1,k%3==0 ? 0x1f4a31 : f%2==0 ? 0x357a4e : 0x4b9a64);
                            }
                        }
                        Box(14,27,5,3,0x1d3a27);
                        break;
                    case "HeavyCompressedCarbon": Metal(false,0x0a0c10,0x12151b,0x1d2128,0x2e343e,0x6a7686); break;
                    case "TitaniumPlatinumPlate": Metal(true,0x4a5058,0x7b848f,0xb5bec9,0xe6edf4,0xffffff); break;
                    case "Jetpack":
                        Box(5,6,9,20,0x5a5f6a); Box(18,6,9,20,0x5a5f6a); Box(5,6,3,20,0x8b919c); Box(18,6,3,20,0x8b919c);
                        Box(11,6,3,20,0x3d414a); Box(24,6,3,20,0x3d414a); Box(5,4,9,3,0xb74a38); Box(18,4,9,3,0xb74a38);
                        Box(8,26,3,3,0x3a3a40); Box(21,26,3,3,0x3a3a40); Box(8,29,3,2,0xffa63d); Box(21,29,3,2,0xffa63d);
                        Box(14,12,4,4,0x3a3a40); Box(14,18,4,2,0x3a3a40); break;
                    case "BatteryPack":
                        Box(6,6,20,22,0x2f6b3a); Box(6,6,20,3,0x56b062); Box(6,6,3,22,0x56b062); Box(23,6,3,22,0x1e4526);
                        Box(12,3,8,3,0x8a8d96); Box(4,12,2,10,0x3a3a40); Box(26,12,2,10,0x3a3a40);
                        Face(0xffe27a, 17,10, 11,18, 15,18, 13,25, 21,15, 17,15, 19,10); break;
                    case "Hoverpack":
                        Box(4,12,24,9,0x4b6f94); Box(4,12,24,2,0x8fb6dc); Box(4,19,24,2,0x2b4561); Box(8,9,16,3,0x6a8caf);
                        Box(14,6,4,3,0x3a3a40); Box(7,21,18,2,0x7fd6ff); Box(10,23,12,2,0x4cb0e6); Box(13,25,6,2,0x2d86c0); break;
                    case "Wristwatch":
                        Box(12,2,8,9,0x3a2f25); Box(12,21,8,9,0x3a2f25); Box(14,4,4,1,0x6b5a45); Box(14,25,4,1,0x6b5a45);
                        Box(8,9,16,14,0xc9a43c); Box(8,9,16,2,0xf1d56a); Box(10,11,12,10,0xfff6d7);
                        Box(15,12,2,5,0x202020); Box(15,16,4,2,0x202020); break;
                    case "Gasoline":
                        Box(10,5,12,3,0x3a3a40); Box(11,8,10,3,0x8a8d96);
                        Box(6,11,20,18,0x2f2a1f); Box(7,12,18,16,0xe0a423);
                        Box(7,12,18,3,0xb77a14); Box(9,15,3,11,0xffe27a); Box(20,22,4,4,0xc98a16); break;
                    case "BauxiteCasing":
                        Face(0x8c4326,3,10,16,4,29,10,29,23,16,29,3,23);
                        Face(0xd98a5a,3,10,16,4,29,10,16,16);
                        Face(0x5e2a17,16,16,29,10,29,23,16,29);
                        Face(0x202734,6,13,13,16,13,24,6,21);
                        Face(0xb8653a,19,17,26,14,26,20,19,23);
                        Box(6,12,3,1,Glint); Box(11,23,2,1,Glint); break;
                    case "BronzeCasing":
                        Face(0x97552b,3,10,16,4,29,10,29,23,16,29,3,23);
                        Face(0xf1bd71,3,10,16,4,29,10,16,16);
                        Face(0x603a22,16,16,29,10,29,23,16,29);
                        Face(0x202734,6,13,13,16,13,24,6,21);
                        Face(0xd38f4c,19,17,26,14,26,20,19,23);
                        Box(6,12,3,1,Glint); Box(11,23,2,1,Glint); break;
                    default: return false;
                }
                return true;
            }

            // A ring of bright wire round a dark core (silver).
            void Coil(int shade, int wire, int light, int core)
            {
                Box(6,5,20,22,core); for (int y=7;y<25;y+=3) { Box(4,y,24,2,shade); Box(5,y,22,1,wire); Box(6,y,6,1,light); }
                Box(2,3,5,26,0x3a3d46); Box(25,3,5,26,0x3a3d46); Box(3,4,1,24,0x8a8d96); Box(26,4,1,24,0x8a8d96);
            }

            // A data cartridge: a flat box with a label that glows and gold contacts.
            void Cartridge(int shade, int paint, int glow, int light)
            {
                Box(5,3,22,24,shade); Box(6,4,20,22,paint); Box(6,4,20,1,light); Box(6,4,1,22,light);
                Box(9,7,14,10,0x07161c); for (int i=0;i<4;i++) Box(10,8+i*2,5+i*7%8,1,i==1?light:glow);
                Box(9,19,14,2,shade); Box(9,22,14,2,shade); for (int i=0;i<6;i++) Box(8+i*3,26,2,4,0xe5a553);
            }

            void Drill(int paint, int lit)
            {
                Face(0x3c414c, 5,11, 17,11, 20,17, 13,20, 10,27, 4,27, 7,18);
                Box(3,24,10,4,0x202633); Box(5,25,6,1,lit);
                Box(2,7,16,11,paint); Box(3,7,15,3,lit); Box(3,16,15,2,0x303443);
                for (int x=5;x<12;x+=3) Box(x,11,2,3,Edge);
                Box(16,7,5,11,0x4c535e); Box(17,8,2,8,0xaabdc1);
                Face(0x81919b, 21,9, 31,12, 21,16);
                Face(0xe4eff5, 21,9, 31,12, 21,12);
                for (int i=0;i<3;i++) Box(22+2*i,10+i,1,5-i,0x484753);
                Box(12,18,3,3,0xffbb60);
            }

            // The block atlas only contains the crank hub and the beacon lens.
            // Show the whole fitting on the inventory sheet.
            void Crank()
            {
                Box(8,21,5,9,0x434956); Box(9,24,2,6,0xadbcc3);
                Face(0x454954,3,17,17,17,17,23,10,26,3,23);
                Face(0x7d8996,3,17,10,20,10,26,3,23);
                Face(0xb7c5c7,3,17,10,14,17,17,10,21);
                Box(8,12,5,6,0x536273);
                Face(0x48515e,6,12,23,5,29,8,29,12,11,19,6,16);
                Face(0xc0ced2,6,12,23,5,29,8,11,15);
                Face(0x8e9da8,6,12,11,15,11,19,6,16);
                Box(9,12,3,2,0x526074); Box(14,11,4,1,Glint);
                Box(22,2,6,8,0x723e27); Box(22,3,4,6,0xb4652f);
                Box(22,3,2,5,0xe29d4a); Box(21,2,8,2,0x895436);
                Box(22,2,5,1,0xffcb71);
            }

            void RocketIcon()
            {
                Face(0x5a1512,16,1,12,8,20,8,16,1); Face(0xc83a2c,16,2,13,8,19,8,16,2);
                Box(11,8,10,15,0x3a3d46); Box(12,8,8,14,0xdfe1e8); Box(12,8,2,14,0xf6f7fb); Box(18,8,2,14,0xa9adb9);
                Box(12,9,8,1,0xc83a2c); Box(14,11,4,4,0xb0863c); Box(15,12,2,2,0x67c4f2);
                Face(0x7c1f18,11,16,6,22,6,28,11,24); Face(0xc83a2c,11,17,7,22,7,26,11,23);
                Face(0x7c1f18,21,16,26,22,26,28,21,24); Face(0xc83a2c,21,17,25,22,25,26,21,23);
                Box(13,23,6,2,0x2b2d35); Face(0xf08a24,13,25,19,25,16,31,13,25); Face(0xffdf6b,15,25,17,25,16,28,15,25);
            }

            void Beacon(bool lit)
            {
                Box(6,23,20,6,0x383c47); Box(8,25,11,3,0x687785);
                Box(8,22,16,3,0x754028); Box(9,22,12,2,0xe29d4a);
                Box(8,9,16,13,0x4b6170); Box(9,9,13,12,0xb0cbcd);
                Face(0x78162e,10,15,14,10,19,10,22,15,16,21);
                Face(0xf0354a,10,15,14,10,18,10,16,19);
                Face(0xff9d91,11,14,14,10,16,10,14,14);
                Box(9,10,2,4,0xedffff); Box(21,16,1,4,0xe3fbff);
                Box(7,7,18,3,0x444c57); Box(9,6,14,3,0x8f9da9);
                Box(9,6,8,1,0xdbe7e7);
                if (lit)
                {
                    Box(14,1,4,9,0xe1243d); Box(15,1,2,9,0xffd5b9);
                    Box(12,6,8,2,0xff6153);
                }
            }

            // A riveted metal frame around an open centre, with an upward arrow.
            void Upgrade(int shade, int metal, int light)
            {
                Box(5,6,24,24,shade);
                Box(7,4,22,24,metal);
                Box(7,4,22,2,light); Box(7,6,2,20,light);
                Box(11,9,14,15,0x293039);
                Box(11,9,12,13,0x151b27);
                for(int i=0;i<2;i++)
                for(int j=0;j<2;j++)
                {
                    int x=8+i*18,y=6+j*19;
                    Box(x,y,2,2,shade); Dot(x,y,Glint);
                }
                Face(0x151b27,6,13,16,2,27,13,21,13,21,23,11,23,11,13);
                Face(Glint,9,12,16,4,24,12,19,12,19,21,13,21,13,12);
                Box(17,12,2,9,light);
            }

            public bool Draw(ushort key, Color32[] px, int w, int ox, int oy)
            {
                if (Farm(key)) { Bake(px, w, ox, oy); return true; }   // hoe, crops and seeds (FarmIcons.cs)
                if (ItemInfo.IsBlock(key) && (BlockType)key!=BlockType.Crank && (BlockType)key!=BlockType.Rocket && (BlockType)key!=BlockType.JungleVine && (BlockType)key!=BlockType.JungleFern && !BlockInfo.IsBeacon((BlockType)key)) return false;
                System.Array.Clear(ink,0,ink.Length);
                var id=(ItemId)key;
                if (ItemInfo.IsBlock(key))
                {
                    var block=(BlockType)key;
                    if (block==BlockType.Crank) Crank();
                    else if (block==BlockType.Rocket) RocketIcon();
                    else if (block==BlockType.JungleVine || block==BlockType.JungleFern) RegisteredPart(block.ToString());
                    else Beacon(block==BlockType.BeaconLit);
                }
                else switch (id)
                {
                    case ItemId.IronCrateUpgrade: Upgrade(0x495466,0x94a7ba,0xdaeaf0); break;
                    case ItemId.BronzeCrateUpgrade: Upgrade(0x6a3725,0xc0773a,0xffbb75); break;
                    case ItemId.GoldCrateUpgrade: Upgrade(0x955015,0xe9b33a,0xffef89); break;
                    case ItemId.GoldIngot: case ItemId.GoldPlate:
                        Metal(id==ItemId.GoldPlate,0x874719,0xb96813,0xdc9020,0xffc539,0xffef89); break;
                    case ItemId.IronIngot: case ItemId.IronPlate:
                        Metal(id==ItemId.IronPlate,0x434956,0x727d8c,0x909eac,0xbcc9d0,0xe8eced); break;
                    case ItemId.CopperIngot: case ItemId.CopperPlate:
                        Metal(id==ItemId.CopperPlate,0x793020,0xa8492a,0xd66a38,0xed9155,0xffc583); break;
                    case ItemId.TinIngot: case ItemId.TinPlate:
                        Metal(id==ItemId.TinPlate,0x485a78,0x7197b0,0xabc8d7,0xd1e8ed,0xf6ffff); break;
                    case ItemId.Ruby: Crystal(true); break;
                    case ItemId.Cobaltine: Crystal(false); break;
                    case ItemId.Voltite: Crystal(false, true); break;
                    case ItemId.VoltiteDrill: Drill(0xc3ccd8,0xeef7ff); break;
                    case ItemId.ExplosiveCharge:   // three red sticks in a dark band, a fuse on top
                        for (int i=0;i<3;i++) { Box(7+i*6,9,6,19,0x7a1d15); Box(8+i*6,9,4,19,0xc8372a); Box(8+i*6,9,1,19,0xf07a5c); }
                        Box(6,15,20,4,0x2a2a31); Box(6,15,20,1,0x55555f);
                        Box(15,5,2,4,0x3b3b44); Box(17,3,2,2,0x3b3b44); Box(19,2,2,2,0xffc548); break;
                    case ItemId.OilCanister:   // retired (Items.cs): a dark jerry can with a yellow label and a spout
                        Box(7,8,18,21,0x18171d); Box(8,9,16,19,0x2e2c36); Box(8,9,2,19,0x4a4856);
                        Box(10,14,12,8,0xd9a321); Box(11,15,10,1,0xffd76a); Box(12,17,8,3,0x18171d);
                        Box(9,5,8,3,0x2e2c36); Box(10,6,6,1,0x4a4856); Box(19,4,4,4,0x55535f); Box(20,3,2,1,0x8e8c99); break;
                    case ItemId.Coal: Nugget(0x41414c,0x232433,0x767785,false); break;
                    case ItemId.Charcoal: Nugget(0x4c3a34,0x332a28,0x87664d,false); break;
                    case ItemId.IronOreChunk: Nugget(0xbe8060,0x534745,0xf5c298,true); break;
                    case ItemId.CopperOreChunk: Nugget(0xe37535,0x623835,0xffb76b,true); break;
                    case ItemId.TinOreChunk: Nugget(0x9ebacb,0x474b5c,0xdff9ff,true); break;
                    case ItemId.IronGear: Gear(); break;
                    case ItemId.WoodenGear: Gear(0x8a5a32,0x66401f,0xa8774a,0x3f2712,0x2e1c0d,0xa8774a); break;
                    case ItemId.BronzeGear: Gear(0xd29a4c,0xa56f2c,0xf7cd80,0x6b441d,0x4f3114,0xf7cd80); break;
                    case ItemId.GoldGear: Gear(0xffcf4a,0xdc9020,0xfff0a0,0x874719,0x6e3a12,0xfff0a0); break;
                    case ItemId.SapphireGear: Gear(0x4f8fe0,0x2f5fb4,0xa8d4ff,0x1d3672,0x16285a,0xa8d4ff); break;
                    case ItemId.WindTurbine:   // three blades round a hub
                        Face(0x525a66,14,15,13,3,19,2,18,15); Face(0xcfd8dc,14,15,14,3,18,3,17,15); Box(14,2,5,3,0xc0402e);
                        Face(0x525a66,15,15,28,21,26,27,14,19); Face(0xaab6bd,15,16,27,22,25,26,14,19); Box(25,23,4,4,0xc0402e);
                        Face(0x525a66,14,15,5,27,2,21,14,14); Face(0xbfcacf,14,16,5,26,3,22,14,15); Box(2,22,4,4,0xc0402e);
                        Box(12,13,8,8,0x3c434c); Box(13,14,6,6,0x8b97a0); Box(14,15,2,2,Glint); break;
                    case ItemId.TinWireCoil:
                    case ItemId.CopperCoil:
                    case ItemId.DenseCopperCoil: Winding(id==ItemId.TinWireCoil,id==ItemId.DenseCopperCoil); break;
                    case ItemId.BatteryCell: case ItemId.NickelBatteryCell:
                        Box(12,2,8,4,0xc57844); Box(13,2,5,1,Glint);
                        Box(8,6,16,23,0x495158); Box(9,6,13,21,0x97a6a7);
                        Box(9,7,3,20,0xd3dbcf); Box(8,10,16,14,0x1e493b);
                        Box(10,10,11,12,id==ItemId.NickelBatteryCell?0x376689:0x439258); Box(10,10,2,12,id==ItemId.NickelBatteryCell?0x83c7dc:0x7cc68a);
                        Face(Glint,16,11,20,11,17,15,20,15,14,22,15,17,13,17);
                        Box(10,25,11,1,Glint);break;
                    case ItemId.RawRubber:
                        Face(0x86552c,5,20,11,13,14,6,18,4,22,12,27,19,25,25,16,28,8,26);
                        Face(0xe9a648,5,20,11,13,14,6,18,4,20,13,24,20,20,24,11,25,7,23);
                        Face(0xffda73,6,20,13,11,17,7,16,15,12,22,8,22);
                        Box(10,16,3,3,Glint);Box(13,13,2,2,Glint);break;
                    case ItemId.Rubber:
                        Face(0x20202a,3,14,16,6,29,12,29,21,16,28,3,23);
                        Face(0x454451,3,14,16,6,29,12,16,20);
                        Face(0x34333e,3,15,16,21,16,26,3,22);
                        Face(0x777683,4,14,16,6,19,8,7,15);
                        Face(0x646374,9,17,22,9,25,10,12,18);break;
                    case ItemId.AdvancedCircuit: CircuitBoard(0x16615d,0xc3a860,0x52e6c6); break;
                    case ItemId.QuantumCircuit: CircuitBoard(0x4d3580,0x72d0d6,0xf5aaff); break;
                    case ItemId.ElectronicCircuit: CircuitBoard(0x315e3a,0xd9a04e,0xb1dc68); break;
                    case ItemId.BasicDrill: Drill(0xa56627,0xffbd55); break;
                    case ItemId.IndustrialDrill: Drill(0x285387,0x6bbcec); break;
                    case ItemId.Motor:
                        Box(27,14,4,4,0x9aa3ae); Box(27,14,4,1,Glint);
                        Box(5,7,20,18,0x3a424e); Box(6,8,18,16,0xb4652f);
                        for (int x=7;x<24;x+=3) { Box(x,8,1,16,0x7a3f1f); Box(x+1,8,1,16,0xe29d4a); }
                        Box(3,6,4,20,0x5b6571); Box(3,6,1,20,0xb3c3c6); Box(23,6,4,20,0x5b6571); Box(23,6,1,20,0xb3c3c6);
                        Box(8,25,14,3,0x303443); Box(10,4,8,3,0x495158); Box(11,4,3,1,0xffbd55); break;
                    case ItemId.Chainsaw:
                        for (int i=0;i<7;i++) { Box(11+2*i,12-2*i,2,2,0x8d949f); Box(17+2*i,18-2*i,2,2,0x8d949f); }
                        Face(0x4a515d, 11,14, 25,0, 31,6, 17,20);
                        Face(0xaab2c0, 12,14, 25,1, 27,3, 14,16);
                        Face(0x6b7482, 16,18, 29,5, 30,6, 17,19);
                        Face(0x9a2a24, 4,18, 11,11, 20,20, 13,27);
                        Face(0xe0552a, 5,17, 12,10, 19,17, 12,24);
                        Face(0xff9155, 6,16, 12,10, 14,12, 8,18);
                        Box(11,16,3,3,0x3c414c); Box(12,17,1,1,Glint);
                        Face(0x3f4e60, 1,24, 6,19, 11,24, 6,29); Face(0x141a22, 4,24, 6,22, 8,24, 6,26);
                        Face(0x55677c, 15,24, 21,18, 23,20, 17,26); break;
                    case ItemId.MachineCasing:
                        Face(0x5b6571,3,10,16,4,29,10,29,23,16,29,3,23);
                        Face(0xb3c3c6,3,10,16,4,29,10,16,16);
                        Face(0x333d48,16,16,29,10,29,23,16,29);
                        Face(0x1e252d,6,13,13,16,13,24,6,21);
                        Face(0x84969e,19,17,26,14,26,20,19,23);
                        Box(6,12,3,1,Glint); Box(11,23,2,1,0xb2c5c6); break;
                    case ItemId.CactusSubstance:
                        Face(0x305b31,3,23,7,16,11,15,14,8,21,9,25,18,29,21,26,25,13,27,5,25);
                        Face(0x77ae45,3,23,7,16,11,15,14,8,21,9,24,18,20,21,10,24);
                        Face(0xbada65,7,18,14,9,19,10,13,17); Box(13,12,3,2,Glint);break;
                    case ItemId.GoblinRelic:
                        Face(0x985229,4,10,16,3,28,10,26,21,16,29,6,21);
                        Face(0xe09b3e,4,10,16,3,28,10,23,20,16,27,7,20);
                        Face(0xffda73,4,10,16,3,16,27,7,20);
                        Face(0x653329,7,11,14,14,13,18,8,16);
                        Face(0x653329,25,11,18,14,19,18,24,16);
                        Box(13,21,6,2,Edge); Box(10,14,3,1,0x9ef072);Box(19,14,3,1,0x9ef072);break;
                    default: if (!RegisteredPart(id.ToString())) return false; break;
                }
                Bake(px,w,ox,oy);
                return true;
            }

            // Copies ink into the atlas cell and puts a one pixel outline round it.
            void Bake(Color32[] px, int w, int ox, int oy)
            {
                for (int y=0;y<Cell;y++)
                for (int x=0;x<Cell;x++)
                {
                    int c=ink[x,y];
                    if (c==0)
                    {
                        if ((x==0 || ink[x-1,y]==0) && (x==31 || ink[x+1,y]==0) &&
                            (y==0 || ink[x,y-1]==0) && (y==31 || ink[x,y+1]==0)) continue;
                        c=Edge;
                    }
                    px[(oy+31-y)*w+ox+x]=new Color32((byte)(c>>16),(byte)(c>>8),(byte)c,255);
                }
            }
        }
    }
}
