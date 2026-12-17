namespace Autonomia
{
    /// <summary>
    /// Seed-based terrain: the same seed always gives the same world. Only depends on block
    /// coordinates, so any chunk can be generated on its own at any time.
    ///
    /// Built in layers:
    /// 1. Land: hilliness (very large scale) picks flat plains or rolling hills, mountains (large
    ///    scale) raise ridged ranges, rolling (medium scale) is the up-and-down of the ground.
    /// 2. Rivers: winding lines where a warped noise crosses zero. They cut a valley down to the
    ///    water level, wider in the mountains so they become gorges instead of slots.
    /// 3. Lakes: anything below the water level fills with water (hollows in the hills, river mouths).
    /// 4. Ponds: small round pools higher up, each with its own water level, on flat-ish ground.
    /// 5. Surface: sand beaches and river beds with clay patches, rocky cliffs, snowy peaks.
    /// 7. Caves (Caves.cs): a different style in every stone layer, never crossing between layers.
    /// 6. Underground: about 540 blocks of stone in three layers (README tiers 1 to 3), each thinner
    ///    than the one above: soft stone near the surface (~210), regular stone (~180), hard stone (~150).
    ///    The borders between layers wobble a little so they are not perfectly flat.
    /// </summary>
    public sealed class WorldGenerator
    {
        /// <summary>Surface height of rivers and lakes.</summary>
        public const int WaterLevel = 540;

        const float BaseHeight = 546f;
        const int DirtDepth = 3;
        const float SnowLine = 586f;

        /// <summary>Average y where regular stone ends and soft stone begins. Soft stone is the thickest layer (~210 under plains).</summary>
        public const int SoftStoneBottom = 330;
        /// <summary>Average y where hard stone ends and regular stone begins. Regular stone ~180 thick, hard stone ~150 (the thinnest).</summary>
        public const int HardStoneTop = 150;

        // Rivers: |noise| below RiverWidth is the water channel; the valley reaches out to RiverWidth + valley.
        const float RiverWidth = 0.013f;

        // Ponds: at most one per PondCell x PondCell square, kept PondMargin away from the square's edge.
        const int PondCell = 80, PondMargin = 16;

        // Noise layer ids. Changing these changes every world, so only ever add new ones.
        const uint LayerRolling = 1, LayerHilliness = 2, LayerMountains = 3, LayerRidges = 4,
            LayerWarpX = 5, LayerWarpZ = 6, LayerRivers = 7, LayerPonds = 8, LayerClay = 9, LayerSnow = 10,
            LayerStrataSoft = 11, LayerStrataHard = 12, LayerRegion = 13, LayerPebbles = 14, LayerWallOre = 15;

        public readonly int Seed;
        readonly uint rollingSeed, hillinessSeed, mountainSeed, ridgeSeed, warpXSeed, warpZSeed, riverSeed, claySeed, snowSeed,
            strataSoftSeed, strataHardSeed, pondSeed, regionSeed;

        struct Pond
        {
            public bool Active;
            public int X, Z, Radius, Level, Depth;
            public uint Shape;
        }

        /// <summary>Pond radius at this column: wobbles by up to 25% so ponds are not perfect circles.</summary>
        static float PondRadius(in Pond p, int x, int z) => p.Radius * (1f + 0.5f * Noise.Gradient(x / 7f, z / 7f, p.Shape));

        /// <summary>The cave carver for this seed (also answers "is there a cave entrance here").</summary>
        public readonly Caves Caves;

        readonly int pondCellsPerSide;
        readonly Pond[] ponds;      // worked out the first time a square is needed (the world has 15,625 squares)
        readonly bool[] pondDone;

        /// <summary>One column of the world: the top solid block and, if any, the water surface above it.</summary>
        public struct Column
        {
            public int Ground;   // y of the top solid block
            public int Water;    // y of the top water block, or -1 for dry land
            public bool Shore;   // right next to a pond (gets a sand rim)
        }

        public WorldGenerator(int seed)
        {
            Seed = seed;
            rollingSeed = Noise.SubSeed(seed, LayerRolling);
            hillinessSeed = Noise.SubSeed(seed, LayerHilliness);
            mountainSeed = Noise.SubSeed(seed, LayerMountains);
            ridgeSeed = Noise.SubSeed(seed, LayerRidges);
            warpXSeed = Noise.SubSeed(seed, LayerWarpX);
            warpZSeed = Noise.SubSeed(seed, LayerWarpZ);
            riverSeed = Noise.SubSeed(seed, LayerRivers);
            claySeed = Noise.SubSeed(seed, LayerClay);
            snowSeed = Noise.SubSeed(seed, LayerSnow);
            strataSoftSeed = Noise.SubSeed(seed, LayerStrataSoft);
            strataHardSeed = Noise.SubSeed(seed, LayerStrataHard);
            pondSeed = Noise.SubSeed(seed, LayerPonds);
            regionSeed = Noise.SubSeed(seed, LayerRegion);

            pondCellsPerSide = (WorldSettings.SizeBlocks + PondCell - 1) / PondCell;
            ponds = new Pond[pondCellsPerSide * pondCellsPerSide];
            pondDone = new bool[ponds.Length];
            Caves = new Caves(this, seed);
        }

        Pond GetPond(int cx, int cz)
        {
            int i = cz * pondCellsPerSide + cx;
            if (!pondDone[i])
            {
                ponds[i] = PlacePond(cx, cz, pondSeed);
                pondDone[i] = true;
            }
            return ponds[i];
        }

        static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;

        /// <summary>0 below lo, 1 above hi, smooth in between.</summary>
        static float SmoothStep(float lo, float hi, float v)
        {
            float t = Clamp01((v - lo) / (hi - lo));
            return t * t * (3f - 2f * t);
        }

        static int Round(float v) => (int)System.Math.Round(v);

        /// <summary>0 = flat plains, 1 = full hills.</summary>
        public float Hilliness(int x, int z) => SmoothStep(-0.25f, 0.25f, Noise.Fbm(x / 320f, z / 320f, hillinessSeed, 2));

        /// <summary>
        /// Very large regions, thousands of blocks across: about -0.5 = lowlands (few mountains, more
        /// lakes), about +0.5 = highlands (big mountain ranges). Gives the big world distinct areas.
        /// </summary>
        public float Region(int x, int z) => Noise.Fbm(x / 2600f, z / 2600f, regionSeed, 2);

        /// <summary>0 = no mountains, 1 = in the middle of a mountain range.</summary>
        public float Mountains(int x, int z)
        {
            float shift = 0.9f * Region(x, z); // highlands lower the bar for mountains, lowlands raise it
            return SmoothStep(0.12f - shift, 0.38f - shift, Noise.Fbm(x / 420f, z / 420f, mountainSeed, 2));
        }

        /// <summary>0 in the middle of a river, growing outwards. Below RiverWidth is water.</summary>
        public float RiverDistance(int x, int z)
        {
            float wx = x + 55f * Noise.Fbm(x / 170f, z / 170f, warpXSeed, 2);
            float wz = z + 55f * Noise.Fbm(x / 170f, z / 170f, warpZSeed, 2);
            return System.Math.Abs(Noise.Fbm(wx / 400f, wz / 400f, riverSeed, 3));
        }

        /// <summary>Land plus river valleys, before lakes and ponds.</summary>
        float LandHeight(int x, int z)
        {
            float rolling = Noise.Fbm(x / 110f, z / 110f, rollingSeed, 4);
            float hilly = Hilliness(x, z);
            float h = BaseHeight + rolling * (3f + 20f * hilly);

            float mountain = Mountains(x, z);
            if (mountain > 0f)
            {
                float ridge = Clamp01(1f - System.Math.Abs(Noise.Fbm(x / 150f, z / 150f, ridgeSeed, 4)) * 1.6f);
                h += mountain * (10f + ridge * ridge * 42f);
            }

            // River valley: the channel is cut below the water level, the banks slope down to just
            // above it. Wider valleys in hills and mountains, so rivers become gorges, not slots.
            float valley = 0.04f + 0.04f * hilly + 0.12f * mountain;
            float r = RiverDistance(x, z);
            if (r < RiverWidth)
            {
                float core = 1f - r / RiverWidth;                       // 1 in the middle of the channel
                float bed = WaterLevel - 1.5f - 2.5f * core;            // 2 to 4 blocks deep
                if (h > bed) h = bed;
            }
            else if (r < RiverWidth + valley)
            {
                const float bank = WaterLevel + 1f;
                if (h > bank)
                {
                    float t = SmoothStep(RiverWidth, RiverWidth + valley, r);
                    h = bank + (h - bank) * t;
                }
            }
            return h;
        }

        Pond PlacePond(int cx, int cz, uint pondSeed)
        {
            var p = new Pond();
            uint r1 = Noise.Mix(pondSeed ^ Noise.Mix((uint)(cz * pondCellsPerSide + cx) + 0x1234567u));
            uint r2 = Noise.Mix(r1 + 0x9E3779B9u);
            uint r3 = Noise.Mix(r2 + 0x9E3779B9u);
            if ((r1 & 0xFF) >= 100) return p; // about 40% of squares try to get a pond

            int span = PondCell - 2 * PondMargin;
            p.X = cx * PondCell + PondMargin + (int)((r1 >> 8) % (uint)span);
            p.Z = cz * PondCell + PondMargin + (int)((r2 >> 8) % (uint)span);
            p.Radius = 4 + (int)(r2 % 7u);         // 4..10 blocks, up to 25% more where the edge wobbles out
            p.Shape = Noise.Mix(r3 ^ 0x5bd1e995u);
            p.Depth = 2 + (int)(r3 % 3u);          // 2..4 blocks deep in the middle
            if (p.X + p.Radius * 1.25f + 4 >= WorldSettings.SizeBlocks || p.Z + p.Radius * 1.25f + 4 >= WorldSettings.SizeBlocks) return p;

            // The pond only works where the ground around it is roughly level: its water level is the
            // lowest point of the rim, so the water can never spill over the side.
            int rimMin = int.MaxValue, rimMax = int.MinValue;
            for (int i = 0; i < 24; i++)
            {
                double a = i * System.Math.PI * 2.0 / 24.0;
                int x = p.X + Round((float)(System.Math.Cos(a) * (p.Radius * 1.25f + 2.5f)));
                int z = p.Z + Round((float)(System.Math.Sin(a) * (p.Radius * 1.25f + 2.5f)));
                int h = Round(LandHeight(x, z));
                if (h < rimMin) rimMin = h;
                if (h > rimMax) rimMax = h;
            }
            int centre = Round(LandHeight(p.X, p.Z));
            p.Level = rimMin;
            if (p.Level <= WaterLevel + 2) return p;           // lakes and rivers already cover the low ground
            if (centre - p.Level > 3) return p;                // a hill top, not a hollow
            if (rimMax - p.Level > 9) return p;                // too steep: the pond would hang on a slope
            p.Active = true;
            return p;
        }

        /// <summary>Everything about one column: ground height and water.</summary>
        public Column Sample(int x, int z)
        {
            int ground = Round(LandHeight(x, z));
            var col = new Column { Ground = ground, Water = ground < WaterLevel ? WaterLevel : -1 };

            int pcx = x / PondCell, pcz = z / PondCell;
            if (x >= 0 && z >= 0 && pcx < pondCellsPerSide && pcz < pondCellsPerSide)
            {
                var p = GetPond(pcx, pcz);
                if (p.Active)
                {
                    int dx = x - p.X, dz = z - p.Z;
                    float d = (float)System.Math.Sqrt(dx * dx + dz * dz);
                    float radius = PondRadius(p, x, z);
                    if (d < radius)
                    {
                        float f = d / radius;
                        int bowl = p.Level - Round(1f + (p.Depth - 1) * (1f - f * f));
                        if (bowl < col.Ground) col.Ground = bowl;
                        col.Water = p.Level;
                    }
                    else if (d <= radius + 2.5f)
                    {
                        // A low rim seals the pond where the ground dips between rim samples.
                        if (col.Ground < p.Level + 1) col.Ground = p.Level + 1;
                        col.Shore = col.Ground <= p.Level + 2;
                    }
                }
            }

            if (col.Ground < 4) col.Ground = 4;
            if (col.Ground > WorldSettings.Height - 4) col.Ground = WorldSettings.Height - 4;
            if (col.Water <= col.Ground) col.Water = -1;
            return col;
        }

        /// <summary>y of the top solid block at this column (under any water).</summary>
        public int Height(int x, int z) => Sample(x, z).Ground;

        /// <summary>y of the top water block at this column, or -1 if it is dry.</summary>
        public int WaterTop(int x, int z) => Sample(x, z).Water;

        /// <summary>
        /// A dry, grassy, fairly flat spot as close to the middle of the world as possible.
        /// Returns the (x, z) column; stand on top of Height(x, z).
        /// </summary>
        public void FindSpawn(out int sx, out int sz)
        {
            int mid = WorldSettings.SizeBlocks / 2;
            for (int r = 0; r < 300; r++)
            {
                for (int dz = -r; dz <= r; dz++)
                {
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (System.Math.Max(System.Math.Abs(dx), System.Math.Abs(dz)) != r) continue; // ring only
                        int x = mid + dx, z = mid + dz;
                        if (IsGoodSpawn(x, z)) { sx = x; sz = z; return; }
                    }
                }
            }
            sx = mid; sz = mid;
        }

        bool IsGoodSpawn(int x, int z)
        {
            var c = Sample(x, z);
            if (c.Water >= 0 || c.Shore || c.Ground <= WaterLevel + 1 || c.Ground >= SnowLine - 6) return false;
            if (Caves.NearEntranceMouth(x, z, 6)) return false;
            return SurfaceAt(x, z, c, Sample(x + 1, z).Ground, Sample(x - 1, z).Ground, Sample(x, z + 1).Ground, Sample(x, z - 1).Ground) == BlockType.Grass;
        }

        BlockType SurfaceAt(int x, int z, Column c, int hE, int hW, int hN, int hS)
        {
            int h = c.Ground;
            if (c.Water >= 0 || c.Shore || h <= WaterLevel + 1)
            {
                // River and lake beds, beaches and pond rims: sand. Clay only under water (Oliver: a bit
                // harder to find, and only underwater), in scattered patches on the bed.
                if (c.Water >= 0 && Noise.Fbm(x / 24f, z / 24f, claySeed, 2) > 0.30f) return BlockType.Clay;
                return BlockType.Sand;
            }
            float snow = SnowLine + 5f * Noise.Fbm(x / 40f, z / 40f, snowSeed, 2);
            if (h >= snow) return BlockType.Snow;
            int slope = System.Math.Max(System.Math.Max(System.Math.Abs(h - hE), System.Math.Abs(h - hW)),
                                        System.Math.Max(System.Math.Abs(h - hN), System.Math.Abs(h - hS)));
            if (slope >= 3 || (h > SnowLine - 14 && slope >= 2)) return BlockType.SoftStone; // bare rock on cliffs
            return BlockType.Grass;
        }

        /// <summary>The block that goes under the surface block, down to DirtDepth.</summary>
        static BlockType UnderFor(BlockType surface)
        {
            switch (surface)
            {
                case BlockType.Grass: return BlockType.Dirt;
                case BlockType.Sand: return BlockType.Sand;
                case BlockType.Clay: return BlockType.Clay;
                default: return BlockType.SoftStone;
            }
        }

        public void Fill(Chunk c)
        {
            const int S = Chunk.S;
            const int G = S + 2; // one extra column on each side, for slopes
            var cols = new Column[G * G];
            int ox = c.X * S - 1, oz = c.Z * S - 1;
            for (int z = 0; z < G; z++)
                for (int x = 0; x < G; x++)
                    cols[z * G + x] = Sample(ox + x, oz + z);

            var colGround = new int[S * S];
            var caveGround = new int[S * S];   // lowest ground of the column and its neighbours: caves stay under that
            var colHard = new int[S * S];
            var colSoft = new int[S * S];
            for (int z = 0; z < G; z++)
                for (int x = 0; x < G; x++)
                    c.Ground[z * G + x] = (short)cols[z * G + x].Ground;

            int maxY = 0;
            for (int z = 0; z < S; z++)
            {
                for (int x = 0; x < S; x++)
                {
                    int i = (z + 1) * G + (x + 1);
                    var col = cols[i];
                    int h = col.Ground;
                    var surface = SurfaceAt(c.X * S + x, c.Z * S + z, col, cols[i + 1].Ground, cols[i - 1].Ground, cols[i + G].Ground, cols[i - G].Ground);
                    var under = UnderFor(surface);
                    int underDepth = surface == BlockType.Sand || surface == BlockType.Clay ? 2 : DirtDepth;

                    StoneLayers(c.X * S + x, c.Z * S + z, out int hardTop, out int softBottom);
                    int ci = x + z * S;
                    colGround[ci] = h; colHard[ci] = hardTop; colSoft[ci] = softBottom;
                    c.HardTop[ci] = (short)hardTop; c.SoftBottom[ci] = (short)softBottom;
                    int low = h;
                    for (int nz = -1; nz <= 1; nz++)
                        for (int nx = -1; nx <= 1; nx++)
                            low = System.Math.Min(low, cols[i + nz * G + nx].Ground);
                    caveGround[ci] = low;
                    for (int y = 0; y <= h; y++)
                    {
                        BlockType t;
                        if (y == h) t = surface;
                        else if (y >= h - underDepth) t = under;
                        else if (y >= softBottom) t = BlockType.SoftStone;
                        else if (y >= hardTop) t = BlockType.Stone;
                        else t = BlockType.HardStone;
                        c.Blocks[Chunk.Index(x, y, z)] = (byte)t;
                    }
                    for (int y = h + 1; y <= col.Water; y++)
                        c.Blocks[Chunk.Index(x, y, z)] = (byte)BlockType.Water;

                    int top = col.Water > h ? col.Water : h;
                    if (top > maxY) maxY = top;
                }
            }
            c.MaxY = maxY;

            Caves.Carve(c, caveGround, colHard, colSoft);
            c.UpdateOpenSlices();

            // Nature (Assets/Scripts/Nature/): metal veins in the stone, then trees on the grass.
            OreGenerator.Stamp(c, Seed);
            OreInCaveWalls(c);
            TreePlacer.Stamp(c, this);

            ScatterPebbles(c, cols, G);
        }

        /// <summary>
        /// Where the stone layers change at this column: hard stone is below hardTop, regular stone
        /// from hardTop up to softBottom, soft stone above that up to the dirt. Each border wobbles by
        /// up to about 8 blocks.
        /// </summary>
        /// <summary>
        /// Ore you can see from inside a soft stone cave, like Minecraft: about 2 in every 100 bare cave
        /// wall blocks start a small patch (3-7) of ore growing into the rock. Iron is the most common;
        /// coal higher up, tin only near the bottom. Stays inside this chunk and inside the soft stone.
        /// </summary>
        void OreInCaveWalls(Chunk c)
        {
            const int S = Chunk.S;
            uint seed = Noise.SubSeed(Seed, LayerWallOre);
            for (int y = 1; y < Chunk.H - 1; y++)
            {
                if (!c.Open[y]) continue;                     // no cave in this slice of the chunk
                for (int z = 1; z < S - 1; z++)
                {
                    for (int x = 1; x < S - 1; x++)
                    {
                        int i = Chunk.Index(x, y, z);
                        if (c.Blocks[i] != (byte)BlockType.SoftStone) continue;
                        int ci = x + z * S;
                        if (y >= c.GroundAt(x, z) - 4) continue;   // not the dirt under the surface
                        bool bare = c.Blocks[Chunk.Index(x + 1, y, z)] == 0 || c.Blocks[Chunk.Index(x - 1, y, z)] == 0 ||
                                    c.Blocks[Chunk.Index(x, y + 1, z)] == 0 || c.Blocks[Chunk.Index(x, y - 1, z)] == 0 ||
                                    c.Blocks[Chunk.Index(x, y, z + 1)] == 0 || c.Blocks[Chunk.Index(x, y, z - 1)] == 0;
                        if (!bare) continue;
                        int wx = c.X * S + x, wz = c.Z * S + z;
                        uint r = Noise.Mix(seed ^ Noise.Mix((uint)wx * 0x8da6b343u ^ (uint)y * 0x165667b1u ^ (uint)wz * 0xd8163841u));
                        if (r % 1000u >= 20u) continue;
                        uint k = (r >> 10) % 100u;
                        BlockType ore = k < 55 ? BlockType.IronOre
                                      : k < 80 ? (y > 440 ? BlockType.CoalOre : BlockType.IronOre)
                                      : k < 95 ? BlockType.CopperOre
                                      : (y < 390 ? BlockType.TinOre : BlockType.CopperOre);
                        GrowWallOre(c, x, y, z, ore, 3 + (int)((r >> 20) % 5u), r);
                    }
                }
            }
        }

        static void GrowWallOre(Chunk c, int x, int y, int z, BlockType ore, int size, uint r)
        {
            const int S = Chunk.S;
            int px = x, py = y, pz = z, placed = 0;
            for (int tries = 0; placed < size && tries < size * 6; tries++)
            {
                int i = Chunk.Index(px, py, pz);
                if (c.Blocks[i] == (byte)BlockType.SoftStone) { c.Blocks[i] = (byte)ore; placed++; }
                r = Noise.Mix(r + 0x9E3779B9u);
                switch (r % 6u)
                {
                    case 0: if (px < S - 1) px++; break;
                    case 1: if (px > 0) px--; break;
                    case 2: if (py < Chunk.H - 2) py++; break;
                    case 3: if (py > 1) py--; break;
                    case 4: if (pz < S - 1) pz++; break;
                    default: if (pz > 0) pz--; break;
                }
            }
        }

        /// <summary>
        /// Flint and iron pebbles lying on the ground (tier 0, like Vintage Story). Flint is fairly common,
        /// more so on beaches; iron pebbles are very rare. Only on dry ground with nothing on it.
        /// </summary>
        void ScatterPebbles(Chunk c, Column[] cols, int G)
        {
            const int S = Chunk.S;
            uint pebbleSeed = Noise.SubSeed(Seed, LayerPebbles);
            for (int z = 0; z < S; z++)
            {
                for (int x = 0; x < S; x++)
                {
                    var col = cols[(z + 1) * G + (x + 1)];
                    int h = col.Ground;
                    if (col.Water >= 0 || h + 1 >= Chunk.H) continue;
                    var top = (BlockType)c.Blocks[Chunk.Index(x, h, z)];
                    if (c.Blocks[Chunk.Index(x, h + 1, z)] != (byte)BlockType.Air) continue;
                    if (top != BlockType.Grass && top != BlockType.Dirt && top != BlockType.Sand && top != BlockType.Clay) continue;
                    int wx = c.X * S + x, wz = c.Z * S + z;
                    uint r = Noise.Mix(pebbleSeed ^ Noise.Mix((uint)wx * 0x8da6b343u ^ (uint)wz * 0xd8163841u));
                    uint roll = r % 8000u;
                    BlockType put = BlockType.Air;
                    if (roll == 0 && top == BlockType.Grass) put = BlockType.IronPebble;            // 1 in 8000
                    else if (roll < (top == BlockType.Sand || top == BlockType.Clay ? 130u : 45u)) put = BlockType.FlintPebble;
                    if (put == BlockType.Air) continue;
                    c.Blocks[Chunk.Index(x, h + 1, z)] = (byte)put;
                    if (h + 1 > c.MaxY) c.MaxY = h + 1;
                }
            }
        }

        public void StoneLayers(int x, int z, out int hardTop, out int softBottom)
        {
            hardTop = HardStoneTop + Round(8f * Noise.Fbm(x / 70f, z / 70f, strataHardSeed, 2));
            softBottom = SoftStoneBottom + Round(8f * Noise.Fbm(x / 70f, z / 70f, strataSoftSeed, 2));
        }

        /// <summary>Which stone is at this depth if nothing else is there (for ores, caves and tools later).</summary>
        public BlockType StoneAt(int x, int y, int z)
        {
            StoneLayers(x, z, out int hardTop, out int softBottom);
            return y >= softBottom ? BlockType.SoftStone : y >= hardTop ? BlockType.Stone : BlockType.HardStone;
        }
    }
}
