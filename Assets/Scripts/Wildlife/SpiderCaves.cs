using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    static class SpiderCaves
    {
        public static bool FindSpot(VoxelWorld world, List<WorldPlayer> players, Vector3 near, out Vector3 feet)
        {
            feet = default;
            for (int i=0; i<48; i++)
            {
                float angle = Random.value * Mathf.PI * 2;
                float r = Random.Range(10f,21f);
                int x = Mathf.FloorToInt(near.x + r*Mathf.Cos(angle));
                int z = Mathf.FloorToInt(near.z + r*Mathf.Sin(angle));
                if (x<1 || z<1 || x>=WorldSettings.SizeBlocks-1 || z>=WorldSettings.SizeBlocks-1 ||
                    !world.IsStreamed(x/Chunk.S,z/Chunk.S)) continue;
                int level = Mathf.FloorToInt(near.y);
                for (int y=level+4; y>=level-4; y--)
                {
                    if (!ValidFloor(world,x,y,z)) continue;
                    var point = new Vector3(x+.5f,y,z+.5f);
                    if (WorldPlayers.Nearest(players,point)<9f) continue;
                    bool occupied = false;
                    foreach (var a in WildAnimal.All)
                        if ((a.transform.position-point).sqrMagnitude<25) { occupied=true; break; }
                    if (occupied) continue;
                    feet = point;
                    return true;
                }
            }
            return false;
        }

        public static bool ValidFloor(VoxelWorld world, int x, int y, int z)
        {
            if (!world.TryGetBlock(x,y,z,out var air) || air!=BlockType.Air ||
                !world.TryGetBlock(x,y-1,z,out var floor) || !BlockInfo.IsSolid(floor) ||
                BlockInfo.IsLiquid(floor)) return false;
            var gen = world.Generator;
            gen.StoneLayers(x,z,out int hard,out int soft);
            if (!gen.Caves.RegularCaveExact(x,y,z,hard,soft)) return false;
            // Keep the full leg span out of walls, oil, water and lava.
            for (int dx=-1;dx<=1;dx++)
            for (int dz=-1;dz<=1;dz++)
            for (int h=0;h<2;h++)
                if (!world.TryGetBlock(x+dx,y+h,z+dz,out var b) || b!=BlockType.Air) return false;
            return true;
        }
    }
}
