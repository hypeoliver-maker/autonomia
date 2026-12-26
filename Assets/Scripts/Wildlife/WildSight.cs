using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Could anybody see this place, whichever way they happen to look? Bears, wolves and fish only come and go where the answer is no.
    /// (WildlifeDirector.Hidden, for the other animals and the golems, is content with "behind somebody".)
    /// </summary>
    static class WildSight
    {
        /// <summary>Further away than this nobody can make out an animal: a wolf is three dots on the screen, a bear four.</summary>
        internal const float Range = 340f;

        /// <summary>What looking for places costs (for tests): milliseconds in all, the longest single go, and how many were longer than 8.</summary>
        internal static double Spent, Longest;
        internal static int Goes, Slow;
        static readonly System.Diagnostics.Stopwatch watch = new System.Diagnostics.Stopwatch();
        internal static void Begin() => watch.Restart();
        internal static void End() { double ms = watch.Elapsed.TotalMilliseconds; Spent += ms; Goes++; if (ms > 8) Slow++; if (ms > Longest) Longest = ms; }
        /// <summary>Enough for this frame: look further next time.</summary>
        internal static bool Late => watch.Elapsed.TotalMilliseconds > WildlifeSettings.LookMilliseconds;

        /// <summary>Far too long: give up this try, however near it was.</summary>
        internal static bool TooLate => watch.Elapsed.TotalMilliseconds > 2f * WildlifeSettings.LookMilliseconds;

        /// <summary>'tall' and 'wide': how big the animal is, in blocks. All of it has to be out of sight.</summary>
        public static bool Seen(VoxelWorld world, List<WorldPlayer> players, Vector3 feet, float tall, float wide)
        {
            foreach (var p in players)
            {
                var to = feet - p.Eye;
                float flat = Mathf.Sqrt(to.x * to.x + to.z * to.z);
                if (flat > Range) continue;
                var across = flat < .01f ? Vector3.right : new Vector3(to.z, 0f, -to.x) / flat;
                // Also from a jump, from two steps to either side and from the top of the next rise: just out of sight is not enough. They walk
                // on, and what the host knows of a friend is a moment old.
                var side = across * (wide * .5f);
                var nearer = new Vector3(to.x, 0f, to.z) / Mathf.Max(flat, .01f) * 3f + Vector3.up * 1.3f;
                if (From(world, p.Eye, feet, tall, side) || From(world, p.Eye + Vector3.up * 1.3f, feet, tall, side) || From(world, p.Eye + nearer, feet, tall, side) ||
                    From(world, p.Eye + across * 2f, feet, tall, side) || From(world, p.Eye - across * 2f, feet, tall, side)) return true;
            }
            return false;
        }

        // Five heights and three widths: a gap between two trees is narrow, and a bear behind it must not be missed.
        static readonly float[] heights = { 1f, .5f, .75f, .25f, .06f };
        static bool From(VoxelWorld world, Vector3 eye, Vector3 feet, float tall, Vector3 side)
        {
            foreach (float h in heights)
            {
                var at = feet + Vector3.up * (tall * h);
                if (Clear(world, eye, at) || Clear(world, eye, at + side) || Clear(world, eye, at - side)) return true;
            }
            return false;
        }

        /// <summary>
        /// A clear line between two points. It goes from block to block, so it never slips past a corner. A tree hides badly, with
        /// gaps beside the trunk and holes between the leaves: it takes two trunks or four blocks of leaves. Land that is not loaded hides nothing.
        /// </summary>
        public static bool Clear(VoxelWorld world, Vector3 eye, Vector3 spot)
        {
            Vector3 d = spot - eye;
            var c = Vector3Int.FloorToInt(eye);
            var end = Vector3Int.FloorToInt(spot);
            int sx = d.x > 0f ? 1 : -1, sy = d.y > 0f ? 1 : -1, sz = d.z > 0f ? 1 : -1;
            float ax = Mathf.Abs(d.x), ay = Mathf.Abs(d.y), az = Mathf.Abs(d.z);
            float stepX = ax < 1e-5f ? float.MaxValue : 1f / ax, stepY = ay < 1e-5f ? float.MaxValue : 1f / ay, stepZ = az < 1e-5f ? float.MaxValue : 1f / az;
            float tx = ax < 1e-5f ? float.MaxValue : (sx > 0 ? c.x + 1 - eye.x : eye.x - c.x) * stepX;
            float ty = ay < 1e-5f ? float.MaxValue : (sy > 0 ? c.y + 1 - eye.y : eye.y - c.y) * stepY;
            float tz = az < 1e-5f ? float.MaxValue : (sz > 0 ? c.z + 1 - eye.z : eye.z - c.z) * stepZ;
            float cover = 0f;
            for (int i = 0; i < 1200 && c != end; i++)
            {
                if (tx <= ty && tx <= tz) { if (tx > 1f) break; c.x += sx; tx += stepX; }
                else if (ty <= tz) { if (ty > 1f) break; c.y += sy; ty += stepY; }
                else { if (tz > 1f) break; c.z += sz; tz += stepZ; }
                if (c == end || !world.TryGetBlock(c.x, c.y, c.z, out var b) || !BlockInfo.IsOpaque(b)) continue;
                cover += BlockInfo.IsLeaves(b) ? .25f : BlockInfo.IsLog(b) ? .5f : 1f;
                if (cover >= 1f) return false;
            }
            return true;
        }
    }
}
