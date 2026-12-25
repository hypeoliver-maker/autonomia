using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Autonomia.EditorTools
{
    /// <summary>
    /// Headless check of the structure blueprints.
    /// Unity.exe -batchmode -nographics -projectPath ... -executeMethod Autonomia.EditorTools.StructureTests.Run [-dumpTo file.txt]
    /// </summary>
    public static class StructureTests
    {
        public static void Run()
        {
            bool ok = true;
            void Check(bool cond, string msg)
            {
                Debug.Log((cond ? "[PASS] " : "[FAIL] ") + msg);
                if (!cond) ok = false;
            }

            string dumpTo = null;
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-dumpTo") dumpTo = args[i + 1];
            var dump = new StringBuilder();

            foreach (var kind in StructureCatalog.All)
            {
                for (int seed = 1; seed <= 25; seed++)
                {
                    var bp = StructureCatalog.Generate(kind, seed);
                    string tag = kind + " seed " + seed;
                    bool inside = true;
                    foreach (var blk in bp.Blocks)
                        if (blk.Pos.x < 0 || blk.Pos.y < 0 || blk.Pos.z < 0) inside = false;
                    foreach (var m in bp.Markers)
                        if (m.Pos.x < 0 || m.Pos.y < 0 || m.Pos.z < 0 || m.Pos.x >= bp.Size.x || m.Pos.y >= bp.Size.y || m.Pos.z >= bp.Size.z) inside = false;
                    if (!inside) Check(false, tag + ": everything is inside the structure's box");

                    // Goblins: standing on a solid block, in open air.
                    int goblins = 0;
                    foreach (var m in bp.Markers)
                    {
                        if (m.Kind != MarkerKind.GoblinSpawn) continue;
                        goblins++;
                        BlockType here, below;
                        bool airHere = !bp.TryGet(m.Pos, out here) || here == BlockType.Air;
                        bool solidBelow = bp.TryGet(m.Pos + Vector3Int.down, out below) && BlockInfo.IsSolid(below);
                        if (!airHere || !solidBelow) Check(false, tag + ": goblin '" + m.Tag + "' stands in open air on solid ground");
                    }
                    if (kind == StructureKind.GoblinHut && goblins != 2) Check(false, tag + ": the hut has exactly 2 goblins (has " + goblins + ")");
                    if (kind == StructureKind.GoblinHouse && goblins < 3) Check(false, tag + ": the house has at least 3 goblins");
                    if (kind == StructureKind.GoblinBunker && goblins != 2) Check(false, tag + ": the bunker has exactly 2 goblins");
                    if (kind == StructureKind.GoblinPrison && goblins != 0) Check(false, tag + ": the prison has no goblins (none were asked for there)");
                    if (kind == StructureKind.GoblinFort && goblins < 7) Check(false, tag + ": the fort is heavily guarded (7+ goblins, has " + goblins + ")");
                    if (kind == StructureKind.ShipCrash && goblins != 0) Check(false, tag + ": the ship crash has no goblins");
                    if (kind == StructureKind.AbandonedMineshaft && goblins != 0) Check(false, tag + ": the abandoned mineshaft has no goblin crew");
                    if (kind == StructureKind.GoblinHideout && goblins < 2) Check(false, tag + ": the hideout has goblins");
                    if (kind == StructureKind.GoblinMineshaft)
                    {
                        int bombers = 0;
                        foreach (var m in bp.Markers) if (m.Kind == MarkerKind.GoblinSpawn && m.Guard == GoblinKind.Bomber && m.Leash >= 8f) bombers++;
                        if (bombers < 2) Check(false, tag + ": the goblin mineshaft has roaming bombers (has " + bombers + ")");
                    }
                    if (kind == StructureKind.GoblinFort)
                    {
                        int chickens = 0; foreach (var m in bp.Markers) if (m.Kind == MarkerKind.Chicken) chickens++;
                        if (chickens < 2) Check(false, tag + ": the fort has caged chickens");
                    }

                    // Crates: a Crate block sits under every loot marker, max 9 stacks, and each stack is a real item.
                    int crates = 0, circuits = 0, quantum = 0, relics = 0;
                    foreach (var m in bp.Markers)
                    {
                        if (m.Kind != MarkerKind.LootCrate) continue;
                        crates++;
                        BlockType b;
                        if (!bp.TryGet(m.Pos, out b) || b != BlockType.Crate) Check(false, tag + ": loot marker sits on a Crate block");
                        if (m.Loot == null || m.Loot.Length == 0 || m.Loot.Length > 9) Check(false, tag + ": crate holds 1 to 9 stacks");
                        foreach (var s in m.Loot)
                        {
                            if (s.IsEmpty) Check(false, tag + ": no empty stacks");
                            if (s.id == (ushort)ItemId.ElectronicCircuit) circuits++;
                            if (s.id == (ushort)ItemId.QuantumCircuit) quantum++;
                            if (s.id == (ushort)ItemId.GoblinRelic) relics++;
                        }
                    }
                    if (bp.CountOf(BlockType.Crate) != crates) Check(false, tag + ": every Crate block has a loot marker");
                    if (kind != StructureKind.GoblinHut && circuits == 0) Check(false, tag + ": has a circuit board to loot");
                    if (kind == StructureKind.GoblinPrison && crates < 4) Check(false, tag + ": prison has at least 4 crates (has " + crates + ")");
                    if (kind == StructureKind.ShipCrash && quantum != 1) Check(false, tag + ": the ship's cargo holds exactly one quantum circuit");
                    if (kind == StructureKind.GoblinFort && relics != 1) Check(false, tag + ": the fort's treasure holds the special item");

                    // Reaching everything.
                    bool buried = bp.Layer != StructureLayer.Surface;
                    Vector3Int start;
                    if (buried)
                    {
                        start = Vector3Int.zero;
                        foreach (var m in bp.Markers) if (m.Kind == MarkerKind.Entrance) start = m.Pos;
                    }
                    else start = new Vector3Int(-1, 0, -1);
                    var reach = Flood(bp, start, buried);
                    foreach (var m in bp.Markers)
                    {
                        // Caged chickens are behind glass on purpose.
                        if (m.Kind == MarkerKind.Entrance || m.Kind == MarkerKind.LootCrate || m.Kind == MarkerKind.Chicken || m.Kind == MarkerKind.StairLane) continue;
                        // A maze door lies in the wall: the world cuts it open when there is a maze behind it (MazeTests walks through them).
                        if (m.Kind == MarkerKind.MazeDoor || m.Kind == MarkerKind.MazeDoorFrom) continue;
                        if (!reach.Contains(m.Pos)) Check(false, tag + ": marker '" + m.Tag + "' can be reached from " + (buried ? "the entrance" : "outside"));
                    }
                    // Every crate must have a reachable block next to it, so it can be opened.
                    foreach (var m in bp.Markers)
                        if (m.Kind == MarkerKind.LootCrate)
                        {
                            bool next = false;
                            foreach (var d in Dirs) if (reach.Contains(m.Pos + d)) next = true;
                            if (!next) Check(false, tag + ": crate '" + m.Tag + "' has a reachable block next to it");
                        }

                    // Same seed, same structure.
                    var again = StructureCatalog.Generate(kind, seed);
                    bool same = again.Blocks.Count == bp.Blocks.Count && again.Markers.Count == bp.Markers.Count;
                    if (same) for (int i = 0; i < bp.Blocks.Count; i++)
                            if (bp.Blocks[i].Pos != again.Blocks[i].Pos || bp.Blocks[i].Block != again.Blocks[i].Block) { same = false; break; }
                    if (!same) Check(false, tag + ": same seed gives the same structure");

                    // Rotation keeps the block and marker counts and the sizes swap on odd turns.
                    for (int t = 1; t < 4; t++)
                    {
                        var r = bp.Rotated(t);
                        bool swap = t % 2 == 1;
                        bool sizeOk = swap ? (r.Size.x == bp.Size.z && r.Size.z == bp.Size.x) : (r.Size.x == bp.Size.x && r.Size.z == bp.Size.z);
                        if (r.Blocks.Count != bp.Blocks.Count || r.Markers.Count != bp.Markers.Count || !sizeOk)
                            Check(false, tag + ": rotation by " + t + " keeps counts and swaps size correctly");
                    }
                    var full = bp.Rotated(4);
                    for (int i = 0; i < bp.Blocks.Count; i++)
                        if (full.Blocks[i].Pos != bp.Blocks[i].Pos || full.Blocks[i].Block != bp.Blocks[i].Block) { Check(false, tag + ": four quarter turns give the original"); break; }

                    if (seed == 1) dump.Append(Describe(bp));
                }
                Check(true, kind + ": 25 seeds checked (goblins, crates, loot, reachability, determinism, rotation)");
            }

            // The rarity numbers are set and rare (not everywhere, but not extremely rare).
            foreach (var kind in StructureCatalog.All)
            {
                int n = StructureCatalog.Generate(kind, 1).ChunksPerStructure;
                int most = kind == StructureKind.ShipCrash ? 5000 : 500;   // the ship crash is meant to be rare
                Check(n >= 50 && n <= most, kind + " rarity: one per " + n + " chunks");
            }

            // Loot over many crates: circuit boards come up, nothing outside the table does.
            int withCircuit = 0, total = 0;
            for (int seed = 1; seed <= 25; seed++)
                foreach (var m in GoblinPrison.Generate(seed).Markers)
                    if (m.Kind == MarkerKind.LootCrate)
                    {
                        total++;
                        foreach (var s in m.Loot) if (s.id == (ushort)ItemId.ElectronicCircuit) { withCircuit++; break; }
                    }
            Check(withCircuit >= 25 && withCircuit < total, "prison loot: circuit boards in " + withCircuit + " of " + total + " crates");

            CheckGuardSaves(Check);
            CheckDungeonGuards(Check);
            if (dumpTo != null) File.WriteAllText(dumpTo, dump.ToString());
            Debug.Log(ok ? "[Autonomia] STRUCTURE TESTS PASSED" : "[Autonomia] STRUCTURE TESTS FAILED");
            EditorApplication.Exit(ok ? 0 : 1);
        }

        static void CheckDungeonGuards(System.Action<bool, string> check)
        {
            const int seed = 4242;
            var generator = new WorldGenerator(seed);
            for (int x = 200; x < 300; x++)
            for (int z = 200; z < 300; z++)
            {
                if (!DungeonPlacer.Pick(seed, x, z, out var pick) || pick.Kind != StructureKind.GoblinFort) continue;
                int key = x * WorldSettings.ChunksPerSide + z;
                var c = new Chunk(x, z);
                generator.Fill(c);
                var data = new SaveData { seed = seed, dungeonLayout = "4|||?" };   // a world somebody has seen all of: the small forts stay there
                var sites = new WorldSites(data);
                if (!sites.Dungeons.Stamp(c, key, false)) continue;
                foreach (var fort in sites.Dungeons.Loaded)
                {
                    int count = Mathf.Min(fort.Guards.Count, DungeonSettings.FortGuards);
                    check(data.guardRosters[0].living == (1 << count) - 1, $"fort {x},{z} gets its full crew at generation");
                    var pos = fort.Guards[0].Pos;
                    var players = new List<WorldPlayer> { new WorldPlayer { Feet = pos } };
                    check(sites.Guards.BlocksAmbient(pos, players), "ambient spawns blocked inside an uncleared fort");
                    sites.Guards.Receive(key, 0);
                    check(sites.Guards.Cleared(key) && sites.Guards.BlocksAmbient(pos, players),
                          "a cleared fort remains protected from ambient spawns");
                    check(!sites.Guards.BlocksAmbient(pos + Vector3.right * 30f, players), "open land remains available");
                    return;
                }
            }
            check(false, "generated a test fort");
        }

        static void CheckGuardSaves(System.Action<bool, string> check)
        {
            // Use an actual generated hut without a loot crate (no machine manager in editor tests).
            const int seed = 4242;
            var generator = new WorldGenerator(seed);
            for (int x = 200; x < 300; x++)
            for (int z = 200; z < 300; z++)
            {
                uint h = WorldSites.SiteSeed(seed, x, z, out bool buried);
                if (h == 0 || buried || (h & 0x20000) != 0 || DungeonPlacer.Pick(seed, x, z, out _)) continue;
                int key = x * WorldSettings.ChunksPerSide + z;
                WorldSites Generate(SaveData save)
                {
                    var c = new Chunk(x, z);
                    generator.Fill(c);
                    var sites = new WorldSites(save);
                    sites.Stamp(c, key, false);
                    return sites;
                }
                var data = new SaveData { seed = seed };
                Generate(data);
                if (!data.sites.Contains(key)) continue;
                check(data.guardRosters.Count == 1 && data.guardRosters[0].living == 3,
                    $"hut {x},{z} gets both guards at generation");
                var legacy = new SaveData { seed = seed, sites = data.sites, defeatedGuards = new List<int> { key * 4 } };
                Generate(legacy);
                check(legacy.guardRosters[0].living == 2, "legacy partial clear keeps exactly the surviving guard");
                legacy.guardRosters.Clear();
                legacy.defeatedGuards.Add(key * 4 + 1);
                check(Generate(legacy).Guards.Cleared(key), "legacy full clear stays clear");
                var saved = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(legacy));
                saved.defeatedGuards.Clear();
                check(Generate(saved).Guards.Cleared(key), "saved empty roster survives independently of legacy ids");
                return;
            }
            check(false, "generated a test hut");
        }

        static readonly Vector3Int[] Dirs =
        {
            Vector3Int.up, Vector3Int.down, Vector3Int.left, Vector3Int.right, new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1),
        };

        /// <summary>
        /// All cells a walker can reach from start. Open air, torches and (breakable) plank doors let you
        /// through. Blocks that are not listed count as open for surface structures (the sky and ground
        /// around them) and as solid rock for buried ones.
        /// </summary>
        static HashSet<Vector3Int> Flood(StructureBlueprint bp, Vector3Int start, bool unlistedIsRock)
        {
            var seen = new HashSet<Vector3Int>();
            var queue = new Queue<Vector3Int>();
            var lo = new Vector3Int(-1, -1, -1);
            var hi = bp.Size + Vector3Int.one;
            seen.Add(start); queue.Enqueue(start);
            while (queue.Count > 0)
            {
                var p = queue.Dequeue();
                foreach (var d in Dirs)
                {
                    var q = p + d;
                    if (q.x < lo.x || q.y < lo.y || q.z < lo.z || q.x > hi.x || q.y > hi.y || q.z > hi.z) continue;
                    if (seen.Contains(q)) continue;
                    BlockType b;
                    bool listed = bp.TryGet(q, out b);
                    bool pass;
                    if (!listed) pass = !unlistedIsRock;
                    else pass = b == BlockType.Air || b == BlockType.Torch || b == BlockType.Planks && !IsFloorOrRoof(bp, q);
                    if (!pass) continue;
                    seen.Add(q); queue.Enqueue(q);
                }
            }
            return seen;
        }

        // Planks only count as a door when they are not part of a floor or roof layer.
        static bool IsFloorOrRoof(StructureBlueprint bp, Vector3Int q)
        {
            if (bp.Kind == StructureKind.GoblinHut || bp.Kind == StructureKind.GoblinHouse) return q.y == 0 || q.y >= (bp.Kind == StructureKind.GoblinHut ? 4 : 5);
            return false;
        }

        static string Describe(StructureBlueprint bp)
        {
            var sb = new StringBuilder();
            sb.AppendLine("== " + bp.Name + " (seed " + bp.Seed + ")  size " + bp.Size.x + " x " + bp.Size.y + " x " + bp.Size.z +
                          "  layer " + bp.Layer + "  one per " + bp.ChunksPerStructure + " chunks");
            sb.AppendLine("legend: . not listed (world), _ cleared air, P planks, L log, G glass, S soft stone, R stone, C crate, T torch, W crafting table, 1 goblin, E entrance");
            for (int y = 0; y < bp.Size.y; y++)
            {
                sb.AppendLine("-- layer y=" + y);
                for (int z = bp.Size.z - 1; z >= 0; z--)
                {
                    for (int x = 0; x < bp.Size.x; x++)
                    {
                        var p = new Vector3Int(x, y, z);
                        char c = '.';
                        BlockType b;
                        if (bp.TryGet(p, out b)) c = Ch(b);
                        foreach (var m in bp.Markers)
                            if (m.Pos == p) c = m.Kind == MarkerKind.GoblinSpawn ? '1' : m.Kind == MarkerKind.Entrance ? 'E' : c;
                        sb.Append(c);
                    }
                    sb.AppendLine();
                }
            }
            foreach (var m in bp.Markers)
                if (m.Kind == MarkerKind.LootCrate)
                {
                    sb.Append("crate '" + m.Tag + "' at " + m.Pos + ":");
                    foreach (var s in m.Loot) sb.Append(" " + ItemInfo.Name(s.id) + " x" + s.count + ",");
                    sb.AppendLine();
                }
            sb.AppendLine();
            return sb.ToString();
        }

        static char Ch(BlockType b)
        {
            switch (b)
            {
                case BlockType.Air: return '_';
                case BlockType.Planks: return 'P';
                case BlockType.Log: return 'L';
                case BlockType.Glass: return 'G';
                case BlockType.SoftStone: return 'S';
                case BlockType.Stone: return 'R';
                case BlockType.Crate: return 'C';
                case BlockType.Torch: return 'T';
                case BlockType.CraftingTable: return 'W';
                default: return '?';
            }
        }
    }
}
