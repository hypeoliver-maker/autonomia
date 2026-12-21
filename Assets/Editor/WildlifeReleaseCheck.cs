using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
namespace Autonomia.EditorTools
{
    public static class WildlifeReleaseCheck
    {
        public static void Run()
        {
            var root = new GameObject("Wildlife check");
            var world = root.AddComponent<VoxelWorld>();
            world.Init(12345, null, new SaveData { seed = 12345 });
            var spawner = root.AddComponent<WildlifeSpawner>();
            var spawn = typeof(WildlifeSpawner).GetMethod("TrySpawn", BindingFlags.Instance | BindingFlags.NonPublic);
            var gen = world.Generator;
            int x = 0, z = 0;
            for (int a = 3000; a < 7000 && x == 0; a += 200)
                for (int b = 4000; b < 8500; b += 200)
                    if (gen.Biomes.At(a,b) == Biome.OakForest && gen.Height(a,b) > 400)
                    { x = a; z = b; break; }
            if (x == 0) throw new Exception("No forest test site");
            for (int dx = -4; dx <= 4; dx++)
                for (int dz = -4; dz <= 4; dz++) world.GetChunk(x/Chunk.S+dx,z/Chunk.S+dz);
            var feet = new Vector3(x+.5f,gen.Height(x,z)+1,z+.5f);
            var players = new List<WorldPlayer> { new WorldPlayer { Feet = feet, Eye = feet+Vector3.up, Ignored = true } };
            UnityEngine.Random.InitState(17);
            for (int i = 0; i < 80; i++) spawn.Invoke(spawner,new object[] { world, players, feet });
            int bears = 0, wolves = 0;
            foreach (var animal in WildAnimal.All)
                if (animal.Bear) bears++; else if (animal.Spider == SpiderKind.None) wolves++;
            Debug.Log($"Wildlife forest check: {bears} bears, {wolves} wolves");
            if (bears == 0 || wolves == 0) throw new Exception("Forest spawn check failed");
        }
    }
}
