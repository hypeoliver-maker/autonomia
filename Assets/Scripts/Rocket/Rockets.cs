using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The rules of the rocket: where it may stand, what happens when a piece of it is broken, and where it lands. A standing rocket is one Rocket block
    /// with four RocketHull blocks on it, so it is saved and sent to friends like any other block; the model is drawn over them (RocketView).
    ///
    /// Launching moves the blocks to the landing place at once, before the flight has begun. So whatever happens on the way (quitting, a lost
    /// connection, a crash) the rocket is never lost, and the player is saved standing next to it.
    /// </summary>
    public static class Rockets
    {
        public const int Tall = 5;

        public static bool IsRocket(BlockType b) => b == BlockType.Rocket || b == BlockType.RocketHull;

        /// <summary>The base block of the rocket this cell belongs to.</summary>
        public static bool BaseOf(VoxelWorld world, Vector3Int cell, out Vector3Int foot)
        {
            foot = cell;
            for (int k = 0; k < Tall; k++, foot.y--)
            {
                var b = world.GetBlock(foot.x, foot.y, foot.z);
                if (b == BlockType.Rocket) return true;
                if (b != BlockType.RocketHull) return false;
            }
            return false;
        }

        public static bool OnPlatform(VoxelWorld world, Vector3Int foot)
        {
            for (int x = -1; x <= 1; x++)
                for (int z = -1; z <= 1; z++)
                    if (world.GetBlock(foot.x + x, foot.y - 1, foot.z + z) != BlockType.RocketPad) return false;
            return true;
        }

        static bool Free(BlockType b) => b == BlockType.Air || BlockInfo.IsPebble(b) || b == BlockType.TallGrass || b == BlockType.Flower || b == BlockType.Wildflowers;

        /// <summary>Room for the rocket: its own five blocks and the ring round them, with firm ground below.</summary>
        public static bool Room(VoxelWorld world, Vector3Int foot)
        {
            if (foot.y < 1 || foot.y + Tall >= Chunk.H || !BlockInfo.IsSolid(world.GetBlock(foot.x, foot.y - 1, foot.z))) return false;
            for (int y = 0; y < Tall; y++)
                if (!Free(world.GetBlock(foot.x, foot.y + y, foot.z))) return false;
            return true;
        }

        /// <summary>Nothing but sky above it.</summary>
        public static bool OpenSky(VoxelWorld world, Vector3Int foot)
        {
            for (int x = -1; x <= 1; x++)
                for (int z = -1; z <= 1; z++)
                    for (int y = foot.y + Tall; y < Chunk.H; y++)
                        if (BlockInfo.IsSolid(world.GetBlock(foot.x + x, y, foot.z + z))) return false;
            return true;
        }

        /// <summary>Why a rocket cannot be put here, or null.</summary>
        public static string CannotStand(VoxelWorld world, Vector3Int foot)
        {
            if (!Room(world, foot)) return "The rocket needs more room";
            if (!Moon.Contains(foot.x, foot.z) && !OnPlatform(world, foot)) return "The rocket needs a launch platform of 3 x 3 under it";
            return null;
        }

        /// <summary>Why it cannot take off, or null.</summary>
        public static string CannotLaunch(VoxelWorld world, Vector3Int foot)
        {
            if (world.GetBlock(foot.x, foot.y, foot.z) != BlockType.Rocket) return "The rocket is gone";
            if (!Moon.Contains(foot.x, foot.z) && !OnPlatform(world, foot)) return "The launch platform is broken: it needs 3 x 3 under the rocket";
            if (!OpenSky(world, foot)) return "Something is in the way above the rocket";
            return null;
        }

        static bool moving;   // the blocks are being moved on purpose: nothing drops

        /// <summary>Puts a whole rocket here (host or single player).</summary>
        public static void Put(VoxelWorld world, Vector3Int foot)
        {
            world.BeginBatch();
            try { for (int y = 0; y < Tall; y++) world.SetBlock(foot.x, foot.y + y, foot.z, y == 0 ? BlockType.Rocket : BlockType.RocketHull); }
            finally { world.EndBatch(); }
        }

        static void Take(VoxelWorld world, Vector3Int foot)
        {
            moving = true;
            world.BeginBatch();
            try { for (int y = Tall - 1; y >= 0; y--) if (IsRocket(world.GetBlock(foot.x, foot.y + y, foot.z))) world.SetBlock(foot.x, foot.y + y, foot.z, BlockType.Air); }
            finally { world.EndBatch(); moving = false; }
        }

        /// <summary>Host: moves the rocket from where it stands to where the rider will land. False if either end is no good.</summary>
        public static bool Launch(VoxelWorld world, Vector3Int from, Vector3Int to, out string why)
        {
            why = CannotLaunch(world, from);
            if (why != null) return false;
            if (Moon.Contains(from.x, from.z) == Moon.Contains(to.x, to.z) || !Inside(to) || !Room(world, to)) { why = "No place to land"; return false; }
            Take(world, from);
            Put(world, to);
            return true;
        }

        static bool Inside(Vector3Int c) => c.x > 2 && c.z > 2 && c.x < WorldSettings.SizeBlocks - 2 && c.z < WorldSettings.SizeBlocks - 2;

        /// <summary>
        /// VoxelWorld.SetBlock, on the game that owns the world: whatever took a piece of a rocket away (a hand, a drill, an explosion),
        /// the rest comes down with it and one rocket drops.
        /// </summary>
        public static void OnBlockChanged(VoxelWorld world, Vector3Int cell, BlockType before, BlockType now)
        {
            if (moving || !IsRocket(before) || IsRocket(now) || !Net.IsAuthority) return;
            moving = true;
            try
            {
                foreach (int way in new[] { -1, 1 })
                    for (var c = cell + Vector3Int.up * way; IsRocket(world.GetBlock(c.x, c.y, c.z)); c.y += way)
                    {
                        // Two rockets on top of each other: stop where the other begins.
                        var b = world.GetBlock(c.x, c.y, c.z);
                        if (way > 0 && b == BlockType.Rocket) break;
                        world.SetBlock(c.x, c.y, c.z, BlockType.Air);
                        if (b == BlockType.Rocket || before == BlockType.Rocket && way < 0) break;
                    }
            }
            finally { moving = false; }
            DroppedItems.Spawn(ItemStack.Of(BlockType.Rocket), cell + Vector3.one * 0.5f);
        }

        // ---- landing places (worked out by the rider's own game, checked by the host) ------------------------

        /// <summary>The platform the player last took off from, in this session.</summary>
        public static Vector3Int? LastPad;

        public static Vector3Int? FindLanding(VoxelWorld world, bool toMoon, System.Random rng)
        {
            if (toMoon)
            {
                for (int i = 0; i < 400; i++)
                {
                    int reach = 20 + i / 4;
                    int x = Moon.Middle + rng.Next(-reach, reach + 1), z = Moon.Middle + rng.Next(-reach, reach + 1);
                    var foot = Ground(world, x, z);
                    if (Room(world, foot) && Level(world, foot, 1) && OpenSky(world, foot)) return foot;
                }
                return null;
            }
            var home = world.SpawnPoint();
            var near = new Vector3Int(Mathf.FloorToInt(home.x), Mathf.FloorToInt(home.y), Mathf.FloorToInt(home.z));
            // Back to the platform you left; after a reload, to the free platform nearest the start of the world.
            if (LastPad is Vector3Int pad && Usable(world, pad)) return pad;
            Vector3Int? best = null;
            foreach (var p in world.EditedCells(BlockType.RocketPad))
            {
                if (Moon.Contains(p.x, p.z) || best is Vector3Int b && (b - near).sqrMagnitude <= (p + Vector3Int.up - near).sqrMagnitude) continue;
                if (Usable(world, p + Vector3Int.up)) best = p + Vector3Int.up;
            }
            if (best != null) return best;
            for (int i = 0; i < 600; i++)
            {
                int reach = 8 + i / 5;
                var foot = Ground(world, near.x + rng.Next(-reach, reach + 1), near.z + rng.Next(-reach, reach + 1));
                if (world.Generator.WaterTop(foot.x, foot.z) < 0 && Room(world, foot) && Level(world, foot, 2) && OpenSky(world, foot)) return foot;
            }
            return null;
        }

        static bool Usable(VoxelWorld world, Vector3Int foot) => OnPlatform(world, foot) && Room(world, foot) && OpenSky(world, foot);

        static Vector3Int Ground(VoxelWorld world, int x, int z)
        {
            int y = Mathf.Min(Chunk.H - Tall - 2, world.Generator.Height(x, z) + 30);
            while (y > 1 && !BlockInfo.IsSolid(world.GetBlock(x, y - 1, z)) && !BlockInfo.IsLiquid(world.GetBlock(x, y - 1, z))) y--;
            return new Vector3Int(x, y, z);
        }

        static bool Level(VoxelWorld world, Vector3Int foot, int step)
        {
            for (int x = -1; x <= 1; x++)
                for (int z = -1; z <= 1; z++)
                    if (Mathf.Abs(Ground(world, foot.x + x, foot.z + z).y - foot.y) > step) return false;
            return true;
        }

        /// <summary>A place to stand beside the rocket.</summary>
        public static Vector3 Beside(VoxelWorld world, Vector3Int foot)
        {
            for (int r = 2; r <= 4; r++)
                for (int k = 0; k < 8; k++)
                {
                    int x = foot.x + Mathf.RoundToInt(Mathf.Sin(k * Mathf.PI / 4f) * r), z = foot.z + Mathf.RoundToInt(-Mathf.Cos(k * Mathf.PI / 4f) * r);
                    for (int dy = 2; dy >= -4; dy--)
                    {
                        int y = foot.y + dy;
                        if (y > 0 && BlockInfo.IsSolid(world.GetBlock(x, y - 1, z)) && !Blocks(world, x, y, z) && !Blocks(world, x, y + 1, z)) return new Vector3(x + 0.5f, y + 0.01f, z + 0.5f);
                    }
                }
            return new Vector3(foot.x + 0.5f, foot.y + Tall + 0.01f, foot.z + 0.5f);   // walled in: on the nose
        }

        static bool Blocks(VoxelWorld world, int x, int y, int z) { var b = world.GetBlock(x, y, z); return BlockInfo.IsSolid(b) || BlockInfo.IsLiquid(b) || b == BlockType.Fire; }
    }
}
