namespace Autonomia
{
    /// <summary>Block ids are stored in chunks and save files: only ever add new values at the end.</summary>
    public enum BlockType : byte
    {
        Air = 0,
        Grass = 1,
        Dirt = 2,
        Stone = 3,          // regular stone: the middle layer (README tier 2)
        Water = 4,
        Sand = 5,
        Clay = 6,
        Snow = 7,
        // Ores and the kiln: defined for later use, NOT generated in the world yet.
        CoalOre = 8,
        IronOre = 9,
        CopperOre = 10,
        TinOre = 11,
        ZincOre = 12,
        NickelOre = 13,
        GoldOre = 14,
        CobaltineOre = 15,
        UraniumOre = 16,
        ClayKiln = 17,
        // Stone layers (README tiers 1 and 3). Regular stone is Stone (3) above.
        SoftStone = 18,     // the top layer, about 100 blocks thick
        HardStone = 19,     // the bottom layer, all the way down
        // Trees (placed by Nature/TreePlacer.cs).
        Log = 20,
        Leaves = 21,
        LeavesLight = 22,   // sunlit leaves, a lighter green for variation
        PineNeedles = 23,
        // Caves (World/Caves.cs): lava lakes at the bottom of the big regular-stone caves.
        Lava = 24,
        // Machines and logistics: defined for later use, NOT placeable or generated yet.
        Generator = 25,
        ElectricFurnace = 26,
        BlastFurnace = 27,
        SolarPanel = 28,
        CopperWire = 29,
        InsulatedCopperWire = 30,
        TransportPipe = 31,
        // Tier 0 / tier 1 gameplay.
        Planks = 32,
        CraftingTable = 33,
        Crate = 34,          // basic wooden crate, 9 slots
        BatteryBox = 35,
        RubberLog = 36,      // trunk of a rubber tree: tap it with a tree tap for rubber
        FlintPebble = 37,    // a flint lying on the ground (small, not solid)
        IronPebble = 38,     // a rare iron pebble lying on the ground (small, not solid)
        Glass = 39,          // smelted from sand (drawn as a plain block for now)
        Grinder = 40,        // furnace-like machine: only the block exists so far, it does nothing yet
        TreeTapBlock = 41,   // a tree tap placed on a rubber log: right click it for raw rubber
        Torch = 42,          // burns out after a while (Lighting/LightSystem.cs, burn time lives in Machines)
        Lantern = 43,        // burns much longer than a torch, needs iron
        // Saplings (Nature/SaplingGrowth.cs): placed on grass or dirt, they grow into the matching tree.
        SaplingOak = 44,
        SaplingPine = 45,
        SaplingRubber = 46,
        ItemPump = 47,
        RuinBrick = 48,
        // Rich ore (Nature/OreGenerator.cs): at most one per vein, drops several times a normal ore block.
        // Always exactly 41 above the normal ore (RichCoalOre = CoalOre + 41), see BlockInfo.RichOf.
        RichCoalOre = 49,
        RichIronOre = 50,
        RichCopperOre = 51,
        RichTinOre = 52,
        RichZincOre = 53,
        RichNickelOre = 54,
        RichGoldOre = 55,
        RichCobaltineOre = 56,
        RichUraniumOre = 57,
        // Liquids and fire (Assets/Scripts/Liquids/, oil pools in World/OilPools.cs).
        Oil = 58,            // black crude oil: a slow liquid, burns when it touches fire or lava
        Fire = 59,           // burning oil: not solid, burns out after a few seconds and sets oil next to it alight
        OilStone = 60,       // regular stone stained with oil seeping out of a pool nearby
        // Fluid logistics (Machines/FluidTransport.cs).
        FluidPipe = 61,      // copper-framed glass pipe: carries water and oil between fluid pumps and tanks
        FluidTank = 62,      // glass tank that stores one fluid and shows how full it is; stacked tanks drain downward
        FluidPump = 63,      // powered pump: pulls fluid out of a tank or a liquid source block next to it into fluid pipes
        Quarry = 64,
        // Building stone from the soft stone layer (World/StoneDeposits.cs). A chisel (BlockInteraction) turns
        // each raw stone into its cut forms in place; see BlockInfo.NextCarving. Keep each family together.
        Marble = 65,             // white veined stone in big lumps in soft stone
        PolishedMarble = 66,
        MarbleBricks = 67,
        MarblePillar = 68,
        ChiseledMarble = 69,
        Sandstone = 70,          // under sand (beaches, river beds) and in lumps in soft stone
        SmoothSandstone = 71,
        SandstoneBricks = 72,
        ChiseledSandstone = 73,
        // Foraging (Nature/Forage.cs): berry bushes on the plains, sticks lying on the ground.
        BerryBush = 74,          // ripe: right click for berries; breaking it destroys it for good
        BerryBushPicked = 75,    // picked clean: grows its berries back after a game day (Machines)
        LooseStick = 76,         // a stick lying on the ground: right click to pick it up
        // Wooden building pieces (made with the flint saw; drawn by ChunkMesherWood.cs).
        WoodDoor = 77,           // the bottom half of a closed door (the item is this one)
        WoodDoorTop = 78,
        WoodDoorOpen = 79,       // an open door: walk through it
        WoodDoorOpenTop = 80,
        WoodFence = 81,          // a post that joins its neighbours with rails
        WoodGate = 82,           // a fence gate, closed
        WoodGateOpen = 83,
        WoodRoof = 84,           // a sloped roof piece rising toward +z (the item is this one)
        WoodRoofEast = 85,       // ... rising toward +x
        WoodRoofSouth = 86,      // ... rising toward -z
        WoodRoofWest = 87,       // ... rising toward -x
        Anvil = 88,
        RubyOre = 89,            // a rare red gem in the soft stone (veins of 1-2): drops a ruby, no smelting
        // Biomes (World/Biomes.cs, World/BiomeDecor.cs).
        Ice = 90,                // frozen patches and frozen water in the snow biome
        Basalt = 91,             // volcanoes in the snow biome; a chisel cuts it like marble
        PolishedBasalt = 92,
        BasaltBricks = 93,
        Cactus = 94,             // desert: smelt it into cactus substance (waterproof pipes)
        TallGrass = 95,          // plains: a tuft of tall grass (not solid)
        Flower = 96,             // plains: a small flower (not solid)
        StonePebble = 97,        // a stone lying on the shore of rivers and lakes: pick it up for a soft stone
        // Power and processing (Machines/Machines.cs, Machines/Processing.cs; numbers in Machines/PowerSettings.cs).
        IndustrialBatteryBox = 98,   // the battery box in bronze: stores more
        Crank = 99,                  // sits on top of a grinder: right click it to turn the grinder by hand
        Macerator = 100,             // powered: crushes 1 ore into 2 dust, slowly
        IngotSmasher = 101,          // powered: presses an ingot into a plate
        IndustrialSolarPanel = 102,  // six solar panels in a bronze frame, with a bonus
        // Tier 2 (regular stone) ores (Nature/OreGenerator.cs, numbers in Resources/OreSettings.asset). The five tier 1 ores
        // have their own block in regular stone (same drops, drawn on regular stone); zinc, nickel and gold (12-14) are tier 2 only.
        CoalOreT2 = 103,
        IronOreT2 = 104,
        CopperOreT2 = 105,
        TinOreT2 = 106,
        RubyOreT2 = 107,
        BauxiteOre = 108,        // long veins, almost only next to lava
        SapphireOre = 109,       // a better ruby: only in the wall beside lava
        // Oil (Machines/GroundPump.cs, numbers in Items/Tier2Settings.cs).
        Beacon = 110,            // placed like a torch, very faint red light: right click it to fire its red line upward
        BeaconLit = 111,         // a beacon whose red line is showing (it stays until the beacon is broken)
        GroundPump = 112,        // "Pump": finds liquid below it, lays its pipe down, pumps up into waterproof pipes
        PumpPipe = 113,          // the pipe a pump lays down through the rock (part of the pump: drops nothing)
        Refinery = 114,          // takes oil from waterproof pipes and stores it; does nothing else yet
        IronCrate = 115,
        BronzeCrate = 116,
        GoldCrate = 117,
        ChunkTotem = 118,        // keeps the chunks picked in its screen loaded, so machines and pipes there keep running (Machines/ChunkTotem.cs)
        GridMonitor = 119,       // reads its power network: what makes, stores and uses power (UI/ContainerUI.cs, Machines/GridMonitor.cs)
        Reeds = 120,
        Wildflowers = 121,
        MossyRock = 122,
        DeadTrunk = 123,
        FallenLogX = 124,
        FallenLogZ = 125,
        // Industrial tier 2 (Oliver, 21 Dec 2026; numbers in Machines/PowerSettings.cs and Machines/IndustrialSettings.cs).
        GoldCable = 126,                    // "Golden power cable": carries far more than the insulated copper wire
        AdvancedIndustrialBatteryBox = 127, // the industrial battery box, 33% bigger
        IndustrialElectricFurnace = 128,    // twice the power draw of the electric furnace, and twice as fast
        AdvancedIndustrialSolarPanel = 129, // made from industrial solar panels, with a bonus
        GasolineGenerator = 130,            // burns gasoline (made by the refinery from oil) for a lot of power
        IndustrialMacerator = 131,          // twice the power draw of the macerator, and twice as fast
        LargeCraftingTable = 132,           // the crafting table with a 4 x 4 grid
        AutoCraftingTable = 133,            // crafts by itself, 3 x 3 (DeepDark/AutoCrafting.cs)
        // Tier 3 (Tier3/, numbers in Tier3/Tier3Settings.cs and Resources/OreSettings.asset): a white crystal deep in the
        // regular stone that glows a little. No tool mines it: an explosive charge blows it free.
        Voltite = 134,
        // Automatic rubber (Machines/RubberLine.cs, numbers in Machines/RubberSettings.cs).
        AutoTreeTap = 135,       // "Automatic tree tap": sits on a rubber log, pours liquid rubber into waterproof pipes and tanks
        RubberExtractor = 136,   // powered: draws liquid rubber from its tanks and makes rubber
        LiquidRubber = 137,      // a fluid in tanks and pipes only: never a block in the world, never an item
        // Farming (Oliver, 21 Dec 2026; Assets/Scripts/Farming/, numbers in Farming/FarmSettings.cs).
        TilledSoil = 138,        // grass or dirt worked with the hoe: seeds go in here
        // Three growth stages a crop, in the order of CropKind: 1 sprout, 2 half grown, 3 ripe (wild crops are ripe).
        Beetroot1 = 139, Beetroot2 = 140, Beetroot3 = 141,
        Kale1 = 142, Kale2 = 143, Kale3 = 144,
        Onion1 = 145, Onion2 = 146, Onion3 = 147,
        Beans1 = 148, Beans2 = 149, Beans3 = 150,
        Wheat1 = 151, Wheat2 = 152, Wheat3 = 153,
        AutoFarm = 154,          // "Automatic farming block": harvests and replants the field around it (Farming/FarmMachine.cs)
        IndustrialAutoFarm = 155,
        AdvancedAutoFarm = 156,
        // The moon and the rocket (Oliver, 22 Dec 2026; World/Moon.cs, Assets/Scripts/Rocket/).
        MoonDust = 157, MoonRock = 158,
        RocketPad = 159,         // launch platform: 3 x 3 of them under a rocket
        Rocket = 160,            // the foot of a standing rocket, with four RocketHull blocks on it (Rocket/Rockets.cs)
        RocketHull = 161,
        // Half blocks (Oliver, 22 Dec 2026; World/HalfBlocks.cs): the lower half of a block, so a step in the ground is easier to walk up.
        GrassHalf = 162, DirtHalf = 163, SoftStoneHalf = 164, StoneHalf = 165, HardStoneHalf = 166,
        // Cave details (World/CaveDetails.cs, amounts in World/CaveDetailSettings.cs).
        RoofSpike = 167,         // hangs from the roof of the tier 2 caves: one block of a spike, its shape follows the ones above and below it
        RegularStonePebble = 168, HardStonePebble = 169,   // like StonePebble, in the caves of the deeper layers
        // Wind power, charging and the next quarry (Oliver, 22 Dec 2026).
        Windmill = 180,                  // wind power, more than a solar panel, but its turbine wears out (Machines/Windmill.cs)
        ChargingTable = 181,             // a battery box that charges a tool, or you, very fast (Machines/ChargingTable.cs)
        IndustrialChargingTable = 182,
        AdvancedChargingTable = 183,
        AdvancedQuarry = 184,            // the next quarry: 32 x 32, also mines stone and tier 2 ores (Machines/Quarry.cs)
        // Pipes update (Oliver, 22 Dec 2026; Machines/PipeKinds.cs, Machines/ThinShape.cs).
        ValvePipe = 190,         // "Valve pipe": an item pipe that only lets items through one way, front to back
        SortingPipe = 191,       // "Sorting pipe": an item pipe with a filter for each of its six sides
        GoldPipe = 192,          // "Gold pipe": an item pipe that moves items much faster
        TeleportPipe = 193,      // "Teleport pipe": two with the same number are joined, however far apart
        TeleportCable = 194,     // "Teleport power cable": the same for power
        // Hearth and Home (Oliver, 22 Dec 2026; Assets/Scripts/Home/). Every building piece and piece of furniture is one of these three;
        // which one stands where is kept in Home.cs. 162-169 are the cave details branch.
        HomeCube = 195,          // a whole block: planks, plaster, bricks...
        HomeShape = 196,         // solid, but not a whole block: stairs, roofs, windows, tables...
        HomeDecor = 197,         // you walk through it: ladders, shelves, pictures, open doors...
        PineLog = 198,           // the trunk of a pine
        CaveMushroom = 199,       // a clump of mushrooms on a cave floor (World/MushroomPatches.cs)

