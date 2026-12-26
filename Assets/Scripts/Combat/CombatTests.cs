using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Built game with -combattest rules: stamina, the dash, every enemy's wind-up, food and saving.
    /// Built game with -combattest duel ENEMY [-gear 0,1] [-fights 20] [-skill 0.6]: a bot fights that enemy again and again
    /// in every gear and prints how often it wins. The bot walks up, hits when it can, and dashes away from a share (skill)
    /// -skills 100 gives it that level in every skill (else 0; nothing is learned during the test).
    /// of the blows it sees coming, with a human's reaction time. The numbers it tests are in CombatSettings.cs.
    /// </summary>
    public sealed class CombatTests : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-combattest") >= 0) new GameObject("Combat tests").AddComponent<CombatTests>();
        }

        const float Dt = 1f / 60f;
        int passed, failed;
        GameManager gm;
        VoxelWorld world;
        WildlifeSpawner spawner;
        BlockInteraction hands;
        readonly HashSet<KeyCode> held = new HashSet<KeyCode>(), down = new HashSet<KeyCode>();

        void Check(bool ok, string what)
        {
            if (ok) passed++; else failed++;
            Debug.Log((ok ? "[Combat] PASS " : "[Combat] FAIL ") + what);
        }

        static string Arg(string name, string or)
        {
            var a = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(a, name);
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : or;
        }

        IEnumerator Start()
        {
            while (GameManager.Instance == null) yield return null;
            yield return null;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            gm = GameManager.Instance;
            string part = Arg("-combattest", "rules"), enemy = Arg("duel", "spearman");
            Tune(Arg("-tune", ""));
            var info = SaveSystem.Create("combattest-temp-" + System.Diagnostics.Process.GetCurrentProcess().Id, 4242);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(2f);
            world = gm.World;
            spawner = gm.GetComponent<WildlifeSpawner>();
            hands = FindAnyObjectByType<BlockInteraction>();
            gm.GetComponent<GoblinSpawner>().enabled = false;
            gm.GetComponent<SkillTicker>().enabled = false;
            gm.GetComponent<WildlifeDirector>().enabled = false;
            WildlifeArena.Build(world, false);
            gm.SetDevMode(false);
            PlayerController.TestHeld = held;
            PlayerController.TestDown = down;
            Time.captureDeltaTime = Dt;
            gm.Player.Teleport(At(0, 0));
            for (int i = 0; i < 30; i++) yield return null;

            var run = part == "duel" ? Duels(enemy) : part == "shots" ? Shots(Arg("shots", "shots")) : Rules();
            while (true)
            {
                object step;
                try { if (!run.MoveNext()) break; step = run.Current; }
                catch (System.Exception e) { Debug.LogException(e); failed++; break; }
                yield return step;
            }
            Clear();
            if (part != "duel" && part != "shots") yield return SaveTrip(info);
            PlayerController.TestHeld = PlayerController.TestDown = null;
            Time.captureDeltaTime = 0f;
            gm.ExitToTitle();
            yield return null;
            SaveSystem.Delete(info);
            Debug.Log($"[Combat] FINISHED passed={passed} failures={failed}");
            Application.Quit(failed == 0 ? 0 : 1);
        }

        // Tries other numbers without building again: -tune "Spear.Damage=6;SpearHealth=30".
        static void Tune(string text)
        {
            foreach (var one in text.Split(new[] { ';' }, System.StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = one.Split('='); var path = kv[0].Trim().Split('.');
                object on = null; var field = typeof(CombatSettings).GetField(path[0]) ?? typeof(ArmorSettings).GetField(path[0]) ?? typeof(TitaniumSettings).GetField(path[0]) ?? typeof(PowerSuit).GetField(path[0]);
                if (path.Length > 1) { on = field.GetValue(null); field = field.FieldType.GetField(path[1]); }
                field.SetValue(on, System.Convert.ChangeType(kv[1].Trim(), field.FieldType, System.Globalization.CultureInfo.InvariantCulture));
            }
        }

        static Vector3 At(float x, float z) => WildlifeArena.At(x, z) + Vector3.up * 0.002f;
        Vector3 Me => gm.Player.transform.position;
        PlayerHealth Life => gm.Player.Health;
        PlayerStamina Wind => gm.Player.Stamina;

        void Clear()
        {
            foreach (var g in Goblin.All.ToArray()) if (g != null) DestroyImmediate(g.gameObject);
            foreach (var n in spawner.Nests.ToArray())
            {
                foreach (var a in n.Members.ToArray()) DestroyImmediate(a.gameObject);
                DestroyImmediate(n.View.gameObject);
                spawner.Nests.Remove(n);
            }
            foreach (var a in WildAnimal.All.ToArray()) if (a != null) DestroyImmediate(a.gameObject);
            foreach (var b in Bolt.All.ToArray()) if (b != null) DestroyImmediate(b.gameObject);
            DroppedItems.ClearAll();
            held.Clear(); down.Clear();
        }

        void Fresh()
        {
            for (int i = 0; i < SkillSet.Count; i++) gm.Local.Skills.SetLevel((Skill)i, int.Parse(Arg("-skills", "0")));
            gm.Player.Food.Clear();
            System.Array.Clear(gm.Local.Equip, 0, gm.Local.Equip.Length);
            Life.Respawn();
            Wind.Refill();
            gm.Player.Teleport(At(0, 0));
            gm.Player.Yaw = 0f;
        }

        // ---- pictures: -combattest shots FOLDER -----------------------------------------------------------------------

        // Every enemy through the player's own eyes: drawn back, about to strike, and the blow itself.
        IEnumerator Shots(string folder)
        {
            System.IO.Directory.CreateDirectory(folder);
            IEnumerator Take(string name)
            {
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(folder, name + ".png"));
                yield return null; yield return null;
            }
            gm.World.SetBlock(WildlifeArena.X, WildlifeArena.Y - 1, WildlifeArena.Z, BlockType.Sand);
            foreach (string kind in new[] { "spearman", "elite", "bowman", "wolves", "bear", "spider" })
            {
                Clear(); Fresh(); Give(ItemId.IronSword);
                for (int i = 0; i < 40; i++) yield return null;
                Spawn(kind, 5f);
                if (kind == "bear") foreach (var a in WildAnimal.All) a.Hurt(1);
                int got = 0;
                float full = Rule(kind).Windup;
                for (int i = 0; i < 60 * 14 && got < 3; i++)
                {
                    Life.SetCurrent(20);
                    float soon = 99f; Vector3 look = Vector3.zero, near = Vector3.zero; float best = 99f;
                    foreach (var e in Foes())
                    {
                        if (e.contact >= 0f && e.contact < soon) { soon = e.contact; look = e.aim; }
                        if ((e.at - Me).magnitude < best) { best = (e.at - Me).magnitude; near = e.aim; }
                    }
                    var at = soon < 99f ? look : near;
                    if (best < 99f)
                    {
                        Face(at);
                        var eye = Me + Vector3.up * 1.62f;
                        gm.Player.Pitch = -Mathf.Atan2(at.y - eye.y, new Vector2(at.x - eye.x, at.z - eye.z).magnitude) * Mathf.Rad2Deg;
                    }
                    if (got == 0 && soon < full * .6f || got == 1 && soon < full * .25f) yield return Take(kind + "-" + ++got);
                    else if (got == 2 && soon < .02f) { yield return null; yield return null; yield return Take(kind + "-" + ++got); }
                    else yield return null;
                }
                Check(got == 3, kind + ": pictures of the wind-up and the blow");
            }
            // Every goblin, plain and as it stands in the regular stone (iron helmet and shoulder plates).
            foreach (var kind in (GoblinKind[])System.Enum.GetValues(typeof(GoblinKind)))
                foreach (bool hard in new[] { false, true })
                {
                    Clear(); Fresh(); Give(ItemId.IronSword);
                    for (int i = 0; i < 20; i++) yield return null;
                    Goblin.TestHardened = hard;
                    var g = Goblin.Spawn(kind, At(0, 3.6f));
                    Goblin.TestHardened = null;
                    if (g == null) continue;
                    for (int i = 0; i < 14; i++)
                    {
                        Life.SetCurrent(20);
                        var eye = Me + Vector3.up * 1.62f; var at = g.transform.position + Vector3.up * 1.1f;
                        Face(at);
                        gm.Player.Pitch = -Mathf.Atan2(at.y - eye.y, new Vector2(at.x - eye.x, at.z - eye.z).magnitude) * Mathf.Rad2Deg;
                        yield return null;
                    }
                    yield return Take("look-" + kind + (hard ? "-hard" : ""));
                }
            // The HUD: hungry-free, fed, worn out.
            Clear(); Fresh();
            Give(ItemId.IronSword);
            yield return Take("hud-plain");
            gm.Player.Food.Eat((ushort)ItemId.HeartyStew); gm.Player.Food.Eat((ushort)ItemId.GardenSalad); gm.Player.Food.Eat((ushort)ItemId.HunterSandwich);
            Life.SetCurrent(31); Wind.TrySpend(60f);
            yield return Take("hud-fed");
            gm.Player.Food.Clear();
            Life.SetCurrent(9); Wind.TrySpend(Wind.Current - 3f); Wind.TrySpend(10f);
            yield return Take("hud-tired");
            var foods = new[] { ItemId.Dough, ItemId.Bread, ItemId.GardenSalad, ItemId.ChickenSoup, ItemId.HeartyStew, ItemId.FishAndGreens, ItemId.HunterSandwich };
            for (int i = 0; i < foods.Length; i++) gm.Inventory.Slots[i] = ItemStack.Of(foods[i], 1);
            yield return Take("hud-foods");
        }

        // ---- the rules -------------------------------------------------------------------------------------------------

        IEnumerator Rules()
        {
            // Stamina: 6 a second when full, 12 when empty, after one second's rest.
            Fresh();
            Check(Wind.Cap == 50f && Life.Cap == 20, "without food: 50 stamina and 10 hearts");
            Check(Mathf.Abs(PlayerStamina.RegenAt(0, 50) - 12f) < .01f && Mathf.Abs(PlayerStamina.RegenAt(50, 50) - 6f) < .01f, "it fills 12 a second when empty, 6 when nearly full");
            Check(Wind.TrySpend(50f) && !Wind.TrySpend(1f) && Time.time - Wind.TiredAt < .1f, "an empty bar refuses, and blinks");
            for (int i = 0; i < 57; i++) yield return null;
            Check(Wind.Current == 0f, "nothing comes back in the first second");
            float t0 = Time.time;
            while (Wind.Current < 49.9f && Time.time - t0 < 12f) yield return null;
            Check(Time.time - t0 > 4.5f && Time.time - t0 < 6.8f, $"empty to full takes {Time.time - t0:0.0} s after that");

            // Hits cost stamina; misses, walking and jumping do not.
            Fresh();
            Give(ItemId.IronSword);
            var g = Goblin.Spawn(GoblinKind.Elite, At(0, 2.2f));
            yield return null;
            int was = g.Health;
            Check(!hands.StrikeForTest(Me + new Vector3(3f, 1f, 0f)) && Wind.Current == 50f, "a swing at nothing is free");
            Check(hands.StrikeForTest(g.transform.position + Vector3.up) && Wind.Current == 50f - CombatSettings.AttackStamina((ushort)ItemId.IronSword) && g.Health == was - 12, $"an iron sword's hit costs {CombatSettings.AttackStamina((ushort)ItemId.IronSword)} stamina ({Wind.Current:0} left)");
            for (int i = 0; i < 40; i++) yield return null;
            Wind.TrySpend(Wind.Current - 9f);
            was = g.Health;
            Check(hands.StrikeForTest(g.transform.position + Vector3.up) && g.Health == was && Wind.Current < 10f, "too tired: no hit, and no stamina used");
            Clear(); Fresh();
            held.Add(KeyCode.W); held.Add(KeyCode.LeftShift);
            for (int i = 0; i < 90; i++) { if (i == 45) held.Add(KeyCode.Space); yield return null; }
            Check(Wind.Current < 47f && Wind.Current > 44f && Me.y > WildlifeArena.Y + .01f | (Me - At(0, 0)).magnitude > 6f, $"sprinting uses a little stamina, jumping none ({50f - Wind.Current:0.0} in 1.5 s)");
            held.Clear();
            for (int i = 0; i < 60; i++) yield return null;

            // The dodge: sword up, a direction and jump: a big step with a little jump, the way you walk.
            Give(ItemId.IronSword);
            float want = CombatSettings.DashDistance;
            foreach (var (key, dir, label) in new[] { (KeyCode.S, Vector3.back, "backwards"), (KeyCode.W, Vector3.forward, "forward"), (KeyCode.A, Vector3.left, "left"), (KeyCode.D, Vector3.right, "right") })
            {
                Fresh();
                yield return null;
                held.Add(KeyCode.Mouse1);
                yield return null;
                held.Add(key);
                down.Add(KeyCode.Space); held.Add(KeyCode.Space);
                var from = Me;
                yield return null;
                down.Clear(); held.Remove(KeyCode.Space); held.Remove(key);
                bool safe = gm.Player.Dodging && !Life.Hit(5, Me + Vector3.right, 3f) && Life.Current == 20;
                float high = 0f;
                for (int i = 0; i < 18; i++) { high = Mathf.Max(high, Me.y - from.y); yield return null; }
                held.Clear();
                float far = Vector3.Dot(Me - from, dir);
                Check(far > want - .1f && far < want + .25f && high > .03f && high < .4f && safe && Wind.Current == 50f - CombatSettings.DashStamina, $"step dodge {label}: {far:0.00} blocks, a hop of {high:0.00}, nothing hits you, {50f - Wind.Current:0} stamina");
                for (int i = 0; i < 20; i++) yield return null;
                Check(!gm.Player.Dodging && Life.Hit(5, Me + Vector3.right, 0f) && Life.Current == 15, "...and after that you can be hit again");
                for (int i = 0; i < 30; i++) yield return null;
            }
            // A blow that was already on its way when you stepped misses, however long it takes; one that began later does not.
            Fresh();
            held.Add(KeyCode.Mouse1); held.Add(KeyCode.A);
            yield return null;
            down.Add(KeyCode.Space); yield return null; down.Clear(); held.Clear();
            for (int i = 0; i < 48; i++) yield return null;
            Check(!gm.Player.Dodging && !Life.Hit(18, Me + Vector3.right, 0f, false, 1.05f) && Life.Current == 20, "0.8 s after the step, a blow that began before it still misses");
            Check(Life.Hit(5, Me + Vector3.right, 0f, false, .3f) && Life.Current == 15, "a blow that began after it hits");
            for (int i = 0; i < 40; i++) yield return null;

            // Not without stamina, a direction or a sword.
            foreach (string why in new[] { "too tired", "standing still", "an axe in hand" })
            {
                Fresh();
                Give(why == "an axe in hand" ? ItemId.FlintAxe : ItemId.IronSword);
                if (why == "too tired") Wind.TrySpend(Wind.Current - CombatSettings.DashStamina + 3f);
                float had = Wind.Current;
                held.Add(KeyCode.Mouse1); if (why != "standing still") held.Add(KeyCode.A);
                yield return null;
                down.Add(KeyCode.Space);
                yield return null;
                down.Clear();
                Check(!gm.Player.Dodging && Wind.Current >= had, why + ": no dodge");
                held.Clear();
                for (int i = 0; i < 40; i++) yield return null;
            }

            // Blocking: a quarter off every hit and a slower walk, with a sword only.
            Fresh(); Give(ItemId.IronSword);
            held.Add(KeyCode.Mouse1);
            yield return null;
            Check(gm.Player.Blocking && Life.Hit(12, Me + Vector3.forward, 0f) && Life.Current == 11, $"a raised sword takes a quarter off a blow (12 did {20 - Life.Current})");
            for (int i = 0; i < 40; i++) yield return null;
            var start = Me;
            held.Add(KeyCode.W); held.Add(KeyCode.LeftShift);
            for (int i = 0; i < 60; i++) yield return null;
            Check((Me - start).magnitude > 2.2f && (Me - start).magnitude < 3.2f && Wind.Current == 50f, $"you walk slower behind it and cannot sprint ({(Me - start).magnitude:0.0} blocks in a second)");
            held.Clear();
            Fresh(); Give(ItemId.FlintAxe);
            held.Add(KeyCode.Mouse1);
            yield return null;
            Check(!gm.Player.Blocking && Life.Hit(12, Me + Vector3.forward, 0f) && Life.Current == 8, "an axe blocks nothing");
            held.Clear();
            for (int i = 0; i < 40; i++) yield return null;

            // Lava: ten hearts are gone in three seconds.
            Fresh();
            for (int x = -2; x <= 2; x++) for (int z = -2; z <= 2; z++) for (int y = 0; y < 2; y++) world.SetBlock(WildlifeArena.X + x, WildlifeArena.Y + y, WildlifeArena.Z + z, BlockType.Lava);
            float into = Time.time;
            while (!Life.IsDead && Time.time - into < 8f) yield return null;
            Check(Life.IsDead && Time.time - into > 2.4f && Time.time - into < 3.6f, $"lava kills ten hearts in {Time.time - into:0.0} s");
            for (int again = 0; again < 3; again++)   // it has run out over the grass by now: mop up all of it
            {
                for (int x = -14; x <= 14; x++) for (int z = -14; z <= 14; z++) for (int y = 0; y < 3; y++)
                    if (world.GetBlock(WildlifeArena.X + x, WildlifeArena.Y + y, WildlifeArena.Z + z) == BlockType.Lava) world.SetBlock(WildlifeArena.X + x, WildlifeArena.Y + y, WildlifeArena.Z + z, BlockType.Air);
                for (int i = 0; i < 60; i++) yield return null;
            }
            gm.Respawn();
            Fresh();
            for (int i = 0; i < 60; i++) yield return null;

            // Hits show: a splash of bits in the right colour.
            {
                int splats = HitSplat.Shown;
                var hurtOne = Goblin.Spawn(GoblinKind.Elite, At(0, 2.2f));
                yield return null;
                hurtOne.Hurt(5, Vector3.zero);
                Check(HitSplat.Shown == splats + 1 && HitSplat.Flying > 0, "a hit goblin bleeds bits");
                Clear();
            }

            // Every enemy: nothing happens during the wind-up, then it hurts; and a dodge saves you, at the last moment or as soon as you see it.
            foreach (string kind in new[] { "spearman", "elite", "bowman", "crossbow", "wolves", "bear", "spider" })
                foreach (int way in new[] { 0, 1, 2 })
                {
                    bool dash = way > 0;
                    if (way == 2 && (kind == "wolves" || kind == "bowman" || kind == "crossbow")) continue;
                    Clear(); Fresh(); Give(ItemId.IronSword);
                    for (int i = 0; i < 40; i++) yield return null;
                    Spawn(kind, 5f);
                    float began = -1f, hurt = -1f, planned = 0f;
                    bool dodged = false;
                    int lost = 0;
                    if (kind == "bear") foreach (var a in WildAnimal.All) a.Hurt(1);
                    for (int i = 0; i < 60 * 14 && hurt < 0f; i++)
                    {
                        Vector3 look = Vector3.zero;
                        float soon = 99f;
                        foreach (var e in Foes()) { if (e.contact >= 0f && e.contact < soon) { soon = e.contact; look = e.at; } }
                        if (soon < 99f && began < 0f) { began = Time.time; planned = soon; }
                        if (soon == 99f && began >= 0f && Time.time - began > planned + .7f) { if (dash) break; began = -1f; }
                        if (dash && kind != "bowman" && kind != "crossbow" && soon < (way == 2 ? 90f : .13f) && !dodged)
                        {
                            dodged = true;
                            Face(look);
                            held.Add(KeyCode.Mouse1); held.Add(KeyCode.A);
                            yield return null;
                            down.Add(KeyCode.Space);
                            yield return null;
                            down.Clear(); held.Clear();
                            continue;
                        }
                        int before = Life.Current;
                        yield return null;
                        // A spider's leap is an attack of its own (you see it fly): wait for the bite.
                        if (!dash && kind == "spider" && Life.Current < before && before - Life.Current == CombatSettings.SpiderLeapDamage) { Life.SetCurrent(20); began = -1f; continue; }
                        if (Life.Current < before && (!dash || dodged)) { hurt = Time.time; lost = before - Life.Current; }
                        if (dodged && began >= 0f && Time.time - began > planned + .15f) break;
                    }
                    if (!dash)
                    {
                        var s = Rule(kind);
                        Check(began >= 0f && hurt > 0f && hurt - began >= s.Windup - .06f && lost == PlayerHealth.Survivable(s.Damage, 20, 20), $"{kind}: you see it coming for {hurt - began:0.00} s, then lose {lost} half-hearts");
                    }
                    else if (kind != "bowman" && kind != "crossbow") Check(dodged && hurt < 0f, $"{kind}: a step dodge {(way == 2 ? "as soon as you see it" : "at the last moment")} and it misses");
                }
            Clear();

            // Armor carries its fractions: 14 % off a hundred hits of 4 is 344, not 300 or 400.
            Fresh();
            Wear(0);
            float carry = .5f; int sum = 0;
            for (int i = 0; i < 100; i++) sum += Armor.Reduce(4, gm.Local.Equip, ref carry);
            int iron = Armor.ReductionPercent(gm.Local.Equip);
            Check(Mathf.Abs(sum - 4f * (100 - iron)) <= 1f, $"iron armor takes {iron} % off small hits too (100 hits of 4 do {sum})");

            // Food.
            Fresh();
            var food = gm.Player.Food;
            Check(food.Eat((ushort)ItemId.HeartyStew) && food.HealthBonus == 10 && Life.Cap == 30 && Life.Current == 20, "a hearty stew: five more hearts, still to be filled");
            Check(!food.Eat((ushort)ItemId.HeartyStew), "not the same again while it is fresh");
            Check(food.Eat((ushort)ItemId.GardenSalad) && food.Eat((ushort)ItemId.Bread) && !food.Eat((ushort)ItemId.Berries), "three different foods, then you are full");
            Check(Mathf.Abs(Wind.Cap - (50 + 8 + 28 + 18)) < .5f, $"they lengthen the stamina bar ({Wind.Cap:0})");
            for (int i = 0; i < 60 * 30; i++) food.Tick(1f / 60f * .5f);   // and the game's own clock does the same again
            Check(Life.Current >= 25, $"and heal ({Life.Current} after 15 s of food)");
            food.Meals[0].left = Meals.FullSeconds((ushort)ItemId.HeartyStew) * .49f;
            Check(food.HealthBonus - 5 >= 8, $"half eaten it still gives most of it ({food.HealthBonus - 5} of 10)");
            Check(food.Eat((ushort)ItemId.HeartyStew) && Meals.Share(food.Meals[0]) > .99f, "below half you can eat it again");
            food.Meals[1].left = 1f;
            Check(food.Eat((ushort)ItemId.Berries) && food.Meals[1].id == (ushort)ItemId.Berries, "or something else in place of the one that is nearly gone");
            for (int i = 0; i < 3; i++) food.Meals[i].left = .01f;
            yield return null; yield return null;
            Check(Life.Cap == 20 && Life.Current <= 20 && Life.Current > 0 && Wind.Cap == 50f, "all gone: back to ten hearts, and you never starve");
            foreach (ItemId id in System.Enum.GetValues(typeof(ItemId)))
                if (Meals.IsFood((ushort)id)) Check(Meals.Of((ushort)id).Minutes > 0 && ItemIcons.TryGet((ushort)id, out _) && !string.IsNullOrEmpty(ItemInfo.ExtraInfo((ushort)id)), $"{ItemInfo.Name((ushort)id)}: {ItemInfo.ExtraInfo((ushort)id).Replace("\n", ", ")}");
            foreach (var id in new[] { ItemId.Bread, ItemId.Dough, ItemId.GardenSalad, ItemId.ChickenSoup, ItemId.HeartyStew, ItemId.FishAndGreens, ItemId.HunterSandwich })
                Check(Recipes.All.Any(r => r.Output == (ushort)id) || Recipes.Smelting.Any(r => r.Output == (ushort)id), "can be made: " + ItemInfo.Name((ushort)id));
            Fresh();
        }

        // Eaten food, extra hearts and all, comes back when the world is opened again.
        IEnumerator SaveTrip(WorldInfo info)
        {
            Fresh();
            gm.Player.Food.Eat((ushort)ItemId.HeartyStew);
            gm.Player.Food.Eat((ushort)ItemId.Berries);
            Life.SetCurrent(27);
            float left = gm.Player.Food.Meals[0].left;
            gm.SaveNow();
            gm.ExitToTitle();
            yield return null;
            var again = SaveSystem.List().First(w => w.Folder == info.Folder);
            gm.OpenWorld(again);
            yield return null;
            Check(gm.Player.Food.Meals[0].id == (ushort)ItemId.HeartyStew && Mathf.Abs(gm.Player.Food.Meals[0].left - left) < 3f && gm.Player.Food.Meals[1].id == (ushort)ItemId.Berries && Life.Current == 27, $"food and hearts are saved ({Life.Current} half-hearts, stew for {gm.Player.Food.Meals[0].left:0} s)");
            // A save from before this update has no food in it.
            again.Data.meals = null; again.Data.health = 14; again.Data.hunger = 3;
            gm.ExitToTitle();
            yield return null;
            var old = SaveSystem.List().First(w => w.Folder == info.Folder);
            old.Data.meals = null; old.Data.health = 14; old.Data.hunger = 3;
            gm.OpenWorld(old);
            yield return null;
            Check(Life.Current == 14 && Life.Cap == 20, "an older save opens without food");
        }

        // ---- fighting ---------------------------------------------------------------------------------------------------

        struct Foe { public Vector3 at, aim; public float contact; public bool fuse; public int key; }

        IEnumerable<Foe> Foes()
        {
            foreach (var g in Goblin.All)
                if (g != null && g.Health > 0) yield return new Foe { at = g.transform.position, aim = g.transform.position + Vector3.up, contact = g.ContactIn, fuse = g.Fuse >= 0f, key = g.GetHashCode() };
            foreach (var a in WildAnimal.All)
                if (a != null && a.Health > 0 && a.Fish == null)
                    yield return new Foe { at = a.transform.position, aim = a.transform.position + (a.Spider != SpiderKind.None ? a.transform.up * .42f : Vector3.up * (a.Bear ? .9f : .6f)), contact = a.ContactIn, key = a.GetHashCode() };
        }

        static EnemyStrike Rule(string kind) => kind == "spearman" ? CombatSettings.Spear : kind == "elite" ? CombatSettings.Elite : kind == "bowman" ? CombatSettings.Bow : kind == "crossbow" ? CombatSettings.Crossbow :
            kind == "wolves" || kind == "wolf" ? CombatSettings.Wolf : kind == "polar" ? CombatSettings.PolarBear : kind == "bear" ? CombatSettings.Bear : CombatSettings.Spider;

        void Give(ItemId id) { gm.Inventory.Slots[0] = ItemStack.Of(id, 1); gm.Inventory.Selected = 0; }
        void Wear(int tier) { for (int s = 0; s < 3; s++) gm.Local.Equip[s] = ItemStack.Of(Armor.Piece(tier, (EquipSlot)s), 1); }

        void Face(Vector3 at)
        {
            var d = at - Me;
            if (d.x * d.x + d.z * d.z > .0001f) gm.Player.Yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        }

        // "deep...": the hardened goblins of tier 2 stone (the arena lies above ground, where they are the plain ones).
        void Spawn(string kind, float far)
        {
            if (kind.StartsWith("deep")) { Goblin.TestHardened = true; try { Spawn(kind.Substring(4), far); } finally { Goblin.TestHardened = null; } return; }

            GoblinBand Band(params GoblinKind[] kinds)
            {
                var b = new GoblinBand(true, At(0, far));
                for (int i = 0; i < kinds.Length; i++) { var g = Goblin.Spawn(kinds[i], At((i - (kinds.Length - 1) * .5f) * 1.6f, far)); g.Shy = false; b.Add(g); }
                return b;
            }
            WildlifeGroup Beasts(bool bear, int n, bool polar = false)
            {
                var g = new WildlifeGroup(bear, n > 1, polar) { Home = At(0, far) };
                for (int i = 0; i < n; i++) WildAnimal.Spawn(g, At((i - (n - 1) * .5f) * 2f, far));
                spawner.Adopt(g);
                return g;
            }
            void Nest(int n, int weavers, int scouts = -1)
            {
                var home = Vector3Int.FloorToInt(At(0, far) + Vector3.up * .1f);
                var nest = spawner.Found(world, new SurfaceNode(home, SpiderGrid.Floor), new Vector3Int(-9, -9, -9), n, weavers, scouts);
                foreach (var who in WorldPlayers.All()) nest.Raise(who, Time.time);
            }
            switch (kind)
            {
                case "spearman": Goblin.Spawn(GoblinKind.Warrior, At(0, far)); break;
                case "bowman": Goblin.Spawn(GoblinKind.Bowman, At(0, far)); break;
                case "crossbow": Goblin.Spawn(GoblinKind.Crossbowman, At(0, far)); break;
                case "tnt": Goblin.Spawn(GoblinKind.Bomber, At(0, far)); break;
                case "elite": Goblin.Spawn(GoblinKind.Elite, At(0, far)); break;
                case "party": Band(GoblinKind.Warrior, GoblinKind.Bowman, GoblinKind.Warrior); break;
                case "warband": Band(GoblinKind.Warrior, GoblinKind.Crossbowman, GoblinKind.Elite, GoblinKind.Warrior); break;
                case "mine": Band(GoblinKind.Warrior, GoblinKind.Bowman, GoblinKind.Bomber, GoblinKind.Warrior, GoblinKind.Crossbowman); break;   // a room of a goblin mine
                case "brute": Goblin.Spawn(GoblinKind.Brute, At(0, far)); break;
                case "wolf": Beasts(false, 1); break;
                case "wolves": Beasts(false, 3); break;
                case "bear": Beasts(true, 1); break;
                case "polar": Beasts(true, 1, true); break;
                case "spider": Nest(1, 0); break;
                case "nest": Nest(8, 1, 2); break;   // as WildlifeSpawner.TryNest makes them: 7 to 9
                default: throw new System.ArgumentException("no such enemy: " + kind);
            }
        }

        // Armor: a set of Items/Armor.cs, -1 for none, Armor.PowerTier for power armor with every upgrade at Level.
        struct Kit { public string Name; public int Armor, Level; public ItemId Weapon; public ItemId[] Food; }
        static readonly Kit[] Kits =
        {
            new Kit { Name = "nothing, flint axe",       Armor = -1, Weapon = ItemId.FlintAxe,  Food = new ItemId[0] },
            new Kit { Name = "nothing, iron sword",      Armor = -1, Weapon = ItemId.IronSword, Food = new[] { ItemId.CookedMeat } },
            new Kit { Name = "iron, iron sword",         Armor = 0,  Weapon = ItemId.IronSword, Food = new[] { ItemId.CookedMeat, ItemId.CookedFish } },
            new Kit { Name = "ruby, ruby sword",         Armor = 1,  Weapon = ItemId.RubySword, Food = new[] { ItemId.CookedMeat, ItemId.CookedFish, ItemId.CookedChicken } },
            new Kit { Name = "refined, ruby sword",      Armor = 2,  Weapon = ItemId.RubySword, Food = new[] { ItemId.CookedMeat, ItemId.CookedFish, ItemId.Bread } },
            new Kit { Name = "sapphire, ruby sword",     Armor = 3,  Weapon = ItemId.RubySword, Food = new[] { ItemId.ChickenSoup, ItemId.CookedMeat, ItemId.GardenSalad } },
            new Kit { Name = "kelvar, ruby sword",       Armor = 4,  Weapon = ItemId.RubySword, Food = new[] { ItemId.HeartyStew, ItemId.ChickenSoup, ItemId.GardenSalad } },
            new Kit { Name = "platinum, ruby sword",     Armor = 6,  Weapon = ItemId.RubySword, Food = new[] { ItemId.HeartyStew, ItemId.HunterSandwich, ItemId.FishAndGreens } },
            new Kit { Name = "iron, flint axe",          Armor = 0,  Weapon = ItemId.FlintAxe,  Food = new[] { ItemId.CookedMeat, ItemId.CookedFish } },
            new Kit { Name = "nothing, flint axe, fed",  Armor = -1, Weapon = ItemId.FlintAxe,  Food = new[] { ItemId.CookedMeat } },
            new Kit { Name = "sapphire, chainsaw",       Armor = 3,  Weapon = ItemId.Chainsaw,  Food = new[] { ItemId.ChickenSoup, ItemId.CookedMeat, ItemId.GardenSalad } },
            new Kit { Name = "kelvar, chainsaw",         Armor = 4,  Weapon = ItemId.Chainsaw,  Food = new[] { ItemId.HeartyStew, ItemId.ChickenSoup, ItemId.GardenSalad } },
            new Kit { Name = "adv kelvar, diamond sword", Armor = 5, Weapon = ItemId.DiamondSword, Food = new[] { ItemId.HeartyStew, ItemId.HunterSandwich, ItemId.FishAndGreens } },
            new Kit { Name = "power armor 0, claw 0",    Armor = Armor.PowerTier, Level = 0, Weapon = ItemId.PowerClaw, Food = new[] { ItemId.HeartyStew, ItemId.HunterSandwich, ItemId.FishAndGreens } },
            new Kit { Name = "power armor 2, claw 2",    Armor = Armor.PowerTier, Level = 2, Weapon = ItemId.PowerClaw, Food = new[] { ItemId.HeartyStew, ItemId.HunterSandwich, ItemId.FishAndGreens } },
        };

        static ItemStack Powered(ItemId id, int level)
        {
            var st = ItemStack.Of(id, 1);
            var all = PowerSuit.Upgrades((ushort)id);
            for (int i = 0; i < all.Length; i++) st.mods |= Mathf.Min(level, all[i].Max) << i * 3;
            st.ChargeWh = PowerSuit.IsPart((ushort)id) ? PowerSuit.CapacityWh(st) : ItemInfo.CapacityWh(st);
            return st;
        }

        void Equip(Kit kit)
        {
            Give(kit.Weapon);
            if (ItemInfo.IsPoweredTool((ushort)kit.Weapon)) gm.Inventory.Slots[0] = Powered(kit.Weapon, kit.Level);
            if (kit.Armor == Armor.PowerTier) for (int s = 0; s < 3; s++) gm.Local.Equip[s] = Powered((ItemId)((int)ItemId.PowerHelmet + s), kit.Level);
            else if (kit.Armor >= 0) Wear(kit.Armor);
        }

        IEnumerator Duels(string enemy)
        {
            int fights = int.Parse(Arg("-fights", "20"));
            float skill = float.Parse(Arg("-skill", "0.6"), System.Globalization.CultureInfo.InvariantCulture);
            var which = Arg("-gear", string.Join(",", Enumerable.Range(0, Kits.Length))).Split(',').Select(int.Parse).ToArray();
            foreach (int k in which)
            {
                var kit = Kits[k];
                int won = 0, dead = 0, open = 0; float time = 0f, left = 0f, dodges = 0f, hits = 0f;
                for (int f = 0; f < fights; f++)
                {
                    Clear(); Fresh();
                    Random.InitState(k * 1000 + f);
                    Equip(kit);
                    foreach (var m in kit.Food) gm.Player.Food.Eat((ushort)m);
                    Life.SetCurrent(999);
                    Wind.Refill();
                    for (int i = 0; i < 35; i++) yield return null;
                    Spawn(enemy, 9f);
                    if (enemy == "bear" || enemy == "polar") foreach (var a in WildAnimal.All.ToArray()) a.Hurt(1);
                    float t0 = Time.time, calm = Time.time;
                    var plan = new Dictionary<int, float>();      // each blow it has seen: dash when this much is left (0: it missed the sign)
                    var seen = new Dictionary<int, float>();
                    float strafe = 1f, turn = 0f; bool tired = false, fled = false;
                    while (Time.time - t0 < 90f && !Life.IsDead)
                    {
                        Foe near = default; float best = 999f; int n = 0; bool dash = false, run = false; Vector3 danger = Me;
                        foreach (var e in Foes())
                        {
                            n++;
                            float d = (e.at - Me).magnitude;
                            if (d < best) { best = d; near = e; }
                            if (e.fuse && d < 5.5f) { run = true; danger = e.at; }
                            if (e.contact < 0f || d > 4.5f) { plan.Remove(e.key); seen.Remove(e.key); continue; }
                            if (!plan.ContainsKey(e.key)) { plan[e.key] = Random.value < skill ? Random.Range(.05f, .27f) : -1f; seen[e.key] = Time.time + Random.Range(.2f, .34f); }
                            if (plan[e.key] > 0f && e.contact <= plan[e.key] && Time.time >= seen[e.key]) { dash = true; danger = e.at; plan[e.key] = -1f; }
                        }
                        if (n == 0 || n == 1 && enemy.StartsWith("wol") && WildAnimal.All.All(a => a.Group == null || a.Group.Mood == WildMood.Flee)) { fled = n > 0; break; }   // the last wolf runs
                        held.Clear(); down.Clear();
                        if (dash && CombatSettings.CanBlock((ushort)kit.Weapon))
                        {
                            Face(danger);
                            held.Add(KeyCode.Mouse1);
                            // Too tired to step: at least the sword is up.
                            if (Wind.Current >= CombatSettings.DashStamina) { down.Add(KeyCode.Space); held.Add(Random.value < .5f ? KeyCode.S : Random.value < .5f ? KeyCode.A : KeyCode.D); dodges++; }
                        }
                        else if (dash) { Face(danger); held.Add(KeyCode.S); }   // no sword: just back off
                        else if (run) { Face(Me * 2f - danger); held.Add(KeyCode.W); held.Add(KeyCode.LeftShift); }
                        else
                        {
                            Face(near.at);
                            float cost = CombatSettings.AttackStamina((ushort)kit.Weapon);
                            if (Wind.Current < cost) tired = true; else if (Wind.Current > cost * 2.5f) tired = false;
                            if (Time.time > turn) { turn = Time.time + Random.Range(.6f, 1.6f); strafe = -strafe; }
                            if (tired) held.Add(KeyCode.S);
                            else if (best > 2.6f) { held.Add(KeyCode.W); if (best > 6f) held.Add(KeyCode.LeftShift); }
                            else if (best < 1.4f) held.Add(KeyCode.S);
                            if (best > 3.5f) held.Add(strafe > 0f ? KeyCode.D : KeyCode.A);
                            // Clicks a little unevenly, as a person does.
                            if (!tired && best < 3.4f && Random.value < .12f && hands.StrikeForTest(near.aim)) hits++;
                        }
                        // At the edge of the arena everybody moves back to the middle.
                        var off = Me - At(0, 0);
                        if (Mathf.Abs(off.x) > 24f || Mathf.Abs(off.z) > 24f) { held.Remove(KeyCode.S); held.Remove(KeyCode.A); held.Remove(KeyCode.D); Face(At(0, 0)); held.Add(KeyCode.W); }
                        yield return null;
                    }
                    if (Life.IsDead) dead++;
                    else if (fled || !Foes().Any()) { won++; left += Life.Current; } else open++;
                    time += Time.time - t0;
                }
                Debug.Log($"[Duel] {enemy,-9} | {kit.Name,-22} | hearts {(20 + Meals.Health(gm.Player.Food.Meals)) / 2f,4:0.0} | won {100 * won / fights,3} % | died {100 * dead / fights,3} % | broke off {open} | {time / fights,4:0} s | left {(won > 0 ? left / won / 2f : 0f):0.0} hearts | {hits / fights:0} hits, {dodges / fights:0.0} dashes a fight");
            }
        }
    }
}
