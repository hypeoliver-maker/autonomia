using System;
using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>One farm animal in the world file (SaveData.animals).</summary>
    [Serializable]
    public class AnimalSave
    {
        public int kind;          // AnimalKind, or AnimalFarm.ChickenKind
        public float x, y, z;
        public int health;
        public double grownAt, readyAt;   // world seconds (SharedClock)
    }

    /// <summary>The farm side of a goat, pig or chicken: is it yours, is it a baby, can it have a baby.</summary>
    public sealed class FarmLife
    {
        const float TameSeconds = 8f;   // following your berries this long makes it yours too

        /// <summary>Yours: saved with the world and never taken away. Wild ones come and go.</summary>
        public bool Kept { get; private set; }
        public double GrownAt, ReadyAt, LoveUntil;
        float followed;

        public bool Baby => SharedClock.Seconds < GrownAt;
        public bool InLove => SharedClock.Seconds < LoveUntil;
        public float Scale => Baby ? 0.55f : 1f;

        public void Keep() => Kept = true;
        public void Followed(float dt) { followed += dt; if (followed >= TameSeconds) Kept = true; }
    }

    /// <summary>What goats, pigs (Animal) and chickens share for farming.</summary>
    public interface IFarmAnimal
    {
        FarmLife Farm { get; }
        int FarmKind { get; }
        int FarmHealth { get; set; }
        int NetId { get; }
        bool Remote { get; }
        Transform Body { get; }
        /// <summary>Distance along the ray to it, or -1.</summary>
        float RayHit(Vector3 origin, Vector3 dir);
    }

    /// <summary>
    /// Your farm animals: feeding them berries, their babies, and keeping them. Ones far from every player are put away
    /// as plain data and come back when somebody is near. Runs on the host; SaveSystem calls Export.
    /// </summary>
    public sealed class AnimalFarm : MonoBehaviour
    {
        public const int ChickenKind = 100;
        public const double GrowSeconds = 600, RestSeconds = 300, LoveSeconds = 30;
        const float MateRange = 8f, SeekRange = 24f, StowDist = 85f, ReturnDist = 70f;
        const float CrowdRange = 24f;
        const int CrowdMax = 20;

        public static AnimalFarm Instance { get; private set; }
        readonly List<AnimalSave> away = new List<AnimalSave>();
        WorldInfo activeWorld;
        float next;

        void Awake() => Instance = this;

        /// <summary>Every goat, pig and chicken alive here (joined games: the copies).</summary>
        public static List<IFarmAnimal> Living()
        {
            var list = new List<IFarmAnimal>();
            foreach (var a in Animal.All) if (a != null && a.Traits.Farm && a.Health > 0) list.Add(a);
            foreach (var c in Chicken.All) if (c != null && c.FarmHealth > 0) list.Add(c);
            return list;
        }

        void Update()
        {
            var gm = GameManager.Instance;
            var current = gm != null && Net.IsAuthority ? gm.CurrentWorld : null;
            if (activeWorld != current) Open(current);
            if (current == null || Time.time < next) return;
            next = Time.time + 0.5f;

            // Two that were fed apart and have walked up to each other since (AnimalMood.Seek).
            foreach (var a in Living())
            {
                if (a.Remote || !a.Farm.InLove) continue;
                var mate = MateOf(a);
                if (mate != null) MakeBaby(a, mate);
            }

            var players = WorldPlayers.All();
            foreach (var a in Living())
            {
                if (a.Remote || !a.Farm.Kept) continue;
                var p = a.Body.position;
                if (Near(gm.World, players, p, StowDist)) continue;
                away.Add(Pack(a));
                Remove(a);
            }
            for (int i = away.Count - 1; i >= 0; i--)
            {
                var s = away[i];
                if (!Near(gm.World, players, new Vector3(s.x, s.y, s.z), ReturnDist)) continue;
                away.RemoveAt(i);
                Unpack(s);
            }
        }

        static bool Near(VoxelWorld world, List<WorldPlayer> players, Vector3 p, float range) =>
            WorldPlayers.NearestFlat(players, p) <= range && world.IsStreamed((int)p.x / Chunk.S, (int)p.z / Chunk.S);

        // ---- saving ----------------------------------------------------------------------------------

        void Open(WorldInfo world)
        {
            foreach (var a in Living()) if (!a.Remote && a.Farm.Kept) Remove(a);
            away.Clear();
            activeWorld = world;
            next = 0f;
            if (world?.Data.animals != null) away.AddRange(world.Data.animals);
        }

        public void Export(WorldInfo world)
        {
            if (world != activeWorld) return;   // just opened, nothing read yet: what the file has is still right
            var all = new List<AnimalSave>(away);
            foreach (var a in Living()) if (!a.Remote && a.Farm.Kept) all.Add(Pack(a));
            world.Data.animals = all;
        }

        static AnimalSave Pack(IFarmAnimal a)
        {
            var p = a.Body.position;
            return new AnimalSave { kind = a.FarmKind, x = p.x, y = p.y, z = p.z, health = a.FarmHealth, grownAt = a.Farm.GrownAt, readyAt = a.Farm.ReadyAt };
        }

        static void Unpack(AnimalSave s)
        {
            var a = Spawn(s.kind, new Vector3(s.x, s.y, s.z));
            a.Farm.GrownAt = s.grownAt;
            a.Farm.ReadyAt = s.readyAt;
            if (s.health > 0) a.FarmHealth = s.health;
        }

        /// <summary>A new animal that is yours from the start.</summary>
        static IFarmAnimal Spawn(int kind, Vector3 feet)
        {
            IFarmAnimal a = kind == ChickenKind ? Chicken.Spawn(feet) : (IFarmAnimal)Animal.Spawn(kind == (int)AnimalKind.Goat ? AnimalKind.Goat : AnimalKind.Pig, feet);
            a.Farm.Keep();
            return a;
        }

        static void Remove(IFarmAnimal a)
        {
            a.Body.gameObject.SetActive(false);   // off the lists at once, so it is never saved twice
            Destroy(a.Body.gameObject);
        }

        // ---- feeding and babies ------------------------------------------------------------------------

        /// <summary>
        /// Gives it a berry (host). True if it ate it. Two grown ones of a kind, fed close together, have a baby.
        /// 'message' is for the player who fed it.
        /// </summary>
        public static bool Feed(IFarmAnimal a, out string message)
        {
            var f = a.Farm;
            string name = Name(a.FarmKind);
            double now = SharedClock.Seconds;
            f.Keep();
            if (f.Baby) { message = $"This {name} is still growing up"; return false; }
            if (f.InLove) { message = $"Feed another {name} close by"; return false; }
            if (now < f.ReadyAt) { message = $"This {name} isn't hungry yet"; return false; }

            int crowd = 1;
            foreach (var other in Living())
                if (other != a && other.Farm.Kept && Vector3.Distance(other.Body.position, a.Body.position) <= CrowdRange) crowd++;
            if (crowd >= CrowdMax) { message = "It's too crowded here for more animals"; return false; }

            f.LoveUntil = now + LoveSeconds;
            var mate = MateOf(a);
            if (mate != null) MakeBaby(a, mate);
            message = mate != null ? $"A baby {name}!" : $"The {name} likes it! Feed another one close by";
            return true;
        }

        /// <summary>The nearest other fed one of its kind that is close enough, or null.</summary>
        static IFarmAnimal MateOf(IFarmAnimal a) => Fed(a, MateRange);

        /// <summary>The other fed one it walks to when they are too far apart for a baby, or null.</summary>
        public static IFarmAnimal Partner(IFarmAnimal a) => Fed(a, SeekRange);

        static IFarmAnimal Fed(IFarmAnimal a, float range)
        {
            IFarmAnimal mate = null;
            float best = range;
            foreach (var other in Living())
            {
                if (other == a || other.Remote || other.FarmKind != a.FarmKind || !other.Farm.InLove) continue;
                float d = Vector3.Distance(other.Body.position, a.Body.position);
                if (d <= best) { mate = other; best = d; }
            }
            return mate;
        }

        static void MakeBaby(IFarmAnimal a, IFarmAnimal b)
        {
            double now = SharedClock.Seconds;
            a.Farm.LoveUntil = b.Farm.LoveUntil = 0;
            a.Farm.ReadyAt = b.Farm.ReadyAt = now + RestSeconds;
            Spawn(a.FarmKind, a.Body.position).Farm.GrownAt = now + GrowSeconds;   // where its parent stands, so there is room
        }

        static string Name(int kind) => kind == ChickenKind ? "chicken" : AnimalTraits.Of((AnimalKind)kind).Name.ToLowerInvariant();
    }
}
