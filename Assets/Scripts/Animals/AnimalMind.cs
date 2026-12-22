using UnityEngine;

namespace Autonomia
{
    public enum AnimalMood { Calm, Flee, Follow, Seek }

    /// <summary>
    /// All the thinking an animal does (goats, pigs, chickens, deer, foxes): run from a player who comes too close, or
    /// walk to one who holds berries. A fed farm animal looks for the other fed one (AnimalFarm). A few times a second it looks for the nearest player; the animal does the walking.
    /// </summary>
    public sealed class AnimalMind
    {
        public const float BerryRange = 9f;     // farm animals notice berries in your hand from this far
        public const float FollowStop = 1.9f;   // and stop this close to you
        const float PanicSeconds = 3f;          // after a hit: runs, berries or not

        public AnimalMood Mood { get; private set; }
        /// <summary>Where the player it runs from or walks to stands (Seek: the other fed animal).</summary>
        public Vector3 Player { get; private set; }
        float next, panicUntil = -1f;

        public void Panic() { panicUntil = Time.time + PanicSeconds; next = 0f; }

        public void Think(Vector3 at, float scareRange, bool likesBerries, IFarmAnimal self = null)
        {
            if (Time.time < next) return;
            next = Time.time + Random.Range(0.15f, 0.25f);

            float near = float.MaxValue, nearBerries = float.MaxValue;
            Vector3 nearest = at, berries = at;
            foreach (var who in WorldPlayers.All())   // dev mode counts too: animals react to everyone
            {
                float d = Vector3.Distance(who.Feet, at);
                if (d < near) { near = d; nearest = who.Feet; }
                if (who.Held == (ushort)ItemId.Berries && d < nearBerries) { nearBerries = d; berries = who.Feet; }
            }

            bool panic = Time.time < panicUntil;
            if (likesBerries && !panic && nearBerries <= BerryRange) { Mood = AnimalMood.Follow; Player = berries; return; }
            // Once running it keeps going until it has some distance, so it does not stutter at the edge of the range.
            float range = Mood == AnimalMood.Flee ? scareRange * 1.6f : scareRange;
            Mood = panic || near <= range ? AnimalMood.Flee : AnimalMood.Calm;
            Player = nearest;
            if (Mood == AnimalMood.Calm && self != null && self.Farm.InLove && AnimalFarm.Partner(self) is IFarmAnimal other)
            {
                Mood = AnimalMood.Seek;
                Player = other.Body.position;
            }
        }
    }
}
