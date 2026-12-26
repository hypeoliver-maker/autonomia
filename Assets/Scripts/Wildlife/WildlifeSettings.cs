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

        // Bears and wolves (Oliver, 26 Dec 2026): further away, spread out, and only where nobody could see them whichever way they
        // look. The distances above are for the other animals. Before: 40 to 76 blocks, and "behind you" was good enough.
        public static float DangerMin = 80f, DangerMax = 124f;      // never nearer than DangerMin to any player
        public static float BearSpacing = 160f, WolfSpacing = 160f; // between two bears (brown or polar), and between two wolf packs or lone wolves
        public static float DangerReturn = 120f;                    // one that was put away comes back when somebody is this near again (still not nearer than DangerMin)
        public static float DangerAway = 150f;                      // farther than this from everybody and out of sight: put away
        public static float DangerGone = WildSight.Range;           // and this far away in any case: nobody can make them out there
        public static float DangerEvery = 10f;                      // at least this long between two of them, new or back again
        public static int DangerTries = 5;                          // places looked at each time, until one is out of sight

        // Fish in lakes and ponds live in schools. Before: one by one, 10 to 26 blocks away, every 5 seconds, and deleted at 48.
        public static int SchoolMin = 3, SchoolMax = 4;             // fish in one school
        public static int SchoolsPerPlayer = 2, MaxSchools = 8;     // round one player, and in the whole world
        public static int SchoolsAround = 4;                        // round one player, with those in ponds from which they cannot swim to them
        public static float FishMin = 64f, FishMax = 150f;          // from every player, and never in water somebody can see
        public static float FishSpacing = 48f;                      // between two schools
        public static float FishEvery = 12f, FishRetry = .4f, FishGather = 4f;       // at most one school this often, new or back again; and when no good water turned up
        public static float FishReturn = 140f, FishAway = 170f;     // as with bears and wolves
        public static float FishGone = WildSight.Range;
        public static float FishVisit = 14f, FishStray = 14f;       // the school that visits a player swims in to about this far; the others stay this close to their own spot
        public static float FishNear = 24f, FishVisitFor = 60f, FishWait = 20f;   // this near counts as having fish; how long it stays when somebody else has had none for so many seconds
        public static float FishLookAgain = 12f;                          // no way through the water to that player: it looks again after so many seconds
        public static float FishStuckAfter = 60f, FishStuckRest = 180f;   // no headway for so many seconds: it gives up for a while, and another school may try
        public static float FishRefillAfter = 240f;                 // a school you caught: its water stays empty this long

        // How far away a joined player gets to know of bears, wolves and fish. Before: 64 blocks, so they popped up there in plain view.
        // At 220 a wolf that was already there could still appear in view on the friend's screen, as they walked up to that line.
        public static float SeenFromAfar = WildSight.Range;

        public static float LookMilliseconds = 3f;                  // looking for a place nobody can see stops after this long and goes on next time, so the game never stutters

        // ---- howling -------------------------------------------------------------------------------------------------
        // Wolves howl while nobody can see them, so you hear them before you meet them.
        public static float HowlFirstMin = .4f, HowlFirstMax = 1.6f;  // after they turn up: before you can have reached a place to see them from
        public static float HowlEveryMin = 80f, HowlEveryMax = 180f;  // and then now and again
        public static float HowlNear = 34f, HowlHeard = 230f;         // not when a player is nearer than this; and how far it carries
        public static float HowlFar = 70f;                            // nearer than this they only howl out of sight; beyond it a wolf is a speck, and a gap in the trees does not matter

        // ---- bears ---------------------------------------------------------------------------------------------------
        public static float BearNotice = 11f;     // turns to you, growls and warns
        public static float BearCalm = 15f;       // back off this far while it warns, and it lets you be
        public static float BearPatience = 3.2f;  // how long it warns before it attacks
        public static float BearTooClose = 3.6f;  // this near it does not wait any longer
        public static float BearGiveUp = 21f;     // gives up when you get this far away
        public static float BearWalk = .95f, BearRun = 5.3f;

        // ---- polar bears ---------------------------------------------------------------------------------------------
        // Only in the snow of the north. Bigger, stronger (CombatSettings.PolarBear) and more aggressive than a brown bear.
        public static float PolarSize = 1.3f;         // times a brown bear
        public static float PolarNotice = 24f;        // brown 11: it sees you from twice as far
        public static float PolarCalm = 34f;          // brown 15: backing off a few steps is not enough
        public static float PolarPatience = 1.2f;     // brown 3.2: one growl, and it comes
        public static float PolarTooClose = 7f;       // brown 3.6
        public static float PolarGiveUp = 42f;        // brown 21
        public static float PolarChaseSeconds = 26f, PolarChaseFromHome = 90f;   // brown 16 and 55
        public static float PolarWalk = 1.15f, PolarRun = 6f;                    // brown .95 and 5.3; you sprint at 6.5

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
