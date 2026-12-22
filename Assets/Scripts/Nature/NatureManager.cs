using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Brings the Nature things into the running game: the day/night sky and the grass around the player.
    /// Wild chickens belong to it too: WildlifeDirector lets flocks appear while this is switched on. Added to the game object by GameManager (one line). Trees and ores are not
    /// here: they are part of the terrain, planted by WorldGenerator.Fill (TreePlacer, OreGenerator).
    /// </summary>
    public sealed class NatureManager : MonoBehaviour
    {
        void Start()
        {
            gameObject.AddComponent<DayNightCycle>();
            gameObject.AddComponent<GrassField>();   // living grass that bends in the wind (rebuilt for the new look, 22 Dec 2026)
        }
    }
}
