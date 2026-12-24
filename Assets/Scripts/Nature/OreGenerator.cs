using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Puts ore into the stone. Called at the end of WorldGenerator.Fill for each chunk, after the caves.
    /// All numbers come from OreSettings (Assets/Resources/OreSettings.asset).
    ///
    /// Three passes:
    ///  1. Veins (the baseline a branch miner digs for): VeinsPerChunk veins of each ore, anywhere in its
    ///     height band, shaped by the ore's VeinShape (round blob, ribbon into the wall, or small lump).
    ///  2. Cave bonus: bare cave-wall blocks have a small chance to start a vein of that layer's ore (same
    ///     size and shape rules; ribbons run away from the cave, into the wall), so exploring caves pays off.
    ///  3. Additional buried veins, after the cave rolls so they can't displace cave ore.
    /// Every vein has a RichChance to hold exactly one rich ore block (drops several times).
    ///
    /// Hard rules:
    ///  - A vein only grows through its own layer's stone, so it never crosses into another layer, a cave,
    ///    water, oil or another vein.
    ///  - A vein stays inside its chunk, so its whole shape is known when the chunk is made (no neighbour
    ///    chunk can cut it later).
    ///  - A vein that would come out below its MinSize is never placed: it tries another spot (PlaceTries)
    ///    and is skipped if none fits.
    ///  - Strip-mine-only ores (cobaltine): no block of the vein, nor any of its 6 neighbours, is air or
    ///    liquid; such spots are re-rolled (StripMineTries). They never come from the cave bonus, and structures
    ///    dug in later clear any such vein they touch (ClearStripOre), so they are only found by digging.
    ///  - DepthByLayer ores stay in a share of their layer at each column (cobaltine: the lower half).
    ///  - The guaranteed ore (cobaltine) gets extra veins in one chunk per region if it came out short.
    ///  - Tier 2 ores (regular stone) take their veins per chunk from the "Tier 2 rates" shares (OreSettings.VeinsOf).
    ///    Lava ores start next to lava (bauxite: touching it, sapphire: in the wall beside it), except an AwayFromLava
    ///    share that starts anywhere; they never come from the cave bonus.
    /// Positions depend only on the world seed, the chunk and its blocks, so the world is the same every time.
    /// </summary>
    public static class OreGenerator
    {
        const int S = Chunk.S;
        const uint CaveBonusNoise = 219;

        /// <summary>Sizes of the veins placed of one ore.</summary>
        public class VeinSizes
        {
            public int Count, Min = int.MaxValue, Max;
            public long Blocks;
            public double Average => Count > 0 ? (double)Blocks / Count : 0;
        }

        /// <summary>Counts what each pass placed. Null in the game; the ore report sets it.</summary>
        public class Stats
        {
            public readonly double[] Vein = new double[256], Cave = new double[256];
            public int Veins, CaveVeins, RichVeins, Skipped;
            /// <summary>Lava-ore veins not placed because the chunk has no lava (the AwayFromLava share is placed anyway).</summary>
            public int NoLava;
            /// <summary>Blocks of the guaranteed ore (cobaltine) added by the guarantee pass.</summary>
            public long Guaranteed;
            /// <summary>Normal veins skipped per ore (no spot gave them their minimum size, or every spot touched a cave).</summary>
            public readonly Dictionary<BlockType, int> SkippedBy = new Dictionary<BlockType, int>();
            /// <summary>Every placed vein's size, per base ore (all passes together).</summary>
            public readonly Dictionary<BlockType, VeinSizes> Sizes = new Dictionary<BlockType, VeinSizes>();
            /// <summary>Placed veins per base ore with at least one block touching lava (6 sides).</summary>
            public readonly Dictionary<BlockType, int> LavaVeins = new Dictionary<BlockType, int>();

            public void Add(BlockType ore, int size)
            {
                if (!Sizes.TryGetValue(ore, out var s)) Sizes[ore] = s = new VeinSizes();
                s.Count++;
                s.Blocks += size;
                if (size < s.Min) s.Min = size;
                if (size > s.Max) s.Max = size;
            }
        }
        public static Stats Counter;

        static uint Hash(uint seed, int a, int b, int c)
        {
            unchecked
            {
                return Noise.Mix(seed ^ Noise.Mix((uint)a * 0x27d4eb2du + 1u) ^ Noise.Mix((uint)b * 0x165667b1u + 7u) ^ Noise.Mix((uint)c * 0x9E3779B1u + 13u));
            }
        }

        static float Unit(uint h) => (h & 0xFFFFFF) / 16777216f;

        static readonly Vector3Int[] Dirs =
        {
            new Vector3Int(1, 0, 0), new Vector3Int(-1, 0, 0), new Vector3Int(0, 1, 0),
            new Vector3Int(0, -1, 0), new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1),
        };

        // The vein being built, in chunk-local block coordinates.
        // Every thread has its own: land is made by several workers at once (World/ChunkWorkers.cs).
        sealed class Scratch
        {
            public readonly List<Vector3Int> vein = new List<Vector3Int>(32), frontier = new List<Vector3Int>(64), trunk = new List<Vector3Int>(16);
            public readonly HashSet<Vector3Int> veinSet = new HashSet<Vector3Int>();
            public readonly List<Vector3Int> lavaNear = new List<Vector3Int>(256), lavaNearAway = new List<Vector3Int>(256);
            public readonly List<Vector3Int> lavaWall = new List<Vector3Int>(256), lavaWallAway = new List<Vector3Int>(256);
        }
        [System.ThreadStatic] static Scratch scratch;
        static Scratch My => scratch ??= new Scratch();
        static List<Vector3Int> vein => My.vein;
        static HashSet<Vector3Int> veinSet => My.veinSet;
        static List<Vector3Int> frontier => My.frontier;
        static List<Vector3Int> trunk => My.trunk;
        static List<Vector3Int> lavaNear => My.lavaNear;
        static List<Vector3Int> lavaNearAway => My.lavaNearAway;
        static List<Vector3Int> lavaWall => My.lavaWall;
        static List<Vector3Int> lavaWallAway => My.lavaWallAway;

        static bool Usable(OreSettings cfg, OreSettings.OreEntry e) =>
            e != null && cfg.VeinsOf(e) > 0f && e.MaxSize >= 1 && e.MaxY >= e.MinY && BlockInfo.IsOre(e.Ore);

        static int MinOf(OreSettings.OreEntry e) => Mathf.Clamp(e.MinSize, 1, Mathf.Max(1, e.MaxSize));

        /// <summary>
        /// A vein size between MinSize and MaxSize that averages AverageSize: a uniform roll bent by a power,
        /// size = min + floor(u^k * n), where n is the number of possible sizes and k is set from the average.
        /// </summary>
        public static int RollSize(OreSettings.OreEntry e, uint r)
        {
            int min = MinOf(e), max = Mathf.Max(min, e.MaxSize);
            int n = max - min + 1;
            if (n <= 1) return min;
            float u = Unit(r);
            float lift = e.AverageSize - min + 0.5f;
            float k = lift > 0.05f && lift < n ? n / lift - 1f : 1f;
            k = Mathf.Clamp(k, 0.05f, 20f);
            return Mathf.Min(max, min + (int)(Mathf.Pow(u, k) * n));
        }

        // ---- pass 1: veins ----------------------------------------------------------------------------

        public static void Stamp(Chunk c, int worldSeed, bool legacy = false)
        {
            var cfg = OreSettings.Current;
            int guaranteed = 0;
            lavaFound = false;
            foreach (var e in cfg.Ores)
            {
                if (!Usable(cfg, e)) continue;
                if (e.Lava != LavaRule.None && !lavaFound) { FindLava(c); lavaFound = true; }
                uint seed = Noise.SubSeed(worldSeed, e.NoiseId);
                // Each chunk gets 2 x VeinsPerChunk slots (rounded up) that each hold a vein with the same
                // chance, so the count varies from chunk to chunk but averages VeinsPerChunk.
                float veins = cfg.VeinsOf(e);
                int slots = Mathf.CeilToInt(veins * 2f);
                float chance = veins / slots;
                for (int j = 0; j < slots; j++)
                {
                    uint h = Hash(seed, c.X, j, c.Z);
                    if (Unit(h) >= chance) continue;
                    int placed = PlaceVein(c, cfg, e, seed, j, RollSize(e, Noise.Mix(h ^ 0x51ED2701u)),
                                           exposure: legacy ? 1f : cfg.CaveExposure);
                    if (e.Ore == cfg.GuaranteedOre) guaranteed += placed;
                }
            }
            Guarantee(c, worldSeed, cfg, guaranteed);
        }

        /// <summary>
        /// Places one vein of this ore (slot j of the chunk): tries spots until one gives the vein at least its
        /// minimum size (and, for strip-mine-only ores, keeps all of it away from air and liquid). Returns the
        /// blocks placed, 0 if every spot failed (the vein is skipped, never placed small).
        /// </summary>
        static int PlaceVein(Chunk c, OreSettings cfg, OreSettings.OreEntry e, uint seed, int j, int size,
                             int clearance = 0, float exposure = 1f)
        {
            byte stone = (byte)OreSettings.StoneOf(e.Layer);
            int min = MinOf(e);
            bool fewerInCaves = !e.StripMineOnly && e.CaveChance < 1f;
            int tries = Mathf.Max(1, e.StripMineOnly || fewerInCaves ? Mathf.Max(cfg.PlaceTries, cfg.StripMineTries) : cfg.PlaceTries);
            int lo = Mathf.Clamp(e.MinY, 1, Chunk.H - 2), hi = Mathf.Clamp(e.MaxY, lo, Chunk.H - 2);
            // Lava ores (bauxite, sapphire): most veins start on a stone block beside lava; AwayFromLava of them anywhere.
            // A chunk without lava only gets that share.
            List<Vector3Int> spots = null, aways = null;
            if (e.Lava != LavaRule.None && Unit(Hash(Noise.Mix(seed ^ 0x7F4A7C15u), c.X, j + 0x200, c.Z)) >= e.AwayFromLava)
            {
                spots = e.Lava == LavaRule.Wall ? lavaWall : lavaNear;
                aways = e.Lava == LavaRule.Wall ? lavaWallAway : lavaNearAway;
                if (spots.Count == 0) { if (Counter != null) Counter.NoLava++; return 0; }
            }
            for (int t = 0; t < tries; t++)
            {
                uint r = Hash(Noise.Mix(seed + (uint)t * 0x9E3779B9u), c.X, j + 0x100, c.Z);
                int x, y, z;
                var away = Vector3Int.zero;
                if (spots != null)
                {
                    int k = (int)(r % (uint)spots.Count);
                    x = spots[k].x; y = spots[k].y; z = spots[k].z;
                    away = aways[k];   // ribbons run from the lava into the rock
                }
                else
                {
                    x = (int)(r % (uint)S); z = (int)((r >> 8) % (uint)S);
                    if (e.DepthByLayer)
                    {
                        Band(c, e, x, z, out lo, out hi);
                        if (hi < lo) continue;
                    }
                    y = lo + (int)((r >> 16) % (uint)(hi - lo + 1));
                }
                if (c.Blocks[Chunk.Index(x, y, z)] != stone) continue;
                // Don't grow a full vein when its origin already fails clearance.
                if (clearance > 0 && !ClearAt(c, x,y,z, clearance)) continue;
                Build(c, e, x, y, z, size, stone, away, Noise.Mix(r + 0x68e31da4u));
                if (vein.Count < min) continue;
                if (e.StripMineOnly && TouchesOpen(c)) continue;   // the explicit check (Free already keeps it away)
                if (clearance > 0 && !Buried(c, clearance)) continue;
                // Decide once per candidate vein. Do not penalise lava contact or
                // reject individual blocks, which could split a minimum-size vein.
                if (exposure < 1f && Unit(Noise.Mix(r ^ 0xDC1974ABu)) >= exposure && TouchesAir(c)) continue;

                // CaveChance below 1 (tin): a vein touching a cave stays only with that chance, else it moves into solid stone.
                if (fewerInCaves && Unit(Hash(Noise.Mix(r ^ 0x3C6EF372u), c.X, j + 0x300, c.Z)) >= e.CaveChance && TouchesOpen(c)) continue;
                Write(c, e.Ore, cfg, Noise.Mix(r ^ 0xB5297A4Du), Counter?.Vein);
                if (Counter != null) Counter.Veins++;
                return vein.Count;
            }
            if (Counter != null)
            {
                Counter.Skipped++;
                Counter.SkippedBy[e.Ore] = (Counter.SkippedBy.TryGetValue(e.Ore, out int n) ? n : 0) + 1;
            }
            return 0;
        }

        /// <summary>
        /// Every world must hold enough of the guaranteed ore (cobaltine: the industrial drill needs it). One chunk in
        /// every GuaranteeRegion x GuaranteeRegion region (picked from the seed) gets extra veins until it holds at
        /// least GuaranteeMinBlocks. Decided inside this chunk alone, so the world stays the same every time.
        /// </summary>
        static void Guarantee(Chunk c, int worldSeed, OreSettings cfg, int have)
        {
            if (cfg.GuaranteeMinBlocks <= 0 || have >= cfg.GuaranteeMinBlocks) return;
            OreSettings.OreEntry e = null;
            foreach (var o in cfg.Ores) if (o != null && o.Ore == cfg.GuaranteedOre && Usable(cfg, o)) { e = o; break; }
            if (e == null) return;
            int region = Mathf.Max(1, cfg.GuaranteeRegion);
            int rx = c.X / region, rz = c.Z / region;
            uint seed = Noise.SubSeed(worldSeed, e.NoiseId + 0x1000u);
            uint h = Hash(seed, rx, 0x51, rz);
            if (c.X != rx * region + (int)(h % (uint)region) || c.Z != rz * region + (int)((h >> 8) % (uint)region)) return;
            for (int j = 0; j < 32 && have < cfg.GuaranteeMinBlocks; j++)
            {
                int placed = PlaceVein(c, cfg, e, seed, j, RollSize(e, Noise.Mix(Hash(seed, c.X, j, c.Z) ^ 0x51ED2701u)));
                have += placed;
                if (Counter != null && placed > 0) Counter.Guaranteed += placed;
            }
        }

        /// <summary>The bottom and top y of a stone layer in this column.</summary>
        public static void LayerBounds(Chunk c, StoneLayer layer, int x, int z, out int bottom, out int top)
        {
            int col = x + z * S;
            switch (layer)
            {
                case StoneLayer.Soft: bottom = c.SoftBottom[col]; top = c.GroundAt(x, z) - 3; break;   // the dirt starts ~3 under the grass
                case StoneLayer.Regular: bottom = c.HardTop[col]; top = c.SoftBottom[col] - 1; break;
                default: bottom = 1; top = c.HardTop[col] - 1; break;
            }
        }

        /// <summary>DepthByLayer: the y band LayerFrom..LayerTo of the ore's layer in this column.</summary>
        static void Band(Chunk c, OreSettings.OreEntry e, int x, int z, out int lo, out int hi)
        {
            LayerBounds(c, e.Layer, x, z, out int bottom, out int top);
            float from = Mathf.Clamp01(Mathf.Min(e.LayerFrom, e.LayerTo)), to = Mathf.Clamp01(Mathf.Max(e.LayerFrom, e.LayerTo));
            lo = Mathf.Max(2, bottom + Mathf.CeilToInt(from * (top - bottom)));
            hi = Mathf.Min(Chunk.H - 3, bottom + Mathf.FloorToInt(to * (top - bottom)));
        }

        static bool Open(byte b) => b == 0 || BlockInfo.IsLiquid((BlockType)b);

        /// <summary>
        /// For structures dug into the ground after the ore is placed (goblin sites, dungeons): every vein of a
        /// strip-mine-only ore (cobaltine) with a block inside this box (chunk-local, inclusive) turns back into
        /// its layer's stone, whole. Call it with the structure's box grown by one block, before the structure is
        /// written, so no strip-mine-only ore is ever opened to the air or cut below its minimum size.
        /// Returns the blocks removed.
        /// </summary>
        public static int ClearStripOre(Chunk c, int x0, int y0, int z0, int x1, int y1, int z1)
        {
            var cfg = OreSettings.Current;
            var strip = new Dictionary<byte, byte>();   // ore block (normal and rich) -> its layer's stone
            foreach (var e in cfg.Ores)
                if (e != null && e.StripMineOnly)
                {
                    byte stone = (byte)OreSettings.StoneOf(e.Layer);
                    strip[(byte)e.Ore] = stone;
                    strip[(byte)BlockInfo.RichOf(e.Ore)] = stone;
                }
            if (strip.Count == 0) return 0;
            x0 = Mathf.Max(0, x0); z0 = Mathf.Max(0, z0); y0 = Mathf.Max(1, y0);
            x1 = Mathf.Min(S - 1, x1); z1 = Mathf.Min(S - 1, z1); y1 = Mathf.Min(Chunk.H - 2, y1);
            int removed = 0;
            var stack = new Stack<Vector3Int>();
            for (int y = y0; y <= y1; y++)
                for (int z = z0; z <= z1; z++)
                    for (int x = x0; x <= x1; x++)
                    {
                        byte b = c.Blocks[Chunk.Index(x, y, z)];
                        if (!strip.TryGetValue(b, out byte stone)) continue;
                        var kind = BlockInfo.BaseOre((BlockType)b);
                        stack.Push(new Vector3Int(x, y, z));
                        c.Blocks[Chunk.Index(x, y, z)] = stone;
                        while (stack.Count > 0)
                        {
                            var p = stack.Pop();
                            removed++;
                            for (int d = 0; d < 6; d++)
                            {
                                var q = p + Dirs[d];
                                if (q.x < 0 || q.z < 0 || q.x >= S || q.z >= S || q.y < 1 || q.y >= Chunk.H - 1) continue;
                                int i = Chunk.Index(q.x, q.y, q.z);
                                var t = (BlockType)c.Blocks[i];
                                if (!BlockInfo.IsOre(t) || BlockInfo.BaseOre(t) != kind) continue;
                                c.Blocks[i] = stone;
                                stack.Push(q);
                            }
                        }
                    }
            return removed;
        }

        /// <summary>True if any block of the built vein, or any of its 6 neighbours, is air or liquid.</summary>
        static bool TouchesOpen(Chunk c)
        {
            foreach (var p in vein)
            {
                if (Open(c.Blocks[Chunk.Index(p.x, p.y, p.z)])) return true;
                for (int d = 0; d < 6; d++)
                {
                    var q = p + Dirs[d];
                    if (q.x < 0 || q.z < 0 || q.x >= S || q.z >= S) continue;   // can't happen: veins keep a block from the chunk edge
                    if (Open(c.Blocks[Chunk.Index(q.x, q.y, q.z)])) return true;
                }
            }
            return false;
        }

        // ---- vein shapes -------------------------------------------------------------------------------

        [System.ThreadStatic] static byte curOre, curRich;
        [System.ThreadStatic] static OreSettings.OreEntry curEntry;

        /// <summary>
        /// A block a vein may take: this layer's stone, inside this chunk with one block to spare (so veins in
        /// neighbouring chunks never touch), not the world's top or bottom, and not touching another vein of
        /// the same ore (two touching veins would look like one oversized vein). Strip-mine-only ores also
        /// never take a block next to air or liquid, and DepthByLayer ores stay inside their band.
        /// </summary>
        static bool Free(Chunk c, Vector3Int p, byte stone)
        {
            if (p.x < 1 || p.z < 1 || p.x >= S - 1 || p.z >= S - 1 || p.y < 2 || p.y >= Chunk.H - 2) return false;
            if (c.Blocks[Chunk.Index(p.x, p.y, p.z)] != stone || veinSet.Contains(p)) return false;
            bool strip = curEntry != null && curEntry.StripMineOnly;
            for (int d = 0; d < 6; d++)
            {
                var q = p + Dirs[d];
                byte b = c.Blocks[Chunk.Index(q.x, q.y, q.z)];
                if ((b == curOre || b == curRich) && !veinSet.Contains(q)) return false;
                if (strip && Open(b)) return false;
            }
            if (curEntry != null && curEntry.DepthByLayer)
            {
                Band(c, curEntry, p.x, p.z, out int lo, out int hi);
                if (p.y < lo || p.y > hi) return false;
            }
            return true;
        }

        static void Take(Vector3Int p) { vein.Add(p); veinSet.Add(p); }

        /// <summary>
        /// Builds the vein's blocks into 'vein' (chunk-local), growing only through free stone. It can come
        /// out smaller than 'size' where stone runs out; the caller checks the minimum.
        /// 'away' (cave bonus only) is the direction from the cave into the wall.
        /// </summary>
        static void Build(Chunk c, OreSettings.OreEntry e, int x, int y, int z, int size, byte stone, Vector3Int away, uint r)
        {
            vein.Clear();
            veinSet.Clear();
            var start = new Vector3Int(x, y, z);
            curOre = (byte)e.Ore;
            curRich = (byte)BlockInfo.RichOf(e.Ore);
            curEntry = e;
            if (!Free(c, start, stone)) return;   // the start itself must be allowed
            Take(start);
            switch (e.Shape)
            {
                case VeinShape.Blob: Blob(c, start, size, stone, r); break;
                case VeinShape.Ribbon: Ribbon(c, start, size, Mathf.Max(1, e.RibbonLength), stone, away, r); break;
                default: Lump(c, size, stone, r); break;
            }
        }

        /// <summary>Small random cluster: each new block touches a random block already in the vein.</summary>
        static void Lump(Chunk c, int size, byte stone, uint r)
        {
            for (int tries = 0; vein.Count < size && tries < size * 20; tries++)
            {
                r = Noise.Mix(r + 0x9E3779B9u);
                var next = vein[(int)(r % (uint)vein.Count)] + Dirs[(r >> 16) % 6u];
                if (Free(c, next, stone)) Take(next);
            }
        }

        /// <summary>
        /// Roughly round blob: always adds the free block nearest the start (with a little noise so the
        /// edge isn't a perfect sphere). 7-16 blocks give a lump about 2-3 blocks across.
        /// </summary>
        static void Blob(Chunk c, Vector3Int start, int size, byte stone, uint r)
        {
            frontier.Clear();
            AddNeighbours(c, start, stone);
            while (vein.Count < size && frontier.Count > 0)
            {
                int best = 0;
                float bestScore = float.MaxValue;
                for (int i = 0; i < frontier.Count; i++)
                {
                    var p = frontier[i];
                    var d = p - start;
                    float score = d.x * d.x + d.y * d.y * 1.3f + d.z * d.z + Unit(Hash(r, p.x, p.y, p.z)) * 1.5f;
                    if (score < bestScore) { bestScore = score; best = i; }
                }
                var pick = frontier[best];
                frontier[best] = frontier[frontier.Count - 1];
                frontier.RemoveAt(frontier.Count - 1);
                if (!Free(c, pick, stone)) continue;
                Take(pick);
                AddNeighbours(c, pick, stone);
            }
        }

        static void AddNeighbours(Chunk c, Vector3Int p, byte stone)
        {
            for (int d = 0; d < 6; d++)
            {
                var q = p + Dirs[d];
                if (Free(c, q, stone) && !frontier.Contains(q)) frontier.Add(q);
            }
        }

        /// <summary>
        /// Ribbon: a straight, nearly level line of ore up to 'length' blocks deep (the trunk), then a second
        /// row beside or above it (and more rows if the vein is bigger still), so it reads as a band or
        /// tunnel of ore running into the wall, not a blob. Stops where the stone stops.
        /// </summary>
        static void Ribbon(Chunk c, Vector3Int start, int size, int length, byte stone, Vector3Int away, uint r)
        {
            uint r1 = Noise.Mix(r + 0x3C6EF372u), r2 = Noise.Mix(r1 + 0x3C6EF372u), r3 = Noise.Mix(r2 + 0x3C6EF372u);
            // Close to one of the four block directions (a diagonal line of blocks would be a short staircase):
            // into the wall for the cave bonus, otherwise any of the four. A slight drift keeps it natural.
            float axis = away.x != 0 || away.z != 0 ? Mathf.Atan2(away.z, away.x) : (r1 >> 24) % 4u * (Mathf.PI * 0.5f);
            float angle = axis + (Unit(r1) - 0.5f) * 0.5f;
            float pitch = (Unit(r2) - 0.5f) * 0.3f;
            var dir = new Vector3(Mathf.Cos(angle) * Mathf.Cos(pitch), Mathf.Sin(pitch), Mathf.Sin(angle) * Mathf.Cos(pitch));
            int len = Mathf.Clamp(Mathf.CeilToInt(size * 0.6f) + 1, Mathf.Min(3, size), Mathf.Min(length, size));

            // Trunk: walk along 'dir' one face step at a time, so every block touches the one before it.
            trunk.Clear();
            trunk.Add(start);
            var cur = start;
            var pos = (Vector3)start;
            for (int guard = 0; trunk.Count < len && guard < len * 8; guard++)
            {
                pos += dir * 0.5f;
                var target = Vector3Int.RoundToInt(pos);
                bool blocked = false;
                while (cur != target && trunk.Count < len)
                {
                    var d = target - cur;
                    int ax = Mathf.Abs(d.x), ay = Mathf.Abs(d.y), az = Mathf.Abs(d.z);
                    var step = ax >= ay && ax >= az ? new Vector3Int(System.Math.Sign(d.x), 0, 0)
                             : az >= ay ? new Vector3Int(0, 0, System.Math.Sign(d.z))
                             : new Vector3Int(0, System.Math.Sign(d.y), 0);
                    var next = cur + step;
                    if (!Free(c, next, stone)) { blocked = true; break; }
                    Take(next);
                    trunk.Add(next);
                    cur = next;
                }
                if (blocked) break;
            }

            // Extra rows: first above or beside the trunk (picked at random), then the other sides.
            var side = Mathf.Abs(dir.x) >= Mathf.Abs(dir.z) ? new Vector3Int(0, 0, 1) : new Vector3Int(1, 0, 0);
            var up = new Vector3Int(0, 1, 0);
            bool upFirst = (r3 & 1) == 0;
            var a = upFirst ? up : side;
            var b = upFirst ? side : up;
            var rows = new[] { a, -a, b, -b };
            foreach (var off in rows)
                for (int i = 0; i < trunk.Count && vein.Count < size; i++)
                {
                    var p = trunk[i] + off;
                    if (Free(c, p, stone)) Take(p);
                }
        }

        /// <summary>Writes the built vein into the chunk; one block may become rich ore. Counts it for the report.</summary>
        static void Write(Chunk c, BlockType ore, OreSettings cfg, uint rich, double[] count)
        {
            int richIndex = Unit(rich) < cfg.RichChance ? (int)((rich >> 24) % (uint)vein.Count) : -1;
            for (int k = 0; k < vein.Count; k++)
            {
                var p = vein[k];
                var put = k == richIndex ? BlockInfo.RichOf(ore) : ore;
                c.Blocks[Chunk.Index(p.x, p.y, p.z)] = (byte)put;
                if (count != null) count[(byte)put]++;
            }
            if (Counter != null)
            {
                Counter.Add(ore, vein.Count);
                if (richIndex >= 0) Counter.RichVeins++;
                if (TouchesLava(c)) Counter.LavaVeins[ore] = (Counter.LavaVeins.TryGetValue(ore, out int l) ? l : 0) + 1;
            }
        }

        // ---- pass 2: cave bonus ----------------------------------------------------------------------

        /// <summary>
        /// Veins in bare cave walls: each stone block next to cave air rolls CaveWallChance to start a vein of
        /// an ore from its layer's table (picked by each ore's budget and height band), with that ore's own
        /// size and shape rules. Too small to reach the minimum: skipped.
        /// </summary>
        public static void StampCaveBonus(Chunk c, int worldSeed, bool legacy = false)
        {
            var cfg = OreSettings.Current;
            CaveVeins(c, worldSeed, cfg, legacy ? 1f : cfg.CaveExposure);
            WallVeins(c, worldSeed, cfg, legacy);
        }

        static bool TouchesAir(Chunk c)
        {
            foreach (var p in vein)
                if (AirSide(c, p.x, p.y, p.z).HasValue) return true;
            return false;
        }

        static bool ClearAt(Chunk c, int x, int y, int z, int reach)
        {
            // Never assume an ungenerated neighbour is solid.
            if (x < reach || z < reach || x >= S-reach || z >= S-reach ||
                y < reach || y >= Chunk.H-reach) return false;
            for (int h = y-reach; h <= y+reach; h++)
            for (int row = z-reach; row <= z+reach; row++)
            {
                int first = Chunk.Index(x-reach,h,row);
                for (int i = first; i <= first + 2*reach; i++)
                    if (Open(c.Blocks[i])) return false;
            }
            return true;
        }

        static bool Buried(Chunk c, int reach)
        {
            // Build always adds the already checked origin first.
            for (int i = 1; i < vein.Count; i++)
            {
                var p = vein[i];
                if (!ClearAt(c, p.x,p.y,p.z, reach)) return false;
            }
            return true;
        }

        static void WallVeins(Chunk c, int worldSeed, OreSettings cfg, bool legacy)
        {
            // Reproduce the 602d2f8 rolls for pre-update terrain.
            float target = Mathf.Clamp01(cfg.WallTarget);
            float deficit = target * 2.614f - 0.905f;
            if (legacy && deficit <= 0f) return;
            lavaFound = false;
            foreach (var e in cfg.Ores)
            {
                if (!Usable(cfg, e)) continue;
                float slots = cfg.BuriedVeins(e);
                if (legacy)
                {
                    var source = e.RateOf == BlockType.Air ? e.Ore : e.RateOf;
                    if (source != BlockType.CoalOre && source != BlockType.CopperOre && source != BlockType.IronOre) continue;
                    slots = cfg.VeinsOf(e) * deficit * (e.Layer == StoneLayer.Soft ? 1.50f : 1.15f);
                }
                if (slots <= 0f) continue;
                uint seed = Noise.SubSeed(worldSeed, e.NoiseId ^ 0x74616C6Cu);
                int count = Mathf.FloorToInt(slots + Unit(Hash(seed, c.X, -1, c.Z)));
                if (e.Lava != LavaRule.None && !lavaFound) { FindLava(c); lavaFound = true; }
                for (int j = 0; j < count; j++)
                {
                    int size = RollSize(e, Noise.Mix(Hash(seed, c.X, j, c.Z) ^ 0x51ED2701u));
                    int reach = e.Lava == LavaRule.None ? Mathf.Clamp(cfg.WallReach, 1, 4) : 0;
                    PlaceVein(c, cfg, e, seed, j, size, reach, legacy || reach > 0 ? 1f : 0f);
                }
            }
        }

        static void CaveVeins(Chunk c, int worldSeed, OreSettings cfg, float exposure)
        {
            if (cfg.CaveWallChance <= 0f && cfg.CaveWallChanceRegular <= 0f) return;
            uint seed = Noise.SubSeed(worldSeed, CaveBonusNoise);
            float maxCave = 1f;
            foreach (var o in cfg.Ores) if (o != null && o.CaveChance > maxCave) maxCave = o.CaveChance;
            for (int y = 2; y < Chunk.H - 2; y++)
            {
                if (!c.Open[y]) continue; // no cave in this slice of the chunk
                for (int z = 0; z < S; z++)
                {
                    for (int x = 0; x < S; x++)
                    {
                        var here = (BlockType)c.Blocks[Chunk.Index(x, y, z)];
                        StoneLayer layer;
                        if (here == BlockType.SoftStone) layer = StoneLayer.Soft;
                        else if (here == BlockType.Stone) layer = StoneLayer.Regular;
                        else if (here == BlockType.HardStone) layer = StoneLayer.Hard;
                        else continue;
                        if (y >= c.GroundAt(x, z) - 4) continue;   // not the stone right under the surface
                        var air = AirSide(c, x, y, z);
                        if (air == null) continue;
                        int wx = c.X * S + x, wz = c.Z * S + z;
                        uint r = Hash(seed, wx, y, wz);
                        float chance = layer == StoneLayer.Hard ? 0f : layer == StoneLayer.Regular ? cfg.CaveWallChanceRegular : cfg.CaveWallChance;   // nothing extra in hard stone
                        // Thin whole eligible veins independently of the ore-specific roll.
                        if (exposure < 1f && Unit(Noise.Mix(r ^ 0xDC1974ABu)) >= exposure) continue;
                        if (Unit(r) >= chance * maxCave) continue;
                        var e = PickOre(cfg, layer, y, Noise.Mix(r + 0x632BE5ABu));
                        if (e == null || !Usable(cfg, e)) continue;
                        if (Unit(r) >= chance * e.CaveChance) continue;   // each ore's CaveChance scales its own share
                        uint r2 = Noise.Mix(r ^ 0x85EBCA6Bu);
                        int size = RollSize(e, r2);
                        var away = new Vector3Int(-air.Value.x, 0, -air.Value.z);
                        Build(c, e, x, y, z, size, (byte)here, away, Noise.Mix(r2 + 0x27D4EB2Fu));
                        if (vein.Count < MinOf(e)) { if (Counter != null) Counter.Skipped++; continue; }
                        Write(c, e.Ore, cfg, Noise.Mix(r2 ^ 0xB5297A4Du), Counter?.Cave);
                        if (Counter != null) Counter.CaveVeins++;
                    }
                }
            }
        }

        /// <summary>The direction from this block to a neighbouring cave air block, or null if none.</summary>
        static Vector3Int? AirSide(Chunk c, int x, int y, int z)
        {
            if (x + 1 < S && c.Blocks[Chunk.Index(x + 1, y, z)] == 0) return new Vector3Int(1, 0, 0);
            if (x > 0 && c.Blocks[Chunk.Index(x - 1, y, z)] == 0) return new Vector3Int(-1, 0, 0);
            if (z + 1 < S && c.Blocks[Chunk.Index(x, y, z + 1)] == 0) return new Vector3Int(0, 0, 1);
            if (z > 0 && c.Blocks[Chunk.Index(x, y, z - 1)] == 0) return new Vector3Int(0, 0, -1);
            if (c.Blocks[Chunk.Index(x, y + 1, z)] == 0) return new Vector3Int(0, 1, 0);
            if (c.Blocks[Chunk.Index(x, y - 1, z)] == 0) return new Vector3Int(0, -1, 0);
            return null;
        }

        /// <summary>
        /// An ore from this layer's table whose band holds y, weighted by its budget (veins x size). Strip-mine-only
        /// ores (cobaltine) are never picked: they are never found in caves.
        /// </summary>
        static OreSettings.OreEntry PickOre(OreSettings cfg, StoneLayer layer, int y, uint r)
        {
            float total = 0f;
            foreach (var e in cfg.Ores)
                if (CaveOre(cfg, e, layer, y)) total += Budget(e);
            if (total <= 0f) return null;
            float pick = Unit(r) * total;
            foreach (var e in cfg.Ores)
            {
                if (!CaveOre(cfg, e, layer, y)) continue;
                pick -= Budget(e);
                if (pick < 0f) return e;
            }
            return null;
        }

        /// <summary>Ores the cave bonus may pick: not strip mining only, not the lava ores (bauxite, sapphire: they grow by lava only).</summary>
        static bool CaveOre(OreSettings cfg, OreSettings.OreEntry e, StoneLayer layer, int y) =>
            e != null && !e.StripMineOnly && e.Lava == LavaRule.None && e.Layer == layer && y >= e.MinY && y <= e.MaxY && cfg.VeinsOf(e) > 0f;

        /// <summary>Planned ore blocks per chunk for an entry: veins x average vein size.</summary>
        public static float Budget(OreSettings.OreEntry e) => OreSettings.Current.VeinsOf(e) * e.AverageSize;

        // ---- lava ores ------------------------------------------------------------------------------

        [System.ThreadStatic] static bool lavaFound;
        /// <summary>Stone blocks of this chunk next to lava: (x, y, z) and the direction from the lava into the stone.</summary>

        /// <summary>Collects the regular stone blocks touching lava (Near) and those with lava right beside them (Wall).</summary>
        static void FindLava(Chunk c)
        {
            lavaNear.Clear(); lavaNearAway.Clear(); lavaWall.Clear(); lavaWallAway.Clear();
            byte lava = (byte)BlockType.Lava, stone = (byte)BlockType.Stone;
            var b = c.Blocks;
            for (int i = 0; i < b.Length; i++)
            {
                if (b[i] != lava) continue;
                int x = i % S, z = (i / S) % S, y = i / (S * S);
                if (y < 3 || y >= Chunk.H - 3) continue;
                for (int d = 0; d < 6; d++)
                {
                    var q = new Vector3Int(x, y, z) + Dirs[d];
                    if (q.x < 1 || q.z < 1 || q.x >= S - 1 || q.z >= S - 1) continue;
                    if (b[Chunk.Index(q.x, q.y, q.z)] != stone) continue;
                    lavaNear.Add(q); lavaNearAway.Add(Dirs[d]);
                    if (Dirs[d].y == 0) { lavaWall.Add(q); lavaWallAway.Add(Dirs[d]); }
                }
            }
        }

        static bool TouchesLava(Chunk c)
        {
            byte lava = (byte)BlockType.Lava;
            foreach (var p in vein)
                for (int d = 0; d < 6; d++)
                {
                    var q = p + Dirs[d];
                    if (q.x < 0 || q.z < 0 || q.x >= S || q.z >= S || q.y < 0 || q.y >= Chunk.H) continue;
                    if (c.Blocks[Chunk.Index(q.x, q.y, q.z)] == lava) return true;
                }
            return false;
        }
    }
}
