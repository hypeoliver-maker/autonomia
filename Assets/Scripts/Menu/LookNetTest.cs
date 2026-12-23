using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Two real games on this computer: "-mptest lookhost -bandrun FOLDER" and "-mptest lookclient -bandrun FOLDER" (a new folder each time; add
    /// -netsim 80,2 for a bad line). A friend joins for the first time, is safe and unseen while choosing, becomes a Brawler, blocks hits the
    /// host deals, both see each other as they look, the friend changes hair, leaves and comes back the same.
    /// </summary>
    public sealed class LookNetTest : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { if (MultiplayerTest.Mode == "lookhost" || MultiplayerTest.Mode == "lookclient") new GameObject("Look net test").AddComponent<LookNetTest>(); }

        /// <summary>The other two-game checks are about other things: a friend who joins there is a plain Survivor at once.</summary>
        public static bool PickForMe => MultiplayerTest.Mode != null && MultiplayerTest.Mode != "lookclient";

        string dir;
        int passed, failed;
        GameManager gm;
        string World => "lookmp-temp" + MultiplayerTest.Slot;
        void Mark(string f) { Debug.Log("[LookNet] -- " + f); File.WriteAllText(Path.Combine(dir, f), ""); }
        bool Has(string f) => File.Exists(Path.Combine(dir, f));
        void Check(bool ok, string label) { if (ok) passed++; else failed++; Debug.Log("[LookNet] " + (ok ? "PASS " : "FAIL ") + label); }
        static IEnumerator Until(System.Func<bool> done, float seconds) { float end = Time.realtimeSinceStartup + seconds; while (!done() && Time.realtimeSinceStartup < end) yield return null; }

        static readonly Appearance HostLook = new Appearance { Skin = 6, Eyes = 3, HairColour = 0, Hair = HairStyle.Curly, Face = Expression.Grin, Beard = FacialHair.ShortBeard };
        static readonly Appearance FriendLook = new Appearance { Female = true, Skin = 1, Eyes = 4, HairColour = 6, Hair = HairStyle.Braids, Face = Expression.Smile };
        static readonly Appearance FriendLater = new Appearance { Female = true, Skin = 1, Eyes = 4, HairColour = 9, Hair = HairStyle.Bun, Face = Expression.Smirk };
        static PlayerState Friend => NetServer.Instance?.Players.FirstOrDefault(p => p.Welcomed);

        IEnumerator Start()
        {
            var args = System.Environment.GetCommandLineArgs();
            dir = args[System.Array.IndexOf(args, "-bandrun") + 1];
            Directory.CreateDirectory(dir);
            while (GameManager.Instance == null) yield return null;
            yield return null;
            gm = GameManager.Instance;
            Application.targetFrameRate = 60;
            if (MultiplayerTest.Mode == "lookhost") yield return Host(); else yield return Client();
            Debug.Log($"[LookNet] FINISHED passed={passed} failures={failed}");
            Application.Quit(failed == 0 ? 0 : 1);
        }

        IEnumerator Host()
        {
            foreach (var old in SaveSystem.List()) if (old.Name == World) SaveSystem.Delete(old);
            var info = SaveSystem.Create(World, 4242);
            info.Data.look = HostLook.Pack(); info.Data.playerClass = (int)PlayerClass.Engineer;
            gm.OpenWorld(info);
            yield return new WaitForSeconds(1.5f);
            gm.GetComponent<GoblinSpawner>().enabled = false;
            gm.GetComponent<WildlifeSpawner>().enabled = false;
            gm.SetDevMode(false);
            NetSession.Instance.Host(false);
            yield return Until(() => Net.IsHost, 10f);
            Mark("host-ready");
            yield return Until(() => Friend != null, 60f);
            Check(Friend != null, "a friend joined");
            if (Friend == null) yield break;

            yield return Until(() => Has("held"), 20f);
            Check(Friend.Choosing && Friend.Class == PlayerClass.Survivor, "they are still choosing");
            Check(!NetServer.Instance.HitPlayer(Friend, 4, Friend.Position + Vector3.forward, 0f), "nothing can hit them meanwhile");
            Check(RemoteAvatar.All.All(a => !a.gameObject.activeInHierarchy), "and they are not to be seen");
            Mark("held-seen");
            yield return Until(() => !Friend.Choosing, 20f);
            yield return new WaitForSeconds(0.7f);
            Check(Friend.Class == PlayerClass.Brawler && Friend.LookPacked == FriendLook.Pack(), "their class and look arrive (" + Friend.Class + ")");
            Check(Friend.Skills.Level(Skill.Combat) == ClassSettings.HeadStart && Friend.Skills.Level(Skill.Mining) == new SkillSet().Level(Skill.Mining), "with the head start (Combat " + Friend.Skills.Level(Skill.Combat) + ")");
            int cap = PlayerHealth.Max + ClassSettings.BrawlerHealth;
            Check(Friend.Health == cap, "and the extra hearts (" + Friend.Health + " of " + cap + ")");
            var body = RemoteAvatar.All.FirstOrDefault();
            Check(body != null && body.gameObject.activeInHierarchy && body.Shown.Equals(FriendLook) && body.ShownClass == PlayerClass.Brawler, "the host sees them as they look");

            // The host's blows: some bounce off a Brawler, the rest take health.
            int blocked = 0, landed = 0;
            for (int i = 0; i < 30; i++)
            {
                if (NetServer.Instance.HitPlayer(Friend, 1, Friend.Position + Vector3.forward * 2f, 0f)) landed++; else blocked++;
                yield return new WaitForSeconds(0.62f);
            }
            Check(blocked > 0 && landed > blocked, $"{blocked} of 30 hits blocked, {landed} landed");
            File.WriteAllText(Path.Combine(dir, "hits.txt"), blocked + " " + landed);
            Mark("hits");

            yield return Until(() => Friend != null && Friend.LookPacked == FriendLater.Pack(), 25f);
            yield return new WaitForSeconds(0.6f);
            body = RemoteAvatar.All.FirstOrDefault();
            Check(Friend.LookPacked == FriendLater.Pack() && Friend.Class == PlayerClass.Brawler && body != null && body.Shown.Equals(FriendLater), "they change their hair, the class stays");
            Mark("hair-seen");
            yield return Until(() => Friend == null, 20f);
            var kept = gm.CurrentWorld.Data.players?.FirstOrDefault();
            Check(kept != null && kept.look == FriendLater.Pack() && kept.playerClass == (int)PlayerClass.Brawler && !kept.choosing, "gone, and saved with the world");
            Mark("gone-seen");
            yield return Until(() => Friend != null, 60f);
            yield return Until(() => Has("back"), 20f);
            Check(Friend != null && !Friend.Choosing && Friend.Class == PlayerClass.Brawler && Friend.LookPacked == FriendLater.Pack(), "back again without choosing");
            Mark("done");
            yield return Until(() => Friend == null, 15f);
            gm.ExitToTitle();
            yield return new WaitForSeconds(0.5f);
            foreach (var old in SaveSystem.List()) if (old.Name == World) SaveSystem.Delete(old);
        }

        IEnumerator Join()
        {
            for (int i = 0; i < 10 && !gm.InGame; i++)
            {
                NetSession.Instance.Join("127.0.0.1");
                yield return Until(() => gm.InGame || !NetSession.Instance.Busy, 30f);
                if (!gm.InGame) yield return new WaitForSeconds(2f);
            }
        }

        IEnumerator Client()
        {
            yield return Until(() => Has("host-ready"), 60f);
            yield return Join();
            Check(gm.InGame && Net.IsClient, "joined");
            if (!gm.InGame) yield break;
            yield return new WaitForSeconds(0.8f);
            Check(gm.Choosing && gm.Player.Frozen, "the first time: choose a character, standing still");
            Mark("held");
            yield return Until(() => Has("held-seen"), 20f);
            gm.ChooseCharacter(FriendLook, PlayerClass.Brawler);
            int cap = PlayerHealth.Max + ClassSettings.BrawlerHealth;
            Check(!gm.Choosing && gm.Local.Class == PlayerClass.Brawler && gm.Player.Health.Cap == cap && gm.Player.Health.Current == cap, $"a Brawler with {gm.Player.Health.Current} of {cap}");
            yield return Until(() => gm.Local.Skills.Level(Skill.Combat) == ClassSettings.HeadStart, 6f);
            Check(gm.Local.Skills.Level(Skill.Combat) == ClassSettings.HeadStart, "the head start comes from the host (Combat " + gm.Local.Skills.Level(Skill.Combat) + ")");
            yield return Until(() => RemoteAvatar.All.Any(a => a.Shown.Equals(HostLook)), 6f);
            var body = RemoteAvatar.All.FirstOrDefault();
            Check(body != null && body.Shown.Equals(HostLook) && body.ShownClass == PlayerClass.Engineer, "sees the host as they look");

            int blocks = 0, health = gm.Player.Health.Current, hurt = 0; float last = gm.Player.Health.LastBlock;
            float end = Time.realtimeSinceStartup + 40f;
            while (!Has("hits") && Time.realtimeSinceStartup < end)
            {
                var h = gm.Player.Health;
                if (h.LastBlock != last) { blocks++; last = h.LastBlock; }
                if (h.Current < health) hurt++;
                health = h.Current;
                if (h.Current < 6) { h.Heal(cap); health = h.Current; }
                yield return null;
            }
            yield return new WaitForSeconds(0.6f);
            var told = File.ReadAllText(Path.Combine(dir, "hits.txt")).Split(' ').Select(int.Parse).ToArray();
            if (gm.Player.Health.LastBlock != last) blocks++;
            Check(Mathf.Abs(blocks - told[0]) <= 1 && Mathf.Abs(hurt - told[1]) <= 2, $"felt {blocks} blocked and {hurt} real hits; the host counted {told[0]} and {told[1]}");

            gm.ChangeLook(FriendLater);
            yield return Until(() => Has("hair-seen"), 25f);
            gm.ExitToTitle();
            yield return Until(() => Has("gone-seen"), 25f);
            yield return new WaitForSeconds(1f);
            yield return Join();
            yield return new WaitForSeconds(0.8f);
            Check(gm.InGame && !gm.Choosing && gm.Local.Class == PlayerClass.Brawler && gm.Local.LookPacked == FriendLater.Pack() && gm.Player.Health.Cap == cap, "back as the same Brawler, straight into the game");
            Mark("back");
            yield return Until(() => Has("done"), 25f);
            gm.ExitToTitle();
            yield return new WaitForSeconds(0.5f);
        }
    }
}
