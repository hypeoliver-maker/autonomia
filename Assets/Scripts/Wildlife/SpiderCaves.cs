using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Where spider nests are: about every other stretch of cave in the regular stone holds one. The place comes from the
    /// seed and the cave itself, so a nest is always in the same spot. A nest that was wiped out stays empty for a while.
    /// </summary>
    static class SpiderCaves
    {
        const int SizeXZ = 40, SizeY = 28;
        const float Near = 24f, Far = 62f;         // founded at this distance from the players, out of sight
        const float EmptyFor = 1500f;              // seconds a wiped out nest stays empty

        static readonly Dictionary<Vector3Int, float> wiped = new Dictionary<Vector3Int, float>();
        static readonly Dictionary<Vector3Int, SurfaceNode?> known = new Dictionary<Vector3Int, SurfaceNode?>();

        public static void Forget() { wiped.Clear(); known.Clear(); SpiderNestView.Forget(); }
        /// <summary>A family is moving into this region: if an earlier one died here, its broken webs are spun again.</summary>
        public static void Settle(Vector3Int region, SurfaceNode home) { if (wiped.Remove(region)) SpiderNestView.Renew(home.Cell); }
        public static void Wiped(Vector3Int region) => wiped[region] = Time.time;

        public static Vector3Int RegionOf(Vector3 p) =>
            new Vector3Int(Mathf.FloorToInt(p.x / SizeXZ), Mathf.FloorToInt(p.y / SizeY), Mathf.FloorToInt(p.z / SizeXZ));

        /// <summary>A nest near this player that has no spiders yet and that nobody can see being filled.</summary>
        public static bool FindNest(VoxelWorld world, List<WorldPlayer> players, Vector3 near, System.Predicate<Vector3Int> taken, out SurfaceNode home, out Vector3Int region)
        {
            home = default;
            region = default;
            var mid = RegionOf(near);
            float best = Far;
            int looked = 0;
            for (int y = -1; y <= 1; y++)
            for (int x = -2; x <= 2; x++)
            for (int z = -2; z <= 2; z++)
            {
                var r = mid + new Vector3Int(x, y, z);
                if (taken(r) || wiped.TryGetValue(r, out float when) && Time.time - when < EmptyFor) continue;
                if (!known.TryGetValue(r, out var spot))
                {
                    if (!Loaded(world, r) || looked >= 2) continue;   // a couple of regions at a time
                    looked++;
                    spot = Look(world, r);
                    known[r] = spot;
                }
                if (spot == null) continue;
                var point = spot.Value.Point;
                float d = (point - near).magnitude;
                if (d >= best || WorldPlayers.Nearest(players, point) < Near || !SpiderGrid.Stands(world, spot.Value.Cell, spot.Value.Face)) continue;
                bool open = false;
                foreach (var who in players) if (Sees(world, who.Eye, point + spot.Value.Normal * .8f)) { open = true; break; }
                if (open) continue;
                best = d;
                home = spot.Value;
                region = r;
            }
            return best < Far;
        }

        static bool Loaded(VoxelWorld world, Vector3Int r)
        {
            for (int x = 0; x <= 2; x++)
                for (int z = 0; z <= 2; z++)
                {
                    int bx = r.x * SizeXZ + x * (SizeXZ / 2), bz = r.z * SizeXZ + z * (SizeXZ / 2);
                    if (bx < 0 || bz < 0 || bx >= WorldSettings.SizeBlocks || bz >= WorldSettings.SizeBlocks ||
                        !world.IsStreamed(bx / Chunk.S, bz / Chunk.S)) return false;
                }
            return true;
        }

        // The cosiest of a few places in this stretch of cave: up on the roof or a wall, over flat ground.
        static SurfaceNode? Look(VoxelWorld world, Vector3Int r)
        {
            var rng = new System.Random(world.Seed * 486187739 ^ r.x * 73856093 ^ r.y * 19349663 ^ r.z * 83492791);
            if (rng.NextDouble() < .4) return null;
            SurfaceNode? best = null;
            float bestScore = 0f;
            for (int i = 0; i < 60; i++)
            {
                int x = r.x * SizeXZ + rng.Next(SizeXZ), z = r.z * SizeXZ + rng.Next(SizeXZ), y = r.y * SizeY + rng.Next(SizeY);
                for (int down = 0; down < 14 && SpiderGrid.Open(world, new Vector3Int(x, y - 1, z)); down++) y--;
                if (!ValidFloor(world, x, y, z)) continue;
                float score = 0f;
                for (int f = 0; f < 6; f++)
                {
                    if (f == SpiderGrid.Floor) continue;       // Dir[2] is up
                    var d = SpiderGrid.Dir[f];
                    if (f == SpiderGrid.Ceiling) d = Vector3Int.up;
                    for (int s = 2; s <= 9; s++)
                        if (SpiderGrid.Solid(world, new Vector3Int(x, y + 1, z) + d * s)) { score += 10 - s; break; }
                }
                // A roof it can live on beats a wall, and either beats the floor.
                var perch = Perch(world, new Vector3Int(x, y, z), out float height);
                score += height;
                if (score <= bestScore) continue;
                bestScore = score;
                best = perch;
            }
            return best;
        }

        /// <summary>A home face above this floor cell: the roof (3 to 8 blocks up), else a wall 1 to 3 blocks up, else the
        /// floor itself. Not so high that nobody could reach the webs from a little pile of blocks. 'worth' is far above any
        /// cosiness score, so of all the places looked at, any roof beats any wall and any wall beats any floor.</summary>
        public static SurfaceNode Perch(VoxelWorld world, Vector3Int floor, out float worth)
        {
            for (int k = 1; k <= 8; k++)
            {
                var up = floor + Vector3Int.up * k;
                if (!SpiderGrid.Solid(world, up)) continue;
                var roof = new SurfaceNode(up + Vector3Int.down, SpiderGrid.Ceiling);
                if (k >= 3 && SpiderNest.Roomy(world, roof, 2)) { worth = 200f; return roof; }
                break;
            }
            for (int h = 3; h >= 1; h--)
                for (int d = 0; d < 6; d++)
                {
                    if (d >> 1 == 1) continue;       // up and down
                    var cell = floor + Vector3Int.up * h;
                    for (int s = 0; s < 8 && SpiderGrid.Open(world, cell); s++, cell += SpiderGrid.Dir[d])
                    {
                        if (!SpiderGrid.Solid(world, cell + SpiderGrid.Dir[d])) continue;
                        // Roomy wants flat rock round it and a step of air before it.
                        var wall = new SurfaceNode(cell, d ^ 1);
                        if (SpiderNest.Roomy(world, wall, 2)) { worth = 100f; return wall; }
                        break;
                    }
                }
            worth = 0f;
            return new SurfaceNode(floor, SpiderGrid.Floor);
        }

        static bool Sees(VoxelWorld world, Vector3 eye, Vector3 at)
        {
            var way = at - eye;
            int n = Mathf.CeilToInt(way.magnitude / .4f);
            for (int i = 1; i < n; i++)
                if (SpiderGrid.Solid(world, SpiderGrid.CellOf(eye + way * (i / (float)n)))) return false;
            return true;
        }

        public static bool ValidFloor(VoxelWorld world, int x, int y, int z)
        {
            if (!world.TryGetBlock(x,y,z,out var air) || air!=BlockType.Air && !BlockInfo.IsPebble(air) ||
                !world.TryGetBlock(x,y-1,z,out var floor) || !BlockInfo.IsSolid(floor) || HalfBlocks.IsHalf(floor)) return false;
            var gen = world.Generator;
            gen.StoneLayers(x,z,out int hard,out int soft);
            if (!gen.Caves.RegularCaveExact(x,y,z,hard,soft)) return false;
            // Room to stand, and no oil, water or lava at its feet.
            for (int dx=-1;dx<=1;dx++)
            for (int dz=-1;dz<=1;dz++)
            for (int h=0;h<2;h++)
                if (!world.TryGetBlock(x+dx,y+h,z+dz,out var b) || b!=BlockType.Air && !BlockInfo.IsPebble(b)) return false;
            return true;
        }
    }
}
