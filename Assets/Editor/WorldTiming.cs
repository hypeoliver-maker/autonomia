using System.Diagnostics;
using UnityEngine;

namespace Autonomia.EditorTools
{
    /// <summary>
    /// How long the world takes to make and to draw, on the same chunks every time: compare the numbers before and after a change to world generation or
    /// the mesher. Run: WorldTiming.Run (logs [Timing] lines, checks nothing).
    /// </summary>
    public static class WorldTiming
    {
        public static void Run()
        {
            const int S = Chunk.S, R = 7;
            for (int round = 0; round < 6; round++)
            {
                CaveDetails.Enabled = round % 2 == 1;   // turn about, so other work on the computer slows both alike
                double fill = 0, surface = 0, cave = 0; int chunks = 0, meshes = 0; long verts = 0;
                foreach (int seed in new[] { 12345, 777 })
                {
                    var go = new GameObject("timing");
                    var world = go.AddComponent<VoxelWorld>();
                    world.Init(seed, new Material(Resources.Load<Shader>("VoxelUnlit")), new SaveData { seed = seed, oreLayout = OreLayout.Current, dungeonLayout = DungeonLayout.Current, detailLayout = DetailLayout.Current });
                    int mid = WorldSettings.SizeBlocks / 2 / S;
                    var clock = Stopwatch.StartNew();
                    for (int z = -R; z <= R; z++) for (int x = -R; x <= R; x++) { world.GetChunk(mid + 30 + x, mid + z); chunks++; }
                    fill += clock.Elapsed.TotalMilliseconds;
                    for (int z = -R + 1; z < R; z++)
                        for (int x = -R + 1; x < R; x++)
                        {
                            var c = world.GetChunk(mid + 30 + x, mid + z);
                            clock.Restart();
                            var a = ChunkMesher.Build(c, world);
                            surface += clock.Elapsed.TotalMilliseconds;
                            clock.Restart();
                            var b = ChunkMesher.Build(c, world, 190, 270);
                            cave += clock.Elapsed.TotalMilliseconds;
                            verts += b.vertexCount; meshes++;
                            Object.DestroyImmediate(a); Object.DestroyImmediate(b);
                        }
                    Object.DestroyImmediate(go);
                }
                UnityEngine.Debug.Log($"[Timing] round {round}{(CaveDetails.Enabled ? " with" : " without")} cave details: make {fill / chunks:0.00} ms a chunk, draw surface {surface / meshes:0.00} ms, draw tier 2 caves {cave / meshes:0.00} ms ({verts / meshes} corners a chunk)");
            }
            CaveDetails.Enabled = true;
        }
    }
}
