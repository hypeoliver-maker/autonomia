using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Keeps some goats, pigs, deer, foxes and rabbits on the grass around every player (on the host). Chickens have their own
    /// spawner (NatureManager). Far from everyone they are taken away, except the ones that became yours (AnimalFarm).
    /// </summary>
    public sealed class AnimalSpawner : MonoBehaviour
    {
        const float SpawnMin = 24f, SpawnMax = 55f, Despawn = 85f;
        const int MaxFarm = 7, MaxWild = 4;   // around each player: stop adding herds at this many

        readonly List<Animal> mine = new List<Animal>();
        WorldInfo activeWorld;
        float next;

        void Update()
        {
            var gm = GameManager.Instance;
            var current = gm != null && Net.IsAuthority ? gm.CurrentWorld : null;
            if (activeWorld != current) { Clear(); activeWorld = current; next = Time.time + 2f; }
            if (current == null || Time.deltaTime <= 0f || Time.time < next) return;
            next = Time.time + 1.5f;

            var world = gm.World;
            var players = WorldPlayers.All();
            for (int i = mine.Count - 1; i >= 0; i--)
            {
                var a = mine[i];
                if (a != null && !a.Farm.Kept)   // yours now: AnimalFarm looks after it
                {
                    var p = a.transform.position;
                    if (world.IsStreamed((int)p.x / Chunk.S, (int)p.z / Chunk.S) && WorldPlayers.NearestFlat(players, p) <= Despawn) continue;
                    Destroy(a.gameObject);
                }
                mine.RemoveAt(i);
            }
            foreach (var who in players)
            {
                int farm = 0, wild = 0;
                foreach (var a in mine)
                {
                    var d = a.transform.position - who.Feet;
                    if (d.x * d.x + d.z * d.z > Despawn * Despawn) continue;
                    if (a.Traits.Farm) farm++; else wild++;
                }
                if (farm < MaxFarm) TryHerd(world, players, who.Feet, true);
                if (wild < MaxWild) TryHerd(world, players, who.Feet, false);
            }
        }

        void Clear()
        {
            foreach (var a in mine) if (a != null) Destroy(a.gameObject);
            mine.Clear();
        }

        void OnDestroy() => Clear();

        void TryHerd(VoxelWorld world, List<WorldPlayer> players, Vector3 player, bool farm)
        {
            var center = player + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(SpawnMin, SpawnMax);
            int cx = Mathf.FloorToInt(center.x), cz = Mathf.FloorToInt(center.z);
            if (cx < 0 || cz < 0 || cx >= WorldSettings.SizeBlocks || cz >= WorldSettings.SizeBlocks) return;

            var biome = world.Generator.Biomes.At(cx, cz);
            bool forest = biome == Biome.OakForest || biome == Biome.SpruceForest;
            bool high = biome == Biome.Hills || biome == Biome.Mountains || biome == Biome.Stonelands;
            AnimalKind kind;
            int want;
            if (farm)
            {
                kind = Random.value < (high ? 0.85f : 0.4f) ? AnimalKind.Goat : AnimalKind.Pig;   // goats like the hills
                want = Random.Range(2, 5);
            }
            else
            {
                float roll = Random.value;
                kind = roll < 0.4f ? AnimalKind.Rabbit : roll < 0.75f ? AnimalKind.Deer : AnimalKind.Fox;
                if (kind != AnimalKind.Rabbit && !forest && Random.value < 0.6f) return;   // deer and foxes are mostly in the woods, rabbits anywhere
                want = kind == AnimalKind.Fox ? 1 : Random.Range(2, 4);
            }
            for (int attempt = 0; attempt < 24 && want > 0; attempt++)
            {
                int x = cx + Random.Range(-5, 6), z = cz + Random.Range(-5, 6);
                if (!WildlifeSpawner.FindSpot(world, x, z, false, out var feet) || WorldPlayers.NearestFlat(players, feet) < SpawnMin - 6f) continue;
                mine.Add(Animal.Spawn(kind, feet));
                want--;
            }
        }
    }
}
