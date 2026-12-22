using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Counts the animals over ten minutes and looks at every one that appears: how many came together, how far from the
    /// players, in their view or not, near the start or not. "-wildcount new", "save" (a world saved and opened again),
    /// "forest" or "walk" (away and back again and again). With a second game: "-mptest counthost -bandrun FOLDER" and
    /// "-mptest countclient -bandrun FOLDER".
    /// </summary>
    public sealed class WildlifeCountTest : MonoBehaviour
    {
        static string part;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var args = System.Environment.GetCommandLineArgs();
            int at = System.Array.IndexOf(args, "-wildcount");
            part = at >= 0 && at + 1 < args.Length ? args[at + 1] : MultiplayerTest.Mode == "counthost" ? "host" : MultiplayerTest.Mode == "countclient" ? "client" : null;
            if (part != null) new GameObject("Wildlife count").AddComponent<WildlifeCountTest>();
        }

        GameManager gm;
        int failed;
        void Check(bool ok, string label) { if (!ok) failed++; Debug.Log("[WildCount] " + (ok ? "PASS " : "FAIL ") + part + ": " + label); }

        static bool Beast(WildAnimal a) => a != null && a.Fish == null && a.Spider == SpiderKind.None && a.Health > 0;
        static IEnumerable<Component> Everyone() =>
            Chicken.All.Where(c => c != null && !c.Farm.Kept).Cast<Component>()
                .Concat(Animal.All.Where(a => a != null && a.Health > 0 && !a.Farm.Kept)).Concat(WildAnimal.All.Where(Beast));

        static string Counts()
        {
            int chickens = Chicken.All.Count(c => c != null && !c.Farm.Kept), farm = Animal.All.Count(a => a.Traits.Farm && !a.Farm.Kept), wild = Animal.All.Count(a => !a.Traits.Farm);
            int bears = WildAnimal.All.Count(a => Beast(a) && a.Bear), wolves = WildAnimal.All.Count(a => Beast(a) && !a.Bear);
            return $"total {chickens + farm + wild + bears + wolves} (chickens {chickens}, goats and pigs {farm}, deer foxes rabbits {wild}, wolves {wolves}, bears {bears})";
        }

        IEnumerator Start()
        {
            while (GameManager.Instance == null) yield return null;
            yield return null;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = part == "host" || part == "client" ? 60 : 120;
            gm = GameManager.Instance;
            if (part == "client") yield return Client();
            else
            {
                string name = "wildcount-temp-" + part;
                foreach (var old in SaveSystem.List()) if (old.Name == name) SaveSystem.Delete(old);
                var info = SaveSystem.Create(name, 12345);
                gm.OpenWorld(info);
                if (part == "save")
                {
                    gm.SetDevMode(true);
                    yield return new WaitForSeconds(20f);
                    gm.ExitToTitle();
                    yield return new WaitForSeconds(1f);
                    info = SaveSystem.List().First(w => w.Name == name);
                    gm.OpenWorld(info);
                }
                if (part == "host") yield return Friend();
                yield return Count();
                gm.ExitToTitle();
                yield return null; yield return null;
                Check(!Everyone().Any(), "leaving the world removes the animals");
                SaveSystem.Delete(info);
            }
            Debug.Log("[WildCount] FINISHED failures=" + failed);
            Application.Quit(failed == 0 ? 0 : 1);
        }

        Vector3 Forest()
        {
            var gen = gm.World.Generator;
            bool F(int x, int z) { var b = gen.Biomes.At(x, z); return b == Biome.OakForest || b == Biome.SpruceForest; }
            for (int x = 3000; x < 7000; x += 40)
                for (int z = 3000; z < 8500; z += 40)
                    if (F(x, z) && F(x + 40, z) && F(x - 40, z) && F(x, z + 40) && F(x, z - 40) && gen.Sample(x, z).Water < 0) return new Vector3(x + .5f, gen.Height(x, z) + 1.01f, z + .5f);
            return gm.World.SpawnPoint();
        }

        static bool InView(VoxelWorld world, WorldPlayer who, Vector3 spot)
        {
            Vector3 d = spot - who.Eye;
            Vector3 look = who.Remote != null ? who.Remote.Look : GameManager.Instance.Player.CameraPivot.forward;
            if (Vector3.Angle(look, d) > 55f) return false;
            int steps = Mathf.CeilToInt(d.magnitude / .5f);
            for (int i = 1; i < steps; i++)
            {
                var q = Vector3Int.FloorToInt(who.Eye + d * (i / (float)steps));
                if (gm_.TryGetBlock(q.x, q.y, q.z, out var b) && BlockInfo.IsOpaque(b)) return false;
            }
            return true;
        }
        static VoxelWorld gm_ => GameManager.Instance.World;

        IEnumerator Count()
        {
            gm.GetComponent<GoblinSpawner>().enabled = false;
            gm.SetDevMode(true);
            var home = part == "forest" || part == "walk" ? Forest() : gm.World.SpawnPoint();
            if (part != "new" && part != "save") gm.Player.Teleport(home);
            var start = gm.World.SpawnPoint();
            var known = new HashSet<Component>();
            var times = new List<(float t, int herd)>();
            int seen = 0, close = 0, nearStart = 0, most = 0, mostNear = 0, burst = 0, came = 0, trip = 0;
            float nearest = float.MaxValue, t0 = Time.time, next = 0f;
            var marks = new Queue<float>(new[] { 0f, 10f, 30f, 60f, 120f, 300f, 600f });
            Time.timeScale = 10f;
            while (marks.Count > 0)
            {
                float t = Time.time - t0;
                var players = WorldPlayers.All();
                int now = 0;
                foreach (var a in Everyone())
                {
                    now++;
                    if (!known.Add(a)) continue;
                    came++;
                    times.Add((t, 0));
                    var p = a.transform.position;
                    float d = WorldPlayers.NearestFlat(players, p);
                    nearest = Mathf.Min(nearest, d);
                    if (d < 30f) close++;
                    if (new Vector2(p.x - start.x, p.z - start.z).magnitude < 40f) nearStart++;
                    if (players.Any(w => InView(gm.World, w, p + Vector3.up * .8f))) { seen++; Debug.Log($"[WildCount] {part}: {a.name} appeared in view, {d:0} blocks away at {t:0} s"); }
                }
                most = Mathf.Max(most, now);
                foreach (var w in players) mostNear = Mathf.Max(mostNear, Everyone().Count(a => WorldPlayers.NearestFlat(new List<WorldPlayer> { w }, a.transform.position) < 85f));
                burst = Mathf.Max(burst, times.Count(x => t - x.t < 10f));
                if (t >= marks.Peek()) { Debug.Log($"[WildCount] {part} at {marks.Dequeue():0} s: {Counts()}; new so far {WildlifeDirector.Instance.Spawned}, came back {WildlifeDirector.Instance.Returned}, put away {WildlifeDirector.Instance.PutAway}"); }
                if (part == "walk" && t >= next)
                {
                    // 150 blocks away and back, every 45 seconds.
                    next = t + 45f; trip++;
                    int x = Mathf.FloorToInt(home.x) + (trip % 2 == 0 ? 150 : 0), z = Mathf.FloorToInt(home.z);
                    gm.Player.Teleport(new Vector3(x + .5f, gm.World.Generator.Height(x, z) + 1.01f, z + .5f));
                }
                yield return null;
            }
            Time.timeScale = 1f;
            Debug.Log($"[WildCount] {part} SUMMARY most alive {most}, most around one player {mostNear}, appeared {came}, most within 10 s {burst}, in view {seen}, closer than 30 blocks {close} (nearest {nearest:0}), within 40 of the start {nearStart}");
            Judge(burst, seen, close, nearStart, most, mostNear);
        }

        void Judge(int burst, int seen, int close, int nearStart, int most, int mostNear)
        {
            var d = WildlifeDirector.Instance;
            Check(d.Spawned > 0, $"animals do turn up ({d.Spawned})");
            Check(burst <= 8, $"never a burst: at most two herds within 10 seconds ({burst} animals)");
            Check(seen == 0, $"none appears in view ({seen})");
            Check(close == 0 && nearStart == 0, $"none appears close to a player ({close}) or to the start ({nearStart})");
            Check(most <= WildlifeSettings.MaxTotal && mostNear <= WildlifeSettings.MaxPerPlayer, $"the caps hold: {most} of {WildlifeSettings.MaxTotal} in all, {mostNear} of {WildlifeSettings.MaxPerPlayer} around one player");
            if (part == "walk") Check(d.Spawned <= 2 * WildlifeSettings.MaxPerPlayer && d.Returned > 0, $"going away and coming back 13 times adds no extra animals ({d.Spawned} new ones for two places, {d.Returned} times one came back)");
        }

        // ---- two games ----------------------------------------------------------------------------------------------

        string Dir { get { var a = System.Environment.GetCommandLineArgs(); var d = a[System.Array.IndexOf(a, "-bandrun") + 1]; Directory.CreateDirectory(d); return d; } }
        static IEnumerator Until(System.Func<bool> done, float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < end) yield return null;
        }

        IEnumerator Friend()
        {
            yield return new WaitForSeconds(2f);
            gm.SetDevMode(true);
            NetSession.Instance.Host(false);
            yield return Until(() => Net.IsHost, 10f);
            File.WriteAllText(Path.Combine(Dir, "host-ready"), "");
            yield return Until(() => NetServer.Instance != null && NetServer.Instance.Players.Any(p => p.Welcomed), 90f);
            Check(NetServer.Instance.Players.Any(p => p.Welcomed), "a friend joined");
            Debug.Log("[WildCount] host when the friend joins: " + Counts());
        }

        IEnumerator Client()
        {
            yield return Until(() => File.Exists(Path.Combine(Dir, "host-ready")), 90f);
            for (int i = 0; i < 6 && !gm.InGame; i++)
            {
                NetSession.Instance.Join("127.0.0.1");
                yield return Until(() => gm.InGame || !NetSession.Instance.Busy, 20f);
                if (!gm.InGame) yield return new WaitForSeconds(1f);
            }
            Check(gm.InGame && Net.IsClient, "joined");
            float end = Time.realtimeSinceStartup + 63f, next = 0f;
            // The friend walks off, so there are two places to fill.
            yield return new WaitForSeconds(3f);
            var s = gm.World.SpawnPoint() + new Vector3(140f, 0f, 0f);
            s.y = gm.World.Generator.Height(Mathf.FloorToInt(s.x), Mathf.FloorToInt(s.z)) + 1.01f;
            gm.Player.Frozen = true;
            while (Time.realtimeSinceStartup < end && gm.InGame && Net.IsClient)
            {
                gm.Player.Teleport(s);
                if (Time.realtimeSinceStartup >= next) { next = Time.realtimeSinceStartup + 6f; Debug.Log("[WildCount] client sees " + Counts()); }
                yield return null;
            }
        }
    }
}
