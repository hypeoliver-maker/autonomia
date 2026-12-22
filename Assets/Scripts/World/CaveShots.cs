using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// "-caveshots FOLDER [-caveseed N] [-cavepart pebbles]": pictures of the cave details in a throwaway world: roof spikes and pillars in tier 2 caves, an ordinary
    /// cave, half blocks on the surface, and all the half blocks in a row. Needs a window, not -nographics.
    /// </summary>
    public sealed class CaveShots : MonoBehaviour
    {
        static string Arg(string name) { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, name); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (Arg("-caveshots") == null) return;
            Application.runInBackground = true;   // go on when somebody clicks another window
            new GameObject("Cave shots").AddComponent<CaveShots>();
        }

        GameManager gm; VoxelWorld world; DayNightCycle day;
        Vector3 at; Quaternion look;

        BlockType B(Vector3Int c) => world.GetBlock(c.x, c.y, c.z);
        static Vector3Int Cell(Vector3 p) => Vector3Int.FloorToInt(p);

        IEnumerator Start()
        {
            yield return null; yield return null;
            AudioListener.volume = 0f;
            string folder = Arg("-caveshots");
            Directory.CreateDirectory(folder);
            gm = GameManager.Instance;
            int seed = int.TryParse(Arg("-caveseed"), out int n) ? n : 12345;
            var info = SaveSystem.Create("caveshots-temp" + seed, seed);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(1f);
            gm.SetDevMode(true);
            foreach (var c in new MonoBehaviour[] { gm.GetComponent<GoblinSpawner>(), gm.GetComponent<WildlifeDirector>() }) c.enabled = false;
            world = gm.World;
            day = FindAnyObjectByType<DayNightCycle>(); day.paused = true; day.timeOfDay = 0.44f;
            FindAnyObjectByType<WeatherSystem>().Set(WeatherSystem.Kind.Clear);
            var me = gm.Player.transform.position;
            int mx = Mathf.FloorToInt(me.x), mz = Mathf.FloorToInt(me.z);

            if (Arg("-cavepart") != "pebbles") yield return Views(mx, mz);
            // Pebbles from close by, in each layer of rock.
            foreach (var kind in new[] { BlockType.StonePebble, BlockType.RegularStonePebble, BlockType.HardStonePebble })
            {
                var spots = Densest(mx, mz, 4, 20, 480, b => b == kind, 2, 2, false);
                for (int i = 0; i < spots.Count; i++) yield return Around("pebble-" + kind + i, spots[i] + Vector3.down * .4f, 3.2f, 1.6f);
            }
            gm.ExitToTitle();
            SaveSystem.Delete(info);
            Debug.Log("[CaveShots] FINISHED");
            Application.Quit(0);
        }

        IEnumerator Views(int mx, int mz)
        {
            // Surface: the places with the most half blocks near the start.
            var spots = Densest(mx, mz, 5, 100, 640, b => HalfBlocks.IsHalf(b), 10, 3, true);
            for (int i = 0; i < spots.Count; i++)
            {
                yield return Shot("surface-" + i + "-side", spots[i] + new Vector3(-9f, 6.5f, -9f), spots[i], false);
                yield return Shot("surface-" + i + "-close", spots[i] + new Vector3(4f, 2.4f, 5f), spots[i], false);
            }
            // The half blocks and a spike in a row, on a floor high up.
            var yard = new Vector3Int(mx, 560, mz);
            world.BeginBatch();
            for (int x = -8; x <= 8; x++) for (int z = -5; z <= 5; z++) { world.SetBlock(yard.x + x, yard.y, yard.z + z, z > 2 ? BlockType.Stone : BlockType.Grass); if (z == 5) for (int y = 1; y < 6; y++) world.SetBlock(yard.x + x, yard.y + y, yard.z + z, BlockType.Stone); if (z >= 3) world.SetBlock(yard.x + x, yard.y + 6, yard.z + z, BlockType.Stone); }
            var row = new[] { BlockType.Grass, BlockType.Dirt, BlockType.SoftStone, BlockType.Stone, BlockType.HardStone };
            for (int i = 0; i < 5; i++) { world.SetBlock(yard.x - 6 + i * 3, yard.y + 1, yard.z, HalfBlocks.HalfOf(row[i])); world.SetBlock(yard.x - 5 + i * 3, yard.y + 1, yard.z, row[i]); }
            for (int i = 0; i < 7; i++) for (int k = 0; k <= i; k++) world.SetBlock(yard.x - 6 + i * 2, yard.y + 5 - k, yard.z + 3 + i % 2, BlockType.RoofSpike);
            world.EndBatch();
            yield return Shot("yard", yard + new Vector3(0.5f, 4.2f, -6.5f), yard + new Vector3(0.5f, 1.4f, 1f), false);
            yield return Shot("yard-spikes", yard + new Vector3(0.5f, 2.6f, -1.5f), yard + new Vector3(0.5f, 3.6f, 4f), false);

            // Tier 2 caves: the biggest groups of spikes, seen from the floor beside them.
            spots = Densest(mx, mz, 7, 150, 330, b => b == BlockType.RoofSpike, 14, 4, false);
            for (int i = 0; i < spots.Count; i++) yield return Around("spikes-" + i, spots[i], 11f, -4f);
            // Pillars.
            int pillar = 0;
            foreach (var p in world.Details.PillarsNear(mx, mz, 320).OrderByDescending(p => p.Roof - p.Floor).Take(4).ToList())
                yield return Around("pillar-" + pillar++, new Vector3(p.X + .5f, Mathf.Lerp(p.Floor, p.Roof, 0.4f), p.Z + .5f), 17f, 1f);
            // Ordinary caves: pebbles and halves.
            spots = Densest(mx, mz, 7, 335, 480, b => BlockInfo.IsStonePebble(b), 7, 3, false);
            for (int i = 0; i < spots.Count; i++) yield return Around("tier1-" + i, spots[i], 6f, 2.5f);
            spots = Densest(mx, mz, 7, 150, 330, b => BlockInfo.IsStonePebble(b), 7, 3, false);
            for (int i = 0; i < spots.Count; i++) yield return Around("floor2-" + i, spots[i], 6f, 2.5f);
        }

        // The cells of this size round the start with the most of these blocks: the middle of the blocks in each.
        List<Vector3> Densest(int mx, int mz, int chunks, int y0, int y1, System.Func<BlockType, bool> want, int size, int take, bool surface)
        {
            var sum = new Dictionary<Vector3Int, (int n, Vector3 at)>();
            for (int cz = mz / Chunk.S - chunks; cz <= mz / Chunk.S + chunks; cz++)
                for (int cx = mx / Chunk.S - chunks; cx <= mx / Chunk.S + chunks; cx++)
                {
                    var c = world.GetChunk(cx, cz);
                    for (int y = y0; y < y1; y++) for (int z = 0; z < Chunk.S; z++) for (int x = 0; x < Chunk.S; x++)
                    {
                        if (!want((BlockType)c.Blocks[Chunk.Index(x, y, z)]) || surface != y > c.GroundAt(x, z) - 3) continue;
                        var p = new Vector3(cx * Chunk.S + x + .5f, y + .5f, cz * Chunk.S + z + .5f);
                        var key = new Vector3Int((int)p.x / size, y / size, (int)p.z / size);
                        sum.TryGetValue(key, out var v);
                        sum[key] = (v.n + 1, v.at + p);
                    }
                }
            var list = new List<Vector3>();
            foreach (var s in sum.Values.OrderByDescending(v => v.n))
            {
                var p = s.at / s.n;
                if (list.All(o => Vector3.Distance(o, p) > size * 2)) list.Add(p);
                if (list.Count == take) break;
            }
            return list;
        }

        // Finds open air this far from the thing with a free look at it, lights the place, and takes two pictures.
        IEnumerator Around(string name, Vector3 target, float far, float up)
        {
            var found = new List<(float score, Vector3 eye)>();
            for (int a = 0; a < 360; a += 12)
                for (float d = far; d > (far < 5f ? 2f : 4f); d -= far < 5f ? 0.5f : 1.5f)
                    for (float h = up - 3; h <= up + 3; h += 1.5f)
                    {
                        var eye = target + Quaternion.Euler(0, a, 0) * Vector3.forward * d + Vector3.up * h;
                        if (B(Cell(eye)) != BlockType.Air || B(Cell(eye + Vector3.up)) != BlockType.Air || B(Cell(eye + Vector3.down)) != BlockType.Air) continue;
                        bool free = true;
                        for (float k = 0.4f; k < d - (far < 5f ? 0.8f : 3f) && free; k += 0.4f) free = !BlockInfo.IsSolid(B(Cell(Vector3.MoveTowards(eye, target, k))));
                        if (free) found.Add((d - Mathf.Abs(h - up) * 0.5f, eye));
                    }
            if (found.Count == 0) { Debug.Log("[CaveShots] no view of " + name); yield break; }
            var best = found.OrderByDescending(f => f.score).First().eye;
            var second = found.Where(f => Vector3.Distance(f.eye, best) > 7f).OrderByDescending(f => f.score).Select(f => f.eye).DefaultIfEmpty(best).First();
            foreach (var eye in new[] { best, second })
            {
                // Torches on the floor round about, as a player would leave them.
                for (int k = 0; k < 7; k++)
                {
                    var c = Cell(Vector3.Lerp(eye, target, k / 6f) + Quaternion.Euler(0, k * 100, 0) * Vector3.forward * (k == 0 ? 2.5f : 3.5f));
                    for (int i = 0; i < 24 && (B(c + Vector3Int.down) == BlockType.Air || B(c + Vector3Int.down) == BlockType.RoofSpike); i++) c.y--;
                    if (B(c) == BlockType.Air && BlockInfo.IsOpaque(B(c + Vector3Int.down))) world.SetBlock(c.x, c.y, c.z, BlockType.Torch);
                }
            }
            if (up < 0f) foreach (var c in new[] { Cell(best + Vector3.down * 4f), Cell(target + Vector3.down * 6f), Cell(target + new Vector3(4f, -5f, 3f)) })
                if (B(c) == BlockType.Air) world.SetBlock(c.x, c.y, c.z, BlockType.Torch);   // hung in the air to light the roof
            yield return Shot(name + "-a", best, target, true);
            if (second != best) yield return Shot(name + "-b", second, target, true);
            Debug.Log($"[CaveShots] {name} at {target} from {best}: {B(Cell(target))} on {B(Cell(target) + Vector3Int.down)}");
        }

        IEnumerator Shot(string name, Vector3 eye, Vector3 target, bool cave)
        {
            at = eye; look = Quaternion.LookRotation(target - eye);
            gm.Player.Teleport(eye + Vector3.down * 1.62f);
            yield return new WaitForSeconds(cave ? 2.5f : 3f);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(Arg("-caveshots"), name + ".png"));
            yield return null; yield return null;
        }

        void LateUpdate()
        {
            if (gm == null || !gm.InGame || at == Vector3.zero) return;
            Camera.main.transform.SetPositionAndRotation(at, look);
        }
    }
}
