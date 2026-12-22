using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Brings the Nature things into the running game: the day/night sky, the grass around the player
    /// and the chickens. Added to the game object by GameManager (one line). Trees and ores are not
    /// here: they are part of the terrain, planted by WorldGenerator.Fill (TreePlacer, OreGenerator).
    /// </summary>
    public sealed class NatureManager : MonoBehaviour
    {
        const int MaxChickens = 10;
        const float SpawnMinDist = 20f, SpawnMaxDist = 50f, DespawnDist = 85f;

        GameManager gm;
        readonly List<Chicken> chickens = new List<Chicken>();
        System.Random rng = new System.Random();
        int lastSeed = -1;
        float timer;

        void Start()
        {
            gm = GameManager.Instance;
            gameObject.AddComponent<DayNightCycle>();
            // Grass tufts on top of grass blocks are switched off (Oliver: they don't look good). GrassField.cs is kept.
            // gameObject.AddComponent<GrassField>();
        }

        void Update()
        {
            if (gm == null || gm.World == null || gm.World.Generator == null) return;
            if (gm.World.Seed != lastSeed) { ClearChickens(); lastSeed = gm.World.Seed; }
            if (!gm.InGame || Net.IsClient) { ClearChickens(); return; }   // none behind the title screen; chickens live on the host, joined games show copies (Net/NetClient.cs)

            timer -= Time.deltaTime;
            if (timer > 0f) return;
            timer = 1.5f;

            // Every player gets chickens around them (the host's own and each joined friend, Net/WorldPlayers.cs);
            // a chicken goes only when it is far from all of them.
            var everyone = WorldPlayers.All();
            for (int i = chickens.Count - 1; i >= 0; i--)
            {
                if (chickens[i] == null || chickens[i].Farm.Kept) { chickens.RemoveAt(i); continue; }   // yours now: AnimalFarm looks after it
                if (WorldPlayers.NearestFlat(everyone, chickens[i].transform.position) > DespawnDist) { Destroy(chickens[i].gameObject); chickens.RemoveAt(i); }
            }
            cap = MaxChickens * everyone.Count;
            foreach (var who in everyone)
            {
                int near = 0;
                foreach (var c in chickens)
                {
                    Vector3 d = c.transform.position - who.Feet; d.y = 0f;
                    if (d.sqrMagnitude <= DespawnDist * DespawnDist) near++;
                }
                if (near < MaxChickens && chickens.Count < cap) TrySpawnGroup(who.Feet);
            }
        }

        int cap = MaxChickens;

        void ClearChickens()
        {
            foreach (var c in chickens) if (c != null) Destroy(c.gameObject);
            chickens.Clear();
        }

        // A little flock (2 to 4) on grass somewhere around the player, out of the way.
        void TrySpawnGroup(Vector3 player)
        {
            float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
            float dist = Mathf.Lerp(SpawnMinDist, SpawnMaxDist, (float)rng.NextDouble());
            int cx = Mathf.FloorToInt(player.x + Mathf.Cos(ang) * dist);
            int cz = Mathf.FloorToInt(player.z + Mathf.Sin(ang) * dist);

            int want = rng.Next(2, 5);
            for (int i = 0; i < want && chickens.Count < cap; i++)
            {
                int x = cx + rng.Next(-3, 4), z = cz + rng.Next(-3, 4);
                BlockType surface; int y;
                if (!NatureGround.TopSurface(gm.World, x, z, out surface, out y)) continue;
                if (surface != BlockType.Grass) continue;
                var c = Chicken.Spawn(new Vector3(x + 0.5f, y, z + 0.5f), rng.Next(1, int.MaxValue));
                c.transform.SetParent(transform, true);
                chickens.Add(c);
            }
        }
    }
}
