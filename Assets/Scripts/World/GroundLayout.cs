using System;

namespace Autonomia
{
    /// <summary>
    /// Where the new ground of 24 Dec 2026 may come: the flat stonelands with their lava lakes, the big open oil lakes of tier 2 and the water lakes
    /// of tier 1. Terrain is worked out again every time a world opens, so land somebody has seen by then keeps its old shape for good, with a wide
    /// margin round it. Decided once, then saved and sent to friends who join (the same idea as DetailLayout.cs).
    /// </summary>
    public sealed class GroundLayout
    {
        public const string Current = "1";
        const string Mixed = "0+1:";
        const int Side = WorldSettings.ChunksPerSide, S = Chunk.S;
        /// <summary>Blocks round a changed place that must be unseen too: a mine or maze nearby looks this far for lakes before it settles.</summary>
        public const int Margin = 200;
        readonly int[] sum;   // how many seen chunks lie in [0, x) x [0, z)

        public GroundLayout(SaveData save)
        {
            if (save == null || save.groundLayout == Current) return;
            if (string.IsNullOrEmpty(save.groundLayout)) save.groundLayout = Mixed + Convert.ToBase64String(DungeonLayout.Visited(save));
            byte[] seen = null;
            if (save.groundLayout.StartsWith(Mixed, StringComparison.Ordinal))
                try { seen = Convert.FromBase64String(save.groundLayout.Substring(Mixed.Length)); } catch (FormatException) { }
            bool all = seen == null || seen.Length != (Side * Side + 7) / 8;   // unreadable: nothing changes anywhere
            sum = new int[(Side + 1) * (Side + 1)];
            for (int x = 0; x < Side; x++)
                for (int z = 0; z < Side; z++)
                {
                    int i = x * Side + z;
                    int here = all || (seen[i >> 3] & (1 << (i & 7))) != 0 ? 1 : 0;
                    sum[(x + 1) * (Side + 1) + z + 1] = here + sum[x * (Side + 1) + z + 1] + sum[(x + 1) * (Side + 1) + z] - sum[x * (Side + 1) + z];
                }
        }

        static int Clamp(int v) => v < 0 ? 0 : v > Side ? Side : v;

        /// <summary>True if nobody had seen anything of this box of blocks, nor of the margin round it.</summary>
        public bool New(float x0, float z0, float x1, float z1)
        {
            if (sum == null) return true;
            int a = Clamp((int)Math.Floor((x0 - Margin) / S)), b = Clamp((int)Math.Floor((x1 + Margin) / S) + 1);
            int c = Clamp((int)Math.Floor((z0 - Margin) / S)), d = Clamp((int)Math.Floor((z1 + Margin) / S) + 1);
            if (a >= b || c >= d) return true;
            return sum[b * (Side + 1) + d] - sum[a * (Side + 1) + d] - sum[b * (Side + 1) + c] + sum[a * (Side + 1) + c] == 0;
        }
    }
}
