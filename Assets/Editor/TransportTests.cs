using UnityEngine;

namespace Autonomia.EditorTools
{
    /// <summary>
    /// Headless checks of item pipes, the item pump (routing, rate, power), and fluid pipes, the fluid pump
    /// and tanks. Called from AutonomiaEditorTools.SelfTest. Builds small setups high in the air near the
    /// middle of the world, away from the other machine tests.
    /// </summary>
    public static class TransportTests
    {
        static VoxelWorld world;
        static Machines machines;

        // Outside play mode Machines.Awake does not run, so the world does not tell it about edits: do it here.
        static void Put(Vector3Int p, BlockType t)
        {
            var before = world.GetBlock(p.x, p.y, p.z);
            world.SetBlock(p.x, p.y, p.z, t);
            if (Machines.Instance != machines) machines.OnBlockChanged(p.x, p.y, p.z, before, t);
        }

        static void Run(float seconds)
        {
            for (int i = 0, n = Mathf.RoundToInt(seconds / 0.1f); i < n; i++) machines.Step(0.1f);
        }

        static int Count(BlockEntity e, ushort id)
        {
            int n = 0;
            foreach (var s in e.Slots) if (s.id == id) n += s.count;
            return n;
        }

        public static void Run(VoxelWorld w, System.Action<bool, string> Check)
        {
            world = w;
            var go = new GameObject("TransportTestMachines");
            machines = go.AddComponent<Machines>();
            int mid = WorldSettings.SizeBlocks / 2;
            var o = new Vector3Int(mid + 70, WorldSettings.Height - 40, mid - 70);
            try
            {
                ItemChecks(o, Check);
                FluidChecks(o + new Vector3Int(0, 0, 20), Check);
                RecipeChecks(Check);
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>
        /// Saves the pipe, tank and fluid pump tiles (and the item pipe tile) blown up 8x, to look at by hand:
        /// Unity.exe -batchmode -nographics -projectPath . -executeMethod Autonomia.EditorTools.TransportTests.PreviewTiles -tileOut C:/path/tiles.png
        /// </summary>
        public static void PreviewTiles()
        {
            string path = "Logs/transport-tiles.png";
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-tileOut") path = args[i + 1];
            var atlas = BlockAtlas.Create(detailed: true);
            int[] tiles = { BlockInfo.Tile(BlockType.TransportPipe, 0), BlockInfo.FluidPipeTile, BlockInfo.TankSideTile, BlockInfo.TankTopTile, BlockInfo.FluidPumpTile };
            const int n = 32, scale = 8, gap = 4;
            var img = new Texture2D(tiles.Length * (n + gap) * scale, n * scale, TextureFormat.RGBA32, false);
            var bg = new Color(0.35f, 0.5f, 0.3f);
            for (int t = 0; t < tiles.Length; t++)
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        var c = atlas.GetPixel(tiles[t] * n + x, y);
                        c = Color.Lerp(bg, new Color(c.r, c.g, c.b), c.a);
                        for (int dy = 0; dy < scale; dy++)
                            for (int dx = 0; dx < scale; dx++) img.SetPixel((t * (n + gap) + x) * scale + dx, y * scale + dy, c);
                    }
            img.Apply();
            System.IO.File.WriteAllBytes(path, img.EncodeToPNG());
            Object.DestroyImmediate(img);
            Object.DestroyImmediate(atlas);
            Debug.Log("Transport tiles saved to " + System.IO.Path.GetFullPath(path));
            if (Application.isBatchMode) UnityEditor.EditorApplication.Exit(0);
        }

        /// <summary>
        /// Renders a small pipe and tank setup on a stone platform to a PNG (needs a graphics device, so no -nographics):
        /// Unity.exe -batchmode -projectPath . -executeMethod Autonomia.EditorTools.TransportTests.Snapshot -shotOut C:/path/shot.png
        /// </summary>
        public static void Snapshot()
        {
            string path = "Logs/transport-shot.png";
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-shotOut") path = args[i + 1];
            var root = new GameObject("TransportSnapshot");
            world = root.AddComponent<VoxelWorld>();
            world.Init(12345, new Material(Resources.Load<Shader>("VoxelUnlit")) { mainTexture = BlockAtlas.Create(detailed: true) });
            machines = root.AddComponent<Machines>();
            int mid = WorldSettings.SizeBlocks / 2;
            var o = new Vector3Int(mid + 4, WorldSettings.Height - 30, mid + 4);
            for (int z = -2; z <= 9; z++) for (int x = -2; x <= 12; x++) Put(o + new Vector3Int(x, -1, z), BlockType.Stone);
            // Items: crate, pump with a generator, pipes going up and along, crate.
            Put(o, BlockType.Crate); Put(o + new Vector3Int(1, 0, 0), BlockType.ItemPump); Put(o + new Vector3Int(1, 0, -1), BlockType.Generator);
            for (int x = 2; x <= 4; x++) Put(o + new Vector3Int(x, 0, 0), BlockType.TransportPipe);
            for (int y = 1; y <= 2; y++) Put(o + new Vector3Int(4, y, 0), BlockType.TransportPipe);
            for (int x = 5; x <= 8; x++) Put(o + new Vector3Int(x, 2, 0), BlockType.TransportPipe);
            Put(o + new Vector3Int(9, 2, 0), BlockType.Crate);
            Put(o + new Vector3Int(9, 1, 0), BlockType.Crate); Put(o + new Vector3Int(9, 0, 0), BlockType.Crate);
            machines.Get(o).Slots[0] = ItemStack.Of(ItemId.IronIngot, 64);
            machines.Get(o).Slots[1] = ItemStack.Of(ItemId.CopperOreChunk, 64);
            machines.Get(o + new Vector3Int(1, 0, -1)).Slots[0] = ItemStack.Of(ItemId.Coal, 10);
            machines.Get(o + new Vector3Int(1, 0, 0)).Interval = 0.5f;
            // Fluids: a fluid pump between a full tank and pipes to a stack of three tanks.
            var f = o + new Vector3Int(0, 0, 5);
            Put(f, BlockType.FluidTank); Put(f + new Vector3Int(1, 0, 0), BlockType.FluidPump); Put(f + new Vector3Int(1, 0, 1), BlockType.Generator);
            for (int x = 2; x <= 5; x++) Put(f + new Vector3Int(x, 0, 0), BlockType.FluidPipe);
            for (int y = 0; y < 3; y++) Put(f + new Vector3Int(6, y, 0), BlockType.FluidTank);
            Put(f + new Vector3Int(8, 0, 0), BlockType.FluidTank);
            machines.Get(f + new Vector3Int(1, 0, 1)).Slots[0] = ItemStack.Of(ItemId.Coal, 10);
            var src = machines.Get(f); src.Fluid = BlockType.Water; src.FluidAmount = Machines.TankLitres;
            var oil = machines.Get(f + new Vector3Int(8, 0, 0)); oil.Fluid = BlockType.Oil; oil.FluidAmount = 9000f;
            var low = machines.Get(f + new Vector3Int(6, 0, 0)); low.Fluid = BlockType.Water; low.FluidAmount = 10000f;
            for (int i = 0; i < 25; i++) machines.Step(0.1f);
            for (int cz = (o.z - 3) / Chunk.S; cz <= (o.z + 10) / Chunk.S; cz++)
                for (int cx = (o.x - 3) / Chunk.S; cx <= (o.x + 13) / Chunk.S; cx++) world.EnsureMesh(cx, cz);

            var camGo = new GameObject("Camera");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.55f, 0.70f, 0.85f);
            cam.fieldOfView = 55f;
            bool close = System.Array.IndexOf(args, "-close") >= 0;
            camGo.transform.position = close ? o + new Vector3(3.2f, 2.6f, -1.6f) : o + new Vector3(4.5f, 5.5f, -6.5f);
            camGo.transform.LookAt(close ? o + new Vector3(6.5f, 1f, 3.5f) : o + new Vector3(4.5f, 0.5f, 3.5f));
            // The meshes TransportView draws each frame in the game: build them here and show them on plain objects.
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            typeof(Machines).GetMethod("RebuildFluids", flags).Invoke(machines, null);
            typeof(Machines).GetMethod("DrawItems", flags).Invoke(machines, new object[] { camGo.transform, 0f });
            foreach (var (mesh, mat) in new[] { ("fluidMesh", "fluidMat"), ("itemMesh", "itemMat") })
            {
                var m = (Mesh)typeof(Machines).GetField(mesh, flags).GetValue(machines);
                if (m == null) continue;
                var show = new GameObject(mesh);
                show.transform.SetParent(root.transform);
                show.AddComponent<MeshFilter>().sharedMesh = m;
                show.AddComponent<MeshRenderer>().sharedMaterial = (Material)typeof(Machines).GetField(mat, flags).GetValue(machines);
            }
            var rt = new RenderTexture(1280, 720, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var img = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            img.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            img.Apply();
            System.IO.File.WriteAllBytes(path, img.EncodeToPNG());
            RenderTexture.active = null;
            Debug.Log("Transport snapshot saved to " + System.IO.Path.GetFullPath(path) + " (" + machines.ItemsInPipes + " items in pipes)");
            Object.DestroyImmediate(camGo);
            Object.DestroyImmediate(root);
            if (Application.isBatchMode) UnityEditor.EditorApplication.Exit(0);
        }

        static ItemStack[] Grid(int _, params object[] cells)
        {
            var g = new ItemStack[9];
            for (int i = 0; i < cells.Length && i < 9; i++)
            {
                if (cells[i] == null) continue;
                g[i] = ItemStack.Of(cells[i] is ItemId item ? (ushort)item : (ushort)(BlockType)cells[i]);
            }
            return g;
        }

        static void RecipeChecks(System.Action<bool, string> Check)
        {
            const ItemId I = ItemId.IronIngot, C = ItemId.CopperIngot, P = ItemId.IronPlate, E = ItemId.ElectronicCircuit, G = ItemId.IronGear, M = ItemId.MachineCasing;
            var pipe = Recipes.Match(Grid(3, I, BlockType.Glass, I), 3);
            Check(pipe != null && pipe.Output == (ushort)BlockType.TransportPipe && pipe.Count == 4, "iron, glass, iron make 4 item pipes");
            var fluidPipe = Recipes.Match(Grid(2, BlockType.TransportPipe, ItemId.CactusSubstance), 2);
            Check(fluidPipe != null && fluidPipe.Output == (ushort)BlockType.FluidPipe && fluidPipe.Count == 1, "an item pipe and cactus substance make a waterproof pipe");
            Check(Recipes.Match(Grid(3, C, BlockType.Glass, C), 3) == null, "copper and glass no longer make a liquid pipe");
            Check(Recipes.SmeltFor((ushort)BlockType.Cactus)?.Output == (ushort)ItemId.CactusSubstance, "cactus smelts into cactus substance");
            Check(Recipes.Match(Grid(3, P, E, P, G, M, G), 3)?.Output == (ushort)BlockType.ItemPump,
                  "item pump: 2 plates, a circuit, 2 gears and a machine casing");
            Check(Recipes.Match(Grid(3, ItemId.BauxitePlate, ItemId.IndustrialCircuit, ItemId.BauxitePlate, ItemId.BauxitePlate, ItemId.Motor, ItemId.BauxitePlate, null, BlockType.FluidPipe), 3)?.Output == (ushort)BlockType.FluidPump,
                  "fluid pump (tier 2): bauxite plates, an industrial circuit, a motor and a waterproof pipe under it");
            Check(Recipes.Match(Grid(3, P, BlockType.Glass, P, BlockType.Glass, null, BlockType.Glass, P, BlockType.Glass, P), 3)?.Output == (ushort)BlockType.FluidTank,
                  "tank: iron plates in the corners, glass on the sides");
            foreach (var id in new[] { BlockType.TransportPipe, BlockType.FluidPipe, BlockType.FluidTank, BlockType.FluidPump })
                Check(ItemIcons.TryGet((ushort)id, out _), "icon for " + id);
        }

        // ---- items -------------------------------------------------------------------------------------

        static void ItemChecks(Vector3Int o, System.Action<bool, string> Check)
        {
            const ushort iron = (ushort)ItemId.IronIngot, dirt = (ushort)BlockType.Dirt;
            // crate A | pump (generator on top) | 6 pipes | crate B; a branch up from the 4th pipe to crate C.
            var aPos = o; var pumpPos = o + Vector3Int.right; var bPos = o + new Vector3Int(8, 0, 0);
            var cPos = o + new Vector3Int(5, 6, 0);
            Put(aPos, BlockType.Crate);
            Put(pumpPos, BlockType.ItemPump);
            Put(pumpPos + Vector3Int.up, BlockType.Generator);
            for (int x = 2; x <= 7; x++) Put(o + new Vector3Int(x, 0, 0), BlockType.TransportPipe);
            Put(bPos, BlockType.Crate);
            var a = machines.Get(aPos); var pump = machines.Get(pumpPos); var b = machines.Get(bPos);
            var gen = machines.Get(pumpPos + Vector3Int.up);
            gen.Slots[0] = ItemStack.Of(ItemId.Coal, 10);

            Check(pump != null && pump.Slots.Length == 0 && TransportUI.Handles(BlockType.ItemPump), "the item pump is a slotless machine with a rate panel");
            a.Slots[0] = ItemStack.Of(ItemId.IronIngot, 10);
            pump.Interval = 0.5f;
            Run(1.2f);
            Check(machines.ItemsInPipes > 0 && Count(a, iron) < 10, "a powered pump sends items into the pipe (" + machines.ItemsInPipes + " in the pipe)");
            var net = machines.NetworkAt(pumpPos);
            Check(net != null && Mathf.Abs(net.DemandW - Machines.ItemPumpW(0.5f)) < 0.01f,
                  "a pump at 2 items a second asks " + Machines.ItemPumpW(0.5f) + " W (" + (net?.DemandW ?? -1) + ")");
            Run(8f);
            Check(Count(b, iron) == 10 && Count(a, iron) == 0 && machines.ItemsInPipes == 0, "all 10 iron went through 6 pipes into the far crate (" + Count(b, iron) + ")");

            // Rate: one item every 10 s, and the power it costs.
            a.Slots[0] = ItemStack.Of(ItemId.IronIngot, 10);
            pump.Interval = 10f;
            pump.Progress = 0f;
            Run(25f);
            int sent = 10 - Count(a, iron);
            Check(sent == 2, "at 1 item / 10 s the pump sends 2 items in 25 s (" + sent + ")");
            Check(Mathf.Abs(machines.NetworkAt(pumpPos).DemandW - Machines.ItemPumpW(10f)) < 0.01f && Machines.ItemPumpW(10f) < 15f &&
                  Machines.ItemPumpW(0.5f) > Machines.ItemPumpW(2f) && Machines.ItemPumpW(0.5f) <= 130f,
                  "pump power rises with its rate but stays low (" + Machines.ItemPumpW(60f).ToString("0") + " to " + Machines.ItemPumpW(0.5f).ToString("0") + " W)");

            // Branching: B has room for 4 more iron only, so the next 6 go on to C; nothing is lost.
            for (int y = 1; y <= 5; y++) Put(o + new Vector3Int(5, y, 0), BlockType.TransportPipe);
            Put(cPos, BlockType.Crate);
            var c = machines.Get(cPos);
            for (int i = 0; i < 9; i++) b.Slots[i] = ItemStack.Of(BlockType.Dirt, 64);
            b.Slots[8] = ItemStack.Of(ItemId.IronIngot, 60);
            a.Slots[0] = ItemStack.Of(ItemId.IronIngot, 10);
            pump.Interval = 0.5f;
            Run(12f);
            Check(Count(b, iron) == 64 && Count(c, iron) == 6 && Count(b, dirt) == 8 * 64 && Count(a, iron) == 0,
                  "items fill the nearest crate, then go on to the next one (B " + Count(b, iron) + ", C " + Count(c, iron) + ")");

            // Nowhere to go: the pump waits and asks for no power.
            a.Slots[0] = ItemStack.Of(BlockType.Sand, 5);
            c.Slots[0] = default; for (int i = 0; i < 9; i++) c.Slots[i] = ItemStack.Of(BlockType.Dirt, 64);
            Run(3f);
            Check(Count(a, (ushort)BlockType.Sand) == 5 && machines.NetworkAt(pumpPos).DemandW == 0f, "with every crate full the pump waits and uses no power");

            // A destination taken away mid-way: the items in the pipe go on to another crate.
            for (int i = 0; i < 9; i++) { b.Slots[i] = default; c.Slots[i] = default; }
            a.Slots[0] = ItemStack.Of(ItemId.IronIngot, 6);
            Run(2.5f);
            int before = machines.ItemsInPipes;
            Put(bPos, BlockType.Air);
            Run(10f);
            Check(before > 0 && Count(c, iron) == 6 && machines.ItemsInPipes == 0, "when the target crate is broken, items in the pipe reroute to another (" + Count(c, iron) + " of 6)");
            Put(bPos, BlockType.Crate);
            b = machines.Get(bPos);

            // No power: nothing moves.
            gen.Slots[0] = default; gen.Fuel = 0f;
            a.Slots[0] = ItemStack.Of(ItemId.IronIngot, 5);
            for (int i = 0; i < 9; i++) c.Slots[i] = default;
            Run(5f);
            Check(Count(a, iron) == 5, "without power the pump does not move anything");
            gen.Slots[0] = ItemStack.Of(ItemId.Coal, 10);

            // Saving with items in the pipe: after loading they carry on.
            Run(1.6f);
            int inPipe = machines.ItemsInPipes;
            var saved = machines.Export();
            machines.Import(saved);
            Run(8f);
            b = machines.Get(bPos); a = machines.Get(aPos);
            int arrived = Count(b, iron) + Count(machines.Get(cPos), iron);
            Check(inPipe > 0 && arrived == 5 && Count(a, iron) == 0 && Mathf.Approximately(machines.Get(pumpPos).Interval, 0.5f),
                  "items in pipes, the pipes and the pump rate survive saving and loading (" + arrived + " of 5 arrived, " + inPipe + " were in the pipe)");

            // Breaking a pipe under moving items: they leave the pipe (in the game they drop on the ground).
            a.Slots[0] = ItemStack.Of(ItemId.IronIngot, 4);
            Run(2f);
            Put(o + new Vector3Int(6, 0, 0), BlockType.Air);
            Put(o + new Vector3Int(5, 2, 0), BlockType.Air);
            Run(6f);
            Check(machines.ItemsInPipes == 0, "items fall out of a broken pipe instead of getting stuck");

            // Cheap: a long pipe full of items costs little per tick.
            var far = o + new Vector3Int(0, -12, 0);
            Put(far, BlockType.Crate);
            Put(far + Vector3Int.right, BlockType.ItemPump);
            Put(far + Vector3Int.right + Vector3Int.down, BlockType.Generator);
            const int length = 400;
            for (int x = 2; x < 2 + length; x++) Put(far + new Vector3Int(x, 0, 0), BlockType.TransportPipe);
            Put(far + new Vector3Int(2 + length, 0, 0), BlockType.Crate);
            var src = machines.Get(far);
            for (int i = 0; i < 9; i++) src.Slots[i] = ItemStack.Of(BlockType.SoftStone, 64);
            machines.Get(far + Vector3Int.right + Vector3Int.down).Slots[0] = ItemStack.Of(ItemId.Coal, 64);
            var farPump = machines.Get(far + Vector3Int.right);
            farPump.Interval = 0.5f;
            Run(60f);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 100; i++) machines.Step(0.1f);
            watch.Stop();
            Check(machines.ItemsInPipes >= 100 && watch.Elapsed.TotalMilliseconds < 100.0,
                  "100 ticks with " + machines.ItemsInPipes + " items in a 400 block pipe take " + watch.Elapsed.TotalMilliseconds.ToString("0.0") + " ms");
        }


