using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>What a bear, a lone wolf or a wolf pack is doing. From Warn on it has a player on its mind.</summary>
    public enum WildMood : byte { Stand, Walk, Rest, Warn, Attack, Flee }

    /// <summary>
    /// One encounter: a bear, a shy lone wolf, or a pack. The members share one mood, one walk and one player.
    /// A mood always lasts a moment and has a wider way out than in, so they never flicker between two of them.
    /// </summary>
    public sealed class WildlifeGroup
    {
        public readonly List<WildAnimal> Members = new List<WildAnimal>(4);
        public readonly bool Bear, Pack;
        /// <summary>A polar bear: everything a bear does, from further away, sooner and for longer (WildlifeSettings).</summary>
        public readonly bool Polar;
        /// <summary>When it howls next (WildHowl.cs).</summary>
        internal float NextHowl;
        /// <summary>A dire wolf: the beast master that called it (Combat/BeastMaster.cs). It hunts like any wolf, but it is never shy, also alone.</summary>
        public Goblin Master { get => master; set { master = value; Dire = true; } }
        public bool Dire { get; internal set; }
        Goblin master;
        public WildMood Mood { get; private set; }
        public bool Alert => Mood >= WildMood.Warn;
        public WorldPlayer Target { get; private set; }
        public Vector3 Destination { get; private set; }
        /// <summary>Pack: spread out round the player and now going in.</summary>
        public bool Closing { get; private set; }
        /// <summary>How often the mood changed (for tests).</summary>
        public int Changes { get; private set; }
        public Vector3 Home { get => home; set { home = value; hasHome = true; } }

        Vector3 home;
        bool hasHome, gathering;
        int fallen, slotted;
        float since, until, lastSeen, lastContact, leaveUntil;

        public WildlifeGroup(bool bear, bool pack, bool polar = false)
        {
            Bear = bear;
            Pack = pack;
            Polar = bear && polar;
        }

        float TooClose => Polar ? WildlifeSettings.PolarTooClose : WildlifeSettings.BearTooClose;
        float Patience => Polar ? WildlifeSettings.PolarPatience : WildlifeSettings.BearPatience;

        /// <summary>How far away it minds somebody who is not sneaking.</summary>
        public float NoticeRange => Polar ? WildlifeSettings.PolarNotice : Bear ? WildlifeSettings.BearNotice : Shy ? WildlifeSettings.LoneNotice : WildlifeSettings.PackNotice;

        // The last one of a pack has lost its nerve.
        bool Shy => !Bear && !Dire && (!Pack || fallen > 0 && Members.Count == 1);

        void Go(WildMood mood, float now, float seconds = 0f)
        {
            if (mood != Mood) Changes++;
            Mood = mood;
            since = now;
            until = now + seconds;
            if (mood == WildMood.Attack) { lastContact = lastSeen = now; Closing = false; slotted = 0; }
            if (mood == WildMood.Warn || mood == WildMood.Flee) lastSeen = now;
        }

        void GiveUp(float now)
        {
            leaveUntil = Dire ? 0f : now + WildlifeSettings.LeaveAlone;
            Destination = Dire && master != null ? master.transform.position : home;
            Spread();
            Go(WildMood.Walk, now, 14f);
        }

        /// <summary>Walk there now (tests and pictures).</summary>
        internal void March(Vector3 to) { Destination = to; Spread(); Go(WildMood.Walk, Time.time, 60f); }

        /// <summary>Sets it on somebody at once.</summary>
        internal void Set(WorldPlayer on, float now) { Target = on; Go(WildMood.Attack, now); }

        /// <summary>A dire wolf whose master is dead or gone far away, with nobody left to fight, goes back to where it came from.</summary>
        internal bool Over(List<WorldPlayer> players, float now)
        {
            if (!Dire || Members.Count == 0) return false;
            if (master != null) orphan = now;
            return WorldPlayers.Nearest(players, Members[0].transform.position) > 60f || Mood != WildMood.Attack && now - orphan > 6f;
        }
        float orphan;     // when its master was last alive

        /// <summary>A bite landed: the chase goes on.</summary>
        public void Contact(float now) => lastContact = now;

        /// <summary>One of them was hurt by the player nearest to it.</summary>
        public void Provoked(WildAnimal who, bool died, float now)
        {
            if (died) fallen++;
            bool found = false;
            float best = 40f * 40f;
            foreach (var p in WorldPlayers.All())
            {
                float d = (p.Feet - who.transform.position).sqrMagnitude;
                if (p.Ignored || d >= best) continue;
                best = d; Target = p; found = true;
            }
            if (!found) return;
            leaveUntil = 0f;
            if (Shy || Members.Count - (died ? 1 : 0) == 1 && Pack && fallen > 0) Go(WildMood.Flee, now);
            else if (Mood == WildMood.Attack) lastContact = lastSeen = now;
            else Go(WildMood.Attack, now);
        }

        public void Think(VoxelWorld world, List<WorldPlayer> players, float now)
        {
            if (Members.Count == 0) return;
            var center = Vector3.zero;
            foreach (var a in Members) center += a.transform.position;
            center /= Members.Count;
            if (!hasHome) Home = center;

            // The player it is busy with, or the nearest one it can see.
            bool found = false, sees = false;
            float best = float.MaxValue;
            foreach (var who in players)
            {
                if (who.Ignored || Alert && who.Remote != Target.Remote) continue;
                foreach (var a in Members)
                {
                    float d = (a.transform.position - who.Feet).magnitude;
                    if (!Alert) d /= who.SeenFrom;   // somebody sneaking seems further away until they are noticed
                    if (d >= best || !Alert && d > 30f) continue;
                    bool clear = a.CanSee(world, who.Eye);
                    if (!Alert && !clear) continue;
                    best = d;
                    sees |= clear;
                    Target = who;
                    found = true;
                }
            }
            if (sees) lastSeen = now;
            if (!found && Alert) { Go(WildMood.Stand, now, 2f); return; }   // left the game, died, or in dev mode

            switch (Mood)
            {
                case WildMood.Warn:
                    if (now - since < .8f && best > TooClose) return;
                    if (best <= TooClose || now - since > Patience && best <= NoticeRange && sees) Go(WildMood.Attack, now);
                    else if (best > (Polar ? WildlifeSettings.PolarCalm : WildlifeSettings.BearCalm) || now - lastSeen > WildlifeSettings.LostSight) Go(WildMood.Stand, now, 3f);
                    else if (now - since > Patience * 3f) GiveUp(now);
                    return;

                case WildMood.Attack:
                    if (Shy) { Go(WildMood.Flee, now); return; }
                    float limit = Polar ? WildlifeSettings.PolarGiveUp : Bear ? WildlifeSettings.BearGiveUp : WildlifeSettings.PackGiveUp;
                    float chase = Polar ? WildlifeSettings.PolarChaseSeconds : WildlifeSettings.ChaseSeconds, fromHome = Polar ? WildlifeSettings.PolarChaseFromHome : WildlifeSettings.ChaseFromHome;
                    bool blocked = true;
                    foreach (var a in Members) blocked &= a.Stuck > 5f;
                    if (now - since > .8f && (best > limit || blocked || now - lastSeen > WildlifeSettings.LostSight || !Dire && (now - lastContact > chase ||
                        Flat(center, home) > fromHome))) { GiveUp(now); return; }
                    if (Pack) Ring(now, best);
                    return;

                case WildMood.Flee:
                    if (now - since < 2.5f) return;
                    if (best > WildlifeSettings.LoneSafe || now - lastSeen > WildlifeSettings.LostSight && best > WildlifeSettings.LoneNotice) { Home = center; Go(WildMood.Stand, now, 3f); }
                    return;
            }

            // At peace. Somebody too near?
            if (found && (now >= leaveUntil || best < TooClose))
            {
                if (Shy) { if (best <= WildlifeSettings.LoneNotice) { Go(WildMood.Flee, now); return; } }
                else if (Bear)
                {
                    if (best <= TooClose) { Go(WildMood.Attack, now); return; }
                    if (best <= NoticeRange) { Go(WildMood.Warn, now); return; }
                }
                else if (best <= WildlifeSettings.PackNotice) { Go(WildMood.Attack, now); Ring(now, best); return; }
            }

            // Somebody left behind: the others go back for it.
            if (!gathering && Mood != WildMood.Rest)
                foreach (var a in Members)
                {
                    if (Flat(a.transform.position, center) < (Mood == WildMood.Walk ? 6f : 4.5f)) continue;
                    gathering = true;
                    Destination = a.transform.position;
                    Spread();
                    a.SetPlace(Vector3.zero);
                    Go(WildMood.Walk, now, 14f);
                    return;
                }

            bool there = Mood == WildMood.Walk;
            foreach (var a in Members) there &= a.Arrived;
            if (now < until && !there) return;
            gathering = false;
            if (Mood == WildMood.Walk)
            {
                if (Random.value < WildlifeSettings.RestChance) Go(WildMood.Rest, now, Random.Range(10f, 24f));
                else Go(WildMood.Stand, now, Random.Range(2.5f, 7f));
                return;
            }
            // A walk to somewhere it can stand, back towards home when it has strayed.
            var toHome = home - center;
            toHome.y = 0f;
            for (int i = 0; i < 8; i++)
            {
                var way = toHome.magnitude > WildlifeSettings.Leash * .7f ? Quaternion.Euler(0f, Random.Range(-40f, 40f), 0f) * toHome.normalized : Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
                var at = center + way * Random.Range(6f, 13f);
                if (!Members[0].CanStand(world, at, out var feet)) continue;
                Destination = feet;
                Spread();
                Go(WildMood.Walk, now, 16f);
                return;
            }
            Go(WildMood.Stand, now, 3f);
        }

        // Everybody a place of its own round the destination.
        void Spread()
        {
            float turn = Random.Range(0f, 360f);
            for (int i = 0; i < Members.Count; i++) Members[i].SetPlace(Members.Count == 1 ? Vector3.zero : Quaternion.Euler(0f, turn + 360f * i / Members.Count, 0f) * Vector3.forward * Random.Range(1.7f, 2.6f));
        }

        // Each wolf its own side of the player, the nearest side it can have without crossing another.
        void Ring(float now, float nearest)
        {
            if (slotted != Members.Count)
            {
                slotted = Members.Count;
                var middle = Vector3.zero;
                foreach (var a in Members) middle += a.transform.position;
                float side = Angle(middle / Members.Count);
                Members.Sort((a, b) => Mathf.DeltaAngle(side, Angle(a.transform.position)).CompareTo(Mathf.DeltaAngle(side, Angle(b.transform.position))));
                for (int i = 0; i < Members.Count; i++) Members[i].Side = side + (i - (Members.Count - 1) * .5f) * 360f / Members.Count;
            }
            if (Closing) return;
            bool ready = true;
            foreach (var a in Members) ready &= a.InPlace;
            Closing = ready || nearest < 1.9f || now - since > WildlifeSettings.PackRingTime;
        }

        public float Angle(Vector3 at) { var d = at - Target.Feet; return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; }
        static float Flat(Vector3 a, Vector3 b) { float x = a.x - b.x, z = a.z - b.z; return Mathf.Sqrt(x * x + z * z); }
    }
}