        // ---- tier 3 (Oliver, 24 Dec 2026): the ores of hard stone and the titanium machines (Tier3/Titanium.cs) ----
        TitaniumOre = 200,
        DiamondOre = 201,
        TitaniumFurnace = 202,
        TitaniumMacerator = 203,
        TitaniumSmasher = 204,
        TitaniumBatteryBox = 205,
        TitaniumSolarPanel = 206,
        TitaniumGenerator = 207,
        TitaniumRefinery = 208,
        TitaniumExtractor = 209,
        TitaniumChargingTable = 210,
        TitaniumCable = 211,
        TitaniumCrate = 212,

        // ---- the goblin fortress and the fallen dwarf kingdom (Oliver, 25 Dec 2026; Kingdom/). No tool breaks any of these but the totem.
        FortStone = 213, FortPlate = 214, FortBanner = 215, FortHalf = 216,
        DwarfStone = 217, DwarfRune = 218, DwarfCracked = 219, DwarfLamp = 220, DwarfHalf = 221,
        GoblinTotem = 222,        // one in every fortress and in every big goblin mine; it crafts into the chunk totem
        FortPennant = 223, FortBone = 224, FortSpike = 225, FortIvory = 226,   // a pennant on a pole, horns and teeth, spikes, blocks of bone (Kingdom/ChunkMesherFort.cs)
        UraniumReactor = 230,     // tier 3 (Tier3/Titanium.cs)

