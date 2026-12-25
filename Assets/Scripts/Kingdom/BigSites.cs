using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    public enum BigKind { Fortress, Kingdom }

    /// <summary>
    /// Puts the goblin fortress and the fallen dwarf kingdom into the world (Oliver, 25 Dec 2026): at most one of each in every big square
    /// of chunks. Where one stands and what it looks like is worked out from the seed alone, whole, before the first chunk of it is
    /// finished, so it does not matter which chunk loads first. A worker thread does that (World/VoxelWorldStream.cs).
    /// Only in chunks nobody had been to when this came out (DungeonLayout.Kingdoms), so a place you know never changes.
    /// </summary>
    public sealed class BigSites
    {
        const int S = Chunk.S, Side = WorldSettings.ChunksPerSide;
        /// <summary>How far outside a site a tree can stand and still have leaves over it.</summary>
        const int TreeReach = 6;

        readonly SaveData save;
        readonly DungeonLayout layout;
        WorldGenerator gen;
        readonly Dictionary<int, Plan> plans = new Dictionary<int, Plan>();

        public BigSites(SaveData save, DungeonLayout layout, WorldGenerator generator = null) { this.save = save; this.layout = layout; gen = generator; }

        /// <summary>The same planner once more, for a worker thread: it comes to the same result there.</summary>
        public static BigSites Apart(SaveData save, WorldGenerator generator) => new BigSites(save, new DungeonLayout(save), generator);

        public sealed class Plan
        {
            public BigKind Kind;
            public SiteVolume V;
            /// <summary>The world place of local (0, 0, 0), and the way the local x and z axes go.</summary>
            public Vector3Int Origin, Right, Forward;
            /// <summary>The whole box in the world.</summary>
            public BoundsInt Box;
            internal readonly List<(int x, int z, bool felled)> Trees = new List<(int, int, bool)>();
            public Vector3Int At(Vector3Int v) => Origin + Right * v.x + Vector3Int.up * v.y + Forward * v.z;
            public void Local(int wx, int wz, out int x, out int z)
            {
                int dx = wx - Origin.x, dz = wz - Origin.z;
                x = dx * Right.x + dz * Right.z; z = dx * Forward.x + dz * Forward.z;
            }
            /// <summary>Which way something looks in the world that looks along local (x, z).</summary>
            public Vector3 Way(float x, float z) => (Vector3)Right * x + (Vector3)Forward * z;
            internal int Ground(int wx, int wz, int natural)
            {
                Local(wx, wz, out int x, out int z);
                if (x < 0 || z < 0 || x >= V.W || z >= V.D) return natural;
                int i = x + z * V.W;
                return Mathf.Clamp(natural, Origin.y + V.Low[i], Origin.y + V.High[i]);
            }
        }

        public static int Region(BigKind kind) => kind == BigKind.Fortress ? KingdomSettings.FortressRegion : KingdomSettings.KingdomRegion;
        static int Id(BigKind kind, int rx, int rz) => (rx * Side + rz) * 2 + (int)kind;
        internal bool Knows(BigKind kind, int rx, int rz) => plans.ContainsKey(Id(kind, rx, rz));
        internal void Learn(BigKind kind, int rx, int rz, Plan p) => plans[Id(kind, rx, rz)] = p;

        WorldGenerator Gen()
        {
            if (gen != null) return gen;
            var live = VoxelWorld.Instance;
            return gen = live != null && live.Generator?.Seed == save.seed ? live.Generator : new WorldGenerator(save.seed, save);
        }

        /// <summary>The site of a region, or null.</summary>
        public Plan PlanFor(BigKind kind, int rx, int rz)
        {
            int region = Region(kind);
            if (rx < 0 || rz < 0 || rx * region >= Side || rz * region >= Side) return null;
            int id = Id(kind, rx, rz);
            if (!plans.TryGetValue(id, out var p)) plans[id] = p = Make(kind, rx, rz);
            return p;
        }

        /// <summary>The site a chunk belongs to or touches, or null.</summary>
        public Plan Over(BigKind kind, int cx, int cz)
        {
            var p = PlanFor(kind, cx / Region(kind), cz / Region(kind));
            return p != null && p.Box.xMin - TreeReach < (cx + 1) * S && p.Box.xMax + TreeReach > cx * S && p.Box.zMin - TreeReach < (cz + 1) * S && p.Box.zMax + TreeReach > cz * S ? p : null;
        }

        /// <summary>The sites that are already worked out and stand round this place (for what lives in them).</summary>
        public Plan Known(BigKind kind, Vector3 at)
        {
            int region = Region(kind) * S;
            if (at.x < 0f || at.z < 0f || !plans.TryGetValue(Id(kind, (int)at.x / region, (int)at.z / region), out var p) || p == null) return null;
            return at.x > p.Box.xMin - 60 && at.x < p.Box.xMax + 60 && at.z > p.Box.zMin - 60 && at.z < p.Box.zMax + 60 ? p : null;
        }

        /// <summary>The nearest site of a kind to a block, looking this many regions round it (dev mode and tests).</summary>
        public Plan Nearest(BigKind kind, int x, int z, int regions)
        {
            Plan best = null; float near = float.MaxValue;
            int r = Region(kind) * S;
            for (int a = -regions; a <= regions; a++)
                for (int b = -regions; b <= regions; b++)
                {
                    var p = PlanFor(kind, x / r + a, z / r + b);
                    if (p == null) continue;
                    var at = p.At(p.V.Entrance);
                    float d = (new Vector2(at.x - x, at.z - z)).sqrMagnitude;
                    if (d < near) { near = d; best = p; }
                }
            return best;
        }

        // ---- where ----------------------------------------------------------------------------------------------------------

        Plan Make(BigKind kind, int rx, int rz)
        {
            Gen();
            var rng = new System.Random((int)(Noise.Mix(Noise.SubSeed(save.seed, kind == BigKind.Fortress ? 9101u : 9102u) ^ Noise.Mix((uint)(rx * 7919 + rz))) & 0x7FFFFFFF));
            if (rng.NextDouble() >= (kind == BigKind.Fortress ? KingdomSettings.FortressChance : KingdomSettings.KingdomChance)) return null;
            return kind == BigKind.Fortress ? Fortress(rx, rz, rng) : Kingdom(rx, rz, rng);
        }

        static readonly Vector3Int[] Ways = { Vector3Int.forward, Vector3Int.right, Vector3Int.back, Vector3Int.left };

        /// <summary>Turns a box of w x d blocks (seen from its front) so that it looks along 'way', its lowest corner at (x, z).</summary>
        static Plan Turned(BigKind kind, int turn, int x, int y, int z, int w, int d)
        {
            var p = new Plan { Kind = kind, Forward = Ways[turn] };
            p.Right = new Vector3Int(p.Forward.z, 0, -p.Forward.x);
            Vector3Int a = p.Right * (w - 1), b = p.Forward * (d - 1);
            p.Origin = new Vector3Int(x - Mathf.Min(0, a.x + b.x, Mathf.Min(a.x, b.x)), y, z - Mathf.Min(0, a.z + b.z, Mathf.Min(a.z, b.z)));
            bool side = p.Forward.x != 0;
            p.Box = new BoundsInt(x, y, z, side ? d : w, 1, side ? w : d);
            return p;
        }

        /// <summary>Nobody has been in any of these chunks, and it is far enough from the middle and the edges of the world.</summary>
        bool Free(int x0, int z0, int x1, int z1)
        {
            const int edge = 40;
            if (x0 < edge || z0 < edge || x1 >= WorldSettings.SizeBlocks - edge || z1 >= WorldSettings.SizeBlocks - edge) return false;
            int mid = Side / 2, far = KingdomSettings.FromSpawn;
            for (int cx = (x0 - TreeReach) / S; cx <= (x1 + TreeReach) / S; cx++)
                for (int cz = (z0 - TreeReach) / S; cz <= (z1 + TreeReach) / S; cz++)
                    if (!layout.Kingdoms(cx, cz) || Moon.Contains(cx * S, cz * S) || Mathf.Abs(cx - mid) <= far && Mathf.Abs(cz - mid) <= far) return false;
            return true;
        }

        void Finish(Plan p, SiteVolume v)
        {
            p.V = v;
            p.Box = new BoundsInt(p.Box.x, p.Origin.y, p.Box.z, p.Box.size.x, v.H, p.Box.size.z);
            foreach (var (x, z) in TreePlacer.Roots(gen, p.Box.xMin - 2 * TreeReach, p.Box.zMin - 2 * TreeReach, p.Box.xMax + 2 * TreeReach, p.Box.zMax + 2 * TreeReach))
            {
                bool felled = false;
                for (int k = 0; k < 4 && !felled; k++)
                {
                    p.Local(x + k % 2, z + k / 2, out int lx, out int lz);
                    felled = lx >= 0 && lz >= 0 && lx < v.W && lz < v.D && v.Touches(lx, lz);
                }
                p.Trees.Add((x, z, felled));
            }
        }

        // Flat, dry, open land: the flattest of a number of places in the region.
        Plan Fortress(int rx, int rz, System.Random rng)
        {
            int size = GoblinFortress.Size, room = KingdomSettings.FortressRegion * S - size, x0 = rx * KingdomSettings.FortressRegion * S, z0 = rz * KingdomSettings.FortressRegion * S;
            int seed = rng.Next(), bestX = 0, bestZ = 0, bestY = 0, best = 9;
            for (int t = 0; t < 70 && best > 3; t++)
            {
                int x = x0 + rng.Next(room), z = z0 + rng.Next(room);
                if (!Free(x, z, x + size, z + size)) continue;
                int lo = int.MaxValue, hi = 0; bool good = true;
                var heights = new List<int>();
                for (int a = 0; a <= size && good; a += 8)
                    for (int b = 0; b <= size && good; b += 8)
                    {
                        var c = gen.Sample(x + a, z + b);
                        good = c.Water < 0 && c.Lava == 0 && c.Biome != Biome.Mountains;
                        lo = Mathf.Min(lo, c.Ground); hi = Mathf.Max(hi, c.Ground); heights.Add(c.Ground);
                        good &= hi - lo < best * 2;
                    }
                if (!good) continue;
                heights.Sort();
                int middle = heights[heights.Count / 2], off = Mathf.Max(hi - middle, middle - lo);
                if (off >= best) continue;
                for (int a = 0; a <= size && good; a += 13)
                    for (int b = 0; b <= size && good; b += 13) good = !gen.Caves.NearEntranceMouth(x + a, z + b, 9);
                if (!good) continue;
                best = off; bestX = x; bestZ = z; bestY = middle;
            }
            if (best >= 9) return null;
            var v = GoblinFortress.Build(seed);
            var p = Turned(BigKind.Fortress, rng.Next(4), bestX, bestY - v.Floor, bestZ, v.W, v.D);
            Finish(p, v);
            return p;
        }

        // Before a slope that climbs high enough for the great gate to be cut into it.
        Plan Kingdom(int rx, int rz, System.Random rng)
        {
            int region = KingdomSettings.KingdomRegion * S, x0 = rx * region, z0 = rz * region, seed = rng.Next();
            const int w = DwarfKingdom.Width, d = DwarfKingdom.Depth;
            Plan found = null; int bestScore = int.MinValue;
            for (int t = 0; t < 3000 && bestScore < 14; t++)
            {
                int turn = rng.Next(4);
                bool side = turn % 2 == 1;
                int wx = side ? d : w, wz = side ? w : d, x = x0 + rng.Next(region - wx), z = z0 + rng.Next(region - wz);
                // The cheap look first: is the middle of the place in the mountains at all?
                if (gen.Mountains(x + wx / 2, z + wz / 2) < 0.35f || !Free(x, z, x + wx, z + wz)) continue;
                var p = Turned(BigKind.Kingdom, turn, x, 0, z, w, d);
                WorldGenerator.Column Look(int lx, int lz) { var v3 = p.At(new Vector3Int(lx, 0, lz)); return gen.Sample(v3.x, v3.z); }
                int gate = DwarfKingdom.GateZ, middle = w / 2;
                int foot = 0, count = 0; bool dry = true;
                for (int a = middle - 12; a <= middle + 12; a += 6) { var c = Look(a, 4); foot += c.Ground; count++; dry &= c.Water < 0 && c.Lava == 0; }
                foot = Mathf.RoundToInt(foot / (float)count);
                if (!dry) continue;
                // The gate's top needs rock behind it, and the halls need rock over them.
                int score = int.MaxValue;
                for (int a = middle - 20; a <= middle + 20 && score > 0; a += 10) score = Mathf.Min(score, Look(a, gate + 4).Ground - foot - DwarfKingdom.GateHeight + 16);
                for (int lz = gate + 8; lz < d && score > 0; lz += 10)
                    for (int lx = 4; lx < w && score > 0; lx += 12)
                    {
                        var c = Look(lx, lz);
                        if (c.Water >= 0 || c.Lava > 0) score = -1;
                        score = Mathf.Min(score, c.Ground - foot - DwarfKingdom.RoofAt(lx, lz) - 3 + 7);   // up to seven blocks too low: filled up (DwarfKingdom.Forecourt)
                    }
                // The way up to it: not a wall, and not a lake.
                for (int lz = 0; lz < gate && score > 0; lz += 6)
                    for (int lx = middle - 18; lx <= middle + 18; lx += 9)
                    {
                        var c = Look(lx, lz);
                        if (c.Water >= 0 || c.Lava > 0 || c.Ground < foot - 7 || lz == 0 && c.Ground > foot + 7) score = -1;   // nor a pit
                    }
                // Better with an open view than with another hill right before the gate.
                if (score > 0) for (int far = 14; far <= 42; far += 14) score = Mathf.Max(1, score - Mathf.Clamp(Look(middle, -far).Ground - foot - 5, 0, 12));
                if (score <= 0 || score <= bestScore) continue;
                bestScore = score; found = p; p.Origin.y = foot;
            }
            if (found == null) return null;
            var volume = DwarfKingdom.Build(seed);
            found.Origin.y -= volume.Floor;
            if (found.Origin.y < WorldGenerator.SoftStoneBottom + 6) return null;
            Finish(found, volume);
            return found;
        }

        // ---- into the chunk ---------------------------------------------------------------------------------------------------

        static bool Soil(BlockType b) => b == BlockType.Grass || b == BlockType.Sand || b == BlockType.Snow || b == BlockType.Dirt;

        /// <summary>Writes this chunk's part of a site. Null if there is none here. Comes after everything else that shapes the land.</summary>
        public PlacedDungeon Stamp(Chunk c, BigKind kind, out BoundsInt room)
        {
            room = default;
            if (!layout.Kingdoms(c.X, c.Z)) return null;
            var p = Over(kind, c.X, c.Z);
            if (p == null) return null;
            var v = p.V;
            int x0 = c.X * S, z0 = c.Z * S;
            Fell(c, p);
            if (p.Box.xMin >= x0 + S || p.Box.xMax <= x0 || p.Box.zMin >= z0 + S || p.Box.zMax <= z0) return null;

            // Tin and cobaltine are strip-mining ores: no structure may open a vein to the air or cut one.
            OreGenerator.ClearStripOre(c, p.Box.xMin - x0, p.Box.yMin, p.Box.zMin - z0, p.Box.xMax - x0, p.Box.yMax, p.Box.zMax - z0);
            var site = new PlacedDungeon { Kind = kind == BigKind.Fortress ? StructureKind.GoblinFortress : StructureKind.DwarfKingdom, Variant = kind == BigKind.Fortress ? "fortress" : "kingdom",
                Origin = p.Origin, Entrance = p.At(v.Entrance) };
            for (int z = 0; z < S; z++)
                for (int x = 0; x < S; x++)
                {
                    p.Local(x0 + x, z0 + z, out int lx, out int lz);
                    if (lx < 0 || lz < 0 || lx >= v.W || lz >= v.D) continue;
                    if (v.Touches(lx, lz)) Level(c, x, z, c.GroundAt(x, z), p.Ground(x0 + x, z0 + z, c.GroundAt(x, z)));
                    for (int y = 0; y < v.H; y++)
                    {
                        byte b = v.Raw(lx, y, lz);
                        int wy = p.Origin.y + y;
                        if (b == SiteVolume.Keep || wy < 1 || wy >= Chunk.H) continue;
                        c.Blocks[Chunk.Index(x, wy, z)] = b;
                        var t = (BlockType)b;
                        if (t == BlockType.Torch || t == BlockType.Lantern || t == BlockType.DwarfLamp) site.Lamps.Add(new Vector3Int(x0 + x, wy, z0 + z));
                    }
                }
            // Under a roof it is as dark as under the ground, and where the hill was cut open the light comes in.
            for (int z = -1; z <= S; z++)
                for (int x = -1; x <= S; x++)
                {
                    p.Local(x0 + x, z0 + z, out int lx, out int lz);
                    if (lx < 0 || lz < 0 || lx >= v.W || lz >= v.D || !v.Touches(lx, lz)) continue;
                    int i = (z + 1) * (S + 2) + x + 1;
                    c.Ground[i] = (short)Mathf.Clamp(Mathf.Max(p.Ground(x0 + x, z0 + z, c.Ground[i]), p.Origin.y + v.Shade[lx + lz * v.W]), 1, Chunk.H - 1);
                }
            foreach (var m in v.Markers)
            {
                var at = p.At(m.Pos);
                if (at.x < x0 || at.z < z0 || at.x >= x0 + S || at.z >= z0 + S) continue;
                if (m.Kind == MarkerKind.LootCrate) site.Crates.Add((at, m.Loot));
                else if (m.Kind == MarkerKind.GoblinSpawn && site.Guards.Count < DungeonSettings.MazeGuardsPerChunk)
                    site.Guards.Add(new StructureMarker { Kind = m.Kind, Pos = at, Guard = m.Guard, Leash = m.Leash, Tag = m.Tag });
            }
            c.MaxY = Mathf.Min(Chunk.H - 1, Mathf.Max(c.MaxY, p.Box.yMax));
            c.UpdateOpenSlices();
            int rx0 = Mathf.Max(x0, p.Box.xMin), rz0 = Mathf.Max(z0, p.Box.zMin);
            room = new BoundsInt(rx0, p.Box.yMin, rz0, Mathf.Min(x0 + S, p.Box.xMax) - rx0, p.Box.size.y, Mathf.Min(z0 + S, p.Box.zMax) - rz0);
            return site;
        }

        // The land itself: raised or cut to this height, with the same ground on top as before and nothing left standing on it.
        static void Level(Chunk c, int x, int z, int from, int to)
        {
            to = Mathf.Clamp(to, 2, Chunk.H - 2);
            var top = (BlockType)c.Blocks[Chunk.Index(x, Mathf.Clamp(from, 0, Chunk.H - 1), z)];
            if (!Soil(top) && !BlockInfo.IsSolid(top)) top = BlockType.Grass;
            for (int y = Mathf.Max(from, to) + 1; y <= Mathf.Max(from, to) + 4 && y < Chunk.H; y++)
            {
                int i = Chunk.Index(x, y, z);
                var b = (BlockType)c.Blocks[i];
                if (b != BlockType.Air && !BlockInfo.IsLog(b) && !BlockInfo.IsLeaves(b)) c.Blocks[i] = (byte)BlockType.Air;
            }
            if (to < from)
            {
                for (int y = to + 1; y <= from; y++) c.Blocks[Chunk.Index(x, y, z)] = (byte)BlockType.Air;
                if (Soil(top)) { c.Blocks[Chunk.Index(x, to - 1, z)] = (byte)(top == BlockType.Grass ? BlockType.Dirt : top); c.Blocks[Chunk.Index(x, to, z)] = (byte)top; }
                else if (!BlockInfo.IsSolid((BlockType)c.Blocks[Chunk.Index(x, to, z)])) c.Blocks[Chunk.Index(x, to, z)] = (byte)top;
            }
            else if (to > from)
            {
                var fill = Soil(top) ? top == BlockType.Grass ? BlockType.Dirt : top : BlockType.SoftStone;
                for (int y = from; y < to; y++) c.Blocks[Chunk.Index(x, y, z)] = (byte)fill;
                c.Blocks[Chunk.Index(x, to, z)] = (byte)top;
            }
        }

        // Trees that stood on it are gone, crowns and all, also where those reach out over the land beside it.
        static void Fell(Chunk c, Plan p)
        {
            int x0 = c.X * S, z0 = c.Z * S;
            var near = new List<(int x, int z, bool felled)>();
            bool any = false;
            foreach (var t in p.Trees)
                if (t.x > x0 - 2 * TreeReach && t.x < x0 + S + 2 * TreeReach && t.z > z0 - 2 * TreeReach && t.z < z0 + S + 2 * TreeReach) { near.Add(t); any |= t.felled; }
            if (!any) return;
            for (int z = 0; z < S; z++)
                for (int x = 0; x < S; x++)
                {
                    float best = (TreeReach + 1.5f) * (TreeReach + 1.5f); bool gone = false;
                    foreach (var t in near)
                    {
                        float dx = x0 + x - t.x - .5f, dz = z0 + z - t.z - .5f, d = dx * dx + dz * dz;
                        if (d < best) { best = d; gone = t.felled; }
                    }
                    if (!gone) continue;
                    for (int y = Mathf.Max(1, c.GroundAt(x, z) - 3); y <= c.MaxY && y < Chunk.H; y++)
                    {
                        int i = Chunk.Index(x, y, z);
                        var b = (BlockType)c.Blocks[i];
                        if (BlockInfo.IsLeaves(b) || BlockInfo.IsLog(b)) c.Blocks[i] = (byte)BlockType.Air;
                    }
                }
        }
    }
}
