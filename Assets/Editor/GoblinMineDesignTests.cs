using System;
using System.Collections.Generic;
using UnityEngine;

namespace Autonomia.EditorTools
{
    public static class GoblinMineDesignTests
    {
#if UNITY_EDITOR
        public static void Run()
        {
            try
            {
                Debug.Log(Verify());
                if (Application.isBatchMode) UnityEditor.EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                if (Application.isBatchMode) UnityEditor.EditorApplication.Exit(1);
                else throw;
            }
        }
#endif

        static readonly Vector3Int[] Horizontal = { Vector3Int.left, Vector3Int.right,
            new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1) };

        // Can also run without an editor, since building and checking the blueprints uses no scene state.
        public static string Verify()
        {
            var layouts = new HashSet<int>();
            foreach (int seed in new[] { 0, 1, 2, 3, 17, -1, int.MinValue, int.MaxValue })
            {
                var mine = GoblinMineDesign.Generate(seed);
                layouts.Add(mine.Variant);
                Require(mine.Size.x >= 70 && mine.Size.z >= 70, "mine spans several chunks");
                Require(mine.CountOf(BlockType.Air) > 4000, "extensive tunnel network");
                Require(mine.CountOf(BlockType.Lantern) >= 10, "furnished rooms have lighting");
                Require(mine.CountOf(BlockType.IronOre) + mine.CountOf(BlockType.CoalOre) +
                    mine.CountOf(BlockType.CopperOre) > 0, "exposed ore faces");
                Validate(mine);
                Same(mine, GoblinMineDesign.Generate(seed));
                Validate(mine.Rotated(1));
            }
            Require(layouts.Count == 2, "both room arrangements appear");

            foreach (GoblinMineRoom room in Enum.GetValues(typeof(GoblinMineRoom)))
            {
                var piece = GoblinMineDesign.CreateRoom(room, 30);
                Require(piece.Size.x == GoblinMineDesign.RoomSize && piece.Size.z == GoblinMineDesign.RoomSize,
                    room + " consistent doorway footprint");
                Validate(piece);
                Validate(piece.Rotated(3));
            }
            Validate(GoblinMineDesign.CreateTunnel(30, 25));
            Validate(GoblinMineDesign.CreateCorner(30));
            Validate(GoblinMineDesign.CreateJunction(30, false));
            Validate(GoblinMineDesign.CreateJunction(30, true));
            Validate(GoblinMineDesign.CreateStair(30, 10));
            var bridge = GoblinMineDesign.CreateOverhang(30, 23, true);
            Validate(bridge);
            Validate(bridge.Rotated(2));
            var platform = GoblinMineDesign.CreateOverhang(30, 17, false);
            Validate(platform);
            Require(bridge.Markers.Count == 2 && platform.Markers.Count == 1, "through and blind overhang connections");
            Require(platform.CountOf(BlockType.WoodFence) > 0 && bridge.CountOf(BlockType.Log) > 20,
                "railings and structural trestles");
            return "[Autonomia] GOBLIN MINE DESIGNS PASSED: eight seeds, rotated layouts, five rooms, tunnels, junctions, stairs and both overhangs";
        }

        static void Validate(StructureBlueprint bp)
        {
            StructureMarker start = null;
            foreach (var m in bp.Markers)
                if (m.Kind == MarkerKind.Entrance) { start = m; break; }
            Require(start != null, bp.Name + " has an entrance");
            var reach = Reachable(bp, start.Pos);
            int crates = 0;
            foreach (var m in bp.Markers)
            {
                if (m.Kind == MarkerKind.LootCrate)
                {
                    crates++;
                    Require(bp.TryGet(m.Pos, out var type) && type == BlockType.Crate, "crate marker matches block");
                    Require(m.Loot != null && m.Loot.Length > 0 && m.Loot.Length <= 9, m.Tag + " contains loot");
                    bool adjacent = false;
                    foreach (var d in Horizontal) adjacent |= reach.Contains(m.Pos + d);
                    Require(adjacent, bp.Name + " cannot reach crate: " + m.Tag);
                }
                else if (m.Kind == MarkerKind.GoblinSpawn || m.Kind == MarkerKind.Entrance)
                {
                    Require(reach.Contains(m.Pos), bp.Name + " cannot reach " + m.Tag + " at " + m.Pos);
                    Require(bp.TryGet(m.Pos, out var t) && t == BlockType.Air, m.Tag + " clear standing cell");
                }
            }
            Require(crates == bp.CountOf(BlockType.Crate), bp.Name + " crate markers match");
        }

        static bool Clear(StructureBlueprint bp, Vector3Int p) =>
            bp.TryGet(p, out var type) && !BlockInfo.IsSolid(type);

        static bool Standable(StructureBlueprint bp, Vector3Int p) =>
            Clear(bp, p) && Clear(bp, p + Vector3Int.up) &&
            bp.TryGet(p + Vector3Int.down, out var floor) && BlockInfo.IsSolid(floor);

        // A two-block-tall walker may jump up or descend one block per move, with headroom.
        static HashSet<Vector3Int> Reachable(StructureBlueprint bp, Vector3Int start)
        {
            var seen = new HashSet<Vector3Int>();
            var queue = new Queue<Vector3Int>();
            if (!Standable(bp, start)) return seen;
            seen.Add(start);
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                var p = queue.Dequeue();
                foreach (var d in Horizontal)
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        var q = p + d + Vector3Int.up * dy;
                        if (seen.Contains(q) || !Standable(bp, q)) continue;
                        if (dy == 1 && !Clear(bp, p + Vector3Int.up * 2)) continue;
                        if (dy == -1 && !Clear(bp, q + Vector3Int.up * 2)) continue;
                        seen.Add(q);
                        queue.Enqueue(q);
                    }
            }
            return seen;
        }

        static void Same(StructureBlueprint a, StructureBlueprint b)
        {
            Require(a.Blocks.Count == b.Blocks.Count && a.Markers.Count == b.Markers.Count, "deterministic blueprint counts");
            for (int i = 0; i < a.Blocks.Count; i++)
                Require(a.Blocks[i].Pos == b.Blocks[i].Pos && a.Blocks[i].Block == b.Blocks[i].Block, "deterministic blocks");
            for (int i = 0; i < a.Markers.Count; i++)
            {
                var x = a.Markers[i];
                var y = b.Markers[i];
                Require(x.Pos == y.Pos && x.Kind == y.Kind && x.Tag == y.Tag, "deterministic markers");
                if (x.Loot == null) continue;
                Require(y.Loot != null && x.Loot.Length == y.Loot.Length, "deterministic crate size");
                for (int slot = 0; slot < x.Loot.Length; slot++)
                    Require(x.Loot[slot].id == y.Loot[slot].id && x.Loot[slot].count == y.Loot[slot].count, "deterministic loot");
            }
        }

        static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
