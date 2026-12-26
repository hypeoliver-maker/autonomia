using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// When and where fish appear. They live in small schools, and a school only comes or goes in water that nobody can see, whichever way
    /// they look: you find them there when you reach a lake, or they swim in from round the corner. One school comes to each player's
    /// end of the water, the others keep to their own spot, so they stay spread out. A school far from everybody is put away
    /// and the same one comes back later. One school at a time. WildlifeSpawner runs this on the game that owns the world; how a fish swims
    /// and looks is PondFish. All numbers are in WildlifeSettings.
    /// </summary>
    public sealed class FishSchools
    {
        sealed class Fish { public WildAnimal Body; public Vector3 At; public int Health; }
        sealed class School
        {
            public Vector3 Home;
            public WildlifeGroup Group;
            public bool Away;
            // On its way to a player: where they stand, how near it has come, since when no nearer, and until when it has given up.
            public bool Visits;
            public Vector3 Middle, Goal;
            public float Nearest, Since, RestUntil;
            public readonly List<Fish> Members = new List<Fish>();
        }

        const int Looks = 24;            // places tried each time: most of them are dry land, and that is quickly seen
        const float Tall = .3f, Wide = .9f;

        readonly List<School> schools = new List<School>();
        readonly List<(Vector3 at, float until)> caught = new List<(Vector3, float)>();
        readonly List<Vector3> spots = new List<Vector3>(), guests = new List<Vector3>();
        float nextThink, nextSchool;
        int turn;

        /// <summary>Schools so far in this world, how many came back after being put away, and those alive now (for tests).</summary>
        public int Spawned { get; private set; }
        public int Returned { get; private set; }
        public int Living { get { int n = 0; foreach (var s in schools) if (!s.Away) n++; return n; } }

        static float Flat(Vector3 a, Vector3 b) { float x = a.x - b.x, z = a.z - b.z; return Mathf.Sqrt(x * x + z * z); }

        static void Remove(Fish f)
        {
            if (f.Body == null) return;
            f.Body.gameObject.SetActive(false);   // off the lists at once
            Object.Destroy(f.Body.gameObject);
            f.Body = null;
        }

        /// <summary>A world opens or closes.</summary>
        public void Clear(float now)
        {
            foreach (var s in schools) foreach (var f in s.Members) Remove(f);
            schools.Clear();
            caught.Clear();
            Spawned = Returned = 0;
            nextThink = 0f;
            nextSchool = now + WildlifeSettings.FirstSpawn;
        }

        public void Tick(VoxelWorld world, float now, float dt)
        {
            for (int i = schools.Count - 1; i >= 0; i--)
            {
                var s = schools[i];
                if (s.Away) continue;
                for (int j = s.Members.Count - 1; j >= 0; j--)
                {
                    var f = s.Members[j];
                    if (f.Body == null || f.Body.Health <= 0) { s.Members.RemoveAt(j); continue; }   // caught
                    f.At = f.Body.transform.position;
                    // Where the land is not loaded it waits. Out of water means that somebody took the water away.
                    if (!world.IsStreamed((int)f.At.x / Chunk.S, (int)f.At.z / Chunk.S) || f.Body.Fish.Swim(world, dt)) continue;
                    Remove(f);
                    s.Members.RemoveAt(j);
                }
                if (s.Members.Count > 0) continue;
                caught.Add((s.Home, now + WildlifeSettings.FishRefillAfter));
                schools.RemoveAt(i);
            }
            if (now < nextThink) return;
            nextThink = now + .4f;
            var players = WorldPlayers.All();
            if (players.Count == 0) return;
            caught.RemoveAll(c => now >= c.until);
            PutAway(world, players);
            Lead(players, now);
            if (now < nextSchool) return;
            WildSight.Begin();
            nextSchool = now + (ComeBack(world, players) || TryNew(world, players, players[turn++ % players.Count]) ? WildlifeSettings.FishEvery : WildlifeSettings.FishRetry);
            WildSight.End();
        }

        static Vector3 Middle(School s)
        {
            var sum = Vector3.zero;
            foreach (var f in s.Members) sum += f.At;
            return sum / s.Members.Count;
        }

        // Where each school is heading. Every player has one school coming to their end of the water; two who stand close together share it, so
        // the schools stay apart. The others keep to their own spot. A fish that strays from its fellows goes back to them first.
        void Lead(List<WorldPlayer> players, float now)
        {
            foreach (var s in schools) if (!s.Away) { s.Middle = Middle(s); s.Visits = false; }
            guests.Clear();
            foreach (var p in players)
            {
                bool shared = false;
                foreach (var g in guests) if (Flat(g, p.Feet) < WildlifeSettings.FishSpacing + 2f * WildlifeSettings.FishVisit) shared = true;
                if (shared) continue;
                School best = null;
                float near = WildlifeSettings.FishReturn;
                foreach (var s in schools)
                {
                    if (s.Away || s.Visits || now < s.RestUntil) continue;
                    float d = Flat(p.Feet, s.Middle);
                    if (d <= near && !Blocked(s, p.Feet, d)) { near = d; best = s; }
                }
                if (best == null) continue;
                if (Flat(best.Goal, p.Feet) > 20f || near < best.Nearest - 3f) { best.Goal = p.Feet; best.Nearest = near; best.Since = now; }
                else if (near > WildlifeSettings.FishStuckBeyond && now - best.Since > WildlifeSettings.FishStuckAfter)
                {
                    // Land in the way, or it lives in another pond: let another one try.
                    best.RestUntil = now + WildlifeSettings.FishStuckRest;
                    continue;
                }
                best.Visits = true;
                guests.Add(p.Feet);
            }
            foreach (var s in schools)
            {
                if (s.Away) continue;
                Vector3? to = null;
                if (s.Visits)
                {
                    s.Home = s.Middle;
                    if (Flat(s.Goal, s.Middle) > WildlifeSettings.FishVisit) to = s.Goal;
                }
                else
                {
                    s.Goal = Vector3.zero;   // the next visit starts afresh
                    if (Flat(s.Home, s.Middle) > WildlifeSettings.FishStray) to = s.Home;
                }
                foreach (var f in s.Members) f.Body.Fish.Toward = Flat(f.At, s.Middle) > 3.5f ? s.Middle : to;
            }
        }

        // Another school is close by and nearer to this player: following it would bring the two together.
        bool Blocked(School s, Vector3 feet, float d)
        {
            foreach (var o in schools)
                if (o != s && !o.Away && Flat(o.Middle, s.Middle) < WildlifeSettings.FishSpacing && Flat(o.Middle, feet) < d) return true;
            return false;
        }

        static bool Hidden(VoxelWorld world, List<WorldPlayer> players, Vector3 at) =>
            WorldPlayers.NearestFlat(players, at) >= WildlifeSettings.FishMin && !WildSight.Seen(world, players, at - Vector3.up * (Tall * .5f), Tall, Wide);

        void PutAway(VoxelWorld world, List<WorldPlayer> players)
        {
            foreach (var s in schools)
            {
                if (s.Away) continue;
                bool go = true;
                foreach (var f in s.Members)
                {
                    float d = WorldPlayers.NearestFlat(players, f.At);
                    if (d <= WildlifeSettings.FishAway || d <= WildlifeSettings.FishGone && WildSight.Seen(world, players, f.At - Vector3.up * (Tall * .5f), Tall, Wide)) { go = false; break; }
                }
                if (!go) continue;
                foreach (var f in s.Members) { f.Health = f.Body.Health; Remove(f); }
                s.Group = null;
                s.Goal = Vector3.zero;
                s.Away = true;
            }
        }

        bool ComeBack(VoxelWorld world, List<WorldPlayer> players)
        {
            foreach (var s in schools)
            {
                if (!s.Away || WorldPlayers.NearestFlat(players, s.Members[0].At) > WildlifeSettings.FishReturn) continue;
                spots.Clear();
                foreach (var f in s.Members)
                    for (int i = 0; i < 10; i++)
                    {
                        int spread = i == 0 ? 0 : 3;
                        if (!PondFish.Spot(world, Mathf.FloorToInt(f.At.x) + Random.Range(-spread, spread + 1), Mathf.FloorToInt(f.At.z) + Random.Range(-spread, spread + 1), out var at) || !Free(at) || !Hidden(world, players, at)) continue;
                        spots.Add(at);
                        break;
                    }
                if (spots.Count < s.Members.Count) continue;
                s.Away = false;
                for (int i = 0; i < spots.Count; i++) Create(s, s.Members[i], spots[i], players);
                Returned++;
                return true;
            }
            return false;
        }

        bool Free(Vector3 at)
        {
            foreach (var p in spots) if (Flat(p, at) < 1.1f) return false;
            return true;
        }

        bool TryNew(VoxelWorld world, List<WorldPlayer> players, WorldPlayer who)
        {
            int near = 0, living = 0;
            foreach (var s in schools) { if (!s.Away) living++; if (Flat(s.Home, who.Feet) <= WildlifeSettings.FishAway) near++; }
            if (living >= WildlifeSettings.MaxSchools || near >= WildlifeSettings.SchoolsPerPlayer) return false;
            for (int i = 0; i < Looks && !WildSight.Late; i++)
            {
                // Even over the ring round this player.
                float a = WildlifeSettings.FishMin, b = WildlifeSettings.FishMax, far = Mathf.Sqrt(Mathf.Lerp(a * a, b * b, Random.value)), way = Random.value * Mathf.PI * 2f;
                int x = Mathf.FloorToInt(who.Feet.x + Mathf.Sin(way) * far), z = Mathf.FloorToInt(who.Feet.z + Mathf.Cos(way) * far);
                if (!PondFish.Spot(world, x, z, out var home) || who.Feet.y < home.y - 30f || !Apart(home) || !Hidden(world, players, home)) continue;
                int want = Random.Range(WildlifeSettings.SchoolMin, WildlifeSettings.SchoolMax + 1);
                spots.Clear();
                spots.Add(home);
                for (int k = 0; k < 24 && spots.Count < want; k++)
                    if (PondFish.Spot(world, x + Random.Range(-3, 4), z + Random.Range(-3, 4), out var at) && Free(at) && Hidden(world, players, at)) spots.Add(at);
                if (spots.Count < want) continue;
                var s = new School { Home = home };
                foreach (var at in spots)
                {
                    var f = new Fish();
                    s.Members.Add(f);
                    Create(s, f, at, players);
                }
                schools.Add(s);
                Spawned++;
                return true;
            }
            return false;
        }

        // Far enough from every other school, wherever it swims now, and not where one was caught a moment ago.
        bool Apart(Vector3 at)
        {
            foreach (var s in schools)
            {
                if (Flat(s.Home, at) < WildlifeSettings.FishSpacing) return false;
                foreach (var f in s.Members) if (Flat(f.At, at) < WildlifeSettings.FishSpacing) return false;
            }
            foreach (var (was, _) in caught) if (Flat(was, at) < WildlifeSettings.FishSpacing) return false;
            return true;
        }

        void Create(School s, Fish f, Vector3 at, List<WorldPlayer> players)
        {
            s.Group = s.Group ?? new WildlifeGroup(false, false) { Home = s.Home };
            f.At = at;
            f.Body = WildAnimal.Spawn(s.Group, at, fish: true);
            if (f.Health > 0) f.Body.SetHealth(f.Health);
            // It sets off towards the nearest player's end of the water: that is how fish come swimming in.
            float best = float.MaxValue;
            var to = Vector3.forward;
            foreach (var p in players) { float d = Flat(p.Feet, at); if (d < best) { best = d; to = p.Feet - at; } }
            f.Body.transform.rotation = Quaternion.Euler(0f, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg + Random.Range(-35f, 35f), 0f);
        }
    }
}
