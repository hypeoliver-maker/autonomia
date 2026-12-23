namespace Autonomia
{
    /// <summary>Every number about golems. Distances in blocks, times in seconds, angles in degrees.</summary>
    public static class GolemSettings
    {
        // ---- shy ------------------------------------------------------------------------------------------------
        /// <summary>It gets curious about somebody this close who is not looking its way.</summary>
        public static float CuriousRange = 11f;
        /// <summary>How long it has to be left alone before it peeks (picked between these).</summary>
        public static float WaitMin = 4f, WaitMax = 8f;
        /// <summary>After it was seen peeking it waits this much longer.</summary>
        public static float WaryExtra = 4f;
        /// <summary>How long one peek lasts before it settles again by itself.</summary>
        public static float PeekMin = 7f, PeekMax = 14f;
        /// <summary>"Looking its way": the middle of your view is within this of it. The screen is wider than this, so you
        /// can catch it out of the corner of your eye, and turning towards it makes it drop.</summary>
        public static float WatchAngle = 30f;
        /// <summary>Further than this, your eyes do not bother it.</summary>
        public static float WatchRange = 40f;
        /// <summary>Come this close and it runs. Sneaking lets you closer, but never closer than SneakFleeRange.</summary>
        public static float FleeRange = 3.6f, SneakFleeRange = 1.9f;

        // ---- moving ---------------------------------------------------------------------------------------------
        /// <summary>You sprint at 6.5.</summary>
        public static float RunSpeed = 7.6f;
        public static float RiseSeconds = 1.5f, HideSeconds = .22f, SettleSeconds = .6f;
        /// <summary>A new hiding spot is at least this far from everybody, if there is one.</summary>
        public static float NewSpotAway = 14f;
        /// <summary>How far it looks for a new hiding spot.</summary>
        public static int SearchRadius = 30;

        // ---- where and how many ---------------------------------------------------------------------------------
        /// <summary>Golems of one sort around one player.</summary>
        public static int WoodEach = 3, StoneEach = 3;
        /// <summary>No two hide closer together than this.</summary>
        public static float Apart = 9f;
        public static float SpawnEvery = 3f, SpawnMin = 12f, SpawnMax = 42f, Despawn = 72f;
    }
}
