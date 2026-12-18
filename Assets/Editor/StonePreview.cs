using UnityEngine;

namespace Autonomia.EditorTools
{
    /// <summary>
    /// Checks and pictures for the tier 0 / tier 1 stone work: loose flint and iron pebbles, marble and sandstone
    /// (World/StoneDeposits.cs) and the chisel.
    /// - Check: generates chunks and counts marble and sandstone per stone layer (they must only be in soft stone),
    ///   checks the chisel recipe and that carving cycles through each family.
    ///   Unity.exe -batchmode -nographics -projectPath . -executeMethod Autonomia.EditorTools.StonePreview.Check
    /// - Render: a grass patch with loose stones and a wall of every marble and sandstone block (needs a graphics device).
    ///   Unity.exe -batchmode -projectPath . -executeMethod Autonomia.EditorTools.StonePreview.Render -shotOut C:/path/stone.png [-close]
    /// </summary>
    public static class StonePreview
    {
        public static void Check()
        {
            int fails = 0;
            void Expect(bool ok, string what) { Debug.Log((ok ? "[PASS] " : "[FAIL] ") + what); if (!ok) fails++; }

            var gen = new WorldGenerator(12345);
            long marble = 0, sandstone = 0, outside = 0, crust = 0, soft = 0;
            int chunks = 0, withMarble = 0;
            uint r = 7;
            for (int n = 0; n < 60; n++)
            {
                r = r * 1664525u + 1013904223u; int cx = 60 + (int)(r >> 8) % 500;
                r = r * 1664525u + 1013904223u; int cz = 60 + (int)(r >> 8) % 500;
                var c = new Chunk(cx, cz);
                gen.Fill(c);
                chunks++;
                long before = marble;
                for (int z = 0; z < Chunk.S; z++)
                    for (int x = 0; x < Chunk.S; x++)
                    {
                        int ground = c.GroundAt(x, z), softBottom = c.SoftBottom[x + z * Chunk.S];
                        for (int y = 1; y < Chunk.H; y++)
                        {
                            var b = (BlockType)c.Blocks[Chunk.Index(x, y, z)];
                            if (b == BlockType.SoftStone) soft++;
                            if (b != BlockType.Marble && b != BlockType.Sandstone) continue;
                            if (b == BlockType.Marble) marble++; else sandstone++;
                            if (y < softBottom) outside++;
                            if (b == BlockType.Sandstone && y >= ground - 6) crust++;
                        }
                    }
                if (marble > before) withMarble++;
            }
            Debug.Log($"[Stone] {chunks} chunks: marble {marble} ({100.0 * marble / System.Math.Max(1, soft + marble + sandstone):0.00}% of soft stone), " +
                      $"sandstone {sandstone} ({crust} of it in the crust under sand), marble in {withMarble} chunks");
            Expect(marble > 0, "marble is generated");
            Expect(sandstone > 0, "sandstone is generated");
            Expect(outside == 0, "marble and sandstone only in the soft stone layer (" + outside + " outside)");

            // flint only near water, and more of it per shore at lakes and ponds than at rivers
            // (a 40 x 40 chunk area around the middle; water map: 0 dry, 1 river, 2 lake or pond)
            {
                const int C = 40, M = 10;   // chunks per side, margin in blocks around them
                int cm = WorldSettings.ChunksPerSide / 2, x0 = (cm - C / 2) * Chunk.S - M, z0 = (cm - C / 2) * Chunk.S - M;
                int N = C * Chunk.S + 2 * M;
                var water = new byte[N * N];
                for (int j = 0; j < N; j++)
                    for (int i = 0; i < N; i++)
                        if (gen.WaterTop(x0 + i, z0 + j) >= 0) water[j * N + i] = (byte)(gen.RiverDistance(x0 + i, z0 + j) < 0.013f ? 1 : 2);
                int flint = 0, far = 0;
                long stillShore = 0, riverShore = 0, stillFlint = 0, riverFlint = 0;
                for (int cz = cm - C / 2; cz < cm + C / 2; cz++)
                    for (int cx = cm - C / 2; cx < cm + C / 2; cx++)
                    {
                        var c = new Chunk(cx, cz);
                        gen.Fill(c);
                        for (int z = 0; z < Chunk.S; z++)
                            for (int x = 0; x < Chunk.S; x++)
                            {
                                int i = cx * Chunk.S + x - x0, j = cz * Chunk.S + z - z0;
                                if (water[j * N + i] != 0) continue;
                                // nearest water: within 3 blocks counts as this shore's kind
                                int near = 0, best = 999;
                                for (int dz = -M; dz <= M; dz++)
                                    for (int dx = -M; dx <= M; dx++)
                                    {
                                        int wk = water[(j + dz) * N + i + dx];
                                        int d = dx * dx + dz * dz;
                                        if (wk != 0 && (d < best || (d == best && wk == 2))) { best = d; near = wk; }
                                    }
                                int g = c.GroundAt(x, z);
                                bool isFlint = g + 1 < Chunk.H && c.Blocks[Chunk.Index(x, g + 1, z)] == (byte)BlockType.FlintPebble;
                                if (isFlint) { flint++; if (best > M * M) far++; }
                                if (best > 9) continue;
                                if (near == 2) { stillShore++; if (isFlint) stillFlint++; }
                                else { riverShore++; if (isFlint) riverFlint++; }
                            }
                    }
                double stillRate = 1000.0 * stillFlint / System.Math.Max(1, stillShore), riverRate = 1000.0 * riverFlint / System.Math.Max(1, riverShore);
                Debug.Log($"[Stone] flint in 40 x 40 chunks: {flint}, {far} more than {M} blocks from water. Within 3 blocks of water, per 1000 shore blocks: " +
                          $"lakes and ponds {stillRate:0.0} ({stillFlint} on {stillShore}), rivers {riverRate:0.0} ({riverFlint} on {riverShore})");
                Expect(flint > 50, "flint lies on the ground near water");
                Expect(far == 0, "no flint more than " + M + " blocks from water");
                Expect(stillRate > riverRate * 1.4, "lake and pond shores have the most flint");
            }

            // the same chunk twice gives the same stone (lumps from neighbours included)
            var a1 = new Chunk(301, 302); gen.Fill(a1);
            var a2 = new Chunk(301, 302); gen.Fill(a2);
            Expect(System.Linq.Enumerable.SequenceEqual(a1.Blocks, a2.Blocks), "generation is repeatable");

            var grid = new ItemStack[9];
            grid[1] = ItemStack.Of(ItemId.IronPlate); grid[4] = ItemStack.Of(ItemId.Stick);
            var rec = Recipes.Match(grid, 3);
            Expect(rec != null && rec.Output == (ushort)ItemId.Chisel, "iron plate over a stick makes a chisel");

            var t = BlockType.Marble;
            for (int i = 0; i < 5; i++) t = BlockInfo.NextCarving(t);
            Expect(t == BlockType.Marble, "the chisel cycles marble through its 5 forms and back");
            t = BlockType.Sandstone;
            for (int i = 0; i < 4; i++) t = BlockInfo.NextCarving(t);
            Expect(t == BlockType.Sandstone, "the chisel cycles sandstone through its 4 forms and back");
            Expect(BlockInfo.NextCarving(BlockType.SoftStone) == BlockType.Air, "plain stone cannot be carved");
            Expect(Mining.BreakTime(BlockType.Marble, (ushort)ItemId.IronPickaxe, out _, out _) && !Mining.BreakTime(BlockType.Marble, 0, out _, out _),
                   "marble needs an iron pickaxe");

            Debug.Log(fails == 0 ? "[Autonomia] STONE CHECK PASSED" : "[Autonomia] STONE CHECK FAILED: " + fails);
            if (Application.isBatchMode) UnityEditor.EditorApplication.Exit(fails == 0 ? 0 : 1);
        }

