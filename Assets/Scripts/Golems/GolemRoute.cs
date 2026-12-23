using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The way from where a startled golem is to a new hiding place: every cell it can walk to is searched (up one block,
    /// down three), keeping clear of players.
    /// </summary>
    static class GolemRoute
    {
        static readonly Queue<Vector3Int> open = new Queue<Vector3Int>();
        static readonly Dictionary<Vector3Int, (Vector3Int from, int steps)> seen = new Dictionary<Vector3Int, (Vector3Int, int)>();
        static readonly List<Vector3> people = new List<Vector3>(), eyes = new List<Vector3>();
        const int MostCells = 1800;

        static float Nearest(Vector3 at)
        {
            float best = 999f;
            foreach (var p in people)
            {
                var d = p - at;
                if (Mathf.Abs(d.y) > 5f) continue;
                d.y = 0f;
                best = Mathf.Min(best, d.magnitude);
            }
            return best;
        }

        /// <summary>Fills 'route' with the cells to run through, nearest first. False if it cannot get anywhere.</summary>
        public static bool Find(VoxelWorld world, Golem golem, Vector3Int start, List<Vector3Int> route)
        {
            open.Clear();
            seen.Clear();
            people.Clear();
            eyes.Clear();
            foreach (var who in WorldPlayers.All()) { people.Add(who.Feet); eyes.Add(who.Eye); }
            float startNear = Nearest(new Vector3(start.x + .5f, start.y, start.z + .5f));

            open.Enqueue(start);
            seen[start] = (start, 0);
            Vector3Int best = start, far = start;
            float bestScore = float.MinValue, farthest = -1f;
            int searched = 0;
            while (open.Count > 0 && searched++ < MostCells)
            {
                var c = open.Dequeue();
                var (_, steps) = seen[c];
                var feet = new Vector3(c.x + .5f, c.y, c.z + .5f);
                float near = Nearest(feet);
                if (steps >= 3)
                {
                    // Where to end up: a proper hiding place, well away, better still out of sight.
                    if (near >= 6f && GolemSpot.Hiding(world, c, golem.Kind, out _) && Alone(golem, feet))
                    {
                        float score = Mathf.Min(near, 30f) - steps * .15f + (near >= GolemSettings.NewSpotAway ? 12f : 0f);
                        if (score + 8f > bestScore)
                        {
                            bool watched = false;
                            foreach (var eye in eyes) if (GolemSpot.Sees(world, eye, feet + Vector3.up * .5f)) watched = true;
                            if (!watched) score += 8f;
                            if (score > bestScore) { bestScore = score; best = c; }
                        }
                    }
                    if (near - steps * .05f > farthest) { farthest = near - steps * .05f; far = c; }
                }
                if (steps >= GolemSettings.SearchRadius) continue;
                foreach (var side in GolemSpot.Sides)
                {
                    var n = c + side;
                    if (Mathf.Abs(n.x - start.x) > GolemSettings.SearchRadius || Mathf.Abs(n.z - start.z) > GolemSettings.SearchRadius) continue;
                    if (!Reach(world, c, ref n) || seen.ContainsKey(n)) continue;
                    // Never past a player, nor towards one who is right there.
                    float d = Nearest(new Vector3(n.x + .5f, n.y, n.z + .5f));
                    if (d < 2.6f && d <= Mathf.Max(near, startNear) - .2f) continue;
                    seen[n] = (c, steps + 1);
                    open.Enqueue(n);
                }
            }
            var goal = bestScore > float.MinValue ? best : far;
            route.Clear();
            if (goal == start) return false;
            for (var c = goal; c != start; c = seen[c].from) route.Add(c);
            route.Reverse();
            return true;
        }

        static bool Alone(Golem me, Vector3 at)
        {
            foreach (var g in Golem.All)
                if (g != me && (g.transform.position - at).sqrMagnitude < 9f) return false;
            return true;
        }

        // The cell reached by going sideways from 'from' to the column of 'to': level, one up, or a drop of up to three.
        static bool Reach(VoxelWorld world, Vector3Int from, ref Vector3Int to)
        {
            if (GolemSpot.Stand(world, to)) return true;
            var up = to + Vector3Int.up;
            if (!GolemSpot.Open(world, to))
                return GolemSpot.Open(world, from + Vector3Int.up) && GolemSpot.Stand(world, up) && Set(ref to, up);
            var down = to;
            for (int i = 0; i < 3; i++)
            {
                down += Vector3Int.down;
                if (GolemSpot.Stand(world, down)) return Set(ref to, down);
                if (!GolemSpot.Open(world, down)) return false;
            }
            return false;
        }

        static bool Set(ref Vector3Int to, Vector3Int value) { to = value; return true; }
    }
}
