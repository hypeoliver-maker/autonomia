using System;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Autonomia.EditorTools
{
    // Windmill, charging tables, the advanced quarry and the gear chain (Oliver, 22 Dec 2026).
    // Run in a closed project with -batchmode -nographics -executeMethod Autonomia.EditorTools.WindChargeTests.Run
    public static class WindChargeTests
    {
        static bool ok;

        public static void Run()
        {
            if (!Application.isBatchMode || Application.isPlaying) throw new InvalidOperationException("Batch mode only");
            ok = true;
            var root = new GameObject("Wind and charge test");
            try
            {
                var world = root.AddComponent<VoxelWorld>();
                var machines = root.AddComponent<Machines>();
                // Edit mode does not dispatch Awake for gameplay components.
                typeof(Machines).GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(machines, null);
                world.Init(12345, null);
                Recipe_();
                Windmill(world, machines);
                Charging(world, machines);
                Advanced(world, machines);
            }
            catch (Exception e) { ok = false; Debug.LogException(e); }
            finally { UnityEngine.Object.DestroyImmediate(root); }
            Debug.Log("[WindCharge] FINISHED " + (ok ? "PASSED" : "FAILED"));
            EditorApplication.Exit(ok ? 0 : 1);
        }

        static void Check(bool good, string what)
        {
            if (!good) ok = false;
            Debug.Log("[WindCharge] " + (good ? "ok    " : "FAIL  ") + what);
        }

        static ushort I(ItemId i) => (ushort)i;
        static ushort B(BlockType b) => (ushort)b;

        // ---- recipes -----------------------------------------------------------------------------

        static void Recipe_()
        {
            var made = new[]
            {
                I(ItemId.WoodenGear), I(ItemId.IronGear), I(ItemId.BronzeGear), I(ItemId.GoldGear), I(ItemId.SapphireGear), I(ItemId.WindTurbine),
                B(BlockType.Windmill), B(BlockType.ChargingTable), B(BlockType.IndustrialChargingTable), B(BlockType.AdvancedChargingTable),
                B(BlockType.Quarry), B(BlockType.AdvancedQuarry),
            };
            foreach (var output in made)
            {
                var recipes = Recipes.All.Where(r => r.Output == output).ToList();
                if (recipes.Count != 1) { Check(false, $"{ItemInfo.Name(output)}: {recipes.Count} recipes"); continue; }
                var recipe = recipes[0];
                var grid = new ItemStack[9];
                for (int y = 0; y < recipe.Height; y++)
                    for (int x = 0; x < recipe.Width; x++)
                        if (recipe.Pattern[y][x] != '.') grid[y * 3 + x] = new ItemStack { id = recipe.Key[recipe.Pattern[y][x]], count = 1 };
                var found = Recipes.Match(grid, 3);
                Check(found != null && found.Output == output, ItemInfo.Name(output) + " can be crafted from its own pattern");
            }
            // The gear chain: every gear after the first is made round the one before it.
            var chain = new[] { ItemId.WoodenGear, ItemId.IronGear, ItemId.BronzeGear, ItemId.GoldGear, ItemId.SapphireGear };
            for (int i = 1; i < chain.Length; i++)
                Check(Recipes.All.First(r => r.Output == I(chain[i])).Key.ContainsValue(I(chain[i - 1])), $"{ItemInfo.Name(I(chain[i]))} takes a {ItemInfo.Name(I(chain[i - 1])).ToLowerInvariant()}");
            Check(Uses(BlockType.ChargingTable, B(BlockType.BatteryBox)) && Uses(BlockType.IndustrialChargingTable, B(BlockType.IndustrialBatteryBox)) &&
                  Uses(BlockType.AdvancedChargingTable, B(BlockType.AdvancedIndustrialBatteryBox)), "each charging table is made from its battery box");
            Check(Uses(BlockType.Quarry, I(ItemId.BronzeGear)) && Uses(BlockType.AdvancedQuarry, B(BlockType.Quarry)) && Uses(BlockType.AdvancedQuarry, I(ItemId.VoltiteDrill)),
                "the quarry takes bronze gears, the advanced one a quarry and a Voltite drill");
            foreach (var id in made) Check(ItemInfo.IsBlock(id) || ItemIcons.TryGet(id, out _), ItemInfo.Name(id) + " has an icon");
        }

        static bool Uses(BlockType output, ushort part) => Recipes.All.First(r => r.Output == B(output)).Key.ContainsValue(part);

        // ---- windmill ----------------------------------------------------------------------------

        // Makes the column above the ground empty, so only the test's own blocks are there (without counting as player edits).
        static int Clear(VoxelWorld world, int x, int z)
        {
            var c = world.GetChunk(x / Chunk.S, z / Chunk.S);
            int ground = c.GroundAt(x % Chunk.S, z % Chunk.S);
            for (int y = ground + 1; y < Chunk.H; y++) c.Blocks[Chunk.Index(x % Chunk.S, y, z % Chunk.S)] = (byte)BlockType.Air;
            return ground;
        }

        static void Windmill(VoxelWorld world, Machines machines)
        {
            int x = 4804, z = 4804;
            for (int dx = -2; dx <= 3; dx++) for (int dz = -2; dz <= 3; dz++) Clear(world, x + dx, z + dz);
            int ground = Clear(world, x, z);
            Wind.Tick(300, WeatherSystem.Kind.Storm, 100f);   // a steady strong wind for the whole test
            Check(Wind.Strength > 0.5f, $"the storm blows ({Wind.Strength:0.00})");

            var at = new Vector3Int(x, ground + 1 + WindmillSettings.FullHeight, z);
            world.SetBlock(at.x, at.y, at.z, BlockType.Windmill);
            var mill = machines.Get(at);
            mill.Facing = Vector3Int.forward;
            Check(mill != null && mill.Slots.Length == 1 && Inventory.Accepts(mill, 0, I(ItemId.WindTurbine)) && !Inventory.Accepts(mill, 0, I(ItemId.IronGear)), "one slot, for a turbine only");
            var box = new Vector3Int(x + 1, at.y, z);
            world.SetBlock(box.x, box.y, box.z, BlockType.BatteryBox);
            var battery = machines.Get(box);
            machines.Step(1f);
            Check(mill.PowerW == 0f && battery.Energy == 0f, "no turbine, no power");

            mill.Slots[0] = ItemStack.Of(ItemId.WindTurbine, 1);
            for (int i = 0; i < 100; i++) machines.Step(1f);
            float expect = WindmillSettings.PeakW * Machines.WindShare(Wind.Strength);
            Check(Mathf.Abs(mill.PowerW - expect) < 0.5f, $"at full height it makes {mill.PowerW:0} W (expected {expect:0})");
            Check(Mathf.Abs(battery.Energy - expect * 100f / 3600f) < 0.2f, $"100 s filled the battery with {battery.Energy:0.00} Wh");
            float wear = 100f * expect / WindmillSettings.PeakW;
            Check(Mathf.Abs(mill.Slots[0].wear - wear) <= 1f, $"the turbine wore {mill.Slots[0].wear} s (expected about {wear:0})");
            Check(expect > Machines.PeakSolarW(BlockType.SolarPanel) * 2f, "it is well ahead of a solar panel");

            // Save and load keep the turbine's wear and the site.
            int worn = mill.Slots[0].wear;
            var json = JsonUtility.ToJson(new SaveData { machines = machines.Export() });
            machines.Import(JsonUtility.FromJson<SaveData>(json).machines);
            mill = machines.Get(at); battery = machines.Get(box);
            Check(mill.Slots[0].id == I(ItemId.WindTurbine) && mill.Slots[0].wear == worn && Mathf.Abs(mill.FuelMax - 1f) < 0.001f, "saved and loaded");

            // A full battery and nothing else: no wear.
            battery.Energy = Machines.CapacityWh(battery.Type);
            for (int i = 0; i < 20; i++) machines.Step(1f);
            Check(mill.Slots[0].wear == worn, "with nowhere for the power to go the turbine is spared");

            // It breaks at the end of its life.
            battery.Energy = 0f;
            mill.Slots[0].wear = WindmillSettings.TurbineSeconds - 2;
            for (int i = 0; i < 10; i++) machines.Step(1f);
            Check(mill.Slots[0].IsEmpty && mill.PowerW == 0f, "a used-up turbine breaks and the power stops");
            mill.Slots[0] = ItemStack.Of(ItemId.WindTurbine, 1);

            // Lower down it makes less; blocked it makes nothing.
            Check(Machines.WindmillHeightShare(0) == WindmillSettings.GroundShare && Machines.WindmillHeightShare(8) < 1f &&
                  Machines.WindmillHeightShare(8) > WindmillSettings.GroundShare && Machines.WindmillHeightShare(40) == 1f, "more power the higher, up to the limit");
            world.SetBlock(at.x, at.y, at.z + 1, BlockType.SoftStone);
            for (int i = 0; i < 4; i++) machines.Step(1f);
            Check(mill.PowerW == 0f, "a block in front of the rotor stops it");
            world.SetBlock(at.x, at.y, at.z + 1, BlockType.Air);
            world.SetBlock(at.x, at.y + 5, at.z, BlockType.SoftStone);
            for (int i = 0; i < 4; i++) machines.Step(1f);
            Check(mill.PowerW == 0f, "a roof stops it");
            world.SetBlock(at.x, at.y + 5, at.z, BlockType.Air);
            for (int i = 0; i < 4; i++) machines.Step(1f);
            Check(mill.PowerW > 0f, "and it turns again when both are gone");
            Check(Machines.WindmillBlocked(world, new Vector3Int(9000, 500, 9000), Vector3Int.forward) != null, "no wind on the moon");
            Check(Machines.IsProducer(BlockType.Windmill) && Machines.IsPowerBlock(BlockType.Windmill), "the grid monitor counts it as a maker");
        }

        // ---- charging tables ---------------------------------------------------------------------

        static void Charging(VoxelWorld world, Machines machines)
        {
            var tiers = new[]
            {
                (BlockType.ChargingTable, BlockType.BatteryBox), (BlockType.IndustrialChargingTable, BlockType.IndustrialBatteryBox),
                (BlockType.AdvancedChargingTable, BlockType.AdvancedIndustrialBatteryBox),
            };
            int x = 4900;
            float last = 0f;
            foreach (var (table, box) in tiers)
            {
                var at = new Vector3Int(x += 8, Chunk.H - 20, 4900);
                world.SetBlock(at.x, at.y, at.z, table);
                var e = machines.Get(at);
                Check(e != null && Machines.IsBattery(table) && Machines.CapacityWh(table) == Machines.CapacityWh(box) && Machines.RateW(table) == Machines.RateW(box),
                    $"{ItemInfo.Name(B(table))} stores {Machines.CapacityWh(table):0} Wh, like its battery box");
                e.Energy = Machines.CapacityWh(table);
                e.Slots[0] = ItemStack.Of(ItemId.IndustrialDrill, 1);
                Check(Inventory.Accepts(e, 0, I(ItemId.IndustrialDrill)) && !Inventory.Accepts(e, 0, I(ItemId.IronGear)), "its slot takes powered tools only");
                float before = e.Energy;
                for (int i = 0; i < 10; i++) machines.Step(.1f);
                float got = e.Slots[0].ChargeWh, rate = Machines.ChargeWhPerSecond(table);
                float want = Mathf.Min(rate, ItemInfo.CapacityWh(I(ItemId.IndustrialDrill)));
                Check(Mathf.Abs(got - want) < 0.05f && rate > last, $"one second puts {got:0.0} Wh into the drill (a battery box: 0.5)");
                Check(Mathf.Abs(before - e.Energy - got) < 0.01f, "exactly that much leaves the table");
                last = rate;

                // Standing on it: the bag and the worn pack, at the same speed, out of the same store.
                var worn = new ItemStack[Armor.SlotCount];
                worn[(int)EquipSlot.Pack] = ItemStack.Of(ItemId.BatteryPack, 1);
                var bag = new ItemStack[36];
                bag[3] = ItemStack.Of(ItemId.BasicDrill, 1);
                bag[4] = ItemStack.Of(ItemId.IronGear, 5);
                e.Energy = Machines.CapacityWh(table);
                before = e.Energy;
                Machines.ChargeCarried(e, worn, bag, rate);
                float carried = worn[(int)EquipSlot.Pack].ChargeWh + bag[3].ChargeWh;
                Check(carried > 0f && Mathf.Abs(carried - Mathf.Min(rate, ItemInfo.CapacityWh(worn[(int)EquipSlot.Pack].id) + ItemInfo.CapacityWh(bag[3].id))) < 0.05f &&
                      Mathf.Abs(before - e.Energy - carried) < 0.01f && bag[4].count == 5 && bag[4].wear == 0, $"standing: {carried:0.0} Wh into the pack and the bag");
                Check(Machines.StandsOn(new Vector3(at.x + .5f, at.y + 1f, at.z + .5f), at) && !Machines.StandsOn(new Vector3(at.x + 2.5f, at.y + 1f, at.z + .5f), at) &&
                      !Machines.StandsOn(new Vector3(at.x + .5f, at.y + 3f, at.z + .5f), at), "only somebody on top of it counts");
                e.Energy = 0f; e.Slots[0] = ItemStack.Of(ItemId.IndustrialDrill, 1);
                machines.Step(1f);
                Check(e.Slots[0].ChargeWh == 0f, "an empty table charges nothing");
            }
        }

        // ---- the advanced quarry -----------------------------------------------------------------

        static void Advanced(VoxelWorld world, Machines machines)
        {
            Check(Quarry.Allowed(BlockType.Stone, Quarry.AdvancedTier) && Quarry.Allowed(BlockType.GoldOre, Quarry.AdvancedTier) && Quarry.Allowed(BlockType.SapphireOre, Quarry.AdvancedTier) &&
                  Quarry.Allowed(BlockType.BauxiteOre, Quarry.AdvancedTier) && Quarry.Allowed(BlockType.IronOreT2, Quarry.AdvancedTier) && Quarry.Allowed(BlockType.SoftStone, Quarry.AdvancedTier),
                  "stone and the tier 2 ores are taken");
            Check(!Quarry.Allowed(BlockType.HardStone, Quarry.AdvancedTier) && !Quarry.Allowed(BlockType.Voltite, Quarry.AdvancedTier) && !Quarry.Allowed(BlockType.UraniumOre, Quarry.AdvancedTier) &&
                  !Quarry.Allowed(BlockType.Stone) && !Quarry.Allowed(BlockType.GoldOre), "hard stone, Voltite and uranium are not, and the first quarry is as it was");

            var origin = new Vector3Int(5219, Chunk.H - 12, 5219);
            world.SetBlock(origin.x, origin.y, origin.z, BlockType.AdvancedQuarry);
            var e = machines.Get(origin);
            var q = e.Quarry = Quarry.Survey(world, origin, Vector3Int.forward, BlockType.AdvancedQuarry);
            Check(q.Span == 32 && q.Count == 1024 && e.Slots.Length == 27, "32 x 32, 27 output slots");
            Check(!Quarry.ValidSite(origin + Vector3Int.right * 20, Vector3Int.forward), "another quarry cannot overlap it");

            var contents = new[] { BlockType.Stone, BlockType.GoldOre, BlockType.BauxiteOre, BlockType.SapphireOre, BlockType.CoalOreT2, BlockType.OilStone, BlockType.SoftStone };
            int expected = 0;
            var below = new Vector3Int[q.Count];
            for (int i = 0; i < q.Count; i++)
            {
                var p = q.Cell(i);
                var c = world.GetChunk(p.x / Chunk.S, p.z / Chunk.S);
                int lx = p.x % Chunk.S, lz = p.z % Chunk.S, floor = c.HardTop[lx + lz * Chunk.S];
                for (int y = floor - 1; y < Chunk.H; y++)
                    c.Blocks[Chunk.Index(lx, y, lz)] = (byte)(y == floor - 1 ? BlockType.HardStone : y < floor + 2 ? contents[(i + y - floor) % contents.Length] : BlockType.Air);
                below[i] = new Vector3Int(p.x, floor - 1, p.z);
                expected += 2;
            }
            // Three special columns: a lake, something a player built, a tree standing on the ground.
            var water = q.Cell(5); var built = q.Cell(40); var tree = q.Cell(77);
            int Top(Vector3Int p) => world.GetChunk(p.x / Chunk.S, p.z / Chunk.S).HardTop[p.x % Chunk.S + p.z % Chunk.S * Chunk.S] + 2;
            void Raw(Vector3Int p, int y, BlockType b) => world.GetChunk(p.x / Chunk.S, p.z / Chunk.S).Blocks[Chunk.Index(p.x % Chunk.S, y, p.z % Chunk.S)] = (byte)b;
            Raw(water, Top(water), BlockType.Water);
            world.SetBlock(built.x, Top(built), built.z, BlockType.Planks);
            Raw(tree, Top(tree), BlockType.Log);
            Raw(tree, Top(tree) + 1, BlockType.Leaves);
            expected -= 4;

            q = e.Quarry = Quarry.Survey(world, origin, Vector3Int.forward, BlockType.AdvancedQuarry);
            q.Started = true;
            var power = origin + Vector3Int.back;
            world.SetBlock(power.x, power.y, power.z, BlockType.AdvancedIndustrialBatteryBox);
            var battery = machines.Get(power);
            battery.Energy = Machines.CapacityWh(battery.Type);
            for (int i = 0; i < 2000 && q.Status != "Running"; i++) machines.Step(.2f);   // the air above is surveyed first, a layer a tick
            Check(q.Status == "Running" && Mathf.Abs(e.PowerWantW - Quarry.AdvancedWatts) < 1f, $"it runs on {e.PowerWantW:0} W ({q.Status})");
            var json = JsonUtility.ToJson(new SaveData { machines = machines.Export() });
            machines.Import(JsonUtility.FromJson<SaveData>(json).machines);
            e = machines.Get(origin); battery = machines.Get(power);
            Check(e.Quarry != null && e.Quarry.Advanced && e.Quarry.Span == 32 && e.Quarry.Stroke > 0f, "saved and loaded in mid stroke");
            q = e.Quarry;

            int items = 0, steps = 0;
            for (; steps < 8000 && !q.Complete; steps++)
            {
                battery.Energy = Machines.CapacityWh(battery.Type);
                machines.Step(.4f);
                for (int i = 0; i < e.Slots.Length; i++) { items += e.Slots[i].count; e.Slots[i] = default; }
            }
            Check(q.Complete, $"finished after {steps} strokes ({q.Status})");
            Check(q.Mined == expected && items >= q.Mined, $"mined {q.Mined} of {expected}, {items} items");
            Check(q.Skipped == 2, $"left {q.Skipped} columns alone (water, a build)");
            // Its pipe output keeps up with its digging (2.5 blocks a second).
            var pipe = origin + Vector3Int.right;   // straight into a pipe: the quarry sends by itself, without a pump
            world.SetBlock(pipe.x, pipe.y, pipe.z, BlockType.TransportPipe);
            world.SetBlock(pipe.x + 1, pipe.y, pipe.z, BlockType.GoldCrate);
            e.Slots[0] = ItemStack.Of(BlockType.Stone, 64);
            for (int i = 0; i < 100; i++) machines.Step(.1f);
            Check(64 - e.Slots[0].count >= 30, $"ten seconds send {64 - e.Slots[0].count} items into the pipe");
            Check(world.GetBlock(water.x, Top(water), water.z) == BlockType.Water && world.GetBlock(water.x, Top(water) - 1, water.z) != BlockType.Air, "nothing under the water is taken");
            Check(world.GetBlock(built.x, Top(built), built.z) == BlockType.Planks && world.GetBlock(built.x, Top(built) - 1, built.z) != BlockType.Air, "nothing under a build is taken");
            Check(world.GetBlock(tree.x, Top(tree) - 2, tree.z) == BlockType.Air && world.GetBlock(tree.x, Top(tree), tree.z) == BlockType.Log, "it digs under a tree and leaves the trunk");
            Check(below.All(p => world.GetBlock(p.x, p.y, p.z) == BlockType.HardStone), "the hard stone is untouched");
        }
    }
}
