using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The bigger dungeons in a live world: goblin forts, ship crashes, mineshafts and hideouts.
    /// DungeonPlacer decides where they go and stamps their blocks; this class remembers which ones the
    /// save has seen (their crates are filled only the first time), spawns their guards when you come near
    /// (each guard once: a killed one stays dead) and lets the caged chickens out.
    /// Owned by WorldSites, which hands it every new chunk that isn't one of its own goblin sites.
    /// </summary>
    public sealed class DungeonSites
    {
        readonly SaveData data;
        readonly WorldSites owner;
        readonly HashSet<int> placed, defeated;
        readonly Dictionary<int, PlacedDungeon> active = new Dictionary<int, PlacedDungeon>();
        readonly HashSet<int> chickensOut = new HashSet<int>();

        /// <summary>Guard ids for dungeons start here, far above the older sites' ids (chunk key x 4 + n).</summary>
        const int GuardIdBase = 0x10000000;

        public DungeonSites(SaveData save, WorldSites sites)
        {
            data = save;
            owner = sites;
            placed = new HashSet<int>(data.dungeonSites ??= new List<int>());
            defeated = new HashSet<int>(data.defeatedGuards ??= new List<int>());
        }

        /// <summary>Stamps this chunk's dungeon, if it has one. Only untouched chunks, or ones the save already knows.</summary>
        public bool Stamp(Chunk c, int key, bool edited)
        {
            bool known = placed.Contains(key);
            if (edited && !known) return false;
            if (!DungeonPlacer.Pick(data.seed, c.X, c.Z, out var pick)) return false;
            if (!DungeonPlacer.TryStamp(c, DungeonPlacer.Blueprint(pick), out var site)) return false;
            if (placed.Add(key))
            {
                data.dungeonSites.Add(key);
                var machines = Machines.Instance;
                if (machines != null) foreach (var (pos, loot) in site.Crates) machines.SeedCrate(pos, loot);
            }
            active[key] = site;
            owner.Lamps[key] = site.Lamps;
            return true;
        }

        public void Unload(int key) => active.Remove(key);

        /// <summary>Where the loaded dungeons are (for the map or debugging).</summary>
        public IEnumerable<PlacedDungeon> Loaded => active.Values;

        /// <summary>Spawns guards and chickens near the player. True if a dungeon with guards is within range.</summary>
        public bool Encounter(VoxelWorld world, Vector3 player)
        {
            bool near = false;
            float range = DungeonSettings.GuardRange, min = DungeonSettings.SpawnMinDistance;
            foreach (var kv in active)
            {
                var site = kv.Value;
                for (int i = 0; i < site.Guards.Count; i++)
                {
                    var g = site.Guards[i];
                    var p = g.Pos;
                    var feet = (Vector3)p + new Vector3(0.5f, 0.01f, 0.5f);
                    float distance = (feet - player).sqrMagnitude;
                    if (distance > range * range) continue;
                    near = true;
                    int id = GuardIdBase + kv.Key * 16 + i;
                    if (distance < min * min || defeated.Contains(id) || Goblin.All.Count >= DungeonSettings.MaxGuards) continue;
                    bool alive = false;
                    foreach (var other in Goblin.All) if (other != null && other.GuardId == id) { alive = true; break; }
                    if (alive || world.GetBlock(p.x, p.y, p.z) != BlockType.Air ||
                        world.GetBlock(p.x, p.y + 1, p.z) != BlockType.Air ||
                        !BlockInfo.IsSolid(world.GetBlock(p.x, p.y - 1, p.z))) continue;
                    var guard = Goblin.Spawn(g.Guard, feet);
                    guard.GuardId = id;
                    guard.Post = feet;
                    guard.Leash = g.Leash;
                    guard.OnDefeat = () => { if (defeated.Add(id)) data.defeatedGuards.Add(id); };
                }

                if (site.Chickens.Count > 0 && !chickensOut.Contains(kv.Key))
                {
                    var first = (Vector3)site.Chickens[0];
                    float cr = DungeonSettings.ChickenRange;
                    if ((first - player).sqrMagnitude <= cr * cr)
                    {
                        chickensOut.Add(kv.Key);
                        for (int i = 0; i < site.Chickens.Count; i++)
                        {
                            var chicken = Chicken.Spawn((Vector3)site.Chickens[i] + new Vector3(0.5f, 0f, 0.5f), kv.Key * 8 + i + 1);
                            chicken.wanderRadius = 0.5f;   // it's in a cage
                        }
                    }
                }
            }
            return near;
        }
    }
}
