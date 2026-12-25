using System;
using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Pixel-art icons for every block and item, built once at runtime into one small texture
    /// (32 x 32 pixels per icon, point filtered).
    ///
    /// Blocks are drawn as a little 3D cube cut from their own block textures (top lit, the two
    /// sides shaded), so a new block gets an icon by itself. Parts.cs draws resources at native resolution.
    /// The remaining items use 16 x 16 sprites at 2x with a palette per item.
    ///
    /// Sprite rows are written top row first in a run-length form: "3.o8co" means 3 x '.', 1 x 'o',
    /// 8 x 'c', 1 x 'o'; rows shorter than 16 are padded with '.'. Letters (see Paint):
    /// . clear, o outline, a main, b main dark, c main light, d accent, e accent 2, f accent dark,
    /// w white, k black, g green, y yellow, p brown, r red.
    /// </summary>
    public static partial class ItemIcons
    {
        public const int Cell = 32;
        const int Cols = 16;

        static Texture2D atlas;
        static readonly Dictionary<ushort, Rect> coords = new Dictionary<ushort, Rect>();

        /// <summary>The icon texture (built the first time it is asked for).</summary>
        public static Texture2D Atlas { get { if (atlas == null) Build(); return atlas; } }

        /// <summary>Where an item's icon sits in Atlas, as 0..1 texture coordinates (GUI.DrawTextureWithTexCoords).</summary>
        public static bool TryGet(ushort id, out Rect texCoords)
        {
            if (atlas == null) Build();
            return coords.TryGetValue(id, out texCoords);
        }

        // ---- shapes -----------------------------------------------------------------------------

        static readonly string[] Pebble =
        {
            "", "", "", "", "", "", "",
            "6.4o", "4.2o2a2c2o", "3.o5ac2ao", "2.o2ad7ao", "2.o6ad3ao", "2.ob8abo", "3.o8bo", "4.8o",
        };

        // A knapped flint blade (Oliver: thin and sharp): a long grey-brown blade with a needle tip at the top right, a
        // bright ridge down the middle, a dark facet on the far side and chalky cortex on the blunt butt.
        static readonly string[] FlintShard =
        {
            "",
            "14.o", "13.2o", "12.oco", "11.ocao", "10.oc2ao", "9.oca2bo", "8.oc2a2bo", "7.oc3abo",
            "6.oc3a2bo", "5.oc3a2bo", "4.odc3abo", "3.o2dc2abo", "3.o3dabo", "4.o2dbo", "5.3o",
        };

        // A lumpy rust-brown iron pebble with bright rust specks.
        static readonly string[] IronLump =
        {
            "", "", "", "", "",
            "5.5o", "4.oc2adao", "3.oc5abo", "2.oc2ad4abo", "2.o7a2bo", "2.o2ad4a2bo", "3.ob5a2bo", "4.o2b4abo", "5.7o",
        };

        // A chisel: a steel blade with a bright cutting edge on a short wooden handle.
        static readonly string[] ChiselShape =
        {
            "", "",
            "11.3o", "10.ow2do", "9.ow2do", "8.o2dfo", "7.o2fo", "6.o2ao", "5.oabo", "4.o2ao", "3.oabo", "2.o2ao", "1.oabo", "1.3o",
        };

        static readonly string[] Stick =
        {
            "", "",
            "12.2o", "11.o2ao", "10.oabo", "9.o2ao", "8.oabo", "7.o2ao", "6.oabo", "5.o2ao", "4.oabo",
            "3.o2ao", "2.oabo", "1.o2ao", "1.2o",
        };

        static readonly string[] Axe =
        {
            "",
            "5.8o", "5.o4b3ao", "2.4o4b4ao", "2.o3a4b4aco", "2.o3a4b4aco", "2.o3a4b4aco", "2.4o4b4ao",
            "5.o4b3ao", "6.o2eo3o", "6.o2eo", "6.o2eo", "6.o2eo", "6.o2eo", "6.o2eo", "6.4o",
        };

        static readonly string[] Sword =
        {
            "",
            "7.2o", "6.oaco", "6.oaco", "6.oaco", "6.oaco", "6.oaco", "6.oaco", "6.oaco", "6.oaco",
            "4.o6do", "4.8o", "6.o2eo", "6.o2eo", "6.o2eo", "6.4o",
        };

        static readonly string[] Pickaxe =
        {
            "",
            "4.8o", "2.2o8c2o", "1.o12ao", "o3a2o4b2o3ao", "o2ao.o4bo.o2ao", "2o3.o4bo3.2o",
            "6.o2eo", "6.o2eo", "6.o2eo", "6.o2eo", "6.o2eo", "6.o2eo", "6.o2eo", "6.o2eo", "6.4o",
        };

        static readonly string[] Drill =
        {
            "", "", "", "",
            ".8o", ".o6co5o", ".o2a2e2ao5do", ".o6ao6do", ".o6ao6do", ".o2a2e2ao5do", ".o6bo5o",
            ".o3b4o", ".o3bo", ".o3bo", ".5o",
        };

        static readonly string[] Wire =
        {
            "", "", "",
            "5.6o", "3.2o2c4a2o", "2.o3a4o3ao", "2.o2ao4.o2ao", "2.o2ao4.o2ao", "2.o2ao4.o2ao",
            "2.o2ao4.o2ao", "2.o3a4o3ao", "3.2o6a2o", "5.6o",
        };

        // A loop of cable tied with two straps.
        static readonly string[] CableCoil =
        {
            "", "",
            "5.6o", "3.2o2ac3a2o", "2.oac6ocao", ".oaco6.ocao", ".oao8.oao", ".odo8.odo", ".oao8.oao",
            ".obao6.oabo", "2.obb6obbo", "3.2o6b2o", "5.6o",
        };

        static readonly string[] Book =
        {
            "",
            "2.13o", "2.ob8aoeo", "2.ob8aoeo", "2.ob3a2d3aoeo", "2.ob2ad2ad2aoeo", "2.obad4adaoeo",
            "2.obad4adaoeo", "2.ob2ad2ad2aoeo", "2.ob3a2d3aoeo", "2.ob8aoeo", "2.oba5c2aoeo",
            "2.ob8aoeo", "2.ob8aoeo", "2.13o",
        };

        static readonly string[] Fish =
        {
            "", "", "7.2o", "6.oao", "4.3oa4o3.2o",
            "3.o7ao2.oao", "2.o2aoc4a2o2ao", "1.o3ao3c6ao",
            "1.o3c5b2o2ao", "2.o7bo2.oao", "3.3o2b3o3.2o",
            "6.obo", "7.o", "", "", ""
        };

        static readonly string[] Meat =
        {
            "", "",
            "4.4o", "3.o2c2ao", "2.oc5ao", "2.oc6ao", "2.o8ao", "2.o8ao", "3.ob6ao", "4.o2b3ao",
            "5.3o2do", "8.o2do", "9.o2do", "9.o4do", "10.o3do", "11.4o",
        };

        static readonly string[] Burger =
        {
            "", "", "",
            "4.8o", "3.o2c6ao", "2.o2aw3aw3ao", "2.o10ao", "1.o12go", "1.o12yo", "1.o12po",
            "1.o12po", "2.o10ao", "2.o10bo", "3.10o",
        };

        static readonly string[] Loaf =
        {
            "", "", "", "",
            "4.8o", "2.2o3cac2ac2o", "1.o2cac2acac3ao", "1.oca2ba2ba2ba2bo", "1.o3aba2ba2b2abo", "1.o12bo", "2.o10bo", "3.10o",
        };

        static readonly string[] DoughBall =
        {
            "", "", "", "", "",
            "5.6o", "3.2o2c4a2o", "2.oc2w5a2ao", "2.oc7a2bo", "2.oc6a3bo", "2.o6a4bo", "3.2o6b2o", "5.6o",
        };

        // A clay bowl: a is what is in it, d and e the pieces on top.
        static readonly string[] Bowl =
        {
            "", "", "", "",
            "4.8o", "2.2oa2da2ea2o", "1.o2ae2a2d3adao", "1.oa2d3aea2deao", "1.2o3ae2ad2a2o", "1.op8opo", "2.o10po", "2.o10po", "3.o8po", "4.8o",
        };

        // Fish on a plate with greens beside it.
        static readonly string[] Plate =
        {
            "", "", "", "",
            "4.8o", "2.2o2w2g3w2o", "1.o2w3gw3awawo", "1.owgg2wa3c3awo", "1.ow2gwac4a2awo", "1.o3wg2a3bawawo", "2.o4w3a3wo", "3.2o6w2o", "5.6o",
        };

        static readonly string[] Sandwich =
        {
            "", "", "", "",
            "3.10o", "2.o3c7ao", "1.o3c9ao", "1.o12ao", "1.ogg2wgg2wgg2o", "1.o12do", "1.o12do", "1.o12ao", "2.o10bo", "3.10o",
        };

        static readonly string[] Tap =
        {
            "", "", "", "", "",
            "2.10o", "1.o10ao", "1.o10ao", "1.o8b2ao", "2.8o2ao", "9.o2ao", "9.4o", "10.odo",
            "10.odo", "11.o",
        };

        // A short framed glass pipe with something inside (item and fluid pipes).
        static readonly string[] PipeShape =
        {
            "", "", "", "",
            ".14o", ".o12ao", ".oa4da5dao", ".oa4da2d2edao", ".oa4da2d2edao", ".oa4da5dao", ".o12bo", ".14o",
        };

        // A tall framed glass tank, half full.
        static readonly string[] TankShape =
        {
            "",
            "3.10o", "3.o8ao", "3.oa6dao", "3.oa6dao", "3.oaw5dao", "3.oa6dao", "3.oa6eao",
            "3.oa6eao", "3.oa6eao", "3.oa6eao", "3.oa6eao", "3.oa6eao", "3.o8bo", "3.10o",
        };

        // ---- palettes ---------------------------------------------------------------------------

        static Color C(float r, float g, float b) => new Color(r, g, b, 1f);

        static readonly Color Wood = C(0.55f, 0.40f, 0.22f);
        static readonly Color Steel = C(0.66f, 0.67f, 0.70f);
        static readonly Color CopperC = C(0.85f, 0.48f, 0.25f);
        static readonly Color TinC = C(0.80f, 0.83f, 0.87f);

        struct Look
        {
            public string[] shape;     // null = drawn by code (see Draw)
            public Color main, accent, accent2;
            public Look(string[] s, Color m, Color a, Color b) { shape = s; main = m; accent = a; accent2 = b; }
        }

        static bool ItemLook(ushort id, out Look look)
        {
            switch (id)
            {
                case (ushort)ItemId.RecipeBook: look = new Look(Book, C(0.42f, 0.20f, 0.11f), C(0.80f, 0.62f, 0.25f), C(0.90f, 0.86f, 0.74f)); return true;
                case (ushort)ItemId.Flint:
                case (ushort)BlockType.FlintPebble: look = new Look(FlintShard, C(0.45f, 0.42f, 0.41f), C(0.88f, 0.86f, 0.80f), Color.white); return true;
                case (ushort)ItemId.IronPebble:
                case (ushort)BlockType.IronPebble: look = new Look(IronLump, C(0.45f, 0.29f, 0.22f), C(0.88f, 0.48f, 0.20f), Color.white); return true;
                case (ushort)ItemId.Chisel: look = new Look(ChiselShape, Wood, Steel, Color.white); return true;
                case (ushort)ItemId.Stick: look = new Look(Stick, Wood, Wood, Wood); return true;
                case (ushort)ItemId.FlintAxe: look = new Look(Axe, C(0.32f, 0.32f, 0.37f), Color.white, Wood); return true;
                case (ushort)ItemId.IronAxe: look = new Look(Axe, Steel, Color.white, Wood); return true;
                case (ushort)ItemId.IronPickaxe: look = new Look(Pickaxe, Steel, Color.white, Wood); return true;
                case (ushort)ItemId.IronSword: look = new Look(Sword, Steel, C(0.62f, 0.46f, 0.18f), Wood); return true;
                case (ushort)ItemId.TreeTap:
                case (ushort)BlockType.TreeTapBlock: look = new Look(Tap, C(0.74f, 0.30f, 0.18f), C(0.60f, 0.63f, 0.66f), Color.white); return true;
                case (ushort)BlockType.AutoTreeTap: look = new Look(Tap, C(0.36f, 0.42f, 0.46f), C(0.82f, 0.48f, 0.24f), Color.white); return true;
                case (ushort)ItemId.RawFish: look = new Look(Fish, C(.16f,.56f,.55f), C(.84f,.88f,.72f), C(1f,.62f,.22f)); return true;
                case (ushort)ItemId.CookedFish: look = new Look(Fish, C(.72f,.31f,.12f), C(1f,.79f,.42f), C(.97f,.56f,.18f)); return true;
                case (ushort)ItemId.RawChicken: look = new Look(Meat, C(0.92f, 0.62f, 0.58f), C(0.92f, 0.90f, 0.82f), Color.white); return true;
                case (ushort)ItemId.CookedChicken: look = new Look(Meat, C(0.68f, 0.38f, 0.16f), C(0.92f, 0.90f, 0.82f), Color.white); return true;
                case (ushort)ItemId.RawMeat: look = new Look(Meat, C(0.78f, 0.22f, 0.20f), C(0.95f, 0.88f, 0.80f), Color.white); return true;
                case (ushort)ItemId.CookedMeat: look = new Look(Meat, C(0.42f, 0.22f, 0.11f), C(0.92f, 0.88f, 0.78f), Color.white); return true;
                case (ushort)ItemId.Dough: look = new Look(DoughBall, C(0.92f, 0.84f, 0.67f), Color.white, Color.white); return true;
                case (ushort)ItemId.Bread: look = new Look(Loaf, C(0.80f, 0.53f, 0.24f), Color.white, Color.white); return true;
                case (ushort)ItemId.GardenSalad: look = new Look(Bowl, C(0.36f, 0.66f, 0.24f), C(0.74f, 0.18f, 0.36f), C(0.96f, 0.92f, 0.86f)); return true;
                case (ushort)ItemId.ChickenSoup: look = new Look(Bowl, C(0.94f, 0.76f, 0.32f), C(0.98f, 0.92f, 0.80f), C(0.86f, 0.36f, 0.20f)); return true;
                case (ushort)ItemId.HeartyStew: look = new Look(Bowl, C(0.52f, 0.25f, 0.11f), C(0.76f, 0.44f, 0.22f), C(0.42f, 0.62f, 0.24f)); return true;
                case (ushort)ItemId.FishAndGreens: look = new Look(Plate, C(0.94f, 0.58f, 0.28f), Color.white, Color.white); return true;
                case (ushort)ItemId.HunterSandwich: look = new Look(Sandwich, C(0.82f, 0.58f, 0.30f), C(0.44f, 0.22f, 0.11f), Color.white); return true;
                case (ushort)ItemId.Cheeseburger: look = new Look(Burger, C(0.82f, 0.55f, 0.24f), Color.white, Color.white); return true;
                case (ushort)ItemId.QuantumDrill: look = new Look(Drill, C(0.50f, 0.25f, 0.75f), Steel, C(0.30f, 0.95f, 0.95f)); return true;
                case (ushort)BlockType.CopperWire: look = new Look(CableCoil, CopperC, Steel, Color.white); return true;
                case (ushort)BlockType.InsulatedCopperWire: look = new Look(CableCoil, C(0.13f, 0.13f, 0.14f), C(0.86f, 0.50f, 0.18f), Color.white); return true;
                case (ushort)BlockType.TitaniumCable: look = new Look(CableCoil, C(0.37f, 0.32f, 0.69f), C(0.76f, 0.81f, 0.92f), Color.white); return true;
                case (ushort)BlockType.GoldCable: look = new Look(CableCoil, C(0.70f, 0.48f, 0.08f), C(0.98f, 0.76f, 0.24f), Color.white); return true;
                case (ushort)BlockType.TransportPipe: look = new Look(PipeShape, C(0.36f, 0.40f, 0.44f), C(0.66f, 0.80f, 0.84f), CopperC); return true;
                case (ushort)BlockType.ValvePipe: look = new Look(PipeShape, C(0.22f, 0.36f, 0.58f), C(0.66f, 0.80f, 0.92f), C(0.96f, 0.58f, 0.18f)); return true;
                case (ushort)BlockType.SortingPipe: look = new Look(PipeShape, C(0.14f, 0.52f, 0.58f), C(0.70f, 0.95f, 0.96f), C(0.96f, 0.96f, 1f)); return true;
                case (ushort)BlockType.GoldPipe: look = new Look(PipeShape, C(0.72f, 0.50f, 0.10f), C(0.98f, 0.82f, 0.36f), C(1f, 0.93f, 0.60f)); return true;
                case (ushort)BlockType.TeleportPipe: look = new Look(PipeShape, C(0.34f, 0.18f, 0.60f), C(0.80f, 0.62f, 0.98f), C(0.40f, 0.95f, 0.95f)); return true;
                case (ushort)BlockType.TeleportCable: look = new Look(PipeShape, C(0.34f, 0.18f, 0.60f), C(0.98f, 0.76f, 0.24f), C(0.40f, 0.95f, 0.95f)); return true;
                case (ushort)BlockType.FluidPipe: look = new Look(PipeShape, C(0.62f, 0.40f, 0.20f), C(0.80f, 0.76f, 0.62f), C(0.25f, 0.52f, 0.78f)); return true;
                case (ushort)BlockType.FluidTank: look = new Look(TankShape, C(0.24f, 0.26f, 0.29f), C(0.70f, 0.84f, 0.86f), C(0.10f, 0.09f, 0.12f)); return true;
                case (ushort)ItemId.TinWire: look = new Look(Wire, TinC, Color.white, Color.white); return true;
                case (ushort)ItemId.SiliconWafer: look = new Look(null, C(0.22f, 0.25f, 0.42f), C(0.55f, 0.62f, 0.85f), Color.white); return true;
            }
            look = default;
            return false;
        }

        static readonly string[] Torch =
        {
            "",
            "7.2o", "6.o2yo", "5.oy2dyo", "5.oy2dyo", "5.o4yo", "6.o2ko", "6.o2eo", "6.o2eo", "6.o2eo",
            "6.o2eo", "6.o2eo", "6.o2eo", "6.o2eo", "6.o2eo", "6.4o",
        };

        static readonly string[] Lantern =
        {
            "",
            "6.4o", "6.o2.o", "4.8o", "4.o6ao", "3.10o", "3.oa6dao", "3.oa6dao", "3.oa2d2w2dao",
            "3.oa2d2w2dao", "3.oa6dao", "3.oa6dao", "3.10o", "4.o6ao", "4.8o",
        };

        static readonly string[] Helmet =
        {
            "", "", "",
            "5.6o", "3.2o6c2o", "2.o3a4o3ao", "2.o3ao2do3ao", "2.o3ao2wo3ao", "1.o4a4o4ao", "o14bo", "16o",
        };

        static readonly string[] Spike =
        {
            ".14o", ".occaaaaaaabbbo", "..occaaaaaabbo", "..occaaaaabbbo", "...occaaaabbo", "...occaaaabbo", "....ocaaaabo", "....occaabbo",
            ".....ocaabo", ".....ocaabo", "......ocabo", "......ocao", "......ocbo", ".......obo", ".......obo", "........o",
        };

        /// <summary>
        /// Looks for blocks and items found by their enum name, so this file still compiles while another
        /// session's new ids are not committed yet.
        /// </summary>
        static bool NamedLook(ushort id, out Look look)
        {
            string name = ItemInfo.IsBlock(id) ? ((BlockType)id).ToString() : ((ItemId)id).ToString();
            switch (name)
            {
                case "Torch": look = new Look(Torch, Wood, C(1.00f, 0.55f, 0.12f), Wood); return true;
                case "Lantern": look = new Look(Lantern, C(0.30f, 0.30f, 0.32f), C(1.00f, 0.75f, 0.30f), Color.white); return true;
                case "LanternHelmet": look = new Look(Helmet, C(0.85f, 0.65f, 0.15f), C(1.00f, 0.85f, 0.40f), Color.white); return true;
                case "Anvil":
                    look = new Look(new[] {
                        "................","................","oooooooooooo....","occcccccccccoooo",
                        "oaaaaaaaaaaaaco.","oabbbbbbbbao....","..oaaaaaao......","....obao........",
                        "....oddo........","....obao........","...oaaaao.......","..occcccco......",
                        ".oaaaaaaaao.....",".obbbbbbbbo.....",".oooooooooo....."
                    }, C(.34f,.38f,.44f), C(.84f,.46f,.19f), Wood); return true;
                case "Hammer":
                    look = new Look(new[] {
                        "................",".......ooo......","......occoo.....",".....occaaoo....",
                        ".....oaaaaboo...","......oaabbbo...","......odoabbco..",".....oddfoocco..",
                        "....oddfo.ooo...","...oddfo........","..oddfo.........",".odffo..........",
                        ".offo...........","..oo............"
                    }, C(.48f,.52f,.57f), Wood, Wood); return true;
                case "RoofSpike": look = new Look(Spike, C(.47f, .48f, .51f), C(.47f, .48f, .51f), Color.white); return true;
                case "LooseStick": look = new Look(Stick, Wood, Wood, Wood); return true;
            }
            // Early-game tools, food and wooden building pieces: drawn by code (Icons/EarlyIcons.cs).
            if (EarlyLook(name, out look)) return true;
            look = default;
            return false;
        }

        static readonly Color Outline = C(0.06f, 0.06f, 0.07f);

        static Color Paint(char ch, Look l)
        {
            switch (ch)
            {
                case 'o': return Outline;
                case 'a': return l.main;
                case 'b': return l.main * 0.62f;
                case 'c': return Color.Lerp(l.main, Color.white, 0.35f);
                case 'd': return l.accent;
                case 'e': return l.accent2;
                case 'f': return l.accent * 0.6f;
                case 'w': return C(0.93f, 0.92f, 0.88f);
                case 'k': return C(0.03f, 0.03f, 0.03f);
                case 'g': return C(0.35f, 0.62f, 0.20f);
                case 'y': return C(0.95f, 0.78f, 0.20f);
                case 'p': return C(0.38f, 0.20f, 0.10f);
                case 'r': return C(0.80f, 0.15f, 0.10f);
                default: return Color.clear;
            }
        }

        /// <summary>Expands one run-length row ("3.o8co") to exactly 16 letters.</summary>
        static char[] Row(string rle)
        {
            var row = new char[16];
            for (int i = 0; i < 16; i++) row[i] = '.';
            int x = 0, n = 0;
            foreach (char ch in rle)
            {
                if (char.IsDigit(ch)) { n = n * 10 + (ch - '0'); continue; }
                int run = n == 0 ? 1 : n;
                for (int k = 0; k < run && x < 16; k++) row[x++] = ch;
                n = 0;
            }
            return row;
        }

        // ---- building ---------------------------------------------------------------------------

        static void Build()
        {
            var ids = new List<ushort>();
            foreach (BlockType b in Enum.GetValues(typeof(BlockType)))
                if (b != BlockType.Air) ids.Add((ushort)b);
            foreach (ItemId i in Enum.GetValues(typeof(ItemId)))
                if (i != ItemId.None) ids.Add((ushort)i);
            foreach (var piece in HomeBlocks.All) ids.Add(piece.Item);

            int rows = (ids.Count + Cols - 1) / Cols;
            int w = Cols * Cell, h = rows * Cell;
            var px = new Color32[w * h]; // all clear

            var blockTex = BlockAtlas.Create();
            var blockPx = blockTex.GetPixels32();
            int blockW = blockTex.width;
            if (Application.isPlaying) UnityEngine.Object.Destroy(blockTex); else UnityEngine.Object.DestroyImmediate(blockTex);

            var parts = new Parts();
            coords.Clear();
            for (int n = 0; n < ids.Count; n++)
            {
                ushort id = ids[n];
                int ox = (n % Cols) * Cell, oy = (n / Cols) * Cell;
                coords[id] = new Rect(ox / (float)w, oy / (float)h, Cell / (float)w, Cell / (float)h);
                if (HomeBlocks.OfItem(id) != null) { HomeArt.DrawIcon(id, px, w, ox, oy, Cell, Outline); continue; }
                if (parts.Draw(id, px, w, ox, oy)) continue;
                if (ItemLook(id, out var look) || NamedLook(id, out look)) DrawItem(px, w, ox, oy, id, look);
                else if (ItemInfo.IsBlock(id)) DrawCube(px, w, ox, oy, (BlockType)id, blockPx, blockW);
                else DrawPlain(px, w, ox, oy, ItemInfo.Colour(id));
            }

            atlas = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "ItemIcons",
                hideFlags = HideFlags.DontSave,
            };
            atlas.SetPixels32(px);
            atlas.Apply(false, false);
        }

        static void Put(Color32[] px, int w, int x, int y, Color c) => px[y * w + x] = c;

        /// <summary>A 16 x 16 sprite (from a shape, or drawn by code) scaled 2x into the 32 x 32 cell.</summary>
        static void DrawItem(Color32[] px, int w, int ox, int oy, ushort id, Look look)
        {
            var g = new Color[16, 16]; // [x, y], y = 0 is the top row
            if (look.shape != null)
            {
                for (int r = 0; r < look.shape.Length && r < 16; r++)
                {
                    var row = Row(look.shape[r]);
                    for (int x = 0; x < 16; x++) g[x, r] = Paint(row[x], look);
                }
            }
            else if (!DrawEarly(id, g, look)) Wafer(g, look);

            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    if (g[x, y].a <= 0f) continue;
                    int py = (15 - y) * 2;
                    for (int k = 0; k < 4; k++) Put(px, w, ox + x * 2 + (k & 1), oy + py + (k >> 1), g[x, y]);
                }
        }

        /// <summary>Silicon wafer: a round dark-blue disc with a faint grid and a shine.</summary>
        static void Wafer(Color[,] g, Look l)
        {
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    float d = Mathf.Sqrt((x - 7.5f) * (x - 7.5f) + (y - 7.5f) * (y - 7.5f));
                    if (d > 7.2f) continue;
                    if (d > 6.2f) { g[x, y] = Outline; continue; }
                    Color c = (x % 3 == 0 || y % 3 == 0) ? Color.Lerp(l.main, l.accent, 0.25f) : l.main;
                    if (x + y >= 9 && x + y <= 10) c = l.accent; // shine
                    g[x, y] = c;
                }
        }

        /// <summary>A plain rounded square in the item's colour, for items that have no drawing yet.</summary>
        static void DrawPlain(Color32[] px, int w, int ox, int oy, Color c)
        {
            for (int y = 4; y < 28; y++)
                for (int x = 4; x < 28; x++)
                {
                    bool corner = (x == 4 || x == 27) && (y == 4 || y == 27);
                    if (corner) continue;
                    bool edge = x == 4 || x == 27 || y == 4 || y == 27;
                    Put(px, w, ox + x, oy + y, edge ? Outline : (y > 22 ? Color.Lerp(c, Color.white, 0.3f) : c));
                }
        }

        // ---- block cubes ------------------------------------------------------------------------

        // The cube in the 32 x 32 cell (y up): top face is a 2:1 diamond, the sides hang below it.
        static readonly Vector2 TopO = new Vector2(1f, 23f), TopA = new Vector2(15f, 7.5f), TopB = new Vector2(15f, -7.5f);
        static readonly Vector2 LeftO = new Vector2(1f, 8f), LeftA = new Vector2(15f, -7.5f), SideB = new Vector2(0f, 15f);
        static readonly Vector2 RightO = new Vector2(16f, 0.5f), RightA = new Vector2(15f, 7.5f);

        /// <summary>Solves p = o + u*a + v*b; true when (u, v) is inside the face.</summary>
        static bool Face(Vector2 p, Vector2 o, Vector2 a, Vector2 b, out float u, out float v)
        {
            Vector2 q = p - o;
            float det = a.x * b.y - a.y * b.x;
            u = (q.x * b.y - q.y * b.x) / det;
            v = (a.x * q.y - a.y * q.x) / det;
            return u >= 0f && u < 1f && v >= 0f && v < 1f;
        }

        static Color Texel(Color32[] blockPx, int blockW, int tile, float u, float v, float shade)
        {
            int tx = Mathf.Clamp((int)(u * 16f), 0, 15), ty = Mathf.Clamp((int)(v * 16f), 0, 15);
            BlockAtlas.Spot(tile, BlockAtlas.PlainRows, out int column, out int row);
            Color c = blockPx[(row * 16 + ty) * blockW + column * 16 + tx];
            return new Color(c.r * shade, c.g * shade, c.b * shade, 1f);
        }

        static void DrawCube(Color32[] px, int w, int ox, int oy, BlockType type, Color32[] blockPx, int blockW)
        {
            int top = BlockInfo.Tile(type, 0), side = BlockInfo.Tile(type, 2);
            // A half block: the same cube with the upper half of its sides cut away.
            bool half = HalfBlocks.IsHalf(type);
            Vector2 drop = half ? SideB * HalfBlocks.Height : Vector2.zero, tall = SideB - drop;
            float low = half ? HalfBlocks.Height : 0f, part = 1f - low;
            var filled = new bool[Cell, Cell];
            for (int y = 0; y < Cell; y++)
                for (int x = 0; x < Cell; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    Color c;
                    if (Face(p, TopO - drop, TopA, TopB, out float u, out float v)) c = Texel(blockPx, blockW, top, u, v, 1f);
                    else if (Face(p, LeftO, LeftA, tall, out u, out v)) c = Texel(blockPx, blockW, side, u, low + v * part, 0.78f);
                    else if (Face(p, RightO, RightA, tall, out u, out v)) c = Texel(blockPx, blockW, side, u, low + v * part, 0.58f);
                    else continue;
                    Put(px, w, ox + x, oy + y, c);
                    filled[x, y] = true;
                }
            // Tier 3 machines wear a violet rim, as their bodies in the world do: at this size the panels alone look like any other machine.
            if (Titanium.IsMade(type) || DeepItems.IsMachine(type) && type != BlockType.AutoCraftingTable4)
                for (int y = 0; y < Cell; y++)
                    for (int x = 0; x < Cell; x++)
                    {
                        if (!filled[x, y]) continue;
                        bool rim = false;
                        for (int k = 1; k <= 2 && !rim; k++) rim = x < k || x >= Cell - k || y < k || y >= Cell - k || !filled[x - k, y] || !filled[x + k, y] || !filled[x, y - k] || !filled[x, y + k];
                        Color was = px[(oy + y) * w + ox + x];
                        float grey = was.r * .3f + was.g * .5f + was.b * .2f;
                        var c = rim ? new Color(.46f, .40f, .86f) * (.55f + grey * .9f) : Color.Lerp(was, new Color(grey * .98f, grey * 1.02f, grey * 1.3f), .45f);
                        c.a = 1f; Put(px, w, ox + x, oy + y, c);
                    }
            // A dark outline round the cube so it reads on any slot background.
            for (int y = 0; y < Cell; y++)
                for (int x = 0; x < Cell; x++)
                {
                    if (filled[x, y]) continue;
                    bool next = (x > 0 && filled[x - 1, y]) || (x < Cell - 1 && filled[x + 1, y]) || (y > 0 && filled[x, y - 1]) || (y < Cell - 1 && filled[x, y + 1]);
                    if (next) Put(px, w, ox + x, oy + y, Outline);
                }
        }
    }
}
