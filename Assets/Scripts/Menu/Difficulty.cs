namespace Autonomia
{
    /// <summary>
    /// How hard a world is. Chosen when the world is made and saved with it. IT CHANGES NOTHING IN THE GAME YET: Oliver decides later
    /// what it does (22 Dec 2026). When it does something, read it from Difficulties.Of(GameManager.Instance.CurrentWorld.Data)
    /// and take the note off the screen (Difficulties.Note).
    /// </summary>
    public enum Difficulty : byte { Peaceful, Easy, Normal, Hard }   // the four of the design diary (README, Difficulty and timer)

    public static class Difficulties
    {
        public static readonly string[] Names = { "Peaceful", "Easy", "Normal", "Hard" };
        public const string Note = "Saved with the world. It does not change the game yet.";

        /// <summary>Saved as 1 to 4; 0 is a world from before there was a choice, which is Normal.</summary>
        public static Difficulty Of(SaveData d) => d == null || d.difficulty < 1 || d.difficulty > Names.Length ? Difficulty.Normal : (Difficulty)(d.difficulty - 1);
        public static int Pack(Difficulty d) => (int)d + 1;
    }
}
