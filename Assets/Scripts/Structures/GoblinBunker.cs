namespace Autonomia
{
    /// <summary>
    /// A buried goblin bunker (soft stone, the top rock layer): a stone-walled main room with two
    /// goblins and two crates, and a sealed vault behind a plank door with two richer crates. A 2 x 2
    /// hole in the ceiling is where a way down from the surface has to connect. Blueprint only:
    /// nothing places it in the world yet.
    ///
    /// Size 9 x 5 x 9. y 0 = floor, y 1..3 = rooms, y 4 = ceiling.
    ///   main room: x 1..7, z 1..4      middle wall: z 5 (plank door at x 4)      vault: x 1..7, z 6..7
    /// </summary>
    public static class GoblinBunker
    {
        public const int Width = 9;
        public const int Depth = 9;

        public static StructureBlueprint Generate(int seed)
        {
            var b = new StructureBlueprint
            {
                Kind = StructureKind.GoblinBunker,
                Layer = StructureLayer.SoftStone,
                Name = "Goblin bunker",
                Seed = seed,
                ChunksPerStructure = 200,
                PlacementNote = "Buried structure in soft stone: carve the whole 9 x 5 x 9 box (blocks not listed stay as the world has them), " +
                                "ceiling a few blocks under the surface. Then dig a 2 x 2 shaft from the Entrance marker up to the surface.",
            };
            var rng = new System.Random(unchecked(seed * 15485863 + 3));

            // Stone shell (plain regular stone: a harder, grey concrete look inside the soft rock).
            b.Box(0, 0, 0, 8, 4, 8, BlockType.Stone);
            b.Box(1, 1, 1, 7, 3, 4, BlockType.Air);        // main room
            b.Box(1, 1, 6, 7, 3, 7, BlockType.Air);        // vault
            b.Box(4, 1, 5, 4, 2, 5, BlockType.Planks);     // vault door (break it to get in)

            // Support beams and light.
            foreach (int x in new[] { 3, 5 }) b.Box(x, 3, 1, x, 3, 4, BlockType.Log);
            b.Set(1, 1, 4, BlockType.Torch);
            b.Set(7, 1, 1, BlockType.Torch);
            b.Set(4, 1, 7, BlockType.Torch);

            // The way in: a 2 x 2 hole in the ceiling over the main room.
            b.Box(3, 4, 1, 4, 4, 2, BlockType.Air);
            b.AddMarker(MarkerKind.Entrance, 3, 4, 1, "shaft up to the surface");

            // Two crates in the main room (a circuit board in the first), two richer ones in the vault.
            b.Set(1, 1, 2, BlockType.Crate);
            b.AddMarker(MarkerKind.LootCrate, 1, 1, 2, "main room crate", GoblinLoot.Roll(rng, rng.Next(2, 5), true));
            b.Set(7, 1, 3, BlockType.Crate);
            b.AddMarker(MarkerKind.LootCrate, 7, 1, 3, "main room crate", GoblinLoot.Roll(rng, rng.Next(2, 5), false));
            b.Set(2, 1, 7, BlockType.Crate);
            b.AddMarker(MarkerKind.LootCrate, 2, 1, 7, "vault crate", GoblinLoot.Roll(rng, rng.Next(4, 7), true));
            b.Set(6, 1, 7, BlockType.Crate);
            b.AddMarker(MarkerKind.LootCrate, 6, 1, 7, "vault crate", GoblinLoot.Roll(rng, rng.Next(4, 7), true));

            // Two goblins guard the main room.
            b.AddMarker(MarkerKind.GoblinSpawn, 2, 1, 3, "goblin 1");
            b.AddMarker(MarkerKind.GoblinSpawn, 6, 1, 2, "goblin 2");

            return b.Finish();
        }
    }
}
