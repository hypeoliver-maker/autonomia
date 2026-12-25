using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    public enum SpiderMood : byte { Calm, Alarm, Swarm }

    /// <summary>
    /// A family of cave spiders and the place where they live, up on a wall or the roof. Most of them rest on the walls and
    /// roof around Home; a small hunting spider (SpiderKind.Scout) is out searching, far from the nest, and it is curious: it
    /// goes towards whoever it hears. When it sees a player it does not fight: it creeps closer and peeks for a few seconds,
    /// then runs home (at once if you come at it or hit it) and calls the others. Then all of them come at once (Swarm), each its own
    /// way: over the floor, along the left or right wall, or over the ceiling, and they stay after the player for long.
    /// Kill the hunting spider before it gets home and nobody is warned. Walking right up to the nest, or hurting a resting
    /// spider, wakes them too, for a shorter while. When they lose the player they go home; later a hunting spider goes
    /// out again, if the family still has one.
    /// </summary>
    public sealed class SpiderNest
    {
        public const float RoamRange = 64f;       // how far from home a hunting spider searches
        public const float ScoutSight = 20f;      // how far it sees somebody who is not sneaking
        public const float SenseRange = 36f;      // how far it hears somebody who is not sneaking, and goes to look
        public const float WatchMin = 4f, WatchMax = 7f;   // seconds it looks at you before it goes to tell the others
        public const float WatchFrom = 6.5f;      // as close as it creeps of its own accord
        public const float TooNear = 4.5f;        // come this close and it is off
        // This far from home they give up, and after this long without anyone seeing the player.
        public const float LeaveRange = 48f, HuntLeaveRange = 100f;
        public const float Forget = 9f, HuntForget = 30f;
        const float Scent = 10f, HuntScent = 25f; // after the alarm they know where the player is this long
        const float NewScout = 25f;               // calm this long before the next one goes out
        /// <summary>A hunting spider found the player: the family stays after them for longer and further.</summary>
        public bool Hunted { get; private set; }

        public readonly SurfaceNode Home;
        public readonly List<WildAnimal> Members = new List<WildAnimal>(8);
        public readonly Vector3Int Region;
        public SpiderNestView View;
        public SpiderMood Mood { get; private set; }
        public WildAnimal Scout { get; private set; }
        public WorldPlayer Target { get; private set; }
        /// <summary>Where the swarm believes the player's feet are.</summary>
        public Vector3 LastSeen { get; private set; }
        public Vector3 TargetSpeed { get; private set; }
        /// <summary>Someone sees the player right now (or the scout's word is still fresh).</summary>
        public bool Sure { get; private set; }

        readonly List<SurfaceNode> rests = new List<SurfaceNode>();
        float seenAt, scentUntil, calmSince, nextBite;
        Vector3 lastFeet;
        float lastFeetAt;

        public SpiderNest(VoxelWorld world, SurfaceNode home, Vector3Int region = default)
        {
            Home = home;
            Region = region;
            PickRests(world);
        }

        /// <summary>One hunting spider on its own, no nest and no family (the dwarf kingdom). It sits still and goes for whoever comes near.</summary>
        public static SpiderNest Lonely(VoxelWorld world, SurfaceNode home)
        {
            var n = new SpiderNest(world, home) { Alone = true };
            n.Members.Add(WildAnimal.SpawnSpider(n, home, SpiderKind.Scout));
            return n;
        }
        public bool Alone { get; private set; }

        /// <summary>Makes the spiders: count in all, the last 'weavers' of them web spiders, the 'scouts' before those
        /// small hunting spiders, the rest the big melee kind. A lone spider (tests) is a big one. The first sits on the
        /// nest itself and stays there, so walking up to the nest always finds somebody home.</summary>
        public void Populate(int count, int weavers, int scouts = -1)
        {
            if (scouts < 0) scouts = count > 1 ? 1 : 0;
            for (int i = 0; i < count; i++)
            {
                var kind = i >= count - weavers ? SpiderKind.Weaver : i >= count - weavers - scouts ? SpiderKind.Scout : SpiderKind.Hunter;
                Members.Add(WildAnimal.SpawnSpider(this, Rest(i), kind));
            }
            calmSince = Time.time;
            SendScout();
        }

        // Spots around home, spread over floor, walls and ceiling and not on top of each other.
        void PickRests(VoxelWorld world)
        {
            var near = new List<SurfaceNode>();
            var far = new List<int>();
            SpiderGrid.Flood(world, Home, 10, 1500, near, far);
            rests.Add(Home);
            for (int wanted = 1; wanted < 10; wanted++)
            {
                int best = -1;
                float bestScore = 0f;
                for (int i = 1; i < near.Count; i++)
                {
                    var n = near[i];
                    float gap = float.MaxValue;
                    int same = 0;
                    foreach (var r in rests) { gap = Mathf.Min(gap, (r.Point - n.Point).sqrMagnitude); if (r.Face == n.Face) same++; }
                    if (gap < 2.2f || !Roomy(world, n)) continue;
                    // Walls and roof for preference; the floor only when there is little else.
                    float like = n.Face == SpiderGrid.Floor ? 0f : 9f;
                    float score = 10f - far[i] - same * 3.5f + Random.value * 2f + 20f + like;
                    if (score > bestScore) { bestScore = score; best = i; }
                }
                if (best < 0) break;
                rests.Add(near[best]);
            }
        }

        // The faces beside it are flat too, so the legs have something to stand on.
        internal static bool Roomy(VoxelWorld world, SurfaceNode n, int sides = 3)
        {
            int flat = 0;
            for (int t = 0; t < 6; t++)
                if (t >> 1 != n.Face >> 1 && SpiderGrid.Stands(world, n.Cell + SpiderGrid.Dir[t], n.Face)) flat++;
            return flat >= sides && SpiderGrid.Open(world, n.Cell) && SpiderGrid.Bare(world, n.Cell, n.Face) && SpiderGrid.Solid(world, n.Cell - SpiderGrid.Dir[n.Face]) && SpiderGrid.Open(world, n.Cell + SpiderGrid.Dir[n.Face]);
        }

        public SurfaceNode Rest(int i) => rests[i % rests.Count];
        public SurfaceNode AnyRest() => rests[Random.Range(0, rests.Count)];

        public void Remove(WildAnimal a)
        {
            Members.Remove(a);
            if (Scout == a) { Scout = null; calmSince = Time.time; }
        }

        // Only hunting spiders go out. Without one left the family waits at home.
        void SendScout()
        {
            var pick = Members.Find(a => a.Spider == SpiderKind.Scout);
            if (pick == null) return;
            Scout = pick;
            pick.Brain.GoScouting();
        }

        /// <summary>How far a calm spider notices somebody who is not sneaking.</summary>
        public float NoticeRange(WildAnimal a) => a == Scout ? ScoutSight : Alone ? 12f : 7.5f;

        /// <summary>Called a few times a second: who sees whom, and what the family does about it.</summary>
        public void Think(VoxelWorld world, List<WorldPlayer> players, float now)
        {
            if (Members.Count == 0) return;
            bool seen = false;
            float best = float.MaxValue;
            foreach (var who in players)
            {
                if (who.Ignored) continue;
                bool mine = Mood != SpiderMood.Calm && who.Remote == Target.Remote;
                foreach (var a in Members)
                {
                    if (a == null || a.Health <= 0) continue;
                    float range = Mood != SpiderMood.Calm ? 26f : NoticeRange(a) * who.SeenFrom;
                    // To their middle, not their feet: a family up on a high roof must still notice who walks under it.
                    float d = (a.transform.position - (who.Feet + Vector3.up)).magnitude;
                    // Stay on the same player unless another one is clearly closer.
                    if (d > range || (mine ? d - 5f : d) >= best || !a.CanSee(world, who.Eye)) continue;
                    best = mine ? d - 5f : d;
                    if (Mood == SpiderMood.Calm)
                    {
                        if (a == Scout) { Notice(who, now); a.Brain.Spot(who); }
                        else { Notice(who, now); Raise(who, now); }
                        seen = true;
                        break;
                    }
                    if (Target.Remote != who.Remote) TargetSpeed = Vector3.zero;
                    Notice(who, now);
                    seen = true;
                }
            }
            if (Mood == SpiderMood.Calm)
            {
                if (Scout == null && Members.Count > 1 && now - calmSince > NewScout) SendScout();
                return;
            }

            // The player the swarm is after, as he is now (gone, dead or in dev mode: over).
            bool there = false;
            foreach (var who in players)
            {
                if (who.Remote != Target.Remote || who.Ignored) continue;
                there = true;
                if (!seen && now < scentUntil) { Notice(who, now); seen = true; }
                break;
            }
            Sure = seen;
            bool allUp = true;
            foreach (var a in Members) if (a.Brain.Waking) allUp = false;
            if (Mood == SpiderMood.Alarm && allUp) Mood = SpiderMood.Swarm;
            float leave = Hunted ? HuntLeaveRange : LeaveRange;
            if (!there || now - seenAt > (Hunted ? HuntForget : Forget) || (LastSeen - Home.Point).sqrMagnitude > leave * leave) Calm(now);
        }

        void Notice(WorldPlayer who, float now)
        {
            if (Target.Remote == who.Remote && now > lastFeetAt && now - lastFeetAt < .6f)
                TargetSpeed = Vector3.ClampMagnitude(Vector3.Lerp(TargetSpeed, (who.Feet - lastFeet) / (now - lastFeetAt), .6f), 8f);
            if (now > lastFeetAt) { lastFeet = who.Feet; lastFeetAt = now; }
            Target = who;
            LastSeen = who.Feet;
            seenAt = now;
        }

        /// <summary>Every spider up, one after the other, and then at the player.</summary>
        public void Raise(WorldPlayer who, float now)
        {
            if (Mood != SpiderMood.Calm) return;
            Mood = SpiderMood.Alarm;
            // Did a hunting spider bring the news?
            Hunted = Scout != null && (Scout.Brain.State == SpiderBrain.Doing.Startled || Scout.Brain.State == SpiderBrain.Doing.Watching || Scout.Brain.State == SpiderBrain.Doing.RunHome);
            Scout = null;
            Target = who;
            Notice(who, now);
            Sure = true;
            scentUntil = now + (Hunted ? HuntScent : Scent);
            // One of each way in turn, so every swarm comes from all sides.
            int way = Random.Range(0, 4);
            foreach (var a in Members)
            {
                float far = (a.transform.position - Home.Point).magnitude;
                a.Brain.Wake(.35f + Mathf.Min(far, 12f) * .05f + Random.value * .55f, (SpiderWay)(way++ % 4));
            }
        }

        /// <summary>A spider was hurt: the family knows where it came from.</summary>
        public void Hurt(WildAnimal a, float now)
        {
            if (Mood != SpiderMood.Calm) { scentUntil = Mathf.Max(scentUntil, now + 4f); return; }
            if (a == Scout && a.Health <= 0) return;       // killed before it could tell anyone
            WorldPlayer near = default;
            float best = 24f * 24f;
            bool found = false;
            foreach (var who in WorldPlayers.All())
            {
                float d = (who.Feet - a.transform.position).sqrMagnitude;
                if (who.Ignored || d >= best) continue;
                best = d; near = who; found = true;
            }
            if (!found) return;
            if (a == Scout) { Notice(near, now); a.Brain.Spot(near); a.Brain.Alarmed(); }
            else Raise(near, now);
        }

        void Calm(float now)
        {
            Mood = SpiderMood.Calm;
            Sure = false;
            Hunted = false;
            calmSince = now;
            foreach (var a in Members) a.Brain.GoHome();
        }

        // ---- the fight -------------------------------------------------------------------------------------------

        /// <summary>Only the nearest few go in; the rest circle and take over when one has bitten.</summary>
        public bool MayClose(WildAnimal me, float score)
        {
            int ahead = 0;
            foreach (var a in Members)
                if (a != me && a.Spider != SpiderKind.Weaver && a.Brain.Closing && a.Brain.Score < score) ahead++;
            return ahead < CombatSettings.NestBiters;
        }

        /// <summary>This biting spider's place in the ring round the player: a compass angle that slowly turns.</summary>
        public float Slot(WildAnimal me, float now)
        {
            int mine = 0, all = 0;
            foreach (var a in Members)
            {
                if (a.Spider == SpiderKind.Weaver) continue;
                if (a == me) mine = all;
                all++;
            }
            return Mathf.Repeat(mine * 360f / Mathf.Max(1, all) + now * 24f, 360f);
        }

        public bool TakeBite(float now)
        {
            if (now < nextBite) return false;
            nextBite = now + (Members.Count > 1 ? CombatSettings.NestBiteGap : 0f);   // a lone spider keeps its own pace
            return true;
        }

        // ---- searches are spread out: one route a frame for all nests together --------------------------------------

        static int searchFrame = -1;
        public static bool MaySearch()
        {
            if (searchFrame == Time.frameCount) return false;
            searchFrame = Time.frameCount;
            return true;
        }
    }
}
