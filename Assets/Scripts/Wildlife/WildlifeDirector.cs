using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    public enum WildSort { Chickens, Farm, Wild, Wolves, Bear }

    /// <summary>
    /// Decides when and where wild animals appear, for all of them together: chickens (NatureManager), goats, pigs, deer,
    /// foxes and rabbits (AnimalSpawner), bears and wolves (WildlifeSpawner). Runs on the game that owns the world.
    ///
    /// Before 22 Dec 2026 each had its own spawner that filled up at full speed when a world opened, so about 30 animals
    /// were there within ten seconds, and a new 30 every time you came back to a place. Now one herd appears at a time,
    /// half a minute apart, out of sight. Animals far from everybody are put away and the same ones come back later.
    /// All numbers are in WildlifeSettings.
    ///
    /// Since 26 Dec 2026 bears and wolves have stricter rules than the rest: further away, where nobody could see them whichever way they
    /// look (WildSight), and with room between two bears and between two packs. In the snow of the north the bear is a polar bear.
    /// </summary>
    public sealed class WildlifeDirector : MonoBehaviour
    {
        public static WildlifeDirector Instance { get; private set; }

        sealed class Entry
        {
            public Component Body;     // null while it is put away
            public AnimalKind Kind;    // goats, pigs, deer, foxes and rabbits
            public Vector3 Pos;
            public int Health;
        }

        sealed class Herd
        {
            public WildSort Sort;
            public bool Pack, Away, Polar;
            public bool Danger => IsDanger(Sort);
            public Vector3 Home;
            public WildlifeGroup Group;   // bears and wolves
            public readonly List<Entry> Members = new List<Entry>();
        }

        readonly List<Herd> herds = new List<Herd>();
        readonly List<(Vector3 at, WildSort sort, float until)> emptied = new List<(Vector3, WildSort, float)>();
        readonly List<Vector3> spots = new List<Vector3>();
        WorldInfo activeWorld;
        Vector3 start;
        float nextThink, nextSpawn, nextReturn, nextDanger;
        int turn;

        /// <summary>New animals so far in this world, and ones that came back after being put away (for tests).</summary>
        public int Spawned { get; private set; }
        public int Returned { get; private set; }
        /// <summary>Alive now, and put away.</summary>
        public int Living { get { int n = 0; foreach (var h in herds) if (!h.Away) n += h.Members.Count; return n; } }
        public int PutAway { get { int n = 0; foreach (var h in herds) if (h.Away) n += h.Members.Count; return n; } }

        void Awake() => Instance = this;
        void OnDestroy() => Clear();

        void Update()
        {
            var gm = GameManager.Instance;
            var current = gm != null && Net.IsAuthority ? gm.CurrentWorld : null;
            if (activeWorld != current)
            {
                Clear();
                activeWorld = current;
                if (current != null) start = gm.World.SpawnPoint();
                nextSpawn = Time.time + WildlifeSettings.FirstSpawn;
                nextThink = nextReturn = nextDanger = 0f;
            }
            if (current == null || Time.deltaTime <= 0f || Time.time < nextThink) return;
            nextThink = Time.time + .4f;

            var world = gm.World;
            var players = WorldPlayers.All();
            if (players.Count == 0) return;
            WildSight.Begin();
            Think(gm, world, players);
            WildSight.End();
        }

        void Think(GameManager gm, VoxelWorld world, List<WorldPlayer> players)
        {
            Tidy(world, players);
            if (Time.time >= nextReturn && ComeBack(world, players)) nextReturn = Time.time + WildlifeSettings.ReturnEvery;
            if (Time.time < nextSpawn) return;
            var who = players[turn++ % players.Count];
            nextSpawn = Time.time + (TrySpawn(gm, world, players, who)
                ? Random.Range(WildlifeSettings.SpawnEveryMin, WildlifeSettings.SpawnEveryMax) : WildlifeSettings.RetryAfter);
        }

        void Clear()
        {
            foreach (var h in herds) foreach (var e in h.Members) Remove(e);
            herds.Clear();
            emptied.Clear();
            Spawned = Returned = 0;
        }

        static void Remove(Entry e)
        {
            if (e.Body == null) return;
            e.Body.gameObject.SetActive(false);   // off the lists at once
            Destroy(e.Body.gameObject);
            e.Body = null;
        }

        static bool Kept(Component c) => c is IFarmAnimal f && f.Farm.Kept;
        static int HealthOf(Component c) => c is WildAnimal w ? w.Health : ((IFarmAnimal)c).FarmHealth;

        // ---- dead, tamed and far away -------------------------------------------------------------------------------

        void Tidy(VoxelWorld world, List<WorldPlayer> players)
        {
            emptied.RemoveAll(x => Time.time >= x.until);
            for (int i = herds.Count - 1; i >= 0; i--)
            {
                var h = herds[i];
                if (h.Away) continue;
                bool died = false;
                float nearest = float.MaxValue;
                for (int j = h.Members.Count - 1; j >= 0; j--)
                {
                    var e = h.Members[j];
                    if (e.Body == null || HealthOf(e.Body) <= 0) { h.Members.RemoveAt(j); died = true; }
                    else if (Kept(e.Body)) h.Members.RemoveAt(j);   // yours now: AnimalFarm looks after it
                    else { e.Pos = e.Body.transform.position; nearest = Mathf.Min(nearest, WorldPlayers.NearestFlat(players, e.Pos)); }
                }
                if (h.Members.Count == 0)
                {
                    herds.RemoveAt(i);
                    if (died) emptied.Add((h.Home, h.Sort, Time.time + WildlifeSettings.RefillAfter));
                    continue;
                }
                if (nearest <= (h.Danger ? WildlifeSettings.DangerAway : WildlifeSettings.AwayDistance)) continue;
                if (h.Danger && nearest <= WildlifeSettings.DangerGone && InSight(world, players, h)) continue;   // never before anybody's eyes
                foreach (var e in h.Members) { e.Health = HealthOf(e.Body); Remove(e); }
                h.Group = null;
                h.Away = true;
            }
        }

        // ---- the same ones again ------------------------------------------------------------------------------------

        bool ComeBack(VoxelWorld world, List<WorldPlayer> players)
        {
            foreach (var h in herds)
            {
                if (!h.Away || h.Danger && Time.time < nextDanger) continue;
                Vector3 middle = Vector3.zero;
                foreach (var e in h.Members) middle += e.Pos;
                middle /= h.Members.Count;
                float d = WorldPlayers.NearestFlat(players, middle);
                if (d > (h.Danger ? WildlifeSettings.DangerReturn : WildlifeSettings.ReturnDistance) || !Room(players, middle, h.Members.Count) || h.Danger && Crowded(h)) continue;
                bool ok = true;
                spots.Clear();
                foreach (var e in h.Members)
                    if (!Again(world, players, h, e, out var at)) { ok = false; break; } else spots.Add(at);
                if (!ok) continue;
                h.Away = false;
                for (int i = 0; i < h.Members.Count; i++) Create(h, h.Members[i], spots[i]);
                Returned += h.Members.Count;
                return true;
            }
            return false;
        }

        // Where it stood, or close by if somebody built there since.
        bool Again(VoxelWorld world, List<WorldPlayer> players, Herd h, Entry e, out Vector3 at)
        {
            for (int i = 0; i < 12; i++)
            {
                int spread = i == 0 ? 0 : 1 + i / 3;
                if (WildlifeSpawner.FindSpot(world, Mathf.FloorToInt(e.Pos.x) + Random.Range(-spread, spread + 1), Mathf.FloorToInt(e.Pos.z) + Random.Range(-spread, spread + 1), h.Sort == WildSort.Bear, out at, h.Polar) &&
                    Free(at) && (h.Danger ? Unseen(world, players, at, h.Sort, h.Polar) : Hidden(world, players, at))) return true;
            }
            at = default;
            return false;
        }

        // ---- new ones -----------------------------------------------------------------------------------------------

        /// <summary>Room for this many more, in the whole world and around every player near the spot.</summary>
        bool Room(List<WorldPlayer> players, Vector3 at, int more)
        {
            if (Living + more > WildlifeSettings.MaxTotal) return false;
            foreach (var p in players)
            {
                if (Flat(p.Feet, at) > WildlifeSettings.AwayDistance) continue;
                int near = more;
                foreach (var h in herds)
                    if (!h.Away) foreach (var e in h.Members) if (Flat(e.Pos, p.Feet) <= WildlifeSettings.AwayDistance) near++;
                if (near > WildlifeSettings.MaxPerPlayer) return false;
            }
            return true;
        }

        static float Flat(Vector3 a, Vector3 b) { float x = a.x - b.x, z = a.z - b.z; return Mathf.Sqrt(x * x + z * z); }

        bool Free(Vector3 at)
        {
            foreach (var a in spots) if (Flat(a, at) < 2.2f) return false;
            foreach (var h in herds) if (!h.Away) foreach (var e in h.Members) if ((e.Pos - at).sqrMagnitude < 4f) return false;
            return true;
        }

        static int Limit(WildSort s) => s == WildSort.Chickens ? WildlifeSettings.ChickenFlocks : s == WildSort.Farm ? WildlifeSettings.FarmHerds :
            s == WildSort.Wild ? WildlifeSettings.WildHerds : s == WildSort.Wolves ? WildlifeSettings.WolfGroups : WildlifeSettings.BearGroups;
        static float Weight(WildSort s) => s == WildSort.Chickens ? WildlifeSettings.ChickenWeight : s == WildSort.Farm ? WildlifeSettings.FarmWeight :
            s == WildSort.Wild ? WildlifeSettings.WildWeight : s == WildSort.Wolves ? WildlifeSettings.WolfWeight : WildlifeSettings.BearWeight;

        // Each sort still belongs to its own component: switching that off (tests do) stops its animals.
        static bool On(GameManager gm, WildSort s)
        {
            MonoBehaviour owner = s == WildSort.Chickens ? gm.GetComponent<NatureManager>() : s == WildSort.Farm || s == WildSort.Wild ? (MonoBehaviour)gm.GetComponent<AnimalSpawner>() : gm.GetComponent<WildlifeSpawner>();
            return owner != null && owner.isActiveAndEnabled;
        }

        bool TrySpawn(GameManager gm, VoxelWorld world, List<WorldPlayer> players, WorldPlayer who)
        {
            // Which sort: only those this player has too few of (herds that were put away still live here).
            var weights = new float[5];
            float all = 0f;
            for (int s = 0; s < 5; s++)
            {
                if (!On(gm, (WildSort)s) || IsDanger((WildSort)s) && Time.time < nextDanger) continue;
                int have = 0;
                float round = IsDanger((WildSort)s) ? WildlifeSettings.DangerAway : WildlifeSettings.AwayDistance;
                foreach (var h in herds) if ((int)h.Sort == s && Flat(h.Home, who.Feet) <= round) have++;
                if (have < Limit((WildSort)s)) all += weights[s] = Weight((WildSort)s);
            }
            if (all <= 0f) return false;
            float roll = Random.value * all;
            int pick = 0;
            while (pick < 4 && (roll -= weights[pick]) >= 0f) pick++;
            if (weights[pick] <= 0f) return false;
            var sort = (WildSort)pick;
            // Out of sight whichever way you look is hard to find in open country: a few more places for these.
            for (int i = IsDanger(sort) ? WildlifeSettings.DangerTries : 1; i > 0; i--)
            {
                if (TryAt(world, players, who, sort)) return true;
                if (WildSight.Late) break;
            }
            return false;
        }

        static bool IsDanger(WildSort s) => s == WildSort.Wolves || s == WildSort.Bear;

        bool TryAt(VoxelWorld world, List<WorldPlayer> players, WorldPlayer who, WildSort sort)
        {
            bool danger = IsDanger(sort);
            var center = who.Feet + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward *
                (danger ? Random.Range(WildlifeSettings.DangerMin + 4f, WildlifeSettings.DangerMax) : Random.Range(WildlifeSettings.SpawnMin + 4f, WildlifeSettings.SpawnMax));
            int cx = Mathf.FloorToInt(center.x), cz = Mathf.FloorToInt(center.z);
            if (cx < 0 || cz < 0 || cx >= WorldSettings.SizeBlocks || cz >= WorldSettings.SizeBlocks) return false;
            var biome = world.Generator.Biomes.At(cx, cz);
            bool forest = biome == Biome.OakForest || biome == Biome.SpruceForest;
            bool polar = sort == WildSort.Bear && biome == Biome.Snow;
            if (danger && !forest && !polar && Random.value > WildlifeSettings.OpenLandChance) return false;
            if (danger && !Apart(sort, center)) return false;

            var kind = AnimalKind.Goat;
            int want;
            bool pack = false;
            switch (sort)
            {
                case WildSort.Chickens: want = Random.Range(2, 5); break;
                case WildSort.Farm: case WildSort.Wild:
                    if (!AnimalSpawner.Pick(biome, sort == WildSort.Farm, out kind, out want)) return false;
                    break;
                case WildSort.Wolves: pack = Random.value < WildlifeSettings.PackChance; want = pack ? Random.Range(3, 5) : 1; break;
                default: want = 1; break;
            }

            // The area: not too full, and not one where this sort was hunted down a moment ago.
            int here = want;
            foreach (var h in herds)
            {
                if (Flat(h.Home, center) > WildlifeSettings.AreaRadius) continue;
                here += h.Members.Count;
                if (h.Sort == sort && sort != WildSort.Wild) return false;
            }
            if (here > WildlifeSettings.MaxPerArea || !Room(players, center, want)) return false;
            foreach (var (at, was, _) in emptied) if (was == sort && Flat(at, center) <= WildlifeSettings.AreaRadius) return false;

            // Every place first, so a pack comes whole or not at all.
            spots.Clear();
            int reach = danger ? 7 : 5;
            float quiet = danger ? WildlifeSettings.DangerStartRadius : WildlifeSettings.StartRadius;
            for (int i = 0; i < 40 && spots.Count < want; i++)
            {
                if (danger && WildSight.TooLate) return false;
                if (!WildlifeSpawner.FindSpot(world, cx + Random.Range(-reach, reach + 1), cz + Random.Range(-reach, reach + 1), sort == WildSort.Bear, out var feet, polar)) continue;
                if (Flat(feet, start) < quiet || !Free(feet) || !(danger ? Unseen(world, players, feet, sort, polar) && Apart(sort, feet) : Hidden(world, players, feet))) continue;
                spots.Add(feet);
            }
            if (spots.Count < want) return false;

            var herd = new Herd { Sort = sort, Pack = pack, Polar = polar, Home = spots[0] };
            foreach (var feet in spots)
            {
                var e = new Entry { Kind = kind };
                herd.Members.Add(e);
                Create(herd, e, feet);
            }
            herds.Add(herd);
            Spawned += want;
            return true;
        }

        void Create(Herd h, Entry e, Vector3 feet)
        {
            e.Pos = feet;
            switch (h.Sort)
            {
                case WildSort.Chickens: e.Body = Chicken.Spawn(feet, Random.Range(1, int.MaxValue)); break;
                case WildSort.Farm: case WildSort.Wild:
                    var a = Animal.Spawn(e.Kind, feet);
                    a.Home = h.Home;
                    e.Body = a;
                    break;
                default:
                    nextDanger = Time.time + WildlifeSettings.DangerEvery;
                    if (h.Group == null) GetComponent<WildlifeSpawner>().Adopt(h.Group = new WildlifeGroup(h.Sort == WildSort.Bear, h.Pack, h.Polar) { Home = h.Home });
                    var w = WildAnimal.Spawn(h.Group, feet);
                    if (e.Health > 0) w.SetHealth(e.Health);
                    e.Body = w;
                    return;
            }
            if (e.Health > 0) ((IFarmAnimal)e.Body).FarmHealth = e.Health;
        }

        // ---- bears and wolves: spread out and never seen to come or go -------------------------------------------------

        /// <summary>Far enough from every other bear, or every other pack and lone wolf: from where it lives and from where it is now, put away or not.</summary>
        bool Apart(WildSort sort, Vector3 at)
        {
            float gap = sort == WildSort.Bear ? WildlifeSettings.BearSpacing : WildlifeSettings.WolfSpacing;
            foreach (var h in herds)
            {
                if (h.Sort != sort) continue;
                if (Flat(h.Home, at) < gap) return false;
                foreach (var e in h.Members) if (Flat(e.Pos, at) < gap) return false;
            }
            return true;
        }

        /// <summary>One that was put away: has another bear, or another pack, come too near its place meanwhile? Then it waits.</summary>
        bool Crowded(Herd mine)
        {
            float gap = mine.Sort == WildSort.Bear ? WildlifeSettings.BearSpacing : WildlifeSettings.WolfSpacing;
            foreach (var h in herds)
                if (h != mine && h.Sort == mine.Sort && !h.Away) foreach (var e in h.Members) foreach (var m in mine.Members) if (Flat(e.Pos, m.Pos) < gap) return true;
            return false;
        }

        static bool Seen(VoxelWorld world, List<WorldPlayer> players, Vector3 feet, WildSort sort, bool polar)
        {
            float size = polar ? WildlifeSettings.PolarSize : 1f;
            return sort == WildSort.Bear ? WildSight.Seen(world, players, feet, 1.65f * size, 2.4f * size) : WildSight.Seen(world, players, feet, 1.15f, 1.6f);
        }

        static bool Unseen(VoxelWorld world, List<WorldPlayer> players, Vector3 feet, WildSort sort, bool polar) =>
            WorldPlayers.NearestFlat(players, feet) >= WildlifeSettings.DangerMin && !Seen(world, players, feet, sort, polar);

        static bool InSight(VoxelWorld world, List<WorldPlayer> players, Herd h)
        {
            foreach (var e in h.Members) if (Seen(world, players, e.Pos, h.Sort, h.Polar)) return true;
            return false;
        }

        // ---- out of sight -------------------------------------------------------------------------------------------

        /// <summary>
        /// Far enough from everybody, and nobody could see it appear: behind them, or with something solid in between.
        /// </summary>
        public static bool Hidden(VoxelWorld world, List<WorldPlayer> players, Vector3 feet, float min = -1f)
        {
            if (min < 0f) min = WildlifeSettings.SpawnMin;
            foreach (var p in players)
            {
                if (Flat(p.Feet, feet) < min) return false;
                if (InView(world, p, feet + Vector3.up * .3f) || InView(world, p, feet + Vector3.up * 1.4f)) return false;
            }
            return true;
        }

        static bool InView(VoxelWorld world, WorldPlayer who, Vector3 spot)
        {
            Vector3 d = spot - who.Eye;
            var pivot = GameManager.Instance.Player.CameraPivot;
            Vector3 look = who.Remote != null ? who.Remote.Look : pivot != null ? pivot.forward : Vector3.forward;
            if (Vector3.Angle(look, d) > WildlifeSettings.ViewAngle) return false;
            int steps = Mathf.CeilToInt(d.magnitude / .4f);
            for (int i = 1; i < steps; i++)
            {
                var q = who.Eye + d * (i / (float)steps);
                if (world.TryGetBlock(Mathf.FloorToInt(q.x), Mathf.FloorToInt(q.y), Mathf.FloorToInt(q.z), out var b) && BlockInfo.IsOpaque(b)) return false;
            }
            return true;
        }
    }
}
