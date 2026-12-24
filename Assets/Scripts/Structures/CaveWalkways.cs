using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Old wooden walkways through the big caverns of the regular stone: a long deck on log posts from wall to wall, stairs down to the cave floor,
    /// a branch at another height, torches, a few planks fallen out, and a timbered dead end in the rock with a crate.
    ///
    /// Every region of Region x Region chunks has at most one. The plan is worked out from the seed alone (cave noise, no loaded chunks), and each
    /// chunk then writes its own part into the air it really has, so it doesn't matter which chunk loads first.
    /// </summary>
    public sealed class CaveWalkways
    {
        public static int Region = 4;
        public static float Chance = 0.85f;
        const int S = Chunk.S, Side = WorldSettings.ChunksPerSide;
        const int LongestArm = 26, ShortestDeck = 24, Alcove = 7;

        readonly SaveData save;
        readonly DungeonLayout layout;
        readonly Dictionary<int, Plan> plans = new Dictionary<int, Plan>();
        WorldGenerator gen;

        public CaveWalkways(SaveData save, DungeonLayout layout) { this.save = save; this.layout = layout; }

        internal CaveWalkways(SaveData save, DungeonLayout layout, WorldGenerator generator) : this(save, layout) { gen = generator; }

        sealed class Plan
        {
            public Vector3Int Start, D, R;     // the middle of the deck, along it, and to its right
            public int Back, Front;            // how far the deck runs each way
            public int BranchAt, BranchRise, BranchLength;   // a second deck to the right
            public int StairAt;                // stairs to the floor on the left
            public uint Hash;
            public bool Mazes;                 // the newest rules hold all round it (DungeonLayout.Mazes)
            public Vector3Int At(int along, int side, int up) => Start + D * along + R * side + Vector3Int.up * up;
        }

        WorldGenerator Gen()
        {
            if (gen != null) return gen;
            var live = VoxelWorld.Instance;
            return gen = live != null && live.Generator?.Seed == save.seed ? live.Generator : new WorldGenerator(save.seed, save);
        }

        bool Air(int x, int y, int z)
        {
            if (y <= Caves.LavaLevel + 1) return false;
            gen.StoneLayers(x, z, out int ht, out int sb);
            return gen.Caves.RegularCaveExact(x, y, z, ht, sb);
        }

        Plan PlanFor(int rx, int rz)
        {
            if (rx < 0 || rz < 0 || rx * Region >= Side || rz * Region >= Side) return null;
            int id = rx * Side + rz;
            if (plans.TryGetValue(id, out var p)) return p;
            if (plans.Count > 6000) plans.Clear();   // the mazes ask for a wide ring round every player
            return plans[id] = Make(rx, rz);
        }

        Plan Make(int rx, int rz)
        {
            uint h = Noise.Mix(Noise.SubSeed(save.seed, 8977) ^ Noise.Mix((uint)(rx * 7919 + rz)));
            if ((h & 0xFFFF) / 65536f >= Chance) return null;
            Gen();
            var rng = new System.Random((int)(h & 0x7FFFFFFF));
            int size = Region * S;
            for (int attempt = 0; attempt < 60; attempt++)
            {
                int x = rx * size + rng.Next(6, size - 6), z = rz * size + rng.Next(6, size - 6);
                if (x < 60 || z < 60 || x > WorldSettings.SizeBlocks - 60 || z > WorldSettings.SizeBlocks - 60) continue;
                if (InMine(x / S, z / S)) continue;
                gen.StoneLayers(x, z, out int ht, out int sb);
                int y0 = Caves.LavaLevel + 10, y = y0 + rng.Next(0, 5);
                for (; y < sb - 12; y += 5)
                {
                    // Cheap test first: only well inside a cavern, with room above and below.
                    if (!gen.Caves.RegularCaveAt(x, y, z, ht, sb, 0.6f) || !gen.Caves.RegularCaveAt(x, y - 4, z, ht, sb, 0f)) continue;
                    var p = Try(new Vector3Int(x, y, z), h ^ (uint)rng.Next());
                    if (p != null) return p;
                }
            }
            return null;
        }

        /// <summary>A goblin mine may be dug here: a walkway must not run through its rooms.</summary>
        bool InMine(int cx, int cz)
        {
            int mx = cx / TierTwoMines.Region, mz = cz / TierTwoMines.Region;
            for (int a = -1; a <= 1; a++)
                for (int b = -1; b <= 1; b++)
                    if (mx + a >= 0 && mz + b >= 0 && TierTwoMines.Candidate(save.seed, mx + a, mz + b, out var m, out _) && Mathf.Abs(m.x - cx) <= 5 && Mathf.Abs(m.y - cz) <= 5) return true;
            return false;
        }

        Plan Try(Vector3Int at, uint h)
        {
            bool Room(Vector3Int v) => Air(v.x, v.y, v.z) && Air(v.x, v.y + 1, v.z) && Air(v.x, v.y + 2, v.z);
            int Reach(Vector3Int from, Vector3Int d, int most)
            {
                int n = 0;
                while (n < most && Room(from + d * (n + 1))) n++;
                return n;
            }
            if (!Room(at)) return null;
            var axes = new[] { Vector3Int.right, Vector3Int.forward };
            Plan best = null; int bestLong = 0;
            foreach (var d in axes)
            {
                int back = Reach(at, -d, LongestArm), front = Reach(at, d, LongestArm);
                if (back + front + 1 < ShortestDeck || back + front <= bestLong) continue;
                var r = new Vector3Int(d.z, 0, -d.x);
                // A walkway belongs in a cavern: open on both sides and under it for most of its length.
                int open = 0, seen = 0;
                for (int k = -back + 2; k <= front - 2; k += 4)
                    foreach (int side in new[] { -5, 5 })
                    {
                        seen++;
                        var v = at + d * k + r * side;
                        if (Air(v.x, v.y + 1, v.z)) open++;
                    }
                if (open * 10 < seen * 6) continue;
                bestLong = back + front;
                best = new Plan { Start = at, D = d, R = r, Back = back, Front = front, Hash = h };
            }
            if (best == null) return null;
            int span = best.Back + best.Front;
            best.BranchAt = -best.Back + 5 + (int)(h % (uint)Mathf.Max(1, span - 10));
            best.BranchRise = (h & 0x100) != 0 ? 3 : -4;
            int run = Reach(best.At(best.BranchAt, 1, best.BranchRise), best.R, LongestArm);
            best.BranchLength = run >= 8 ? run : 0;
            best.StairAt = -best.Back + 5 + (int)((h >> 12) % (uint)Mathf.Max(1, span - 10));

            // The whole thing or nothing: never half a walkway at the edge of the part of an old world somebody has seen.
            best.Mazes = true;
            foreach (int along in new[] { -best.Back - Alcove - 1, 0, best.Front + Alcove + 1 })
                foreach (int side in new[] { -LongestArm, 0, LongestArm + 2 })
                {
                    var v = best.At(along, side, 0);
                    if (layout.IsOld(v.x / S, v.z / S)) return null;
                    best.Mazes &= layout.Mazes(v.x / S, v.z / S);
                }
            return best;
        }

        /// <summary>
        /// The ends of this region's walkway that stand against a wall: the last block of the deck and the way on into the
        /// rock. A maze may start there (MazeDungeons.cs). None where the walkway keeps its old blind tunnels.
        /// </summary>
        internal void Ends(int rx, int rz, List<(Vector3Int at, Vector3Int way)> into)
        {
            Gen();
            var p = PlanFor(rx, rz);
            if (p == null || !p.Mazes) return;
            if (p.Back < LongestArm) into.Add((p.At(-p.Back, 0, 0), -p.D));
            if (p.Front < LongestArm) into.Add((p.At(p.Front, 0, 0), p.D));
        }

        /// <summary>Does a walkway, its branch, its stairs or one of its dead ends come within 'r' blocks of here, at any height? (Pillars stay away: World/CaveDetails.cs.)</summary>
        public bool Reaches(int x, int z, int r)
        {
            Gen();
            int rx = x / (Region * S), rz = z / (Region * S);
            for (int a = -1; a <= 1; a++)
                for (int b = -1; b <= 1; b++)
                {
                    var p = PlanFor(rx + a, rz + b);
                    if (p == null) continue;
                    int dx = x - p.Start.x, dz = z - p.Start.z, along = dx * p.D.x + dz * p.D.z, side = dx * p.R.x + dz * p.R.z;
                    if (along >= -p.Back - Alcove - r && along <= p.Front + Alcove + r && Mathf.Abs(side) <= 1 + r) return true;
                    if (p.BranchLength > 0 && Mathf.Abs(along - p.BranchAt) <= 1 + r && side >= -r && side <= p.BranchLength + 1 + r) return true;
                    if (Mathf.Abs(along - p.StairAt) <= 1 + r && side <= r && side >= -26 - r) return true;
                }
            return false;
        }

        /// <summary>Where the walkways of the regions round a block are (tests and the dev mode dungeon finder).</summary>
        public IEnumerable<Vector3Int> Near(int x, int z, int regions)
        {
            Gen();
            int rx = x / (Region * S), rz = z / (Region * S);
            for (int a = -regions; a <= regions; a++)
                for (int b = -regions; b <= regions; b++)
                {
                    var p = PlanFor(rx + a, rz + b);
                    if (p != null) yield return p.Start;
                }
        }

        /// <summary>Writes this chunk's part of every walkway that reaches into it.</summary>
        public PlacedDungeon Stamp(Chunk c)
        {
            if (layout.IsOld(c.X, c.Z)) return null;
            Gen();
            PlacedDungeon site = null;
            int rx = c.X / Region, rz = c.Z / Region;
            for (int a = -1; a <= 1; a++)
                for (int b = -1; b <= 1; b++)
                {
                    var p = PlanFor(rx + a, rz + b);
                    if (p == null) continue;
                    int far = LongestArm + Alcove + 6, x0 = c.X * S, z0 = c.Z * S;
                    if (p.Start.x + far < x0 || p.Start.x - far > x0 + S || p.Start.z + far < z0 || p.Start.z - far > z0 + S) continue;
                    Write(c, p, ref site);
                }
            if (site != null) c.UpdateOpenSlices();
            return site;
        }

        void Write(Chunk c, Plan p, ref PlacedDungeon site)
        {
            int x0 = c.X * S, z0 = c.Z * S;
            bool changed = false;
            var lamps = new List<Vector3Int>();
            var crates = new List<(Vector3Int, ItemStack[])>();
            bool Inside(Vector3Int v) => v.x >= x0 && v.z >= z0 && v.x < x0 + S && v.z < z0 + S && v.y > 1 && v.y < Chunk.H - 1;
            BlockType Get(Vector3Int v) => (BlockType)c.Blocks[Chunk.Index(v.x - x0, v.y, v.z - z0)];
            void Set(Vector3Int v, BlockType b) { c.Blocks[Chunk.Index(v.x - x0, v.y, v.z - z0)] = (byte)b; changed = true; }
            void InAir(Vector3Int v, BlockType b) { if (Inside(v) && Get(v) == BlockType.Air) Set(v, b); }
            uint Roll(Vector3Int v) => Noise.Mix(p.Hash ^ Noise.Mix((uint)(v.x * 73856093) ^ (uint)(v.y * 19349663) ^ (uint)(v.z * 83492791)));
            // A post from under the deck to the ground. Too long a drop: a stump hanging from the deck.
            void Post(Vector3Int top)
            {
                if (!Inside(top)) return;
                int n = 0;
                while (n < 40 && top.y - n > 2 && Get(top + Vector3Int.down * n) == BlockType.Air) n++;
                if (n >= 40) n = 3;
                for (int k = 0; k < n; k++) Set(top + Vector3Int.down * k, BlockType.Log);
            }
            void Plank(Vector3Int v, bool sound = false) { if (sound || Roll(v) % 100 >= 6) InAir(v, BlockType.Planks); }
            void Torch(Vector3Int v)
            {
                if (!Inside(v) || Get(v) != BlockType.Air || Get(v + Vector3Int.down) != BlockType.Planks) return;
                Set(v, BlockType.Torch); lamps.Add(v);
            }

            // The long deck: three wide, a beam and two posts under it every six blocks.
            for (int k = -p.Back; k <= p.Front; k++)
            {
                bool post = Mathf.Abs(k) % 6 == 3 || k == -p.Back || k == p.Front;
                for (int s = -1; s <= 1; s++) Plank(p.At(k, s, 0), post);
                if (post) { Post(p.At(k, -1, -1)); Post(p.At(k, 1, -1)); InAir(p.At(k, 0, -1), BlockType.Planks); }
                if (Mathf.Abs(k) % 12 == 3) Torch(p.At(k, (k & 1) == 0 ? 1 : -1, 1));
                // Bits of railing that are still up, never across the stairs or the branch.
                foreach (int s in new[] { -1, 1 })
                {
                    int gap = s > 0 ? p.BranchAt : p.StairAt;
                    var v = p.At(k, s, 1);
                    if (Mathf.Abs(k - gap) > 2 && Mathf.Abs(k) % 12 > 6 && Inside(v) && Get(v) == BlockType.Air && Get(v + Vector3Int.down) == BlockType.Planks) Set(v, BlockType.WoodFence);
                }
            }
            // The branch to the right, four steps down or three up, then level to the wall.
            if (p.BranchLength > 0)
            {
                int steps = Mathf.Abs(p.BranchRise), dir = p.BranchRise > 0 ? 1 : -1;
                for (int k = 1; k <= p.BranchLength; k++)
                {
                    int up = k >= steps ? p.BranchRise : dir * k;
                    for (int s = -1; s <= 1; s++) Plank(p.At(p.BranchAt + s, 1 + k, up), k <= steps || k % 6 == 0);
                    if (k > steps && k % 6 == 0 || k == p.BranchLength) { Post(p.At(p.BranchAt - 1, 1 + k, up - 1)); Post(p.At(p.BranchAt + 1, 1 + k, up - 1)); }
                    if (k > steps && k % 9 == 0) Torch(p.At(p.BranchAt + 1, 1 + k, up + 1));
                }
                var end = p.At(p.BranchAt, p.BranchLength, p.BranchRise + 1);
                if (Inside(end) && Get(end) == BlockType.Air && Get(end + Vector3Int.down) == BlockType.Planks)
                {
                    Set(end, BlockType.Crate);
                    crates.Add((end, DungeonLoot.Roll(new System.Random((int)(p.Hash >> 3)), DungeonLoot.Supplies, 3)));
                }
            }
            // Stairs on the left, down to the floor of the cave.
            for (int k = 1; k <= 24; k++)
                for (int s = -1; s <= 0; s++)
                {
                    var v = p.At(p.StairAt + s, -1 - k, -k);
                    InAir(v, BlockType.Planks);
                    if (k % 4 == 0) Post(v + Vector3Int.down);
                }
            // Where the older rules hold, both ends go on a few blocks into the rock, timbered, and one of them holds a crate.
            // Oliver: they "just kind of stop in the wall". Now a tunnel in the wall always leads somewhere (MazeDungeons.cs).
            if (!p.Mazes) foreach (int way in new[] { -1, 1 })
            {
                int from = way < 0 ? -p.Back : p.Front;
                if ((way < 0 ? p.Back : p.Front) >= LongestArm) continue;   // the deck just stops there: no wall
                for (int k = 1; k <= Alcove; k++)
                    for (int s = -1; s <= 1; s++)
                    {
                        for (int up = 1; up <= 3; up++)
                        {
                            var v = p.At(from + way * k, s, up);
                            if (!Inside(v)) continue;
                            var t = Get(v);
                            if (t == BlockType.Stone || t == BlockType.SoftStone) Set(v, k % 3 == 1 && (up == 3 || s != 0) ? up == 3 ? BlockType.Planks : BlockType.WoodFence : BlockType.Air);
                        }
                        var floor = p.At(from + way * k, s, 0);
                        if (Inside(floor) && (Get(floor) == BlockType.Air || Get(floor) == BlockType.Stone)) Set(floor, BlockType.Planks);
                    }
                var last = p.At(from + way * Alcove, 0, 1);
                if (!Inside(last) || Get(last) != BlockType.Air) continue;
                Torch(p.At(from + way * (Alcove - 1), 1, 1));
                if ((p.Hash & 1) == (way < 0 ? 0u : 1u))
                {
                    Set(last, BlockType.Crate);
                    crates.Add((last, DungeonLoot.Roll(new System.Random((int)(p.Hash >> 5)), DungeonLoot.OldMine, 5)));
                }
            }
            if (!changed) return;
            if (site == null) site = new PlacedDungeon { Kind = StructureKind.AbandonedMineshaft, Variant = "cave walkways", Origin = p.Start, Entrance = p.Start };
            site.Lamps.AddRange(lamps);
            site.Crates.AddRange(crates);
        }
    }
}
