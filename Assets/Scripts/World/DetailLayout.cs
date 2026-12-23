using System;

namespace Autonomia
{
    /// <summary>
    /// Which chunks get the cave details and half blocks (new on 22 Dec 2026). A world made before them stays as it was wherever somebody has been:
    /// no pillar through a cave you know, no spike over your base. The parts nobody has seen get them. Decided once, then saved and sent to friends
    /// who join (the same idea as Structures/DungeonLayout.cs).
    /// </summary>
    public sealed class DetailLayout
    {
        public const string Current = "1";
        const string Mixed = "0+1:";
        const int Side = WorldSettings.ChunksPerSide;
        readonly byte[] visited;

        public DetailLayout(SaveData save)
        {
            if (save == null || save.detailLayout == Current) return;   // new, or no save: no land to keep as it was
            if (string.IsNullOrEmpty(save.detailLayout)) save.detailLayout = Mixed + Convert.ToBase64String(DungeonLayout.Visited(save));
            if (save.detailLayout.StartsWith(Mixed, StringComparison.Ordinal))
                try { visited = Convert.FromBase64String(save.detailLayout.Substring(Mixed.Length)); } catch (FormatException) { }
            if (visited == null || visited.Length != (Side * Side + 7) / 8)   // unreadable: no details anywhere
            {
                visited = new byte[(Side * Side + 7) / 8];
                for (int i = 0; i < visited.Length; i++) visited[i] = 255;
            }
        }

        /// <summary>True where the caves stay as they were.</summary>
        public bool IsOld(int cx, int cz)
        {
            if (visited == null || (uint)cx >= Side || (uint)cz >= Side) return false;
            int i = cx * Side + cz;
            return (visited[i >> 3] & (1 << (i & 7))) != 0;
        }
    }
}
