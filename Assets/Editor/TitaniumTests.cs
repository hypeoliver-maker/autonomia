using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Autonomia.EditorTools
{
    /// <summary>
    /// Tier 3 (Oliver, 24 Dec 2026): how much titanium and diamond lies in hard stone and how far it is from find to find, that every
    /// titanium thing can be made in order, and that every titanium machine works and how fast.
    /// Batch mode: -executeMethod Autonomia.EditorTools.TitaniumTests.Run
    /// </summary>
    public static class TitaniumTests
    {
        static readonly StringBuilder report = new StringBuilder();
        static bool failed;
        static VoxelWorld world;
        static Machines machines;
        static int site;

        static void Check(bool ok, string what) { if (!ok) failed = true; report.AppendLine((ok ? "  PASS  " : "  FAIL  ") + what); }

        public static void Run()
        {
            if (!Application.isBatchMode || Application.isPlaying) throw new InvalidOperationException("Batch mode only");
            var root = new GameObject("Titanium test");
            try
            {
                failed = false;
                Ores(); Digging(); Names(); Making();
                world = root.AddComponent<VoxelWorld>();
                machines = root.AddComponent<Machines>();
                typeof(Machines).GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(machines, null);
                world.Init(12345, null);
                Working();
            }
            catch (Exception e) { failed = true; report.AppendLine("  FAIL  crashed: " + e); }
            finally { UnityEngine.Object.DestroyImmediate(root); }
            Debug.Log("[TitaniumTests]\n" + report);
            Debug.Log(failed ? "[TitaniumTests] FAILED" : "[TitaniumTests] PASSED");
            EditorApplication.Exit(failed ? 1 : 0);
        }

        // ---- the ground ---------------------------------------------------------------------------------------------

        static readonly Vector3Int[] Sides = { Vector3Int.right, Vector3Int.left, Vector3Int.up, Vector3Int.down, new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1) };

        static void Ores()
        {
            const int S = Chunk.S, Wide = 12;
            int chunks = 0, small = 0, big = 0, veins = 0; long titanium = 0, diamond = 0, uranium = 0, wild = 0, silver = 0, tungsten = 0, tungstenHigh = 0, alien = 0, hard = 0, tier1 = 0, tier2 = 0, high = 0;
            var gaps = new List<int>(); long dug = 0; int finds = 0, diamondFinds = 0;
            foreach (int seed in new[] { 12345, 777, 2024 })
            {
                var gen = new WorldGenerator(seed);
                // A strip of chunks along x, so tunnels can run through it.
                var strip = new Chunk[Wide];
                var vein = new Dictionary<Vector3Int, int>();
                for (int i = 0; i < Wide; i++)
                {
                    var c = strip[i] = new Chunk(150 + i, 210); gen.Fill(c); chunks++;
                    for (int x = 0; x < S; x++) for (int z = 0; z < S; z++) for (int y = 1; y < Chunk.H; y++)
                    {
                        var b = (BlockType)c.Blocks[Chunk.Index(x, y, z)];
                        bool deep = y < c.HardTop[x + z * S];
                        if (deep && b == BlockType.HardStone) hard++;
                        if (Titanium.IsOre(b))
                        {
                            if (b == BlockType.TitaniumOre) titanium++;
                            else if (b == BlockType.DiamondOre) { diamond++; if (y > c.HardTop[x + z * S] * 0.55f) high++; }
                            else if (b == BlockType.SilverOre) silver++;
                            else if (b == BlockType.TungstenOre) { tungsten++; if (y > c.HardTop[x + z * S] * 0.55f) tungstenHigh++; }
                            else { uranium++; var j = gen.Jungles.Nearest(c.X * S + x, c.Z * S + z); if (j == null || j.Q(c.X * S + x, c.Z * S + z) > 1.3f) wild++; }
                            if (!deep) alien++;
                        }
                        else if (BlockInfo.IsOre(b)) { if (deep) alien++; else if (y >= c.SoftBottom[x + z * S]) tier1++; else tier2++; }
                    }
                    // the veins of this chunk
                    for (int x = 0; x < S; x++) for (int z = 0; z < S; z++) for (int y = 1; y < 260; y++)
                    {
                        var at = new Vector3Int(i * S + x, y, z); byte kind = c.Blocks[Chunk.Index(x, y, z)];
                        if (!Titanium.IsOre((BlockType)kind) || vein.ContainsKey(at)) continue;
                        int n = 0; var open = new Stack<Vector3Int>(); open.Push(at); vein[at] = veins;
                        while (open.Count > 0)
                        {
                            var p = open.Pop(); n++;
                            foreach (var s in Sides)
                            {
                                var q = p + s; int lx = q.x - i * S;
                                if (lx < 0 || lx >= S || q.z < 0 || q.z >= S || q.y < 1 || vein.ContainsKey(q) || BlockInfo.BaseOre((BlockType)c.Blocks[Chunk.Index(lx, q.y, q.z)]) != BlockInfo.BaseOre((BlockType)kind)) continue;
                                vein[q] = veins; open.Push(q);
                            }
                        }
                        veins++; bool less = kind == (byte)BlockType.SilverOre || kind == (byte)BlockType.TungstenOre; if (kind != (byte)BlockType.UraniumOre && n < (less ? 5 : 6)) small++; if (n > 10) big++;
                    }
                }
                // Tunnels one wide and two high: what you see in the walls, the floor and the roof.
                for (int y = 12; y <= 120; y += 6) for (int z = 2; z < S - 1; z += 5)
                {
                    int since = 0; var met = new HashSet<int>();
                    for (int x = 0; x < Wide * S; x++)
                    {
                        if ((BlockType)strip[x / S].Blocks[Chunk.Index(x % S, y, z)] == BlockType.Air || y + 2 >= strip[x / S].HardTop[x % S + z * S]) continue;
                        dug++; since++;
                        foreach (var o in new[] { new Vector3Int(0, 0, 0), new Vector3Int(0, 1, 0), new Vector3Int(0, -1, 0), new Vector3Int(0, 2, 0), new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1), new Vector3Int(0, 1, 1), new Vector3Int(0, 1, -1) })
                            if (vein.TryGetValue(new Vector3Int(x, y, z) + o, out int id) && met.Add(id))
                            {
                                finds++; gaps.Add(since); since = 0;
                                var p = new Vector3Int(x, y, z) + o; if ((BlockType)strip[p.x / S].Blocks[Chunk.Index(p.x % S, p.y, p.z)] == BlockType.DiamondOre) diamondFinds++;
                            }
                    }
                }
            }
            float per = 1f / chunks;
            report.AppendLine($"Hard stone, {chunks} chunks: {titanium * per:F1} titanium and {diamond * per:F1} diamond and {silver * per:F1} silver and {tungsten * per:F1} tungsten ore a chunk in {veins * per:F1} veins; all ores of tier 1 {tier1 * per:F0}, tier 2 {tier2 * per:F0}");
            report.AppendLine($"Tunnel 1 x 2: a find every {dug / (float)Mathf.Max(1, finds):F0} blocks, diamonds every {dug / (float)Mathf.Max(1, diamondFinds):F0}");
            Check(titanium > 0 && diamond > 0 && diamond < titanium, "both ores are there, diamonds are the rarer one");
            Check(silver > 0 && silver < titanium && tungsten > 0 && tungsten < diamond && tungstenHigh == 0, "silver is a little rarer than titanium, tungsten the rarest and only in the lower half: " + tungstenHigh + " higher up");
            Check(wild == 0, "uranium lies nowhere but in the jungles: " + wild + " outside, " + uranium + " in one");
            Check(alien == 0, "no other ore lies in hard stone, and these lie nowhere else: " + alien);
            Check(small == 0, $"every vein has at least 6 blocks, silver and tungsten 5 ({small} smaller)");
            Check(big < veins * 0.08f, $"and at most 10 (two that touch may look like more: {big} of {veins})");
            Check((titanium + diamond + silver + tungsten) * 2 < Math.Min(tier1, tier2), "tier 3 has the least ore of all tiers");
            Check(high == 0, "diamonds only in the lower half: " + high);
            float walk = dug / (float)Mathf.Max(1, finds);
            Check(walk > 120f && walk < 320f, "a long way from find to find");
        }

        static void Digging()
        {
            bool Can(BlockType b, ItemId tool, out float s) => Mining.BreakTime(b, (ushort)tool, out s, out _);
            foreach (var ore in new[] { BlockType.TitaniumOre, BlockType.DiamondOre, BlockType.UraniumOre, BlockType.RichUraniumOre })
            {
                Check(!Can(ore, ItemId.IronPickaxe, out _) && !Can(ore, ItemId.RubyPickaxe, out _) && !Can(ore, ItemId.BasicDrill, out _) && !Can(ore, ItemId.IndustrialDrill, out _), ore + " is too hard for everything below tier 3");
                float fast = 0f;
                Check(Can(ore, ItemId.VoltiteDrill, out float slow) && Can(ore, ItemId.DiamondDrill, out fast) && Mathf.Abs(slow / fast - TitaniumSettings.DrillSpeed) < 0.01f, $"{ore}: Voltite drill {slow:F2} s, diamond drill {fast:F2} s");
            }
            var drops = new List<ItemStack>();
            Mining.Drops(BlockType.TitaniumOre, 0, 0, 0, drops); Mining.Drops(BlockType.DiamondOre, 0, 0, 0, drops);
            Check(drops.Count == 2 && drops[0].id == (ushort)ItemId.TitaniumOreChunk && drops[1].id == (ushort)ItemId.Diamond, "they drop titanium ore and a diamond");
            drops.Clear(); Mining.Drops(BlockType.UraniumOre, 0, 0, 0, drops); Mining.Drops(BlockType.RichUraniumOre, 0, 0, 0, drops);
            Check(drops.Count == 2 && drops[0].id == (ushort)ItemId.UraniumOreChunk && drops[0].count == 1 && drops[1].count > 1, "uranium drops its ore, the rich block more of it");
            Check(!Quarry.Allowed(BlockType.TitaniumOre, Quarry.AdvancedTier) && !Quarry.Allowed(BlockType.DiamondOre, Quarry.AdvancedTier) && !Quarry.Allowed(BlockType.UraniumOre, Quarry.AdvancedTier), "no quarry takes them");
            Can(BlockType.HardStone, ItemId.VoltiteDrill, out float a); Can(BlockType.HardStone, ItemId.DiamondDrill, out float d);
            Check(d < a, $"hard stone: {a:F2} s and {d:F2} s");
        }

        static object Hidden(string type, string method, params object[] with) => typeof(Machines).Assembly.GetType("Autonomia." + type).GetMethod(method, System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic).Invoke(null, with);
        static int Faces(BlockType t, int kind) => ((Array)Hidden("MachineShapes", "For", t, kind))?.Length ?? 0;

        static IEnumerable<ushort> All()
        {
            for (int b = (int)BlockType.TitaniumOre; b <= (int)BlockType.TitaniumCrate; b++) yield return (ushort)b;
            for (int i = (int)ItemId.TitaniumOreChunk; i <= (int)ItemId.TitaniumCrateUpgrade; i++) yield return (ushort)i;
            yield return (ushort)BlockType.UraniumOre; yield return (ushort)BlockType.UraniumReactor;
            for (int i = (int)ItemId.UraniumOreChunk; i <= (int)ItemId.UraniumRod; i++) yield return (ushort)i;
        }

        static void Names()
        {
            var atlas = ItemIcons.Atlas; var names = new HashSet<string>(); var pictures = new HashSet<string>();
            var bad = new List<string>();
            foreach (ushort id in All())
            {
                string n = ItemInfo.Name(id);
                if (n.Length < 4 || !names.Add(n) && id != (ushort)ItemId.TitaniumOreChunk && id != (ushort)ItemId.UraniumOreChunk || ItemInfo.Colour(id) == Color.magenta || !Enum.IsDefined(ItemInfo.IsBlock(id) ? typeof(BlockType) : typeof(ItemId), ItemInfo.IsBlock(id) ? (object)(byte)id : id)) bad.Add(id + " " + n);
                if (!ItemIcons.TryGet(id, out var r)) { bad.Add(n + " has no icon"); continue; }
                var px = atlas.GetPixels(Mathf.RoundToInt(r.x * atlas.width), Mathf.RoundToInt(r.y * atlas.height), Mathf.RoundToInt(r.width * atlas.width), Mathf.RoundToInt(r.height * atlas.height));
                int full = 0; var h = new Hash128(); foreach (var c in px) { if (c.a > 0.5f) full++; h.Append(c.r + c.g * 3f + c.b * 7f + c.a); }
                if (full < 60 || !pictures.Add(h.ToString())) bad.Add(n + " looks like another, or like nothing");
            }
            report.AppendLine("Names: " + string.Join(", ", names));
            Check(bad.Count == 0, "every block and item has a name, a colour and a picture of its own: " + string.Join("; ", bad));
            for (int b = (int)BlockType.TitaniumFurnace; b <= (int)BlockType.UraniumReactor; b++)
            {
                var t = (BlockType)b;
                if (b > (int)BlockType.TitaniumCrate && t != BlockType.UraniumReactor) continue;
                if (t == BlockType.TitaniumCable) { Check(BlockInfo.IsCable(t) && !BlockInfo.IsSolid(t), "the cable is a cable"); continue; }
                Check(Faces(t, 0) > 0 && Faces(t, 2) > 0 && Faces(t, 3) > 0, $"{t} has a 3D body ({Faces(t, 0)} + {Faces(t, 2)} + {Faces(t, 3)} faces)");
                Check(Machines.IsEntityBlock(t) && (Mining.BreakTime(t, 0, out float s, out _) && s > 1f && s < 3f), t + " is a machine that you can take down again");
            }
        }

        // ---- making it ----------------------------------------------------------------------------------------------

        static void Making()
        {
            // What it takes in the end, in titanium ore, diamonds and Voltite.
            var cost = new Dictionary<ushort, Vector3>();
            Vector3 Cost(ushort id, int deep)
            {
                if (id == (ushort)ItemId.TitaniumIngot) return new Vector3(1, 0, 0);
                if (id == (ushort)ItemId.UraniumIngot) return Vector3.zero;
                if (id == (ushort)ItemId.Diamond) return new Vector3(0, 1, 0);
                if (id == (ushort)ItemId.Voltite) return new Vector3(0, 0, 1);
                if (Anvil.Ingot(id) != ItemId.None && id == (ushort)ItemId.TitaniumPlate) return new Vector3(1, 0, 0);
                if (deep > 12) return Vector3.zero;
                if (cost.TryGetValue(id, out var known)) return known;
                foreach (var r in Recipes.All)
                {
                    if (r.Output != id || r.Tier < 3) continue;
                    var sum = Vector3.zero;
                    if (r.Pattern != null) { foreach (var row in r.Pattern) foreach (char k in row) if (k != '.' && k != ' ') sum += Cost(r.Key[k], deep + 1); }
                    else foreach (ushort i in r.Ingredients) sum += Cost(i, deep + 1);
                    return cost[id] = sum / r.Count;
                }
                return cost[id] = Vector3.zero;
            }
            foreach (ushort id in All())
            {
                if (id == (ushort)BlockType.TitaniumOre || id == (ushort)BlockType.DiamondOre || id == (ushort)ItemId.TitaniumOreChunk || id == (ushort)ItemId.TitaniumDust || id == (ushort)ItemId.TitaniumIngot ||
                    id == (ushort)ItemId.TitaniumPlate || id == (ushort)ItemId.Diamond ||
                    id == (ushort)BlockType.UraniumOre || id == (ushort)ItemId.UraniumOreChunk || id == (ushort)ItemId.UraniumDust || id == (ushort)ItemId.UraniumIngot) continue;
                Recipe made = null; int size = 0;
                foreach (var r in Recipes.All) if (r.Output == id && r.Pattern != null)
                {
                    size = 3; var grid = new ItemStack[9];
                    for (int y = 0; y < r.Pattern.Length; y++) for (int x = 0; x < r.Pattern[y].Length; x++) if (r.Pattern[y][x] != '.') grid[y * 3 + x] = ItemStack.Of(r.Key[r.Pattern[y][x]]);
                    made = Recipes.Match(grid, size);
                    if (made != null && made.Output == id) break;
                }
                var c = Cost(id, 0);
                Check(made != null && made.Output == id && made.Tier == 3, $"{ItemInfo.Name(id)} can be made: {c.x:0.#} titanium, {c.y:0.#} diamonds, {c.z:0.#} Voltite");
            }
            var smelt = Recipes.SmeltFor((ushort)ItemId.TitaniumOreChunk); var dust = Recipes.SmeltFor((ushort)ItemId.TitaniumDust);
            Check(smelt != null && smelt.ElectricOnly && smelt.Output == (ushort)ItemId.TitaniumIngot && dust != null && dust.ElectricOnly && dust.Output == (ushort)ItemId.TitaniumIngot, "titanium smelts in electric furnaces only");
            smelt = Recipes.SmeltFor((ushort)ItemId.UraniumOreChunk); dust = Recipes.SmeltFor((ushort)ItemId.UraniumDust);
            Check(smelt != null && smelt.ElectricOnly && smelt.Output == (ushort)ItemId.UraniumIngot && dust != null && dust.ElectricOnly && dust.Output == (ushort)ItemId.UraniumIngot, "and so does uranium");
            Check(Anvil.Plate((ushort)ItemId.TitaniumIngot) == ItemId.TitaniumPlate, "the anvil makes titanium plates");
            var drill = new ItemStack[9]; for (int i = 0; i < 3; i++) drill[i] = ItemStack.Of(ItemId.Diamond);
            drill[4] = ItemStack.Of(ItemId.VoltiteDrill); drill[4].ChargeWh = 123; drill[7] = ItemStack.Of(ItemId.TitaniumCircuit);
            var held = default(ItemStack);
            Check(Recipes.TryCraft(drill, 3, ref held) && held.id == (ushort)ItemId.DiamondDrill && Mathf.Abs(held.ChargeWh - 123) < 1f, "the diamond drill keeps the charge of the Voltite drill in it");
        }

        // ---- the machines ---------------------------------------------------------------------------------------------

        static BlockEntity Put(Vector3Int p, BlockType t) { world.SetBlock(p.x, p.y, p.z, t); return machines.Get(p); }
        static Vector3Int Site() { int i = site++; return new Vector3Int(5003 + i % 6 * 12, Chunk.H - 12, 5003 + i / 6 * 12); }
        static void Step(float seconds) { for (int i = 0, n = Mathf.RoundToInt(seconds * 10f); i < n; i++) machines.Step(0.1f); }

        // A full titanium battery box, a cable, and the machine at its other end.
        static BlockEntity Fed(BlockType t)
        {
            var p = Site();
            Put(p, BlockType.TitaniumBatteryBox).Energy = 5000f;
            world.SetBlock(p.x + 1, p.y, p.z, BlockType.TitaniumCable);
            return Put(p + new Vector3Int(2, 0, 0), t);
        }

        static void Working()
        {
            var e = Fed(BlockType.TitaniumFurnace);
            e.Slots[0] = ItemStack.Of(ItemId.TitaniumOreChunk, 10); Step(10.3f);
            Check(e.Slots[1].id == (ushort)ItemId.TitaniumIngot && e.Slots[1].count == 4, $"the furnace makes 4 titanium in 10 s: {e.Slots[1].count}");
            Check(TitaniumSettings.FurnaceW == 4f * IndustrialSettings.IndustrialFurnaceW && TitaniumSettings.FurnaceSpeed > 2f * IndustrialSettings.SpeedFactor, "and asks for four times the power of the industrial one, for more than twice the speed");
            e = Fed(BlockType.TitaniumMacerator);
            e.Slots[0] = ItemStack.Of(ItemId.TitaniumOreChunk, 10); Step(5.3f);
            Check(e.Slots[1].id == (ushort)ItemId.TitaniumDust && e.Slots[1].count == 6, $"the macerator makes 6 dust of 2 ores in 5 s: {e.Slots[1].count}");
            e = Fed(BlockType.TitaniumMacerator);
            e.Slots[0] = ItemStack.Of(ItemId.IronOreChunk, 10); Step(5.3f);
            Check(e.Slots[1].id == (ushort)ItemId.IronDust && e.Slots[1].count == 6, "and the same of iron");
            e = Fed(BlockType.TitaniumSmasher);
            e.Slots[0] = ItemStack.Of(ItemId.TitaniumIngot, 10); Step(7.8f);
            Check(e.Slots[1].id == (ushort)ItemId.TitaniumPlate && e.Slots[1].count == 5, $"the smasher presses 5 plates in 7.5 s: {e.Slots[1].count}");
            e = Fed(BlockType.TitaniumRefinery); e.Fluid = BlockType.Oil; e.FluidAmount = 1000f; Step(8.5f);
            Check(e.Slots[0].id == (ushort)ItemId.Gasoline && e.Slots[0].count == 12 && Mathf.Abs(e.FluidAmount - 800f) < 1f, $"the refinery makes 12 gasoline of 200 L in 8 s: {e.Slots[0].count}, {e.FluidAmount:0} L left");
            e = Fed(BlockType.TitaniumExtractor); e.Fluid = BlockType.LiquidRubber; e.FluidAmount = 400f; Step(10.5f);
            Check(e.Slots[0].id == (ushort)ItemId.Rubber && e.Slots[0].count == 2, $"the rubber extractor makes 2 rubber in 10 s: {e.Slots[0].count}");

            e = Fed(BlockType.TitaniumMacerator);
            e.Slots[0] = ItemStack.Of(ItemId.UraniumOreChunk, 10); Step(5.3f);
            Check(e.Slots[1].id == (ushort)ItemId.UraniumDust && e.Slots[1].count == 6, "and of uranium");

            var at = Site();
            var core = Put(at, BlockType.UraniumReactor); core.Slots[0] = ItemStack.Of(ItemId.UraniumRod, 2);
            world.SetBlock(at.x + 1, at.y, at.z, BlockType.TitaniumCable);
            // one box takes in 64 000 W, so three of them take all the reactor makes
            var stores = new[] { Put(at + new Vector3Int(2, 0, 0), BlockType.TitaniumBatteryBox), Put(at + new Vector3Int(1, 0, 1), BlockType.TitaniumBatteryBox), Put(at + new Vector3Int(1, 0, -1), BlockType.TitaniumBatteryBox) };
            Step(20f);
            float got = stores[0].Energy + stores[1].Energy + stores[2].Energy;
            float made = TitaniumSettings.ReactorW * 20f / 3600f;
            Check(got > made * 0.95f && got <= made * 1.01f && core.Slots[0].count == 1 && core.Fuel > TitaniumSettings.RodSeconds - 21f,
                  $"the reactor puts {got:0} Wh into three battery boxes in 20 s, and one rod has {core.Fuel:0} s left");
            Check(Inventory.Accepts(core, 0, (ushort)ItemId.UraniumRod) && !Inventory.Accepts(core, 0, (ushort)ItemId.Gasoline) && !Inventory.Accepts(core, 0, (ushort)ItemId.Coal), "the reactor takes fuel rods only");

            var p = Site();
            var gen = Put(p, BlockType.TitaniumGenerator); gen.Slots[0] = ItemStack.Of(ItemId.Gasoline, 4);
            world.SetBlock(p.x + 1, p.y, p.z, BlockType.TitaniumCable);
            var box = Put(p + new Vector3Int(2, 0, 0), BlockType.TitaniumBatteryBox); Step(12f);
            float wh = TitaniumSettings.GeneratorW * 12f / 3600f;
            Check(box.Energy > wh * 0.95f && box.Energy <= wh * 1.01f && gen.Slots[0].count == 3, $"the turbine puts {box.Energy:0} Wh of one gasoline into a battery box");
            Check(Mathf.Abs(gen.Net.CapacityW - TitaniumSettings.CableW) < 1f, $"titanium cable carries {gen.Net.CapacityW:0} W");
            Check(!Inventory.Accepts(gen, 0, (ushort)ItemId.Coal) && Inventory.Accepts(gen, 0, (ushort)ItemId.Gasoline), "the turbine takes gasoline only");

            p = Site();
            var sun = Put(p, BlockType.TitaniumSolarPanel); box = Put(p + Vector3Int.right, BlockType.TitaniumBatteryBox); Step(1f);
            Check(sun.PowerW > 0f && box.Energy > 0f, $"the solar panel charges a box: {sun.PowerW:0} W now, {Machines.PeakSolarW(BlockType.TitaniumSolarPanel):0} W at noon");
            Check(Machines.PeakSolarW(BlockType.TitaniumSolarPanel) > 2f * Machines.PeakSolarW(BlockType.AdvancedIndustrialSolarPanel), "more than the two panels it is made from");
            Check(Machines.CapacityWh(BlockType.TitaniumBatteryBox) == TitaniumSettings.BatteryWh && Machines.CapacityWh(BlockType.TitaniumChargingTable) == TitaniumSettings.BatteryWh, "battery box and charging table hold " + TitaniumSettings.BatteryWh + " Wh");

            // A charging table fills a diamond drill.
            var table = Put(Site(), BlockType.TitaniumChargingTable); table.Energy = 3000f;
            table.Slots[0] = ItemStack.Of(ItemId.DiamondDrill); table.Slots[0].ChargeWh = 0; Step(4f);
            Check(table.Slots[0].ChargeWh > 500f, $"the charging table puts {table.Slots[0].ChargeWh:0} Wh into the drill in 4 s");

            // A crate that grows: what was in it stays.
            p = Site(); var crate = Put(p, BlockType.GoldCrate); crate.Slots[242] = ItemStack.Of(ItemId.Diamond, 5);
            var bag = new Inventory(); bag.Slots[0] = ItemStack.Of(ItemId.TitaniumCrateUpgrade);
            Check(machines.TryUpgradeCrate(p, bag), "the upgrade turns a gold crate into a titanium one");
            Check(crate.Slots.Length == TitaniumSettings.CrateSlots && crate.Slots[242].count == 5, $"the titanium crate has {crate.Slots.Length} slots and keeps what the golden one held");

            // Item pipes give to and take from every one of them.
            foreach (var t in new[] { BlockType.TitaniumFurnace, BlockType.TitaniumMacerator, BlockType.TitaniumSmasher, BlockType.TitaniumGenerator, BlockType.TitaniumRefinery, BlockType.TitaniumExtractor, BlockType.TitaniumCrate, BlockType.UraniumReactor })
                Check((bool)Hidden("PipeRouting", "Compatible", t), t + " joins item pipes");
        }
    }
}
