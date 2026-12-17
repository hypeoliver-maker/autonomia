namespace Autonomia
{
    public enum BlockType : byte
    {
        Air = 0,
        Grass = 1,
        Dirt = 2,
        Stone = 3,
    }

    public static class BlockInfo
    {
        public const int TileCount = 4;

        // Atlas tiles: 0 grass top, 1 grass side, 2 dirt, 3 stone.
        // face: 0 = top, 1 = bottom, 2 = side.
        public static int Tile(BlockType type, int face)
        {
            switch (type)
            {
                case BlockType.Grass: return face == 0 ? 0 : face == 1 ? 2 : 1;
                case BlockType.Dirt: return 2;
                case BlockType.Stone: return 3;
                default: return 3;
            }
        }
    }
}
