namespace Autonomia
{
    /// <summary>How one liquid behaves. See LiquidSettings for the values.</summary>
    public sealed class LiquidKind
    {
        public BlockType Block;
        /// <summary>Game ticks between two updates of a flowing block (20 game ticks = 1 second).</summary>
        public int TickDelay;
        /// <summary>How many blocks it runs sideways from a source on flat ground (1-7).</summary>
        public int Spread;
        /// <summary>Two sources next to each other turn a flowing block between them into a new source.</summary>
        public bool InfiniteSources;
        /// <summary>Catches fire when it touches fire, lava or a torch.</summary>
        public bool Flammable;
        /// <summary>Player walking speed while inside it (1 = normal).</summary>
        public float PlayerSpeed;
        /// <summary>Half hearts lost per second while the player is inside it.</summary>
        public float PlayerDamagePerSecond;
    }

    /// <summary>
    /// Every number for liquids, fire and oil generation, in one place.
    /// Liquid levels: 0 is a source, 1..Spread is flowing (higher = further from the source = lower).
    /// </summary>
    public static class LiquidSettings
    {
        // ---- the simulation --------------------------------------------------------------------
        /// <summary>Game ticks per second (like Minecraft).</summary>
        public const int TicksPerSecond = 20;
        /// <summary>At most this many liquid block updates per frame; the rest wait for the next frame.</summary>
        public static int MaxUpdatesPerFrame = 400;
        /// <summary>How far (in blocks) a flowing liquid looks for a drop to run towards.</summary>
        public const int DropSearch = 4;

        public static readonly LiquidKind Water = new LiquidKind
        {
            Block = BlockType.Water, TickDelay = 5, Spread = 7, InfiniteSources = true,
            Flammable = false, PlayerSpeed = 0.55f, PlayerDamagePerSecond = 0f,
        };

        public static readonly LiquidKind Oil = new LiquidKind
        {
            Block = BlockType.Oil, TickDelay = 15, Spread = 7, InfiniteSources = false,
            Flammable = true, PlayerSpeed = 0.3f, PlayerDamagePerSecond = 0f,
        };

        public static readonly LiquidKind Lava = new LiquidKind
        {
            Block = BlockType.Lava, TickDelay = 30, Spread = 4, InfiniteSources = false,
            Flammable = false, PlayerSpeed = 0.3f, PlayerDamagePerSecond = 6f,   // ten hearts without armor last three seconds (Oliver, 23 Dec 2026)
        };

        public static LiquidKind For(BlockType b) =>
            b == BlockType.Water ? Water : b == BlockType.Oil ? Oil : b == BlockType.Lava ? Lava : null;

        // ---- fire ------------------------------------------------------------------------------
        /// <summary>Game ticks a fire burns before it goes out (a random amount between the two).</summary>
        public const int FireMinTicks = 60, FireMaxTicks = 120;
        /// <summary>Game ticks before oil next to a fire catches.</summary>
        public const int IgniteDelay = 10;
        /// <summary>Half hearts lost per second standing in fire.</summary>
        public const float FireDamagePerSecond = 2f;

        // ---- oil generation (World/OilPools.cs) -------------------------------------------------
        /// <summary>The world is cut into square cells this many blocks wide; each may hold one pool.</summary>
        public const int PoolCell = 48;
        /// <summary>Chance that a cell holds a pool, per stone layer (the cell picks at most one layer).</summary>
        public static float PoolChanceRegular = 0.55f, PoolChanceSoft = 0.006f, PoolChanceHard = 0.006f;
        /// <summary>Size of a pool in oil blocks, and its thickness in the middle.</summary>
        public static int PoolMinVolume = 40, PoolMaxVolume = 200;
        public static int PoolMinThickness = 2, PoolMaxThickness = 4;
        /// <summary>Chance that a pool leaks up to the surface as a small spring (only on flat dry ground).</summary>
        public static float SpringChance = 0.5f;
        /// <summary>Oil-stained stone in the rock around bigger pools, so explorers can find them.</summary>
        public static bool Seeps = true;
        public static int SeepMinVolume = 90, SeepPatches = 10, SeepReach = 7;
    }
}
