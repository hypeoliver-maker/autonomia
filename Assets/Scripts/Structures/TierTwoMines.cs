using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    // One deterministic plan per selected region. Never depend on which chunk loaded first.
    public sealed class TierTwoMines
    {
        public const int Region = 20;
        const int S = Chunk.S, Side = WorldSettings.ChunksPerSide;
        const int Deck = 11;
        readonly SaveData save;
        readonly HashSet<int> placed;
        readonly Dictionary<int, Plan> plans = new Dictionary<int, Plan>();
        WorldGenerator gen;

        public TierTwoMines(SaveData save, HashSet<int> placed)
        {
            this.save = save;
            this.placed = placed;
        }

        sealed class Plan
        {
            public Vector3Int Door, Right, Forward;
            public StructureBlueprint Mine, Bridge;
            public Vector3Int At(int x, int y, int z) => Door + Right * x + Vector3Int.up * y + Forward * z;
        }

        // Half-open 120 x 120 reservation around the centre, wholly inside this region.
        public static bool Candidate(int seed, int rx, int rz, out Vector2Int centre, out uint hash)
        {
            hash = Noise.Mix(Noise.SubSeed(seed, 8931) ^ Noise.Mix((uint)(rx * Side + rz)));
            centre = new Vector2Int(rx * Region + 4 + (int)((hash >> 2) % 13),
                rz * Region + 4 + (int)((hash >> 12) % 13));
            return (hash & 3) == 0;
        }

        /// <summary>May a goblin totem stand in this chunk? (DungeonLayout.Kingdoms: chunks first seen since they came.)</summary>
        internal System.Func<int, int, bool> Totems = (x, z) => false;

        public PlacedDungeon Stamp(Chunk c)
        {
            int rx = c.X / Region, rz = c.Z / Region;
            if (!Candidate(save.seed, rx, rz, out var centre, out uint h) ||
                c.X < centre.x - 3 || c.X >= centre.x + 3 || c.Z < centre.y - 3 || c.Z >= centre.y + 3) return null;
            int id = rx * Side + rz;
            if (!plans.TryGetValue(id, out var p))
            {
                if (plans.Count >= 8) plans.Clear();
                plans[id] = p = PlanMine(centre, h);
            }
            if (p == null) return null;

            int x0 = c.X * S, z0 = c.Z * S;
            bool Inside(Vector3Int v) => v.x >= x0 && v.x < x0 + S && v.z >= z0 && v.z < z0 + S;
            var site = new PlacedDungeon { Kind = StructureKind.GoblinMineshaft, Variant = p.Mine.VariantName,
                Origin = p.Door, Entrance = p.At(0, 1, -Deck) };
            bool changed = false;
            void Write(Vector3Int v, BlockType block)
            {
                if (!Inside(v)) return;
                changed = true;
                if (block == BlockType.SoftStone) block = BlockType.Stone;
                c.Blocks[Chunk.Index(v.x - x0, v.y, v.z - z0)] = (byte)block;
                if (block == BlockType.Lantern || block == BlockType.Torch) site.Lamps.Add(v);
            }

            var start = p.Mine.Markers[0].Pos;
            foreach (var m in p.Mine.Markers)
                if (m.Kind == MarkerKind.Entrance) { start = m.Pos; break; }
            Vector3Int World(Vector3Int v) => p.At(v.x - start.x, v.y - p.Mine.GroundY, v.z - start.z);
            foreach (var b in p.Mine.Blocks) Write(World(b.Pos), b.Block);
            // One goblin totem in the treasury, between the chests (Oliver, 25 Dec 2026): only where nobody has been yet.
            var totem = World(GoblinMineDesign.TotemAt);
            if (Totems(totem.x / S, totem.z / S)) Write(totem, BlockType.GoblinTotem);
            foreach (var b in p.Bridge.Blocks)
                Write(p.At(b.Pos.x - 2, b.Pos.y - p.Bridge.GroundY, -1 - b.Pos.z), b.Block);
            if (!changed) return null;
            foreach (var m in p.Mine.Markers)
            {
                var v = World(m.Pos);
                if (!Inside(v)) continue;
                if (m.Kind == MarkerKind.LootCrate) site.Crates.Add((v, m.Loot));
                if (m.Kind == MarkerKind.GoblinSpawn)
                    site.Guards.Add(new StructureMarker { Kind = m.Kind, Pos = v, Guard = m.Guard, Leash = m.Leash, Tag = m.Tag });
            }
            c.UpdateOpenSlices();
            return site;
        }

        Plan PlanMine(Vector2Int centre, uint hash)
        {
            // Reserve the entire footprint or none of it in older saves.
            bool known = false;
            for (int x = centre.x - 3; x < centre.x + 3; x++)
                for (int z = centre.y - 3; z < centre.y + 3; z++)
                    known |= placed.Contains(~(x * Side + z));
            if (!known && save.edits != null)
                foreach (long edit in save.edits)
                {
                    int key = (int)(edit / (256L * S * S * Chunk.H));
                    int x = key / Side - centre.x, z = key % Side - centre.y;
                    if (x >= -3 && x < 3 && z >= -3 && z < 3) return null;
                }

            if (gen == null)
            {
                var live = VoxelWorld.Instance;
                gen = live != null && live.Generator?.Seed == save.seed ? live.Generator : new WorldGenerator(save.seed, save);
            }
            int cx = centre.x * S, cz = centre.y * S;
            var lakes = new List<OilLake>();
            gen.Lakes.LakesNear(cx - 60, cz - 60, cx + 59, cz + 59, lakes);
            if (lakes.Count != 0) return null;
            var pools = new List<OilPool>();
            gen.Oil.PoolsNear(cx - 60, cz - 60, cx + 59, cz + 59, pools);
            var rng = new System.Random((int)hash);
            var p = new Plan();
            var centreBlock = new Vector3Int(cx, 0, cz);
            var axes = new[] { Vector3Int.forward, Vector3Int.right, Vector3Int.back, Vector3Int.left };
            for (int attempt = 0; attempt < 16; attempt++)
            {
                int turn = (attempt + (int)(hash >> 30)) % 4;
                p.Forward = axes[turn];
                p.Right = axes[(turn + 1) % 4];
                var door = centreBlock - p.Forward * rng.Next(26, 42) + p.Right * rng.Next(-14, 15);
                var lip = door - p.Forward * (Deck + 1);
                gen.StoneLayers(lip.x, lip.z, out int ht, out int sb);
                for (int y = Caves.LavaLevel + 18; y < WorldGenerator.SoftStoneBottom - 18; y += 2)
                {
                    if (!gen.Caves.RegularCaveAt(lip.x, y + 2, lip.z, ht, sb, 0) ||
                        gen.Caves.RegularCaveAt(lip.x, y - 1, lip.z, ht, sb, 0)) continue;
                    p.Door = door + Vector3Int.up * y;
                    if (!Fits(p)) continue;
                    bool oil = false;
                    foreach (var pool in pools)
                        if (pool.Top >= y - 14 && pool.Top - pool.Thickness <= y + 9) oil = true;
                    if (oil) continue;
                    p.Mine = GoblinMineDesign.Generate((int)hash);
                    p.Bridge = GoblinMineDesign.CreateOverhang((int)hash, Deck, true);
                    return p;
                }
            }
            return null;
        }

        bool Fits(Plan p)
        {
            bool Air(int x, int y, int z)
            {
                var v = p.At(x, y, z);
                gen.StoneLayers(v.x, v.z, out int ht, out int sb);
                return gen.Caves.RegularCaveExact(v.x, v.y, v.z, ht, sb);
            }
            // The outer end steps onto a natural ledge. Leave both sides open to the cavern.
            int lip = -Deck - 1;
            if (Air(0, 0, lip) || !Air(0, 1, lip) || !Air(0, 2, lip) || !Air(0, 3, lip) ||
                !Air(0, 2, lip - 1) || !Air(0, 3, lip - 1) || Air(0, 2, 4)) return false;
            for (int z = -Deck; z <= -3; z += 2)
                if (!Air(0, 2, z)) return false;
            if (!Air(0, -2, -6)) return false;
            int open = 0;
            for (int z = -9; z <= -3; z += 2)
                foreach (int side in new[] { -4, 4 })
                    if (Air(side, 1, z) && Air(side, -1, z)) open++;
            if (open < 4) return false;
            // Keep the complex mostly embedded in rock.
            int voids = 0;
            for (int x = -36; x <= 36; x += 12)
                for (int z = 6; z <= 72; z += 11)
                    if (Air(x, z % 2 == 0 ? 2 : -8, z)) voids++;
            return voids <= 15;
        }
    }
}