        // ---- the deep dark (Oliver, 25 Dec 2026; Assets/Scripts/DeepDark/). What each is called and looks like: DeepDark/DeepItems.cs ----
        LithiumOre = 231,         // tier 2, in regular stone: batteries
        SilverOre = 232, TungstenOre = 233,   // tier 3, in hard stone: circuits, and what must not melt
        PlatinumOre = 234, LuniteOre = 235, HeliumOre = 236, IridiumOre = 237,   // the moon; iridium only where a meteor came down
        HugeCraftingTable = 238,  // the 5 x 5 table
        AutoCraftingTable4 = 239, AutoCraftingTable5 = 240,   // the automatic ones (AutoCraftingTable, 133, is the 3 x 3)
        ResearchTable = 241, ServerRack = 242,                // research (DeepDark/Research.cs)
        ArmorWorkbench = 243,     // where power armor and the claw get their modules (DeepDark/PowerSuit.cs)
        TitaniumQuarry = 244,     // digs the ores of tier 3 too (Machines/Quarry.cs)
        JungleMoss = 245, JungleLog = 246, JungleLeaves = 247, JungleVine = 248, JungleFern = 249,   // the jungle under the hard stone (DeepDark/Jungle.cs)
        RubberLeaves = 250,       // the broad smooth leaves of a rubber tree (Nature/TreeBlueprint.cs)
    }

