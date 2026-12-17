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
    }

    public static class BlockInfo
    {
        public const int TileCount = 20;

        // Atlas tiles: 0 grass top, 1 grass side, 2 dirt, 3 stone, 4 water, 5 sand, 6 clay, 7 snow,
        // 8 coal ore, 9 iron ore, 10 copper ore, 11 tin ore, 12 zinc ore, 13 nickel ore, 14 gold ore,
        // 15 cobaltine ore, 16 uranium ore, 17 clay kiln, 18 soft stone, 19 hard stone.
        // face: 0 = top, 1 = bottom, 2 = side.
        public static int Tile(BlockType type, int face)
        {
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
                case BlockType.ClayKiln: return 17;
                case BlockType.SoftStone: return 18;
                case BlockType.HardStone: return 19;
                default: return 3;
            }
        }

        /// <summary>True for blocks you collide with and stand on. Air and water are not solid.</summary>
        public static bool IsSolid(BlockType type) => type != BlockType.Air && type != BlockType.Water;

        /// <summary>True for blocks that hide the faces behind them. Water is see-through.</summary>
        public static bool IsOpaque(BlockType type) => type != BlockType.Air && type != BlockType.Water;

        public static bool IsLiquid(BlockType type) => type == BlockType.Water;
    }
}
