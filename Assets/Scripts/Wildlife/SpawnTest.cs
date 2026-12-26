using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Watches every bear, wolf and fish that appears or disappears: how far from the players, and whether anybody had a clear line to that
    /// place, wherever they happened to look. "-spawntest lake" (walk up to a lake and stand there for ten real minutes; "-spawnminutes 2"
    /// for less), "save" (open a saved world again), "return" (leave and come back), "spread" (a long walk). Two games:
    /// "-mptest spawnhost -bandrun FOLDER" and "-mptest spawnclient -bandrun FOLDER", each at its own shore for ten minutes; the friend
    /// judges by what their own game shows. The parts for polar bears and howls are in SpawnTestNorth.cs.
    /// </summary>
    public sealed partial class SpawnTest : MonoBehaviour
    {
        static string part;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            string mode = MultiplayerTest.Mode;
            part = mode == "spawnhost" ? "host" : mode == "spawnclient" ? "client" : mode == "northhost" || mode == "northclient" || mode == "roamhost" || mode == "roamclient" ? mode : Arg("-spawntest", null);
            if (part != null) new GameObject("Spawn test").AddComponent<SpawnTest>();
        }

        static string Arg(string name, string or)
        {
            var a = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(a, name);
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : or;
        }
        static float Number(string name, float or) => float.TryParse(Arg(name, ""), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : or;
        static float Minutes => Number("-spawnminutes", 10f);

        // A number of WildlifeSettings by name, so that this check also runs on a build from before it had that number.
        static float Rule(string name, float or) { var f = typeof(WildlifeSettings).GetField(name); return f == null ? or : System.Convert.ToSingle(f.GetValue(null)); }

        GameManager gm;
        int failed;
        void Check(bool ok, string label) { if (!ok) failed++; Debug.Log("[Spawn] " + (ok ? "PASS " : "FAIL ") + part + ": " + label); }
        void Note(string s) => Debug.Log("[Spawn] " + part + ": " + s);

        // ---- the watcher -----------------------------------------------------------------------------------------------

        enum Sort { Bear, Wolf, Fish }
        sealed class Seen { public Sort Sort; public object Group; public Vector3 At; public WildAnimal Body; }
        struct Event { public Sort Sort; public bool Came, Line, Screen; public float T, D; public object Group; }

        readonly Dictionary<WildAnimal, Seen> known = new Dictionary<WildAnimal, Seen>();
        readonly List<Event> events = new List<Event>();
        readonly Dictionary<Sort, float> apart = new Dictionary<Sort, float>();   // least distance to another group of the same sort, when one appeared
        readonly HashSet<object> groups = new HashSet<object>();
        bool watching;
        float began;
        readonly List<WorldPlayer> before = new List<WorldPlayer>();   // where everybody was when this frame began: that is what the game decided by
        int most;
        float closest = 999f, visitAt = -1f;       // how near a fish came to this player, and when one was first within 30 blocks

        static float Flat(Vector3 a, Vector3 b) { float x = a.x - b.x, z = a.z - b.z; return Mathf.Sqrt(x * x + z * z); }
        static float Middle(Sort s) => s == Sort.Bear ? .9f : s == Sort.Wolf ? .6f : 0f;

        void Watch() { known.Clear(); events.Clear(); apart.Clear(); groups.Clear(); most = 0; closest = 999f; visitAt = -1f; began = Time.time; watching = true; }

        void LateUpdate()
        {
            if (!watching || gm == null || !gm.InGame) return;
            var players = WorldPlayers.All();
            int fish = 0;
            foreach (var a in WildAnimal.All)
            {
                if (a == null || a.Spider != SpiderKind.None || a.Dire || a.Health <= 0) continue;
                var sort = a.Fish != null ? Sort.Fish : a.Bear ? Sort.Bear : Sort.Wolf;
                if (sort == Sort.Fish) fish++;
                if (sort == Sort.Fish)
                {
                    float d = Flat(a.transform.position, gm.Player.transform.position);
                    closest = Mathf.Min(closest, d);
                    if (d < 30f && visitAt < 0f) visitAt = Time.time - began;
                }
                if (known.TryGetValue(a, out var k)) { k.At = a.transform.position; continue; }
                known[a] = k = new Seen { Sort = sort, Group = a.Group, At = a.transform.position, Body = a };
                Record(true, k, players);
                if (groups.Add(k.Group))
                    foreach (var o in known.Values)
                        if (o.Sort == sort && o.Group != k.Group && o.Body != null) apart[sort] = Mathf.Min(apart.TryGetValue(sort, out float was) ? was : 9999f, Flat(o.At, k.At));
            }
            most = Mathf.Max(most, fish);
            foreach (var k in known.Values.ToArray())
            {
                if (k.Body != null && k.Body.isActiveAndEnabled) continue;
                known.Remove(known.First(x => x.Value == k).Key);
                Record(false, k, players);
            }
            before.Clear();
            before.AddRange(players);
        }

        void Record(bool came, Seen k, List<WorldPlayer> players)
        {
            var e = new Event { Came = came, Sort = k.Sort, Group = k.Group, T = Time.time - began, D = Mathf.Max(WorldPlayers.NearestFlat(players, k.At), before.Count == players.Count ? WorldPlayers.NearestFlat(before, k.At) : 0f) };
            foreach (var p in players)
            {
                // The haze hides everything beyond this player's own view, and there is no land there that could be in the way.
                float view = p.Remote == null ? Mathf.Min(WildSight.Range - 4f, VideoSettings.View) : WildSight.Range - 4f;
                if (Vector3.Distance(p.Eye, k.At) > view || !Clear(p.Eye, k.At + Vector3.up * Middle(k.Sort))) continue;
                e.Line = true;
                // Why: did the game's own look miss it, or did the player move into view in this very moment?
                float tall = k.Sort == Sort.Fish ? .3f : k.Sort == Sort.Bear ? 1.65f : 1.15f, wide = k.Sort == Sort.Fish ? .9f : k.Sort == Sort.Bear ? 2.4f : 1.6f;
                var at = k.At - Vector3.up * (k.Sort == Sort.Fish ? .15f : 0f);
                bool then = before.Count > 0 && before.Any(b => Clear(b.Eye, k.At + Vector3.up * Middle(k.Sort)));
                Note($"{k.Sort} at {k.At} in a clear line from {p.Eye}; a moment before {(then ? "too" : "not")}, eye then {(before.Count > 0 ? before[0].Eye : Vector3.zero)}; the game's own look now says {(WildSight.Seen(gm.World, players, at, tall, wide) ? "seen" : "hidden")}, frame {Time.deltaTime * 1000f:0} ms");
                var look = p.Remote != null ? p.Remote.Look : gm.Player.CameraPivot.forward;
                e.Screen |= Vector3.Angle(look, k.At - p.Eye) < 50f;
            }
            events.Add(e);
            Debug.Log($"[Spawn] {part}: {(came ? "+" : "-")} {k.Sort} at {e.T:0} s, {e.D:0} blocks away, {k.At.x:0} {k.At.z:0}{(e.Line ? e.Screen ? ", ON SCREEN" : ", in plain sight behind somebody" : "")}");
        }

        // Nothing solid in between, whatever way they look. Leaves have holes: one block of them hides nothing.
        bool Clear(Vector3 eye, Vector3 spot)
        {
            var d = spot - eye;
            int steps = Mathf.CeilToInt(d.magnitude / .25f);
            float cover = 0f;
            var last = new Vector3Int(int.MinValue, 0, 0);
            for (int i = 1; i < steps; i++)
            {
                var q = Vector3Int.FloorToInt(eye + d * (i / (float)steps));
                if (q == last) continue;
                last = q;
                if (!gm.World.TryGetBlock(q.x, q.y, q.z, out var b) || !BlockInfo.IsOpaque(b)) continue;
                cover += BlockInfo.IsLeaves(b) ? .5f : 1f;
                if (cover >= 1f) return false;
            }
            return true;
        }

        /// <summary>What happened, in one line for each sort, and the rules that always hold.</summary>
        void Judge(bool host, float skip = 0f)
        {
            foreach (Sort s in System.Enum.GetValues(typeof(Sort)))
            {
                var came = events.Where(e => e.Came && e.Sort == s && e.T >= skip).ToList();
                var went = events.Where(e => !e.Came && e.Sort == s && e.T >= skip).ToList();
                float near = came.Count > 0 ? came.Min(e => e.D) : 0f;
                Note($"SUMMARY {s}: {came.Count} appeared in {came.Select(e => e.Group).Distinct().Count()} groups, nearest {near:0} blocks, in plain sight {came.Count(e => e.Line)} (on screen {came.Count(e => e.Screen)}); " +
                    $"{went.Count} went, nearest {(went.Count > 0 ? went.Min(e => e.D) : 0f):0}, in plain sight {went.Count(e => e.Line)}; nearest other group {(apart.TryGetValue(s, out float g) ? g.ToString("0") : "-")}");
                if (came.Count > 0) Check(came.All(e => !e.Line), $"no {s} appeared where anybody could see it ({came.Count(e => e.Line)} of {came.Count})");
                if (went.Count > 0) Check(went.All(e => !e.Line), $"no {s} vanished before anybody's eyes ({went.Count(e => e.Line)} of {went.Count})");
                if (!host || came.Count == 0) continue;
                float min = s == Sort.Fish ? Rule("FishMin", 64f) : Rule("DangerMin", 80f), gap = s == Sort.Fish ? Rule("FishSpacing", 48f) : s == Sort.Bear ? Rule("BearSpacing", 160f) : Rule("WolfSpacing", 160f);
                Check(near >= min - 1f, $"every {s} appeared at least {min:0} blocks from everybody (nearest {near:0})");
                if (apart.TryGetValue(s, out float least)) Check(least >= gap - 12f, $"{s} groups are kept {gap:0} blocks apart (nearest two {least:0}, a group is a few blocks wide)");
            }
            // Bears and packs share one clock, schools have their own.
            foreach (bool fish in new[] { false, true })
            {
                int burst = 0;
                foreach (var e in events) if (e.Came && e.T >= skip) burst = Mathf.Max(burst, events.Where(o => o.Came && (o.Sort == Sort.Fish) == fish && o.T >= e.T && o.T < e.T + 9.5f).Select(o => o.Group).Distinct().Count());
                if (host) Check(burst <= 1, $"no burst: {(fish ? "schools" : "bears and packs")} come one at a time, never two within ten seconds ({burst})");
            }
        }

        // ---- places ----------------------------------------------------------------------------------------------------

        struct Shore { public Vector3 Stand, Middle; }

        // Still water big enough for fish near the middle of the map, and dry land beside it. 'other' asks for another side of the same lake.
        Shore Lake(int other = 0)
        {
            var gen = gm.World.Generator;
            bool Wet(int x, int z) { var c = gen.Sample(x, z); return c.Water > c.Ground && gen.RiverDistance(x, z) >= .013f && c.Biome != Biome.Snow; }
            int bx = 0, bz = 0, best = 0;
            for (int x = 3600; x < 6400; x += 36)
                for (int z = 2600; z < 6600; z += 36)
                {
                    if (!Wet(x, z)) continue;
                    int n = 0;
                    for (int i = -80; i <= 80; i += 10) for (int j = -80; j <= 80; j += 10) if (Wet(x + i, z + j)) n++;
                    if (n > best && n < 200) { best = n; bx = x; bz = z; }
                }
            // The shortest ways out of the water.
            var shores = new List<(int d, Vector3 at)>();
            for (int a = 0; a < 24; a++)
            {
                var way = Quaternion.Euler(0f, a * 15f, 0f) * Vector3.forward;
                int dry = 0;
                for (int d = 4; d < 140 && dry < 3; d++)
                {
                    int x = bx + Mathf.RoundToInt(way.x * d), z = bz + Mathf.RoundToInt(way.z * d);
                    dry = gen.Sample(x, z).Water < 0 ? dry + 1 : 0;
                    if (dry == 2) shores.Add((d, new Vector3(x + .5f, gen.Height(x, z) + 1.01f, z + .5f)));
                }
            }
            shores.Sort((p, q) => p.d.CompareTo(q.d));
            var stand = shores[0].at;
            if (other > 0) stand = shores.OrderByDescending(s => Flat(s.at, shores[0].at)).First().at;
            Note($"lake at {bx}, {bz} ({best} of 289 points are water), standing at {stand}");
            return new Shore { Stand = stand, Middle = new Vector3(bx + .5f, stand.y, bz + .5f) };
        }

        Vector3 Ground(float x, float z) => new Vector3(x, gm.World.Generator.Height(Mathf.FloorToInt(x), Mathf.FloorToInt(z)) + 1.01f, z);

        // Walks in a straight line over the land at a sprint, looking ahead and about.
        IEnumerator Walk(Vector3 from, Vector3 to, float speed = 6f)
        {
            float far = Flat(from, to), t0 = Time.time;
            while (true)
            {
                float k = Mathf.Clamp01((Time.time - t0) * speed / far);
                var p = Vector3.Lerp(from, to, k);
                gm.Player.Teleport(Ground(p.x, p.z));
                gm.Player.Yaw = Mathf.Atan2(to.x - from.x, to.z - from.z) * Mathf.Rad2Deg + Mathf.Sin(Time.time * .4f) * 60f;
                if (k >= 1f) yield break;
                yield return null;
            }
        }

        // Stands there like somebody enjoying the view: mostly out over the water, now and then all the way round.
        IEnumerator Stand(Shore s, float seconds)
        {
            float end = Time.time + seconds, turn = 0f, next = Time.time + 60f;
            while (Time.time < end)
            {
                gm.Player.Teleport(s.Stand);
                if (Time.time > turn)
                {
                    turn = Time.time + Random.Range(2f, 7f);
                    var to = s.Middle - s.Stand;
                    gm.Player.Yaw = Random.value < .65f ? Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg + Random.Range(-45f, 45f) : Random.Range(0f, 360f);
                }
                if (Time.time > next)
                {
                    next += 60f;
                    int near = WildAnimal.All.Count(a => a != null && a.Fish != null && Flat(a.transform.position, s.Stand) < 48f);
                    Note($"{(Time.time - began) / 60f:0.0} min: {WildAnimal.All.Count(a => a != null && a.Fish != null)} fish ({near} within 48 blocks), {WildAnimal.All.Count(a => a != null && a.Bear)} bears, {WildAnimal.All.Count(a => a != null && !a.Bear && a.Fish == null && a.Spider == SpiderKind.None)} wolves");
                }
                yield return null;
            }
        }

        // ---- the parts -------------------------------------------------------------------------------------------------

        partial void Extra(string name, ref IEnumerator run);

        IEnumerator Start()
        {
            while (GameManager.Instance == null) yield return null;
            yield return null;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
            gm = GameManager.Instance;
            // "-spawnview 18": somebody who sees much further than usual (for this run only, nothing is saved).
            GameSettings.Trial = true;
            if (Number("-spawnview", 0f) > 0f) GameSettings.ViewChunks = (int)Number("-spawnview", 0f);
            Note($"sees {VideoSettings.View:0} blocks far");
            if (part == "client") yield return Client();
            else if (part == "northclient") yield return NorthClient();
            else if (part == "roamclient") yield return RoamClient();
            else
            {
                string name = "spawntest-temp-" + part + System.Diagnostics.Process.GetCurrentProcess().Id;
                var info = SaveSystem.Create(name, 12345);
                gm.OpenWorld(info);
                yield return new WaitForSeconds(2f);
                gm.GetComponent<GoblinSpawner>().enabled = false;
                gm.SetDevMode(true);   // animals leave a developer alone, and the test player walks through trees
                gm.Player.Frozen = true;
                IEnumerator run = null;
                switch (part)
                {
                    case "lake": run = AtTheLake(); break;
                    case "host": run = Host(); break;
                    case "roamhost": run = RoamHost(); break;
                    case "save": run = Again(name); break;
                    case "return": run = Return(); break;
                    case "spread": run = Spread(); break;
                    case "map": run = Map(); break;
                    case "follow": run = Follow(); break;
                    case "stock": run = Stock(); break;
                    default: Extra(part, ref run); break;
                }
                if (run != null) yield return run; else Check(false, "there is no such part");
                watching = false;
                Time.timeScale = 1f;
                Note($"cost of looking for places: {WildSight.Spent / Mathf.Max(1f, Time.realtimeSinceStartup):0.000} ms a second, longest {WildSight.Longest:0.00} ms, over 8 ms {WildSight.Slow} of {WildSight.Goes} times");
                gm.ExitToTitle();
                yield return null; yield return null;
                Check(!WildAnimal.All.Any(a => a != null), "leaving the world removes the animals");
                SaveSystem.Delete(SaveSystem.List().First(w => w.Name == name));
            }
            Debug.Log("[Spawn] FINISHED failures=" + failed);
            Application.Quit(failed == 0 ? 0 : 1);
        }

        // From far away, so that the lake comes into view on the way.
        Vector3 Outside(Shore s) { var away = (s.Stand - s.Middle); away.y = 0f; var p = s.Stand + away.normalized * 170f; return Ground(p.x, p.z); }

        IEnumerator AtTheLake()
        {
            var s = Lake();
            var far = Outside(s);
            gm.Player.Teleport(far);
            yield return new WaitForSeconds(3f);
            Watch();
            yield return Walk(far, s.Stand);
            int before = WildAnimal.All.Count(a => a != null && a.Fish != null);
            Note($"reached the shore after {Time.time - began:0} s: {before} fish");
            yield return Stand(s, Minutes * 60f);
            Note($"most fish at one time {most}, nearest to the player {closest:0} blocks, first within 30 blocks after {visitAt:0} s");
            Judge(true);
            Check(closest < 30f, $"fish swim in to where the player stands (as near as {closest:0} blocks, after {visitAt:0} s)");
            Check(events.Any(e => e.Came && e.Sort == Sort.Fish), $"there are fish in the lake (at most {most} at one time)");
        }

        IEnumerator Again(string name)
        {
            var s = Lake();
            gm.Player.Teleport(s.Stand);
            yield return new WaitForSeconds(15f);
            gm.ExitToTitle();
            yield return new WaitForSeconds(1f);
            gm.OpenWorld(SaveSystem.List().First(w => w.Name == name));
            Watch();
            yield return new WaitForSeconds(1f);
            gm.GetComponent<GoblinSpawner>().enabled = false;
            gm.SetDevMode(true);
            gm.Player.Frozen = true;
            yield return Stand(s, 150f);
            float first = events.Count > 0 ? events.Min(e => e.T) : 999f;
            Note($"first one after {first:0} s");
            Judge(true);
            Check(first >= 10f, $"nothing is there the moment a save opens (first after {first:0} s)");
        }

        IEnumerator Return()
        {
            var s = Lake();
            var far = Outside(s);
            var away = Ground(Mathf.Clamp(s.Stand.x + 600f, 50f, 9950f), s.Stand.z);
            Time.timeScale = 3f;
            gm.Player.Teleport(far);
            yield return new WaitForSeconds(3f);
            Watch();
            int trips = 6;
            for (int i = 0; i < trips; i++)
            {
                gm.Player.Teleport(far);
                yield return Walk(far, s.Stand);
                yield return Stand(s, 60f);
                gm.Player.Teleport(away);   // as a teleport home does
                yield return new WaitForSeconds(45f);
            }
            Judge(true);
            Note($"{trips} visits: {events.Count(e => e.Came)} animals appeared, {events.Where(e => e.Came).Select(e => e.Group).Distinct().Count()} groups");
        }

        // The woods in the middle of the map: 400 blocks of them to the east of here.
        Vector3 Woods()
        {
            var gen = gm.World.Generator;
            bool F(int x, int z) { var b = gen.Biomes.At(x, z); return b == Biome.OakForest || b == Biome.SpruceForest; }
            for (int x = 3000; x < 7000; x += 40)
                for (int z = 3000; z < 8000; z += 40)
                    if (F(x, z) && F(x + 200, z) && F(x + 400, z) && F(x + 200, z + 100) && gen.Sample(x, z).Water < 0) return Ground(x + .5f, z + .5f);
            return Ground(5000.5f, 5000.5f);
        }

        IEnumerator Spread()
        {
            var from = Woods(); var to = Ground(from.x + 400f, from.z);
            gm.GetComponent<AnimalSpawner>().enabled = false; gm.GetComponent<NatureManager>().enabled = false;   // so bears and wolves have the turns
            Time.timeScale = 4f;
            gm.Player.Teleport(from);
            yield return new WaitForSeconds(3f);
            Watch();
            for (int i = 0; i < 6; i++)
            {
                yield return Walk(from, to, 4.3f);
                yield return new WaitForSeconds(90f);
                (from, to) = (to, from);
            }
            Judge(true);
            Check(events.Any(e => e.Came && e.Sort == Sort.Bear) && events.Any(e => e.Came && e.Sort == Sort.Wolf), "bears and wolves do turn up");
            Check(!known.Keys.Any(a => a != null && a.Polar), "and no polar bear outside the snow");
        }

        // Walks up to the same lake four times, each time from somewhere else and with nothing there yet: it has fish by the time they come.
        IEnumerator Stock()
        {
            var fish = gm.GetComponent<WildlifeSpawner>().Fish;
            var gen = gm.World.Generator;
            var mid = Lake().Middle;
            int came = 0;
            const int Times = 4;
            for (int k = 0; k < Times; k++)
            {
                var way = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
                float d = 4f;
                for (int dry = 0; d < 140f && dry < 2; d++) dry = gen.Sample(Mathf.FloorToInt(mid.x + way.x * d), Mathf.FloorToInt(mid.z + way.z * d)).Water < 0 ? dry + 1 : 0;
                Vector3 shore = Ground(mid.x + way.x * d, mid.z + way.z * d), far = Ground(shore.x + way.x * 170f, shore.z + way.z * 170f);
                gm.Player.Teleport(far);
                yield return new WaitForSeconds(2f);
                fish.Clear(Time.time);
                yield return Walk(far, shore);
                Note($"from {way.x:0.0},{way.z:0.0}, there: {fish.Trace(shore)}");
                Time.timeScale = 4f;
                float t0 = Time.time;
                bool near = false;
                while (!near && Time.time - t0 < 240f)
                {
                    gm.Player.Teleport(shore);
                    near = WildAnimal.All.Any(a => a != null && a.Fish != null && Flat(a.transform.position, shore) < 30f);
                    yield return null;
                }
                Time.timeScale = 1f;
                if (near) came++;
                Note($"fish {(near ? $"come near after {Time.time - t0:0} s" : "do not come")}");
            }
            Check(came == Times, $"walking up to a lake from anywhere, there are fish in it ({came} of {Times} times)");
        }

        // One player who moves from shore to shore of the same lake: the school there comes after them, every time.
        IEnumerator Follow()
        {
            var fish = gm.GetComponent<WildlifeSpawner>().Fish;
            var shores = new[] { Lake(), Lake(1) };
            var far = Outside(shores[0]);
            gm.Player.Teleport(far);
            yield return new WaitForSeconds(3f);
            Watch();
            yield return Walk(far, shores[0].Stand);
            Time.timeScale = 4f;
            for (int k = 0; k < 5; k++)
            {
                var s = shores[k % 2];
                float t0 = Time.time, note = 0f, came = -1f;
                while (Time.time - t0 < 420f && came < 0f)
                {
                    gm.Player.Teleport(s.Stand);
                    if (WildAnimal.All.Any(a => a != null && a.Fish != null && Flat(a.transform.position, s.Stand) < 24f)) came = Time.time - t0;
                    if (Time.time >= note) { note = Time.time + 20f; Note($"{Time.time - t0:0} s: {fish.Trace(s.Stand)}"); }
                    yield return null;
                }
                Check(came >= 0f, $"shore {k % 2 + 1}, time {k / 2 + 1}: fish come within 24 blocks after {came:0} s");
                yield return new WaitForSeconds(20f);
            }
            Judge(true);
        }

        // The water of the test lake, seen from above: H and F are where host and friend stand, letters are waters that hang together.
        IEnumerator Map()
        {
            Shore host = Lake(), friend = Lake(1);
            const int N = 61, step = 4;
            var gen = gm.World.Generator;
            int ox = Mathf.FloorToInt((host.Stand.x + friend.Stand.x) * .5f) - N / 2 * step, oz = Mathf.FloorToInt((host.Stand.z + friend.Stand.z) * .5f) - N / 2 * step;
            var group = new int[N, N];
            int groups = 0;
            for (int i = 0; i < N; i++) for (int j = 0; j < N; j++) { var c = gen.Sample(ox + i * step, oz + j * step); group[i, j] = c.Water > c.Ground ? -1 : 0; }
            for (int i = 0; i < N; i++)
                for (int j = 0; j < N; j++)
                {
                    if (group[i, j] != -1) continue;
                    groups++;
                    var open = new Stack<(int, int)>();
                    open.Push((i, j));
                    while (open.Count > 0)
                    {
                        var (a, b) = open.Pop();
                        if (a < 0 || b < 0 || a >= N || b >= N || group[a, b] != -1) continue;
                        group[a, b] = groups;
                        open.Push((a + 1, b)); open.Push((a - 1, b)); open.Push((a, b + 1)); open.Push((a, b - 1));
                    }
                }
            int At(float v, int o) => Mathf.RoundToInt((v - o) / step);
            for (int j = N - 1; j >= 0; j--)
            {
                var line = new System.Text.StringBuilder();
                for (int i = 0; i < N; i++)
                    line.Append(i == At(host.Stand.x, ox) && j == At(host.Stand.z, oz) ? '1' : i == At(friend.Stand.x, ox) && j == At(friend.Stand.z, oz) ? '2' : group[i, j] == 0 ? '.' : (char)('A' + (group[i, j] - 1) % 26));
                Note("map " + line);
            }
            gm.Player.Teleport(host.Stand);
            yield return new WaitForSeconds(15f);
            // From every bit of water near one of them to the other.
            var way = new List<Vector3>();
            foreach (var (name, from, to) in new[] { ("host to friend", host.Stand, friend.Stand), ("friend to host", friend.Stand, host.Stand) })
            {
                int tried = 0, found = 0;
                for (int x = -24; x <= 24; x += 4)
                    for (int z = -24; z <= 24; z += 4)
                        if (PondFish.Spot(gm.World, Mathf.FloorToInt(from.x) + x, Mathf.FloorToInt(from.z) + z, out var p)) { tried++; if (WaterWay.Find(gm.World, p, to, WildlifeSettings.FishNear, way)) found++; }
                Note($"{name}: a way from {found} of {tried} places, {Flat(from, to):0} blocks apart");
            }
        }

        // ---- two games -------------------------------------------------------------------------------------------------

        static string Dir { get { var d = Arg("-bandrun", "."); Directory.CreateDirectory(d); return d; } }
        static bool Has(string f) => File.Exists(Path.Combine(Dir, f));
        static void Mark(string f) => File.WriteAllText(Path.Combine(Dir, f), "");
        static IEnumerator Until(System.Func<bool> done, float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < end) yield return null;
        }

        IEnumerator Host()
        {
            var s = Lake();
            gm.Player.Teleport(Outside(s));
            yield return new WaitForSeconds(3f);
            NetSession.Instance.Host(false);
            yield return Until(() => Net.IsHost, 10f);
            Watch();
            Mark("host-ready");
            yield return Until(() => NetServer.Instance != null && NetServer.Instance.Players.Any(p => p.Welcomed), 90f);
            Check(NetServer.Instance.Players.Any(p => p.Welcomed), "a friend joined");
            yield return Walk(Outside(s), s.Stand);
            yield return Stand(s, Minutes * 60f);
            yield return Until(() => Has("client-done"), 90f);
            Judge(true);
            Check(events.Any(e => e.Came && e.Sort == Sort.Fish), $"there are fish in the lake (at most {most} at one time)");
            Check(Minutes < 8f || closest < 30f, $"with a friend on another shore, fish swim in to the host as well (as near as {closest:0} blocks, first within 30 after {visitAt:0} s)");
            yield return Until(() => Has("client-left"), 20f);
        }

        // Host and friend run through the woods, seventy blocks apart, while bears and wolves turn up all the time, much closer together than in a
        // real game: does one ever appear or go where the host or the friend could see it? Each judges by what their own game shows.
        IEnumerator RoamHost()
        {
            WildlifeSettings.DangerEvery = 1f; WildlifeSettings.SpawnEveryMin = WildlifeSettings.SpawnEveryMax = 1f;
            WildlifeSettings.BearSpacing = WildlifeSettings.WolfSpacing = 40f;
            var from = Woods(); var to = Ground(from.x + 400f, from.z);
            gm.GetComponent<AnimalSpawner>().enabled = false; gm.GetComponent<NatureManager>().enabled = false;
            gm.Player.Teleport(from);
            yield return new WaitForSeconds(3f);
            NetSession.Instance.Host(false);
            yield return Until(() => Net.IsHost, 10f);
            Mark("host-ready");
            yield return Until(() => Has("in-place"), 90f);
            Watch();
            float end = Time.time + Minutes * 60f;
            for (; Time.time < end; (from, to) = (to, from)) yield return Walk(from, to);
            Mark("host-done");
            NoneSeen();
            yield return Until(() => Has("client-left"), 60f);
        }

        IEnumerator RoamClient()
        {
            yield return Until(() => Has("host-ready"), 90f);
            for (int i = 0; i < 6 && !gm.InGame; i++)
            {
                NetSession.Instance.Join("127.0.0.1");
                yield return Until(() => gm.InGame || !NetSession.Instance.Busy, 20f);
                if (!gm.InGame) yield return new WaitForSeconds(1f);
            }
            Check(gm.InGame && Net.IsClient, "joined");
            if (!gm.InGame) yield break;
            gm.Player.Frozen = true;
            gm.SetDevMode(true);
            var start = Woods(); var from = Ground(start.x + 330f, start.z + 70f); var to = Ground(start.x, start.z + 70f);
            gm.Player.Teleport(from);
            yield return new WaitForSeconds(8f);
            Mark("in-place");
            Watch();
            float end = Time.time + Minutes * 60f;
            for (; Time.time < end && !Has("host-done"); (from, to) = (to, from)) yield return Walk(from, to);
            NoneSeen(1f);
            gm.ExitToTitle();
            yield return new WaitForSeconds(.5f);
            Mark("client-left");
        }

        void NoneSeen(float skip = 0f)
        {
            watching = false;
            var beasts = events.Where(e => e.Sort != Sort.Fish && e.T >= skip).ToList();
            int came = beasts.Count(e => e.Came), went = beasts.Count - came, sawCome = beasts.Count(e => e.Came && e.Line), sawGo = beasts.Count(e => !e.Came && e.Line);
            Check(came > 5 && sawCome == 0, $"of {came} bears and wolves none appeared in sight ({sawCome} did)");
            Check(sawGo == 0, $"and of {went} none vanished in sight ({sawGo} did)");
        }

        IEnumerator Client()
        {
            yield return Until(() => Has("host-ready"), 90f);
            for (int i = 0; i < 6 && !gm.InGame; i++)
            {
                NetSession.Instance.Join("127.0.0.1");
                yield return Until(() => gm.InGame || !NetSession.Instance.Busy, 20f);
                if (!gm.InGame) yield return new WaitForSeconds(1f);
            }
            Check(gm.InGame && Net.IsClient, "joined");
            if (!gm.InGame) yield break;
            gm.Player.Frozen = true;
            gm.SetDevMode(true);
            var s = Lake(1);
            var far = Outside(s);
            gm.Player.Teleport(far);
            yield return new WaitForSeconds(8f);   // until the land there has come in
            Watch();
            yield return Walk(far, s.Stand);
            yield return Stand(s, Minutes * 60f - 20f);
            watching = false;
            Judge(false, 1f);   // what is there already when the friend starts to look is no news
            Check(events.Any(e => e.Came && e.Sort == Sort.Fish), $"the friend sees fish too (at most {most} at one time)");
            Check(Minutes < 4f || closest < 48f, $"fish swim in to the friend's shore as well (as near as {closest:0} blocks, first within 30 after {visitAt:0} s)");
            Mark("client-done");
            gm.ExitToTitle();
            yield return new WaitForSeconds(.5f);
            Mark("client-left");
        }
    }
}
