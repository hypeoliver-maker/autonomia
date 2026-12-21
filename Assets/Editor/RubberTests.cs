using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Autonomia.EditorTools
{
    /// <summary>
    /// The automatic rubber line (Machines/RubberLine.cs), measured: tap to pipes to tank to extractor to crate, and what stops it.
    /// Run with the editor closed: -batchmode -nographics -executeMethod Autonomia.EditorTools.RubberTests.Run
    /// A picture of a line (no -nographics): -executeMethod Autonomia.EditorTools.RubberTests.Snapshot -shotOut C:/path/shot.png
    /// </summary>
    public static class RubberTests
    {
        static VoxelWorld world;
        static Machines machines;
        static int site;
        static readonly StringBuilder report = new StringBuilder();
        static int passed, failed;

        static GameObject Setup(Material material)
        {
            var root = new GameObject("Rubber test");
            world = root.AddComponent<VoxelWorld>();
            machines = root.AddComponent<Machines>();
            typeof(Machines).GetMethod("Awake", System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic).Invoke(machines, null);
            world.Init(12345, material);
            site = 0;
            return root;
        }

        public static void Run()
        {
            if (!Application.isBatchMode || Application.isPlaying) throw new InvalidOperationException("Batch mode only");
            GameObject root = null;
            bool ok = false;
            try
            {
                root = Setup(null);
                passed = failed = 0;
                report.Clear();
                Verify();
                ok = failed == 0;
                Debug.Log("[RubberTests] " + passed + " passed, " + failed + " failed\n" + report);
                Debug.Log(ok ? "[RubberTests] PASSED" : "[RubberTests] FAILED");
            }
            catch (Exception ex) { Debug.LogError("[RubberTests] crashed: " + ex + "\n" + report); }
            finally { if (root != null) UnityEngine.Object.DestroyImmediate(root); }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        static void Check(bool ok, string name, string measured)
        {
            if (ok) passed++; else failed++;
            report.Append(ok ? "  PASS  " : "  FAIL  ").Append(name).Append("   [").Append(measured).Append("]\n");
        }

        static bool Near(float a, float b, float tolerance = 0.02f) => Mathf.Abs(a - b) <= tolerance * Mathf.Max(1f, Mathf.Abs(b));

        // Each test high in the sky, far enough apart that nothing touches.
        static Vector3Int NextSite()
        {
            int i = site++;
            return new Vector3Int(5003 + (i % 4) * 24, Chunk.H - 12, 5003 + (i / 4) * 10);
        }

        static BlockEntity Put(Vector3Int p, BlockType t)
        {
            world.SetBlock(p.x, p.y, p.z, t);
            return machines.Get(p);
        }

        static Vector3Int X(int x) => new Vector3Int(x, 0, 0);

        static BlockEntity Tap(Vector3Int log)
        {
            Put(log, BlockType.RubberLog); Put(log + Vector3Int.up, BlockType.RubberLog);
            var tap = Put(log + X(1), BlockType.AutoTreeTap);
            tap.TapSupport = X(-1);
            return tap;
        }

        static void Step(float seconds) { for (int i = 0, n = Mathf.RoundToInt(seconds * 10f); i < n; i++) machines.Step(0.1f); }

        static int Count(BlockEntity e, ItemId id)
        {
            int n = 0;
            foreach (var s in e.Slots) if (s.id == (ushort)id) n += s.count;
            return n;
        }

        static Recipe Craft(params object[] cells)
        {
            var g = new ItemStack[9];
            for (int i = 0; i < cells.Length; i++)
                if (cells[i] is ItemId item) g[i] = ItemStack.Of(item); else if (cells[i] is BlockType block) g[i] = ItemStack.Of(block);
            return Recipes.Match(g, 3);
        }

        static void Verify()
        {
            const BlockType Rubber = BlockType.LiquidRubber;
            // ---- blocks and recipes ----
            object P = ItemId.IronPlate, G = ItemId.IronGear, F = BlockType.FluidPipe;
            Check(Craft(P, G, P, P, ItemId.TreeTap, P, null, F)?.Output == (ushort)BlockType.AutoTreeTap, "the automatic tree tap has a recipe", "PGP/PTP/.F.");
            Check(Craft(P, BlockType.FluidTank, P, G, ItemId.MachineCasing, G, F, ItemId.ElectronicCircuit, F)?.Output == (ushort)BlockType.RubberExtractor,
                  "the rubber extractor has a recipe", "PTP/GMG/FEF");
            foreach (var b in new[] { BlockType.AutoTreeTap, BlockType.RubberExtractor })
            {
                var drops = new List<ItemStack>();
                Mining.Drops(b, 0, 0, 0, drops);
                Check(Machines.IsEntityBlock(b) && BlockInfo.Tile(b, 2) < BlockInfo.TileCount && drops.Count == 1 && drops[0].id == (ushort)b &&
                      ItemIcons.TryGet((ushort)b, out _) && ItemBook.Catalogue().Contains((ushort)b), ItemInfo.Name((ushort)b) + " is a working block", "entity, tile, drop, icon, book");
            }
            Check(!ItemBook.Catalogue().Contains((ushort)Rubber), "liquid rubber is not an item in the book", ItemInfo.Name((ushort)Rubber));

            // ---- tap, pipes, tank: also on a tree the hand tap has drained ----
            {
                var o = NextSite();
                var tap = Tap(o);
                for (int x = 2; x <= 5; x++) Put(o + X(x), BlockType.FluidPipe);
                var tank = Put(o + X(6), BlockType.FluidTank);
                machines.RubberUse[RubberTrees.Gather(world, o, null)] = Machines.TreeMaxCollects;
                Check(machines.IsDrained(tap.Pos) && RubberTrees.HasTap(world, o + Vector3Int.up), "the tree is drained for hand taps, and counts as tapped", "18 uses");
                float day = DayNightCycle.DaySeconds;
                Step(day);
                float got = tank.FluidAmount + tap.FluidAmount;
                Check(tank.Fluid == Rubber && Near(got, RubberSettings.TapLitresPerDay) && tap.Running, "a tap fills the tank through 4 waterproof pipes at its daily rate", $"{got:0.0} L in a day");
                Put(o, BlockType.Air);
                Step(2f);
                float before = tank.FluidAmount + tap.FluidAmount;
                Step(60f);
                Check(Near(tank.FluidAmount + tap.FluidAmount, before, 0.0001f) && !tap.Running, "with the log gone the tap stops", $"{before:0.0} L stays");
            }
            // ---- a tank with something else, and no tank at all ----
            {
                var o = NextSite();
                var tap = Tap(o);
                var tank = Put(o + X(2), BlockType.FluidTank);
                tank.Fluid = BlockType.Oil; tank.FluidAmount = 500f;
                Step(RubberSettings.TapLitres / RubberSettings.TapLps + 30f);
                Check(tank.Fluid == BlockType.Oil && Near(tank.FluidAmount, 500f, 0.0001f) && Near(tap.FluidAmount, RubberSettings.TapLitres, 0.001f) && !tap.Running,
                      "liquid rubber never mixes into an oil tank; the tap fills itself and waits", $"{tap.FluidAmount:0} L held");
                tank.Fluid = BlockType.Air; tank.FluidAmount = 0f;
                Step(1f);
                Check(tank.Fluid == Rubber && tank.FluidAmount >= RubberSettings.TapLitres - 1f, "once the tank is free it pours in (tank touching the tap, no pipe)", $"{tank.FluidAmount:0} L");
            }
            // ---- the whole line: tap | 2 pipes | tank | 2 pipes | extractor | item pump | item pipe | crate, one generator ----
            {
                var o = NextSite();
                var tap = Tap(o);
                Put(o + X(2), BlockType.FluidPipe); Put(o + X(3), BlockType.FluidPipe);
                var tank = Put(o + X(4), BlockType.FluidTank);
                Put(o + X(5), BlockType.FluidPipe); Put(o + X(6), BlockType.FluidPipe);
                var ex = Put(o + X(7), BlockType.RubberExtractor);
                Put(o + X(8), BlockType.ItemPump);
                Put(o + X(9), BlockType.TransportPipe);
                var crate = Put(o + X(10), BlockType.Crate);
                var gen = Put(o + X(7) + Vector3Int.up, BlockType.Generator);
                gen.Slots[0] = ItemStack.Of(ItemId.Coal, 64);
                Step(DayNightCycle.DaySeconds);
                int made = Count(crate, ItemId.Rubber);
                float total = made * RubberSettings.ExtractorLitresPerBatch / RubberSettings.ExtractorRubberPerBatch + tap.FluidAmount + tank.FluidAmount + ex.FluidAmount +
                              Count(ex, ItemId.Rubber) * RubberSettings.ExtractorLitresPerBatch;
                Check(made >= 8 && Near(total, RubberSettings.TapLitresPerDay), "untouched for a day the line puts rubber in the crate, and no litre is lost or made up", $"{made} rubber, {total:0} L in all");
                // A coal that is lit burns out, so every batch lights one (burning all day would take about twice as many).
                Check(64 - gen.Slots[0].count <= made + 2, "the generator only lights a coal when there is work", $"{64 - gen.Slots[0].count} coal used");

                // Time and power for one batch, from a full tank.
                tank.Fluid = Rubber; tank.FluidAmount = 5000f;
                Step(RubberSettings.ExtractorSeconds / 2f);
                Check(ex.Running && Near(ex.PowerW, RubberSettings.ExtractorW) && ex.FluidAmount > 100f, "it draws from the tank by itself and works at its rated power", $"{ex.PowerW:0} W, {ex.FluidAmount:0} L held");
                int start = Count(crate, ItemId.Rubber);
                Step(RubberSettings.ExtractorSeconds * 5f);
                Check(Mathf.Abs(Count(crate, ItemId.Rubber) - start - 5 * RubberSettings.ExtractorRubberPerBatch) <= 1, "one batch takes its rated seconds", $"{Count(crate, ItemId.Rubber) - start} rubber in {RubberSettings.ExtractorSeconds * 5f:0} s");

                // Save and load.
                float inTank = tank.FluidAmount, inEx = ex.FluidAmount;
                int inCrate = Count(crate, ItemId.Rubber);
                var saved = machines.Export();
                machines.Import(saved);
                tap = machines.Get(tap.Pos); tank = machines.Get(tank.Pos); ex = machines.Get(ex.Pos); crate = machines.Get(crate.Pos);
                bool same = Near(tank.FluidAmount, inTank, 0.0001f) && Near(ex.FluidAmount, inEx, 0.0001f) && tank.Fluid == Rubber && tap.TapSupport == X(-1);
                Step(RubberSettings.ExtractorSeconds * 3f);
                Check(same && Count(crate, ItemId.Rubber) >= inCrate + 2 && tap.Running, "the line survives saving and loading and carries on", $"{Count(crate, ItemId.Rubber) - inCrate} more rubber");
            }
            // ---- extractor: no power, output full, wrong liquid ----
            {
                var o = NextSite();
                var tank = Put(o, BlockType.FluidTank);
                var ex = Put(o + X(1), BlockType.RubberExtractor);
                tank.Fluid = BlockType.Oil; tank.FluidAmount = 1000f;
                Step(5f);
                Check(ex.FluidAmount == 0f && Near(tank.FluidAmount, 1000f, 0.0001f), "the extractor leaves oil alone", $"{ex.FluidAmount:0} L");
                tank.Fluid = Rubber; tank.FluidAmount = 1000f;
                Step(60f);
                Check(ex.Slots[0].IsEmpty && Near(ex.FluidAmount, RubberSettings.ExtractorLitres, 0.001f) && Near(tank.FluidAmount, 1000f - RubberSettings.ExtractorLitres, 0.001f) && !ex.Running,
                      "without power it fills up and waits", $"{ex.FluidAmount:0} L held, {tank.FluidAmount:0} L in the tank");
                var gen = Put(o + X(2), BlockType.Generator);
                gen.Slots[0] = ItemStack.Of(ItemId.Coal, 5);
                ex.Slots[0] = ItemStack.Of(ItemId.Rubber, ItemInfo.MaxStackOf((ushort)ItemId.Rubber));
                Step(60f);
                Check(Near(ex.FluidAmount, RubberSettings.ExtractorLitres, 0.001f) && gen.Slots[0].count == 5 && !Inventory.Accepts(ex, 0, (ushort)ItemId.Rubber),
                      "with a full output it uses no liquid and no power, and nothing can be put in by hand", $"{ex.Slots[0].count} rubber");
            }
            // ---- a fluid pump moves liquid rubber too ----
            {
                var o = NextSite();
                var tank = Put(o, BlockType.FluidTank);
                tank.Fluid = Rubber; tank.FluidAmount = 1000f;
                Put(o + X(1), BlockType.FluidPump); Put(o + X(2), BlockType.FluidPipe);
                var far = Put(o + X(3), BlockType.FluidTank);
                Put(o + X(1) + Vector3Int.up, BlockType.Generator).Slots[0] = ItemStack.Of(ItemId.Coal, 5);
                Step(6f);
                Check(far.Fluid == Rubber && Near(far.FluidAmount, 1000f, 0.001f), "a fluid pump moves liquid rubber between tanks", $"{far.FluidAmount:0} L");
            }
        }

        // ---- picture -----------------------------------------------------------------------------------

        public static void Snapshot()
        {
            string path = "Logs/rubber-shot.png";
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-shotOut") path = args[i + 1];
            var root = Setup(new Material(Resources.Load<Shader>("VoxelUnlit")) { mainTexture = BlockAtlas.Create(detailed: true) });
            int mid = WorldSettings.SizeBlocks / 2;
            var o = new Vector3Int(mid + 4, WorldSettings.Height - 30, mid + 4);
            for (int z = -3; z <= 3; z++) for (int x = -2; x <= 11; x++) Put(o + new Vector3Int(x, -1, z), BlockType.Grass);
            for (int y = 0; y < 4; y++) Put(o + new Vector3Int(0, y, 0), BlockType.RubberLog);
            Tap(o);
            Put(o + X(2), BlockType.FluidPipe); Put(o + X(3), BlockType.FluidPipe);
            var tank = Put(o + X(4), BlockType.FluidTank);
            tank.Fluid = BlockType.LiquidRubber; tank.FluidAmount = 9000f;
            Put(o + X(5), BlockType.FluidPipe);
            var ex = Put(o + X(6), BlockType.RubberExtractor);
            ex.Facing = Vector3Int.back;
            Put(o + new Vector3Int(6, 0, 1), BlockType.Generator).Slots[0] = ItemStack.Of(ItemId.Coal, 10);
            Put(o + X(7), BlockType.ItemPump); Put(o + X(8), BlockType.TransportPipe); Put(o + X(9), BlockType.Crate);
            Step(23f);
            for (int cz = (o.z - 4) / Chunk.S; cz <= (o.z + 4) / Chunk.S; cz++)
                for (int cx = (o.x - 3) / Chunk.S; cx <= (o.x + 12) / Chunk.S; cx++) world.EnsureMesh(cx, cz);
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            typeof(Machines).GetMethod("RebuildFluids", flags).Invoke(machines, null);
            var show = new GameObject("fluid");
            show.transform.SetParent(root.transform);
            show.AddComponent<MeshFilter>().sharedMesh = (Mesh)typeof(Machines).GetField("fluidMesh", flags).GetValue(machines);
            show.AddComponent<MeshRenderer>().sharedMaterial = (Material)typeof(Machines).GetField("fluidMat", flags).GetValue(machines);
            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.transform.SetParent(root.transform);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.55f, 0.70f, 0.85f);
            cam.fieldOfView = 50f;
            cam.nearClipPlane = 0.05f;
            var rt = new RenderTexture(1280, 1440, 24);
            cam.targetTexture = rt;
            Shoot(new Rect(0f, 0.5f, 1f, 0.5f), new Vector3(4.6f, 3.4f, -5.2f), new Vector3(4.9f, 0.4f, 0.5f));
            Shoot(new Rect(0f, 0f, 1f, 0.5f), new Vector3(2.3f, 1.5f, -1.3f), new Vector3(1.6f, 0.5f, 0.5f));
            RenderTexture.active = rt;
            var img = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            img.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            foreach (var (b, n) in new[] { (BlockType.AutoTreeTap, 0), (BlockType.RubberExtractor, 1) })   // icons, 4 x, in a corner
                if (ItemIcons.TryGet((ushort)b, out var uv))
                {
                    var atlas = ItemIcons.Atlas;
                    for (int y = 0; y < 128; y++)
                        for (int x = 0; x < 128; x++)
                        {
                            var c = atlas.GetPixel((int)(uv.x * atlas.width) + x / 4, (int)(uv.y * atlas.height) + y / 4);
                            if (c.a > 0.5f) img.SetPixel(20 + n * 150 + x, 1290 + y, c);
                        }
                }
            img.Apply();
            System.IO.File.WriteAllBytes(path, img.EncodeToPNG());
            RenderTexture.active = null;
            Debug.Log("Rubber snapshot saved to " + System.IO.Path.GetFullPath(path));
            UnityEngine.Object.DestroyImmediate(root);

            void Shoot(Rect view, Vector3 from, Vector3 to)
            {
                cam.rect = view;
                cam.transform.position = o + from;
                cam.transform.LookAt(o + to);
                cam.Render();
            }
        }
    }
}
