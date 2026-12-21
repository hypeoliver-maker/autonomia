using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    public sealed class WildlifeSpawner : MonoBehaviour
    {
        const float Despawn = 88f;
        readonly List<WildlifeGroup> groups = new List<WildlifeGroup>();
        readonly Vector3[] spots = new Vector3[4];
        WorldInfo activeWorld;
        float nextThink, nextSpawn;

        void Update()
        {
            var gm = GameManager.Instance;
            var current = gm != null && Net.IsAuthority ? gm.CurrentWorld : null;
            if (activeWorld != current)
            {
                Clear();
                activeWorld = current;
                nextSpawn = Time.time + 3f;
                nextThink = 0;
            }
            if (current == null || Time.deltaTime <= 0f) return;
            var world = gm.World;
            if (Time.time >= nextThink)
            {
                nextThink = Time.time + .16f;
                var players = WorldPlayers.All();
                for (int i = groups.Count - 1; i >= 0; i--)
                {
                    var g = groups[i];
                    for (int j = g.Members.Count - 1; j >= 0; j--)
                    {
                        var a = g.Members[j];
                        var pos = a.transform.position;
                        if (!world.IsStreamed((int)pos.x / Chunk.S, (int)pos.z / Chunk.S) ||
                            WorldPlayers.Nearest(players, pos) > Despawn)
                            Remove(a);
                    }
                    if (g.Members.Count == 0) groups.RemoveAt(i);
                    else g.Think(world, players, Time.time);
                }
                if (Time.time >= nextSpawn)
                {
                    nextSpawn = Time.time + Random.Range(7f, 12f);
                    foreach (var who in players)
                        if (!who.Ignored && groups.Count < 3 * players.Count) TrySpawn(world, players, who.Feet);
                }
            }
            foreach (var g in groups)
                foreach (var a in g.Members) a.Tick(world, Time.deltaTime);
        }

        static void Remove(WildAnimal a)
        {
            a.gameObject.SetActive(false); // unregister immediately, before the next simulation step
            Destroy(a.gameObject);
        }

        void Clear()
        {
            foreach (var g in groups)
                while (g.Members.Count > 0) Remove(g.Members[0]);
            groups.Clear();
        }

        void OnDestroy() => Clear();

        void TrySpawn(VoxelWorld world, List<WorldPlayer> players, Vector3 player)
        {
            // At most one of each encounter nearby. Only roll for missing types.
            bool bearHere = false, packHere = false, loneHere = false;
            foreach (var group in groups)
            {
                foreach (var a in group.Members)
                {
                    if ((a.transform.position - player).sqrMagnitude > Despawn * Despawn) continue;
                    if (group.Bear) bearHere = true;
                    else if (group.Pack) packHere = true;
                    else loneHere = true;
                    break;
                }
            }
            if (bearHere && packHere && loneHere) return;
            bool bear = !bearHere && Random.Range(0, 1 + (packHere ? 0 : 1) + (loneHere ? 0 : 1)) == 0;
            bool pack = !bear && !packHere && (loneHere || Random.value < .5f);
            int want = pack ? Random.Range(3,5) : 1;
            var center = player + Quaternion.Euler(0, Random.Range(0f,360f), 0) * Vector3.forward * Random.Range(34f,60f);
            int cx = Mathf.FloorToInt(center.x), cz = Mathf.FloorToInt(center.z);
            if (cx < 0 || cz < 0 || cx >= WorldSettings.SizeBlocks || cz >= WorldSettings.SizeBlocks) return;
            var biome = world.Generator.Biomes.At(cx,cz);
            if (biome != Biome.OakForest && biome != Biome.SpruceForest && Random.value > .35f) return;
            foreach (var a in WildAnimal.All)
                if ((a.transform.position - center).sqrMagnitude < 24f * 24f) return;

            // Reserve the entire pack before creating any wolves.
            int count = 0;
            for (int attempt = 0; attempt < 22 && count < want; attempt++)
            {
                int x = cx + Random.Range(-4,5), z = cz + Random.Range(-4,5);
                if (!FindSpot(world, x, z, bear, out var feet) || Mathf.Abs(feet.y - player.y) > 18f ||
                    WorldPlayers.NearestFlat(players, feet) < 28f) continue;
                bool spaced = true;
                for (int i = 0; i < count; i++)
                {
                    Vector3 delta = spots[i] - feet;
                    if (Mathf.Abs(delta.y) > 2 || delta.x*delta.x + delta.z*delta.z < 5f) spaced = false;
                }
                if (spaced) spots[count++] = feet;
            }
            if (count != want) return;
            var g = new WildlifeGroup(bear, pack);
            for (int i = 0; i < count; i++) WildAnimal.Spawn(g, spots[i]);
            g.Think(world, players, Time.time);
            groups.Add(g);
        }

        static bool FindSpot(VoxelWorld world, int x, int z, bool bear, out Vector3 feet)
        {
            feet = default;
            if (x < 2 || z < 2 || x >= WorldSettings.SizeBlocks-2 || z >= WorldSettings.SizeBlocks-2 ||
                !world.IsStreamed(x / Chunk.S, z / Chunk.S) ||
                !NatureGround.TopSurface(world, x, z, out var floor, out int y) || floor != BlockType.Grass) return false;
            int radius = bear ? 2 : 1;
            for (int i = -radius; i <= radius; i++)
                for (int j = -radius; j <= radius; j++)
                {
                    if (i*i + j*j > 4) continue;
                    if (!world.TryGetBlock(x+i,y-1,z+j,out var below) || BlockInfo.IsLiquid(below) ||
                        (bear && Mathf.Abs(i) <= 1 && Mathf.Abs(j) <= 1 && !BlockInfo.IsSolid(below))) return false;
                    for (int h = 0; h < 2; h++)
                        if (!world.TryGetBlock(x+i,y+h,z+j,out var b) ||
                            (b != BlockType.Air && !BlockInfo.IsPlant(b) && !BlockInfo.IsPebble(b))) return false;
                }
            feet = new Vector3(x+.5f,y,z+.5f);
            return true;
        }
    }
}
