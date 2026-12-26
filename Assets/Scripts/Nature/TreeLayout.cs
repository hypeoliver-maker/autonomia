using System;

namespace Autonomia
{
    /// <summary>
    /// Where the tree kinds of 26 Dec 2026 stand (more oaks, small rubber trees with leaves of their own). Terrain is worked out again every time a
    /// world opens, so a wood somebody knows keeps its old trees for good: a felled one would otherwise come back in another shape. Decided once,
    /// then saved and sent to friends who join (the same idea as GroundLayout.cs). Saplings always grow the new kinds.
    /// </summary>
    public sealed class TreeLayout
    {
        public const string Current = "1";
        const string Mixed = "0+1:";
        const int Side = WorldSettings.ChunksPerSide, S = Chunk.S;
        readonly byte[] seen;     // null: new everywhere
        readonly bool all;        // unreadable: the old ones everywhere

        public TreeLayout(SaveData save)
        {
            if (save == null || save.treeLayout == Current) return;
            if (string.IsNullOrEmpty(save.treeLayout)) save.treeLayout = Mixed + Convert.ToBase64String(DungeonLayout.Visited(save));
            if (save.treeLayout.StartsWith(Mixed, StringComparison.Ordinal))
                try { seen = Convert.FromBase64String(save.treeLayout.Substring(Mixed.Length)); } catch (FormatException) { }
            all = seen == null || seen.Length != (Side * Side + 7) / 8;
        }

        /// <summary>True if nobody had seen any chunk that a tree with its foot here can reach into.</summary>
        public bool New(int x, int z)
        {
            if (all) return false;
            if (seen == null) return true;
            const int R = TreePlacer.Margin;
            for (int cx = Math.Max(0, x - R) / S; cx <= Math.Min(Side - 1, (x + R) / S); cx++)
                for (int cz = Math.Max(0, z - R) / S; cz <= Math.Min(Side - 1, (z + R) / S); cz++)
                {
                    int i = cx * Side + cz;
                    if ((seen[i >> 3] & (1 << (i & 7))) != 0) return false;
                }
            return true;
        }
    }
}
