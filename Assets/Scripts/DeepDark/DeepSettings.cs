using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The deep dark update (Oliver, 25 Dec 2026): silver, tungsten, lithium, the 5 x 5 table, automatic crafting, research, power
    /// armor and the power claw, the tier 3 quarry, the dark, the jungle under the hard stone, the Stalker, and the moon's ores.
    /// Every number is here or in the tables of the file named beside it. Recipes: DeepRecipes.cs. Where the ores lie:
    /// Resources/OreSettings.asset.
    /// </summary>
    public static class DeepSettings
    {
        // ---- the super-hot furnace (BlockType.BlastFurnace). Only it melts tungsten and iridium; it also does what an electric furnace does. ----
        public static float BlastSpeed = 4f, BlastW = 20000f;
        /// <summary>How long one helium-3 cell runs the reactor (a fuel rod: TitaniumSettings.RodSeconds).</summary>
        public static float HeliumSeconds = 3f * TitaniumSettings.RodSeconds;

        // ---- automatic crafting tables, by size 3, 4, 5 ----------------------------------------------------------
        public static float[] AutoSeconds = { 4f, 3f, 2f };       // one craft at full power
        public static float[] AutoW = { 2000f, 8000f, 24000f };

        // ---- research (what each project costs: Research.Projects) -----------------------------------------------
        public static float TableW = 4000f;   // the table and one full rack of blades: one gasoline generator
        /// <summary>One processor blade: calculations a second, and the watts it takes. The silver processor does more for each watt.</summary>
        public static float BladeWork = 1f, BladeW = 2000f, SilverWork = 3f, SilverW = 4000f;
        public const int RackSlots = 4;
        /// <summary>The table alone, without any rack: slow, but never stuck.</summary>
        public static float TableWork = 0.5f;

        // ---- power armor and the power claw (what each upgrade costs and gives: PowerSuit.cs) -----------------------
        public static int SuitBaseWh = 150, ClawBaseWh = 500;

        // ---- the tier 3 quarry ------------------------------------------------------------------------------------
        public static float QuarryW = 32000f, QuarrySpeed = 2f;    // times the advanced quarry

        // ---- the dark of the hard stone (Lighting/LightSystem.cs) ---------------------------------------------------
        /// <summary>Nothing you place or wear gives light down there. How bright it is without any: 0 = black, 1 = day.</summary>
        public static float DarkSight = 0.26f;
        /// <summary>Blocks after which the rock round you is lost in the dark, and how far the night vision reaches everywhere else.</summary>
        public static float DarkReach = 9f, NightReach = 60f;
        /// <summary>Blocks over which the light of the regular stone above fades away, below the top of the hard stone.</summary>
        public static float DarkFade = 12f;

        // ---- the jungle (Jungle.cs) -------------------------------------------------------------------------------
        public static int JungleGrid = 384;                        // one jungle in every square of this many blocks
        public static int JungleRadius = 46, JungleHigh = 26;
        public static int JungleVeins = 26;                        // veins of uranium in its walls and floor
        public static int RotjawPacks = 3, RotjawHealth = 90, RotjawDamage = 15;   // two or three in a pack (Rotjaw.cs); half hearts
        public static float JungleAgainSeconds = 1200f;            // until what was killed there comes back

        // ---- the glowback: the gentle animal that glows (Glowback.cs) -------------------------------------------------
        public static int GlowbacksPerJungle = 7;
        /// <summary>How far one lights when it is small and when it is full grown, in blocks.</summary>
        public static float GlowSmall = 11f, GlowBig = 22f, GlowPower = 1.6f;
        /// <summary>Seconds beside uranium from small to full grown, and the size it reaches (1 = small).</summary>
        public static float GrowSeconds = 900f, GrownSize = 2.1f;
        public static float UraniumReach = 9f;
        public static int GlowbackHealth = 30;

        // ---- the Stalker (Stalker.cs) -------------------------------------------------------------------------------
        public static int StalkerHealth = 230, StalkerDamage = 22;  // half hearts
        public static float StalkerPierce = 0.35f;                 // the share of plain armor its claws go through (a bear: CombatSettings.Bear)
        public static float StalkerFirstMinutes = 2.5f, StalkerAgainMinutes = 4f;   // of being in the dark before it comes; after it fled
        public static int StalkerSightings = 4;                    // times it is only seen before it may attack
        public static float StalkerSightSeconds = 28f;             // between two sightings, about
        public static float StalkerJumpScare = 0.18f;              // chance that a sighting is right behind you
        public static float StalkerFleeShare = 0.4f;               // it runs when this much of its health is left
        public static float StalkerDrop = 0.35f;                   // chance of an eye when it dies
        public static float StalkerFearsLight = 11f;               // it keeps this far from a glowback

        // ---- the moon (MoonDanger.cs) -------------------------------------------------------------------------------
        /// <summary>Seconds of air in your own helmet without the oxygen upgrade, and the damage (half hearts) every second after.</summary>
        public static float AirSeconds = 25f;
        public static int AirDamage = 2;
        public static float OxygenW = 900f;                        // watts the oxygen upgrade takes on the moon
        public static float MeteorMinutesMin = 6f, MeteorMinutesMax = 11f, MeteorSeconds = 40f, MeteorWarning = 8f;
        public static int MeteorsPerShower = 14, MeteorDamage = 10;
        public static float MeteorReach = 60f, MeteorCrater = 2.4f;
        public static int GuardsPerCamp = 3;
    }
}
