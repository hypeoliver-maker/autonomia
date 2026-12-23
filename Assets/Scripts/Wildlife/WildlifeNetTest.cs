using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Two real games on this computer: "-mptest wildhost -bandrun FOLDER" and "-mptest wildclient -bandrun FOLDER" (a new
    /// folder each time; add -netsim 80,2 for a bad line). The joined player meets a bear, a lone wolf and a pack. Both
    /// games write down every animal's kind, place, turn, mood and bite; at the end the two records are laid side by side.
    /// </summary>
    public sealed class WildlifeNetTest : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (MultiplayerTest.Mode == "wildhost" || MultiplayerTest.Mode == "wildclient") new GameObject("Wildlife net test").AddComponent<WildlifeNetTest>();
        }

        static string World => "wildmp-temp" + MultiplayerTest.Slot;   // pairs side by side (-mpslot) each have their own

        struct Sample { public double T; public int Id, Flags; public bool Bear, Bite; public Vector3 P; public float Yaw; }

        readonly List<Sample> record = new List<Sample>();
        double nextSample;
        bool recording;
        string dir;
        int failed;
        GameManager gm;
        string At_(string f) => Path.Combine(dir, f);
        bool Has(string f) => File.Exists(At_(f));
        void Mark(string f) => File.WriteAllText(At_(f), "");
        void Check(bool ok, string label) { if (!ok) failed++; Debug.Log("[WildNet] " + (ok ? "PASS " : "FAIL ") + label); }
        static double Clock => System.DateTime.UtcNow.TimeOfDay.TotalSeconds;
        static IEnumerator Until(System.Func<bool> done, float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < end) yield return null;
        }
        static IEnumerable<WildAnimal> Beasts => WildAnimal.All.Where(a => a != null && a.Fish == null && a.Spider == SpiderKind.None);

        void LateUpdate()
        {
            if (!recording || Clock < nextSample) return;
            nextSample = Clock + .025;
            foreach (var a in Beasts) record.Add(new Sample { T = Clock, Id = a.NetId, Flags = a.Flags, Bear = a.Bear, Bite = a.Attack > 0f, P = a.transform.position, Yaw = a.transform.eulerAngles.y });
        }

        IEnumerator Start()
        {
            var args = System.Environment.GetCommandLineArgs();
            dir = args[System.Array.IndexOf(args, "-bandrun") + 1];
            Directory.CreateDirectory(dir);
            while (GameManager.Instance == null) yield return null;
            yield return null;
            gm = GameManager.Instance;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
            if (MultiplayerTest.Mode == "wildhost") yield return Host(); else yield return Client();
            Debug.Log("[WildNet] FINISHED failures=" + failed);
            Application.Quit(failed == 0 ? 0 : 1);
        }

        WildlifeGroup Make(bool bear, params Vector3[] at)
        {
            var g = new WildlifeGroup(bear, at.Length > 1) { Home = at[0] };
            foreach (var p in at) WildAnimal.Spawn(g, p);
            gm.GetComponent<WildlifeSpawner>().Adopt(g);
            return g;
        }

        IEnumerator Host()
        {
            foreach (var old in SaveSystem.List()) if (old.Name == World) SaveSystem.Delete(old);
            var info = SaveSystem.Create(World, 4242);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(2f);
            gm.GetComponent<GoblinSpawner>().enabled = false;
            gm.GetComponent<WildlifeDirector>().enabled = false;
            WildlifeArena.Build(gm.World);
            gm.SetDevMode(true);
            gm.Player.Teleport(WildlifeArena.At(28, 28));
            NetSession.Instance.Host(false);
            yield return Until(() => Net.IsHost, 10f);
            Mark("host-ready");
            yield return Until(() => NetServer.Instance != null && NetServer.Instance.Players.Any(p => p.Welcomed), 60f);
            Check(NetServer.Instance.Players.Any(p => p.Welcomed), "a friend joined");
            yield return Until(() => Has("in-place"), 40f);

            recording = true;
            var bear = Make(true, WildlifeArena.At(0, 5));
            yield return Until(() => Has("bear-met"), 30f);
            yield return new WaitForSeconds(1f);
            bear.Members[0].Hurt(1);
            yield return new WaitForSeconds(1.2f);
            bear.Members[0].Hurt(bear.Members[0].Health);   // all it has left, however tough bears are
            var pack = Make(false, WildlifeArena.At(0, -6), WildlifeArena.At(2, -6), WildlifeArena.At(-2, -6));
            Make(false, WildlifeArena.At(22, -14));
            yield return Until(() => Has("client-done"), 60f);
            Check(pack.Members.Count == 3, "the pack is whole");
            recording = false;
            File.WriteAllLines(At_("samples.tmp"), record.Select(s => string.Join(";", new[] { s.T, s.Id, s.Flags, s.Bear ? 1 : 0, s.Bite ? 1 : 0, s.P.x, s.P.y, s.P.z, s.Yaw }.Select(v => v.ToString("R", CultureInfo.InvariantCulture)))));
            File.Move(At_("samples.tmp"), At_("samples"));
            yield return Until(() => Has("client-left"), 30f);
            gm.ExitToTitle();
            yield return null; yield return null;
            Check(!Beasts.Any(), "leaving the world removes the animals");
            SaveSystem.Delete(info);
        }

        IEnumerator Client()
        {
            yield return Until(() => Has("host-ready"), 60f);
            for (int i = 0; i < 6 && !gm.InGame; i++)
            {
                NetSession.Instance.Join("127.0.0.1");
                yield return Until(() => gm.InGame || !NetSession.Instance.Busy, 20f);
                if (!gm.InGame) yield return new WaitForSeconds(1f);
            }
            Check(gm.InGame && Net.IsClient, "joined");
            if (!gm.InGame) yield break;
            gm.Player.Frozen = true;
            Vector3 spot = WildlifeArena.At(0, -4);
            IEnumerator While(System.Func<bool> done, float seconds)
            {
                float end = Time.realtimeSinceStartup + seconds;
                while (!done() && Time.realtimeSinceStartup < end) { gm.Player.Teleport(spot + Vector3.up * .01f); yield return null; }
            }
            yield return While(() => false, 5f);
            recording = true;
            Mark("in-place");

            int full = gm.Player.Health.Current;
            yield return While(() => Beasts.Any(a => a.Bear && a.Warning), 10f);
            Check(Beasts.Any(a => a.Bear && a.Warning), "sees the bear warn");
            yield return While(() => false, .7f);
            if (Beasts.Any()) SpiderTests.Shot(dir, "client-warn", spot + Vector3.up * 1.62f, Beasts.First().transform.position + Vector3.up * 1.2f, 60f);
            bool hunting = false, bite = false;
            yield return While(() => { hunting |= Beasts.Any(a => a.Hunting && a.Running); bite |= Beasts.Any(a => a.Attack > 0f); return gm.Player.Health.Current < full; }, 12f);
            Check(hunting && bite && gm.Player.Health.Current < full, $"sees it run, strike, and is hurt ({hunting}, {bite}, {full - gm.Player.Health.Current} half-hearts)");
            spot = WildlifeArena.At(0, -28);
            yield return While(() => Beasts.Any() && Beasts.All(a => !a.Hunting), 8f);
            Check(Beasts.Any() && Beasts.All(a => !a.Hunting), "sees it give up");
            Mark("bear-met");
            bool flinch = false;
            yield return While(() => { flinch |= Beasts.Any(a => a.Flinching); return FindObjectsByType<WildCorpse>(FindObjectsSortMode.None).Length > 0; }, 8f);
            Check(flinch, "sees it flinch when it is hit");
            Check(FindObjectsByType<WildCorpse>(FindObjectsSortMode.None).Length == 1 && !Beasts.Any(a => a.Bear && a.GetComponentsInChildren<Renderer>().Any(r => r.enabled)), "sees it fall when it dies");

            yield return While(() => Beasts.Count() == 4, 4f);
            Check(Beasts.Count(a => !a.Bear) == 4, $"sees the pack and the lone wolf ({Beasts.Count()})");
            var lone = Beasts.Where(a => !a.Bear).OrderByDescending(a => a.transform.position.x).FirstOrDefault();
            yield return While(() => false, 8f);
            gm.Player.Health.SetCurrent(PlayerHealth.Max);   // a bear leaves you almost dead, and wolves do not run from the dead: this checks what is seen
            full = gm.Player.Health.Current;
            // Walk up to them, wherever they have wandered.
            var wolves = Beasts.Where(a => !a.Bear && a != lone).ToList();
            var middle = Vector3.zero;
            foreach (var a in wolves) middle += a.transform.position / wolves.Count;
            spot = new Vector3(middle.x, WildlifeArena.Y, middle.z + (middle.z > WildlifeArena.Z - 14 ? -9f : 9f));
            int hunters = 0;
            yield return While(() => { hunters = Mathf.Max(hunters, Beasts.Count(a => a.Hunting)); return gm.Player.Health.Current < full; }, 15f);
            Check(hunters == 3 && gm.Player.Health.Current < full, $"the three attack together ({hunters}) and bite ({full - gm.Player.Health.Current} half-hearts)");
            SpiderTests.Shot(dir, "client-pack", spot + new Vector3(4f, 3.4f, -4f), spot + Vector3.up * .4f, 60f);
            if (lone != null) spot = lone.transform.position + new Vector3(3f, 0f, -6f);
            spot.y = WildlifeArena.Y;
            yield return While(() => { if (!gm.Dead && gm.Player.Health.Current < PlayerHealth.Max) gm.Player.Health.SetCurrent(PlayerHealth.Max); return lone == null || lone.Running; }, 8f);
            Check(lone != null && lone.Running && !lone.Hunting, "sees the lone wolf run away");
            yield return While(() => false, 1.5f);
            recording = false;
            Mark("client-done");
            yield return While(() => Has("samples"), 15f);
            Compare();
            gm.ExitToTitle();
            yield return new WaitForSeconds(.5f);
            Check(!Beasts.Any(), "nothing is left behind after leaving");
            Mark("client-left");
        }

        // The client shows things a moment late on purpose. Find that moment, then everything has to be the same.
        void Compare()
        {
            var host = File.ReadAllLines(At_("samples")).Select(l => l.Split(';').Select(v => double.Parse(v, CultureInfo.InvariantCulture)).ToArray())
                .Select(v => new Sample { T = v[0], Id = (int)v[1], Flags = (int)v[2], Bear = v[3] > 0, Bite = v[4] > 0, P = new Vector3((float)v[5], (float)v[6], (float)v[7]), Yaw = (float)v[8] })
                .GroupBy(s => s.Id).ToDictionary(g => g.Key, g => g.OrderBy(s => s.T).ToList());
            var mine = record.Where(s => host.ContainsKey(s.Id)).ToList();
            Check(record.Count > 500 && mine.Count == record.Count, $"every animal is one of the host's ({record.Count} looks at {record.Select(s => s.Id).Distinct().Count()} animals)");
            Check(mine.All(s => host[s.Id][0].Bear == s.Bear), "and of the same kind");
            bool Find(Sample s, double late, out Sample h)
            {
                var l = host[s.Id];
                double t = s.T - late;
                int lo = 0, hi = l.Count - 1;
                h = default;
                if (t < l[0].T || t > l[hi].T) return false;
                while (lo < hi) { int m = (lo + hi) / 2; if (l[m].T < t) lo = m + 1; else hi = m; }
                h = l[lo];
                if (lo > 0) { var a = l[lo - 1]; float k = (float)((t - a.T) / System.Math.Max(1e-6, h.T - a.T)); h.P = Vector3.Lerp(a.P, h.P, k); h.Yaw = Mathf.LerpAngle(a.Yaw, h.Yaw, k); }
                return true;
            }
            double best = 0; float least = float.MaxValue;
            for (double late = 0; late < .6; late += .01)
            {
                float sum = 0; int n = 0;
                foreach (var s in mine) if (Find(s, late, out var h)) { sum += Vector3.Distance(h.P, s.P); n++; }
                if (n > 0 && sum / n < least) { least = sum / n; best = late; }
            }
            var off = new List<float>(); var turn = new List<float>();
            int same = 0, all = 0, bites = 0, bitesSame = 0;
            foreach (var s in mine)
            {
                if (!Find(s, best, out var h)) continue;
                off.Add(Vector3.Distance(h.P, s.P)); turn.Add(Mathf.Abs(Mathf.DeltaAngle(h.Yaw, s.Yaw)));
                // Moods come at once, places a moment later: the same mood somewhere in that moment is right.
                all++;
                bool ok = false, near = false;
                for (double late = 0; late <= best + .12; late += .02) if (Find(s, late, out var g)) { ok |= g.Flags == s.Flags; near |= g.Bite; }
                if (ok) same++;
                if (s.Bite) { bites++; if (near) bitesSame++; }
            }
            off.Sort(); turn.Sort();
            float P(List<float> l, float k) => l[Mathf.Clamp((int)(l.Count * k), 0, l.Count - 1)];
            Debug.Log($"[WildNet] note: shown {best * 1000:0} ms late; places differ {P(off, .5f):0.000} blocks (half), {P(off, .95f):0.000} (95 of 100), {P(off, .99f):0.000} (99 of 100); turns {P(turn, .95f):0.0} degrees (95 of 100)");
            Check(P(off, .95f) < .25f && P(off, .99f) < .8f, "the animals are in the same places");
            Check(P(turn, .95f) < 20f, "and turned the same way");
            Check(same > all * .97f, $"in the same mood and gait ({100f * same / all:0.0} of 100)");
            Check(bites > 5 && bitesSame > bites * .9f, $"and bite at the same time ({bitesSame} of {bites})");
        }
    }
}