    public static class BlockInfo
    {
        public const int BaseTileCount = 51; // 48 oil, 49 fire, 50 oil-stained stone
        /// <summary>Pipe and tank tiles painted by BlockAtlas.PaintTransport, after the machine panels.</summary>
        public const int TransportTileStart = BaseTileCount + MachinePanels.ExtraTiles, TransportTiles = 4;
        public const int FluidPipeTile = TransportTileStart, TankSideTile = TransportTileStart + 1,
                         TankTopTile = TransportTileStart + 2, FluidPumpTile = TransportTileStart + 3;
        public const int QuarryTile = TransportTileStart + TransportTiles;
        /// <summary>Marble and sandstone tiles (BlockAtlas.Painter.Carved), after the quarry controller.</summary>
        public const int StoneTileStart = QuarryTile + 1, StoneTiles = 11;
        /// <summary>The ripe berry bush (leaves with red berries, BlockAtlas.Painter.Berries), after the stone tiles.</summary>
        public const int BerryBushTile = StoneTileStart + StoneTiles;
        public const int RubyOreTile = BerryBushTile + 1;
        public const int AnvilTile = RubyOreTile + 1;
        /// <summary>Biome tiles (World/BiomeTiles.cs): ice, basalt, polished basalt, basalt bricks, cactus side, cactus top, flower.</summary>
        public const int BiomeTileStart = AnvilTile + 1, BiomeTiles = 7;
        /// <summary>
        /// Power machine panels (World/MachinePanels.cs): lid, side, front for each of PowerDesigns designs. Designs 0-3 are the
        /// power pass machines, 4-11 the industrial tier 2 ones (see PowerFace).
        /// </summary>
        public const int PowerTileStart = BiomeTileStart + BiomeTiles, PowerDesigns = 12, PowerTiles = PowerDesigns * 3;
        /// <summary>
        /// Tier 2 tiles (World/Tier2Tiles.cs and BlockAtlas): the five tier 1 ores on regular stone (coal, iron, copper, tin,
        /// ruby), bauxite, sapphire, beacon, pump top, refinery front, pump pipe side, pump pipe end.
        /// </summary>
        public const int Tier2TileStart = PowerTileStart + PowerTiles, Tier2Tiles = 12;
        public const int BauxiteTile = Tier2TileStart + 5, SapphireTile = Tier2TileStart + 6, BeaconTile = Tier2TileStart + 7,
                         PumpTopTile = Tier2TileStart + 8, RefineryTile = Tier2TileStart + 9, PumpPipeTile = Tier2TileStart + 10,
                         PumpPipeEndTile = Tier2TileStart + 11;
        public const int CrateTileStart = Tier2TileStart + Tier2Tiles;
        /// <summary>Grid monitor (World/MachinePanels.cs, design 105): lid, side, front, after the crates.</summary>
        public const int MonitorTileStart = CrateTileStart + 6;
        public const int ForestTile = MonitorTileStart + 3;
        /// <summary>Voltite: white crystals in dark rock (Tier3/VoltiteArt.cs), after the forest tiles.</summary>
        public const int VoltiteTile = ForestTile + 7;
        public const int AutoTapTile = VoltiteTile + 1, LiquidRubberTile = VoltiteTile + 2, ExtractorTile = VoltiteTile + 3;   // Machines/RubberArt.cs, World/MachinePanels.cs
        /// <summary>
        /// Farming (Farming/FarmArt.cs): tilled soil top and side, one sheet of leaf, stem and fruit swatches per crop, then lid,
        /// side and front of the three automatic farming blocks (World/MachinePanels.cs, designs 120-122).
        /// </summary>
        public const int FarmTileStart = ExtractorTile + 1, SoilTile = FarmTileStart, CropTileStart = FarmTileStart + 2,
                         AutoFarmTileStart = CropTileStart + Crops.Kinds;
        /// <summary>Moon dust, moon rock, launch platform top and side (Rocket/MoonArt.cs).</summary>
        public const int MoonTileStart = AutoFarmTileStart + 9;
        /// <summary>Pipes update (Machines/PipeArt.cs): valve, sorting, gold, teleport pipe, teleport power cable.</summary>
        public const int PipeTileStart = MoonTileStart + 4, PipeTiles = 5;
        /// <summary>The bark and the end of a pine log (Resources/Blocks/pinelog).</summary>
        public const int PineLogTile = PipeTileStart + PipeTiles, PineLogTopTile = PineLogTile + 1;
        /// <summary>The materials of the 3D parts of machines, torches and lanterns (World/ShapeArt.cs).</summary>
        public const int ShapeTile = PineLogTile + 2;
        /// <summary>Lid, side and front of the windmill (World/MachineArt.cs), after the tiles of the 3D parts.</summary>
        public const int WindmillTileStart = ShapeTile + 2;   // the second one holds the titanium parts' materials
        /// <summary>Lid and side of the three charging tables.</summary>
        public const int ChargerTileStart = WindmillTileStart + 3;
        /// <summary>Lid, side and controller front of the advanced quarry.</summary>
        public const int AdvancedQuarryTileStart = ChargerTileStart + 6;
        /// <summary>Titanium and diamond ore (Resources/Blocks), on hard stone.</summary>
        public const int TitaniumTile = AdvancedQuarryTileStart + 3, DiamondTile = TitaniumTile + 1;
        /// <summary>
        /// Titanium machines (World/MachinePanels.cs): lid, side, front of the eight from the furnace to the rubber extractor;
        /// then lid and side of the charging table, the cable, and lid and side of the crate.
        /// </summary>
        public const int TitaniumTileStart = DiamondTile + 1, TitaniumChargerTile = TitaniumTileStart + 24, TitaniumCableTile = TitaniumChargerTile + 2,
                         TitaniumCrateTile = TitaniumCableTile + 1;
        /// <summary>Lid, side and front of the uranium reactor.</summary>
        public const int ReactorTile = TitaniumCrateTile + 2;
        /// <summary>The fortress and the dwarf kingdom (Resources/Blocks): fort stone, plate, banner, dwarf stone, rune, cracked, lamp, totem wood, bone, spike.</summary>
        public const int KingdomTile = ReactorTile + 3, KingdomTiles = 10;
        public const int TotemTile = KingdomTile + KingdomTiles;   // the front of the chunk totem (World/MachineArt.cs)
        /// <summary>Pictures side by side in the atlas. It cannot be more: 64 px a tile, and 16384 px is the most a graphics card takes.</summary>
        public const int TileCount = 256;
        /// <summary>
        /// The bottom row is full (TotemTile is 250), so tiles from here on stand in a row of their own (BlockAtlas.MoreRow). A tile number
        /// stays one number: tile / TileCount as a place in the picture simply runs over 1, and BlockAtlas.Place turns that into the other row.
        /// </summary>
        public const int MoreTiles = TileCount;
        /// <summary>The deep dark (Resources/Blocks): lithium, silver, tungsten, platinum, Lunite, helium-3, iridium, moss, jungle log, its end, leaves, fern.</summary>
        public const int DeepTile = MoreTiles, DeepTiles = 12;
        /// <summary>Lid, side and front of its machines (World/MachineArt.cs), in the order of DeepDark.MachineLooks.</summary>
        public const int DeepMachineTile = DeepTile + DeepTiles, DeepMachines = 7;
        /// <summary>The leaves of the rubber tree.</summary>
        public const int RubberLeavesTile = DeepMachineTile + DeepMachines * 3;
        public const int AllTiles = RubberLeavesTile + 1;

        /// <summary>
        /// Tile of a power machine design (0 industrial battery box, 1 macerator, 2 ingot smasher, 3 industrial solar panel,
        /// 4 advanced industrial battery box, 5 industrial electric furnace, 6 advanced industrial solar panel, 7 gasoline
        /// generator, 8 industrial macerator, 9 golden power cable, 10 large crafting table, 11 automatic crafting table).
        /// </summary>
        static int PowerFace(int design, int face) =>
            face == 1 ? MachinePanels.Face(0, 1) : PowerTileStart + design * 3 + (face == 0 ? 0 : face == 3 ? 1 : 2);

