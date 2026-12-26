using System.Collections;
using UnityEngine;

namespace Autonomia
{
    public sealed partial class AliveShot
    {
        /// <summary>Pictures of every kind of tree side by side, then of a real grove of rubber trees and a real oak wood (-alivepart trees).</summary>
        IEnumerator Trees()
        {
            if (!Meadow(26, out var m)) { Check(false, "a meadow for the trees"); yield break; }
            var w = gm.World;
            gm.Player.Teleport(new Vector3(m.x + .5f, m.y + 3f, m.z + .5f)); at = new Vector3(m.x, m.y + 8, m.z - 24);
            yield return new WaitForSeconds(5f);
            void Clear() { w.BeginBatch(); for (int x = -36; x <= 36; x++) for (int z = -30; z <= 16; z++) for (int y = 0; y < 22; y++) w.SetBlock(m.x + x, m.y + y, m.z + z, y == 0 ? BlockType.Grass : BlockType.Air); w.EndBatch(); }
            void Grow(TreeKind kind, int seed, int x, int z)
            {
                var t = TreeBlueprint.Make(kind, seed); var log = t.Species == TreeSpecies.Rubber ? BlockType.RubberLog : t.Species == TreeSpecies.Pine ? BlockType.PineLog : BlockType.Log;
                w.BeginBatch(); foreach (var v in t.Voxels) { var b = TreePlacer.BlockFor(v.Part, t.Species); w.SetBlock(m.x + x + v.Pos.x, m.y + 1 + v.Pos.y, m.z + z + v.Pos.z, b == BlockType.Log ? log : b); } w.EndBatch();
            }
            var oaks = new[] { TreeKind.YoungOak, TreeKind.RoundOak, TreeKind.TallOak, TreeKind.WideOak, TreeKind.ForkedOak, TreeKind.PaleOak, TreeKind.BigOak };
            for (int set = 1; set <= 2; set++)
            {
                Clear(); for (int i = 0; i < oaks.Length; i++) Grow(oaks[i], set * 10 + i, -33 + i * 11, 3);
                Lens = 40f;
                yield return Shot("trees-1-oaks-" + set + "a", new Vector3(m.x - 17f, m.y + 8f, m.z - 28f), 0, 1, 0.42f, 3f);
                yield return Shot("trees-1-oaks-" + set + "b", new Vector3(m.x + 17f, m.y + 8f, m.z - 28f), 0, 1, 0.42f, 1f);
            }
            Clear(); Grow(TreeKind.BigOak, 3, -18, 4); for (int i = 0; i < 4; i++) Grow(i == 1 ? TreeKind.YoungRubber : TreeKind.Rubber, 20 + i, -6 + i * 8, 3);
            yield return Shot("trees-2-rubber", new Vector3(m.x + 1, m.y + 6f, m.z - 36f), 0, 0, 0.42f, 3f);
            Lens = 0f;
            yield return Shot("trees-3-rubber-near", new Vector3(m.x + 6.5f, m.y + 2.7f, m.z - 4f), 0, -14, 0.42f, 1.5f);
            // As they grow in the world.
            var g = w.Generator; int found = 0;
            for (int r = 40; r < 4000 && found < 3; r += 24) for (int a = 0; a < 360 && found < 3; a += 10)
            {
                int x = Mathf.FloorToInt(m.x + Mathf.Cos(a * Mathf.Deg2Rad) * r), z = Mathf.FloorToInt(m.z + Mathf.Sin(a * Mathf.Deg2Rad) * r);
                if (x < 200 || z < 200 || x > WorldSettings.SizeBlocks - 200 || z > WorldSettings.SizeBlocks - 200) continue;
                bool wood = found == 1; var c = g.Sample(x, z);
                if (c.Water >= 0 || wood && c.Biome != Biome.OakForest || !wood && c.Biome != Biome.Plains && c.Biome != Biome.Hills) continue;
                if (!wood) { var ch = w.GetChunk(x / Chunk.S, z / Chunk.S); int logs = 0; foreach (byte b in ch.Blocks) if (b == (byte)BlockType.RubberLeaves) logs++; if (logs < 60) continue; }
                found++;
                int top = c.Ground;
                yield return Shot("trees-4-" + (wood ? "oakwood" : "grove") + found, new Vector3(x - 18f, top + 9f, z - 18f), 45, 12, 0.42f, 6f);
                r += 200; break;
            }
            Check(found == 3, "a grove, a wood and another grove");
        }

        /// <summary>The hunting spider's crouch and leap and the brute's two swings, step by step (-alivepart moves).</summary>
        IEnumerator Moves()
        {
            if (!Meadow(18, out var m)) { Check(false, "a meadow for the moves"); yield break; }
            var w = gm.World;
            gm.Player.Teleport(new Vector3(m.x + .5f, m.y + 3f, m.z + .5f)); at = new Vector3(m.x, m.y + 3, m.z - 8);
            yield return new WaitForSeconds(4f);
            w.BeginBatch(); for (int x = -10; x <= 10; x++) for (int z = -8; z <= 14; z++) for (int y = 0; y < 20; y++) w.SetBlock(m.x + x, m.y + y, m.z + z, y == 0 ? BlockType.Stone : BlockType.Air); w.EndBatch();
            foreach (var a in WildAnimal.All.ToArray()) Destroy(a.gameObject);
            var nest = new SpiderNest(w, new SurfaceNode(new Vector3Int(m.x, m.y + 1, m.z + 2), SpiderGrid.Floor));
            for (int i = 0; i < 3; i++)
            {
                var spot = new SurfaceNode(new Vector3Int(m.x - 3 + i * 2, m.y + 1, m.z + 2), SpiderGrid.Floor);
                var s = WildAnimal.SpawnSpider(nest, spot, SpiderKind.Scout);
                s.Brain.Body.Place(spot, new Vector3(-1f, 0, -.35f));
                for (int k = 0; k < 40; k++)
                {
                    if (i == 2 && k == 20) s.Brain.Body.Launch(new Vector3(-1f, 4f, -.35f));
                    s.Brain.Body.Tick(w, Vector3.zero, Vector3.zero, 1f / 60);
                    s.transform.SetPositionAndRotation(s.Brain.Body.DrawnPoint, s.Brain.Body.DrawnTurn);
                    s.PoseForTest(w, i == 2 && k > 20, 0f, 1f / 60, i == 1);
                    yield return null;
                }
            }
            Lens = 40f;
            yield return Shot("moves-1-spider", new Vector3(m.x - .5f, m.y + 2.2f, m.z - 3f), 0, 8, 0.42f, .1f);
            Lens = 30f;
            var from = new Vector3(m.x - 7.5f, m.y + 1.01f, m.z + 9);
            foreach (var g in FindObjectsByType<WildAnimal>(FindObjectsSortMode.None)) Destroy(g.gameObject);
            var stages = new[] { (.6f, false), (1f, false), (.45f, true), (.8f, true), (.95f, true), (1.1f, true) };
            for (int i = 0; i < stages.Length; i++)
            {
                var b = Goblin.Spawn(GoblinKind.Brute, from + Vector3.right * i * 3f); b.transform.rotation = Quaternion.Euler(0, 180, 0);
                b.HoldPose(false, true, true, -1f, stages[i].Item1, stages[i].Item2);
            }
            yield return Shot("moves-2-brute", new Vector3(m.x + .5f, m.y + 3f, m.z - 10f), 0, 3, 0.42f, .2f);
            yield return Shot("moves-3-brute-above", new Vector3(m.x + .5f, m.y + 12f, m.z + 2f), 0, 58, 0.42f, .2f);
            Lens = 0f;
        }
    }
}
