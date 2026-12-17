using System.Collections;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Automatic check of the running game, used when the built game is started with "-smoketest"
    /// (for example: Autonomia.exe -batchmode -nographics -smoketest -logFile log.txt). Opens a
    /// throwaway world, puts one goblin of each kind next to the player, lets them fight for 15
    /// seconds, logs what happened ("[Smoke] ..."), deletes the world again and quits.
    /// </summary>
    public sealed class SmokeTest : MonoBehaviour
    {
        public static bool Requested => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-smoketest") >= 0;

        IEnumerator Start()
        {
            yield return null;
            var gm = GameManager.Instance;
            var info = SaveSystem.Create("smoketest-temp", 12345);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(2f);

            var p = gm.Player.transform.position;
            Spawn(GoblinKind.Warrior, p, 3, 0);
            Spawn(GoblinKind.Crossbowman, p, 10, 4);
            Spawn(GoblinKind.Bomber, p, -4, 1);
            Debug.Log($"[Smoke] world open, player at {p}, health {gm.Player.Health.Current}, goblins {Goblin.All.Count}");

            int startHealth = gm.Player.Health.Current;
            for (int i = 0; i < 15; i++)
            {
                yield return new WaitForSeconds(1f);
                Debug.Log($"[Smoke] t={i + 1}s health {gm.Player.Health.Current} goblins {Goblin.All.Count} bolts {FindObjectsByType<Bolt>(FindObjectsSortMode.None).Length}");
                if (gm.Player.Health.IsDead) break;
            }
            Debug.Log($"[Smoke] done: player health {startHealth} -> {gm.Player.Health.Current}, goblins left {Goblin.All.Count}");
            gm.ExitToTitle();
            SaveSystem.Delete(info);
            Debug.Log("[Smoke] SMOKETEST FINISHED");
            Application.Quit();
        }

        static void Spawn(GoblinKind kind, Vector3 near, int dx, int dz)
        {
            var world = VoxelWorld.Instance;
            int x = Mathf.FloorToInt(near.x) + dx, z = Mathf.FloorToInt(near.z) + dz;
            int y = world.Generator.Height(x, z) + 1;
            while (BlockInfo.IsSolid(world.GetBlock(x, y, z)) || BlockInfo.IsSolid(world.GetBlock(x, y + 1, z))) y++;
            Goblin.Spawn(kind, new Vector3(x + 0.5f, y + 0.01f, z + 0.5f));
        }
    }
}