        // Atlas tiles: 0 grass top, 1 grass side, 2 dirt, 3 stone, 4 water, 5 sand, 6 clay, 7 snow,
        // 8 coal ore, 9 iron ore, 10 copper ore, 11 tin ore, 12 zinc ore, 13 nickel ore, 14 gold ore,
        // 15 cobaltine ore, 16 uranium ore, 17 clay kiln, 18 soft stone, 19 hard stone,
        // 20 log side, 21 log end, 22 leaves, 23 light leaves, 24 pine needles, 25 lava,
        // 26 generator, 27 electric furnace, 28 blast furnace, 29 solar panel, 30 copper wire,
        // 31 insulated copper wire, 32 transport pipe.
        // 0 top, 1 bottom, 2 front/back, 3 left/right (machine service panels).
        public static int Tile(BlockType type, int face)
        {
            if (HalfBlocks.IsHalf(type)) type = HalfBlocks.FullOf(type);   // the lower half of the same picture
            if (IsRichOre(type)) type = BaseOre(type); // same picture, the mesher tints it
            switch (type)
            {
                case BlockType.Grass: return face == 0 ? 0 : face == 1 ? 2 : 1;
                case BlockType.Dirt: return 2;
                case BlockType.Stone: return 3;
                case BlockType.Water: return 4;
                case BlockType.Sand: return 5;
                case BlockType.Clay: return 6;
                case BlockType.Snow: return 7;
                case BlockType.CoalOre: return 8;
                case BlockType.IronOre: return 9;
                case BlockType.CopperOre: return 10;
                case BlockType.TinOre: return 11;
                case BlockType.ZincOre: return 12;
                case BlockType.NickelOre: return 13;
                case BlockType.GoldOre: return 14;
                case BlockType.CobaltineOre: return 15;
                case BlockType.UraniumOre: return 16;
                case BlockType.ClayKiln: return MachinePanels.Face(8, face);
                case BlockType.SoftStone: return 18;
                case BlockType.HardStone: return 19;
                case BlockType.Log: return face >= 2 ? 20 : 21;
                case BlockType.PineLog: return face >= 2 ? PineLogTile : PineLogTopTile;
                case BlockType.HomeCube: case BlockType.HomeShape: case BlockType.HomeDecor: return 33;   // never drawn like this (Home/HomeShapes.cs)
                case BlockType.Leaves: return 22;
                case BlockType.LeavesLight: return 23;
                case BlockType.RubberLeaves: return RubberLeavesTile;
                case BlockType.PineNeedles: return 24;
                case BlockType.Lava: return 25;
                case BlockType.Generator: return MachinePanels.Face(0, face);
                case BlockType.ElectricFurnace: return MachinePanels.Face(1, face);
                case BlockType.BlastFurnace: return MachinePanels.Face(2, face);
                case BlockType.SolarPanel: return MachinePanels.Face(3, face);
                case BlockType.CopperWire: return 30;
                case BlockType.InsulatedCopperWire: return 31;
                case BlockType.TransportPipe: return 32;
                case BlockType.Anvil: return AnvilTile;
                case BlockType.Quarry: return face == 2 ? QuarryTile : MachinePanels.Face(5, face);
                case BlockType.ItemPump: return MachinePanels.Face(6, face);
                case BlockType.RuinBrick: return 47;
                case BlockType.Oil: return 48;
                case BlockType.Fire: return 49;
                case BlockType.OilStone: return 50;
                case BlockType.FluidPipe: return FluidPipeTile;
                case BlockType.FluidTank: return face < 2 ? TankTopTile : TankSideTile;
                case BlockType.FluidPump: return face == 2 ? FluidPumpTile : MachinePanels.Face(6, face);
                case BlockType.Planks: return 33;
                case BlockType.CraftingTable: return face == 0 ? 34 : face == 1 ? 33 : 35;
                case BlockType.Crate: return MachinePanels.Face(7, face);
                case BlockType.IronCrate: case BlockType.BronzeCrate: case BlockType.GoldCrate:
                    return CrateTileStart + 2 * (type - BlockType.IronCrate) + (face < 2 ? 0 : 1);
                case BlockType.BatteryBox: return MachinePanels.Face(4, face);
                case BlockType.RubberLog: return face >= 2 ? 38 : 21;
                case BlockType.FlintPebble: return 39;
                case BlockType.IronPebble: return 40;
                case BlockType.StonePebble: return 18;      // soft stone
                case BlockType.RoofSpike: case BlockType.RegularStonePebble: return 3;
                case BlockType.HardStonePebble: return 19;
                case BlockType.Glass: return 41;
                case BlockType.Grinder: return MachinePanels.Face(5, face);
                case BlockType.IndustrialBatteryBox: return PowerFace(0, face);
                case BlockType.Macerator: return PowerFace(1, face);
                case BlockType.IngotSmasher: return PowerFace(2, face);
                case BlockType.IndustrialSolarPanel: return PowerFace(3, face);
                case BlockType.AdvancedIndustrialBatteryBox: return PowerFace(4, face);
                case BlockType.IndustrialElectricFurnace: return PowerFace(5, face);
                case BlockType.AdvancedIndustrialSolarPanel: return PowerFace(6, face);
                case BlockType.GasolineGenerator: return PowerFace(7, face);
                case BlockType.IndustrialMacerator: return PowerFace(8, face);
                case BlockType.GoldCable: return PowerTileStart + 9 * 3 + 2;   // the gold cable's own flat picture
                case BlockType.LargeCraftingTable: return PowerFace(10, face);
                case BlockType.AutoCraftingTable: return PowerFace(11, face);
                case BlockType.Crank: return MachinePanels.Face(0, 1);   // the steel hub (the arm is Machines/CrankView.cs)
                case BlockType.TreeTapBlock: return 43;
                case BlockType.Torch: return 44;
                case BlockType.Lantern: return 45;
                case BlockType.SaplingOak: return 22;       // drawn as a small leafy box (leaf tiles)
                case BlockType.SaplingPine: return 24;
                case BlockType.SaplingRubber: return 23;
                case BlockType.MarblePillar: return StoneTileStart + (face < 2 ? 4 : 3);
                case BlockType.ChiseledMarble: return StoneTileStart + 5;
                case BlockType.Sandstone: return StoneTileStart + (face < 2 ? 7 : 6);
                case BlockType.SmoothSandstone: return StoneTileStart + 8;
                case BlockType.SandstoneBricks: return StoneTileStart + 9;
                case BlockType.ChiseledSandstone: return StoneTileStart + (face < 2 ? 8 : 10);
                case BlockType.Marble:
                case BlockType.PolishedMarble:
                case BlockType.MarbleBricks: return StoneTileStart + (type - BlockType.Marble);
                case BlockType.BerryBush: return BerryBushTile;
                case BlockType.RubyOre: return RubyOreTile;
                case BlockType.BerryBushPicked: return 22;   // plain leaves
                case BlockType.LooseStick: return 20;        // log bark
                case BlockType.Ice: return BiomeTileStart;
                case BlockType.Basalt: return BiomeTileStart + 1;
                case BlockType.PolishedBasalt: return BiomeTileStart + 2;
                case BlockType.BasaltBricks: return BiomeTileStart + 3;
                case BlockType.Cactus: return face < 2 ? BiomeTileStart + 5 : BiomeTileStart + 4;
                case BlockType.TallGrass: return 0;          // grass top
                case BlockType.Flower: case BlockType.Wildflowers: return BiomeTileStart + 6;
                case BlockType.Reeds: return 0;
                case BlockType.CaveMushroom: return CropTileStart + (int)CropKind.Onion;   // a golden skin and a cream stem (Farming/FarmArt.cs)
                case BlockType.MossyRock: return face == 1 ? 18 : ForestTile + (face == 0 ? 1 : 2);
                case BlockType.DeadTrunk: return ForestTile + (face < 2 ? 5 : 3);
                case BlockType.FallenLogX: return ForestTile + (face == 3 ? 5 : 4);
                case BlockType.FallenLogZ: return ForestTile + (face == 2 ? 5 : face < 2 ? 3 : 4);
                case BlockType.CoalOreT2: case BlockType.IronOreT2: case BlockType.CopperOreT2:
                case BlockType.TinOreT2: case BlockType.RubyOreT2: return Tier2TileStart + (type - BlockType.CoalOreT2);
                case BlockType.BauxiteOre: return BauxiteTile;
                case BlockType.SapphireOre: return SapphireTile;
                case BlockType.Voltite: return VoltiteTile;
                case BlockType.Beacon: case BlockType.BeaconLit: return BeaconTile;
                case BlockType.GroundPump: return face == 0 ? PumpTopTile : MachinePanels.Face(6, face);
                case BlockType.PumpPipe: return face < 2 ? PumpPipeEndTile : PumpPipeTile;
                case BlockType.Refinery: return face == 2 ? RefineryTile : MachinePanels.Face(5, face);
                case BlockType.RubberExtractor: return face == 2 ? ExtractorTile : MachinePanels.Face(5, face);
                case BlockType.AutoTreeTap: return AutoTapTile;
                case BlockType.LiquidRubber: return LiquidRubberTile;
                case BlockType.ChunkTotem: return face == 2 ? TotemTile : MachinePanels.Face(5, face);
                case BlockType.GridMonitor: return face == 1 ? MachinePanels.Face(0, 1) : MonitorTileStart + (face == 0 ? 0 : face == 3 ? 1 : 2);
                case BlockType.TilledSoil: return face == 0 ? SoilTile : face == 1 ? 2 : SoilTile + 1;
                case BlockType.AutoFarm: case BlockType.IndustrialAutoFarm: case BlockType.AdvancedAutoFarm:
                    return face == 1 ? MachinePanels.Face(0, 1) : AutoFarmTileStart + 3 * (type - BlockType.AutoFarm) + (face == 0 ? 0 : face == 3 ? 1 : 2);
                case BlockType.ValvePipe: return PipeTileStart;
                case BlockType.SortingPipe: return PipeTileStart + 1;
                case BlockType.GoldPipe: return PipeTileStart + 2;
                case BlockType.TeleportPipe: return PipeTileStart + 3;
                case BlockType.TeleportCable: return PipeTileStart + 4;
                case BlockType.Windmill:
                    return face == 1 ? MachinePanels.Face(0, 1) : WindmillTileStart + (face == 0 ? 0 : face == 3 ? 1 : 2);
                case BlockType.ChargingTable: case BlockType.IndustrialChargingTable: case BlockType.AdvancedChargingTable:
                    return face == 1 ? MachinePanels.Face(0, 1) : ChargerTileStart + 2 * (type - BlockType.ChargingTable) + (face == 0 ? 0 : 1);
                case BlockType.AdvancedQuarry:
                    return face == 1 ? MachinePanels.Face(0, 1) : AdvancedQuarryTileStart + (face == 0 ? 0 : face == 3 ? 1 : 2);
                case BlockType.TitaniumOre: return TitaniumTile;
                case BlockType.DiamondOre: return DiamondTile;
                case BlockType.TitaniumFurnace: case BlockType.TitaniumMacerator: case BlockType.TitaniumSmasher: case BlockType.TitaniumBatteryBox:
                case BlockType.TitaniumSolarPanel: case BlockType.TitaniumGenerator: case BlockType.TitaniumRefinery: case BlockType.TitaniumExtractor:
                    return face == 1 ? MachinePanels.Face(0, 1) : TitaniumTileStart + 3 * (type - BlockType.TitaniumFurnace) + (face == 0 ? 0 : face == 3 ? 1 : 2);
                case BlockType.TitaniumChargingTable: return face == 1 ? MachinePanels.Face(0, 1) : TitaniumChargerTile + (face == 0 ? 0 : 1);
                case BlockType.TitaniumCable: return TitaniumCableTile;
                case BlockType.TitaniumCrate: return TitaniumCrateTile + (face < 2 ? 0 : 1);
                case BlockType.FortStone: return KingdomTile;
                case BlockType.FortPlate: return KingdomTile + 1;
                case BlockType.FortBanner: case BlockType.FortPennant: return KingdomTile + 2;
                case BlockType.FortBone: case BlockType.FortIvory: return KingdomTile + 8;
                case BlockType.FortSpike: return KingdomTile + 9;
                case BlockType.DwarfStone: return KingdomTile + 3;
                case BlockType.DwarfRune: return KingdomTile + (face < 2 ? 3 : 4);
                case BlockType.DwarfCracked: return KingdomTile + 5;
                case BlockType.DwarfLamp: return KingdomTile + 6;
                case BlockType.GoblinTotem: return KingdomTile + 7;
                case BlockType.LithiumOre: case BlockType.SilverOre: case BlockType.TungstenOre: case BlockType.PlatinumOre: case BlockType.LuniteOre: case BlockType.HeliumOre: case BlockType.IridiumOre:
                    return DeepTile + (type - BlockType.LithiumOre);
                case BlockType.JungleMoss: return face == 0 ? DeepTile + 7 : 19;
                case BlockType.JungleLog: return DeepTile + (face < 2 ? 9 : 8);
                case BlockType.JungleLeaves: case BlockType.JungleVine: return DeepTile + 10;
                case BlockType.JungleFern: return DeepTile + 11;
                case BlockType.HugeCraftingTable: case BlockType.AutoCraftingTable4: case BlockType.AutoCraftingTable5: case BlockType.ResearchTable:
                case BlockType.ServerRack: case BlockType.ArmorWorkbench: case BlockType.TitaniumQuarry:
                    return face == 1 ? MachinePanels.Face(0, 1) : DeepMachineTile + 3 * (type - BlockType.HugeCraftingTable) + (face == 0 ? 0 : face == 3 ? 1 : 2);
                case BlockType.UraniumReactor: return face == 1 ? MachinePanels.Face(0, 1) : ReactorTile + (face == 0 ? 0 : face == 3 ? 1 : 2);
                case BlockType.MoonDust: return MoonTileStart;
                case BlockType.MoonRock: return MoonTileStart + 1;
                case BlockType.RocketPad: return face < 2 ? MoonTileStart + 2 : MoonTileStart + 3;
                case BlockType.Rocket: case BlockType.RocketHull: return MoonTileStart + 3;   // never drawn: the model is Rocket/RocketView.cs
                default:
                    if (Crops.IsCrop(type)) return CropTileStart + (int)Crops.Kind(type);
                    return IsWoodPiece(type) ? 33 : 3;  // doors, fences, gates and roofs are planks
            }
        }

