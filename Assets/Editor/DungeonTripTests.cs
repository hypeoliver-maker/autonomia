using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Autonomia.EditorTools
{
    /// <summary>
    /// How often do you run into a dungeon on a mining trip? A trip here: you get into a cave, and walk through everything connected to it up to
    /// Reach blocks away. It counts as a find if you come across a mine, hideout or walkway. Also checks the walkways and the rules for older worlds.
    /// Batch: -executeMethod Autonomia.EditorTools.DungeonTripTests.Run
    /// </summary>
    public static class DungeonTripTests
    {
        const int S = Chunk.S, Reach = 60, Trips = 40;
        static bool ok;

        static void Check(bool pass, string what) { if (!pass) ok = false; Debug.Log("[Trips] " + (pass ? "PASS " : "FAIL ") + what); }

        sealed class Area
        {
            public readonly Dictionary<int, Chunk> Chunks = new Dictionary<int, Chunk>();
            public readonly WorldGenerator Gen; public readonly WorldSites Sites;
            public Area(SaveData save) { Gen = new WorldGenerator(save.seed, save); Sites = new WorldSites(save); }
            public Chunk Get(int cx, int cz)
            {
                int key = cx * WorldSettings.ChunksPerSide + cz;
                if (Chunks.TryGetValue(key, out var c)) return c;
                c = new Chunk(cx, cz); Gen.Fill(c); Sites.Stamp(c, key, false);
                return Chunks[key] = c;
            }
            public BlockType At(Vector3Int p) => (BlockType)Get(p.x / S, p.z / S).Blocks[Chunk.Index(p.x % S, p.y, p.z % S)];
        }

        static SaveData Save(int seed) => new SaveData { seed = seed, oreLayout = OreLayout.Current, dungeonLayout = DungeonLayout.Current };

        /// <summary>One trip. deep: in the regular stone (tier 2), else in the soft stone.</summary>
        static bool Trip(Area area, System.Random rng, bool deep, out string found, out int walked)
        {
            found = null; walked = 0;
            for (int attempt = 0; attempt < 40; attempt++)
            {
                int x = rng.Next(1500, 8500), z = rng.Next(1500, 8500);
                area.Gen.StoneLayers(x, z, out int ht, out int sb);
                int ground = area.Gen.Height(x, z), lo = deep ? ht + 20 : sb + 5, hi = deep ? sb - 8 : ground - 10;
                var start = Vector3Int.zero;
                var here = area.Get(x / S, z / S);
                for (int y = hi; y > lo && start == Vector3Int.zero; y--)
                    if (here.Blocks[Chunk.Index(x % S, y, z % S)] == 0 && here.Blocks[Chunk.Index(x % S, y + 1, z % S)] == 0) start = new Vector3Int(x, y, z);
                if (start == Vector3Int.zero) continue;
                var seen = new HashSet<Vector3Int> { start };
                var todo = new Queue<Vector3Int>(); todo.Enqueue(start);
                var dirs = new[] { Vector3Int.up, Vector3Int.down, Vector3Int.left, Vector3Int.right, Vector3Int.forward, Vector3Int.back };
                while (todo.Count > 0 && seen.Count < 60000)
                {
                    var p = todo.Dequeue();
                    foreach (var d in dirs)
                    {
                        var q = p + d;
                        if (Mathf.Abs(q.x - x) > Reach || Mathf.Abs(q.z - z) > Reach || q.y < 8 || q.y > ground + 2) continue;
                        if (deep ? q.y > sb : q.y < sb) continue;
                        if (seen.Contains(q)) continue;
                        var b = area.At(q);
                        if (b == BlockType.Planks || b == BlockType.Crate || b == BlockType.WoodFence)   // you see it from the cave
                        {
                            var site = area.Sites.Dungeons.Loaded.OrderBy(s => (s.Origin - q).sqrMagnitude).FirstOrDefault();
                            found = site == null ? "goblin site" : site.Kind + " " + site.Variant;
                            walked = seen.Count; return true;
                        }
                        if (b != BlockType.Air && !BlockInfo.IsLight(b) && b != BlockType.Water) continue;
                        seen.Add(q); todo.Enqueue(q);
                    }
                }
                walked = seen.Count;
                if (walked < 1500) continue;   // a tiny pocket: no trip, you would dig on
                return false;
            }
            return false;
        }

        [MenuItem("Autonomia/Checks/Dungeons on mining trips")]
        public static void Run()
        {
            ok = true;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            foreach (bool deep in new[] { false, true })
            {
                int hits = 0, n = 0; var kinds = new List<string>();
                foreach (int seed in new[] { 12345, 777 })
                    for (int i = 0; i < Trips / 2; i++)
                    {
                        if (Trip(new Area(Save(seed)), new System.Random(seed + i * 101 + (deep ? 5 : 0)), deep, out string f, out _)) { hits++; kinds.Add(f); }
                        n++;
                    }
                float share = hits / (float)n;
                Debug.Log($"[Trips] {(deep ? "regular stone (tier 2)" : "soft stone (tier 1)")}: a dungeon on {hits} of {n} trips ({share:P0}): " + string.Join(", ", kinds.GroupBy(k => k).Select(g => g.Count() + " " + g.Key)));
                Check(share >= 0.25f && share <= 0.62f, (deep ? "deep" : "shallow") + " trips find a dungeon about every second or third time");
            }
            Debug.Log($"[Trips] {clock.Elapsed.TotalSeconds:0} s");

            // Walkways: found, the same in any loading order, no liquid touched.
            clock.Restart();
            var ways = new CaveWalkways(Save(12345), new DungeonLayout(Save(12345)));
            var places = ways.Near(5000, 5000, 7).ToList();
            Check(places.Count > 5, $"walkways in 15 x 15 regions: {places.Count} ({clock.Elapsed.TotalMilliseconds / 225:0.0} ms a region)");
            if (places.Count > 0)
            {
                var at = places[0]; int cx = at.x / S, cz = at.z / S;
                Area one = new Area(Save(12345)), two = new Area(Save(12345));
                for (int a = -2; a <= 2; a++) for (int b = -2; b <= 2; b++) { one.Get(cx + a, cz + b); two.Get(cx - a, cz - b); }
                Check(one.Chunks.All(c => c.Value.Blocks.SequenceEqual(two.Chunks[c.Key].Blocks)), "a walkway is the same whichever chunk loads first");
                int planks = one.Chunks.Values.Sum(c => c.Blocks.Count(b => b == (byte)BlockType.Planks)), posts = one.Chunks.Values.Sum(c => c.Blocks.Count(b => b == (byte)BlockType.Log));
                Check(planks > 60, $"it is made of {planks} planks and stands on {posts} logs, at {at}");
            }

            // An older world: what was seen keeps the old rules, and the choice is saved.
            var fresh = Save(12345);
            var map = new byte[(1250 * 1250 + 7) / 8];
            for (int mx = 600; mx < 650; mx++) for (int mz = 600; mz < 650; mz++) { int i = mz * 1250 + mx; map[i >> 3] |= (byte)(1 << (i & 7)); }
            var old = new SaveData { seed = 12345, oreLayout = OreLayout.Current, hasPlayer = true, x = 5000, z = 5000, mapSeen = System.Convert.ToBase64String(map) };
            var layout = new DungeonLayout(old);
            Check(layout.IsOld(250, 250) && layout.IsOld(241, 259) && !layout.IsOld(230, 250) && !layout.IsOld(100, 100), "an older world keeps the old rules only where the map was seen");
            string saved = old.dungeonLayout; old.mapSeen = null; old.x = 100; old.z = 100;
            var again = new DungeonLayout(JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(old)));
            Check(again.IsOld(250, 250) && !again.IsOld(5, 5) && old.dungeonLayout == saved, "the choice is saved and stays the same later");
            Check(!new DungeonLayout(fresh).IsOld(250, 250), "a new world has the new rules everywhere");
            int more = 0, before = 0;
            for (int x = 100; x < 400; x++) for (int z = 100; z < 400; z++) { if (DungeonPlacer.Pick(1, x, z, out _, false)) before++; if (DungeonPlacer.Pick(1, x, z, out _)) more++; }
            Check(more > before * 1.8f, $"dungeon spots in 300 x 300 chunks: {before} before, {more} now");
            Debug.Log("[Trips] FINISHED " + (ok ? "PASSED" : "FAILED"));
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }
    }
}
