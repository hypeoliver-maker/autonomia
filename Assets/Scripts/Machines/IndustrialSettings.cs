namespace Autonomia
{
    /// <summary>
    /// Industrial tier 2 numbers (Oliver, 21 Dec 2026), in one place: the industrial machines, the gasoline generator and
    /// the refinery. Change them here; the machines, panels, recipes and tests read them from here.
    /// The battery sizes and the golden power cable are in Machines/PowerSettings.cs with the other power numbers.
    /// </summary>
    public static class IndustrialSettings
    {
        // ---- industrial machines: four times the power of the plain machine (Oliver, 26 Dec 2026; it was twice) -------
        /// <summary>An industrial machine draws this many times what the plain machine draws.</summary>
        public static float PowerCostFactor = 4f;
        /// <summary>... and works this many times faster: the speed is worth a third more energy for each item.</summary>
        public static float SpeedFactor = 3f;

        public static float IndustrialFurnaceW => PowerSettings.FurnaceW * PowerCostFactor;

        public static float IndustrialMaceratorW => PowerSettings.MaceratorW * PowerCostFactor;
        public static float IndustrialMaceratorSeconds => PowerSettings.MaceratorSeconds / SpeedFactor;
        /// <summary>Dust from one ore (the same as the macerator).</summary>
        public static int IndustrialMaceratorDust => PowerSettings.MaceratorDust;

        // ---- solar ------------------------------------------------------------------------------------
        /// <summary>The Industrial Solar Panel is made from this many Advanced Solar Panels.</summary>
        public static int AdvancedSolarPanels = 8;
        /// <summary>Output multiplier for the combined panels (1.10 = 10% more).</summary>
        public static float AdvancedSolarBonus = 1.10f;
        public static float AdvancedIndustrialSolarW => PowerSettings.IndustrialSolarW * AdvancedSolarPanels * AdvancedSolarBonus;

        // ---- refinery: oil into gasoline (Machines/Industrial.cs) -------------------------------------
        /// <summary>Watts the refinery draws while it refines. A coal generator starts it, at three quarters of its speed.</summary>
        public static float RefineryW = 4000f;
        /// <summary>Litres of oil one batch uses, and the gasoline it makes (one oil block is 1000 L).</summary>
        public static float RefineryOilPerBatch = 100f;
        public static int RefineryGasolinePerBatch = 4;
        /// <summary>Seconds of full power for one batch.</summary>
        public static float RefinerySeconds = 10f;

        // ---- gasoline generator -----------------------------------------------------------------------
        /// <summary>Output while it burns: four times the coal generator, and more than any solar panel of tier 2 (oil runs out, the sun does not).</summary>
        public static float GasolineGeneratorW => PowerSettings.GeneratorW * 4f;
        /// <summary>Seconds one gasoline burns (133 Wh).</summary>
        public static float GasolineSeconds = 40f;
    }
}
