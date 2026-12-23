using System.Collections.Generic;

namespace Autonomia
{
    /// <summary>
    /// A mineshaft in soft stone (tier 1). Two kinds share the same layouts:
    ///  - Abandoned: broken and missing supports, rubble, a caved-in tunnel, no light, old crates.
    ///  - Goblin (working): every support standing, torches, crates of fresh ore, and a crew of goblins:
    ///    bombers that roam the tunnels plus warriors and a crossbowman on guard.
    ///
    /// Shape: level A with a long entry tunnel, a ramp down to level B 8 blocks lower. Tunnels are 3 wide
    /// and 3 high with log posts and plank beams every 4 blocks. Exposed ore shows in the walls. There is
    /// no way up to the surface: the placer puts the mine deep underground where a cave breaks into it, so
    /// you only find it by exploring the caves (or by digging into it). Four layouts (Variant):
    ///   0 Crossroads  1 Comb (parallel side tunnels)  2 Storeroom (a big room on A, a loop on B)  3 Ore cavern
    /// Footprint 18 x 18. y 0 = level B floor, y 8 = level A floor (GroundY).
    /// </summary>
    public static class Mineshaft
    {
        public const int Variants = 4;
        public const int Size = 18, FloorA = 8, FloorB = 0;
        static readonly string[] Names = { "Crossroads", "Comb", "Storeroom", "Ore cavern" };

        struct Support { public bool AlongX; public int A, C, Floor; }

        public static StructureBlueprint Generate(int seed, bool abandoned) => Generate(seed, (int)((uint)seed % Variants), abandoned);

        public static StructureBlueprint Generate(int seed, int variant, bool abandoned)
        {
            variant = ((variant % Variants) + Variants) % Variants;
            var kind = abandoned ? StructureKind.AbandonedMineshaft : StructureKind.GoblinMineshaft;
            var b = new StructureBlueprint
            {
                Kind = kind,
                Layer = StructureLayer.SoftStone,
                Name = abandoned ? "Abandoned mineshaft" : "Goblin mineshaft",
                Seed = seed,
                Variant = variant,
                VariantName = Names[variant],
                GroundY = FloorA,
                ChunksPerStructure = DungeonSettings.ChunksPer(kind),
                PlacementNote = "Deep in soft stone with rock all round it and no way up to the surface; placed where a cave breaks into its tunnels. Rock not listed stays as it is.",
            };
            var rng = new System.Random(unchecked(seed * 4241 + (abandoned ? 17 : 29)));
            var supports = new List<Support>();
            var spots = new List<(int x, int y, int z)>();   // corridor centre cells for rubble, ore and guards

            // Shared frame: corridor A, the long entry tunnel (where a cave usually breaks in), the ramp
            // down, corridor B. No way up to the surface: you find a mine by exploring the caves.
            Corridor(b, supports, spots, true, 3, 1, 16, FloorA);
            Corridor(b, supports, spots, false, 2, 5, 17, FloorA);
            b.AddMarker(MarkerKind.Entrance, 2, FloorA + 1, 17, "end of the entry tunnel (toward the caves)");
            Stairs(b, 15, 5, 12, FloorA - 1, -1, BlockType.SoftStone);              // ramp down to level B
            Corridor(b, supports, spots, true, 14, 1, 16, FloorB);

            (int x, int y, int z) branchEndA, branchEndB;
            switch (variant)
            {
                case 0:
                    Corridor(b, supports, spots, false, 9, 5, 15, FloorA);
                    Corridor(b, supports, spots, false, 8, 1, 12, FloorB);
                    Corridor(b, supports, spots, true, 2, 1, 13, FloorB);
                    branchEndA = (9, FloorA + 1, 15); branchEndB = (1, FloorB + 1, 2);
                    break;
                case 1:
                    Corridor(b, supports, spots, false, 6, 5, 14, FloorA);
                    Corridor(b, supports, spots, false, 11, 5, 14, FloorA);
                    Corridor(b, supports, spots, false, 4, 1, 12, FloorB);
                    Corridor(b, supports, spots, false, 11, 1, 12, FloorB);
                    branchEndA = (11, FloorA + 1, 14); branchEndB = (4, FloorB + 1, 1);
                    break;
                case 2:
                    Corridor(b, supports, spots, false, 8, 5, 6, FloorA);
                    Room(b, 5, 7, 11, 12, FloorA, 4);
                    Corridor(b, supports, spots, true, 2, 1, 13, FloorB);
                    Corridor(b, supports, spots, false, 2, 4, 12, FloorB);
                    Corridor(b, supports, spots, false, 12, 4, 12, FloorB);
                    branchEndA = (10, FloorA + 1, 11); branchEndB = (12, FloorB + 1, 1);
                    break;
                default:
                    Corridor(b, supports, spots, false, 9, 5, 12, FloorA);
                    Room(b, 4, 3, 12, 10, FloorB, 5);
                    Corridor(b, supports, spots, false, 8, 11, 12, FloorB);
                    branchEndA = (9, FloorA + 1, 12); branchEndB = (5, FloorB + 1, 4);
                    for (int i = 0; i < 6; i++) OreInRoomWall(b, rng, 4, 3, 12, 10, FloorB);
                    break;
            }

            PlaceSupports(b, rng, supports, abandoned);

            // Where a maze may go on from this mine: both ends of the two long corridors, and its long side.
            void Door(int i, int x, int floor, int z, int dx, int dz)
            {
                b.AddMarker(MarkerKind.MazeDoor, x, floor, z, "maze " + i);
                b.AddMarker(MarkerKind.MazeDoorFrom, x - dx, floor, z - dz, "maze " + i);
            }
            Door(0, 1, FloorA, 3, -1, 0);
            Door(1, 1, FloorB, 14, -1, 0);
            Door(2, 16, FloorB, 14, 1, 0);
            Door(3, 9, FloorA, 2, 0, -1);

            // Ore left in the walls.
            for (int i = 0; i < 6; i++) OreInWall(b, rng, spots);

            if (abandoned) Abandon(b, rng, spots, branchEndB);
            else Staff(b, rng, spots, branchEndA, branchEndB);

            // Crates (old supplies, or the crew's ore).
            var table = abandoned ? DungeonLoot.OldMine : DungeonLoot.Mine;
            Crate(b, rng, table, 16, FloorA + 1, 2, true);
            Crate(b, rng, table, 1, FloorB + 1, 15, false);
            if (!abandoned) Crate(b, rng, table, branchEndA.x, branchEndA.y, branchEndA.z, false);
            return b.Finish();
        }

