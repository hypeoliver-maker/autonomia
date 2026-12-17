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
            Check(world.GetBlock(mid, Mathf.FloorToInt(spawn.y) - 1, mid) == BlockType.Grass, "spawn stands on grass");
            Check(world.GetBlock(mid, Mathf.FloorToInt(spawn.y), mid) == BlockType.Air, "air above spawn");
            Check(world.GetBlock(mid, Mathf.FloorToInt(spawn.y) - 3, mid) == BlockType.Dirt, "dirt under grass");
            Check(world.GetBlock(mid, 2, mid) == BlockType.Stone, "stone deep down");
            Check(world.GetBlock(-1, 10, 10) == BlockType.Air && world.GetBlock(WorldSettings.SizeBlocks, 10, 10) == BlockType.Air, "outside the fixed world is air");

            // Chunk border: mesh a chunk next to another one and the world edge.
            var c = world.EnsureMesh(WorldSettings.ChunksPerSide / 2, WorldSettings.ChunksPerSide / 2);
            int verts = c.Object.GetComponent<MeshFilter>().sharedMesh.vertexCount;
            Check(verts > 1000 && verts % 4 == 0, "centre chunk mesh built (" + verts + " vertices)");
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
            for (int z = 0; z < WorldSettings.SizeBlocks; z += 4)
                for (int x = 0; x < WorldSettings.SizeBlocks; x += 4)
                    top = Mathf.Max(top, full.Height(x, z));
            Check(top >= 80 && top < WorldSettings.Height - 4, "seed 12345 has mountains (highest point " + top + ")");

            // Reference fingerprint, measured outside Unity. If this fails, worlds are not the same on
            // every machine or runtime (or the generator was changed on purpose: then update the number).
            long fp = 0;
            for (int i = 0; i < 1000; i++) fp = fp * 31 + full.Height(i, (i * 7) % WorldSettings.SizeBlocks);
            Check(fp == -1426222464740526231L, "seed 12345 matches the reference terrain fingerprint (" + fp + ")");

            Object.DestroyImmediate(go);
            Debug.Log(ok ? "[Autonomia] SELFTEST PASSED" : "[Autonomia] SELFTEST FAILED");
            EditorApplication.Exit(ok ? 0 : 1);
        }
    }
}
