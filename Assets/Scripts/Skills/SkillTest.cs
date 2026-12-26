using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Automatic check of the skills in the running game: Autonomia.exe -batchmode -nographics -skilltest -logFile log.txt.
    /// Pictures of the held things, the Skills panel, the notification and the sneak screen (needs a window):
    /// Autonomia.exe -skillshot FOLDER. Both use a throwaway world, delete it and quit.
    /// </summary>
    public sealed class SkillTest : MonoBehaviour
    {
        static string Folder { get { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-skillshot"); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Folder != null || System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-skilltest") >= 0)
                DontDestroyOnLoad(new GameObject("SkillTest").AddComponent<SkillTest>().gameObject);
        }

        int failed;
        GameManager gm;
        void Check(bool ok, string what)
        {
            if (!ok) failed++;
            Debug.Log("[SkillTest] " + (ok ? "PASS " : "FAIL ") + what);
        }

        IEnumerator Start()
        {
            while ((gm = GameManager.Instance) == null) yield return null;
            yield return null;
            AudioListener.volume = 0f;
            var info = SaveSystem.Create("skilltest-temp", 12345);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(2f);
            gm.Player.DevMode = false;
            foreach (var s in FindObjectsByType<GoblinSpawner>(FindObjectsSortMode.None)) s.enabled = false;
            PlayerController.TestHeld = new HashSet<KeyCode>();
            if (Folder != null) yield return Pictures();
            else yield return Checks(info);
            PlayerController.TestHeld = null;
            gm.ExitToTitle();
            yield return null;
            SaveSystem.Delete(info);
            Debug.Log("[SkillTest] SKILLTEST FINISHED, " + failed + " failed");
            Application.Quit(failed == 0 ? 0 : 1);
        }

        void Heal() => gm.Player.Health.Heal(PlayerHealth.Max);

        /// <summary>A stone yard with air over it, high above everything.</summary>
        Vector3Int Yard(int half)
        {
            var o = Vector3Int.FloorToInt(gm.Player.transform.position); o.y = Mathf.Min(o.y + 25, Chunk.H - 12);
            gm.World.BeginBatch();
            for (int x = -4; x <= 4; x++) for (int z = -4; z <= half; z++)
            {
                gm.World.SetBlock(o.x + x, o.y - 1, o.z + z, BlockType.Stone);
                for (int y = 0; y < 6; y++) gm.World.SetBlock(o.x + x, o.y + y, o.z + z, BlockType.Air);
            }
            gm.World.EndBatch();
            return o;
        }

        IEnumerator Checks(WorldInfo info)
        {
            var skills = gm.Local.Skills;
            var drops = new List<ItemStack>();

            // ---- the curve ----
            bool all0 = true; for (int i = 0; i < SkillSet.Count; i++) all0 &= skills.Level((Skill)i) == 0;
            Check(SkillSet.Count == 6 && all0, "a new world starts with six skills at level 0");
            Check(Mathf.Abs(SkillSet.ExperienceFor(20) - 390f * SkillSettings.Slower) < 30f * SkillSettings.Slower && Mathf.Abs(SkillSet.ExperienceFor(100) - 20300f * SkillSettings.Slower) < 500f * SkillSettings.Slower, $"the curve is Valheim's, slowed down ({SkillSet.ExperienceFor(20):0}, {SkillSet.ExperienceFor(50):0}, {SkillSet.ExperienceFor(100):0})");
            var trial = new SkillSet();
            bool steps = true;
            for (int l = 0; l <= 100; l++) { trial.SetLevel(Skill.Mining, l); steps &= trial.Level(Skill.Mining) == l; }
            trial.Add(Skill.Mining, 1e9f);
            Check(steps && trial.Level(Skill.Mining) == 100, "every level can be reached and 100 is the end");
            Check(LevelUps.Milestone(4, 5) == 5 && LevelUps.Milestone(5, 6) == 0 && LevelUps.Milestone(3, 11) == 10 && LevelUps.Milestone(0, 4) == 0, "milestones are every fifth level");

            // ---- mining ----
            float Rate(int level, BlockType type, bool natural)
            {
                skills.SetLevel(Skill.Mining, level);
                int n = 0; const int tries = 20000;
                for (int i = 0; i < tries; i++) { drops.Clear(); drops.Add(ItemStack.Of(ItemId.Coal, 1)); Skills.Mined(type, natural, drops, 0); n += drops[0].count - 1; if (level < 100) skills.SetLevel(Skill.Mining, level); }
                return n / (float)tries;
            }
            float r0 = Rate(0, BlockType.Stone, true), r50 = Rate(50, BlockType.Stone, true), r100 = Rate(100, BlockType.Stone, true), rPlaced = Rate(100, BlockType.Stone, false), rDirt = Rate(100, BlockType.Dirt, true);
            Check(r0 == 0f && Mathf.Abs(r50 - 0.1375f) < 0.015f && Mathf.Abs(r100 - 0.275f) < 0.015f, $"double drops: {r0:P1} at 0, {r50:P1} at 50, {r100:P1} at 100");
            Check(rPlaced == 0f && rDirt == 0f, "not for placed stone, not for dirt");
            bool halves = true;
            foreach (var t in new[] { BlockType.SoftStoneHalf, BlockType.StoneHalf, BlockType.HardStoneHalf, BlockType.RoofSpike })
                halves &= Mathf.Abs(Rate(100, t, true) - 0.275f) < 0.015f && Rate(100, t, false) == 0f;
            Check(halves && Rate(100, BlockType.DirtHalf, true) == 0f && Rate(100, BlockType.GrassHalf, true) == 0f, "half stones and roof spikes count when nobody placed them, dirt and grass halves never");

            // ---- harvesting ----
            skills.SetLevel(Skill.Harvesting, 100);
            int sap = 0; for (int i = 0; i < 20000; i++) sap += Skills.Tapped(1);
            Check(Mathf.Abs(sap / 20000f - 1.5f) < 0.02f, $"rubber x{sap / 20000f:0.00} at 100");
            BlockType ripe = BlockType.Air;
            foreach (BlockType t in System.Enum.GetValues(typeof(BlockType))) if (Crops.IsCrop(t) && Crops.IsRipe(t)) { ripe = t; break; }
            int food = 0, seeds = 0, seedBase = 0;
            for (int i = 0; i < 20000; i++)
            {
                drops.Clear(); drops.Add(ItemStack.Of(ItemId.Coal, 1));
                foreach (ItemId id in System.Enum.GetValues(typeof(ItemId))) if (Crops.IsSeed((ushort)id)) { drops.Add(ItemStack.Of(id, 1)); seedBase++; break; }
                Skills.Harvested(ripe, drops, 0);
                food += drops[0].count; if (drops.Count > 1) seeds += drops[1].count;
            }
            Check(ripe != BlockType.Air && Mathf.Abs(food / 20000f - 1.5f) < 0.02f && seeds == seedBase, $"crops x{food / 20000f:0.00} at 100, seeds stay the same");

            // ---- combat ----
            skills.SetLevel(Skill.Combat, 0);
            int weak = Skills.Strike(10, true);
            float learned = skills.Export()[(int)Skill.Combat];
            skills.SetLevel(Skill.Combat, 100);
            Check(weak == 10 && Skills.Strike(10, true) == 15 && learned == SkillSettings.HitEnemy, "a hit of 10 is 15 at level 100, and hits teach combat");

            // ---- really digging ----
            var o = Yard(40);
            skills.Import(null);
            gm.Player.Teleport(o + new Vector3(0.5f, 0.01f, 0.5f));
            yield return new WaitForSeconds(1f);
            var bi = gm.Player.GetComponent<BlockInteraction>();
            gm.Inventory.Slots[0] = ItemStack.Of(ItemId.IronPickaxe, 1); gm.Inventory.Selected = 0;
            bi.enabled = false;   // no mouse button is held, so its own update would start over every frame
            gm.World.SetBlock(o.x + 1, o.y - 1, o.z + 1, BlockType.SoftStone);
            var natural = Vector3Int.zero;
            for (int y = o.y - 28; y > 4 && natural == Vector3Int.zero; y--) if (gm.World.GetBlock(o.x, y, o.z) == BlockType.SoftStone && !gm.World.HasEdit(new Vector3Int(o.x, y, o.z))) natural = new Vector3Int(o.x, y, o.z);
            float t0 = Time.time;
            while (Time.time - t0 < 12f && !bi.TestHoldBreak(new Vector3Int(o.x + 1, o.y - 1, o.z + 1))) yield return null;
            float placed = skills.Export()[(int)Skill.Mining];
            t0 = Time.time;
            while (Time.time - t0 < 12f && !bi.TestHoldBreak(natural)) yield return null;
            float dug = skills.Export()[(int)Skill.Mining];
            bi.enabled = true;
            Check(gm.World.GetBlock(o.x + 1, o.y - 1, o.z + 1) == BlockType.Air && gm.World.GetBlock(natural.x, natural.y, natural.z) == BlockType.Air, "both stones were dug");
            Check(placed == 0f && dug == SkillSettings.MineStone, $"digging placed stone teaches nothing, natural stone does ({placed} / {dug})");

            // ---- running ----
            IEnumerator Run(int level, float[] into)
            {
                skills.SetLevel(Skill.Running, level);
                gm.Player.Teleport(o + new Vector3(-1.5f, 0.01f, 0.5f)); gm.Player.transform.rotation = Quaternion.identity;
                yield return new WaitForSeconds(0.3f);
                PlayerController.TestHeld.Add(KeyCode.W); PlayerController.TestHeld.Add(KeyCode.LeftShift);
                yield return new WaitForSeconds(0.4f);
                for (int part = 0; part < 5; part++)   // the best of five short stretches: a hitch of the computer is no slow leg
                {
                    Vector3 a = gm.Player.transform.position; float ta = Time.time;
                    yield return new WaitForSeconds(0.45f);
                    Vector3 d = gm.Player.transform.position - a; d.y = 0f;
                    into[0] = Mathf.Max(into[0], d.magnitude / (Time.time - ta));
                }
                PlayerController.TestHeld.Clear();
            }
            Heal();
            Time.captureDeltaTime = 1f / 60f;   // even steps, however busy the computer is
            var slow = new float[1]; var fast = new float[1];
            yield return Run(0, slow);
            yield return new WaitForSeconds(0.6f);
            float ran = skills.Export()[(int)Skill.Running];
            yield return Run(100, fast);
            Time.captureDeltaTime = 0f;
            Check(Mathf.Abs(fast[0] / slow[0] - 1.25f) < 0.04f, $"sprint {slow[0]:0.0} m/s at 0, {fast[0]:0.0} m/s at 100");
            Check(ran > 0.3f, $"running teaches running ({ran:0.00})");

            // ---- stamina ----
            float Lasts(int level) { skills.SetLevel(Skill.Stamina, level); gm.Player.Stamina.Refill(); float t = 0f; while (t < 200f && gm.Player.Stamina.Sprint(0.02f)) t += 0.02f; return t; }
            float tired0 = Lasts(0), tired100 = Lasts(100);
            Check(Mathf.Abs(tired0 - 16.7f) < 0.5f && Mathf.Abs(tired100 - 27.8f) < 0.7f, $"a full bar is {tired0:0.0} s of sprinting at 0, {tired100:0.0} s at 100");
            int Hits(int level) { skills.SetLevel(Skill.Stamina, level); gm.Player.Stamina.Refill(); int n = 0; while (gm.Player.Stamina.TrySpend(12f)) n++; return n; }
            int hits0 = Hits(0), hits100 = Hits(100);
            Check(hits0 == 4 && hits100 == 6, $"a full bar is {hits0} sword hits at 0, {hits100} at 100");
            skills.SetLevel(Skill.Stamina, 0);
            gm.Player.Stamina.Refill(); yield return new WaitForSeconds(0.6f); skills.SetLevel(Skill.Stamina, 0);   // what the loops above used is counted by now
            gm.Player.Stamina.TrySpend(40f);
            yield return new WaitForSeconds(0.7f);
            Check(Mathf.Abs(skills.Export()[(int)Skill.Stamina] - 40f * SkillSettings.PerStamina) < 0.05f, "using stamina teaches stamina");
            Time.captureDeltaTime = 1f / 60f;   // even steps again: on a busy computer one long frame hid the first second of walking
            gm.Player.Stamina.Refill(); while (gm.Player.Stamina.Sprint(0.02f)) { }
            gm.Player.Teleport(o + new Vector3(-1.5f, 0.01f, 0.5f));
            PlayerController.TestHeld.Add(KeyCode.W); PlayerController.TestHeld.Add(KeyCode.LeftShift);
            yield return new WaitForSeconds(0.3f);
            Vector3 w0 = gm.Player.transform.position; float wt = Time.time;
            yield return new WaitForSeconds(0.6f);
            float walked = (gm.Player.transform.position - w0).magnitude / (Time.time - wt);
            Check(walked < 4.8f && walked > 2.5f && !gm.Player.Sprinting, $"out of breath you walk ({walked:0.0} m/s)");
            yield return new WaitForSeconds(2.2f);
            Check(gm.Player.Sprinting, "and sprint again after a rest");
            Time.captureDeltaTime = 0f;
            PlayerController.TestHeld.Clear();

            // ---- sneaking ----
            float Noticed(bool crouch, int level)
            {
                skills.SetLevel(Skill.Sneaking, level);
                for (float d = 34f; d > 1f; d -= 0.5f)
                {
                    var g = Goblin.Spawn(GoblinKind.Warrior, o + new Vector3(0.5f, 0.01f, 1.5f + d));
                    g.enabled = false;
                    var who = new WorldPlayer { Feet = o + new Vector3(0.5f, 0.01f, 1.5f), Eye = o + new Vector3(0.5f, 1.6f, 1.5f), Hidden = 1f - Skills.SeenFrom(skills, crouch) };
                    g.Step(gm.World, new List<WorldPlayer> { who }, 0.02f);
                    bool saw = g.Aware;
                    DestroyImmediate(g.gameObject);
                    if (saw) return d;
                }
                return 0f;
            }
            float up = Noticed(false, 0), low = Noticed(true, 0), best = Noticed(true, 100);
            Check(up > 5f && Mathf.Abs(low / up - SkillSettings.SneakSeen) < 0.08f && Mathf.Abs(best / up - SkillSettings.SneakSeenBest) < 0.08f, $"a goblin notices you at {up:0.0} m, crouched {low:0.0} m, at level 100 {best:0.0} m");
            skills.SetLevel(Skill.Sneaking, 0);
            gm.Player.Teleport(o + new Vector3(0.5f, 0.01f, 1.5f));
            var idle = Goblin.Spawn(GoblinKind.Warrior, o + new Vector3(0.5f, 0.01f, 1.5f + up * 0.88f));
            PlayerController.TestHeld.Add(KeyCode.LeftControl);
            Vector3 post = idle.transform.position;
            for (float t = Time.time; Time.time - t < 3f;) { idle.transform.position = post; yield return null; }   // it stands there and looks about
            float near = skills.Export()[(int)Skill.Sneaking];
            Check(near > 1.5f && SneakView.Shown > 0.99f && SneakView.Narrower > 4f, $"crouched near a goblin that has not seen you: the screen changes and you learn ({near:0.0})");
            PlayerController.TestHeld.Clear();
            yield return new WaitForSeconds(0.6f);
            Check(SneakView.Shown == 0f, "standing up, the screen is normal again");
            Destroy(idle.gameObject);

            // ---- the notification ----
            skills.Import(null);
            yield return null;
            int before = LevelUps.Count;
            skills.SetLevel(Skill.Mining, 4); yield return null; yield return null;
            bool quiet = LevelUps.Count == before;
            skills.SetLevel(Skill.Mining, 5); yield return null; yield return null;
            Check(quiet && LevelUps.Count == before + 1, "nothing at level 4, a notification at level 5");
            var clip = LevelUps.Bubbles(); var x = new float[clip.samples]; clip.GetData(x, 0);
            float peak = 0f; foreach (float v in x) peak = Mathf.Max(peak, Mathf.Abs(v));
            Check(clip.length > 0.5f && peak > 0.1f && peak < 1f, $"its sound is {clip.length:0.00} s, peak {peak:0.00}");

            // ---- every held thing has a shape ----
            string none = "";
            foreach (ItemId id in System.Enum.GetValues(typeof(ItemId)))
            {
                if (id == ItemId.None || (ushort)id < 256) continue;
                if (ToolView.IsSwingTool((ushort)id) || id == ItemId.Chainsaw || DrillModes.IsDrill((ushort)id)) continue;
                var bare = new ModelBuilder();
                if (HeldModels.Build(bare, (ushort)id)) continue;
                var m = HeldModels.IconMesh((ushort)id);
                if (m == null) none += " " + id; else Destroy(m);
            }
            foreach (BlockType t in System.Enum.GetValues(typeof(BlockType)))
            {
                if (t == BlockType.Air || HeldModels.IsBlockShape((ushort)t) || HeldModels.Build(new ModelBuilder(), (ushort)t)) continue;
                var m = HeldModels.IconMesh((ushort)t);
                if (m == null) none += " " + t; else Destroy(m);
            }
            Check(none == "", "everything you can hold has a shape" + (none == "" ? "" : ", but not:" + none));

            // ---- saving ----
            skills.Import(null);
            skills.SetLevel(Skill.Harvesting, 37); skills.SetLevel(Skill.Combat, 12);
            Heal();
            gm.ExitToTitle();
            yield return new WaitForSeconds(1f);
            gm.OpenWorld(info);
            before = LevelUps.Count;
            yield return new WaitForSeconds(2f);
            skills = gm.Local.Skills;
            Check(skills.Level(Skill.Harvesting) == 37 && skills.Level(Skill.Combat) == 12 && skills.Level(Skill.Mining) == 0, "the levels are there after leaving and coming back");
            Check(LevelUps.Count == before, "and coming back is no level up");
        }

        // ---- pictures ----------------------------------------------------------------------------------------------

        IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(Folder, name + ".png"));
            yield return null; yield return null;
        }

        IEnumerator Pictures()
        {
            Directory.CreateDirectory(Folder);
            GameSettings.ShowDebug = false;
            FindAnyObjectByType<DayNightCycle>().timeOfDay = 0.44f;
            FindAnyObjectByType<WeatherSystem>().Set(WeatherSystem.Kind.Clear);
            var skills = gm.Local.Skills;
            yield return new WaitForSeconds(3f);
            foreach (ushort id in new[] { (ushort)ItemId.IronSword, (ushort)ItemId.RubySword, (ushort)ItemId.FlintKnife, (ushort)BlockType.Torch, (ushort)BlockType.Stone, (ushort)ItemId.CookedChicken, (ushort)0 })
            {
                gm.Inventory.Slots[0] = id == 0 ? default : ItemStack.Of(id, 1); gm.Inventory.Selected = 0;
                yield return new WaitForSeconds(0.8f);
                yield return Shot("held-" + (id == 0 ? "hand" : ItemInfo.Name(id).Replace(" ", "")));
            }
            gm.Inventory.Slots[0] = ItemStack.Of(ItemId.IronSword, 1);
            int[] levels = { 23, 0, 31, 12, 46, 8 };
            for (int i = 0; i < levels.Length; i++) skills.SetLevel((Skill)i, levels[i]);
            yield return new WaitForSeconds(1f);
            yield return Shot("notification");
            PlayerController.TestHeld.Add(KeyCode.LeftControl);
            yield return new WaitForSeconds(25f);   // the other notifications go by
            yield return Shot("sneaking");
            PlayerController.TestHeld.Clear();
            gm.SetInventoryOpen(true);
            yield return new WaitForSeconds(0.5f);
            yield return Shot("inventory");
            SkillsPanel.Open = true;
            yield return new WaitForSeconds(0.3f);
            yield return Shot("skills");
            SkillsPanel.Open = false;
            gm.SetInventoryOpen(false);
        }
    }
}
