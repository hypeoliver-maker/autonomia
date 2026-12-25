using System;
using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Which dungeon rules a chunk follows. Terrain is worked out again every time a world opens, so a new rule in a place somebody knows would
    /// build a mine through it: every time the rules change, what was seen of an older world by then keeps the old ones, for good.
    ///  1: the first dungeons.
    ///  2 (22 Dec 2026): more mines and hideouts, and wooden walkways in the big caves.
    ///  3 (23 Dec 2026): goblin mazes behind mines and walkways (MazeDungeons.cs); a walkway no longer ends in a short blind tunnel.
    ///  4 (25 Dec 2026): the big goblin fortress in place of the small forts, and the fallen dwarf kingdom (Kingdom/BigSites.cs).
    /// Saved as "4", or "4|chunks that stay at 1|chunks that stay at 1 or 2|chunks that stay at 1, 2 or 3" (base 64; empty = none, "=" = the
    /// same as the one before).
    /// </summary>
    public sealed class DungeonLayout
    {
        public const string Current = "4";
        const string Second = "2", FirstAndSecond = "1+2:", Third = "3", Mixed = "4|";
        const int Side = WorldSettings.ChunksPerSide, S = Chunk.S, Cell = 8, MapSide = WorldSettings.SizeBlocks / Cell;
        /// <summary>Chunks round a place a friend was last seen that count as visited (only the host's map is saved).</summary>
        const int FriendReach = 12;
        readonly byte[] first, second, third;   // chunks that keep the rules of 1; of 1 or 2; of 1, 2 or 3

        public DungeonLayout(SaveData save)
        {
            if (save == null || save.dungeonLayout == Current) return;
            string old = save.dungeonLayout;
            if (string.IsNullOrEmpty(old)) save.dungeonLayout = Mixed + Convert.ToBase64String(Visited(save)) + "|=|=";
            else if (old == Second) save.dungeonLayout = Mixed + "|" + Convert.ToBase64String(Visited(save)) + "|=";
            else if (old.StartsWith(FirstAndSecond, StringComparison.Ordinal))
                save.dungeonLayout = Mixed + old.Substring(FirstAndSecond.Length) + "|" + Convert.ToBase64String(Visited(save)) + "|=";
            else if (old == Third) save.dungeonLayout = Mixed + "||" + Convert.ToBase64String(Visited(save));
            else if (old.StartsWith(Third + "|", StringComparison.Ordinal)) save.dungeonLayout = Mixed + old.Substring(2) + "|" + Convert.ToBase64String(Visited(save));
            var parts = save.dungeonLayout.Split('|');
            if (parts.Length != 4 || parts[0] != Current) { first = second = third = Everywhere(); return; }   // unreadable: the old rules everywhere
            first = Read(parts[1]);
            second = parts[2] == "=" ? first : Read(parts[2]);
            third = parts[3] == "=" ? second : Read(parts[3]);
        }

        static byte[] Read(string text)
        {
            if (text.Length == 0) return null;
            try { var mask = Convert.FromBase64String(text); if (mask.Length == (Side * Side + 7) / 8) return mask; } catch (FormatException) { }
            return Everywhere();
        }

        static byte[] Everywhere()
        {
            var all = new byte[(Side * Side + 7) / 8];
            for (int i = 0; i < all.Length; i++) all[i] = 255;
            return all;
        }

        static bool Has(byte[] mask, int cx, int cz)
        {
            if (mask == null || (uint)cx >= Side || (uint)cz >= Side) return false;
            int i = cx * Side + cz;
            return (mask[i >> 3] & (1 << (i & 7))) != 0;
        }

        /// <summary>True where the first, rarer dungeons stay.</summary>
        public bool IsOld(int cx, int cz) => Has(first, cx, cz);

        /// <summary>True where the rules of 3 hold: mazes, and no blind tunnels.</summary>
        public bool Mazes(int cx, int cz) => !Has(first, cx, cz) && !Has(second, cx, cz);

        /// <summary>True where the newest rules hold: the big fortress and the dwarf kingdom, and no small forts any more.</summary>
        public bool Kingdoms(int cx, int cz) => Mazes(cx, cz) && !Has(third, cx, cz);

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
