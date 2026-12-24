using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Puts the goblin mazes (GoblinMaze.cs) into the world: at most one per tier in every region of Region x Region chunks.
    ///  - Tier 1 (soft stone): one of the region's mineshafts gets a tunnel that goes on, out of its last passage, into a maze.
    ///  - Tier 2 (regular stone): one of the region's cave walkways does not stop at the cavern wall, but goes on through it.
    /// A maze lies wholly inside its region, so two of them can never meet, and it is worked out from the seed alone, so it does
    /// not matter which chunk loads first. Only in chunks that follow the newest rules (DungeonLayout.Mazes): places somebody
    /// had already been to when this came out stay as they were.
    /// </summary>
    public sealed class MazeDungeons
    {
        public const int Region = 8;
        const int S = Chunk.S, Side = WorldSettings.ChunksPerSide;
        /// <summary>No more of a tier 2 maze than this may lie in open cave.</summary>
        const float MostCave = 0.3f;

        readonly SaveData save;
        readonly DungeonLayout layout;
        readonly CaveWalkways ways;
        readonly Dictionary<int, Plan> plans = new Dictionary<int, Plan>();
        WorldGenerator gen;
        /// <summary>The cave details of the same world: a maze takes a place without a pillar, which would stand right through its passages.</summary>
        internal CaveDetails Details;

        public MazeDungeons(SaveData save, DungeonLayout layout, CaveWalkways ways) { this.save = save; this.layout = layout; this.ways = ways; }

        /// <summary>
        /// The same planner once more, for a worker thread (World/ChunkWorkers.cs): the plan of a region follows from the seed alone, so it
        /// comes out the same there. Everything it remembers is its own.
        /// </summary>
        internal static MazeDungeons Apart(SaveData save, WorldGenerator generator)
        {
            var layout = new DungeonLayout(save);
            var ways = new CaveWalkways(save, layout, generator);
            return new MazeDungeons(save, layout, ways) { gen = generator, Details = new CaveDetails(generator, null, save, ways) };
        }

        static int Id(int rx, int rz, bool deep) => (rx * Side + rz) * 2 + (deep ? 1 : 0);
        internal static int RegionOf(int chunk) => chunk / Region;
        internal bool Knows(int rx, int rz, bool deep) => plans.ContainsKey(Id(rx, rz, deep));
        internal void Learn(int rx, int rz, bool deep, Plan p) { int id = Id(rx, rz, deep); open.Remove(id); plans[id] = p; }

        public sealed class Plan
        {
            public Vector3Int Door, Right, Forward;
            public bool Deep;
            public GoblinMaze Maze;
            public BoundsInt Room;     // in the world, walls included
            internal readonly Dictionary<int, List<int>> Parts = new Dictionary<int, List<int>>();     // chunk -> index * 512 + block * 2 + shell
            public Vector3Int At(Vector3Int v) => Door + Right * v.x + Vector3Int.up * v.y + Forward * v.z;
        }

        WorldGenerator Gen()
        {
            if (gen != null) return gen;
            var live = VoxelWorld.Instance;
            return gen = live != null && live.Generator?.Seed == save.seed ? live.Generator : new WorldGenerator(save.seed, save);
        }

        /// <summary>The maze of a region, or null.</summary>
        public Plan PlanFor(int rx, int rz, bool deep)
        {
            if (rx < 0 || rz < 0 || rx * Region >= Side || rz * Region >= Side) return null;
            int id = (rx * Side + rz) * 2 + (deep ? 1 : 0);
            if (plans.TryGetValue(id, out var p)) return p;
            while (!Step(id, rx, rz, deep)) { }
            return plans[id];
        }

        /// <summary>PlanFor that gives up as soon as 'ending' says so.</summary>
        internal bool TryPlan(int rx, int rz, bool deep, System.Func<bool> ending, out Plan p)
        {
            p = null;
            if (rx < 0 || rz < 0 || rx * Region >= Side || rz * Region >= Side) return true;
            int id = Id(rx, rz, deep);
            while (!plans.TryGetValue(id, out p)) { if (ending()) return false; Step(id, rx, rz, deep); }
            return true;
        }

        // Planning one region means making some of its chunks to look at them, far too much for one frame. It is done one chunk at a time, ahead
        // of the players (Ahead); a region needed at once is simply finished on the spot, with the same result.
        readonly Dictionary<int, IEnumerator<Plan>> open = new Dictionary<int, IEnumerator<Plan>>();

        bool Step(int id, int rx, int rz, bool deep)
        {
            if (!open.TryGetValue(id, out var work))
            {
                Gen();
                var rng = new System.Random((int)(Noise.Mix(Noise.SubSeed(save.seed, deep ? 9011u : 9012u) ^ Noise.Mix((uint)(rx * 7919 + rz))) & 0x7FFFFFFF));
                open[id] = work = deep ? BehindWalkway(rx, rz, rng) : BehindMine(rx, rz, rng);
            }
            if (work.MoveNext() && work.Current == null) return false;
            var found = work.Current;
            open.Remove(id);
            if (plans.Count > 4000) plans.Clear();
            plans[id] = found;
            return true;
        }

        /// <summary>Works a little on the nearest region round this chunk that has no plan yet. reach: chunks that are being loaded round it.</summary>
        public void Ahead(int cx, int cz, int reach)
        {
            int around = reach / Region + 1, bestX = 0, bestZ = 0; float best = float.MaxValue; bool deep = false;
            for (int rx = Mathf.Max(0, cx / Region - around); rx <= Mathf.Min((Side - 1) / Region, cx / Region + around); rx++)
                for (int rz = Mathf.Max(0, cz / Region - around); rz <= Mathf.Min((Side - 1) / Region, cz / Region + around); rz++)
                {
                    float dx = (rx + .5f) * Region - cx, dz = (rz + .5f) * Region - cz, d = dx * dx + dz * dz;
                    if (d >= best) continue;
                    for (int t = 0; t < 2; t++) if (!plans.ContainsKey((rx * Side + rz) * 2 + t)) { best = d; bestX = rx; bestZ = rz; deep = t == 1; break; }
                }
            if (best < float.MaxValue) Step((bestX * Side + bestZ) * 2 + (deep ? 1 : 0), bestX, bestZ, deep);
        }

        /// <summary>The mazes of the regions round a block (tests and the dev mode dungeon finder).</summary>
        public IEnumerable<Plan> Near(int x, int z, int regions, bool deep)
        {
            int rx = x / (Region * S), rz = z / (Region * S);
            for (int a = -regions; a <= regions; a++)
                for (int b = -regions; b <= regions; b++)
                {
                    var p = PlanFor(rx + a, rz + b, deep);
                    if (p != null) yield return p;
                }
        }

        // ---- where ----------------------------------------------------------------------------------------------------------

        // Both give null after every bit of work, and at last the maze (or simply end).
        IEnumerator<Plan> BehindWalkway(int rx, int rz, System.Random rng)
        {
            var doors = new List<(Vector3Int at, Vector3Int way)>();
            int per = Region / CaveWalkways.Region;
            for (int a = 0; a < per; a++)
                for (int b = 0; b < per; b++) { ways.Ends(rx * per + a, rz * per + b, doors); yield return null; }
            Shuffle(doors, rng);
            foreach (var (at, way) in doors)
            {
                if (at.y - GoblinMaze.Storey - 1 < Caves.LavaLevel + 3) continue;
                var p = Slide(rx, rz, at, way, true, rng, RockAround);
                yield return p;
                if (p != null) yield break;
            }
        }

        IEnumerator<Plan> BehindMine(int rx, int rz, System.Random rng)
        {
            var spots = new List<(int cx, int cz, DungeonPick pick)>();
            for (int cx = rx * Region; cx < (rx + 1) * Region; cx++)
                for (int cz = rz * Region; cz < (rz + 1) * Region; cz++)
                    if (cx < Side && cz < Side && layout.Mazes(cx, cz) && DungeonPlacer.Pick(save.seed, cx, cz, out var pick) &&
                        (pick.Kind == StructureKind.AbandonedMineshaft || pick.Kind == StructureKind.GoblinMineshaft)) spots.Add((cx, cz, pick));
            Shuffle(spots, rng);
            foreach (var (cx, cz, pick) in spots)
            {
                // Cheap things first: is there room beside it? Only then make its chunk, to see if the mine is really there and how deep.
                var bp = DungeonPlacer.Blueprint(pick);
                var flat = new Vector3Int(cx * S + (S - bp.Size.x) / 2, 0, cz * S + (S - bp.Size.z) / 2);
                var doors = new List<(Vector3Int at, Vector3Int way)>();
                foreach (var m in bp.Markers)
                {
                    if (m.Kind != MarkerKind.MazeDoor) continue;
                    foreach (var from in bp.Markers)
                        if (from.Kind == MarkerKind.MazeDoorFrom && from.Tag == m.Tag) doors.Add((flat + m.Pos, m.Pos - from.Pos));
                }
                doors.RemoveAll(d => Slide(rx, rz, d.at, d.way, false, new System.Random(0), (box, plan) => NoOther(box, cx, cz), false) == null);
                if (doors.Count == 0) continue;
                yield return null;
                var c = new Chunk(cx, cz);
                gen.Fill(c);
                yield return null;
                if (!DungeonPlacer.TryStamp(c, bp, out var site)) continue;
                for (int i = 0; i < doors.Count; i++) doors[i] = (doors[i].at + Vector3Int.up * site.Origin.y, doors[i].way);
                Shuffle(doors, rng);
                foreach (var (at, way) in doors)
                {
                    var p = Slide(rx, rz, at, way, false, rng, (box, plan) => RockAbove(box) && NoOther(box, cx, cz));
                    if (p != null) { yield return p; yield break; }
                }
            }
        }

        static void Shuffle<T>(List<T> list, System.Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--) { int k = rng.Next(i + 1); (list[i], list[k]) = (list[k], list[i]); }
        }

        /// <summary>Slides the maze sideways along its door until it lies inside its region, in good rock. Null if it never does.</summary>
        Plan Slide(int rx, int rz, Vector3Int door, Vector3Int way, bool deep, System.Random rng, System.Func<BoundsInt, Plan, bool> fits, bool dig = true)
        {
            int n = GoblinMaze.Cells(deep), first = rng.Next(n), seed = rng.Next();
            for (int i = 0; i < n; i++)
            {
                int entry = (first + i) % n;
                var p = new Plan { Door = door, Forward = way, Right = new Vector3Int(way.z, 0, -way.x), Deep = deep };
                var box = GoblinMaze.Box(deep, entry);
                Vector3Int a = p.At(box.min), b = p.At(box.max - Vector3Int.one);
                var lo = Vector3Int.Min(a, b); var hi = Vector3Int.Max(a, b);
                int x0 = rx * Region * S, z0 = rz * Region * S, wide = Region * S;
                if (lo.x < x0 || lo.z < z0 || hi.x >= x0 + wide || hi.z >= z0 + wide || hi.x >= WorldSettings.SizeBlocks || hi.z >= WorldSettings.SizeBlocks) continue;
                p.Room = new BoundsInt(lo, hi - lo + Vector3Int.one);
                bool known = false;
                for (int cx = lo.x / S; cx <= hi.x / S; cx++) for (int cz = lo.z / S; cz <= hi.z / S; cz++) known |= !layout.Mazes(cx, cz) || Moon.Contains(cx * S, cz * S);
                if (known || !fits(p.Room, p) || Details != null && Details.PillarIn(p.Room)) continue;
                if (!dig) return p;
                p.Maze = GoblinMaze.Generate(seed, deep, entry);
                Cut(p);
                return p;
            }
            return null;
        }

        bool NoOil(BoundsInt box)
        {
            var lakes = new List<OilLake>();
            gen.Lakes.LakesNear(box.xMin, box.zMin, box.xMax, box.zMax, lakes);
            foreach (var l in lakes) if (box.yMin <= l.Top + l.CeilH + 8 && box.yMax >= l.Top - l.Depth - 3) return false;
            gen.WaterLakes.LakesNear(box.xMin, box.zMin, box.xMax, box.zMax, lakes);
            foreach (var l in lakes) if (box.yMin <= l.Top + l.CeilH + 8 && box.yMax >= l.Top - l.Depth - 3) return false;
            var pools = new List<OilPool>();
            gen.Oil.PoolsNear(box.xMin, box.zMin, box.xMax, box.zMax, pools);
            foreach (var o in pools) if (box.yMin <= o.Top + 3 && box.yMax >= o.Top - o.Thickness - 3) return false;
            return true;
        }

        /// <summary>Tier 2: mostly solid rock, clear of the big goblin mines, the oil and the layer borders.</summary>
        bool RockAround(BoundsInt box, Plan p)
        {
            int cx0 = box.xMin / S, cx1 = (box.xMax - 1) / S, cz0 = box.zMin / S, cz1 = (box.zMax - 1) / S;
            int mx = cx0 / TierTwoMines.Region, mz = cz0 / TierTwoMines.Region;
            for (int a = -1; a <= 1; a++)
                for (int b = -1; b <= 1; b++)
                    if (mx + a >= 0 && mz + b >= 0 && TierTwoMines.Candidate(save.seed, mx + a, mz + b, out var m, out _) &&
                        cx0 < m.x + 3 && cx1 >= m.x - 3 && cz0 < m.y + 3 && cz1 >= m.y - 3) return false;
            int open = 0, all = 0;
            for (int x = box.xMin + 3; x < box.xMax; x += GoblinMaze.Pitch)
                for (int z = box.zMin + 3; z < box.zMax; z += GoblinMaze.Pitch)
                {
                    gen.StoneLayers(x, z, out int ht, out int sb);
                    if (box.yMax > sb - 3 || box.yMin < ht + 3) return false;
                    foreach (int y in new[] { p.Door.y + 2, p.Door.y + 2 - GoblinMaze.Storey }) { all++; if (gen.Caves.RegularCaveAt(x, y, z, ht, sb, 0f)) open++; }
                }
            return open <= all * MostCave && NoOil(box);
        }

        /// <summary>Tier 1: inside the soft stone, with rock over it everywhere.</summary>
        bool RockAbove(BoundsInt box)
        {
            for (int x = box.xMin; x <= box.xMax; x += 12)
                for (int z = box.zMin; z <= box.zMax; z += 12)
                {
                    gen.StoneLayers(x, z, out _, out int sb);
                    if (box.yMin < sb + 3 || box.yMax + DungeonSettings.UndergroundCover > gen.Height(x, z)) return false;
                }
            return NoOil(box);
        }

        /// <summary>No other underground dungeon has its spot in these chunks.</summary>
        bool NoOther(BoundsInt box, int cx, int cz)
        {
            for (int x = box.xMin / S; x <= (box.xMax - 1) / S; x++)
                for (int z = box.zMin / S; z <= (box.zMax - 1) / S; z++)
                    if ((x != cx || z != cz) && DungeonPlacer.Pick(save.seed, x, z, out var pick) && pick.Kind != StructureKind.GoblinFort && pick.Kind != StructureKind.ShipCrash) return false;
            return true;
        }

        // ---- the blocks -------------------------------------------------------------------------------------------------------

        void Cut(Plan p)
        {
            void Add(Vector3Int local, BlockType b, bool shell)
            {
                var v = p.At(local);
                int key = v.x / S * Side + v.z / S;
                if (!p.Parts.TryGetValue(key, out var list)) p.Parts[key] = list = new List<int>();
                list.Add(Chunk.Index(v.x % S, v.y, v.z % S) * 512 + (int)b * 2 + (shell ? 1 : 0));
            }
            foreach (var kv in p.Maze.Blocks) Add(kv.Key, kv.Value, false);
            foreach (var v in p.Maze.Shell) Add(v, p.Deep ? BlockType.Stone : BlockType.SoftStone, true);
        }

        /// <summary>Writes this chunk's part of its region's maze. Null if there is none here.</summary>
        public PlacedDungeon Stamp(Chunk c, bool deep, out BoundsInt room)
        {
            room = default;
            if (!layout.Mazes(c.X, c.Z)) return null;
            var p = PlanFor(c.X / Region, c.Z / Region, deep);
            if (p == null || !p.Parts.TryGetValue(c.X * Side + c.Z, out var parts)) return null;
            int x0 = c.X * S, z0 = c.Z * S;
            // Tin and cobaltine are strip-mining ores: no structure may open a vein to the air or cut one.
            OreGenerator.ClearStripOre(c, p.Room.xMin - x0, p.Room.yMin, p.Room.zMin - z0, p.Room.xMax - x0, p.Room.yMax, p.Room.zMax - z0);
            var site = new PlacedDungeon { Kind = StructureKind.GoblinMaze, Variant = deep ? "tier 2 maze" : "tier 1 maze", Origin = p.Door, Entrance = p.At(new Vector3Int(0, 1, 1)) };
            foreach (int part in parts)
            {
                int i = part / 512; var b = (BlockType)(part % 512 / 2);
                var here = (BlockType)c.Blocks[i];
                if ((part & 1) != 0) { if (here == BlockType.Air || BlockInfo.IsLiquid(here)) c.Blocks[i] = (byte)b; continue; }
                c.Blocks[i] = (byte)b;
                if (b == BlockType.Torch || b == BlockType.Lantern) site.Lamps.Add(new Vector3Int(x0 + i % S, i / (S * S), z0 + i / S % S));
            }
            foreach (var m in p.Maze.Markers)
            {
                var v = p.At(m.Pos);
                if (v.x < x0 || v.z < z0 || v.x >= x0 + S || v.z >= z0 + S) continue;
                if (m.Kind == MarkerKind.LootCrate) site.Crates.Add((v, m.Loot));
                else if (m.Kind == MarkerKind.GoblinSpawn && site.Guards.Count < DungeonSettings.MazeGuardsPerChunk)
                    site.Guards.Add(new StructureMarker { Kind = m.Kind, Pos = v, Guard = m.Guard, Leash = m.Leash, Tag = m.Tag });
            }
            c.UpdateOpenSlices();
            room = new BoundsInt(x0, p.Room.yMin, z0, S, p.Room.size.y, S);
            return site;
        }
    }
}
