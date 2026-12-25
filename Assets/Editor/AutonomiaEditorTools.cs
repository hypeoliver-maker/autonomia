using System.Linq;
using System.Collections.Generic;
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
        static ItemStack[] Grid(int size, params object[] cells)
        {
            var g = new ItemStack[size * size];
            for (int i = 0; i < cells.Length && i < g.Length; i++)
            {
                if (cells[i] == null) continue;
                if (cells[i] is ItemStack stack) { g[i] = stack; continue; }   // a stack as it is (a worn tool)
                ushort id = cells[i] is ItemId item ? (ushort)item : (ushort)(BlockType)cells[i];
                g[i] = ItemStack.Of(id);
            }
            return g;
        }

        static void MetalworkingChecks(System.Action<bool, string> Check)
        {
            const ItemId iron = ItemId.IronIngot, stick = ItemId.Stick, plate = ItemId.IronPlate;
            var hammerGrid = Grid(3, iron, iron, iron, iron, stick, iron, null, stick, null);
            ItemStack hammer = default;
            Check(Recipes.TryCraft(hammerGrid, 3, ref hammer) && hammer.id == (ushort)ItemId.Hammer &&
                  ItemInfo.MaxStackOf(hammer.id) == 1 && System.Array.TrueForAll(hammerGrid, s => s.IsEmpty),
                  "five iron and two sticks craft a non-stackable hammer");

            var anvilGrid = Grid(3, iron, iron, iron, null, iron, null, iron, iron, iron);
            ItemStack output = default;
            Check(Recipes.TryCraft(anvilGrid,3,ref output) && output.id == (ushort)BlockType.Anvil &&
                  System.Array.TrueForAll(anvilGrid, item => item.IsEmpty),"seven iron ingots make an anvil");
            var bench = new BlockEntity { Type = BlockType.Anvil, Slots = new ItemStack[1] };
            var bag = new Inventory();
            bag.Slots[1] = hammer;
            foreach (var pair in new[] { (iron,plate), (ItemId.CopperIngot,ItemId.CopperPlate), (ItemId.TinIngot,ItemId.TinPlate) })
            {
                Check(Recipes.Match(Grid(2,pair.Item1,ItemId.Hammer),2) == null &&
                      Recipes.Match(Grid(3,ItemId.Hammer,null,null,null,null,null,null,null,pair.Item1),3) == null,
                      "no grid recipe for " + pair.Item2);
                bag.Selected = 2;
                bag.Slots[2] = ItemStack.Of(pair.Item1,2);
                Check(Anvil.Load(bench,bag) && !Anvil.Load(bench,bag) && bag.Slots[2].count == 1,"load exactly one ingot");
                bag.Selected = 1;
                int wear = bag.Slots[1].wear;
                Check(Anvil.Strike(bench,bag,false,out _) && Anvil.Strike(bench,bag,false,out _) &&
                      bench.Progress == 2 && bench.Slots[0].id == (ushort)pair.Item1 && bag.Slots[1].wear == wear,
                      "two hits leave the ingot on the anvil");
                Check(Anvil.Strike(bench,bag,false,out _) && !Anvil.Strike(bench,bag,false,out _) &&
                      bench.Slots[0].id == (ushort)pair.Item2 && bag.Slots[1].wear == wear+1 &&
                      Anvil.Take(bench,bag) && !Anvil.Take(bench,bag),"third hit finishes one " + pair.Item2);
            }
            bag.Slots[1].wear = 89;
            bench.Slots[0] = ItemStack.Of(iron);
            bench.Progress = 2;
            Check(Anvil.Strike(bench,bag,false,out bool broke) && broke && bag.Slots[1].IsEmpty &&
                  bench.Slots[0].id == (ushort)plate,"last hammer use still finishes the plate");
            for (int i=0;i<Inventory.Size;i++) bag.Slots[i] = ItemStack.Of(iron,64);
            Check(!Anvil.Take(bench,bag) && bench.Slots[0].id == (ushort)plate,"a full bag keeps the plate on the anvil");

            var ring = Grid(3, plate, plate, plate, plate, iron, plate, plate, plate, plate);
            output = default;
            Check(!Recipes.TryCraft(ring, 3, ref output), "casing needs a stick in the centre");
            ring[4] = ItemStack.Of(ItemId.Stick);
            Check(Recipes.TryCraft(ring, 3, ref output) && output.id == (ushort)ItemId.MachineCasing &&
                  output.count == 1 && System.Array.TrueForAll(ring, s => s.IsEmpty), "eight iron plates and a stick make one casing");

            const ItemId casing = ItemId.MachineCasing, cell = ItemId.BatteryCell;
            const BlockType plank = BlockType.Planks;
            Check(Recipes.Match(Grid(3, null, casing, null, ItemId.IronGear, BlockType.ClayKiln, null, null, ItemId.CopperCoil), 3)?.Output == (ushort)BlockType.Generator,
                  "generator needs a gear, casing, kiln and copper coil");
            Check(Recipes.Match(Grid(3, null, BlockType.CopperWire, null, casing, BlockType.ClayKiln, ItemId.CopperIngot), 3)?.Output == (ushort)BlockType.ElectricFurnace,
                  "electric furnace uses a casing");
            Check(Recipes.Match(Grid(3, plank, BlockType.InsulatedCopperWire, plank, cell, cell, cell, plank, casing, plank), 3)?.Output == (ushort)BlockType.BatteryBox,
                  "battery box uses a casing");
        }

        /// <summary>Tier 0 / tier 1: recipes, mining rules, ores, pebbles, rubber trees, smelting and power.</summary>
        static void GameplayChecks(VoxelWorld world, System.Action<bool, string> Check)
        {
            // Crafting chain: flint + a found stick -> axe (for the logs); 2 flint -> knife head; head + stick -> knife;
            // 2 heads + stick -> saw; saw + log -> planks; knife + plank -> sticks; saw + 3 planks -> table.
            Check(Recipes.Match(Grid(2, BlockType.Log), 2) == null, "a log alone makes nothing (planks need the flint saw)");
            Check(Recipes.Match(Grid(2, BlockType.Planks, null, BlockType.Planks), 2) == null, "planks alone make no sticks (sticks need the flint knife)");
            Check(Recipes.Match(Grid(2, ItemId.Flint, ItemId.Flint, ItemId.Flint, ItemId.Stick), 2)?.Output == (ushort)ItemId.FlintAxe, "flint and a stick make a flint axe");
            Check(Recipes.Match(Grid(2, ItemId.Flint, ItemId.Flint), 2)?.Output == (ushort)ItemId.FlintKnifeHead, "two flint make a flint knife head");
            Check(Recipes.Match(Grid(2, ItemId.FlintKnifeHead, null, ItemId.Stick), 2)?.Output == (ushort)ItemId.FlintKnife, "a knife head on a stick makes a flint knife");
            Check(Recipes.Match(Grid(2, ItemId.FlintKnifeHead, ItemId.FlintKnifeHead, ItemId.Stick), 2)?.Output == (ushort)ItemId.FlintSaw, "two knife heads and a stick make a flint saw");
            {
                // The knife knaps a knife head out of ONE flint, and stays in the grid (worn by one use).
                var grid = Grid(2, ItemStack.Of(ItemId.FlintKnife), ItemId.Flint);
                ItemStack made = default;
                Check(Recipes.TryCraft(grid, 2, ref made) && made.id == (ushort)ItemId.FlintKnifeHead && grid[0].id == (ushort)ItemId.FlintKnife && grid[0].wear == 1 && grid[1].IsEmpty,
                      "a flint knife makes a knife head from one flint and is kept (worn by 1)");
                // The saw cuts a log into 4 planks and is kept.
                grid = Grid(2, ItemStack.Of(ItemId.FlintSaw), BlockType.Log);
                made = default;
                Check(Recipes.TryCraft(grid, 2, ref made) && made.id == (ushort)BlockType.Planks && made.count == 4 && grid[0].id == (ushort)ItemId.FlintSaw && grid[0].wear == 1,
                      "the flint saw cuts a log into 4 planks and is kept");
                grid = Grid(2, ItemStack.Of(ItemId.FlintKnife), BlockType.Planks);
                made = default;
                Check(Recipes.TryCraft(grid, 2, ref made) && made.id == (ushort)ItemId.Stick && made.count == 2 && grid[0].id == (ushort)ItemId.FlintKnife,
                      "the flint knife cuts a plank into 2 sticks");
                var worn = ItemStack.Of(ItemId.FlintSaw); worn.wear = ItemInfo.Durability((ushort)ItemId.FlintSaw);
                Check(Recipes.Match(Grid(2, worn, BlockType.Log), 2) == null, "a worn-out saw can't craft");
            }
            Check(Recipes.Match(Grid(2, BlockType.Planks, BlockType.Planks, ItemId.FlintSaw, BlockType.Planks), 2)?.Output == (ushort)BlockType.CraftingTable, "planks and the flint saw make a crafting table");
            Check(Recipes.Match(Grid(3, BlockType.Planks, BlockType.Planks, ItemId.FlintSaw, BlockType.Planks, BlockType.Planks, null, BlockType.Planks, BlockType.Planks, null), 3)?.Output == HomeBlocks.ItemOf(HomeBlocks.Wood(0, HomeBlocks.Door)), "6 planks and the saw make doors");
            Check(Recipes.Match(Grid(3, BlockType.Planks, ItemId.Stick, BlockType.Planks, BlockType.Planks, ItemId.Stick, BlockType.Planks, null, ItemId.FlintSaw, null), 3)?.Output == HomeBlocks.ItemOf(HomeBlocks.Wood(0, HomeBlocks.Fence)), "planks, sticks and the saw make fences");
            Check(Recipes.Match(Grid(3, ItemId.Stick, BlockType.Planks, ItemId.Stick, ItemId.Stick, BlockType.Planks, ItemId.Stick, null, ItemId.FlintSaw, null), 3)?.Output == HomeBlocks.ItemOf(HomeBlocks.Wood(0, HomeBlocks.Gate)), "sticks, planks and the saw make a gate");
            Check(Recipes.Match(Grid(3, ItemId.FlintSaw, null, BlockType.Planks, null, BlockType.Planks, BlockType.Planks, BlockType.Planks, BlockType.Planks, BlockType.Planks), 3)?.Output == HomeBlocks.ItemOf(HomeBlocks.RoofOf(0, 0)), "6 planks and the saw make roof pieces");
            Check(BlockInfo.Toggled(BlockType.WoodDoor) == BlockType.WoodDoorOpen && BlockInfo.IsSolid(BlockType.WoodDoor) && !BlockInfo.IsSolid(BlockType.WoodDoorOpen) &&
                  !BlockInfo.IsSolid(BlockType.WoodGateOpen) && BlockInfo.IsSolid(BlockType.WoodFence) && !BlockInfo.IsOpaque(BlockType.WoodRoof),
                  "doors and gates open (walk through) and close (solid); wood pieces don't hide their neighbours");
            {
                var d = new System.Collections.Generic.List<ItemStack>();
                Mining.Drops(BlockType.WoodDoorOpenTop, 1, 400, 1, d);
                Mining.Drops(BlockType.WoodRoofWest, 1, 400, 1, d);
                Mining.Drops(BlockType.LooseStick, 1, 400, 1, d);
                Mining.Drops(BlockType.BerryBush, 1, 400, 1, d);
                Mining.Drops(BlockType.BerryBushPicked, 1, 400, 1, d);
                Check(d.Count == 4 && d[0].id == (ushort)BlockType.WoodDoor && d[1].id == (ushort)BlockType.WoodRoof && d[2].id == (ushort)ItemId.Stick && d[3].id == (ushort)ItemId.Berries,
                      "a door half drops a door, a roof drops a roof, a ground stick a stick; a broken bush leaves only its berries");
                Check(ItemInfo.Food((ushort)ItemId.Berries) > 0 && Combat.WeaponDamage((ushort)ItemId.FlintKnife) > Combat.WeaponDamage(0), "berries are food; the flint knife hits harder than a fist");
            }
            Check(Recipes.Match(Grid(3, BlockType.Clay, BlockType.Clay, BlockType.Clay, BlockType.Clay, null, BlockType.Clay, BlockType.Clay, BlockType.Clay, BlockType.Clay), 3)?.Output == (ushort)BlockType.ClayKiln, "8 clay make a clay kiln");
            Check(Recipes.Match(Grid(3, ItemId.IronIngot, ItemId.IronIngot, ItemId.IronIngot, null, ItemId.Stick, null, null, ItemId.Stick, null), 3)?.Output == (ushort)ItemId.IronPickaxe, "iron pickaxe recipe");
            Check(Recipes.Match(Grid(2, ItemId.IronIngot, ItemId.IronIngot, ItemId.IronIngot, ItemId.Stick), 2) == null, "3 x 3 recipes don't work in the 2 x 2 grid");
            Check(Recipes.SmeltFor((ushort)ItemId.IronPebble)?.Output == (ushort)ItemId.IronIngot, "iron pebbles smelt into iron");
            Check(Recipes.SmeltFor((ushort)BlockType.Sand)?.Output == (ushort)BlockType.Glass, "sand smelts into glass");
            var wafer = Recipes.SmeltFor((ushort)BlockType.Glass);
            Check(wafer != null && wafer.Output == (ushort)ItemId.SiliconWafer && wafer.ElectricOnly, "glass smelts into a silicon wafer, in the electric furnace only");
            Check(Recipes.Match(Grid(3, ItemId.SiliconWafer, ItemId.SiliconWafer, ItemId.SiliconWafer, ItemId.ThinCarbonPlating, ItemId.ThinCarbonPlating, ItemId.ThinCarbonPlating, ItemId.ElectronicCircuit, BlockType.Generator, ItemId.ElectronicCircuit), 3)?.Output == (ushort)BlockType.SolarPanel,
                  "solar panel: 3 silicon wafers on top, 3 thin carbon plating, 2 circuits and a generator below");
            MetalworkingChecks(Check);
            Check(Recipes.Match(Grid(3, ItemId.IronIngot, ItemId.IronIngot, ItemId.IronIngot, ItemId.IronIngot, BlockType.ClayKiln, ItemId.IronIngot, ItemId.IronIngot, ItemId.CopperCoil, ItemId.IronIngot), 3) == null,
                  "loose iron ingots cannot bypass the generator casing");
            Check(Recipes.Match(Grid(3, ItemId.TinWire, ItemId.TinWire, ItemId.TinWire, ItemId.TinWire, ItemId.CopperIngot, ItemId.TinWire, ItemId.TinWire, ItemId.TinWire, ItemId.TinWire), 3)?.Output == (ushort)ItemId.TinWireCoil,
                  "8 tin wire around a copper ingot make a tin wire coil");
            Check(Recipes.Match(Grid(3, BlockType.InsulatedCopperWire, BlockType.InsulatedCopperWire, BlockType.InsulatedCopperWire, ItemId.TinWire, ItemId.IronPlate, ItemId.TinWire, BlockType.InsulatedCopperWire, BlockType.InsulatedCopperWire, BlockType.InsulatedCopperWire), 3)?.Output == (ushort)ItemId.ElectronicCircuit,
                  "electronic circuit: insulated wire top and bottom, tin wire and an iron plate in the middle");
            Check(Recipes.Match(Grid(3, null, BlockType.InsulatedCopperWire, null, ItemId.TinIngot, ItemId.TinWireCoil, ItemId.TinIngot, ItemId.TinIngot, ItemId.TinWireCoil, ItemId.TinIngot), 3)?.Output == (ushort)ItemId.BatteryCell,
                  "battery cell: insulated wire, tin on the sides, tin wire coils in the middle (no coal)");

            // Combat: a sword beats an axe beats a fist; goblins take damage and survive a single sword hit.
            Check(Combat.WeaponDamage((ushort)ItemId.IronSword) > Combat.WeaponDamage((ushort)ItemId.IronAxe) &&
                  Combat.WeaponDamage((ushort)ItemId.IronAxe) > Combat.WeaponDamage(0), "sword hits harder than an axe, an axe harder than a fist");
            Check(Recipes.Match(Grid(3, null, ItemId.IronIngot, null, null, ItemId.IronIngot, null, null, ItemId.Stick, null), 3)?.Output == (ushort)ItemId.IronSword,
                  "iron sword: 2 iron and a stick");
            Check(Combat.RayBox(Vector3.zero, Vector3.forward, new Vector3(-0.3f, -1f, 2f), new Vector3(0.3f, 1f, 2.6f)) > 1.9f &&
                  Combat.RayBox(Vector3.zero, Vector3.up, new Vector3(-0.3f, -1f, 2f), new Vector3(0.3f, 1f, 2.6f)) < 0f, "attack aiming hits what you look at");
            {
                var warrior = Goblin.Spawn(GoblinKind.Warrior, new Vector3(5000.5f, 600f, 5000.5f));
                bool died = warrior.Hurt(Combat.WeaponDamage((ushort)ItemId.IronSword), Vector3.zero);
                Check(!died && warrior.Health == warrior.MaxHealth - 12, "a goblin warrior survives one sword hit (" + warrior.Health + "/" + warrior.MaxHealth + ")");
                Object.DestroyImmediate(warrior.gameObject);
            }

            // Mining rules.
            Check(!Mining.BreakTime(BlockType.SoftStone, 0, out _, out _), "soft stone can't be mined by hand");
            Check(!Mining.BreakTime(BlockType.IronOre, (ushort)ItemId.FlintAxe, out _, out _), "flint can't mine iron ore");
            Check(Mining.BreakTime(BlockType.IronOre, (ushort)ItemId.IronPickaxe, out float t1, out _) && t1 < 3f, "the iron pickaxe mines ore");
            Check(!Mining.BreakTime(BlockType.Log, 0, out _, out _) && !Mining.BreakTime(BlockType.RubberLog, (ushort)ItemId.FlintKnife, out _, out _),
                  "logs can't be broken by hand (or with a knife)");
            Check(Mining.BreakTime(BlockType.Log, (ushort)ItemId.FlintAxe, out float axe, out _) && axe < 2.5f, "a flint axe breaks logs (" + axe + " s)");
            Check(Mining.BreakTime(BlockType.Planks, 0, out _, out _) && Mining.BreakTime(BlockType.LooseStick, 0, out _, out _), "planks and ground sticks still break by hand");
            Check(Mining.BreakTime(BlockType.HardStone, (ushort)ItemId.QuantumDrill, out float drill, out _) && drill < 0.1f, "the quantum drill breaks anything almost at once");
            var drops = new System.Collections.Generic.List<ItemStack>();
            Mining.Drops(BlockType.IronOre, 10, 400, 10, drops);
            Check(drops.Count == 1 && drops[0].id == (ushort)ItemId.IronOreChunk && drops[0].count == 1, "iron ore gives 1 piece");
            drops.Clear();
            Mining.Drops(BlockType.RichIronOre, 10, 400, 10, drops);
            Check(drops.Count == 1 && drops[0].id == (ushort)ItemId.IronOreChunk && drops[0].count == OreSettings.Current.RichMultiplier && OreSettings.Current.RichMultiplier == 3,
                  "rich iron ore gives 3 pieces");
            Check(BlockInfo.RichOf(BlockType.CobaltineOre) == BlockType.RichCobaltineOre && BlockInfo.BaseOre(BlockType.RichCoalOre) == BlockType.CoalOre &&
                  BlockInfo.IsOre(BlockType.RichTinOre) && !BlockInfo.IsRichOre(BlockType.TinOre), "rich ore maps to its normal ore");
            Check(Mining.BreakTime(BlockType.RichCopperOre, (ushort)ItemId.IronPickaxe, out float tr, out _) && Mathf.Approximately(tr, t1), "rich ore breaks like normal ore");
            Check(OreSettings.Current != null && OreSettings.Current.Ores.Count >= 5, "ore settings load (" + OreSettings.Current.name + ")");

            // Inventory: no recipe book any more (its recipes are in the item book); slot 0 is an ordinary slot.
            var inv = new Inventory();
            inv.GiveStarterItems();
            bool emptyStart = true;
            foreach (var st in inv.Slots) if (!st.IsEmpty) emptyStart = false;
            inv.Add(BlockType.Dirt, 10);
            ItemStack held = ItemStack.Of(BlockType.Sand, 5);
            inv.Swap(ref held, 0);
            Check(emptyStart && inv.Slots[0].id == (ushort)BlockType.Sand && held.id == (ushort)BlockType.Dirt && held.count == 10,
                  "a new player starts empty, and slot 0 is an ordinary slot (no recipe book)");
            inv.Slots[5] = ItemStack.Of(ItemId.RecipeBook);
            inv.Migrate();
            Check(inv.Slots[5].IsEmpty, "an old save's recipe book is taken out");

            // Ruby and the pickaxes: iron 20% slower than before, ruby a little faster than iron.
            bool ironOk = Mining.BreakTime(BlockType.SoftStone, (ushort)ItemId.IronPickaxe, out float ironT, out _);
            bool rubyOk = Mining.BreakTime(BlockType.SoftStone, (ushort)ItemId.RubyPickaxe, out float rubyT, out _);
            Check(ironOk && rubyOk && Mathf.Abs(ironT - 1.5f / 1.2f) < 0.01f && rubyT < ironT && rubyT > ironT * 0.7f,
                  "iron pickaxe 20% slower than it was (" + ironT.ToString("0.00") + " s on soft stone), ruby a little faster (" + rubyT.ToString("0.00") + " s)");
            {
                var d = new System.Collections.Generic.List<ItemStack>();
                Mining.Drops(BlockType.RubyOre, 1, 400, 1, d);
                Check(d.Count == 1 && d[0].id == (ushort)ItemId.Ruby && d[0].count == 1 && Recipes.SmeltFor((ushort)ItemId.Ruby) == null &&
                      !Mining.BreakTime(BlockType.RubyOre, 0, out _, out _), "ruby ore needs a pickaxe and drops one ruby (no smelting)");
                Check(Recipes.Match(Grid(3, ItemId.Ruby, ItemId.Ruby, ItemId.Ruby, null, ItemId.Stick, null, null, ItemId.Stick, null), 3)?.Output == (ushort)ItemId.RubyPickaxe &&
                      Recipes.Match(Grid(3, null, ItemId.Ruby, null, null, ItemId.Ruby, null, null, ItemId.Stick, null), 3)?.Output == (ushort)ItemId.RubySword &&
                      Combat.WeaponDamage((ushort)ItemId.RubySword) > Combat.WeaponDamage((ushort)ItemId.IronSword), "ruby pickaxe and sword recipes; the ruby sword beats iron");
            }

            // World: ores, pebbles and rubber trees in a 220 x 220 area around the middle.
            var gen = world.Generator;
            int cm = WorldSettings.ChunksPerSide / 2, Sz = WorldSettings.ChunkSize;
            int[] oreCount = new int[256];
            int oreOutsideSoft = 0, deepOnlyWrong = 0, flint = 0, ironPebbles = 0, rubber = 0, richCount = 0, bushes = 0, sticks = 0, upperTin = 0, ruby = 0, grassTops = 0;
            for (int ccz = cm - 5; ccz <= cm + 5; ccz++)
                for (int ccx = cm - 5; ccx <= cm + 5; ccx++)
                {
                    var ch = world.GetChunk(ccx, ccz);
                    for (int z = 0; z < Sz; z++)
                        for (int x = 0; x < Sz; x++)
                        {
                            int ci = x + z * Sz;
                            for (int y = 1; y < WorldSettings.Height - 1; y++)
                            {
                                var b = (BlockType)ch.Blocks[Chunk.Index(x, y, z)];
                                if (b == BlockType.BerryBush) bushes++;
                                else if (b == BlockType.LooseStick) sticks++;
                                if (b == BlockType.FlintPebble) flint++;
                                else if (b == BlockType.IronPebble) ironPebbles++;
                                if (b == BlockType.Grass) grassTops++;
                                else if (b == BlockType.RubberLog) rubber++;
                                if (!BlockInfo.IsOre(b)) continue;
                                if (BlockInfo.IsRichOre(b)) richCount++;
                                b = BlockInfo.BaseOre(b);
                                oreCount[(int)b]++;
                                // Tier 1 ores stay in the soft stone, tier 2 ores (Nature/OreSettings.cs) in the regular stone, tier 3 ores in the hard stone.
                                if (Titanium.IsOre(b) ? y >= ch.HardTop[ci] : BlockInfo.IsTier2Rock(b) ? y >= ch.SoftBottom[ci] || y < ch.HardTop[ci] : y < ch.SoftBottom[ci]) oreOutsideSoft++;
                                if (b == BlockType.CobaltineOre && y > ch.SoftBottom[ci] + (ch.GroundAt(x, z) - 3 - ch.SoftBottom[ci]) / 2) deepOnlyWrong++;
                                if (b == BlockType.TinOre && y >= 440) upperTin++;
                                if (b == BlockType.RubyOre) ruby++;
                            }
                        }
                }
            Check(oreCount[(int)BlockType.CoalOre] > 0 && oreCount[(int)BlockType.IronOre] > 0 && oreCount[(int)BlockType.CopperOre] > 0 && oreCount[(int)BlockType.TinOre] > 0,
                  "coal, iron, copper and tin in the soft stone (coal " + oreCount[(int)BlockType.CoalOre] + ", iron " + oreCount[(int)BlockType.IronOre] +
                  ", copper " + oreCount[(int)BlockType.CopperOre] + ", tin " + oreCount[(int)BlockType.TinOre] + ", cobaltine " + oreCount[(int)BlockType.CobaltineOre] + ")");
            Check(oreCount[(int)BlockType.TitaniumOre] > 0 && oreCount[(int)BlockType.SilverOre] > 0, "titanium and silver in the hard stone (" + oreCount[(int)BlockType.TitaniumOre] + " and " + oreCount[(int)BlockType.SilverOre] + " blocks; zinc, nickel and gold are tier 2: Editor/Tier2Tests.cs; uranium lies in the jungles: DeepDarkTests.cs)");
            Check(oreOutsideSoft == 0, "tier 1 ore only in the soft stone, tier 2 ore only in the regular stone, tier 3 ore only in the hard stone (" + oreOutsideSoft + " outside)");
            Check(deepOnlyWrong == 0, "cobaltine only in the lower soft stone");
            Check(upperTin > 0 && oreCount[(int)BlockType.TinOre] > upperTin, "tin deep down and in the upper soft stone too (" + upperTin + " of " + oreCount[(int)BlockType.TinOre] + " tin blocks above y 440)");
            int allOre = oreCount[(int)BlockType.CoalOre] + oreCount[(int)BlockType.IronOre] + oreCount[(int)BlockType.CopperOre] + oreCount[(int)BlockType.TinOre] + oreCount[(int)BlockType.CobaltineOre];
            Check(richCount > 0 && richCount * 20 < allOre, "rich ore is there but rare (" + richCount + " of " + allOre + " ore blocks)");
            Check(ruby > 0 && ruby * 20 < allOre, "ruby is there but rare (" + ruby + " blocks)");
            // Iron pebbles: 1 in 8000 grass blocks by design; measured against the grass, not the flint (flint was cut by a third in the balance pass).
            Check(flint > 20 && ironPebbles * 3000 < grassTops, "flint on the ground (" + flint + "), iron pebbles very rare (" + ironPebbles + " on " + grassTops + " grass blocks)");
            Check(rubber > 0, "rubber trees grow (" + rubber + " rubber log blocks)");
            Check(bushes > 0 && sticks > 0 && sticks < flint * 2, "berry bushes (" + bushes + ") and a few sticks (" + sticks + ") on the ground");

            // Clay only under water; rubber trees in groups; small trees among the big ones.
            int dryClay = 0, clayBeds = 0, smallTrunks = 0, bigTrunks = 0;
            var clayCols = new System.Collections.Generic.HashSet<Vector2Int>();
            var rubberFeet = new System.Collections.Generic.List<Vector2Int>();
            for (int ccz = cm - 5; ccz <= cm + 5; ccz++)
                for (int ccx = cm - 5; ccx <= cm + 5; ccx++)
                {
                    var ch = world.GetChunk(ccx, ccz);
                    for (int z = 0; z < Sz; z++)
                        for (int x = 0; x < Sz; x++)
                        {
                            int wx = ccx * Sz + x, wz = ccz * Sz + z;
                            var col = gen.Sample(wx, wz);
                            if (ch.Blocks[Chunk.Index(x, col.Ground, z)] == (byte)BlockType.Clay) { if (col.Water < 0) dryClay++; else clayBeds++; clayCols.Add(new Vector2Int(wx, wz)); }
                            int y = col.Ground + 1;
                            var foot = (BlockType)ch.Blocks[Chunk.Index(x, y, z)];
                            if (!BlockInfo.IsLog(foot)) continue;
                            bool wide = world.GetBlock(wx + 1, y + 3, wz) == foot || world.GetBlock(wx - 1, y + 3, wz) == foot ||
                                        world.GetBlock(wx, y + 3, wz + 1) == foot || world.GetBlock(wx, y + 3, wz - 1) == foot;
                            if (world.GetBlock(wx, y + 3, wz) != foot) continue;   // root, not a trunk
                            if (wide) bigTrunks++; else smallTrunks++;
                            if (foot == BlockType.RubberLog && !wide) rubberFeet.Add(new Vector2Int(wx, wz));
                            else if (foot == BlockType.RubberLog && world.GetBlock(wx - 1, y + 3, wz) != foot && world.GetBlock(wx, y + 3, wz - 1) != foot) rubberFeet.Add(new Vector2Int(wx, wz));
                        }
                }
            Check(dryClay == 0 && clayBeds > 0, "clay only under water (" + clayBeds + " clay bed blocks, " + dryClay + " on dry land)");
            {
                // Oliver: no more than 8 clay at one spot. Spots are one block deep, so count joined columns.
                int biggest = 0;
                var seen = new System.Collections.Generic.HashSet<Vector2Int>();
                foreach (var start in clayCols)
                {
                    if (!seen.Add(start)) continue;
                    var todo = new System.Collections.Generic.Stack<Vector2Int>();
                    todo.Push(start);
                    int n = 0;
                    while (todo.Count > 0)
                    {
                        var q = todo.Pop(); n++;
                        foreach (var dd in new[] { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down })
                            if (clayCols.Contains(q + dd) && seen.Add(q + dd)) todo.Push(q + dd);
                    }
                    biggest = Mathf.Max(biggest, n);
                }
                int deep = 0;
                foreach (var q in clayCols) if (world.GetBlock(q.x, gen.Sample(q.x, q.y).Ground - 1, q.y) == BlockType.Clay) deep++;
                Check(biggest > 0 && biggest <= 8 && deep == 0, "clay comes in small spots of at most 8 blocks (biggest " + biggest + ", " + clayCols.Count + " clay blocks)");
            }
            Check(smallTrunks > 0 && bigTrunks > 0, "small and big trees (" + smallTrunks + " small trunks, " + bigTrunks + " big trunk blocks)");
            int lonely = 0;
            foreach (var a in rubberFeet)
            {
                int near = 0;
                foreach (var b in rubberFeet) if (a != b && (a - b).sqrMagnitude <= 28 * 28) near++;
                if (near < 1) lonely++;
            }
            Check(rubberFeet.Count >= 3 && lonely == 0, "rubber trees grow in groups, never alone (" + rubberFeet.Count + " rubber trees, " + lonely + " alone)");

            // Ore you can see from inside the caves (Minecraft style).
            int wallOre = 0;
            for (int ccz = cm - 5; ccz <= cm + 5; ccz++)
                for (int ccx = cm - 5; ccx <= cm + 5; ccx++)
                {
                    var ch = world.GetChunk(ccx, ccz);
                    for (int y = 2; y < WorldSettings.Height - 2; y++)
                    {
                        if (!ch.Open[y]) continue;
                        for (int z = 1; z < Sz - 1; z++)
                            for (int x = 1; x < Sz - 1; x++)
                            {
                                if (!BlockInfo.IsOre((BlockType)ch.Blocks[Chunk.Index(x, y, z)])) continue;
                                if (ch.Blocks[Chunk.Index(x + 1, y, z)] == 0 || ch.Blocks[Chunk.Index(x - 1, y, z)] == 0 ||
                                    ch.Blocks[Chunk.Index(x, y + 1, z)] == 0 || ch.Blocks[Chunk.Index(x, y - 1, z)] == 0 ||
                                    ch.Blocks[Chunk.Index(x, y, z + 1)] == 0 || ch.Blocks[Chunk.Index(x, y, z - 1)] == 0) wallOre++;
                            }
                    }
                }
            Check(wallOre > 300, "ore shows in cave walls (" + wallOre + " ore blocks touching cave air)");
            Check(Recipes.SmeltFor((ushort)ItemId.RawRubber)?.Output == (ushort)ItemId.Rubber, "raw rubber smelts into rubber");

            // Machines: a clay kiln, and a generator -> copper wire -> electric furnace + battery box network.
            var mgo = new GameObject("SelfTestMachines");
            var machines = mgo.AddComponent<Machines>();
            int bx = WorldSettings.SizeBlocks / 2 + 40, bz = WorldSettings.SizeBlocks / 2 + 40, by = WorldSettings.Height - 20;
            world.SetBlock(bx, by, bz, BlockType.ClayKiln);
            var kiln = machines.Get(new Vector3Int(bx, by, bz));
            kiln.Slots[0] = ItemStack.Of(ItemId.IronPebble, 2);
            kiln.Slots[1] = ItemStack.Of(BlockType.Log, 1);
            for (int i = 0; i < 230; i++) machines.Step(0.1f);
            Check(kiln.Slots[2].id == (ushort)ItemId.IronIngot && kiln.Slots[2].count == 2, "the clay kiln smelts iron pebbles into iron with a log for fuel");
            kiln.Slots[0] = ItemStack.Of(BlockType.Glass, 1); kiln.Slots[1] = ItemStack.Of(BlockType.Log, 1); kiln.Slots[2] = default; kiln.Fuel = 0f;
            for (int i = 0; i < 300; i++) machines.Step(0.1f);
            Check(kiln.Slots[2].IsEmpty && kiln.Slots[0].count == 1, "the clay kiln can't make silicon wafers");

            world.SetBlock(bx + 2, by, bz, BlockType.Generator);
            world.SetBlock(bx + 3, by, bz, BlockType.CopperWire);
            world.SetBlock(bx + 4, by, bz, BlockType.CopperWire);
            world.SetBlock(bx + 5, by, bz, BlockType.ElectricFurnace);
            world.SetBlock(bx + 4, by, bz + 1, BlockType.BatteryBox);
            var genE = machines.Get(new Vector3Int(bx + 2, by, bz));
            var furnace = machines.Get(new Vector3Int(bx + 5, by, bz));
            var battery = machines.Get(new Vector3Int(bx + 4, by, bz + 1));
            genE.Slots[0] = ItemStack.Of(ItemId.Coal, 1);
            furnace.Slots[0] = ItemStack.Of(ItemId.CopperOreChunk, 3);
            for (int i = 0; i < 350; i++) machines.Step(0.1f);
            Check(furnace.Slots[1].id == (ushort)ItemId.CopperIngot && furnace.Slots[1].count == 3, "generator + copper wire runs the electric furnace (3 copper ingots in 35 s)");
            Check(battery.Energy > 1f && battery.Net != null && battery.Net == furnace.Net,
                  "spare generator power charges the battery box (" + battery.Energy.ToString("0.0") + " Wh)");
            Check(furnace.Net != null && Mathf.Approximately(furnace.Net.CapacityW, Machines.WireW), "plain copper wire limits the network to 4000 W");
            var basic = (ushort)ItemId.BasicDrill;
            var industrial = (ushort)ItemId.IndustrialDrill;
            Check(Mining.BreakTime(BlockType.SoftStone, basic, out float basicTime, out _) &&
                  !Mining.BreakTime(BlockType.Stone, basic, out _, out _) &&
                  Mining.BreakTime(BlockType.Stone, industrial, out _, out _) &&
                  Mining.BreakTime(BlockType.SoftStone, industrial, out float fastTime, out _) && fastTime < basicTime &&
                  !Mining.BreakTime(BlockType.HardStone, industrial, out _, out _), "powered drills respect stone tiers");
            battery.Slots[0] = ItemStack.Of(industrial);
            float oldEnergy = battery.Energy;
            genE.Fuel = 0f;
            machines.Step(1f);
            Check(Mathf.Approximately(battery.Slots[0].ChargeWh, 0.5f) && Mathf.Approximately(battery.Energy, oldEnergy - 0.5f),
                  "Battery Box transfers stored Wh to drill");
            battery.Slots[0] = default;
            var counts = new int[4];
            for (int roll = 0; roll < 100; roll++) counts[(int)WeatherSystem.WeatherForRoll(roll)]++;
            Check(counts[(int)WeatherSystem.Kind.Rain] == WeatherSystem.RainPercent &&
                  counts[(int)WeatherSystem.Kind.Storm] == WeatherSystem.StormPercent &&
                  counts[(int)WeatherSystem.Kind.Fog] == WeatherSystem.FogPercent &&
                  counts[(int)WeatherSystem.Kind.Clear] > 50, "weather rolls follow the settings and favour clear skies");

            // Tree tap on a rubber log: 3 raw rubber once per game day, one tap per tree, a tree is drained after 18 collections.
            world.SetBlock(bx, by + 6, bz, BlockType.RubberLog);
            world.SetBlock(bx, by + 7, bz, BlockType.RubberLog);
            world.SetBlock(bx + 1, by + 6, bz, BlockType.TreeTapBlock);
            var tapPos = new Vector3Int(bx + 1, by + 6, bz);
            var tap = machines.Get(tapPos);
            int dayTicks = Mathf.RoundToInt(DayNightCycle.DaySeconds * 10f);
            Check(dayTicks > 100 && machines.TapDaySeconds == DayNightCycle.DaySeconds &&
                  machines.BerryRegrowSeconds == DayNightCycle.DaySeconds, "taps and berries use the sky day length");
            for (int i = 0; i < dayTicks - 100; i++) machines.Step(0.1f);
            Check(tap != null && tap.Slots[0].IsEmpty, "a tree tap gives nothing before a whole day has passed");
            for (int i = 0; i < 200; i++) machines.Step(0.1f);
            Check(tap.Slots[0].id == (ushort)ItemId.RawRubber && tap.Slots[0].count == Machines.TapBatch, "a tree tap on a rubber log gives " + Machines.TapBatch + " raw rubber after a day");
            Check(RubberTrees.HasTap(world, new Vector3Int(bx, by + 7, bz)), "a tree that has a tap is recognised from any of its logs (one tap per tree)");
            for (int i = 0; i < 17; i++) machines.RegisterCollect(tapPos);
            Check(!machines.IsDrained(tapPos), "a rubber tree is not drained after 17 collections");
            Check(machines.RegisterCollect(tapPos) == 0 && machines.IsDrained(tapPos), "a rubber tree is drained after 18 collections");
            tap.Slots[0] = default;
            for (int i = 0; i < dayTicks + 500; i++) machines.Step(0.1f);
            Check(tap.Slots[0].IsEmpty, "a drained rubber tree gives no more rubber");
            var saved = machines.Export();
            machines.Import(saved);
            Check(machines.IsDrained(tapPos), "the drained state survives saving and loading");
            Check(Recipes.SmeltFor((ushort)BlockType.RubberLog)?.Output == (ushort)ItemId.Rubber && Recipes.SmeltFor((ushort)BlockType.RubberLog).Heat == 1f, "a rubber log smelts into 1 rubber at iron's heat cost");

            // Saplings: average drops per felled tree, and a planted sapling grows into a tree.
            int oakDrops = 0, rubberDrops = 0;
            const int trees = 4000;
            for (int i = 0; i < trees; i++)
            {
                var l = new List<ItemStack>();
                SaplingGrowth.AddDrops(BlockType.Log, false, new Vector3Int(i, 500, i * 7 % 311), l);
                foreach (var s in l) oakDrops += s.count;
                l.Clear();
                SaplingGrowth.AddDrops(BlockType.RubberLog, false, new Vector3Int(i, 500, i * 7 % 311), l);
                foreach (var s in l) rubberDrops += s.count;
            }
            Check(Mathf.Abs(oakDrops / (float)trees - 1.5f) < 0.06f, "an oak or pine tree drops 1.5 saplings on average (" + (oakDrops / (float)trees).ToString("0.00") + ")");
            Check(Mathf.Abs(rubberDrops / (float)trees - 1.2f) < 0.06f, "a rubber tree drops 1.2 saplings on average (" + (rubberDrops / (float)trees).ToString("0.00") + ")");
            int gx = bx + 20, gz = bz + 20, gy = by - 8;
            for (int dz = -1; dz <= 2; dz++) for (int dx = -1; dx <= 2; dx++) world.SetBlock(gx + dx, gy, gz + dz, BlockType.Grass);
            world.SetBlock(gx, gy + 1, gz, BlockType.SaplingRubber);
            Check(machines.Get(new Vector3Int(gx, gy + 1, gz)) != null, "a placed sapling is tracked so it can grow");
            for (int i = 0; i < 4300; i++) machines.Step(0.1f);
            Check(world.GetBlock(gx, gy + 1, gz) == BlockType.RubberLog && world.GetBlock(gx, gy + 3, gz) == BlockType.RubberLog, "a rubber sapling grows into a rubber tree after 7 minutes");
            Check(!BlockInfo.IsSolid(BlockType.TreeTapBlock) && BlockInfo.IsTargetable(BlockType.TreeTapBlock), "a placed tree tap can be clicked but walked through");
            Check(ItemInfo.Name((ushort)BlockType.Grinder) == "Grinder", "the grinder block exists");
            // A picked berry bush grows its berries back after a game day.
            world.SetBlock(gx + 6, gy + 1, gz, BlockType.BerryBushPicked);
            Check(machines.Get(new Vector3Int(gx + 6, gy + 1, gz)) != null, "a picked berry bush is tracked so it can grow back");
            for (int i = 0; i < dayTicks - 100; i++) machines.Step(0.1f);
            bool stillPicked = world.GetBlock(gx + 6, gy + 1, gz) == BlockType.BerryBushPicked;
            for (int i = 0; i < 200; i++) machines.Step(0.1f);
            Check(stillPicked && world.GetBlock(gx + 6, gy + 1, gz) == BlockType.BerryBush, "a picked berry bush grows its berries back after a day");
            Object.DestroyImmediate(mgo);
        }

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
            int verts = c.Meshes.Sum(m => m.vertexCount);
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
            Check(fp == -21526505880843719L, "seed 12345 matches the reference terrain fingerprint (" + fp + ")");   // biomes, 19 Dec 2026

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
            Check(wet != null && wet.Meshes.Any(m => m.subMeshCount == 2 && m.GetIndexCount(1) > 0)
                  && wet.Object.GetComponentInChildren<MeshRenderer>().sharedMaterials.Length == 2,
                  "water chunk has a water submesh and two materials");
            var waterShader = Resources.Load<Shader>("VoxelWater");
            Check(waterShader != null && waterShader.isSupported, "VoxelWater shader loads and is supported");

            GameplayChecks(world, Check);
            TransportTests.Run(world, Check);   // item pipes, pumps, fluid pipes and tanks (Editor/TransportTests.cs)

            Object.DestroyImmediate(go);
            Debug.Log(ok ? "[Autonomia] SELFTEST PASSED" : "[Autonomia] SELFTEST FAILED");
            EditorApplication.Exit(ok ? 0 : 1);
        }
    }
}
