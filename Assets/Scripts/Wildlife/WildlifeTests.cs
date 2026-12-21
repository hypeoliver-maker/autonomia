using System.Collections;
using UnityEngine;

namespace Autonomia
{
    // -wildlifetest: stands in a forest of a disposable world and lets the real WildlifeSpawner run, then checks that
    // bears and wolves turn up on the ground around the player, at most one encounter of each kind. It has to run in the
    // built game: in the editor outside play mode OnEnable does not run, so WildAnimal.All stays empty.
    public sealed class WildlifeTests : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-wildlifetest") >= 0)
                new GameObject("Wildlife tests").AddComponent<WildlifeTests>();
        }

        int failed;
        void Check(bool ok, string label)
        {
            if (!ok) failed++;
            Debug.Log("[Wildlife] " + (ok ? "PASS " : "FAIL ") + label);
        }

        IEnumerator Start()
        {
            while (GameManager.Instance == null) yield return null;
            yield return null;
            var gm = GameManager.Instance;
            var info = SaveSystem.Create("wildlifetest-temp", 12345);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(2);
            gm.GetComponent<GoblinSpawner>().enabled = false;
            var world = gm.World;
            var gen = world.Generator;

            // One pack wolf in reach, facing the player. Tick through contact but not a second bite.
            gm.SetDevMode(false);
            var feet = new Vector3(5000.5f, 609.001f, 5000.5f);
            for (int z = 5000; z <= 5001; z++)
            {
                world.SetBlock(5000, 608, z, BlockType.Stone);
                for (int y = 609; y <= 611; y++) world.SetBlock(5000, y, z, BlockType.Air);
            }
            gm.Player.Teleport(feet);
            gm.Player.Health.SetCurrent(PlayerHealth.Max);
            var pack = new WildlifeGroup(false, true);
            var attacker = WildAnimal.Spawn(pack, feet + Vector3.forward);
            attacker.transform.rotation = Quaternion.LookRotation(Vector3.back);
            pack.Think(world, WorldPlayers.All(), Time.time);
            for (int i = 0; i < 24; i++) attacker.Tick(world, 1f / 60f);
            Check(gm.Player.Health.Current == PlayerHealth.Max - 4, "one wolf bite costs two hearts");
            Destroy(attacker.gameObject);
            gm.SetDevMode(true);   // animals leave a developer alone, so nobody has to survive the wait
            yield return null;

            // The first spot whose surroundings are forest too, so most of the spawner's rolls land in one.
            bool Forest(int x, int z) { var b = gen.Biomes.At(x, z); return b == Biome.OakForest || b == Biome.SpruceForest; }
            int fx = 0, fz = 0;
            for (int x = 3000; x < 7000 && fx == 0; x += 40)
                for (int z = 3000; z < 8500; z += 40)
                    if (Forest(x, z) && Forest(x + 40, z) && Forest(x - 40, z) && Forest(x, z + 40) && Forest(x, z - 40) && gen.Sample(x, z).Water < 0)
                    { fx = x; fz = z; break; }
            Check(fx != 0, $"found a forest (at {fx}, {fz})");
            if (fx != 0)
            {
                gm.Player.Teleport(new Vector3(fx + .5f, gen.Height(fx, fz) + 1.01f, fz + .5f));
                yield return new WaitForSeconds(3);
                bool bear = false, wolf = false;
                int mostBears = 0, badSpots = 0;
                float start = Time.time;
                Time.timeScale = 3f;
                while (Time.time - start < 360f && !(bear && wolf))
                {
                    int bears = 0;
                    foreach (var a in WildAnimal.All)
                    {
                        if (a.Fish != null || a.Spider != SpiderKind.None) continue;
                        if (a.Bear) { bear = true; bears++; } else wolf = true;
                        var p = Vector3Int.FloorToInt(a.transform.position + Vector3.up * .1f);
                        if (BlockInfo.IsSolid(world.GetBlock(p.x, p.y, p.z)) && !BlockInfo.IsLeaves(world.GetBlock(p.x, p.y, p.z))) badSpots++;
                    }
                    mostBears = Mathf.Max(mostBears, bears);
                    yield return null;
                }
                Time.timeScale = 1f;
                Check(bear, $"a bear turns up in the forest");
                Check(wolf, $"wolves turn up in the forest (both seen after {Time.time - start:0} s of game time)");
                Check(mostBears <= 1, $"never more than one bear encounter at once ({mostBears})");
                Check(badSpots == 0, $"no animal stands inside a solid block ({badSpots})");
            }
            gm.ExitToTitle();
            yield return null;
            Check(WildAnimal.All.Count == 0, "leaving the world removes the animals");
            SaveSystem.Delete(info);
            Debug.Log("[Wildlife] FINISHED failures=" + failed);
            Application.Quit(failed == 0 ? 0 : 1);
        }
    }
}
