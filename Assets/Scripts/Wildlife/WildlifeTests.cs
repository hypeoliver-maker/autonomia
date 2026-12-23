using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Autonomia
{
    // -wildlifetest [bear | pack | lone | terrain | spawn]: bears and wolves in a disposable world, one part or all of them.
    // It has to run in the built game: in the editor outside play mode OnEnable does not run, so WildAnimal.All stays empty.
    public sealed class WildlifeTests : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-wildlifetest") >= 0)
                new GameObject("Wildlife tests").AddComponent<WildlifeTests>();
        }

        int failed;
        GameManager gm;
        VoxelWorld world;
        void Check(bool ok, string label)
        {
            if (!ok) failed++;
            Debug.Log("[Wildlife] " + (ok ? "PASS " : "FAIL ") + label);
        }

        IEnumerator Start()
        {
            while (GameManager.Instance == null) yield return null;
            yield return null;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 120;   // as a real screen, not thousands of frames
            gm = GameManager.Instance;
            var args = System.Environment.GetCommandLineArgs();
            int at = System.Array.IndexOf(args, "-wildlifetest");
            string part = at + 1 < args.Length && !args[at + 1].StartsWith("-") ? args[at + 1] : "all";
            var info = SaveSystem.Create("wildlifetest-temp-" + part + System.Diagnostics.Process.GetCurrentProcess().Id, 12345);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(2);
            gm.GetComponent<GoblinSpawner>().enabled = false;
            gm.GetComponent<WildlifeDirector>().enabled = false;   // only the animals this test makes, until the spawn part
            world = gm.World;
            if (part != "spawn")
            {
                WildlifeArena.Build(world, false);
                gm.SetDevMode(false);
                gm.Player.Teleport(WildlifeArena.At(0, 0));
                gm.Player.Frozen = true;
                yield return new WaitForSeconds(1f);
            }
            if (part == "all" || part == "bear") yield return Bear();
            if (part == "all" || part == "pack") yield return PackHunt();
            if (part == "all" || part == "lone") yield return Lone();
            if (part == "all" || part == "terrain") yield return Terrain();
            if (part == "all" || part == "spawn") yield return Spawning();
            Time.timeScale = 1f;
            gm.ExitToTitle();
            yield return null;
            yield return null;
            Check(WildAnimal.All.Count == 0, "leaving the world removes the animals");
            SaveSystem.Delete(info);
            Debug.Log("[Wildlife] FINISHED failures=" + failed);
            Application.Quit(failed == 0 ? 0 : 1);
        }

        // ---- helpers -------------------------------------------------------------------------------------------------

        WildlifeGroup Make(bool bear, params Vector3[] at)
        {
            var g = new WildlifeGroup(bear, at.Length > 1) { Home = at[0] };
            foreach (var p in at) WildAnimal.Spawn(g, p);
            gm.GetComponent<WildlifeSpawner>().Adopt(g);
            return g;
        }

        static void Remove(WildlifeGroup g) { foreach (var a in g.Members.ToArray()) DestroyImmediate(a.gameObject); }
        Vector3 Me => gm.Player.transform.position;
        void Stand(float x, float z, float up = .01f) => gm.Player.Teleport(WildlifeArena.At(x, z) + Vector3.up * up);
        float Gap(WildAnimal a) { var d = a.transform.position - Me; d.y = 0; return d.magnitude; }
        int lost;
        void Heal() { lost += PlayerHealth.Max - gm.Player.Health.Current; gm.Player.Health.SetCurrent(PlayerHealth.Max); }

        // Runs until 'done' or the time is up, healing the player and watching that nobody overlaps or stands in something.
        float closest; int inside;
        IEnumerator Until(WildlifeGroup g, System.Func<bool> done, float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end && !done())
            {
                yield return null;
                Heal();
                for (int i = 0; i < g.Members.Count; i++)
                {
                    var p = g.Members[i].transform.position;
                    for (int j = 0; j < i; j++) closest = Mathf.Min(closest, Vector3.Distance(p, g.Members[j].transform.position));
                    var b = world.GetBlock(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y + .6f), Mathf.FloorToInt(p.z));
                    if (BlockInfo.IsSolid(b) || BlockInfo.IsLiquid(b)) inside++;
                }
            }
        }

        // ---- the bear ------------------------------------------------------------------------------------------------

        IEnumerator Bear()
        {
            // Stay close: it warns first, facing you, and only then comes.
            Stand(0, 0); lost = 0;
            var g = Make(true, WildlifeArena.At(0, 9));
            var bear = g.Members[0];
            yield return Until(g, () => g.Mood == WildMood.Warn, 3f);
            Check(g.Mood == WildMood.Warn, "a bear that sees you close by warns first");
            float t0 = Time.time, attacked = -1f, facing = 0f;
            yield return Until(g, () => { facing = Mathf.Max(facing, Vector3.Dot(bear.transform.forward, (Me - bear.transform.position).normalized)); if (attacked < 0 && g.Mood == WildMood.Attack) attacked = Time.time - t0; return lost > 0; }, 10f);
            Check(facing > .97f && bear.Warning == false, $"it turns to face you ({facing:0.00})");
            Check(attacked > 2.4f && attacked < 5f, $"it attacks after {attacked:0.0} s if you stay");
            Check(lost > 0, $"and it hits ({lost} half-hearts)");
            Stand(0, -24);
            t0 = Time.time;
            yield return Until(g, () => !g.Alert, 6f);
            Check(!g.Alert && Time.time - t0 < 2f, $"it gives up when you get far away ({Time.time - t0:0.0} s)");
            int changes = g.Changes;
            Remove(g);

            // Back off while it warns: nothing happens.
            Stand(0, 0); lost = 0;
            g = Make(true, WildlifeArena.At(0, 9));
            yield return Until(g, () => g.Mood == WildMood.Warn, 3f);
            yield return Until(g, () => false, 1f);
            Stand(0, -8);
            yield return Until(g, () => !g.Alert, 3f);
            Check(!g.Alert && lost == 0, "back off while it warns, and it lets you be");
            Remove(g);

            // Hit it, and there is no warning.
            Stand(0, 0);
            g = Make(true, WildlifeArena.At(0, 14));
            yield return Until(g, () => false, .5f);
            g.Members[0].Hurt(5);
            Check(g.Mood == WildMood.Attack, "a bear you hurt attacks at once");
            // You out of its reach on a pillar: no endless siege.
            for (int y = 0; y < 5; y++) world.SetBlock(WildlifeArena.X, WildlifeArena.Y + y, WildlifeArena.Z, BlockType.Stone);
            Stand(0, 0, 5.01f);
            t0 = Time.time;
            yield return Until(g, () => !g.Alert, 25f);
            Check(!g.Alert, $"it gives up on somebody it cannot reach ({Time.time - t0:0.0} s)");
            for (int y = 0; y < 5; y++) world.SetBlock(WildlifeArena.X, WildlifeArena.Y + y, WildlifeArena.Z, BlockType.Air);
            Remove(g);

            // On the edge of its notice: no flickering between moods.
            Stand(0, 0);
            g = Make(true, WildlifeArena.At(0, WildlifeSettings.BearNotice));
            changes = g.Changes;
            t0 = Time.time;
            int n = 0;
            yield return Until(g, () => { n++; Stand(0, Mathf.Sin(n * .15f) * .6f); return false; }, 8f);
            Check(g.Changes - changes <= 6, $"at the edge of its notice its mood does not flicker ({g.Changes - changes} changes in 8 s)");
            Remove(g);
        }

        // ---- the pack ------------------------------------------------------------------------------------------------

        IEnumerator PackHunt()
        {
            // One pack wolf in reach, facing the player. Tick through contact but not a second bite.
            yield return new WaitForSeconds(.6f);   // a hit from the part before leaves you safe for half a second
            Stand(0, 0);
            gm.Player.Health.SetCurrent(PlayerHealth.Max);
            var pack = new WildlifeGroup(false, true);
            var attacker = WildAnimal.Spawn(pack, Me + Vector3.forward);
            attacker.transform.rotation = Quaternion.LookRotation(Vector3.back);
            pack.Think(world, WorldPlayers.All(), Time.time);
            for (int i = 0; i < Mathf.CeilToInt(CombatSettings.Wolf.Windup * 60f) + 6; i++) attacker.Tick(world, 1f / 60f);
            Check(gm.Player.Health.Current == PlayerHealth.Max - CombatSettings.Wolf.Damage, $"one wolf bite costs {CombatSettings.Wolf.Damage} half-hearts ({gm.Player.Health.Current} left, last hurt {Time.time - gm.Player.Health.LastHurtTime:0.0} s ago)");
            Remove(pack);
            yield return new WaitForSeconds(1f);

            closest = 99f; inside = 0;
            Stand(0, 0); Heal(); lost = 0;
            var g = Make(false, WildlifeArena.At(0, 13), WildlifeArena.At(-2, 14), WildlifeArena.At(2, 14), WildlifeArena.At(0, 15.5f));
            var biters = new HashSet<WildAnimal>();
            float widest = 360f, t0 = Time.time, first = -1f;
            yield return Until(g, () =>
            {
                foreach (var a in g.Members) if (a.Attack > 0f) biters.Add(a);
                if (biters.Count > 0 && first < 0f) first = Time.time - t0;
                if (g.Closing && g.Members.All(a => Gap(a) < 7f))
                {
                    var angles = g.Members.Select(a => Mathf.Repeat(g.Angle(a.transform.position), 360f)).OrderBy(x => x).ToList();
                    float gap = 360f - angles[angles.Count - 1] + angles[0];
                    for (int i = 1; i < angles.Count; i++) gap = Mathf.Max(gap, angles[i] - angles[i - 1]);
                    widest = Mathf.Min(widest, gap);
                }
                return Time.time - t0 > 12f;
            }, 14f);
            Check(first > 0f && first < 9f, $"the pack attacks ({first:0.0} s until the first bite)");
            Check(biters.Count >= 3, $"together: {biters.Count} of 4 bite");
            Check(widest < 170f, $"from different sides (the biggest open side is {widest:0} degrees)");
            Check(closest > .6f, $"without running through each other (never nearer than {closest:0.00})");
            Debug.Log($"[Wildlife] note: a pack takes {lost} half-hearts in 12 s from somebody who stands still");
            Stand(0, -30);
            t0 = Time.time;
            yield return Until(g, () => !g.Alert, 6f);
            Check(!g.Alert, $"the pack gives up when you get away ({Time.time - t0:0.0} s)");

            // A player who keeps running in front of them is not followed for ever.
            for (int i = 0; i < g.Members.Count; i++) g.Members[i].transform.position = g.Members[i].transform.position;
            Stand(0, 0);
            Remove(g);
            g = Make(false, WildlifeArena.At(18, 9), WildlifeArena.At(20, 9), WildlifeArena.At(19, 11));
            float angle = 0f; t0 = Time.time;
            yield return Until(g, () => { angle += Time.deltaTime * 9f / 14f; Stand(Mathf.Sin(angle) * 14f, Mathf.Cos(angle) * 14f); return Time.time - t0 > 3f && !g.Alert; }, 60f);
            Check(!g.Alert, $"no endless chase ({Time.time - t0:0} s after somebody they cannot catch)");

            // The last one left loses its nerve.
            Remove(g);
            Stand(0, 0);
            g = Make(false, WildlifeArena.At(0, 8), WildlifeArena.At(2, 8), WildlifeArena.At(-2, 8));
            yield return Until(g, () => g.Alert, 3f);
            g.Members[0].Hurt(100);
            yield return null;
            g.Members[0].Hurt(100);
            yield return null; yield return null;
            Check(g.Members.Count == 1 && g.Mood == WildMood.Flee, "the last wolf of a pack runs");
            Check(FindObjectsByType<WildCorpse>().Length == 2, "a dead wolf leaves a body for a moment");
            Remove(g);
        }

        IEnumerator Lone()
        {
            Stand(0, 0); Heal(); lost = 0;
            var g = Make(false, WildlifeArena.At(0, 9));
            var wolf = g.Members[0];
            yield return Until(g, () => g.Mood == WildMood.Flee, 3f);
            Check(g.Mood == WildMood.Flee, "a lone wolf flees");
            yield return Until(g, () => !g.Alert, 10f);
            Check(Gap(wolf) > 18f && lost == 0, $"it gets away and never bites ({Gap(wolf):0} blocks)");
            Remove(g);
        }

        // ---- slopes, trees and water ----------------------------------------------------------------------------------

        IEnumerator Terrain()
        {
            WildlifeArena.Build(world);
            world.BeginBatch();
            var rng = new System.Random(5);
            for (int i = 0; i < 70; i++)
            {
                int x = rng.Next(-30, 31), z = rng.Next(-30, 6);
                if (Mathf.Abs(x) < 3 && Mathf.Abs(z) < 3) continue;
                for (int y = 0; y < 5; y++) world.SetBlock(WildlifeArena.X + x, WildlifeArena.Y + y, WildlifeArena.Z + z, BlockType.Log);
            }
            for (int x = -16; x <= -9; x++) for (int z = 8; z <= 18; z++) world.SetBlock(WildlifeArena.X + x, WildlifeArena.Y - 1, WildlifeArena.Z + z, BlockType.Water);
            world.EndBatch();
            gm.GetComponent<LiquidSystem>().enabled = false;
            yield return new WaitForSeconds(.5f);

            // At peace for two minutes.
            gm.SetDevMode(true);
            Stand(28, 28);
            Time.timeScale = 4f;
            closest = 99f; inside = 0;
            var pack = Make(false, WildlifeArena.At(0, 0), WildlifeArena.At(1.5f, 0), WildlifeArena.At(0, 1.5f), WildlifeArena.At(-1.5f, 0));
            var bear = Make(true, WildlifeArena.At(-2, 21));
            var moods = new HashSet<WildMood>();
            float walked = 0f, farthest = 0f, apart = 0f, slide = 0f, sunk = 0f, trod = 0f, worst = 0f;
            Vector3 was = pack.Members[0].transform.position;
            var soles = new Dictionary<(WildAnimal, int), Vector3>();
            yield return Until(pack, () =>
            {
                moods.Add(pack.Mood); moods.Add(bear.Mood);
                var p = pack.Members[0].transform.position;
                walked += Vector3.Distance(p, was); was = p;
                foreach (var a in pack.Members) { farthest = Mathf.Max(farthest, Vector3.Distance(a.transform.position, pack.Home)); apart = Mathf.Max(apart, Vector3.Distance(a.transform.position, p)); }
                foreach (var a in pack.Members.Concat(bear.Members))
                {
                    if (a.Resting || a.Model.Ground == null) { for (int i = 0; i < 4; i++) soles.Remove((a, i)); continue; }
                    for (int i = 0; i < 4; i++)
                    {
                        var s = a.Model.Sole(i);
                        sunk = Mathf.Max(sunk, a.Model.Ground(new Vector3(s.x, a.transform.position.y, s.z)) - s.y);
                        // On the ground in this frame and the last: how far did it slip?
                        if (a.Model.Planted(i) && soles.TryGetValue((a, i), out var old)) { var d = s - old; d.y = 0; slide += d.magnitude; worst = Mathf.Max(worst, d.magnitude); }
                        if (a.Model.Planted(i)) soles[(a, i)] = s; else soles.Remove((a, i));
                    }
                }
                trod = walked;
                return false;
            }, 120f);
            Check(moods.Contains(WildMood.Stand) && moods.Contains(WildMood.Walk) && moods.Contains(WildMood.Rest), "at peace they stand, walk and rest");
            Check(walked > 15f, $"they get about between trees, steps and water ({walked:0} blocks in two minutes)");
            Check(farthest < 45f, $"and stay around their home (at most {farthest:0} blocks from it)");
            Check(apart < 14f && closest > .6f, $"the pack stays together ({apart:0.0}) without overlapping ({closest:0.00})");
            Check(inside == 0, $"nobody walks into a trunk or water ({inside})");
            Debug.Log($"[Wildlife] note: paws slipped {slide:0.0} blocks (at most {worst:0.000} in one frame) over {trod:0} walked by each of five animals; deepest sole {sunk:0.000} below the ground");
            Check(slide / (5f * 4f * Mathf.Max(1f, trod)) < .02f, $"paws on the ground stay put ({slide / (20f * Mathf.Max(1f, trod)):0.000} per block walked)");
            Check(sunk < .03f, $"and do not sink in ({sunk:0.000})");
            Remove(pack); Remove(bear);

            // Through the wood to somebody on the other side.
            Time.timeScale = 1f;
            foreach (bool isBear in new[] { true, false })
            {
                gm.SetDevMode(true);
                Stand(-6, -20); inside = 0; Heal(); lost = 0;
                var far = Spot(8, -4);
                var g = isBear ? Make(true, far) : Make(false, far, Spot(10, -4), Spot(8, -2));
                gm.SetDevMode(false);
                float t0 = Time.time, best = 99f;
                var target = g.Members[0];
                g.Members[0].Hurt(1);
                yield return Until(g, () => { foreach (var a in g.Members) best = Mathf.Min(best, Gap(a)); return lost > 0; }, 20f);
                Check(lost > 0, $"{(isBear ? "a bear" : "wolves")} find the way round trees to you ({Time.time - t0:0.0} s, nearest {best:0.0})");
                Check(inside == 0, "without going through one");
                Remove(g);
            }
            gm.GetComponent<LiquidSystem>().enabled = true;
        }

        // The nearest free place to this one.
        Vector3 Spot(int x, int z)
        {
            for (int r = 0; r < 6; r++)
                for (int i = -r; i <= r; i++)
                    for (int j = -r; j <= r; j++)
                    {
                        bool ok = true;
                        for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++) ok &= world.GetBlock(WildlifeArena.X + x + i + a, WildlifeArena.Y, WildlifeArena.Z + z + j + b) == BlockType.Air;
                        if (ok) return WildlifeArena.At(x + i, z + j);
                    }
            return WildlifeArena.At(x, z);
        }

        // ---- turning up by themselves ----------------------------------------------------------------------------------

        IEnumerator Spawning()
        {
            gm.SetDevMode(true);   // animals leave a developer alone, so nobody has to survive the wait
            var gen = world.Generator;
            // The first spot whose surroundings are forest too, so most of the spawner's rolls land in one.
            bool Forest(int x, int z) { var b = gen.Biomes.At(x, z); return b == Biome.OakForest || b == Biome.SpruceForest; }
            int fx = 0, fz = 0;
            for (int x = 3000; x < 7000 && fx == 0; x += 40)
                for (int z = 3000; z < 8500; z += 40)
                    if (Forest(x, z) && Forest(x + 40, z) && Forest(x - 40, z) && Forest(x, z + 40) && Forest(x, z - 40) && gen.Sample(x, z).Water < 0)
                    { fx = x; fz = z; break; }
            Check(fx != 0, $"found a forest (at {fx}, {fz})");
            if (fx == 0) yield break;
            // Only bears and wolves, and quicker than in the game.
            WildlifeSettings.SpawnEveryMin = 3f; WildlifeSettings.SpawnEveryMax = 5f; WildlifeSettings.RetryAfter = .3f;
            gm.GetComponent<AnimalSpawner>().enabled = false;
            gm.GetComponent<NatureManager>().enabled = false;
            gm.GetComponent<WildlifeDirector>().enabled = true;
            gm.Player.Teleport(new Vector3(fx + .5f, gen.Height(fx, fz) + 1.01f, fz + .5f));
            yield return new WaitForSeconds(3);
            int bears = 0, packs = 0, loners = 0, badSpots = 0, mostBears = 0, oddPacks = 0, move = 0;
            float start = Time.time;
            Time.timeScale = 5f;
            var met = new HashSet<WildlifeGroup>();
            while (Time.time - start < 420f && !(bears > 0 && packs > 0 && loners > 0))
            {
                foreach (var a in WildAnimal.All)
                {
                    if (a.Fish != null || a.Spider != SpiderKind.None) continue;
                    if (met.Add(a.Group)) { if (a.Bear) bears++; else if (a.Group.Pack) { packs++; if (a.Group.Members.Count < 3 || a.Group.Members.Count > 4) oddPacks++; } else loners++; }
                    var p = Vector3Int.FloorToInt(a.transform.position + Vector3.up * .1f);
                    if (HalfBlocks.SolidAt(world, a.transform.position + Vector3.up * .1f) && !BlockInfo.IsLeaves(world.GetBlock(p.x, p.y, p.z))) badSpots++;
                }
                mostBears = Mathf.Max(mostBears, WildAnimal.All.Count(a => a.Bear));
                // Walk on now and then: a place has one of each at most.
                if (Time.time - start > (move + 1) * 40f)
                {
                    int x = fx + ++move * 150;
                    gm.Player.Teleport(new Vector3(x + .5f, gen.Height(x, fz) + 1.01f, fz + .5f));
                }
                yield return null;
            }
            Time.timeScale = 1f;
            Check(bears > 0 && packs > 0 && loners > 0, $"bears, packs and lone wolves turn up by themselves ({bears}, {packs}, {loners} after {Time.time - start:0} s)");
            Check(mostBears <= 2 && oddPacks == 0, $"bears alone, packs of 3 or 4 ({mostBears} bears at most, {oddPacks} odd packs)");
            Check(badSpots == 0, $"no animal stands inside a solid block ({badSpots})");
        }
    }
}
