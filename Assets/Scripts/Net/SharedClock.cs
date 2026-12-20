namespace Autonomia
{
    /// <summary>
    /// Seconds the world has been running, owned by the host (or the single player) and saved with the world.
    /// Joined friends get the host's value once a second (NetClient), so everyone shares one clock. The asteroid
    /// timer in the README does not exist yet; when it is added it should count down from this clock, so it is
    /// the same for every player and survives saving.
    /// </summary>
    public static class SharedClock
    {
        public static double Seconds;
    }
}