        // ---- carving -------------------------------------------------------------------------------

        /// <summary>A tunnel 3 wide and 3 high along x (or z) at centre line c, from a0 to a1, floor at 'floor'.</summary>
        static void Corridor(StructureBlueprint b, List<Support> supports, List<(int, int, int)> spots, bool alongX, int c, int a0, int a1, int floor)
        {
            for (int a = a0; a <= a1; a++)
            {
                for (int w = -1; w <= 1; w++)
                {
                    int x = alongX ? a : c + w, z = alongX ? c + w : a;
                    if (!IsAir(b, x, floor, z)) b.Set(x, floor, z, BlockType.SoftStone);
                    b.Box(x, floor + 1, z, x, floor + 3, z, BlockType.Air);
                }
                if ((a - a0) % 4 == 2) supports.Add(new Support { AlongX = alongX, A = a, C = c, Floor = floor });
                else spots.Add(alongX ? (a, floor + 1, c) : (c, floor + 1, a));
            }
        }

        static bool IsAir(StructureBlueprint b, int x, int y, int z) =>
            b.TryGet(new UnityEngine.Vector3Int(x, y, z), out var t) && t == BlockType.Air;

        /// <summary>A room: floor, and air 'height' high above it.</summary>
        static void Room(StructureBlueprint b, int x0, int z0, int x1, int z1, int floor, int height)
        {
            b.Box(x0, floor, z0, x1, floor, z1, BlockType.SoftStone);
            b.Box(x0, floor + 1, z0, x1, floor + height, z1, BlockType.Air);
        }

        /// <summary>Stairs (or a ramp) 2 wide along +z at x0..x0+1: the floor changes by dy per block.</summary>
        static void Stairs(StructureBlueprint b, int x0, int z0, int z1, int startFloor, int dy, BlockType step)
        {
            for (int z = z0; z <= z1; z++)
            {
                int f = startFloor + (z - z0) * dy;
                b.Box(x0, f, z, x0 + 1, f, z, step);
                b.Box(x0, f + 1, z, x0 + 1, f + 3, z, BlockType.Air);
            }
        }

