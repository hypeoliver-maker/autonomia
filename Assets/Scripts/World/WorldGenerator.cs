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
            LayerStrataSoft = 11, LayerStrataHard = 12, LayerRegion = 13, LayerPebbles = 14, LayerWallOre = 15, LayerLavaLakes = 16;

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
        /// <summary>The biome map (World/Biomes.cs, numbers in World/BiomeSettings.cs).</summary>
        public readonly Biomes Biomes;
        public readonly OilPools Oil;   // underground oil lakes, springs and seeps (World/OilPools.cs)
        public readonly OilLakes Lakes; // the rare tier 2 oil lake in a hidden domed cavern off a regular-stone cave (World/OilLakes.cs)

        public readonly Jungles Jungles; // the jungles in the hard stone (DeepDark/Jungle.cs)
        public readonly WaterLakes WaterLakes; // the water lakes under the ground in tier 1 (World/WaterLakes.cs)
        /// <summary>Where the newest shape of the ground may come: only in land nobody had seen (World/GroundLayout.cs).</summary>
        public readonly GroundLayout Ground;
        /// <summary>Where the newer kinds of trees stand (Nature/TreeLayout.cs).</summary>
        public readonly TreeLayout Trees;

        // The lava lakes of the flat stonelands: ponds of lava, worked out the first time a square is needed.
        readonly System.Collections.Generic.Dictionary<long, Pond> lavaLakes = new System.Collections.Generic.Dictionary<long, Pond>();
        readonly uint lavaSeed;

        readonly int pondCellsPerSide;
        readonly Pond[] ponds;      // worked out the first time a square is needed (the world has 15,625 squares)
        readonly bool[] pondDone;

        /// <summary>One column of the world: the top solid block and, if any, the water surface above it.</summary>
        public struct Column
        {
            public int Ground;   // y of the top solid block
            public int Water;    // y of the top water block, or -1 for dry land
            public bool Shore;   // right next to a pond (gets a sand rim)
            public Biome Biome;  // the biome this column belongs to
            public int Raised;   // blocks a volcano lifts this column (its basalt cone), 0 elsewhere
            public int Lava;     // y of the top of a lava lake in the stonelands, 0 elsewhere (such a column is Shore too)
            public bool Bare;    // the flat stonelands: ore patches level with the ground
        }

        readonly OreLayout oreLayout;
        /// <summary>Where the older dungeon rules stay (worlds from before 22 Dec 2026).</summary>
        public readonly DungeonLayout Dungeons;

        public WorldGenerator(int seed, SaveData save = null)
        {
            Dungeons = new DungeonLayout(save);
            oreLayout = new OreLayout(save);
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
            lavaSeed = Noise.SubSeed(seed, LayerLavaLakes);
            Ground = new GroundLayout(save);
            Trees = new TreeLayout(save);
            Biomes = new Biomes(seed, Ground);
            Biomes.PlanVolcanoes(VolcanoFits);
            Caves = new Caves(this, seed);
            Oil = new OilPools(this);
            Lakes = new OilLakes(this);
            WaterLakes = new WaterLakes(this);
            Jungles = new Jungles(this, save);
        }

        Pond LavaLake(int cx, int cz)
        {
            long key = ((long)cx << 32) ^ (uint)cz;
            if (lavaLakes.TryGetValue(key, out var p)) return p;
            if (lavaLakes.Count > 8192) lavaLakes.Clear();
            return lavaLakes[key] = PlaceLavaLake(cx, cz);
        }

        /// <summary>A lava lake lies wholly in the flat stonelands, in ground that is nearly level: its lava stands at the lowest point of the rim.</summary>
        Pond PlaceLavaLake(int cx, int cz)
        {
            int cell = BiomeSettings.LavaLakeCell, margin = BiomeSettings.LavaLakeRadiusMax * 5 / 4 + 4;
            uint a = Noise.Mix(lavaSeed ^ Noise.Mix((uint)cx * 0x8da6b343u ^ (uint)cz * 0xd8163841u)), b = Noise.Mix(a + 0x9E3779B9u), c = Noise.Mix(b + 0x9E3779B9u);
            var p = new Pond { Shape = Noise.Mix(c ^ 0x5bd1e995u) };
            if ((a & 0xFFFF) / 65536f >= BiomeSettings.LavaLakeChance) return p;
            p.X = cx * cell + margin + (int)((a >> 16) % (uint)(cell - 2 * margin)); p.Z = cz * cell + margin + (int)((b >> 16) % (uint)(cell - 2 * margin));
            p.Radius = BiomeSettings.LavaLakeRadiusMin + (int)(c % (uint)(BiomeSettings.LavaLakeRadiusMax - BiomeSettings.LavaLakeRadiusMin + 1));
            p.Depth = BiomeSettings.LavaLakeDepth;
            if (p.X >= WorldSettings.SizeBlocks - margin || p.Z >= WorldSettings.SizeBlocks - margin || Moon.Contains(p.X, p.Z)) return p;
            if (!Biomes.Mix(p.X, p.Z).Bare) return p;
            int low = int.MaxValue, high = int.MinValue;
            for (int ring = 0; ring <= 2; ring++)
                for (int i = 0; i < 24; i++)
                {
                    double way = i * System.Math.PI / 12.0, r = (p.Radius * 1.25 + 2.5) * ring / 2;
                    int h = Round(LandHeight(p.X + Round((float)(System.Math.Cos(way) * r)), p.Z + Round((float)(System.Math.Sin(way) * r)), out var mix, out _));
                    if (!mix.Bare || mix.Stone < 0.6f) return p;
                    if (ring == 2 && h < low) low = h;
                    if (h > high) high = h;
                }
            p.Level = low;
            p.Active = high - low <= 4;
            return p;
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

        /// <summary>0 = flat plains, 1 = full hills (from the biome map).</summary>
        public float Hilliness(int x, int z) => Clamp01((Biomes.Mix(x, z).Rolling - 3f) / 20f);

        /// <summary>A volcano cone may stand here: snow all round it and no river under it.</summary>
        bool VolcanoFits(int x, int z, int radius)
        {
            for (int i = 0; i < 16; i++)
            {
                double a = i * System.Math.PI / 8.0;
                for (float f = 0f; f <= 1.2f; f += 0.4f)
                {
                    int px = x + Round((float)(System.Math.Cos(a) * radius * f)), pz = z + Round((float)(System.Math.Sin(a) * radius * f));
                    if (Biomes.At(px, pz) != Biome.Snow) return false;
                    if (RiverDistance(px, pz) < RiverWidth + 0.02f) return false;
                }
            }
            return true;
        }

        /// <summary>
        /// Very large regions, thousands of blocks across: about -0.5 = lowlands (few mountains, more
        /// lakes), about +0.5 = highlands (big mountain ranges). Gives the big world distinct areas.
        /// </summary>
        public float Region(int x, int z) => Noise.Fbm(x / 2600f, z / 2600f, regionSeed, 2);

        /// <summary>0 = no mountains, 1 = in the middle of a mountain range (from the biome map).</summary>
        public float Mountains(int x, int z) => Biomes.Mix(x, z).Mountain;

        /// <summary>0 in the middle of a river, growing outwards. Below RiverWidth is water.</summary>
        public float RiverDistance(int x, int z)
        {
            float wx = x + 55f * Noise.Fbm(x / 170f, z / 170f, warpXSeed, 2);
            float wz = z + 55f * Noise.Fbm(x / 170f, z / 170f, warpZSeed, 2);
            return System.Math.Abs(Noise.Fbm(wx / 400f, wz / 400f, riverSeed, 3));
        }

        /// <summary>Land plus river valleys, before lakes and ponds.</summary>
        float LandHeight(int x, int z) => LandHeight(x, z, out _, out _);

        /// <summary>
        /// Land plus river valleys and volcanoes, before lakes and ponds. The biome decides how much the ground
        /// rolls and whether mountain ridges rise (blended across borders); 'rise' is what a volcano adds.
        /// </summary>
        float LandHeight(int x, int z, out BiomeMix mix, out float rise)
        {
            mix = Biomes.Mix(x, z);
            float rolling = Noise.Fbm(x / 110f, z / 110f, rollingSeed, 4);
            float hilly = Clamp01((mix.Rolling - 3f) / 20f);
            float h = BaseHeight + rolling * mix.Rolling;

            float mountain = mix.Mountain;
            if (mountain > 0f)
            {
                float ridge = Clamp01(1f - System.Math.Abs(Noise.Fbm(x / 150f, z / 150f, ridgeSeed, 4)) * 1.6f);
                h += mountain * (10f + ridge * ridge * 42f);
            }

            float whole = h;   // before any river cuts into it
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
            // No water in the flat stonelands: rivers and lakes end at a low bank of stone.
            if (mix.Stone > 0f)
            {
                float dry = whole < WaterLevel + 3f ? WaterLevel + 3f : whole;
                h += (dry - h) * SmoothStep(0.05f, 0.3f, mix.Stone);
            }
            // Volcanoes (snow biome only, never on a river): a basalt cone on top of the land.
            rise = Biomes.VolcanoRise(x, z);
            return h + rise;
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
                int h = Round(LandHeight(x, z, out var mix, out _));
                if (mix.Stone > 0.05f) return p;               // no ponds in or beside the flat stonelands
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
            if (Moon.Contains(x, z)) return new Column { Ground = Moon.Height(Seed, x, z), Water = -1, Biome = Biome.Stonelands };
            int ground = Round(LandHeight(x, z, out var mix, out float rise));
            var col = new Column { Ground = ground, Water = ground < WaterLevel ? WaterLevel : -1, Biome = mix.Main, Raised = rise >= 0.5f ? Round(rise) : 0, Bare = mix.Bare };
            if (mix.Bare)
            {
                var p = LavaLake(x / BiomeSettings.LavaLakeCell, z / BiomeSettings.LavaLakeCell);
                if (p.Active)
                {
                    int dx = x - p.X, dz = z - p.Z;
                    float d = (float)System.Math.Sqrt(dx * dx + dz * dz), radius = PondRadius(p, x, z);
                    if (d < radius)
                    {
                        float f = d / radius;
                        col.Ground = p.Level - Round(1f + (p.Depth - 1) * (1f - f * f));
                        col.Lava = p.Level; col.Shore = true; col.Water = -1;
                        return col;
                    }
                    if (d <= radius + 2.5f) { if (col.Ground < p.Level + 1) col.Ground = p.Level + 1; col.Shore = true; }
                }
            }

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
            if (c.Biome != BiomeSettings.SpawnBiome) return false;   // you start in the plains
            if (Caves.NearEntranceMouth(x, z, 6)) return false;
            return SurfaceAt(x, z, c, Sample(x + 1, z).Ground, Sample(x - 1, z).Ground, Sample(x, z + 1).Ground, Sample(x, z - 1).Ground) == BlockType.Grass;
        }

        BlockType SurfaceAt(int x, int z, Column c, int hE, int hW, int hN, int hS)
        {
            int h = c.Ground;
            if (c.Water >= 0 || c.Shore || h <= WaterLevel + 1)
            {
                // River and lake beds, beaches and pond rims: sand. Clay only under water (Oliver: a bit
                // harder to find, and only underwater), in small spots on the bed of at most 8 blocks.
                if (c.Water >= 0 && ClaySpot(x, z)) return BlockType.Clay;
                return c.Biome == Biome.Stonelands ? BlockType.SoftStone : BlockType.Sand;   // the stonelands have no sand, even at the water
            }
            if (c.Raised > 0) return BlockType.Basalt;                  // a volcano's cone
            float snow = SnowLine + 5f * Noise.Fbm(x / 40f, z / 40f, snowSeed, 2);
            if (h >= snow) return BlockType.Snow;
            int slope = System.Math.Max(System.Math.Max(System.Math.Abs(h - hE), System.Math.Abs(h - hW)),
                                        System.Math.Max(System.Math.Abs(h - hN), System.Math.Abs(h - hS)));
            if (slope >= 3 || (h > SnowLine - 14 && slope >= 2)) return BlockType.SoftStone; // bare rock on cliffs
            if ((c.Biome == Biome.Mountains || c.Biome == Biome.Hills) && h >= BiomeSettings.PeakStone) return BlockType.SoftStone;   // stony peaks
            return BiomeSettings.Surface[(int)c.Biome];
        }

        // Clay spots: one per ClayCell x ClayCell square at most, 4 to 8 blocks around a centre that keeps 2 blocks
        // from the square's edge, so two spots never touch and a spot is never more than ClayMax blocks.
        const int ClayCell = 10, ClayMax = 8;
        static readonly int[] ClayDx = { 0, 1, 0, -1, 0, 1, -1, 1, -1 }, ClayDz = { 0, 0, 1, 0, -1, 1, 1, -1, -1 };

        /// <summary>Is (x, z) part of a clay spot? (Only used under water: see SurfaceAt.)</summary>
        bool ClaySpot(int x, int z)
        {
            int cx = x >= 0 ? x / ClayCell : (x + 1) / ClayCell - 1, cz = z >= 0 ? z / ClayCell : (z + 1) / ClayCell - 1;
            uint h = Noise.Mix(claySeed ^ Noise.Mix((uint)cx * 0x8da6b343u ^ (uint)cz * 0xd8163841u));
            if ((h & 0xFF) >= 150) return false;                          // about 6 squares in 10 have a spot
            int mx = cx * ClayCell + 2 + (int)((h >> 8) % (uint)(ClayCell - 4));
            int mz = cz * ClayCell + 2 + (int)((h >> 12) % (uint)(ClayCell - 4));
            int dx = x - mx, dz = z - mz;
            if (dx < -1 || dx > 1 || dz < -1 || dz > 1) return false;
            int size = 4 + (int)((h >> 16) % (uint)(ClayMax - 3));         // 4..8 blocks
            int skip = 1 + (int)((h >> 20) % 8u);                           // which corner/side blocks are left out
            for (int k = 0, n = 0; k < 9 && n < size; k++)
            {
                int j = k == 0 ? 0 : 1 + (k - 1 + skip) % 8;
                if (ClayDx[j] == dx && ClayDz[j] == dz) return true;
                n++;
            }
            return false;
        }

        /// <summary>The block that goes under the surface block, down to DirtDepth (the biome's own list for its own surface).</summary>
        static BlockType UnderFor(BlockType surface, Biome biome)
        {
            if (surface == BlockType.Basalt) return BlockType.Basalt;
            if (surface == BiomeSettings.Surface[(int)biome]) return BiomeSettings.Under[(int)biome];
            switch (surface)
            {
                case BlockType.Grass: return BlockType.Dirt;
                case BlockType.Sand: return BlockType.Sand;
                case BlockType.Clay: return BlockType.Sand;   // a clay spot is one block deep (at most 8 blocks in all)
                default: return BlockType.SoftStone;
            }
        }

        public void Fill(Chunk c)
        {
            if (Moon.Contains(c.X * Chunk.S, c.Z * Chunk.S)) { Moon.Fill(c, Seed); return; }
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
                    var under = UnderFor(surface, col.Biome);
                    int underDepth = surface == BlockType.Basalt ? col.Raised + BiomeSettings.BasaltRoots
                                   : surface == BiomeSettings.Surface[(int)col.Biome] ? BiomeSettings.UnderDepth[(int)col.Biome]
                                   : surface == BlockType.Sand || surface == BlockType.Clay ? 2 : DirtDepth;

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

                    for (int y = h + 1; y <= col.Lava; y++) c.Blocks[Chunk.Index(x, y, z)] = (byte)BlockType.Lava;

                    int top = System.Math.Max(h, System.Math.Max(col.Water, col.Lava));
                    if (top > maxY) maxY = top;
                }
            }
            c.MaxY = maxY;

            Caves.Carve(c, caveGround, colHard, colSoft);
            WaterLakes.Stamp(c);
            Oil.Stamp(c);   // oil pools: only the parts sealed in by rock
            Lakes.Stamp(c); // the tier 2 oil lake: a cavern with its own passage into a regular-stone cave
            c.UpdateOpenSlices();

            // Nature (Assets/Scripts/Nature/): ore veins in the stone, small bonus veins in bare cave walls
            // (all numbers in Resources/OreSettings.asset), then trees on the grass.
            bool legacy = oreLayout.IsLegacy(c.X, c.Z);
            OreGenerator.Stamp(c, Seed, legacy);
            OreGenerator.StampCaveBonus(c, Seed, legacy);
            StoneDeposits.Stamp(c, Seed);   // marble and sandstone in the soft stone (World/StoneDeposits.cs)
            Jungles.Stamp(c);   // the jungle in the hard stone, over the ore veins there
            c.UpdateOpenSlices();
            // The flat stonelands stay pure stone on top: no marble or sandstone showing.
            for (int z = 0; z < S; z++)
                for (int x = 0; x < S; x++)
                {
                    var col = cols[(z + 1) * G + (x + 1)];
                    if (!col.Bare) continue;
                    for (int y = col.Ground - 4; y <= col.Ground; y++)
                    {
                        int k = Chunk.Index(x, y, z);
                        if (c.Blocks[k] == (byte)BlockType.Marble || c.Blocks[k] == (byte)BlockType.Sandstone) c.Blocks[k] = (byte)BlockType.SoftStone;
                    }
                }
            TreePlacer.Stamp(c, this);

            ScatterPebbles(c, cols, G);
            Forage.Stamp(c, this);   // berry bushes on the plains, sticks on the ground (Nature/Forage.cs)
            BiomeDecor.Stamp(c, this, cols, G);   // ice, cactus, desert oil, tall grass and flowers, ore outcrops (World/BiomeDecor.cs)
            WildCrops.Stamp(c, this, cols, G);    // beetroot, kale, onions, beans and wheat, rare (Farming/WildCrops.cs)
        }

        // Flint only lies near water (Oliver): up to FlintReach blocks from it, most at lakes and ponds.
        const int FlintReach = 8, FlintStep = 2;

        /// <summary>
        /// For each column of the chunk: how close the nearest water is (in blocks, FlintReach + 1 if none) and
        /// whether that water is still (a lake or pond) rather than a river. Water is looked for on a grid of
        /// every FlintStep-th column around the chunk, which is plenty for a beach.
        /// </summary>
        void WaterNearby(Chunk c, float[] dist, bool[] still)
        {
            const int S = Chunk.S;
            int n = (S + 2 * FlintReach) / FlintStep + 1;
            int bx = c.X * S - FlintReach, bz = c.Z * S - FlintReach;
            var wet = new System.Collections.Generic.List<UnityEngine.Vector3Int>();   // (x, z, 1 if still water)
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    int wx = bx + i * FlintStep, wz = bz + j * FlintStep;
                    if (Sample(wx, wz).Water < 0) continue;
                    wet.Add(new UnityEngine.Vector3Int(wx, wz, RiverDistance(wx, wz) < RiverWidth ? 0 : 1));
                }
            for (int k = 0; k < S * S; k++) { dist[k] = FlintReach + 1; still[k] = false; }
            if (wet.Count == 0) return;
            for (int z = 0; z < S; z++)
                for (int x = 0; x < S; x++)
                {
                    int wx = c.X * S + x, wz = c.Z * S + z, k = z * S + x;
                    float best = float.MaxValue;
                    foreach (var w in wet)
                    {
                        float dx = w.x - wx, dz = w.y - wz, d = (float)System.Math.Sqrt(dx * dx + dz * dz);
                        // still water gets a block's head start, so a river mouth into a lake counts as the lake
                        float score = d - w.z;
                        if (score < best) { best = score; dist[k] = d; still[k] = w.z == 1; }
                    }
                }
        }

        /// <summary>
        /// Flint and iron pebbles lying on the ground (tier 0, like Vintage Story). Flint only near water: most
        /// on the shores of lakes and ponds, about half as much along rivers, none inland. Iron pebbles are very
        /// rare and on grass anywhere. Stone pebbles lie on the shore of rivers and lakes (they give soft stone).
        /// Only on dry ground with nothing on it. The rates are in Items/BalanceSettings.cs.
        /// </summary>
        void ScatterPebbles(Chunk c, Column[] cols, int G)
        {
            const int S = Chunk.S;
            var waterDist = new float[S * S];
            var stillWater = new bool[S * S];
            WaterNearby(c, waterDist, stillWater);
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
                    bool stonelands = col.Biome == Biome.Stonelands && top == BlockType.SoftStone;   // bare stone ground: iron pebbles too
                    if (top != BlockType.Grass && top != BlockType.Dirt && top != BlockType.Sand && top != BlockType.Clay && !stonelands) continue;
                    int wx = c.X * S + x, wz = c.Z * S + z;
                    uint r = Noise.Mix(pebbleSeed ^ Noise.Mix((uint)wx * 0x8da6b343u ^ (uint)wz * 0xd8163841u));
                    uint roll = r % 8000u;
                    BlockType put = BlockType.Air;
                    if (roll == 0 && (top == BlockType.Grass || stonelands)) put = BlockType.IronPebble;            // 1 in 8000
                    else if (stonelands) continue;
                    else
                    {
                        // BalanceSettings.FlintChance in 8000 right at a lake or pond, fading out FlintReach blocks away;
                        // rivers FlintRiverShare of that
                        float d = waterDist[z * S + x];
                        if (d <= FlintReach)
                        {
                            float near = System.Math.Min(1f, (FlintReach + 1f - d) / (FlintReach - 1f));
                            uint chance = (uint)(BalanceSettings.FlintChance * near * near * (stillWater[z * S + x] ? 1f : BalanceSettings.FlintRiverShare));
                            if (roll < chance) put = BlockType.FlintPebble;
                        }
                        // Stone pebbles on the shore of rivers and lakes (their own roll): pick one up for a soft stone.
                        int reach = BalanceSettings.StonePebbleReach;
                        if (put == BlockType.Air && reach > 0 && d <= reach)
                        {
                            float edge = System.Math.Min(1f, (reach + 1f - d) / reach);
                            uint stoneRoll = (r >> 13) % 8000u;
                            if (stoneRoll < (uint)(BalanceSettings.StonePebbleChance * edge)) put = BlockType.StonePebble;
                        }
                    }
                    if (put == BlockType.Air) continue;
                    c.Blocks[Chunk.Index(x, h + 1, z)] = (byte)put;
                    if (h + 1 > c.MaxY) c.MaxY = h + 1;
                }
            }
        }

        /// <summary>
        /// Where the stone layers change at this column: hard stone is below hardTop, regular stone
        /// from hardTop up to softBottom, soft stone above that up to the dirt. Each border wobbles by
        /// up to about 8 blocks.
        /// </summary>
        public void StoneLayers(int x, int z, out int hardTop, out int softBottom)
        {
            if (Moon.Contains(x, z)) { hardTop = softBottom = 0; return; }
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
