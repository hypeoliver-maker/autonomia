namespace Autonomia
{
    /// <summary>
    /// A goblin fort on the surface: a log palisade with a gate, one or more watchtowers with crossbowmen
    /// on top, a glass-barred cage with chickens, a treasure room with the best loot and the fort's special
    /// item (the Goblin war relic, a placeholder until its use is decided), supply crates and a strong
    /// garrison (7-8 goblins: warriors at the gate and treasure, crossbowmen up high, a roaming bomber).
    ///
    /// Four layouts (Variant):
    ///   0 Palisade fort   16 x 16, one corner tower, walkway along the wall
    ///   1 Twin-tower fort 16 x 16, two towers flanking the gate
    ///   2 Keep            15 x 15, a tall central keep with the treasure room at its foot
    ///   3 War camp        18 x 14, low wall, tower at the back, two cages, barracks
    /// y 0 = ground (its floor replaces the top block). Fits inside one chunk.
    /// </summary>
    public static class GoblinFort
    {
        public const int Variants = 4;
        static readonly string[] Names = { "Palisade fort", "Twin-tower fort", "Keep", "War camp" };

        public static StructureBlueprint Generate(int seed) => Generate(seed, (int)((uint)seed % Variants));

        public static StructureBlueprint Generate(int seed, int variant)
        {
            variant = ((variant % Variants) + Variants) % Variants;
            var b = new StructureBlueprint
            {
                Kind = StructureKind.GoblinFort,
                Layer = StructureLayer.Surface,
                Name = "Goblin fort",
                Seed = seed,
                Variant = variant,
                VariantName = Names[variant],
                ChunksPerStructure = DungeonSettings.ChunksPer(StructureKind.GoblinFort),
                PlacementNote = "Surface structure on flat ground; y 0 replaces the top block. The gate faces z = 0.",
            };
            var rng = new System.Random(unchecked(seed * 7919 + 101));
            switch (variant)
            {
                case 0: PalisadeFort(b, rng); break;
                case 1: TwinTowerFort(b, rng); break;
                case 2: Keep(b, rng); break;
                default: WarCamp(b, rng); break;
            }
            return b.Finish();
        }

        // ---- layouts -------------------------------------------------------------------------------

        static void PalisadeFort(StructureBlueprint b, System.Random rng)
        {
            const int W = 16, D = 16, h = 4;
            Yard(b, W, D, 7);
            Palisade(b, W, D, h, 7, 8, true);
            WalkwayStairs(b, 5, D);
            Tower(b, 0, D - 4, 4, 8, 1, D - 4);                   // back-left corner, door on its south side
            Cage(b, 11, 2);
            Hut(b, 9, 9, 13, 13, 9, 11);                              // treasure room, door on the west
            Treasure(b, rng, 12, 1, 11);
            b.Set(10, 1, 12, BlockType.Torch);
            Supplies(b, rng, 3, 1, 3);
            Supplies(b, rng, 3, 1, 4);
            b.Set(7, 1, 7, BlockType.Torch);
            b.Set(2, 1, 9, BlockType.Torch);

            b.AddGuard(6, 1, 2, GoblinKind.Warrior, 2f, "gate");
            b.AddGuard(9, 1, 2, GoblinKind.Warrior, 2f, "gate");
            b.AddGuard(1, 9, D - 3, GoblinKind.Crossbowman, 1f, "tower");
            b.AddGuard(2, 9, D - 2, GoblinKind.Crossbowman, 1f, "tower");
            b.AddGuard(9, h, D - 2, GoblinKind.Crossbowman, 2f, "walkway");
            b.AddGuard(7, 1, 10, GoblinKind.Bomber, 5f, "yard");
            b.AddGuard(11, 1, 10, GoblinKind.Warrior, 1f, "treasure");
        }

        static void TwinTowerFort(StructureBlueprint b, System.Random rng)
        {
            const int W = 16, D = 16, h = 4;
            Yard(b, W, D, 7);
            Palisade(b, W, D, h, 7, 8, true);
            WalkwayStairs(b, 12, D);
            Tower(b, 0, 0, 4, 9, 2, 3);                            // gate towers, doors facing the yard
            Tower(b, 12, 0, 4, 9, 13, 3);
            Cage(b, 1, 9);
            Hut(b, 5, 9, 10, 13, 7, 9);                               // treasure room, door on the south
            Treasure(b, rng, 8, 1, 12);
            b.Set(6, 1, 12, BlockType.Torch);
            Supplies(b, rng, 13, 1, 7);
            Supplies(b, rng, 13, 1, 8);
            b.Set(7, 1, 5, BlockType.Torch);
            b.Set(12, 1, 10, BlockType.Torch);

            b.AddGuard(6, 1, 2, GoblinKind.Warrior, 2f, "gate");
            b.AddGuard(9, 1, 2, GoblinKind.Warrior, 2f, "gate");
            b.AddGuard(1, 10, 1, GoblinKind.Crossbowman, 1f, "west tower");
            b.AddGuard(2, 10, 2, GoblinKind.Crossbowman, 1f, "west tower");
            b.AddGuard(13, 10, 1, GoblinKind.Crossbowman, 1f, "east tower");
            b.AddGuard(14, 10, 2, GoblinKind.Crossbowman, 1f, "east tower");
            b.AddGuard(11, 1, 6, GoblinKind.Bomber, 5f, "yard");
            b.AddGuard(8, 1, 10, GoblinKind.Warrior, 1f, "treasure");
        }

        static void Keep(StructureBlueprint b, System.Random rng)
        {
            const int W = 15, D = 15, h = 4;
            Yard(b, W, D, 7);
            Palisade(b, W, D, h, 6, 7, true);
            WalkwayStairs(b, 11, D);
            // The keep: a tall 5 x 5 tower in the middle; its ground floor is the treasure room.
            Tower(b, 5, 6, 5, 10, 7, 6);
            b.Box(6, 0, 7, 8, 0, 9, BlockType.Planks);
            Treasure(b, rng, 7, 1, 9);
            b.Set(8, 1, 7, BlockType.Torch);
            Cage(b, 1, 9);
            Supplies(b, rng, 11, 1, 3);
            Supplies(b, rng, 12, 1, 3);
            b.Set(3, 1, 3, BlockType.Torch);
            b.Set(10, 1, 4, BlockType.Torch);

            b.AddGuard(5, 1, 2, GoblinKind.Warrior, 2f, "gate");
            b.AddGuard(9, 1, 2, GoblinKind.Warrior, 2f, "gate");
            b.AddGuard(13, h, 7, GoblinKind.Crossbowman, 2f, "walkway");
            b.AddGuard(6, 11, 7, GoblinKind.Crossbowman, 1f, "keep top");
            b.AddGuard(8, 11, 9, GoblinKind.Crossbowman, 1f, "keep top");
            b.AddGuard(6, 1, 8, GoblinKind.Warrior, 1f, "treasure");
            b.AddGuard(11, 1, 8, GoblinKind.Bomber, 4f, "yard");
        }

        static void WarCamp(StructureBlueprint b, System.Random rng)
        {
            const int W = 18, D = 14, h = 3;
            Yard(b, W, D, 6);
            Palisade(b, W, D, h, 8, 9, false);
            Tower(b, 7, 10, 4, 7, 8, 10);                          // back tower, door on its south side
            Cage(b, 1, 2);
            Cage(b, 13, 2);
            Hut(b, 12, 7, 16, 11, 12, 9);                             // treasure room, door on the west
            Treasure(b, rng, 15, 1, 9);
            b.Set(13, 1, 10, BlockType.Torch);
            Hut(b, 1, 8, 6, 11, 6, 9);                                // barracks, door on the east
            Supplies(b, rng, 2, 1, 9);
            b.Box(2, 1, 10, 4, 1, 10, BlockType.Planks);              // bunks
            b.Set(8, 1, 5, BlockType.Torch);
            b.Set(5, 1, 6, BlockType.Torch);
            b.Set(11, 1, 5, BlockType.Torch);

            b.AddGuard(8, 8, 11, GoblinKind.Crossbowman, 1f, "tower");
            b.AddGuard(9, 8, 12, GoblinKind.Crossbowman, 1f, "tower");
            b.AddGuard(7, 1, 1, GoblinKind.Warrior, 2f, "gate");
            b.AddGuard(10, 1, 1, GoblinKind.Warrior, 2f, "gate");
            b.AddGuard(6, 1, 4, GoblinKind.Bomber, 6f, "yard");
            b.AddGuard(12, 1, 5, GoblinKind.Bomber, 6f, "yard");
            b.AddGuard(4, 1, 9, GoblinKind.Warrior, 2f, "barracks");
            b.AddGuard(13, 1, 9, GoblinKind.Warrior, 1f, "treasure");
        }

        // ---- parts -----------------------------------------------------------------------------------

        /// <summary>Trampled dirt floor over the whole footprint and clear air above it.</summary>
        static void Yard(StructureBlueprint b, int w, int d, int clear)
        {
            b.Box(0, 0, 0, w - 1, 0, d - 1, BlockType.Dirt);
            b.Box(0, 1, 0, w - 1, clear, d - 1, BlockType.Air);
        }

        /// <summary>
        /// Log palisade 'h' high around the edge, every other post one higher (pointed top), a gate in the
        /// south wall (z = 0) from gx0 to gx1, and optionally a plank walkway one below the top on the inside.
        /// </summary>
        static void Palisade(StructureBlueprint b, int w, int d, int h, int gx0, int gx1, bool walkway)
        {
            for (int z = 0; z < d; z++)
                for (int x = 0; x < w; x++)
                {
                    bool edge = x == 0 || z == 0 || x == w - 1 || z == d - 1;
                    if (edge)
                    {
                        b.Box(x, 1, z, x, h, z, BlockType.Log);
                        if ((x + z) % 2 == 0) b.Set(x, h + 1, z, BlockType.Log);
                    }
                    else if (walkway && (x == 1 || z == 1 || x == w - 2 || z == d - 2))
                        b.Set(x, h - 1, z, BlockType.Planks);
                }
            b.Box(gx0, 1, 0, gx1, h - 1, 0, BlockType.Air);
            b.Box(gx0, h + 1, 0, gx1, h + 1, 0, BlockType.Air);
            b.Box(gx0 - 1, h + 1, 0, gx0 - 1, h + 2, 0, BlockType.Log);   // gate posts stand taller
            b.Box(gx1 + 1, h + 1, 0, gx1 + 1, h + 2, 0, BlockType.Log);
        }

        /// <summary>Two plank steps up to the back walkway (walkway at y 3, back wall at z = d - 1).</summary>
        static void WalkwayStairs(StructureBlueprint b, int x, int d)
        {
            b.Set(x, 1, d - 4, BlockType.Planks);
            b.Box(x, 1, d - 3, x, 2, d - 3, BlockType.Planks);
        }

        /// <summary>
        /// A square watchtower s x s, 'top' high: plank walls with log corners, hollow inside, a plank
        /// platform at y = top with battlements, arrow slits, and a door (2 high) at (doorX, doorZ).
        /// </summary>
        static void Tower(StructureBlueprint b, int x0, int z0, int s, int top, int doorX, int doorZ)
        {
            int x1 = x0 + s - 1, z1 = z0 + s - 1;
            b.Box(x0, 1, z0, x1, top - 1, z1, BlockType.Planks);
            b.Box(x0 + 1, 1, z0 + 1, x1 - 1, top - 1, z1 - 1, BlockType.Air);
            foreach (var (cx, cz) in new[] { (x0, z0), (x1, z0), (x0, z1), (x1, z1) })
                b.Box(cx, 1, cz, cx, top + 1, cz, BlockType.Log);
            b.Box(x0, top, z0, x1, top, z1, BlockType.Planks);
            for (int x = x0 + 1; x < x1; x++)
            {
                b.Set(x, top + 1, z0, (x - x0) % 2 == 0 ? BlockType.Planks : BlockType.Air);
                b.Set(x, top + 1, z1, (x - x0) % 2 == 0 ? BlockType.Planks : BlockType.Air);
            }
            for (int z = z0 + 1; z < z1; z++)
            {
                b.Set(x0, top + 1, z, (z - z0) % 2 == 0 ? BlockType.Planks : BlockType.Air);
                b.Set(x1, top + 1, z, (z - z0) % 2 == 0 ? BlockType.Planks : BlockType.Air);
            }
            b.Box(x0 + 1, top + 1, z0 + 1, x1 - 1, top + 2, z1 - 1, BlockType.Air);
            int mx = (x0 + x1) / 2, mz = (z0 + z1) / 2;
            b.Set(mx, top - 2, z0, BlockType.Air);      // arrow slits
            b.Set(mx, top - 2, z1, BlockType.Air);
            b.Set(x0, top - 2, mz, BlockType.Air);
            b.Set(x1, top - 2, mz, BlockType.Air);
            b.Box(doorX, 1, doorZ, doorX, 2, doorZ, BlockType.Air);
        }

        /// <summary>A 4 x 4 cage: log posts, glass bars, plank roof, two chickens inside.</summary>
        static void Cage(StructureBlueprint b, int x0, int z0)
        {
            b.Box(x0, 1, z0, x0 + 3, 2, z0 + 3, BlockType.Glass);
            b.Box(x0 + 1, 1, z0 + 1, x0 + 2, 2, z0 + 2, BlockType.Air);
            foreach (var (cx, cz) in new[] { (x0, z0), (x0 + 3, z0), (x0, z0 + 3), (x0 + 3, z0 + 3) })
                b.Box(cx, 1, cz, cx, 3, cz, BlockType.Log);
            b.Box(x0, 3, z0, x0 + 3, 3, z0 + 3, BlockType.Planks);
            b.AddMarker(MarkerKind.Chicken, x0 + 1, 1, z0 + 1, "caged chicken");
            b.AddMarker(MarkerKind.Chicken, x0 + 2, 1, z0 + 2, "caged chicken");
        }

        /// <summary>A plank hut from (x0, z0) to (x1, z1): plank floor, walls and roof, log corners, a door at (doorX, doorZ).</summary>
        static void Hut(StructureBlueprint b, int x0, int z0, int x1, int z1, int doorX, int doorZ)
        {
            b.Box(x0, 0, z0, x1, 0, z1, BlockType.Planks);
            b.Box(x0, 1, z0, x1, 3, z1, BlockType.Planks);
            b.Box(x0 + 1, 1, z0 + 1, x1 - 1, 3, z1 - 1, BlockType.Air);
            foreach (var (cx, cz) in new[] { (x0, z0), (x1, z0), (x0, z1), (x1, z1) })
                b.Box(cx, 1, cz, cx, 4, cz, BlockType.Log);
            b.Box(x0, 4, z0, x1, 4, z1, BlockType.Planks);
            b.Box(doorX, 1, doorZ, doorX, 2, doorZ, BlockType.Air);
        }

        /// <summary>The treasure crate: the special item, circuit boards and the fort's best loot.</summary>
        static void Treasure(StructureBlueprint b, System.Random rng, int x, int y, int z)
        {
            b.Set(x, y, z, BlockType.Crate);
            b.AddMarker(MarkerKind.LootCrate, x, y, z, "treasure",
                DungeonLoot.Roll(rng, DungeonLoot.FortTreasure, rng.Next(6, 9),
                    ItemStack.Of(ItemId.GoblinRelic, 1), ItemStack.Of(ItemId.ElectronicCircuit, rng.Next(2, 4))));
        }

        static void Supplies(StructureBlueprint b, System.Random rng, int x, int y, int z)
        {
            b.Set(x, y, z, BlockType.Crate);
            b.AddMarker(MarkerKind.LootCrate, x, y, z, "supplies", DungeonLoot.Roll(rng, DungeonLoot.Supplies, rng.Next(3, 6)));
        }
    }
}
