namespace Autonomia
{
    /// <summary>
    /// Tier 3 numbers (Oliver, 21 Dec 2026), in one place: Voltite, the explosive charge and the Voltite drill. Change them
    /// here; no other code needs to change. The gasoline in a charge comes from the refinery (Machines/IndustrialSettings.cs).
    ///
    /// Where Voltite spawns, how rare it is and how big its veins are live with the other ores in
    /// Assets/Resources/OreSettings.asset (Nature/OreSettings.cs), entry "Voltite": regular stone, LayerFrom 0 to LayerTo 0.5
    /// (the lower half of tier 2), VeinsPerChunk 1.2 (cobaltine has 4.03 with the same 2-4 block veins), strip mining only
    /// (no block of a vein ever touches cave air or liquid).
    /// </summary>
    public static class Tier3Settings
    {
        // ---- explosive charge (Tier3/ExplosiveCharge.cs) -------------------------------------------------
        /// <summary>
        /// How far the blast reaches, in blocks, from the Voltite block the charge is placed against. 1 = that block and the
        /// six blocks touching its faces. Blocks further away are never touched.
        /// </summary>
        public static int BlastRadius = 1;
        /// <summary>Charges one craft makes (gasoline from the refinery on a machine casing, Items/Recipes.cs).</summary>
        public static int ChargesPerCraft = 2;

        // ---- Voltite drill (Items/Mining.cs, Items/Items.cs) ---------------------------------------------
        /// <summary>Seconds the Voltite drill takes for one hard stone block (the industrial drill takes 1.4 s for regular stone).</summary>
        public static float DrillHardStoneSeconds = 1.4f;
        /// <summary>Seconds the Voltite drill takes for one regular stone block.</summary>
        public static float DrillStoneSeconds = 1.0f;
        /// <summary>Battery of the Voltite drill (Wh) and what one block costs (the industrial drill: 150 Wh, 2 Wh a block).</summary>
        public static int DrillCapacityWh = 400, DrillCostWh = 3;

        // ---- Voltite glow (Tier3/VoltiteGlow.cs) ---------------------------------------------------------
        /// <summary>How far from you uncovered Voltite is looked for to light its surroundings, in blocks.</summary>
        public static int GlowSearch = 14;
        /// <summary>At most this many Voltite lights at once (the nearest), out of the 16 the shaders take.</summary>
        public static int GlowLights = 4;
        /// <summary>Radius and brightness of the faint light around uncovered Voltite (a torch is 10 and about 1.5).</summary>
        public static float GlowRadius = 3.5f, GlowStrength = 0.55f;
    }
}
