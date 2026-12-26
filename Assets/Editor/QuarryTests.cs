using System;
using UnityEditor;
using UnityEngine;

namespace Autonomia.EditorTools
{
    // Run in a closed project with -batchmode -nographics -executeMethod Autonomia.EditorTools.QuarryTests.Run
    public static class QuarryTests
    {
        public static void Run()
        {
            if (!Application.isBatchMode || Application.isPlaying) throw new InvalidOperationException("Batch mode only");
            var root = new GameObject("Quarry test");
            try
            {
                var world = root.AddComponent<VoxelWorld>();
                var machines = root.AddComponent<Machines>();
                // Edit mode does not dispatch Awake for gameplay components.
                typeof(Machines).GetMethod("Awake",System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic).Invoke(machines,null);
                world.Init(12345,null);
                Verify(world,machines);
                Debug.Log("[QuarryTests] PASSED");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
            EditorApplication.Exit(0);
        }

        static void Check(bool ok, string detail)
        {
            if (!ok) throw new InvalidOperationException("[QuarryTests] " + detail);
        }

        static void Verify(VoxelWorld world, Machines machines)
        {
            var recipe = Recipes.All.Find(r => r.Output == (ushort)BlockType.Quarry);
            var grid = new ItemStack[9];
            for (int i=0; i<grid.Length; i++) grid[i] = ItemStack.Of(Recipes.Ingredient(recipe,i,3));
            Check(grid[4].id == (ushort)ItemId.IndustrialDrill,"wrong drill");
            ItemStack made = default;
            Check(Recipes.TryCraft(grid,3,ref made) && grid[4].IsEmpty && made.id == recipe.Output,"drill consumption");
            foreach (var b in new[] { BlockType.Stone, BlockType.HardStone, BlockType.OilStone,
                BlockType.RichGoldOre, BlockType.UraniumOre, BlockType.Lava, BlockType.Crate })
                Check(!Quarry.Allowed(b),"unexpected material " + b);

            var origin = new Vector3Int(5019,Chunk.H-12,5019);
            var forward = Vector3Int.forward;
            var power = origin + Vector3Int.back;
            var crate = origin + Vector3Int.right*3;
            world.SetBlock(origin.x,origin.y,origin.z,BlockType.Quarry);
            var e = machines.Get(origin);
            var q = e.Quarry = Quarry.Survey(world,origin,forward);
            Check(!Quarry.ValidSite(origin + Vector3Int.right,forward),"overlap");

            // Seed untouched terrain above a deliberately exposed vein below each live floor.
            // SetBlock would mark the fixture as a player edit.
            int expected = 0;
            var protectedOre = new Vector3Int[Quarry.Cells];
            for (int i=0; i<Quarry.Cells; i++)
            {
                var p = q.Cell(i);
                var c = world.GetChunk(p.x/Chunk.S,p.z/Chunk.S);
                p.y = q.Bottom[i]-1;
                protectedOre[i] = p;
                int top = p.y + 1 + i%3;
                expected += top-p.y;
                for (int y=p.y; y<=c.MaxY; y++)
                    c.Blocks[Chunk.Index(p.x%Chunk.S,y,p.z%Chunk.S)] = (byte)(y == p.y ? BlockType.RichIronOre
                        : y <= top ? BlockType.SoftStone : BlockType.Air);
            }
            q = e.Quarry = Quarry.Survey(world,origin,forward);
            q.Started = true;
            machines.Step(1);
            Check(q.Mined == 0 && q.Status == "No power","unpowered");
            world.SetBlock(power.x,power.y,power.z,BlockType.IndustrialBatteryBox);
            var battery = machines.Get(power);
            battery.Energy = Machines.BatteryWh;
            for (int i=0; i<e.Slots.Length; i++) e.Slots[i] = ItemStack.Of(BlockType.Dirt,ItemInfo.MaxStack);
            machines.Step(1);
            Check(q.Status == "Storage full" && battery.Energy == Machines.BatteryWh,"full storage");
            Array.Clear(e.Slots,0,e.Slots.Length);
            machines.Step(.5f);
            var target = q.Target;
            float energy = battery.Energy;
            battery.Energy = 0;
            machines.Step(1);
            Check(q.Stroke == .5f && q.Mined == 0,"power interruption");
            battery.Energy = energy;
            var json = JsonUtility.ToJson(new SaveData { machines = machines.Export() });
            machines.Import(JsonUtility.FromJson<SaveData>(json).machines);
            e = machines.Get(origin);
            q = e.Quarry;
            Check(q.Stroke == .5f && q.Target == target && q.Forward == forward,"stroke restore");
            machines.Step(.5f);
            Check(q.Mined == 1 && e.Slots[0].count == 1,"first cut");
            q.Paused = true;
            world.SetBlock(origin.x+1,origin.y,origin.z,BlockType.ItemPump);
            world.SetBlock(origin.x+2,origin.y,origin.z,BlockType.TransportPipe);
            world.SetBlock(crate.x,crate.y,crate.z,BlockType.Crate);
            for (int i=0; i<60; i++) machines.Step(.1f);
            Check(e.Slots[0].IsEmpty && machines.Get(crate).Slots[0].count == 1,"pump output");
            world.SetBlock(origin.x+1,origin.y,origin.z,BlockType.Air);
            q.Paused = false;
            for (int i=0; i<expected+100 && !q.Complete; i++) { machines.Get(power).Energy = Machines.BatteryWh; machines.Step(1); }   // one charge does not last for the whole hole
            int items = 1; // already delivered to the crate
            foreach (var stack in e.Slots) items += stack.count;
            Check(q.Complete && q.Mined == expected && items == expected,"item conservation");
            foreach (var p in protectedOre)
                Check(world.GetBlock(p.x,p.y,p.z) == BlockType.RichIronOre &&
                    world.GetBlock(p.x,p.y+1,p.z) == BlockType.Air,"boundary at " + p);
        }
    }
}
