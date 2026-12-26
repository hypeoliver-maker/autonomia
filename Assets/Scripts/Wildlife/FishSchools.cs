using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// When and where fish appear. They live in small schools, and a school only comes or goes in water that nobody can see, whichever way
    /// they look: you find them there when you reach a lake, or they swim in from round the corner. A school comes to each player's
    /// end of the water, by turns if there is only one, and the others keep to their own spot, so they stay spread out. A school far from everybody is put away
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
            // On its way to a player (For): where they stand, the corners of the way through the water and which one is next, since when it has
            // passed none, when it got there, and whether it has been there long enough. Not: whom it cannot reach, and until when it does not try again.
            public object For;
            public Vector3 Middle, Goal;
            public readonly List<Vector3> Way = new List<Vector3>();
            public int Next;
            public float Since, Arrived;
            public bool Done;
            public readonly Dictionary<object, float> Not = new Dictionary<object, float>();
            public readonly List<Fish> Members = new List<Fish>();
        }

        const int Looks = 24;            // places tried each time: most of them are dry land, and that is quickly seen
        const float Tall = .3f, Wide = .9f;

        readonly List<School> schools = new List<School>();
        readonly List<(Vector3 at, float until)> caught = new List<(Vector3, float)>();
        readonly List<Vector3> spots = new List<Vector3>();
        readonly List<WorldPlayer> waiting = new List<WorldPlayer>();
        readonly List<(float large, Vector3 at)> homes = new List<(float, Vector3)>();
        readonly List<(float good, Vector3 at)> ranked = new List<(float, Vector3)>();
        readonly List<(WorldPlayer who, bool none)> wants = new List<(WorldPlayer, bool)>();
        readonly Dictionary<object, (Vector3 from, Vector3 to, float when)> steps = new Dictionary<object, (Vector3, Vector3, float)>();   // the last few steps of each player
        readonly Dictionary<object, float> lastFish = new Dictionary<object, float>();   // when each player last had fish near them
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
            lastFish.Clear();
            steps.Clear();
            homes.Clear();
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
            Steps(players, now);
            Lead(world, players, now);
            if (now < nextSchool - WildlifeSettings.FishGather) return;
            WildSight.Begin();
            if (now < nextSchool) Gather(world, players);
            else nextSchool = now + (ComeBack(world, players) || TryNew(world, players) ? WildlifeSettings.FishEvery : WildlifeSettings.FishRetry);
            WildSight.End();
        }

        /// <summary>For tests: where every school is and what it is up to.</summary>
        internal string Trace(Vector3 from)
        {
            var t = new System.Text.StringBuilder();
            foreach (var s in schools)
                if (!s.Away) t.Append($"[{Flat(s.Middle, from):0} away at {s.Middle.x:0},{s.Middle.y:0.0},{s.Middle.z:0} {(s.For == null ? "idle" : $"corner {s.Next}/{s.Way.Count}, {(s.Next < s.Way.Count ? Flat(s.Way[s.Next], s.Middle) : 0f):0} to it, {Time.time - s.Since:0} s")}{(s.Not.Count > 0 ? ", no way " + s.Not.Values.Max(v => v - Time.time).ToString("0") : "")}] ");
            return t.ToString();
        }

        static Vector3 Middle(School s)
        {
            var sum = Vector3.zero;
            foreach (var f in s.Members) sum += f.At;
            return sum / s.Members.Count;
        }

        // Who a player is, for as long as they play: a joined friend's own state, or this game's player.
        object Key(WorldPlayer p) => (object)p.Remote ?? this;

        // Where each school is heading. Every player gets a school that comes to their end of the water. Where there is only one, in a small lake
        // for instance, it goes from one player to the next, first to whoever has been without fish the longest. All others keep to their own spot,
        // and so the schools stay apart. A fish that strays from its fellows goes back to them first.
        void Lead(VoxelWorld world, List<WorldPlayer> players, float now)
        {
            foreach (var s in schools) if (!s.Away) s.Middle = Middle(s);
            waiting.Clear();
            foreach (var p in players)
            {
                bool fish = false;
                foreach (var s in schools) if (!s.Away && Flat(s.Middle, p.Feet) < WildlifeSettings.FishNear) fish = true;
                if (fish) lastFish[Key(p)] = now;
                else if (!lastFish.ContainsKey(Key(p))) lastFish[Key(p)] = now - 9999f;
                if (now - lastFish[Key(p)] > WildlifeSettings.FishWait) waiting.Add(p);
            }
            waiting.Sort((a, b) => lastFish[Key(a)].CompareTo(lastFish[Key(b)]));
            foreach (var s in schools) if (!s.Away && s.For != null) OnItsWay(world, s, players, now);
            foreach (var p in waiting)
            {
                School best = null;
                float near = WildlifeSettings.FishReturn;
                foreach (var s in schools)
                {
                    if (s.Away || s.For != null && !s.Done || s.Not.TryGetValue(Key(p), out float until) && now < until) continue;
                    float d = Flat(p.Feet, s.Middle);
                    if (d <= near && !Taken(s, p) && !Blocked(s, p.Feet, d)) { near = d; best = s; }
                }
                if (best == null) continue;
                if (Find(world, best, p.Feet, now)) { best.For = Key(p); best.Arrived = -1f; best.Done = false; }
                else best.Not[Key(p)] = now + WildlifeSettings.FishLookAgain;   // they stand by other water, or not by water yet: another school may try
                break;   // one search at a time
            }
            foreach (var s in schools)
            {
                if (s.Away) continue;
                Vector3? to = null;
                if (s.For != null)
                {
                    s.Home = s.Middle;
                    if (s.Next < s.Way.Count) to = s.Way[s.Next];
                    else if (s.Way.Count > 0 && Flat(s.Way[s.Way.Count - 1], s.Middle) > WildlifeSettings.FishVisit) to = s.Way[s.Way.Count - 1];
                }
                else if (Flat(s.Home, s.Middle) > WildlifeSettings.FishStray) to = s.Home;
                foreach (var f in s.Members) f.Body.Fish.Toward = Flat(f.At, s.Middle) > 3.5f ? s.Middle : to;
            }
        }

        // Is it getting there, is it there, and has it been there long enough to go to somebody else who is waiting?
        void OnItsWay(VoxelWorld world, School s, List<WorldPlayer> players, float now)
        {
            foreach (var p in players)
            {
                if (Key(p) != s.For) continue;
                float d = Flat(p.Feet, s.Middle);
                if (d > WildlifeSettings.FishReturn) break;
                if (Flat(s.Goal, p.Feet) > 20f && !Find(world, s, p.Feet, now)) break;   // they walked on, to where it cannot follow
                while (s.Next < s.Way.Count && Flat(s.Way[s.Next], s.Middle) < 5f) { s.Next++; s.Since = now; }
                if (d < WildlifeSettings.FishNear && s.Arrived < 0f) s.Arrived = now;
                s.Done = s.Arrived >= 0f && now - s.Arrived > WildlifeSettings.FishVisitFor;
                if (s.Next >= s.Way.Count || now - s.Since <= WildlifeSettings.FishStuckAfter) return;
                s.Not[s.For] = now + WildlifeSettings.FishStuckRest;   // something is in the way after all: let another school try
                break;
            }
            s.For = null;
        }

        static bool Find(VoxelWorld world, School s, Vector3 feet, float now)
        {
            WildSight.Begin();
            // From one of its fish: the middle of them may be over land.
            bool found = WaterWay.Find(world, s.Members[0].At, feet, WildlifeSettings.FishNear, s.Way);
            WildSight.End();
            s.Goal = feet; s.Next = 0; s.Since = now;
            return found;
        }

        // Another school is on its way to this player, or to somebody so near them that the two schools would meet.
        bool Taken(School s, WorldPlayer p)
        {
            foreach (var o in schools)
                if (o != s && !o.Away && o.For != null && (o.For == Key(p) || Flat(o.Goal, p.Feet) < WildlifeSettings.FishSpacing + 2f * WildlifeSettings.FishVisit)) return true;
            return false;
        }

        // Another school is close by and nearer to this player: following it would bring the two together.
        bool Blocked(School s, Vector3 feet, float d)
        {
            foreach (var o in schools)
                if (o != s && !o.Away && Flat(o.Middle, s.Middle) < WildlifeSettings.FishSpacing && Flat(o.Middle, feet) < d) return true;
            return false;
        }

        // Where a school would come back: not beside one that has swum there meanwhile.
        bool Crowded(School s)
        {
            foreach (var o in schools)
                if (o != s && !o.Away) foreach (var f in o.Members) foreach (var mine in s.Members) if (Flat(f.At, mine.At) < WildlifeSettings.FishSpacing) return true;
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
                s.For = null;
                s.Away = true;
            }
        }

        bool ComeBack(VoxelWorld world, List<WorldPlayer> players)
        {
            foreach (var s in schools)
            {
                if (!s.Away || WorldPlayers.NearestFlat(players, s.Members[0].At) > WildlifeSettings.FishReturn || Crowded(s)) continue;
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

        // Who has room for another school near them? One in some pond from which it cannot swim to this player counts for less: their own lake
        // may still be empty.
        bool Wanted(List<WorldPlayer> players)
        {
            wants.Clear();
            int living = 0;
            foreach (var s in schools) if (!s.Away) living++;
            if (living >= WildlifeSettings.MaxSchools) return false;
            foreach (var p in players)
            {
                int near = 0, reach = 0;
                foreach (var s in schools)
                {
                    float d = Flat(s.Home, p.Feet);
                    if (d > WildlifeSettings.FishAway) continue;
                    near++;
                    if (s.For == Key(p) || d <= WildlifeSettings.FishReturn && (!s.Not.TryGetValue(Key(p), out float until) || Time.time >= until)) reach++;
                }
                if (reach < WildlifeSettings.SchoolsPerPlayer && near < WildlifeSettings.SchoolsAround) wants.Add((p, reach == 0));
            }
            return wants.Count > 0;
        }

        // Before a new school comes, places are collected for a while, round every player by turns: the first that fits is seldom the best.
        void Gather(VoxelWorld world, List<WorldPlayer> players)
        {
            if (!Wanted(players)) { homes.Clear(); return; }
            var who = wants[turn++ % wants.Count].who;
            for (int i = 0; i < Looks; i++)
            {
                // Even over the ring round this player.
                float a = WildlifeSettings.FishMin, b = WildlifeSettings.FishMax, far = Mathf.Sqrt(Mathf.Lerp(a * a, b * b, Random.value)), way = Random.value * Mathf.PI * 2f;
                int x = Mathf.FloorToInt(who.Feet.x + Mathf.Sin(way) * far), z = Mathf.FloorToInt(who.Feet.z + Mathf.Cos(way) * far);
                if (PondFish.Spot(world, x, z, out var spot) && who.Feet.y >= spot.y - 30f) homes.Add((Large(world, spot), spot));
            }
            if (homes.Count > 300) homes.RemoveRange(0, homes.Count - 300);
        }

        // Large water without fish where somebody is heading, or better still two of them, comes first: once they stand by a small lake, all of it is
        // too close for new fish.
        float Good(float large, Vector3 at)
        {
            float good = 0f;
            foreach (var (p, none) in wants)
            {
                var d = at - p.Feet;
                d.y = 0f;
                float far = d.magnitude;
                if (far <= WildlifeSettings.FishMax) good += 1f + Vector3.Dot(Heading(p), d / Mathf.Max(1f, far)) - far / 300f + (none ? .5f : 0f);
            }
            return good <= 0f ? 0f : good + .6f * Lonely(at) + .8f * large;
        }

        bool TryNew(VoxelWorld world, List<WorldPlayer> players)
        {
            Gather(world, players);
            ranked.Clear();
            foreach (var (large, at) in homes)
                if (WorldPlayers.NearestFlat(players, at) >= WildlifeSettings.FishMin && Apart(at)) { float good = Good(large, at); if (good > 0f) ranked.Add((good, at)); }
            ranked.Sort((a, b) => b.good.CompareTo(a.good));
            foreach (var (_, home) in ranked)
            {
                if (WildSight.Late) break;
                if (!Hidden(world, players, home)) { homes.RemoveAll(h => h.at == home); continue; }
                int x = Mathf.FloorToInt(home.x), z = Mathf.FloorToInt(home.z);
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
                homes.Clear();
                Spawned++;
                return true;
            }
            return false;
        }

        // 0: another school is right there. 1: none within a hundred blocks.
        float Lonely(Vector3 at)
        {
            float near = 100f;
            foreach (var s in schools) near = Mathf.Min(near, Flat(s.Home, at));
            return near / 100f;
        }

        // 0: a brook or a puddle. 1: water all round, sixteen blocks to every side.
        static float Large(VoxelWorld world, Vector3 at)
        {
            int wet = 0;
            for (int k = 0; k < 8; k++)
                foreach (float far in new[] { 8f, 16f })
                {
                    var p = at + Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward * far;
                    if (world.TryGetBlock(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y), Mathf.FloorToInt(p.z), out var b) && b == BlockType.Water) wet++;
                }
            return wet / 16f;
        }

        // Which way somebody has been walking: from where they were a few steps ago. Zero for one who stands still.
        Vector3 Heading(WorldPlayer p)
        {
            if (!steps.TryGetValue(Key(p), out var was) || Time.time - was.when > 3f) return Vector3.zero;
            var d = p.Feet - was.from;
            d.y = 0f;
            return d.normalized;
        }

        void Steps(List<WorldPlayer> players, float now)
        {
            foreach (var p in players)
                if (!steps.TryGetValue(Key(p), out var was) || Flat(was.to, p.Feet) > 5f) steps[Key(p)] = (was.to == default ? p.Feet : was.to, p.Feet, now);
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