        /// <summary>
        /// Log posts on both sides and a plank beam across the ceiling. A post is left out where another
        /// tunnel opens beside it. Abandoned mines lose some supports and have some half-broken ones.
        /// </summary>
        static void PlaceSupports(StructureBlueprint b, System.Random rng, List<Support> supports, bool abandoned)
        {
            foreach (var s in supports)
            {
                double roll = rng.NextDouble();
                if (abandoned && roll < 0.3) continue;
                bool broken = abandoned && roll < 0.5;
                int placed = 0;
                for (int side = -1; side <= 1; side += 2)
                {
                    if (broken && side == 1) break;
                    int px = s.AlongX ? s.A : s.C + side, pz = s.AlongX ? s.C + side : s.A;
                    int ox = s.AlongX ? s.A : s.C + 2 * side, oz = s.AlongX ? s.C + 2 * side : s.A;
                    if (IsAir(b, ox, s.Floor + 1, oz)) continue;     // another tunnel opens here
                    b.Box(px, s.Floor + 1, pz, px, s.Floor + 2, pz, BlockType.Log);
                    placed++;
                }
                if (placed == 2)
                    for (int w = -1; w <= 1; w++)
                        b.Set(s.AlongX ? s.A : s.C + w, s.Floor + 3, s.AlongX ? s.C + w : s.A, BlockType.Planks);
            }
        }

        // ---- dressing ------------------------------------------------------------------------------

        // No tin: tin is only found by strip mining, never in an open wall.
        static readonly BlockType[] WallOres = { BlockType.CoalOre, BlockType.CoalOre, BlockType.IronOre, BlockType.CopperOre };

        /// <summary>A small patch of ore (2-3 blocks) showing in a tunnel wall next to a random corridor cell.</summary>
        static void OreInWall(StructureBlueprint b, System.Random rng, List<(int x, int y, int z)> spots)
        {
            if (spots.Count == 0) return;
            var (x, y, z) = spots[rng.Next(spots.Count)];
            var ore = WallOres[rng.Next(WallOres.Length)];
            // Look sideways for the first rock block (not listed) next to the tunnel.
            for (int d = 0; d < 4; d++)
            {
                int dx = d == 0 ? 1 : d == 1 ? -1 : 0, dz = d == 2 ? 1 : d == 3 ? -1 : 0;
                for (int k = 1; k <= 3; k++)
                {
                    int wx = x + dx * k, wz = z + dz * k;
                    if (wx < 0 || wz < 0 || wx >= Size || wz >= Size) break;
                    if (b.Has(wx, y, wz)) continue;
                    b.Set(wx, y, wz, ore);
                    if (!b.Has(wx, y + 1, wz)) b.Set(wx, y + 1, wz, ore);
                    if (rng.NextDouble() < 0.5 && !b.Has(wx + dz, y, wz + dx) && wx + dz >= 0 && wx + dz < Size && wz + dx >= 0 && wz + dx < Size)
                        b.Set(wx + dz, y, wz + dx, ore);
                    return;
                }
            }
        }

        static void OreInRoomWall(StructureBlueprint b, System.Random rng, int x0, int z0, int x1, int z1, int floor)
        {
            var ore = WallOres[rng.Next(WallOres.Length)];
            int y = floor + 1 + rng.Next(3);
            int side = rng.Next(4);
            int x = side < 2 ? (side == 0 ? x0 - 1 : x1 + 1) : x0 + rng.Next(x1 - x0 + 1);
            int z = side >= 2 ? (side == 2 ? z0 - 1 : z1 + 1) : z0 + rng.Next(z1 - z0 + 1);
            if (x < 0 || z < 0 || x >= Size || z >= Size || b.Has(x, y, z)) return;
            b.Set(x, y, z, ore);
            if (!b.Has(x, y + 1, z)) b.Set(x, y + 1, z, ore);
        }

