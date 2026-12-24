namespace Autonomia
{
    /// <summary>
    /// What each biome has on its surface, placed at the very end of WorldGenerator.Fill (after trees, pebbles and
    /// forage). All numbers in World/BiomeSettings.cs. Like the rest of the world it only depends on the seed and the
    /// block position, so things that cross a chunk border (oil springs) come out the same from both sides.
    ///  - Snow: frozen ice patches on the snow, and the water frozen over.
    ///  - Desert: cacti (never touching each other) and surface oil springs (only a tier 2 fluid pump takes oil).
    ///  - Plains: tall grass and flowers (berry bushes come from Nature/Forage.cs).
    ///  - Stonelands: iron, coal and copper ore sticking out of the stone (never tin or cobaltine).
    /// </summary>
    public static class BiomeDecor
    {
        const int S = Chunk.S;
        const uint LayerDecor = 410, LayerIce = 411, LayerCactus = 412, LayerOil = 413, LayerOutcrop = 414;

        static uint Hash(uint seed, int x, int z) =>
            Noise.Mix(seed ^ Noise.Mix(unchecked((uint)x * 0x8da6b343u) ^ Noise.Mix(unchecked((uint)z * 0xd8163841u + 3u))));

        static float Unit(uint h) => (h & 0xFFFFFF) / 16777216f;

        static int FloorDiv(int a, int b) => a >= 0 ? a / b : -((-a + b - 1) / b);

        public static void Stamp(Chunk c, WorldGenerator g, WorldGenerator.Column[] cols, int G)
        {
            int seed = g.Seed;
            uint decor = Noise.SubSeed(seed, LayerDecor), ice = Noise.SubSeed(seed, LayerIce), cactus = Noise.SubSeed(seed, LayerCactus),
                 outcrop = Noise.SubSeed(seed, LayerOutcrop);
            for (int z = 0; z < S; z++)
                for (int x = 0; x < S; x++)
                {
                    var col = cols[(z + 1) * G + (x + 1)];
                    int h = col.Ground, wx = c.X * S + x, wz = c.Z * S + z;
                    if (h < 1 || h + 4 >= Chunk.H) continue;
                    var top = (BlockType)c.Blocks[Chunk.Index(x, h, z)];
                    bool airAbove = c.Blocks[Chunk.Index(x, h + 1, z)] == (byte)BlockType.Air;
                    switch (col.Biome)
                    {
                        case Biome.Snow:
                            if (col.Water > h)
                            {
                                if (BiomeSettings.FreezeWater && c.Blocks[Chunk.Index(x, col.Water, z)] == (byte)BlockType.Water)
                                    c.Blocks[Chunk.Index(x, col.Water, z)] = (byte)BlockType.Ice;
                            }
                            else if (top == BlockType.Snow && InIcePatch(ice, wx, wz)) c.Blocks[Chunk.Index(x, h, z)] = (byte)BlockType.Ice;
                            break;
                        case Biome.Desert:
                            if (top == BlockType.Sand && airAbove && col.Water < 0 && !col.Shore) Cactus(c, cactus, x, h, z, wx, wz);
                            break;
                        case Biome.Plains:
                            if (top != BlockType.Grass || !airAbove || col.Water >= 0) break;
                            float roll = Unit(Hash(decor, wx, wz));
                            if (roll < BiomeSettings.FlowerChance) Put(c, x, h + 1, z, BlockType.Flower);
                            else if (roll < BiomeSettings.FlowerChance + BiomeSettings.TallGrassChance) Put(c, x, h + 1, z, BlockType.TallGrass);
                            break;
                        case Biome.Stonelands:
                            if (top != BlockType.SoftStone || !airAbove || col.Water >= 0) break;
                            if (!col.Bare) Outcrop(c, outcrop, x, h, z, wx, wz);
                            else if (!col.Shore) OrePatch(c, outcrop, x, h, z, wx, wz);
                            break;
                    }
                }
            OilSprings(c, g, Noise.SubSeed(seed, LayerOil));
            ForestDecor.Stamp(c, g, cols, G);
        }

        static void Put(Chunk c, int x, int y, int z, BlockType t)
        {
            c.Blocks[Chunk.Index(x, y, z)] = (byte)t;
            if (y > c.MaxY) c.MaxY = y;
        }

        /// <summary>Ice patches: at most one per IcePatchScale square, a wobbly round patch near its middle.</summary>
        static bool InIcePatch(uint seed, int x, int z)
        {
            int cell = System.Math.Max(4, (int)BiomeSettings.IcePatchScale);
            float chance = System.Math.Min(1f, BiomeSettings.IcePatches / 0.38f);   // a patch covers ~38% of its square
            int cx = FloorDiv(x, cell), cz = FloorDiv(z, cell);
            for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    uint h = Hash(seed, cx + dx, cz + dz);
                    if (Unit(h) >= chance) continue;
                    float px = (cx + dx + 0.3f + 0.4f * Unit(Noise.Mix(h + 1u))) * cell, pz = (cz + dz + 0.3f + 0.4f * Unit(Noise.Mix(h + 2u))) * cell;
                    float r = cell * (0.28f + 0.14f * Unit(Noise.Mix(h + 3u))) * (1f + 0.35f * Noise.Gradient(x / 5f, z / 5f, h));
                    float ddx = x - px, ddz = z - pz;
                    if (ddx * ddx + ddz * ddz < r * r) return true;
                }
            return false;
        }

        /// <summary>Cacti: at most one per 4 x 4 square, never on the square's edge, so two never touch.</summary>
        static void Cactus(Chunk c, uint seed, int x, int h, int z, int wx, int wz)
        {
            int cx = FloorDiv(wx, 4), cz = FloorDiv(wz, 4);
            uint r = Hash(seed, cx, cz);
            if (Unit(r) >= BiomeSettings.CactusChance * 16f) return;
            if (wx != cx * 4 + 1 + (int)((r >> 24) % 2u) || wz != cz * 4 + 1 + (int)((r >> 28) % 2u)) return;
            int tall = 1 + (int)(Noise.Mix(r) % (uint)System.Math.Max(1, BiomeSettings.CactusHeight));
            for (int y = h + 1; y <= h + tall; y++)
            {
                if (c.Blocks[Chunk.Index(x, y, z)] != (byte)BlockType.Air) break;
                Put(c, x, y, z, BlockType.Cactus);
            }
        }

        /// <summary>A ragged patch of ore level with the ground, two blocks deep in its middle: at most one per square, never over the square's edge.</summary>
        static void OrePatch(Chunk c, uint seed, int x, int h, int z, int wx, int wz)
        {
            int cell = BiomeSettings.PatchCell, cx = FloorDiv(wx, cell), cz = FloorDiv(wz, cell);
            uint r = Hash(seed + 1u, cx, cz);
            if (Unit(r) >= BiomeSettings.PatchChance) return;
            uint a = Noise.Mix(r + 1u), b = Noise.Mix(r + 2u);
            float px = cx * cell + 5 + a % (uint)(cell - 9), pz = cz * cell + 5 + b % (uint)(cell - 9);
            float size = BiomeSettings.PatchRadiusMin + (BiomeSettings.PatchRadiusMax - BiomeSettings.PatchRadiusMin) * Unit(Noise.Mix(r + 3u));
            float dx = wx - px, dz = wz - pz, d = (float)System.Math.Sqrt(dx * dx + dz * dz) / (size * (1f + 0.6f * Noise.Gradient(wx / 2.3f, wz / 2.3f, r)));
            if (d > 1f) return;
            int total = 0;
            foreach (int w in BiomeSettings.PatchWeights) total += w;
            int pick = (int)(Noise.Mix(r + 4u) % (uint)total), k = 0;
            while ((pick -= BiomeSettings.PatchWeights[k]) >= 0) k++;
            for (int y = h; y >= h - (d < 0.6f ? 1 : 0); y--) c.Blocks[Chunk.Index(x, y, z)] = (byte)BiomeSettings.PatchOres[k];
        }

        /// <summary>Iron, coal or copper sticking out of the stone: one block above the ground, more in it.</summary>
        static void Outcrop(Chunk c, uint seed, int x, int h, int z, int wx, int wz)
        {
            uint r = Hash(seed, wx, wz);
            if (Unit(r) >= BiomeSettings.OutcropChance) return;
            var ores = BiomeSettings.OutcropOres;
            var weights = BiomeSettings.OutcropWeights;
            int total = 0;
            for (int i = 0; i < ores.Length && i < weights.Length; i++) total += System.Math.Max(0, weights[i]);
            if (total <= 0) return;
            int pick = (int)(Noise.Mix(r) % (uint)total);
            var ore = ores[0];
            for (int i = 0; i < ores.Length && i < weights.Length; i++)
            {
                pick -= System.Math.Max(0, weights[i]);
                if (pick < 0) { ore = ores[i]; break; }
            }
            if (ore == BlockType.TinOre || ore == BlockType.CobaltineOre) return;   // strip mining only, never on show
            Put(c, x, h + 1, z, ore);                    // sticking out
            c.Blocks[Chunk.Index(x, h, z)] = (byte)ore;
            uint more = Noise.Mix(r + 0x9E3779B9u);
            for (int k = 0; k < 2; k++)
            {
                if (((more >> (k * 4)) & 3) == 0) continue;
                int d = (int)((more >> (8 + k * 3)) % 4u);
                int nx = x + (d == 0 ? 1 : d == 1 ? -1 : 0), nz = z + (d == 2 ? 1 : d == 3 ? -1 : 0);
                if (nx < 0 || nz < 0 || nx >= S || nz >= S) continue;
                int i = Chunk.Index(nx, h, nz);
                if (c.Blocks[i] == (byte)BlockType.SoftStone) c.Blocks[i] = (byte)ore;
            }
        }

        /// <summary>
        /// Desert oil springs: at most one per OilCell square, a round puddle of oil 2-4 blocks across radius, sunk into
        /// flat dry sand with a sand rim. Oil is a liquid you can only take with the (tier 2) fluid pump.
        /// </summary>
        static void OilSprings(Chunk c, WorldGenerator g, uint seed)
        {
            int cell = System.Math.Max(16, BiomeSettings.OilCell);
            int x0 = c.X * S, z0 = c.Z * S;
            int cx0 = FloorDiv(x0 - 8, cell), cx1 = FloorDiv(x0 + S + 8, cell), cz0 = FloorDiv(z0 - 8, cell), cz1 = FloorDiv(z0 + S + 8, cell);
            for (int cz = cz0; cz <= cz1; cz++)
                for (int cx = cx0; cx <= cx1; cx++)
                {
                    uint h = Hash(seed, cx, cz);
                    if (Unit(h) >= BiomeSettings.OilChance) continue;
                    int span = cell - 16;
                    int px = cx * cell + 8 + (int)(Noise.Mix(h + 1u) % (uint)span), pz = cz * cell + 8 + (int)(Noise.Mix(h + 2u) % (uint)span);
                    int r = 2 + (int)(Noise.Mix(h + 3u) % 3u);
                    // Does any of it reach this chunk?
                    if (px + r < x0 || px - r >= x0 + S || pz + r < z0 || pz - r >= z0 + S) continue;
                    var centre = g.Sample(px, pz);
                    if (centre.Biome != Biome.Desert || centre.Water >= 0 || centre.Shore || centre.Raised > 0) continue;
                    if (g.Caves.NearEntranceMouth(px, pz, r + 4)) continue;
                    int level = centre.Ground;
                    bool ok = true;
                    for (int dz = -r - 1; dz <= r + 1 && ok; dz++)
                        for (int dx = -r - 1; dx <= r + 1 && ok; dx++)
                        {
                            if (dx * dx + dz * dz > (r + 1) * (r + 1)) continue;
                            var s = g.Sample(px + dx, pz + dz);
                            if (s.Biome != Biome.Desert || s.Water >= 0 || s.Shore || s.Ground != level) ok = false;
                        }
                    if (!ok) continue;
                    for (int dz = -r; dz <= r; dz++)
                        for (int dx = -r; dx <= r; dx++)
                        {
                            int d2 = dx * dx + dz * dz;
                            if (d2 > r * r) continue;
                            int lx = px + dx - x0, lz = pz + dz - z0;
                            if (lx < 0 || lz < 0 || lx >= S || lz >= S) continue;
                            int depth = d2 * 4 <= r * r ? 2 : 1;
                            for (int y = level - depth + 1; y <= level; y++) c.Blocks[Chunk.Index(lx, y, lz)] = (byte)BlockType.Oil;
                            int above = Chunk.Index(lx, level + 1, lz);
                            if (c.Blocks[above] != (byte)BlockType.Air) c.Blocks[above] = (byte)BlockType.Air;   // no cactus standing in oil
                            if (level + 1 < Chunk.H - 1 && c.Blocks[Chunk.Index(lx, level + 2, lz)] == (byte)BlockType.Cactus)
                                for (int y = level + 2; y < Chunk.H - 1 && c.Blocks[Chunk.Index(lx, y, lz)] == (byte)BlockType.Cactus; y++)
                                    c.Blocks[Chunk.Index(lx, y, lz)] = (byte)BlockType.Air;
                        }
                }
        }
    }
}
