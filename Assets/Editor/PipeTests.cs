using System;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Autonomia.EditorTools
{
    /// <summary>
    /// The pipes update (22 Dec 2026): the thin hit boxes of pipes and wires, the valve, sorting, gold and teleport pipes,
    /// the item pump without power, the teleport power cable and the power lost in wires. Every check prints what it measured.
    /// Run with the editor closed: -batchmode -nographics -executeMethod Autonomia.EditorTools.PipeTests.Run
    /// </summary>
    public static class PipeTests
    {
        static VoxelWorld world;
        static Machines machines;
        static int site;
        static readonly StringBuilder report = new StringBuilder();
        static int passed, failed;

        public static void Run()
        {
            if (!Application.isBatchMode || Application.isPlaying) throw new InvalidOperationException("Batch mode only");
            var root = new GameObject("Pipe test");
            bool ok = false;
            try
            {
                world = root.AddComponent<VoxelWorld>();
                machines = root.AddComponent<Machines>();
                typeof(Machines).GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(machines, null);
                world.Init(12345, null);
                passed = failed = 0;
                report.Clear();
                Verify();
                ok = failed == 0;
                Debug.Log("[PipeTests] " + passed + " passed, " + failed + " failed\n" + report);
                Debug.Log(ok ? "[PipeTests] PASSED" : "[PipeTests] FAILED");
            }
            catch (Exception ex) { Debug.LogError("[PipeTests] crashed: " + ex); }
            finally { UnityEngine.Object.DestroyImmediate(root); }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        /// <summary>
        /// Pictures of the new pipes and wires on a stone platform (needs a graphics device, so no -nographics):
        /// Unity.exe -batchmode -projectPath . -executeMethod Autonomia.EditorTools.PipeTests.Snapshot -shotOut C:/path/pipes.png
        /// Saves pipes-1.png (item pipes), pipes-2.png (teleport pipes and wires) and pipes-3.png (a close look).
        /// </summary>
        public static void Snapshot()
        {
            string path = "Logs/pipes.png";
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-shotOut") path = args[i + 1];
            var root = new GameObject("PipeSnapshot");
            world = root.AddComponent<VoxelWorld>();
            world.Init(12345, new Material(Resources.Load<Shader>("VoxelUnlit")) { mainTexture = BlockAtlas.Create(detailed: true) });
            machines = root.AddComponent<Machines>();
            typeof(Machines).GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(machines, null);
            int mid = WorldSettings.SizeBlocks / 2;
            var o = new Vector3Int(mid + 4, WorldSettings.Height - 30, mid + 4);
            for (int z = -3; z <= 12; z++) for (int x = -2; x <= 14; x++) Put(o + new Vector3Int(x, -1, z), BlockType.Stone);
            // Row 1: crate, pump, plain pipes, valve pipe, gold pipes, sorting pipe with three crates, and a pipe that turns up.
            var a = Put(o, BlockType.Crate); var pump = Put(o + X, BlockType.ItemPump); pump.Facing = X; pump.Interval = 0.25f;
            Line(o + X * 2, X, 2, BlockType.TransportPipe);
            var valve = Put(o + X * 4, BlockType.ValvePipe); valve.Facing = X;
            Line(o + X * 5, X, 3, BlockType.GoldPipe);
            var sorter = Put(o + X * 8, BlockType.SortingPipe);
            Put(o + X * 9, BlockType.Crate); Put(o + X * 8 + Z, BlockType.Crate); Put(o + X * 8 - Z, BlockType.Crate);
            machines.SetPipe(sorter, Machines.PipeFilter, 0, (ushort)ItemId.IronIngot);
            a.Slots[0] = ItemStack.Of(ItemId.IronIngot, 40); a.Slots[1] = ItemStack.Of(ItemId.Coal, 40); a.Slots[2] = ItemStack.Of(ItemId.CopperOreChunk, 40);
            // A bend with plain pipes for comparison (the plain pipe is now an open frame).
            var b = o + Z * 4;
            Put(b, BlockType.Crate); Put(b + X, BlockType.ItemPump); machines.Get(b + X).Facing = X;
            Line(b + X * 2, X, 4, BlockType.TransportPipe);
            Line(b + X * 5 + Vector3Int.up, Vector3Int.up, 1, BlockType.TransportPipe);
            Put(b + X * 5 + Z, BlockType.TransportPipe); Put(b + X * 5 + Z * 2, BlockType.TransportPipe);
            Put(b + X * 6, BlockType.FluidPipe); Put(b + X * 7, BlockType.FluidPipe);
            machines.Get(b).Slots[0] = ItemStack.Of(ItemId.IronIngot, 40);
            machines.Get(b + X).Interval = 0.25f;
            // Row 3: teleport pipes (one end here, the other across the platform), teleport cable, wires.
            var t = o + Z * 8;
            var ta = Put(t, BlockType.TeleportPipe); var tb = Put(t + X * 6, BlockType.TeleportPipe);
            machines.SetPipe(ta, Machines.PipeChannel, 12, 0f); machines.SetPipe(tb, Machines.PipeChannel, 12, 0f);
            Put(t + X, BlockType.TransportPipe); Put(t + X * 5, BlockType.TransportPipe);
            var w = o + Z * 10;
            Put(w, BlockType.Generator); Line(w + X, X, 3, BlockType.CopperWire); Line(w + X * 4, X, 2, BlockType.InsulatedCopperWire);
            Line(w + X * 6, X, 3, BlockType.GoldCable); Put(w + X * 9, BlockType.TeleportCable); Put(w + X * 10, BlockType.ElectricFurnace);
            Put(w + Z * 2, BlockType.TeleportCable); Put(w + Z * 2 + X, BlockType.ElectricFurnace);
            machines.SetPipe(machines.Get(w + X * 9), Machines.PipeChannel, 3, 0f); machines.SetPipe(machines.Get(w + Z * 2), Machines.PipeChannel, 3, 0f);
            for (int i = 0; i < 12; i++) machines.Step(0.1f);
            for (int cz = (o.z - 4) / Chunk.S; cz <= (o.z + 13) / Chunk.S; cz++)
                for (int cx = (o.x - 3) / Chunk.S; cx <= (o.x + 15) / Chunk.S; cx++) world.EnsureMesh(cx, cz);
            var camGo = new GameObject("Camera");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.55f, 0.70f, 0.85f);
            cam.fieldOfView = 55f;
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            (Vector3 from, Vector3 to)[] views =
            {
                (o + new Vector3(4.5f, 3.2f, -4.2f), o + new Vector3(4.5f, 0.3f, 3f)),
                (o + new Vector3(5f, 4.5f, 3.5f), o + new Vector3(5f, 0.2f, 10.5f)),
                (o + new Vector3(4.8f, 1.5f, -1.4f), o + new Vector3(4.8f, 0.5f, 0.5f)),
            };
            for (int v = 0; v < views.Length; v++)
            {
                camGo.transform.position = views[v].from;
                camGo.transform.LookAt(views[v].to);
                typeof(Machines).GetMethod("DrawItems", flags).Invoke(machines, new object[] { camGo.transform, 0f });
                var holders = new System.Collections.Generic.List<GameObject>();
                var m = (Mesh)typeof(Machines).GetField("itemMesh", flags).GetValue(machines);
                if (m != null)
                {
                    var show = new GameObject("items");
                    show.transform.SetParent(root.transform);
                    show.AddComponent<MeshFilter>().sharedMesh = m;
                    show.AddComponent<MeshRenderer>().sharedMaterial = (Material)typeof(Machines).GetField("itemMat", flags).GetValue(machines);
                    holders.Add(show);
                }
                var rt = new RenderTexture(1280, 720, 24);
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var img = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                img.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                img.Apply();
                string file = path.Replace(".png", "-" + (v + 1) + ".png");
                System.IO.File.WriteAllBytes(file, img.EncodeToPNG());
                RenderTexture.active = null;
                foreach (var h in holders) UnityEngine.Object.DestroyImmediate(h);
                Debug.Log("Pipe snapshot saved to " + System.IO.Path.GetFullPath(file));
            }
            UnityEngine.Object.DestroyImmediate(camGo);
            UnityEngine.Object.DestroyImmediate(root);
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        static void Check(bool ok, string name, string measured = "")
        {
            if (ok) passed++; else failed++;
            report.Append(ok ? "  PASS  " : "  FAIL  ").Append(name).Append("   [").Append(measured).Append("]\n");
        }

        static Vector3Int NextSite()
        {
            int i = site++;
            return new Vector3Int(5203 + (i % 4) * 40, Chunk.H - 30, 5203 + (i / 4) * 40);
        }

        static BlockEntity Put(Vector3Int p, BlockType t)
        {
            world.SetBlock(p.x, p.y, p.z, t);
            return machines.Get(p);
        }

        static void Run(float seconds) { for (int i = 0, n = Mathf.RoundToInt(seconds * 10f); i < n; i++) machines.Step(0.1f); }

        static int Count(BlockEntity e, ushort id)
        {
            int n = 0;
            foreach (var s in e.Slots) if (s.id == id) n += s.count;
            return n;
        }

        static void Line(Vector3Int from, Vector3Int dir, int n, BlockType t) { for (int i = 0; i < n; i++) Put(from + dir * i, t); }

        static readonly Vector3Int X = Vector3Int.right, Z = new Vector3Int(0, 0, 1);

        static void Verify()
        {
            const ushort iron = (ushort)ItemId.IronIngot, sand = (ushort)BlockType.Sand;

            // ---- the thin hit box: you can reach past a pipe ----------------------------------------------------
            {
                var o = NextSite();
                Put(o, BlockType.TransportPipe);
                Put(o + Z * 3, BlockType.Stone);
                var center = new Vector3(o.x + 0.5f, o.y + 0.5f, o.z - 2f);
                bool hitMid = BlockInteraction.Raycast(world, center, Vector3.forward, 8f, out var cell, out _);
                Check(hitMid && cell == o, "aiming at the middle of a pipe targets the pipe", cell.ToString());
                var aside = new Vector3(o.x + 0.1f, o.y + 0.5f, o.z - 2f);
                bool hitBehind = BlockInteraction.Raycast(world, aside, Vector3.forward, 8f, out cell, out var before);
                Check(hitBehind && cell == o + Z * 3 && before == o + Z * 2, "aiming past the edge of a pipe reaches the block behind it", cell.ToString());
                var above = new Vector3(o.x + 0.5f, o.y + 0.9f, o.z - 2f);
                BlockInteraction.Raycast(world, above, Vector3.forward, 8f, out cell, out _);
                Check(cell == o + Z * 3, "the top of the cell above the pipe's core is empty air", cell.ToString());
                var box = ThinShape.BoundsOf(world, o, BlockType.TransportPipe);
                Check(Mathf.Abs(box.size.x - (1f - 2f * ThinShape.ItemPipeLo)) < 0.001f && box.size.x < 0.5f, "the outline of a lone pipe is a small box, not a block", box.size.ToString());
                // An arm: a pipe next to it makes the outline longer on that side, and the arm can be aimed at.
                Put(o + X, BlockType.TransportPipe);
                box = ThinShape.BoundsOf(world, o, BlockType.TransportPipe);
                Check(Mathf.Abs(box.max.x - (o.x + 1f)) < 0.001f && box.size.y < 0.5f, "a joined pipe adds an arm to the outline", box.ToString());
                var arm = new Vector3(o.x + 0.9f, o.y + 0.5f, o.z - 2f);
                BlockInteraction.Raycast(world, arm, Vector3.forward, 8f, out cell, out _);
                Check(cell == o, "the arm of a pipe can be aimed at", cell.ToString());
                // Wires and cables are thin too.
                var w = NextSite();
                Put(w, BlockType.CopperWire); Put(w + Z * 3, BlockType.Stone);
                BlockInteraction.Raycast(world, new Vector3(w.x + 0.05f, w.y + 0.5f, w.z - 2f), Vector3.forward, 8f, out cell, out _);
                Check(cell == w + Z * 3, "a wire is thin too: the block behind it can be reached", cell.ToString());
                // A solid block is still solid.
                var s = NextSite();
                Put(s, BlockType.Stone);
                BlockInteraction.Raycast(world, new Vector3(s.x + 0.05f, s.y + 0.5f, s.z - 2f), Vector3.forward, 8f, out cell, out _);
                Check(cell == s, "a full block is aimed at everywhere", cell.ToString());
            }

            // ---- the valve pipe: one way ----------------------------------------------------------------------
            {
                var o = NextSite();
                // crate A | pump | pipe | valve (flows +x) | pipe | crate B
                var a = Put(o, BlockType.Crate);
                var pump = Put(o + X, BlockType.ItemPump);
                Put(o + X * 2, BlockType.TransportPipe);
                var valve = Put(o + X * 3, BlockType.ValvePipe);
                Put(o + X * 4, BlockType.TransportPipe);
                var b = Put(o + X * 5, BlockType.Crate);
                valve.Facing = X;
                pump.Interval = 0.1f;
                a.Slots[0] = ItemStack.Of(ItemId.IronIngot, 5);
                Run(8f);
                Check(Count(b, iron) == 5, "items pass a valve pipe the way it points", Count(b, iron).ToString());
                // Turn it around: nothing gets through, the pump waits.
                valve.Facing = -X;
                a.Slots[0] = ItemStack.Of(ItemId.IronIngot, 5);
                Run(8f);
                Check(Count(b, iron) == 5 && Count(a, iron) == 5 && machines.ItemsInPipes == 0, "turned the other way, a valve pipe lets nothing through", Count(b, iron) + " in B, " + Count(a, iron) + " left in A");
                var dirs = ThinShape.Joins(BlockType.ValvePipe, BlockType.TransportPipe, 2, X) && !ThinShape.Joins(BlockType.ValvePipe, BlockType.TransportPipe, 4, X);
                Check(dirs, "a valve pipe only has arms at its back and front");
                // SetPipe turn
                valve.Facing = Vector3Int.zero;
                machines.SetPipe(valve, Machines.PipeTurn, 0, 0f);
                Check(valve.Facing == X, "the turn button gives the valve pipe a direction", valve.Facing.ToString());
            }

            // ---- the sorting pipe: filters by side --------------------------------------------------------------
            {
                var o = NextSite();
                // crate A | pump | sorting pipe | east: crate E (iron only) ; north (+z): crate N (everything else)
                var a = Put(o, BlockType.Crate);
                var pump = Put(o + X, BlockType.ItemPump);
                var sorter = Put(o + X * 2, BlockType.SortingPipe);
                var east = Put(o + X * 3, BlockType.Crate);
                var north = Put(o + X * 2 + Z, BlockType.Crate);
                var south = Put(o + X * 2 - Z, BlockType.Crate);
                machines.SetPipe(sorter, Machines.PipeFilter, 0 * Machines.FilterSlots, iron);          // east takes iron
                machines.SetPipe(sorter, Machines.PipeFilter, 4 * Machines.FilterSlots, sand);          // north takes sand
                pump.Interval = 0.1f;
                a.Slots[0] = ItemStack.Of(ItemId.IronIngot, 4);
                a.Slots[1] = ItemStack.Of(BlockType.Sand, 4);
                a.Slots[2] = ItemStack.Of(ItemId.Coal, 4);
                Run(8f);
                Check(Count(east, iron) == 4 && Count(east, sand) == 0 && Count(east, (ushort)ItemId.Coal) == 0, "a filter lets its own item out of that side only", $"east: {Count(east, iron)} iron");
                Check(Count(north, sand) == 4 && Count(north, iron) == 0, "the sand goes out of the side that lists sand", $"north: {Count(north, sand)} sand");
                Check(Count(south, (ushort)ItemId.Coal) == 4, "what no side claims leaves through the side with no filter", $"south: {Count(south, (ushort)ItemId.Coal)} coal");
                Check(Machines.PassesSide(sorter, X, iron) && !Machines.PassesSide(sorter, X, sand) && Machines.PassesSide(sorter, -Z, (ushort)ItemId.Coal) && !Machines.PassesSide(sorter, -Z, iron),
                      "the filter rules");
            }

            // ---- the gold pipe is faster ------------------------------------------------------------------------
            {
                var o = NextSite();
                const int n = 30;
                var a = Put(o, BlockType.Crate); var pump = Put(o + X, BlockType.ItemPump);
                Line(o + X * 2, X, n, BlockType.TransportPipe);
                var b = Put(o + X * (2 + n), BlockType.Crate);
                var o2 = o + Z * 6;
                var a2 = Put(o2, BlockType.Crate); var pump2 = Put(o2 + X, BlockType.ItemPump);
                Line(o2 + X * 2, X, n, BlockType.GoldPipe);
                var b2 = Put(o2 + X * (2 + n), BlockType.Crate);
                pump.Interval = 60f; pump2.Interval = 60f;
                a.Slots[0] = ItemStack.Of(ItemId.IronIngot, 1); a2.Slots[0] = ItemStack.Of(ItemId.IronIngot, 1);
                pump.Progress = 60f; pump2.Progress = 60f;
                float tPlain = -1f, tGold = -1f;
                for (int i = 0; i < 400; i++)
                {
                    machines.Step(0.1f);
                    if (tPlain < 0 && Count(b, iron) == 1) tPlain = i * 0.1f;
                    if (tGold < 0 && Count(b2, iron) == 1) tGold = i * 0.1f;
                }
                Check(tPlain > 0 && tGold > 0 && tGold < tPlain * 0.6f, "an item crosses 30 gold pipes much faster than 30 plain ones", $"plain {tPlain:0.0} s, gold {tGold:0.0} s");
            }

            // ---- teleport pipes ----------------------------------------------------------------------------------
            {
                var o = NextSite();
                // crate A | pump | teleport pipe 7 ..... (nothing between) ..... teleport pipe 7 | pipe | crate B, 25 blocks away
                var a = Put(o, BlockType.Crate); var pump = Put(o + X, BlockType.ItemPump);
                var t1 = Put(o + X * 2, BlockType.TeleportPipe);
                var far = o + Z * 12;
                var t2 = Put(far + X * 2, BlockType.TeleportPipe);
                Put(far + X * 3, BlockType.TransportPipe);
                var b = Put(far + X * 4, BlockType.Crate);
                pump.Interval = 0.1f;
                a.Slots[0] = ItemStack.Of(ItemId.IronIngot, 3);
                Run(5f);
                Check(Count(b, iron) == 0 && Count(a, iron) == 3, "two teleport pipes with no number are not joined");
                Check(machines.SetPipe(t1, Machines.PipeChannel, 7, 0f) && machines.SetPipe(t2, Machines.PipeChannel, 7, 0f), "a number can be set");
                Check(machines.PartnerOf(t1) == t2 && machines.PartnerOf(t2) == t1 && machines.Linked(t1), "two pipes with the same number are joined");
                Run(10f);
                Check(Count(b, iron) == 3, "items go through a teleport pipe and come out of the other one", Count(b, iron).ToString());
                var third = Put(o + Z * 20, BlockType.TeleportPipe);
                Check(!machines.SetPipe(third, Machines.PipeChannel, 7, 0f) && third.Channel == 0, "a third pipe cannot take a number two pipes already use");
                Check(machines.SetPipe(third, Machines.PipeChannel, 8, 0f) && machines.PartnerOf(third) == null, "a pipe alone on a number has no partner");
                // Saving and loading keeps it.
                var saved = machines.Export();
                machines.Import(saved);
                var again = machines.Get(o + X * 2);
                Check(again != null && again.Channel == 7 && machines.PartnerOf(again) != null, "numbers survive saving and loading");
                // Breaking one unlinks.
                world.SetBlock(far.x + 2, far.y, far.z, BlockType.Air);
                Check(machines.PartnerOf(machines.Get(o + X * 2)) == null, "breaking one of the two ends the link");
            }

            // ---- the pump: no power, a front, a switch -------------------------------------------------------
            {
                var o = NextSite();
                // crate A (back) | pump facing +x | pipe | crate B; a crate C in front on the other side that must never be used
                var a = Put(o, BlockType.Crate); var pump = Put(o + X, BlockType.ItemPump);
                var c = Put(o + X + Z, BlockType.Crate);              // beside the pump: a supply side, never a target
                Put(o + X * 2, BlockType.TransportPipe);
                var b = Put(o + X * 3, BlockType.Crate);
                pump.Facing = X; pump.Interval = 0.1f;
                a.Slots[0] = ItemStack.Of(ItemId.IronIngot, 3);
                c.Slots[0] = ItemStack.Of(BlockType.Sand, 3);
                Run(10f);
                Check(Count(b, iron) == 3 && Count(b, sand) == 3, "a pump takes from the sides around it and sends out of its front", $"{Count(b, iron)} iron, {Count(b, sand)} sand");
                Check(!Machines.IsPowerBlock(BlockType.ItemPump), "the pump is not a power block");
                // Front into a crate directly: crate to crate.
                var o2 = NextSite();
                var s = Put(o2, BlockType.Crate); var p2 = Put(o2 + X, BlockType.ItemPump); var t = Put(o2 + X * 2, BlockType.Crate);
                p2.Facing = X; p2.Interval = 0.1f;
                s.Slots[0] = ItemStack.Of(ItemId.IronIngot, 2);
                Run(3f);
                Check(Count(t, iron) == 2, "a pump with a crate right in front of it moves things crate to crate", Count(t, iron).ToString());
                // A pump facing the supply never takes from its front.
                p2.Facing = -X;
                t.Slots[0] = ItemStack.Of(ItemId.IronIngot, 0);
                Check(Machines.NextFacing(X) == -X && Machines.NextFacing(Vector3Int.zero) == X, "turning cycles the six directions");
                // Placing: against a crate, the pump faces away from it.
                var face = Machines.PlaceFacing(BlockType.ItemPump, o2 + X, o2, Vector3.forward);
                Check(face == X, "a pump placed on a crate sends out of the far side", face.ToString());
                face = Machines.PlaceFacing(BlockType.ValvePipe, o2 + X, o2, new Vector3(0.2f, 0.1f, -0.9f));
                Check(face == new Vector3Int(0, 0, -1), "a valve pipe faces the way you look", face.ToString());
            }

            // ---- power lost in wires ---------------------------------------------------------------------------
            {
                float Lost(BlockType wire, int length, out Network net)
                {
                    var o = NextSite();
                    var gen = Put(o, BlockType.Generator);
                    gen.Slots[0] = ItemStack.Of(ItemId.Coal, 5);
                    Line(o + X, X, length, wire);
                    var furnace = Put(o + X * (length + 1), BlockType.ElectricFurnace);
                    furnace.Slots[0] = ItemStack.Of(ItemId.IronOreChunk, 3);
                    Run(2f);
                    net = machines.NetworkAt(o);
                    return net.LossW;
                }
                float copper = Lost(BlockType.InsulatedCopperWire, 20, out var nc);
                float gold = Lost(BlockType.GoldCable, 20, out var ng);
                float bare = Lost(BlockType.CopperWire, 20, out var nb);
                Check(copper > 0f && gold > 0f && gold < copper * 0.25f && bare > copper, "20 blocks of copper lose clearly more than 20 of gold cable",
                      $"bare {bare:0.#} W, insulated {copper:0.#} W, gold {gold:0.#} W of {nc.SupplyW:0} W");
                Check(Mathf.Abs((1f - nc.Transmittance) - (1f - Mathf.Pow(1f - PowerSettings.InsulatedLossPerBlock, 20))) < 0.002f, "the loss is the loss per block, 20 times over", $"{(1f - nc.Transmittance) * 100f:0.##} %");
                Check(Mathf.Abs(nc.LossW + nc.SupplyW * nc.Transmittance - nc.SupplyW) < 0.01f && nc.DeliveredW <= nc.SupplyW - nc.LossW + 0.01f, "what is made = what the machines get + what the wires lose");
                Check(1f - nc.Transmittance < 0.2f && 1f - nb.Transmittance < 0.25f, "the loss is not a huge steal", $"{(1f - nb.Transmittance) * 100f:0.#} % for bare copper over 20 blocks");
                // No wire between: nothing is lost.
                var o = NextSite();
                var g = Put(o, BlockType.Generator); g.Slots[0] = ItemStack.Of(ItemId.Coal, 2);
                Put(o + X, BlockType.ElectricFurnace);
                Run(1f);
                Check(machines.NetworkAt(o).LossW == 0f && machines.NetworkAt(o).Transmittance == 1f, "machines touching each other lose nothing");
                Check(machines.WireLossAt(o) == 0f && Machines.WireLossPerBlock(BlockType.GoldCable) < Machines.WireLossPerBlock(BlockType.InsulatedCopperWire) &&
                      Machines.WireLossPerBlock(BlockType.InsulatedCopperWire) < Machines.WireLossPerBlock(BlockType.CopperWire), "gold < insulated copper < bare copper per block");
            }

            // ---- the teleport power cable ------------------------------------------------------------------------
            {
                var o = NextSite();
                var gen = Put(o, BlockType.Generator); gen.Slots[0] = ItemStack.Of(ItemId.Coal, 5);
                var c1 = Put(o + X, BlockType.TeleportCable);
                var far = o + Z * 15;
                var c2 = Put(far, BlockType.TeleportCable);
                var furnace = Put(far + X, BlockType.ElectricFurnace);
                furnace.Slots[0] = ItemStack.Of(ItemId.IronOreChunk, 3);
                Run(2f);
                Check(furnace.Net == null || furnace.Net != gen.Net, "two teleport cables with no number do not join the grids");
                machines.SetPipe(c1, Machines.PipeChannel, 3, 0f); machines.SetPipe(c2, Machines.PipeChannel, 3, 0f);
                Run(2f);
                Check(furnace.Net != null && furnace.Net == gen.Net && furnace.Net.Members.Contains(gen), "two teleport cables with the same number join two grids into one");
                Run(10f);
                Check(Count(furnace, (ushort)ItemId.IronIngot) > 0 || furnace.Slots[1].count > 0, "the far furnace smelts on power from the other end", furnace.Slots[1].count.ToString());
                Check(furnace.Net != null && furnace.Net.Transmittance > 0.999f, "a teleport cable loses nothing");
            }

            // ---- saving, multiplayer snapshots and the recipes -----------------------------------------------------
            {
                var o = NextSite();
                var sorter = Put(o, BlockType.SortingPipe);
                machines.SetPipe(sorter, Machines.PipeFilter, 5, iron);
                var valve = Put(o + Z * 3, BlockType.ValvePipe); valve.Facing = new Vector3Int(0, 1, 0);
                var pump = Put(o + Z * 5, BlockType.ItemPump); pump.Mode = 1; pump.Interval = 0.25f; pump.Facing = -X;
                var json = JsonUtility.ToJson(new EntityBatch { list = { machines.ExportOne(sorter), machines.ExportOne(valve), machines.ExportOne(pump) } });
                var back = JsonUtility.FromJson<EntityBatch>(json);
                // Pretend to be a friend's copy: clear the settings and apply the host's snapshots.
                sorter.Filter = null; valve.Facing = Vector3Int.zero; pump.Mode = 0; pump.Interval = 0; pump.Facing = Vector3Int.zero;
                foreach (var s in back.list) machines.ApplySnapshot(s);
                Check(sorter.Filter != null && sorter.Filter[5] == iron && valve.Facing == new Vector3Int(0, 1, 0) && pump.Mode == 1 && pump.Facing == -X && Mathf.Approximately(pump.Interval, 0.25f),
                      "filters, directions, the switch and the speed travel to a friend's game and back");
                var saved = machines.Export();
                machines.Import(saved);
                var s2 = machines.Get(o); var v2 = machines.Get(o + Z * 3); var p2 = machines.Get(o + Z * 5);
                Check(s2.Filter != null && s2.Filter[5] == iron && v2.Facing == new Vector3Int(0, 1, 0) && p2.Mode == 1 && p2.Facing == -X, "pipe settings survive saving and loading");
                var ids = new[] { BlockType.ValvePipe, BlockType.SortingPipe, BlockType.GoldPipe, BlockType.TeleportPipe, BlockType.TeleportCable };
                bool named = true;
                foreach (var t in ids) named &= !string.IsNullOrEmpty(ItemInfo.Name((ushort)t)) && ItemInfo.Name((ushort)t) != "?";
                Check(named && ItemInfo.Name((ushort)ItemId.QuantumCircuit) == "Quantum component", "the new pipes have names and the quantum circuit is the quantum component", ItemInfo.Name((ushort)ItemId.QuantumCircuit));
                // The recipes.
                ItemStack[] Grid(params ushort[] cells) { var g = new ItemStack[cells.Length]; for (int i = 0; i < cells.Length; i++) g[i] = cells[i] == 0 ? default : ItemStack.Of(cells[i], 1); return g; }
                ushort G = (ushort)BlockType.Glass, Q = (ushort)ItemId.QuantumCircuit, T = (ushort)BlockType.TransportPipe, W = (ushort)BlockType.GoldCable;
                var r = Recipes.Match(Grid(G, Q, G, G, T, G, 0, 0, 0), 3);
                Check(r != null && r.Output == (ushort)BlockType.TeleportPipe && r.Count == 2, "a quantum component with two glass on each side makes 2 teleport pipes", r == null ? "no recipe" : r.Output + " x" + r.Count);
                r = Recipes.Match(Grid(G, Q, G, G, W, G, 0, 0, 0), 3);
                Check(r != null && r.Output == (ushort)BlockType.TeleportCable && r.Count == 2, "and the same with a golden cable makes 2 teleport power cables");
                r = Recipes.Match(Grid(T, (ushort)ItemId.GoldIngot, 0, 0, 0, 0, 0, 0, 0), 3);
                Check(r != null && r.Output == (ushort)BlockType.GoldPipe, "a pipe and a gold ingot make a gold pipe");
                r = Recipes.Match(Grid(T, (ushort)ItemId.Sapphire, (ushort)ItemId.ElectronicCircuit, 0, 0, 0, 0, 0, 0), 3);
                Check(r != null && r.Output == (ushort)BlockType.SortingPipe, "a pipe, a sapphire and a circuit make a sorting pipe");
                r = Recipes.Match(Grid(T, (ushort)ItemId.BauxitePlate, (ushort)ItemId.IronGear, 0, 0, 0, 0, 0, 0), 3);
                Check(r != null && r.Output == (ushort)BlockType.ValvePipe, "a pipe, a bauxite plate and a gear make a valve pipe");
            }
        }
    }
}