        /// <summary>True for blocks you collide with and stand on. Air and water are not solid.</summary>
        public static bool IsSolid(BlockType type) => type != BlockType.Air && type != BlockType.HomeDecor && !IsFlag(type) && !IsLiquid(type) && type != BlockType.Fire && !IsPebble(type) && !IsSmallBox(type) && !IsCable(type) && !IsOpenWoodPiece(type) && type != BlockType.RoofSpike;

        /// <summary>Thin cables and pipes: drawn as a small core with arms to what they join, walked through, don't hide neighbours.</summary>
        public static bool IsCable(BlockType type) => type == BlockType.CopperWire || type == BlockType.InsulatedCopperWire || type == BlockType.GoldCable || type == BlockType.TitaniumCable || type == BlockType.TeleportCable || IsPipe(type);

        /// <summary>See-through item and fluid pipes (drawn in the transparent pass).</summary>
        public static bool IsPipe(BlockType type) => IsItemPipe(type) || type == BlockType.FluidPipe;

        /// <summary>The item pipes: the plain one and the four new kinds (Machines/PipeKinds.cs). Items travel through all of them.</summary>
        public static bool IsItemPipe(BlockType type) => type == BlockType.TransportPipe || type == BlockType.ValvePipe || type == BlockType.SortingPipe ||
            type == BlockType.GoldPipe || type == BlockType.TeleportPipe;

