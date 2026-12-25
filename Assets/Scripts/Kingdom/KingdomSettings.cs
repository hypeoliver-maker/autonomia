namespace Autonomia
{
    /// <summary>
    /// The goblin fortress, the fallen dwarf kingdom, dwarf gold and the runes (Oliver, 25 Dec 2026): every number in one place.
    /// How hard the new enemies hit is with the others in Combat/CombatSettings.cs.
    /// </summary>
    public static class KingdomSettings
    {
        // ---- where (chunks of 20 blocks; the world has 500 x 500) ------------------------------------------------------
        /// <summary>At most one fortress in every square of this many chunks, and how likely one is. About 80 to 100 in a whole world; the small forts there used to be: about 500.</summary>
        public static int FortressRegion = 40;
        public static float FortressChance = 0.7f;
        /// <summary>At most one kingdom in every square of this many chunks, and only where a mountain is high enough.</summary>
        public static int KingdomRegion = 50;
        public static float KingdomChance = 0.85f;
        /// <summary>Neither stands closer to the middle of the world than this (chunks).</summary>
        public static int FromSpawn = 16;

        // ---- the dwarf kingdom's spiders -------------------------------------------------------------------------------
        /// <summary>How many there are in a kingdom, each on its own, at least this many blocks from the next (Oliver, 25 Dec 2026: more of them).</summary>
        public static int Spiders = 36, SpiderApart = 7;
        /// <summary>A lone hunting spider comes back this long after somebody killed it (seconds), when nobody is near.</summary>
        public static float SpiderBack = 900f;
        /// <summary>They are there from this far, and never appear nearer to anybody than SpiderNear.</summary>
        public static float SpiderFar = 46f, SpiderNear = 13f;

        // ---- dwarf gold ------------------------------------------------------------------------------------------------
        /// <summary>Coins in a crate of a dungeon: how likely, and from how many to how many. Never in the dwarf kingdom.</summary>
        public static float CoinChance = 0.45f, MineCoinChance = 0.4f, TreasureCoinChance = 1f;
        public static int CoinsMin = 1, CoinsMax = 3, TreasureCoinsMin = 4, TreasureCoinsMax = 8;

        // ---- runes: machine upgrades -----------------------------------------------------------------------------------
        public const int RuneSlots = 3;
        /// <summary>Speed rune I, II, III: that much faster, for that much more power.</summary>
        public static float[] SpeedMore = { 0.30f, 0.50f, 0.80f }, SpeedPower = { 0.50f, 0.75f, 1.10f };
        /// <summary>Thrift rune: that much less power. A machine never needs less than LeastPower of what it did.</summary>
        public static float[] ThriftLess = { 0.20f, 0.35f, 0.50f };
        public static float LeastPower = 0.2f;
        /// <summary>Bounty rune: that much more comes out, a little slower, for more power.</summary>
        public static float[] BountyMore = { 0.08f, 0.14f, 0.20f }, BountySlow = { 0.10f, 0.12f, 0.15f }, BountyPower = { 0.25f, 0.40f, 0.60f };
        /// <summary>Storage rune: a battery box holds that much more for each.</summary>
        public static float StorageMore = 0.5f;

        // ---- what the last dwarf takes for them (gold coins) -------------------------------------------------------------
        public static int[] RunePrice = { 5, 12, 26 };
        public static int StoragePrice = 8;
        /// <summary>You trade with him from this near.</summary>
        public static float TradeReach = 5f;

        // ---- the beast master ------------------------------------------------------------------------------------------
        /// <summary>Its wolf is back this long after it fell.</summary>
        public static float WolfBack = 6f;
    }
}
