using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Autonomia.EditorTools
{
    /// <summary>
    /// Roof spikes, pillars, half blocks and cave pebbles (World/CaveDetails.cs, amounts in CaveDetailSettings). Headless:
    /// Unity.exe -batchmode -quit -projectPath ... -executeMethod Autonomia.EditorTools.CaveDetailTests.Run
    /// </summary>
    public static class CaveDetailTests
    {
        const int S = Chunk.S, R = 6;
        static StringBuilder sb;
        static bool ok;

        static void Check(bool cond, string msg) { sb.AppendLine((cond ? "DETAIL PASS " : "DETAIL FAIL ") + msg); if (!cond) ok = false; }

        public static void Run()
        {
            sb = new StringBuilder(); ok = true;
            try { Blocks(); foreach (int seed in new[] { 12345, 777 }) World(seed); OldWorld(); Hanging(); Quarries(); }
            catch (System.Exception ex) { ok = false; sb.AppendLine("DETAIL FAIL exception: " + ex); }
            CaveDetails.Enabled = true;
            UnityEngine.Debug.Log(sb.ToString());
            UnityEngine.Debug.Log(ok ? "[Autonomia] CAVE DETAIL CHECKS PASSED" : "[Autonomia] CAVE DETAIL CHECKS FAILED");
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }

        static SaveData NewSave(int seed) => new SaveData { seed = seed, oreLayout = OreLayout.Current, dungeonLayout = DungeonLayout.Current, detailLayout = DetailLayout.Current };

        static VoxelWorld Make(SaveData save, bool details)
        {
            CaveDetails.Enabled = details;
            var w = new GameObject("details").AddComponent<VoxelWorld>();
            w.Init(save.seed, new Material(Resources.Load<Shader>("VoxelUnlit")), save);
            return w;
        }

        static void Blocks()
        {
            Check((int)BlockType.GrassHalf == 162 && (int)BlockType.HardStonePebble == 169, "the new blocks keep their saved ids (162 to 169)");
            foreach (var whole in new[] { BlockType.Grass, BlockType.Dirt, BlockType.SoftStone, BlockType.Stone, BlockType.HardStone })
            {
                var half = HalfBlocks.HalfOf(whole);
                Check(HalfBlocks.IsHalf(half) && HalfBlocks.FullOf(half) == whole && BlockInfo.IsSolid(half) && !BlockInfo.IsOpaque(half) && BlockInfo.IsTargetable(half) && ItemInfo.Name((ushort)half).Length > 3, whole + " has a half block");
                var drops = new List<ItemStack>();
                Mining.Drops(half, 1, 2, 3, drops);
                Check(drops.Count == 1 && drops[0].id == (ushort)(whole == BlockType.Grass ? BlockType.DirtHalf : half), "breaking it gives it back");
                if (whole == BlockType.Grass) continue;
                var g = new ItemStack[9]; g[4] = ItemStack.Of(whole);
                var cut = Recipes.Match(g, 3);
                Check(cut != null && cut.Output == (ushort)half && cut.Count == 2, "one block makes two halves");
                g[4] = ItemStack.Of(half); g[5] = ItemStack.Of(half);
                var join = Recipes.Match(g, 3);
                Check(join != null && join.Output == (ushort)whole && join.Count == 1, "two halves make the block again");
            }
            Check(!BlockInfo.IsSolid(BlockType.RoofSpike) && BlockInfo.IsTargetable(BlockType.RoofSpike), "a spike stops nobody but can be aimed at");
            var spike = new List<ItemStack>(); Mining.Drops(BlockType.RoofSpike, 1, 2, 3, spike);
            Check(spike.Count == 1 && spike[0].id == (ushort)BlockType.RoofSpike && Mining.BreakTime(BlockType.RoofSpike, 0, out _, out _), "a spike breaks by hand and gives itself");
        }

        static void World(int seed)
        {
            int mid = WorldSettings.SizeBlocks / 2 / S + 20;
            var with = Make(NewSave(seed), true);
            for (int z = -R; z <= R; z++) for (int x = -R; x <= R; x++) with.GetChunk(mid + x, mid + z);
            var again = Make(NewSave(seed), true);
            for (int z = R; z >= -R; z--) for (int x = R; x >= -R; x--) again.GetChunk(mid + x, mid + z);
            var bare = Make(NewSave(seed), false);
            for (int z = -R; z <= R; z++) for (int x = -R; x <= R; x++) bare.GetChunk(mid + x, mid + z);
            CaveDetails.Enabled = true;

            int differ = 0, overwrote = 0, spikes = 0, longest = 0, wrongRoof = 0, low = 0, tier = 0, halves = 0, badHalf = 0, tight = 0, surfaceHalves = 0, steps = 0, pebbles = 0, badPebble = 0, stone = 0, inBuilt = 0, floors = 0, roofs = 0, open = 0;
            var lengths = new int[RoofSpikes.Longest + 1];
            for (int cz = mid - R; cz <= mid + R; cz++)
                for (int cx = mid - R; cx <= mid + R; cx++)
                {
                    var a = with.GetChunk(cx, cz); var b = bare.GetChunk(cx, cz); var o = again.GetChunk(cx, cz);
                    for (int z = 0; z < S; z++)
                        for (int x = 0; x < S; x++)
                        {
                            int ht = a.HardTop[x + z * S], sbm = a.SoftBottom[x + z * S], ground = a.GroundAt(x, z);
                            if (a.GroundAt(x - 1, z) == ground + 1 || a.GroundAt(x + 1, z) == ground + 1 || a.GroundAt(x, z - 1) == ground + 1 || a.GroundAt(x, z + 1) == ground + 1) steps++;
                            for (int y = 1; y < Chunk.H - 3; y++)
                            {
                                int i = Chunk.Index(x, y, z);
                                var t = (BlockType)a.Blocks[i]; var was = (BlockType)b.Blocks[i];
                                if (a.Blocks[i] != o.Blocks[i]) differ++;
                                if (was == BlockType.Air && y < ground - 4 && y >= ht && y < sbm)
                                {
                                    open++;
                                    if ((BlockType)b.Blocks[i - S * S] == BlockType.Stone) floors++;
                                    if ((BlockType)b.Blocks[i + S * S] == BlockType.Stone) roofs++;
                                }
                                if (t == was) continue;
                                if (was != BlockType.Air && was != BlockType.CaveMushroom && !(was == BlockType.Lava && t == BlockType.Stone)) overwrote++;
                                var over = (BlockType)a.Blocks[i + S * S]; var under = (BlockType)a.Blocks[i - S * S];
                                if (BlockInfo.IsSolid(t) && (CaveDetails.BuiltNear(b, x, y, z, 2, 1, 2, true) || HalfBlocks.IsHalf(t) && with.Sites.Guards.Inside(new Vector3Int(cx * S + x, y, cz * S + z)))) inBuilt++;
                                if (t == BlockType.RoofSpike)
                                {
                                    spikes++;
                                    if (y < ht || y >= sbm) tier++;
                                    if (over != BlockType.RoofSpike)
                                    {
                                        if (!BlockInfo.IsOpaque(over)) wrongRoof++;
                                        int n = 1; while (a.Blocks[i - n * S * S] == (byte)BlockType.RoofSpike) n++;
                                        lengths[n]++; longest = Mathf.Max(longest, n);
                                        for (int k = 0; k < 3; k++) if (BlockInfo.IsSolid((BlockType)a.Blocks[i - (n + k) * S * S]) && !HalfBlocks.IsHalf((BlockType)a.Blocks[i - (n + k) * S * S])) { low++; break; }
                                    }
                                }
                                else if (HalfBlocks.IsHalf(t))
                                {
                                    halves++;
                                    if (y == ground + 1) surfaceHalves++;
                                    if (HalfBlocks.FullOf(t) != under) badHalf++;
                                    if (BlockInfo.IsSolid(over) || BlockInfo.IsSolid((BlockType)a.Blocks[i + 2 * S * S])) tight++;
                                }
                                else if (BlockInfo.IsStonePebble(t))
                                {
                                    pebbles++;
                                    if (under != (t == BlockType.StonePebble ? BlockType.SoftStone : t == BlockType.RegularStonePebble ? BlockType.Stone : BlockType.HardStone)) badPebble++;
                                }
                                else if (t == BlockType.Stone) { stone++; if (y < ht - 16 || y >= sbm + 16) tier++; }
                                else if (t != BlockType.CaveMushroom && was != BlockType.CaveMushroom) overwrote++;   // mushrooms come last and take the room that is left
                            }
                        }
                }
            Check(differ == 0, $"seed {seed}: the same world whichever chunk comes first ({differ} blocks differ)");
            Check(overwrote == 0, $"nothing that was there is changed ({overwrote})");
            Check(tier == 0 && wrongRoof == 0, $"spikes hang from rock in the tier 2 caves only ({tier} outside, {wrongRoof} loose)");
            Check(low == 0, $"you can walk under every spike ({low} too low)");
            Check(badHalf == 0 && tight == 0, $"half blocks lie on their own kind with room over them ({badHalf} wrong, {tight} tight)");
            Check(badPebble == 0, "pebbles are of the stone they lie on");
            Check(inBuilt == 0, $"nothing solid against anything goblins built ({inBuilt})");
            int count = lengths.Sum(), centre = mid * S + 10;
            var pillars = with.Details.PillarsNear(centre, centre, (R - 1) * S).ToList();
            int plugged = pillars.Count(p => with.Sites.Dungeons.Walkways.Near(p.X, p.Z, 1).Any(w => Mathf.Abs(w.x - p.X) < 4 && Mathf.Abs(w.z - p.Z) < 4));
            Check(plugged == 0, "no pillar stands in a walkway");
            sb.AppendLine($"DETAIL note seed {seed}, {(2 * R + 1) * (2 * R + 1)} chunks: {count} spikes on {roofs} roof blocks ({100f * count / Mathf.Max(1, roofs):0.0} of 100), longest {longest}, lengths {string.Join(" ", lengths.Skip(1).Take(16))}; {pillars.Count} pillars ({string.Join(" ", pillars.Select(p => p.Roof - p.Floor + 1 + "x" + p.R.ToString("0.0")).Take(20))}), {stone} blocks of stone; " +
                          $"{surfaceHalves} halves on {steps} surface steps ({100f * surfaceHalves / Mathf.Max(1, steps):0.0} of 100), {halves - surfaceHalves} in caves; {pebbles} pebbles; {floors} tier 2 floor blocks");
            foreach (var p in pillars.Take(3)) sb.AppendLine($"DETAIL note pillar at {p.X} {p.Floor} {p.Z}, up to {p.Roof}");
            Check(count > 100 && longest >= 8 && pillars.Count > 2 && surfaceHalves > 20 && halves > surfaceHalves && pebbles > 20, "there is some of everything");
            Check(surfaceHalves < steps * 0.35f && pebbles < 0.02f * floors * 3, "and not too much");

            // The time all this takes, in the same run on the same chunks.
            double Time(bool on)
            {
                var w = Make(NewSave(seed), on);
                var clock = Stopwatch.StartNew();
                for (int z = 0; z < 8; z++) for (int x = 0; x < 8; x++) w.GetChunk(mid - 60 + x, mid + z);
                double ms = clock.Elapsed.TotalMilliseconds / 64;
                Object.DestroyImmediate(w.gameObject);
                return ms;
            }
            Time(true);
            double off = System.Math.Min(Time(false), Time(false)), onMs = System.Math.Min(Time(true), Time(true));
            CaveDetails.Enabled = true;
            Check(onMs < off * 1.25 + 0.5, $"making a chunk takes {onMs:0.00} ms with the details and {off:0.00} ms without");
            foreach (var w in new[] { with, again, bare }) Object.DestroyImmediate(w.gameObject);
        }

        // A world from before: what somebody has seen or changed stays, the rest gets the details.
        static void OldWorld()
        {
            int c = WorldSettings.SizeBlocks / 2 / S + 20;
            var save = NewSave(12345);
            save.detailLayout = null;
            save.hasPlayer = true; save.x = c * S + 10; save.y = 400; save.z = c * S + 10;
            var old = Make(save, true); var layout = save.detailLayout;
            Check(!string.IsNullOrEmpty(layout) && layout != DetailLayout.Current, "an older world remembers where it stays as it was");
            old.GetChunk(c, c); old.GetChunk(c + 60, c);
            var bare = Make(NewSave(12345), false);
            bool same = old.GetChunk(c, c).Blocks.SequenceEqual(bare.GetChunk(c, c).Blocks), changed = !old.GetChunk(c + 60, c).Blocks.SequenceEqual(bare.GetChunk(c + 60, c).Blocks);
            Check(same && changed, "the caves somebody knows are untouched, new land gets the details");
            CaveDetails.Enabled = true;
            var copy = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(save));
            var friend = Make(copy, true);
            Check(copy.detailLayout == layout && friend.GetChunk(c, c).Blocks.SequenceEqual(old.GetChunk(c, c).Blocks) && friend.GetChunk(c + 60, c).Blocks.SequenceEqual(old.GetChunk(c + 60, c).Blocks), "and it is the same after loading it again or in a friend's game");
            foreach (var w in new[] { old, bare, friend }) Object.DestroyImmediate(w.gameObject);
        }

        static void Hanging()
        {
            var w = Make(NewSave(5), true);
            int x = WorldSettings.SizeBlocks / 2 + 3, z = x, y = 600;
            w.GetChunk(x / S, z / S);
            w.SetBlock(x, y, z, BlockType.Stone);
            Check(RoofSpikes.HoldsAt(w, new Vector3Int(x, y - 1, z)) && !RoofSpikes.HoldsAt(w, new Vector3Int(x, y - 3, z)), "a spike needs something to hang from");
            for (int k = 1; k <= 6; k++) w.SetBlock(x, y - k, z, BlockType.RoofSpike);
            float thick = RoofSpikes.Reach(w, new Vector3Int(x, y - 1, z)), thin = RoofSpikes.Reach(w, new Vector3Int(x, y - 6, z));
            Check(thick > thin, $"it is thick at the roof and thin at the tip ({thick:0.00} {thin:0.00})");
            var mesh = ChunkMesher.Build(w.GetChunk(x / S, z / S), w);
            Check(mesh.vertexCount > 0 && mesh.vertices.All(v => !float.IsNaN(v.x + v.y + v.z)), "and it can be drawn");
            Object.DestroyImmediate(mesh);
            w.SetBlock(x, y - 3, z, BlockType.Air);
            Check(w.GetBlock(x, y - 2, z) == BlockType.RoofSpike && w.GetBlock(x, y - 4, z) == BlockType.Air && w.GetBlock(x, y - 6, z) == BlockType.Air, "breaking the middle takes the lower part with it");
            w.SetBlock(x, y, z, BlockType.Air);
            Check(w.GetBlock(x, y - 1, z) == BlockType.Air && w.GetBlock(x, y - 2, z) == BlockType.Air, "without its roof the rest comes off too");
            Object.DestroyImmediate(w.gameObject);
        }

        // Both quarries dig to the end over half blocks and pebbles, right down to where their stone stops.
        static void Quarries()
        {
            foreach (var kind in new[] { BlockType.Quarry, BlockType.AdvancedQuarry })
            {
                var w = Make(NewSave(12345), false);
                var machines = w.gameObject.AddComponent<Machines>();
                typeof(Machines).GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(machines, null);
                bool deep = kind == BlockType.AdvancedQuarry;
                var at = new Vector3Int(5219, Chunk.H - 12, 5219);
                w.SetBlock(at.x, at.y, at.z, kind);
                var q = Quarry.Survey(w, at, Vector3Int.forward, kind);
                // The two layers over the stone it may not take.
                var low = deep ? new[] { BlockType.HardStoneHalf, BlockType.HardStonePebble, BlockType.Stone, BlockType.Stone } : new[] { BlockType.StoneHalf, BlockType.RegularStonePebble, BlockType.SoftStone, BlockType.SoftStone };
                var high = deep ? new[] { BlockType.Air, BlockType.Air, BlockType.StoneHalf, BlockType.RegularStonePebble } : new[] { BlockType.Air, BlockType.Air, BlockType.SoftStoneHalf, BlockType.StonePebble };
                for (int i = 0; i < q.Count; i++)
                {
                    var p = q.Cell(i);
                    var c = w.GetChunk(p.x / S, p.z / S);
                    int lx = p.x % S, lz = p.z % S, floor = q.Bottom[i];
                    for (int y = floor - 1; y < Chunk.H; y++)
                        c.Blocks[Chunk.Index(lx, y, lz)] = (byte)(y == floor - 1 ? deep ? BlockType.HardStone : BlockType.Stone : y == floor ? low[i % 4] : y == floor + 1 ? high[i % 4] : BlockType.Air);
                }
                var e = machines.Get(at);
                q = e.Quarry = Quarry.Survey(w, at, Vector3Int.forward, kind);
                q.Started = true;
                var power = at + Vector3Int.back;
                w.SetBlock(power.x, power.y, power.z, BlockType.AdvancedIndustrialBatteryBox);
                var battery = machines.Get(power);
                for (int n = 0; n < 12000 && !q.Complete; n++)
                {
                    battery.Energy = Machines.CapacityWh(battery.Type);
                    machines.Step(q.StrokeSeconds);
                    for (int i = 0; i < e.Slots.Length; i++) e.Slots[i] = default;
                }
                Check(q.Complete && q.Mined == q.Count && q.Skipped == 0, $"{ItemInfo.Name((ushort)kind)} digs to the end over half blocks and pebbles ({q.Mined} of {q.Count} blocks, {q.Skipped} columns left, {q.Status})");
                Object.DestroyImmediate(w.gameObject);
            }
        }
    }
}
