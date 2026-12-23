using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// A goblin maze (Oliver, 23 Dec 2026): the tunnels behind the wall where a mine or a cave walkway used to just stop.
    /// Tier 1 is one floor of 7 x 7 cells, tier 2 two floors of 8 x 8 with a stairway between them. Each has guard rooms, dead
    /// ends (some with a crate, some with ore, some with a TNT goblin) and, as far from the door as it gets, one treasure
    /// room with a single way in and the strongest guards.
    ///
    /// Only the blueprint: MazeDungeons.cs decides where it goes. Local coordinates: the door is the block column x 0, z 0 (just
    /// outside, not written), the maze lies toward +z, y 0 is the floor of the door. Entry = which column of cells the
    /// door leads to, so the whole thing can slide sideways to fit. The same arguments always give the same maze.
    /// </summary>
    public sealed class GoblinMaze
    {
        /// <summary>Blocks from one tunnel to the next (three of tunnel, three of rock), and from one floor to the next.</summary>
        public const int Pitch = 6, Storey = 8;
        /// <summary>The first row of cells is this far behind the door.</summary>
        public const int Porch = 5;
        public const int RoomHeight = 5;

        public static int Cells(bool deep) => deep ? 8 : 7;
        /// <summary>The box round it, walls included, in local coordinates.</summary>
        public static BoundsInt Box(bool deep, int entry)
        {
            int n = Cells(deep), low = deep ? -Storey - 1 : -1;
            return new BoundsInt(-entry * Pitch - 3, low, 1, (n - 1) * Pitch + 7, RoomHeight + 2 - low, Porch + (n - 1) * Pitch + 3);
        }

        enum Room { None, Treasury, Barracks, Mess, Workshop, Store }

        public readonly Dictionary<Vector3Int, BlockType> Blocks = new Dictionary<Vector3Int, BlockType>();
        /// <summary>Rock round the tunnels: written only where the world has air or a liquid, so no cave opens the side of a passage.</summary>
        public readonly HashSet<Vector3Int> Shell = new HashSet<Vector3Int>();
        public readonly List<StructureMarker> Markers = new List<StructureMarker>();
        public Vector3Int Treasure { get; private set; }
        /// <summary>Tunnel cells dug, dead ends, and cells on the shortest way from the door to the treasure (tests and reports).</summary>
        public int Dug { get; private set; }
        public int DeadEnds { get; private set; }
        public int WayIn { get; private set; }

        readonly bool deep;
        readonly int n, floors, entry;
        readonly System.Random rng;
        readonly BlockType rock;
        readonly Room[] room;             // per cell
        readonly int[] roomAt;            // per cell: the room's first cell, or -1
        readonly bool[] blocked, dug;
        readonly List<int>[] links;
        int stairTop = -1, stairFoot = -1, treasury = -1;

        GoblinMaze(int seed, bool deep, int entry)
        {
            this.deep = deep; this.entry = entry;
            n = Cells(deep); floors = deep ? 2 : 1;
            rng = new System.Random(seed);
            rock = deep ? BlockType.Stone : BlockType.SoftStone;
            int all = n * n * floors;
            room = new Room[all]; roomAt = new int[all]; blocked = new bool[all]; dug = new bool[all]; links = new List<int>[all];
            for (int i = 0; i < all; i++) { roomAt[i] = -1; links[i] = new List<int>(4); }
        }

        public static GoblinMaze Generate(int seed, bool deep, int entry)
        {
            entry = Mathf.Clamp(entry, 0, Cells(deep) - 1);
            for (int attempt = 0; ; attempt++)
            {
                var m = new GoblinMaze(unchecked(seed + attempt * 7919), deep, entry);
                if (m.Plan() || attempt > 60) { m.Build(); return m; }
            }
        }

        int Cell(int f, int x, int z) => f * n * n + z * n + x;
        int F(int c) => c / (n * n);
        int X(int c) => c % n;
        int Z(int c) => c / n % n;
        /// <summary>The middle of a cell, on its floor.</summary>
        Vector3Int At(int c) => new Vector3Int((X(c) - entry) * Pitch, -F(c) * Storey, Porch + Z(c) * Pitch);
        static readonly Vector3Int[] Ways = { Vector3Int.right, Vector3Int.left, Vector3Int.forward, Vector3Int.back };
        int Next(int c, Vector3Int d)
        {
            int x = X(c) + d.x, z = Z(c) + d.z;
            return x < 0 || z < 0 || x >= n || z >= n ? -1 : Cell(F(c), x, z);
        }

        // ---- the plan: rooms, then passages -------------------------------------------------------------------------

        bool Plan()
        {
            int door = Cell(0, entry, 0);
            if (deep)
            {
                // Stairs along z: the top cell, a middle cell nothing else may use on either floor, and the foot.
                int x = rng.Next(n), z = rng.Next(1, n - 2);
                stairTop = Cell(0, x, z); stairFoot = Cell(1, x, z + 2);
                blocked[Cell(0, x, z + 1)] = blocked[Cell(1, x, z + 1)] = true;
            }
            // The treasure room on the last floor, away from where you come in.
            int last = floors - 1, from = deep ? stairFoot : door;
            for (int t = 0; t < 40 && treasury < 0; t++)
            {
                int c = Cell(last, rng.Next(n - 1), rng.Next(n - 1));
                if (Mathf.Abs(X(c) - X(from)) + Mathf.Abs(Z(c) - Z(from)) >= 6 && Free(c, door)) { Place(c, Room.Treasury); treasury = c; }
            }
            if (treasury < 0) return false;
            var kinds = deep ? new[] { Room.Barracks, Room.Mess, Room.Store, Room.Workshop, Room.Barracks } : new[] { Room.Barracks, Room.Mess, Room.Workshop };
            for (int i = 0; i < kinds.Length; i++)
                for (int t = 0; t < 30; t++)
                {
                    int c = Cell(deep ? i % 2 : 0, rng.Next(n - 1), rng.Next(n - 1));
                    if (!Free(c, door)) continue;
                    Place(c, kinds[i]);
                    break;
                }

            Dig(door);
            if (deep) { if (!dug[stairTop]) return false; Link(stairTop, stairFoot); Dig(stairFoot); }

            // The treasure room gets one door, at the neighbour furthest from the start.
            var far = Distances(door);
            int bestIn = -1, bestOut = -1;
            foreach (int c in RoomCells(treasury))
                foreach (var d in Ways)
                {
                    int o = Next(c, d);
                    if (o < 0 || !dug[o] || roomAt[o] >= 0 || o == stairTop || o == stairFoot) continue;
                    if (bestOut < 0 || far[o] > far[bestOut]) { bestOut = o; bestIn = c; }
                }
            if (bestOut < 0) return false;
            foreach (int c in RoomCells(treasury)) dug[c] = true;
            Link(bestIn, bestOut);

            // A few loops, so a wrong turn does not always mean walking all the way back; then some dead ends are filled in again.
            for (int c = 0; c < dug.Length; c++)
            {
                if (!dug[c] || room[c] == Room.Treasury) continue;
                foreach (var d in new[] { Vector3Int.right, Vector3Int.forward })
                {
                    int o = Next(c, d);
                    if (o < 0 || !dug[o] || room[o] == Room.Treasury || links[c].Contains(o) || Same(c, o)) continue;
                    if (rng.Next(100) < 9) Link(c, o);
                }
            }
            for (int pass = 0; pass < 3; pass++)
                for (int c = 0; c < dug.Length; c++)
                {
                    if (!dug[c] || roomAt[c] >= 0 || links[c].Count != 1 || c == door || c == stairTop || c == stairFoot) continue;
                    if (rng.Next(100) >= 45) continue;
                    links[links[c][0]].Remove(c); links[c].Clear(); dug[c] = false;
                }

            WayIn = Distances(door)[treasury];
            foreach (bool b in dug) if (b) Dug++;
            for (int c = 0; c < dug.Length; c++) if (dug[c] && roomAt[c] < 0 && links[c].Count == 1 && c != door) DeadEnds++;
            return WayIn >= (deep ? 14 : 8) && DeadEnds >= 3;
        }

        bool Same(int a, int b) => roomAt[a] >= 0 && roomAt[a] == roomAt[b];

        bool Free(int c, int door)
        {
            foreach (int k in RoomCells(c))
                if (blocked[k] || roomAt[k] >= 0 || k == door || k == stairTop || k == stairFoot) return false;
            return true;
        }

        IEnumerable<int> RoomCells(int c) { yield return c; yield return c + 1; yield return c + n; yield return c + n + 1; }

        void Place(int c, Room kind)
        {
            foreach (int k in RoomCells(c)) { room[k] = kind; roomAt[k] = c; }
        }

        void Link(int a, int b) { if (links[a].Contains(b)) return; links[a].Add(b); links[b].Add(a); }

        /// <summary>A random walk that backs up when it is stuck: long winding passages, every one connected.</summary>
        void Dig(int start)
        {
            var path = new Stack<int>();
            void Enter(int c)
            {
                if (roomAt[c] >= 0) foreach (int k in RoomCells(roomAt[c])) dug[k] = true;
                dug[c] = true;
                path.Push(c);
            }
            Enter(start);
            var open = new List<(int from, int to)>();
            while (path.Count > 0)
            {
                int c = path.Peek();
                open.Clear();
                if (roomAt[c] >= 0) foreach (int k in RoomCells(roomAt[c])) Look(k); else Look(c);
                if (open.Count == 0) { path.Pop(); continue; }
                var (a, b) = open[rng.Next(open.Count)];
                Link(a, b);
                Enter(b);
            }
            void Look(int c)
            {
                foreach (var d in Ways)
                {
                    int o = Next(c, d);
                    if (o >= 0 && !dug[o] && !blocked[o] && room[o] != Room.Treasury) open.Add((c, o));
                }
            }
        }

        int[] Distances(int start)
        {
            var far = new int[dug.Length];
            for (int i = 0; i < far.Length; i++) far[i] = -1;
            var todo = new Queue<int>();
            far[start] = 0; todo.Enqueue(start);
            while (todo.Count > 0)
            {
                int c = todo.Dequeue();
                void Go(int o) { if (far[o] < 0) { far[o] = far[c] + 1; todo.Enqueue(o); } }
                foreach (int o in links[c]) Go(o);
                if (roomAt[c] >= 0) foreach (int o in RoomCells(roomAt[c])) Go(o);
            }
            return far;
        }

        // ---- the blocks -------------------------------------------------------------------------------------------------

        void Set(int x, int y, int z, BlockType b) => Blocks[new Vector3Int(x, y, z)] = b;
        void Set(Vector3Int p, BlockType b) => Blocks[p] = b;
        void Box(int x0, int y0, int z0, int x1, int y1, int z1, BlockType b)
        {
            for (int y = y0; y <= y1; y++) for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++) Set(x, y, z, b);
        }
        bool Open(Vector3Int p) => Blocks.TryGetValue(p, out var b) && b == BlockType.Air;

        BlockType Floor(int x, int z)
        {
            uint h = Noise.Mix((uint)(x * 73856093) ^ (uint)(z * 19349663));
            if (deep) return h % 10 < 4 ? BlockType.RuinBrick : h % 10 < 6 ? BlockType.Planks : BlockType.Stone;
            return h % 10 < 5 ? BlockType.Planks : BlockType.SoftStone;
        }

        void Tunnel(int x0, int z0, int x1, int z1, int floor)
        {
            if (x0 > x1) (x0, x1) = (x1, x0);
            if (z0 > z1) (z0, z1) = (z1, z0);
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++) { Set(x, floor, z, Floor(x, z)); Box(x, floor + 1, z, x, floor + 4, z, BlockType.Air); }
        }

        void Build()
        {
            // Rooms first, so the doors are cut through their walls.
            for (int c = 0; c < dug.Length; c++)
            {
                if (roomAt[c] != c || !dug[c]) continue;
                var o = At(c);
                bool rich = room[c] == Room.Treasury;
                var wall = rich ? (deep ? BlockType.BasaltBricks : BlockType.RuinBrick) : rock;
                Box(o.x - 2, o.y, o.z - 2, o.x + 8, o.y + RoomHeight + 1, o.z + 8, wall);
                Box(o.x - 1, o.y, o.z - 1, o.x + 7, o.y, o.z + 7, rich ? BlockType.PolishedBasalt : BlockType.Planks);
                Box(o.x - 1, o.y + 1, o.z - 1, o.x + 7, o.y + RoomHeight, o.z + 7, BlockType.Air);
            }
            Tunnel(-1, 1, 1, Porch + 1, 0);
            for (int c = 0; c < dug.Length; c++)
            {
                if (!dug[c]) continue;
                var a = At(c);
                if (roomAt[c] < 0) Tunnel(a.x - 1, a.z - 1, a.x + 1, a.z + 1, a.y);
                foreach (int o in links[c])
                {
                    if (o < c || F(o) != F(c)) continue;
                    var b = At(o);
                    var d = new Vector3Int(System.Math.Sign(b.x - a.x), 0, System.Math.Sign(b.z - a.z));
                    var side = new Vector3Int(d.z, 0, d.x);
                    var p = a + d * 2 - side; var q = a + d * 4 + side;
                    Tunnel(p.x, p.z, q.x, q.z, a.y);
                }
            }
            if (deep)
            {
                // The stairway: eight steps down, with a landing at the foot.
                var top = At(stairTop);
                for (int i = 0; i < Storey; i++)
                    for (int s = -1; s <= 1; s++)
                    {
                        int y = -1 - i, z = top.z + 2 + i;
                        Set(top.x + s, y, z, BlockType.Planks);
                        Box(top.x + s, y + 1, z, top.x + s, y + 4, z, BlockType.Air);
                    }
                Tunnel(top.x - 1, top.z + 10, top.x + 1, top.z + 10, -Storey);
            }

            Frame(new Vector3Int(0, 0, 2), Vector3Int.forward);
            Torch(new Vector3Int(1, 1, 3));
            for (int c = 0; c < dug.Length; c++)
            {
                if (!dug[c]) continue;
                var a = At(c);
                foreach (int o in links[c])
                {
                    if (o < c || F(o) != F(c)) continue;
                    var b = At(o);
                    var d = new Vector3Int(System.Math.Sign(b.x - a.x), 0, System.Math.Sign(b.z - a.z));
                    Frame(a + d * 3, d);
                }
                if (roomAt[c] < 0) Furnish(c, a);
                else if (roomAt[c] == c) Furnish(room[c], a);
            }
            // Everything the passages touch that is not theirs.
            foreach (var kv in Blocks)
            {
                if (kv.Value != BlockType.Air) continue;
                foreach (var d in Six)
                {
                    var p = kv.Key + d;
                    if (p.z >= 1 && !Blocks.ContainsKey(p)) Shell.Add(p);
                }
            }
        }

        static readonly Vector3Int[] Six = { Vector3Int.up, Vector3Int.down, Vector3Int.left, Vector3Int.right, Vector3Int.forward, Vector3Int.back };

        /// <summary>Timber round a passage: posts let into both walls, a beam under the roof.</summary>
        void Frame(Vector3Int p, Vector3Int along)
        {
            var side = new Vector3Int(along.z, 0, along.x);
            foreach (int s in new[] { -2, 2 })
                for (int y = 1; y <= 4; y++) Set(p + side * s + Vector3Int.up * y, BlockType.Log);
            for (int s = -1; s <= 1; s++) Set(p + side * s + Vector3Int.up * 4, BlockType.Planks);
        }

        void Torch(Vector3Int p) { if (Open(p)) Set(p, BlockType.Torch); }

        void Guard(Vector3Int p, GoblinKind kind, float leash, string tag) =>
            Markers.Add(new StructureMarker { Kind = MarkerKind.GoblinSpawn, Pos = p, Guard = kind, Leash = leash, Tag = tag });

        void Crate(Vector3Int p, string tag, DungeonLoot.Entry[] table, int stacks, params ItemStack[] must)
        {
            Set(p, BlockType.Crate);
            Markers.Add(new StructureMarker { Kind = MarkerKind.LootCrate, Pos = p, Tag = tag, Loot = DungeonLoot.Roll(rng, table, stacks, must) });
        }

        /// <summary>Whoever walks the passages. Bows are common, a crossbow is rare.</summary>
        GoblinKind Patrol()
        {
            int r = rng.Next(100);
            return r < 46 ? GoblinKind.Warrior : r < 76 ? GoblinKind.Bowman : r < 84 ? GoblinKind.Crossbowman : GoblinKind.Bomber;
        }

        /// <summary>A stretch of passage: light, and whatever waits there.</summary>
        void Furnish(int c, Vector3Int a)
        {
            var up = Vector3Int.up;
            bool stairs = c == stairTop || c == stairFoot, first = Z(c) == 0 && X(c) == entry && F(c) == 0;
            // Corner cells of the 3 x 3 never block the way.
            var corner = a + new Vector3Int(rng.Next(2) * 2 - 1, 1, rng.Next(2) * 2 - 1);
            var other = a + new Vector3Int(a.x - corner.x, 1, a.z - corner.z);
            if (links[c].Count > 1 || stairs || first)
            {
                if (stairs || first || rng.Next(100) < 55) Torch(corner);
                if (!stairs && !first && rng.Next(100) < (deep ? 20 : 30)) Guard(a + up, Patrol(), rng.Next(2) == 0 ? 2f : 7f, "maze patrol");
                return;
            }
            // A dead end.
            int roll = rng.Next(100);
            var back = Vector3Int.zero;
            foreach (int o in links[c]) { var b = At(o); back = new Vector3Int(System.Math.Sign(a.x - b.x), 0, System.Math.Sign(a.z - b.z)); }
            var side = new Vector3Int(back.z, 0, back.x);
            if (roll < 34)
            {
                Crate(a + back + up, "hidden in a dead end", deep ? DungeonLoot.Mine : DungeonLoot.OldMine, 3);
                Torch(a + back + side + up);
            }
            else if (roll < 62)
            {
                // An ore face nobody finished digging.
                var ores = deep ? new[] { BlockType.IronOreT2, BlockType.ZincOre, BlockType.NickelOre, BlockType.GoldOre, BlockType.RubyOreT2 }
                                : new[] { BlockType.CoalOre, BlockType.IronOre, BlockType.CopperOre, BlockType.TinOre };
                var ore = ores[rng.Next(ores.Length)];
                for (int s = -1; s <= 1; s++) for (int y = 1; y <= 2; y++) if (rng.Next(100) < 75) Set(a + back * 2 + side * s + up * y, ore);
                Torch(a + back - side + up);
            }
            else if (roll < 82) Guard(a + up, GoblinKind.Bomber, 2f, "lying in wait");
            else { Set(a + back + side + up, BlockType.Planks); Set(a + back + up, BlockType.Log); Torch(other); }
        }

        /// <summary>
        /// A room, 9 x 9 inside. Its doors can only be in the outer thirds of each wall, so the middle third of a wall and the
        /// middle of the room are always free for furniture.
        /// </summary>
        void Furnish(Room kind, Vector3Int o)
        {
            Vector3Int P(int x, int y, int z) => o + new Vector3Int(x - 1, y, z - 1);   // 0..8 inside the room
            switch (kind)
            {
                case Room.Barracks:
                    foreach (int x in new[] { 0, 7 })
                        for (int z = 3; z <= 5; z += 2) { Set(P(x, 1, z), BlockType.Planks); Set(P(x + 1, 1, z), BlockType.Planks); Set(P(x == 0 ? 0 : 8, 2, z), BlockType.Log); }
                    Set(P(4, 1, 4), BlockType.Planks); Set(P(4, 2, 4), BlockType.Torch);
                    Crate(P(4, 1, 0), "the watch's things", DungeonLoot.Supplies, 3);
                    Guard(P(2, 1, 6), GoblinKind.Warrior, 3f, "off duty");
                    Guard(P(6, 1, 2), GoblinKind.Warrior, 3f, "off duty");
                    Guard(P(6, 1, 6), GoblinKind.Bowman, 3f, "off duty");
                    break;
                case Room.Mess:
                    for (int x = 3; x <= 5; x++) for (int z = 3; z <= 5; z++) if (x != 4 || z == 4) Set(P(x, 1, z), z == 4 ? BlockType.Planks : BlockType.Log);
                    Set(P(4, 2, 4), BlockType.Torch);
                    Set(P(0, 1, 4), BlockType.CraftingTable);
                    Crate(P(8, 1, 4), "supper", DungeonLoot.Supplies, 2, ItemStack.Of(ItemId.CookedMeat, rng.Next(2, 5)), ItemStack.Of(ItemId.Bread, rng.Next(1, 4)));
                    Guard(P(2, 1, 2), GoblinKind.Warrior, 3f, "eating");
                    Guard(P(6, 1, 6), GoblinKind.Bowman, 3f, "eating");
                    if (deep) Guard(P(2, 1, 6), GoblinKind.Warrior, 3f, "eating");
                    break;
                case Room.Workshop:
                    Set(P(3, 1, 8), BlockType.ClayKiln); Set(P(5, 1, 8), BlockType.Anvil); Set(P(4, 1, 8), BlockType.RuinBrick); Set(P(4, 2, 8), BlockType.Torch);
                    Set(P(0, 1, 4), BlockType.CraftingTable);
                    Crate(P(8, 1, 4), "ore from the shift", DungeonLoot.Mine, deep ? 4 : 3);
                    Set(P(4, 1, 3), BlockType.Log); Set(P(4, 1, 4), BlockType.Log); Set(P(4, 2, 4), BlockType.Torch);
                    Guard(P(2, 1, 6), GoblinKind.Bomber, 4f, "at work");
                    Guard(P(6, 1, 2), GoblinKind.Warrior, 3f, "foreman");
                    break;
                case Room.Store:
                    foreach (int x in new[] { 3, 5 }) for (int z = 3; z <= 5; z++) { Set(P(x, 1, z), BlockType.Planks); if (z != 4) Set(P(x, 2, z), BlockType.Log); }
                    Set(P(3, 2, 4), BlockType.Torch);
                    Crate(P(4, 1, 0), "stores", DungeonLoot.Supplies, 4);
                    Crate(P(4, 1, 8), "stores", DungeonLoot.Mine, 4);
                    Guard(P(2, 1, 2), GoblinKind.Crossbowman, 2f, "storekeeper");
                    Guard(P(6, 1, 6), GoblinKind.Bowman, 3f, "storekeeper");
                    break;
                default:
                    // The treasure room: four pillars, a dais with the crates, lanterns in the walls' middles.
                    foreach (int x in new[] { 2, 6 }) foreach (int z in new[] { 2, 6 })
                        for (int y = 1; y <= RoomHeight; y++) Set(P(x, y, z), BlockType.MarblePillar);
                    for (int x = 3; x <= 5; x++) for (int z = 3; z <= 5; z++) Set(P(x, 0, z), BlockType.ChiseledMarble);
                    foreach (var p in new[] { P(4, 1, 0), P(4, 1, 8), P(0, 1, 4), P(8, 1, 4) }) Set(p, BlockType.Torch);
                    Treasure = P(4, 1, 4);
                    if (deep)
                    {
                        Crate(P(4, 1, 4), "the hoard", DungeonLoot.DeepTreasure, 6, ItemStack.Of(ItemId.Ruby, rng.Next(2, 5)));
                        Crate(P(3, 1, 4), "the hoard", DungeonLoot.DeepTreasure, 5);
                        Crate(P(5, 1, 4), "the hoard", DungeonLoot.FortTreasure, 5);
                        Guard(P(2, 1, 4), GoblinKind.Elite, 3f, "guard of the hoard");
                        Guard(P(6, 1, 4), GoblinKind.Elite, 3f, "guard of the hoard");
                        Guard(P(4, 1, 6), GoblinKind.Wizard, 3f, "guard of the hoard");
                        Guard(P(4, 1, 2), GoblinKind.Crossbowman, 3f, "guard of the hoard");
                    }
                    else
                    {
                        Crate(P(4, 1, 4), "the hoard", DungeonLoot.FortTreasure, 5, ItemStack.Of(ItemId.Ruby, rng.Next(1, 3)));
                        Crate(P(4, 1, 5), "the hoard", DungeonLoot.FortTreasure, 4);
                        Guard(P(2, 1, 4), GoblinKind.Elite, 3f, "guard of the hoard");
                        Guard(P(6, 1, 4), GoblinKind.Bowman, 3f, "guard of the hoard");
                    }
                    break;
            }
        }
    }
}
