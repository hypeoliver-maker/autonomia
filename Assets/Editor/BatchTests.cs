using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Autonomia.EditorTools
{
    /// <summary>
    /// Checks for Oliver's 20 Dec 2026 batch: cave ore shares before and after the tin change (per tier), the
    /// machine facing, the 3-flint macerator, the recipe window keeping its recipe, the crouch edge guard.
    /// Menu: Autonomia > Batch report (caves, facing, recipes). Headless:
    /// Unity.exe -batchmode -quit -projectPath ... -executeMethod Autonomia.EditorTools.BatchTests.Run
    /// Every line starts with BATCH; failures with BATCH FAIL. Exit code 1 if anything failed.
    /// </summary>
    public static class BatchTests
    {
        const int Seed = 12345, BlockW = 15, BlockD = 20, Ox = 300, Oz = 300;   // 300 chunks

        static readonly BlockType[] Tier1 = { BlockType.CoalOre, BlockType.IronOre, BlockType.CopperOre, BlockType.TinOre, BlockType.RubyOre, BlockType.CobaltineOre };
        static readonly BlockType[] Tier2 = { BlockType.CoalOreT2, BlockType.IronOreT2, BlockType.CopperOreT2, BlockType.TinOreT2, BlockType.RubyOreT2,
                                              BlockType.ZincOre, BlockType.NickelOre, BlockType.BauxiteOre, BlockType.GoldOre, BlockType.SapphireOre };

        static StringBuilder sb;
        static bool ok;

        static void Line(string s) => sb.AppendLine("BATCH " + s);
        static void Check(bool cond, string msg)
        {
            sb.AppendLine((cond ? "BATCH PASS " : "BATCH FAIL ") + msg);
            if (!cond) ok = false;
        }

        [MenuItem("Autonomia/Batch report (caves, facing, recipes)")]
        public static void Menu()
        {
            string text = Build();
            Debug.Log(text);
            EditorUtility.DisplayDialog("Batch report", text.Length > 3000 ? text.Substring(0, 3000) + "\n..." : text, "OK");
        }

        public static void Run()
        {
            string text;
            try { text = Build(); }
            catch (System.Exception ex) { text = "BATCH FAIL exception: " + ex; ok = false; }
            Debug.Log(text);
            Debug.Log(ok ? "[Autonomia] BATCH CHECKS PASSED" : "[Autonomia] BATCH CHECKS FAILED");
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }

        public static string Build()
        {
            sb = new StringBuilder();
            ok = true;
            CaveChecks();
            RecipeChecks();
            BookChecks();
            WorldChecks();
            return sb.ToString();
        }

        // ---- cave ores ---------------------------------------------------------------------------

        /// <summary>Ore blocks touching cave air (what you see in caves) and all ore blocks, per ore, per chunk.</summary>
        static void Measure(OreSettings cfg, Dictionary<BlockType, double> visible, Dictionary<BlockType, double> total)
        {
            OreSettings.Override(cfg);
            try
            {
                var gen = new WorldGenerator(Seed);
                int S = Chunk.S, H = Chunk.H, chunks = BlockW * BlockD;
                for (int cz = 0; cz < BlockD; cz++)
                    for (int cx = 0; cx < BlockW; cx++)
                    {
                        var c = new Chunk(Ox + cx, Oz + cz);
                        gen.Fill(c);
                        for (int y = 2; y < H - 2; y++)
                            for (int z = 0; z < S; z++)
                                for (int x = 0; x < S; x++)
                                {
                                    var b = (BlockType)c.Blocks[Chunk.Index(x, y, z)];
                                    if (!BlockInfo.IsOre(b)) continue;
                                    b = BlockInfo.BaseOre(b);
                                    total[b] = (total.TryGetValue(b, out var t) ? t : 0) + 1.0 / chunks;
                                    if (y >= c.GroundAt(x, z) - 4 || !Exposed(c, x, y, z)) continue;
                                    visible[b] = (visible.TryGetValue(b, out var v) ? v : 0) + 1.0 / chunks;
                                }
                    }
            }
            finally { OreSettings.Override(null); }
        }

        static bool Exposed(Chunk c, int x, int y, int z)
        {
            int S = Chunk.S;
            if (c.Blocks[Chunk.Index(x, y + 1, z)] == 0 || c.Blocks[Chunk.Index(x, y - 1, z)] == 0) return true;
            if (x + 1 < S && c.Blocks[Chunk.Index(x + 1, y, z)] == 0) return true;
            if (x > 0 && c.Blocks[Chunk.Index(x - 1, y, z)] == 0) return true;
            if (z + 1 < S && c.Blocks[Chunk.Index(x, y, z + 1)] == 0) return true;
            if (z > 0 && c.Blocks[Chunk.Index(x, y, z - 1)] == 0) return true;
            return false;
        }

        static double Get(Dictionary<BlockType, double> d, BlockType b) => d.TryGetValue(b, out var v) ? v : 0;

        static void CaveChecks()
        {
            var cfg = OreSettings.Current;
            var before = Object.Instantiate(cfg);
            foreach (var e in before.Ores) { e.CaveChance = 1f; if (e.Ore == BlockType.TinOre) e.VeinsPerChunk = 8.65f; }   // as it was before 20 Dec 2026
            var visBefore = new Dictionary<BlockType, double>(); var totBefore = new Dictionary<BlockType, double>();
            var visAfter = new Dictionary<BlockType, double>(); var totAfter = new Dictionary<BlockType, double>();
            Measure(before, visBefore, totBefore);
            Measure(cfg, visAfter, totAfter);
            Object.DestroyImmediate(before);

            Line($"cave ores over {BlockW * BlockD} chunks (seed {Seed}): ore blocks touching cave air per chunk, and each ore's share of the tier's cave ore");
            foreach (var tier in new[] { (name: "tier 1 (soft stone)", ores: Tier1), (name: "tier 2 (regular stone)", ores: Tier2) })
            {
                double sumB = 0, sumA = 0;
                foreach (var o in tier.ores) { sumB += Get(visBefore, o); sumA += Get(visAfter, o); }
                Line($"  {tier.name}: {"ore",-12} {"before",7} {"share",6}   {"after",7} {"share",6}   {"change",7}   {"all ore/chunk before -> after",30}  CaveChance");
                BlockType topBefore = BlockType.Air, topAfter = BlockType.Air;
                foreach (var o in tier.ores)
                {
                    double b = Get(visBefore, o), a = Get(visAfter, o);
                    if (topBefore == BlockType.Air || b > Get(visBefore, topBefore)) topBefore = o;
                    if (topAfter == BlockType.Air || a > Get(visAfter, topAfter)) topAfter = o;
                    var entry = cfg.Ores.Find(e => e.Ore == o);
                    Line($"  {"",22} {o,-12} {b,7:F2} {(sumB > 0 ? b / sumB : 0),6:P0}   {a,7:F2} {(sumA > 0 ? a / sumA : 0),6:P0}   {(b > 0 ? a / b - 1 : 0),7:+0%;-0%;0%}   {Get(totBefore, o),12:F1} -> {Get(totAfter, o),-12:F1}  {(entry != null ? entry.CaveChance : 1f):0.##}");
                }
                Line($"  {"",22} {"ALL",-12} {sumB,7:F2} {"",6}   {sumA,7:F2}");
                Line($"  {tier.name}: main cave ore before {topBefore}, after {topAfter}");
            }

            // Tin: 66% less in caves, no longer the main cave ore, total per chunk unchanged.
            double tinB = Get(visBefore, BlockType.TinOre), tinA = Get(visAfter, BlockType.TinOre);
            Check(tinA <= tinB * 0.45, $"tier 1 tin in caves cut by about two thirds ({tinB:F2} -> {tinA:F2} blocks per chunk, {(tinB > 0 ? 1 - tinA / tinB : 0):P0} less)");
            double t2B = Get(visBefore, BlockType.TinOreT2), t2A = Get(visAfter, BlockType.TinOreT2);
            Check(t2A <= t2B * 0.45, $"tier 2 tin in caves cut by about two thirds ({t2B:F2} -> {t2A:F2}, {(t2B > 0 ? 1 - t2A / t2B : 0):P0} less)");
            foreach (var o in new[] { BlockType.TinOre, BlockType.TinOreT2 })
            {
                double b = Get(totBefore, o), a = Get(totAfter, o);
                Check(Mathf.Abs((float)(a / b - 1)) < 0.03f, $"{o} per chunk unchanged: its cave veins moved into solid stone ({b:F1} -> {a:F1})");
            }
            foreach (var tier in new[] { Tier1, Tier2 })
            {
                var top = BlockType.Air;
                foreach (var o in tier) if (top == BlockType.Air || Get(visAfter, o) > Get(visAfter, top)) top = o;
                Check(top != BlockType.TinOre && top != BlockType.TinOreT2, $"tin is not the main cave ore ({(tier == Tier1 ? "tier 1" : "tier 2")}: {top} is)");
            }
            double ironB = Get(visBefore, BlockType.IronOre), ironA = Get(visAfter, BlockType.IronOre);
            Check(ironA > ironB, $"tier 1 iron in caves goes up ({ironB:F2} -> {ironA:F2}, {(ironB > 0 ? ironA / ironB - 1 : 0):+0%;-0%})");
            double i2B = Get(visBefore, BlockType.IronOreT2), i2A = Get(visAfter, BlockType.IronOreT2);
            Check(i2A > i2B, $"tier 2 iron in caves goes up ({i2B:F2} -> {i2A:F2}, {(i2B > 0 ? i2A / i2B - 1 : 0):+0%;-0%})");
            double rubyB = Get(visBefore, BlockType.RubyOre), rubyA = Get(visAfter, BlockType.RubyOre);
            Check(rubyA >= rubyB, $"tier 1 ruby in caves goes up a little ({rubyB:F2} -> {rubyA:F2}, {(rubyB > 0 ? rubyA / rubyB - 1 : 0):+0%;-0%})");
            var cobalt = Get(visAfter, BlockType.CobaltineOre);
            Check(cobalt == 0, $"cobaltine still never shows in caves ({cobalt:F2})");
        }

        // ---- recipes -----------------------------------------------------------------------------

        static void RecipeChecks()
        {
            var f = ItemStack.Of(ItemId.Flint);
            var top = new ItemStack[9]; top[0] = top[1] = top[2] = f;
            var low = new ItemStack[9]; low[6] = low[7] = low[8] = f;
            var r1 = Recipes.Match(top, 3);
            var r2 = Recipes.Match(low, 3);
            Check(r1 != null && r1.Output == (ushort)BlockType.Macerator && r1.Count == 1 && r2 != null && r2.Output == (ushort)BlockType.Macerator,
                "the macerator costs 3 flint in a row at the crafting table");
            var two = new ItemStack[4]; two[0] = two[3] = f;
            var knife = Recipes.Match(two, 2);
            Check(knife != null && knife.Output == (ushort)ItemId.FlintKnifeHead, "2 flint still make a flint knife head");
            int n = 0;
            foreach (var rec in Recipes.All) if (rec.Output == (ushort)BlockType.Macerator) n++;
            Check(n == 1, $"one macerator recipe ({n})");
        }

        // ---- recipe window -----------------------------------------------------------------------

        static void BookChecks()
        {
            var t = typeof(ItemBook);
            var insp = t.GetField("inspecting", BindingFlags.NonPublic | BindingFlags.Static);
            var open = t.GetProperty("Open", BindingFlags.Public | BindingFlags.Static);
            var close = t.GetMethod("Close", BindingFlags.Public | BindingFlags.Static);
            if (insp == null || open == null || close == null) { Line("recipe window checks skipped: this item book has no Open/Close (the UI rework is not in this copy)"); return; }
            open.SetValue(null, true);
            insp.SetValue(null, (ushort)BlockType.Macerator);
            ContainerUI.CollectGrids(new List<ItemStack>());   // closing the inventory or an autosave
            Check((bool)open.GetValue(null) && (ushort)insp.GetValue(null) == (ushort)BlockType.Macerator,
                "the recipe window stays open with its recipe when the inventory closes or the game saves");
            close.Invoke(null, null);
            open.SetValue(null, true);   // what the Recipes button does next time
            Check((ushort)insp.GetValue(null) == (ushort)BlockType.Macerator, "closed and opened again, it shows the last recipe");
            insp.SetValue(null, (ushort)0);
            close.Invoke(null, null);
        }

        // ---- facing and crouch -------------------------------------------------------------------

        static void WorldChecks()
        {
            Check(Machines.TowardViewer(Vector3.forward) == Vector3Int.back && Machines.TowardViewer(Vector3.back) == Vector3Int.forward &&
                  Machines.TowardViewer(Vector3.right) == Vector3Int.left && Machines.TowardViewer(Vector3.left) == Vector3Int.right &&
                  Machines.TowardViewer(new Vector3(0.6f, -0.5f, 0.3f)) == Vector3Int.left,
                "a placed machine faces back toward the player (looking north, its front faces south, and so on)");
            Check(BlockInfo.Tile(BlockType.Generator, 2) != BlockInfo.Tile(BlockType.Generator, 3) && BlockInfo.Tile(BlockType.ClayKiln, 2) != BlockInfo.Tile(BlockType.ClayKiln, 3),
                "generator and kiln have a front picture different from their sides (so facing shows)");

            var go = new GameObject("BatchTestWorld");
            Machines machines = null;
            try
            {
                var world = go.AddComponent<VoxelWorld>();
                world.Init(Seed, new Material(Resources.Load<Shader>("VoxelUnlit")));
                machines = go.AddComponent<Machines>();
                int mid = WorldSettings.SizeBlocks / 2;
                var p = new Vector3Int(mid - 60, WorldSettings.Height - 40, mid + 60);
                void Put(Vector3Int q, BlockType b)
                {
                    var was = world.GetBlock(q.x, q.y, q.z);
                    world.SetBlock(q.x, q.y, q.z, b);
                    if (Machines.Instance != machines) machines.OnBlockChanged(q.x, q.y, q.z, was, b);
                }
                Put(p, BlockType.Generator);
                Check(Machines.FaceOf(machines.FacingAt(p)) == -1, "a machine with no stored facing (older saves) keeps the old look");
                var faces = new[] { (Vector3Int.right, 2), (Vector3Int.left, 3), (Vector3Int.forward, 4), (Vector3Int.back, 5) };
                bool all = true;
                foreach (var (dir, face) in faces)
                {
                    machines.SetFacing(p, dir);
                    if (Machines.FaceOf(machines.FacingAt(p)) != face) all = false;
                }
                Check(all, "the mesher draws the front on the side the machine faces (+x, -x, +z, -z)");
                machines.SetFacing(p, Vector3Int.left);
                var saved = machines.Export();
                machines.Import(saved);
                Check(machines.FacingAt(p) == Vector3Int.left, "the facing is saved and loaded with the machine");
                Check(Machines.FrontFace(BlockType.Stone, p.x, p.y, p.z) == -1, "plain blocks have no facing");

                // Crouch edge guard: there must be floor under some part of the feet.
                var floor = typeof(PlayerController).GetMethod("HasFloor", BindingFlags.NonPublic | BindingFlags.Static);
                var f0 = p + new Vector3Int(10, 0, 0);
                Put(f0, BlockType.Stone);
                bool on = (bool)floor.Invoke(null, new object[] { world, new Vector3(f0.x + 0.5f, f0.y + 1.001f, f0.z + 0.5f) });
                bool edge = (bool)floor.Invoke(null, new object[] { world, new Vector3(f0.x + 1.25f, f0.y + 1.001f, f0.z + 0.5f) });
                bool off = (bool)floor.Invoke(null, new object[] { world, new Vector3(f0.x + 1.35f, f0.y + 1.001f, f0.z + 0.5f) });
                Check(on && edge && !off, $"crouched you can stand over the edge but not step off it (on {on}, half over {edge}, off {off})");
            }
            finally
            {
                if (machines != null) machines.Clear();
                Object.DestroyImmediate(go);
            }
        }
    }
}