        /// <summary>Drawn as a see-through frame: every pipe, and the teleport power cable.</summary>
        public static bool IsFramePipe(BlockType type) => IsPipe(type) || type == BlockType.TeleportCable;

        /// <summary>True for blocks that hide the faces behind them. Water is see-through.</summary>
        public static bool IsOpaque(BlockType type) => type != BlockType.Air && type != BlockType.HomeShape && type != BlockType.HomeDecor && type != BlockType.Water && type != BlockType.Glass && type != BlockType.Fire && type != BlockType.FluidTank && type != BlockType.Anvil && !Rockets.IsRocket(type) && !IsPebble(type) && !IsSmallBox(type) && !IsCable(type) && !IsWoodPiece(type) && !HalfBlocks.IsHalf(type) && type != BlockType.RoofSpike && !IsFortShape(type);

        /// <summary>The goblins' flags: cloth, you walk through it, and look and dig past it.</summary>
        public static bool IsFlag(BlockType type) => type == BlockType.FortBanner || type == BlockType.FortPennant;
        /// <summary>Everything Kingdom/ChunkMesherFort.cs draws: flags, horns, teeth and spikes.</summary>
        public static bool IsFortShape(BlockType type) => IsFlag(type) || type == BlockType.FortBone || type == BlockType.FortSpike;

        /// <summary>Small things lying on the ground: drawn as a little flat stone (or a stick), walked through, picked up by hand.</summary>
        public static bool IsPebble(BlockType type) => type == BlockType.FlintPebble || type == BlockType.IronPebble || type == BlockType.LooseStick || IsStonePebble(type);

        /// <summary>A small stone on the ground, of any of the three stones.</summary>
        public static bool IsStonePebble(BlockType type) => type == BlockType.StonePebble || type == BlockType.RegularStonePebble || type == BlockType.HardStonePebble;

        /// <summary>Small fittings drawn as a little box (a tree tap): not solid, don't hide neighbours.</summary>
        public static bool IsSmallBox(BlockType type) => type == BlockType.TreeTapBlock || type == BlockType.AutoTreeTap || IsLight(type) || IsSapling(type) || IsBerryBush(type) || IsPlant(type) || type == BlockType.Crank || IsBeacon(type);

        /// <summary>A beacon, with or without its red line showing.</summary>
        public static bool IsBeacon(BlockType type) => type == BlockType.Beacon || type == BlockType.BeaconLit;

        /// <summary>Tall grass, flowers and crops: drawn as blades and a stem (ChunkMesherPlants.cs, Farming/ChunkMesherCrops.cs), walked through, broken at a touch.</summary>
        public static bool IsPlant(BlockType type) => type == BlockType.TallGrass || type == BlockType.Flower ||
            type == BlockType.Reeds || type == BlockType.Wildflowers || type == BlockType.CaveMushroom || type == BlockType.JungleVine || type == BlockType.JungleFern || Crops.IsCrop(type);

        /// <summary>A berry bush, ripe or picked clean.</summary>
        public static bool IsBerryBush(BlockType type) => type == BlockType.BerryBush || type == BlockType.BerryBushPicked;

        /// <summary>Doors, fences, gates and roofs: wooden shapes that are not whole blocks (they never hide their neighbours).</summary>
        public static bool IsWoodPiece(BlockType type) => type >= BlockType.WoodDoor && type <= BlockType.WoodRoofWest;
        public static bool IsDoor(BlockType type) => type >= BlockType.WoodDoor && type <= BlockType.WoodDoorOpenTop;
        public static bool IsDoorTop(BlockType type) => type == BlockType.WoodDoorTop || type == BlockType.WoodDoorOpenTop;
        public static bool IsGate(BlockType type) => type == BlockType.WoodGate || type == BlockType.WoodGateOpen;
        public static bool IsRoof(BlockType type) => type >= BlockType.WoodRoof && type <= BlockType.WoodRoofWest;
        /// <summary>An open door or gate: you walk through it.</summary>
        public static bool IsOpenWoodPiece(BlockType type) => type == BlockType.WoodDoorOpen || type == BlockType.WoodDoorOpenTop || type == BlockType.WoodGateOpen;

