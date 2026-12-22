namespace Autonomia
{
    /// <summary>
    /// Every amount of the cave details and the half blocks in the world, in one place (World/CaveDetails.cs uses them).
    /// Changing a number changes new land and land nobody has loaded yet: raise DetailLayout.Current and the Net version with it, so that
    /// everybody in a shared world still gets the same caves.
    /// </summary>
    public static class CaveDetailSettings
    {
        // ---- roof spikes (tier 2 caves only) ----
        /// <summary>The world is cut in squares this wide (blocks), and each may hold one group of spikes.</summary>
        public static int SpikeGroupSquare = 15;
        /// <summary>How many of those squares do (0 to 1).</summary>
        public static float SpikeGroupChance = 0.62f;
        /// <summary>How far a group reaches from its middle, smallest and biggest (blocks).</summary>
        public static float SpikeGroupSmall = 2.5f, SpikeGroupBig = 7f;
        /// <summary>How much of the roof in the middle of a group has a spike (0 to 1). It thins out toward the edge.</summary>
        public static float SpikeDensity = 0.32f;
        /// <summary>The longest spikes of a group: a small group and a big one (blocks). Never longer than RoofSpikes.Longest.</summary>
        public static float SpikeShort = 3f, SpikeLong = 13f;
        /// <summary>Single short ones anywhere on the roof: this many of a thousand roof blocks.</summary>
        public static float LoneSpikes = 4f;
        /// <summary>Free blocks always left under the tip of a spike, and over anything built by goblins (walkways, bridges).</summary>
        public static int SpikeRoom = 4, SpikeRoomBuilt = 6;

        // ---- pillars (tier 2 caves only) ----
        /// <summary>At most one pillar in each square of this many blocks.</summary>
        public static int PillarSquare = 40;
        /// <summary>How many of those squares try to get one. Many find no fitting cave, and then there is none.</summary>
        public static float PillarChance = 0.75f;
        /// <summary>Half the width of a pillar at its middle: the thinnest and the thickest (blocks).</summary>
        public static float PillarThin = 1.7f, PillarThick = 3.6f;
        /// <summary>How far a pillar spreads out at the floor and the roof (blocks).</summary>
        public static float PillarFoot = 1.9f;
        /// <summary>The lowest and the highest cave that gets one (blocks from floor to roof).</summary>
        public static int PillarLowest = 8, PillarHighest = 48;

        // ---- half blocks ----
        /// <summary>How many of the one block steps are smoothed (0 to 1): in the open and in caves. They come in patches, so a whole edge is smooth or none of it.</summary>
        public static float HalfSurface = 0.18f, HalfCave = 0.14f;

        // ---- stone pebbles on cave floors ----
        /// <summary>Pebbles on a thousand floor blocks in a stony patch, and how much of the cave floor is one (0 to 1).</summary>
        public static float PebblesInPatch = 24f, PebblePatches = 0.3f;
        /// <summary>Pebbles on a thousand floor blocks everywhere else.</summary>
        public static float PebblesElsewhere = 2f;
    }
}
