namespace Autonomia
{
    /// <summary>
    /// Seconds the world has been running, owned by the host (or the single player) and saved with the world.
    /// Joined friends get the host's value once a second (NetClient), so everyone shares one clock. The asteroid
    /// (Asteroid/Asteroid.cs) counts down from it.
    /// </summary>
    public static class SharedClock
    {
        public static double Seconds;
        /// <summary>Seconds of night skipped in bed. Kept apart, so animals do not jump ahead; days gone by are Seconds + Slept.</summary>
        public static double Slept;
    }
}
