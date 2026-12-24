using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The last touch on a new chunk: spikes under the roof and pillars in the tier 2 caves, half blocks at some steps in the ground, and small
    /// stones on cave floors. All amounts are in CaveDetailSettings.
    ///
    /// It runs after the goblin structures and only ever writes into open air (a pillar also into the lava it stands in), so it never changes one.
    /// Everything follows from the seed and this one chunk, never from a neighbour: the same seed gives the same world whichever chunk comes first,
    /// and in a joined game too.
    /// </summary>
    public sealed class CaveDetails
    {
        const int S = Chunk.S, Layer = S * S;
        const uint SpikeLayer = 9101, PillarLayer = 9102, HalfLayer = 9103, PebbleLayer = 9104;

        /// <summary>Off: the bare caves (for tests and timing).</summary>
        public static bool Enabled = true;

        readonly WorldGenerator gen;
        readonly WorldSites sites;
        readonly CaveWalkways walkways;
        readonly DetailLayout layout;
        readonly int seed;
        readonly uint spikeSeed, pillarSeed, halfSeed, pebbleSeed;

        public CaveDetails(WorldGenerator gen, WorldSites sites, SaveData save, CaveWalkways ways = null)
        {
            walkways = ways ?? sites?.Dungeons.Walkways;
            this.gen = gen; this.sites = sites;
            if (sites != null) sites.Dungeons.Mazes.Details = this;
            seed = gen.Seed;
            layout = new DetailLayout(save);
            spikeSeed = Noise.SubSeed(seed, SpikeLayer); pillarSeed = Noise.SubSeed(seed, PillarLayer);
            halfSeed = Noise.SubSeed(seed, HalfLayer); pebbleSeed = Noise.SubSeed(seed, PebbleLayer);
        }

        // ---- what is what ----

        // Natural ground and rock; loose natural things; the rest was built by somebody. Indexed by block id.
        static readonly bool[] Rock = new bool[256], Built = new bool[256], RegularRock = new bool[256];

        static CaveDetails()
        {
            for (int i = 0; i < 256; i++)
            {
                var b = (BlockType)i;
                bool stone = b == BlockType.SoftStone || b == BlockType.Stone || b == BlockType.HardStone || b == BlockType.OilStone || BlockInfo.IsOre(b) ||
                             b == BlockType.Marble || b == BlockType.Sandstone || b == BlockType.Basalt;
                bool ground = b == BlockType.Grass || b == BlockType.Dirt || b == BlockType.Sand || b == BlockType.Clay || b == BlockType.Snow;
                bool loose = b == BlockType.Air || BlockInfo.IsLiquid(b) || BlockInfo.IsPebble(b) || BlockInfo.IsPlant(b) || BlockInfo.IsLeaves(b) || BlockInfo.IsBerryBush(b) ||
                             b == BlockType.Ice || b == BlockType.Cactus || b == BlockType.MossyRock || b == BlockType.DeadTrunk || b == BlockType.FallenLogX ||
                             b == BlockType.FallenLogZ || b == BlockType.RoofSpike || HalfBlocks.IsHalf(b);
                Rock[i] = stone || ground;
                RegularRock[i] = b == BlockType.Stone || b == BlockType.OilStone || BlockInfo.IsOre(b);
                Built[i] = !stone && !ground && !loose;
            }
        }

        static uint Hash(uint layer, int x, int y, int z) =>
            Noise.Mix(layer ^ Noise.Mix(unchecked((uint)x * 0x8da6b343u ^ (uint)z * 0xd8163841u ^ (uint)y * 0xcb1ab31fu)));
        static float Unit(uint h) => (h & 0xFFFFFF) / 16777216f;

        /// <summary>Anything built within 'r' blocks sideways, from 'down' below to 'up' above? (As far as this chunk goes.)</summary>
        public static bool BuiltNear(Chunk c, int x, int y, int z, int r, int down, int up, bool trees)
        {
            int y0 = Mathf.Max(0, y - down), y1 = Mathf.Min(Chunk.H - 1, y + up);
            for (int j = y0; j <= y1; j++)
                for (int k = Mathf.Max(0, z - r); k <= Mathf.Min(S - 1, z + r); k++)
                    for (int i = Mathf.Max(0, x - r); i <= Mathf.Min(S - 1, x + r); i++)
                    {
                        byte b = c.Blocks[Chunk.Index(i, j, k)];
                        if (Built[b] && !(trees && BlockInfo.IsLog((BlockType)b))) return true;
                    }
            return false;
        }

        /// <summary>Is this chunk one that gets details (new land, not the moon)?</summary>
        public bool Covers(int cx, int cz) => Enabled && !Moon.Contains(cx * S, cz * S) && !layout.IsOld(cx, cz);

        public void Stamp(Chunk c)
        {
            if (!Covers(c.X, c.Z)) return;
            Pillars(c);
            Groups(c);
            Caves_(c);
            Surface(c);
        }

        // ---- roof spikes ----

        struct Group { public float X, Z, R, Long; public uint Hash; }
        readonly List<Group> groups = new List<Group>();

        // The groups of spikes that reach into this chunk.
        void Groups(Chunk c)
        {
            groups.Clear();
            int q = CaveDetailSettings.SpikeGroupSquare, reach = Mathf.CeilToInt(CaveDetailSettings.SpikeGroupBig);
            int x0 = c.X * S, z0 = c.Z * S;
            for (int gz = Div(z0 - reach, q); gz <= Div(z0 + S + reach, q); gz++)
                for (int gx = Div(x0 - reach, q); gx <= Div(x0 + S + reach, q); gx++)
                {
                    uint h = Hash(spikeSeed, gx, 0, gz);
                    if (Unit(h) >= CaveDetailSettings.SpikeGroupChance) continue;
                    uint k = Noise.Mix(h + 1u), m = Noise.Mix(h + 2u);
                    float size = Unit(Noise.Mix(h + 3u));
                    size *= size;                                     // mostly small groups, now and then a big one
                    groups.Add(new Group
                    {
                        X = gx * q + Unit(k) * q, Z = gz * q + Unit(m) * q, Hash = h,
                        R = Mathf.Lerp(CaveDetailSettings.SpikeGroupSmall, CaveDetailSettings.SpikeGroupBig, size),
                        Long = Mathf.Lerp(CaveDetailSettings.SpikeShort, CaveDetailSettings.SpikeLong, Mathf.Clamp01(size * 0.8f + 0.35f * Unit(Noise.Mix(h + 4u)))),
                    });
                }
        }

        static int Div(int a, int b) => a >= 0 ? a / b : -((b - 1 - a) / b);

        // The open block (x, y, z) has regular rock over it: does a spike hang there, and how long?
        void Roof(Chunk c, int x, int y, int z, int wx, int wz)
        {
            uint h = Hash(spikeSeed ^ 0x9E3779B9u, wx, y, wz);
            float roll = Unit(h), want = 0f;
            foreach (var g in groups)
            {
                float dx = wx + 0.5f - g.X, dz = wz + 0.5f - g.Z, d = (dx * dx + dz * dz) / (g.R * g.R);
                if (d >= 1f || roll >= CaveDetailSettings.SpikeDensity * (1f - 0.6f * d)) continue;
                want = Mathf.Max(want, g.Long * (1f - 0.8f * d) * (0.35f + 0.75f * Unit(Noise.Mix(h + 5u))));
            }
            if (want < 1f && Unit(Noise.Mix(h + 6u)) * 1000f < CaveDetailSettings.LoneSpikes) want = 1f + 2.4f * Unit(Noise.Mix(h + 7u));
            int length = Mathf.Min(Mathf.RoundToInt(want), RoofSpikes.Longest - 1);
            if (length < 1) return;
            int free = 0, i = Chunk.Index(x, y, z), most = length + CaveDetailSettings.SpikeRoomBuilt;
            while (free < most && i >= 0 && c.Blocks[i] == 0) { free++; i -= Layer; }
            length = Mathf.Min(length, free - (free < most && i >= 0 && Built[c.Blocks[i]] ? CaveDetailSettings.SpikeRoomBuilt : CaveDetailSettings.SpikeRoom));
            if (length < 1 || BuiltNear(c, x, y, z, 2, length + 2, 1, false)) return;
            i = Chunk.Index(x, y, z);
            for (int k = 0; k < length; k++, i -= Layer) c.Blocks[i] = (byte)BlockType.RoofSpike;
        }

        // ---- floors and roofs of the caves ----

        void Caves_(Chunk c)
        {
            var blocks = c.Blocks;
            int x0 = c.X * S, z0 = c.Z * S;
            for (int y = 2; y < c.MaxY - 3; y++)
            {
                if (!c.Open[y]) continue;
                int i = y * Layer;
                for (int z = 0; z < S; z++)
                    for (int x = 0; x < S; x++, i++)
                    {
                        if (blocks[i] != 0) continue;
                        byte over = blocks[i + Layer], under = blocks[i - Layer];
                        if (RegularRock[over] && over != 0)
                        {
                            int col = x + z * S;
                            if (y >= c.HardTop[col] && y < c.SoftBottom[col] && y < c.GroundAt(x, z) - 4) Roof(c, x, y, z, x0 + x, z0 + z);
                        }
                        if (under == (byte)BlockType.SoftStone || under == (byte)BlockType.Stone || under == (byte)BlockType.HardStone)
                            if (y < c.GroundAt(x, z) - 3) Floor(c, x, y, z, i, (BlockType)under, x0 + x, z0 + z);
                    }
            }
        }

        // The open block (x, y, z) lies on natural stone in a cave.
        void Floor(Chunk c, int x, int y, int z, int i, BlockType under, int wx, int wz)
        {
            var blocks = c.Blocks;
            if (blocks[i + Layer] != 0) return;
            // A step one block up next to it, with room to stand on both: now and then a half block. Never in the crawlways, which are two high.
            if (blocks[i + 2 * Layer] == 0 && Step(blocks, x, z, i) && Patch(halfSeed, wx, y, wz, CaveDetailSettings.HalfCave) &&
                !Wet(blocks, x, z, i) && !BuiltNear(c, x, y, z, 2, 1, 2, false) && !InsideSite(wx, y, wz))
            {
                blocks[i] = (byte)HalfBlocks.HalfOf(under);
                return;
            }
            uint h = Hash(pebbleSeed, wx, y, wz);
            float roll = Unit(h) * 1000f;
            if (roll >= CaveDetailSettings.PebblesInPatch) return;
            if (roll >= CaveDetailSettings.PebblesElsewhere && !Patch(pebbleSeed, wx, y, wz, CaveDetailSettings.PebblePatches)) return;
            if (BuiltNear(c, x, y, z, 1, 1, 1, false) || InsideSite(wx, y, wz)) return;
            blocks[i] = (byte)(under == BlockType.SoftStone ? BlockType.StonePebble : under == BlockType.Stone ? BlockType.RegularStonePebble : BlockType.HardStonePebble);
        }

        bool InsideSite(int wx, int y, int wz) => sites != null && sites.Guards.Inside(new Vector3Int(wx, y, wz));

        static bool Step(byte[] blocks, int x, int z, int i) =>
            x > 0 && Up(blocks, i - 1) || x < S - 1 && Up(blocks, i + 1) || z > 0 && Up(blocks, i - S) || z < S - 1 && Up(blocks, i + S);
        static bool Up(byte[] blocks, int i) => Rock[blocks[i]] && blocks[i + Layer] == 0 && blocks[i + 2 * Layer] == 0;

        // Water, lava or oil beside it or under it.
        static bool Wet(byte[] blocks, int x, int z, int i)
        {
            bool Liquid(int k) => BlockInfo.IsLiquid((BlockType)blocks[k]) || BlockInfo.IsLiquid((BlockType)blocks[k - Layer]);
            return x > 0 && Liquid(i - 1) || x < S - 1 && Liquid(i + 1) || z > 0 && Liquid(i - S) || z < S - 1 && Liquid(i + S);
        }

        // Slow noise cut so that about 'share' of the land lies in a patch. The sum of two waves is close to a bell curve this wide.
        static bool Patch(uint layer, int wx, int y, int wz, float share)
        {
            if (share <= 0f) return false;
            float n = Noise.Gradient(wx * 0.071f + y * 0.043f, wz * 0.071f - y * 0.037f, layer) + 0.5f * Noise.Gradient(wx * 0.19f, wz * 0.19f + y * 0.05f, layer + 1u);
            return n > Cut(share);
        }

        // Where to cut the noise above for a share of the land: measured once from the noise itself.
        static float[] sorted;
        static float Cut(float share)
        {
            if (sorted == null)
            {
                var all = new float[4096];
                for (int i = 0; i < all.Length; i++)
                    all[i] = Noise.Gradient(i * 3.713f, i * 1.377f, 71u) + 0.5f * Noise.Gradient(i * 2.919f, i * 5.171f, 72u);
                System.Array.Sort(all);
                sorted = all;
            }
            return sorted[Mathf.Clamp((int)((1f - share) * sorted.Length), 0, sorted.Length - 1)];
        }

        // ---- half blocks in the open ----

        void Surface(Chunk c)
        {
            if (CaveDetailSettings.HalfSurface <= 0f) return;
            var blocks = c.Blocks;
            int x0 = c.X * S, z0 = c.Z * S;
            for (int z = 0; z < S; z++)
                for (int x = 0; x < S; x++)
                {
                    int h = c.GroundAt(x, z);
                    if (c.GroundAt(x - 1, z) != h + 1 && c.GroundAt(x + 1, z) != h + 1 && c.GroundAt(x, z - 1) != h + 1 && c.GroundAt(x, z + 1) != h + 1) continue;
                    if (h < 2 || h + 4 >= Chunk.H) continue;
                    int i = Chunk.Index(x, h + 1, z);
                    if (blocks[i] != 0 || blocks[i + Layer] != 0 || blocks[i + 2 * Layer] != 0) continue;
                    var half = HalfBlocks.HalfOf((BlockType)blocks[i - Layer]);
                    if (half == BlockType.Air || !Patch(halfSeed, x0 + x, 0, z0 + z, CaveDetailSettings.HalfSurface)) continue;
                    if (!Higher(c, x - 1, z, h) && !Higher(c, x + 1, z, h) && !Higher(c, x, z - 1, h) && !Higher(c, x, z + 1, h)) continue;
                    if (Wet(blocks, x, z, i) || Shore(x0 + x, z0 + z, x, z) || BuiltNear(c, x, h + 1, z, 2, 1, 3, true) || InsideSite(x0 + x, h + 1, z0 + z)) continue;
                    blocks[i] = (byte)half;
                    if (h + 1 > c.MaxY) c.MaxY = h + 1;
                }
        }

        // The ground next door really is one block up, and you can stand on it. Over the chunk's edge only the height is known.
        static bool Higher(Chunk c, int x, int z, int h)
        {
            if (c.GroundAt(x, z) != h + 1) return false;
            if (x < 0 || z < 0 || x >= S || z >= S) return true;
            int i = Chunk.Index(x, h + 1, z);
            return Rock[c.Blocks[i]] && !BlockInfo.IsSolid((BlockType)c.Blocks[i + Layer]) && !BlockInfo.IsSolid((BlockType)c.Blocks[i + 2 * Layer]);
        }

        // Water just over the chunk's edge.
        bool Shore(int wx, int wz, int x, int z) =>
            x == 0 && gen.Sample(wx - 1, wz).Water >= 0 || x == S - 1 && gen.Sample(wx + 1, wz).Water >= 0 ||
            z == 0 && gen.Sample(wx, wz - 1).Water >= 0 || z == S - 1 && gen.Sample(wx, wz + 1).Water >= 0;

        // ---- pillars ----

        /// <summary>One pillar, worked out from the seed alone: the middle of its foot, how high the cave is there, and how thick it is.</summary>
        public sealed class Pillar { public int X, Z, Floor, Roof; public float R, Stretch, Turn; public uint Hash; }

        readonly Dictionary<long, Pillar> plans = new Dictionary<long, Pillar>();
        readonly List<OilLake> lakes = new List<OilLake>();
        readonly List<OilPool> pools = new List<OilPool>();

        static int PillarReach => Mathf.CeilToInt(CaveDetailSettings.PillarThick * 1.25f + CaveDetailSettings.PillarFoot) + 3;

        void Pillars(Chunk c)
        {
            int q = CaveDetailSettings.PillarSquare, reach = PillarReach, x0 = c.X * S, z0 = c.Z * S;
            for (int pz = Div(z0 - reach, q); pz <= Div(z0 + S + reach, q); pz++)
                for (int px = Div(x0 - reach, q); px <= Div(x0 + S + reach, q); px++)
                {
                    var p = PillarIn(px, pz);
                    if (p != null && p.X + reach >= x0 && p.X - reach < x0 + S && p.Z + reach >= z0 && p.Z - reach < z0 + S) Write(c, p);
                }
        }

        /// <summary>The pillars that stand near a place (tests, pictures).</summary>
        public IEnumerable<Pillar> PillarsNear(int x, int z, int r)
        {
            int q = CaveDetailSettings.PillarSquare;
            for (int pz = Div(z - r, q); pz <= Div(z + r, q); pz++)
                for (int px = Div(x - r, q); px <= Div(x + r, q); px++)
                {
                    var p = PillarIn(px, pz);
                    if (p != null) yield return p;
                }
        }

        /// <summary>Does a pillar stand in this box, or just beside it? (The goblin mazes ask before they settle: Structures/MazeDungeons.cs.)</summary>
        internal bool PillarIn(BoundsInt box)
        {
            int r = PillarReach, half = Mathf.Max(box.size.x, box.size.z) / 2 + r + 1;
            foreach (var p in PillarsNear(box.xMin + box.size.x / 2, box.zMin + box.size.z / 2, half))
                if (p.X + r >= box.xMin && p.X - r < box.xMax && p.Z + r >= box.zMin && p.Z - r < box.zMax && p.Floor - 16 < box.yMax && p.Roof + 16 >= box.yMin) return true;
            return false;
        }

        Pillar PillarIn(int px, int pz)
        {
            long key = (long)px << 32 ^ (uint)pz;
            if (plans.TryGetValue(key, out var p)) return p;
            if (plans.Count > 8192) plans.Clear();
            return plans[key] = Plan(px, pz);
        }

        bool Air(int x, int y, int z)
        {
            gen.StoneLayers(x, z, out int ht, out int sb);
            return gen.Caves.RegularCaveExact(x, y, z, ht, sb);
        }

        Pillar Plan(int px, int pz)
        {
            uint h = Hash(pillarSeed, px, 0, pz);
            if (Unit(h) >= CaveDetailSettings.PillarChance) return null;
            int q = CaveDetailSettings.PillarSquare;
            var rng = new System.Random((int)(h & 0x7FFFFFFF));
            for (int attempt = 0; attempt < 5; attempt++)
            {
                int x = px * q + rng.Next(4, q - 4), z = pz * q + rng.Next(4, q - 4);
                float roll = (float)rng.NextDouble(), stretch = 1f + 0.25f * (float)rng.NextDouble(), turn = (float)rng.NextDouble() * Mathf.PI;
                int start = rng.Next(0, 6);
                if (x < 60 || z < 60 || x > WorldSettings.SizeBlocks - 60 || z > WorldSettings.SizeBlocks - 60 || Moon.Contains(x, z)) continue;
                gen.StoneLayers(x, z, out int ht, out int sb);
                for (int y = ht + Caves.LayerMargin + 3 + start; y < sb - Caves.LayerMargin - 2; y += 6)
                {
                    if (!gen.Caves.RegularCaveAt(x, y, z, ht, sb, 0f)) continue;
                    int floor = y, roof = y;
                    while (floor > ht && y - floor <= CaveDetailSettings.PillarHighest && gen.Caves.RegularCaveExact(x, floor - 1, z, ht, sb)) floor--;
                    while (roof < sb && roof - floor <= CaveDetailSettings.PillarHighest && gen.Caves.RegularCaveExact(x, roof + 1, z, ht, sb)) roof++;
                    int high = roof - floor + 1;
                    if (high < CaveDetailSettings.PillarLowest || high > CaveDetailSettings.PillarHighest) { y = Mathf.Max(y, roof); continue; }
                    // The higher the cave the thicker the pillar.
                    float r = Mathf.Lerp(CaveDetailSettings.PillarThin, CaveDetailSettings.PillarThick, Mathf.Clamp01(0.55f * roll + 0.6f * (high - 8f) / 30f));
                    // It stands free: you can walk round it, and it never plugs a tunnel.
                    if (Around(x, floor + 3, z, r + 3f) < 7 || Around(x, (floor + roof) / 2, z, r + 3f) < 7) { y = roof; continue; }
                    if (Taken(x, z, floor, roof)) break;
                    return new Pillar { X = x, Z = z, Floor = floor, Roof = roof, R = r, Stretch = stretch, Turn = turn, Hash = h };
                }
            }
            return null;
        }

        // How many of the eight directions are open cave this far away.
        int Around(int x, int y, int z, float r)
        {
            int n = 0;
            for (int k = 0; k < 8; k++)
                if (Air(x + Mathf.RoundToInt(r * Mathf.Cos(k * Mathf.PI / 4f)), y, z + Mathf.RoundToInt(r * Mathf.Sin(k * Mathf.PI / 4f)))) n++;
            return n;
        }

        // A walkway, a goblin mine or oil is here, or land somebody already knows: the whole pillar stays away.
        bool Taken(int x, int z, int floor, int roof)
        {
            int reach = PillarReach;
            for (int a = -1; a <= 1; a++)
                for (int b = -1; b <= 1; b++)
                    if (layout.IsOld((x + a * reach) / S, (z + b * reach) / S)) return true;
            for (int cz = (z - reach) / S; cz <= (z + reach) / S; cz++)
                for (int cx = (x - reach) / S; cx <= (x + reach) / S; cx++)
                    if (DungeonPlacer.Pick(seed, cx, cz, out _)) return true;   // a mineshaft or hideout keeps its chunk
            if (walkways != null && walkways.Reaches(x, z, reach + 2)) return true;
            int mx = x / S / TierTwoMines.Region, mz = z / S / TierTwoMines.Region, wide = 3 * S + reach + 6;
            for (int a = -1; a <= 1; a++)
                for (int b = -1; b <= 1; b++)
                    if (mx + a >= 0 && mz + b >= 0 && TierTwoMines.Candidate(seed, mx + a, mz + b, out var m, out _) &&
                        Mathf.Abs(m.x * S - x) <= wide && Mathf.Abs(m.y * S - z) <= wide) return true;
            lakes.Clear();
            gen.Lakes.LakesNear(x - reach, z - reach, x + reach, z + reach, lakes);
            if (lakes.Count != 0) return true;
            pools.Clear();
            gen.Oil.PoolsNear(x - reach, z - reach, x + reach, z + reach, pools);
            foreach (var pool in pools) if (pool.Top >= floor - 8 && pool.Top - pool.Thickness <= roof + 8) return true;
            return false;
        }

        void Write(Chunk c, Pillar p)
        {
            int x0 = c.X * S, z0 = c.Z * S, reach = PillarReach;
            float cs = Mathf.Cos(p.Turn), sn = Mathf.Sin(p.Turn);
            for (int z = Mathf.Max(0, p.Z - reach - z0); z <= Mathf.Min(S - 1, p.Z + reach - z0); z++)
                for (int x = Mathf.Max(0, p.X - reach - x0); x <= Mathf.Min(S - 1, p.X + reach - x0); x++)
                {
                    int wx = x0 + x, wz = z0 + z;
                    bool Inside(int y)
                    {
                        int at = Mathf.Clamp(y, p.Floor, p.Roof);
                        float foot = Mathf.Max(0f, 1f - (at - p.Floor) / 4f), head = Mathf.Max(0f, 1f - (p.Roof - at) / 5f);
                        float r = p.R + CaveDetailSettings.PillarFoot * (foot * foot + head * head);
                        // It leans and bulges a little on its way up, and its face is rough.
                        float dx = wx - p.X - 1.1f * Noise.Gradient(at * 0.09f, 0.5f, p.Hash), dz = wz - p.Z - 1.1f * Noise.Gradient(at * 0.09f, 9.5f, p.Hash);
                        float u = dx * cs + dz * sn, v = (dz * cs - dx * sn) * p.Stretch;
                        r += 1.25f * Noise.Gradient(wx * 0.31f + at * 0.17f, wz * 0.31f - at * 0.13f, p.Hash + 1u);
                        return u * u + v * v < r * r;
                    }
                    bool Fill(int y)
                    {
                        int i = Chunk.Index(x, y, z);
                        if (c.Blocks[i] != 0 && c.Blocks[i] != (byte)BlockType.Lava) return false;
                        c.Blocks[i] = (byte)BlockType.Stone;
                        return true;
                    }
                    for (int y = p.Floor; y <= p.Roof; y++) if (Inside(y)) Fill(y);
                    // The floor and the roof are not level: on down, or up, to the rock.
                    if (Inside(p.Floor)) for (int y = p.Floor - 1; y > p.Floor - 16 && y > 1 && Fill(y); y--) { }
                    if (Inside(p.Roof)) for (int y = p.Roof + 1; y < p.Roof + 16 && y < Chunk.H - 1 && Fill(y); y++) { }
                }
        }
    }
}
