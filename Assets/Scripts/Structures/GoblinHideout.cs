namespace Autonomia
{
    /// <summary>
    /// A small goblin hideout dug into soft stone: a narrow stair from a hidden hole in the ground (a few
    /// leaf bushes around it) down to a hall, and one or two rooms behind it. 3 goblins, 2-3 crates.
    ///
    /// Four layouts (Variant):
    ///   0 Den      hall, bunk room and a storeroom
    ///   1 Burrow   a winding passage to a den at the back
    ///   2 Vault    ruin-brick hall and a locked vault (plank door) with two crates
    ///   3 Lookout  a tall room with a plank balcony where a crossbowman keeps watch
    /// Footprint 13 x 15. y 0 = floor, y 10 = ground at the stair top (GroundY).
    /// </summary>
    public static class GoblinHideout
    {
        public const int Variants = 4;
        public const int Top = 10;
        static readonly string[] Names = { "Den", "Burrow", "Vault", "Lookout" };

        public static StructureBlueprint Generate(int seed) => Generate(seed, (int)((uint)seed % Variants));

        public static StructureBlueprint Generate(int seed, int variant)
        {
            variant = ((variant % Variants) + Variants) % Variants;
            var b = new StructureBlueprint
            {
                Kind = StructureKind.GoblinHideout,
                Layer = StructureLayer.SoftStone,
                Name = "Goblin hideout",
                Seed = seed,
                Variant = variant,
                VariantName = Names[variant],
                GroundY = Top,
                ChunksPerStructure = DungeonSettings.ChunksPer(StructureKind.GoblinHideout),
                PlacementNote = "Buried in soft stone: blueprint y " + Top + " (the stair top) sits at ground level.",
            };
            var rng = new System.Random(unchecked(seed * 3301 + 7));
            var wall = variant == 2 ? BlockType.RuinBrick : BlockType.SoftStone;

            if (variant == 2) b.Box(0, 0, 0, 10, 4, 4, BlockType.RuinBrick);            // brick-lined hall
            Dig(b, 1, 0, 9, 3, 3, wall);                                                   // the hall
            // Stair up to the surface along +z at x 1..2, hidden by bushes at the top.
            for (int z = 4; z <= 13; z++)
            {
                int f = z - 3;
                b.Box(1, f, z, 2, f, z, BlockType.Planks);
                b.Box(1, f + 1, z, 2, f + 3, z, BlockType.Air);
            }
            b.Box(1, Top + 1, 14, 2, Top + 3, 14, BlockType.Air);
            foreach (var (x, y, z) in new[] { (0, Top + 1, 13), (3, Top + 1, 13), (0, Top + 1, 14), (3, Top + 1, 14), (0, Top + 2, 14), (3, Top + 2, 13) })
                b.Set(x, y, z, BlockType.Leaves);
            b.AddMarker(MarkerKind.Entrance, 1, Top + 1, 13, "hidden hole in the ground");
            b.Set(9, 1, 0, BlockType.Torch);

            switch (variant)
            {
                case 0:   // Den
                    Dig(b, 5, 5, 8, 9, 3, wall);
                    b.Box(6, 1, 4, 6, 2, 4, BlockType.Air);
                    b.Box(8, 1, 5, 8, 1, 8, BlockType.Planks);                         // bunks
                    b.Box(10, 1, 3, 10, 2, 4, BlockType.Air);
                    Dig(b, 10, 5, 12, 9, 3, wall);
                    Crate(b, rng, 12, 1, 9, true);
                    Crate(b, rng, 11, 1, 9, false);
                    b.Set(5, 1, 9, BlockType.Torch);
                    b.Set(12, 1, 5, BlockType.Torch);
                    b.AddGuard(5, 1, 2, GoblinKind.Warrior, 3f, "hall");
                    b.AddGuard(11, 1, 6, GoblinKind.Crossbowman, 2f, "storeroom");
                    b.AddGuard(6, 1, 7, GoblinKind.Bomber, 4f, "den");
                    break;

                case 1:   // Burrow
                    Dig(b, 8, 4, 9, 10, 3, wall);                                          // passage north
                    Dig(b, 4, 10, 9, 11, 3, wall);                                         // passage west
                    Dig(b, 4, 5, 7, 9, 3, wall);                                           // the den
                    Crate(b, rng, 4, 1, 5, true);
                    Crate(b, rng, 7, 1, 5, false);
                    b.Set(4, 1, 9, BlockType.Torch);
                    b.Set(9, 1, 11, BlockType.Torch);
                    b.AddGuard(8, 1, 7, GoblinKind.Warrior, 3f, "passage");
                    b.AddGuard(5, 1, 7, GoblinKind.Bomber, 3f, "den");
                    b.AddGuard(4, 1, 1, GoblinKind.Crossbowman, 2f, "hall");
                    break;

                case 2:   // Vault
                    b.Box(5, 0, 5, 12, 4, 13, BlockType.RuinBrick);                       // vault shell
                    Dig(b, 6, 6, 11, 12, 3, BlockType.RuinBrick);
                    b.Box(8, 1, 4, 8, 2, 4, BlockType.Air);                               // doorway from the hall
                    b.Box(8, 1, 5, 8, 2, 5, BlockType.Planks);                            // the vault door (break it)
                    Crate(b, rng, 7, 1, 12, true);
                    Crate(b, rng, 10, 1, 12, false);
                    Crate(b, rng, 3, 1, 0, false);
                    b.Set(6, 1, 6, BlockType.Torch);
                    b.Set(11, 1, 6, BlockType.Torch);
                    b.AddGuard(8, 1, 9, GoblinKind.Warrior, 2f, "vault");
                    b.AddGuard(5, 1, 2, GoblinKind.Warrior, 3f, "hall");
                    b.AddGuard(7, 1, 1, GoblinKind.Crossbowman, 2f, "hall");
                    break;

                default:  // Lookout
                    Dig(b, 4, 5, 11, 12, 5, wall);
                    b.Box(6, 1, 4, 6, 2, 4, BlockType.Air);
                    b.Box(4, 3, 11, 11, 3, 12, BlockType.Planks);                        // balcony along the back
                    b.Set(5, 1, 9, BlockType.Planks);                                     // steps up to it
                    b.Box(5, 1, 10, 5, 2, 10, BlockType.Planks);
                    Crate(b, rng, 10, 4, 12, true);
                    Crate(b, rng, 4, 1, 5, false);
                    b.Set(11, 1, 5, BlockType.Torch);
                    b.Set(8, 4, 12, BlockType.Torch);
                    b.AddGuard(7, 4, 11, GoblinKind.Crossbowman, 1f, "balcony");
                    b.AddGuard(8, 1, 7, GoblinKind.Warrior, 3f, "room");
                    b.AddGuard(3, 1, 2, GoblinKind.Bomber, 3f, "hall");
                    break;
            }
            return b.Finish();
        }

        /// <summary>A dug room from (x0, z0) to (x1, z1): floor of 'floor' and air 'height' high.</summary>
        static void Dig(StructureBlueprint b, int x0, int z0, int x1, int z1, int height, BlockType floor)
        {
            b.Box(x0, 0, z0, x1, 0, z1, floor);
            b.Box(x0, 1, z0, x1, height, z1, BlockType.Air);
        }

        static void Crate(StructureBlueprint b, System.Random rng, int x, int y, int z, bool main)
        {
            b.Set(x, y, z, BlockType.Crate);
            var loot = main
                ? DungeonLoot.Roll(rng, DungeonLoot.Supplies, rng.Next(4, 7), ItemStack.Of(ItemId.ElectronicCircuit, rng.Next(1, 3)))
                : DungeonLoot.Roll(rng, DungeonLoot.Supplies, rng.Next(2, 5));
            b.AddMarker(MarkerKind.LootCrate, x, y, z, main ? "hoard" : "crate", loot);
        }
    }
}