        /// <summary>What a right click turns a door half or gate into (open &lt;-&gt; closed), or Air if it doesn't open.</summary>
        public static BlockType Toggled(BlockType type)
        {
            switch (type)
            {
                case BlockType.WoodDoor: return BlockType.WoodDoorOpen;
                case BlockType.WoodDoorTop: return BlockType.WoodDoorOpenTop;
                case BlockType.WoodDoorOpen: return BlockType.WoodDoor;
                case BlockType.WoodDoorOpenTop: return BlockType.WoodDoorTop;
                case BlockType.WoodGate: return BlockType.WoodGateOpen;
                case BlockType.WoodGateOpen: return BlockType.WoodGate;
                default: return BlockType.Air;
            }
        }

        /// <summary>Which way a roof piece rises: 0 = +z, 1 = +x, 2 = -z, 3 = -x.</summary>
        public static int RoofFacing(BlockType type) => type - BlockType.WoodRoof;

        /// <summary>Young trees you plant: a small box on the ground that grows into a tree after a while.</summary>
        public static bool IsSapling(BlockType type) => type == BlockType.SaplingOak || type == BlockType.SaplingPine || type == BlockType.SaplingRubber;

        /// <summary>Placed light sources (they also glow on their own and give off light to the blocks around).</summary>
        public static bool IsLight(BlockType type) => type == BlockType.Torch || type == BlockType.Lantern;

        /// <summary>Blocks you can target with the mouse (break, open). Pebbles count; air and liquids do not.</summary>
        public static bool IsTargetable(BlockType type) => type != BlockType.Air && !IsLiquid(type) && type != BlockType.Fire && !IsFlag(type);

        public static bool IsLog(BlockType type) => type == BlockType.Log || type == BlockType.RubberLog || type == BlockType.PineLog || type == BlockType.JungleLog;
        public static bool IsLeaves(BlockType type) => type == BlockType.Leaves || type == BlockType.LeavesLight || type == BlockType.PineNeedles || type == BlockType.JungleLeaves || type == BlockType.RubberLeaves;
        /// <summary>Any ore block, normal or rich.</summary>
        public static bool IsOre(BlockType type) => (type >= BlockType.CoalOre && type <= BlockType.UraniumOre) || IsRichOre(type) || type == BlockType.RubyOre ||
                                                    (type >= BlockType.CoalOreT2 && type <= BlockType.SapphireOre) || type == BlockType.Voltite || type == BlockType.LithiumOre || Titanium.IsOre(type);

        /// <summary>The tier 1 ore a tier 2 variant stands for (coal ore in regular stone -> coal ore), for drops. Anything else as it is.</summary>
        public static BlockType Tier1Of(BlockType type)
        {
            switch (type)
            {
                case BlockType.CoalOreT2: return BlockType.CoalOre;
                case BlockType.IronOreT2: return BlockType.IronOre;
                case BlockType.CopperOreT2: return BlockType.CopperOre;
                case BlockType.TinOreT2: return BlockType.TinOre;
                case BlockType.RubyOreT2: return BlockType.RubyOre;
                default: return type;
            }
        }

        /// <summary>
        /// Regular (tier 2) stone and everything in it: stone, oil-stained stone and the tier 2 ores. Tier 1 tools dig
        /// these Tier2Settings.Tier1ToolSlowdown times slower than the soft stone and ores of tier 1 (Items/Mining.cs).
        /// </summary>
        public static bool IsTier2Rock(BlockType type)
        {
            type = BaseOre(type);
            return type == BlockType.Stone || type == BlockType.StoneHalf || type == BlockType.RoofSpike || type == BlockType.OilStone || type == BlockType.ZincOre || type == BlockType.NickelOre ||
                   type == BlockType.GoldOre || type == BlockType.LithiumOre || (type >= BlockType.CoalOreT2 && type <= BlockType.SapphireOre) ||
                   type == BlockType.Voltite;   // it lies in regular stone, but no tool digs it (Items/Mining.cs)
        }

        /// <summary>The one-per-vein rich ore blocks.</summary>
        public static bool IsRichOre(BlockType type) => type >= BlockType.RichCoalOre && type <= BlockType.RichUraniumOre;

        const int RichOffset = BlockType.RichCoalOre - BlockType.CoalOre;

        /// <summary>Rich iron ore -> iron ore. Anything else is returned as it is.</summary>
        public static BlockType BaseOre(BlockType type) => IsRichOre(type) ? (BlockType)(type - RichOffset) : type;

        /// <summary>Iron ore -> rich iron ore. Not an ore: returned as it is.</summary>
        public static BlockType RichOf(BlockType type) => type >= BlockType.CoalOre && type <= BlockType.UraniumOre ? (BlockType)(type + RichOffset) : type;

        public static bool IsLiquid(BlockType type) => type == BlockType.Water || type == BlockType.Lava || type == BlockType.Oil;

        /// <summary>Blocks that light themselves: drawn at full brightness even deep in a dark cave.</summary>
        public static bool Glows(BlockType type) => type == BlockType.Lava || type == BlockType.Fire || IsLight(type) || IsBeacon(type) || type == BlockType.DwarfLamp ||
                                                    type == BlockType.Voltite;   // seen from far in a dark tunnel (Tier3/VoltiteGlow.cs adds its faint light)

        /// <summary>Marble, sandstone, basalt and everything cut from them.</summary>
        public static bool IsBuildingStone(BlockType type) => (type >= BlockType.Marble && type <= BlockType.ChiseledSandstone) || IsBasalt(type);

        /// <summary>Basalt and its cut forms (polished, bricks).</summary>
        public static bool IsBasalt(BlockType type) => type >= BlockType.Basalt && type <= BlockType.BasaltBricks;

        /// <summary>What a chisel turns this block into (cycling through its family), or Air if it cannot be carved.</summary>
        public static BlockType NextCarving(BlockType type)
        {
            if (type >= BlockType.Marble && type <= BlockType.ChiseledMarble)
                return type == BlockType.ChiseledMarble ? BlockType.Marble : type + 1;
            if (type >= BlockType.Sandstone && type <= BlockType.ChiseledSandstone)
                return type == BlockType.ChiseledSandstone ? BlockType.Sandstone : type + 1;
            if (IsBasalt(type))
                return type == BlockType.BasaltBricks ? BlockType.Basalt : type + 1;
            return BlockType.Air;
        }
    }
}
