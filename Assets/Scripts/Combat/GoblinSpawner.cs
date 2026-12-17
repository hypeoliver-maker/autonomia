using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Keeps a few goblins around the player. README: goblins live mostly in caves. Underground (well
    /// below the surface) they show up in cave air 14-34 blocks away, up to 6 at a time; on the surface
    /// only at night, up to 3. Never closer than 12 blocks, never in water or lava, never in dev mode.
    /// Goblins far away (over 64 blocks) are removed. Mix: half warriors, 30% crossbowmen, 20% bombers.
    /// </summary>
    public sealed class GoblinSpawner : MonoBehaviour
    {
        const int MaxUnderground = 6, MaxSurface = 3;
        const float DespawnDistance = 64f;

        float timer;
        int lastSeed;
        DayNightCycle sky;
        readonly System.Random rng = new System.Random();

        void Update()
        {
            var gm = GameManager.Instance;
            var world = VoxelWorld.Instance;
            if (gm == null || world == null || world.Generator == null) return;
            if (!gm.InGame || world.Seed != lastSeed) { ClearAll(); lastSeed = world.Seed; if (!gm.InGame) return; }
            if (gm.Paused) return;

            timer -= Time.deltaTime;
            if (timer > 0f) return;
            timer = 2f;

            Vector3 p = gm.Player.transform.position;
            for (int i = Goblin.All.Count - 1; i >= 0; i--)
            {
                var g = Goblin.All[i];
                if (g == null) continue;
                if ((g.transform.position - p).sqrMagnitude > DespawnDistance * DespawnDistance) Destroy(g.gameObject);
            }
            if (gm.Player.DevMode || gm.Dead) return;

            int px = Mathf.FloorToInt(p.x), pz = Mathf.FloorToInt(p.z);
            bool underground = p.y < world.Generator.Height(px, pz) - 6;
            if (sky == null) sky = FindFirstObjectByType<DayNightCycle>();
            bool night = sky != null && sky.Night > 0.6f;
            int max = underground ? MaxUnderground : night ? MaxSurface : 0;
            if (Goblin.All.Count >= max) return;

            for (int attempt = 0; attempt < 12; attempt++)
            {
                double a = rng.NextDouble() * System.Math.PI * 2.0;
                float d = 14f + (float)rng.NextDouble() * 20f;
                int x = px + Mathf.RoundToInt((float)System.Math.Cos(a) * d), z = pz + Mathf.RoundToInt((float)System.Math.Sin(a) * d);
                if (x < 2 || z < 2 || x >= WorldSettings.SizeBlocks - 2 || z >= WorldSettings.SizeBlocks - 2) continue;
                int ground = world.Generator.Height(x, z);
                int y;
                if (underground)
                {
                    // Cave floor near the player's height: solid below, two air blocks above, rock overhead.
                    y = int.MinValue;
                    int py = Mathf.FloorToInt(p.y);
                    for (int dy = -10; dy <= 10; dy++)
                    {
                        int yy = py + dy;
                        if (yy < 2 || yy >= ground - 4) continue;
                        if (Standable(world, x, yy, z)) { y = yy; break; }
                    }
                    if (y == int.MinValue) continue;
                }
                else
                {
                    y = ground + 1;
                    if (!Standable(world, x, y, z)) continue;
                }
                float r = (float)rng.NextDouble();
                var kind = r < 0.5f ? GoblinKind.Warrior : r < 0.8f ? GoblinKind.Crossbowman : GoblinKind.Bomber;
                Goblin.Spawn(kind, new Vector3(x + 0.5f, y + 0.01f, z + 0.5f));
                return;
            }
        }

        static bool Standable(VoxelWorld world, int x, int y, int z) =>
            BlockInfo.IsSolid(world.GetBlock(x, y - 1, z)) &&
            world.GetBlock(x, y, z) == BlockType.Air && world.GetBlock(x, y + 1, z) == BlockType.Air;

        void ClearAll()
        {
            for (int i = Goblin.All.Count - 1; i >= 0; i--)
                if (Goblin.All[i] != null) Destroy(Goblin.All[i].gameObject);
        }
    }
}
