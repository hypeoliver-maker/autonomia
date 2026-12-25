using System;
using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    public enum GoblinMineRoom { Canteen, RestQuarters, Kitchen, Treasury, Hall }

    /// <summary>
    /// Design blueprints for an inhabited goblin mine. These can be previewed, rotated or composed by
    /// the future multi-chunk placer. No world queries or writes are performed here.
    ///
    /// All room modules have their floor at GroundY and a three-wide doorway facing -Z at their
    /// Entrance marker. The hall also has a doorway at +Z. Tunnel and overhang modules run along Z.
    /// Align neighboring doors at the same floor height, one block apart or overlapping their threshold.
    /// </summary>
    public static class GoblinMineDesign
    {
        public const int UpperFloor = 12, LowerFloor = 2;
        public const int RoomSize = 11;
        /// <summary>Where the goblin totem stands in the big mine: in the treasury, in front of the chests (TierTwoMines.Stamp).</summary>
        public static readonly Vector3Int TotemAt = new Vector3Int(29 + 6, LowerFloor + 1, 31 + 8);

        static StructureBlueprint New(int seed, string name, int floor)
        {
            return new StructureBlueprint
            {
                Kind = StructureKind.GoblinMineshaft, Layer = StructureLayer.RegularStone,
                Seed = seed, Name = name, GroundY = floor,
                ChunksPerStructure = TierTwoMines.Region * TierTwoMines.Region * 4,
                PlacementNote = "Timber walkway meets a regular-stone cave."
            };
        }

        /// <summary>
        /// A connected example mine spanning several chunks, with loops, forks, blind passages,
        /// two routes between levels, both break-room styles and a treasury below the working floor.
        /// The world placer can use this entire design or assemble independent pieces.
        /// </summary>
        public static StructureBlueprint Generate(int seed)
        {
            var b = New(seed, "Goblin mining complex", UpperFloor);
            var rng = new System.Random(seed);
            bool swapBreakRooms = rng.Next(2) == 0;
            b.Variant = swapBreakRooms ? 1 : 0;
            int kitchen = rng.Next(3);
            b.VariantName = "Kitchen in " + new[] { "front", "west", "east" }[kitchen] + " wing";
            var runs = new List<TunnelRun>();

            Path(b, runs, UpperFloor, (40, 0), (40, 64));
            Path(b, runs, UpperFloor, (40, 12), (10, 12), (10, 52), (40, 52));
            Path(b, runs, UpperFloor, (10, 24), (24, 24), (24, 40), (40, 40));
            Path(b, runs, UpperFloor, (10, 36), (2, 36));
            Path(b, runs, UpperFloor, (40, 16), (70, 16), (70, 50), (54, 50), (54, 64), (40, 64));
            Path(b, runs, UpperFloor, (40, 34), (61, 34), (61, 24), (70, 24));
            int bend = rng.Next(46, 52);
            Path(b, runs, UpperFloor, (40, 46), (bend, 46), (bend, 41), (59, 41),
                rng.Next(2) == 0 ? (59, 50) : (70, 41));
            int spur = rng.Next(28, 36);
            Path(b, runs, UpperFloor, (24, 40), (24, 46), (spur, 46));
            if (rng.Next(2) == 0) Path(b, runs, UpperFloor, (spur, 46), (spur, 52));
            Path(b, runs, UpperFloor, (70, 38), (81, 38), (81, 29));
            Path(b, runs, UpperFloor, (24, 52), (24, 60), (31, 60));

            Path(b, runs, LowerFloor, (8, 75), (73, 75));
            Path(b, runs, LowerFloor, (8, 75), (8, 12), (28, 12), (28, 28), (55, 28),
                (55, 10), (73, 10), (73, 56), (55, 56), (55, 75));
            Path(b, runs, LowerFloor, (8, 46), (24, 46), (24, 60), (41, 60), (41, 44), (55, 44), (55, 56));
            Path(b, runs, LowerFloor, (8, 32), (18, 32), (18, 38), (24, 38), (24, 46));
            int fork = rng.Next(61, 69);
            Path(b, runs, LowerFloor, (73, 37), (fork, 37), (fork, rng.Next(2) == 0 ? 48 : 28));
            if (rng.Next(2) == 0) Path(b, runs, LowerFloor, (41, 60), (41, 75));
            Path(b, runs, LowerFloor, (34, 28), (34, 30)); // treasury access
            Path(b, runs, LowerFloor, (8, 63), (10, 63)); // western stair landing
            Path(b, runs, LowerFloor, (28, 12), (28, 4), (39, 4));
            Path(b, runs, LowerFloor, (55, 56), (62, 56), (62, 67));

            DressTunnels(b, runs, rng);
            OreFaces(b, runs, rng);
            Ramp(b, 40, 65);
            Ramp(b, 10, 53);

            var first = swapBreakRooms ? GoblinMineRoom.RestQuarters : GoblinMineRoom.Canteen;
            var second = swapBreakRooms ? GoblinMineRoom.Canteen : GoblinMineRoom.RestQuarters;
            var rooms = new[] { first, second, GoblinMineRoom.Kitchen };
            rooms[2] = rooms[kitchen];
            rooms[kitchen] = GoblinMineRoom.Kitchen;
            CopyRoom(b, CreateRoom(rooms[0], rng.Next()).Rotated(2), 17, UpperFloor, 1);
            CopyRoom(b, CreateRoom(rooms[1], rng.Next()).Rotated(1), 11, UpperFloor, 28);
            CopyRoom(b, CreateRoom(GoblinMineRoom.Hall, rng.Next()), 35, UpperFloor, 20);
            CopyRoom(b, CreateRoom(rooms[2], rng.Next()), 47, UpperFloor, 17);
            CopyRoom(b, CreateRoom(GoblinMineRoom.Treasury, rng.Next()), 29, LowerFloor, 31);

            // These passages may meet a cave or an overhang. The placer decides which ones actually open.
            b.AddMarker(MarkerKind.Entrance, 40, UpperFloor + 1, 0, "primary mine entrance");
            b.AddMarker(MarkerKind.Entrance, 2, UpperFloor + 1, 36, "outer cave opening 1");
            b.AddMarker(MarkerKind.Entrance, 81, UpperFloor + 1, 29, "outer cave opening 2");
            b.AddMarker(MarkerKind.Entrance, 39, LowerFloor + 1, 4, "lower cave opening");

            b.AddGuard(10, UpperFloor + 1, 18, GoblinKind.Bomber, 10f, "west mining crew");
            b.AddGuard(70, UpperFloor + 1, 31, GoblinKind.Bomber, 10f, "east mining crew");
            b.AddGuard(8, LowerFloor + 1, 32, GoblinKind.Bomber, 12f, "deep mining crew");
            b.AddGuard(55, LowerFloor + 1, 65, GoblinKind.Warrior, 5f, "lower passage patrol");
            foreach (var (x, z) in new[] { (40, 2), (40, 10), (32, 12), (47, 16), (10, 48), (54, 59), (40, 56) })
                b.AddGuard(x, UpperFloor + 1, z, GoblinKind.Warrior, 6f, "shift patrol");
            foreach (var (x, z) in new[] { (40, 17), (61, 34), (24, 37) })
                b.AddGuard(x, UpperFloor + 1, z, GoblinKind.Crossbowman, 4f, "lookout");
            foreach (var (x, z) in new[] { (16, 75), (43, 75), (73, 40), (34, 28), (24, 55), (55, 22) })
                b.AddGuard(x, LowerFloor + 1, z, GoblinKind.Warrior, 6f, "deep patrol");
            return b.Finish();
        }

        /// <summary>Individual furnished room. Both break rooms use the same doorway and dimensions.</summary>
        public static StructureBlueprint CreateRoom(GoblinMineRoom room, int seed)
        {
            var b = New(seed, room.ToString(), 0);
            var rng = new System.Random(seed);
            int roof = room == GoblinMineRoom.Hall ? 7 : 5;
            var wall = room == GoblinMineRoom.Treasury ? BlockType.RuinBrick : BlockType.SoftStone;
            b.Room(0, 0, 0, 10, roof, 10, wall);
            b.Box(1, 0, 1, 9, 0, 9, room == GoblinMineRoom.Treasury ? BlockType.BasaltBricks : BlockType.Planks);
            Doorway(b, 0);
            if (room == GoblinMineRoom.Hall) Doorway(b, 10);

            // Exposed timber framing divides each room into three bays.
            foreach (int z in new[] { 1, 5, 9 })
            {
                foreach (int x in new[] { 1, 9 }) b.Box(x, 1, z, x, roof - 2, z, BlockType.Log);
                b.Box(1, roof - 1, z, 9, roof - 1, z, BlockType.Log);
            }
            b.Set(2, 1, 2, BlockType.Lantern);
            b.Set(8, 1, 8, BlockType.Lantern);

            switch (room)
            {
                case GoblinMineRoom.Canteen:
                    // Communal mess: broad table, mismatched benches, dirty corners and food storage.
                    b.Box(4, 1, 4, 6, 1, 7, BlockType.Planks);
                    b.Box(2, 1, 4, 2, 1, 7, BlockType.Log);
                    b.Box(8, 1, 4, 8, 1, 6, BlockType.Log);
                    b.Set(8, 1, 7, BlockType.RubberLog);
                    b.Set(4, 2, 6, BlockType.Torch);
                    Crate(b, 3, 1, 9, "leftover lunch", ItemStack.Of(ItemId.CookedChicken, 2), ItemStack.Of(ItemId.Berries, 4));
                    b.Set(7, 1, 9, BlockType.CraftingTable);
                    b.AddGuard(5, 1, 3, GoblinKind.Warrior, 3f, "miner on meal break");
                    break;
                case GoblinMineRoom.RestQuarters:
                    // Quiet corner: plank bunks, a patched bench, personal kit and a repair station.
                    for (int z = 3; z <= 8; z += 5)
                    {
                        b.Box(1, 1, z, 3, 1, z, BlockType.Planks);
                        b.Box(7, 1, z, 9, 1, z, BlockType.Planks);
                        b.Set(1, 2, z, BlockType.Log);
                        b.Set(9, 2, z, BlockType.Log);
                    }
                    b.Box(3, 1, 5, 4, 1, 5, BlockType.Log);
                    b.Set(6, 1, 5, BlockType.CraftingTable);
                    b.Set(7, 1, 7, BlockType.Lantern);
                    Crate(b, 5, 1, 9, "miners' personal kit", ItemStack.Of(ItemId.Stick, 4), ItemStack.Of(BlockType.Torch, 3));
                    b.AddGuard(5, 1, 7, GoblinKind.Warrior, 2f, "miner resting between shifts");
                    break;
                case GoblinMineRoom.Kitchen:
                    b.Box(2, 0, 7, 8, 0, 9, BlockType.RuinBrick);
                    b.Box(3, 1, 9, 4, 1, 9, BlockType.ClayKiln);
                    b.Box(3, 2, 9, 4, 3, 9, BlockType.RuinBrick);
                    b.Box(6, 1, 9, 7, 1, 9, BlockType.CraftingTable);
                    b.Box(3, 1, 5, 6, 1, 5, BlockType.Planks);
                    Crate(b, 1, 1, 4, "raw ingredients", ItemStack.Of(ItemId.RawChicken, 4), ItemStack.Of(ItemId.Berries, 6));
                    Crate(b, 9, 1, 7, "cooking fuel", ItemStack.Of(ItemId.Coal, 4), ItemStack.Of(ItemId.Stick, 3));
                    Crate(b, 8, 1, 3, "prepared meals", ItemStack.Of(ItemId.CookedChicken, 3));
                    break;
                case GoblinMineRoom.Treasury:
                    b.Box(2, 0, 7, 8, 0, 9, BlockType.PolishedBasalt);
                    foreach (int x in new[] { 2, 8 }) b.Box(x, 1, 7, x, 3, 7, BlockType.MarblePillar);
                    b.Box(3, 4, 7, 7, 4, 7, BlockType.ChiseledMarble);
                    Crate(b, 3, 1, 9, "mining payroll", DungeonLoot.Roll(rng, DungeonLoot.Mine, 3));
                    Crate(b, 5, 1, 9, "foreman's valuables", DungeonLoot.Roll(rng, DungeonLoot.Mine, 4, ItemStack.Of(ItemId.ElectronicCircuit)));
                    Crate(b, 7, 1, 9, "sorted ore", DungeonLoot.Roll(rng, DungeonLoot.Mine, 3));
                    b.AddGuard(5, 1, 6, GoblinKind.Crossbowman, 2f, "treasury guard");
                    break;
                case GoblinMineRoom.Hall:
                    // Tall loading hall with an open central aisle and ore/supply bays on either side.
                    b.Box(4, 0, 0, 6, 0, 10, BlockType.RuinBrick);
                    b.Box(1, 1, 3, 2, 1, 4, BlockType.Planks);
                    b.Box(8, 1, 6, 9, 1, 7, BlockType.Planks);
                    b.Set(2, 2, 3, BlockType.CraftingTable);
                    b.Set(8, 2, 7, BlockType.Anvil);
                    Crate(b, 2, 1, 7, "ore ready for hauling", DungeonLoot.Roll(rng, DungeonLoot.Mine, 2));
                    Crate(b, 8, 1, 3, "shift supplies", DungeonLoot.Roll(rng, DungeonLoot.Supplies, 2));
                    b.AddGuard(5, 1, 5, GoblinKind.Warrior, 4f, "hall foreman");
                    break;
            }
            b.AddMarker(MarkerKind.Entrance, 5, 1, 0, "room doorway");
            if (room == GoblinMineRoom.Hall) b.AddMarker(MarkerKind.Entrance, 5, 1, 10, "hall exit");
            return b.Finish();
        }

        /// <summary>Reusable straight tunnel. Rotate and join it to other tunnel or room doors.</summary>
        public static StructureBlueprint CreateTunnel(int seed, int length)
        {
            if (length < 3) throw new ArgumentOutOfRangeException(nameof(length));
            var b = New(seed, "Timbered mining tunnel", 0);
            var runs = new List<TunnelRun>();
            Path(b, runs, 0, (1, 0), (1, length - 1));
            DressTunnels(b, runs, new System.Random(seed));
            b.AddMarker(MarkerKind.Entrance, 1, 1, 0, "tunnel entrance");
            b.AddMarker(MarkerKind.Entrance, 1, 1, length - 1, "tunnel exit");
            return b.Finish();
        }

        /// <summary>A right-angle bend, opening at -Z and +X. Use rotation for other directions.</summary>
        public static StructureBlueprint CreateCorner(int seed)
        {
            var b = New(seed, "Mine tunnel bend", 0);
            var runs = new List<TunnelRun>();
            Path(b, runs, 0, (1, 0), (1, 6), (7, 6));
            DressTunnels(b, runs, new System.Random(seed));
            b.AddMarker(MarkerKind.Entrance, 1, 1, 0, "bend entrance");
            b.AddMarker(MarkerKind.Entrance, 7, 1, 6, "bend exit");
            return b.Finish();
        }

        /// <summary>Three-way or four-way junction, with the same tunnel width and floor level.</summary>
        public static StructureBlueprint CreateJunction(int seed, bool fourWay)
        {
            var b = New(seed, fourWay ? "Mine crossroads" : "Mine T-junction", 0);
            var runs = new List<TunnelRun>();
            Path(b, runs, 0, (4, 0), (4, 8));
            Path(b, runs, 0, (0, 4), (fourWay ? 8 : 4, 4));
            DressTunnels(b, runs, new System.Random(seed));
            b.AddMarker(MarkerKind.Entrance, 4, 1, 0, "junction entrance");
            b.AddMarker(MarkerKind.Entrance, 4, 1, 8, "straight passage");
            b.AddMarker(MarkerKind.Entrance, 0, 1, 4, "side passage");
            if (fourWay) b.AddMarker(MarkerKind.Entrance, 8, 1, 4, "opposite passage");
            return b.Finish();
        }

        /// <summary>Descending passage with a landing at each end. GroundY is the upper floor.</summary>
        public static StructureBlueprint CreateStair(int seed, int height)
        {
            if (height < 1) throw new ArgumentOutOfRangeException(nameof(height));
            var b = New(seed, "Mine descending passage", height);
            for (int z = 0; z <= height + 1; z++)
            {
                int floor = Math.Max(0, height - z);
                StairCell(b, 1, z, floor);
            }
            b.AddMarker(MarkerKind.Entrance, 1, height + 1, 0, "upper landing");
            b.AddMarker(MarkerKind.Entrance, 1, 1, height + 1, "lower landing");
            return b.Finish();
        }

        /// <summary>
        /// Exposed timber walkway for natural cave air, with alternating open railings and chunky
        /// trestles. A through bridge has a second opening; a dead-end platform has a fenced end.
        /// GroundY is six blocks above the lowest support level. Only the deck's walking clearance
        /// is explicitly marked as air; no cave-shaped volume is carved.
        /// </summary>
        public static StructureBlueprint CreateOverhang(int seed, int length, bool throughBridge)
        {
            if (length < 8) throw new ArgumentOutOfRangeException(nameof(length));
            const int floor = 6;
            var b = New(seed, throughBridge ? "Cave crossing" : "Dead-end cave platform", floor);
            var rng = new System.Random(seed);
            b.Box(0, floor, 0, 4, floor, length - 1, BlockType.Planks);
            b.Box(1, floor + 1, 0, 3, floor + 3, length - 1, BlockType.Air);
            for (int z = 0; z < length; z++)
            {
                bool openEnd = z == 0 || throughBridge && z == length - 1;
                if (!openEnd)
                {
                    if (z % 7 != 3) b.Set(0, floor + 1, z, BlockType.WoodFence);
                    if (z % 9 != 4) b.Set(4, floor + 1, z, BlockType.WoodFence);
                }
                if (z % 6 != 2) continue;
                foreach (int x in new[] { 0, 4 })
                    b.Box(x, rng.Next(2), z, x, floor, z, BlockType.Log);
                b.Box(0, floor - 2, z, 4, floor - 2, z, BlockType.Log);
                b.Set(z % 12 == 2 ? 1 : 3, floor + 1, z, BlockType.Lantern);
            }
            if (!throughBridge)
            {
                b.Box(0, floor + 1, length - 1, 4, floor + 1, length - 1, BlockType.WoodFence);
                b.Box(0, floor, length - 3, 4, floor, length - 1, BlockType.Log);
            }
            b.AddMarker(MarkerKind.Entrance, 2, floor + 1, 0, "walkway joining mine");
            if (throughBridge) b.AddMarker(MarkerKind.Entrance, 2, floor + 1, length - 1, "opposite cave wall");
            return b.Finish();
        }

        static void Doorway(StructureBlueprint b, int z)
        {
            b.Box(4, 0, z, 6, 0, z, BlockType.Planks);
            b.Box(4, 1, z, 6, 3, z, BlockType.Air);
            b.Box(3, 1, z, 3, 3, z, BlockType.Log);
            b.Box(7, 1, z, 7, 3, z, BlockType.Log);
            b.Box(3, 4, z, 7, 4, z, BlockType.Log);
        }

        static void Crate(StructureBlueprint b, int x, int y, int z, string tag, params ItemStack[] loot)
        {
            b.Set(x, y, z, BlockType.Crate);
            b.AddMarker(MarkerKind.LootCrate, x, y, z, tag, loot);
        }

        static void CopyRoom(StructureBlueprint target, StructureBlueprint room, int x, int floor, int z)
        {
            var offset = new Vector3Int(x, floor, z);
            foreach (var block in room.Blocks)
            {
                var p = block.Pos + offset;
                target.Set(p.x, p.y, p.z, block.Block);
            }
            foreach (var marker in room.Markers)
            {
                var p = marker.Pos + offset;
                if (marker.Kind == MarkerKind.GoblinSpawn)
                    target.AddGuard(p.x, p.y, p.z, marker.Guard, marker.Leash, marker.Tag);
                if (marker.Kind == MarkerKind.LootCrate)
                    target.AddMarker(marker.Kind, p.x, p.y, p.z, marker.Tag, marker.Loot);
            }
        }

        struct TunnelRun
        {
            public bool AlongX;
            public int Start, End, Center, Floor;
            public Vector3Int At(int a, int side, int height) =>
                AlongX ? new Vector3Int(a, Floor + height, Center + side) : new Vector3Int(Center + side, Floor + height, a);
        }

        static void Path(StructureBlueprint b, List<TunnelRun> runs, int floor, params (int x, int z)[] points)
        {
            for (int i = 1; i < points.Length; i++)
            {
                var a = points[i - 1];
                var c = points[i];
                bool alongX = a.z == c.z;
                var run = new TunnelRun
                {
                    AlongX = alongX, Floor = floor, Center = alongX ? a.z : a.x,
                    Start = Math.Min(alongX ? a.x : a.z, alongX ? c.x : c.z),
                    End = Math.Max(alongX ? a.x : a.z, alongX ? c.x : c.z)
                };
                runs.Add(run);
                for (int p = run.Start; p <= run.End; p++)
                    for (int side = -1; side <= 1; side++)
                    {
                        var cell = run.At(p, side, 0);
                        b.Set(cell.x, cell.y, cell.z, p % 7 < 4 ? BlockType.Planks : BlockType.SoftStone);
                        b.Box(cell.x, cell.y + 1, cell.z, cell.x, cell.y + 4, cell.z, BlockType.Air);
                    }
            }
        }

        static bool Air(StructureBlueprint b, Vector3Int p) => b.TryGet(p, out var type) && type == BlockType.Air;

        static void DressTunnels(StructureBlueprint b, List<TunnelRun> runs, System.Random rng)
        {
            foreach (var run in runs)
                for (int a = run.Start + 2; a <= run.End - 2; a++)
                {
                    // Never put timber across a junction into another corridor.
                    if (Air(b, run.At(a, -2, 1)) || Air(b, run.At(a, 2, 1))) continue;
                    if ((a - run.Start) % 5 == 2)
                    {
                        foreach (int side in new[] { -1, 1 })
                        {
                            var p = run.At(a, side, 1);
                            b.Box(p.x, p.y, p.z, p.x, p.y + 2, p.z, BlockType.Log);
                        }
                        for (int side = -1; side <= 1; side++)
                        {
                            var p = run.At(a, side, 4);
                            b.Set(p.x, p.y, p.z, BlockType.Planks);
                        }
                    }
                    else if ((a - run.Start) % 11 == 4)
                    {
                        var p = run.At(a, rng.Next(2) == 0 ? -1 : 1, 1);
                        b.Set(p.x, p.y, p.z, BlockType.Torch);
                    }
                }
        }

        static void OreFaces(StructureBlueprint b, List<TunnelRun> runs, System.Random rng)
        {
            var ores = new[] { BlockType.CoalOre, BlockType.IronOre, BlockType.CopperOre };
            foreach (var run in runs)
            {
                if (run.End - run.Start < 9) continue;
                int a = rng.Next(run.Start + 4, run.End - 3);
                int side = rng.Next(2) == 0 ? -2 : 2;
                var p = run.At(a, side, 1);
                var high = p + Vector3Int.up;
                // Ore goes in a wall beside an existing passage, never in the passage itself.
                if (b.Has(p.x, p.y, p.z) || b.Has(high.x, high.y, high.z)) continue;
                var ore = ores[rng.Next(ores.Length)];
                b.Set(p.x, p.y, p.z, ore);
                b.Set(high.x, high.y, high.z, ore);
            }
        }

        static void Ramp(StructureBlueprint b, int x, int startZ)
        {
            for (int i = 0; i < UpperFloor - LowerFloor; i++)
            {
                int floor = UpperFloor - 1 - i, z = startZ + i;
                StairCell(b, x, z, floor);
            }
        }

        static void StairCell(StructureBlueprint b, int x, int z, int floor)
        {
            b.Box(x - 1, floor, z, x + 1, floor, z, BlockType.Planks);
            b.Box(x - 1, floor + 1, z, x + 1, floor + 4, z, BlockType.Air);
        }
    }
}
