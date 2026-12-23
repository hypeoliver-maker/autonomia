using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    public enum BandMood { Calm, Alarm, Search }

    /// <summary>
    /// Goblins that belong together (Oliver: goblins mostly don't like to be alone).
    /// - A search party (Roams) walks through the world behind its leader, stops to look around, and takes breaks round a
    ///   campfire, mostly in forests. A camp stays at its fire in a cave: some sit and chat, some wander about.
    /// - Whoever spots you shouts. Friends in earshot come running even if they can't see you, swordsmen spread out to
    ///   come at you from several sides, and when you get away they look for you for a while before going back.
    /// - Most goblins are shy (Goblin.Shy): when the last friend falls they run, to other goblins if there are any near,
    ///   and bring those back with them. A shy goblin that is alone and calm looks for a band to join.
    /// Goblin.cs keeps the body and GoblinBrains.cs the fighting; a band only says where to walk when calm, and bends the
    /// fighters' steps a little. Bands live on the game that runs the goblins (single player or host).
    /// </summary>
    public sealed class GoblinBand
    {
        public static readonly List<GoblinBand> All = new List<GoblinBand>();

        // Hearing. A shout reaches the whole band this far, and any other goblins closer by.
        public const float Earshot = 24f, OthersEarshot = 16f, GuardEarshot = 10f;
        public const float FriendRange = 40f;
        public const int Largest = 7;
        const float SearchTime = 14f;
        const float Radius = 7f;             // how far a camp goblin wanders from the fire

        public readonly List<Goblin> Members = new List<Goblin>();
        public readonly bool Roams;
        /// <summary>Camps: the fire. Parties: where they last rested.</summary>
        public Vector3 Home { get; private set; }
        public BandMood Mood { get; private set; }
        public bool Resting { get; private set; }
        public Campfire Fire { get; private set; }
        /// <summary>The most members it ever had: one left of several is a goblin that lost its friends.</summary>
        public int Peak { get; private set; }
        /// <summary>For tests: shouts, breaks taken, friends who joined.</summary>
        public int Shouts { get; private set; }
        public int Rests { get; private set; }
        public int Joined { get; private set; }

        readonly List<Vector3> seats = new List<Vector3>();
        readonly List<Vector3> trail = new List<Vector3>();      // where the leader walked, newest last
        readonly List<Vector3Int> probe = new List<Vector3Int>();
        Vector3 goal, heading, lastKnown, lookAt;
        bool hasGoal;
        int failures;
        float now, marched, restAfter, restUntil, pauseUntil, goalTimer, nextLook, searchUntil, nextTalk, emptyFor;
        float goalLeft;

        public GoblinBand(bool roams, Vector3 home)
        {
            Roams = roams;
            Home = home;
            float a = Random.Range(0f, Mathf.PI * 2f);
            heading = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
            restAfter = Random.Range(25f, 60f);
            nextTalk = Random.Range(1f, 5f);
            All.Add(this);
        }

        public Goblin Leader => Members.Count > 0 ? Members[0] : null;
        public bool Alone => Members.Count == 1;

        public void Add(Goblin g)
        {
            if (g == null || g.Band == this) return;
            if (g.Band != null) { g.Band.Members.Remove(g); if (Members.Count > 0) Joined++; }
            g.Band = this;
            g.Social = new Goblin.SocialState();
            // The elite leads, otherwise whoever was first.
            if (g.Kind == GoblinKind.Elite) Members.Insert(0, g); else Members.Add(g);
            Peak = Mathf.Max(Peak, Members.Count);
        }

        public void Remove(Goblin g) => Members.Remove(g);

        /// <summary>One update of every band. The spawner calls it; tests without the spawner call it themselves.</summary>
        public static void TickAll(VoxelWorld world, List<WorldPlayer> players, float dt)
        {
            for (int i = All.Count - 1; i >= 0; i--)
            {
                var b = All[i];
                b.Members.RemoveAll(g => g == null || g.Health <= 0);
                if (b.Members.Count == 0)
                {
                    b.emptyFor += dt;
                    if (b.Fire == null || b.emptyFor > 12f) { b.Close(); }
                    continue;
                }
                b.emptyFor = 0f;
                b.Think(world, players, dt);
            }
        }

        /// <summary>Forget the band and put its fire out (its goblins are left as they are).</summary>
        public void Close()
        {
            if (Fire != null) Fire.PutOut();
            Fire = null;
            All.Remove(this);
        }

        public static void CloseAll() { while (All.Count > 0) All[All.Count - 1].Close(); }

        /// <summary>Lights the camp's fire at home and works out the seats round it.</summary>
        public void MakeCamp(VoxelWorld world)
        {
            Seats(world, Home, seats);
            if (Fire == null) Fire = Campfire.Create(Home);
        }

        static void Seats(VoxelWorld world, Vector3 fire, List<Vector3> into)
        {
            into.Clear();
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                var p = fire + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * 1.55f;
                if (GoblinPath.Ground(world, p, 1, out var c) && Mathf.Abs(c.y + .01f - fire.y) < 1.1f && GoblinPath.Straight(world, fire, new Vector3(p.x, c.y + .01f, p.z)))
                    into.Add(new Vector3(p.x, c.y + .01f, p.z));
            }
        }

        // ---- alarm ------------------------------------------------------------------------------------------------------------

        void Think(VoxelWorld world, List<WorldPlayer> players, float dt)
        {
            now += dt;
            if (now >= nextLook)
            {
                nextLook = now + .2f;
                Goblin seer = null;
                bool busy = false;
                foreach (var g in Members)
                {
                    if (g.Hunting && (seer == null || !seer.Hunting)) seer = g;
                    busy |= g.HasQuarry;
                }
                if (seer != null)
                {
                    if (Mood != BandMood.Alarm)
                    {
                        Mood = BandMood.Alarm;
                        StopRest();
                        Shouts++;
                        seer.Shout();
                        Call(world, seer, OthersEarshot, false);
                    }
                    lastKnown = seer.Quarry.Feet;
                    foreach (var g in Members)
                        if (!g.Hunting && (g.transform.position - seer.transform.position).sqrMagnitude < Earshot * Earshot)
                            g.Hear(seer.Quarry, lastKnown, Random.Range(.25f, .9f));
                }
                else if (busy)
                {
                    // Nobody sees you, but a friend from another band told them where you were.
                    if (Mood != BandMood.Alarm) { Mood = BandMood.Alarm; StopRest(); }
                    foreach (var g in Members) if (g.HasQuarry) lastKnown = g.LastKnown;
                }
                else if (Mood == BandMood.Alarm)
                {
                    Mood = BandMood.Search;
                    searchUntil = now + SearchTime;
                    foreach (var g in Members) g.Social.Until = 0f;
                }
                else if (Mood == BandMood.Search && now >= searchUntil)
                {
                    Mood = BandMood.Calm;
                    hasGoal = false;
                    trail.Clear();
                    foreach (var g in Members) g.Social.Until = 0f;
                }
            }
            if (Mood != BandMood.Calm) return;
            if (Roams) { if (Resting) Rest(); else March(world, players, dt); }
            Chat();
        }

        /// <summary>A shout: goblins of other bands (or none) close by hear it too. Guards only if they can see the shouter.</summary>
        public static void Call(VoxelWorld world, Goblin from, float range, bool needSight)
        {
            Vector3 at = from.transform.position;
            foreach (var g in Goblin.All)
            {
                if (g == null || g == from || g.Remote || g.Hunting || from.Band != null && g.Band == from.Band) continue;
                bool guard = g.SiteGuard || needSight;
                float r = guard ? Mathf.Min(range, GuardEarshot) : range;
                if ((g.transform.position - at).sqrMagnitude > r * r) continue;
                if (guard && !Goblin.Sees(world, at + Vector3.up * 1.45f, g.transform.position + Vector3.up * 1.45f)) continue;
                g.Hear(from.Quarry, from.Quarry.Feet, Random.Range(.4f, 1.2f));
            }
        }

        // ---- the search party on the march ---------------------------------------------------------------------------------------

        void March(VoxelWorld world, List<WorldPlayer> players, float dt)
        {
            var leader = Members[0];
            Vector3 at = leader.transform.position;
            marched += dt;
            if (trail.Count == 0 || (trail[trail.Count - 1] - at).sqrMagnitude > .25f)
            {
                trail.Add(at);
                if (trail.Count > 60) trail.RemoveAt(0);
            }
            if (now < pauseUntil) return;
            if (hasGoal)
            {
                Vector3 left = goal - at; left.y = 0f;
                goalTimer -= dt;
                if (left.magnitude < 1.6f)
                {
                    hasGoal = false;
                    Pause();
                    if (marched >= restAfter)
                    {
                        var biome = world.Generator.Biomes.At(Mathf.FloorToInt(at.x), Mathf.FloorToInt(at.z));
                        bool forest = biome == Biome.OakForest || biome == Biome.SpruceForest;
                        if (forest || Random.value < .4f) TryRest(world, at);
                    }
                }
                else if (goalTimer <= 0f)
                {
                    // No nearer than 6 seconds ago: somewhere else then.
                    if (left.magnitude > goalLeft - 1.5f && !Straggling()) { hasGoal = false; heading = -heading; }
                    goalLeft = left.magnitude;
                    goalTimer = 6f;
                }
                return;
            }
            if (GoblinPath.MaySearch()) PickGoal(world, players, at);
        }

        void Pause()
        {
            pauseUntil = now + Random.Range(1.2f, 3.5f);
            lookAt = Quaternion.Euler(0f, Random.Range(-110f, 110f), 0f) * heading;
        }

        void PickGoal(VoxelWorld world, List<WorldPlayer> players, Vector3 at)
        {
            // Onwards, more or less. Far from every player it tends to turn their way: it is searching for someone.
            Vector3 way = heading;
            float spread = Mathf.Min(70f + failures * 15f, 180f);
            Vector3 near = default; float best = float.MaxValue;
            foreach (var p in players) { float d = (p.Feet - at).sqrMagnitude; if (d < best) { best = d; near = p.Feet; } }
            if (best < float.MaxValue && best > 42f * 42f && Random.value < .7f) { way = near - at; way.y = 0f; way.Normalize(); spread = Mathf.Min(50f + failures * 15f, 180f); }
            Vector3 dir = Quaternion.Euler(0f, Random.Range(-spread, spread), 0f) * way;
            Vector3 to = at + dir * Random.Range(14f, Mathf.Max(16f, 28f - failures * 1.5f));
            int x = Mathf.FloorToInt(to.x), z = Mathf.FloorToInt(to.z);
            failures++;
            if (!SurfaceSpot(world, x, z, out var cell)) return;
            to = GoblinPath.Feet(cell);
            if (!GoblinPath.Straight(world, at, to) && !GoblinPath.Find(world, at, to, 2500, probe)) return;
            failures = 0;
            goal = to;
            goalLeft = float.MaxValue;
            goalTimer = 6f;
            hasGoal = true;
            heading = dir;
        }

        /// <summary>A dry place to stand on the ground of this column (not a treetop, not a roof).</summary>
        public static bool SurfaceSpot(VoxelWorld world, int x, int z, out Vector3Int cell)
        {
            cell = default;
            if (x < 2 || z < 2 || x >= WorldSettings.SizeBlocks - 2 || z >= WorldSettings.SizeBlocks - 2 || !world.IsStreamed(x / Chunk.S, z / Chunk.S)) return false;
            int height = world.Generator.Height(x, z);
            for (int y = height + 2; y >= height; y--)
            {
                cell = new Vector3Int(x, y, z);
                if (GoblinPath.Stands(world, cell)) return HalfBlocks.Sink(world, x, y, z) == 0f;   // not over a half block: a camp fire would hang in the air
            }
            return false;
        }

        bool Straggling()
        {
            Vector3 at = Members[0].transform.position;
            foreach (var g in Members) if ((g.transform.position - at).sqrMagnitude > 9f * 9f) return true;
            return false;
        }

        // ---- breaks ------------------------------------------------------------------------------------------------------------

        /// <summary>Looks for a flat place for a fire near here; sits down there if it finds one.</summary>
        public bool TryRest(VoxelWorld world, Vector3 at, float seconds = 0f)
        {
            int need = Mathf.Min(Members.Count, 4);
            for (int i = 0; i < 24; i++)
            {
                var off = Random.insideUnitCircle * (2f + i * .25f);
                if (!SurfaceSpot(world, Mathf.FloorToInt(at.x + off.x), Mathf.FloorToInt(at.z + off.y), out var c)) continue;
                var spot = GoblinPath.Feet(c);
                Seats(world, spot, seats);
                if (seats.Count < need) continue;
                Home = spot;
                Resting = true;
                Rests++;
                restUntil = now + (seconds > 0f ? seconds : Random.Range(35f, 70f));
                foreach (var g in Members) g.Social = new Goblin.SocialState();
                return true;
            }
            restAfter = marched + 15f;
            return false;
        }

        void Rest()
        {
            if (Fire == null)
                foreach (var g in Members) if (g.Sitting) { Fire = Campfire.Create(Home); break; }
            if (now >= restUntil) StopRest();
        }

        void StopRest()
        {
            if (!Resting) return;
            Resting = false;
            marched = 0f;
            restAfter = Random.Range(45f, 100f);
            trail.Clear();
            if (Fire != null) Fire.PutOut();
            Fire = null;
        }

        void Chat()
        {
            nextTalk -= Time.deltaTime;
            if (nextTalk > 0f) return;
            nextTalk = Random.Range(2.5f, 6f);
            int sitting = 0;
            foreach (var g in Members) if (g.Sitting) sitting++;
            if (sitting < 2) return;
            int pick = Random.Range(0, sitting);
            foreach (var g in Members) if (g.Sitting && pick-- == 0) { g.Gesture(Random.value < .4f); break; }
        }

        // ---- what one calm goblin does ---------------------------------------------------------------------------------------------

        /// <summary>Where a goblin that hunts nobody walks now: a flat direction, its pace in blocks a second, and which way
        /// to look when it stands (zero: as it walks).</summary>
        public Vector3 Calm(VoxelWorld world, Goblin g, Vector3 me, out float pace, out Vector3 face)
        {
            face = default;
            pace = 1.5f;
            if (Mood == BandMood.Search && (lastKnown - me).sqrMagnitude < 40f * 40f && (Roams || (lastKnown - Home).sqrMagnitude < 34f * 34f))
            {
                pace = 2.3f;
                return Potter(world, g, me, lastKnown, 9f, .3f, 1.4f, ref face);
            }
            if (Mood == BandMood.Alarm)      // a friend saw someone, and it has not got the message yet
            {
                face = lastKnown - me;
                return Vector3.zero;
            }
            if (g.Shy && Alone && SeekFriends(world, g, me, out var way)) { pace = 2.4f; return way; }
            if (g.Band != this) return Vector3.zero;          // just joined another band
            if (Roams && !Resting) return Follow(world, g, me, out pace, ref face);

            // At the fire: a seat for some of the time (all but one lookout on a break), a stroll otherwise.
            ref var s = ref g.Social;
            int seat = Members.IndexOf(g);
            bool lookout = Roams && Members.Count >= 3 && seat == Members.Count - 1;
            if (g.Now >= s.ShiftUntil)
            {
                s.ShiftUntil = g.Now + Random.Range(14f, 34f);
                s.Sits = Roams ? !lookout : Random.value < .62f;
            }
            if (s.Sits && seat < seats.Count)
            {
                Vector3 to = seats[seat] - me; to.y = 0f;
                if (to.magnitude < .35f)
                {
                    g.Sit();
                    face = Home - me;
                    return Vector3.zero;
                }
                return g.Go(world, seats[seat], .2f);
            }
            return Potter(world, g, me, Home, Roams ? 5f : Radius, 1f, 5f, ref face);
        }

        /// <summary>Strolls between random places round a point, standing a while at each.</summary>
        static Vector3 Potter(VoxelWorld world, Goblin g, Vector3 me, Vector3 round, float radius, float waitMin, float waitMax, ref Vector3 face)
        {
            ref var s = ref g.Social;
            if (g.Now >= s.Until)
            {
                s.Until = g.Now + 1f;
                for (int i = 0; i < 6; i++)
                {
                    var off = Random.insideUnitCircle * radius;
                    if (off.sqrMagnitude < 2.6f * 2.6f && radius > 4f) continue;           // not through the fire
                    if (!GoblinPath.Ground(world, round + new Vector3(off.x, 0f, off.y), 3, out var c)) continue;
                    s.Spot = GoblinPath.Feet(c);
                    s.Until = g.Now + 9f;
                    s.Waiting = false;
                    break;
                }
            }
            Vector3 to = s.Spot - me; to.y = 0f;
            if (s.Waiting || s.Spot == default || to.magnitude < .6f)
            {
                if (!s.Waiting) { s.Waiting = true; s.Until = g.Now + Random.Range(waitMin, waitMax); s.Look = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward; }
                face = s.Look;
                return Vector3.zero;
            }
            return g.Go(world, s.Spot, .4f);
        }

        Vector3 Follow(VoxelWorld world, Goblin g, Vector3 me, out float pace, ref Vector3 face)
        {
            int i = Members.IndexOf(g);
            if (i == 0)
            {
                pace = 1.75f;
                if (now < pauseUntil || !hasGoal) { face = now < pauseUntil ? lookAt : heading; return Vector3.zero; }
                if (Straggling()) { face = Members[Members.Count - 1].transform.position - me; return Vector3.zero; }
                return g.Go(world, goal, .5f);
            }
            // In the leader's footsteps, two by two and a little loose.
            float back = 1.5f + (i - 1) / 2 * 1.6f + (i % 2) * .35f;
            var leader = Members[0].transform.position;
            Vector3 spot = leader, last = leader;
            float along = 0f;
            for (int k = trail.Count - 1; k >= 0 && along < back; k--)
            {
                along += Vector3.Distance(trail[k], last);
                last = spot = trail[k];
            }
            Vector3 ahead = leader - spot; ahead.y = 0f;
            if (ahead.sqrMagnitude < .04f) ahead = heading;
            Vector3 beside = new Vector3(ahead.z, 0f, -ahead.x).normalized * (i % 2 == 0 ? .8f : -.8f);
            if (GoblinPath.Straight(world, spot, spot + beside)) spot += beside;
            Vector3 to = spot - me; to.y = 0f;
            float d = to.magnitude;
            pace = Mathf.Clamp(1.2f + d * .45f, 1.3f, 3.2f);
            if (d < .45f || now < pauseUntil && d < 1.6f) { pace = 0f; face = now < pauseUntil ? Quaternion.Euler(0f, i * 97f, 0f) * lookAt : ahead; return Vector3.zero; }
            return g.Go(world, spot, .3f);
        }

        // ---- not wanting to be alone ----------------------------------------------------------------------------------------------

        /// <summary>The nearest other goblin worth running to (not a structure's guard: those stay at their post).</summary>
        public static Goblin NearestFriend(Goblin g, float range)
        {
            Goblin best = null;
            float bestSq = range * range;
            Vector3 me = g.transform.position;
            foreach (var o in Goblin.All)
            {
                if (o == null || o == g || o.Remote || o.SiteGuard || o.Health <= 0 || o.Band != null && (o.Band == g.Band || o.Band.Members.Count >= Largest)) continue;
                Vector3 d = o.transform.position - me;
                if (Mathf.Abs(d.y) > 14f || d.sqrMagnitude > bestSq) continue;
                best = o; bestSq = d.sqrMagnitude;
            }
            return best;
        }

        static void Join(Goblin g, Goblin friend)
        {
            if (friend.Band == null) new GoblinBand(true, friend.transform.position).Add(friend);
            friend.Band.Add(g);
        }

        bool SeekFriends(VoxelWorld world, Goblin g, Vector3 me, out Vector3 way)
        {
            way = default;
            ref var s = ref g.Social;
            if (g.Now >= s.NextSeek)
            {
                s.NextSeek = g.Now + 3f;
                s.Friend = g.Now < s.GiveUpUntil ? null : NearestFriend(g, FriendRange);
                if (s.Friend == null) s.SeekSince = g.Now;
                else if (g.Now - s.SeekSince > 45f) { s.Friend = null; s.GiveUpUntil = g.Now + 60f; }
            }
            if (s.Friend == null || s.Friend.Health <= 0) return false;
            Vector3 to = s.Friend.transform.position - me;
            if (to.sqrMagnitude < 3.5f * 3.5f) { Join(g, s.Friend); return false; }
            way = g.Go(world, s.Friend.transform.position, 2f);
            return way != Vector3.zero;
        }

        /// <summary>One blade at a time: a crowd strikes in turns, so a swarm hurts but doesn't kill in a blink.</summary>
        public bool MayStrike()
        {
            if (now < nextStrike) return false;
            nextStrike = now + StrikeGap;
            return true;
        }
        const float StrikeGap = 1.3f;
        float nextStrike;

        // ---- fighting together -----------------------------------------------------------------------------------------------------

        /// <summary>Bends a fighter's step: a frightened goblin runs, one that only heard about you finds its way to you,
        /// swordsmen spread to come from several sides, and nobody stands inside a friend.</summary>
        public Vector3 Fight(VoxelWorld world, Goblin g, in GoblinSense s, Vector3 wish, ref bool careful)
        {
            Vector3 me = g.transform.position;
            if (Fear(world, g, s, me, out var run)) { careful = false; return run; }
            if (g.Shouting) return Vector3.zero;
            if (!s.Sees && s.Dist > 1.5f && wish.sqrMagnitude > .01f && g.Fuse < 0f)
            {
                Vector3 way = g.Go(world, s.Target, 1f);
                if (way != Vector3.zero) { wish = way * Mathf.Max(wish.magnitude, .9f); careful = false; }
            }
            else if (s.Sees && s.Dist > 1.5f && g.Fuse < 0f && Vector3.Dot(wish, s.Dir) > .55f * wish.magnitude && Around(world, g, s, out var round))
            {
                // It sees you past a corner it can't walk through: round it, not against it.
                wish = round * Mathf.Max(wish.magnitude, .6f);
            }
            else if (s.Sees && s.Dist > 3f && (g.Kind == GoblinKind.Warrior || g.Kind == GoblinKind.Elite) && Vector3.Dot(wish, s.Dir) > .7f)
            {
                int order = 0;
                foreach (var o in Members)
                {
                    if (o == g) break;
                    if (o.Kind == GoblinKind.Warrior || o.Kind == GoblinKind.Elite) order++;
                }
                if (order > 0)
                {
                    float turn = (order % 2 == 1 ? 1f : -1f) * (order < 3 ? 42f : 68f) * Mathf.Clamp01((s.Dist - 3f) / 3f);
                    Vector3 turned = Quaternion.Euler(0f, turn, 0f) * wish;
                    // Only where it can walk and keeps you in sight: not back behind the corner it just came round.
                    if (GoblinPath.Straight(world, me, me + turned.normalized * 1.6f) && Goblin.Sees(world, me + turned.normalized * 1.6f + Vector3.up * 1.45f, s.Prey.Eye)) wish = turned;
                }
            }
            Vector3 apart = default;
            foreach (var o in Members)
            {
                if (o == g) continue;
                Vector3 d = me - o.transform.position;
                if (Mathf.Abs(d.y) > 1.5f) continue;
                d.y = 0f;
                float m = d.magnitude;
                if (m < 1f) apart += (m > .01f ? d / m : new Vector3(g.NetId % 2 * 2 - 1, 0f, .3f)) * (1f - m);
            }
            // A friend in the way pushes it aside, never back: one standing in a gap would keep the others out.
            if (wish.sqrMagnitude > .01f)
            {
                var ahead = wish.normalized;
                float back = Vector3.Dot(apart, ahead);
                if (back < 0f) apart -= ahead * back;
            }
            return wish + apart * .9f;
        }

        /// <summary>The way round whatever stands between a goblin and the player it sees; false if it can walk straight there.</summary>
        static bool Around(VoxelWorld world, Goblin g, in GoblinSense s, out Vector3 way)
        {
            way = g.Go(world, s.Target, 1f);
            return way != Vector3.zero && Vector3.Dot(way, s.Dir) < .97f;
        }

        bool Fear(VoxelWorld world, Goblin g, in GoblinSense s, Vector3 me, out Vector3 run)
        {
            run = default;
            ref var f = ref g.Social;
            if (!f.Scared)
            {
                if (!g.Shy || !Alone || Peak < 2 || f.WasScared || g.Fuse >= 0f) return false;
                f.Scared = f.WasScared = true;
                f.Friend = NearestFriend(g, FriendRange);
                f.ScaredUntil = g.Now + (f.Friend != null ? 16f : 5f);
                f.CheckAt = g.Now + 1f;
                f.From = me;
                g.Yelp();
            }
            if (f.Friend != null && (f.Friend.Health <= 0 || f.Friend.Band == this)) f.Friend = null;
            bool stop = g.Now >= f.ScaredUntil || f.Friend == null && s.Dist > 20f;
            if (g.Now >= f.CheckAt)
            {
                Vector3 moved = me - f.From; moved.y = 0f;
                stop |= moved.magnitude < .5f;                       // cornered: then it fights
                f.CheckAt = g.Now + 1f;
                f.From = me;
            }
            if (stop) { f.Scared = false; return false; }
            if (f.Friend != null)
            {
                Vector3 to = f.Friend.transform.position - me;
                if (to.sqrMagnitude < 5f * 5f)
                {
                    // Found them: everyone hears where you are, and it comes back with them.
                    var friend = f.Friend;
                    var who = g.Quarry;
                    f.Scared = false;
                    Join(g, friend);
                    g.Social.WasScared = true;
                    g.Shout();
                    g.Hear(who, s.Target, 0f);
                    foreach (var o in friend.Band.Members) if (o != g) o.Hear(who, s.Target, Random.Range(.3f, 1f));
                    return false;
                }
                run = g.Go(world, f.Friend.transform.position, 2f);
            }
            if (run == Vector3.zero) run = -s.Dir + s.Side * (Mathf.Sin(g.Now * 1.7f) * .4f);
            run = run.normalized * 1.25f;
            return true;
        }
    }
}
