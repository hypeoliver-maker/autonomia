using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Two real games on this computer: "-mptest spiderhost -spiderrun FOLDER" and "-mptest spiderclient -spiderrun FOLDER"
    /// (a new folder each time; add -netsim 80,2 for a bad line). The joined player stands in the test cave, is found by the
    /// scout, swarmed and bitten, and kills two spiders. Everything it draws is written down and checked afterwards against
    /// where the host really had the spiders.
    /// </summary>
    public sealed class SpiderNetTest : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var mode = MultiplayerTest.Mode;
            if (mode == "spiderhost" || mode == "spiderclient") new GameObject("Spider net test").AddComponent<SpiderNetTest>();
        }

        string dir;
        int passed, failed;
        GameManager gm;

        string At(string file) => Path.Combine(dir, file);
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        void Check(bool ok, string label) { if (ok) passed++; else failed++; Debug.Log("[SpiderNet] " + (ok ? "PASS " : "FAIL ") + label); }

        static IEnumerator Until(System.Func<bool> done, float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < end) yield return null;
        }

        IEnumerator Start()
        {
            var args = System.Environment.GetCommandLineArgs();
            dir = args[System.Array.IndexOf(args, "-spiderrun") + 1];
            Directory.CreateDirectory(dir);
            while (GameManager.Instance == null) yield return null;
            yield return null;
            gm = GameManager.Instance;
            Application.targetFrameRate = 60;
            if (MultiplayerTest.Mode == "spiderhost") yield return Host(); else yield return Client();
            Debug.Log($"[SpiderNet] FINISHED passed={passed} failures={failed}");
            Application.Quit(failed == 0 ? 0 : 1);
        }

        static Vector3 Stand => new Vector3(SpiderTests.X0 + 10.5f, SpiderTests.Y0 + .01f, SpiderTests.Z0 + 3.5f);

        static string World => "spidermp-temp" + MultiplayerTest.Slot;   // pairs side by side (-mpslot) each have their own

        IEnumerator Host()
        {
            foreach (var old in SaveSystem.List()) if (old.Name == World) SaveSystem.Delete(old);
            var info = SaveSystem.Create(World, 4242);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(2f);
            var world = gm.World;
            gm.GetComponent<GoblinSpawner>().enabled = false;
            var spawner = gm.GetComponent<WildlifeSpawner>();
            SpiderTests.Cave(world);
            gm.Player.DevMode = true;               // looks on from beside the nest
            gm.Player.Teleport(new Vector3(SpiderTests.X0 + 18.5f, SpiderTests.Y0 + .01f, SpiderTests.Z0 + 40.5f));
            NetSession.Instance.Host(false);
            yield return Until(() => Net.IsHost, 10f);
            Check(Net.IsHost, "host started");
            File.WriteAllText(At("host-ready"), "");
            PlayerState friend = null;
            yield return Until(() => (friend = NetServer.Instance?.Players.FirstOrDefault(p => p.Welcomed)) != null, 60f);
            Check(friend != null, "a friend joined");
            if (friend == null) yield break;
            friend.Inventory.Add(ItemStack.Of(ItemId.IronSword, 1));
            yield return Until(() => File.Exists(At("in-cave")) && (friend.Position - Stand).magnitude < 2f, 40f);
            Check((friend.Position - Stand).magnitude < 2f, "the friend stands in the cave");

            var n = spawner.Found(world, new SurfaceNode(SpiderTests.HomeCell, SpiderGrid.Floor), new Vector3Int(-9, -9, -9), 7, 2);
            var history = new Dictionary<int, List<(double t, Vector3 p, Quaternion q)>>();
            bool record = true;
            IEnumerator Record()
            {
                while (record)
                {
                    foreach (var a in WildAnimal.All)
                    {
                        if (a.NetId == 0 || a.Brain == null) continue;
                        if (!history.TryGetValue(a.NetId, out var list)) history[a.NetId] = list = new List<(double, Vector3, Quaternion)>();
                        list.Add((NetServer.Now, a.transform.position, a.transform.rotation));
                    }
                    yield return new WaitForEndOfFrame();
                }
            }
            StartCoroutine(Record());
            yield return new WaitForSeconds(4f);
            // A piece broken on the host before the friend looks: they must not see it.
            yield return Until(() => n.View.Built, 5f);
            var first = n.View.List()[0];
            int whole = n.View.Pieces;
            n.View.Break(first.key);
            File.WriteAllText(At("broken-host"), first.key + " " + whole);
            var scout = n.Scout;
            Check(scout != null, "a scout is out");
            SpiderGrid.Nearest(world, new Vector3(SpiderTests.X0 + 10.5f, SpiderTests.Y0 + .1f, SpiderTests.Z0 + 15.5f), 1, out var post);
            scout.Brain.Body.Place(post, Vector3.back);
            scout.Brain.GoScouting();
            float t0 = Time.time;
            yield return Until(() => n.Mood != SpiderMood.Calm, 20f);
            Check(n.Mood != SpiderMood.Calm && n.Target.Remote == friend, $"the scout saw the friend and woke the nest ({Time.time - t0:0.0} s)");
            yield return Until(() => friend.Health < PlayerHealth.Max, 20f);
            Check(friend.Health < PlayerHealth.Max, $"the swarm bites the friend ({friend.Health} of {PlayerHealth.Max})");
            int least = PlayerHealth.Max;
            float end = Time.realtimeSinceStartup + 60f;
            while (!File.Exists(At("client-samples")) && Time.realtimeSinceStartup < end) { least = Mathf.Min(least, friend.Health); yield return null; }
            record = false;
            Compare(history);
            Check(n.Members.Count == 5, $"the friend killed two ({n.Members.Count} of 7 left)");
            yield return Until(() => File.Exists(At("broken-client")), 30f);
            if (File.Exists(At("broken-client")))
            {
                int key = int.Parse(File.ReadAllText(At("broken-client")));
                yield return Until(() => !n.View.TryPiece(key, out _), 5f);
                Check(!n.View.TryPiece(key, out _), "a web the friend broke is gone on the host");
            }

            // The friend leaves; the host walks up to the nest himself.
            yield return Until(() => File.Exists(At("client-left")), 30f);
            yield return Until(() => n.Mood == SpiderMood.Calm, 25f);
            Check(n.Mood == SpiderMood.Calm, "the swarm gives up when the friend is gone");
            gm.Player.DevMode = false;
            gm.Player.Health.SetCurrent(PlayerHealth.Max);
            gm.Player.Teleport(n.Home.Point + new Vector3(4f, .01f, -4f));
            string Where() => string.Join(", ", n.Members.Select(a => $"{a.Spider} {a.Brain.State} {(a.transform.position - n.Home.Point).magnitude:0}"));
            Debug.Log($"[SpiderNet] the friend is gone, the spiders are this far from the nest: {Where()}");
            float walkedUp = Time.time, noticed = -1f, tell = 0f;
            yield return Until(() =>
            {
                if (noticed < 0f && n.Mood != SpiderMood.Calm) noticed = Time.time - walkedUp;
                if (Time.time > tell) { tell = Time.time + 5f; Debug.Log($"[SpiderNet] {Time.time - walkedUp:0} s at the nest, {n.Mood}: {Where()}"); }
                return gm.Player.Health.Current < PlayerHealth.Max;
            }, 90f);
            Check(gm.Player.Health.Current < PlayerHealth.Max, $"and goes for the host when he walks up to the nest (seen after {noticed:0.0} s, bitten after {Time.time - walkedUp:0.0} s)");
            gm.ExitToTitle();
            yield return null;
            SaveSystem.Delete(info);
        }

        // Every drawn position of the friend's game against the host's own record at that moment.
        void Compare(Dictionary<int, List<(double t, Vector3 p, Quaternion q)>> history)
        {
            if (!File.Exists(At("client-samples"))) { Check(false, "the friend's samples arrived"); return; }
            int count = 0, wide = 0, unknown = 0, tilted = 0;
            double sum = 0, sumTurn = 0;
            float worst = 0f;
            foreach (var line in File.ReadAllLines(At("client-samples")))
            {
                var f = line.Split(';').Select(x => double.Parse(x, Inv)).ToArray();
                if (!history.TryGetValue((int)f[1], out var list)) { unknown++; continue; }
                int i = list.FindIndex(x => x.t >= f[0]);
                if (i < 1) continue;
                var (t0, p0, q0) = list[i - 1];
                var (t1, p1, q1) = list[i];
                float k = (float)((f[0] - t0) / (t1 - t0));
                var p = Vector3.Lerp(p0, p1, k);
                var q = Quaternion.Slerp(q0, q1, k);
                var turn = new Quaternion((float)f[5], (float)f[6], (float)f[7], (float)f[8]);
                float off = (p - new Vector3((float)f[2], (float)f[3], (float)f[4])).magnitude;
                sum += off; sumTurn += Quaternion.Angle(q, turn);
                worst = Mathf.Max(worst, off);
                if (off > 9f) { sum -= off; worst = 0f; continue; }     // the moment the test puts the scout on its post
                if (off > .6f) wide++;
                if ((turn * Vector3.up).y < .3f) tilted++;
                count++;
            }
            Check(count > 500 && unknown == 0, $"compared {count} drawn spiders with the host's ({unknown} unknown)");
            if (count == 0) return;
            Check(sum / count < .12 && wide < count / 50, $"drawn where they are: {sum / count:0.000} blocks off on average, worst {worst:0.00}, {wide} more than 0.6");
            Check(sumTurn / count < 6, $"turned as they are: {sumTurn / count:0.0} degrees off on average");
            Check(tilted > count / 20, $"walls and ceilings arrive too ({tilted} of {count} samples off the floor)");
        }

        IEnumerator Client()
        {
            yield return Until(() => File.Exists(At("host-ready")), 60f);
            for (int i = 0; i < 6 && !gm.InGame; i++)
            {
                NetSession.Instance.Join("127.0.0.1");
                yield return Until(() => gm.InGame || !NetSession.Instance.Busy, 20f);
                if (!gm.InGame) yield return new WaitForSeconds(1f);
            }
            Check(gm.InGame && Net.IsClient, "joined");
            if (!gm.InGame) yield break;
            gm.Player.Frozen = true;
            gm.Player.Teleport(Stand);
            var home = new Vector3Int(SpiderTests.HomeCell.x, SpiderTests.HomeCell.y, SpiderTests.HomeCell.z);
            float hold = Time.realtimeSinceStartup + 6f;
            while (Time.realtimeSinceStartup < hold) { gm.Player.Teleport(Stand); yield return null; }
            File.WriteAllText(At("in-cave"), "");

            var lines = new List<string>();
            var last = new Dictionary<WildAnimal, (Vector3 p, float t)>();
            int most = 0, frames = 0, jumps = 0, webs = 0, pictures = 0;
            float fastest = 0f, nextSample = 0f, nextShot = 0f, first = -1f, start = Time.time;
            bool reared = false, flew = false, nest = false, swarm = false;
            var kinds = new HashSet<SpiderKind>();
            void Watch()
            {
                frames++;
                int here = 0;
                bool sample = Time.realtimeSinceStartup >= nextSample;
                if (sample) nextSample = Time.realtimeSinceStartup + .05f;
                foreach (var a in WildAnimal.All)
                {
                    if (a.Spider == SpiderKind.None) continue;
                    here++;
                    kinds.Add(a.Spider);
                    reared |= a.Rearing; flew |= a.Flying;
                    swarm |= a.Running && (a.transform.position - Stand).magnitude < 5f;
                    var p = a.transform.position;
                    if (last.TryGetValue(a, out var was) && Time.time > was.t)
                    {
                        float v = (p - was.p).magnitude / Mathf.Max(Time.time - was.t, 1f / 120);
                        if ((p - was.p).magnitude > 9f) v = 0f;         // the host puts the scout on its post
                        fastest = Mathf.Max(fastest, v);
                        if (v > 24f && (p - was.p).magnitude > .5f) jumps++;
                    }
                    last[a] = (p, Time.time);
                    if (!sample) continue;
                    var q = a.transform.rotation;
                    lines.Add(string.Join(";", new double[] { drawn, a.NetId, p.x, p.y, p.z, q.x, q.y, q.z, q.w }.Select(x => x.ToString("R", Inv))));
                }
                most = Mathf.Max(most, here);
                foreach (var v in SpiderNestView.All) nest |= v.Built && v.Home.Cell == home;
                if (FindFirstObjectByType<SpiderWeb>() != null) webs++;
                if (first < 0 && gm.Player.Health.Current < PlayerHealth.Max) first = Time.time - start;
                if (swarm && Time.time > nextShot && pictures < 9)
                {
                    nextShot = Time.time + .8f;
                    var mid = Vector3.zero; float w = 0f;
                    foreach (var a in WildAnimal.All) { float k = 1f / (1f + (a.transform.position - gm.Player.transform.position).sqrMagnitude * .1f); mid += a.transform.position * k; w += k; }
                    SpiderTests.Shot(dir, "client-eye" + pictures++, gm.Player.transform.position + Vector3.up * 1.62f, mid / Mathf.Max(w, .01f));
                }
            }
            // Until bitten a few times.
            float end = Time.realtimeSinceStartup + 50f;
            while (Time.realtimeSinceStartup < end && !(first >= 0 && Time.time - start > first + 2f && (webs > 0 || Time.time - start > first + 5f))) { yield return Late(); Watch(); if (gm.Dead) break; }
            Check(most == 7 && kinds.Count == 3, $"sees all the spiders ({most}, {kinds.Count} kinds)");
            var view = SpiderNestView.All.FirstOrDefault(x => x.Built && x.Home.Cell == home);
            var told = File.ReadAllText(At("broken-host")).Split(' ');
            Check(view != null && !view.TryPiece(int.Parse(told[0]), out _) && view.Pieces == int.Parse(told[1]) - 1,
                $"the piece broken on the host is gone here too ({(view != null ? view.Pieces : -1)} of {told[1]})");
            Check(nest, "sees the nest with webs and eggs where the host has it");
            Check(reared, "sees them rear up");
            Check(flew, "sees them leap");
            Check(webs > 0, "sees the webs fly");
            Check(first >= 0, $"was bitten (after {first:0.0} s)");
            // Kill two with the sword.
            int before = WildAnimal.All.Count(a => a.Spider != SpiderKind.None), bodies = 0;
            end = Time.realtimeSinceStartup + 25f;
            float nextHit = 0f;
            while (Time.realtimeSinceStartup < end && before - WildAnimal.All.Count(a => a.Spider != SpiderKind.None) < 2)
            {
                yield return Late();
                Watch();
                bodies = Mathf.Max(bodies, FindObjectsByType<SpiderCorpse>(FindObjectsSortMode.None).Length);
                if (gm.Dead) break;
                if (gm.Player.Health.Current < PlayerHealth.Max) gm.Player.Health.SetCurrent(PlayerHealth.Max);   // this checks what is seen, not the balance
                if (Time.time < nextHit) continue;
                var eye = gm.Player.transform.position + Vector3.up * 1.62f;
                // The weakest within reach, as a player would finish one off.
                var pick = WildAnimal.All.Where(a => a.Spider != SpiderKind.None && a.Health > 0 && (a.transform.position + Vector3.up - eye).magnitude < 4f && a.CanSee(gm.World, eye)).OrderBy(a => a.Health).FirstOrDefault();
                if (pick == null) continue;
                nextHit = Time.time + .45f;
                NetClient.SendAct(ActKind.HitMob, new Vector3Int(pick.NetId, 2, 0), Vector3Int.zero, false);
            }
            yield return Until(() => { bodies = Mathf.Max(bodies, FindObjectsByType<SpiderCorpse>(FindObjectsSortMode.None).Length); return bodies > 0; }, 1f);
            Check(before - WildAnimal.All.Count(a => a.Spider != SpiderKind.None) >= 2, $"killed two with the sword ({(gm.Dead ? "but died" : "alive, health " + gm.Player.Health.Current)})");
            Check(bodies > 0, "their bodies drop");
            if (view != null && !gm.Dead)
            {
                // Over to the nest to break something low down.
                var low = view.List().OrderBy(x => x.centre.y).First();
                var beside = new Vector3(low.centre.x, SpiderTests.Y0 + .01f, low.centre.z - 1.5f);
                float until = Time.realtimeSinceStartup + 1.5f;
                while (Time.realtimeSinceStartup < until) { gm.Player.Teleport(beside); yield return null; }
                gm.Player.GetComponent<BlockInteraction>().StrikeNestForTest(low.centre);
                bool gone = !view.TryPiece(low.key, out _);
                Check(gone, "breaks a web with a click");
                File.WriteAllText(At("broken-client"), low.key.ToString());
                gm.Player.Teleport(Stand);
            }
            Check(jumps == 0, $"they move smoothly: {jumps} jumps in {frames} frames, top speed {fastest:0} blocks a second");
            File.WriteAllLines(At("tmp-samples"), lines);
            File.Move(At("tmp-samples"), At("client-samples"));
            yield return new WaitForSeconds(1.5f);
            gm.ExitToTitle();
            yield return new WaitForSeconds(1f);
            Check(WildAnimal.All.Count == 0 && SpiderNestView.All.Count == 0, "nothing is left behind after leaving");
            File.WriteAllText(At("client-left"), "");
        }

        // Every Update has run: what is on screen this frame, and for which moment of the host's clock it was drawn.
        double drawn;
        IEnumerator Late() { yield return null; drawn = NetClient.RenderTime; yield return new WaitForEndOfFrame(); }
    }
}
