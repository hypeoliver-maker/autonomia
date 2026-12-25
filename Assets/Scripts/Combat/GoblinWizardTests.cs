using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// "-wizardtest": the goblin wizard in the built game: it keeps away, shields the goblin in front, and its ball slows you.
    /// "-goblinshots FOLDER" (needs a window): pictures of every goblin from all sides and in action.
    /// "-mptest wizhost -bandrun FOLDER" and "-mptest wizclient -bandrun FOLDER": two real games, a new folder each time; the
    /// joined player sees the shield and the ball, is slowed, and breaks the shield with one hit.
    /// </summary>
    public sealed class GoblinWizardTests : MonoBehaviour
    {
        static string Arg(string name) { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, name); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        static bool NetHost => MultiplayerTest.Mode == "wizhost";
        static bool NetClientMode => MultiplayerTest.Mode == "wizclient";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-wizardtest") >= 0 || Arg("-goblinshots") != null || NetHost || NetClientMode)
                new GameObject("Goblin wizard tests").AddComponent<GoblinWizardTests>();
        }

        const float Dt = 1f / 60f;
        int passed, failed;
        GameManager gm;
        Vector3 centre;
        static readonly GoblinKind[] Kinds = { GoblinKind.Warrior, GoblinKind.Crossbowman, GoblinKind.Bomber, GoblinKind.Elite, GoblinKind.Wizard, GoblinKind.Bowman, GoblinKind.Brute, GoblinKind.BeastMaster };

        void Check(bool ok, string what) { if (ok) passed++; else failed++; Debug.Log((ok ? "[Wizard] PASS " : "[Wizard] FAIL ") + what); }

        IEnumerator Start()
        {
            while (GameManager.Instance == null) yield return null;
            yield return null;
            gm = GameManager.Instance;
            var play = NetHost ? Host() : NetClientMode ? Client() : Alone();
            var stack = new Stack<IEnumerator>();
            stack.Push(play);
            while (stack.Count > 0)
            {
                object step;
                try { if (!stack.Peek().MoveNext()) { stack.Pop(); continue; } step = stack.Peek().Current; }
                catch (System.Exception ex) { Debug.LogException(ex); failed++; break; }
                if (step is IEnumerator inner) stack.Push(inner); else yield return step;
            }
            Debug.Log($"[Wizard] FINISHED passed={passed} failures={failed}");
            Time.captureDeltaTime = 0f;
            Application.Quit(failed == 0 ? 0 : 1);
        }

        void NoSpawns()
        {
            foreach (var c in new MonoBehaviour[] { gm.GetComponent<GoblinSpawner>(), gm.GetComponent<WildlifeSpawner>(), gm.GetComponent<NatureManager>(), gm.GetComponent<AnimalSpawner>() }) if (c != null) c.enabled = false;
        }

        IEnumerator Alone()
        {
            string shots = Arg("-goblinshots");
            var info = SaveSystem.Create(shots != null ? "goblinshots-temp" : "wizardtest-temp", 4242);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(2f);
            NoSpawns();
            if (shots != null) yield return Pictures(shots);
            else
            {
                Time.captureDeltaTime = Dt;
                GoblinBandTests.Arena(gm.World);
                centre = GoblinBandTests.At(0, 0);
                gm.SetDevMode(false);
                yield return Looks();
                yield return Ball();
                yield return Dodge();
                yield return Shields();
                yield return Fuse();
                yield return Copy();
            }
            gm.ExitToTitle();
            yield return null;
            SaveSystem.Delete(info);
        }

        // ---- checks --------------------------------------------------------------------------------------------------

        Goblin Put(GoblinKind kind, float x, float z)
        {
            var g = Goblin.Spawn(kind, centre + new Vector3(x, 0f, z));
            g.transform.rotation = Quaternion.LookRotation(new Vector3(-x, 0f, -z));
            return g;
        }

        IEnumerator Clear()
        {
            for (int i = Goblin.All.Count - 1; i >= 0; i--) if (Goblin.All[i] != null) Destroy(Goblin.All[i].gameObject);
            for (int i = Bolt.All.Count - 1; i >= 0; i--) if (Bolt.All[i] != null) Destroy(Bolt.All[i].gameObject);
            Stand(centre);
            for (int i = 0; i < 80; i++) yield return null;   // also past the half second of safety and an old slowing
        }

        void Stand(Vector3 at) { gm.Player.Teleport(at); gm.Player.Health.SetCurrent(PlayerHealth.Max); }

        IEnumerator Run(float seconds, System.Func<float, Vector3> player, System.Action<float, int> look)
        {
            for (float t = 0f; t < seconds; t += Dt)
            {
                Stand(player != null ? player(t) : centre);
                yield return null;
                look?.Invoke(t, PlayerHealth.Max - gm.Player.Health.Current);
            }
        }

        static float Flat(Vector3 a, Vector3 b) { a.y = b.y = 0f; return Vector3.Distance(a, b); }

        IEnumerator Looks()
        {
            var tall = new Dictionary<GoblinKind, float>();
            foreach (var k in Kinds)
            {
                var g = Put(k, 5f, 5f);
                g.HoldPose();
                var rs = g.GetComponentsInChildren<MeshRenderer>();
                Check(rs.Length >= 5 && rs.All(r => r.sharedMaterial != null && r.GetComponent<MeshFilter>().sharedMesh != null), $"{k}: has its model ({rs.Length} parts, {rs.Sum(r => r.GetComponent<MeshFilter>().sharedMesh.vertexCount)} corners)");
                tall[k] = g.BodyHeight;
                var twin = Put(k, 6f, 6f);
                Check(twin.GetComponentInChildren<MeshFilter>().sharedMesh == g.GetComponentInChildren<MeshFilter>().sharedMesh, $"{k}: two of them share one mesh");
            }
            Check(tall.All(p => p.Key == GoblinKind.Bomber || p.Value > tall[GoblinKind.Bomber] + 0.3f), $"the TNT goblin is the smallest ({tall[GoblinKind.Bomber]:0.00} blocks)");
            Check((int)GoblinKind.Wizard == 4 && GoblinBrain.For(GoblinKind.Wizard) is WizardBrain, "the wizard is added at the end of the kinds and has its own brain");
            yield return Clear();
        }

        IEnumerator Ball()
        {
            Random.InitState(5);
            var g = Put(GoblinKind.Wizard, 4f, 0f);
            float slowFrom = -1f, slowFor = 0f, most = 0f, speed = 0f, far = 0f; int hits = 0, worst = 0; bool self = false, raised = false;
            yield return Run(14f, null, (t, lost) =>
            {
                if (lost > 0) { hits++; worst = Mathf.Max(worst, lost); if (gm.Player.Slowed && slowFrom < 0f) slowFrom = t; }
                if (gm.Player.Slowed) slowFor += Dt;
                most = Mathf.Max(most, gm.Player.SlowLeft);
                foreach (var b in Bolt.All) if (b.Kind == BoltKind.Magic) speed = b.Velocity.magnitude;
                if (t > 6f) far = Mathf.Max(far, Mathf.Abs(Flat(g.transform.position, centre) - 10f));
                self |= g.Shield; raised |= g.Casting >= 0f;
            });
            Check(far < 4f, $"wizard: backs off and keeps 6 to 14 blocks away (now {Flat(g.transform.position, centre):0.0})");
            Check(g.Balls >= 3 && g.Balls <= 4 && raised, $"wizard: lifts its staff and casts a ball now and then ({g.Balls} in 14 s)");
            Check(speed > 0f && speed < 8f, $"wizard: the ball is slow ({speed:0.0} blocks a second, a bolt does 24)");
            Check(hits >= 2 && worst == 2, $"wizard: the ball hurts little ({hits} hits of {worst} half-hearts)");
            Check(slowFrom >= 0f && most <= 1.001f && Mathf.Abs(slowFor - hits) < 0.1f * hits, $"wizard: each hit slows you for one second ({slowFor:0.00} s for {hits} hits, never more than {most:0.00} s left)");
            Check(!self, "wizard: alone, it gives itself no shield");
            yield return Clear();
        }

        IEnumerator Dodge()
        {
            Random.InitState(6);
            var g = Put(GoblinKind.Wizard, 10f, 0f);
            int hurt = 0; float z = 0f, dir = 1f;
            // Walks to and fro at walking speed, turning every 2 seconds.
            yield return Run(12f, t => { z += dir * 4.5f * Dt; if (Mathf.Abs(z) > 4.5f) dir = -Mathf.Sign(z); return centre + new Vector3(0f, 0f, z); }, (t, lost) => hurt += lost);
            Check(g.Balls >= 2 && hurt <= 2, $"wizard: a player who keeps walking dodges the ball ({g.Balls} cast, {hurt} half-hearts lost)");
            yield return Clear();
        }

        IEnumerator Shields()
        {
            Random.InitState(7);
            var front = Put(GoblinKind.Elite, 4f, 0f);
            var back = Put(GoblinKind.Crossbowman, 9f, 3f);
            var wizard = Put(GoblinKind.Wizard, 10f, -2f);
            float at = -1f; bool wrong = false;
            yield return Run(3.5f, null, (t, lost) => { if (at < 0f && front.Shield) at = t; wrong |= back.Shield || wizard.Shield; });
            Check(at > 0.5f && at < 3f && !wrong, $"shield: the goblin nearest to you gets it (after {at:0.0} s), nobody else");
            Check(front.GetComponentInChildren<ShieldBubble>() != null, "shield: you can see it");
            int before = front.Health; Vector3 was = front.transform.position;
            bool died = front.Hurt(999, Vector3.right * 30f);
            Check(!died && front.Health == before && !front.Shield, $"shield: swallows a hit of 999 and breaks (health {front.Health}/{front.MaxHealth})");
            yield return null; yield return null;
            Check(front.GetComponentInChildren<ShieldBubble>() == null && Flat(was, front.transform.position) < 0.3f, "shield: gone, and the goblin was not pushed");
            front.Hurt(5, Vector3.zero);
            Check(front.Health == before - 5, "shield: the next hit hurts again");
            float again = -1f;
            yield return Run(8f, null, (t, lost) => { if (again < 0f && front.Shield) again = t; });
            Check(again > 3f, $"shield: the next one takes a while (after {again:0.0} s more)");

            // Another goblin comes nearer: it is the one to get the next shield.
            yield return Clear();
            front = Put(GoblinKind.Warrior, 9f, 3f);
            back = Put(GoblinKind.Bomber, 9f, -3f);
            wizard = Put(GoblinKind.Wizard, 12f, 0f);
            front.enabled = back.enabled = false;    // out of the list, so put back by hand: they stand still
            Goblin.All.Add(front); Goblin.All.Add(back);
            back.transform.position = centre + new Vector3(5f, 0f, -1f);
            at = -1f;
            yield return Run(4f, null, (t, lost) => { if (at < 0f && (front.Shield || back.Shield)) at = t; });
            Check(back.Shield && !front.Shield, "shield: goes by who is nearest to you, also a TNT goblin");
            Goblin.All.Remove(front); Goblin.All.Remove(back);
            Destroy(front.gameObject); Destroy(back.gameObject);
            yield return Clear();
        }

        IEnumerator Fuse()
        {
            var g = Put(GoblinKind.Bomber, 12f, 12f);
            g.enabled = false;
            g.LightFuse(1f);
            g.GiveShield(null);
            g.Hurt(3, Vector3.up);
            Check(g.Fuse > 0f && g.Health == g.MaxHealth, "shield: hitting it does not put out a burning fuse");
            g.Hurt(3, Vector3.up);
            Check(g.Fuse < 0f, "without a shield a hit still does");
            Destroy(g.gameObject);
            yield return Clear();
        }

        IEnumerator Copy()
        {
            var g = Goblin.SpawnRemote(GoblinKind.Wizard, 778, centre + new Vector3(3f, 0f, 0f));
            g.ApplyRemote(0, g.transform.position, 0f, true, true, true, 14, -1f, 128);
            yield return null; yield return null;   // a joined game shows an attack at the moment the host drew it
            Check(g.Shield && g.Casting > 0f && g.Pose >= 128, "a joined game's copy shows the shield and the lifted staff");
            g.ApplyRemote(0.1, g.transform.position, 0f, true, false, true, 14, -1f, 0);
            Check(!g.Shield, "and the shield breaking");
            yield return Clear();
        }

        // ---- two games -------------------------------------------------------------------------------------------------

        static string WorldName => "wizmp-temp" + MultiplayerTest.Slot;   // two runs side by side: -mpslot 0 to 9
        string dir;
        string File_(string f) => Path.Combine(dir, f);
        void Mark(string f) => File.WriteAllText(File_(f), "");
        static IEnumerator Until(System.Func<bool> done, float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < end) yield return null;
        }

        IEnumerator Host()
        {
            dir = Arg("-bandrun"); Directory.CreateDirectory(dir);
            Application.targetFrameRate = 60;
            foreach (var old in SaveSystem.List()) if (old.Name == WorldName) SaveSystem.Delete(old);
            var info = SaveSystem.Create(WorldName, 4242);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(2f);
            NoSpawns();
            GoblinBandTests.Arena(gm.World);
            gm.Player.DevMode = true;
            gm.Player.Teleport(GoblinBandTests.At(25, 25));
            NetSession.Instance.Host(false);
            yield return Until(() => Net.IsHost, 10f);
            Mark("host-ready");
            PlayerState friend = null;
            yield return Until(() => (friend = NetServer.Instance?.Players.FirstOrDefault(p => p.Welcomed)) != null, 60f);
            Check(friend != null, "a friend joined");
            if (friend == null) yield break;
            yield return Until(() => File.Exists(File_("in-place")), 40f);
            // The bowman stands still in front of the wizard, so the friend can reach it.
            var bow = Goblin.Spawn(GoblinKind.Crossbowman, GoblinBandTests.At(2.2f, 0));
            bow.enabled = false; Goblin.All.Add(bow);
            var wizard = Goblin.Spawn(GoblinKind.Wizard, GoblinBandTests.At(9, 0));
            int full = bow.Health; bool shield = false, broke = false, whole = true;
            float end = Time.realtimeSinceStartup + 60f;
            while (!File.Exists(File_("client-left")) && Time.realtimeSinceStartup < end)
            {
                if (bow != null) { if (shield && !bow.Shield && !broke) { broke = true; whole = bow.Health == full; } shield |= bow.Shield; }
                yield return null;
            }
            Check(shield && broke && whole, "the friend's hit broke the shield and did no damage");
            Check(wizard != null && wizard.Balls > 0, $"the wizard cast at the friend ({wizard.Balls})");
            Goblin.All.Remove(bow);
            gm.ExitToTitle();
            yield return null;
            SaveSystem.Delete(info);
        }

        IEnumerator Client()
        {
            dir = Arg("-bandrun"); Directory.CreateDirectory(dir);
            Application.targetFrameRate = 60;
            yield return Until(() => File.Exists(File_("host-ready")), 60f);
            for (int i = 0; i < 6 && !gm.InGame; i++)
            {
                NetSession.Instance.Join("127.0.0.1");
                yield return Until(() => gm.InGame || !NetSession.Instance.Busy, 20f);
                if (!gm.InGame) yield return new WaitForSeconds(1f);
            }
            Check(gm.InGame && Net.IsClient, "joined");
            if (!gm.InGame) yield break;
            var spot = GoblinBandTests.At(0, 0);
            float hold = Time.realtimeSinceStartup + 4f;
            while (Time.realtimeSinceStartup < hold) { gm.Player.Teleport(spot); yield return null; }
            Mark("in-place");
            bool shield = false, staff = false, ball = false, broke = false; float slow = 0f, next = 0f; int health = PlayerHealth.Max;
            float end = Time.realtimeSinceStartup + 25f;
            while (Time.realtimeSinceStartup < end && !(broke && slow > 0f))
            {
                gm.Player.Teleport(spot);
                yield return null;
                var bow = Goblin.All.FirstOrDefault(g => g.Kind == GoblinKind.Crossbowman);
                staff |= Goblin.All.Any(g => g.Kind == GoblinKind.Wizard && g.Casting >= 0f);
                ball |= NetClient.Instance != null && NetClient.Instance.Bolts.Any(b => b != null && b.Kind == BoltKind.Magic);
                slow = Mathf.Max(slow, gm.Player.SlowLeft);
                health = Mathf.Min(health, gm.Player.Health.Current);
                if (bow == null) continue;
                if (shield && !bow.Shield) broke = true;
                shield |= bow.Shield;
                if (bow.Shield && Time.realtimeSinceStartup > next) { next = Time.realtimeSinceStartup + 1f; NetClient.SendAct(ActKind.HitMob, new Vector3Int(bow.NetId, 0, 0), Vector3Int.zero, false); }
            }
            Check(Goblin.All.Any(g => g.Kind == GoblinKind.Wizard), "sees the wizard as a wizard");
            Check(staff && ball, $"sees it lift its staff ({staff}) and the ball fly ({ball})");
            Check(shield && broke, $"sees the shield ({shield}) and breaks it ({broke})");
            Check(slow > 0f && slow <= 1.001f && health < PlayerHealth.Max, $"is hurt (health {health}) and slowed for {slow:0.00} s");
            gm.ExitToTitle();
            yield return new WaitForSeconds(1f);
            Mark("client-left");
        }

        // ---- pictures ----------------------------------------------------------------------------------------------------

        IEnumerator Pictures(string folder)
        {
            Directory.CreateDirectory(folder);
            gm.SetDevMode(true);
            WildlifeArena.Build(gm.World, false);
            gm.World.BeginBatch();   // bare ground, so the feet can be seen
            for (int x = -12; x <= 12; x++) for (int z = -12; z <= 12; z++) gm.World.SetBlock(WildlifeArena.X + x, WildlifeArena.Y - 1, WildlifeArena.Z + z, BlockType.Stone);
            gm.World.EndBatch();
            gm.Player.Teleport(WildlifeArena.At(-14, -14));
            yield return new WaitForSeconds(3f);
            Vector3 at = WildlifeArena.At(0, 0);
            var row = new List<Goblin>();
            for (int i = 0; i < Kinds.Length; i++) row.Add(Still(Kinds[i], at + new Vector3((i - 2) * 1.55f, 0f, 0f)));
            yield return null;
            void Shot(string n, Vector3 from, Vector3 to, float fov) => SpiderTests.Shot(folder, n, from, to, fov);
            Shot("all-front", at + new Vector3(0f, 1.3f, 7.2f), at + Vector3.up * 0.95f, 40f);
            Shot("all-back", at + new Vector3(0f, 1.7f, -7.2f), at + Vector3.up * 0.95f, 40f);
            foreach (var g in row) Destroy(g.gameObject);
            yield return null;
            foreach (var k in Kinds)
            {
                var g = Still(k, at);
                yield return null;
                Vector3 mid = at + Vector3.up * g.BodyHeight * 0.55f;
                float d = g.BodyHeight * 1.75f + (k == GoblinKind.Wizard ? 0.4f : 0f);
                Shot(k + "-front", mid + new Vector3(-0.45f, 0.18f, 1f).normalized * d, mid, 42f);
                Shot(k + "-side", mid + new Vector3(1f, 0.15f, 0.25f).normalized * d, mid, 42f);
                Shot(k + "-back", mid + new Vector3(0.5f, 0.35f, -1f).normalized * d, mid, 42f);
                Vector3 face = at + Vector3.up * g.BodyHeight * 0.80f;
                Shot(k + "-face", face + new Vector3(0.12f, 0.02f, 1f).normalized * g.BodyHeight * 0.80f, face, 42f);
                Destroy(g.gameObject);
                yield return null;
            }
            // In action: the wizard shields the elite and throws a ball.
            var elite = Goblin.Spawn(GoblinKind.Elite, at + new Vector3(-0.9f, 0f, 1.5f));
            var spear = Goblin.Spawn(GoblinKind.Warrior, at + new Vector3(1.6f, 0f, 1f));
            var wizard = Goblin.Spawn(GoblinKind.Wizard, at + new Vector3(0.5f, 0f, -1.4f));
            elite.HoldPose(true, true); spear.HoldPose(true, true, true); wizard.HoldPose(false, true, false, 0.3f);
            elite.GiveShield(null);
            yield return new WaitForSeconds(0.5f);
            Spark.Stream(wizard.transform.position + Vector3.up * 2.1f, elite.transform.position + Vector3.up);
            var ball = Bolt.Cast(at + new Vector3(1.0f, 1.4f, 0.4f), new Vector3(0.5f, 0f, 3f), 0, 0f);
            yield return new WaitForSeconds(0.25f);
            Shot("action", at + new Vector3(0.6f, 1.7f, 6f), at + new Vector3(0.2f, 1f, 0f), 45f);
            if (ball != null) Destroy(ball.gameObject);
            elite.GetComponentInChildren<ShieldBubble>().Break();
            yield return new WaitForSeconds(0.08f);
            Shot("break", at + new Vector3(0.6f, 1.7f, 6f), at + new Vector3(0.2f, 1f, 0f), 45f);
            foreach (var g in new[] { elite, spear, wizard }) Destroy(g.gameObject);
            Check(Directory.GetFiles(folder, "*.png").Length >= 24, "pictures taken");
        }

        static Goblin Still(GoblinKind kind, Vector3 at) { var g = Goblin.Spawn(kind, at); g.HoldPose(); return g; }
    }
}
