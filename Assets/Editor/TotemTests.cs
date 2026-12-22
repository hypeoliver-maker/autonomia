using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Autonomia.EditorTools
{
    /// <summary>
    /// Chunk totem and Relic of War checks (Oliver, 20 Dec 2026). Menu: Autonomia > Chunk totem report. Headless:
    /// Unity.exe -batchmode -quit -projectPath ... -executeMethod Autonomia.EditorTools.TotemTests.Run
    /// Every line starts with TOTEM; failures with TOTEM FAIL. Exit code 1 if anything failed.
    /// </summary>
    public static class TotemTests
    {
        const int Seed = 12345;
        static StringBuilder sb;
        static bool ok;
        static VoxelWorld world;
        static Machines machines;

        static void Check(bool cond, string msg)
        {
            sb.AppendLine((cond ? "TOTEM PASS " : "TOTEM FAIL ") + msg);
            if (!cond) ok = false;
        }

        [MenuItem("Autonomia/Chunk totem report")]
        public static void Menu()
        {
            string text = Build();
            Debug.Log(text);
            EditorUtility.DisplayDialog("Chunk totem report", text, "OK");
        }

        public static void Run()
        {
            string text;
            try { text = Build(); }
            catch (System.Exception ex) { text = sb + "TOTEM FAIL exception: " + ex; ok = false; }
            Debug.Log(text);
            Debug.Log(ok ? "[Autonomia] TOTEM CHECKS PASSED" : "[Autonomia] TOTEM CHECKS FAILED");
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }

        public static string Build()
        {
            sb = new StringBuilder();
            ok = true;
            Recipes();
            World();
            return sb.ToString();
        }

        static ItemStack[] Grid(params object[] cells)
        {
            var g = new ItemStack[9];
            for (int i = 0; i < cells.Length; i++)
                if (cells[i] != null) g[i] = ItemStack.Of(cells[i] is ItemId item ? (ushort)item : (ushort)(BlockType)cells[i]);
            return g;
        }

        static void Recipes()
        {
            var relic = Autonomia.Recipes.Match(Grid(ItemId.GoldPlate, ItemId.GoldPlate, ItemId.GoldPlate,
                                                     ItemId.RefinedIronIngot, ItemId.Ruby, ItemId.RefinedIronIngot), 3);
            Check(relic != null && relic.Output == (ushort)ItemId.RelicOfWar && relic.Count == 1,
                "Relic of War: 3 gold plates over refined iron, ruby, refined iron");
            var totem = Autonomia.Recipes.Match(Grid(ItemId.BauxitePlate, ItemId.IndustrialCircuit, ItemId.BauxitePlate,
                                                     ItemId.BauxitePlate, ItemId.RelicOfWar, ItemId.BauxitePlate,
                                                     ItemId.BauxitePlate, ItemId.BauxiteCasing, ItemId.BauxitePlate), 3);
            Check(totem != null && totem.Output == (ushort)BlockType.ChunkTotem, "chunk totem: the relic in bauxite plates, circuit on top, casing below (placeholder)");
            Check(ItemInfo.Name((ushort)ItemId.RelicOfWar) == "Relic of War" && ItemInfo.Name((ushort)BlockType.ChunkTotem) == "Chunk totem",
                $"names: {ItemInfo.Name((ushort)ItemId.RelicOfWar)}, {ItemInfo.Name((ushort)BlockType.ChunkTotem)}");
            Check(Machines.IsEntityBlock(BlockType.ChunkTotem) && TransportUI.Handles(BlockType.ChunkTotem), "the totem keeps its own data and has a screen");
            var drops = new List<ItemStack>();
            Mining.Drops(BlockType.ChunkTotem, 0, 0, 0, drops);
            Check(drops.Count == 1 && drops[0].id == (ushort)BlockType.ChunkTotem, "a broken totem drops itself");
        }

        static void Put(Vector3Int p, BlockType t)
        {
            var before = world.GetBlock(p.x, p.y, p.z);
            world.SetBlock(p.x, p.y, p.z, t);
            if (Machines.Instance != machines) machines.OnBlockChanged(p.x, p.y, p.z, before, t);
        }

        static void Step(int ticks) { for (int i = 0; i < ticks; i++) machines.Step(0.1f); }

        static HashSet<Vector2Int> Kept() => new HashSet<Vector2Int>(machines.KeptChunks);

        static void World()
        {
            var go = new GameObject("TotemTestWorld");
            var viewer = new GameObject("TotemTestViewer");
            try
            {
                world = go.AddComponent<VoxelWorld>();
                var mat = new Material(Resources.Load<Shader>("VoxelUnlit"));
                world.Init(Seed, mat);
                machines = go.AddComponent<Machines>();
                int S = Chunk.S, mid = WorldSettings.SizeBlocks / 2;
                // A totem in the middle of a chunk, high in the air.
                var a = new Vector3Int((mid / S) * S + 5, WorldSettings.Height - 50, (mid / S) * S + 7);
                var home = Machines.ChunkOf(a);
                Put(a, BlockType.ChunkTotem);
                var ea = machines.Get(a);
                Check(ea.ChunkMask == Machines.TotemCentre, "a new totem keeps only its own chunk (not the whole 3 x 3)");
                Step(2);
                Check(Kept().SetEquals(new[] { home }) && world.IsKept(home.x, home.y), "its chunk is kept loaded");

                Machines.ToggleChunk(ea, 1, 0);
                Machines.ToggleChunk(ea, 0, -1);
                Step(4);
                var east = home + new Vector2Int(1, 0); var south = home + new Vector2Int(0, -1);
                Check(Kept().SetEquals(new[] { home, east, south }) && world.IsLoaded(east.x, east.y) && world.IsLoaded(south.x, south.y),
                    "clicked chunks (east, south) are kept and loaded");
                Machines.ToggleChunk(ea, 0, 0);
                Step(1);
                Check(Kept().SetEquals(new[] { east, south }), "clicking the centre drops the totem's own chunk");
                Machines.ToggleChunk(ea, 0, 0);
                Machines.ToggleChunk(ea, 2, 0);   // outside the 3 x 3: ignored
                Step(1);
                Check(Kept().Count == 3 && machines.KeptCount(ea) == 3, $"only the 3 x 3 can be picked ({machines.KeptCount(ea)} kept)");

                // A second totem one chunk east keeps its own chunk (= the first one's east) and its west (= the first's home).
                var b = a + new Vector3Int(S, 0, 0);
                Put(b, BlockType.ChunkTotem);
                var eb = machines.Get(b);
                Machines.ToggleChunk(eb, -1, 0);
                Step(2);
                Check(Kept().SetEquals(new[] { home, east, south }), "two totems on the same chunks share them (no doubles)");

                // The outline: 5 rings and 4 posts a kept chunk.
                Machines.ShowKeptChunks = true;
                Step(1);
                Check(machines.OutlineLines == 9 * 3, $"Show loaded chunks outlines every kept chunk ({machines.OutlineLines} lines for 3 chunks)");

                // A powered oil pump with a tank in the kept south chunk (as in the tier 2 test).
                var o = new Vector3Int(south.x * S + 10, WorldSettings.Height - 90, south.y * S + 10);
                for (int y = -1; y <= 11; y++)
                    for (int z = -3; z <= 3; z++)
                        for (int x = -3; x <= 3; x++)
                            Put(o + new Vector3Int(x, y, z), BlockType.Stone);
                for (int y = 0; y <= 1; y++)
                    for (int z = -1; z <= 1; z++)
                        for (int x = -1; x <= 1; x++)
                            Put(o + new Vector3Int(x, y, z), BlockType.Oil);
                var pumpPos = o + new Vector3Int(0, 12, 0);
                Put(pumpPos, BlockType.GroundPump);
                Put(pumpPos + new Vector3Int(1, 0, 0), BlockType.Generator);
                machines.Get(pumpPos + new Vector3Int(1, 0, 0)).Slots[0] = ItemStack.Of(ItemId.Coal, 20);
                for (int x = 1; x <= 3; x++) Put(pumpPos + new Vector3Int(-x, 0, 0), BlockType.FluidPipe);
                var tankPos = pumpPos + new Vector3Int(-4, 0, 0);
                Put(tankPos, BlockType.FluidTank);

                // Far away: the unload sweep drops ordinary chunks but not kept ones.
                var plain = home + new Vector2Int(-1, 1);
                world.GetChunk(plain.x, plain.y);
                viewer.transform.position = new Vector3(a.x - 30 * S, a.y, a.z - 30 * S);
                world.SetViewer(viewer.transform);
                typeof(VoxelWorld).GetMethod("Update", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(world, null);
                Check(!world.IsLoaded(plain.x, plain.y), "far from the player an ordinary chunk is dropped");
                Check(world.IsLoaded(home.x, home.y) && world.IsLoaded(east.x, east.y) && world.IsLoaded(south.x, south.y) &&
                      (bool)typeof(VoxelWorld).GetMethod("IsStreamed", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(world, new object[] { east.x, east.y }),
                      "kept chunks stay loaded and count as running (streamed) far from the player");
                Check(world.GetBlock(a.x, a.y, a.z) == BlockType.ChunkTotem, "the totem is still there");
                Step(200);
                var tank = machines.Get(tankPos);
                Check(tank != null && tank.FluidAmount > 0f, $"far from the player, a pump in a kept chunk keeps pumping through its pipes ({(tank != null ? tank.FluidAmount : 0):0} L of oil in the tank)");
                world.SetViewer(null);

                // Breaking the first totem: its own chunk stays (the second totem keeps it), its south goes.
                Put(a, BlockType.Air);
                Step(1);
                Check(Kept().SetEquals(new[] { home, east }) && !world.IsKept(south.x, south.y), "breaking a totem frees only the chunks no other totem keeps");
                Check(machines.OutlineLines == 9 * 2, $"the outline follows ({machines.OutlineLines} lines)");

                // Save and load: the second totem's chunks come back, loaded again one a tick.
                var saved = machines.Export();
                world.Init(Seed, mat);   // a fresh world: nothing loaded
                machines.Import(saved);
                Check(!world.IsLoaded(east.x, east.y), "after loading, the kept chunks are not loaded yet");
                Step(4);
                var back = System.Array.Find(machines.Export(), s => s.type == (byte)BlockType.ChunkTotem);   // the block itself comes back with the world edits
                Check(back != null && back.chunkMask == ((1 << 4) | (1 << 3)) && Kept().SetEquals(new[] { home, east }) && world.IsLoaded(home.x, home.y) && world.IsLoaded(east.x, east.y),
                    "the picked chunks are saved, loaded and kept again");

                // Breaking the last totem: nothing kept, no outline.
                world.SetBlock(b.x, b.y, b.z, BlockType.ChunkTotem);   // put back as the saved world edits would (no OnBlockChanged here)
                Put(b, BlockType.Air);
                Step(1);
                Check(Kept().Count == 0 && !world.IsKept(east.x, east.y) && machines.OutlineLines == 0, "with no totem left nothing is kept and the outline is gone");

                // A totem at the edge of the world: the chunks past the edge cannot be picked.
                var edge = new Vector3Int(3, WorldSettings.Height - 50, 3);
                Put(edge, BlockType.ChunkTotem);
                var ee = machines.Get(edge);
                for (int dz = -1; dz <= 1; dz++) for (int dx = -1; dx <= 1; dx++) if (dx != 0 || dz != 0) Machines.ToggleChunk(ee, dx, dz);
                Step(4);
                Check(machines.KeptCount(ee) == 4 && Kept().Count == 4, $"at the corner of the world only the 4 chunks inside can be kept ({Kept().Count})");
                Put(edge, BlockType.Air);
                Step(1);
                Machines.ShowKeptChunks = false;
            }
            finally
            {
                Machines.ShowKeptChunks = false;
                if (machines != null) machines.Clear();
                Object.DestroyImmediate(viewer);
                Object.DestroyImmediate(go);
            }
        }
    }
}
