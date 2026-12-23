namespace Autonomia
{
    /// <summary>
    /// Every number of the wild animals in one place: how many, how far, how often, and how bears and wolves behave.
    /// Distances in blocks, times in seconds. Your own animals (fed or tamed, AnimalFarm) are never counted here.
    /// </summary>
    public static class WildlifeSettings
    {
        // ---- how many ------------------------------------------------------------------------------------------------
        public static int MaxTotal = 40;          // wild animals alive in the whole world, all players together
        public static int MaxPerPlayer = 14;      // alive around one player (within AwayDistance)
        public static int MaxPerArea = 9;         // belonging to one area, the ones that are put away included
        public static float AreaRadius = 48f;     // how big an area is
        // Around one player, of each sort: herds, not animals.
        public static int ChickenFlocks = 1, FarmHerds = 1, WildHerds = 2, WolfGroups = 1, BearGroups = 1;

        // ---- how often -----------------------------------------------------------------------------------------------
        public static float FirstSpawn = 12f;                         // after a world opens, nothing appears before this
        public static float SpawnEveryMin = 18f, SpawnEveryMax = 32f; // then one herd at a time, for all players together
        public static float RetryAfter = 1.5f;                        // when no good spot turned up
        public static float ReturnEvery = 7f;                         // animals that were put away come back one herd at a time
        public static float RefillAfter = 420f;                       // a herd you killed: its area stays without that sort this long
        // How likely each sort is, when it is missing. A bear is the rarest. A wolf pack counts as one.
        public static float ChickenWeight = 3f, FarmWeight = 3f, WildWeight = 4f, WolfWeight = 1.6f, BearWeight = .5f;
        public static float PackChance = .5f;                         // wolves: a pack of 3 or 4, else a lone one
        public static float OpenLandChance = .35f;                    // bears and wolves outside the forests

        // ---- how far -------------------------------------------------------------------------------------------------
        public static float SpawnMin = 40f, SpawnMax = 76f;   // from the player it appears for, and never nearer than SpawnMin to anyone
        public static float AwayDistance = 96f;               // farther than this from everybody: put away, and remembered
        public static float ReturnDistance = 84f;             // comes back when somebody is this near again
        public static float StartRadius = 48f;                // nothing appears this close to where players start
        public static float DangerStartRadius = 96f;          // and no bears or wolves this close to it
        public static float ViewAngle = 70f;                  // half of what counts as "in front of" a player
        public static float Leash = 22f;                      // animals at peace stay this close to where they live

        // Fish in lakes and ponds.
        public static int MaxFish = 6;
        public static float FishMin = 10f, FishMax = 26f, FishEvery = 5f;

        // ---- bears ---------------------------------------------------------------------------------------------------
        public static float BearNotice = 11f;     // turns to you, growls and warns
        public static float BearCalm = 15f;       // back off this far while it warns, and it lets you be
        public static float BearPatience = 3.2f;  // how long it warns before it attacks
        public static float BearTooClose = 3.6f;  // this near it does not wait any longer
        public static float BearGiveUp = 21f;     // gives up when you get this far away
        public static float BearWalk = .95f, BearRun = 5.3f;

        // ---- wolves --------------------------------------------------------------------------------------------------
        public static float LoneNotice = 12f, LoneSafe = 24f;     // a lone wolf runs from you, until you are this far
        public static float PackNotice = 15f, PackGiveUp = 26f;
        public static float PackRing = 4.6f;                      // they spread out round you at this distance first
        public static float PackRingTime = 4f;                    // but never longer than this
        public static float WolfWalk = 1.55f, WolfRun = 7.2f;   // you sprint at 6.5: you can't run from a pack

        // ---- both ----------------------------------------------------------------------------------------------------
        public static float ChaseSeconds = 16f;   // longest chase without a bite or a blow
        public static float ChaseFromHome = 55f;  // and never farther than this from where they live
        public static float LostSight = 4f;       // gives up when it has not seen you for this long
        public static float LeaveAlone = 12f;     // after giving up it does not start again for this long
        public static float RestChance = .28f;    // when it stops walking: lies down instead of standing
    }
}
