namespace Autonomia
{
    /// <summary>
    /// Industrial tier 2 numbers (Oliver, 21 Dec 2026), in one place: the industrial machines, the gasoline generator and
    /// the refinery. Change them here; the machines, panels, recipes and tests read them from here.
    /// The battery sizes and the golden power cable are in Machines/PowerSettings.cs with the other power numbers.
    /// </summary>
    public static class IndustrialSettings
    {
        // ---- industrial machines: twice the power cost of the plain machine ---------------------------
        /// <summary>An industrial machine draws this many times what the plain machine draws.</summary>
        public static float PowerCostFactor = 2f;
        /// <summary>... and works this many times faster, so one item costs about the same energy but takes half the time.</summary>
        public static float SpeedFactor = 2f;

        public static float IndustrialFurnaceW => PowerSettings.FurnaceW * PowerCostFactor;

        public static float IndustrialMaceratorW => PowerSettings.MaceratorW * PowerCostFactor;
        public static float IndustrialMaceratorSeconds => PowerSettings.MaceratorSeconds / SpeedFactor;
        /// <summary>Dust from one ore (the same as the macerator).</summary>
        public static int IndustrialMaceratorDust => PowerSettings.MaceratorDust;

        // ---- solar ------------------------------------------------------------------------------------
        /// <summary>The advanced industrial solar panel is made from this many industrial solar panels ...</summary>
        public static int AdvancedSolarPanels = 4;
        /// <summary>... and makes this much more than all of them together (1.25 = 25% more).</summary>
        public static float AdvancedSolarBonus = 1.25f;
        public static float AdvancedIndustrialSolarW => PowerSettings.IndustrialSolarW * AdvancedSolarPanels * AdvancedSolarBonus;

        // ---- refinery: oil into gasoline (Machines/Industrial.cs) -------------------------------------
        /// <summary>Watts the refinery draws while it refines.</summary>
        public static float RefineryW = 1000f;
        /// <summary>Litres of oil one batch uses, and the gasoline it makes (one oil block is 1000 L).</summary>
        public static float RefineryOilPerBatch = 100f;
        public static int RefineryGasolinePerBatch = 4;
        /// <summary>Seconds of full power for one batch.</summary>
        public static float RefinerySeconds = 10f;

        // ---- gasoline generator -----------------------------------------------------------------------
        /// <summary>Output while it burns: twice the coal generator.</summary>
        public static float GasolineGeneratorW => PowerSettings.GeneratorW * 2f;
        /// <summary>Seconds one gasoline burns.</summary>
        public static float GasolineSeconds = 60f;
    }
}
