using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>What a building piece or piece of furniture looks like (Home/HomeShapes.cs draws each of these).</summary>
    public enum HomeShape
    {
        None, Item, Cube, Beam, Timber, Post, Stairs, Slab, Brace, Door, Fence, Gate, Window, Shutter, Ladder, Table, Chair, Shelf, Cabinet, Bookshelf, Screen,
        Wall, Arch, Pillar, Roof, Ridge, Bed, Armchair, Curtain, Rug, BearRug, Mat, Painting, Chandelier, Candles, WallLantern, Pot, Planter, Barrel, Hearth, Chimney,
        Ivy, Skep, Weathervane, Fish, GoblinHead, GoblinStatue, Duck, Dartboard, Clock, ZipAnchor, GlassTank, Rough, Tuft, CrookedPost, Bones, Junk, SkullPole,
    }

    /// <summary>What it is made of: how long it takes to break, which tool, and how it sounds.</summary>
    public enum HomeStuff { Wood, Stone, Plaster, Glass, Cloth, Plant, Metal }

    /// <summary>How it may be placed: anywhere, standing on something, hanging on a wall, or hanging from a ceiling.</summary>
    public enum HomePlace { Any, Floor, Wall, Ceiling }

    /// <summary>One building piece or piece of furniture.</summary>
    public sealed class HomeDef
    {
        public int Id;
        public string Name, Tip;
        public HomeShape Shape;
        public HomeStuff Stuff;
        public HomePlace Place;
        /// <summary>Pictures (HomeArt.Cell explains the numbers): the main one and up to two more.</summary>
        public int Tile, Tile2, Tile3;
        /// <summary>A number the shape uses to tell its own variants apart (window kind, colour).</summary>
        public int Kind;
        public ushort Item => (ushort)(HomeBlocks.FirstItem + Id);
    }

    /// <summary>
    /// The Hearth and Home update (Oliver, 22 Dec 2026): the list of every building piece and piece of furniture, and their
    /// recipes. There are far more of them than there are free block numbers, so they share three blocks (BlockType.HomeCube,
    /// HomeShape, HomeDecor), and a small number per position, the "state", says which piece stands there:
    /// the piece (10 bits), the way it faces (2 bits) and its own setting (4 bits: open, lit, which picture...). See Home.cs.
    ///
    /// Piece numbers are saved in worlds and in inventories: never change one, only add new ones.
    /// </summary>
    public static class HomeBlocks
    {
        public const int FirstItem = 500, Max = 1024;
        static readonly HomeDef[] defs = new HomeDef[Max];
        public static readonly List<HomeDef> All = new List<HomeDef>();

        // ---- state ----
        public static ushort State(int id, int rot = 0, int flag = 0) => (ushort)(id | (rot & 3) << 10 | (flag & 15) << 12);
        public static int IdOf(ushort s) => s & 1023;
        public static int RotOf(ushort s) => (s >> 10) & 3;
        public static int FlagOf(ushort s) => s >> 12;
        public static ushort WithFlag(ushort s, int flag) => (ushort)((s & 0xFFF) | (flag & 15) << 12);
        public static HomeDef Def(ushort state) => defs[state & 1023];
        public static HomeDef ById(int id) => id > 0 && id < Max ? defs[id] : null;
        public static HomeDef OfItem(ushort item) => item >= FirstItem && item < FirstItem + Max ? defs[item - FirstItem] : null;
        public static bool IsHome(BlockType t) => t == BlockType.HomeCube || t == BlockType.HomeShape || t == BlockType.HomeDecor;

        /// <summary>The block that stands in the world for this state: a whole opaque cube, a solid part of one, or something you walk through.</summary>
        public static BlockType TypeOf(ushort state)
        {
            var d = Def(state);
            if (d == null) return BlockType.Air;
            int flag = FlagOf(state);
            switch (d.Shape)
            {
                case HomeShape.Cube: case HomeShape.Beam: case HomeShape.Timber: case HomeShape.Bookshelf: case HomeShape.Rough: return BlockType.HomeCube;
                case HomeShape.Slab: return flag == 2 ? BlockType.HomeCube : BlockType.HomeShape;
                case HomeShape.Door: return (flag & 2) != 0 ? BlockType.HomeDecor : BlockType.HomeShape;
                case HomeShape.Gate: return (flag & 1) != 0 ? BlockType.HomeDecor : BlockType.HomeShape;
                case HomeShape.Shutter: case HomeShape.Ladder: case HomeShape.Shelf: case HomeShape.Curtain: case HomeShape.Rug: case HomeShape.BearRug:
                case HomeShape.Mat: case HomeShape.Painting: case HomeShape.Chandelier: case HomeShape.Candles: case HomeShape.WallLantern: case HomeShape.Pot:
                case HomeShape.Ivy: case HomeShape.Weathervane: case HomeShape.Fish: case HomeShape.GoblinHead: case HomeShape.Duck: case HomeShape.Dartboard:
                case HomeShape.Clock: case HomeShape.Brace: case HomeShape.ZipAnchor: case HomeShape.Bones: case HomeShape.Junk: case HomeShape.SkullPole: return BlockType.HomeDecor;
                default: return BlockType.HomeShape;
            }
        }

        /// <summary>An ordinary block that breaks and sounds like this piece.</summary>
        public static BlockType Like(HomeDef d)
        {
            if (d == null) return BlockType.Torch;
            switch (d.Stuff)
            {
                case HomeStuff.Wood: return d.Place == HomePlace.Wall ? BlockType.WoodGate : BlockType.Planks;
                case HomeStuff.Stone: return BlockType.SoftStone;
                case HomeStuff.Plaster: return BlockType.ClayKiln;
                case HomeStuff.Glass: return BlockType.Glass;
                case HomeStuff.Plant: case HomeStuff.Cloth: return BlockType.Leaves;
                default: return BlockType.Lantern;
            }
        }

        // ---- the list ---------------------------------------------------------------------------------------------------

        public const int Woods = 4, WoodStep = 32;
        public static readonly string[] WoodNames = { "Oak", "Pine", "Rubberwood", "Dark" };
        // places inside one wood's 32 numbers
        public const int Planks = 0, Panel = 1, Floor = 2, Beam = 3, Post = 4, Stairs = 5, Slab = 6, Brace = 7, Door = 8, Fence = 9, Gate = 10, Lattice = 11, Panes = 12,
            Shutter = 13, Ladder = 14, Table = 15, Chair = 16, Shelf = 17, Cabinet = 18, Bookshelf = 19, Screen = 20;
        public static int Wood(int wood, int part) => wood * WoodStep + part;
        public const int TimberStart = 128, PlasterStart = 136, StoneStart = 144, StoneStep = 8;
        public static readonly string[] StoneNames = { "Cobblestone", "Mossy cobblestone", "Stone brick", "Mossy stone brick", "Polished stone", "Dark brick", "Dark cobblestone",
            "Polished dark stone", "Red brick", "Limewashed brick", "Marble brick", "Sandstone brick", "Basalt brick" };
        // places inside one stone's 8 numbers: cube, stairs, slab, wall, arch, pillar
        public static int StoneOf(int stone, int part) => StoneStart + stone * StoneStep + part;
        public const int Paving = 256, Checker = 257, Carved = 258, Terracotta = 259, Hay = 260;
        public const int RoofStart = 264;
        public static readonly string[] RoofNames = { "Wood shingle", "Dark shingle", "Mossy shingle", "Thatch", "Clay tile", "Slate" };
        public static int RoofOf(int roof, int part) => RoofStart + roof * 4 + part;   // slope, ridge, flat
        public const int BedStart = 300, ArmchairStart = 304, CurtainStart = 308, RugStart = 312, BearRug = 315, Mat = 316, Painting = 317, Chandelier = 318, Candles = 319,
            WallLantern = 320, Pot = 321, Planter = 322, Barrel = 323, Hearth = 324, StoneHearth = 325, Chimney = 326, StoneChimney = 327, Ivy = 328, Skep = 329,
            Weathervane = 330, Fish = 331, GoblinHead = 332, GoblinStatue = 333, Duck = 334, Dartboard = 335, Clock = 336, Cloth = 344;
        // Zip lines and the factory and laboratory pieces (25 Dec 2026), made from tier 2 metals
        public const int ZipAnchor = 350, Concrete = 351, HazardFloor = 352, LabTile = 353, SteelPlating = 354, Catwalk = 355, SteelStairs = 356,
            SteelRailing = 357, SteelGirder = 358, SteelColumn = 359, FactoryWindow = 360, SteelDoor = 361, SteelLadder = 362, FactoryLamp = 363,
            FactoryChimney = 364, GlassTank = 365, LabBench = 366;
        // What goblins build with (25 Dec 2026): GoblinShapes.cs draws them, the huts are made of them (Structures/GoblinHuts.cs)
        public const int MudWall = 370, CrookedBoards = 371, ShaggyRoof = 372, ShaggyRidge = 373, StrawTop = 374, HideRoof = 375, TentPoles = 376, CrookedPost = 377,
            HideFlap = 378, FirePit = 379, Bones = 380, HangingJunk = 381, SkullPole = 382, ShaggyStraw = 383;
        public static readonly string[] Colours = { "Red", "Blue", "Green", "Cream" };

        /// <summary>The planks item of each wood (oak planks are the ordinary planks block).</summary>
        public static ushort PlanksOf(int wood) => wood == 0 ? (ushort)BlockType.Planks : ItemOf(Wood(wood, Planks));
        public static ushort ItemOf(int id) => (ushort)(FirstItem + id);

        /// <summary>Planks of any wood: they stand in for each other wherever a recipe does not care which.</summary>
        public static bool IsPlanks(ushort item) => item == (ushort)BlockType.Planks || item == PlanksOf(1) || item == PlanksOf(2) || item == PlanksOf(3);
        public static bool IsSaw(ushort item) => item == (ushort)ItemId.FlintSaw || item >= (ushort)ItemId.IronSaw && item <= (ushort)ItemId.RubySaw;

        /// <summary>Planks from one log: a better saw wastes less wood.</summary>
        public static int PlanksPerLog(ushort saw) => saw == (ushort)ItemId.SapphireSaw ? 8 : saw == (ushort)ItemId.RubySaw ? 6 : saw == (ushort)ItemId.IronSaw ? 5 : 4;

        static int T(HomeTile t) => HomeArt.Sheet(t);
        const int OakPlanksTile = 33;   // the ordinary planks of the block atlas
        static int PlankTile(int wood) => wood == 0 ? OakPlanksTile : T(HomeTile.PinePlanks) + wood - 1;
        static int BeamTile(int wood) => T(HomeTile.OakBeam) + wood;

        static HomeDef Add(int id, string name, HomeShape shape, HomeStuff stuff, int tile, int tile2 = 0, HomePlace place = HomePlace.Any, string tip = null, int kind = 0, int tile3 = 0)
        {
            var d = new HomeDef { Id = id, Name = name, Shape = shape, Stuff = stuff, Tile = tile, Tile2 = tile2, Tile3 = tile3, Place = place, Tip = tip, Kind = kind };
            defs[id] = d;
            All.Add(d);
            return d;
        }

        static HomeBlocks()
        {
            const HomeStuff wood = HomeStuff.Wood, stone = HomeStuff.Stone;
            const string turn = "Right click to open and close it";
            for (int w = 0; w < Woods; w++)
            {
                string n = WoodNames[w];
                int p = PlankTile(w), b = BeamTile(w), end = HomeArt.Quarter(HomeTile.BeamEnds, w);
                if (w > 0) Add(Wood(w, Planks), n + " planks", HomeShape.Cube, wood, p);
                Add(Wood(w, Panel), n + " panelling", HomeShape.Cube, wood, T(HomeTile.OakPanel) + w);
                Add(Wood(w, Floor), n + " parquet", HomeShape.Cube, wood, T(HomeTile.OakFloor) + w);
                Add(Wood(w, Beam), n + " beam", HomeShape.Beam, wood, b, end, tip: "Lies the way you place it");
                Add(Wood(w, Post), n + " post", HomeShape.Post, wood, b, end, tip: "Stands or lies the way you place it");
                Add(Wood(w, Stairs), n + " stairs", HomeShape.Stairs, wood, p);
                Add(Wood(w, Slab), n + " slab", HomeShape.Slab, wood, p);
                Add(Wood(w, Brace), n + " brace", HomeShape.Brace, wood, b, end, tip: "A slanted support under a beam or roof");
                Add(Wood(w, Door), n + " door", HomeShape.Door, wood, p, b, HomePlace.Floor, turn);
                Add(Wood(w, Fence), n + " fence", HomeShape.Fence, wood, p, b);
                Add(Wood(w, Gate), n + " gate", HomeShape.Gate, wood, p, b, tip: turn);
                Add(Wood(w, Lattice), n + " lattice window", HomeShape.Window, HomeStuff.Glass, b, b, tip: "Windows next to each other join up", kind: 0);
                Add(Wood(w, Panes), n + " window", HomeShape.Window, HomeStuff.Glass, b, b, tip: "Windows next to each other join up", kind: 1);
                Add(Wood(w, Shutter), n + " shutters", HomeShape.Shutter, wood, p, b, HomePlace.Wall, turn);
                Add(Wood(w, Ladder), n + " ladder", HomeShape.Ladder, wood, b, p, HomePlace.Wall, "Walk into it to climb. Look down to climb down, crouch to hold on");
                Add(Wood(w, Table), n + " table", HomeShape.Table, wood, p, b, tip: "Tables next to each other join up");
                Add(Wood(w, Chair), n + " chair", HomeShape.Chair, wood, p, b, HomePlace.Floor, "Right click to sit down");
                Add(Wood(w, Shelf), n + " shelf", HomeShape.Shelf, wood, p, b, HomePlace.Wall, "Right click to change what stands on it");
                Add(Wood(w, Cabinet), n + " cabinet", HomeShape.Cabinet, wood, p, b, HomePlace.Floor);
                Add(Wood(w, Bookshelf), n + " bookshelf", HomeShape.Bookshelf, wood, p, b);
                Add(Wood(w, Screen), n + " carved screen", HomeShape.Screen, wood, b, p);
            }

            string[] plasters = { "White", "Ochre", "Rose" };
            for (int c = 0; c < 3; c++)
            {
                int tile = T(HomeTile.PlasterWhite) + c;
                Add(PlasterStart + c, plasters[c] + " plaster", HomeShape.Cube, HomeStuff.Plaster, tile);
                Add(TimberStart + c * 2, plasters[c] + " plaster in dark timber", HomeShape.Timber, HomeStuff.Plaster, tile, BeamTile(3), tip: "Frames a whole wall by itself\nRight click with a saw to change the pattern");
                Add(TimberStart + c * 2 + 1, plasters[c] + " plaster in oak timber", HomeShape.Timber, HomeStuff.Plaster, tile, BeamTile(0), tip: "Frames a whole wall by itself\nRight click with a saw to change the pattern");
            }

            int[] stones = { T(HomeTile.Cobble), T(HomeTile.MossyCobble), T(HomeTile.StoneBricks), T(HomeTile.MossyBricks), T(HomeTile.Polished), T(HomeTile.DarkBricks), T(HomeTile.DarkCobble),
                T(HomeTile.DarkPolished), T(HomeTile.RedBricks), T(HomeTile.WhiteBricks), BlockInfo.Tile(BlockType.MarbleBricks, 2), BlockInfo.Tile(BlockType.SandstoneBricks, 2), BlockInfo.Tile(BlockType.BasaltBricks, 2) };
            for (int s = 0; s < stones.Length; s++)
            {
                string n = StoneNames[s], many = n.EndsWith("brick") ? n + "s" : n;
                if (s < 10) Add(StoneOf(s, 0), many, HomeShape.Cube, stone, stones[s]);   // marble, sandstone and basalt bricks are blocks already
                Add(StoneOf(s, 1), n + " stairs", HomeShape.Stairs, stone, stones[s]);
                Add(StoneOf(s, 2), n + " slab", HomeShape.Slab, stone, stones[s]);
                Add(StoneOf(s, 3), n + " wall", HomeShape.Wall, stone, stones[s]);
                Add(StoneOf(s, 4), n + " arch", HomeShape.Arch, stone, stones[s], tip: "Leans on the wall beside it: two of them make a wide arch");
                Add(StoneOf(s, 5), n + " pillar", HomeShape.Pillar, stone, stones[s], tip: "Stack them: foot and top come by themselves");
            }
            Add(Paving, "Garden paving", HomeShape.Cube, stone, T(HomeTile.Paving));
            Add(Checker, "Chequered floor", HomeShape.Cube, stone, T(HomeTile.Checker));
            Add(Carved, "Carved stone", HomeShape.Cube, stone, T(HomeTile.Carved));
            Add(Terracotta, "Terracotta tiles", HomeShape.Cube, stone, T(HomeTile.Terracotta));
            Add(Hay, "Hay bale", HomeShape.Cube, HomeStuff.Plant, T(HomeTile.Hay), kind: 1);

            for (int r = 0; r < RoofNames.Length; r++)
            {
                int tile = T(HomeTile.Shingle) + r, under = r == 1 || r == 5 ? PlankTile(3) : r == 4 ? BeamTile(0) : PlankTile(0);
                var stuff = r >= 4 ? stone : r == 3 ? HomeStuff.Plant : wood;
                Add(RoofOf(r, 0), RoofNames[r] + " roof", HomeShape.Roof, stuff, tile, under, tip: "Rises the way you look. Corners come by themselves");
                Add(RoofOf(r, 1), RoofNames[r] + " roof ridge", HomeShape.Ridge, stuff, tile, under, tip: "The top of a roof where two slopes meet");
                Add(RoofOf(r, 2), RoofNames[r] + " block", HomeShape.Cube, stuff, tile);
            }

            for (int c = 0; c < 4; c++)
            {
                int cloth = T(HomeTile.ClothRed) + c;
                Add(BedStart + c, Colours[c] + " bed", HomeShape.Bed, wood, BeamTile(0), cloth, HomePlace.Floor, "Right click at night to sleep until morning\nYou wake up here if you die", c, HomeArt.Quarter(HomeTile.Quilt, c));
                Add(ArmchairStart + c, Colours[c] + " armchair", HomeShape.Armchair, HomeStuff.Cloth, cloth, BeamTile(3), HomePlace.Floor, "Right click to sit down. Two side by side make a sofa", c);
                Add(CurtainStart + c, Colours[c] + " curtain", HomeShape.Curtain, HomeStuff.Cloth, cloth, T(HomeTile.Brass), HomePlace.Wall, "Right click to draw it", c);
                if (c < 3) Add(RugStart + c, Colours[c] + " rug", HomeShape.Rug, HomeStuff.Cloth, HomeArt.Quarter(HomeTile.Rugs, c), cloth, HomePlace.Floor, null, c);
            }
            Add(BearRug, "Bear rug", HomeShape.BearRug, HomeStuff.Cloth, T(HomeTile.Fur), 0, HomePlace.Floor, "It may still have something to say");
            Add(Mat, "Door mat", HomeShape.Mat, HomeStuff.Cloth, HomeArt.Quarter(HomeTile.Mats, 0), 0, HomePlace.Floor, "Right click to change the words");
            Add(Painting, "Painting", HomeShape.Painting, wood, BeamTile(3), T(HomeTile.Brass), HomePlace.Wall, "Right click to change the picture");
            Add(Chandelier, "Small chandelier", HomeShape.Chandelier, HomeStuff.Metal, T(HomeTile.Iron), T(HomeTile.Brass), HomePlace.Ceiling, "Right click to light it or put it out");
            Add(Candles, "Candles", HomeShape.Candles, HomeStuff.Metal, HomeArt.Swatch(20), 0, HomePlace.Floor, "Right click to light them or put them out");
            Add(WallLantern, "Hanging lantern", HomeShape.WallLantern, HomeStuff.Metal, T(HomeTile.Iron), T(HomeTile.Brass), HomePlace.Any, "Hangs on a wall or from the ceiling");
            Add(Pot, "Flower pot", HomeShape.Pot, HomeStuff.Plaster, T(HomeTile.PotClay), 0, HomePlace.Floor, "Right click with a flower, tall grass, a sapling or a cactus to plant it");
            Add(Planter, "Flower box", HomeShape.Planter, wood, PlankTile(0), 0, HomePlace.Any, "Right click to change the flowers");
            Add(Barrel, "Barrel", HomeShape.Barrel, wood, PlankTile(0), T(HomeTile.Iron), HomePlace.Any);
            Add(Hearth, "Brick hearth", HomeShape.Hearth, stone, T(HomeTile.RedBricks), BeamTile(3), HomePlace.Any, "Right click to light it. You heal faster beside a lit hearth");
            Add(StoneHearth, "Stone hearth", HomeShape.Hearth, stone, T(HomeTile.Cobble), BeamTile(0), HomePlace.Any, "Right click to light it. You heal faster beside a lit hearth");
            Add(Chimney, "Brick chimney", HomeShape.Chimney, stone, T(HomeTile.RedBricks), T(HomeTile.PotClay), HomePlace.Any, "Smokes when there is a lit hearth below it");
            Add(StoneChimney, "Stone chimney", HomeShape.Chimney, stone, T(HomeTile.Cobble), T(HomeTile.Polished), HomePlace.Any, "Smokes when there is a lit hearth below it");
            Add(Ivy, "Ivy", HomeShape.Ivy, HomeStuff.Plant, T(HomeTile.Ivy), 0, HomePlace.Wall, "You can climb it");
            Add(Skep, "Bee skep", HomeShape.Skep, HomeStuff.Plant, T(HomeTile.Straw), PlankTile(0), HomePlace.Floor, "The bees are friendly");
            Add(Weathervane, "Weathervane", HomeShape.Weathervane, HomeStuff.Metal, T(HomeTile.Iron), T(HomeTile.Brass), HomePlace.Floor, "Turns with the wind");
            Add(Fish, "Singing fish", HomeShape.Fish, HomeStuff.Metal, BeamTile(3), 0, HomePlace.Wall, "Right click it. Go on");
            Add(GoblinHead, "Goblin trophy", HomeShape.GoblinHead, HomeStuff.Metal, BeamTile(3), 0, HomePlace.Wall, "Are you sure it is dead?");
            Add(GoblinStatue, "Garden goblin", HomeShape.GoblinStatue, stone, HomeArt.Swatch(12), 0, HomePlace.Floor, "Right click to give it something else to do");
            Add(Duck, "Rubber duck", HomeShape.Duck, HomeStuff.Metal, HomeArt.Swatch(12), 0, HomePlace.Floor, "Squeak");
            Add(Dartboard, "Dartboard", HomeShape.Dartboard, wood, HomeArt.Quarter(HomeTile.Dials, 1), 0, HomePlace.Wall, "Right click to throw a dart");
            Add(Clock, "Wall clock", HomeShape.Clock, wood, HomeArt.Quarter(HomeTile.Dials, 0), T(HomeTile.Brass), HomePlace.Wall, "Shows the right time. Right click to read it");
            Add(Cloth, "Cloth", HomeShape.Item, HomeStuff.Cloth, T(HomeTile.ClothCream), tip: "Woven from tall grass: for beds, curtains, rugs and chairs");

            // zip lines, the factory and the laboratory
            const HomeStuff metal = HomeStuff.Metal;
            int plate = T(HomeTile.SteelPlating), iron = T(HomeTile.Iron), concrete = T(HomeTile.Concrete), grate = T(HomeTile.Grate), lab = T(HomeTile.LabTiles);
            Add(ZipAnchor, "Zip line anchor", HomeShape.ZipAnchor, metal, plate, iron, HomePlace.Floor, "Place two to string a cable between them.\nRight click one to ride. Needs 3 blocks of room");
            Add(Concrete, "Smooth concrete", HomeShape.Cube, stone, concrete);
            Add(HazardFloor, "Hazard floor", HomeShape.Cube, stone, T(HomeTile.Hazard));
            Add(LabTile, "Laboratory tiles", HomeShape.Cube, stone, lab);
            Add(SteelPlating, "Riveted steel wall", HomeShape.Cube, stone, plate);
            Add(Catwalk, "Steel catwalk", HomeShape.Slab, stone, grate);
            Add(SteelStairs, "Steel stairs", HomeShape.Stairs, stone, grate);
            Add(SteelRailing, "Steel railing", HomeShape.Fence, stone, iron, iron);
            Add(SteelGirder, "Steel girder", HomeShape.Beam, stone, plate, plate, tip: "Lies the way you place it");
            Add(SteelColumn, "Steel column", HomeShape.Post, stone, plate, plate, tip: "Stands or lies the way you place it");
            Add(FactoryWindow, "Factory window", HomeShape.Window, HomeStuff.Glass, iron, iron, tip: "Windows next to each other join up", kind: 1);
            Add(SteelDoor, "Steel door", HomeShape.Door, stone, plate, iron, HomePlace.Floor, turn);
            Add(SteelLadder, "Steel ladder", HomeShape.Ladder, stone, iron, iron, HomePlace.Wall, "Walk into it to climb. Look down to climb down, crouch to hold on");
            Add(FactoryLamp, "Factory lamp", HomeShape.WallLantern, metal, iron, plate, HomePlace.Any, "Hangs on a wall or from the ceiling");
            Add(FactoryChimney, "Factory chimney", HomeShape.Chimney, stone, T(HomeTile.RedBricks), iron, HomePlace.Any, "Stack them high: the top one always smokes", 1);
            Add(GlassTank, "Specimen tank", HomeShape.GlassTank, HomeStuff.Glass, T(HomeTile.Tank), plate, HomePlace.Floor, "Stack them for a taller tank");
            Add(LabBench, "Laboratory bench", HomeShape.Table, stone, lab, iron, tip: "Benches next to each other join up", kind: 1);

            // what goblins build with
            int shaggy = T(HomeTile.ShaggyStraw), hide = T(HomeTile.Hide), beam = BeamTile(3);
            const string more = "Right click to change what it is";
            Add(MudWall, "Goblin mud wall", HomeShape.Rough, HomeStuff.Plaster, T(HomeTile.MudWall), beam);
            Add(CrookedBoards, "Crooked boards", HomeShape.Rough, wood, T(HomeTile.CrookedBoards), beam, kind: 1);
            Add(ShaggyRoof, "Shaggy straw roof", HomeShape.Roof, HomeStuff.Plant, shaggy, beam, tip: "Rises the way you look. Corners come by themselves", kind: 1);
            Add(ShaggyRidge, "Shaggy straw roof ridge", HomeShape.Ridge, HomeStuff.Plant, shaggy, shaggy, tip: "The top of a roof where two slopes meet", kind: 1);
            Add(StrawTop, "Straw topknot", HomeShape.Tuft, HomeStuff.Plant, shaggy, 0, HomePlace.Any, "The very top of a pointed roof");
            Add(HideRoof, "Hide tent side", HomeShape.Roof, HomeStuff.Cloth, hide, beam, tip: "Rises the way you look. Corners come by themselves\nRight click for a steep tent: a lower and an upper half", kind: 2);
            Add(TentPoles, "Crossed tent poles", HomeShape.Chimney, wood, beam, 0, HomePlace.Any, "The top of a tent. Smokes when there is a fire right below it", 2);
            Add(CrookedPost, "Crooked post", HomeShape.CrookedPost, wood, OakBark, 0);
            Add(HideFlap, "Hide door flap", HomeShape.Curtain, HomeStuff.Cloth, hide, beam, HomePlace.Wall, "Right click to draw it", 4);
            Add(FirePit, "Fire pit", HomeShape.Hearth, stone, T(HomeTile.Cobble), beam, HomePlace.Floor, "Right click to light it. You heal faster beside a lit fire", 1);
            Add(Bones, "Pile of bones", HomeShape.Bones, HomeStuff.Plaster, HomeArt.Swatch(3), 0, HomePlace.Floor, more);
            Add(HangingJunk, "Hanging junk", HomeShape.Junk, HomeStuff.Cloth, T(HomeTile.PotClay), 0, HomePlace.Ceiling, more);
            Add(SkullPole, "Skull on a pole", HomeShape.SkullPole, wood, beam, 0, HomePlace.Floor, more);
            Add(ShaggyStraw, "Shaggy straw block", HomeShape.Cube, HomeStuff.Plant, shaggy);
        }
        const int OakBark = 20;   // the bark of the block atlas

        // ---- recipes ----------------------------------------------------------------------------------------------------

        /// <summary>
        /// Every recipe of the update. Wood is cut with a saw (X, any saw), stone with the chisel (C); both stay in the grid and
        /// wear a little. They are cheap on purpose: a house should take an evening, not a week.
        /// </summary>
        const int BookTab = 4;   // its own page in the recipe book
        public static void AddRecipes()
        {
            ushort I(ItemId i) => (ushort)i;
            ushort B(BlockType b) => (ushort)b;
            ushort X = I(ItemId.FlintSaw), C = I(ItemId.Chisel), S = I(ItemId.Stick), G = B(BlockType.TallGrass), iron = I(ItemId.IronIngot), glass = B(BlockType.Glass), cloth = ItemOf(Cloth);
            void Make(int id, int count, string[] pattern, params object[] key) => Recipes.AddShaped(BookTab, ItemOf(id), count, pattern, key);
            void Mix(ushort output, int count, params ushort[] items) => Recipes.AddShapeless(BookTab, output, count, items);

            // saws: the better the blade, the longer it lasts and the more planks a log gives
            Recipes.AddShaped(0, I(ItemId.IronSaw), 1, new[] { "II", "S." }, 'I', iron, 'S', S);
            Recipes.AddShaped(0, I(ItemId.RubySaw), 1, new[] { "RR", "S." }, 'R', I(ItemId.Ruby), 'S', S);
            Recipes.AddShaped(0, I(ItemId.SapphireSaw), 1, new[] { "RR", "S." }, 'R', I(ItemId.Sapphire), 'S', S);
            Recipes.AddShaped(0, C, 1, new[] { "I", "S" }, 'I', iron, 'S', S);   // without an anvil too

            Mix(ItemOf(Wood(1, Planks)), 4, X, B(BlockType.PineLog));
            Mix(ItemOf(Wood(2, Planks)), 4, X, B(BlockType.RubberLog));
            Make(Wood(3, Planks), 8, new[] { "PPP", "PKP", "PPP" }, 'P', PlanksOf(0), 'K', I(ItemId.Charcoal));   // stained with charcoal
            for (int w = 0; w < Woods; w++)
            {
                ushort P = PlanksOf(w);
                Make(Wood(w, Panel), 4, new[] { "PP", "PP", "X." }, 'P', P, 'X', X);
                Make(Wood(w, Floor), 3, new[] { "PP", "PX" }, 'P', P, 'X', X);
                Make(Wood(w, Beam), 3, new[] { "P", "P", "X" }, 'P', P, 'X', X);
                Make(Wood(w, Post), 2, new[] { "P", "X" }, 'P', P, 'X', X);
                Make(Wood(w, Stairs), 6, new[] { "P.X", "PP.", "PPP" }, 'P', P, 'X', X);
                Make(Wood(w, Slab), 6, new[] { "PPP", "X.." }, 'P', P, 'X', X);
                Make(Wood(w, Brace), 4, new[] { "PP", "P.", "X." }, 'P', P, 'X', X);
                Make(Wood(w, Door), 2, new[] { "PPX", "PP.", "PP." }, 'P', P, 'X', X);
                Make(Wood(w, Fence), 4, new[] { "PSP", "PSP", ".X." }, 'P', P, 'S', S, 'X', X);
                Make(Wood(w, Gate), 1, new[] { "SPS", "SPS", ".X." }, 'P', P, 'S', S, 'X', X);
                Make(Wood(w, Lattice), 3, new[] { "PSP", "SGS", "PXP" }, 'P', P, 'S', S, 'G', glass, 'X', X);
                Make(Wood(w, Panes), 2, new[] { "XP.", "PGP", ".P." }, 'P', P, 'G', glass, 'X', X);
                Make(Wood(w, Shutter), 2, new[] { "PXP", "P.P" }, 'P', P, 'X', X);
                Make(Wood(w, Ladder), 6, new[] { "PXP", "PSP", "P.P" }, 'P', P, 'S', S, 'X', X);
                Make(Wood(w, Table), 1, new[] { "PPP", "SXS" }, 'P', P, 'S', S, 'X', X);
                Make(Wood(w, Chair), 2, new[] { "P.X", "PP.", "SS." }, 'P', P, 'S', S, 'X', X);
                Make(Wood(w, Shelf), 3, new[] { "PPP", "S.S", ".X." }, 'P', P, 'S', S, 'X', X);
                Make(Wood(w, Cabinet), 1, new[] { "PPP", "PSP", "PXP" }, 'P', P, 'S', S, 'X', X);
                Make(Wood(w, Bookshelf), 1, new[] { "PPP", "GGG", "PXP" }, 'P', P, 'G', G, 'X', X);
                Make(Wood(w, Screen), 4, new[] { "SPS", "PSP", "SXS" }, 'P', P, 'S', S, 'X', X);
            }

            Mix(ItemOf(PlasterStart), 4, B(BlockType.Clay), B(BlockType.Sand));
            Mix(ItemOf(PlasterStart + 1), 2, ItemOf(PlasterStart), ItemOf(PlasterStart), B(BlockType.Sand));
            Mix(ItemOf(PlasterStart + 2), 2, ItemOf(PlasterStart), ItemOf(PlasterStart), I(ItemId.Berries));
            for (int c = 0; c < 3; c++)
                for (int k = 0; k < 2; k++)
                    Make(TimberStart + c * 2 + k, 4, new[] { "LPX", "PL." }, 'L', ItemOf(PlasterStart + c), 'P', PlanksOf(k == 0 ? 3 : 0), 'X', X);

            ushort soft = B(BlockType.SoftStone), hard = B(BlockType.Stone);
            ushort Cube(int s) => s == 10 ? B(BlockType.MarbleBricks) : s == 11 ? B(BlockType.SandstoneBricks) : s == 12 ? B(BlockType.BasaltBricks) : ItemOf(StoneOf(s, 0));
            Mix(Cube(0), 2, C, soft);
            Mix(Cube(1), 2, Cube(0), Cube(0), G);
            Make(StoneOf(4, 0), 4, new[] { "RR", "RR", "C." }, 'R', soft, 'C', C);
            Make(StoneOf(2, 0), 4, new[] { "RR", "RR", "C." }, 'R', Cube(4), 'C', C);
            Mix(Cube(3), 2, Cube(2), Cube(2), G);
            Mix(Cube(6), 2, C, hard);
            Make(StoneOf(7, 0), 4, new[] { "RR", "RR", "C." }, 'R', hard, 'C', C);
            Make(StoneOf(7, 0), 4, new[] { ".R.", "RKR", ".R." }, 'R', Cube(4), 'K', I(ItemId.Charcoal));   // before you can dig regular stone: blackened with charcoal
            Make(StoneOf(5, 0), 4, new[] { "RR", "RR", "C." }, 'R', Cube(7), 'C', C);
            Make(StoneOf(8, 0), 4, new[] { "RR", "RR", "C." }, 'R', ItemOf(Terracotta), 'C', C);
            Mix(Cube(9), 2, Cube(8), Cube(8), ItemOf(PlasterStart));
            for (int s = 0; s < StoneNames.Length; s++)
            {
                ushort R = Cube(s);
                Make(StoneOf(s, 1), 6, new[] { "R.C", "RR.", "RRR" }, 'R', R, 'C', C);
                Make(StoneOf(s, 2), 6, new[] { "RRR", "C.." }, 'R', R, 'C', C);
                Make(StoneOf(s, 3), 6, new[] { "RRR", "RRR", ".C." }, 'R', R, 'C', C);
                Make(StoneOf(s, 4), 4, new[] { "RRR", "R.R", ".C." }, 'R', R, 'C', C);
                Make(StoneOf(s, 5), 3, new[] { "RC", "R.", "R." }, 'R', R, 'C', C);
            }
            // marble, sandstone and basalt in the grid, the same steps as with the chisel in the world
            foreach (var first in new[] { BlockType.Marble, BlockType.Sandstone, BlockType.Basalt })
                for (var b = first; ; b = BlockInfo.NextCarving(b)) { var next = BlockInfo.NextCarving(b); if (next == first) break; Mix(B(next), 1, C, B(b)); }
            Make(Paving, 4, new[] { "RR", "RR", "C." }, 'R', Cube(0), 'C', C);
            Make(Checker, 4, new[] { "QD", "DQ", "C." }, 'Q', Cube(4), 'D', Cube(7), 'C', C);
            Make(Carved, 2, new[] { "Q", "Q", "C" }, 'Q', Cube(4), 'C', C);
            Make(Hay, 2, new[] { "GGG", "GGG", "GGG" }, 'G', G);

            ushort slate = Cube(7), tiles = ItemOf(Terracotta);
            void Roofs(int r, ushort m, ushort tool)
            {
                if (tool != 0) Make(RoofOf(r, 0), 6, new[] { "T.M", ".MM", "MMM" }, 'M', m, 'T', tool);
                else Make(RoofOf(r, 0), 6, new[] { "..M", ".MM", "MMM" }, 'M', m);
            }
            Roofs(0, PlanksOf(0), X); Roofs(1, PlanksOf(3), X); Roofs(3, G, 0); Roofs(4, tiles, C); Roofs(5, slate, C);
            Mix(ItemOf(RoofOf(2, 0)), 2, ItemOf(RoofOf(0, 0)), ItemOf(RoofOf(0, 0)), G);
            for (int r = 0; r < RoofNames.Length; r++)
            {
                Make(RoofOf(r, 1), 2, new[] { "MM" }, 'M', ItemOf(RoofOf(r, 0)));
                Make(RoofOf(r, 2), 2, new[] { "M", "M" }, 'M', ItemOf(RoofOf(r, 0)));
            }

            Make(Cloth, 2, new[] { "GG", "GG" }, 'G', G);
            ushort[] dye = { I(ItemId.Berries), B(BlockType.Flower), B(BlockType.Cactus), cloth };   // red, blue, green, cream (no colour at all)
            for (int c = 0; c < 4; c++)
            {
                Make(BedStart + c, 1, new[] { "DLL", "PPP", "SXS" }, 'D', dye[c], 'L', cloth, 'P', PlanksOf(0), 'S', S, 'X', X);
                Make(ArmchairStart + c, 1, new[] { "D.L", "LPL", "PXP" }, 'D', dye[c], 'L', cloth, 'P', PlanksOf(0), 'X', X);
                Make(CurtainStart + c, 4, new[] { "SSS", "LDL", "L.L" }, 'D', dye[c], 'L', cloth, 'S', S);
                if (c < 2) Make(RugStart + c, 3, new[] { "LDL", "LLL" }, 'D', dye[c], 'L', cloth);
            }
            Make(RugStart + 2, 3, new[] { "LDL", "LLL" }, 'D', G, 'L', cloth);
            Make(BedStart + 2, 1, new[] { "DLL", "PPP", "SXS" }, 'D', G, 'L', cloth, 'P', PlanksOf(0), 'S', S, 'X', X);        // green from grass too, for those far from a desert
            Make(ArmchairStart + 2, 1, new[] { "D.L", "LPL", "PXP" }, 'D', G, 'L', cloth, 'P', PlanksOf(0), 'X', X);
            Make(CurtainStart + 2, 4, new[] { "SSS", "LDL", "L.L" }, 'D', G, 'L', cloth, 'S', S);
            Make(BearRug, 1, new[] { "LLL", "LML", "LLL" }, 'L', cloth, 'M', I(ItemId.RawMeat));
            Make(Mat, 2, new[] { "GGG", "GGG" }, 'G', G);
            Make(Painting, 2, new[] { "SSS", "SLS", "SSS" }, 'S', S, 'L', cloth);
            Make(Chandelier, 1, new[] { ".I.", "TIT", ".T." }, 'I', iron, 'T', B(BlockType.Torch));
            Make(Candles, 3, new[] { "K", "L" }, 'K', I(ItemId.Charcoal), 'L', cloth);
            Make(Candles, 3, new[] { "K", "L" }, 'K', I(ItemId.Coal), 'L', cloth);
            Make(WallLantern, 2, new[] { "II", ".T" }, 'I', iron, 'T', B(BlockType.Torch));
            Make(Pot, 3, new[] { "T.T", ".T." }, 'T', tiles);
            Make(Planter, 2, new[] { "PFP", "PPP" }, 'P', PlanksOf(0), 'F', B(BlockType.Flower));
            Make(Barrel, 1, new[] { "PIP", "PXP", "PIP" }, 'P', PlanksOf(0), 'I', iron, 'X', X);
            Make(Hearth, 1, new[] { "RRR", "RTR", "RRR" }, 'R', Cube(8), 'T', B(BlockType.Torch));
            Make(StoneHearth, 1, new[] { "RRR", "RTR", "RRR" }, 'R', Cube(0), 'T', B(BlockType.Torch));
            Make(Chimney, 2, new[] { "R.R", "R.R", "R.R" }, 'R', Cube(8));
            Make(StoneChimney, 2, new[] { "R.R", "R.R", "R.R" }, 'R', Cube(0));
            Mix(ItemOf(Ivy), 3, G, G, S);
            Make(Skep, 1, new[] { ".G.", "GFG", "PPP" }, 'G', G, 'F', B(BlockType.Flower), 'P', PlanksOf(0));
            Make(Weathervane, 1, new[] { "II.", ".II", ".S." }, 'I', iron, 'S', S);
            Make(Fish, 1, new[] { "SSS", "SFS", "PPP" }, 'S', S, 'F', I(ItemId.RawFish), 'P', PlanksOf(0));
            Make(GoblinHead, 1, new[] { "SSS", "SKS", "PPP" }, 'S', S, 'K', I(ItemId.CactusSubstance), 'P', PlanksOf(0));
            Make(GoblinHead, 1, new[] { "SSS", "SKS", "PPP" }, 'S', S, 'K', I(ItemId.Kale), 'P', PlanksOf(0));
            Make(GoblinStatue, 1, new[] { ".Q.", "QQQ", "QCQ" }, 'Q', Cube(4), 'C', C);
            Make(Duck, 1, new[] { ".R", "RR" }, 'R', I(ItemId.Rubber));
            Make(Dartboard, 1, new[] { "GGG", "GIG", "GGG" }, 'G', G, 'I', iron);
            Make(Clock, 1, new[] { "PIP", "IGI", "PPP" }, 'P', PlanksOf(0), 'I', iron, 'G', glass);

            // zip lines, the factory and the laboratory
            ushort steel = I(ItemId.SteelIngot), sheet = I(ItemId.SteelPlate), stoneBlock = B(BlockType.SoftStone);
            Make(ZipAnchor, 2, new[] { "PIP", "P.P", "P.P" }, 'P', sheet, 'I', steel);
            Mix(ItemOf(Concrete), 8, stoneBlock, stoneBlock, B(BlockType.Sand), B(BlockType.Clay));
            Make(HazardFloor, 4, new[] { "CK", "KC" }, 'C', ItemOf(Concrete), 'K', I(ItemId.Coal));
            Make(LabTile, 4, new[] { "CS", "SC" }, 'C', B(BlockType.Clay), 'S', B(BlockType.Sand));
            Make(SteelPlating, 8, new[] { "PP", "PP" }, 'P', sheet);
            Make(Catwalk, 12, new[] { "PPP" }, 'P', sheet);
            Make(SteelStairs, 8, new[] { "P..", "PP.", "PPP" }, 'P', sheet);
            Make(SteelRailing, 16, new[] { "III", "I.I" }, 'I', steel);
            Make(SteelGirder, 12, new[] { "I", "P", "I" }, 'I', steel, 'P', sheet);
            Make(SteelColumn, 8, new[] { "I", "I" }, 'I', steel);
            Make(FactoryWindow, 12, new[] { "GPG", "GPG" }, 'G', glass, 'P', sheet);
            Make(SteelDoor, 3, new[] { "PP", "PP", "PP" }, 'P', sheet);
            Make(SteelLadder, 12, new[] { "I.I", "III", "I.I" }, 'I', steel);
            Make(FactoryLamp, 4, new[] { "P", "T" }, 'P', sheet, 'T', B(BlockType.Torch));
            Make(FactoryChimney, 6, new[] { "RPR", "R.R", "R.R" }, 'R', Cube(8), 'P', sheet);
            Make(GlassTank, 3, new[] { "PPP", "GGG", "PPP" }, 'P', sheet, 'G', glass);
            Make(LabBench, 2, new[] { "LLL", "I.I" }, 'L', ItemOf(LabTile), 'I', steel);

            // what goblins build with: mud, straw, sticks and old cloth
            ushort dirt = B(BlockType.Dirt), pole = ItemOf(Wood(0, Post));
            Mix(ItemOf(MudWall), 4, dirt, dirt, G, S);
            Make(CrookedBoards, 4, new[] { "PSP", "PXP" }, 'P', PlanksOf(0), 'S', S, 'X', X);
            Make(ShaggyRoof, 4, new[] { "G..", "GG.", "SGG" }, 'G', G, 'S', S);
            Make(ShaggyRidge, 4, new[] { ".G.", "GSG" }, 'G', G, 'S', S);
            Make(StrawTop, 1, new[] { ".G.", "GSG", "GGG" }, 'G', G, 'S', S);
            Mix(ItemOf(ShaggyStraw), 1, G, G, G, S);
            Make(HideRoof, 4, new[] { "L..", "SL.", ".SL" }, 'L', cloth, 'S', S);
            Make(TentPoles, 1, new[] { "S.S", ".L.", "S.S" }, 'S', S, 'L', cloth);
            Mix(ItemOf(CrookedPost), 2, X, B(BlockType.Log), S);
            Make(HideFlap, 2, new[] { "SS", "LL", "LL" }, 'S', S, 'L', cloth);
            Make(FirePit, 1, new[] { ".S.", "RTR", "RRR" }, 'R', soft, 'S', S, 'T', B(BlockType.Torch));
            Mix(ItemOf(Bones), 1, I(ItemId.RawMeat), S);
            Make(HangingJunk, 2, new[] { "SSS", "G.L" }, 'S', S, 'G', G, 'L', cloth);
            Make(SkullPole, 1, new[] { "K", "S", "S" }, 'K', ItemOf(Bones), 'S', S);

            Recipes.AddSmelt(B(BlockType.Clay), ItemOf(Terracotta), 1, 0.4f);
            Recipes.AddSmelt(B(BlockType.PineLog), I(ItemId.Charcoal), 1, 1f);
        }
    }
}
