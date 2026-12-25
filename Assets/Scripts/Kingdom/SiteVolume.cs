using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// A very big structure as one box of blocks (one byte a block, 255 = leave the world as it is), with its goblins, crates and
    /// other things in it. Its front looks toward -z; you come in at low z. BigSites.cs turns it and puts it into the world.
    /// </summary>
    public sealed class SiteVolume
    {
        public const byte Keep = 255;
        public const short NoLimit = 9999;

        public readonly int W, H, D;
        public readonly byte[] Cells;
        /// <summary>The local height of the ground floor's blocks: that is what stands level with the ground outside.</summary>
        public readonly int Floor;
        /// <summary>Per column (x + z * W): the land is raised to at least Low and cut down to at most High (local heights).</summary>
        public readonly short[] Low, High;
        public readonly List<StructureMarker> Markers = new List<StructureMarker>();
        /// <summary>Where you come in: just outside the gate, on the ground.</summary>
        public Vector3Int Entrance;
        /// <summary>Per column: the highest solid block of the structure, or -1.</summary>
        public short[] Top { get; private set; }
        /// <summary>Per column: under this height it is dark, like under the ground. Lower than Top where only an arch, a brow or a branch of stone hangs over open air.</summary>
        public short[] Shade { get; private set; }
        /// <summary>From this z on the structure stands in rock, not in the open.</summary>
        public int RockFrom = int.MaxValue;

        public SiteVolume(int w, int h, int d, int floor)
        {
            W = w; H = h; D = d; Floor = floor;
            Cells = new byte[w * h * d];
            for (int i = 0; i < Cells.Length; i++) Cells[i] = Keep;
            Low = new short[w * d]; High = new short[w * d];
            for (int i = 0; i < Low.Length; i++) { Low[i] = -NoLimit; High[i] = NoLimit; }
        }

        public bool In(int x, int y, int z) => x >= 0 && y >= 0 && z >= 0 && x < W && y < H && z < D;
        int At(int x, int y, int z) => (y * D + z) * W + x;
        public byte Raw(int x, int y, int z) => In(x, y, z) ? Cells[At(x, y, z)] : Keep;
        public bool Is(int x, int y, int z, BlockType b) => Raw(x, y, z) == (byte)b;
        public bool Air(int x, int y, int z) => Raw(x, y, z) == (byte)BlockType.Air;
        public bool Solid(int x, int y, int z) { byte b = Raw(x, y, z); return b != Keep && BlockInfo.IsSolid((BlockType)b); }
        public void Set(int x, int y, int z, BlockType b) { if (In(x, y, z)) Cells[At(x, y, z)] = (byte)b; }
        public void Set(Vector3Int p, BlockType b) => Set(p.x, p.y, p.z, b);

        /// <summary>Fills a box, both corners included.</summary>
        public void Box(int x0, int y0, int z0, int x1, int y1, int z1, BlockType b)
        {
            for (int y = Mathf.Max(0, Mathf.Min(y0, y1)); y <= Mathf.Min(H - 1, Mathf.Max(y0, y1)); y++)
                for (int z = Mathf.Max(0, Mathf.Min(z0, z1)); z <= Mathf.Min(D - 1, Mathf.Max(z0, z1)); z++)
                    for (int x = Mathf.Max(0, Mathf.Min(x0, x1)); x <= Mathf.Min(W - 1, Mathf.Max(x0, x1)); x++) Cells[At(x, y, z)] = (byte)b;
        }

        /// <summary>The same, but only where the box is still solid (never fills up a room).</summary>
        public void Face(int x0, int y0, int z0, int x1, int y1, int z1, BlockType b)
        {
            for (int y = y0; y <= y1; y++) for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++) if (Solid(x, y, z)) Set(x, y, z, b);
        }

        public void Guard(Vector3Int feet, GoblinKind kind, float leash, string tag) =>
            Markers.Add(new StructureMarker { Kind = MarkerKind.GoblinSpawn, Pos = feet, Guard = kind, Leash = leash, Tag = tag });

        public void Crate(Vector3Int at, string tag, ItemStack[] loot)
        {
            Set(at, BlockType.Crate);
            Markers.Add(new StructureMarker { Kind = MarkerKind.LootCrate, Pos = at, Tag = tag, Loot = loot });
        }

        public void Mark(MarkerKind kind, Vector3Int at, string tag = null, float turn = 0f) => Markers.Add(new StructureMarker { Kind = kind, Pos = at, Tag = tag, Leash = turn });

        /// <summary>Call once when it is built: from then on nothing changes any more, and several threads may read it.</summary>
        public void Done()
        {
            var top = new short[W * D];
            for (int z = 0; z < D; z++)
                for (int x = 0; x < W; x++)
                {
                    int y = H - 1;
                    while (y >= 0 && (!Solid(x, y, z) || BlockInfo.IsFortShape((BlockType)Raw(x, y, z)))) y--;   // a horn or a spike makes no shade
                    top[x + z * W] = (short)y;
                }
            Top = top;
            var shade = new short[W * D];
            bool Open(int x, int y, int z) => In(x, y, z) && (Air(x, y, z) || BlockInfo.IsFlag((BlockType)Raw(x, y, z)) || Raw(x, y, z) == Keep && y > Floor && z < RockFrom);
            bool Sky(int x, int y, int z) => Open(x, y, z) && y > top[x + z * W];
            // Daylight reaches a covered place from an open one at most three blocks away in a straight line.
            bool Lit(int x, int y, int z)
            {
                for (int side = 0; side < 4; side++)
                    for (int k = 1; k <= 3; k++)
                    {
                        int a = x + (side == 0 ? k : side == 1 ? -k : 0), b = z + (side == 2 ? k : side == 3 ? -k : 0);
                        if (Sky(a, y, b)) return true;
                        if (!Open(a, y, b)) break;
                    }
                return false;
            }
            for (int z = 0; z < D; z++)
                for (int x = 0; x < W; x++)
                {
                    int dark = top[x + z * W], y = dark;
                    while (y > 0)
                    {
                        while (y > 0 && !Open(x, y, z)) y--;         // through the roof
                        bool lit = false; int from = y;
                        while (y > 0 && Open(x, y, z)) { lit |= Lit(x, y, z); y--; }
                        if (!lit || from == y) break;
                        dark = y;
                    }
                    shade[x + z * W] = (short)dark;
                }
            Shade = shade;
        }

        public bool Touches(int x, int z) => Low[x + z * W] != -NoLimit || High[x + z * W] != NoLimit;
    }
}
