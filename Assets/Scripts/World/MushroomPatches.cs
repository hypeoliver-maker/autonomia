using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Mushrooms on the cave floors of tier 1 and tier 2 (Oliver, 23 Dec 2026): rare, but where they grow there are a lot of them. The world is cut
    /// into squares; some have a patch at one depth of each tier, and if that patch touches a cave, its floor is full of mushrooms. Where they
    /// stand depends on the seed and the block position only. They do not grow back.
    /// </summary>
    public static class MushroomPatches
    {
        const int S = Chunk.S;
        const int Square = 80, Radius = 8, Tall = 12;             // blocks: one patch at most per square and tier; how wide, and how far up and down
        const float ChanceSoft = 0.6f, ChanceRegular = 0.2f;      // that a square has one (most of them lie in solid rock and are never seen)
        const float Thick = 0.55f;                                // share of the floor with mushrooms on it, in the middle of a patch

        static uint Roll(uint seed, int a, int b) => Noise.Mix(seed ^ Noise.Mix((uint)a * 0x9e3779b1u ^ (uint)b * 0x85ebca77u));

        /// <summary>The middle of the patch of this square, if it has one. y is a depth inside the layer, not yet a floor.</summary>
        static bool Patch(WorldGenerator g, int sx, int sz, bool deep, out Vector3Int mid)
        {
            mid = default;
            if (sx < 0 || sz < 0 || (sx + 1) * Square > WorldSettings.SizeBlocks || (sz + 1) * Square > WorldSettings.SizeBlocks) return false;
            uint r = Roll(Noise.SubSeed(g.Seed, deep ? 221u : 220u), sx, sz);
            if ((r & 0xFFFF) / 65536f >= (deep ? ChanceRegular : ChanceSoft)) return false;
            uint q = Noise.Mix(r + 0x9E3779B9u);
            int room = Square - 2 * Radius;
            int x = sx * Square + Radius + (int)(q % (uint)room), z = sz * Square + Radius + (int)((q >> 8) % (uint)room);
            g.StoneLayers(x, z, out int hardTop, out int softBottom);
            if (softBottom == 0) return false;   // the moon
            int lo = deep ? Mathf.Max(hardTop, Caves.LavaLevel) + 8 : softBottom + 8;
            int hi = deep ? softBottom - 10 : g.Height(x, z) - 16;
            if (hi <= lo) return false;
            mid = new Vector3Int(x, lo + (int)((q >> 16) % (uint)(hi - lo)), z);
            return true;
        }

        public static void Stamp(Chunk c, WorldGenerator g)
        {
            int x0 = c.X * S, z0 = c.Z * S;
            for (int tier = 0; tier < 2; tier++)
                for (int sx = Mathf.Max(0, x0 / Square); sx <= (x0 + S - 1) / Square; sx++)
                    for (int sz = Mathf.Max(0, z0 / Square); sz <= (z0 + S - 1) / Square; sz++)
                        if (Patch(g, sx, sz, tier == 1, out var mid)) Grow(c, g, mid, tier == 1);
        }

        static void Grow(Chunk c, WorldGenerator g, Vector3Int mid, bool deep)
        {
            byte rock = (byte)(deep ? BlockType.Stone : BlockType.SoftStone);
            uint seed = Noise.SubSeed(g.Seed, 222);
            for (int x = Mathf.Max(0, mid.x - Radius - c.X * S); x <= Mathf.Min(S - 1, mid.x + Radius - c.X * S); x++)
                for (int z = Mathf.Max(0, mid.z - Radius - c.Z * S); z <= Mathf.Min(S - 1, mid.z + Radius - c.Z * S); z++)
                {
                    int wx = c.X * S + x, wz = c.Z * S + z, dx = wx - mid.x, dz = wz - mid.z;
                    float far = (dx * dx + dz * dz) / (float)(Radius * Radius);
                    if (far > 1f) continue;
                    for (int y = Mathf.Max(1, mid.y - Tall); y <= Mathf.Min(Chunk.H - 3, mid.y + Tall); y++)
                    {
                        if (c.Blocks[Chunk.Index(x, y, z)] != rock || c.Blocks[Chunk.Index(x, y + 1, z)] != (byte)BlockType.Air || c.Blocks[Chunk.Index(x, y + 2, z)] != (byte)BlockType.Air) continue;
                        if ((Roll(seed + (uint)y, wx, wz) & 0xFFFF) / 65536f >= Thick * (1f - far * .7f)) continue;
                        c.Blocks[Chunk.Index(x, y + 1, z)] = (byte)BlockType.CaveMushroom;
                    }
                }
        }

        /// <summary>The nearest patch that really stands in a cave (dev mode F5 and tests). Makes the chunks it looks at, so it is slow.</summary>
        public static bool Nearest(WorldGenerator g, int x, int z, bool deep, out Vector3Int at) => Nearest(g, x, z, deep, 3, out at, out _);

        public static bool Nearest(WorldGenerator g, int x, int z, bool deep, int squares, out Vector3Int at, out int count)
        {
            at = default; count = 0;
            var mids = new System.Collections.Generic.List<Vector3Int>();
            for (int a = -squares; a <= squares; a++) for (int b = -squares; b <= squares; b++) if (Patch(g, x / Square + a, z / Square + b, deep, out var m)) mids.Add(m);
            mids.Sort((p, q) => ((p.x - x) * (p.x - x) + (p.z - z) * (p.z - z)).CompareTo((q.x - x) * (q.x - x) + (q.z - z) * (q.z - z)));
            foreach (var m in mids)
            {
                count = Count(g, m, out at);
                if (count >= 6) return true;
            }
            return false;
        }

        /// <summary>How many clumps stand in this patch, and one of them.</summary>
        internal static int Count(WorldGenerator g, Vector3Int mid, out Vector3Int one)
        {
            int n = 0; one = mid;
            for (int cx = (mid.x - Radius) / S; cx <= (mid.x + Radius) / S; cx++)
                for (int cz = (mid.z - Radius) / S; cz <= (mid.z + Radius) / S; cz++)
                {
                    var c = new Chunk(cx, cz);
                    g.Fill(c);
                    Stamp(c, g);
                    for (int y = mid.y - Tall; y <= mid.y + Tall + 1; y++)
                        for (int z = 0; z < S; z++) for (int x = 0; x < S; x++)
                            if (y > 0 && y < Chunk.H && c.Blocks[Chunk.Index(x, y, z)] == (byte)BlockType.CaveMushroom) { n++; one = new Vector3Int(cx * S + x, y, cz * S + z); }
                }
            return n;
        }

        /// <summary>Every patch middle in a piece of the world (tests).</summary>
        internal static System.Collections.Generic.IEnumerable<Vector3Int> Middles(WorldGenerator g, int x0, int z0, int size, bool deep)
        {
            for (int sx = x0 / Square; sx < (x0 + size) / Square; sx++) for (int sz = z0 / Square; sz < (z0 + size) / Square; sz++) if (Patch(g, sx, sz, deep, out var m)) yield return m;
        }
    }

    public static partial class ChunkMesher
    {
        /// <summary>A clump of three to five mushrooms: cream stems and round golden brown caps, each a different size. wx, wz: the place in the world, so
        /// no two clumps look the same.</summary>
        static void AddMushrooms(int x, int y, int z, int wx, int wz, float tileW, float pad)
        {
            cropTile = BlockInfo.Tile(BlockType.CaveMushroom, 0);
            cropTileW = tileW; cropPad = pad;
            cropCell = new Vector3(x, y, z);
            cropHash = Noise.Mix(unchecked((uint)wx * 73856093u ^ (uint)y * 19349663u ^ (uint)wz * 83492791u ^ 0x71D3A9u));
            int n = 3 + (int)(Roll() * 2.99f);
            float turn = Roll() * Turn;
            for (int i = 0; i < n; i++)
            {
                float a = turn + Turn * i / n, away = i == 0 ? Roll(.02f, .1f) : Roll(.2f, .33f), big = i == 0 ? Roll(.85f, 1.15f) : Roll(.45f, .85f);
                var foot = new Vector3(.5f + Mathf.Cos(a) * away, 0f, .5f + Mathf.Sin(a) * away);
                float tall = .3f * big, wide = .34f * big;
                var top = foot + new Vector3(Roll(-.03f, .03f), tall, Roll(-.03f, .03f));
                Post(foot, top, .1f * big, .075f * big, FarmArt.Swatch.Accent3, false, .6f);
                // The cap: a skirt that opens out, the dome, and a flat top. Pale gills underneath.
                Vector3 rim = top - Vector3.up * .035f * big, brow = top + Vector3.up * .06f * big, crown = top + Vector3.up * .15f * big;
                Gills(rim, wide, FarmArt.Swatch.Accent);
                Post(rim, brow, wide, wide * .92f, FarmArt.Swatch.Accent2, false, .85f);
                Post(brow, crown, wide * .92f, wide * .45f, FarmArt.Swatch.Fruit, true, .95f);
            }
        }

        // The underside of a cap, seen from below.
        static void Gills(Vector3 at, float wide, FarmArt.Swatch part)
        {
            float h = wide * .5f; int n = Verts.Count;
            CropVertex(at + new Vector3(-h, 0f, -h), part, 0f, 0f, .6f); CropVertex(at + new Vector3(h, 0f, -h), part, 1f, 0f, .6f);
            CropVertex(at + new Vector3(h, 0f, h), part, 1f, 1f, .6f); CropVertex(at + new Vector3(-h, 0f, h), part, 0f, 1f, .6f);
            CropQuad(n);
        }
    }
}
