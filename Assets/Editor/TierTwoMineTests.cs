using System;
using System.Collections.Generic;
using UnityEngine;

namespace Autonomia.EditorTools
{
    public static class TierTwoMineTests
    {
        static void Check(bool ok, string detail)
        {
            if (!ok) throw new Exception("Tier 2 mine: " + detail);
        }

        public static void Run()
        {
            Debug.Log(GoblinMineDesignTests.Verify());
            const int seed = 12345;
            var save = new SaveData { seed = seed };
            var go = new GameObject("Mine test");
            var world = go.AddComponent<VoxelWorld>();
            world.Init(seed, null, save);
            var mines = new TierTwoMines(save, new HashSet<int>());
            int count = 0, candidates = 0;
            var kitchens = new HashSet<string>();
            Vector2Int sample = default;
            for (int rx = 0; rx < WorldSettings.ChunksPerSide / TierTwoMines.Region; rx++)
            for (int rz = 0; rz < WorldSettings.ChunksPerSide / TierTwoMines.Region; rz++)
            {
                if (!TierTwoMines.Candidate(seed, rx, rz, out var centre, out _)) continue;
                candidates++;
                PlacedDungeon site = null;
                for (int x = -3; x < 3 && site == null; x++)
                for (int z = -3; z < 3 && site == null; z++)
                    site = mines.Stamp(new Chunk(centre.x + x, centre.y + z));
                if (site == null) continue;
                count++;
                kitchens.Add(site.Variant);
                if (count == 1) sample = centre;
                if (count <= 3) Debug.Log($"Mine {count} entrance {site.Entrance}, {site.Variant}");
            }
            Debug.Log($"Mine survey: {count} of {candidates} candidates, {kitchens.Count} kitchens");
            Check(count > 3 && count < 180 && kitchens.Count == 3, "rarity and kitchen distribution");
            BlockType At(Vector3Int p) => world.GetBlock(p.x, p.y, p.z);
            Vector3Int entrance = default;
            for (int pass = 0; pass < 2; pass++)
            {
                if (pass == 1) world.Init(seed, null, save);
                for (int i = 0; i < 36; i++)
                {
                    int n = pass == 0 ? i : 35 - i;
                    world.GetChunk(sample.x - 3 + n / 6, sample.y - 3 + n % 6);
                }
                int guards = 0, crates = 0, parts = 0;
                foreach (var site in world.Sites.Dungeons.Loaded)
                {
                    if (site.Origin.y >= WorldGenerator.SoftStoneBottom || site.Variant == "cave walkways") continue;
                    if (entrance == default) entrance = site.Entrance;
                    Check(site.Entrance == entrance, "load order");
                    parts++;
                    foreach (var guard in site.Guards)
                    {
                        var v = guard.Pos;
                        Check(At(v) == BlockType.Air && At(v + Vector3Int.up) == BlockType.Air &&
                            BlockInfo.IsSolid(At(v + Vector3Int.down)), guard.Tag);
                        Check(world.Generator.StoneAt(v.x, v.y, v.z) == BlockType.Stone, "depth");
                        guards++;
                    }
                    foreach (var crate in site.Crates)
                    {
                        Check(At(crate.pos) == BlockType.Crate, "missing crate");
                        crates++;
                    }
                    var step = (site.Origin + Vector3Int.up - entrance) / 11;
                    for (int j = -1; j <= 11; j++)
                    {
                        var v = entrance + step * j;
                        Check(At(v) == BlockType.Air && At(v + Vector3Int.up) == BlockType.Air &&
                            BlockInfo.IsSolid(At(v + Vector3Int.down)), "deck " + v);
                    }
                }
                Debug.Log($"Mine pass {pass}: {parts} parts, {guards} guards, {crates} crates");
                Check(guards == 24 && crates >= 9 && parts >= 12, "complete mine");
                Check(save.dungeonSites.FindAll(k => k < 0).Count == parts, "one record per chunk");
            }
            world.Sites.Guards.FinishGeneration(world, new List<WorldPlayer>());
            Check(world.Sites.Encounter(entrance), "entrance encounter");
            var spawned = UnityEngine.Object.FindObjectsByType<Goblin>(FindObjectsSortMode.None);
            Debug.Log($"Mine entrance spawned {spawned.Length} guards");
            // A maze behind a walkway near by has guards of its own, with other ids.
            Check(Array.FindAll(spawned, g => g.GuardId >= 0x30000000).Length >= 4, "guarded entrance");
            foreach (var goblin in spawned)
            {
                Check(goblin.SiteGuard && (goblin.GuardId >= 0x30000000 || goblin.GuardId >= 0x10000000 + DungeonSites.MazeKeys * 16), "mine guard ID");
                UnityEngine.Object.DestroyImmediate(goblin.gameObject);
            }
            Debug.Log("TIER TWO MINE PASSED");
            UnityEngine.Object.DestroyImmediate(go);
        }
    }
}
