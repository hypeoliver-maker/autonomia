using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Autonomia.EditorTools
{
    /// <summary>
    /// The farming update (Oliver, 21 Dec 2026), measured: crop blocks and items, recipes, growth, wild crops per biome, and
    /// the three automatic farming blocks with their locked seed store, pumps and power. Expected numbers come from
    /// Farming/FarmSettings.cs, like the game's. The game test with a real player is Farming/FarmGameTest.cs (-farmtest).
    /// Run with the editor closed: -batchmode -nographics -executeMethod Autonomia.EditorTools.FarmingTests.Run
    /// </summary>
    public static class FarmingTests
    {
        static VoxelWorld world;
        static Machines machines;
        static int site;
        static readonly StringBuilder report = new StringBuilder();
        static int passed, failed;

        public static void Run()
        {
            if (!Application.isBatchMode || Application.isPlaying) throw new InvalidOperationException("Batch mode only");
            var root = new GameObject("Farming test");
            bool ok = false;
            try
            {
                world = root.AddComponent<VoxelWorld>();
                machines = root.AddComponent<Machines>();
                typeof(Machines).GetMethod("Awake", System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic).Invoke(machines, null);
                world.Init(12345, null);
                passed = failed = site = 0;
                report.Clear();
                Definitions();
                RecipesWork();
                Meshes();
                Growth();
                LosingGround();
                for (int t = 0; t < 3; t++) Farm((BlockType)((int)BlockType.AutoFarm + t));
                WildAndReach();
                EmptySoil();
                OutputFull();
                LockedSeeds();
                Pumps();
                Power();
                Saving();
                Wild();
                ok = failed == 0;
                Debug.Log("[FarmingTests] " + passed + " passed, " + failed + " failed\n" + report);
                Debug.Log(ok ? "[FarmingTests] PASSED" : "[FarmingTests] FAILED");
            }
            catch (Exception ex) { Debug.LogError("[FarmingTests] crashed: " + ex + "\n" + report); }
            finally { UnityEngine.Object.DestroyImmediate(root); }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        static void Check(bool ok, string name, string measured = "")
        {
            if (ok) passed++; else failed++;
            report.Append(ok ? "  PASS  " : "  FAIL  ").Append(name).Append(measured.Length > 0 ? "   [" + measured + "]" : "").Append('\n');
        }

        static readonly CropKind[] Kinds = (CropKind[])Enum.GetValues(typeof(CropKind));

        // Each test gets its own field high in the sky: 27 blocks apart, so no farm reaches into the next one.
        static Vector3Int NextSite()
        {
            int i = site++;
            var p = new Vector3Int(4900 + (i % 5) * 34, Chunk.H - 14, 4900 + (i / 5) * 34);
            return p;
        }

        static BlockEntity Put(Vector3Int p, BlockType b)
        {
            world.SetBlock(p.x, p.y, p.z, b);
            return Machines.IsEntityBlock(b) ? machines.Get(p) : null;
        }

        static BlockType At(Vector3Int p) => world.GetBlock(p.x, p.y, p.z);
        static void Step(float seconds, float dt = 0.1f) { for (float t = 0f; t < seconds - 0.0001f; t += dt) machines.Step(dt); }

        static int CountOf(BlockEntity e, ushort id, int from, int to)
        {
            int n = 0;
            for (int i = from; i < to; i++) if (e.Slots[i].id == id) n += e.Slots[i].count;
            return n;
        }
        static int Out(BlockEntity e, ItemId id) => CountOf(e, (ushort)id, Machines.SeedSlots, e.Slots.Length);

        // A machine with a full advanced battery below it: enough for every test.
        static BlockEntity Powered(Vector3Int p, BlockType type)
        {
            var battery = Put(p + Vector3Int.down, BlockType.AdvancedIndustrialBatteryBox);
            battery.Energy = Machines.CapacityWh(battery.Type);
            return Put(p, type);
        }

        // ---- ids, names, pictures ---------------------------------------------------------------------------

        static void Definitions()
        {
            bool names = true, tiles = true, icons = true, rules = true;
            for (int k = 0; k < Crops.Kinds; k++)
                for (int st = 1; st <= 3; st++)
                {
                    var b = Crops.Block(Kinds[k], st);
                    names &= b.ToString() == Kinds[k].ToString() + st && Crops.Kind(b) == Kinds[k] && Crops.Stage(b) == st && ItemInfo.Name((ushort)b).StartsWith(Crops.Name(Kinds[k]));
                    tiles &= BlockInfo.Tile(b, 0) == BlockInfo.CropTileStart + k;
                    icons &= ItemIcons.TryGet((ushort)b, out _);
                    rules &= BlockInfo.IsPlant(b) && BlockInfo.IsTargetable(b) && !BlockInfo.IsSolid(b) && !BlockInfo.IsOpaque(b) &&
                             Crops.IsRipe(b) == (st == 3) && Machines.IsEntityBlock(b) == (st < 3) && Mining.BreakTime(b, 0, out float s, out _) && s < 0.2f;
                }
            Check(names, "15 crop blocks, 5 crops in 3 stages, with the right names");
            Check(tiles, "each crop has its own sheet of materials", "tiles " + BlockInfo.CropTileStart + " to " + (BlockInfo.CropTileStart + 4) + " of " + BlockInfo.TileCount);
            Check(icons, "every crop block has an icon");
            Check(rules, "you walk through crops, can point at them and pick them at once");
            Check((int)BlockType.TilledSoil == 138 && (int)BlockType.Beetroot1 == 139 && (int)BlockType.AutoFarm == 154 && (int)BlockType.AdvancedAutoFarm == 156 &&
                  (int)ItemId.Hoe == 392 && (int)ItemId.Beetroot == 393 && (int)ItemId.WheatSeeds == 402, "the saved ids are the reserved ones (blocks 138-156, items 392-402)");
            string farm = "";
            foreach (var b in new[] { BlockType.AutoFarm, BlockType.IndustrialAutoFarm, BlockType.AdvancedAutoFarm }) farm += ItemInfo.Name((ushort)b) + ", ";
            Check(farm == "Automatic farming block, Industrial automatic farming block, Tier 3 automatic farming block, ", "the three farming blocks have Oliver's names", farm);
            bool items = true;
            foreach (var k in Kinds)
                items &= ItemIcons.TryGet((ushort)Crops.Produce(k), out _) && ItemIcons.TryGet((ushort)Crops.Seed(k), out _) &&
                         Crops.KindOf((ushort)Crops.Produce(k)) == k && Crops.KindOf((ushort)Crops.Seed(k)) == k &&
                         Crops.IsSeed((ushort)Crops.Seed(k)) && !Crops.IsSeed((ushort)Crops.Produce(k)) && ItemInfo.MaxStackOf((ushort)Crops.Seed(k)) == 64;
            Check(items && ItemIcons.TryGet((ushort)ItemId.Hoe, out _), "every crop and seed item and the hoe has an icon and stacks");
            Check(ItemInfo.Food((ushort)ItemId.Beetroot) > 0 && ItemInfo.Food((ushort)ItemId.Kale) > 0 && ItemInfo.Food((ushort)ItemId.Onion) > 0 &&
                  ItemInfo.Food((ushort)ItemId.Beans) > 0 && ItemInfo.Food((ushort)ItemId.Wheat) == 0 && ItemInfo.Food((ushort)ItemId.BeetrootSeeds) == 0, "you can eat the vegetables, not raw wheat or seeds");
            Check(ItemInfo.Durability((ushort)ItemId.Hoe) == FarmSettings.HoeDurability && ItemInfo.MaxStackOf((ushort)ItemId.Hoe) == 1, "the hoe wears out");
            var book = ItemBook.Catalogue();
            bool listed = book.Contains((ushort)ItemId.Hoe) && book.Contains((ushort)BlockType.AutoFarm) && !book.Contains((ushort)BlockType.Beetroot3);
            foreach (var k in Kinds) listed &= book.Contains((ushort)Crops.Produce(k)) && book.Contains((ushort)Crops.Seed(k));
            Check(listed, "the item book lists the crops, seeds, hoe and farming blocks, not the growing stages");
            var drops = new List<ItemStack>();
            bool given = true;
            for (int i = 0; i < 200; i++)
                foreach (var k in Kinds)
                {
                    drops.Clear();
                    Mining.Drops(Crops.Block(k, 3), 0, 0, 0, drops);
                    given &= drops.Count == 2 && drops[0].id == (ushort)Crops.Produce(k) && drops[0].count >= 1 && drops[0].count <= 2 &&
                             drops[1].id == (ushort)Crops.Seed(k) && drops[1].count >= 1 && drops[1].count <= 2;
                    drops.Clear();
                    Mining.Drops(Crops.Block(k, 1), 0, 0, 0, drops);
                    given &= drops.Count == 1 && drops[0].id == (ushort)Crops.Seed(k) && drops[0].count == 1;
                }
            Check(given, "a ripe crop always gives the crop and a seed (1 or 2 of each), a young one its seed back");
            drops.Clear();
            Mining.Drops(BlockType.TilledSoil, 0, 0, 0, drops);
            Check(drops.Count == 1 && drops[0].id == (ushort)BlockType.Dirt, "tilled soil digs up as dirt");
        }

        static void RecipesWork()
        {
            ItemStack[] G(int size, params object[] cells)
            {
                var g = new ItemStack[size * size];
                for (int i = 0; i < cells.Length; i++) if (cells[i] != null) g[i] = ItemStack.Of(cells[i] is ItemId item ? (ushort)item : (ushort)(BlockType)cells[i]);
                return g;
            }
            Check(Recipes.Match(G(2, ItemId.Flint, ItemId.Flint, null, ItemId.Stick), 2)?.Output == (ushort)ItemId.Hoe, "hoe: two flint and a stick in the inventory grid");
            Check(Recipes.Match(G(2, ItemId.Flint, ItemId.Flint, ItemId.Flint, ItemId.Stick), 2)?.Output == (ushort)ItemId.FlintAxe, "the flint axe recipe still makes the axe");
            var P = ItemId.IronPlate; var N = ItemId.IronGear; var A = ItemId.GoldPlate;
            var one = Recipes.Match(G(3, P, ItemId.ElectronicCircuit, P, N, ItemId.MachineCasing, N, P, ItemId.Hoe, P), 3);
            var two = Recipes.Match(G(3, ItemId.BauxitePlate, ItemId.IndustrialCircuit, ItemId.BauxitePlate, ItemId.BauxitePlate, BlockType.AutoFarm, ItemId.Motor, ItemId.BauxitePlate, ItemId.BauxiteCasing, ItemId.BauxitePlate), 3);
            var three = Recipes.Match(G(3, A, ItemId.AdvancedIndustrialCircuit, A, ItemId.DenseGoldCable, BlockType.IndustrialAutoFarm, ItemId.DenseGoldCable, ItemId.Voltite, ItemId.CarbonSupportCasing, ItemId.Voltite), 3);
            Check(one?.Output == (ushort)BlockType.AutoFarm && one.Tier == 1, "automatic farming block: a tier 1 recipe of tier 1 parts");
            Check(two?.Output == (ushort)BlockType.IndustrialAutoFarm && two.Tier == 2, "industrial: a tier 2 recipe around the tier 1 block");
            Check(three?.Output == (ushort)BlockType.AdvancedAutoFarm && three.Tier == 3, "advanced: a tier 3 recipe around the tier 2 block, with Voltite");
            int made = 0;
            foreach (var r in Recipes.All) if (r.Output == (ushort)ItemId.Hoe || Machines.IsAutoFarm((BlockType)r.Output) && ItemInfo.IsBlock(r.Output)) made++;
            Check(made == 4, "one recipe each", made.ToString());
        }

        static void Meshes()
        {
            var o = NextSite();
            int most = 0, least = int.MaxValue;
            bool inside = true;
            foreach (var k in Kinds)
                for (int st = 1; st <= 3; st++)
                {
                    var p = o + new Vector3Int((int)k * 3 % 16, 0, st * 3);
                    Put(p + Vector3Int.down, BlockType.TilledSoil);
                    int cx = p.x / Chunk.S, cz = p.z / Chunk.S;
                    int before = Build(cx, cz).vertexCount;
                    Put(p, Crops.Block(k, st));
                    var mesh = Build(cx, cz);
                    int added = mesh.vertexCount - before;
                    most = Mathf.Max(most, added); least = Mathf.Min(least, added);
                    // nothing of the plant sticks far out of its block, none of it is under the ground
                    var local = new Vector3(p.x - cx * Chunk.S, p.y, p.z - cz * Chunk.S);
                    foreach (var v in mesh.vertices)
                    {
                        var d = v - local;
                        if (d.y < 0.08f || d.y > 1.5f || Mathf.Abs(d.x - 0.5f) > 2f || Mathf.Abs(d.z - 0.5f) > 2f) continue;   // other blocks, the soil's ridges
                        inside &= d.x > -0.2f && d.x < 1.2f && d.z > -0.2f && d.z < 1.2f && d.y <= 1.05f;
                    }
                    Put(p, BlockType.Air);
                }
            Check(least >= 40 && most <= 480, "every stage of every crop is drawn, none is heavy", least + " to " + most + " vertices");
            Check(inside, "crops stay in their own block");
            var soil = o + new Vector3Int(2, -1, 14);
            Put(soil, BlockType.Dirt);
            int plain = Build(soil.x / Chunk.S, soil.z / Chunk.S).vertexCount;
            Put(soil, BlockType.TilledSoil);
            Check(Build(soil.x / Chunk.S, soil.z / Chunk.S).vertexCount > plain, "tilled soil has ridges");
        }

        static Mesh Build(int cx, int cz) => ChunkMesher.Build(world.GetChunk(cx, cz), world);

        // ---- growing ---------------------------------------------------------------------------------------

        static void Growth()
        {
            var o = NextSite();
            float slowest = 0f, fastest = 999f;
            bool all = true, order = true;
            for (int k = 0; k < Crops.Kinds; k++) Put(o + new Vector3Int(k, 0, 0), BlockType.TilledSoil);
            Put(o + new Vector3Int(6, 0, 0), BlockType.Grass);
            Check(!Machines.Plant(world, o + new Vector3Int(6, 0, 0), CropKind.Wheat), "a seed does not go into untilled grass");
            for (int k = 0; k < Crops.Kinds; k++)
            {
                var soil = o + new Vector3Int(k, 0, 0);
                all &= Machines.Plant(world, soil, Kinds[k]) && At(soil + Vector3Int.up) == Crops.Block(Kinds[k], 1) && !Machines.Plant(world, soil, Kinds[k]);
            }
            Check(all, "a seed goes into tilled soil as a sprout, only one to a block");
            var second = new float[Crops.Kinds]; var ripe = new float[Crops.Kinds];
            for (float t = 0.5f; t < 600f; t += 0.5f)
            {
                machines.Step(0.5f);
                for (int k = 0; k < Crops.Kinds; k++)
                {
                    int st = Crops.Stage(At(o + new Vector3Int(k, 1, 0)));
                    if (st == 2 && second[k] == 0f) second[k] = t;
                    if (st == 3 && ripe[k] == 0f) { ripe[k] = t; order &= second[k] > 0f && second[k] < t; }
                }
            }
            string times = "";
            for (int k = 0; k < Crops.Kinds; k++)
            {
                float expect = FarmSettings.GrowSeconds[k], f = ripe[k] / expect;
                slowest = Mathf.Max(slowest, f); fastest = Mathf.Min(fastest, f);
                times += Kinds[k] + " " + ripe[k].ToString("0") + " s, ";
            }
            Check(order && fastest > 0.99f - FarmSettings.GrowSpread && slowest < 1.02f + FarmSettings.GrowSpread, "every crop goes sprout, growing, ripe in its time", times);
            // Time that passes while nobody is near still counts: one long step carries over into the next stage.
            var q = o + new Vector3Int(0, 0, 4);
            Put(q, BlockType.TilledSoil);
            Machines.Plant(world, q, CropKind.Beans);
            machines.Step(FarmSettings.GrowSeconds[(int)CropKind.Beans] * 1.3f);
            machines.Step(0.6f); machines.Step(0.6f);
            Check(Crops.IsRipe(At(q + Vector3Int.up)), "a field catches up after a long time away", At(q + Vector3Int.up).ToString());
            Step(20f, 0.5f);
            Check(Crops.IsRipe(At(q + Vector3Int.up)), "a ripe crop stays ripe");
        }

        static void LosingGround()
        {
            var o = NextSite();
            Put(o, BlockType.TilledSoil);
            Machines.Plant(world, o, CropKind.Kale);
            Put(o, BlockType.Air);
            Check(Crops.IsCrop(At(o + Vector3Int.up)), "digging the soil does not change the crop in the middle of it");
            machines.Step(0.1f);
            Check(At(o + Vector3Int.up) == BlockType.Air, "a crop without ground comes loose");
            Put(o, BlockType.Grass);
            Put(o + Vector3Int.up, BlockType.Onion3);
            Put(o, BlockType.TilledSoil);
            machines.Step(0.1f);
            Check(At(o + Vector3Int.up) == BlockType.Onion3, "tilling is not digging: the crop on top stays");
        }

        // ---- the machines -----------------------------------------------------------------------------------

        // A square field of ripe crops (all five kinds in rows) with the machine in the middle.
        static int Field(Vector3Int o, int r, int stage)
        {
            int n = 0;
            world.BeginBatch();
            for (int x = -r; x <= r; x++)
                for (int z = -r; z <= r; z++)
                {
                    if (x == 0 && z == 0) continue;
                    Put(o + new Vector3Int(x, -1, z), BlockType.TilledSoil);
                    Put(o + new Vector3Int(x, 0, z), Crops.Block(Kinds[(x + 20) % 5], stage));
                    n++;
                }
            world.EndBatch();
            return n;
        }

        static void Farm(BlockType type)
        {
            int tier = Machines.FarmTier(type), r = FarmSettings.Radius[tier];
            string name = ItemInfo.Name((ushort)type);
            var o = NextSite();
            int field = Field(o, r + 1, 3), reach = (2 * r + 1) * (2 * r + 1) - 1;
            // Small outputs fill up: the test takes the harvest out as it goes, like a pump would.
            var e = Powered(o, type);
            Check(e.Slots.Length == 5 + FarmSettings.OutputSlots[tier], name + ": 5 seed slots and its output", e.Slots.Length + " slots");
            int crops = 0, seeds = 0;
            float need = reach * FarmSettings.SecondsPerCrop[tier], t = 0f;
            bool young() { int n = 0; for (int x = -r; x <= r; x++) for (int z = -r; z <= r; z++) if (Crops.Stage(At(o + new Vector3Int(x, 0, z))) != 3 && Crops.IsCrop(At(o + new Vector3Int(x, 0, z)))) n++; return n == reach; }
            float wantsW = 0f;
            for (; t < need * 1.2f + 10f; t += 0.1f)
            {
                machines.Step(0.1f);
                wantsW = Mathf.Max(wantsW, e.PowerW);
                for (int i = 5; i < e.Slots.Length; i++)
                {
                    if (e.Slots[i].IsEmpty) continue;
                    if (Crops.IsSeed(e.Slots[i].id)) seeds += e.Slots[i].count; else crops += e.Slots[i].count;
                    e.Slots[i] = default;
                }
                var battery = machines.Get(o + Vector3Int.down);
                battery.Energy = Machines.CapacityWh(battery.Type);
                if (young()) break;
            }
            int outside = 0;
            for (int x = -r - 1; x <= r + 1; x++)
                for (int z = -r - 1; z <= r + 1; z++)
                    if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) == r + 1 && Crops.IsRipe(At(o + new Vector3Int(x, 0, z)))) outside++;
            Check(young(), name + $": harvested and replanted all {reach} crops of its {2 * r + 1} x {2 * r + 1} field", t.ToString("0") + " s");
            Check(Mathf.Abs(t - need) < need * 0.08f + 3f, name + ": at its speed", $"{t:0} s, {FarmSettings.SecondsPerCrop[tier]} s a crop makes {need:0} s");
            Check(outside == field - reach, name + ": crops outside the radius are left alone", outside + " of " + (field - reach));
            Check(crops >= reach && crops <= 2 * reach, name + ": every harvest is in the output", crops + " crops from " + reach + " plants");
            int store = 0, over = 0;
            for (int i = 0; i < 5; i++) { store += e.Slots[i].count; over = Mathf.Max(over, e.Slots[i].count); if (!e.Slots[i].IsEmpty && e.Slots[i].id != (ushort)Crops.Seed(Kinds[i])) store = -999; }
            Check(store > 0 && over <= FarmSettings.SeedReserve[tier], name + ": it keeps spare seeds, each crop in its own slot, up to its reserve", $"{store} kept (at most {over} of a kind), {seeds} went out");
            Check(Mathf.Abs(wantsW - FarmSettings.Watts[tier]) < 1f, name + ": draws its power while it works", wantsW + " W");
            Step(3f);
            Check(e.PowerWantW == 0f && Machines.StateOf(e) == Machines.FarmState.Waiting && Mathf.RoundToInt(e.FuelMax) == reach, name + ": rests without power use until something is ripe", Machines.StateOf(e) + ", " + e.FuelMax + " crops seen");
        }

        static void WildAndReach()
        {
            var o = NextSite();
            var e = Powered(o, BlockType.AutoFarm);
            int up = FarmSettings.ReachUp[0];
            Put(o + new Vector3Int(2, -1, 2), BlockType.Grass); Put(o + new Vector3Int(2, 0, 2), BlockType.Wheat3);
            Put(o + new Vector3Int(-2, up - 1, 0), BlockType.TilledSoil); Put(o + new Vector3Int(-2, up, 0), BlockType.Onion3);
            Put(o + new Vector3Int(-3, up, 0), BlockType.TilledSoil); Put(o + new Vector3Int(-3, up + 1, 0), BlockType.Onion3);
            Put(o + new Vector3Int(0, 0, 3), BlockType.TilledSoil); Put(o + new Vector3Int(0, 1, 3), BlockType.Kale2);
            Step(12f);
            Check(At(o + new Vector3Int(2, 0, 2)) == BlockType.Air && Out(e, ItemId.Wheat) > 0, "a wild crop in reach is harvested too, nothing is planted in the grass");
            Check(At(o + new Vector3Int(-2, up, 0)) == BlockType.Onion1 && At(o + new Vector3Int(-3, up + 1, 0)) == BlockType.Onion3, "it reaches " + up + " blocks up, not more");
            Check(At(o + new Vector3Int(0, 1, 3)) == BlockType.Kale2, "a growing crop is left to grow");
            int before = CountOf(e, (ushort)ItemId.OnionSeeds, 0, 5) + Out(e, ItemId.OnionSeeds);
            Check(before >= 0 && before <= 1, "replanting uses up one of the harvested seeds", before + " left over");
        }

        static void EmptySoil()
        {
            var o = NextSite();
            var e = Powered(o, BlockType.IndustrialAutoFarm);
            for (int i = 1; i <= 6; i++) Put(o + new Vector3Int(i, -1, 0), BlockType.TilledSoil);
            Step(4f);
            Check(At(o + new Vector3Int(1, 0, 0)) == BlockType.Air && e.PowerWantW == 0f, "without seeds it leaves empty soil and uses no power");
            e.Slots[(int)CropKind.Beans] = ItemStack.Of(ItemId.BeanSeeds, 4);
            Step(12f);
            int planted = 0;
            for (int i = 1; i <= 6; i++) if (At(o + new Vector3Int(i, 0, 0)) == BlockType.Beans1) planted++;
            Check(planted == 4 && e.Slots[(int)CropKind.Beans].IsEmpty, "seeds you put in are planted in empty soil", planted + " planted from 4 seeds");
        }

        static void OutputFull()
        {
            var o = NextSite();
            var e = Powered(o, BlockType.AutoFarm);
            for (int i = 5; i < e.Slots.Length; i++) e.Slots[i] = ItemStack.Of(BlockType.Dirt, 64);
            Put(o + new Vector3Int(1, -1, 0), BlockType.TilledSoil); Put(o + new Vector3Int(1, 0, 0), BlockType.Beetroot3);
            Step(6f);
            Check(At(o + new Vector3Int(1, 0, 0)) == BlockType.Beetroot3 && Machines.StateOf(e) == Machines.FarmState.OutputFull && e.PowerWantW == 0f, "with a full output it stops and leaves the crop on the field", Machines.StateOf(e).ToString());
            e.Slots[8] = default;
            Step(6f);
            Check(At(o + new Vector3Int(1, 0, 0)) == BlockType.Beetroot1 && Out(e, ItemId.Beetroot) > 0, "it goes on as soon as there is room");
        }

        // ---- the locked seeds ----------------------------------------------------------------------------------

        static void LockedSeeds()
        {
            var e = new BlockEntity { Type = BlockType.AutoFarm, Slots = new ItemStack[Machines.FarmSlots(BlockType.AutoFarm)] };
            bool own = true, others = true;
            for (int i = 0; i < e.Slots.Length; i++)
                foreach (var id in ItemBook.Catalogue())
                {
                    bool accepts = Inventory.Accepts(e, i, id);
                    if (i < 5 && id == (ushort)Crops.Seed((CropKind)i)) own &= accepts; else others &= !accepts;
                }
            Check(own && others, "each seed slot takes the seeds of its own crop, and nothing else goes in anywhere");
            var bag = new Inventory();
            e.Slots[0] = ItemStack.Of(ItemId.BeetrootSeeds, 10);
            e.Slots[6] = ItemStack.Of(ItemId.Beetroot, 7);
            bag.QuickMove(e.Slots, 0, e);
            Check(e.Slots[0].count == 10 && bag.CountOf((ushort)ItemId.BeetrootSeeds) == 0, "shift click does not take seeds out");
            bag.QuickMove(e.Slots, 6, e);
            Check(e.Slots[6].IsEmpty && bag.CountOf((ushort)ItemId.Beetroot) == 7, "shift click takes the harvest out");
            bag.Add(ItemStack.Of(ItemId.WheatSeeds, 20)); bag.Add(ItemStack.Of(ItemId.BeetrootSeeds, 5));
            for (int i = 0; i < bag.Slots.Length; i++) if (Crops.IsSeed(bag.Slots[i].id)) bag.QuickMove(bag.Slots, i, e);
            Check(e.Slots[(int)CropKind.Wheat].count == 20 && e.Slots[0].count == 15, "shift click puts seeds into the right slots");
            Check(Route("OutputStart", BlockType.IndustrialMacerator) == 1, "a pump takes the dust out of the industrial macerator too");
            Check(Route("OutputStart", BlockType.AutoFarm) == 5 && Route("OutputStart", BlockType.AdvancedAutoFarm) == 5, "a pump only sees the harvest, never the seeds");
            var seed = ItemStack.Of(ItemId.OnionSeeds);
            Check(Route("Input", e, seed) == (int)CropKind.Onion && Route("Room", e, seed) == FarmSettings.SeedReserve[0] && Route("Input", e, ItemStack.Of(ItemId.Onion)) == -1, "pipes can bring seeds, up to the reserve, and nothing else");
        }

        // PipeRouting is internal to the game code.
        static int Route(string method, params object[] args) =>
            (int)typeof(Machines).Assembly.GetType("Autonomia.PipeRouting").GetMethod(method).Invoke(null, args);

        static void Pumps()
        {
            var o = NextSite();
            var farm = Powered(o, BlockType.AutoFarm);
            var pump = Put(o + Vector3Int.right, BlockType.ItemPump);
            pump.Interval = 0.5f;
            for (int i = 2; i <= 4; i++) Put(o + new Vector3Int(i, 0, 0), BlockType.TransportPipe);
            var crate = Put(o + new Vector3Int(5, 0, 0), BlockType.Crate);
            for (int i = 0; i < 5; i++) farm.Slots[i] = ItemStack.Of(Crops.Seed((CropKind)i), 8);
            farm.Slots[5] = ItemStack.Of(ItemId.Wheat, 6);
            farm.Slots[9] = ItemStack.Of(ItemId.WheatSeeds, 3);
            Step(20f);
            int inCrate = 0;
            foreach (var s in crate.Slots) inCrate += s.count;
            bool kept = true;
            for (int i = 0; i < 5; i++) kept &= farm.Slots[i].count == 8;
            Check(Out(farm, ItemId.Wheat) == 0 && Out(farm, ItemId.WheatSeeds) == 0 && inCrate == 9, "an item pump and pipes carry the harvest into a crate", inCrate + " of 9 items");
            Check(kept, "the pump leaves all locked seeds where they are");
            // Seeds arriving by pipe from a crate.
            var c = o + new Vector3Int(0, 0, 8);
            var farm2 = Powered(c, BlockType.AutoFarm);
            Put(c + new Vector3Int(-1, 0, 0), BlockType.TransportPipe);
            var pump2 = Put(c + new Vector3Int(-2, 0, 0), BlockType.ItemPump);
            pump2.Interval = 0.5f;

            var gen = Put(c + new Vector3Int(-2, 0, 1), BlockType.Generator);
            gen.Slots[0] = ItemStack.Of(ItemId.Coal, 5);
            var from = Put(c + new Vector3Int(-3, 0, 0), BlockType.Crate);
            from.Slots[0] = ItemStack.Of(ItemId.KaleSeeds, 40); from.Slots[1] = ItemStack.Of(BlockType.Dirt, 5);
            Step(30f);
            Check(farm2.Slots[(int)CropKind.Kale].count == FarmSettings.SeedReserve[0] && from.Slots[1].count == 5, "a pump can fill the seed store, up to the reserve", farm2.Slots[(int)CropKind.Kale].count + " seeds");
        }

        static void Power()
        {
            var o = NextSite();
            var e = Put(o, BlockType.AutoFarm);
            Put(o + new Vector3Int(1, -1, 0), BlockType.TilledSoil); Put(o + new Vector3Int(1, 0, 0), BlockType.Kale3);
            Step(10f);
            Check(At(o + new Vector3Int(1, 0, 0)) == BlockType.Kale3 && e.PowerWantW == FarmSettings.Watts[0] && e.PowerW == 0f, "without power it does nothing, and says what it needs", e.PowerWantW + " W wanted");
            var battery = Put(o + Vector3Int.down, BlockType.BatteryBox);
            battery.Energy = 100f;
            float was = battery.Energy;
            Step(FarmSettings.SecondsPerCrop[0] + 0.5f);
            Check(At(o + new Vector3Int(1, 0, 0)) == BlockType.Kale1, "with power it harvests");
            float used = was - battery.Energy, expect = FarmSettings.Watts[0] * FarmSettings.SecondsPerCrop[0] / 3600f;
            Check(Mathf.Abs(used - expect) < expect * 0.15f, "one crop costs its watts for its seconds", $"{used:0.000} Wh, expected {expect:0.000}");
            var grid = machines.BuildGridReport(e, true);
            Check(grid.consumers.Count == 1 && grid.consumers[0].type == (byte)BlockType.AutoFarm, "the grid monitor lists it as a user of power");
        }

        static void Saving()
        {
            var o = NextSite();
            var e = Powered(o, BlockType.IndustrialAutoFarm);
            e.Slots[1] = ItemStack.Of(ItemId.KaleSeeds, 9);
            e.Slots[7] = ItemStack.Of(ItemId.Kale, 33);
            Put(o + new Vector3Int(3, -1, 0), BlockType.TilledSoil);
            Machines.Plant(world, o + new Vector3Int(3, -1, 0), CropKind.Onion);
            Step(40f, 0.5f);
            float grew = machines.Get(o + new Vector3Int(3, 0, 0)).Progress;
            var json = JsonUtility.ToJson(new Wrap { all = machines.Export() });
            machines.Import(JsonUtility.FromJson<Wrap>(json).all);
            var back = machines.Get(o); var crop = machines.Get(o + new Vector3Int(3, 0, 0));
            Check(back.Slots[1].count == 9 && back.Slots[7].count == 33 && back.Slots.Length == e.Slots.Length, "a farming block keeps its seeds and harvest in a save");
            Check(grew > 35f && Mathf.Abs(crop.Progress - grew) < 0.01f && crop.Type == BlockType.Onion1, "a growing crop keeps its age in a save", crop.Progress.ToString("0.0") + " s");
            var contents = machines.TakeContents(o);
            int seeds = 0, kale = 0;
            foreach (var s in contents) { if (s.id == (ushort)ItemId.KaleSeeds) seeds += s.count; if (s.id == (ushort)ItemId.Kale) kale += s.count; }
            Check(seeds == 9 && kale == 33, "breaking the block gives everything back, the locked seeds too");
        }

        [Serializable] class Wrap { public EntitySave[] all; }

        // ---- in the wild ------------------------------------------------------------------------------------------

        static void Wild()
        {
            // The finished chunks (trees, bushes, caves and all) in areas spread over three worlds.
            var plants = new int[Crops.Kinds]; var patches = new int[Crops.Kinds];
            var area = new long[8];
            int wrongBiome = 0, floating = 0, unripe = 0, chunks = 0;
            var first = new Dictionary<int, byte>();
            foreach (int seed in new[] { 12345, 777, 20261221 })
            {
                var g = new WorldGenerator(seed);
                for (int a = 0; a < 24; a++)
                {
                    uint h = Noise.Mix((uint)(seed + a * 977));
                    int ax = 40 + (int)(h % 540u), az = 40 + (int)((h >> 12) % 540u);
                    for (int cz = az; cz < az + 6; cz++)
                        for (int cx = ax; cx < ax + 6; cx++)
                        {
                            if (cx >= WorldSettings.ChunksPerSide || cz >= WorldSettings.ChunksPerSide) continue;
                            var c = new Chunk(cx, cz);
                            g.Fill(c);
                            chunks++;
                            for (int z = 0; z < Chunk.S; z += 4) for (int x = 0; x < Chunk.S; x += 4) area[(int)g.Biomes.At(cx * Chunk.S + x, cz * Chunk.S + z)] += 16;
                            for (int i = Chunk.S * Chunk.S; i < c.Blocks.Length; i++)
                            {
                                var b = (BlockType)c.Blocks[i];
                                if (!Crops.IsCrop(b)) continue;
                                int x = i % Chunk.S, z = i / Chunk.S % Chunk.S;
                                plants[(int)Crops.Kind(b)]++;
                                if (!Crops.IsRipe(b)) unripe++;
                                if (c.Blocks[i - Chunk.S * Chunk.S] != (byte)BlockType.Grass) floating++;
                                if (g.Biomes.At(cx * Chunk.S + x, cz * Chunk.S + z) != FarmSettings.WildBiome[(int)Crops.Kind(b)]) wrongBiome++;
                            }
                        }
                }
            }
            string sampled = "";
            for (int k = 0; k < Crops.Kinds; k++) sampled += $"{Kinds[k]} {plants[k]} on {area[(int)FarmSettings.WildBiome[k]]} blocks, ";
            // How rare, over whole worlds: the biome's area for each patch that really grew (some land on stone, sand or water).
            foreach (int seed in new[] { 12345, 777, 20261221 })
            {
                var g = new WorldGenerator(seed);
                var biomeArea = new long[8];
                for (int z = 8; z < WorldSettings.SizeBlocks; z += 16) for (int x = 8; x < WorldSettings.SizeBlocks; x += 16) biomeArea[(int)g.Biomes.At(x, z)] += 256;
                var spots = new List<Vector2Int>[Crops.Kinds];
                for (int k = 0; k < Crops.Kinds; k++) spots[k] = new List<Vector2Int>();
                int cells = WorldSettings.SizeBlocks / FarmSettings.PatchCell;
                for (int z = 0; z < cells; z++) for (int x = 0; x < cells; x++)
                    if (WildCrops.Patch(g, x, z, out int px, out int pz, out var kind, out _)) spots[(int)kind].Add(new Vector2Int(px, pz));
                for (int k = 0; k < Crops.Kinds; k++)
                {
                    int look = Mathf.Min(60, spots[k].Count), grew = 0, total = 0, r = FarmSettings.PatchRadius;
                    for (int i = 0; i < look; i++)
                    {
                        var s = spots[k][(int)((long)i * spots[k].Count / look)];
                        int n = 0;
                        for (int cz = (s.y - r) / Chunk.S; cz <= (s.y + r) / Chunk.S; cz++)
                            for (int cx = (s.x - r) / Chunk.S; cx <= (s.x + r) / Chunk.S; cx++)
                            {
                                if (cx >= WorldSettings.ChunksPerSide || cz >= WorldSettings.ChunksPerSide) continue;
                                var c = new Chunk(cx, cz);
                                g.Fill(c);
                                foreach (var b in c.Blocks) if (b == (byte)Crops.Block(Kinds[k], 3)) n++;
                            }
                        total += n;
                        if (n >= 2) grew++;
                    }
                    double patchesGrown = look == 0 ? 0 : spots[k].Count * (double)grew / look;
                    double side = patchesGrown < 1 ? 9999 : Math.Sqrt(biomeArea[(int)FarmSettings.WildBiome[k]] / patchesGrown);
                    Check(side > 95 && side < 175, $"world {seed}: wild {Kinds[k]} is rare but there",
                          $"{spots[k].Count} patches, {grew} of {look} looked at grew, {(look == 0 ? 0f : total / (float)look):0.0} plants each: one patch in {side:0} x {side:0} blocks of {FarmSettings.WildBiome[k]} ({biomeArea[(int)FarmSettings.WildBiome[k]] / 10000} ha)");
                }
            }
            Check(wrongBiome == 0 && floating == 0 && unripe == 0, "only in its own biome, on grass, ripe", $"{wrongBiome} elsewhere, {floating} floating, {unripe} unripe; {chunks} chunks: {sampled}");
            Check(FarmSettings.WildBiome[(int)CropKind.Onion] == Biome.Mountains && FarmSettings.WildBiome[(int)CropKind.Wheat] == Biome.Plains && new HashSet<Biome>(FarmSettings.WildBiome).Count == 5,
                  "onions in the mountains, wheat on the plains, a biome of its own for each crop");
            // The same chunk comes out the same every time.
            var one = new Chunk(300, 300); var two = new Chunk(300, 300);
            new WorldGenerator(12345).Fill(one); new WorldGenerator(12345).Fill(two);
            bool same = true;
            for (int i = 0; i < one.Blocks.Length; i++) same &= one.Blocks[i] == two.Blocks[i];
            Check(same, "the same seed makes the same world");
        }
    }
}
