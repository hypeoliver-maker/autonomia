using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    public sealed class WildlifeSpawner : MonoBehaviour
    {
        const float Despawn = 88f, NestDespawn = 84f;
        const int NestsEach = 2;                 // spider nests around one player
        public readonly List<SpiderNest> Nests = new List<SpiderNest>();
        readonly List<WildlifeGroup> groups = new List<WildlifeGroup>();
        readonly Vector3[] spots = new Vector3[4];
        WorldInfo activeWorld;
        float nextThink, nextSpawn, nextFish;
        readonly List<WildAnimal> fish = new List<WildAnimal>();

        void Stock(VoxelWorld w, List<WorldPlayer> players)
        {
            foreach (var who in players)
            {
                int nearby=0;
                foreach (var a in fish)
                    if ((a.transform.position-who.Feet).sqrMagnitude<35*35) nearby++;
                if (nearby>=6) continue;
                for (int i=0;i<32;i++)
                {
                    var q=who.Feet;
                    int x=Mathf.FloorToInt(q.x)+Random.Range(-18,19);
                    int z=Mathf.FloorToInt(q.z)+Random.Range(-18,19);
                    if (!PondFish.Spot(w,x,z,out var pos) || Mathf.Abs(pos.y-q.y)>12 ||
                        WorldPlayers.Nearest(players,pos)<3f) continue;
                    bool occupied=false;
                    foreach (var a in fish) if ((a.transform.position-pos).sqrMagnitude<4) occupied=true;
                    if (occupied) continue;
                    fish.Add(WildAnimal.Spawn(new WildlifeGroup(false,false),pos,fish:true));
                    break;
                }
            }
        }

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
            for (int i=fish.Count-1;i>=0;i--)
            {
                var a=fish[i];
                if (a!=null && a.Health>0 && a.Fish.Swim(world,Time.deltaTime)) continue;
                if (a!=null) Remove(a);
                fish.RemoveAt(i);
            }
            if (Time.time >= nextThink)
            {
                nextThink = Time.time + .16f;
                var players = WorldPlayers.All();
                if (Time.time>=nextFish)
                {
                    nextFish=Time.time+2f;
                    for (int i=fish.Count-1;i>=0;i--)
                        if (WorldPlayers.Nearest(players,fish[i].transform.position)>48f)
                        { Remove(fish[i]); fish.RemoveAt(i); }
                    Stock(world,players);
                }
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
                ThinkNests(world, players);
                if (Time.time >= nextSpawn)
                {
                    nextSpawn = Time.time + Random.Range(3f, 6f);
                    foreach (var who in players)
                        if (groups.Count < 3 * players.Count) TrySpawn(world, players, who.Feet);
                }
            }
            foreach (var g in groups)
                foreach (var a in g.Members) a.Tick(world, Time.deltaTime);
            foreach (var n in Nests)
                for (int i = n.Members.Count - 1; i >= 0; i--) n.Members[i].Tick(world, Time.deltaTime);
        }

        void ThinkNests(VoxelWorld world, List<WorldPlayer> players)
        {
            for (int i = Nests.Count - 1; i >= 0; i--)
            {
                var n = Nests[i];
                var home = n.Home.Point;
                bool away = WorldPlayers.Nearest(players, home) > NestDespawn || !world.IsStreamed((int)home.x / Chunk.S, (int)home.z / Chunk.S);
                for (int j = n.Members.Count - 1; j >= 0; j--)
                {
                    var p = n.Members[j].transform.position;
                    if (away || !world.IsStreamed((int)p.x / Chunk.S, (int)p.z / Chunk.S)) Remove(n.Members[j]);
                }
                if (away) { Close(n); Nests.RemoveAt(i); }
                else if (n.Members.Count > 0) n.Think(world, players, Time.time);
                else SpiderCaves.Wiped(n.Region);          // the webs stay until the player has left
            }
        }

        /// <summary>Founds a nest here (the spawner, and tests).</summary>
        public SpiderNest Found(VoxelWorld world, SurfaceNode home, Vector3Int region, int spiders, int weavers)
        {
            var n = new SpiderNest(world, home, region) { View = SpiderNestView.Create(home) };
            n.Populate(spiders, weavers);
            Nests.Add(n);
            return n;
        }

        static void Close(SpiderNest n)
        {
            while (n.Members.Count > 0) Remove(n.Members[0]);
            if (n.View == null) return;
            n.View.gameObject.SetActive(false);
            Destroy(n.View.gameObject);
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
            foreach (var n in Nests) Close(n);
            Nests.Clear();
            SpiderCaves.Forget();
            foreach (var a in fish) if (a!=null) Remove(a);
            fish.Clear();
            nextFish=0;
        }

        void OnDestroy() => Clear();

        void TrySpawn(VoxelWorld world, List<WorldPlayer> players, Vector3 player)
        {
            var cell = Vector3Int.FloorToInt(player);
            if (cell.y < world.Generator.Height(cell.x, cell.z) - 4)
            {
                if (world.Generator.StoneAt(cell.x, cell.y, cell.z) != BlockType.Stone) return;
                int near = 0;
                foreach (var n in Nests) if ((n.Home.Point - player).sqrMagnitude < NestDespawn * NestDespawn) near++;
                if (near < NestsEach && SpiderCaves.FindNest(world, players, player, r => Nests.Exists(n => n.Region == r), out var home, out var region))
                    Found(world, home, region, Random.Range(5, 8), Random.Range(1, 3));
                return;
            }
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
            var center = player + Quaternion.Euler(0, Random.Range(0f,360f), 0) * Vector3.forward * Random.Range(18f,34f);
            int cx = Mathf.FloorToInt(center.x), cz = Mathf.FloorToInt(center.z);
            if (cx < 0 || cz < 0 || cx >= WorldSettings.SizeBlocks || cz >= WorldSettings.SizeBlocks) return;
            var biome = world.Generator.Biomes.At(cx,cz);
            if (biome != Biome.OakForest && biome != Biome.SpruceForest && Random.value > .35f) return;
            foreach (var a in WildAnimal.All)
                if ((a.transform.position - center).sqrMagnitude < 14f * 14f) return;

            // Reserve the entire pack before creating any wolves.
            int count = 0;
            for (int attempt = 0; attempt < 60 && count < want; attempt++)
            {
                int x = cx + Random.Range(-8,9), z = cz + Random.Range(-8,9);
                if (!FindSpot(world, x, z, bear, out var feet) || Mathf.Abs(feet.y - player.y) > 18f ||
                    WorldPlayers.NearestFlat(players, feet) < 15f) continue;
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

        internal static bool FindSpot(VoxelWorld world, int x, int z, bool bear, out Vector3 feet)
        {
            feet = default;
            if (x < 2 || z < 2 || x >= WorldSettings.SizeBlocks-2 || z >= WorldSettings.SizeBlocks-2 ||
                !world.IsStreamed(x / Chunk.S, z / Chunk.S) ||
                !FindGrass(world, x, z, out int y)) return false;
            int radius = 1;
            for (int i = -radius; i <= radius; i++)
                for (int j = -radius; j <= radius; j++)
                {
                    if (!bear && i*i + j*j > 1) continue;
                    if (!world.TryGetBlock(x+i,y-1,z+j,out var below) || BlockInfo.IsLiquid(below) ||
                        (bear && Mathf.Abs(i) <= 1 && Mathf.Abs(j) <= 1 && !BlockInfo.IsSolid(below))) return false;
                    for (int h = 0; h < 2; h++)
                        if (!world.TryGetBlock(x+i,y+h,z+j,out var b) ||
                            (BlockInfo.IsSolid(b) || BlockInfo.IsLiquid(b) || b == BlockType.Fire)) return false;
                }
            feet = new Vector3(x+.5f,y,z+.5f);
            return true;
        }

        // Start near the terrain surface so forest litter does not hide the grass.
        static bool FindGrass(VoxelWorld world, int x, int z, out int y)
        {
            int height = world.Generator.Height(x, z);
            for (int level = Mathf.Min(height + 3, Chunk.H - 2); level >= height - 2; level--)
            {
                if (!world.TryGetBlock(x, level, z, out var block)) break;
                if (block == BlockType.Grass)
                {
                    y = level + 1;
                    return true;
                }
                if (BlockInfo.IsLiquid(block) || block == BlockType.Fire ||
                    (BlockInfo.IsSolid(block) && !NatureGround.IsFoliage(block))) break;
            }
            y = 0;
            return false;
        }
    }
}
