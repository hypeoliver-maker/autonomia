namespace Autonomia
{
    // All choices are stable per world. No scene objects or updates for scenery.
    static class ForestDecor
    {
        const int S = Chunk.S;
        static bool Forest(Biome b) => b == Biome.OakForest || b == Biome.SpruceForest;
        static uint Roll(uint seed, int x, int z) =>
            Noise.Mix(seed ^ Noise.Mix((uint)x * 0x8da6b343u) ^ Noise.Mix((uint)z * 0xd8163841u));

        static void Put(Chunk c, int x, int y, int z, BlockType type)
        {
            c.Blocks[Chunk.Index(x,y,z)] = (byte)type;
            if (y > c.MaxY) c.MaxY = y;
        }

        // Called only for eligible ordinary trees, never rubber groves. Use world coordinates
        // for the whole outline before clipping it to this chunk, just like live trees.
        public static bool DeadTree(Chunk c, WorldGenerator g, Biome biome, int x, int ground, int z, uint tree)
        {
            if (!Forest(biome)) return false;
            uint h = Noise.Mix(tree ^ 0x5ca7a1u);
            uint roll = h % 100;
            if (roll > 1) return false;
            int y = ground + 1;
            void Wood(int wx, int wy, int wz, BlockType type)
            {
                int lx = wx - c.X*S, lz = wz - c.Z*S;
                if ((uint)lx >= S || (uint)lz >= S || wy >= Chunk.H) return;
                var old = (BlockType)c.Blocks[Chunk.Index(lx,wy,lz)];
                if (old == BlockType.Air || BlockInfo.IsLeaves(old)) Put(c,lx,wy,lz,type);
            }

            int side = (int)(h >> 8) & 3;
            if (roll == 1)
            {
                // Pick a dry, level run of ground. Leave one block of daylight after the stump.
                int length = 3 + (int)((h >> 16) % 3);
                for (int attempt = 0; attempt < 4; attempt++)
                {
                    int dir = (side + attempt) & 3;
                    int dx = dir == 0 ? 1 : dir == 2 ? -1 : 0;
                    int dz = dir == 1 ? 1 : dir == 3 ? -1 : 0;
                    int i = 1;
                    for (; i <= length + 1; i++)
                    {
                        int px = x + i*dx, pz = z + i*dz;
                        if ((uint)px >= WorldSettings.SizeBlocks || (uint)pz >= WorldSettings.SizeBlocks) break;
                        var col = g.Sample(px,pz);
                        if (col.Ground != ground || col.Water >= 0 || col.Shore || g.Caves.NearEntranceMouth(px,pz,1)) break;
                    }
                    if (i <= length + 1) continue;
                    Wood(x,y,z,BlockType.DeadTrunk);
                    for (int j = 2; j <= length + 1; j++)
                        Wood(x+j*dx,y,z+j*dz,dx == 0 ? BlockType.FallenLogZ : BlockType.FallenLogX);
                    return true;
                }
                return false;
            }

            // A snapped crown and uneven, upturned limbs give a bare snag its silhouette.
            int height = 5 + (int)((h >> 18) % 4);
            for (int i = 0; i < height; i++) Wood(x,y+i,z,BlockType.DeadTrunk);
            int sign = (side & 1) == 0 ? 1 : -1;
            int ax = side < 2 ? sign : 0, az = side < 2 ? 0 : sign;
            int fork = y + height - 3;
            Wood(x+ax,fork,z+az,ax == 0 ? BlockType.FallenLogZ : BlockType.FallenLogX);
            Wood(x+ax,fork+1,z+az,BlockType.DeadTrunk);
            Wood(x-ax,fork-1,z-az,ax == 0 ? BlockType.FallenLogZ : BlockType.FallenLogX);
            if ((h & 4096) != 0) Wood(x+az,fork+1,z-ax,BlockType.DeadTrunk);
            return true;
        }

        public static void Stamp(Chunk c, WorldGenerator g, WorldGenerator.Column[] cols, int stride)
        {
            uint seed = Noise.SubSeed(g.Seed, 425);
            uint chunk = Roll(seed,c.X,c.Z);
            if (chunk % 9 == 0) Boulder(c,g,cols,stride,Noise.Mix(chunk));
            for (int z = 0; z < S; z++)
            for (int x = 0; x < S; x++)
            {
                var col = cols[(z+1)*stride+x+1];
                int wx = c.X*S+x, wz = c.Z*S+z, y = col.Ground + 1;
                if (y <= 1 || y + 3 >= Chunk.H) continue;
                if (col.Water >= y)
                {
                    // The plant occupies the air just above shallow water. Leave the source intact.
                    if (col.Water > y+1 || (!Forest(col.Biome) && col.Biome != Biome.Plains && col.Biome != Biome.Hills)) continue;
                    int water = col.Water;
                    if ((BlockType)c.Blocks[Chunk.Index(x,water,z)] != BlockType.Water ||
                        (BlockType)c.Blocks[Chunk.Index(x,water+1,z)] != BlockType.Air) continue;
                    if (Noise.Gradient(wx/6f,wz/6f,seed) > .12f && Roll(seed,wx,wz)%100 < (water == y ? 64 : 27))
                        Put(c,x,water+1,z,BlockType.Reeds);
                    continue;
                }

                if (!Forest(col.Biome) || (BlockType)c.Blocks[Chunk.Index(x,y-1,z)] != BlockType.Grass ||
                    (BlockType)c.Blocks[Chunk.Index(x,y,z)] != BlockType.Air) continue;
                // Little drifts of related flowers, with clear ground between them.
                uint patch = Roll(seed ^ 0x173au, wx/12, wz/12);
                if (patch % 5 != 0) continue;
                int dx = wx%12 - 2 - (int)((patch >> 8)%8), dz = wz%12 - 2 - (int)((patch >> 16)%8);
                if (dx*dx + dz*dz <= 5 && Roll(seed,wx,wz)%4 == 0) Put(c,x,y,z,BlockType.Wildflowers);
            }
        }

        static void Boulder(Chunk c, WorldGenerator g, WorldGenerator.Column[] cols, int stride, uint h)
        {
            int cx = 2+(int)(h%(S-4)), cz = 2+(int)((h>>8)%(S-4));
            var col = cols[(cz+1)*stride+cx+1];
            int y = col.Ground+1;
            if (!Forest(col.Biome) || y < 2 || y+2 >= Chunk.H || g.Caves.NearEntranceMouth(c.X*S+cx,c.Z*S+cz,3)) return;
            // Check the whole footprint before writing. Never bury a resource or replace a trunk.
            bool wide = (h & 65536) != 0;
            int Height(int dx, int dz)
            {
                if ((h & 131072) != 0) dx = -dx;
                if ((h & 262144) != 0) dz = -dz;
                if ((h & 524288) != 0) (dx,dz) = (dz,dx);
                if (dx == 0 && dz == 0) return 2;
                if (dx == 1 && dz == 0 || wide && dz == 1 && dx >= 0) return 2;
                if (dx*dx + dz*dz <= 1 || dx == 1 && dz == 1 || wide && dx == -1 && dz == 1) return 1;
                return 0;
            }
            for (int pass = 0; pass < 2; pass++)
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int n = Height(dx,dz), x = cx+dx, z = cz+dz;
                if (n == 0) continue;
                if ((BlockType)c.Blocks[Chunk.Index(x,y-1,z)] != BlockType.Grass) return;
                for (int i = 0; i < n; i++)
                {
                    if (pass == 1) Put(c,x,y+i,z,BlockType.MossyRock);
                    else if ((BlockType)c.Blocks[Chunk.Index(x,y+i,z)] != BlockType.Air) return;
                }
            }
        }
    }
}
