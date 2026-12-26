namespace Autonomia
{
    /// <summary>
    /// Every number of the power system and the processing machines, in one place (Oliver's power pass, 19 Dec 2026).
    /// Change them here; the machines, their panels, the recipes and the tests all read them from here.
    /// Watts are real watts, energy is watt-hours (Wh), times are seconds.
    ///
    /// The ladder (Oliver, 26 Dec 2026: "you need the better solar panels, you need the gasoline generator to use the new furnaces").
    /// Every tier is four times the one before it, on both sides, and one generator runs two furnaces of its own tier:
    ///
    ///   tier       generator              furnace            solar at noon (round the clock: under half)    cable that carries it
    ///   1          coal       3 000 W     1 500 W   x 1      150 W, advanced 1 125 W                         copper 4 000 W
    ///   2          gasoline  12 000 W     6 000 W   x 3      industrial 9 900 W                              insulated 16 000 W, gold 64 000 W
    ///   3          turbine   48 000 W    24 000 W   x 8      titanium 31 680 W                               titanium 256 000 W
    ///   3, uranium reactor  160 000 W
    ///
    /// A solar panel is free for ever, so it never beats the generator of its own tier, not even at noon; the titanium panel is well above
    /// the gasoline generator by day and a little above it round the clock (BalanceTests.Power checks all of this). A machine
    /// that gets less than it asks for runs slower, so an old factory keeps going: at the speed its power allows.
    /// </summary>
    public static class PowerSettings
    {
        // ---- generators and electric furnaces ---------------------------------------------------------
        /// <summary>Generator output while it burns fuel. Was 2000 W; +50%.</summary>
        public static float GeneratorW = 3000f;
        /// <summary>Electric furnace draw at full speed.</summary>
        public static float FurnaceW = 1500f;
        /// <summary>
        /// How much faster electric furnaces (the furnaces generators power) smelt than before. 1.5 = 50% faster.
        /// Smelt time = the kiln time for the item x its heat factor x 0.7, divided by this.
        /// </summary>
        public static float FurnaceSpeed = 1.5f;

        // ---- solar ------------------------------------------------------------------------------------
        /// <summary>A solar panel in full sun (less in the morning, the evening and under clouds, nothing at night).</summary>
        public static float SolarW = 150f;
        /// <summary>The industrial solar panel is made from this many solar panels ...</summary>
        public static int IndustrialSolarPanels = 6;
        /// <summary>... and makes this much more than all of them together (1.25 = 25% more).</summary>
        public static float IndustrialSolarBonus = 1.25f;
        public static float IndustrialSolarW => SolarW * IndustrialSolarPanels * IndustrialSolarBonus;

        // ---- batteries --------------------------------------------------------------------------------
        /// <summary>The original battery box capacity, before Oliver's power pass (both boxes below are set from it).</summary>
        public const float OriginalBatteryWh = 1000f;
        /// <summary>Battery box: 33% less than the original 1000 Wh.</summary>
        public static float BatteryWh = OriginalBatteryWh * (1f - 0.33f);
        /// <summary>Industrial battery box: this many times the battery box (Oliver, 21 Dec 2026: 2.5 times; it was 33% more than 1000 Wh).</summary>
        public static float IndustrialBatteryTimes = 2.5f;
        public static float IndustrialBatteryWh = BatteryWh * IndustrialBatteryTimes;
        /// <summary>Advanced industrial battery box: this much more than the industrial battery box (33% more).</summary>
        public static float AdvancedBatteryBonus = 1.33f;
        public static float AdvancedIndustrialBatteryWh = IndustrialBatteryWh * AdvancedBatteryBonus;
        /// <summary>The most a battery box can take in or give out: each kind runs at least one furnace of its tier.</summary>
        public static float BatteryRateW = 4000f;
        public static float IndustrialBatteryRateW = 8000f;
        public static float AdvancedIndustrialBatteryRateW = 16000f;

        // ---- wires ------------------------------------------------------------------------------------
        public static float WireW = 4000f, InsulatedWireW = 16000f;
        /// <summary>Golden power cable: four times the insulated copper wire.</summary>
        public static float GoldWireW = 64000f;

        // ---- power lost in wires (Oliver, 22 Dec 2026) -------------------------------------------------
        /// <summary>
        /// The share of the power each block of wire loses on the way. Copper wastes some, so a long run of it is worth replacing
        /// with golden cable, which hardly wastes any. A machine's loss is the loss of the wires between it and the nearest
        /// generator or battery (Machines/WireLoss.cs). 1% a block: 10 blocks of copper wire lose 10%, 10 of gold cable 0.8%.
        /// </summary>
        public static float CopperLossPerBlock = 0.010f, InsulatedLossPerBlock = 0.006f, GoldLossPerBlock = 0.0008f;
        /// <summary>No network loses more than this much of what it makes, however long its wires are.</summary>
        public static float MaxWireLoss = 0.60f;
        /// <summary>The teleport power cable: as much as golden cable, and no loss between its two ends.</summary>
        public static float TeleportCableW = 64000f;

        // ---- crank and grinder (no power: turned by hand) ---------------------------------------------
        /// <summary>Right clicks for one full turn (360 degrees) of the crank: each click turns it 360 / this.</summary>
        public static int CrankClicksPerTurn = 5;
        /// <summary>Full crank turns to grind one ingot into dust.</summary>
        public static int GrinderTurnsPerItem = 1;
        /// <summary>Dust from one ingot (or one coal) in the grinder.</summary>
        public static int GrinderDust = 1;

        // ---- macerator --------------------------------------------------------------------------------
        public static float MaceratorW = 1000f;
        /// <summary>Seconds per ore at full power: slow on purpose (an electric furnace takes about 3 s for iron).</summary>
        public static float MaceratorSeconds = 20f;
        /// <summary>Dust from one ore.</summary>
        public static int MaceratorDust = 2;

        // ---- ingot smasher ----------------------------------------------------------------------------
        public static float SmasherW = 1000f;
        public static float SmasherSeconds = 6f;
        /// <summary>Plates from one ingot (the anvil also makes one plate from one ingot).</summary>
        public static int SmasherPlates = 1;

        // ---- recipe amounts ---------------------------------------------------------------------------
        public static int BronzeDustMade = 1;         // 1 tin dust + 1 copper dust
        public static int RefinedIronDustMade = 1;    // 1 coal dust + 1 iron dust
        public static int ThinCarbonPlatingMade = 1;  // 2 coal dust
        public static int CrankMade = 1;              // 2 sticks + 2 iron plates
        public static int IndustrialCircuitMade = 1;
        public static int BronzeCasingMade = 1;       // 8 bronze plates
        public static int GoldCableMade = 6;          // 3 gold ingots and 3 rubber
    }
}
