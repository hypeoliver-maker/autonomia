using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Two real games on this computer: "-mptest bandhost -bandrun FOLDER" and "-mptest bandclient -bandrun FOLDER" (a new
    /// folder each time; add -netsim 80,2 for a bad line). The joined player watches a goblin camp sit round its fire,
    /// is found and attacked by all of them, kills all but one, and sees the last one run.
    /// </summary>
    public sealed class GoblinNetTest : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (MultiplayerTest.Mode == "bandhost" || MultiplayerTest.Mode == "bandclient") new GameObject("Goblin net test").AddComponent<GoblinNetTest>();
        }

        string dir;
        int passed, failed;
        GameManager gm;
        string File_(string f) => Path.Combine(dir, f);
        void Mark(string f) => File.WriteAllText(File_(f), "");
        void Check(bool ok, string label) { if (ok) passed++; else failed++; Debug.Log("[BandNet] " + (ok ? "PASS " : "FAIL ") + label); }
        static IEnumerator Until(System.Func<bool> done, float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < end) yield return null;
        }

        static Vector3 Stand => GoblinBandTests.At(0, -14);
        static Vector3 Camp => GoblinBandTests.At(0, 4);

        IEnumerator Start()
        {
            var args = System.Environment.GetCommandLineArgs();
            dir = args[System.Array.IndexOf(args, "-bandrun") + 1];
            Directory.CreateDirectory(dir);
            while (GameManager.Instance == null) yield return null;
            yield return null;
            gm = GameManager.Instance;
            Application.targetFrameRate = 60;
            if (MultiplayerTest.Mode == "bandhost") yield return Host(); else yield return Client();
            Debug.Log($"[BandNet] FINISHED passed={passed} failures={failed}");
            Application.Quit(failed == 0 ? 0 : 1);
        }

        IEnumerator Host()
        {
            foreach (var old in SaveSystem.List()) if (old.Name == "bandmp-temp") SaveSystem.Delete(old);
            var info = SaveSystem.Create("bandmp-temp", 4242);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(2f);
            gm.GetComponent<GoblinSpawner>().enabled = false;
            gm.GetComponent<WildlifeSpawner>().enabled = false;
            GoblinBandTests.Arena(gm.World);
            gm.Player.DevMode = true;
            gm.Player.Teleport(GoblinBandTests.At(25, 25));
            NetSession.Instance.Host(false);
            yield return Until(() => Net.IsHost, 10f);
            Check(Net.IsHost, "host started");
            Mark("host-ready");
            PlayerState friend = null;
            yield return Until(() => (friend = NetServer.Instance?.Players.FirstOrDefault(p => p.Welcomed)) != null, 60f);
            Check(friend != null, "a friend joined");
            if (friend == null) yield break;
            friend.Inventory.Add(ItemStack.Of(ItemId.IronSword, 1));
            yield return Until(() => File.Exists(File_("in-place")), 40f);

            var band = new GoblinBand(false, Camp);
            var kinds = new[] { GoblinKind.Elite, GoblinKind.Warrior, GoblinKind.Crossbowman, GoblinKind.Warrior };
            for (int i = 0; i < kinds.Length; i++) { var g = Goblin.Spawn(kinds[i], Camp + Quaternion.Euler(0, i * 90, 0) * Vector3.forward * 1.6f); g.Shy = kinds[i] == GoblinKind.Crossbowman; band.Add(g); }
            band.MakeCamp(gm.World);
            int hunting = 0; bool scared = false;
            float end = Time.realtimeSinceStartup + 105f;
            while (!File.Exists(File_("client-left")) && Time.realtimeSinceStartup < end)
            {
                GoblinBand.TickAll(gm.World, WorldPlayers.All(), Mathf.Min(Time.deltaTime, .05f));
                hunting = Mathf.Max(hunting, band.Members.Count(g => g.HasQuarry && g.Quarry.Remote == friend));
                scared |= band.Members.Any(g => g.Scared);
                yield return null;
            }
            Check(hunting == 4, $"all four go after the friend ({hunting})");
            Check(scared, "the last one got scared");
            gm.ExitToTitle();
            yield return null;
            SaveSystem.Delete(info);
        }

        IEnumerator Client()
        {
            yield return Until(() => File.Exists(File_("host-ready")), 60f);
            for (int i = 0; i < 6 && !gm.InGame; i++)
            {
                NetSession.Instance.Join("127.0.0.1");
                yield return Until(() => gm.InGame || !NetSession.Instance.Busy, 20f);
                if (!gm.InGame) yield return new WaitForSeconds(1f);
            }
            Check(gm.InGame && Net.IsClient, "joined");
            if (!gm.InGame) yield break;
            gm.Player.Frozen = true;
            float hold = Time.realtimeSinceStartup + 5f;
            while (Time.realtimeSinceStartup < hold) { gm.Player.Teleport(Stand); yield return null; }
            Mark("in-place");

            // The camp at peace.
            int sat = 0; bool talk = false, fire = false; float end = Time.realtimeSinceStartup + 16f, satSince = -1;
            while (Time.realtimeSinceStartup < end)
            {
                yield return null;
                sat = Mathf.Max(sat, Goblin.All.Count(g => g.Sitting));
                talk |= Goblin.All.Any(g => g.Gesturing);
                fire |= Campfire.All.Any(f => (f.transform.position - Camp).magnitude < .2f);
                if (sat >= 2 && satSince < 0) satSince = Time.realtimeSinceStartup;
                if (satSince > 0 && Time.realtimeSinceStartup > satSince + 2f && talk) break;
            }
            SpiderTests.Shot(dir, "client-camp", Camp + new Vector3(3.2f, 2f, -3.6f), Camp + Vector3.up * .5f, 60f);
            Check(Goblin.All.Count == 4 && Goblin.All.Any(g => g.Kind == GoblinKind.Elite), $"sees the camp ({Goblin.All.Count} goblins, with an elite)");
            Check(fire, "sees the campfire where the host has it");
            Check(sat >= 2, $"sees them sit ({sat})");
            Check(talk, "sees them talk");

            // Steps nearer until they notice.
            bool shout = false; int hunt = 0, shots = 0; float next = 0, hurtAt = -1, start = Time.realtimeSinceStartup;
            var spot = GoblinBandTests.At(0, -4);
            void Fighting()
            {
                gm.Player.Teleport(spot);
                shout |= Goblin.All.Any(g => g.Shouting);
                hunt = Mathf.Max(hunt, Goblin.All.Count(g => g.Hunting));
                if (hurtAt < 0 && gm.Player.Health.Current < PlayerHealth.Max) hurtAt = Time.realtimeSinceStartup - start;
                if (Time.realtimeSinceStartup > start + .8f + shots * 1.2f && shots < 5) SpiderTests.Shot(dir, "client-eye" + shots++, spot + Vector3.up * 1.62f, Goblin.All.Count > 0 ? Goblin.All[0].transform.position + Vector3.up : Camp);
            }
            end = Time.realtimeSinceStartup + 20f;
            while (Time.realtimeSinceStartup < end && hurtAt < 0) { yield return null; Fighting(); }
            Check(shout, "sees one shout");
            Check(hunt >= 3, $"sees them come together ({hunt})");
            Check(hurtAt >= 0, $"is hurt after {hurtAt:0.0} s");

            // Kills everyone but the bowman. This checks what is seen, not the balance: the friend is kept alive.
            bool scared = false; float fight = Time.realtimeSinceStartup;
            end = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < end && !(scared && Goblin.All.Count <= 1) && !gm.Dead)
            {
                yield return null; Fighting();
                if (!gm.Dead && gm.Player.Health.Current < PlayerHealth.Max) gm.Player.Health.SetCurrent(PlayerHealth.Max);
                scared |= Goblin.All.Any(g => g.Scared);
                // A wounded spearman backs off and throws rocks: walk after him, as a player would.
                var fled = Goblin.All.Where(g => g.Health > 0 && g.Kind != GoblinKind.Crossbowman).OrderBy(g => (g.transform.position - spot).sqrMagnitude).FirstOrDefault();
                if (fled != null && (fled.transform.position - spot).magnitude > 2.5f) spot = Vector3.MoveTowards(spot, new Vector3(fled.transform.position.x, spot.y, fled.transform.position.z), 5f * Time.deltaTime);
                if (Time.realtimeSinceStartup < next) continue;
                var hit = Goblin.All.Where(g => g.Health > 0 && g.Kind != GoblinKind.Crossbowman && (g.transform.position - spot).magnitude < 3.4f).OrderBy(g => g.Health).FirstOrDefault();
                if (hit == null) continue;
                next = Time.realtimeSinceStartup + .2f;            // faster than a real sword: this checks what is seen, not the balance
                NetClient.SendAct(ActKind.HitMob, new Vector3Int(hit.NetId, 0, 0), Vector3Int.zero, false);
            }
            Check(Goblin.All.Count == 1 && !gm.Dead, $"kills three ({Goblin.All.Count} left, health {gm.Player.Health.Current}) in {Time.realtimeSinceStartup - fight:0} s");
            Check(scared, "sees the last one run scared");
            if (Goblin.All.Count == 1) SpiderTests.Shot(dir, "client-scared", Goblin.All[0].transform.position + new Vector3(2.4f, 1.7f, 2.4f), Goblin.All[0].transform.position + Vector3.up, 50f);
            gm.ExitToTitle();
            yield return new WaitForSeconds(1f);
            Check(Goblin.All.Count == 0 && Campfire.All.Count == 0, "nothing is left behind after leaving");
            Mark("client-left");
        }
    }
}