        /// <summary>Abandoned: rubble heaps across some tunnels (1 high, you can hop over) and one caved-in tunnel end.</summary>
        static void Abandon(StructureBlueprint b, System.Random rng, List<(int x, int y, int z)> spots, (int x, int y, int z) caveIn)
        {
            for (int i = 0; i < 4 && spots.Count > 0; i++)
            {
                var (x, y, z) = spots[rng.Next(spots.Count)];
                if (x <= 2 || x >= 15) continue;     // keep the stair and ramp mouths clear
                // Only on a stretch with headroom to jump onto it and over it: no support beam within two
                // blocks along the tunnel (you can't jump under a beam).
                bool alongX = IsAir(b, x + 1, y + 1, z) && IsAir(b, x - 1, y + 1, z);
                bool room = true;
                for (int d = -2; d <= 2; d++)
                    if (!IsAir(b, alongX ? x + d : x, y + 2, alongX ? z : z + d)) room = false;
                if (!room) continue;
                for (int d = -1; d <= 1; d++)
                {
                    if (IsAir(b, x + d, y, z) && IsAir(b, x + d, y + 2, z)) b.Set(x + d, y, z, BlockType.SoftStone);
                    if (IsAir(b, x, y, z + d) && IsAir(b, x, y + 2, z + d)) b.Set(x, y, z + d, BlockType.SoftStone);
                }
            }
            // The cave-in: rock fills the last blocks of one tunnel.
            for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++)
                    for (int y = caveIn.y; y <= caveIn.y + 2; y++)
                        if (IsAir(b, caveIn.x + dx, y, caveIn.z + dz)) b.Set(caveIn.x + dx, y, caveIn.z + dz, BlockType.SoftStone);
        }

        /// <summary>A working mine: torches along the tunnels and the goblin crew.</summary>
        static void Staff(StructureBlueprint b, System.Random rng, List<(int x, int y, int z)> spots, (int x, int y, int z) endA, (int x, int y, int z) endB)
        {
            for (int i = 0; i < spots.Count; i += 5)
            {
                var (x, y, z) = spots[i];
                foreach (var (tx, tz) in new[] { (x + 1, z), (x, z + 1) })
                    if (IsAir(b, tx, y, tz) && IsAir(b, tx, y + 1, tz) && !IsAir(b, tx + (tx - x), y, tz + (tz - z)))
                    {
                        b.Set(tx, y, tz, BlockType.Torch);
                        break;
                    }
            }
            Guard(b, 8, FloorA + 1, 3, GoblinKind.Bomber, 10f, "roaming bomber (level A)");
            Guard(b, 6, FloorB + 1, 14, GoblinKind.Bomber, 10f, "roaming bomber (level B)");
            Guard(b, endB.x, endB.y, endB.z, GoblinKind.Bomber, 8f, "roaming bomber (side tunnel)");
            Guard(b, 4, FloorA + 1, 3, GoblinKind.Warrior, 3f, "foreman");
            Guard(b, 13, FloorB + 1, 14, GoblinKind.Warrior, 3f, "guard");
            Guard(b, 2, FloorB + 1, 14, GoblinKind.Crossbowman, 2f, "lookout");
        }

        /// <summary>Adds a guard on the nearest free tunnel cell (open air, solid floor) along the corridor.</summary>
        static void Guard(StructureBlueprint b, int x, int y, int z, GoblinKind kind, float leash, string tag)
        {
            for (int k = 0; k < 4; k++)
                foreach (var (gx, gz) in new[] { (x + k, z), (x - k, z), (x, z + k), (x, z - k) })
                    if (IsAir(b, gx, y, gz) && IsAir(b, gx, y + 1, gz) && b.TryGet(new UnityEngine.Vector3Int(gx, y - 1, gz), out var floor) && BlockInfo.IsSolid(floor))
                    {
                        b.AddGuard(gx, y, gz, kind, leash, tag);
                        return;
                    }
        }

        static void Crate(StructureBlueprint b, System.Random rng, DungeonLoot.Entry[] table, int x, int y, int z, bool withCircuit)
        {
            b.Set(x, y, z, BlockType.Crate);
            var loot = withCircuit
                ? DungeonLoot.Roll(rng, table, rng.Next(3, 6), ItemStack.Of(ItemId.ElectronicCircuit, 1))
                : DungeonLoot.Roll(rng, table, rng.Next(3, 6));
            b.AddMarker(MarkerKind.LootCrate, x, y, z, "mine crate", loot);
        }
    }
}
