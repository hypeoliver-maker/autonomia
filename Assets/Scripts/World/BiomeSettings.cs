namespace Autonomia
{
    /// <summary>The biomes. Only ever add new ones at the end: the number is used in the settings arrays below.</summary>
    public enum Biome : byte { Plains, OakForest, SpruceForest, Snow, Desert, Stonelands, Hills, Mountains }

    /// <summary>
    /// Every number and block list of the biomes, in one place (World/Biomes.cs uses them). New worlds, and parts
    /// of a world you haven't visited yet, use the new numbers. Check the result with the menu
    /// Autonomia > Biome map (a coloured picture of the whole world plus the share of each biome).
    ///
    /// How the map is made: the world is cut into square cells of about CellSize blocks, each with a centre
    /// somewhere inside it. Every column belongs to the nearest centre (measured on wobbly, noise-bent
    /// coordinates, so borders curve instead of running straight). A cell's biome comes from how far north its
    /// centre is (cold north, hot south) plus a roll on the weights of its band. Neighbouring cells with the
    /// same biome join up, so a biome patch is one to a few cells: about 600 to 2000 blocks across.
    /// North is +z (the top of the map). The world is 10000 x 10000 blocks.
    /// </summary>
    public static class BiomeSettings
    {
        // ---- size ---------------------------------------------------------------------------------
        /// <summary>Side of a biome cell in blocks: the smallest normal biome patch is about this big.</summary>
        public static int CellSize = 620;
        /// <summary>How far a cell's centre may sit from the middle of its cell (0 = a perfect grid, 1 = anywhere).</summary>
        public static float CellJitter = 0.8f;
        /// <summary>How far (blocks) borders wobble, and how big the wobbles are.</summary>
        public static float BorderWarp = 120f, BorderWarpScale = 340f;
        /// <summary>How wide (blocks) the terrain blends from one biome's shape into the next.</summary>
        public static float BlendWidth = 45f;
        /// <summary>Stonelands are the rarest and the smallest: their cells only reach this share as far as a normal cell.</summary>
        public static float StonelandsReach = 0.5f;

        // ---- where (north = 1, south = 0) -----------------------------------------------------------
        /// <summary>A cell is desert below DesertTo, spruce forest from SpruceFrom and snow from SnowFrom (share of the way north).</summary>
        public static float DesertTo = 0.18f, SpruceFrom = 0.68f, SnowFrom = 0.835f;
        /// <summary>Each cell's own shift of those lines, so the bands are not straight.</summary>
        public static float BandWobble = 0.035f;

        // ---- how often (weights inside a band) ------------------------------------------------------
        /// <summary>The middle band. Stonelands get few cells and, with StonelandsReach, little ground: the rarest biome.</summary>
        public static int PlainsWeight = 40, OakForestWeight = 31, HillsWeight = 14, MountainsWeight = 11, StonelandsWeight = 4;
        /// <summary>The spruce band, south of the snow: mostly spruce forest, now and then hills or mountains.</summary>
        public static int SpruceWeight = 80, SpruceHillsWeight = 12, SpruceMountainsWeight = 8;
        /// <summary>The cell at the middle of the world (where you start) is always this biome.</summary>
        public static Biome SpawnBiome = Biome.Plains;
        /// <summary>
        /// A gentle start (Oliver): no mountains or stonelands in the cells whose centre lies within this many cells of the
        /// start cell's centre. Mountains there become oak forest (wood close by), stonelands become plains.
        /// </summary>
        public static float GentleStartCells = 1.6f;

        // ---- blocks (index = (int)Biome: Plains, OakForest, SpruceForest, Snow, Desert, Stonelands, Hills, Mountains)
        /// <summary>The top block on dry land. Below it: Under, Depth blocks deep, then the normal stone layers.</summary>
        public static readonly BlockType[] Surface =
            { BlockType.Grass, BlockType.Grass, BlockType.Grass, BlockType.Snow, BlockType.Sand, BlockType.SoftStone, BlockType.Grass, BlockType.Grass };
        public static readonly BlockType[] Under =
            { BlockType.Dirt, BlockType.Dirt, BlockType.Dirt, BlockType.Dirt, BlockType.Sand, BlockType.SoftStone, BlockType.Dirt, BlockType.Dirt };
        public static readonly int[] UnderDepth = { 3, 3, 3, 3, 3, 3, 3, 3 };

        // ---- shape of the land ------------------------------------------------------------------------
        /// <summary>Up-and-down of the ground in blocks (the old plains were 3, the old full hills 23).</summary>
        public static readonly float[] Rolling = { 3f, 6f, 8f, 6f, 5f, 9f, 23f, 12f };
        /// <summary>0 = no ridges, 1 = full mountain ranges (up to about 50 blocks above the land).</summary>
        public static readonly float[] MountainAmount = { 0f, 0f, 0f, 0f, 0f, 0.15f, 0f, 1f };
        /// <summary>Mountains and hills: bare stone instead of grass above this height (y). Snow still caps peaks above 586.</summary>
        public static int PeakStone = 574;

        // ---- trees: chance that an 8 x 8 cell holds a tree (rubber tree groves are separate and the same everywhere)
        public static readonly float[] TreeChance = { 0.06f, 0.8f, 0.8f, 0.035f, 0f, 0f, 0.12f, 0f };
        /// <summary>True: spruce. False: oak (mountains and hills switch to spruce high up).</summary>
        public static readonly bool[] Spruce = { false, false, true, true, false, false, false, false };

        // ---- snow -------------------------------------------------------------------------------------------
        /// <summary>Share of snow ground that is frozen into ice patches (0..1), and how big a patch is (blocks).</summary>
        public static float IcePatches = 0.08f, IcePatchScale = 26f;
        /// <summary>Water in the snow biome freezes over (the top water block becomes ice).</summary>
        public static bool FreezeWater = true;
        /// <summary>Chance a snow cell holds a volcano, its radius and height (blocks), and its crater.</summary>
        public static float VolcanoChance = 0.6f;
        public static int VolcanoRadiusMin = 42, VolcanoRadiusMax = 70, VolcanoHeightMin = 60, VolcanoHeightMax = 95;
        public static float CraterShare = 0.28f, CraterDepthShare = 0.35f;
        /// <summary>The cone is basalt; this many basalt blocks go below the old ground too.</summary>
        public static int BasaltRoots = 2;

        // ---- desert --------------------------------------------------------------------------------------------
        /// <summary>Chance per sand column of a cactus (1 to CactusHeight blocks tall, never touching another).</summary>
        public static float CactusChance = 0.006f;
        public static int CactusHeight = 3;
        /// <summary>Surface oil springs: at most one per OilCell x OilCell square, with this chance, radius 2-4.</summary>
        public static int OilCell = 52;
        public static float OilChance = 0.5f;

        // ---- plains -----------------------------------------------------------------------------------------------
        /// <summary>Chance per grass column of tall grass and of a flower (berry bushes come from Nature/Forage.cs).</summary>
        public static float TallGrassChance = 0.14f, FlowerChance = 0.012f;

        // ---- stonelands ---------------------------------------------------------------------------------------
        /// <summary>Chance per stone column of an ore outcrop sticking out of the ground (2-4 blocks).</summary>
        public static float OutcropChance = 0.012f;
        // The stonelands of 24 Dec 2026 (Oliver: a plain of pure stone, boring on purpose, rarer than the mountains; ores show on the surface, no wood,
        // no grass, no water, but lava lakes). Only in land nobody had seen by then: there the old, small ones grow into these.
        /// <summary>Chance that a plains or oak forest cell is stonelands instead, how far such a cell reaches, and how much its ground rolls.</summary>
        public static float BareChance = 0.05f, BareReach = 0.8f, BareRolling = 4.5f;
        /// <summary>Ore patches lying level with the ground: at most one per square of this many blocks, with this chance and radius.</summary>
        public static int PatchCell = 24;
        public static float PatchChance = 0.45f, PatchRadiusMin = 1.4f, PatchRadiusMax = 2.9f;
        public static readonly BlockType[] PatchOres = { BlockType.CoalOre, BlockType.CopperOre, BlockType.IronOre, BlockType.TinOre };
        public static readonly int[] PatchWeights = { 4, 3, 3, 2 };
        /// <summary>Lava lakes: at most one per square of this many blocks, with this chance, radius (blocks) and depth.</summary>
        public static int LavaLakeCell = 96;
        public static float LavaLakeChance = 0.6f;
        public static int LavaLakeRadiusMin = 5, LavaLakeRadiusMax = 11, LavaLakeDepth = 3;

        // ---- water lakes under the ground, tier 1 (World/WaterLakes.cs) -----------------------------------------
        /// <summary>At most one per square of this many blocks, with this chance: about one in a 340 x 340 block area.</summary>
        public static int WaterLakeCell = 240;
        public static float WaterLakeChance = 0.5f, WaterLakeRadiusMin = 14f, WaterLakeRadiusMax = 20f;
        /// <summary>The ores that stick out (weights). Never tin or cobaltine: those are found only by strip mining.</summary>
        public static readonly BlockType[] OutcropOres = { BlockType.IronOre, BlockType.CoalOre, BlockType.CopperOre };
        public static readonly int[] OutcropWeights = { 4, 4, 3 };

        /// <summary>Colours for the biome map (menu Autonomia > Biome map) and the in-game map.</summary>
        public static readonly UnityEngine.Color32[] MapColour =
        {
            new UnityEngine.Color32(150, 200, 90, 255),   // plains
            new UnityEngine.Color32(40, 120, 40, 255),    // oak forest
            new UnityEngine.Color32(30, 85, 70, 255),     // spruce forest
            new UnityEngine.Color32(240, 245, 255, 255),  // snow
            new UnityEngine.Color32(230, 205, 130, 255),  // desert
            new UnityEngine.Color32(130, 130, 135, 255),  // stonelands
            new UnityEngine.Color32(120, 165, 70, 255),   // hills
            new UnityEngine.Color32(110, 95, 85, 255),    // mountains
        };
    }
}
