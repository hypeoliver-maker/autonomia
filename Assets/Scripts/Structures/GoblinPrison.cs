namespace Autonomia
{
    /// <summary>
    /// A buried goblin prison (soft stone, the top rock layer): a long corridor with three cells on
    /// each side. The cell fronts are glass "bars" with a plank door. Crates with loot stand in most
    /// cells and at the end of the corridor. A 2 x 2 hole in the ceiling above the corridor's west
    /// end is where a way down from the surface has to connect (the Entrance marker).
    /// Blueprint only: nothing places it in the world yet.
    ///
    /// Size 13 x 5 x 11. y 0 = floor, y 1..3 = rooms (3 high), y 4 = ceiling.
    ///   z 0       outer wall            z 7        bars on the north cells
    ///   z 1..2    south cells           z 8..9     north cells
    ///   z 3       bars on south cells   z 10       outer wall
    ///   z 4..6    corridor (x 1..11)
    /// </summary>
    public static class GoblinPrison
    {
        public const int Width = 13;   // x
        public const int Depth = 11;   // z
        const BlockType Wall = BlockType.SoftStone;

        // Middle x of the three cells on each side, and the walls between them.
        static readonly int[] CellX = { 2, 6, 10 };
        static readonly int[] DividerX = { 4, 8 };

        public static StructureBlueprint Generate(int seed)
        {
            var b = new StructureBlueprint
            {
                Kind = StructureKind.GoblinPrison,
                Layer = StructureLayer.SoftStone,
                Name = "Goblin prison",
                Seed = seed,
                ChunksPerStructure = 250,
                PlacementNote = "Buried structure in soft stone: carve the whole 13 x 5 x 11 box (blocks not listed stay as the world has them), " +
                                "with the ceiling a few blocks under the surface. Then dig a 2 x 2 shaft from the Entrance marker up to the surface.",
            };
            var rng = new System.Random(unchecked(seed * 7919 + 13));
            int xl = Width - 1, zl = Depth - 1;

            // Shell, then the hollow inside.
            b.Box(0, 0, 0, xl, 4, zl, Wall);
            b.Box(1, 1, 1, xl - 1, 3, zl - 1, BlockType.Air);

            // Walls between the cells (they meet the bars rows).
            foreach (int x in DividerX)
            {
                b.Box(x, 1, 1, x, 3, 2, Wall);   // south side
                b.Box(x, 1, 8, x, 3, 9, Wall);   // north side
            }

            // Bars rows, with a plank door in the middle of each cell front.
            foreach (int z in new[] { 3, 7 })
            {
                b.Box(1, 1, z, xl - 1, 3, z, BlockType.Glass);
                foreach (int x in DividerX) b.Box(x, 1, z, x, 3, z, Wall);
                foreach (int x in CellX) b.Box(x, 1, z, x, 2, z, BlockType.Planks);
            }

            // Wooden beams across the corridor ceiling, torches on the floor.
            foreach (int x in new[] { 4, 8 }) b.Box(x, 3, 4, x, 3, 6, BlockType.Log);
            b.Set(3, 1, 4, BlockType.Torch);
            b.Set(7, 1, 6, BlockType.Torch);
            b.Set(11, 1, 4, BlockType.Torch);

            // The way in: a 2 x 2 hole in the ceiling above the west end of the corridor.
            b.Box(1, 4, 5, 2, 4, 6, BlockType.Air);
            b.AddMarker(MarkerKind.Entrance, 1, 4, 5, "shaft up to the surface");

            // Loot crates: against the back wall of most cells (at least three), one more at the east end of the corridor.
            var spots = new System.Collections.Generic.List<UnityEngine.Vector3Int>();
            foreach (int x in CellX)
            {
                spots.Add(new UnityEngine.Vector3Int(x, 1, 1));   // south cells, back wall
                spots.Add(new UnityEngine.Vector3Int(x, 1, 9));   // north cells, back wall
            }
            bool circuitGiven = false;
            int crates = 0;
            for (int i = 0; i < spots.Count; i++)
            {
                int left = spots.Count - i;
                bool must = crates + left <= 3;                    // never fewer than three cell crates
                if (!must && rng.NextDouble() > 0.65) continue;
                var p = spots[i];
                b.Set(p.x, p.y, p.z, BlockType.Crate);
                bool circuit = !circuitGiven;                      // the first crate always holds a circuit board
                circuitGiven = true;
                b.AddMarker(MarkerKind.LootCrate, p.x, p.y, p.z, "cell crate", GoblinLoot.Roll(rng, rng.Next(2, 5), circuit));
                crates++;
            }
            b.Set(xl - 1, 1, 5, BlockType.Crate);
            b.AddMarker(MarkerKind.LootCrate, xl - 1, 1, 5, "guard room crate", GoblinLoot.Roll(rng, rng.Next(4, 7), true));

            return b.Finish();
        }
    }
}
