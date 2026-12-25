using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Autonomia.EditorTools
{
    /// <summary>
    /// The goblin fortress, the fallen dwarf kingdom, dwarf gold, runes and the new enemies (Oliver, 25 Dec 2026).
    /// Batch, three parts that can run side by side in copies of the project: -executeMethod Autonomia.EditorTools.KingdomTests.Plans
    /// (every layout can be walked and nobody gets stuck), .Places (where they stand in real worlds, whatever loads first), .Works (runes, trade, totems).
    /// </summary>
    public static class KingdomTests
    {
        const int S = Chunk.S;
        static readonly StringBuilder report = new StringBuilder();
        static bool failed;
        static void Check(bool ok, string what) { if (!ok) failed = true; report.AppendLine((ok ? "  PASS  " : "  FAIL  ") + what); }
        static void Note(string what) => report.AppendLine("        " + what);

        static void Do(string name, Action what)
        {
            if (!Application.isBatchMode || Application.isPlaying) throw new InvalidOperationException("Batch mode only");
            failed = false; report.Clear();
            var clock = System.Diagnostics.Stopwatch.StartNew();
            try { what(); } catch (Exception e) { failed = true; report.AppendLine("  FAIL  crashed: " + e); }
            Debug.Log("[KingdomTests " + name + "] " + clock.Elapsed.TotalSeconds.ToString("0") + " s\n" + report);
            Debug.Log("[KingdomTests " + name + "] " + (failed ? "FAILED" : "PASSED"));
            EditorApplication.Exit(failed ? 1 : 0);
        }

        // ---- walking ------------------------------------------------------------------------------------------------------------

        /// <summary>Where feet can be, in half blocks: on a block, on a half block, or on water. A step or jump up is at most one block.</summary>
        sealed class Walker
        {
            readonly SiteVolume v; readonly bool rock;
            public readonly HashSet<Vector3Int> Out = new HashSet<Vector3Int>(), Home = new HashSet<Vector3Int>();
            public Walker(SiteVolume v, bool rock)
            {
                this.v = v; this.rock = rock;
                var start = new Vector3Int(v.Entrance.x, v.Entrance.y * 2, v.Entrance.z);
                Fill(start, Out, false); Fill(start, Home, true);
            }
            BlockType At(int x, int y, int z)
            {
                byte b = v.Raw(x, y, z);
                if (b != SiteVolume.Keep) return (BlockType)b;
                if (rock && z >= DwarfKingdom.GateZ) return BlockType.Stone;
                if (rock && x >= 0 && x < v.W && z >= 0) return y <= Mathf.Clamp(v.Floor, v.Low[x + z * v.W], v.High[x + z * v.W]) ? BlockType.Stone : BlockType.Air;
                return y <= v.Floor ? BlockType.Stone : BlockType.Air;
            }
            bool Full(int x, int y, int z) { var b = At(x, y, z); return BlockInfo.IsSolid(b) && !HalfBlocks.IsHalf(b); }
            bool Halved(int x, int y, int z) => HalfBlocks.IsHalf(At(x, y, z));
            bool Water(int x, int y, int z) => At(x, y, z) == BlockType.Water;
            /// <summary>Room for a body with its feet at this height (half blocks): nearly two blocks.</summary>
            bool Room(int x, int h, int z)
            {
                int y = h >> 1;
                if ((h & 1) == 0 ? Full(x, y, z) || Halved(x, y, z) : Full(x, y, z)) return false;
                if (Full(x, y + 1, z) || Halved(x, y + 1, z)) return false;
                return (h & 1) == 0 || !Full(x, y + 2, z) && !Halved(x, y + 2, z);
            }
            bool Stand(int x, int h, int z)
            {
                if (x < 0 || z < 0 || x >= v.W || z >= v.D || h < 2 || !Room(x, h, z)) return false;
                int y = h >> 1;
                return (h & 1) == 1 ? Halved(x, y, z) || Water(x, y, z) : Full(x, y - 1, z) || Water(x, y, z);
            }
            void Fill(Vector3Int start, HashSet<Vector3Int> seen, bool backwards)
            {
                var todo = new Queue<Vector3Int>(); todo.Enqueue(start); seen.Add(start);
                while (todo.Count > 0)
                {
                    var p = todo.Dequeue();
                    void Go(Vector3Int q) { if (seen.Add(q)) todo.Enqueue(q); }
                    foreach (int up in new[] { -1, 1 }) if (Stand(p.x, p.y + up, p.z) && Water(p.x, p.y + up >> 1, p.z)) Go(new Vector3Int(p.x, p.y + up, p.z));
                    foreach (var d in new[] { Vector3Int.left, Vector3Int.right, Vector3Int.forward, Vector3Int.back })
                    {
                        int x = p.x + d.x, z = p.z + d.z;
                        if (!backwards)
                        {
                            // up to a block higher, or down as far as it falls
                            for (int h = p.y + 2; h >= 2; h--)
                            {
                                if (h > p.y && !Room(p.x, h, p.z)) continue;
                                if (h <= p.y && !Room(x, h, z)) break;
                                if (!Stand(x, h, z)) continue;
                                Go(new Vector3Int(x, h, z)); break;
                            }
                        }
                        else
                            // where could you have come from? From a block lower, or from anything higher that you can fall from.
                            for (int h = Mathf.Max(2, p.y - 2); h < v.H * 2; h++)
                            {
                                if (h < p.y && !Room(x, p.y, z)) continue;
                                if (h > p.y && !Room(p.x, h, p.z)) break;
                                if (Stand(x, h, z)) Go(new Vector3Int(x, h, z));
                            }
                    }
                }
            }
            public bool Reach(Vector3Int cell, int r = 0)
            {
                for (int a = -r; a <= r; a++) for (int b = -r; b <= r; b++) for (int h = -1; h <= 1; h++) if (Out.Contains(new Vector3Int(cell.x + a, cell.y * 2 + h, cell.z + b))) return true;
                return false;
            }
            public bool Standing(Vector3Int cell) => Stand(cell.x, cell.y * 2, cell.z) || Stand(cell.x, cell.y * 2 + 1, cell.z);
            public List<Vector3Int> Traps() => Out.Where(p => !Home.Contains(p)).ToList();
        }

        static void Slices(SiteVolume v, string file, int[] floors, HashSet<Vector3Int> walk)
        {
            const int K = 5;
            var t = new Texture2D(v.W * K * floors.Length, v.D * K, TextureFormat.RGB24, false);
            var px = new Color32[t.width * t.height];
            for (int f = 0; f < floors.Length; f++)
                for (int z = 0; z < v.D; z++) for (int x = 0; x < v.W; x++)
                {
                    int y = floors[f]; byte raw = v.Raw(x, y, z); var b = (BlockType)raw;
                    Color c = raw == SiteVolume.Keep ? new Color(.12f, .14f, .16f) : b == BlockType.Air ? (v.Solid(x, y - 1, z) ? new Color(.78f, .76f, .70f) : v.Is(x, y - 1, z, BlockType.Water) ? new Color(.2f, .5f, .9f) : new Color(.45f, .45f, .5f)) : ItemInfo.Colour((ushort)b);
                    if (raw != SiteVolume.Keep && b == BlockType.Air && walk.Contains(new Vector3Int(x, y * 2, z))) c = Color.Lerp(c, new Color(.5f, .95f, .55f), .35f);
                    foreach (var m in v.Markers) if (m.Pos.x == x && m.Pos.z == z && m.Pos.y == y)
                            c = m.Kind == MarkerKind.LootCrate ? Color.yellow : m.Kind == MarkerKind.Spider ? Color.black : m.Kind == MarkerKind.Craftsman ? Color.blue : m.Kind != MarkerKind.GoblinSpawn ? Color.white :
                                m.Guard == GoblinKind.Brute ? Color.red : m.Guard == GoblinKind.BeastMaster ? Color.magenta : new Color(.1f, .6f, .1f);
                    for (int a = 0; a < K; a++) for (int e = 0; e < K; e++) px[(z * K + a) * t.width + f * v.W * K + x * K + e] = c;
                }
            t.SetPixels32(px); System.IO.File.WriteAllBytes(file, t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t);
        }

        // ---- the layouts ------------------------------------------------------------------------------------------------------------

        public static void Plans() => Do("Plans", () =>
        {
            var guards = new List<int>(); var kinds = new Dictionary<GoblinKind, int>();
            string bad = "", shots = Environment.GetEnvironmentVariable("KINGDOM_SHOTS");
            int soft = 0, totems = 0, brutes = 99, masters = 99, crates = 99, most = 0, ends = 99, rooms = 99, coins = 0;
            for (int seed = 1; seed <= 12; seed++)
            {
                var v = GoblinFortress.Build(seed * 7717, out var made);
                var w = new Walker(v, false);
                foreach (var m in v.Markers)
                {
                    if (m.Kind == MarkerKind.GoblinSpawn && (!w.Standing(m.Pos) || !w.Reach(m.Pos))) bad += " guard " + m.Guard + " " + m.Tag + m.Pos + " in " + seed + ";";
                    if (m.Kind == MarkerKind.LootCrate && !w.Reach(m.Pos, 1) && !w.Reach(m.Pos + Vector3Int.up, 1)) bad += " crate " + m.Tag + m.Pos + " in " + seed + ";";
                }
                var g = v.Markers.Where(m => m.Kind == MarkerKind.GoblinSpawn).ToList();
                guards.Add(g.Count);
                foreach (var m in g) kinds[m.Guard] = kinds.TryGetValue(m.Guard, out int n) ? n + 1 : 1;
                brutes = Mathf.Min(brutes, g.Count(m => m.Guard == GoblinKind.Brute)); masters = Mathf.Min(masters, g.Count(m => m.Guard == GoblinKind.BeastMaster));
                crates = Mathf.Min(crates, v.Markers.Count(m => m.Kind == MarkerKind.LootCrate)); rooms = Mathf.Min(rooms, made.RoomCount); ends = Mathf.Min(ends, made.DeadEnds);
                int t = v.Cells.Count(b => b == (byte)BlockType.GoblinTotem); if (t != 1) totems++;
                for (int i = 0; i < v.Cells.Length; i++) if (v.Cells[i] == (byte)BlockType.GoblinTotem) { var at = new Vector3Int(i % v.W, i / (v.W * v.D), i / v.W % v.D); if (!w.Reach(at, 1) && !w.Reach(at + Vector3Int.down, 1)) bad += " totem" + at + " in " + seed + ";"; }
                var traps = w.Traps(); if (traps.Count > 0) { most = Mathf.Max(most, traps.Count); bad += " trap " + traps.Count + " at " + traps[0] + " in " + seed + ";"; }
                soft += Soft(v, true, out string what); if (what != null && seed == 1) Note("fortress shell: " + what);
                if (seed == 1)
                {
                    Note("fortress " + v.W + " x " + v.D + ", " + v.H + " high, " + w.Out.Count + " places to stand, " + guards[0] + " goblins, " + made.RoomCount + " rooms, " + made.DeadEnds + " dead ends");
                    if (shots != null) Slices(v, shots + "/fort.png", new[] { v.Floor - 5, v.Floor + 1, v.Floor + 7, v.Floor + 10 }, w.Out);
                }
            }
            Check(bad == "", "12 fortresses: every goblin, crate and totem can be reached and nobody gets stuck" + (bad.Length > 900 ? bad.Substring(0, 900) : bad));
            Check(totems == 0, "exactly one goblin totem in each");
            Check(guards.Min() >= 45, "a lot more goblins: " + guards.Min() + " to " + guards.Max() + " (the small fort had about 10): " + string.Join(", ", kinds.Select(k => k.Key + " " + k.Value / 12f)));
            Check(brutes >= 1 && masters >= 1, "at least " + brutes + " brutes and " + masters + " beast masters in each");
            Check(rooms >= 10 && ends >= 3 && crates >= 8, "at least " + rooms + " rooms, " + ends + " dead ends, " + crates + " crates");
            Check(soft == 0, "its walls, floors and roofs are of blocks nothing breaks");

            bad = ""; int spiders = 99, dwarfs = 0, chests = 99; float kingBuild = 0f;
            for (int seed = 1; seed <= 10; seed++)
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                var v = DwarfKingdom.Build(seed * 991);
                kingBuild = Mathf.Max(kingBuild, (float)clock.Elapsed.TotalMilliseconds);
                var w = new Walker(v, true);
                foreach (var m in v.Markers)
                {
                    if (m.Kind == MarkerKind.LootCrate && !w.Reach(m.Pos, 1) && !w.Reach(m.Pos + Vector3Int.up, 1)) bad += " crate " + m.Tag + m.Pos + " in " + seed + ";";
                    if (m.Kind == MarkerKind.Spider && (!w.Standing(m.Pos) || !w.Reach(m.Pos))) bad += " spider " + m.Pos + " in " + seed + ";";
                    if (m.Kind == MarkerKind.Craftsman) { dwarfs++; if (!w.Reach(m.Pos)) bad += " dwarf" + m.Pos + " in " + seed + ";"; }
                    if (m.Kind == MarkerKind.GoblinSpawn) bad += " a goblin in " + seed + ";";
                    if (m.Kind == MarkerKind.LootCrate && m.Loot.Any(l => l.id == (ushort)ItemId.GoldCoin)) coins++;
                }
                spiders = Mathf.Min(spiders, v.Markers.Count(m => m.Kind == MarkerKind.Spider)); chests = Mathf.Min(chests, v.Markers.Count(m => m.Kind == MarkerKind.LootCrate));
                var traps = w.Traps(); if (traps.Count > 0) bad += " trap " + traps.Count + " at " + string.Join(" ", traps.Take(4)) + " in " + seed + ";";
                int leaks = Leaks(v, out string leak); if (leaks > 0) bad += " " + leaks + " holes in the shell, " + leak + " in " + seed + ";";
                if (seed == 1)
                {
                    int cracked = v.Cells.Count(b => b == (byte)BlockType.DwarfCracked), whole = v.Cells.Count(b => b == (byte)BlockType.DwarfStone);
                    Note("kingdom " + v.W + " x " + v.D + ", " + v.H + " high, " + w.Out.Count + " places to stand, " + cracked * 100 / (cracked + whole) + "% cracked, " + v.Cells.Count(b => b == (byte)BlockType.DwarfLamp) + " lamps, built in " + clock.ElapsedMilliseconds + " ms");
                    if (shots != null) Slices(v, shots + "/kingdom.png", new[] { v.Floor + 1, v.Floor - 11, v.Floor - 23 }, w.Out);
                }
            }
            Check(bad == "", "10 kingdoms: every crate, spider and the dwarf can be reached, nobody gets stuck, no hole in the shell" + (bad.Length > 1200 ? bad.Substring(0, 1200) : bad));
            Check(dwarfs == 10, "one dwarf in each");
            Check(spiders >= 30 && chests >= 10, "at least " + spiders + " lone spiders and " + chests + " crates in each");
            Check(coins == 0, "no gold coins in the kingdom's own crates");
            Check(Enumerable.SequenceEqual(DwarfKingdom.Build(5).Cells, DwarfKingdom.Build(5).Cells) && Enumerable.SequenceEqual(GoblinFortress.Build(5).Cells, GoblinFortress.Build(5).Cells), "the same seed gives the same place");
        });

        // Solid blocks of a fortress with air on one side that a pickaxe would break: furniture may, walls may not. Counted on the outer walls and floors.
        static int Soft(SiteVolume v, bool fort, out string what)
        {
            int n = 0; what = null;
            var kinds = new Dictionary<BlockType, int>();
            foreach (var b in v.Cells) if (b != SiteVolume.Keep && BlockInfo.IsSolid((BlockType)b)) kinds[(BlockType)b] = kinds.TryGetValue((BlockType)b, out int k) ? k + 1 : 1;
            what = string.Join(", ", kinds.OrderByDescending(k => k.Value).Take(14).Select(k => k.Key + " " + k.Value));
            // every floor block under a room, and the block over it
            for (int y = v.Floor; y < v.H - 1; y++) for (int z = 10; z < v.D - 10; z++) for (int x = 10; x < v.W - 10; x++)
            {
                byte b = v.Raw(x, y, z);
                if (b == SiteVolume.Keep || !BlockInfo.IsSolid((BlockType)b) || Mining.Unbreakable((BlockType)b)) continue;
                bool inner = v.Air(x, y + 1, z) && v.Air(x, y - 1, z);     // a floor you could dig through
                if (inner && (BlockType)b != BlockType.Planks && (BlockType)b != BlockType.Log && !BlockInfo.IsPlant((BlockType)b)) { n++; if (n < 6) what += " !" + (BlockType)b + new Vector3Int(x, y, z); }
            }
            return n;
        }

        static int Leaks(SiteVolume v, out string first)
        {
            int n = 0; first = null;
            for (int y = 1; y < v.H - 1; y++) for (int z = DwarfKingdom.GateZ + 9; z < v.D - 1; z++) for (int x = 1; x < v.W - 1; x++)
            {
                byte b = v.Raw(x, y, z);
                if (b == SiteVolume.Keep || BlockInfo.IsSolid((BlockType)b) && b != (byte)BlockType.Water) continue;
                foreach (var d in new[] { Vector3Int.left, Vector3Int.right, Vector3Int.up, Vector3Int.down, Vector3Int.forward, Vector3Int.back })
                    if (v.Raw(x + d.x, y + d.y, z + d.z) == SiteVolume.Keep) { n++; first ??= new Vector3Int(x, y, z).ToString(); }
            }
            return n;
        }

        // ---- where they stand ---------------------------------------------------------------------------------------------------------

        public static void Places() => Do("Places", () =>
        {
            foreach (int seed in new[] { 12345, 777 })
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                var gen = new WorldGenerator(seed); var save = new SaveData { seed = seed };
                var big = BigSites.Apart(save, gen);
                int forts = 0, kings = 0, fr = 0, kr = 0; double worst = 0; BigSites.Plan fort = null, king = null;
                // a part of the world big enough to count in
                for (int x = 3; x < 9; x++) for (int z = 3; z < 9; z++)
                {
                    clock.Restart(); fr++; var p = big.PlanFor(BigKind.Fortress, x, z); worst = Math.Max(worst, clock.Elapsed.TotalSeconds);
                    if (p != null) { forts++; fort ??= p; }
                }
                for (int x = 0; x < 10; x++) for (int z = 0; z < 10; z++)
                {
                    clock.Restart(); kr++; var p = big.PlanFor(BigKind.Kingdom, x, z); worst = Math.Max(worst, clock.Elapsed.TotalSeconds);
                    if (p != null) { kings++; king ??= p; }
                }
                int all = forts * (500 / KingdomSettings.FortressRegion) * (500 / KingdomSettings.FortressRegion) / fr;
                Check(all >= 25 && all <= 125, "seed " + seed + ": " + forts + " fortresses in " + fr + " regions, about " + all + " in the whole world (small forts before: about 500)");
                Check(kings >= 5 && kings <= 80, "seed " + seed + ": " + kings + " dwarf kingdoms in the whole world, all in mountains");
                Check(worst < 6, "finding a place takes at most " + worst.ToString("0.0") + " s (on a worker thread)");
                foreach (var p in new[] { fort, king })
                {
                    if (p == null) continue;
                    if (p.Kind == BigKind.Kingdom)
                    {
                        // From the way in outwards the land may go up and down, but not as a wall.
                        int before = p.Origin.y + p.V.Floor, step = 0;
                        for (int far = 0; far < 40; far++) { var o = p.At(new Vector3Int(p.V.W / 2, 0, -far)); int y = gen.Sample(o.x, o.z).Ground; step = Mathf.Max(step, far == 0 ? Mathf.Max(0, y - before - 8) : Mathf.Abs(y - before)); before = y; }
                        Note("kingdom " + seed + ": the biggest step on the way to it is " + step);
                    }
                    // Stamped from left to right and from right to left: the same chunks.
                    long a = Stamped(save, gen, p, false, out int crates, out int guards, out string wrong), b = Stamped(save, gen, p, true, out _, out _, out _);
                    Check(a == b, p.Kind + " at " + p.At(p.V.Entrance) + ": the same whatever loads first");
                    Check(wrong == null, p.Kind + ": every block is in the world as planned" + (wrong == null ? "" : ", " + wrong));
                    int want = p.V.Markers.Count(m => m.Kind == MarkerKind.LootCrate), men = p.V.Markers.Count(m => m.Kind == MarkerKind.GoblinSpawn);
                    Check(crates == want && guards >= men * 0.9f, p.Kind + ": " + crates + " of " + want + " crates, " + guards + " of " + men + " goblins");
                }
            }
            // Coins: in the crates of the other dungeons.
            int with = 0, n = 0, total = 0, none = 0;
            var rng = new System.Random(4);
            for (int i = 0; i < 4000; i++)
            {
                var at = new Vector3Int(rng.Next(10000), rng.Next(500), rng.Next(10000));
                var got = DwarfGold.Into(DungeonLoot.Roll(rng, DungeonLoot.FortTreasure, 4), StructureKind.GoblinFortress, false, at);
                int c = got.Where(s => s.id == (ushort)ItemId.GoldCoin).Sum(s => s.count); n++; if (c > 0) with++; total += c;
                if (DwarfGold.Into(DungeonLoot.Roll(rng, DungeonLoot.Dwarven, 4), StructureKind.DwarfKingdom, false, at).Any(s => s.id == (ushort)ItemId.GoldCoin)) none++;
            }
            Check(with > n * 0.35f && with < n * 0.75f && none == 0, "coins in " + with * 100 / n + "% of dungeon crates, " + (total / (float)n).ToString("0.0") + " a crate; never in the kingdom");
        });

        static long Stamped(SaveData save, WorldGenerator gen, BigSites.Plan p, bool backwards, out int crates, out int guards, out string wrong)
        {
            crates = guards = 0; wrong = null;
            var fresh = BigSites.Apart(save, gen);
            var list = new List<(int x, int z)>();
            for (int x = p.Box.xMin / S; x <= (p.Box.xMax - 1) / S; x++) for (int z = p.Box.zMin / S; z <= (p.Box.zMax - 1) / S; z++) list.Add((x, z));
            if (backwards) list.Reverse();
            var sums = new SortedDictionary<int, long>();
            foreach (var (cx, cz) in list)
            {
                var c = new Chunk(cx, cz); gen.Fill(c);
                var site = fresh.Stamp(c, p.Kind, out _);
                if (site != null) { crates += site.Crates.Count; guards += site.Guards.Count; }
                long h = 1469598103934665603L;
                for (int i = 0; i < c.Blocks.Length; i++) h = (h ^ c.Blocks[i]) * 1099511628211L;
                foreach (short g in c.Ground) h = (h ^ (ushort)g) * 1099511628211L;
                sums[cx * 1000 + cz] = h;
                if (wrong != null) continue;
                for (int z = 0; z < S && wrong == null; z++) for (int x = 0; x < S && wrong == null; x++)
                {
                    p.Local(cx * S + x, cz * S + z, out int lx, out int lz);
                    for (int y = 0; y < p.V.H; y++)
                    {
                        byte b = p.V.Raw(lx, y, lz);
                        if (b != SiteVolume.Keep && p.Origin.y + y < Chunk.H && c.Blocks[Chunk.Index(x, p.Origin.y + y, z)] != b) { wrong = (BlockType)b + " missing at " + new Vector3Int(lx, y, lz); break; }
                    }
                }
            }
            long all = 17; foreach (var kv in sums) all = all * 31 + kv.Value;
            return all;
        }

        // ---- runes, trade, totems --------------------------------------------------------------------------------------------------------

        public static void Works() => Do("Works", () =>
        {
            var root = new GameObject("Kingdom test");
            try
            {
                var world = root.AddComponent<VoxelWorld>(); var machines = root.AddComponent<Machines>();
                typeof(Machines).GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(machines, null);
                world.Init(12345, null);
                // Names, stacks, pictures.
                for (int id = (int)ItemId.GoldCoin; id <= (int)ItemId.StorageRune; id++)
                    if (string.IsNullOrEmpty(ItemInfo.Name((ushort)id)) || ItemInfo.Name((ushort)id) == ((ItemId)id).ToString() || !ItemIcons.TryGet((ushort)id, out _) || ItemInfo.ExtraInfo((ushort)id) == null) Check(false, "name, picture and tooltip of " + (ItemId)id);
                for (var b = BlockType.FortStone; b <= BlockType.FortIvory; b++)
                {
                    if (string.IsNullOrEmpty(ItemInfo.Name((ushort)b)) || BlockInfo.IsSolid(b) == BlockInfo.IsFlag(b)) Check(false, "name and body of " + b);
                    bool breaks = Mining.BreakTime(b, (ushort)ItemId.QuantumDrill, out _, out _);
                    if (breaks != (b == BlockType.GoblinTotem)) Check(false, b + (breaks ? " can be dug with the quantum drill" : " cannot be taken"));
                }
                Check(true, "names, pictures, tooltips; nothing digs the fortress or the kingdom, and the totem comes along");
                Check(Recipes.All.Any(r => r.Output == (ushort)BlockType.ChunkTotem && Uses(r, (ushort)BlockType.GoblinTotem)), "a goblin totem crafts into the chunk totem");

                // One furnace, with and without runes: a hundred seconds of iron.
                int site = 0;
                (float made, float wh) Smelt(params ItemId[] runes)
                {
                    int x = 5000 + site++ * 6, z = 5000, y = 600;
                    world.SetBlock(x, y, z, BlockType.TitaniumBatteryBox); world.SetBlock(x + 1, y, z, BlockType.ElectricFurnace);
                    var box = machines.Get(new Vector3Int(x, y, z)); var oven = machines.Get(new Vector3Int(x + 1, y, z));
                    box.Energy = Machines.CapacityWh(box);
                    oven.Slots[0] = ItemStack.Of(ItemId.IronOreChunk, 64);
                    for (int i = 0; i < runes.Length; i++) oven.Runes[i] = ItemStack.Of(runes[i], 1);
                    float start = box.Energy;
                    for (int i = 0; i < 900; i++) machines.Step(0.1f);
                    var r = Recipes.SmeltFor((ushort)ItemId.IronOreChunk);
                    return (oven.Slots[1].count + oven.Progress / Machines.ElectricSmeltTime(ItemStack.Of(ItemId.IronOreChunk, 1)) * r.Count, start - box.Energy);
                }
                var plain = Smelt(); var fast = Smelt(ItemId.SpeedRune1, ItemId.SpeedRune1); var cheap = Smelt(ItemId.ThriftRune3); var least = Smelt(ItemId.ThriftRune3, ItemId.ThriftRune3, ItemId.ThriftRune3); var rich = Smelt(ItemId.BountyRune3, ItemId.BountyRune3, ItemId.BountyRune3);
                bool Near(float a, float b, float off) => Mathf.Abs(a - b) <= off;
                Check(plain.made > 5 && Near(fast.made / plain.made, 1.6f, 0.12f) && Near(fast.wh / plain.wh, 2f, 0.06f), "two speed runes I: " + (fast.made / plain.made).ToString("0.00") + " times as fast for " + (fast.wh / plain.wh).ToString("0.00") + " times the power");
                Check(Near(cheap.made, plain.made, 0.1f) && Near(cheap.wh / plain.wh, 0.5f, 0.03f), "a thrift rune III: " + (cheap.wh / plain.wh).ToString("0.00") + " times the power, as fast as before");
                Check(Near(least.wh / plain.wh, KingdomSettings.LeastPower, 0.03f), "three of them: never under " + KingdomSettings.LeastPower);
                float slow = 1f - 3 * KingdomSettings.BountySlow[2];
                Check(rich.made / plain.made > slow * 1.35f && rich.made / plain.made < slow * 1.7f, "three bounty runes III: " + (rich.made / plain.made).ToString("0.00") + " times as much in the same time (" + slow.ToString("0.00") + " as fast, " + (rich.wh / rich.made / (plain.wh / plain.made)).ToString("0.0") + " times the power for each)");
                Check(!Runes.Bountiful(Recipes.SmeltFor((ushort)ItemId.IronDust)) && Runes.Bountiful(Recipes.SmeltFor((ushort)ItemId.IronOreChunk)), "dust gives no bounty: no metal out of nothing");
                Check(Loops(), "no way round where runes make metal out of nothing");
                Check(!Runes.Fits(BlockType.Grinder) && !Runes.Fits(BlockType.ClayKiln) && Runes.Fits(BlockType.TitaniumMacerator, (ushort)ItemId.SpeedRune1) && !Runes.Fits(BlockType.ElectricFurnace, (ushort)ItemId.StorageRune) && Runes.Fits(BlockType.BatteryBox, (ushort)ItemId.StorageRune), "each rune only where it does something");

                // Storage, saving, breaking.
                var at = new Vector3Int(5000, 604, 5010);
                world.SetBlock(at.x, at.y, at.z, BlockType.BatteryBox);
                var bat = machines.Get(at); float before = Machines.CapacityWh(bat);
                bat.Runes[0] = bat.Runes[2] = ItemStack.Of(ItemId.StorageRune, 1); bat.Energy = Machines.CapacityWh(bat);
                Check(Near(bat.Energy / before, 2f, 0.01f), "two storage runes: a battery box holds twice as much");
                var saved = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(new SaveData { machines = machines.Export() })).machines;
                float held = bat.Energy; machines.Import(saved); bat = machines.Get(at);
                Check(bat.Runes[0].id == (ushort)ItemId.StorageRune && bat.Runes[1].IsEmpty && bat.Runes[2].count == 1 && Near(bat.Energy, held, 0.01f), "runes and the charge they hold are saved");
                var old = machines.ExportOne(bat); old.runes = null; machines.Import(new[] { old });
                Check(machines.Get(at).Runes.Length == KingdomSettings.RuneSlots && machines.Get(at).Runes.All(r => r.IsEmpty), "a machine from an older save has empty rune slots");
                machines.Import(saved);
                Check(machines.TakeContents(at).Count(s => s.id == (ushort)ItemId.StorageRune) == 2 && machines.TakeContents(at).Count == 0, "breaking it gives the runes back, once");

                // By hand.
                var e = machines.Get(new Vector3Int(5001, 600, 5000)); for (int i = 0; i < 3; i++) e.Runes[i] = default;
                var hand = ItemStack.Of(ItemId.SpeedRune2, 5);
                Machines.ClickRune(e, 0, ref hand); Machines.ClickRune(e, 0, ref hand); Machines.PutRune(e, ref hand); Machines.PutRune(e, ref hand);
                bool full = !Machines.PutRune(e, ref hand);
                Check(full && hand.count == 2 && e.Runes.All(r => r.count == 1), "one rune in a slot, three in a machine, none lost");
                var wrongRune = ItemStack.Of(ItemId.StorageRune, 1); e.Runes[1] = default; Machines.ClickRune(e, 1, ref wrongRune);
                Check(wrongRune.count == 1 && e.Runes[1].IsEmpty, "the wrong rune stays in your hand");

                // Trade.
                var bag = new Inventory();
                bag.Add(ItemStack.Of(ItemId.GoldCoin, 30));
                Check(TradePanel.Buy(bag, 2) && bag.CountOf((ushort)ItemId.SpeedRune3) == 1 && bag.CountOf((ushort)ItemId.GoldCoin) == 30 - KingdomSettings.RunePrice[2], "a speed rune III for " + KingdomSettings.RunePrice[2] + " gold coins");
                Check(!TradePanel.Buy(bag, 0) && bag.CountOf((ushort)ItemId.GoldCoin) == 4 && bag.CountOf((ushort)ItemId.SpeedRune1) == 0, "not without enough coins");
                Check(TradePanel.Goods.All(g => Runes.Is((ushort)g)) && TradePanel.Goods.Length == 10, "ten runes on his shelf");
                Check(GoblinBrain.Body(GoblinKind.Brute).Speed < GoblinBrain.Body(GoblinKind.Warrior).Speed * 0.75f && CombatSettings.BruteHealth > 2 * CombatSettings.EliteHealth && CombatSettings.BruteHealth <= 255, "the brute: " + CombatSettings.BruteHealth + " health, " + GoblinBrain.Body(GoblinKind.Brute).Speed + " blocks a second");
                Check(Mathf.Abs(CombatSettings.DireWolf.Damage / (float)CombatSettings.Wolf.Damage - 1.5f) < 0.08f && CombatSettings.DireWolfHealth * 2 == CombatSettings.WolfHealth, "the dire wolf: " + CombatSettings.DireWolf.Damage + " damage to a wolf's " + CombatSettings.Wolf.Damage + ", " + CombatSettings.DireWolfHealth + " health to its " + CombatSettings.WolfHealth);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        });

        static bool Uses(Recipe r, ushort id) => r.Key != null && r.Key.ContainsValue(id) || r.Ingredients != null && r.Ingredients.Contains(id);

        // Every item whose metal could go round: an ingot made with bounty that can become dust or ore again and come back with more.
        static bool Loops()
        {
            foreach (ItemId id in Enum.GetValues(typeof(ItemId)))
            {
                var r = Recipes.SmeltFor((ushort)id);
                if (!Runes.Bountiful(r)) continue;
                // From what comes out, follow every machine and the anvil back: never to what went in.
                var seen = new HashSet<ushort>(); var todo = new Stack<ushort>(); todo.Push(r.Output);
                while (todo.Count > 0)
                {
                    ushort a = todo.Pop(); if (!seen.Add(a) || seen.Count > 60) continue;
                    if (a == (ushort)id) { Note("loop at " + id); return false; }
                    foreach (var m in new[] { BlockType.Grinder, BlockType.Macerator, BlockType.IngotSmasher }) if (Machines.ProcessResult(m, a, out ushort o, out _)) todo.Push(o);
                    var again = Recipes.SmeltFor(a); if (again != null) todo.Push(again.Output);
                }
            }
            return true;
        }
    }
}
