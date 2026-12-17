using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Puts ore veins into the stone. Called at the end of WorldGenerator.Fill for each chunk.
    /// Vein positions and shapes depend only on the world seed and block coordinates (no state), so
    /// every chunk agrees on a vein even when it crosses a chunk border.
    ///
    /// For now every ore is in the soft stone (tier 1), as Oliver set it:
    ///   coal       near the top of the layer, a bit rare but big veins (20-40)
    ///   iron       6-12 per vein
    ///   copper     5-10 per vein
    ///   tin        4-9 per vein, only at the bottom of the layer
    ///   cobaltine  1-3 per vein, rare, at the bottom of the layer (tier 1's "holy shit" find)
    /// Zinc, nickel, gold and uranium are not generated yet (they belong to later tiers).
    /// Veins only replace soft stone, so they can never leak into another layer. Each mined ore block
    /// also has a grade (poor / normal / rich, see Mining.OreGrade) that sets how much it gives.
    ///
    /// The world is cut into 16 x 16 x 16 cells; a hash of each cell decides if it holds a vein of a
    /// given ore, where it starts and how many blocks it has. The vein grows block by block from there.
    /// </summary>
    public static class OreGenerator
    {
        const int S = Chunk.S;
        const int Cell = 16;

        struct Ore
        {
            public BlockType Type;
            public int MinY, MaxY;   // vein starts only appear in this height band
            public float Chance;     // chance per cell
            public int MinSize, MaxSize;
            public uint Layer;       // noise layer id (own number per ore, never reuse)
        }

        // Soft stone runs from about y 330 (its bottom) up to the dirt (about y 540).
        static readonly Ore[] Ores =
        {
            // Oliver: ores were too hard to find, iron most of all -> roughly 2-3x the chances.
            new Ore { Type = BlockType.CoalOre,      MinY = 470, MaxY = 535, Chance = 0.14f,  MinSize = 20, MaxSize = 40, Layer = 210 },
            new Ore { Type = BlockType.IronOre,      MinY = 380, MaxY = 525, Chance = 0.30f,  MinSize = 6,  MaxSize = 12, Layer = 211 },
            new Ore { Type = BlockType.CopperOre,    MinY = 370, MaxY = 515, Chance = 0.18f,  MinSize = 5,  MaxSize = 10, Layer = 212 },
            new Ore { Type = BlockType.TinOre,       MinY = 336, MaxY = 380, Chance = 0.24f,  MinSize = 4,  MaxSize = 9,  Layer = 213 },
            new Ore { Type = BlockType.CobaltineOre, MinY = 336, MaxY = 362, Chance = 0.05f,  MinSize = 1,  MaxSize = 3,  Layer = 214 },
        };

        static int FloorDiv(int a, int b) => a >= 0 ? a / b : -((-a + b - 1) / b);

        static uint CellHash(uint seed, int cx, int cy, int cz)
        {
            unchecked
            {
                return Noise.Mix(seed ^ Noise.Mix((uint)cx * 0x27d4eb2du + 1u) ^ Noise.Mix((uint)cy * 0x165667b1u + 7u) ^ Noise.Mix((uint)cz * 0x9E3779B1u + 13u));
            }
        }

        static readonly Vector3Int[] Dirs =
        {
            new Vector3Int(1, 0, 0), new Vector3Int(-1, 0, 0), new Vector3Int(0, 1, 0),
            new Vector3Int(0, -1, 0), new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1),
        };

        static readonly List<Vector3Int> vein = new List<Vector3Int>(64);
        static readonly HashSet<Vector3Int> veinSet = new HashSet<Vector3Int>();

        public static void Stamp(Chunk c, int worldSeed)
        {
            int ox = c.X * S, oz = c.Z * S;
            for (int o = 0; o < Ores.Length; o++)
            {
                var ore = Ores[o];
                uint seed = Noise.SubSeed(worldSeed, ore.Layer);
                int pad = ore.MaxSize / 2 + 2; // a vein never reaches further than this from its start
                int cx0 = FloorDiv(ox - pad, Cell), cx1 = FloorDiv(ox + S - 1 + pad, Cell);
                int cz0 = FloorDiv(oz - pad, Cell), cz1 = FloorDiv(oz + S - 1 + pad, Cell);
                int cy0 = FloorDiv(ore.MinY, Cell), cy1 = FloorDiv(ore.MaxY, Cell);

                for (int cz = cz0; cz <= cz1; cz++)
                    for (int cx = cx0; cx <= cx1; cx++)
                        for (int cy = cy0; cy <= cy1; cy++)
                        {
                            uint h = CellHash(seed, cx, cy, cz);
                            if ((h & 0xFFFF) / 65536f >= ore.Chance) continue;
                            uint h2 = Noise.Mix(h + 0x9E3779B9u);
                            int px = cx * Cell + (int)(h2 & 0xF);
                            int py = cy * Cell + (int)((h2 >> 4) & 0xF);
                            int pz = cz * Cell + (int)((h2 >> 8) & 0xF);
                            if (py < ore.MinY || py > ore.MaxY) continue;
                            int size = ore.MinSize + (int)((h2 >> 12) % (uint)(ore.MaxSize - ore.MinSize + 1));
                            if (px + pad < ox || px - pad >= ox + S || pz + pad < oz || pz - pad >= oz + S) continue;
                            Grow(Noise.Mix(h2 ^ 0x5bd1e995u), px, py, pz, size);
                            Write(c, ore.Type);
                        }
            }
        }

        /// <summary>Grows a vein of exactly 'size' touching blocks from a start block (same every time for a seed).</summary>
        static void Grow(uint seed, int x, int y, int z, int size)
        {
            vein.Clear();
            veinSet.Clear();
            var start = new Vector3Int(x, y, z);
            vein.Add(start);
            veinSet.Add(start);
            uint r = seed;
            for (int tries = 0; vein.Count < size && tries < size * 20; tries++)
            {
                r = Noise.Mix(r + 0x9E3779B9u);
                var from = vein[(int)(r % (uint)vein.Count)];
                var next = from + Dirs[(r >> 16) % 6u];
                if (veinSet.Add(next)) vein.Add(next);
            }
        }

        static void Write(Chunk c, BlockType type)
        {
            int ox = c.X * S, oz = c.Z * S;
            foreach (var p in vein)
            {
                int lx = p.x - ox, lz = p.z - oz;
                if (lx < 0 || lz < 0 || lx >= S || lz >= S || p.y < 1 || p.y >= Chunk.H) continue;
                int i = Chunk.Index(lx, p.y, lz);
                if (c.Blocks[i] == (byte)BlockType.SoftStone) c.Blocks[i] = (byte)type;
            }
        }
    }
}
