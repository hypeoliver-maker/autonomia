using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Autonomia.EditorTools
{
    /// <summary>
    /// The goblin mazes (Structures/GoblinMaze.cs, MazeDungeons.cs): every layout can be walked from the door to the treasure, and in the world
    /// they are common enough, sealed off from liquids, and the same in any loading order.
    /// Batch: -executeMethod Autonomia.EditorTools.MazeTests.Run
    /// </summary>
    public static class MazeTests
    {
        const int S = Chunk.S;
        static bool ok;
        static void Check(bool pass, string what) { if (!pass) ok = false; Debug.Log("[Maze] " + (pass ? "PASS " : "FAIL ") + what); }

        /// <summary>Everywhere you can walk to: two blocks of room, one block up at a time, any drop of up to three.</summary>
        static Dictionary<Vector3Int, int> Walk(Vector3Int start, System.Func<Vector3Int, BlockType> at, int most)
        {
            bool Room(Vector3Int p) => !BlockInfo.IsSolid(at(p)) && !BlockInfo.IsSolid(at(p + Vector3Int.up));
            bool Stand(Vector3Int p) => Room(p) && BlockInfo.IsSolid(at(p + Vector3Int.down));
            var far = new Dictionary<Vector3Int, int> { [start] = 0 };
            var todo = new Queue<Vector3Int>(); todo.Enqueue(start);
            while (todo.Count > 0 && far.Count < most)
            {
                var p = todo.Dequeue();
                foreach (var d in new[] { Vector3Int.left, Vector3Int.right, Vector3Int.forward, Vector3Int.back })
                    for (int up = 1; up >= -3; up--)
                    {
                        var q = p + d + Vector3Int.up * up;
                        if (!Stand(q)) continue;
                        if (up == 1 && BlockInfo.IsSolid(at(p + Vector3Int.up * 2)) || up < 0 && !Room(p + d)) break;
                        if (!far.ContainsKey(q)) { far[q] = far[p] + 1; todo.Enqueue(q); }
                        break;
                    }
            }
            return far;
        }

        static string Picture(GoblinMaze m, int floor)
        {
            int x0 = m.Blocks.Keys.Min(p => p.x), x1 = m.Blocks.Keys.Max(p => p.x), z1 = m.Blocks.Keys.Max(p => p.z);
            var sb = new StringBuilder();
            for (int z = z1; z >= 1; z--)
            {
                for (int x = x0; x <= x1; x++)
                {
                    var g = m.Markers.FirstOrDefault(k => k.Pos == new Vector3Int(x, floor + 1, z));
                    char c = m.Blocks.TryGetValue(new Vector3Int(x, floor + 1, z), out var b) ? b == BlockType.Air ? '.' : b == BlockType.Torch ? '*' : b == BlockType.Crate ? 'C' : 'o' : '#';
                    if (g != null && g.Kind == MarkerKind.GoblinSpawn) c = g.Guard.ToString() == "Bowman" ? 'b' : g.Guard == GoblinKind.Bomber ? 'T' : g.Guard.ToString()[0];
                    sb.Append(c);
                }
                sb.Append('\n');
            }
            return sb.ToString();
        }

        [MenuItem("Autonomia/Checks/Goblin mazes")]
        public static void Run()
        {
            ok = true;
            foreach (bool deep in new[] { false, true })
            {
                int lost = 0, badGuard = 0, badCrate = 0, outside = 0, low = 0, crowd = 0;
                var ways = new List<int>(); var guards = new List<int>(); var ends = new List<int>(); var crates = new List<int>(); var walk = new List<int>();
                var kinds = new Dictionary<GoblinKind, int>();
                for (int seed = 1; seed <= 150; seed++)
                {
                    int entry = seed % GoblinMaze.Cells(deep);
                    var m = GoblinMaze.Generate(seed * 7717, deep, entry);
                    BlockType At(Vector3Int p) => m.Blocks.TryGetValue(p, out var b) ? b : BlockType.Stone;
                    var far = Walk(new Vector3Int(0, 1, 1), At, 100000);
                    var box = GoblinMaze.Box(deep, entry);
                    if (m.Blocks.Keys.Concat(m.Shell).Any(p => !box.Contains(p))) outside++;
                    bool Near(Vector3Int p) => new[] { Vector3Int.left, Vector3Int.right, Vector3Int.forward, Vector3Int.back }.Any(d => far.ContainsKey(p + d));
                    if (!Near(m.Treasure + Vector3Int.left * 0) && !Near(m.Treasure + Vector3Int.forward) && !Near(m.Treasure + Vector3Int.back)) lost++;
                    else walk.Add(far.Where(k => (k.Key - m.Treasure).sqrMagnitude <= 8).Select(k => k.Value).DefaultIfEmpty(0).Min());
                    int g = 0, cr = 0;
                    foreach (var k in m.Markers)
                    {
                        if (k.Kind == MarkerKind.GoblinSpawn)
                        {
                            g++; kinds.TryGetValue(k.Guard, out int had); kinds[k.Guard] = had + 1;
                            if (!far.ContainsKey(k.Pos)) badGuard++;
                        }
                        else { cr++; if (At(k.Pos) != BlockType.Crate || !Near(k.Pos) && k.Tag != "the hoard" || k.Loot.Length == 0) badCrate++; }
                    }
                    foreach (var pc in m.Markers.Where(k => k.Kind == MarkerKind.GoblinSpawn).GroupBy(k => (Mathf.FloorToInt(k.Pos.x / 20f), Mathf.FloorToInt(k.Pos.z / 20f)))) if (pc.Count() > 16) crowd++;
                    if (m.Blocks.Count(b => b.Key.y > 0 && b.Value == BlockType.Torch) < 6) low++;
                    ways.Add(m.WayIn); guards.Add(g); ends.Add(m.DeadEnds); crates.Add(cr);
                    if (seed == 3) for (int f = 0; f <= (deep ? 1 : 0); f++) Debug.Log("[Maze] tier " + (deep ? 2 : 1) + " floor " + f + "\n" + Picture(m, -f * GoblinMaze.Storey));
                }
                string t = deep ? "tier 2" : "tier 1";
                Debug.Log($"[Maze] {t}: {ways.Average():0.0} cells to the treasure ({ways.Min()}-{ways.Max()}), {walk.DefaultIfEmpty(0).Average():0} blocks of walking, {guards.Average():0.0} goblins ({guards.Min()}-{guards.Max()}), {ends.Average():0.0} dead ends, {crates.Average():0.0} crates; " + string.Join(", ", kinds.OrderByDescending(k => k.Value).Select(k => k.Key + " " + k.Value)));
                Check(lost == 0, $"{t}: the treasure can be walked to in every maze ({lost} lost)");
                Check(badGuard == 0, $"{t}: every goblin stands where you can walk ({badGuard} do not)");
                Check(badCrate == 0, $"{t}: every crate can be reached and holds something ({badCrate} do not)");
                Check(outside == 0 && crowd == 0 && low == 0, $"{t}: inside its box, no more than 16 goblins a chunk, lit ({outside}, {crowd}, {low})");
                Check(guards.Average() >= (deep ? 20 : 11) && guards.Max() <= 60, $"{t}: filled with goblins");
                Check(kinds[GoblinKind.Bowman] > kinds[GoblinKind.Crossbowman] * 2, $"{t}: bows are more common than crossbows");
                Check(GoblinMaze.Generate(99, deep, 2).Blocks.OrderBy(b => b.Key.GetHashCode()).SequenceEqual(GoblinMaze.Generate(99, deep, 2).Blocks.OrderBy(b => b.Key.GetHashCode())), $"{t}: the same seed gives the same maze");
            }

            foreach (int seed in new[] { 12345, 777 })
            {
                var save = new SaveData { seed = seed, oreLayout = OreLayout.Current, dungeonLayout = DungeonLayout.Current };
                var layout = new DungeonLayout(save);
                var mazes = new MazeDungeons(save, layout, new CaveWalkways(save, layout));
                foreach (bool deep in new[] { false, true })
                {
                    var clock = System.Diagnostics.Stopwatch.StartNew();
                    var found = new List<MazeDungeons.Plan>(); int regions = 0; double worst = 0; var each = new List<double>();
                    for (int rx = 20; rx < 30; rx++) for (int rz = 20; rz < 30; rz++)
                    {
                        double t0 = clock.Elapsed.TotalMilliseconds;
                        var p = mazes.PlanFor(rx, rz, deep); regions++;
                        each.Add(clock.Elapsed.TotalMilliseconds - t0);
                        worst = System.Math.Max(worst, each[each.Count - 1]);
                        if (p != null) found.Add(p);
                    }
                    Check(found.Count >= regions * (deep ? 0.3f : 0.2f), $"seed {seed} tier {(deep ? 2 : 1)}: a maze in {found.Count} of {regions} regions of 160 x 160 blocks; {clock.Elapsed.TotalMilliseconds / regions:0} ms a region, worst {worst:0} ms, nine in ten under {each.OrderBy(m => m).ElementAt(regions * 9 / 10):0} ms");
                    int walked = 0, wet = 0, whole = 0, n = 0;
                    foreach (var p in found.Take(5))
                    {
                        n++;
                        var one = new DungeonArea(save, false); var two = new DungeonArea(save, true);
                        one.Load(p.Room); two.Load(p.Room);
                        if (one.Chunks.All(c => c.Value.Blocks.SequenceEqual(two.Chunks[c.Key].Blocks))) whole++;
                        var far = Walk(p.At(new Vector3Int(0, 1, 1)), one.At, 60000);
                        var chest = p.At(p.Maze.Treasure);
                        if (far.Keys.Any(k => (k - chest).sqrMagnitude <= 5)) walked++; else Debug.Log("[Maze] cannot walk in from " + p.Door);
                        foreach (var kv in p.Maze.Blocks)
                            if (kv.Value == BlockType.Air) foreach (var d in new[] { Vector3Int.up, Vector3Int.down, Vector3Int.left, Vector3Int.right, Vector3Int.forward, Vector3Int.back })
                                if ((kv.Key + d).z > 0 && BlockInfo.IsLiquid(one.At(p.At(kv.Key + d)))) wet++;
                        // The door is reached from the cave or the mine outside it.
                        if (!far.ContainsKey(p.At(new Vector3Int(0, 1, 0)))) { Debug.Log("[Maze] nothing before the door " + p.Door + " " + one.At(p.At(new Vector3Int(0, 1, 0)))); wet += 1000; }
                        Debug.Log($"[Maze] seed {seed} tier {(deep ? 2 : 1)} maze: door {p.Door}, treasure {chest}");
                    }
                    Check(walked == n && wet == 0, $"seed {seed} tier {(deep ? 2 : 1)}: {walked} of {n} in the world can be walked to the treasure, dry ({wet})");
                    Check(whole == n, $"seed {seed} tier {(deep ? 2 : 1)}: the same whichever chunk loads first ({whole} of {n})");
                }
            }

            // Older worlds: seen places keep their rules, twice over.
            var map = new byte[(1250 * 1250 + 7) / 8];
            for (int mx = 600; mx < 650; mx++) for (int mz = 600; mz < 650; mz++) { int i = mz * 1250 + mx; map[i >> 3] |= (byte)(1 << (i & 7)); }
            var yesterday = new SaveData { seed = 1, oreLayout = OreLayout.Current, dungeonLayout = "2", mapSeen = System.Convert.ToBase64String(map) };
            var l = new DungeonLayout(yesterday);
            Check(!l.IsOld(250, 250) && !l.Mazes(250, 250) && l.Mazes(100, 100), "a world of yesterday: no mazes where the map was seen, and it keeps its walkways");
            string kept = yesterday.dungeonLayout; yesterday.mapSeen = null; yesterday.x = yesterday.z = 100; yesterday.hasPlayer = true;
            var l2 = new DungeonLayout(yesterday);
            Check(yesterday.dungeonLayout == kept && l2.Mazes(5, 5) && !l2.Mazes(250, 250), "the choice is saved");
            var older = new SaveData { seed = 1, oreLayout = OreLayout.Current, mapSeen = System.Convert.ToBase64String(map) };
            var l3 = new DungeonLayout(older);
            Check(l3.IsOld(250, 250) && !l3.Mazes(250, 250) && l3.Mazes(100, 100), "a world from before the walkways too");
            string first = older.dungeonLayout.Split('|')[1];
            var mixed = new SaveData { seed = 1, oreLayout = OreLayout.Current, dungeonLayout = "1+2:" + first, hasPlayer = true, x = 2000, z = 2000 };
            var l4 = new DungeonLayout(mixed);
            Check(l4.IsOld(250, 250) && !l4.Mazes(250, 250) && !l4.IsOld(100, 100) && l4.Mazes(20, 20), "a world with both older rules keeps them apart");
            Debug.Log("[Maze] FINISHED " + (ok ? "PASSED" : "FAILED"));
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }

        sealed class DungeonArea
        {
            public readonly Dictionary<int, Chunk> Chunks = new Dictionary<int, Chunk>();
            readonly WorldGenerator gen; readonly WorldSites sites; readonly bool backwards;
            public DungeonArea(SaveData save, bool backwards)
            {
                save = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(save));
                gen = new WorldGenerator(save.seed, save); sites = new WorldSites(save); this.backwards = backwards;
            }
            Chunk Get(int cx, int cz)
            {
                int key = cx * WorldSettings.ChunksPerSide + cz;
                if (Chunks.TryGetValue(key, out var c)) return c;
                c = new Chunk(cx, cz); gen.Fill(c); sites.Stamp(c, key, false);
                return Chunks[key] = c;
            }
            public void Load(BoundsInt box)
            {
                var list = new List<(int, int)>();
                for (int x = box.xMin / S - 1; x <= box.xMax / S + 1; x++) for (int z = box.zMin / S - 1; z <= box.zMax / S + 1; z++) list.Add((x, z));
                if (backwards) list.Reverse();
                foreach (var (x, z) in list) Get(x, z);
            }
            public BlockType At(Vector3Int p) => p.y < 1 || p.y >= Chunk.H ? BlockType.Stone : Chunks.TryGetValue(p.x / S * WorldSettings.ChunksPerSide + p.z / S, out var c) ? (BlockType)c.Blocks[Chunk.Index(p.x % S, p.y, p.z % S)] : BlockType.Stone;
        }
    }
}
