using System;

namespace Autonomia
{
    /// <summary>
    /// Which dungeon rules a chunk follows. Since 22 Dec 2026 there are more mines and hideouts and there are wooden walkways in the big caves.
    /// A world made before that keeps what it had wherever somebody has been (terrain is worked out again every time a world opens, so a new
    /// rule there would build a mine through a cave you know); the parts nobody has seen follow the new rules. Decided once, then saved.
    /// </summary>
    public sealed class DungeonLayout
    {
        public const string Current = "2";
        const string Mixed = "1+2:";
        const int Side = WorldSettings.ChunksPerSide, S = Chunk.S, Cell = 8, MapSide = WorldSettings.SizeBlocks / Cell;
        /// <summary>Chunks round a place a friend was last seen that count as visited (only the host's map is saved).</summary>
        const int FriendReach = 12;
        readonly byte[] visited;

        public DungeonLayout(SaveData save)
        {
            if (save == null || save.dungeonLayout == Current) return;
            if (string.IsNullOrEmpty(save.dungeonLayout)) save.dungeonLayout = Mixed + Convert.ToBase64String(Visited(save));
            if (save.dungeonLayout.StartsWith(Mixed, StringComparison.Ordinal))
                try { visited = Convert.FromBase64String(save.dungeonLayout.Substring(Mixed.Length)); } catch (FormatException) { }
            if (visited == null || visited.Length != (Side * Side + 7) / 8)   // unreadable: the old rules everywhere
            {
                visited = new byte[(Side * Side + 7) / 8];
                for (int i = 0; i < visited.Length; i++) visited[i] = 255;
            }
        }

        /// <summary>True where the old, rarer dungeons stay.</summary>
        public bool IsOld(int cx, int cz)
        {
            if (visited == null || (uint)cx >= Side || (uint)cz >= Side) return false;
            int i = cx * Side + cz;
            return (visited[i >> 3] & (1 << (i & 7))) != 0;
        }

        /// <summary>One bit for every chunk somebody has seen or changed, from the map, the edits and where the players are.</summary>
        internal static byte[] Visited(SaveData save)
        {
            var mask = new byte[(Side * Side + 7) / 8];
            void Keep(int cx, int cz)
            {
                if ((uint)cx >= Side || (uint)cz >= Side) return;
                int i = cx * Side + cz;
                mask[i >> 3] |= (byte)(1 << (i & 7));
            }
            void Round(float x, float z, int reach)
            {
                int cx = (int)x / S, cz = (int)z / S;
                for (int a = -reach; a <= reach; a++) for (int b = -reach; b <= reach; b++) Keep(cx + a, cz + b);
            }
            byte[] map = null;
            if (!string.IsNullOrEmpty(save.mapSeen)) try { map = Convert.FromBase64String(save.mapSeen); } catch (FormatException) { }
            if (map != null && map.Length == (MapSide * MapSide + 7) / 8)
                for (int i = 0; i < MapSide * MapSide; i++)
                {
                    if ((map[i >> 3] & (1 << (i & 7))) == 0) continue;
                    int x = i % MapSide * Cell, z = i / MapSide * Cell;
                    for (int cx = x / S; cx <= (x + Cell - 1) / S; cx++)
                        for (int cz = z / S; cz <= (z + Cell - 1) / S; cz++) Keep(cx, cz);
                }
            else if (save.hasPlayer) Round(WorldSettings.SizeBlocks / 2, WorldSettings.SizeBlocks / 2, 40);   // no map to go by: a wide ring round the spawn
            if (save.edits != null)
                foreach (long edit in save.edits)
                {
                    long key = edit / 256 / (S * S * Chunk.H);
                    if (edit >= 0 && key < Side * Side) Round(key / Side * S, key % Side * S, 1);
                }
            if (save.hasPlayer) Round(save.x, save.z, 3);
            if (save.players != null) foreach (var p in save.players) Round(p.x, p.z, FriendReach);
            return mask;
        }
    }
}
