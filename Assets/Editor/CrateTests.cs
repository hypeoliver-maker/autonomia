using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Autonomia.EditorTools
{
    // -batchmode -nographics -executeMethod Autonomia.EditorTools.CrateTests.Run
    public static class CrateTests
    {
        static void Check(bool success, string label)
        {
            if (!success) throw new InvalidOperationException("[CrateTests] "+label);
            Debug.Log("[PASS] "+label);
        }

        public static void Run()
        {
            if (!Application.isBatchMode || Application.isPlaying) throw new InvalidOperationException("Batch mode only");
            var root = new GameObject("Crate tests");
            try
            {
                var world = root.AddComponent<VoxelWorld>();
                var machines = root.AddComponent<Machines>();
                typeof(Machines).GetMethod("Awake",BindingFlags.Instance | BindingFlags.NonPublic).Invoke(machines,null);
                world.Init(12345,null);
                Check((byte)BlockType.Crate == 34 && Crates.Capacity(BlockType.Crate)==9,"legacy wooden crate");
                Check(Recipes.SmeltFor((ushort)BlockType.GoldOre)?.Output==(ushort)ItemId.GoldIngot &&
                    Anvil.Plate((ushort)ItemId.GoldIngot)==ItemId.GoldPlate &&
                    Anvil.Ingot((ushort)ItemId.GoldPlate)==ItemId.GoldIngot &&
                    Machines.ProcessResult(BlockType.IngotSmasher,(ushort)ItemId.GoldIngot,out var gold,out int n) &&
                    gold==(ushort)ItemId.GoldPlate && n==1,"gold smelting and both plate routes");
                var p = new Vector3Int(5012,605,5002);
                world.SetBlock(p.x,p.y,p.z,BlockType.Crate);
                var bag = new Inventory();
                var tiers = new[] {BlockType.Crate,BlockType.IronCrate,BlockType.BronzeCrate,BlockType.GoldCrate,BlockType.TitaniumCrate};
                var kits = new[] {ItemId.IronCrateUpgrade,ItemId.BronzeCrateUpgrade,ItemId.GoldCrateUpgrade,ItemId.TitaniumCrateUpgrade};
                var plates = new[] {ItemId.IronPlate,ItemId.BronzePlate,ItemId.GoldPlate,ItemId.TitaniumPlate};
                int capacity=9;
                for (int i=0;i<tiers.Length;i++)
                {
                    var type=tiers[i];
                    var e=machines.Get(p);
                    Check(e.Type==type && e.Slots.Length==capacity,type+" capacity "+capacity);
                    Array.Clear(e.Slots,0,capacity);
                    for (int k=0;k<capacity-1;k++) e.Slots[k]=ItemStack.Of(ItemId.CopperPlate,64);
                    e.Slots[capacity-1]=ItemStack.Of(ItemId.CopperPlate,60);
                    bag.Clear();
                    bag.Slots[9]=ItemStack.Of(ItemId.CopperPlate,9);
                    bag.QuickMove(bag.Slots,9,e);
                    Check(e.Slots[capacity-1].count==64 && bag.Slots[9].count==5,type+" shift merge at last slot");
                    bag.QuickMove(e.Slots,capacity-1,e);
                    Check(e.Slots[capacity-1].IsEmpty && bag.CountOf((ushort)ItemId.CopperPlate)==69,type+" shift out");
                    e.Slots[0]=new ItemStack{id=(ushort)ItemId.Hammer,count=1,wear=12};
                    e.Slots[capacity-1]=new ItemStack{id=(ushort)ItemId.IndustrialDrill,count=1,wear=23012};
                    string original=JsonUtility.ToJson(new EntitySave{slots=e.Slots});
                    var data=JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(new SaveData{edits=world.ExportEdits(),machines=machines.Export()}));
                    world.Init(12345,null);
                    world.ImportEdits(data.edits);
                    machines.Import(data.machines);
                    e=machines.Get(p);
                    Check(e.Type==type && original==JsonUtility.ToJson(new EntitySave{slots=e.Slots}),type+" reload all slots");
                    foreach (var kit in kits)
                    {
                        if (i<kits.Length && kit==kits[i]) continue;
                        bag.Slots[0]=ItemStack.Of(kit,2);
                        Check(!machines.TryUpgradeCrate(p,bag) && bag.SelectedStack.count==2 &&
                            machines.Get(p)==e && e.Type==type && original==JsonUtility.ToJson(new EntitySave{slots=e.Slots}),
                            type+" rejects "+kit);
                    }
                    if (i==kits.Length) break;
                    Craft(plates[i],0,(ushort)kits[i]);
                    Craft(plates[i],(ushort)type,(ushort)tiers[i+1]);
                    if(i<2) Craft(plates[i],(ushort)ItemId.Stick,(ushort)(i==0 ? ItemId.MachineCasing : ItemId.BronzeCasing));
                    var prior=e.Slots;
                    bag.Slots[0]=ItemStack.Of(kits[i],2);
                    Check(machines.TryUpgradeCrate(p,bag) && bag.SelectedStack.count==1 && e==machines.Get(p) &&
                        e.Type==tiers[i+1] && e.Slots.Length==Crates.Capacity(tiers[i+1]) && DroppedItems.Count==0,type+" upgrades once with no spill");
                    for(int j=0;j<e.Slots.Length;j++)
                        if (j<capacity ? !e.Slots[j].Equals(prior[j]) : !e.Slots[j].IsEmpty)
                            throw new InvalidOperationException("Changed stack "+j);
                    capacity=Crates.Capacity(tiers[i+1]);
                }
                Check(!machines.TryUpgradeCrate(new Vector3Int(-1,-1,-1),bag),"invalid target");
                Sorting(tiers);
                QuickStack(tiers);
                Pipes(world,machines);
                Debug.Log("[CrateTests] PASSED");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
            EditorApplication.Exit(0);
        }

        static void QuickStack(BlockType[] tiers)
        {
            foreach (var type in tiers)
            {
                var slots = new ItemStack[Crates.Capacity(type)];
                var crate = new BlockEntity { Type = type, Slots = slots };
                var bag = new Inventory { Selected = 4 };
                for (int i = 0; i < Inventory.HotbarSize; i++) bag.Slots[i] = ItemStack.Of(ItemId.Coal,i+1);
                var hotbar = (ItemStack[])bag.Slots.Clone();
                bag.Slots[9] = ItemStack.Of(ItemId.Coal,10);
                bag.Slots[18] = ItemStack.Of(ItemId.Sapphire,5);
                bag.Slots[35] = ItemStack.Of(ItemId.Coal,61);
                bag.QuickStack(crate);
                Check(Array.TrueForAll(slots,x=>x.IsEmpty) && bag.Slots[9].count==10 && bag.Slots[35].count==61,
                    type+" empty crate takes nothing");

                int last = slots.Length-1;
                slots[last] = ItemStack.Of(ItemId.Coal,60);
                bag.QuickStack(crate);
                Check(slots[last].count==64 && slots[0].count==64 && slots[1].count==3 &&
                    slots[0].id==(ushort)ItemId.Coal && slots[1].id==(ushort)ItemId.Coal &&
                    bag.Slots[9].IsEmpty && bag.Slots[35].IsEmpty && bag.Slots[18].count==5,
                    type+" matches final slot, tops up first and leaves unrelated items");
                bool intact = bag.Selected==4;
                for (int i=0;i<Inventory.HotbarSize;i++) intact &= hotbar[i].Equals(bag.Slots[i]);
                Check(intact,type+" quick stack preserves all nine hotbar slots and selection");

                slots[2] = new ItemStack { id=(ushort)ItemId.IndustrialDrill,count=1,wear=6100 };
                bag.Slots[9] = new ItemStack { id=(ushort)ItemId.IndustrialDrill,count=1,wear=4200 };
                bag.QuickStack(crate);
                Check(slots[2].wear==6100 && slots[3].wear==4200 && slots[3].count==1 && bag.Slots[9].IsEmpty,
                    type+" separate tools keep their charge");

                for (int i=0;i<slots.Length;i++) slots[i]=ItemStack.Of(ItemId.Coal,64);
                slots[last].count=62;
                bag.Slots[35]=ItemStack.Of(ItemId.Coal,7);
                bag.QuickStack(crate);
                bag.QuickStack(crate);
                Check(slots[last].count==64 && bag.Slots[35].count==5 && bag.Slots[18].count==5,
                    type+" full crate and repeated click leave overflow in place");
            }
        }

        static void Sorting(BlockType[] tiers)
        {
            var bag=new Inventory { Selected=7 };
            for (int i=0;i<Inventory.HotbarSize;i++) bag.Slots[i]=ItemStack.Of(ItemId.TinPlate,i+1);
            bag.Slots[0]=new ItemStack{id=(ushort)ItemId.IndustrialDrill,count=1,wear=1400};
            bag.Slots[1]=default;
            var hotbar=(ItemStack[])bag.Slots.Clone();
            bag.Slots[9]=ItemStack.Of(ItemId.TinPlate,35);
            bag.Slots[35]=ItemStack.Of(ItemId.TinPlate,38);
            bag.Slots[19]=ItemStack.Of(ItemId.Coal,10);
            bag.SortBackpack();
            bool unchanged=bag.Selected==7;
            for (int i=0;i<Inventory.HotbarSize;i++) unchanged &= bag.Slots[i].Equals(hotbar[i]);
            Check(unchanged,"sort ignores all hotbar slots, including matching stacks and empty space");
            Check(bag.Slots[9].id==(ushort)ItemId.Coal && bag.Slots[10].count==64 &&
                bag.Slots[11].count==9 && bag.Slots[35].IsEmpty,"backpack alphabetical merge and remainder");

            foreach (var type in tiers)
            {
                var slots=new ItemStack[Crates.Capacity(type)];
                var crate=new BlockEntity { Type=type, Slots=slots };
                Inventory.SortCrate(crate);
                Check(Array.TrueForAll(slots,x=>x.IsEmpty),type+" empty sort");
                for (int i=0;i<slots.Length;i++) slots[i]=ItemStack.Of(ItemId.TinPlate,33);
                slots[1]=new ItemStack{id=(ushort)ItemId.Hammer,count=1,wear=5};
                slots[3]=new ItemStack{id=(ushort)ItemId.Hammer,count=1,wear=29};
                slots[5]=new ItemStack{id=(ushort)ItemId.IndustrialDrill,count=1,wear=4100};
                slots[6]=new ItemStack{id=(ushort)ItemId.IndustrialDrill,count=1,wear=4100};
                slots[7]=new ItemStack{id=(ushort)ItemId.IndustrialDrill,count=1,wear=7290};
                Inventory.SortCrate(crate);
                int total=0;
                bool empty=false, compact=true;
                foreach(var stack in slots)
                {
                    if(stack.IsEmpty) { empty=true; continue; }
                    compact &= !empty && stack.count<=ItemInfo.MaxStackOf(stack.id);
                    if(stack.id==(ushort)ItemId.TinPlate) total+=stack.count;
                }
                Check(slots==crate.Slots && compact && total==(slots.Length-5)*33 &&
                    slots[0].wear==4100 && slots[1].wear==4100 && slots[2].wear==7290 && slots[3].wear==5 && slots[4].wear==29 && slots[5].count==64,
                    type+" full sort preserves counts, tool wear and charge");
                var before=(ItemStack[])slots.Clone();
                Inventory.SortCrate(crate);
                for(int i=0;i<slots.Length;i++)
                    if(!slots[i].Equals(before[i])) throw new InvalidOperationException("Repeated sort moved "+i);
            }
        }

        static void Craft(ItemId plate,ushort middle,ushort expected)
        {
            var bag=new Inventory();
            bag.Slots[4]=ItemStack.Of(plate,8);
            if(middle!=0) bag.Slots[5]=ItemStack.Of(middle);
            var grid=new ItemStack[9];
            var recipe=Recipes.All.Find(r=>r.Output==expected);
            ItemStack held=default;
            Check(recipe!=null && Recipes.Fill(recipe,grid,3,bag) && grid[4].id==middle &&
                Recipes.TryCraft(grid,3,ref held) && held.id==expected && held.count==1 &&
                Array.TrueForAll(grid,x=>x.IsEmpty) && Array.TrueForAll(bag.Slots,x=>x.IsEmpty),
                "fill and craft "+ItemInfo.Name(expected));
        }

        static void Pipes(VoxelWorld world,Machines machines)
        {
            var start=new Vector3Int(5020,605,5015);
            BlockEntity Put(int x,int y,BlockType type)
            {
                var p=start+new Vector3Int(x,y,0);
                world.SetBlock(p.x,p.y,p.z,type);
                return machines.Get(p);
            }
            var source=Put(0,0,BlockType.Crate);
            var pump=Put(1,0,BlockType.ItemPump);
            pump.Interval=.5f;
            Put(1,1,BlockType.Generator).Slots[0]=ItemStack.Of(ItemId.Coal,10);
            for (int x=2;x<=7;x++) Put(x,0,BlockType.TransportPipe);
            var target=Put(8,0,BlockType.Crate);
            var bag=new Inventory();
            foreach(var kit in new[]{ItemId.IronCrateUpgrade,ItemId.BronzeCrateUpgrade,ItemId.GoldCrateUpgrade,ItemId.TitaniumCrateUpgrade})
            {
                source.Slots[source.Slots.Length-1]=ItemStack.Of(ItemId.IronIngot,8);
                for (int t=0;t<10;t++) machines.Step(.1f);
                Check(machines.ItemsInPipes>0,"cargo in flight before "+kit);
                bag.Slots[0]=ItemStack.Of(kit,2);
                Check(machines.TryUpgradeCrate(source.Pos,bag) && machines.TryUpgradeCrate(target.Pos,bag)
                    && bag.SelectedStack.IsEmpty,"both ends upgraded "+kit);
                Inventory.SortCrate(source);
                Inventory.SortCrate(target);
                for (int t=0;t<90;t++) machines.Step(.1f);
                Check(target.Slots[0].count==8 && Array.TrueForAll(source.Slots,s=>s.IsEmpty) &&
                    machines.ItemsInPipes==0,"exact delivery after "+kit);
                target.Slots[0]=default;
            }
            source.Slots[242]=ItemStack.Of(ItemId.TinPlate,4);
            for(int i=0;i<242;i++) target.Slots[i]=ItemStack.Of(ItemId.Stick,64);
            for(int t=0;t<80;t++) machines.Step(.1f);
            Check(source.Slots[242].IsEmpty && target.Slots[242].id==(ushort)ItemId.TinPlate &&
                target.Slots[242].count==4,"pipes use final gold slot in both directions");
        }
    }
}
