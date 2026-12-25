using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    public sealed class WildlifeSpawner : MonoBehaviour
    {
        const float NestDespawn = 120f;          // past the hunting spider's range and the chase (SpiderNest)
        const float NestSpacing = 84f;           // nests this close to a player count towards NestsEach
        const int NestsEach = 2;                 // spider nests around one player
        public readonly List<SpiderNest> Nests = new List<SpiderNest>();
        readonly List<WildlifeGroup> groups = new List<WildlifeGroup>();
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
                if (nearby>=WildlifeSettings.MaxFish) continue;
                int far=(int)WildlifeSettings.FishMax;
                for (int i=0;i<32;i++)
                {
                    var q=who.Feet;
                    int x=Mathf.FloorToInt(q.x)+Random.Range(-far,far+1);
                    int z=Mathf.FloorToInt(q.z)+Random.Range(-far,far+1);
                    if (!PondFish.Spot(w,x,z,out var pos) || Mathf.Abs(pos.y-q.y)>12 ||
                        !WildlifeDirector.Hidden(w,players,pos,WildlifeSettings.FishMin)) continue;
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
                    nextFish=Time.time+WildlifeSettings.FishEvery;
                    for (int i=fish.Count-1;i>=0;i--)
                        if (WorldPlayers.Nearest(players,fish[i].transform.position)>48f)
                        { Remove(fish[i]); fish.RemoveAt(i); }
                    Stock(world,players);
                }
                for (int i = groups.Count - 1; i >= 0; i--)
                {
                    var g = groups[i];
                    if (g.Members.Count == 0) groups.RemoveAt(i);
                    else if (g.Over(players, Time.time)) { while (g.Members.Count > 0) { g.Members[0].Smoke(); Remove(g.Members[0]); } groups.RemoveAt(i); }
                    else g.Think(world, players, Time.time);
                }
                ThinkNests(world, players);
                if (Time.time >= nextSpawn)
                {
                    nextSpawn = Time.time + Random.Range(3f, 6f);
                    foreach (var who in players)
                        TryNest(world, players, who.Feet);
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
                    var a = n.Members[j];
                    var p = a.transform.position;
                    bool gone = !world.IsStreamed((int)p.x / Chunk.S, (int)p.z / Chunk.S);
                    // A hunting spider out past the edge of the loaded world has simply gone home.
                    if (!away && gone && a == n.Scout && n.Mood == SpiderMood.Calm)
                    {
                        a.Brain.Body.Place(n.Home, Vector3.forward);
                        a.transform.position = a.Brain.Body.DrawnPoint;
                        a.Brain.GoScouting();
                    }
                    else if (away || gone) Remove(a);
                }
                if (away) { Close(n); Nests.RemoveAt(i); }
                else if (n.Members.Count > 0) n.Think(world, players, Time.time);
                else SpiderCaves.Wiped(n.Region);          // the webs stay until the player has left
            }
        }

        /// <summary>Founds a nest here (the spawner, and tests).</summary>
        public SpiderNest Found(VoxelWorld world, SurfaceNode home, Vector3Int region, int spiders, int weavers, int scouts = -1)
        {
            SpiderCaves.Settle(region, home);
            var n = new SpiderNest(world, home, region) { View = SpiderNestView.Create(home) };
            n.Populate(spiders, weavers, scouts);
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
            nextFish=Time.time+WildlifeSettings.FirstSpawn;
        }

        void OnDestroy() => Clear();

        /// <summary>Bears and wolves from WildlifeDirector, which also puts them away. They think and move here.</summary>
        internal void Adopt(WildlifeGroup group) => groups.Add(group);

        // Spider nests: only deep in the regular stone.
        void TryNest(VoxelWorld world, List<WorldPlayer> players, Vector3 player)
        {
            var cell = Vector3Int.FloorToInt(player);
            if (cell.y >= world.Generator.Height(cell.x, cell.z) - 4 ||
                world.Generator.StoneAt(cell.x, cell.y, cell.z) != BlockType.Stone) return;
            int near = 0;
            foreach (var n in Nests) if ((n.Home.Point - player).sqrMagnitude < NestSpacing * NestSpacing) near++;
            if (near < NestsEach && SpiderCaves.FindNest(world, players, player, r => Nests.Exists(n => n.Region == r), out var home, out var region))
                // Two small hunting spiders on top of the fighters and web shooters.
                Found(world, home, region, Random.Range(7, 10), Random.Range(1, 3), 2);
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
