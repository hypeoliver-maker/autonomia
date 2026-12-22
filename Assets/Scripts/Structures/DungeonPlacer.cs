using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>Which dungeon a chunk holds (from the seed alone).</summary>
    public struct DungeonPick
    {
        public StructureKind Kind;
        public int Variant, Turns;
        public uint Hash;
    }

    /// <summary>What a stamped dungeon left in its chunk, in world coordinates.</summary>
    public sealed class PlacedDungeon
    {
        public StructureKind Kind;
        public string Variant;
        public Vector3Int Origin;
        /// <summary>Where you get in: the gate of a surface dungeon, or a spot where a cave breaks into an underground one.</summary>
        public Vector3Int Entrance;
        public readonly List<StructureMarker> Guards = new List<StructureMarker>();     // Pos in world coordinates
        public readonly List<Vector3Int> Chickens = new List<Vector3Int>();
        public readonly List<Vector3Int> Lamps = new List<Vector3Int>();
        public readonly List<(Vector3Int pos, ItemStack[] loot)> Crates = new List<(Vector3Int, ItemStack[])>();
    }

    /// <summary>
    /// Decides where the bigger dungeons go and stamps them into a freshly generated chunk. No Unity
    /// objects: it only reads and writes the chunk, so it is the same every time for the same seed.
    /// Every dungeon fits inside its own chunk (like the older goblin sites), so no neighbour chunk can
    /// cut it and no chunk needs another one to be loaded.
    /// </summary>
    public static class DungeonPlacer
    {
        const int S = Chunk.S;
        const uint ShipLayer = 690, FortLayer = 691, UndergroundLayer = 692, MoreUndergroundLayer = 693;

        static uint Hash(uint layer, int seed, int rx, int rz) =>
            Noise.Mix(Noise.SubSeed(seed, layer) ^ Noise.Mix(unchecked((uint)rx * 0x9E3779B1u) ^ Noise.Mix(unchecked((uint)rz + 0x85EBCA6Bu))));

        static float Unit(uint h) => (h & 0xFFFFFF) / 16777216f;

        /// <summary>True if this chunk is the chosen spot of its region for one of the dungeon families.</summary>
        public static bool Pick(int seed, int cx, int cz, out DungeonPick pick, bool more = true)
        {
            pick = default;
            int mid = WorldSettings.ChunksPerSide / 2;
            if (Mathf.Abs(cx - mid) <= 3 && Mathf.Abs(cz - mid) <= 3) return false;   // keep the spawn clear
            if (Spot(ShipLayer, seed, cx, cz, DungeonSettings.ShipRegion, DungeonSettings.ShipChance, out uint h))
            {
                pick = Make(StructureKind.ShipCrash, ShipCrash.Variants, h);
            }
            else if (Spot(FortLayer, seed, cx, cz, DungeonSettings.FortRegion, DungeonSettings.FortChance, out h))
            {
                pick = Make(StructureKind.GoblinFort, GoblinFort.Variants, h);
            }
            else if (Spot(UndergroundLayer, seed, cx, cz, DungeonSettings.UndergroundRegion, DungeonSettings.UndergroundChance, out h) ||
                more && Spot(MoreUndergroundLayer, seed, cx, cz, DungeonSettings.UndergroundRegion, DungeonSettings.MoreUndergroundChance, out h))
            {
                int total = DungeonSettings.AbandonedMineWeight + DungeonSettings.GoblinMineWeight + DungeonSettings.HideoutWeight;
                int roll = (int)(Noise.Mix(h ^ 0x27D4EB2Fu) % (uint)Mathf.Max(1, total));
                if (roll < DungeonSettings.AbandonedMineWeight) pick = Make(StructureKind.AbandonedMineshaft, Mineshaft.Variants, h);
                else if (roll < DungeonSettings.AbandonedMineWeight + DungeonSettings.GoblinMineWeight) pick = Make(StructureKind.GoblinMineshaft, Mineshaft.Variants, h);
                else pick = Make(StructureKind.GoblinHideout, GoblinHideout.Variants, h);
            }
            else return false;

            // Never on or right next to one of the older goblin sites (huts, prisons, bunkers).
            for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int nx = cx + dx, nz = cz + dz;
                    if ((uint)nx >= WorldSettings.ChunksPerSide || (uint)nz >= WorldSettings.ChunksPerSide) continue;
                    if (WorldSites.SiteSeed(seed, nx, nz, out _) != 0) return false;
                }
            return true;
        }

        static bool Spot(uint layer, int seed, int cx, int cz, int region, float chance, out uint h)
        {
            region = Mathf.Max(1, region);
            int rx = cx / region, rz = cz / region;
            h = Hash(layer, seed, rx, rz);
            if (cx != rx * region + (int)(h % (uint)region) || cz != rz * region + (int)((h >> 8) % (uint)region)) return false;
            return Unit(Noise.Mix(h + 0x51ED2701u)) < chance;
        }

        static DungeonPick Make(StructureKind kind, int variants, uint h)
        {
            uint r = Noise.Mix(h ^ 0x68E31DA4u);
            return new DungeonPick { Kind = kind, Variant = (int)((r >> 8) % (uint)variants), Turns = (int)((r >> 20) & 3u), Hash = r };
        }

        /// <summary>The blueprint for a pick, already turned.</summary>
        public static StructureBlueprint Blueprint(DungeonPick p)
        {
            int seed = unchecked((int)p.Hash);
            StructureBlueprint bp;
            switch (p.Kind)
            {
                case StructureKind.GoblinFort: bp = GoblinFort.Generate(seed, p.Variant); break;
                case StructureKind.ShipCrash: bp = ShipCrash.Generate(seed, p.Variant); break;
                case StructureKind.AbandonedMineshaft: bp = Mineshaft.Generate(seed, p.Variant, true); break;
                case StructureKind.GoblinMineshaft: bp = Mineshaft.Generate(seed, p.Variant, false); break;
                default: bp = GoblinHideout.Generate(seed, p.Variant); break;
            }
            return bp.Rotated(p.Turns);
        }

        /// <summary>
        /// Debug (dev mode F5): the nearest dungeon of each kind within 'radius' chunks of a block position,
        /// found by generating each candidate chunk on the side. One line per kind: where to go and how far.
        /// </summary>
        public static string FindNearby(WorldGenerator gen, int bx, int bz, int radius)
        {
            int pcx = Mathf.FloorToInt(bx / (float)S), pcz = Mathf.FloorToInt(bz / (float)S);
            var best = new Dictionary<StructureKind, (float dist, string line)>();
            int found = 0;
            for (int cz = pcz - radius; cz <= pcz + radius; cz++)
                for (int cx = pcx - radius; cx <= pcx + radius; cx++)
                {
                    if ((uint)cx >= WorldSettings.ChunksPerSide || (uint)cz >= WorldSettings.ChunksPerSide) continue;
                    if (!Pick(gen.Seed, cx, cz, out var pick, !gen.Dungeons.IsOld(cx, cz))) continue;
                    var c = new Chunk(cx, cz);
                    gen.Fill(c);
                    var bp = Blueprint(pick);
                    if (!TryStamp(c, bp, out var site)) continue;
                    found++;
                    var at = site.Entrance;
                    float d = Vector2.Distance(new Vector2(bx, bz), new Vector2(at.x, at.z));
                    if (!best.TryGetValue(pick.Kind, out var old) || d < old.dist)
                        best[pick.Kind] = (d, pick.Kind + " (" + bp.VariantName + ") at " + at.x + " " + at.y + " " + at.z + ", " + Mathf.RoundToInt(d) + " blocks away");
                }
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("Dungeons within " + radius * S + " blocks: " + found);
            string nearest = null; float nd = float.MaxValue;
            foreach (var b in best.Values) if (b.dist < nd) { nd = b.dist; nearest = b.line; }
            sb.AppendLine("Nearest: " + (nearest ?? "none"));
            foreach (var kind in new[] { StructureKind.GoblinFort, StructureKind.ShipCrash, StructureKind.AbandonedMineshaft, StructureKind.GoblinMineshaft, StructureKind.GoblinHideout })
                sb.AppendLine(best.TryGetValue(kind, out var b) ? b.line : kind + ": none this close");
            return sb.ToString();
        }

        /// <summary>Why the last TryStamp said no (for the report).</summary>
        public static string LastReject;

        /// <summary>
        /// Checks that the dungeon fits here and writes its blocks into the chunk. Surface dungeons need
        /// flat, dry, open ground with no trees. Underground ones lie deep in soft stone with no way up to
        /// the surface, at a height where a cave breaks into them (see BuriedFloor).
        /// </summary>
        public static bool TryStamp(Chunk c, StructureBlueprint bp, out PlacedDungeon placed)
        {
            placed = null;
            LastReject = null;
            var size = bp.Size;
            if (size.x > S - 2 || size.z > S - 2) { LastReject = "too big"; return false; }
            int ox = (S - size.x) / 2, oz = (S - size.z) / 2;
            bool buried = bp.Layer != StructureLayer.Surface;

            int floorY;
            var entrance = new Vector3Int(size.x / 2, bp.GroundY, size.z / 2);
            foreach (var m in bp.Markers) if (m.Kind == MarkerKind.Entrance) entrance = m.Pos;
            if (buried)
            {
                if (!BuriedFloor(c, bp, ox, oz, entrance, out floorY, out entrance)) return false;
            }
            else
            {
                floorY = MedianGround(c, ox, oz, size) - bp.GroundY;   // the level that needs the least digging and filling
                if (floorY < 4 || floorY + size.y >= Chunk.H - 2) { LastReject = "out of the world's height"; return false; }
                if (!SurfaceFits(c, bp, ox, oz, floorY + bp.GroundY)) return false;
                entrance = new Vector3Int(size.x / 2, bp.GroundY + 1, size.z / 2);     // the middle
            }

            BlockType At(int x, int y, int z) => (BlockType)c.Blocks[Chunk.Index(x, y, z)];

            // Tin and cobaltine are strip-mining ores: no structure may open a vein to the air or cut one.
            OreGenerator.ClearStripOre(c, ox - 1, floorY - 1, oz - 1, ox + size.x, floorY + size.y, oz + size.z);
            // Surface dungeons clear the grass, flowers, cacti and pebbles off their ground.
            if (!buried)
                for (int z = oz; z < oz + size.z; z++)
                    for (int x = ox; x < ox + size.x; x++)
                        for (int y = c.GroundAt(x, z) + 1; y <= floorY + size.y && y < Chunk.H; y++)
                            if (Clearable(At(x, y, z))) c.Blocks[Chunk.Index(x, y, z)] = (byte)BlockType.Air;

            // Lowest listed y per column, for the foundation under surface dungeons.
            var lowest = buried ? null : new int[S * S];
            if (lowest != null) for (int i = 0; i < lowest.Length; i++) lowest[i] = int.MaxValue;
            foreach (var blk in bp.Blocks)
            {
                int x = ox + blk.Pos.x, y = floorY + blk.Pos.y, z = oz + blk.Pos.z;
                c.Blocks[Chunk.Index(x, y, z)] = (byte)blk.Block;
                if (lowest != null && blk.Pos.y < lowest[x + z * S]) lowest[x + z * S] = blk.Pos.y;
            }
            if (lowest != null)
                for (int z = 0; z < S; z++)
                    for (int x = 0; x < S; x++)
                    {
                        int low = lowest[x + z * S];
                        if (low == int.MaxValue) continue;
                        for (int y = c.GroundAt(x, z) + 1; y < floorY + low; y++)
                            if (At(x, y, z) == BlockType.Air || BlockInfo.IsPebble(At(x, y, z))) c.Blocks[Chunk.Index(x, y, z)] = (byte)BlockType.Dirt;
                    }

            placed = new PlacedDungeon { Kind = bp.Kind, Variant = bp.VariantName, Origin = new Vector3Int(c.X * S + ox, floorY, c.Z * S + oz) };
            placed.Entrance = placed.Origin + entrance;
            foreach (var blk in bp.Blocks)
                if (blk.Block == BlockType.Torch || blk.Block == BlockType.Lantern) placed.Lamps.Add(placed.Origin + blk.Pos);
            foreach (var m in bp.Markers)
            {
                var p = placed.Origin + m.Pos;
                switch (m.Kind)
                {
                    case MarkerKind.GoblinSpawn: placed.Guards.Add(new StructureMarker { Kind = m.Kind, Pos = p, Tag = m.Tag, Guard = m.Guard, Leash = m.Leash }); break;
                    case MarkerKind.Chicken: placed.Chickens.Add(p); break;
                    case MarkerKind.LootCrate: placed.Crates.Add((p, m.Loot)); break;
                }
            }
            c.MaxY = Mathf.Max(c.MaxY, floorY + size.y);
            c.UpdateOpenSlices();
            return true;
        }

        static int MedianGround(Chunk c, int ox, int oz, Vector3Int size)
        {
            var heights = new List<int>(size.x * size.z);
            for (int z = oz; z < oz + size.z; z++)
                for (int x = ox; x < ox + size.x; x++) heights.Add(c.GroundAt(x, z));
            heights.Sort();
            return heights[heights.Count / 2];
        }

        /// <summary>
        /// How far the ground under a surface dungeon may rise or fall from its floor: the fort levels its yard
        /// (it clears the air above its floor and fills dirt under it), the ship sits in a crater.
        /// </summary>
        static int Slope(StructureKind kind) => kind == StructureKind.GoblinFort ? 4 : 3;

        /// <summary>Small things on the ground a surface dungeon simply clears away: pebbles, sticks, tall grass, flowers, cacti.</summary>
        static bool Clearable(BlockType t) => BlockInfo.IsPebble(t) || BlockInfo.IsPlant(t) || t == BlockType.Cactus;

        static bool SurfaceFits(Chunk c, StructureBlueprint bp, int ox, int oz, int surface)
        {
            var size = bp.Size;
            int slope = Slope(bp.Kind);
            for (int z = oz - 1; z <= oz + size.z; z++)
                for (int x = ox - 1; x <= ox + size.x; x++)
                {
                    int ground = c.GroundAt(x, z);
                    bool inside = x >= ox && z >= oz && x < ox + size.x && z < oz + size.z;
                    if (inside && Mathf.Abs(ground - surface) > slope) { LastReject = "ground not flat"; return false; }
                    var top = (BlockType)c.Blocks[Chunk.Index(x, ground, z)];
                    if (top != BlockType.Grass && top != BlockType.Dirt && top != BlockType.Snow && top != BlockType.Sand) { LastReject = "not open ground (" + top + ")"; return false; }
                    for (int y = ground + 1; y <= ground + 14 && y < Chunk.H; y++)
                    {
                        var t = (BlockType)c.Blocks[Chunk.Index(x, y, z)];
                        if (t != BlockType.Air && !Clearable(t)) { LastReject = "something stands there (" + t + ")"; return false; }
                    }
                }
            return true;
        }

        static bool Liquid(BlockType t) => t == BlockType.Water || t == BlockType.Lava || t == BlockType.Oil;

        /// <summary>
        /// Underground dungeons (Oliver: only found in caves and underground). Picks the floor height:
        ///  - every block lies in soft stone (cave air, ore and building stone are fine) above the layer's
        ///    bottom, with at least UndergroundCover blocks of rock between it and the ground, so nothing
        ///    shows on the surface and there is no way down except through the caves (or by digging);
        ///  - nothing touches water, lava or oil;
        ///  - a cave breaks into its rooms in at least MinCaveOpenings blocks (cave air that the dungeon's
        ///    own air touches), and no more than MaxCaveShare of its rooms are cave already.
        /// Of the heights that work, the one with the most openings (up to 30), so a cave clearly leads in.
        /// 'entrance' comes back as the opening nearest the blueprint's Entrance marker.
        /// </summary>
        static bool BuriedFloor(Chunk c, StructureBlueprint bp, int ox, int oz, Vector3Int mark, out int floorY, out Vector3Int entrance)
        {
            floorY = 0; entrance = mark;
            var size = bp.Size;
            // The blueprint as a grid: 0 = not listed (the world's block stays), 1 = solid, 2 = air.
            var grid = new byte[size.x * size.y * size.z];
            int lo = 1, hi = Chunk.H - size.y - 2, airCells = 0;
            foreach (var blk in bp.Blocks)
            {
                int x = ox + blk.Pos.x, z = oz + blk.Pos.z, col = x + z * S;
                lo = Mathf.Max(lo, c.SoftBottom[col] + 2 - blk.Pos.y);
                hi = Mathf.Min(hi, c.GroundAt(x, z) - DungeonSettings.UndergroundCover - blk.Pos.y);
                bool air = blk.Block == BlockType.Air;
                grid[blk.Pos.x + size.x * (blk.Pos.z + size.z * blk.Pos.y)] = air ? (byte)2 : (byte)1;
                if (air) airCells++;
            }
            if (lo > hi) { LastReject = "soft stone too thin here"; return false; }

            bool Listed(int bx, int by, int bz) =>
                bx >= 0 && by >= 0 && bz >= 0 && bx < size.x && by < size.y && bz < size.z && grid[bx + size.x * (bz + size.z * by)] != 0;

            // Counts the openings at floor height fy; -1 if the dungeon can't go there.
            string reject = "no cave breaks into it";
            int Openings(int fy, bool pickEntrance, ref Vector3Int nearest)
            {
                int open = 0, overlap = 0, best = int.MaxValue;
                foreach (var blk in bp.Blocks)
                {
                    int x = ox + blk.Pos.x, y = fy + blk.Pos.y, z = oz + blk.Pos.z;
                    var t = (BlockType)c.Blocks[Chunk.Index(x, y, z)];
                    if (Liquid(t)) { reject = "liquid in the way"; return -1; }
                    bool soft = t == BlockType.SoftStone || t == BlockType.Air || BlockInfo.IsOre(t)
                                || (t >= BlockType.Marble && t <= BlockType.ChiseledSandstone);
                    if (!soft) { reject = "not in soft stone (" + t + ")"; return -1; }
                    if (blk.Block != BlockType.Air) continue;
                    if (t == BlockType.Air) overlap++;
                    bool opening = false;
                    for (int d = 0; d < 6; d++)
                    {
                        int dx = d == 0 ? 1 : d == 1 ? -1 : 0, dy = d == 2 ? 1 : d == 3 ? -1 : 0, dz = d == 4 ? 1 : d == 5 ? -1 : 0;
                        int nx = x + dx, nz = z + dz;
                        if (nx < 0 || nz < 0 || nx >= S || nz >= S) continue;
                        var n = (BlockType)c.Blocks[Chunk.Index(nx, y + dy, nz)];
                        if (Liquid(n)) { reject = "next to water, lava or oil"; return -1; }
                        if (n == BlockType.Air && !Listed(blk.Pos.x + dx, blk.Pos.y + dy, blk.Pos.z + dz)) opening = true;
                    }
                    if (!opening) continue;
                    open++;
                    if (pickEntrance)
                    {
                        int dist = (blk.Pos - mark).sqrMagnitude;
                        if (dist < best) { best = dist; nearest = blk.Pos; }
                    }
                }
                if (open < DungeonSettings.MinCaveOpenings) { if (reject == null) reject = "no cave breaks into it"; return -1; }
                if (overlap > DungeonSettings.MaxCaveShare * airCells) { reject = "a cave has swallowed it"; return -1; }
                return open;
            }

            int bestY = int.MinValue, bestScore = -1;
            var unused = Vector3Int.zero;
            for (int fy = lo; fy <= hi; fy++)
            {
                reject = null;
                int open = Openings(fy, false, ref unused);
                int score = Mathf.Min(open, 30);
                if (score > bestScore) { bestScore = score; bestY = fy; }
            }
            if (bestScore < 0) { LastReject = reject ?? "no cave breaks into it"; return false; }
            floorY = bestY;
            Openings(floorY, true, ref entrance);
            return true;
        }
    }
}
