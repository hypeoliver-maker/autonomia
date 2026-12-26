using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Built game with -spidertest: climbing physics, routes, the nest, the scout and the swarm in a throwaway world, first
    /// in a closed cave of its own high above the ground and then in the real caves of the seed. With -spidershots FOLDER
    /// as well it saves pictures of what happens (needs graphics).
    /// </summary>
    public sealed class SpiderTests : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-spidertest") >= 0)
                new GameObject("Spider tests").AddComponent<SpiderTests>();
        }

        int failed, passed;
        string shots, part = "";         // -spiderpart body, look, nest, scout, breaking, roof, memory, far, caves or hunt: only that part (they can run side by side)
        GameManager gm;
        VoxelWorld world;
        WildlifeSpawner spawner;

        void Check(bool ok, string label)
        {
            if (ok) passed++; else failed++;
            Debug.Log("[Spider] " + (ok ? "PASS " : "FAIL ") + label);
        }

        static void Note(string s) => Debug.Log("[Spider] " + s);

        IEnumerator Start()
        {
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) { if (args[i] == "-spidershots") shots = args[i + 1]; if (args[i] == "-spiderpart") part = args[i + 1]; }
            if (shots != null) Directory.CreateDirectory(shots);
            while (GameManager.Instance == null) yield return null;
            yield return null;
            gm = GameManager.Instance;
            string name = "spidertest-temp" + part;
            foreach (var old in SaveSystem.List()) if (old.Name == name) SaveSystem.Delete(old);
            var info = SaveSystem.Create(name, 4242);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(2);
            world = gm.World;
            spawner = gm.GetComponent<WildlifeSpawner>();
            gm.GetComponent<GoblinSpawner>().enabled = false;
            gm.SetDevMode(false);
            Time.captureDeltaTime = 1f / 60;
            Random.InitState(5);
            SpiderBrain.Trace = true;

            bool Want(string p) => part == "" || part == p;
            if (part != "caves" && part != "hunt") Cave(world);
            if (Want("breaking")) yield return Breaking();
            if (Want("roof")) yield return RoofNest();
            if (Want("memory")) yield return Memory();
            if (Want("far")) yield return FarHunt();
            if (Want("pounce")) yield return Pounce();
            if (Want("body")) { yield return Physics(); yield return Fuzz(); }
            if (Want("look")) yield return Model();
            if (Want("nest")) yield return NestLife();
            if (Want("scout")) yield return ScoutKilled();
            if (Want("caves")) yield return RealCaves();
            if (Want("hunt")) yield return Encounters();

            Time.captureDeltaTime = 0;
            gm.ExitToTitle();
            yield return null;
            yield return null;
            string over = "";
            foreach (var a in WildAnimal.All) over += $" {(a == null ? "gone" : a.name + " " + a.Spider + " at " + a.transform.position + (a.Brain != null ? " with a brain" : ""))};";
            foreach (var v in SpiderNestView.All) over += $" nest at {v.Home.Cell} ({v.Pieces} pieces);";
            Check(over == "", "leaving the world removes spiders and nests" + (over == "" ? "" : ":" + over));
            SaveSystem.Delete(info);
            Debug.Log($"[Spider] FINISHED passed={passed} failures={failed}");
            Application.Quit(failed == 0 ? 0 : 1);
        }

        // ---- the test cave: inside 5000..5020 x 609..616 x 5000..5050, with a bend, pillars, ledges and a hole ------------------

        internal const int X0 = 5000, X1 = 5020, Y0 = 609, Y1 = 616, Z0 = 5000, Z1 = 5050;

        internal static void Cave(VoxelWorld world)
        {
            GameManager.Instance.Player.Teleport(new Vector3(X0 + 10.5f, Y0 + .01f, Z0 + 3.5f));
            world.BeginBatch();
            for (int x = X0 - 2; x <= X1 + 2; x++)
                for (int z = Z0 - 2; z <= Z1 + 2; z++)
                    for (int y = Y0 - 2; y <= Y1 + 2; y++)
                    {
                        bool inside = x >= X0 && x <= X1 && y >= Y0 && y <= Y1 && z >= Z0 && z <= Z1;
                        // Two walls that leave a gap on opposite sides: the nest is out of sight from the start.
                        if (inside && z >= Z0 + 24 && z <= Z0 + 25 && x < X0 + 12) inside = false;
                        if (inside && z >= Z0 + 33 && z <= Z0 + 34 && x > X0 + 9) inside = false;
                        world.SetBlock(x, y, z, inside ? BlockType.Air : BlockType.Stone);
                    }
            // Pillars, steps and a beam under the roof.
            foreach (var p in new[] { (4, 9), (15, 13), (8, 17), (14, 29), (5, 40) })
                for (int y = Y0; y <= Y0 + 3 + p.Item1 % 3; y++) world.SetBlock(X0 + p.Item1, y, Z0 + p.Item2, BlockType.Stone);
            for (int x = 0; x < 6; x++) for (int s = 0; s < 3; s++) world.SetBlock(X0 + x, Y0 + s, Z0 + 20 - s, BlockType.Stone);
            for (int x = X0; x <= X1; x++) world.SetBlock(x, Y1, Z0 + 14, BlockType.Stone);
            foreach (var l in new[] { (2, 5), (18, 6), (10, 15), (3, 22), (18, 22), (15, 29), (4, 30), (10, 38), (3, 46), (17, 46) })
                world.SetBlock(X0 + l.Item1, Y0, Z0 + l.Item2, BlockType.Lantern);
            world.EndBatch();
        }

        static bool Sound(VoxelWorld w, SpiderMover m)
        {
            var p = m.Point;
            if (float.IsNaN(p.x + p.y + p.z) || Mathf.Abs(m.Forward.magnitude - 1f) > .01f) return false;
            if (m.Air) return !SpiderGrid.Solid(w, SpiderGrid.CellOf(p));
            return SpiderGrid.Stands(w, m.Node.Cell, m.Face) && Mathf.Abs(Vector3.Dot(p, m.Up) - Mathf.Round(Vector3.Dot(p, m.Up))) < .01f;
        }

        IEnumerator Physics()
        {
            const float dt = 1f / 60;
            var m = new SpiderMover();
            // Straight across, up the wall, over the ceiling, down the other wall and back: once all the way round.
            m.Place(new SurfaceNode(new Vector3Int(X0 + 10, Y0, Z0 + 5), SpiderGrid.Floor), Vector3.right);
            var faces = new List<int> { m.Face };
            float jump = 0f, tip = 0f;
            bool sound = true;
            var was = m.DrawnPoint;
            var turned = m.DrawnTurn;
            for (int i = 0; i < 60 * 14 && faces.Count < 6; i++)
            {
                m.Tick(world, m.Forward * 6f, Vector3.zero, dt);
                if (m.Face != faces[faces.Count - 1]) faces.Add(m.Face);
                jump = Mathf.Max(jump, (m.DrawnPoint - was).magnitude);
                tip = Mathf.Max(tip, Quaternion.Angle(m.DrawnTurn, turned));
                was = m.DrawnPoint; turned = m.DrawnTurn;
                sound &= Sound(world, m) && !m.Air;
            }
            string round = string.Join(" ", faces);
            Check(round == "2 1 3 0 2" || round == "2 1 3 0 2 1", "runs floor, wall, ceiling, wall, floor without letting go (" + round + ")");
            Check(sound, "always holds a real block face on the way");
            Check(jump < .35f && tip < 26f, $"climbs smoothly: at most {jump:0.00} blocks and {tip:0} degrees in one frame");

            // Sideways: walks one way, looks another.
            m.Place(new SurfaceNode(new Vector3Int(X0, Y0 + 3, Z0 + 5), 0), Vector3.up);
            var from = m.Point;
            for (int i = 0; i < 60; i++) m.Tick(world, Vector3.forward * 3f, Vector3.up, dt);
            Check(m.Face == 0 && Mathf.Abs(m.Point.z - from.z - 3f) < .1f && Vector3.Dot(m.Forward, Vector3.up) > .99f, "walks sideways along a wall while it looks up");

            // Over the top edge of a pillar and down its side.
            m.Place(new SurfaceNode(new Vector3Int(X0 + 15, Y0 + 4 , Z0 + 13), SpiderGrid.Floor), Vector3.right);
            bool top = SpiderGrid.Stands(world, m.Node.Cell, m.Face);
            for (int i = 0; i < 40; i++) m.Tick(world, m.Forward * 2f, Vector3.zero, dt);
            Check(top && m.Face == 0 && Vector3.Dot(m.Forward, Vector3.down) > .99f && Sound(world, m), "goes over an edge and head first down the side");

            // The block it hangs from is mined away.
            var roof = new Vector3Int(X0 + 10, Y1, Z0 + 5);
            m.Place(new SurfaceNode(roof, SpiderGrid.Ceiling), Vector3.right);
            for (int i = 0; i < 30; i++) m.Tick(world, Vector3.zero, Vector3.zero, dt);
            bool hung = !m.Air && m.Face == SpiderGrid.Ceiling && Vector3.Dot(m.DrawnTurn * Vector3.up, Vector3.down) > .99f;
            world.SetBlock(roof.x, roof.y + 1, roof.z, BlockType.Air);
            m.Tick(world, Vector3.zero, Vector3.zero, dt);
            bool fell = m.Air;
            for (int i = 0; i < 90; i++) m.Tick(world, Vector3.zero, Vector3.zero, dt);
            Check(hung && fell && !m.Air && m.Face == SpiderGrid.Floor && Vector3.Dot(m.DrawnTurn * Vector3.up, Vector3.up) > .99f, "hangs upside down, falls when the roof is mined and lands on its feet");
            world.SetBlock(roof.x, roof.y + 1, roof.z, BlockType.Stone);

            // A jump against a wall sticks.
            m.Place(new SurfaceNode(new Vector3Int(X0 + 2, Y0, Z0 + 5), SpiderGrid.Floor), Vector3.left);
            m.Launch(new Vector3(-7f, 6f, 0f));
            for (int i = 0; i < 60 && m.Air; i++) m.Tick(world, Vector3.zero, Vector3.zero, dt);
            Check(!m.Air && m.Face == 0, "grabs the wall it jumps at");
            // A block put on top of it moves it, never buries it.
            m.Place(new SurfaceNode(new Vector3Int(X0 + 10, Y0, Z0 + 8), SpiderGrid.Floor), Vector3.left);
            world.SetBlock(X0 + 10, Y0, Z0 + 8, BlockType.Stone);
            for (int i = 0; i < 20; i++) m.Tick(world, Vector3.zero, Vector3.zero, dt);
            Check(Sound(world, m) && SpiderGrid.Open(world, m.Node.Cell), "a block placed on a spider pushes it out");
            world.SetBlock(X0 + 10, Y0, Z0 + 8, BlockType.Air);
            yield return null;
        }

        IEnumerator Fuzz()
        {
            // Random walking, jumping and steering, with every step checked.
            const float dt = 1f / 60;
            int bad = 0, steps = 0, lost = 0;
            var used = new int[6];
            for (int run = 0; run < 40; run++)
            {
                var m = new SpiderMover();
                if (!SpiderGrid.Nearest(world, new Vector3(Random.Range(X0, X1), Random.Range(Y0, Y1), Random.Range(Z0, Z1)), 3, out var n)) continue;
                m.Place(n, Random.onUnitSphere);
                var wish = Random.onUnitSphere * 6f;
                for (int i = 0; i < 900; i++)
                {
                    if (Random.value < .03f) wish = Random.onUnitSphere * Random.Range(1f, 9f);
                    if (Random.value < .004f && !m.Air) m.Launch(m.Up * Random.Range(1f, 8f) + Random.onUnitSphere * 5f);
                    m.Tick(world, wish, Random.value < .5f ? Vector3.zero : Random.onUnitSphere, dt * Random.Range(.3f, 3f));
                    if (!Sound(world, m)) bad++;
                    var p = m.Point;
                    if (p.x < X0 - .01f || p.x > X1 + 1.01f || p.y < Y0 - .01f || p.y > Y1 + 1.01f || p.z < Z0 - .01f || p.z > Z1 + 1.01f) lost++;
                    used[m.Face]++;
                    steps++;
                }
            }
            Check(bad == 0 && lost == 0, $"{steps} random steps: {bad} in a wrong place, {lost} outside the cave (time on each face {string.Join(" ", used)})");

            // Routes: every one found must be walkable piece by piece.
            var route = new List<SurfaceNode>();
            int found = 0, broken = 0;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            double worst = 0;
            const int Tries = 60;
            for (int i = 0; i < Tries; i++)
            {
                if (!SpiderGrid.Nearest(world, new Vector3(Random.Range(X0, X1), Random.Range(Y0, Y1), Random.Range(Z0, Z1)), 3, out var a) ||
                    !SpiderGrid.Nearest(world, new Vector3(Random.Range(X0, X1), Random.Range(Y0, Y1), Random.Range(Z0, Z1)), 3, out var b)) continue;
                double t = watch.Elapsed.TotalMilliseconds;
                if (SpiderGrid.Find(world, a, b.Point, false, SpiderTaste.Even(i), 6000, route)) found++;
                worst = System.Math.Max(worst, watch.Elapsed.TotalMilliseconds - t);
                for (int k = 1; k < route.Count; k++)
                {
                    bool ok = false;
                    for (int d = 0; d < 6; d++) if (d >> 1 != route[k - 1].Face >> 1 && SpiderGrid.Next(world, route[k - 1], d, out var n) && n.Same(route[k])) ok = true;
                    if (!ok) broken++;
                }
            }
            Check(found == Tries && broken == 0, $"{found} of {Tries} routes found across the cave, {broken} broken steps ({watch.Elapsed.TotalMilliseconds / Tries:0.0} ms each, worst {worst:0.0} ms)");
            yield return null;
        }

        // ---- looks ------------------------------------------------------------------------------------------------------------

        IEnumerator Model()
        {
            gm.Player.Teleport(new Vector3(X0 + 10.5f, Y0 + .01f, Z0 + 2.5f));
            gm.Player.Frozen = true;
            // Feet stay on the blocks: measured on a spider that climbs out of a corner.
            var home = new SurfaceNode(new Vector3Int(X0 + 3, Y0, Z0 + 12), SpiderGrid.Floor);
            var nest = new SpiderNest(world, home);
            var a = WildAnimal.SpawnSpider(nest, home, SpiderKind.Hunter);
            var body = a.Brain.Body;
            body.Place(home, Vector3.left);
            int off = 0, seen = 0;
            for (int i = 0; i < 260; i++)
            {
                Drive(a, body.Forward * 4f, false, 0f);
                if (i > 10)
                    foreach (Transform part in a.transform)
                    {
                        if (!part.name.StartsWith("Shin")) continue;
                        var mesh = part.GetComponent<MeshFilter>().sharedMesh;
                        var toe = part.TransformPoint(new Vector3(0, mesh.bounds.max.y, 0));
                        seen++;
                        // In the rock by more than a hand's width.
                        if (SpiderGrid.Solid(world, SpiderGrid.CellOf(toe)) && SpiderGrid.Solid(world, SpiderGrid.CellOf(toe + body.Up * .18f))) off++;
                    }
                if (shots != null && i % 26 == 4) Shot("climb" + (i / 26), body.Point + body.Up * 1.2f + new Vector3(3.2f, .8f, -2.6f), body.Point);
                yield return null;
            }
            Check(off < seen / 50, $"feet stay out of the rock while climbing ({off} of {seen})");
            if (shots != null)
            {
                foreach (var kind in new[] { SpiderKind.Hunter, SpiderKind.Scout, SpiderKind.Weaver })
                {
                    var spot = new SurfaceNode(new Vector3Int(X0 + 9, Y0, Z0 + 11), SpiderGrid.Floor);
                    var s = WildAnimal.SpawnSpider(nest, spot, kind);
                    s.Brain.Body.Place(spot, new Vector3(-.6f, 0, -1f));
                    for (int i = 0; i < 30; i++) { Drive(s, Vector3.zero, false, 0f); yield return null; }
                    var p = spot.Point;
                    Shot(kind + "-front", p + new Vector3(-1.5f, 1.1f, -2.3f), p + Vector3.up * .4f);
                    Shot(kind + "-side", p + new Vector3(2.4f, .8f, -1f), p + Vector3.up * .4f);
                    for (int i = 0; i < 30; i++) { Drive(s, Vector3.zero, true, 0f); yield return null; }
                    Shot(kind + "-rear", p + new Vector3(-1.5f, .9f, -2.3f), p + Vector3.up * .5f);
                    for (int i = 0; i < 14; i++) { Drive(s, Vector3.zero, false, i / 26f); yield return null; }
                    Shot(kind + "-attack", p + new Vector3(2.4f, .8f, -1f), p + Vector3.up * .4f);
                    for (int i = 0; i < 40; i++) { Drive(s, new Vector3(-3f, 0, -5f) * .9f, false, 0f); yield return null; }
                    p = s.transform.position;
                    Shot(kind + "-run", p + new Vector3(-1.8f, 1f, -2.2f), p + Vector3.up * .3f);
                    s.Hurt(100);
                    yield return null;
                    for (int i = 0; i < 70; i++) { if (i == 12) Shot(kind + "-dying", p + new Vector3(-1.8f, 1f, -2.2f), p + Vector3.up * .3f); yield return null; }
                    Shot(kind + "-dead", p + new Vector3(-1.8f, 1.4f, -2f), p + Vector3.up * .2f);
                }
            }
            Destroy(a.gameObject);
            yield return null;
        }

        // Moves and draws one spider without its brain.
        void Drive(WildAnimal a, Vector3 wish, bool rear, float attack)
        {
            a.Brain.Body.Tick(world, wish, Vector3.zero, 1f / 60);
            a.transform.SetPositionAndRotation(a.Brain.Body.DrawnPoint, a.Brain.Body.DrawnTurn);
            a.PoseForTest(world, rear, attack, 1f / 60);
        }

        // ---- the nest ----------------------------------------------------------------------------------------------------------

        internal static readonly Vector3Int HomeCell = new Vector3Int(X0 + 6, Y0, Z0 + 46);
        Vector3 Start1 => new Vector3(X0 + 10.5f, Y0 + .01f, Z0 + 3.5f);

        SpiderNest Found(int count, int weavers) =>
            spawner.Found(world, new SurfaceNode(HomeCell, SpiderGrid.Floor), new Vector3Int(-9, -9, -9), count, weavers);

        void Close(SpiderNest n) { foreach (var a in n.Members.ToArray()) { a.gameObject.SetActive(false); Destroy(a.gameObject); } n.View.gameObject.SetActive(false); Destroy(n.View.gameObject); spawner.Nests.Remove(n); }

        IEnumerator NestLife()
        {
            gm.Player.Teleport(Start1);
            gm.Player.Health.SetCurrent(PlayerHealth.Max);
            var n = Found(7, 2);
            // Nobody near: they stay at home and one is out.
            float strayed = 0f;
            var faces = new HashSet<int>();
            float scoutFar = 0f;
            int stuck = 0;
            for (int i = 0; i < 60 * 25; i++)
            {
                gm.Player.Teleport(Start1);
                // Keep the scout from finding him in this part.
                if (i % 30 == 0) gm.Player.DevMode = true;
                foreach (var a in n.Members)
                {
                    float d = (a.transform.position - n.Home.Point).magnitude;
                    if (a == n.Scout) scoutFar = Mathf.Max(scoutFar, d);
                    else { strayed = Mathf.Max(strayed, d); faces.Add(a.Brain.Body.Face); }
                }
                if (shots != null && i == 200) { Shot("nest-home", new Vector3(X0 + 13.5f, Y0 + 4f, Z0 + 37.5f), n.Home.Point + Vector3.up * 1.5f, 70f); Shot("nest-close", n.Home.Point + new Vector3(4f, 2f, -4f), n.Home.Point + Vector3.up * .5f); }
                yield return null;
            }
            foreach (var a in n.Members) stuck += a.Brain.Stuck;
            Check(n.Mood == SpiderMood.Calm && strayed < 13f, $"the others rest at home (at most {strayed:0.0} blocks away)");
            Check(faces.Count >= 3, $"they rest on floor, walls and ceiling ({faces.Count} different faces)");
            Check(n.Scout != null && n.Scout.Spider == SpiderKind.Scout && scoutFar > 22f, $"the hunting spider searches far from the nest (up to {scoutFar:0.0} blocks away)");
            Check(n.Scout != null && n.Scout.Full == CombatSettings.ScoutHealth && n.Scout.BiteDamage < CombatSettings.Spider.Damage && n.Scout.LeapDamage < CombatSettings.SpiderLeapDamage,
                "the hunting spider has less health and less bite");
            Check(stuck <= 2, $"nobody gets stuck on patrol ({stuck})");
            Check(n.View.Built, "the nest has its webs and eggs");

            // The scout finds the player.
            gm.Player.DevMode = false;
            var scout = n.Scout;
            Check(SpiderGrid.Nearest(world, new Vector3(X0 + 10.5f, Y0 + .1f, Z0 + 15.5f), 1, out var post), "a post for the scout");
            scout.Brain.Body.Place(post, Vector3.back);
            scout.Brain.GoScouting();
            float startled = -1f, home = -1f, raised = -1f, t0 = Time.time, closest = 99f, back = 0f, watched = -1f;
            var last = scout.transform.position;
            for (int i = 0; i < 60 * 30 && n.Mood == SpiderMood.Calm; i++)
            {
                if (watched < 0 && scout.Brain.State == SpiderBrain.Doing.Watching) watched = Time.time - t0;
                if (startled < 0 && scout.Brain.State == SpiderBrain.Doing.Startled) { startled = Time.time - t0; if (shots != null) StartCoroutine(Later(.35f, () => Shot("scout-sees", Start1 + new Vector3(0, 2.2f, 5f), scout.transform.position))); }
                if (home < 0 && scout.Brain.State == SpiderBrain.Doing.RunHome) home = Time.time - t0;
                closest = Mathf.Min(closest, (scout.transform.position - gm.Player.transform.position).magnitude);
                yield return null;
            }
            raised = Time.time - t0;
            back = (scout.transform.position - n.Home.Point).magnitude;
            Check(startled >= 0 && home > startled, $"the scout sees the player, starts ({startled:0.0} s) and runs ({home:0.0} s)");
            Check(watched > startled && home - watched >= SpiderNest.WatchMin - .1f, $"it is curious: it looks at them for {home - watched:0.0} s before it goes");
            Check(closest > 4f && closest < 11f && gm.Player.Health.Current == PlayerHealth.Max, $"it creeps closer but does not attack (closest {closest:0.0})");
            Check(n.Mood == SpiderMood.Alarm && back < 4f, $"at home after {raised:0.0} s it wakes the nest ({back:0.0} blocks from the middle)");
            Check(n.Hunted, "the family knows the hunting spider found them");

            // The swarm.
            var ways = new HashSet<SpiderWay>();
            foreach (var a in n.Members) ways.Add(a.Brain.Way);
            Check(ways.Count >= 4, $"the swarm splits over {ways.Count} ways");
            yield return Swarm(n, "swarm", 22f);

            // The player gets away: they give up, go home and send a new scout.
            gm.Player.DevMode = true;
            gm.Player.Health.SetCurrent(PlayerHealth.Max);
            gm.Player.Teleport(Start1);
            float left = Time.time;
            while (n.Mood != SpiderMood.Calm && Time.time - left < 20f) yield return null;
            Check(n.Mood == SpiderMood.Calm, $"they give up ({Time.time - left:0.0} s after the player was gone)");
            bool AllHome() { foreach (var a in n.Members) if (a != n.Scout && a.Brain.State != SpiderBrain.Doing.Rest) return false; return true; }
            left = Time.time;
            while (!AllHome() && Time.time - left < 40f) yield return null;
            foreach (var a in n.Members) if (a != n.Scout && a.Brain.State != SpiderBrain.Doing.Rest) Note($"not home: {a.name} {a.Brain.State} at {a.Brain.Body.Point} face {a.Brain.Body.Face}");
            Check(AllHome(), $"everyone is home again after {Time.time - left:0.0} s");
            left = Time.time;
            while (n.Scout == null && Time.time - left < 40f) yield return null;
            Check(n.Scout != null, "a new scout goes out");

            // A hit takes one off the wall.
            WildAnimal climber = null;
            foreach (var a in n.Members) if (a.Brain.Body.Face != SpiderGrid.Floor && !a.Brain.Body.Air) climber = a;
            if (climber == null) { climber = n.Members[0]; climber.Brain.Body.Place(new SurfaceNode(new Vector3Int(X0 + 4, Y1, Z0 + 44), SpiderGrid.Ceiling), Vector3.forward); }
            int health = climber.Health;
            climber.Hurt(5);
            bool off = climber.Brain.Body.Air;
            yield return new WaitForSeconds(.1f);
            Check(off && climber.Health == health - 5, "a hit knocks a spider off the wall");
            Close(n);
            gm.Player.DevMode = false;
            yield return null;
        }

        IEnumerator Later(float s, System.Action what) { yield return new WaitForSeconds(s); what(); }

        // The player stands still and takes it; what the swarm does is measured.
        IEnumerator Swarm(SpiderNest n, string name, float seconds)
        {
            var health = gm.Player.Health;
            float t0 = Time.time, first = -1f, dead = -1f, near = -1f, ring = 0f, ringFor = 0f;
            int lost = 0, was = PlayerHealth.Max, webs = 0;
            var time = new float[6];
            float sideways = 0f, worstMs = 0f, sumMs = 0f;
            var before = new Dictionary<WildAnimal, Vector3>();
            int most = 0, frames = 0, leaps = 0, stuck0 = 0;
            var flew = new HashSet<WildAnimal>();
            foreach (var a in n.Members) stuck0 += a.Brain.Stuck;
            var used = new Dictionary<SpiderWay, HashSet<int>>();
            for (int i = 0; Time.time - t0 < seconds; i++)
            {
                var feet = gm.Player.transform.position;
                int here = 0;
                foreach (var a in n.Members)
                {
                    var b = a.Brain.Body;
                    if (a.Brain.State == SpiderBrain.Doing.Hunt)
                    {
                        if (!used.TryGetValue(a.Brain.Way, out var set)) used[a.Brain.Way] = set = new HashSet<int>();
                        if (!b.Air) { set.Add(b.Face); time[b.Face] += Time.deltaTime; }
                    }
                    if (b.Air) { if (flew.Add(a)) leaps++; } else flew.Remove(a);
                    if ((a.transform.position - feet).magnitude < 5f) here++;
                    if (before.TryGetValue(a, out var p) && !b.Air)
                    {
                        var v = (b.Point - p) / Time.deltaTime;
                        if (v.magnitude > 1.5f && v.magnitude < 12f && Mathf.Abs(Vector3.Dot(v.normalized, b.Forward)) < .5f) sideways += Time.deltaTime;
                    }
                    before[a] = b.Point;
                }
                // How big is the largest gap in the ring round him?
                if (here >= 4)
                {
                    var angles = new List<float>();
                    foreach (var a in n.Members) { var v = a.transform.position - feet; if (v.magnitude < 5f) angles.Add(Mathf.Repeat(Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg, 360f)); }
                    angles.Sort();
                    float gap = angles[0] + 360f - angles[angles.Count - 1];
                    for (int k = 1; k < angles.Count; k++) gap = Mathf.Max(gap, angles[k] - angles[k - 1]);
                    ring += gap * Time.deltaTime; ringFor += Time.deltaTime;
                }
                most = Mathf.Max(most, here);
                if (near < 0 && here > 0) near = Time.time - t0;
                if (FindFirstObjectByType<SpiderWeb>() != null) webs++;
                if (health.Current < was) { lost += was - health.Current; if (first < 0) first = Time.time - t0; }
                was = health.Current;
                if (dead < 0 && lost >= PlayerHealth.Max) dead = Time.time - t0;
                if (health.Current <= 6) { health.SetCurrent(PlayerHealth.Max); was = PlayerHealth.Max; }
                sumMs += Time.unscaledDeltaTime * 1000f; worstMs = Mathf.Max(worstMs, Time.unscaledDeltaTime * 1000f); frames++;
                if (shots != null && i % 40 == 20 && i < 40 * 22)
                {
                    int k = i / 40;
                    Shot(name + "-eye" + k.ToString("00"), feet + Vector3.up * 1.62f, Middle(n, feet));
                    if (k % 2 == 0) Shot(name + "-wide" + k.ToString("00"), feet + new Vector3(-6f, 5.5f, -2.5f), feet + new Vector3(1f, 1f, 4f));
                }
                yield return null;
            }
            int stuck = -stuck0;
            foreach (var a in n.Members) stuck += a.Brain.Stuck;
            string byWay = "";
            foreach (var kv in used) byWay += $" {kv.Key}:{string.Join("", kv.Value)}";
            Note($"{name}: near after {near:0.0} s, first bite {first:0.0} s, a full health bar gone after {dead:0.0} s, {lost} half-hearts in {seconds:0} s; {most} close at once; {leaps} leaps; seconds per face {string.Join(" ", System.Array.ConvertAll(time, x => x.ToString("0")))}; faces by way{byWay}; sideways {sideways:0.0} s; stuck {stuck}; frame {sumMs / frames:0.0} ms, worst {worstMs:0} ms");
            Check(first >= 0, "the swarm reaches the player and bites");
            Check(most >= 4, $"they surround him ({most} within 5 blocks)");
            Check(ringFor > 1f && ring / ringFor < 215f, $"they come from all sides (the widest gap round him is {ring / Mathf.Max(.01f, ringFor):0} degrees on average)");
            Check(time[SpiderGrid.Ceiling] > 1f && time[0] + time[1] + time[4] + time[5] > 3f && time[SpiderGrid.Floor] > 3f, "they come over floor, walls and ceiling");
            Check(sideways > 2f, $"they run sideways round him ({sideways:0.0} s)");
            Check(leaps > 0, $"they leap ({leaps})");
            Check(webs > 0, "the weavers shoot webs");
            Check(stuck <= 5, $"hardly anyone gets stuck ({stuck})");
        }

        static Vector3 Middle(SpiderNest n, Vector3 feet)
        {
            var sum = Vector3.zero;
            float w = 0f;
            foreach (var a in n.Members) { float k = 1f / (1f + (a.transform.position - feet).sqrMagnitude * .1f); sum += a.transform.position * k; w += k; }
            return w > 0f ? sum / w : feet + Vector3.forward;
        }

        // ---- webs and eggs ---------------------------------------------------------------------------------------------------

        IEnumerator Breaking()
        {
            gm.Player.DevMode = true;
            gm.Player.Teleport(Start1);
            var n = Found(3, 0);
            float wait = Time.time;
            while (!n.View.Built && Time.time - wait < 5f) yield return null;
            var v = n.View;
            int webs = v.Count(SpiderNestView.Part.Web), eggs = v.Count(SpiderNestView.Part.Eggs), all = v.Pieces;
            Check(webs > 3 && eggs > 1, $"the nest has {webs} webs, {eggs} egg clusters, {all} pieces in all");
            // A left click on a piece, the player standing beside it.
            var list = v.List();
            int target = -1;
            for (int i = 0; i < list.Length && target < 0; i++) if (list[i].node.Cell.y <= Y0 + 2) target = i;
            Check(target >= 0, "a piece low enough to reach");
            if (target >= 0)
            {
                var (key, node, centre) = list[target];
                var stand = new Vector3(Mathf.Clamp(centre.x, X0 + .5f, X1 + .5f), Y0 + .01f, Mathf.Clamp(centre.z - 1.6f, Z0 + .5f, Z1 + .5f));
                gm.Player.Frozen = true;
                gm.Player.Teleport(stand);
                for (int i = 0; i < 30; i++) yield return null;
                var click = gm.Player.GetComponent<BlockInteraction>();
                bool hit = click.StrikeNestForTest(centre);
                Check(hit && v.Pieces == all - 1, $"a click breaks a piece ({all} -> {v.Pieces})");
                gm.Player.Frozen = false;
            }

            // The rock a piece hangs from is mined away.
            list = v.List();
            var on = list[list.Length - 1].node;
            var rock = on.Cell - SpiderGrid.Dir[on.Face];
            int before = v.Pieces;
            var was = world.GetBlock(rock.x, rock.y, rock.z);
            world.SetBlock(rock.x, rock.y, rock.z, BlockType.Air);
            yield return new WaitForSeconds(.5f);
            Check(v.Pieces < before, $"mining the rock behind takes its webs with it ({before} -> {v.Pieces})");
            world.SetBlock(rock.x, rock.y, rock.z, was);

            // Gone for good while the world is open: the same family place, seen again.
            int left = v.Pieces;
            var home = n.Home;
            Close(n);
            yield return null;
            var again = SpiderNestView.Create(home);
            wait = Time.time;
            while (!again.Built && Time.time - wait < 5f) yield return null;
            Check(again.Pieces == left, $"what was broken stays broken ({again.Pieces} pieces, {left} before)");
            SpiderNestView.Forget();
            again.gameObject.SetActive(false);
            Destroy(again.gameObject);
            gm.Player.DevMode = false;
            yield return null;
        }

        IEnumerator RoofNest()
        {
            gm.Player.DevMode = true;
            gm.Player.Teleport(Start1);
            var floor = new Vector3Int(X0 + 10, Y0, Z0 + 44);
            var home = SpiderCaves.Perch(world, floor, out _);
            Check(home.Face == SpiderGrid.Ceiling, $"a nest goes up on the roof where it can (face {home.Face} at {home.Cell})");
            var n = spawner.Found(world, home, new Vector3Int(-9, -9, -9), 7, 2);
            float wait = Time.time;
            while (!n.View.Built && Time.time - wait < 5f) yield return null;
            Check(n.View.Pieces > 8 && n.View.CountOnFloor <= n.View.Pieces / 6, $"its webs and eggs are up there ({n.View.Pieces} pieces, {n.View.CountOnFloor} on the floor)");
            int up = 0, rest = 0;
            for (int i = 0; i < 60 * 8; i++) yield return null;
            foreach (var a in n.Members) if (a != n.Scout) { rest++; if (a.Brain.Body.Face != SpiderGrid.Floor) up++; }
            Check(rest == 6 && up >= 5, $"the family rests on roof and walls ({up} of {rest} off the floor)");
            if (shots != null) Shot("roof-nest", new Vector3(floor.x + 6f, Y0 + 2f, floor.z - 7f), home.Point + Vector3.down, 70f);
            // Walking under it wakes it.
            gm.Player.DevMode = false;
            gm.Player.Teleport(floor + new Vector3(.5f, .01f, .5f));
            wait = Time.time;
            while (n.Mood == SpiderMood.Calm && Time.time - wait < 4f) yield return null;
            Check(n.Mood != SpiderMood.Calm, "walking under a roof nest wakes it");
            gm.Player.Health.SetCurrent(PlayerHealth.Max);
            gm.Player.DevMode = true;
            Close(n);
            yield return null;
        }

        /// <summary>How long they stay after a player who hides: long when a hunting spider brought the news.</summary>
        IEnumerator Memory()
        {
            // A closed room of rock outside the cave, where no spider can see in.
            var room = new Vector3Int(X0 + 8, Y1 + 8, Z0 + 30);
            gm.Player.DevMode = true;
            world.BeginBatch();
            for (int x = -2; x <= 2; x++)
                for (int y = -2; y <= 3; y++)
                    for (int z = -2; z <= 2; z++)
                        world.SetBlock(room.x + x, room.y + y, room.z + z, Mathf.Abs(x) <= 1 && Mathf.Abs(z) <= 1 && y >= 0 && y <= 1 ? BlockType.Air : BlockType.Stone);
            world.EndBatch();
            var lasted = new float[2];
            for (int hunted = 0; hunted < 2; hunted++)
            {
                gm.Player.DevMode = true;
                gm.Player.Teleport(Start1);
                var n = Found(5, 1);
                if (hunted == 1)
                {
                    var scout = n.Scout;
                    SpiderGrid.Nearest(world, new Vector3(X0 + 10.5f, Y0 + .1f, Z0 + 13.5f), 1, out var post);
                    scout.Brain.Body.Place(post, Vector3.back);
                    scout.Brain.GoScouting();
                    gm.Player.DevMode = false;
                    float wait = Time.time;
                    while (n.Mood == SpiderMood.Calm && Time.time - wait < 20f) { gm.Player.Health.SetCurrent(PlayerHealth.Max); yield return null; }
                }
                else
                {
                    gm.Player.DevMode = false;
                    foreach (var who in WorldPlayers.All()) n.Raise(who, Time.time);
                }
                Check(n.Mood != SpiderMood.Calm && n.Hunted == (hunted == 1), $"woken {(hunted == 1 ? "by the hunting spider" : "without it")} (hunted {n.Hunted})");
                gm.Player.Frozen = true;
                gm.Player.Teleport(room + new Vector3(.5f, .01f, .5f));
                float t0 = Time.time;
                while (n.Mood != SpiderMood.Calm && Time.time - t0 < 90f) { gm.Player.Health.SetCurrent(PlayerHealth.Max); yield return null; }
                lasted[hunted] = Time.time - t0;
                gm.Player.Frozen = false;
                gm.Player.DevMode = true;
                Close(n);
                yield return null;
            }
            Check(lasted[0] > 12f && lasted[0] < 30f && lasted[1] > 45f && lasted[1] < 75f,
                $"after the player hides they keep looking {lasted[0]:0} s, but {lasted[1]:0} s when the hunting spider found them");
            gm.Player.DevMode = false;
        }

        /// <summary>A long bent tunnel: nest at one end, somebody waiting 50 blocks away (70 to walk) round the corner.
        /// The hunting spider has to get there by itself, find them, run all the way home and bring the family.</summary>
        IEnumerator FarHunt()
        {
            var o = new Vector3Int(X0 + 60, Y0, Z0);
            gm.Player.DevMode = true;
            gm.Player.Teleport(o + new Vector3(2.5f, .01f, 2.5f));
            yield return new WaitForSeconds(3f);
            world.BeginBatch();
            for (int x = -2; x <= 36; x++)
                for (int z = -2; z <= 46; z++)
                    for (int y = -2; y <= 6; y++)
                    {
                        bool inside = y >= 0 && y <= 4 && (x >= 0 && x <= 4 && z >= 0 && z <= 44 || x >= 0 && x <= 34 && z >= 40 && z <= 44);
                        world.SetBlock(o.x + x, o.y + y, o.z + z, inside ? BlockType.Air : BlockType.Stone);
                    }
            world.EndBatch();
            var home = SpiderCaves.Perch(world, o + new Vector3Int(2, 0, 3), out _);
            var stand = o + new Vector3(32.5f, .01f, 42.5f);
            gm.Player.Frozen = true;
            for (int go = 1; go <= 2; go++)
            {
                gm.Player.DevMode = true;
                gm.Player.Teleport(stand);
                var n = spawner.Found(world, home, new Vector3Int(-9, -9, -9), 7, 1);
                var scout = n.Scout;
                yield return null;
                gm.Player.DevMode = false;
                float t0 = Time.time, found = -1f, far = 0f;
                while (n.Mood == SpiderMood.Calm && Time.time - t0 < 200f)
                {
                    gm.Player.Health.SetCurrent(PlayerHealth.Max);
                    if (found < 0 && scout.Brain.State == SpiderBrain.Doing.Startled) { found = Time.time - t0; far = (scout.transform.position - n.Home.Point).magnitude; }
                    yield return null;
                }
                float told = Time.time - t0, back = (scout.transform.position - n.Home.Point).magnitude;
                Check(found >= 0 && far > 30f, $"run {go}: it finds them by itself after {found:0} s, {far:0} blocks from the nest");
                Check(n.Mood != SpiderMood.Calm && n.Hunted && back < 6f, $"run {go}: and runs all the way home with the news ({told - found:0} s, {back:0.0} blocks from the middle)");
                t0 = Time.time;
                int health = PlayerHealth.Max;
                while (health == PlayerHealth.Max && n.Mood != SpiderMood.Calm && Time.time - t0 < 40f) { health = gm.Player.Health.Current; yield return null; }
                Check(health < PlayerHealth.Max, $"run {go}: the family comes the whole way ({Time.time - t0:0} s to the first bite)");
                gm.Player.DevMode = true;
                gm.Player.Health.SetCurrent(PlayerHealth.Max);
                Close(n);
                yield return null;
            }
            gm.Player.Frozen = false;
            gm.Player.DevMode = false;
        }

        /// <summary>The hunting spider's long leap: seen coming, over a long way, and a step aside is enough.</summary>
        IEnumerator Pounce()
        {
            foreach (var dodge in new[] { false, true })
            {
                gm.Player.Teleport(Start1);
                gm.Player.Health.SetCurrent(PlayerHealth.Max);
                var n = spawner.Found(world, new SurfaceNode(HomeCell, SpiderGrid.Floor), new Vector3Int(-9, -9, -9), 1, 0, 1);
                var a = n.Members[0];
                SpiderGrid.Nearest(world, new Vector3(X0 + 11.5f, Y0 + .1f, Z0 + 13.4f), 1, out var post);
                a.Brain.Body.Place(post, Vector3.back);
                foreach (var who in WorldPlayers.All()) n.Raise(who, Time.time);
                float t0 = Time.time, low = -1f, up = -1f, down = -1f, lost = 0f; Vector3 from = default, to = default; bool stood = true, showed = false; var at = Vector3.zero;
                while (down < 0f && Time.time - t0 < 15f)
                {
                    if (low < 0f && a.Crouching) { low = Time.time; at = a.transform.position; }
                    if (low >= 0f && up < 0f && a.Crouching) { stood &= (a.transform.position - at).magnitude < .3f; showed |= Time.time - low > .3f; }
                    if (up < 0f && a.Brain.Pounced) { up = Time.time; from = a.transform.position; if (dodge) gm.Player.Teleport(gm.Player.transform.position + new Vector3(3f, 0f, 0f)); }
                    if (up >= 0f) lost = Mathf.Max(lost, PlayerHealth.Max - gm.Player.Health.Current);
                    if (up >= 0f && !a.Brain.Body.Air) { down = Time.time; to = a.transform.position; }
                    yield return null;
                }
                Check(a.Spider == SpiderKind.Scout && a.Brain.Pounces == 1 && stood && showed && up - low > .4f, $"the hunting spider crouches {up - low:0.0} s and leaps");
                if (!dodge) { Check(lost == CombatSettings.PounceDamage, $"stand still and it lands on you for {lost}"); }
                else
                {
                    Check(lost == 0 && (to - from).magnitude > 5f, $"step aside and it flies past, {(to - from).magnitude:0.0} blocks in {down - up:0.0} s");
                    at = a.transform.position; bool rests = true;
                    while (Time.time - down < CombatSettings.PounceRest - .1f) { rests &= a.Attack <= 0f && (a.transform.position - at).magnitude < .5f; yield return null; }
                    Check(rests, "then it needs a moment to get up");
                }
                Close(n);
                yield return null;
            }
            // Only the small one does it, and never under a roof it would hit.
            gm.Player.Teleport(Start1); gm.Player.Health.SetCurrent(PlayerHealth.Max);
            var big = spawner.Found(world, new SurfaceNode(HomeCell, SpiderGrid.Floor), new Vector3Int(-9, -9, -9), 1, 0, 0);
            SpiderGrid.Nearest(world, new Vector3(X0 + 11.5f, Y0 + .1f, Z0 + 13.4f), 1, out var there);
            big.Members[0].Brain.Body.Place(there, Vector3.back);
            foreach (var who in WorldPlayers.All()) big.Raise(who, Time.time);
            for (int i = 0; i < 60 * 5; i++) { gm.Player.Health.SetCurrent(PlayerHealth.Max); yield return null; }
            Check(big.Members[0].Spider == SpiderKind.Hunter && big.Members[0].Brain.Pounces == 0, "the big ones do not");
            Close(big);
            yield return null;
        }

        IEnumerator ScoutKilled()
        {
            gm.Player.Teleport(Start1);
            gm.Player.Health.SetCurrent(PlayerHealth.Max);
            var n = Found(6, 1);
            var scout = n.Scout;
            SpiderGrid.Nearest(world, new Vector3(X0 + 10.5f, Y0 + .1f, Z0 + 13.5f), 1, out var post);
            scout.Brain.Body.Place(post, Vector3.back);
            scout.Brain.GoScouting();
            float t0 = Time.time;
            while (scout.Brain.State != SpiderBrain.Doing.RunHome && Time.time - t0 < 14f) yield return null;
            bool ran = scout.Brain.State == SpiderBrain.Doing.RunHome;
            scout.Hurt(100);
            for (int i = 0; i < 60 * 8; i++) yield return null;
            Check(ran && n.Mood == SpiderMood.Calm && n.Members.Count == 5, "a scout killed on the way home warns nobody");
            Close(n);
            yield return null;
            // A hit while it is looking ends the looking; walking at it does too.
            foreach (var way in new[] { "hit", "walked at" })
            {
                gm.Player.DevMode = true;
                gm.Player.Teleport(Start1);
                n = Found(6, 1);
                scout = n.Scout;
                SpiderGrid.Nearest(world, new Vector3(X0 + 10.5f, Y0 + .1f, Z0 + 13.5f), 1, out var look);
                scout.Brain.Body.Place(look, Vector3.back);
                scout.Brain.GoScouting();
                gm.Player.DevMode = false;
                t0 = Time.time;
                while (scout.Brain.State != SpiderBrain.Doing.Watching && Time.time - t0 < 5f) yield return null;
                bool curious = scout.Brain.State == SpiderBrain.Doing.Watching;
                if (way == "hit") scout.Hurt(1);
                else gm.Player.Teleport(scout.transform.position + new Vector3(0f, .01f, -3f));
                t0 = Time.time;
                while (scout.Brain.State != SpiderBrain.Doing.RunHome && Time.time - t0 < 1f) yield return null;
                Check(curious && scout.Brain.State == SpiderBrain.Doing.RunHome, $"a curious spider that is {way} runs at once");
                Close(n);
                yield return null;
            }
            gm.Player.Teleport(Start1);
            gm.Player.Health.SetCurrent(PlayerHealth.Max);
            n = Found(5, 1);
            // Walking up to the nest wakes it without a scout.
            gm.Player.Teleport(n.Home.Point + new Vector3(3f, .01f, -5f));
            t0 = Time.time;
            while (n.Mood == SpiderMood.Calm && Time.time - t0 < 3f) yield return null;
            Check(n.Mood != SpiderMood.Calm, "walking up to the nest wakes it");
            Close(n);
            yield return null;
        }

        // ---- the real thing -----------------------------------------------------------------------------------------------------

        IEnumerator RealCaves()
        {
            // Stand in natural caves in the regular stone and wait for the spawner itself to found nests there.
            int visited = 0, withNest = 0, fights = 0, badSpot = 0, onRoof = 0, onWall = 0, pieces = 0;
            for (int i = 0; i < 400 && visited < 6; i++)
            {
                int x = 3000 + i * 197 % 4000, z = 3000 + i * 331 % 4000;
                var gen = world.Generator;
                gen.StoneLayers(x, z, out int hard, out int soft);
                int y = 0;
                for (int k = hard + 24; k < soft - 8 && y == 0; k += 3)
                    if (gen.Caves.RegularCaveAt(x, k, z, hard, soft, 1f)) y = k;
                if (y == 0) continue;
                gm.Player.DevMode = true;
                gm.Player.Teleport(new Vector3(x + .5f, y, z + .5f));
                float wait = Time.time;
                while (!world.IsStreamed(x / Chunk.S, z / Chunk.S) && Time.time - wait < 20f) yield return null;
                var c = new Vector3Int(x, y, z);
                while (c.y > hard && SpiderGrid.Open(world, c + Vector3Int.down)) c.y--;
                if (!SpiderGrid.Stands(world, c, SpiderGrid.Floor)) continue;
                visited++;
                for (int k = 0; k < 30; k++) yield return null;      // the nests of the last cave go first
                gm.Player.Teleport(c + new Vector3(.5f, .01f, .5f));
                wait = Time.time;
                while (spawner.Nests.Count == 0 && Time.time - wait < 40f) yield return null;
                if (spawner.Nests.Count == 0) { Note($"cave at {c}: no nest within reach"); continue; }
                withNest++;
                var n = spawner.Nests[0];
                float d = (n.Home.Point - gm.Player.transform.position).magnitude;
                var faces = new HashSet<int>();
                foreach (var a in n.Members) { faces.Add(a.Brain.Body.Face); if (!Sound(world, a.Brain.Body)) badSpot++; }
                if (n.Home.Face == SpiderGrid.Ceiling) onRoof++; else if (n.Home.Face != SpiderGrid.Floor) onWall++;
                float built = Time.time;
                while (!n.View.Built && Time.time - built < 5f) yield return null;
                pieces += n.View.Pieces;
                Note($"cave at {c}: nest at {n.Home.Cell} face {n.Home.Face}, {d:0} blocks away, {n.Members.Count} spiders on {faces.Count} faces, {n.View.Pieces} pieces, {n.View.CountOnFloor} on the floor");
                if (fights >= 3) continue;
                fights++;
                // Go and stand 16 blocks or so from the nest, and let a member see the player.
                var route = new List<SurfaceNode>();
                SpiderGrid.Find(world, n.Home, gm.Player.transform.position, false, new SpiderTaste { Floor = 1f, Wall = 4f, Ceiling = 8f, Seed = 1 }, 9000, route);
                int at = -1;
                for (int k = 0; k < route.Count; k++)
                    if (route[k].Face == SpiderGrid.Floor && (route[k].Point - n.Home.Point).magnitude > 14f && SpiderGrid.Open(world, route[k].Cell + Vector3Int.up)) { at = k; break; }
                if (at < 0) { Note("no floor to stand on near this nest"); continue; }
                var stand = route[at].Point + Vector3.up * .01f;
                gm.Player.Teleport(stand);
                gm.Player.Health.SetCurrent(PlayerHealth.Max);
                for (int side = 0; side < 4; side++)
                {
                    var l = route[at].Cell + SpiderGrid.Dir[side < 2 ? side : side + 2] * 2;
                    if (SpiderGrid.Stands(world, l, SpiderGrid.Floor)) world.SetBlock(l.x, l.y, l.z, BlockType.Lantern);
                }
                world.SetBlock(n.Home.Cell.x + 1, n.Home.Cell.y, n.Home.Cell.z, BlockType.Lantern);
                for (int k = 0; k < 40; k++) yield return null;
                if (shots != null) Shot("real" + fights + "-nest", n.Home.Point + new Vector3(3.5f, 2.4f, -4f), n.Home.Point + Vector3.up * .6f);
                gm.Player.DevMode = false;
                foreach (var who in WorldPlayers.All()) n.Raise(who, Time.time);
                yield return SwarmReal(n, "real" + fights, 16f);
                gm.Player.DevMode = true;
            }
            Check(visited > 0 && withNest >= visited / 2, $"nests turn up in natural caves ({withNest} of {visited})");
            Check(badSpot == 0, "no spider starts inside rock");
            Check(withNest > 0 && onRoof + onWall >= withNest - withNest / 4, $"natural nests are up on roofs ({onRoof}) and walls ({onWall}) of {withNest}");
            Check(withNest > 0 && pieces / withNest > 6, $"natural nests have webs and eggs ({pieces / Mathf.Max(1, withNest)} pieces each)");
            gm.Player.DevMode = false;
        }

        /// <summary>As it goes in the game, with nothing helped along: a natural nest, a player who waits 16 to 20 blocks away
        /// until the scout finds him, and then fights with an iron sword without healing.</summary>
        IEnumerator Encounters()
        {
            int tried = 0, found = 0, ran = 0, won = 0;
            var spots = new[] { new Vector3Int(3000, 222, 3000), new Vector3Int(3197, 301, 3331), new Vector3Int(3985, 289, 4655), new Vector3Int(4576, 282, 5648) };
            foreach (var spot in spots)
            {
                gm.Player.DevMode = true;
                gm.Player.Teleport(spot + new Vector3(.5f, .01f, .5f));
                float t0 = Time.time;
                yield return new WaitForSeconds(1f);
                while ((spawner.Nests.Count == 0 || (spawner.Nests[0].Home.Point - spot).magnitude > 80f) && Time.time - t0 < 45f) yield return null;
                if (spawner.Nests.Count == 0) { Note($"{spot}: no nest"); continue; }
                var n = spawner.Nests[0];
                var near = new List<SurfaceNode>();
                var far = new List<int>();
                SpiderGrid.Flood(world, n.Home, 34, 30000, near, far);
                int pick = near.FindIndex(x => x.Face == SpiderGrid.Floor && (x.Point - n.Home.Point).magnitude > 16f && (x.Point - n.Home.Point).magnitude < 20f && SpiderGrid.Open(world, x.Cell + Vector3Int.up));
                if (pick < 0) { Note($"{spot}: nowhere to wait"); continue; }
                tried++;
                gm.Player.Teleport(near[pick].Point + Vector3.up * .01f);
                gm.Player.Health.SetCurrent(PlayerHealth.Max);
                gm.Player.DevMode = false;
                t0 = Time.time;
                bool start = false, run = false;
                while (n.Mood == SpiderMood.Calm && Time.time - t0 < 150f)
                {
                    if (n.Scout != null) { start |= n.Scout.Brain.State == SpiderBrain.Doing.Startled; run |= n.Scout.Brain.State == SpiderBrain.Doing.RunHome; }
                    yield return null;
                }
                if (n.Mood == SpiderMood.Calm) { Note($"{spot}: not found in 150 s"); continue; }
                found++;
                if (start && run) ran++;
                float alarm = Time.time - t0;
                int count = n.Members.Count, left = PlayerHealth.Max;
                float next = 0f;
                t0 = Time.time;
                while (n.Members.Count > 0 && left > 2 && Time.time - t0 < 60f)   // 2 half-hearts left is lost: one more bite
                {
                    left = gm.Player.Health.Current;
                    if (Time.time >= next)
                    {
                        var eye = gm.Player.transform.position + Vector3.up * 1.62f;
                        WildAnimal hit = null;
                        float best = Combat.AttackReach;
                        foreach (var a in n.Members)
                        {
                            float d = (a.transform.position + a.transform.up * .45f - eye).magnitude;
                            if (a.Health > 0 && d < best && a.CanSee(world, eye)) { best = d; hit = a; }
                        }
                        if (hit != null) { hit.Hurt(Combat.WeaponDamage((ushort)ItemId.IronSword)); next = Time.time + Mathf.Max(.45f, Combat.AttackCooldown); }
                    }
                    yield return null;
                }
                left = gm.Player.Health.Current;
                if (n.Members.Count == 0) won++;
                Note($"{spot}: scout found him after {alarm:0} s (startled {start}, ran home {run}); {count} spiders, {n.Members.Count} left after {Time.time - t0:0} s, player at {left} of {PlayerHealth.Max}");
                gm.Player.DevMode = true;
                gm.Player.Health.SetCurrent(PlayerHealth.Max);
            }
            Check(tried >= 1 && found == tried, $"a waiting player is found by the scout ({found} of {tried})");
            Check(ran >= 1, $"the scout runs home first ({ran} of {found})");
            Note($"nests beaten with an iron sword while standing still: {won} of {found}");
            gm.Player.DevMode = false;
        }

        IEnumerator SwarmReal(SpiderNest n, string name, float seconds)
        {
            var health = gm.Player.Health;
            float t0 = Time.time, first = -1f;
            int most = 0, bad = 0, stuck = 0, was = health.Current, lost = 0;
            var time = new float[6];
            float worst = 0f;
            for (int i = 0; Time.time - t0 < seconds; i++)
            {
                var feet = gm.Player.transform.position;
                int here = 0;
                foreach (var a in n.Members)
                {
                    if (!Sound(world, a.Brain.Body)) bad++;
                    if (!a.Brain.Body.Air) time[a.Brain.Body.Face] += Time.deltaTime;
                    if ((a.transform.position - feet).magnitude < 6f) here++;
                }
                most = Mathf.Max(most, here);
                if (health.Current < was) { lost += was - health.Current; if (first < 0) first = Time.time - t0; }
                was = health.Current;
                if (health.Current <= 6) { health.SetCurrent(PlayerHealth.Max); was = PlayerHealth.Max; }
                worst = Mathf.Max(worst, Time.unscaledDeltaTime * 1000f);
                if (shots != null && i % 60 == 30) Shot(name + "-eye" + (i / 60).ToString("00"), feet + Vector3.up * 1.62f, Middle(n, feet));
                yield return null;
            }
            foreach (var a in n.Members) stuck += a.Brain.Stuck;
            Note($"{name}: first bite {first:0.0} s, {lost} half-hearts, {most} close, seconds per face {string.Join(" ", System.Array.ConvertAll(time, x => x.ToString("0")))}, stuck {stuck}, worst frame {worst:0} ms");
            Check(first >= 0 && most >= 3 && bad == 0, $"{name}: the swarm finds the player in a natural cave ({most} close, {bad} out of place)");
        }

        void Shot(string name, Vector3 from, Vector3 at, float fov = 42f) => Shot(shots, name, from, at, fov);

        internal static void Shot(string shots, string name, Vector3 from, Vector3 at, float fov = 42f)
        {
            if (shots == null || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            var main = Camera.main;
            var go = new GameObject("Shot");
            var cam = go.AddComponent<Camera>();
            cam.CopyFrom(main);
            cam.fieldOfView = name.Contains("eye") ? main.fieldOfView : fov;
            go.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
            const int W = 960, H = 540;
            var rt = new RenderTexture(W, H, 24) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(shots, name + ".png"), tex.EncodeToPNG());
            cam.targetTexture = null;
            Destroy(tex); rt.Release(); Destroy(rt); Destroy(go);
        }
    }
}
