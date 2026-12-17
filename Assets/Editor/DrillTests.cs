using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Autonomia.EditorTools
{
    /// <summary>Headless checks for the drill modes and the drill and tree-tap models. Run: -executeMethod Autonomia.EditorTools.DrillTests.Run</summary>
    public static class DrillTests
    {
        static int failures;
        static void Check(bool ok, string what) { if (!ok) { failures++; Debug.LogError("[DrillTests] FAIL: " + what); } }

        public static void Run()
        {
            failures = 0;
            var cells = new List<Vector3Int>();
            var t = new Vector3Int(10, 50, 10);

            DrillModes.Cells(t, Vector3Int.back, Vector3.forward, DrillMode.Single, cells);
            Check(cells.Count == 1, "single is one block");

            // hit a wall facing -z (normal -z): 3x3 is a flat square in the same z layer
            DrillModes.Cells(t, Vector3Int.back, Vector3.forward, DrillMode.Wide3x3, cells);
            Check(cells.Count == 9 && new HashSet<Vector3Int>(cells).Count == 9, "3x3 has 9 different blocks");
            foreach (var c in cells) Check(c.z == t.z && Mathf.Abs(c.x - t.x) <= 1 && Mathf.Abs(c.y - t.y) <= 1, "3x3 stays in the wall plane " + c);
            Check(cells[0] == t, "the aimed block is first");

            // tunnel: 3 wide, 4 deep into the wall (+z), one high
            DrillModes.Cells(t, Vector3Int.back, Vector3.forward, DrillMode.Tunnel3x4, cells);
            Check(cells.Count == 12 && new HashSet<Vector3Int>(cells).Count == 12, "3x4 has 12 different blocks");
            foreach (var c in cells) Check(c.y == t.y && Mathf.Abs(c.x - t.x) <= 1 && c.z >= t.z && c.z <= t.z + 3, "3x4 is 3 wide and 4 deep " + c);

            // wall facing +x: the tunnel runs along -x, width along z
            DrillModes.Cells(t, Vector3Int.right, Vector3.left, DrillMode.Tunnel3x4, cells);
            foreach (var c in cells) Check(c.y == t.y && c.x <= t.x && c.x >= t.x - 3 && Mathf.Abs(c.z - t.z) <= 1, "side wall tunnel " + c);

            // digging down: 3x3 is flat, tunnel goes down 4
            DrillModes.Cells(t, Vector3Int.up, Vector3.down, DrillMode.Wide3x3, cells);
            foreach (var c in cells) Check(c.y == t.y, "floor 3x3 is flat " + c);
            DrillModes.Cells(t, Vector3Int.up, new Vector3(0.2f, -1f, 0.9f), DrillMode.Tunnel3x4, cells);
            Check(cells.Count == 12, "shaft has 12 blocks");
            foreach (var c in cells) Check(c.y <= t.y && c.y >= t.y - 3, "shaft goes 4 down " + c);

            Check(DrillModes.PowerFactor(DrillMode.Wide3x3) > 1f && DrillModes.PowerFactor(DrillMode.Tunnel3x4) > 1f, "bigger modes cost more power per block");
            Check(DrillModes.IsDrill((ushort)ItemId.BasicDrill) && DrillModes.IsDrill((ushort)ItemId.IndustrialDrill) && DrillModes.IsDrill((ushort)ItemId.QuantumDrill) && !DrillModes.IsDrill((ushort)ItemId.IronPickaxe), "all three drills have modes");

            var m = new ModelBuilder();
            m.Box(Vector3.zero, Vector3.one, Quaternion.Euler(0, 0, 33f), Color.white);
            m.Limb(Vector3.zero, Vector3.one, 0.1f, Color.red);
            var mesh = m.ToMesh("t");
            Check(mesh.vertexCount == 48 && mesh.triangles.Length == 72, "model builder makes boxes");
            Debug.Log(failures == 0 ? "[DrillTests] DRILL TESTS PASSED" : "[DrillTests] FAILURES: " + failures);
            
            if (failures > 0) EditorApplication.Exit(1);
            EditorApplication.Exit(0);
        }
    }
}

