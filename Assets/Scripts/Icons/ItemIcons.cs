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
    /// sides shaded), so a new block gets an icon by itself. Items are hand-drawn 16 x 16 sprites
    /// drawn at 2x: a few shared shapes (ingot, ore chunk, coil, axe...) each coloured per item.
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

        static readonly string[] Ingot =
        {
            "", "", "", "", "",
            "4.9o", "3.o9co", "2.o2c8abo", ".o2c9a2bo", ".o11a2bo", ".o13bo", ".15o",
        };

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

        static readonly string[] Chunk =
        {
            "", "",
            "7.4o", "5.2oa2cao", "4.o3a3cao", "3.oa2d4acao", "2.oa2d8ao", "2.o7a2d2ao", ".o9a2d2ao",
            ".o2ad9abo", ".oa2d5ad3abo", ".o8a2da2bo", "2.ob9a2bo", "2.o3b4a5bo", "3.2o7b2o", "5.7o",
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

        static readonly string[] Coil =
        {
            "", "", "", "",
            ".14o", "o2d10c2do", "o2dababababab2do", "o2dababababab2do", "o2dababababab2do",
            "o2dababababab2do", "o2d10b2do", ".14o",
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

        static readonly string[] Battery =
        {
            "",
            "7.2o", "6.o2eo", "4.8o", "4.o6do", "4.oc5ao", "4.oc4abo", "4.oc4abo", "4.oc4abo",
            "4.oc4wbo", "4.oc4abo", "4.oc4abo", "4.o6do", "4.8o",
        };

        static readonly string[] Slab =
        {
            "", "", "", "", "", "",
            "3.10o", "2.o10co", "2.o10ao", "2.o10ao", "2.o10bo", "3.10o",
        };

        static readonly string[] Sap =
        {
            "", "",
            "7.2o", "6.o2ao", "5.o4ao", "4.oc5ao", "3.oc7ao", "3.oc7ao", "3.o8ao", "3.o7abo",
            "4.o6bo", "5.6o",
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
        static readonly Color Rock = C(0.40f, 0.39f, 0.38f);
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
                case (ushort)ItemId.Rubber: look = new Look(Slab, C(0.15f, 0.15f, 0.16f), Color.white, Color.white); return true;
                case (ushort)ItemId.Charcoal: look = new Look(Chunk, C(0.17f, 0.14f, 0.12f), C(0.32f, 0.27f, 0.22f), Color.white); return true;
                case (ushort)ItemId.Coal: look = new Look(Chunk, C(0.11f, 0.11f, 0.12f), C(0.38f, 0.38f, 0.44f), Color.white); return true;
                case (ushort)ItemId.IronOreChunk: look = new Look(Chunk, Rock, C(0.82f, 0.60f, 0.48f), Color.white); return true;
                case (ushort)ItemId.CopperOreChunk: look = new Look(Chunk, Rock, CopperC, Color.white); return true;
                case (ushort)ItemId.TinOreChunk: look = new Look(Chunk, Rock, C(0.90f, 0.92f, 0.95f), Color.white); return true;
                case (ushort)ItemId.Cobaltine: look = new Look(Chunk, C(0.30f, 0.30f, 0.34f), C(0.20f, 0.40f, 0.95f), Color.white); return true;
                case (ushort)ItemId.IronIngot: look = new Look(Ingot, C(0.58f, 0.59f, 0.62f), Color.white, Color.white); return true;
                case (ushort)ItemId.CopperIngot: look = new Look(Ingot, CopperC, Color.white, Color.white); return true;
                case (ushort)ItemId.TinIngot: look = new Look(Ingot, TinC, Color.white, Color.white); return true;
                case (ushort)ItemId.BatteryCell: look = new Look(Battery, C(0.20f, 0.55f, 0.26f), Steel, CopperC); return true;
                case (ushort)ItemId.RawChicken: look = new Look(Meat, C(0.92f, 0.62f, 0.58f), C(0.92f, 0.90f, 0.82f), Color.white); return true;
                case (ushort)ItemId.CookedChicken: look = new Look(Meat, C(0.68f, 0.38f, 0.16f), C(0.92f, 0.90f, 0.82f), Color.white); return true;
                case (ushort)ItemId.Cheeseburger: look = new Look(Burger, C(0.82f, 0.55f, 0.24f), Color.white, Color.white); return true;
                case (ushort)ItemId.QuantumDrill: look = new Look(Drill, C(0.50f, 0.25f, 0.75f), Steel, C(0.30f, 0.95f, 0.95f)); return true;
                case (ushort)BlockType.CopperWire: look = new Look(CableCoil, CopperC, Steel, Color.white); return true;
                case (ushort)BlockType.InsulatedCopperWire: look = new Look(CableCoil, C(0.13f, 0.13f, 0.14f), C(0.86f, 0.50f, 0.18f), Color.white); return true;
                case (ushort)BlockType.TransportPipe: look = new Look(PipeShape, C(0.36f, 0.40f, 0.44f), C(0.66f, 0.80f, 0.84f), CopperC); return true;
                case (ushort)BlockType.FluidPipe: look = new Look(PipeShape, C(0.62f, 0.40f, 0.20f), C(0.80f, 0.76f, 0.62f), C(0.25f, 0.52f, 0.78f)); return true;
                case (ushort)BlockType.FluidTank: look = new Look(TankShape, C(0.24f, 0.26f, 0.29f), C(0.70f, 0.84f, 0.86f), C(0.10f, 0.09f, 0.12f)); return true;
                case (ushort)ItemId.TinWire: look = new Look(Wire, TinC, Color.white, Color.white); return true;
                case (ushort)ItemId.TinWireCoil: look = new Look(Coil, TinC, CopperC, Color.white); return true;
                case (ushort)ItemId.CopperCoil: look = new Look(Coil, CopperC, C(0.55f, 0.56f, 0.60f), Color.white); return true;
                case (ushort)ItemId.DenseCopperCoil: look = new Look(Coil, C(0.62f, 0.30f, 0.13f), CopperC, Color.white); return true;
                case (ushort)ItemId.ElectronicCircuit: look = new Look(null, C(0.12f, 0.40f, 0.18f), C(0.85f, 0.70f, 0.25f), C(0.08f, 0.08f, 0.09f)); return true;
                case (ushort)ItemId.SiliconWafer: look = new Look(null, C(0.22f, 0.25f, 0.42f), C(0.55f, 0.62f, 0.85f), Color.white); return true;
                case (ushort)ItemId.RawRubber: look = new Look(Sap, C(0.86f, 0.78f, 0.40f), Color.white, Color.white); return true;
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

            int rows = (ids.Count + Cols - 1) / Cols;
            int w = Cols * Cell, h = rows * Cell;
            var px = new Color32[w * h]; // all clear

            var blockTex = BlockAtlas.Create();
            var blockPx = blockTex.GetPixels32();
            int blockW = blockTex.width;
            if (Application.isPlaying) UnityEngine.Object.Destroy(blockTex); else UnityEngine.Object.DestroyImmediate(blockTex);

            coords.Clear();
            for (int n = 0; n < ids.Count; n++)
            {
                ushort id = ids[n];
                int ox = (n % Cols) * Cell, oy = (n / Cols) * Cell;
                if (ItemLook(id, out var look) || NamedLook(id, out look)) DrawItem(px, w, ox, oy, id, look);
                else if (ItemInfo.IsBlock(id)) DrawCube(px, w, ox, oy, (BlockType)id, blockPx, blockW);
                else DrawPlain(px, w, ox, oy, ItemInfo.Colour(id));
                coords[id] = new Rect(ox / (float)w, oy / (float)h, Cell / (float)w, Cell / (float)h);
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
            else if (id == (ushort)ItemId.ElectronicCircuit) Circuit(g, look);
            else if (!DrawEarly(id, g, look)) Wafer(g, look);

            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    if (g[x, y].a <= 0f) continue;
                    int py = (15 - y) * 2;
                    for (int k = 0; k < 4; k++) Put(px, w, ox + x * 2 + (k & 1), oy + py + (k >> 1), g[x, y]);
                }
        }

        /// <summary>Electronic circuit: green board, black chip with silver pins, gold traces.</summary>
        static void Circuit(Color[,] g, Look l)
        {
            for (int y = 2; y <= 13; y++)
                for (int x = 1; x <= 14; x++)
                {
                    bool edge = x == 1 || x == 14 || y == 2 || y == 13;
                    Color c = edge ? Outline : l.main;
                    if (!edge && (y == 4 || y == 11) && (x <= 4 || x >= 11)) c = l.accent;   // traces
                    if (!edge && (x == 3 || x == 12) && y >= 4 && y <= 11) c = l.accent;
                    if (x >= 6 && x <= 9 && y >= 5 && y <= 10) c = l.accent2;                  // chip
                    if ((x == 5 || x == 10) && y >= 6 && y <= 9 && y % 2 == 0) c = C(0.80f, 0.80f, 0.82f); // pins
                    if (!edge && y == 3 && x >= 2 && x <= 13) c = Color.Lerp(l.main, Color.white, 0.2f);
                    g[x, y] = c;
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
            Color c = blockPx[ty * blockW + tile * 16 + tx];
            return new Color(c.r * shade, c.g * shade, c.b * shade, 1f);
        }

        static void DrawCube(Color32[] px, int w, int ox, int oy, BlockType type, Color32[] blockPx, int blockW)
        {
            int top = BlockInfo.Tile(type, 0), side = BlockInfo.Tile(type, 2);
            var filled = new bool[Cell, Cell];
            for (int y = 0; y < Cell; y++)
                for (int x = 0; x < Cell; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    Color c;
                    if (Face(p, TopO, TopA, TopB, out float u, out float v)) c = Texel(blockPx, blockW, top, u, v, 1f);
                    else if (Face(p, LeftO, LeftA, SideB, out u, out v)) c = Texel(blockPx, blockW, side, u, v, 0.78f);
                    else if (Face(p, RightO, RightA, SideB, out u, out v)) c = Texel(blockPx, blockW, side, u, v, 0.58f);
                    else continue;
                    Put(px, w, ox + x, oy + y, c);
                    filled[x, y] = true;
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
