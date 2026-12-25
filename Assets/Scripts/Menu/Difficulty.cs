namespace Autonomia
{
    /// <summary>
    /// How hard a world is. Chosen when the world is made and saved with it. So far it only sets how many days
    /// there are until the asteroid hits (AsteroidSettings.Days). Read it from Difficulties.Of(GameManager.Instance.CurrentWorld.Data).
    /// </summary>
    public enum Difficulty : byte { Peaceful, Easy, Normal, Hard }   // the four of the design diary (README, Difficulty and timer)

    public static class Difficulties
    {
        public static readonly string[] Names = { "Peaceful", "Easy", "Normal", "Hard" };
        public const string Note = "Days until the asteroid hits: Easy 365, Normal 240, Hard 180. Peaceful has no asteroid.";

        /// <summary>Saved as 1 to 4; 0 is a world from before there was a choice, which is Normal.</summary>
        public static Difficulty Of(SaveData d) => d == null || d.difficulty < 1 || d.difficulty > Names.Length ? Difficulty.Normal : (Difficulty)(d.difficulty - 1);
        public static int Pack(Difficulty d) => (int)d + 1;
    }
}