        // ---- fluids ------------------------------------------------------------------------------------

        static void FluidChecks(Vector3Int o, System.Action<bool, string> Check)
        {
            // An oil pool block | fluid pump on it (generator beside) | 4 fluid pipes | tank, with a second tank on top of it.
            var oil = o; var pumpPos = o + Vector3Int.up; var tankPos = o + new Vector3Int(5, 1, 0);
            Put(oil, BlockType.Oil);
            Put(pumpPos, BlockType.FluidPump);
            Put(pumpPos + new Vector3Int(0, 0, -1), BlockType.Generator);
            for (int x = 1; x <= 4; x++) Put(pumpPos + new Vector3Int(x, 0, 0), BlockType.FluidPipe);
            Put(tankPos, BlockType.FluidTank);
            var pump = machines.Get(pumpPos);
            var tank = machines.Get(tankPos);
            var gen = machines.Get(pumpPos + new Vector3Int(0, 0, -1));
            gen.Slots[0] = ItemStack.Of(ItemId.Coal, 10);
            Check(machines.TanksReached(pump) == 1, "the fluid pump finds the tank at the end of its pipes");
            Run(1f);
            Check(machines.NetworkAt(pumpPos).DemandW == Machines.FluidPumpW, "a working fluid pump uses " + Machines.FluidPumpW + " W");
            Run(9f);
            Check(world.GetBlock(oil.x, oil.y, oil.z) == BlockType.Air && tank.Fluid == BlockType.Oil && Mathf.Abs(tank.FluidAmount - Machines.SourceLitres) < 1f,
                  "the fluid pump drinks an oil block and pumps 1000 L of oil into the tank (" + tank.FluidAmount.ToString("0") + " L)");
            Run(2f);
            Check(machines.NetworkAt(pumpPos).DemandW == 0f && !pump.Running, "with nothing left to pump it stops and uses no power");

            // A tank stores one fluid only.
            Check(Machines.TankRoom(tank, BlockType.Water) == 0f && Machines.TankRoom(tank, BlockType.Oil) > 0f, "a tank with oil takes no water");

            // Tank to tank, into a stack: the pipe feeds the top tank, which drains into the bottom one.
            var src = o + new Vector3Int(0, 1, 8);
            var pump2Pos = src + Vector3Int.right;
            Put(src, BlockType.FluidTank);
            Put(pump2Pos, BlockType.FluidPump);
            Put(pump2Pos + Vector3Int.down, BlockType.Generator);
            for (int x = 2; x <= 5; x++) Put(src + new Vector3Int(x, 1, 0), BlockType.FluidPipe);
            Put(pump2Pos + Vector3Int.up, BlockType.FluidPipe);
            var low = src + new Vector3Int(6, 0, 0);
            Put(low, BlockType.FluidTank);
            Put(low + Vector3Int.up, BlockType.FluidTank);
            var source = machines.Get(src);
            var bottom = machines.Get(low);
            var top = machines.Get(low + Vector3Int.up);
            machines.Get(pump2Pos + Vector3Int.down).Slots[0] = ItemStack.Of(ItemId.Coal, 10);
            source.Fluid = BlockType.Water; source.FluidAmount = 5000f;
            Run(10f);
            Check(source.FluidAmount < 3000f && bottom.FluidAmount > 2000f && top.FluidAmount < 1000f,
                  "a fluid pump empties one tank into a stack of tanks, which fills from the bottom (source " + source.FluidAmount.ToString("0") +
                  ", bottom " + bottom.FluidAmount.ToString("0") + ", top " + top.FluidAmount.ToString("0") + ")");
            Run(20f);
            Check(source.FluidAmount == 0f && source.Fluid == BlockType.Air && Mathf.Abs(bottom.FluidAmount + top.FluidAmount - 5000f) < 1f && bottom.Fluid == BlockType.Water,
                  "all 5000 L arrive, none lost (" + (bottom.FluidAmount + top.FluidAmount).ToString("0") + " L)");

            source.Fluid = BlockType.Water; source.FluidAmount = Machines.TankLitres;
            Run(80f);
            Check(Mathf.Abs(bottom.FluidAmount - Machines.TankLitres) < 1f && top.FluidAmount > 4000f && top.FluidAmount <= Machines.TankLitres,
                  "the bottom tank fills to " + Machines.TankLitres + " L, the rest stays in the top one (" + top.FluidAmount.ToString("0") + " L)");

            var saved = machines.Export();
            machines.Import(saved);
            var again = machines.Get(low);
            Check(again != null && again.Fluid == BlockType.Water && Mathf.Abs(again.FluidAmount - Machines.TankLitres) < 1f &&
                  machines.TanksReached(machines.Get(pump2Pos)) == 1, "tank contents and fluid pipes survive saving and loading");

            LeftoverChecks(o + new Vector3Int(0, 0, 16), Check);
        }

