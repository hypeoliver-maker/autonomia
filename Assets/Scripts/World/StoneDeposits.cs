namespace Autonomia
{
    /// <summary>
    /// Building stone in the soft stone layer (README tier 1), found much the way you find granite and sandstone in
    /// Minecraft:
    /// - big rounded lumps of marble, and now and then a lump of sandstone, scattered through the soft stone, where
    ///   they show up in cave walls, cliffs and anything you dig;
    /// - a crust of sandstone under sand (beaches, river beds): the first few soft stone blocks below the sand.
    /// Only soft stone is ever replaced, so ores, caves, oil and the other layers are left as they are. Lumps may
    /// cross chunk borders: each chunk also draws the parts of its neighbours' lumps that reach into it.
    /// Runs in WorldGenerator.Fill after the ore veins.
    /// </summary>
    public static class StoneDeposits
    {
        const uint Layer = 0x51D;
        const int MarbleTries = 7, SandstoneTries = 1;      // per chunk; each try makes a lump 3 times in 4
        const int CrustDepth = 3;                           // sandstone blocks under a sandy surface
        const int Lowest = WorldGenerator.SoftStoneBottom - 4, Highest = WorldGenerator.WaterLevel + 40;

        static readonly byte Soft = (byte)BlockType.SoftStone;

        public static void Stamp(Chunk c, int worldSeed)
        {
            uint seed = Noise.SubSeed(worldSeed, Layer);
            for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                    Lumps(c, c.X + dx, c.Z + dz, seed);
            Crust(c);
        }

        static void Lumps(Chunk c, int cx, int cz, uint seed)
        {
            uint r = Noise.Mix(seed ^ Noise.Mix(unchecked((uint)cx * 0x8da6b343u ^ (uint)cz * 0xd8163841u)));
            for (int i = 0; i < MarbleTries + SandstoneTries; i++)
            {
                r = Noise.Mix(r + 0x6D2B79F5u);
                if ((r & 3) == 3) continue;
                bool marble = i < MarbleTries;
                float size = marble ? 1f : 0.7f;
                uint a = Noise.Mix(r ^ 0x1234567u), b = Noise.Mix(a), d = Noise.Mix(b);
                float rx = size * (2.5f + (a & 0xFF) / 255f * 2.5f);
                float rz = size * (2.5f + ((a >> 8) & 0xFF) / 255f * 2.5f);
                float ry = size * (2f + ((a >> 16) & 0xFF) / 255f * 1.5f);
                int x0 = cx * Chunk.S + (int)(b % Chunk.S), z0 = cz * Chunk.S + (int)((b >> 8) % Chunk.S);
                int y0 = Lowest + (int)(d % (uint)(Highest - Lowest));
                Fill(c, x0, y0, z0, rx, ry, rz, d, marble ? BlockType.Marble : BlockType.Sandstone);
            }
        }

        /// <summary>The part of a rough ellipsoid lump at (x0, y0, z0) that falls inside chunk c.</summary>
        static void Fill(Chunk c, int x0, int y0, int z0, float rx, float ry, float rz, uint salt, BlockType stone)
        {
            int bx = c.X * Chunk.S, bz = c.Z * Chunk.S;
            int ix = (int)rx + 1, iy = (int)ry + 1, iz = (int)rz + 1;
            int xa = System.Math.Max(x0 - ix, bx), xb = System.Math.Min(x0 + ix, bx + Chunk.S - 1);
            int za = System.Math.Max(z0 - iz, bz), zb = System.Math.Min(z0 + iz, bz + Chunk.S - 1);
            int ya = System.Math.Max(y0 - iy, 1), yb = System.Math.Min(y0 + iy, Chunk.H - 1);
            if (xa > xb || za > zb) return;
            for (int y = ya; y <= yb; y++)
                for (int z = za; z <= zb; z++)
                    for (int x = xa; x <= xb; x++)
                    {
                        float fx = (x - x0) / rx, fy = (y - y0) / ry, fz = (z - z0) / rz;
                        // a rough edge: each block is let in a little further or less far
                        uint h = Noise.Mix(salt ^ unchecked((uint)x * 73856093u ^ (uint)y * 19349663u ^ (uint)z * 83492791u));
                        float edge = 0.85f + (h & 0xFF) / 255f * 0.3f;
                        if (fx * fx + fy * fy + fz * fz > edge) continue;
                        int i = Chunk.Index(x - bx, y, z - bz);
                        if (c.Blocks[i] == Soft) c.Blocks[i] = (byte)stone;
                    }
        }

        /// <summary>Sandstone under sand: the first soft stone blocks below a sandy surface turn to sandstone.</summary>
        static void Crust(Chunk c)
        {
            for (int z = 0; z < Chunk.S; z++)
                for (int x = 0; x < Chunk.S; x++)
                {
                    int h = c.GroundAt(x, z);
                    if (h <= 0 || h >= Chunk.H || c.Blocks[Chunk.Index(x, h, z)] != (byte)BlockType.Sand) continue;
                    int y = h - 1;
                    while (y > 0 && y > h - 6 && c.Blocks[Chunk.Index(x, y, z)] == (byte)BlockType.Sand) y--;
                    for (int n = 0; n < CrustDepth && y > 0; n++, y--)
                    {
                        int i = Chunk.Index(x, y, z);
                        if (c.Blocks[i] != Soft) break;
                        c.Blocks[i] = (byte)BlockType.Sandstone;
                    }
                }
        }
    }
}
