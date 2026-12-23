using System.Collections;
using System.IO;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// "-classtest": each class in a real world (hearts, stamina, food, speed, digging, blows, blocked hits), out and in again, and a world
    /// from before there were classes. "-classtest Miner" does one class, "-classtest old" only the old world: they can run side by side.
    /// Its own worlds ("classtest-temp") are deleted again. The rules without a game: MenuTests in Assets/Editor.
    /// </summary>
    public sealed class ClassTest : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-classtest") >= 0) new GameObject("Class test").AddComponent<ClassTest>(); }

        static string Part { get { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-classtest"); return i + 1 < a.Length && !a[i + 1].StartsWith("-") ? a[i + 1] : ""; } }
        static string Name => "classtest-temp" + Part;
        int passed, failed;
        void Check(bool ok, string label) { if (ok) passed++; else failed++; Debug.Log("[ClassTest] " + (ok ? "PASS " : "FAIL ") + label); }
        static bool Near(float a, float b, float by) => Mathf.Abs(a - b) <= by;

        IEnumerator Start()
        {
            while (GameManager.Instance == null) yield return null;
            yield return null;
            var gm = GameManager.Instance;
            foreach (var old in SaveSystem.List()) if (old.Name == Name) SaveSystem.Delete(old);
            var look = new Appearance { Female = true, Skin = 5, Eyes = 3, HairColour = 6, Hair = HairStyle.Braids, Face = Expression.Smile };

            foreach (var c in Classes.All)
            {
                if (Part != "" && Part != c.ToString()) continue;
                var info = SaveSystem.Create(Name, 777, Difficulty.Hard);
                info.Data.look = look.Pack(); info.Data.playerClass = (int)c;
                gm.OpenWorld(info);
                yield return new WaitForSeconds(1.5f);
                gm.GetComponent<GoblinSpawner>().enabled = false;
                gm.GetComponent<WildlifeSpawner>().enabled = false;
                var me = gm.Player; var hp = me.Health;
                gm.SetDevMode(false);

                Check(gm.Local.Class == c && gm.Local.Appearance.Equals(look), c + ": enters with the class and look picked");
                int cap = PlayerHealth.Max + Classes.Health(c);
                Check(hp.Cap == cap && hp.Current == cap, $"{c}: starts with all {cap / 2f} hearts ({hp.Current})");
                float want = CombatSettings.BaseStamina * (c == PlayerClass.Miner ? ClassSettings.MinerStamina : 1f);
                Check(Near(me.Stamina.Cap, want, 0.01f) && Near(me.Stamina.Current, want, 0.01f), $"{c}: stamina {me.Stamina.Current:0} of {me.Stamina.Cap:0}");
                var head = Classes.Info(c).HeadStart;
                bool skills = true;
                for (int s = 0; s < SkillSet.Count; s++) skills &= gm.Local.Skills.Level((Skill)s) == (head == (Skill)s ? ClassSettings.HeadStart : new SkillSet().Level((Skill)s));
                Check(skills, c + ": the head start and nothing else" + (head != null ? " (" + head + " " + gm.Local.Skills.Level(head.Value) + ")" : ""));

                // Stamina comes back slower for a Miner.
                me.Stamina.TrySpend(20f);
                yield return new WaitForSeconds(CombatSettings.RegenDelay + 0.1f);
                float from = me.Stamina.Current, t0 = Time.time, rate = PlayerStamina.RegenAt(from, me.Stamina.Cap);
                yield return new WaitForSeconds(0.8f);
                float got = (me.Stamina.Current - from) / (Time.time - t0) / rate, slow = c == PlayerClass.Miner ? ClassSettings.MinerRecovery : 1f;
                Check(Near(got, slow, 0.13f), $"{c}: stamina comes back at {got:0.00} of the usual speed (meant {slow:0.00})");

                // Food runs out sooner for a Brawler.
                me.Food.Clear(); me.Food.Eat((ushort)ItemId.Bread);
                float left = me.Food.Meals[0].left;
                me.Food.Tick(10f);
                float used = (left - me.Food.Meals[0].left) / 10f;
                Check(left > 0f && Near(used, c == PlayerClass.Brawler ? ClassSettings.BrawlerHunger : 1f, 0.01f), $"{c}: ten seconds cost {used * 10f:0.0} seconds of food");
                Check(hp.Cap > cap, c + ": food adds hearts on top (" + hp.Cap / 2f + ")");
                me.Food.Clear();

                gm.Local.Skills.SetLevel(Skill.Combat, 0);
                int blow = Skills.Strike(100, true);
                Check(blow == Mathf.RoundToInt(100 * Classes.Damage(c)), c + ": a blow of 100 does " + blow);
                Check(Near(Classes.DigSpeed(BlockType.Stone), c == PlayerClass.Miner ? ClassSettings.DigSpeed : 1f, 0.001f) && Classes.DigSpeed(BlockType.Dirt) == 1f, c + ": digs stone " + Classes.DigSpeed(BlockType.Stone) + " times as fast, earth as always");
                Check(Classes.NightEyes == (c == PlayerClass.Miner) && Near(Classes.RunSpeed, c == PlayerClass.Brawler ? ClassSettings.BrawlerRun : 1f, 0.001f), $"{c}: night eyes {Classes.NightEyes}, run speed {Classes.RunSpeed}");

                // Hits: how many bounce off. 'force' would be the host's word, so not here; the half second between hits is waited out.
                int blocked = 0, hits = c == PlayerClass.Brawler ? 50 : 24;
                Time.timeScale = 20f;
                for (int i = 0; i < hits; i++)
                {
                    hp.Respawn();
                    yield return new WaitForSeconds(0.6f);
                    float before = hp.LastBlock;
                    bool landed = hp.Hit(1, me.transform.position + Vector3.forward, 0f);
                    if (hp.LastBlock != before) { blocked++; if (landed || hp.Current != hp.Cap) Check(false, c + ": a blocked hit still hurt"); }
                }
                Time.timeScale = 1f;
                Check(c == PlayerClass.Brawler ? blocked > 0 && blocked < hits / 2 : blocked == 0, $"{c}: {blocked} of {hits} hits blocked");

                // Out and in again.
                hp.Respawn();
                gm.Local.Skills.SetLevel(Skill.Harvesting, 12);
                gm.ExitToTitle();
                yield return new WaitForSeconds(0.5f);
                var back = SaveSystem.List().Find(w => w.Name == Name);
                Check(back != null && Difficulties.Of(back.Data) == Difficulty.Hard && Classes.From(back.Data.playerClass) == c, c + ": the save has the class and the difficulty");
                gm.OpenWorld(back);
                yield return new WaitForSeconds(0.8f);
                Check(gm.Local.Class == c && gm.Local.Appearance.Equals(look) && gm.Player.Health.Cap == cap && gm.Player.Health.Current == cap && gm.Local.Skills.Level(Skill.Harvesting) == 12, $"{c}: the same after loading ({gm.Player.Health.Current} of {cap})");
                gm.ChangeLook(Appearance.Default);
                gm.ExitToTitle();
                yield return new WaitForSeconds(0.3f);
                back = SaveSystem.List().Find(w => w.Name == Name);
                Check(back.Data.look == Appearance.Default.Pack() && Classes.From(back.Data.playerClass) == c, c + ": another look is saved, the class stays");
                SaveSystem.Delete(back);
            }

            if (Part != "" && Part != "old") { Finish(); yield break; }
            // A world from before: the new lines are not in its file at all.
            var aged = SaveSystem.Create(Name, 777);
            string file = Path.Combine(SaveSystem.Root, aged.Folder);
            foreach (var f in Directory.GetFiles(file))
            {
                string text = File.ReadAllText(f);
                foreach (var word in new[] { "look", "playerClass", "choosing", "difficulty" }) text = System.Text.RegularExpressions.Regex.Replace(text, "\"" + word + "\":[^,}]*,?", "");
                File.WriteAllText(f, text);
            }
            var before2 = SaveSystem.List().Find(w => w.Name == Name);
            Check(before2 != null && Difficulties.Of(before2.Data) == Difficulty.Normal, "an old world is Normal");
            gm.OpenWorld(before2);
            yield return new WaitForSeconds(1f);
            Check(gm.InGame && !gm.Choosing && gm.Local.Class == PlayerClass.Survivor && gm.Player.Health.Cap == PlayerHealth.Max && gm.Local.Appearance.Equals(Appearance.FromId(gm.Local.Id)), "an old world opens as a Survivor with a look of its own");
            gm.ExitToTitle();
            yield return new WaitForSeconds(0.3f);
            Finish();
        }

        void Finish()
        {
            foreach (var old in SaveSystem.List()) if (old.Name == Name) SaveSystem.Delete(old);
            Debug.Log($"[ClassTest] FINISHED passed={passed} failures={failed}");
            Application.Quit(failed == 0 ? 0 : 1);
        }
    }
}