        // A pump still holding liquid that nothing connected takes any more dumps it, if the new liquid has somewhere to go.
        static void LeftoverChecks(Vector3Int intake, System.Action<bool, string> Check)
        {
            var pumpPos = intake + Vector3Int.up; var end = pumpPos + new Vector3Int(3, 0, 0);
            var genPos = pumpPos + new Vector3Int(0, 0, -1);
            Put(intake, BlockType.Water);
            Put(pumpPos, BlockType.FluidPump);
            Put(genPos, BlockType.Generator);
            for (int x = 1; x <= 2; x++) Put(pumpPos + new Vector3Int(x, 0, 0), BlockType.FluidPipe);
            Put(end, BlockType.FluidTank);
            machines.Get(genPos).Slots[0] = ItemStack.Of(ItemId.Coal, 10);
            Run(1f);
            Put(end, BlockType.Air);   // the tank is broken while the pump is half way through a water block
            float held = machines.Get(pumpPos).FluidAmount;
            Put(intake, BlockType.Oil);
            Run(1f);
            machines.Import(machines.Export());
            var pump = machines.Get(pumpPos);
            Check(held > 0f && held < Machines.SourceLitres && pump.Fluid == BlockType.Water && Mathf.Approximately(pump.FluidAmount, held),
                  "with nowhere to send water or oil the pump keeps the water it holds, also over a save (" + pump.FluidAmount.ToString("0") + " L)");

            Put(end, BlockType.Refinery);
            Run(10f);
            var refinery = machines.Get(end);
            Check(refinery.Fluid == BlockType.Oil && Mathf.Abs(refinery.FluidAmount - Machines.SourceLitres) < 1f,
                  "a pump holding water that nothing takes dumps it and pumps oil into a refinery (" + refinery.FluidAmount.ToString("0") + " L)");

            // Over and over: each round stops half way, so the pump starts the next one holding the other liquid.
            int worked = 0;
            for (int i = 0; i < 4; i++)
            {
                var liquid = i % 2 == 0 ? BlockType.Water : BlockType.Oil;
                Put(end, BlockType.Air);
                Put(intake, liquid);
                Put(end, liquid == BlockType.Oil ? BlockType.Refinery : BlockType.FluidTank);
                var to = machines.Get(end);
                if (liquid == BlockType.Water) { to.Fluid = liquid; to.FluidAmount = 100f; }   // a water tank: it takes no oil
                float before = to.FluidAmount;
                Run(1f);
                if (to.Fluid == liquid && to.FluidAmount > before + 100f && machines.Get(pumpPos).FluidAmount > 0f) worked++;
            }
            Check(worked == 4, "the pump changes between water and oil again and again without getting stuck (" + worked + " of 4)");
        }
    }
}
