using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Which goats, pigs, deer, foxes and rabbits live where. WildlifeDirector decides when and where a herd appears (it
    /// does that for all wild animals together); switching this component off stops these herds.
    /// </summary>
    public sealed class AnimalSpawner : MonoBehaviour
    {
        void Start() { }   // so it has an on/off switch

        /// <summary>A herd for this biome. False when none would live here this time.</summary>
        public static bool Pick(Biome biome, bool farm, out AnimalKind kind, out int count)
        {
            bool forest = biome == Biome.OakForest || biome == Biome.SpruceForest;
            bool high = biome == Biome.Hills || biome == Biome.Mountains || biome == Biome.Stonelands;
            if (farm)
            {
                kind = Random.value < (high ? 0.85f : 0.4f) ? AnimalKind.Goat : AnimalKind.Pig;   // goats like the hills
                count = Random.Range(2, 5);
                return true;
            }
            float roll = Random.value;
            kind = roll < 0.4f ? AnimalKind.Rabbit : roll < 0.75f ? AnimalKind.Deer : AnimalKind.Fox;
            count = kind == AnimalKind.Fox ? 1 : Random.Range(2, 4);
            return kind == AnimalKind.Rabbit || forest || Random.value >= 0.6f;   // deer and foxes are mostly in the woods, rabbits anywhere
        }
    }
}
