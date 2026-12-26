using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Autonomia.EditorTools
{
    /// <summary>
    /// The kinds of trees of 26 Dec 2026 (Nature/TreeBlueprint.cs) and that woods somebody knows keep their old ones (Nature/TreeLayout.cs). Headless:
    /// Unity.exe -batchmode -quit -projectPath ... -executeMethod Autonomia.EditorTools.TreeTests.Run
    /// </summary>
    public static class TreeTests
    {
        const int S = Chunk.S;
        static StringBuilder sb;
        static bool ok;
        static void Check(bool cond, string msg) { sb.AppendLine((cond ? "TREE PASS " : "TREE FAIL ") + msg); if (!cond) ok = false; }

        public static void Run()
        {
            sb = new StringBuilder(); ok = true;
            try { Shapes(); Places(); }
            catch (System.Exception ex) { ok = false; sb.AppendLine("TREE FAIL exception: " + ex); }
            Debug.Log(sb.ToString());
            Debug.Log(ok ? "[Autonomia] TREE CHECKS PASSED" : "[Autonomia] TREE CHECKS FAILED");
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }

        static bool Wood(TreeVoxel v) => v.Part == TreePart.Trunk || v.Part == TreePart.Branch;

        static void Shapes()
        {
            foreach (TreeKind kind in System.Enum.GetValues(typeof(TreeKind)))
            {
                if (kind == TreeKind.Pine || kind == TreeKind.YoungPine || kind == TreeKind.BigOak) continue;   // as they were
                int reach = 0, low = 99, high = 0, logs = 0, stray = 0, loose = 0, wide = 0, foot = 0, leaves = 0; const int N = 150;
                for (int seed = 1; seed <= N; seed++)
                {
                    var t = TreeBlueprint.Make(kind, seed);
                    var wood = new HashSet<Vector3Int>(); int top = 0;
                    foreach (var v in t.Voxels) { if (Wood(v)) wood.Add(v.Pos); reach = Mathf.Max(reach, Mathf.Abs(v.Pos.x), Mathf.Abs(v.Pos.z)); top = Mathf.Max(top, v.Pos.y); if (v.Pos.y < 1 && v.Pos != Vector3Int.zero) foot++; }
                    low = Mathf.Min(low, top + 1); high = Mathf.Max(high, top + 1); logs += wood.Count;
                    foreach (var p in wood) if (wood.Contains(p + Vector3Int.right) && wood.Contains(p + new Vector3Int(0, 0, 1)) && wood.Contains(p + new Vector3Int(1, 0, 1)) && (wood.Contains(p + Vector3Int.up) && wood.Contains(p + new Vector3Int(1, 1, 0)))) wide++;
                    foreach (var v in t.Voxels)
                    {
                        if (Wood(v)) continue;
                        leaves++; bool near = false;
                        foreach (var l in wood) { var d = v.Pos - l; if (Mathf.Abs(d.x) <= 4 && Mathf.Abs(d.z) <= 4 && d.y >= -1 && d.y <= 4) { near = true; break; } }
                        if (!near) stray++;
                    }
                    // All wood hangs together, corners too: one swing of the axe fells it.
                    var seen = new HashSet<Vector3Int> { Vector3Int.zero }; var todo = new Stack<Vector3Int>(); todo.Push(Vector3Int.zero);
                    while (todo.Count > 0) { var p = todo.Pop(); for (int i = 0; i < 27; i++) { var q = p + new Vector3Int(i % 3 - 1, i / 3 % 3 - 1, i / 9 - 1); if (wood.Contains(q) && seen.Add(q)) todo.Push(q); } }
                    loose += wood.Count - seen.Count;
                }
                Check(wide == 0 && foot == 0 && reach <= 6, $"{kind}: a slim trunk, {low} to {high} blocks high, {logs / (float)N:0} logs and {leaves / N} leaves, reaches {reach} blocks");
                Check(stray == 0 && loose == 0, $"{kind}: comes down whole ({stray} leaves out of reach, {loose} loose logs in {N} trees)");
            }
            var kinds = new Dictionary<TreeKind, int>(); int same = 0;
            for (int seed = 0; seed < 2000; seed++)
            {
                var t = TreeBlueprint.Generate(TreeSpecies.Oak, seed); kinds.TryGetValue(t.Kind, out int n); kinds[t.Kind] = n + 1;
                if (seed < 50) { var u = TreeBlueprint.Generate(TreeSpecies.Oak, seed); if (u.Kind == t.Kind && u.Voxels.Count == t.Voxels.Count) same++; }
                if (TreeBlueprint.Generate(TreeSpecies.Oak, seed, false, true).Wide) Check(false, "a narrow place got a fat trunk");
            }
            var text = ""; foreach (var k in kinds) text += $" {k.Key} {k.Value / 20f:0} %"; Check(kinds.Count == 7 && same == 50, "seven kinds of oak:" + text);
            bool big = false; for (int seed = 0; seed < 300; seed++) big |= TreeBlueprint.Generate(TreeSpecies.Rubber, seed).Wide; Check(!big, "no rubber tree has a trunk of 2 x 2");
        }

        static void Count(WorldGenerator g, int cx, int cz, ref int oldRubber, ref int newRubber, ref uint hash)
        {
            var c = new Chunk(cx, cz); g.Fill(c); int logs = 0, leaves = 0;
            foreach (byte b in c.Blocks) { hash = hash * 31 + b; if (b == (byte)BlockType.RubberLog) logs++; else if (b == (byte)BlockType.RubberLeaves) leaves++; }
            if (leaves > 0) newRubber++; else if (logs > 0) oldRubber++;
        }

        /// <summary>A world seen for 40 chunks round its middle keeps every old tree there, and has the new ones beyond.</summary>
        static void Places()
        {
            var save = new SaveData { seed = 777, hasPlayer = true, x = 5000, y = 560, z = 5000 };
            var mixed = new WorldGenerator(777, save); var never = new WorldGenerator(777, new SaveData { seed = 777, treeLayout = "none" }); var fresh = new WorldGenerator(777, new SaveData { seed = 777, treeLayout = TreeLayout.Current });
            var again = new WorldGenerator(777, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(save)));
            save.groundLayout = null;
            int mid = WorldSettings.ChunksPerSide / 2, a = 0, b = 0, c = 0, d = 0, e = 0, f = 0, g = 0, h = 0; uint one = 0, two = 0, three = 0, none = 0;
            // Seen: rubber as it was. (The ground itself also has its own layout, so only trees are counted.)
            for (int x = -39; x <= 39; x += 3) for (int z = -39; z <= 39; z += 3) { Count(mixed, mid + x, mid + z, ref a, ref b, ref one); Count(never, mid + x, mid + z, ref c, ref d, ref none); Count(again, mid + x, mid + z, ref e, ref f, ref two); Count(fresh, mid + x, mid + z, ref g, ref h, ref three); }
            Check(a > 0 && b == 0 && a == c && d == 0, $"woods somebody knows keep their old rubber trees ({a} chunks with them, {b} with new ones)");
            Check(one == two && e == a, "the same after saving and loading");
            Check(h > 0 && g <= 2, $"a new world has the new ones there ({h} chunks, {g} with only their trunks)");
            a = b = 0; for (int x = 60; x < 140; x += 2) for (int z = 60; z < 140; z += 2) Count(mixed, x, z, ref a, ref b, ref one);
            Check(b > 0 && a <= b / 6, $"and so have the unseen woods of the old world ({b} chunks)");
        }
    }
}
