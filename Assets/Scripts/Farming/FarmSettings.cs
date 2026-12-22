namespace Autonomia
{
    /// <summary>
    /// Every number of the farming update (Oliver, 21 Dec 2026) in one place: where wild crops grow and how rare they are,
    /// how long planted ones take, what a harvest gives, and the three automatic farming blocks.
    /// Arrays are in the order of CropKind: beetroot, kale, onion, beans, wheat.
    /// </summary>
    public static class FarmSettings
    {
        // ---- wild crops (Farming/WildCrops.cs) ----------------------------------------------------------
        /// <summary>The one biome each crop grows wild in (Oliver: onions in the mountains, wheat on the plains).</summary>
        public static readonly Biome[] WildBiome =
            { Biome.Hills, Biome.SpruceForest, Biome.Mountains, Biome.OakForest, Biome.Plains };
        /// <summary>At most one patch per PatchCell x PatchCell blocks of the crop's biome...</summary>
        public const int PatchCell = 88;
        /// <summary>...with this chance. Higher where much of the ground is trees or bare rock and patches get lost.</summary>
        public static readonly float[] PatchChance = { 0.55f, 0.70f, 0.90f, 0.70f, 0.50f };
        /// <summary>Plants in a patch and how far from its middle they stand (blocks).</summary>
        public const int PatchMin = 4, PatchMax = 7, PatchRadius = 3;

        // ---- growing --------------------------------------------------------------------------------------
        /// <summary>Seconds from planting a seed to a ripe crop (a game day is 1500 s). Half of it for each of the two steps.</summary>
        public static readonly float[] GrowSeconds = { 360f, 330f, 280f, 240f, 300f };
        /// <summary>Each plant is up to this much faster or slower, so a field does not change all at once.</summary>
        public const float GrowSpread = 0.15f;

        // ---- harvest --------------------------------------------------------------------------------------
        /// <summary>A ripe crop gives 1 of the crop plus one more with this chance...</summary>
        public static readonly float[] ExtraCropChance = { 0.5f, 0.6f, 0.5f, 0.75f, 0.75f };
        /// <summary>...and 1 seed plus one more with this chance (so a field can grow bigger).</summary>
        public const float ExtraSeedChance = 0.45f;
        /// <summary>Hunger points of eating one (wheat is not eaten raw).</summary>
        public static readonly int[] Food = { 3, 2, 2, 3, 0 };

        /// <summary>Uses of the hoe before it breaks (one per block of ground).</summary>
        public const int HoeDurability = 120;

        // ---- the automatic farming blocks (index 0, 1, 2 = tier 1, 2, 3) -------------------------------------
        /// <summary>How far it reaches from itself, sideways: 4 = a 9 x 9 field. And how far up and down.</summary>
        public static readonly int[] Radius = { 4, 7, 11 };
        public static readonly int[] ReachUp = { 2, 3, 4 };
        /// <summary>Watts while it works, and seconds of full power per crop picked or seed planted.</summary>
        public static readonly float[] Watts = { 500f, 1000f, 2000f };
        public static readonly float[] SecondsPerCrop = { 2f, 1f, 0.4f };
        /// <summary>Slots for the harvest (three rows of 3, 6, 9).</summary>
        public static readonly int[] OutputSlots = { 9, 18, 27 };
        /// <summary>Seeds of each crop it keeps back from the harvest for replanting. More than that goes out with the harvest.</summary>
        public static readonly int[] SeedReserve = { 16, 32, 64 };
        /// <summary>Seconds between two looks around the field while there is nothing to do.</summary>
        public const float LookSeconds = 1f;
    }
}
