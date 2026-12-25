using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    // Bit i is the original post i in the seeded blueprint. Zero is permanent, even after settings change.
    [System.Serializable]
    public sealed class GuardRoster
    {
        public int key, living;
    }

    /// <summary>One crew per structure chunk. Only the host creates guards. Unloading releases
    /// the scene objects, never the saved crew. The old guard IDs still identify individual kills.</summary>
    public sealed class SiteGuards
    {
        sealed class Site
        {
            public BoundsInt Room, Stairs;
            public List<StructureMarker> Posts;
            public int FirstId;
            public bool Dungeon;
            public readonly List<Goblin> Actors = new List<Goblin>();
            public bool Contains(Vector3Int p) => Room.Contains(p) || Stairs.Contains(p);
        }

        readonly SaveData data;
        readonly HashSet<int> defeated;
        readonly Dictionary<int, GuardRoster> rosters = new Dictionary<int, GuardRoster>();
        readonly Dictionary<int, Site> loaded = new Dictionary<int, Site>();
        readonly List<int> pending = new List<int>();

        public SiteGuards(SaveData save)
        {
            data = save;
            defeated = new HashSet<int>(save.defeatedGuards ??= new List<int>());
            save.guardRosters ??= new List<GuardRoster>();
            foreach (var r in save.guardRosters) rosters[r.key] = r;
        }

        public bool Cleared(int key) => rosters.TryGetValue(key, out var r) && r.living == 0;

        public void Receive(int key, int living)
        {
            if (!rosters.TryGetValue(key, out var r))
            {
                rosters[key] = r = new GuardRoster { key = key };
                data.guardRosters.Add(r);
            }
            r.living = living;
        }

        internal void Register(int key, StructureKind kind, BoundsInt room, List<StructureMarker> posts,
                               bool dungeon, BoundsInt stairs = default)
        {
            int first = key < 0 ? 0x30000000 + (~key) * 32 : dungeon ? 0x10000000 + key * 16 : key * 4;
            loaded.Add(key, new Site { Room = room, Stairs = stairs, Posts = posts, FirstId = first, Dungeon = dungeon });
            if (Net.IsClient) return;
            if (!rosters.ContainsKey(key))
            {
                int count = key < 0 ? posts.Count : Mathf.Clamp(DungeonSettings.GuardCount(kind), 0, posts.Count);
                int living = 0;
                for (int i = 0; i < count; i++)
                    if (!defeated.Contains(first + i)) living |= 1 << i;
                Receive(key, living);
                NetServer.Instance?.SendGuards(key, living);
            }
            if (!Cleared(key)) pending.Add(key);
        }

        internal void Unload(int key)
        {
            if (!loaded.Remove(key, out var site)) return;
            pending.Remove(key);
            foreach (var g in site.Actors)
                if (g != null) { g.gameObject.SetActive(false); Object.Destroy(g.gameObject); }
        }

        static Vector3 Feet(Vector3Int p) => p + new Vector3(0.5f, 0.01f, 0.5f);

        public bool NearPost(Vector3 player)
        {
            foreach (var s in loaded.Values)
            {
                float range = s.Dungeon ? DungeonSettings.GuardRange : DungeonSettings.SiteRange;
                foreach (var post in s.Posts)
                    if ((Feet(post.Pos) - player).sqrMagnitude <= range * range) return true;
            }
            return false;
        }

        public bool Inside(Vector3Int p)
        {
            int key = p.x / Chunk.S * WorldSettings.ChunksPerSide + p.z / Chunk.S;
            return (loaded.TryGetValue(key, out var s) && s.Contains(p)) || (loaded.TryGetValue(~key, out var mine) && mine.Contains(p)) ||
                (loaded.TryGetValue(key + DungeonSites.MazeKeys, out var maze) && maze.Contains(p)) || (loaded.TryGetValue(key + 2 * DungeonSites.MazeKeys, out maze) && maze.Contains(p)) ||
                (loaded.TryGetValue(key + DungeonSites.FortressKeys, out maze) && maze.Contains(p));
        }

        public bool BlocksAmbient(Vector3 feet, List<WorldPlayer> players)
        {
            if (Inside(Vector3Int.FloorToInt(feet))) return true;
            // Another player's camp or night encounter may target the doorway.
            foreach (var who in players)
                if (Inside(Vector3Int.FloorToInt(who.Feet)) &&
                    Vector3.Distance(feet, who.Feet) < DungeonSettings.SpawnMinDistance) return true;
            return false;
        }

        // Finish generation once edits and player positions are available. No time, chance, proximity
        // trigger or shared mob cap. On a load inside a site, defer the crew until everyone is clear.
        public void FinishGeneration(VoxelWorld world, List<WorldPlayer> players)
        {
            if (Net.IsClient) return;
            for (int n = pending.Count - 1; n >= 0; n--)
            {
                int key = pending[n];
                var s = loaded[key];
                var r = rosters[key];
                bool safe = true;
                foreach (var who in players)
                    if (s.Contains(Vector3Int.FloorToInt(who.Feet))) { safe = false; break; }
                if (!safe) continue;
                for (int i = 0; i < s.Posts.Count; i++)
                    if ((r.living & (1 << i)) != 0 && WorldPlayers.Nearest(players, Feet(s.Posts[i].Pos)) < DungeonSettings.SpawnMinDistance)
                    { safe = false; break; }
                if (!safe) continue;
                pending.RemoveAt(n);
                for (int i = 0; i < s.Posts.Count; i++)
                {
                    int bit = 1 << i, id = s.FirstId + i;
                    if ((r.living & bit) == 0) continue;
                    var post = s.Posts[i];
                    var p = post.Pos;
                    // Player builds can cover a post. Never pop a guard into a newly opened room mid-visit.
                    if (!world.TryGetBlock(p.x, p.y, p.z, out var floorSpace) || floorSpace != BlockType.Air ||
                        !world.TryGetBlock(p.x, p.y + 1, p.z, out var head) || head != BlockType.Air ||
                        !world.TryGetBlock(p.x, p.y - 1, p.z, out var floor) || !BlockInfo.IsSolid(floor)) continue;
                    // Crossbows are rare (Oliver, 23 Dec 2026): three in four of the crossbow posts in the older dungeons hold a bow. The mazes choose for themselves.
                    var kind = post.Guard;
                    if (kind == GoblinKind.Crossbowman && key < DungeonSites.MazeKeys && Noise.Mix((uint)id) % 4 != 0) kind = GoblinKind.Bowman;
                    var g = Goblin.Spawn(kind, Feet(p));
                    s.Actors.Add(g);
                    g.GuardId = id;
                    g.Post = Feet(p);
                    g.Leash = post.Leash;
                    g.Buried = key < 0 || key >= DungeonSites.MazeKeys && key < DungeonSites.FortressKeys;   // deep in the rock: nobody sees it from far away
                    g.OnDefeat = () =>
                    {
                        if ((r.living & bit) == 0) return;
                        r.living &= ~bit;
                        if (defeated.Add(id)) data.defeatedGuards.Add(id);
                        NetServer.Instance?.SendGuards(r.key, r.living);
                    };
                }
            }
        }
    }
}
