using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The bigger dungeons in a live world: goblin forts, ship crashes, mineshafts and hideouts.
    /// DungeonPlacer decides where they go and stamps their blocks; this class remembers which ones the
    /// save has seen, registers the guards with WorldSites and lets the caged chickens out.
    /// Owned by WorldSites, which hands it every new chunk that isn't one of its own goblin sites.
    /// </summary>
    public sealed class DungeonSites
    {
        readonly SaveData data;
        readonly WorldSites owner;
        readonly HashSet<int> placed;
        readonly Dictionary<int, PlacedDungeon> active = new Dictionary<int, PlacedDungeon>();
        readonly HashSet<int> chickensOut = new HashSet<int>();

        readonly TierTwoMines mines;
        readonly DungeonLayout layout;
        public DungeonLayout Layout => layout;
        public readonly CaveWalkways Walkways;
        public readonly MazeDungeons Mazes;
        /// <summary>A chunk can hold a part of a maze in each tier, besides its other dungeons: those are numbered this much higher.</summary>
        public const int MazeKeys = WorldSettings.ChunksPerSide * WorldSettings.ChunksPerSide;
        public DungeonSites(SaveData save, WorldSites sites)
        {
            data = save;
            owner = sites;
            placed = new HashSet<int>(data.dungeonSites ??= new List<int>());
            mines = new TierTwoMines(data, placed);
            layout = new DungeonLayout(data);
            Walkways = new CaveWalkways(data, layout);
            Mazes = new MazeDungeons(data, layout, Walkways);
        }

        /// <summary>Stamps this chunk's dungeon, if it has one. Only untouched chunks, or ones the save already knows.</summary>
        public bool Stamp(Chunk c, int key, bool edited)
        {
            bool known = placed.Contains(key);
            if (edited && !known) return false;
            if (!DungeonPlacer.Pick(data.seed, c.X, c.Z, out var pick, !layout.IsOld(c.X, c.Z))) return false;
            var bp = DungeonPlacer.Blueprint(pick);
            if (!DungeonPlacer.TryStamp(c, bp, out var site)) return false;
            owner.Guards.Register(key, site.Kind, new BoundsInt(site.Origin, bp.Size), site.Guards, true);
            Register(key, site);
            return true;
        }

        // A mine can share a column with an older surface or soft-stone site.
        internal void StampMine(Chunk c, int key)
        {
            var site = mines.Stamp(c) ?? Walkways.Stamp(c);
            if (site != null)
            {
                owner.Guards.Register(~key, site.Kind, new BoundsInt(c.X * Chunk.S, site.Origin.y - 6, c.Z * Chunk.S, Chunk.S, 16, Chunk.S), site.Guards, true);
                Register(~key, site);
            }
            for (int tier = 1; tier <= 2; tier++)
            {
                var maze = Mazes.Stamp(c, tier == 2, out var room);
                if (maze == null) continue;
                owner.Guards.Register(key + tier * MazeKeys, maze.Kind, room, maze.Guards, true);
                Register(key + tier * MazeKeys, maze);
            }
        }

        void Register(int key, PlacedDungeon site)
        {
            if (placed.Add(key))
            {
                data.dungeonSites.Add(key);
                var machines = Machines.Instance;
                if (machines != null) foreach (var (pos, loot) in site.Crates) machines.SeedCrate(pos, loot);
            }
            active[key] = site;
            int chunk = key < 0 ? ~key : key % MazeKeys;
            if (chunk != key && owner.Lamps.TryGetValue(chunk, out var lamps)) lamps.AddRange(site.Lamps);
            else owner.Lamps[chunk] = site.Lamps;
        }

        public void Unload(int key)
        {
            active.Remove(key);
            active.Remove(~key);
            active.Remove(key + MazeKeys);
            active.Remove(key + 2 * MazeKeys);
        }

        /// <summary>Where the loaded dungeons are (for the map or debugging).</summary>
        public IEnumerable<PlacedDungeon> Loaded => active.Values;

        public void ReleaseChickens(Vector3 player)
        {
            foreach (var kv in active)
            {
                var site = kv.Value;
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
        }
    }
}
