using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Autonomia.EditorTools
{
    /// <summary>
    /// The deep dark update (Oliver, 25 Dec 2026). Two parts that can run side by side in copies of the project:
    /// -executeMethod Autonomia.EditorTools.DeepDarkTests.Ground (jungles: can you get in and walk about, is the uranium there and nowhere else, old worlds, the moon's ores)
    /// and .Works (everything can be made in order and what it costs, research, automatic tables, power armor and claw, the new furnace, quarry and reactor fuel).
    /// The creatures, the dark and friends are in the running game: Scripts/DeepDark/DeepDarkTest.cs.
    /// </summary>
    public static class DeepDarkTests
    {
        const int S = Chunk.S;
        static readonly StringBuilder report = new StringBuilder();
        static bool failed;
        static void Check(bool ok, string what) { if (!ok) failed = true; report.AppendLine((ok ? "  PASS  " : "  FAIL  ") + what); }
        static void Note(string what) => report.AppendLine("        " + what);

        static void Do(string name, Action what)
        {
            if (!Application.isBatchMode || Application.isPlaying) throw new InvalidOperationException("Batch mode only");
            failed = false; report.Clear();
            var clock = System.Diagnostics.Stopwatch.StartNew();
            try { what(); } catch (Exception e) { failed = true; report.AppendLine("  FAIL  crashed: " + e); }
            Debug.Log("[DeepDarkTests " + name + "] " + clock.Elapsed.TotalSeconds.ToString("0") + " s\n" + report);
            Debug.Log("[DeepDarkTests " + name + "] " + (failed ? "FAILED" : "PASSED"));
            EditorApplication.Exit(failed ? 1 : 0);
        }

        // ---- the ground --------------------------------------------------------------------------------------------------------------

        /// <summary>A few chunks of a world, filled when they are asked for.</summary>
        sealed class Land
        {
            public readonly WorldGenerator Gen;
            public readonly Dictionary<(int, int), Chunk> Chunks = new Dictionary<(int, int), Chunk>();
            public Land(int seed, SaveData save = null) => Gen = new WorldGenerator(seed, save);
            public Chunk Of(int cx, int cz)
            {
                if (!Chunks.TryGetValue((cx, cz), out var c)) { Chunks[(cx, cz)] = c = new Chunk(cx, cz); Gen.Fill(c); }
                return c;
            }
            public BlockType At(int x, int y, int z) => (BlockType)Of(x / S, z / S).Blocks[Chunk.Index(x % S, y, z % S)];
            public bool Open(int x, int y, int z) => !BlockInfo.IsSolid(At(x, y, z)) || HalfBlocks.IsHalf(At(x, y, z));
            public bool Stand(Vector3Int p) => p.y > 1 && Open(p.x, p.y, p.z) && Open(p.x, p.y + 1, p.z) && BlockInfo.IsSolid(At(p.x, p.y - 1, p.z)) && At(p.x, p.y, p.z) != BlockType.Lava;
        }

        static readonly Vector3Int[] Ways = { Vector3Int.right, Vector3Int.left, new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1) };

        /// <summary>Everywhere one can walk from here: a step up of one, any drop of up to four.</summary>
        static HashSet<Vector3Int> Walk(Land land, Vector3Int from, Func<Vector3Int, bool> inside)
        {
            var seen = new HashSet<Vector3Int> { from }; var open = new Queue<Vector3Int>(); open.Enqueue(from);
            while (open.Count > 0)
            {
                var p = open.Dequeue();
                foreach (var w in Ways)
                    for (int dy = 1; dy >= -4; dy--)
                    {
                        var q = p + w + Vector3Int.up * dy;
                        if (!inside(q)) break;
                        if (dy < 1 && !land.Open(q.x, q.y + 1, q.z)) break;      // the wall goes on
                        if (dy == 1 && !land.Open(p.x, p.y + 2, p.z) || !land.Stand(q)) continue;
                        if (seen.Add(q)) open.Enqueue(q);
                        break;
                    }
            }
            return seen;
        }

        public static void Ground() => Do("Ground", () =>
        {
            var seeds = new[] { 12345, 777, 2024 };
            foreach (int seed in seeds)
            {
                var land = new Land(seed);
                var jungles = land.Gen.Jungles;
                int all = 0, none = 0;
                for (int gx = 0; gx < Jungles.PerSide; gx++) for (int gz = 0; gz < Jungles.PerSide; gz++) if (jungles.At(gx, gz) != null) all++; else none++;
                Check(all > none * 5, $"seed {seed}: {all} jungles, {none} squares without one");
                var clock = System.Diagnostics.Stopwatch.StartNew();
                var p = jungles.Nearest(4600 + seed % 900, 5100);
                Look(land, p, seed);
                Note($"seed {seed}: {land.Chunks.Count} chunks in {clock.Elapsed.TotalSeconds:0.0} s");
            }
            SameWhateverFirst();
            OldWorlds();
            TheMoon();
        });

        static void Look(Land land, Jungles.Plan p, int seed)
        {
            int far = Mathf.CeilToInt(p.R * 1.35f) + 4, low = Mathf.Max(3, p.Y - 26), high = p.Y + p.High + 26;
            int uranium = 0, outside = 0, logs = 0, leaves = 0, ferns = 0, vines = 0, moss = 0, air = 0, odd = 0, trail = 0;
            var ore = new List<Vector3Int>();
            for (int cx = (p.X - far - 70) / S; cx <= (p.X + far + 70) / S; cx++) for (int cz = (p.Z - far - 70) / S; cz <= (p.Z + far + 70) / S; cz++)
            {
                var c = land.Of(cx, cz);
                for (int x = 0; x < S; x++) for (int z = 0; z < S; z++)
                {
                    int wx = cx * S + x, wz = cz * S + z; float q = p.Q(wx, wz);
                    int bottom = p.Floor(wx, wz, q) - 2, roof = p.Roof(wx, wz, q) + 1;
                    for (int y = 1; y < c.HardTop[x + z * S]; y++)
                    {
                        var b = (BlockType)c.Blocks[Chunk.Index(x, y, z)];
                        if (b == BlockType.UraniumOre) { uranium++; ore.Add(new Vector3Int(wx, y, wz)); if (q > 1.25f) outside++; }
                        if (b == BlockType.JungleMoss && q > 1.1f) trail++;
                        if (q >= 1f || y < bottom || y > roof) continue;
                        if (b == BlockType.JungleLog) logs++; else if (b == BlockType.JungleLeaves) leaves++; else if (b == BlockType.JungleFern) ferns++;
                        else if (b == BlockType.JungleVine) vines++; else if (b == BlockType.JungleMoss) moss++; else if (b == BlockType.Air) air++;
                        else if (b == BlockType.Water || b == BlockType.Lava || b == BlockType.Oil) odd++;
                        if (b == BlockType.JungleFern && !BlockInfo.IsSolid((BlockType)c.Blocks[Chunk.Index(x, y - 1, z)])) odd++;
                    }
                }
            }
            Note($"jungle at {p.X}, {p.Y}, {p.Z}, {p.R:0} wide, {p.High} high: {air} air, {logs} log, {leaves} leaves, {ferns} ferns, {vines} vine, {moss} moss, {trail} moss in the ways to it, {p.Trees.Length} trees");
            Check(uranium >= 160 && uranium <= 900 && outside == 0, $"seed {seed}: {uranium} uranium ore in the jungle, {outside} outside it");
            Check(logs > 300 && leaves > 800 && ferns > 150 && vines > 150 && moss > 1500 && odd == 0, $"it is a jungle: trees, ferns, vines and moss, and nothing floats or flows ({odd})");
            Check(trail > 150, $"moss leads there: {trail}");

            bool Inside(Vector3Int q) => q.y > 3 && q.y < high + 60 && Mathf.Abs(q.x - p.X) < far + 68 && Mathf.Abs(q.z - p.Z) < far + 68;
            var door = new Vector3Int(p.X, p.Y + 2, p.Z - 5);
            var start = door;
            for (int k = 0; k < 8 && !land.Stand(start); k++) start += new Vector3Int(0, k % 2 == 0 ? 0 : -1, -1);
            var walked = Walk(land, start, Inside);
            int floor = 0, reached = 0;
            for (int x = p.X - far; x <= p.X + far; x++) for (int z = p.Z - far; z <= p.Z + far; z++)
                if (p.Stand(x, z) is Vector3Int s)
                {
                    floor++;
                    for (int dy = -1; dy <= 3; dy++) if (walked.Contains(s + Vector3Int.up * dy)) { reached++; break; }
                }
            Check(reached > floor * .82f, $"seed {seed}: from the ruin one walks over {reached} of {floor} places of the floor");
            Check(p.Crates.All(k => land.At(k.x, k.y, k.z) == BlockType.Crate) && p.Crates.Count(k => Ways.Any(w => walked.Contains(k + w))) == 3, "the three crates of the ruin can be reached");
            int near = ore.Count(o => Ways.Any(w => walked.Contains(o + w) || walked.Contains(o + w + Vector3Int.down) || walked.Contains(o + w + Vector3Int.down * 2) || walked.Contains(o + w + Vector3Int.up)));
            Check(near > uranium * .2f, $"{near} of the {uranium} uranium ores are in reach without digging");
            int ways = 0;
            foreach (var t in p.Tunnels)
            {
                bool got = false;
                foreach (var w in walked) { float dx = w.x - p.X, dz = w.z - p.Z; if (dx * dx + dz * dz > (p.Wall(t.Angle) * 1.05f + 24f) * (p.Wall(t.Angle) * 1.05f + 24f) && Mathf.Abs(Mathf.DeltaAngle(Mathf.Atan2(dz, dx) * Mathf.Rad2Deg, t.Angle * Mathf.Rad2Deg)) < 25f) { got = true; break; } }
                if (got) ways++;
            }
            Check(ways >= 5, $"{ways} of its {p.Tunnels.Length} tunnels lead out into the hard stone on foot");
        }

        // The chunks of a jungle must be the same whichever of them comes first: four workers make them in any order.
        static void SameWhateverFirst()
        {
            var a = new Land(777); var b = new Land(777);
            var p = a.Gen.Jungles.Nearest(5000, 5000);
            var list = new List<(int, int)>();
            for (int cx = p.X / S - 4; cx <= p.X / S + 4; cx++) for (int cz = p.Z / S - 4; cz <= p.Z / S + 4; cz++) list.Add((cx, cz));
            foreach (var c in list) a.Of(c.Item1, c.Item2);
            list.Reverse();
            foreach (var c in list) b.Of(c.Item1, c.Item2);
            Check(list.All(c => a.Chunks[c].Blocks.SequenceEqual(b.Chunks[c].Blocks)), "the same jungle whichever chunk is made first");
        }

        static void OldWorlds()
        {
            const int seed = 777;
            var fresh = new WorldGenerator(seed).Jungles;
            var p = fresh.Nearest(5000, 5000);
            var other = fresh.At(p.X / Jungles.Grid + 1, p.Z / Jungles.Grid) ?? fresh.At(p.X / Jungles.Grid - 1, p.Z / Jungles.Grid);
            long Edit(int x, int y, int z, BlockType b) => ((long)(x / S * WorldSettings.ChunksPerSide + z / S) * (S * S * Chunk.H) + Chunk.Index(x % S, y, z % S)) * 256 + (byte)b;
            // Somebody has a mine in the middle of where a jungle would come.
            var save = new SaveData { seed = seed, edits = new[] { Edit(p.X + 4, p.Y + 3, p.Z - 2, BlockType.Air), Edit(5000, 420, 5000, BlockType.Planks), Edit(other.X, 400, other.Z, BlockType.Torch) } };
            var land = new Land(seed, save);
            Check(land.Gen.Jungles.At(p.X / Jungles.Grid, p.Z / Jungles.Grid) == null, "an old world: no jungle where somebody had already dug in that hard stone");
            Check(land.Gen.Jungles.At(other.X / Jungles.Grid, other.Z / Jungles.Grid) != null, "but one where nobody had been so deep");
            var c = land.Of(p.X / S, p.Z / S);
            Check(!c.Blocks.Any(b => DeepItems.IsJungle((BlockType)b)) || c.Blocks.Count(b => DeepItems.IsJungle((BlockType)b)) < 40, "and its ground there is not touched");
            // Later digging must not make the next one go away.
            save.edits = save.edits.Append(Edit(other.X, other.Y + 2, other.Z, BlockType.Air)).ToArray();
            var again = new WorldGenerator(seed, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(save)));
            Check(again.Jungles.At(other.X / Jungles.Grid, other.Z / Jungles.Grid) != null && again.Jungles.At(p.X / Jungles.Grid, p.Z / Jungles.Grid) == null, "that stays so when the jungle is dug in later and the world is loaded again");
            var now = new WorldGenerator(seed, new SaveData { seed = seed, jungleLayout = Jungles.Current, edits = new[] { Edit(p.X, p.Y + 3, p.Z, BlockType.Air) } });
            Check(now.Jungles.At(p.X / Jungles.Grid, p.Z / Jungles.Grid) != null, "a new world keeps all of them");
        }

        static void TheMoon()
        {
            var land = new Land(12345);
            var count = new Dictionary<BlockType, int>(); int chunks = 0;
            for (int cx = 470; cx < 482; cx++) for (int cz = 470; cz < 478; cz++)
            {
                chunks++;
                foreach (byte b in land.Of(cx, cz).Blocks) if (DeepItems.IsOre((BlockType)b)) { count.TryGetValue((BlockType)b, out int n); count[(BlockType)b] = n + 1; }
            }
            int N(BlockType b) => count.TryGetValue(b, out int n) ? n : 0;
            Note($"the moon, a chunk: {N(BlockType.PlatinumOre) / (float)chunks:0.0} platinum, {N(BlockType.HeliumOre) / (float)chunks:0.0} helium-3, {N(BlockType.LuniteOre) / (float)chunks:0.0} lunite");
            Check(N(BlockType.PlatinumOre) > N(BlockType.HeliumOre) && N(BlockType.HeliumOre) > N(BlockType.LuniteOre) && N(BlockType.LuniteOre) > 0, "platinum, helium-3 and lunite, in that order");
            Check(N(BlockType.IridiumOre) == 0 && N(BlockType.SilverOre) == 0 && N(BlockType.LithiumOre) == 0, "iridium only comes with the meteors, and nothing of the earth is up there");
            int camps = 0; for (int gx = 80; gx < 92; gx++) for (int gz = 80; gz < 92; gz++) if (MoonOres.Camp(12345, gx, gz) != null) camps++;
            Check(camps >= 12, $"{camps} fields of crystals with guards on the moon");
            // lithium and the new hard ores on earth
            var earth = new Land(2024); chunks = 0; count.Clear();
            int misplaced = 0;
            for (int cx = 200; cx < 210; cx++) for (int cz = 300; cz < 306; cz++)
            {
                chunks++; var c = earth.Of(cx, cz);
                for (int x = 0; x < S; x++) for (int z = 0; z < S; z++) for (int y = 1; y < Chunk.H; y++)
                {
                    var b = (BlockType)c.Blocks[Chunk.Index(x, y, z)];
                    if (!DeepItems.IsOre(b)) continue;
                    count.TryGetValue(b, out int n); count[b] = n + 1;
                    bool deep = y < c.HardTop[x + z * S], regular = !deep && y < c.SoftBottom[x + z * S];
                    if (b == BlockType.LithiumOre ? !regular : !deep) misplaced++;
                }
            }
            Note($"the earth, a chunk: {N(BlockType.LithiumOre) / (float)chunks:0.0} lithium in regular stone, {N(BlockType.SilverOre) / (float)chunks:0.0} silver and {N(BlockType.TungstenOre) / (float)chunks:0.0} tungsten in hard stone");
            Check(misplaced == 0 && N(BlockType.LithiumOre) > chunks * 5 && N(BlockType.SilverOre) > N(BlockType.TungstenOre), $"each in its own stone ({misplaced} misplaced)");
        }

        // ---- making and using things -----------------------------------------------------------------------------------------------------

        static VoxelWorld world;
        static Machines machines;
        static int site;

        public static void Works() => Do("Works", () =>
        {
            Making(); Costs(); Finding(); Suit(); Pictures();
            var root = new GameObject("Deep dark test");
            try
            {
                world = root.AddComponent<VoxelWorld>();
                machines = root.AddComponent<Machines>();
                typeof(Machines).GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(machines, null);
                world.Init(12345, null);
                Furnaces(); Tables(); Racks(); Reactor(); Digging();
            }
            finally { UnityEngine.Object.DestroyImmediate(root); Research.Clear(); }
        });

        static ushort Id(object o) => o is ItemId i ? (ushort)i : (ushort)(BlockType)o;
        static IEnumerable<ushort> Mine()
        {
            for (int b = (int)BlockType.LithiumOre; b <= (int)BlockType.JungleFern; b++) if (Enum.IsDefined(typeof(BlockType), (byte)b) && (DeepItems.IsOre((BlockType)b) || DeepItems.IsMachine((BlockType)b) || DeepItems.IsJungle((BlockType)b))) yield return (ushort)b;
            for (int i = (int)ItemId.LithiumOreChunk; i <= (int)ItemId.StalkerEye; i++) if (Enum.IsDefined(typeof(ItemId), (ushort)i)) yield return (ushort)i;
        }

        static IEnumerable<ushort> Inputs(Recipe r)
        {
            if (r.Pattern == null) return r.Ingredients;
            return r.Pattern.SelectMany(row => row).Where(k => k != '.' && k != ' ').Select(k => r.Key[k]);
        }

        static ItemStack[] Grid(Recipe r, int size) { var g = new ItemStack[size * size]; for (int i = 0; i < g.Length; i++) { ushort id = Recipes.Ingredient(r, i, size); if (id != 0) g[i] = ItemStack.Of(id); } return g; }

        /// <summary>Everything that can be had with what one starts from, the tables and furnaces one can make included.</summary>
        static HashSet<ushort> Reach(IEnumerable<ushort> from)
        {
            var have = new HashSet<ushort>(from);
            bool more = true;
            while (more)
            {
                more = false;
                int table = have.Contains((ushort)BlockType.HugeCraftingTable) ? 5 : 4;
                foreach (var r in Recipes.All)
                    if (!have.Contains(r.Output) && Mathf.Max(r.Width, r.Height) <= table && Inputs(r).All(have.Contains)) { have.Add(r.Output); more = true; }
                foreach (var s in Recipes.Smelting)
                    if (have.Contains(s.Input) && (!s.BlastOnly || have.Contains((ushort)BlockType.BlastFurnace)) && have.Add(s.Output)) more = true;
                foreach (var m in new[] { BlockType.Macerator, BlockType.IndustrialMacerator, BlockType.TitaniumMacerator, BlockType.IngotSmasher })
                    if (have.Contains((ushort)m)) foreach (ushort id in have.ToArray()) if (Machines.ProcessResult(m, id, out var ground, out _) && have.Add(ground)) more = true;
                foreach (ushort id in have.ToArray()) { var plate = Anvil.Plate(id); if (plate != ItemId.None && have.Add((ushort)plate)) more = true; }
            }
            return have;
        }

        /// <summary>What is missing at the very bottom, for a thing that cannot be made.</summary>
        static string Lacks(HashSet<ushort> have, ushort id, HashSet<ushort> seen = null)
        {
            seen ??= new HashSet<ushort>();
            if (!seen.Add(id)) return "(" + ItemInfo.Name(id) + " needs itself)";
            var ways = Recipes.All.Where(r => r.Output == id).Select(Inputs).Concat(Recipes.Smelting.Where(s => s.Output == id).Select(s => (IEnumerable<ushort>)new[] { s.Input })).ToArray();
            if (Anvil.Ingot(id) != ItemId.None) ways = ways.Append(new[] { (ushort)Anvil.Ingot(id) }).ToArray();
            if (ways.Length == 0) return ItemInfo.Name(id) + " (tier " + ItemCatalog.TierOf(id) + ")";
            return string.Join(", ", ways[0].Where(i => !have.Contains(i)).Distinct().Select(i => ItemInfo.Name(id) + " < " + Lacks(have, i, seen)));
        }

        static void Making()
        {
            var clash = new List<string>();
            foreach (var r in Recipes.All)
            {
                int size = r.Pattern == null ? 3 : Mathf.Max(3, Mathf.Max(r.Width, r.Height));
                var made = Recipes.Match(Grid(r, size), size);
                if (Mine().Contains(r.Output) && (made == null || made.Output != r.Output)) clash.Add(ItemInfo.Name(r.Output) + " gives " + (made == null ? "nothing" : ItemInfo.Name(made.Output)));
            }
            Check(clash.Count == 0, "every new recipe gives what it says: " + string.Join("; ", clash));
            var five = Recipes.All.Where(r => Mathf.Max(r.Width, r.Height) == 5).Select(r => r.Output).ToArray();
            Check(five.OrderBy(x => x).SequenceEqual(new[] { Id(ItemId.PowerClaw), Id(BlockType.TitaniumQuarry), Id(BlockType.Rocket), Id(BlockType.AutoCraftingTable5) }.OrderBy(x => x)), "the 5 x 5 table is for the end products only: " + string.Join(", ", five.Select(ItemInfo.Name)));

            // What one finds in each tier, by the item panel's own tiers: whatever no recipe, furnace or anvil makes.
            var made_ = new HashSet<ushort>(Recipes.All.Select(r => r.Output).Concat(Recipes.Smelting.Select(s => s.Output)));
            foreach (ItemId i in Enum.GetValues(typeof(ItemId))) if (Anvil.Plate((ushort)i) != ItemId.None) made_.Add((ushort)Anvil.Plate((ushort)i));
            IEnumerable<ushort> Found(int tier) => ItemBook.Catalogue().Where(i => !made_.Contains(i) && !ItemCatalog.DevOnly(i) && ItemCatalog.TierOf(i) <= tier).Append(Id(ItemId.Stick));   // the first sticks fall out of leaves
            var second = Reach(Found(2));
            foreach (var o in new object[] { ItemId.LithiumCell, ItemId.DataCartridge, BlockType.ResearchTable, BlockType.ServerRack, ItemId.ProcessorBlade, BlockType.ArmorWorkbench, ItemId.PowerHelmet, ItemId.PowerChestplate, ItemId.PowerGreaves, BlockType.AutoCraftingTable })
                if (!second.Contains(Id(o))) Check(false, ItemInfo.Name(Id(o)) + " cannot be made in tier 2: " + Lacks(second, Id(o)));
            Check(second.Contains(Id(ItemId.PowerChestplate)) && second.Contains(Id(BlockType.ResearchTable)), "research and power armor can be made with nothing but tier 1 and 2");
            foreach (var o in new object[] { ItemId.PowerClaw, BlockType.Rocket, BlockType.HugeCraftingTable, BlockType.TitaniumQuarry, BlockType.BlastFurnace, ItemId.AdvancedCartridge, ItemId.TungstenPlate })
                if (second.Contains(Id(o))) Check(false, ItemInfo.Name(Id(o)) + " should not be possible before tier 3");
            var third = Reach(Found(3));
            foreach (var o in new object[] { ItemId.PowerClaw, BlockType.Rocket, BlockType.HugeCraftingTable, BlockType.TitaniumQuarry, BlockType.BlastFurnace, BlockType.AutoCraftingTable4, ItemId.SilverProcessor, ItemId.AdvancedCartridge, ItemId.TungstenBlade })
                if (!third.Contains(Id(o))) Check(false, ItemInfo.Name(Id(o)) + " cannot be made in tier 3: " + Lacks(third, Id(o)));
            Check(third.Contains(Id(ItemId.PowerClaw)) && third.Contains(Id(BlockType.Rocket)), "claw, quarry and rocket can be made without ever being on the moon");
            Check(!third.Contains(Id(BlockType.AutoCraftingTable5)) && !third.Contains(Id(ItemId.IridiumPlate)), "the automatic 5 x 5 table needs the moon");
            var fourth = Reach(Found(4));
            var never = Mine().Where(i => !fourth.Contains(i) && !DeepItems.IsJungle((BlockType)(i < 256 ? i : 0))).Select(ItemInfo.Name).ToArray();
            Check(never.Length == 0, "everything new can be had in the end: " + string.Join(", ", never));
            foreach (var kit in new[] { ItemId.PowerHelmet, ItemId.PowerChestplate, ItemId.PowerGreaves, ItemId.PowerClaw })
                foreach (var u in PowerSuit.Upgrades((ushort)kit))
                {
                    if (u.Costs.Any(cost => cost.Any(c => !fourth.Contains(c.id)))) Check(false, u.Name + " of the " + ItemInfo.Name((ushort)kit) + " needs something nobody can get");
                    if (kit != ItemId.PowerClaw && u.Kind != Upgrade.Oxygen && !u.Costs[0].All(c => second.Contains(c.id))) Check(false, u.Name + " of the " + ItemInfo.Name((ushort)kit) + " cannot begin in tier 2");
                    if (!u.Costs[0].All(c => third.Contains(c.id))) Check(false, u.Name + " cannot begin before the moon");
                }
            Check(third.Contains(Id(ItemId.SilverCircuit)), "the first step of every armor upgrade but oxygen can be paid in tier 2, and oxygen before the first flight");
        }

        // What everything takes in raw ingots, for the balance.
        static readonly Dictionary<ushort, Dictionary<ushort, float>> raw = new Dictionary<ushort, Dictionary<ushort, float>>();
        static Dictionary<ushort, float> Raw(ushort id, int deep = 0)
        {
            if (raw.TryGetValue(id, out var known)) return known;
            var sum = new Dictionary<ushort, float>();
            var one = new Dictionary<ushort, float> { [id] = 1f };
            var ingot = Anvil.Ingot(id);
            if (ingot != ItemId.None) return raw[id] = Raw((ushort)ingot, deep + 1);
            var way = Recipes.All.FirstOrDefault(r => r.Output == id && !Inputs(r).Contains(id) && !Inputs(r).Contains((ushort)ItemId.StalkerEye));
            if (way == null || deep > 24 || Recipes.Smelting.Any(s => s.Output == id)) return raw[id] = one;
            raw[id] = one;   // stops circles
            foreach (ushort i in Inputs(way)) foreach (var e in Raw(i, deep + 1)) { sum.TryGetValue(e.Key, out float n); sum[e.Key] = n + e.Value / way.Count; }
            return raw[id] = sum;
        }

        static string Bill(IEnumerable<(ushort id, float n)> things)
        {
            var sum = new Dictionary<ushort, float>();
            foreach (var t in things) foreach (var e in Raw(t.id)) { sum.TryGetValue(e.Key, out float n); sum[e.Key] = n + e.Value * t.n; }
            return string.Join(", ", sum.Where(e => e.Value >= 1f).OrderByDescending(e => ItemCatalog.TierOf(e.Key)).ThenByDescending(e => e.Value).Take(16).Select(e => $"{e.Value:0} {ItemInfo.Name(e.Key).ToLowerInvariant()}"));
        }

        static void Costs()
        {
            foreach (var o in new object[] { ItemId.PowerHelmet, ItemId.PowerChestplate, ItemId.PowerGreaves, BlockType.ResearchTable, BlockType.ServerRack, ItemId.DataCartridge, ItemId.AdvancedCartridge, BlockType.HugeCraftingTable, ItemId.PowerClaw, BlockType.TitaniumQuarry, BlockType.Rocket, BlockType.AutoCraftingTable5 })
                Note(ItemInfo.Name(Id(o)) + ": " + Bill(new[] { (Id(o), 1f) }));
            foreach (var kit in new[] { ItemId.PowerHelmet, ItemId.PowerChestplate, ItemId.PowerGreaves, ItemId.PowerClaw })
                Note("all upgrades of the " + ItemInfo.Name((ushort)kit) + ": " + Bill(PowerSuit.Upgrades((ushort)kit).SelectMany(u => u.Costs).SelectMany(c => c).Select(c => (c.id, (float)c.n))));
            float Silver(IEnumerable<(ushort, float)> t) { float s = 0f; foreach (var (id, n) in t) if (Raw(id).TryGetValue((ushort)ItemId.SilverIngot, out float v)) s += v * n; return s; }
            float claw = Silver(new[] { (Id(ItemId.PowerClaw), 1f) }), after = Silver(PowerSuit.Upgrades((ushort)ItemId.PowerClaw).SelectMany(u => u.Costs).SelectMany(c => c).Select(c => (c.id, (float)c.n)));
            Check(after > claw * 4f, $"the claw itself is quick to get, its upgrades are the long part: {claw:0} silver against {after:0}");
        }

        static void Finding()
        {
            Research.Clear();
            var slots = new ItemStack[2];
            Check(!Research.Wants(slots), "without a project nothing is calculated");
            Research.Pick(0);
            Check(!Research.Wants(slots), "without a cartridge neither");
            slots[1] = ItemStack.Of(ItemId.DataCartridge, 2);
            Check(Research.Wants(slots), "with one it is");
            var p = Research.Projects[0];
            Research.Work(p.Work * 1.5f, slots);
            Check(slots[1].IsEmpty && Mathf.Abs(Research.WorkOf(0) - p.Work * 1.5f) < .1f && Research.Loaded(0) == 2, "cartridges are used one after the other");
            Research.Work(p.Work * 3f, slots);
            Check(!Research.Done(0) && Mathf.Abs(Research.Share(0) - 2f / p.Cartridges) < .001f && !Research.Wants(slots), "it stops when they run out and forgets nothing");
            var save = new SaveData(); Research.Store(save); Research.Clear();
            Check(Research.Share(0) == 0f && Research.Active < 0, "leaving the world clears it");
            Research.Load(JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(save)));
            Check(Research.Active == 0 && Research.Loaded(0) == 2 && Mathf.Abs(Research.Share(0) - 2f / p.Cartridges) < .001f, "and loading it brings it back");
            Research.Pick(1); Research.Pick(0);
            Check(Mathf.Abs(Research.Share(0) - 2f / p.Cartridges) < .001f, "another project in between costs nothing");
            slots[0] = ItemStack.Of(ItemId.DataCartridge, 10);
            Research.Work(1e6f, slots);
            Check(Research.Done(0) && Research.Active < 0 && slots[0].count == 10 - (p.Cartridges - 2), $"finished with exactly {p.Cartridges} cartridges");
            Research.Pick(0);
            Check(Research.Active < 0, "nobody researches the same thing twice");
            Check(Research.Has(Research.Needs(Id(ItemId.PowerHelmet))) && !Research.Has(Research.Needs(Id(BlockType.Rocket))) && Research.Needs(Id(BlockType.HugeCraftingTable)) == null, "it opens what belongs to it and nothing else");
            var sent = new System.IO.MemoryStream(); Research.Write(new System.IO.BinaryWriter(sent)); sent.Position = 0;
            float share = Research.Share(1); Research.Clear(); Research.Hear(new System.IO.BinaryReader(sent));
            Check(Research.Done(0) && !Research.Done(1) && Research.Share(1) == share && sent.Position == sent.Length, "a friend hears all of it");
            foreach (var r in Research.Projects)
            {
                float alone = r.Total / DeepSettings.TableWork / 60f, one = r.Total / (DeepSettings.TableWork + 4f * DeepSettings.BladeWork) / 60f, four = r.Total / (DeepSettings.TableWork + 16f * DeepSettings.SilverWork) / 60f;
                Note($"{r.Name}: {r.Cartridges} cartridges, {alone:0} min with the table alone, {one:0.0} with one full rack, {four:0.0} with four racks of silver");
            }
            Research.Clear();
        }

        static void Suit()
        {
            var bag = new Inventory();
            foreach (var kit in new[] { ItemId.PowerHelmet, ItemId.PowerChestplate, ItemId.PowerGreaves, ItemId.PowerClaw })
            {
                var st = ItemStack.Of(kit); var all = PowerSuit.Upgrades(st.id);
                Check(all.Length <= 8 && all.All(u => u.Max <= 7 && u.Max >= 2), ItemInfo.Name(st.id) + ": " + string.Join(", ", all.Select(u => u.Name + " " + u.Max)));
                Check(!PowerSuit.Buy(ref st, 0, bag, false) && st.mods == 0, "nothing is given away");
                for (int i = 0; i < all.Length; i++)
                    for (int l = 0; l < all[i].Max; l++)
                    {
                        Array.Clear(bag.Slots, 0, bag.Slots.Length);
                        int at = 0; foreach (var c in all[i].Costs[l]) { int left = c.n; while (left > 0) { int n = Mathf.Min(left, ItemInfo.MaxStackOf(c.id)); bag.Slots[at++] = ItemStack.Of(c.id, n); left -= n; } }
                        var was = st;
                        if (!PowerSuit.Buy(ref st, i, bag, false) || PowerSuit.Level(st, i) != l + 1 || bag.Slots.Any(s => !s.IsEmpty)) Check(false, $"{all[i].Name} {l + 1}: paid exactly and one level up");
                        for (int k = 0; k < all.Length; k++) if (k != i && PowerSuit.Level(st, k) != PowerSuit.Level(was, k)) Check(false, all[i].Name + " changed " + all[k].Name);
                    }
                Check(!PowerSuit.Buy(ref st, 0, bag, true), "and not past the last level");
                var back = JsonUtility.FromJson<PlayerSave>(JsonUtility.ToJson(new PlayerSave { equip = new[] { st } })).equip[0];
                Check(back.mods == st.mods && back.id == st.id, "a save keeps every upgrade");
                Note($"{ItemInfo.Name(st.id)} full: {PowerSuit.CapacityWh(st)} Wh, defence {PowerSuit.Defence(st)}, uses {PowerSuit.Thrift(st):0.00}");
            }
            // the claw's modules
            var claw = ItemStack.Of(ItemId.PowerClaw); var ups = PowerSuit.Upgrades(claw.id);
            Check(PowerSuit.Damage(claw, false) < 8 && PowerSuit.Damage(claw, true) > PowerSuit.Damage(claw, false), $"an empty claw is a poor weapon: {PowerSuit.Damage(claw, false)} against {PowerSuit.Damage(claw, true)}");
            for (int i = 0; i < ups.Length; i++) if (ups[i].Special) while (PowerSuit.Buy(ref claw, i, bag, true)) { }
            Check(PowerSuit.SpecialsOn(claw) == 2, "all three modules can be bought, two are on");
            int off = Enumerable.Range(0, ups.Length).First(i => ups[i].Special && !PowerSuit.On(claw, i)), on = Enumerable.Range(0, ups.Length).First(i => ups[i].Special && PowerSuit.On(claw, i));
            Check(!PowerSuit.Switch(ref claw, off) && PowerSuit.Switch(ref claw, on) && PowerSuit.Switch(ref claw, off) && PowerSuit.SpecialsOn(claw) == 2 && PowerSuit.Working(claw, ups[on].Kind) == 0 && PowerSuit.Working(claw, ups[off].Kind) > 0, "one has to go before another fits");
            // the suit's power
            var eq = new ItemStack[Armor.SlotCount];
            for (int i = 0; i < 3; i++) eq[i] = ItemStack.Of((ItemId)((int)ItemId.PowerHelmet + i));
            int helmet = Array.FindIndex(PowerSuit.Upgrades(eq[0].id), u => u.Kind == Upgrade.Oxygen), jets = Array.FindIndex(PowerSuit.Upgrades(eq[1].id), u => u.Kind == Upgrade.Jets), shield = Array.FindIndex(PowerSuit.Upgrades(eq[1].id), u => u.Kind == Upgrade.Shield);
            PowerSuit.Buy(ref eq[0], helmet, bag, true); PowerSuit.Buy(ref eq[1], jets, bag, true); PowerSuit.Buy(ref eq[1], shield, bag, true);
            Check(PowerSuit.Worn(eq, Upgrade.Oxygen) == 0 && PowerSuit.Worn(eq, Upgrade.Jets) == 0 && PowerSuit.Shielded(20, eq) == 20, "without a charge the suit is only metal");
            eq[2].ChargeWh = 100f;
            Check(PowerSuit.Worn(eq, Upgrade.Oxygen) == 1 && PowerSuit.Worn(eq, Upgrade.Jets) == 1, "the pieces share their power");
            float before = PowerSuit.Charge(eq); int left_ = PowerSuit.Shielded(20, eq);
            Check(left_ < 20 && left_ > 14 && PowerSuit.Charge(eq) < before, $"the shield takes part of a hit, for power: 20 becomes {left_}, {before - PowerSuit.Charge(eq):0.0} Wh");
            for (int i = 0; i < 3; i++) eq[i].ChargeWh = PowerSuit.CapacityWh(eq[i]);
            float full = PowerSuit.Charge(eq); var p = new PlayerState(false); Array.Copy(eq, p.Equip, eq.Length);
            for (int s = 0; s < 600; s++) PowerSuit.Tick(p, 1f, 0f, false, true);
            float airMinutes = full / Mathf.Max(.001f, full - PowerSuit.Charge(p.Equip)) * 10f;
            Check(airMinutes > 12f && airMinutes < 90f, $"a new suit has air for {airMinutes:0} minutes on the moon");
            Array.Copy(eq, p.Equip, eq.Length);
            for (int s = 0; s < 60; s++) PowerSuit.Tick(p, 1f, 1f, false, false);
            Note($"and flies for {full / Mathf.Max(.001f, full - PowerSuit.Charge(p.Equip)):0.0} minutes");
            Check(Armor.TotalDefence(eq) > Armor.TotalDefence(new[] { ItemStack.Of(ItemId.KelvarHelmet), ItemStack.Of(ItemId.KelvarChestplate), ItemStack.Of(ItemId.KelvarGreaves), default, default }), $"it protects more than Kelvar from the start: {Armor.TotalDefence(eq)}");
        }

        static void Pictures()
        {
            var atlas = ItemIcons.Atlas; var seen = new Dictionary<string, string>(); var names = new Dictionary<string, ushort>(); var bad = new List<string>();
            foreach (ushort id in Mine())
            {
                string n = ItemInfo.Name(id);
                if (n.Length < 4 || n.StartsWith("Block") || names.ContainsKey(n) && !n.EndsWith("ore")) bad.Add(id + " is called " + n); names[n] = id;
                if (string.IsNullOrEmpty(DeepItems.Info(id)) && (id < 256 ? DeepItems.IsOre((BlockType)id) || DeepItems.IsMachine((BlockType)id) && id != (ushort)BlockType.HugeCraftingTable : ItemInfo.IsPoweredTool(id) || ItemInfo.Name(id).EndsWith("artridge"))) bad.Add(n + " says nothing about itself");
                if (ItemInfo.Colour(id) == Color.magenta) bad.Add(n + " has no colour");
                if (!ItemIcons.TryGet(id, out var r)) { bad.Add(n + " has no icon"); continue; }
                var px = atlas.GetPixels(Mathf.RoundToInt(r.x * atlas.width), Mathf.RoundToInt(r.y * atlas.height), Mathf.RoundToInt(r.width * atlas.width), Mathf.RoundToInt(r.height * atlas.height));
                int full = 0; var h = new Hash128(); foreach (var c in px) { if (c.a > 0.5f) full++; h.Append(c.r + c.g * 3f + c.b * 7f + c.a); }
                if (full < 40) bad.Add(n + " is almost empty"); if (seen.TryGetValue(h.ToString(), out var twin)) bad.Add(n + " looks like " + twin); seen[h.ToString()] = n;
            }
            Check(bad.Count == 0, "every new thing has a name, a text and a picture of its own: " + string.Join("; ", bad));
        }

        // ---- the machines -------------------------------------------------------------------------------------------------------------------

        static BlockEntity Put(Vector3Int p, BlockType t) { world.SetBlock(p.x, p.y, p.z, t); return machines.Get(p); }
        static Vector3Int Site() { int i = site++; return new Vector3Int(5003 + i % 6 * 14, Chunk.H - 12, 5003 + i / 6 * 12); }
        static void Step(float seconds) { for (int i = 0, n = Mathf.RoundToInt(seconds * 10f); i < n; i++) machines.Step(0.1f); }
        static BlockEntity Fed(BlockType t, out BlockEntity box)
        {
            var p = Site();
            box = Put(p, BlockType.TitaniumBatteryBox); box.Energy = 5000f;
            world.SetBlock(p.x + 1, p.y, p.z, BlockType.TitaniumCable);
            return Put(p + new Vector3Int(2, 0, 0), t);
        }

        static void Furnaces()
        {
            var e = Fed(BlockType.BlastFurnace, out _); e.Slots[0] = ItemStack.Of(ItemId.TungstenOreChunk, 4); Step(Machines.ElectricSmeltTime(e.Slots[0]) / DeepSettings.BlastSpeed + .5f);
            Check(e.Slots[1].id == Id(ItemId.TungstenIngot) && e.Slots[1].count == 1, "the blast furnace melts tungsten");
            foreach (var t in new[] { BlockType.TitaniumFurnace, BlockType.IndustrialElectricFurnace, BlockType.ElectricFurnace })
            {
                e = Fed(t, out _); e.Slots[0] = ItemStack.Of(ItemId.TungstenOreChunk, 4); Step(60f);
                Check(e.Slots[1].IsEmpty && e.Slots[0].count == 4, t + " does not");
            }
            e = Fed(BlockType.TitaniumFurnace, out _); e.Slots[0] = ItemStack.Of(ItemId.SilverOreChunk, 4); Step(16f);
            Check(e.Slots[1].id == Id(ItemId.SilverIngot) && e.Slots[1].count > 0, "silver melts in any electric furnace");
            e = Fed(BlockType.BlastFurnace, out _); e.Slots[0] = ItemStack.Of(ItemId.IronOreChunk, 4); Step(12f);
            Check(e.Slots[1].id == Id(ItemId.IronIngot), "the blast furnace also does iron");
            foreach (var (ore, dust) in new[] { (ItemId.LithiumOreChunk, ItemId.LithiumDust), (ItemId.SilverOreChunk, ItemId.SilverDust), (ItemId.TungstenOreChunk, ItemId.TungstenDust), (ItemId.PlatinumOreChunk, ItemId.PlatinumDust), (ItemId.IridiumOreChunk, ItemId.IridiumDust) })
            {
                e = Fed(BlockType.TitaniumMacerator, out _); e.Slots[0] = ItemStack.Of(ore, 4); Step(8f);
                Check(e.Slots[1].id == (ushort)dust && e.Slots[1].count >= 2, "ground to dust: " + ItemInfo.Name((ushort)ore));
            }
            foreach (var (ingot, plate) in new[] { (ItemId.SilverIngot, ItemId.SilverPlate), (ItemId.TungstenIngot, ItemId.TungstenPlate), (ItemId.PlatinumIngot, ItemId.PlatinumPlate), (ItemId.IridiumIngot, ItemId.IridiumPlate) })
            {
                e = Fed(BlockType.TitaniumSmasher, out _); e.Slots[0] = ItemStack.Of(ingot, 4); Step(6f);
                Check(e.Slots[1].id == (ushort)plate && e.Slots[1].count >= 1, "pressed to plates: " + ItemInfo.Name((ushort)ingot));
            }
        }

        static void Tables()
        {
            // By hand first: what is laid out is what it makes.
            var e = Fed(BlockType.AutoCraftingTable, out _); var bag = new Inventory();
            for (int i = 0; i < 3; i++) e.Slots[i] = ItemStack.Of(ItemId.SilverIngot, 5);
            Step(DeepSettings.AutoSeconds[0] * 2f);
            Check(e.Slots[9].IsEmpty, "an automatic table does nothing before it is started");
            Check(Machines.AutoStart(e, null, bag) && Machines.AutoRecipe(e)?.Output == Id(ItemId.SilverWire), "Start takes the recipe that is laid out");
            Step(DeepSettings.AutoSeconds[0] * 3f + .3f);
            Check(e.Slots[9].id == Id(ItemId.SilverWire) && e.Slots[9].count == 18 && e.Slots[0].count == 2, $"and makes it again and again: {e.Slots[9].count} wires in {DeepSettings.AutoSeconds[0] * 3f:0} s");
            Step(DeepSettings.AutoSeconds[0] * 6f);
            Check(e.Slots[0].IsEmpty && e.Slots[9].count == 30, "until it runs out");
            Check(Inventory.Accepts(e, 0, Id(ItemId.SilverIngot)) && !Inventory.Accepts(e, 4, Id(ItemId.SilverIngot)) && !Inventory.Accepts(e, 0, Id(ItemId.IronIngot)), "each slot keeps its own item");
            var json = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(new SaveData { machines = machines.Export() }));
            var at = e.Pos; machines.Import(json.machines); e = machines.Get(at);
            Check(Machines.AutoRecipe(e)?.Output == Id(ItemId.SilverWire) && e.Slots[9].count == 30, "a saved world remembers the recipe");
            Machines.AutoClear(e);
            Check(Machines.AutoRecipe(e) == null, "Clear lets go of it");

            // Fed and emptied by pipes: crate, pump, pipe, table, pump, pipe, crate.
            var o = Site(); var X = Vector3Int.right;
            var a = Put(o, BlockType.Crate); a.Slots[0] = ItemStack.Of(ItemId.GoldCoil, 3); a.Slots[1] = ItemStack.Of(ItemId.SilverWire, 12); a.Slots[2] = ItemStack.Of(ItemId.IronIngot, 5);
            var pump = Put(o + X, BlockType.ItemPump); pump.Facing = X;
            Put(o + X * 2, BlockType.TransportPipe);
            var table = Put(o + X * 3, BlockType.AutoCraftingTable4);
            var box = Put(o + X * 3 + Vector3Int.forward, BlockType.TitaniumBatteryBox); box.Energy = 4000f;
            var pump2 = Put(o + X * 4, BlockType.ItemPump); pump2.Facing = X;
            Put(o + X * 5, BlockType.TransportPipe);
            var b = Put(o + X * 6, BlockType.Crate);
            var coil = Recipes.All.First(r => r.Output == Id(ItemId.SilverCoil));
            Check(Machines.AutoStart(table, coil, bag), "a 4 x 4 table also takes a 3 x 3 recipe");
            Step(90f);
            int made = b.Slots.Where(s => s.id == Id(ItemId.SilverCoil)).Sum(s => s.count);
            Check(made == 3 && a.Slots.Sum(s => s.id == Id(ItemId.IronIngot) ? s.count : 0) == 5, $"pipes bring what it needs, take away what it makes and leave the rest: {made} coils");
            Check(b.Slots.All(s => s.IsEmpty || s.id == Id(ItemId.SilverCoil)), "and never carry off the ingredients");

            var five = Recipes.All.First(r => r.Output == Id(ItemId.PowerClaw));
            Check(!Machines.AutoStart(table, five, bag), "the claw does not fit a 4 x 4 table");
            e = Fed(BlockType.AutoCraftingTable5, out var fiveBox);
            Check(Machines.AutoStart(e, five, bag), "but the automatic 5 x 5");
            for (int i = 0; i < 25; i++) if (e.Filter[i] > 0) e.Slots[i] = ItemStack.Of((ushort)e.Filter[i], 1);
            fiveBox.Energy = 0f; Step(4f);
            Check(e.Slots[25].IsEmpty, "without power it waits");
            fiveBox.Energy = 5000f; Step(DeepSettings.AutoSeconds[2] + 1f);
            Check(e.Slots[25].id == Id(ItemId.PowerClaw), "with power it makes one");
        }

        static void Racks()
        {
            Research.Clear();
            var p = Site(); var X = Vector3Int.right; var Z = Vector3Int.forward;
            var box = Put(p, BlockType.TitaniumBatteryBox); box.Energy = 5000f;
            for (int i = 1; i <= 6; i++) world.SetBlock(p.x + i, p.y, p.z, BlockType.TitaniumCable);
            var table = Put(p + X * 2 + Z, BlockType.ResearchTable);
            var r1 = Put(p + X * 4 + Z, BlockType.ServerRack); var r2 = Put(p + X * 6 + Z, BlockType.ServerRack);
            Step(1f);
            float idle = box.Energy;
            Check(Mathf.Abs(idle - 5000f) < .01f, "without a project nothing uses power");
            Research.Pick(0); table.Slots[0] = ItemStack.Of(ItemId.DataCartridge, 5);
            Step(10f);
            Check(Mathf.Abs(Research.WorkOf(0) - DeepSettings.TableWork * 10f) < .3f, $"the table alone is slow: {Research.WorkOf(0):0.0} in 10 s");
            for (int i = 0; i < 4; i++) { r1.Slots[i] = ItemStack.Of(ItemId.ProcessorBlade); r2.Slots[i] = ItemStack.Of(ItemId.SilverProcessor); }
            float was = Research.WorkOf(0), wh = box.Energy; Step(10f);
            float each = DeepSettings.TableWork + 4f * DeepSettings.BladeWork + 4f * DeepSettings.SilverWork, watts = DeepSettings.TableW + 4f * DeepSettings.BladeW + 4f * DeepSettings.SilverW;
            Check(Mathf.Abs(Research.WorkOf(0) - was - each * 10f) < each * .3f, $"with two racks {(Research.WorkOf(0) - was) / 10f:0.0} a second (should be {each:0.0})");
            Check(Mathf.Abs((wh - box.Energy) - watts * 10f / 3600f) < watts * .001f, $"for {(wh - box.Energy) * 360f:0} W (should be {watts:0})");
            Check(Mathf.Abs(machines.ResearchSpeed(table, out int racks) - each) < .01f && racks == 2, "the panel says the same");
            was = Research.WorkOf(0); box.Energy = 0f; Step(5f);
            Check(Mathf.Abs(Research.WorkOf(0) - was) < .5f && was > 0f, "without power it stands still and keeps what it has");
            box.Energy = 5000f; Step(5f);
            Check(Research.WorkOf(0) > was + each * 4f, "and goes on when the power is back");
            for (int i = 0; i < 30 && !Research.Done(0); i++) { box.Energy = 5000f; Step(10f); }
            Check(Research.Done(0) && table.Slots[0].IsEmpty, "until it is found out");
            wh = box.Energy; Step(3f);
            Check(Mathf.Abs(wh - box.Energy) < .01f, "then the racks rest");
            Research.Clear();
        }

        static void Reactor()
        {
            var at = Site(); var core = Put(at, BlockType.UraniumReactor); core.Slots[0] = ItemStack.Of(ItemId.HeliumCell, 2);
            Put(at + Vector3Int.right, BlockType.TitaniumBatteryBox); Step(5f);
            Check(core.Slots[0].count == 1 && core.Fuel > DeepSettings.HeliumSeconds - 6f && DeepSettings.HeliumSeconds > TitaniumSettings.RodSeconds * 2f, $"helium-3 runs the reactor: {core.Fuel:0} s left of one cell");
        }

        static void Digging()
        {
            foreach (var b in new[] { BlockType.HardStone, BlockType.TitaniumOre, BlockType.DiamondOre, BlockType.SilverOre, BlockType.TungstenOre, BlockType.UraniumOre })
                Check(Quarry.Allowed(b, Quarry.TitaniumTier) && !Quarry.Allowed(b, Quarry.AdvancedTier) && !Quarry.Allowed(b), b + ": the titanium quarry only");
            Check(Quarry.Allowed(BlockType.LithiumOre, Quarry.AdvancedTier) && !Quarry.Allowed(BlockType.LithiumOre), "lithium from the advanced quarry on");
            Check(!Quarry.Allowed(BlockType.Voltite, Quarry.TitaniumTier) && !Quarry.Allowed(BlockType.Crate, Quarry.TitaniumTier) && !Quarry.Allowed(BlockType.MoonRock, Quarry.TitaniumTier), "Voltite, crates and the moon from none");
            bool Can(BlockType b, ItemId tool) => Mining.BreakTime(b, (ushort)tool, out _, out _);
            foreach (var b in new[] { BlockType.SilverOre, BlockType.TungstenOre, BlockType.PlatinumOre, BlockType.LuniteOre, BlockType.HeliumOre, BlockType.IridiumOre })
                Check(!Can(b, ItemId.IndustrialDrill) && !Can(b, ItemId.RubyPickaxe) && Can(b, ItemId.DiamondDrill) && Can(b, ItemId.PowerClaw), b + " needs a tier 3 drill or the claw");
            Mining.BreakTime(BlockType.HardStone, (ushort)ItemId.PowerClaw, out float claw, out _); Mining.BreakTime(BlockType.HardStone, (ushort)ItemId.DiamondDrill, out float drill, out _);
            Check(claw <= drill * 1.02f, $"hard stone: claw {claw:0.00} s, diamond drill {drill:0.00} s");

            // A quarry on hard stone that lies open: it takes the lot, down to the bottom of the world.
            var origin = new Vector3Int(5219, Chunk.H - 12, 5219); var forward = Vector3Int.forward;
            world.SetBlock(origin.x, origin.y, origin.z, BlockType.TitaniumQuarry);
            var e = machines.Get(origin); var q = e.Quarry = Quarry.Survey(world, origin, forward, BlockType.TitaniumQuarry);
            var kinds = new[] { BlockType.HardStone, BlockType.TitaniumOre, BlockType.SilverOre, BlockType.UraniumOre, BlockType.TungstenOre, BlockType.DiamondOre };
            int put = 0;
            for (int i = 0; i < q.Count; i++)
            {
                var c = q.Cell(i); var chunk = world.GetChunk(c.x / S, c.z / S);
                for (int y = 1; y <= chunk.MaxY; y++) chunk.Blocks[Chunk.Index(c.x % S, y, c.z % S)] = (byte)(y <= 2 ? kinds[(i + y) % kinds.Length] : BlockType.Air);
                put += 2;
            }
            q = e.Quarry = Quarry.Survey(world, origin, forward, BlockType.TitaniumQuarry); q.Started = true;
            Put(origin + Vector3Int.back, BlockType.TitaniumBatteryBox); var power = machines.Get(origin + Vector3Int.back);
            var got = new Dictionary<ushort, int>();
            for (int i = 0; i < put * 2 && !q.Complete; i++)
            {
                power.Energy = 5000f; machines.Step(1f);
                for (int s = 0; s < e.Slots.Length; s++) { if (e.Slots[s].IsEmpty) continue; got.TryGetValue(e.Slots[s].id, out int n); got[e.Slots[s].id] = n + e.Slots[s].count; e.Slots[s] = default; }
            }
            Check(q.Complete && q.Mined >= put * .95f && got.ContainsKey(Id(ItemId.UraniumOreChunk)) && got.ContainsKey(Id(ItemId.SilverOreChunk)) && got.ContainsKey(Id(ItemId.TungstenOreChunk)) && got.ContainsKey(Id(ItemId.TitaniumOreChunk)) && got.ContainsKey(Id(ItemId.Diamond)),
                $"the titanium quarry digs {q.Mined} of {put} blocks of hard stone and ore: {string.Join(", ", got.Select(g => g.Value + " " + ItemInfo.Name(g.Key)))}");
            Check(q.StrokeSeconds < Quarry.AdvancedSeconds && q.PowerDraw == DeepSettings.QuarryW, $"one block every {q.StrokeSeconds:0.00} s for {q.PowerDraw:0} W");
        }
    }
}
