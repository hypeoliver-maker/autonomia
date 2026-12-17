namespace Autonomia
{
    /// <summary>
    /// A small goblin hut on the surface (tier 0, where the trees are): 7 x 7 footprint, log corner
    /// posts, plank walls and a stepped plank roof. Two goblins live inside. Blueprint only: nothing
    /// places it in the world yet.
    ///
    /// Layout (y = 0 is the ground level, so the floor replaces the top block):
    ///   floor y 0, walls y 1..3, roof y 4..6, door in the middle of the south wall, a glass window
    ///   in each of the other three walls, one torch on the floor inside.
    /// </summary>
    public static class GoblinHut
    {
        public const int Width = 7;

        public static StructureBlueprint Generate(int seed)
        {
            var b = new StructureBlueprint
            {
                Kind = StructureKind.GoblinHut,
                Layer = StructureLayer.Surface,
                Name = "Goblin hut",
                Seed = seed,
                ChunksPerStructure = 100,
                PlacementNote = "Surface structure on flat-ish ground: y = 0 is the ground level (the floor replaces the top block). " +
                                "Needs a roughly 7 x 7 patch. The door faces south; use Rotated() to face another way.",
            };
            int last = Width - 1;

            b.Box(0, 0, 0, last, 0, last, BlockType.Planks);                 // floor
            b.Box(0, 1, 0, last, 3, last, BlockType.Planks);                 // solid wall block...
            b.Box(1, 1, 1, last - 1, 3, last - 1, BlockType.Air);            // ...hollowed out inside

            // Log posts in the four corners.
            foreach (int x in new[] { 0, last })
                foreach (int z in new[] { 0, last })
                    b.Box(x, 1, z, x, 3, z, BlockType.Log);

            // Door (south wall, 1 wide, 2 high) and windows (west, east and north walls).
            b.Box(3, 1, 0, 3, 2, 0, BlockType.Air);
            b.Set(0, 2, 3, BlockType.Glass);
            b.Set(last, 2, 3, BlockType.Glass);
            b.Set(3, 2, last, BlockType.Glass);

            // Stepped roof.
            b.Box(0, 4, 0, last, 4, last, BlockType.Planks);
            b.Box(1, 5, 1, last - 1, 5, last - 1, BlockType.Planks);
            b.Box(2, 6, 2, last - 2, 6, last - 2, BlockType.Planks);

            b.Set(1, 1, 1, BlockType.Torch);

            // Two goblins, standing on the floor inside.
            b.AddMarker(MarkerKind.GoblinSpawn, 2, 1, 3, "goblin 1");
            b.AddMarker(MarkerKind.GoblinSpawn, 4, 1, 4, "goblin 2");

            return b.Finish();
        }
    }
}
