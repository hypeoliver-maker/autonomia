namespace Autonomia
{
    /// <summary>
    /// Tier 2 numbers (Oliver, 19 Dec 2026), in one place: the tier 1 tool nerf in regular stone, the underground oil
    /// lake, the beacon, the pump and the refinery. Change them here; no other code needs to change. The oil lake numbers
    /// only affect chunks generated after the change.
    /// The tier 2 ore rates are in Assets/Resources/OreSettings.asset (Nature/OreSettings.cs, header "Tier 2 rates").
    /// </summary>
    public static class Tier2Settings
    {
        // ---- mining (Items/Mining.cs) -------------------------------------------------------------------
        /// <summary>
        /// Tier 1 tools (the iron pickaxe and everything below it, the ruby pickaxe too) dig regular stone and its ores this
        /// many times slower than they dig soft stone and its ores. The industrial drill is the tier 2 tool.
        /// </summary>
        public static float Tier1ToolSlowdown = 25f;

        // ---- underground oil lake (World/OilLakes.cs) ---------------------------------------------------
        /// <summary>The world is cut into squares this many blocks wide; each holds at most one oil lake.</summary>
        public static int OilLakeCell = 200;
        /// <summary>Chance a square holds a lake (0.5 with 200-block squares: about one lake per 200 chunks).</summary>
        public static float OilLakeChance = 0.5f;
        /// <summary>Oil blocks in a lake, about (each block is one pumpable source of Machines.SourceLitres litres).</summary>
        public static int OilLakeBlocks = 500;
        /// <summary>Oil depth in the middle of a lake (it gets shallower towards the shore).</summary>
        public static int OilLakeDepth = 4;
        /// <summary>Blocks of air over the oil in the middle (a low cave roof; 0 = the oil fills the hollow to the top).</summary>
        public static int OilLakeHeadroom = 3;

        // ---- beacon (Machines/GroundPump.cs, Lighting/LightSystem.cs) ------------------------------------
        /// <summary>How far up the beacon's red line reaches, in blocks. It passes through blocks.</summary>
        public static int BeaconLineLength = 64;
        /// <summary>Width of the red line, in blocks.</summary>
        public static float BeaconLineWidth = 0.12f;
        /// <summary>Radius of the beacon's very faint light (a torch is 10).</summary>
        public static float BeaconLightRadius = 2.5f;
        /// <summary>Brightness of that light (a torch is about 1.5).</summary>
        public static float BeaconLightStrength = 0.45f;

        // ---- pump (Machines/GroundPump.cs) ---------------------------------------------------------------
        /// <summary>How far below itself the pump finds liquid, through any blocks, and how deep it lays its pipe.</summary>
        public static int PumpDepth = 30;
        /// <summary>Seconds to lay one block of pipe once it has found liquid (needs no power).</summary>
        public static float PumpLaySeconds = 0.5f;
        /// <summary>Litres a second it pumps up once the pipe is in the liquid and it has power.</summary>
        public static float PumpLps = 250f;
        /// <summary>Watts it uses while pumping.</summary>
        public static float PumpW = 60f;
        /// <summary>How many connected liquid blocks it searches from the pipe's end to find the next source to drain.</summary>
        public static int PumpSearchCells = 4096;

        // ---- refinery (Machines/GroundPump.cs) -----------------------------------------------------------
        /// <summary>Litres of oil a refinery holds (it does nothing with it yet).</summary>
        public static float RefineryLitres = 16000f;
    }
}