        public static void Render()
        {
            string path = "Logs/stone-shot.png";
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-shotOut") path = args[i + 1];
            bool close = System.Array.IndexOf(args, "-close") >= 0;

            var root = new GameObject("StoneSnapshot");
            var world = root.AddComponent<VoxelWorld>();
            world.Init(12345, new Material(Resources.Load<Shader>("VoxelUnlit")) { mainTexture = BlockAtlas.Create(detailed: true) });
            int mid = WorldSettings.SizeBlocks / 2;
            var o = new Vector3Int(mid + 4, WorldSettings.Height - 30, mid + 4);
            void Put(Vector3Int p, BlockType b) => world.SetBlock(p.x, p.y, p.z, b);

            for (int z = -3; z <= 10; z++) for (int x = -3; x <= 14; x++) Put(o + new Vector3Int(x, -1, z), BlockType.Grass);
            // loose stones on the grass, flint and a few iron pebbles
            for (int z = 0; z <= 4; z++)
                for (int x = 0; x <= 10; x++)
                    if ((x * 7 + z * 3) % 4 == 0) Put(o + new Vector3Int(x, 0, z), (x + z) % 5 == 0 ? BlockType.IronPebble : BlockType.FlintPebble);
            // a wall of building stone behind them: marble forms, then sandstone forms, a pillar of three
            BlockType[] wall =
            {
                BlockType.Marble, BlockType.PolishedMarble, BlockType.MarbleBricks, BlockType.MarblePillar, BlockType.ChiseledMarble,
                BlockType.Sandstone, BlockType.SmoothSandstone, BlockType.SandstoneBricks, BlockType.ChiseledSandstone,
            };
            for (int i = 0; i < wall.Length; i++)
                for (int y = 0; y < 2; y++) Put(o + new Vector3Int(1 + i, y, 7), wall[i]);
            for (int y = 0; y < 3; y++) Put(o + new Vector3Int(12, y, 6), BlockType.MarblePillar);
            for (int x = 0; x < 3; x++) for (int z = 0; z < 2; z++) Put(o + new Vector3Int(11 + x, 0, 2 + z), BlockType.PolishedMarble);

            for (int cz = (o.z - 4) / Chunk.S; cz <= (o.z + 11) / Chunk.S; cz++)
                for (int cx = (o.x - 4) / Chunk.S; cx <= (o.x + 15) / Chunk.S; cx++) world.EnsureMesh(cx, cz);

            var camGo = new GameObject("Camera");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.55f, 0.70f, 0.85f);
            cam.fieldOfView = 55f;
            cam.nearClipPlane = 0.05f;
            camGo.transform.position = close ? o + new Vector3(3.2f, 1.3f, -0.9f) : o + new Vector3(5.5f, 4.2f, -5.5f);
            camGo.transform.LookAt(close ? o + new Vector3(4.5f, 0f, 2.2f) : o + new Vector3(5.5f, 0.5f, 4f));
            var rt = new RenderTexture(1280, 720, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var img = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            img.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            img.Apply();
            System.IO.File.WriteAllBytes(path, img.EncodeToPNG());
            RenderTexture.active = null;
            Debug.Log("[Autonomia] Stone snapshot saved to " + System.IO.Path.GetFullPath(path));
            Object.DestroyImmediate(camGo);
            Object.DestroyImmediate(root);
            if (Application.isBatchMode) UnityEditor.EditorApplication.Exit(0);
        }
    }
}
