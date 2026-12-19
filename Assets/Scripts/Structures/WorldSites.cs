using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>One candidate inside each seeded region. Even the stairway fits inside its owner chunk.</summary>
    public sealed class WorldSites
    {
        readonly SaveData data;
        readonly HashSet<int> placed, defeated;
        readonly Dictionary<int, List<Vector3Int>> guards = new Dictionary<int, List<Vector3Int>>();
        internal readonly Dictionary<int, List<Vector3Int>> Lamps = new Dictionary<int, List<Vector3Int>>();
        /// <summary>The bigger dungeons (forts, ship crashes, mineshafts, hideouts): see DungeonSites.</summary>
        public readonly DungeonSites Dungeons;
        const int S = Chunk.S;

        public WorldSites(SaveData save)
        {
            data = save;
            placed = new HashSet<int>(data.sites ??= new List<int>());
            defeated = new HashSet<int>(data.defeatedGuards ??= new List<int>());
            Dungeons = new DungeonSites(save, this);
        }

        static uint Candidate(int seed, int x, int z, int span, uint layer)
        {
            uint h = Noise.Mix(Noise.SubSeed(seed, layer) ^ Noise.Mix((uint)(x / span * 1000 + z / span)));
            int width = span - 4;
            if (x % span != 2 + h % width || z % span != 2 + (h >> 8) % width) return 0;
            return h;
        }

        static uint OriginalSeed(int seed, int x, int z, out bool buried)
        {
            uint h = Candidate(seed, x, z, 11, 681);
            buried = h != 0;
            if (buried) return h;
            h = Candidate(seed, x, z, 7, 682);
            if (h == 0) return 0;
            // Keep hut and dungeon encounter radii separate regardless of chunk load order.
            for (int dx = -3; dx <= 3; dx++)
            for (int dz = -3; dz <= 3; dz++)
                if (Candidate(seed, x + dx, z + dz, 11, 681) != 0) return 0;
            return h;
        }

        // Thin the existing candidates, retaining their exact positions, layouts and guard IDs.
        // Compare only seeded neighbours, never the order in which chunks were visited.
        const int HutGap = 9, DungeonGap = 14, MixedGap = 7;

        static uint Rank(uint h) => Noise.Mix(h ^ 0x791b032du);

        public static uint SiteSeed(int seed, int x, int z, out bool buried)
        {
            uint h = OriginalSeed(seed,x,z,out buried);
            if (h == 0) return 0;
            uint rank = Rank(h);
            if (rank > uint.MaxValue / 3) return 0;
            int gap = buried ? DungeonGap : HutGap;
            for (int dx = 1-gap; dx < gap; dx++)
            for (int dz = 1-gap; dz < gap; dz++)
            {
                if (dx == 0 && dz == 0) continue;
                int nx = x+dx, nz = z+dz;
                if ((uint)nx >= WorldSettings.ChunksPerSide || (uint)nz >= WorldSettings.ChunksPerSide) continue;
                uint other = OriginalSeed(seed,nx,nz,out bool below);
                if (other == 0 || below != buried && Mathf.Max(Mathf.Abs(dx),Mathf.Abs(dz)) >= MixedGap) continue;
                uint priority = Rank(other);
                if (priority < rank || priority == rank && (dx < 0 || dx == 0 && dz < 0)) return 0;
            }
            return h;
        }

        bool NearSavedSite(int x, int z, bool buried)
        {
            int gap = buried ? DungeonGap : HutGap;
            for (int dx = 1-gap; dx < gap; dx++)
            for (int dz = 1-gap; dz < gap; dz++)
            {
                int nx = x+dx, nz = z+dz;
                if ((uint)nx >= WorldSettings.ChunksPerSide || (uint)nz >= WorldSettings.ChunksPerSide ||
                    !placed.Contains(nx * WorldSettings.ChunksPerSide + nz)) continue;
                OriginalSeed(data.seed,nx,nz,out bool below);
                if (below == buried || Mathf.Max(Mathf.Abs(dx),Mathf.Abs(dz)) < MixedGap) return true;
            }
            return false;
        }

        public void Unload(int key) { guards.Remove(key); Lamps.Remove(key); Dungeons.Unload(key); }

        // Only use untouched generated terrain. Player edits are always applied afterwards.
        public void Stamp(Chunk c, int key, bool edited)
        {
            bool known = placed.Contains(key);
            if (!known && Dungeons.Stamp(c, key, edited)) return;
            if (edited && !known) return;
            bool buried;
            uint h = known ? OriginalSeed(data.seed,c.X,c.Z,out buried) : SiteSeed(data.seed,c.X,c.Z,out buried);
            if (h == 0 || !known && NearSavedSite(c.X,c.Z,buried)) return;
            int mid = WorldSettings.ChunksPerSide / 2;
            if (Mathf.Abs(c.X - mid) <= 2 && Mathf.Abs(c.Z - mid) <= 2) return;
            bool prison = buried && (h & 0x10000) != 0;
            var kind = !buried ? StructureKind.GoblinHut : prison ? StructureKind.GoblinPrison : StructureKind.GoblinBunker;
            var bp = StructureCatalog.Generate(kind, unchecked((int)h)).Rotated(prison ? 3 : buried ? 0 : (int)(h >> 30));
            int ox = (S - bp.Size.x) / 2, oz = 6;
            int surface = c.GroundAt(10, oz);
            if (surface + 9 >= Chunk.H) return;
            int floor = buried ? surface - 6 : surface;

            BlockType At(int x, int y, int z) => (BlockType)c.Blocks[Chunk.Index(x, y, z)];
            void Set(int x, int y, int z, BlockType t) => c.Blocks[Chunk.Index(x, y, z)] = (byte)t;

            // Dry, supported ground with room for a door or stairs. Reject trees, water and open caves.
            for (int z = buried ? 0 : oz - 1; z <= oz + bp.Size.z; z++)
            for (int x = ox - 1; x <= ox + bp.Size.x; x++)
            {
                if (z < oz && buried && x != 9 && x != 10) continue;
                int ground = c.GroundAt(x, z);
                if (Mathf.Abs(ground - surface) > 1 || At(x, ground, z) != BlockType.Grass) return;
                for (int y = floor - 1; y < ground; y++)
                    if (!BlockInfo.IsSolid(At(x, y, z))) return;
                if (buried && z > oz) continue;
                for (int y = ground + 1; y <= ground + 7; y++)
                    if (At(x, y, z) != BlockType.Air && !BlockInfo.IsPebble(At(x, y, z)) && !BlockInfo.IsPlant(At(x, y, z))) return;   // tall grass and flowers are fine
            }

            var origin = new Vector3Int(c.X * S + ox, floor, c.Z * S + oz);
            var lamps = new List<Vector3Int>();
            var markers = new List<Vector3Int>();
            bool first = placed.Add(key);
            if (first) data.sites.Add(key);
            var machines = Machines.Instance;
            // Tin and cobaltine are strip-mining ores: the site (and its stairs) may not open a vein to the air or cut one.
            OreGenerator.ClearStripOre(c, ox - 1, floor - 1, 0, ox + bp.Size.x, Mathf.Max(floor + bp.Size.y, surface + 3), oz + bp.Size.z);
            for (int z = 0; z <= oz + bp.Size.z && z < S; z++)          // no tall grass or flowers left standing inside
                for (int x = Mathf.Max(0, ox - 1); x <= ox + bp.Size.x && x < S; x++)
                    for (int y = c.GroundAt(x, z) + 1; y <= c.GroundAt(x, z) + 7 && y < Chunk.H; y++)
                        if (BlockInfo.IsPlant(At(x, y, z))) Set(x, y, z, BlockType.Air);
            foreach (var block in bp.Blocks)
            {
                var p = block.Pos;
                var type = block.Block;
                if (type == BlockType.Torch) lamps.Add(origin + p);
                if (buried && (type == BlockType.SoftStone || type == BlockType.Stone)) type = BlockType.RuinBrick;
                // Seal the blueprint's vertical hatch. The stairs enter through the front wall.
                if (buried && p.y == 4 && type == BlockType.Air) type = BlockType.RuinBrick;
                Set(ox + p.x, floor + p.y, oz + p.z, type);
            }
            bool bonus = buried;
            foreach (var m in bp.Markers)
            {
                if (m.Kind == MarkerKind.GoblinSpawn) markers.Add(origin + m.Pos);
                if (first && m.Kind == MarkerKind.LootCrate)
                {
                    var loot = m.Loot;
                    if (bonus && loot.Length < 9)
                    {
                        System.Array.Resize(ref loot, loot.Length + 1);
                        loot[loot.Length-1] = ItemStack.Of(ItemId.IronPlate, prison ? 4 : 3);
                        bonus = false;
                    }
                    machines.SeedCrate(origin + m.Pos, loot);
                }
            }
            if (buried)
            {
                // Prison corridor faces south after rotation. Leave three blocks of headroom on every step.
                for (int x = 9; x <= 10; x++)
                for (int z = 0; z <= oz; z++)
                {
                    int y = surface - z;
                    Set(x, y, z, BlockType.RuinBrick);
                    for (int j = y + 1; j <= (z == oz ? y + 3 : surface + 2); j++) Set(x, j, z, BlockType.Air);
                }
                if (prison)
                {
                    markers.Add(origin + new Vector3Int(5, 1, 3));
                    markers.Add(origin + new Vector3Int(5, 1, 9));
                }
            }
            else
            {
                for (int z = oz - 1; z <= oz + bp.Size.z; z++)
                for (int x = ox - 1; x <= ox + bp.Size.x; x++)
                {
                    if (x >= ox && x < ox + bp.Size.x && z >= oz && z < oz + bp.Size.z) continue;
                    Set(x, surface, z, BlockType.Grass);
                    Set(x, surface + 1, z, BlockType.Air);
                    Set(x, surface + 2, z, BlockType.Air);
                }
                if ((h & 0x20000) != 0)
                {
                    Set(ox + 3, floor + 1, oz + 5, BlockType.Crate);
                    if (first) machines.SeedCrate(origin + new Vector3Int(3, 1, 5),
                        GoblinLoot.Roll(new System.Random((int)h), 2, false));
                }
            }
            guards[key] = markers;
            Lamps[key] = lamps;
            c.MaxY = Mathf.Max(c.MaxY, floor + bp.Size.y - 1);
            c.UpdateOpenSlices();
        }

        public bool Encounter(VoxelWorld world, Vector3 player)
        {
            bool near = false;
            foreach (var site in guards)
            for (int i = 0; i < site.Value.Count; i++)
            {
                var p = site.Value[i];
                var feet = (Vector3)p + new Vector3(0.5f, 0.01f, 0.5f);
                float distance = (feet - player).sqrMagnitude;
                if (distance > 30 * 30) continue;
                near = true;
                int id = site.Key * 4 + i;
                if (distance < 9 * 9 || defeated.Contains(id) || Goblin.All.Count >= 6) continue;
                bool alive = false;
                foreach (var g in Goblin.All) if (g != null && g.GuardId == id) { alive = true; break; }
                if (alive || world.GetBlock(p.x, p.y, p.z) != BlockType.Air ||
                    world.GetBlock(p.x, p.y + 1, p.z) != BlockType.Air ||
                    !BlockInfo.IsSolid(world.GetBlock(p.x, p.y - 1, p.z))) continue;
                var guard = Goblin.Spawn(i == 0 ? GoblinKind.Warrior : GoblinKind.Crossbowman, feet);
                guard.GuardId = id;
                guard.Post = feet;
                guard.OnDefeat = () => { if (defeated.Add(id)) data.defeatedGuards.Add(id); };
            }
            return Dungeons.Encounter(world, player) | near;
        }
    }
}
