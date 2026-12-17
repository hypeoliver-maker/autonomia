using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Autonomia.EditorTools
{
    public static class AutonomiaEditorTools
    {
        const string ScenePath = "Assets/Scenes/Main.unity";

        [MenuItem("Autonomia/Create Main Scene")]
        public static void CreateMainScene()
        {
            Directory.CreateDirectory("Assets/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("[Autonomia] Created " + ScenePath);
        }

        /// <summary>Headless check: generation is deterministic, meshes are built, collision queries work.</summary>
        static bool HasSurfaceWater(VoxelWorld world, int cx, int cz)
        {
            for (int z = 0; z < WorldSettings.ChunkSize; z++)
                for (int x = 0; x < WorldSettings.ChunkSize; x++)
                    if (world.Generator.Sample(cx * WorldSettings.ChunkSize + x, cz * WorldSettings.ChunkSize + z).Water >= 0) return true;
            return false;
        }

        public static void SelfTest()
        {
            bool ok = true;
            void Check(bool cond, string msg)
            {
                Debug.Log((cond ? "[PASS] " : "[FAIL] ") + msg);
                if (!cond) ok = false;
            }

            var go = new GameObject("SelfTestWorld");
            var world = go.AddComponent<VoxelWorld>();
            var shader = Resources.Load<Shader>("VoxelUnlit");
            Check(shader != null && shader.isSupported, "VoxelUnlit shader loads and is supported");

            world.Init(12345, new Material(shader));
            int mid = WorldSettings.SizeBlocks / 2;
            var spawn = world.SpawnPoint();
            int sx = Mathf.FloorToInt(spawn.x), sy = Mathf.FloorToInt(spawn.y), sz = Mathf.FloorToInt(spawn.z);
            Check(world.GetBlock(sx, sy - 1, sz) == BlockType.Grass, "spawn stands on grass");
            Check(world.GetBlock(sx, sy, sz) == BlockType.Air && world.GetBlock(sx, sy + 1, sz) == BlockType.Air, "air above spawn (not under water)");
            Check(world.GetBlock(sx, sy - 3, sz) == BlockType.Dirt, "dirt under grass");
            Check(Mathf.Abs(sx - mid) < 100 && Mathf.Abs(sz - mid) < 100, "spawn is near the middle of the world (" + sx + ", " + sz + ")");
            Check(world.GetBlock(mid, 2, mid) == BlockType.HardStone, "hard stone at the bottom of the world");

            // Stone layers under spawn (asked from the generator, so caves don't get in the way):
            // each layer thinner than the one above it.
            var gen = world.Generator;
            Check(gen.StoneAt(sx, sy - 20, sz) == BlockType.SoftStone, "soft stone 20 blocks under spawn");
            Check(gen.StoneAt(sx, 240, sz) == BlockType.Stone, "regular stone at y 240");
            Check(gen.StoneAt(sx, 100, sz) == BlockType.HardStone, "hard stone at y 100");
            int softCount = 0, regularCount = 0, hardCount = 0;
            for (int y = 0; y < sy - 4; y++)
            {
                var layerBlock = gen.StoneAt(sx, y, sz);
                if (layerBlock == BlockType.SoftStone) softCount++;
                else if (layerBlock == BlockType.Stone) regularCount++;
                else if (layerBlock == BlockType.HardStone) hardCount++;
            }
            Check(softCount > regularCount && regularCount > hardCount && hardCount >= 130,
                  "each stone layer is thinner than the one above (soft " + softCount + ", regular " + regularCount + ", hard " + hardCount + ")");

            // Caves, in a 220 x 220 block area around the middle of the world.
            {
                int cm = WorldSettings.ChunksPerSide / 2;
                long softOpen = 0, regOpen = 0, hardOpen = 0, nearBorder = 0, lavaBlocks = 0, caveWater = 0, caveLeaks = 0;
                for (int ccz = cm - 5; ccz <= cm + 5; ccz++)
                {
                    for (int ccx = cm - 5; ccx <= cm + 5; ccx++)
                    {
                        var ch = world.GetChunk(ccx, ccz);
                        for (int z = 0; z < WorldSettings.ChunkSize; z++)
                        {
                            for (int x = 0; x < WorldSettings.ChunkSize; x++)
                            {
                                int ci = x + z * WorldSettings.ChunkSize, gr = ch.GroundAt(x, z);
                                int ht = ch.HardTop[ci], sb = ch.SoftBottom[ci];
                                int wx = ccx * WorldSettings.ChunkSize + x, wz = ccz * WorldSettings.ChunkSize + z;
                                for (int y = 1; y < gr - 2; y++)
                                {
                                    var bt = (BlockType)ch.Blocks[Chunk.Index(x, y, z)];
                                    bool open = bt == BlockType.Air || bt == BlockType.Water || bt == BlockType.Lava;
                                    if (!open) continue;
                                    if (y >= sb) softOpen++; else if (y >= ht) regOpen++; else hardOpen++;
                                    if (Mathf.Abs(y - sb) < 3 || Mathf.Abs(y - ht) < 3) nearBorder++;
                                    if (bt == BlockType.Lava) lavaBlocks++;
                                    if (bt == BlockType.Water) caveWater++;
                                    if (bt == BlockType.Water || bt == BlockType.Lava)
                                    {
                                        // A liquid must never have air beside or under it (it would hang in the air).
                                        if (world.GetBlock(wx + 1, y, wz) == BlockType.Air || world.GetBlock(wx - 1, y, wz) == BlockType.Air ||
                                            world.GetBlock(wx, y, wz + 1) == BlockType.Air || world.GetBlock(wx, y, wz - 1) == BlockType.Air ||
                                            world.GetBlock(wx, y - 1, wz) == BlockType.Air) caveLeaks++;
                                    }
                                }
                            }
                        }
                    }
                }
                Check(softOpen > 10000 && regOpen > 50000 && hardOpen > 500,
                      "caves in every stone layer (open blocks: soft " + softOpen + ", regular " + regOpen + ", hard " + hardOpen + ")");
                Check(nearBorder == 0, "no cave crosses from one stone layer into another (" + nearBorder + " open blocks at a border)");
                Check(lavaBlocks > 0, "lava lakes at the bottom of the regular stone caves (" + lavaBlocks + " lava blocks)");
                Check(caveWater > 0, "big rooms in the soft stone with pools of water (" + caveWater + " water blocks underground)");
                Check(caveLeaks == 0, "no water or lava hangs in the air in caves (" + caveLeaks + " leaks)");

                bool entrance = false;
                for (int z = mid - 300; z <= mid + 300 && !entrance; z += 4)
                    for (int x = mid - 300; x <= mid + 300 && !entrance; x += 4)
                        if (gen.Caves.NearEntranceMouth(x, z, 0)) entrance = true;
                Check(entrance, "a cave entrance opens within 300 blocks of the middle of the world");
                Check(!gen.Caves.NearEntranceMouth(sx, sz, 5), "spawn is not on top of a cave entrance");
            }
            Check(sy > 500, "about 500 blocks of stone below the surface (spawn at y " + sy + ")");
            Check(world.GetBlock(-1, 10, 10) == BlockType.Air && world.GetBlock(WorldSettings.SizeBlocks, 10, 10) == BlockType.Air, "outside the fixed world is air");

            // Chunk border: mesh a chunk next to another one and the world edge.
            var c = world.EnsureMesh(WorldSettings.ChunksPerSide / 2, WorldSettings.ChunksPerSide / 2);
            int verts = c.Object.GetComponent<MeshFilter>().sharedMesh.vertexCount;
            Check(verts > 1000 && verts % 4 == 0, "centre chunk mesh built (" + verts + " vertices)");
            // Caves are only meshed near the player's height: the surface-only mesh must stay small.
            {
                var mid2 = world.GetChunk(WorldSettings.ChunksPerSide / 2, WorldSettings.ChunksPerSide / 2);
                var surfaceOnly = ChunkMesher.Build(mid2, world);
                var withCaves = ChunkMesher.Build(mid2, world, sy - 120, sy - 20);
                Check(surfaceOnly.vertexCount < 8000 && withCaves.vertexCount > surfaceOnly.vertexCount,
                      "caves are drawn only near the player (surface " + surfaceOnly.vertexCount + " vertices, with nearby caves " + withCaves.vertexCount + ")");
                Object.DestroyImmediate(surfaceOnly); Object.DestroyImmediate(withCaves);
            }
            var corner = world.EnsureMesh(0, 0);
            Check(corner.HasMesh, "corner chunk meshes without errors");
            var far = world.EnsureMesh(WorldSettings.ChunksPerSide - 1, WorldSettings.ChunksPerSide - 1);
            Check(far.HasMesh, "far corner chunk meshes without errors");

            // Same seed, same world; different seed, different world.
            var a = new WorldGenerator(777);
            var b = new WorldGenerator(777);
            var d = new WorldGenerator(778);
            bool same = true, differs = false;
            int min = int.MaxValue, max = int.MinValue;
            for (int i = 0; i < 400; i++)
            {
                int x = i * 2, z = (i * 7) % WorldSettings.SizeBlocks;
                int ha = a.Height(x, z);
                if (ha != b.Height(x, z)) same = false;
                if (ha != d.Height(x, z)) differs = true;
                min = Mathf.Min(min, ha); max = Mathf.Max(max, ha);
            }
            Check(same, "same seed gives identical terrain");
            Check(differs, "different seed gives different terrain");
            Check(max - min >= 8 && max < WorldSettings.Height - 4, "terrain has hills (height range " + min + ".." + max + ")");

            // Negative seeds are their own worlds, not copies of the positive one.
            var pos = new WorldGenerator(5);
            var neg = new WorldGenerator(-5);
            int negDiffers = 0;
            for (int i = 0; i < 400; i++)
            {
                int x = (i * 37) % WorldSettings.SizeBlocks, z = (i * 91) % WorldSettings.SizeBlocks;
                if (pos.Height(x, z) != neg.Height(x, z)) negDiffers++;
            }
            Check(negDiffers > 200, "seed -5 is a different world from seed 5 (" + negDiffers + "/400 columns differ)");

            // Mountains: the whole map should have some, and they should rise well above the plains.
            var full = new WorldGenerator(12345);
            int top = 0;
            for (int z = mid - 2500; z < mid + 2500; z += 8)
                for (int x = mid - 2500; x < mid + 2500; x += 8)
                    top = Mathf.Max(top, full.Height(x, z));
            Check(top >= WorldGenerator.WaterLevel + 40 && top < WorldSettings.Height - 4, "seed 12345 has mountains (highest point " + top + ")");

            // Reference fingerprint, measured outside Unity. If this fails, worlds are not the same on
            // every machine or runtime (or the generator was changed on purpose: then update the number).
            long fp = 0;
            for (int i = 0; i < 1000; i++) fp = fp * 31 + full.Height(i, (i * 7) % WorldSettings.SizeBlocks);
            Check(fp == -1114151898755167511L, "seed 12345 matches the reference terrain fingerprint (" + fp + ")");

            // Water: rivers and lakes exist, and no water block has air beside it (that would be a
            // floating wall of water). Checked on every column of an 800 x 800 area in the middle.
            int waterCols = 0, leaks = 0, sand = 0, clay = 0;
            for (int z = mid - 400; z < mid + 400; z++)
            {
                for (int x = mid - 400; x < mid + 400; x++)
                {
                    var col = full.Sample(x, z);
                    if (col.Water < 0) continue;
                    waterCols++;
                    for (int y = col.Ground + 1; y <= col.Water; y++)
                    {
                        if (full.Sample(x + 1, z).Ground < y && full.Sample(x + 1, z).Water < y) leaks++;
                        if (full.Sample(x - 1, z).Ground < y && full.Sample(x - 1, z).Water < y) leaks++;
                        if (full.Sample(x, z + 1).Ground < y && full.Sample(x, z + 1).Water < y) leaks++;
                        if (full.Sample(x, z - 1).Ground < y && full.Sample(x, z - 1).Water < y) leaks++;
                    }
                }
            }
            Check(waterCols > 5000, "seed 12345 has rivers and lakes near spawn (" + waterCols + " water columns)");
            Check(leaks == 0, "no water hangs in the air (" + leaks + " leaking faces)");

            int cmid = WorldSettings.ChunksPerSide / 2;
            for (int cz = cmid - 7; cz < cmid + 7; cz++)
            {
                for (int cx = cmid - 7; cx < cmid + 7; cx++)
                {
                    var ch = world.GetChunk(cx, cz);
                    foreach (byte blk in ch.Blocks)
                    {
                        if (blk == (byte)BlockType.Sand) sand++;
                        else if (blk == (byte)BlockType.Clay) clay++;
                    }
                }
            }
            Check(sand > 0 && clay > 0, "beaches and river beds have sand and clay (" + sand + " sand, " + clay + " clay blocks)");

            // A chunk with water gets a see-through water submesh.
            Chunk wet = null;
            for (int cz = cmid - 7; cz < cmid + 7 && wet == null; cz++)
                for (int cx = cmid - 7; cx < cmid + 7 && wet == null; cx++)
                {
                    var ch = world.GetChunk(cx, cz);
                    if (HasSurfaceWater(world, cx, cz)) wet = world.EnsureMesh(cx, cz);
                }
            Check(wet != null && wet.Object.GetComponent<MeshFilter>().sharedMesh.subMeshCount == 2
                  && wet.Object.GetComponent<MeshFilter>().sharedMesh.GetIndexCount(1) > 0
                  && wet.Object.GetComponent<MeshRenderer>().sharedMaterials.Length == 2,
                  "water chunk has a water submesh and two materials");
            var waterShader = Resources.Load<Shader>("VoxelWater");
            Check(waterShader != null && waterShader.isSupported, "VoxelWater shader loads and is supported");

            Object.DestroyImmediate(go);
            Debug.Log(ok ? "[Autonomia] SELFTEST PASSED" : "[Autonomia] SELFTEST FAILED");
            EditorApplication.Exit(ok ? 0 : 1);
        }
    }
}
