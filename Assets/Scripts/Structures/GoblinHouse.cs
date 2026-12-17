namespace Autonomia
{
    /// <summary>
    /// A bigger goblin house on the surface: two rooms (11 x 9 footprint). The front room has a door,
    /// a crafting table and three goblins; a doorway in the middle wall leads to a back room with a
    /// loot crate and sometimes a fourth goblin. Blueprint only: nothing places it in the world yet.
    ///
    /// y = 0 is the ground level (floor replaces the top block), walls y 1..4, stepped roof y 5..8.
    /// </summary>
    public static class GoblinHouse
    {
        public const int Width = 11;   // x
        public const int Depth = 9;    // z

        public static StructureBlueprint Generate(int seed)
        {
            var b = new StructureBlueprint
            {
                Kind = StructureKind.GoblinHouse,
                Layer = StructureLayer.Surface,
                Name = "Goblin house",
                Seed = seed,
                ChunksPerStructure = 150,
                PlacementNote = "Surface structure on flat-ish ground: y = 0 is the ground level (the floor replaces the top block). " +
                                "Needs a roughly 11 x 9 patch. The door faces south; use Rotated() to face another way.",
            };
            var rng = new System.Random(unchecked(seed * 104729 + 7));
            int xl = Width - 1, zl = Depth - 1;

            b.Box(0, 0, 0, xl, 0, zl, BlockType.Planks);                // floor
            b.Box(0, 1, 0, xl, 4, zl, BlockType.Planks);                // walls, hollowed below
            b.Box(1, 1, 1, xl - 1, 4, zl - 1, BlockType.Air);

            foreach (int x in new[] { 0, xl })
                foreach (int z in new[] { 0, zl })
                    b.Box(x, 1, z, x, 4, z, BlockType.Log);              // corner posts

            // Middle wall at x = 6 with a doorway (1 wide, 2 high) at z = 4.
            b.Box(6, 1, 1, 6, 4, zl - 1, BlockType.Planks);
            b.Box(6, 1, 4, 6, 2, 4, BlockType.Air);

            // Front door (south wall, x = 3) and windows; where the windows go varies with the seed.
            b.Box(3, 1, 0, 3, 2, 0, BlockType.Air);
            b.Set(0, 2, rng.Next(2, 7), BlockType.Glass);                // west wall
            b.Set(xl, 2, rng.Next(2, 7), BlockType.Glass);               // east wall
            b.Set(rng.Next(7, 10), 2, zl, BlockType.Glass);              // back wall, back room
            b.Set(rng.Next(1, 6), 2, zl, BlockType.Glass);               // back wall, front room
            b.Set(1 + rng.Next(0, 2) * 3, 2, 0, BlockType.Glass);        // south wall, left of the door

            // Stepped roof.
            b.Box(0, 5, 0, xl, 5, zl, BlockType.Planks);
            b.Box(1, 6, 1, xl - 1, 6, zl - 1, BlockType.Planks);
            b.Box(2, 7, 2, xl - 2, 7, zl - 2, BlockType.Planks);
            b.Box(3, 8, 3, xl - 3, 8, zl - 3, BlockType.Planks);

            // Furniture.
            b.Set(5, 1, 7, BlockType.CraftingTable);
            b.Set(1, 1, 1, BlockType.Torch);
            b.Set(9, 1, 1, BlockType.Torch);

            // The loot crate in the back room.
            b.Set(9, 1, 7, BlockType.Crate);
            b.AddMarker(MarkerKind.LootCrate, 9, 1, 7, "back room crate", GoblinLoot.Roll(rng, rng.Next(3, 6), true));

            // Goblins: three in the front room, a fourth in the back room about half the time.
            b.AddMarker(MarkerKind.GoblinSpawn, 2, 1, 3, "goblin 1");
            b.AddMarker(MarkerKind.GoblinSpawn, 4, 1, 5, "goblin 2");
            b.AddMarker(MarkerKind.GoblinSpawn, 3, 1, 7, "goblin 3");
            if (rng.NextDouble() < 0.5) b.AddMarker(MarkerKind.GoblinSpawn, 8, 1, 4, "goblin 4");

            return b.Finish();
        }
    }
}
