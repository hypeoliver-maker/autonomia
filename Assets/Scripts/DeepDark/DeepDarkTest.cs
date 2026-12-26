using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// "-darktest FOLDER -darkpart NAME": the deep dark update in the running game, always muted. The parts run side by side:
    /// "scare" (the dark and the Stalker), "life" (the jungle, the glowback and the rotjaws), "suit" (power armor, claw, what research locks), "moon"
    /// (air, meteors, guards). "light" measures how dark it is and "shots" takes pictures (both need a graphics card), "panels" pictures of the new
    /// screens (needs a window). "-mptest darkhost -darkrun FOLDER" and "-mptest darkclient -darkrun FOLDER": two games.
    /// What needs no running game: Assets/Editor/DeepDarkTests.cs.
    /// </summary>
    public sealed class DeepDarkTest : MonoBehaviour
    {
        static string folder;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var args = System.Environment.GetCommandLineArgs();
            bool net = MultiplayerTest.Mode == "darkhost" || MultiplayerTest.Mode == "darkclient";
            int at = System.Array.IndexOf(args, net ? "-darkrun" : "-darktest");
            if (at < 0 || at + 1 >= args.Length) return;
            folder = args[at + 1];
            Directory.CreateDirectory(folder);
            new GameObject("Deep dark test").AddComponent<DeepDarkTest>();
        }

        GameManager gm;
        VoxelWorld world;
        BlockInteraction hands;
        int passed, failed;
        readonly HashSet<KeyCode> held = new HashSet<KeyCode>(), down = new HashSet<KeyCode>();

        void Check(bool ok, string label)
        {
            if (ok) passed++; else failed++;
            Debug.Log("[Dark] " + (ok ? "PASS " : "FAIL ") + label);
        }

        static IEnumerator Until(System.Func<bool> done, float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < end) yield return null;
        }

        // A hall cut into the hard stone, 31 x 51 and six high.
        const int X = 5000, Y = 80, Z = 5000, HalfX = 15, HalfZ = 25;
        static Vector3 At(float x, float z) => new Vector3(X + x + .5f, Y, Z + z + .5f);
        Vector3 Me => gm.Player.transform.position;
        int Life => gm.Player.Health.Current;
        BlockType Block(Vector3Int c) => world.GetBlock(c.x, c.y, c.z);

        void Hall()
        {
            world.BeginBatch();
            for (int x = -HalfX - 2; x <= HalfX + 2; x++) for (int z = -HalfZ - 2; z <= HalfZ + 2; z++) for (int y = -3; y <= 8; y++)
            {
                bool room = Mathf.Abs(x) <= HalfX && Mathf.Abs(z) <= HalfZ && y >= 0 && y < 6;
                world.SetBlock(X + x, Y + y, Z + z, room ? BlockType.Air : BlockType.HardStone);
            }
            for (int x = -11; x <= 11; x += 22) for (int z = -18; z <= 18; z += 9) for (int y = 0; y < 6; y++) world.SetBlock(X + x, Y + y, Z + z, BlockType.HardStone);   // pillars
            for (int y = 0; y < 6; y++) { world.SetBlock(X, Y + y, Z - 13, BlockType.HardStone); world.SetBlock(X, Y + y, Z - 20, BlockType.HardStone); }
            world.EndBatch();
        }

        void Stand(Vector3 at, Vector3 lookAt) { gm.Player.Teleport(at + Vector3.up * .02f); Look(lookAt); }

        void Look(Vector3 lookAt)
        {
            var d = lookAt - (Me + Vector3.up * 1.62f);
            gm.Player.Yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            gm.Player.Pitch = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
        }

        T Off<T>() where T : MonoBehaviour { var c = gm.GetComponent<T>(); if (c != null) c.enabled = false; return c; }

        void Quiet()
        {
            Off<GoblinSpawner>(); Off<WildlifeDirector>(); Off<WildlifeSpawner>(); Off<NatureManager>(); Off<AnimalSpawner>(); Off<GolemSpawner>(); Off<LavaFrogs>(); Off<Blindhorns>();
            Off<Stalkers>(); Off<JungleLife>(); Off<MoonDanger>();
        }

        void Fresh() { gm.Player.Health.Respawn(); gm.Player.Stamina.Refill(); gm.Player.Food.Clear(); held.Clear(); down.Clear(); }
        static void Empty() { foreach (var m in DeepMob.All.ToArray()) if (m != null) DestroyImmediate(m.gameObject); }
        void Give(int slot, ItemStack st) { gm.Inventory.Slots[slot] = st; gm.Inventory.Selected = slot; }

        IEnumerator Start()
        {
            AudioListener.volume = 0f;
            while (GameManager.Instance == null) yield return null;
            yield return null;
            AudioListener.volume = 0f;
            gm = GameManager.Instance;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
            var args = System.Environment.GetCommandLineArgs();
            int at = System.Array.IndexOf(args, "-darkpart");
            string part = at >= 0 && at + 1 < args.Length ? args[at + 1] : "scare";
            var run = MultiplayerTest.Mode == "darkhost" ? Host() : MultiplayerTest.Mode == "darkclient" ? Client() : Alone(part);
            // One step deeper than Unity goes by itself, so a crash inside a part still ends the run.
            var stack = new Stack<IEnumerator>(); stack.Push(run);
            while (stack.Count > 0)
            {
                bool more;
                try { more = stack.Peek().MoveNext(); }
                catch (System.Exception e) { Debug.LogException(e); failed++; break; }
                if (!more) { stack.Pop(); continue; }
                if (stack.Peek().Current is IEnumerator inner) stack.Push(inner); else yield return stack.Peek().Current;
            }
            PlayerController.TestHeld = PlayerController.TestDown = null;
            Debug.Log($"[Dark] FINISHED passed={passed} failures={failed}");
            Application.Quit(failed == 0 ? 0 : 1);
        }

        IEnumerator Alone(string part)
        {
            var info = SaveSystem.Create("darktest-temp" + part + System.Diagnostics.Process.GetCurrentProcess().Id, 12345);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(2f);
            AudioListener.volume = 0f;
            world = gm.World; hands = FindAnyObjectByType<BlockInteraction>();
            Quiet();
            gm.SetDevMode(true);
            gm.Player.Teleport(At(0, 12));
            yield return Until(() => world.IsLoaded(X / Chunk.S, Z / Chunk.S), 20f);
            Hall();
            gm.Player.Teleport(At(0, 12));
            yield return new WaitForSeconds(1.5f);
            gm.SetDevMode(false);
            PlayerController.TestHeld = held; PlayerController.TestDown = down;
            Fresh();
            if (part == "scare") yield return ScarePart();
            else if (part == "life") yield return LifePart();
            else if (part == "suit") yield return SuitPart();
            else if (part == "moon") yield return MoonPart();
            else if (part == "light") yield return LightPart();
            else if (part == "shots") yield return Pictures();
            else if (part == "panels") yield return Panels();
            else Check(false, "no part called " + part);
            Time.timeScale = 1f; Time.captureDeltaTime = 0f;
            gm.ExitToTitle();
            yield return null; yield return null;
            Check(DeepMob.All.Count == 0, "nothing is left behind after leaving");
            SaveSystem.Delete(info);
        }

        // ---- the dark and the Stalker --------------------------------------------------------------------------------------------------

        IEnumerator ScarePart()
        {
            Stand(At(0, 18), At(0, 0)); yield return new WaitForSeconds(1f);
            yield return Until(() => LightSystem.Dark > .95f, 5f);
            Check(LightSystem.Dark > .95f && DeepPlace.Below(world, Me) > 20f, $"the hard stone is dark ({LightSystem.Dark:0.00}, {DeepPlace.Below(world, Me):0} blocks down)");
            var dir = gm.GetComponent<Stalkers>();

            // It watches from the edge of the view, and is gone when you look.
            int seen = 0, ok = 0, gone = 0;
            for (int i = 0; i < 6; i++)
            {
                Fresh(); Stand(At(0, 18), At(0, 0)); yield return null;
                var s = dir.Force(StalkMood.Watch); if (s == null) continue;
                seen++;
                float far = (s.transform.position - Me).magnitude, angle = Vector3.Angle(gm.Player.CameraPivot.forward, s.transform.position + Vector3.up * 1.9f - gm.Player.CameraPivot.position);
                if (far > 9f && far < 24f && angle < 50f) ok++;
                yield return new WaitForSeconds(.4f);
                if (s == null) continue;
                Look(s.transform.position + Vector3.up * 1.9f);
                yield return Until(() => s == null, 2f);
                if (s == null) gone++;
            }
            Check(seen >= 5 && ok == seen, $"it stands at the edge of what you see ({ok} of {seen})");
            Check(gone == seen && Life == 20, $"look at it and it is gone ({gone} of {seen}), and it has done nothing");
            var w = dir.Force(StalkMood.Watch); float started = Time.time;
            yield return Until(() => w == null, 20f);
            Check(w == null && Time.time - started > 5f, $"left alone it goes by itself, after {Time.time - started:0} s");

            // Right behind you.
            Fresh(); Stand(At(0, 18), At(0, 0)); yield return null;
            var b = dir.Force(StalkMood.Behind); bool jumped = false;
            Check(b != null && (b.transform.position - Me).magnitude < 5.5f && Vector3.Dot(b.transform.position - Me, gm.Player.transform.forward) < 0f, "it can stand right behind you");
            yield return new WaitForSeconds(.8f);
            if (b != null) Look(b.transform.position + Vector3.up * 2f);
            started = Time.time;
            while (b != null && Time.time - started < 3f) { jumped |= b.Mood == StalkMood.Scare && DeepHud.Scaring; yield return null; }
            Check(jumped && b == null && Life == 20, "turn round: a scare, no harm, and it is gone");

            // The hunt.
            Fresh(); Stand(At(0, 18), At(0, 0)); yield return null;
            var h = dir.Force(StalkMood.Hunt); started = Time.time; float hit = -1f, wind = -1f;
            while (h != null && Time.time - started < 14f && hit < 0f) { if (wind < 0f && h.Mood == StalkMood.Windup) wind = Time.time; if (Life < 20) hit = Time.time; yield return null; }
            Check(hit > 0f && 20 - Life == PlayerHealth.Survivable(DeepSettings.StalkerDamage, 20, 20), $"it hunts and hits for {20 - Life} half hearts after {hit - started:0.0} s");
            Check(wind > 0f && hit - wind >= Stalker.WindupTime - .05f, $"you see the blow coming for {hit - wind:0.00} s");
            Check(Life > 0, "one blow does not kill a healthy player");
            // Fight it: a sword of tier 2, step by step.
            int blows = 0; ushort sword = (ushort)ItemId.DiamondSword; Give(0, ItemStack.Of((ItemId)sword));
            int each = Mathf.Max(1, Combat.WeaponDamage(sword));
            while (h != null && h.Mood != StalkMood.Flee && blows < 60) { Fresh(); h.Hurt(each, Me); blows++; yield return null; }
            Check(h != null && h.Health > 0 && h.Mood == StalkMood.Flee, $"hurt enough it runs ({blows} blows with a diamond sword, {h?.Health} left)");
            yield return Until(() => h == null, 10f);
            Check(h == null, "and is gone in the dark");
            Check(dir.SeenBy(null) == 1, "it will come again, without starting all over");

            // A glowback keeps it away.
            Fresh(); gm.SetDevMode(false); Stand(At(0, 18), At(0, 0)); yield return null;
            var glow = Glowback.Spawn(At(1.5f, 17f), 1f); yield return new WaitForSeconds(.5f);
            h = Stalker.Spawn(At(0, -8)); h.Begin(StalkMood.Hunt); bool lurked = false; float nearest = 99f; started = Time.time;
            while (h != null && Time.time - started < 12f)
            {
                if (glow != null) glow.transform.position = new Vector3(glow.transform.position.x, glow.transform.position.y, Mathf.Clamp(glow.transform.position.z, Z + 15f, Z + 20f));
                lurked |= h.Mood == StalkMood.Lurk; nearest = Mathf.Min(nearest, (h.transform.position - Me).magnitude); yield return null;
            }
            Check(lurked && Life == 20 && nearest > 5f, $"beside a glowback you are safe: it came no nearer than {nearest:0.0} blocks");
            Empty();

            // What it leaves.
            int eyes = 0;
            for (int i = 0; i < 40; i++) { DroppedItems.ClearAll(); var d = Stalker.Spawn(At(0, 5)); yield return null; d.Hurt(9999, Me); yield return null; var near = new List<(int id, ItemStack stack, Vector3 pos)>(); DroppedItems.Near(At(0, 5), 20f, near); if (near.Any(n => n.stack.id == (ushort)ItemId.StalkerEye)) eyes++; }
            Check(eyes > 4 && eyes < 26, $"killed it sometimes leaves an eye: {eyes} of 40");
            DroppedItems.ClearAll();

            // The whole story by itself, hurried: only seen at first, then it means it.
            Fresh(); Stand(At(0, 18), At(0, 0));
            Stalkers.Hurry = 40f; dir.enabled = true; started = Time.time;
            int most = 0; bool hunted = false, early = false; int lifeBefore = 20;
            while (Time.time - started < 45f && !hunted)
            {
                foreach (var m in DeepMob.All) if (m is Stalker s)
                {
                    if (s.Mood == StalkMood.Hunt) { hunted = true; early = dir.SeenBy(null) < DeepSettings.StalkerSightings; }
                    else if (s.Mood == StalkMood.Watch && s.Since > .5f) Look(s.transform.position + Vector3.up * 1.9f);
                }
                most = Mathf.Max(most, dir.SeenBy(null)); if (!hunted) lifeBefore = Mathf.Min(lifeBefore, Life);
                yield return null;
            }
            Check(hunted && !early && most == DeepSettings.StalkerSightings && lifeBefore == 20, $"left to itself it shows itself {most} times before it hunts ({Time.time - started:0} s, hurried)");
            Stalkers.Hurry = 1f; dir.enabled = false; Empty();

            // Nothing in the regular stone.
            gm.SetDevMode(true); Stand(At(0, 18) + Vector3.up * 160f, At(0, 0)); dir.enabled = true; gm.SetDevMode(false); Stalkers.Hurry = 60f;
            yield return new WaitForSeconds(5f);
            Check(!DeepMob.All.Any(m => m is Stalker), "higher up it never comes"); Stalkers.Hurry = 1f; dir.enabled = false;
        }

        // ---- the jungle ------------------------------------------------------------------------------------------------------------------

        IEnumerator LifePart()
        {
            // The glowback, in the hall: it grows beside uranium and nowhere else.
            Stand(At(0, 18), At(0, 0)); float keep = DeepSettings.GrowSeconds; DeepSettings.GrowSeconds = 20f;
            var a = Glowback.Spawn(At(-8, -8), .1f); var b = Glowback.Spawn(At(12, 12), .1f);
            for (int k = 0; k < 4; k++) world.SetBlock(X - 9 + k, Y, Z - 12, BlockType.UraniumOre);
            float dim = a.Radius; yield return new WaitForSeconds(7f);
            Check(a.Grown > .3f && b.Grown < .11f && a.Radius > dim + 1.5f, $"a glowback grows beside uranium ({a.Grown:0.00}) and not without ({b.Grown:0.00}); its light reaches {dim:0.0}, then {a.Radius:0.0} blocks");
            DeepSettings.GrowSeconds = keep;
            var from = a.transform.position; a.Hurt(2, from + Vector3.back); yield return new WaitForSeconds(2f);
            Check((a.transform.position - from).magnitude > 3f && Life == 20, $"hit, it runs {(a.transform.position - from).magnitude:0.0} blocks and does nothing back");
            yield return Until(() => LightSystem.Dark > .95f, 5f);
            Empty();

            // Rotjaws.
            Fresh(); Stand(At(0, 18), At(0, 0)); yield return null;
            var pack = new List<Rotjaw>(); for (int i = 0; i < 3; i++) { var r = Rotjaw.Spawn(At(-2 + i * 2, 5)); r.Pack = pack; pack.Add(r); }
            float started = Time.time, hit = -1f; bool leapt = false; int low = 20;
            while (Time.time - started < 15f && hit < 0f) { leapt |= pack.Any(r => r != null && r.Now == Rotjaw.Doing.Leap); if (Life < 20) { hit = Time.time; low = Life; } yield return null; }
            Check(leapt && hit > 0f && 20 - low == DeepSettings.RotjawDamage, $"a pack of rotjaws finds you, crouches, leaps and bites for {20 - low} half hearts after {hit - started:0.0} s");
            Fresh(); gm.SetDevMode(true);
            int blows = Mathf.CeilToInt(DeepSettings.RotjawHealth / (float)Combat.WeaponDamage((ushort)ItemId.DiamondSword));
            foreach (var r in pack) if (r != null) r.Hurt(9999, Me); yield return null;
            Check(!DeepMob.All.Any(m => m is Rotjaw) && blows >= 2 && blows <= 5, $"they can be killed ({blows} blows with a diamond sword each)");
            // It leaves the glowbacks alone.
            var g = Glowback.Spawn(At(0, -5), .5f); var hunter = Rotjaw.Spawn(At(2, -5)); int whole = g.Health; Stand(At(0, 22), At(0, 0));
            yield return new WaitForSeconds(4f);
            Check(g != null && g.Health == whole, "they do not hunt the glowbacks"); Empty();

            // A real jungle.
            var plan = world.Generator.Jungles.Nearest(X, Z);
            Check(plan != null, "there is a jungle"); if (plan == null) yield break;
            var life = gm.GetComponent<JungleLife>(); life.enabled = true;
            var stand = plan.Stand(plan.X, plan.Z - 18) ?? new Vector3Int(plan.X, plan.Y + 3, plan.Z - 10);
            gm.Player.Teleport(new Vector3(stand.x + .5f, stand.y + .1f, stand.z + .5f));
            yield return Until(() => world.IsLoaded((plan.X + 40) / Chunk.S, plan.Z / Chunk.S) && world.IsLoaded((plan.X - 40) / Chunk.S, plan.Z / Chunk.S) && DeepMob.All.Count(m => m is Glowback) >= 4, 30f);
            yield return new WaitForSeconds(3f);
            int glow = DeepMob.All.Count(m => m is Glowback), jaws = DeepMob.All.Count(m => m is Rotjaw);
            Check(glow >= DeepSettings.GlowbacksPerJungle - 2 && glow <= DeepSettings.GlowbacksPerJungle && jaws >= 2, $"in the jungle live {glow} glowbacks and {jaws} rotjaws");
            Check(DeepMob.All.All(m => m.transform.position.y > plan.Y - 8 && m.transform.position.y < plan.Y + plan.High), "all of them stand in it");
            // Do they stay sane for a while?
            Time.timeScale = 3f; var was = DeepMob.All.ToDictionary(m => m, m => m.transform.position); yield return new WaitForSeconds(30f); Time.timeScale = 1f;
            int walked = was.Count(p => p.Key != null && (p.Key.transform.position - p.Value).magnitude > 1f), fell = DeepMob.All.Count(m => m.transform.position.y < 4f || m.transform.position.y < plan.Y - 14);
            int inRock = DeepMob.All.Count(m => { var c = Vector3Int.FloorToInt(m.transform.position + Vector3.up * .6f); return BlockInfo.IsSolid(Block(c)); });
            Check(walked >= 3 && fell == 0 && inRock == 0, $"after half a minute {walked} have walked, {fell} have fallen out, {inRock} are in the rock");
            // One gone does not come back at once.
            var one = DeepMob.All.OfType<Glowback>().First(); var home = one.Home; one.Hurt(9999, Me); yield return new WaitForSeconds(3f);
            Check(!DeepMob.All.OfType<Glowback>().Any(x => (x.Home - home).magnitude < 1f), "one that was killed stays away for a while");
            // The crates of the ruin.
            var crate = plan.Crates[0]; var box = Machines.Instance.Get(crate);
            Check(box != null && box.Slots.Count(s => !s.IsEmpty) >= 3, "the ruin's crates hold treasure: " + (box == null ? "none" : string.Join(", ", box.Slots.Where(s => !s.IsEmpty).Select(s => s.count + " " + ItemInfo.Name(s.id)))));
            gm.SetDevMode(true); gm.Player.Teleport(At(0, 12) + Vector3.up * 400f); yield return new WaitForSeconds(4f);
            Check(DeepMob.All.Count == 0, "far away they are put away");
        }

        // ---- power armor, claw, research -------------------------------------------------------------------------------------------------

        void Wear(int full, params (Upgrade kind, int level)[] ups)
        {
            var eq = gm.Local.Equip;
            for (int i = 0; i < 3; i++)
            {
                eq[i] = ItemStack.Of((ItemId)((int)ItemId.PowerHelmet + i));
                var all = PowerSuit.Upgrades(eq[i].id);
                foreach (var u in ups) for (int k = 0; k < all.Length; k++) if (all[k].Kind == u.kind) for (int l = 0; l < u.level; l++) PowerSuit.Buy(ref eq[i], k, gm.Inventory, true);
                eq[i].ChargeWh = PowerSuit.CapacityWh(eq[i]) * full / 100f;
            }
        }

        static ItemStack Claw(params (Upgrade kind, int level)[] ups)
        {
            var st = ItemStack.Of(ItemId.PowerClaw); var all = PowerSuit.Upgrades(st.id);
            foreach (var u in ups) for (int k = 0; k < all.Length; k++) if (all[k].Kind == u.kind) for (int l = 0; l < u.level; l++) PowerSuit.Buy(ref st, k, null, true);
            st.ChargeWh = PowerSuit.CapacityWh(st);
            return st;
        }

        IEnumerator SuitPart()
        {
            // How high and how fast.
            IEnumerator Jump(System.Action<float> top, float hold)
            {
                Stand(At(4, 14), At(4, 0)); yield return new WaitForSeconds(.4f);
                float best = 0f, start = Time.time; down.Add(KeyCode.Space); held.Add(KeyCode.Space); yield return null; down.Clear();
                while (Time.time - start < 2.2f) { if (Time.time - start > hold) held.Remove(KeyCode.Space); best = Mathf.Max(best, Me.y - Y); yield return null; }
                held.Clear(); top(best);
            }
            IEnumerator Run(System.Action<float> speed)
            {
                Stand(At(4, 22), At(4, 0)); yield return new WaitForSeconds(.4f);
                held.Add(KeyCode.W); yield return new WaitForSeconds(.5f); float z = Me.z, t = Time.time; yield return new WaitForSeconds(2f); speed((z - Me.z) / (Time.time - t)); held.Clear();
            }
            float plain = 0f, strong = 0f, slow = 0f, quick = 0f, flown = 0f;
            Fresh(); yield return Jump(v => plain = v, .1f); yield return Run(v => slow = v);
            Wear(100, (Upgrade.Servos, 3)); Fresh(); yield return Jump(v => strong = v, .1f); yield return Run(v => quick = v);
            Check(strong > plain + .25f && quick > slow * 1.08f, $"leg motors: jump {plain:0.00} and {strong:0.00} blocks, walk {slow:0.0} and {quick:0.0} blocks a second");
            Wear(100, (Upgrade.Jets, 2)); Fresh(); float wh = PowerSuit.Charge(gm.Local.Equip); yield return Jump(v => flown = v, 1.6f);
            Check(flown > 3.5f && PowerSuit.Charge(gm.Local.Equip) < wh - .5f, $"jets: {flown:0.0} blocks up, for {wh - PowerSuit.Charge(gm.Local.Equip):0.0} Wh");
            Wear(0, (Upgrade.Jets, 2), (Upgrade.Servos, 3)); Fresh(); yield return Jump(v => flown = v, 1.6f);
            Check(flown < plain + .15f, $"without a charge it does nothing: {flown:0.00} blocks");
            // Hits.
            gm.Local.Equip[0] = gm.Local.Equip[1] = gm.Local.Equip[2] = default; Fresh(); gm.Player.Health.Damage(10, true); int bare = 20 - Life;
            Wear(100); Fresh(); yield return new WaitForSeconds(1f); gm.Player.Health.Damage(10, true); int armored = 20 - Life;
            Wear(100, (Upgrade.Shield, 5), (Upgrade.Plating, 5)); Fresh(); yield return new WaitForSeconds(1f); gm.Player.Health.Damage(10, true); int shielded = 20 - Life;
            Check(armored < bare && shielded < armored && shielded >= 1, $"a hit of 10 takes {bare} without armor, {armored} with a new suit, {shielded} with everything on it");
            gm.Local.Equip[0] = gm.Local.Equip[1] = gm.Local.Equip[2] = default;

            // The claw digs, a whole vein, three wide.
            Fresh();
            IEnumerator Dig(ItemStack claw, DrillMode mode, Vector3Int cell, System.Action<float> took)
            {
                Give(0, claw); DrillModes.Current = mode;
                Stand(new Vector3(cell.x + .5f, Y, cell.z + 3f), cell + new Vector3(.5f, .5f, .5f)); yield return new WaitForSeconds(.35f);
                float start = Time.time; BlockInteraction.TestDig = true;
                yield return Until(() => Block(cell) == BlockType.Air, 6f);
                took(Block(cell) == BlockType.Air ? Time.time - start : -1f); BlockInteraction.TestDig = false; yield return new WaitForSeconds(.3f);
            }
            void Wall(int at, BlockType ore) { world.BeginBatch(); for (int x = at - 3; x <= at + 3; x++) for (int y = 0; y < 5; y++) for (int z = -6; z <= -4; z++) world.SetBlock(X + x, Y + y, Z + z, BlockType.HardStone); if (ore != BlockType.Air) for (int k = 0; k < 9; k++) world.SetBlock(X + at - 1 + k % 3, Y + 1, Z - 4 - k / 3, ore); world.EndBatch(); }
            int Left(int at, BlockType what) { int n = 0; for (int x = at - 3; x <= at + 3; x++) for (int y = 0; y < 5; y++) for (int z = -6; z <= -4; z++) if (world.GetBlock(X + x, Y + y, Z + z) == what) n++; return n; }
            float time = 0f, better = 0f;
            Wall(-6, BlockType.Air); yield return Dig(Claw(), DrillMode.Single, new Vector3Int(X - 6, Y + 1, Z - 4), v => time = v);
            Wall(-6, BlockType.Air); yield return Dig(Claw((Upgrade.Digging, 5)), DrillMode.Single, new Vector3Int(X - 6, Y + 1, Z - 4), v => better = v);
            Check(time > 0f && better > 0f && better < time * .75f, $"the claw digs hard stone in {time:0.00} s, with every digging upgrade in {better:0.00} s");
            Wall(-6, BlockType.Air); int all = Left(-6, BlockType.HardStone); yield return Dig(Claw((Upgrade.Wide, 1)), DrillMode.Wide3x3, new Vector3Int(X - 6, Y + 1, Z - 4), v => time = v);
            Check(all - Left(-6, BlockType.HardStone) == 9, $"wide cut: {all - Left(-6, BlockType.HardStone)} blocks at once");
            Wall(-6, BlockType.SilverOre); DroppedItems.ClearAll(); yield return Dig(Claw((Upgrade.Vein, 1)), DrillMode.Vein, new Vector3Int(X - 6, Y + 1, Z - 4), v => time = v);
            float left = gm.Inventory.Slots[0].ChargeWh;
            Check(Left(-6, BlockType.SilverOre) == 0, $"vein digging takes the whole vein of nine, for {PowerSuit.CapacityWh(gm.Inventory.Slots[0]) - left:0} Wh");
            Wall(-6, BlockType.SilverOre); yield return Dig(Claw((Upgrade.Wide, 1)), DrillMode.Vein, new Vector3Int(X - 6, Y + 1, Z - 4), v => time = v);
            Check(Left(-6, BlockType.SilverOre) >= 6, "but only with the module");
            DrillModes.Current = DrillMode.Single;

            // The punch.
            Fresh(); Give(0, Claw((Upgrade.Punch, 1))); Stand(At(4, 14), At(4, 0)); yield return new WaitForSeconds(.4f);
            var jaw = Rotjaw.Spawn(At(4, 11.5f)); yield return null; var was = jaw.transform.position; int life = jaw.Health; wh = gm.Inventory.Slots[0].ChargeWh;
            Look(was + Vector3.up * .8f); yield return null; hands.PunchForTest(); yield return new WaitForSeconds(.5f);
            Check(jaw == null || jaw.Health < life && (jaw.transform.position - was).magnitude > 1.5f, $"the power punch throws a rotjaw {(jaw == null ? 0f : (jaw.transform.position - was).magnitude):0.0} blocks and takes {life - (jaw == null ? 0 : jaw.Health)} of its {life}");
            Check(gm.Inventory.Slots[0].ChargeWh < wh, "for power"); Empty();

            // Research locks the big things, in the hands and in the panels.
            Research.Clear();
            Check(!Research.Allows((ushort)ItemId.PowerClaw) && Research.Allows((ushort)ItemId.PowerClaw, true) && Research.Allows((ushort)BlockType.HugeCraftingTable), "the claw waits for its research (not in developer mode)");
            var claw5 = Recipes.All.First(r => r.Output == (ushort)ItemId.PowerClaw);
            world.SetBlock(X, Y, Z + 20, BlockType.HugeCraftingTable); Stand(At(0, 22), At(0, 20)); yield return new WaitForSeconds(.3f);
            System.Array.Clear(gm.Inventory.Slots, 0, gm.Inventory.Slots.Length);
            for (int i = 0; i < 25; i++) { ushort id = Recipes.Ingredient(claw5, i, 5); if (id != 0) gm.Inventory.Add(ItemStack.Of(id)); }
            int Has() => gm.Inventory.CountOf((ushort)ItemId.PowerClaw);
            gm.OpenScreen(UiScreen.CraftingTable5, null); yield return null;
            ContainerOps.Run(new UiOp { Kind = UiOpKind.CraftRecipe, Index = 5, Extra = Recipes.All.IndexOf(claw5) }); yield return null;
            Check(Has() == 0, "before that the 5 x 5 table does not make it");
            Research.FinishAll();
            ContainerOps.Run(new UiOp { Kind = UiOpKind.CraftRecipe, Index = 5, Extra = Recipes.All.IndexOf(claw5) }); yield return null;
            Check(Has() == 1, "after it, it does"); gm.SetInventoryOpen(false);
            // The workbench, by its buttons.
            var bench = new Vector3Int(X + 3, Y, Z + 20); world.SetBlock(bench.x, bench.y, bench.z, BlockType.ArmorWorkbench); yield return null;
            var e = Machines.Instance.Get(bench); e.Slots[0] = ItemStack.Of(ItemId.PowerHelmet); System.Array.Clear(gm.Inventory.Slots, 0, gm.Inventory.Slots.Length);
            gm.OpenScreen(UiScreen.Machine, e); yield return null;
            ContainerOps.Run(new UiOp { Kind = UiOpKind.ModuleBuy, Index = 0 }); yield return null; int no = PowerSuit.Level(e.Slots[0], 0);
            foreach (var c in PowerSuit.Upgrades((ushort)ItemId.PowerHelmet)[0].Costs[0]) gm.Inventory.Add(ItemStack.Of((ItemId)c.id, c.n));
            ContainerOps.Run(new UiOp { Kind = UiOpKind.ModuleBuy, Index = 0 }); yield return null;
            Check(no == 0 && PowerSuit.Level(e.Slots[0], 0) == 1 && gm.Inventory.Slots.All(s => s.IsEmpty), "the workbench takes the materials and puts the upgrade in");
            gm.SetInventoryOpen(false);
            // Night vision: the key, and that it does nothing down here.
            Wear(100, (Upgrade.NightSight, 3)); gm.Local.NightSight = true; yield return new WaitForSeconds(1f);
            yield return Until(() => LightSystem.Dark > .95f, 4f);
            Check(DeepHud.NightSight > .5f && LightSystem.Dark > .9f, $"night vision can be on down here ({DeepHud.NightSight:0.00}), but it stays dark ({LightSystem.Dark:0.00}; how dark is measured by the part light)");
            float charge = PowerSuit.Charge(gm.Local.Equip); yield return new WaitForSeconds(3f);
            Check(PowerSuit.Charge(gm.Local.Equip) < charge, "and it uses power"); gm.Local.NightSight = false;
            Research.Clear();
        }

        // ---- the moon ---------------------------------------------------------------------------------------------------------------------

        Vector3 MoonGround(int x, int z) => new Vector3(x + .5f, Moon.Height(world.Generator.Seed, x, z) + 1.05f, z + .5f);

        IEnumerator MoonPart()
        {
            var danger = gm.GetComponent<MoonDanger>(); danger.enabled = true; danger.Wait = 9999f;
            var camp = MoonOres.CampsNear(world.Generator.Seed, new Vector3(9440, 0, 9440), 300f).First();
            int x = camp.x + 45, z = camp.z;
            gm.SetDevMode(true); gm.Player.Teleport(MoonGround(x, z) + Vector3.up * 2f);
            yield return Until(() => world.IsLoaded(x / Chunk.S, z / Chunk.S) && world.IsLoaded(camp.x / Chunk.S, camp.z / Chunk.S), 30f);
            yield return new WaitForSeconds(2f);
            // Air.
            float keep = DeepSettings.AirSeconds; DeepSettings.AirSeconds = 6f;
            gm.SetDevMode(false); Fresh(); gm.Local.Air = 1f; gm.Player.Teleport(MoonGround(x, z)); float started = Time.time;
            yield return Until(() => Life < 20, 15f);
            Check(Life < 20 && Time.time - started > 5f && Time.time - started < 9f, $"without the oxygen upgrade the air runs out ({Time.time - started:0.0} s in this test, {keep:0} s in the game), then it hurts");
            Wear(100, (Upgrade.Oxygen, 1)); Fresh(); gm.Local.Air = 1f; float wh = PowerSuit.Charge(gm.Local.Equip); yield return new WaitForSeconds(9f);
            Check(Life == 20 && gm.Local.Air > .99f && PowerSuit.Charge(gm.Local.Equip) < wh, "with it you can stay, for power");
            for (int i = 0; i < 3; i++) gm.Local.Equip[i] = default;
            var pad = Vector3Int.FloorToInt(MoonGround(x, z)) + new Vector3Int(2, 0, 0);
            world.SetBlock(pad.x, pad.y, pad.z, BlockType.Rocket); Fresh(); gm.Local.Air = 1f; yield return new WaitForSeconds(8f);
            Check(Life == 20, "beside a rocket you can breathe"); world.SetBlock(pad.x, pad.y, pad.z, BlockType.Air);
            DeepSettings.AirSeconds = keep; gm.Local.Air = 1f;

            // A meteor.
            Wear(100, (Upgrade.Oxygen, 1)); Fresh();
            var to = MoonGround(x + 9, z + 3); int Iridium() { int n = 0; var c = Vector3Int.FloorToInt(to); for (int a = -6; a <= 6; a++) for (int b = -6; b <= 6; b++) for (int y = -9; y <= 5; y++) if (world.GetBlock(c.x + a, c.y + y, c.z + b) == BlockType.IridiumOre) n++; return n; }
            int before = Iridium(); int top = Mathf.FloorToInt(to.y);
            Check(MoonDanger.Drop(world, to), "a meteor comes"); yield return new WaitForSeconds(6f);
            Check(before == 0 && Iridium() >= 2 && world.GetBlock(Mathf.FloorToInt(to.x), top - 1, Mathf.FloorToInt(to.z)) == BlockType.Air && Life == 20, $"it leaves a crater with {Iridium()} iridium ore, and does not hurt from nine blocks off");
            Fresh(); MoonDanger.Strike(world, Me + new Vector3(1.5f, 0f, 0f)); yield return null;
            Check(Life < 20 && Life > 0, $"from close by it takes {20 - Life} half hearts");
            // A whole shower.
            Fresh(); gm.SetDevMode(true); danger.Wait = .5f; int at = FindObjectsByType<Meteor>(FindObjectsSortMode.None).Length; bool shower = false; var rocks = new HashSet<Meteor>(); started = Time.time; Time.timeScale = 2f;
            while (Time.time - started < DeepSettings.MeteorSeconds + DeepSettings.MeteorWarning + 4f) { shower |= danger.Showering; foreach (var m in FindObjectsByType<Meteor>(FindObjectsSortMode.None)) rocks.Add(m); yield return null; }
            Time.timeScale = 1f;
            Check(shower && !danger.Showering && rocks.Count >= DeepSettings.MeteorsPerShower - 3, $"a shower: {rocks.Count} meteors, then it is over"); danger.Wait = 9999f;

            // The guards.
            foreach (var old in Goblin.All.ToArray()) if (old != null) Destroy(old.gameObject);
            yield return new WaitForSeconds(3f);
            var guards = Goblin.All.Where(g => g != null && new Vector2(g.transform.position.x - camp.x, g.transform.position.z - camp.z).magnitude < 20f).ToArray();
            Check(guards.Length >= 2 && guards.All(g => g.Alien), $"{guards.Length} aliens guard the lunite crystals");
            int lunite = 0; for (int a = -7; a <= 7; a++) for (int b = -7; b <= 7; b++) for (int y = 0; y <= 6; y++) if (world.GetBlock(camp.x + a, camp.y + y, camp.z + b) == BlockType.LuniteOre) lunite++;
            Check(lunite >= 5, $"{lunite} blocks of lunite stand out of the dust there");
            gm.Player.Teleport(MoonGround(camp.x + 16, camp.z)); yield return new WaitForSeconds(5f);
            Check(guards.Count(g => g != null) == guards.Length && guards.All(g => g == null || new Vector2(g.transform.position.x - camp.x, g.transform.position.z - camp.z).magnitude < 26f), "they stay with it");
            foreach (var g in guards) if (g != null) g.Hurt(9999, Vector3.zero);
            gm.Player.Teleport(MoonGround(x, z)); yield return new WaitForSeconds(4f);
            Check(!Goblin.All.Any(g => g != null && g.Health > 0 && new Vector2(g.transform.position.x - camp.x, g.transform.position.z - camp.z).magnitude < 20f), "beaten, they stay away for a while");
        }

        // ---- how dark it is ------------------------------------------------------------------------------------------------------------------

        Texture2D See(Vector3 from, Vector3 at, int w, int h, float fov = 60f)
        {
            var go = new GameObject("Shot");
            var cam = go.AddComponent<Camera>();
            cam.CopyFrom(Camera.main); cam.fieldOfView = fov;
            go.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
            var rt = new RenderTexture(w, h, 24) { antiAliasing = 4 };
            cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt;
            var pic = new Texture2D(w, h, TextureFormat.RGB24, false);
            pic.ReadPixels(new Rect(0, 0, w, h), 0, 0); pic.Apply();
            RenderTexture.active = null; cam.targetTexture = null; rt.Release();
            Destroy(rt); DestroyImmediate(go);
            return pic;
        }

        float Bright(Vector3 from, Vector3 at)
        {
            var pic = See(from, at, 160, 100); float sum = 0f; var px = pic.GetPixels();
            foreach (var c in px) sum += c.grayscale;
            Destroy(pic); return sum / px.Length;
        }

        IEnumerator LightPart()
        {
            Vector3 eye = At(4, 10) + Vector3.up * 1.6f, wall = At(4, 4) + Vector3.up * .6f;
            world.BeginBatch(); for (int x = 0; x <= 8; x++) for (int y = 0; y < 6; y++) world.SetBlock(X + x, Y + y, Z + 3, BlockType.HardStone); world.EndBatch();
            Stand(At(4, 10), wall); yield return Until(() => LightSystem.Dark > .98f, 6f); yield return new WaitForSeconds(1f);
            float dark = Bright(eye, wall), far = Bright(At(-6, 24) + Vector3.up * 1.6f, At(-6, -20) + Vector3.up * 1.6f);
            world.SetBlock(X + 5, Y, Z + 5, BlockType.Torch); world.SetBlock(X + 3, Y, Z + 5, BlockType.Torch); yield return new WaitForSeconds(1.2f);
            float torch = Bright(eye, wall);
            world.SetBlock(X + 5, Y, Z + 5, BlockType.Air); world.SetBlock(X + 3, Y, Z + 5, BlockType.Air);
            Wear(100, (Upgrade.NightSight, 3)); gm.Local.NightSight = true; yield return new WaitForSeconds(1.5f);
            float sight = Bright(eye, wall); gm.Local.NightSight = false; yield return new WaitForSeconds(1f);
            var g = Glowback.Spawn(At(5, 6), .8f); yield return new WaitForSeconds(1.5f);
            float glow = Bright(eye, wall); Empty();
            Check(dark > .012f && dark < .12f, $"three blocks from a wall you can just see it: {dark:0.000}");
            Check(far < dark * .8f, $"further off there is less: {far:0.000}");
            Check(torch < dark + .035f, $"two torches change almost nothing: {torch:0.000}");
            Check(sight < dark * 1.15f + .003f, $"nor does the night vision: {sight:0.000}");
            Check(glow > dark * 2.2f, $"a glowback does: {glow:0.000}");
            // The same in the regular stone above: there both work.
            const int Up = 160;
            gm.SetDevMode(true); world.BeginBatch();
            for (int x = -2; x <= 10; x++) for (int z = 2; z <= 14; z++) for (int y = -1; y <= 6; y++) world.SetBlock(X + x, Y + Up + y, Z + z, x > -2 && x < 10 && z > 3 && z < 14 && y >= 0 && y < 6 ? BlockType.Air : BlockType.Stone);
            world.EndBatch(); eye.y += Up; wall.y += Up;
            Stand(At(4, 10) + Vector3.up * Up, wall); yield return Until(() => LightSystem.Dark < .02f, 6f); yield return new WaitForSeconds(1.5f);
            float cave = Bright(eye, wall);
            world.SetBlock(X + 5, Y + Up, Z + 5, BlockType.Torch); yield return new WaitForSeconds(1.2f); float lamp = Bright(eye, wall); world.SetBlock(X + 5, Y + Up, Z + 5, BlockType.Air); yield return new WaitForSeconds(.6f);
            gm.Local.NightSight = true; yield return new WaitForSeconds(1.5f); float night = Bright(eye, wall); gm.Local.NightSight = false;
            Check(lamp > cave * 1.3f, $"in the regular stone a torch lights as ever: {cave:0.000}, then {lamp:0.000}");
            Check(night > cave * 1.5f, $"and the night vision works: {night:0.000}");
            // The jungle by the light of its animals.
            var plan = world.Generator.Jungles.Nearest(X, Z); gm.GetComponent<JungleLife>().enabled = true;
            var stand = plan.Stand(plan.X, plan.Z - 16) ?? new Vector3Int(plan.X, plan.Y + 3, plan.Z - 10);
            gm.Player.Teleport(new Vector3(stand.x + .5f, stand.y + .1f, stand.z + .5f));
            yield return Until(() => DeepMob.All.Count(m => m is Glowback) >= 5, 30f); yield return new WaitForSeconds(3f);
            float most = 0f, sum = 0f; int looks = 0;
            foreach (var m in DeepMob.All.OfType<Glowback>().ToArray()) for (int k = 0; k < 4; k++) { var from = m.transform.position + Quaternion.Euler(0, k * 90, 0) * new Vector3(0, 2.2f, 8f); if (BlockInfo.IsSolid(Block(Vector3Int.FloorToInt(from)))) continue; float v = Bright(from, m.transform.position + Vector3.up); most = Mathf.Max(most, v); sum += v; looks++; }
            Check(most > dark * 2f, $"the jungle can be seen: {sum / Mathf.Max(1, looks):0.000} round its animals, {most:0.000} at best");
        }

        // ---- pictures ------------------------------------------------------------------------------------------------------------------------

        void Shoot(string name, Vector3 from, Vector3 at, float fov = 60f)
        {
            var pic = See(from, at, 1200, 740, fov);
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), pic.EncodeToPNG());
            Destroy(pic);
        }
        void ShootEyes(string name) => Shoot(name, Camera.main.transform.position, Camera.main.transform.position + Camera.main.transform.forward, Camera.main.fieldOfView);

        IEnumerator Pictures()
        {
            Time.captureDeltaTime = 1f / 60f;
            // The machines, up in the daylight.
            gm.SetDevMode(true);
            var s = world.SpawnPoint(); int mx = Mathf.FloorToInt(s.x), mz = Mathf.FloorToInt(s.z), my = 600;
            var row = new[] { BlockType.HugeCraftingTable, BlockType.AutoCraftingTable, BlockType.AutoCraftingTable4, BlockType.AutoCraftingTable5, BlockType.ResearchTable, BlockType.ServerRack, BlockType.ArmorWorkbench, BlockType.BlastFurnace, BlockType.TitaniumQuarry };
            gm.Player.Teleport(new Vector3(mx + .5f, my + 1f, mz + 9f)); yield return new WaitForSeconds(2f);
            world.BeginBatch();
            for (int x = -12; x <= 12; x++) for (int z = -3; z <= 10; z++) world.SetBlock(mx + x, my - 1, mz + z, BlockType.Planks);
            for (int i = 0; i < row.Length; i++) world.SetBlock(mx - 8 + i * 2, my, mz, row[i]);
            var ores = new[] { BlockType.LithiumOre, BlockType.SilverOre, BlockType.TungstenOre, BlockType.PlatinumOre, BlockType.LuniteOre, BlockType.HeliumOre, BlockType.IridiumOre, BlockType.JungleMoss, BlockType.JungleLog, BlockType.JungleLeaves };
            for (int i = 0; i < ores.Length; i++) world.SetBlock(mx - 9 + i * 2, my, mz - 3, ores[i]);
            for (int i = 0; i < ores.Length; i++) world.SetBlock(mx - 9 + i * 2, my + 1, mz - 3, ores[(i + 5) % ores.Length]);
            world.EndBatch();
            FindAnyObjectByType<WeatherSystem>().Set(WeatherSystem.Kind.Clear); yield return new WaitForSeconds(2f);
            Shoot("machines-1", new Vector3(mx - 4f, my + 2.6f, mz + 5f), new Vector3(mx - 4f, my + .4f, mz)); Shoot("machines-2", new Vector3(mx + 5f, my + 2.6f, mz + 5f), new Vector3(mx + 5f, my + .4f, mz));
            Shoot("ores", new Vector3(mx, my + 2.2f, mz + 4.5f), new Vector3(mx, my + .9f, mz - 3f), 75f);
            // The suit from outside, and the claw in the hand.
            Wear(100, (Upgrade.Jets, 2)); gm.Player.Teleport(new Vector3(mx + .5f, my + .02f, mz + 7f)); gm.Player.Yaw = 0f; gm.Player.Pitch = 0f;
            Give(0, Claw((Upgrade.Wide, 1), (Upgrade.Vein, 1))); yield return new WaitForSeconds(1.2f); ShootEyes("claw"); BlockInteraction.TestDig = true; yield return new WaitForSeconds(.4f); ShootEyes("claw-swing"); BlockInteraction.TestDig = false;
            yield return SuitFigure(new Vector3(mx + .5f, my, mz + 4f));
            for (int i = 0; i < 3; i++) gm.Local.Equip[i] = default;

            // The hall in the dark.
            Give(0, default); Stand(At(4, 12), At(4, 0)); yield return Until(() => LightSystem.Dark > .98f, 8f); yield return new WaitForSeconds(1f);
            ShootEyes("dark-hall"); world.SetBlock(X + 5, Y, Z + 8, BlockType.Torch); world.SetBlock(X + 2, Y, Z + 7, BlockType.HardStone); yield return new WaitForSeconds(1f); ShootEyes("dark-torch"); world.SetBlock(X + 5, Y, Z + 8, BlockType.Air);
            var st = Stalker.Spawn(At(6, 1)); st.For = null; st.Begin(StalkMood.Hunt); DeepMob.Still = true; st.transform.rotation = Quaternion.LookRotation(Vector3.forward); yield return new WaitForSeconds(.2f);
            Shoot("stalker-far", At(4, 9) + Vector3.up * 1.6f, At(6, 1) + Vector3.up * 1.6f); Shoot("stalker-near", At(5, 4) + Vector3.up * 1.6f, At(6, 1) + Vector3.up * 1.7f);
            var g = Glowback.Spawn(At(8, 3), 1f); yield return new WaitForSeconds(1.5f);
            Shoot("stalker-lit", At(4, 7) + Vector3.up * 1.4f, At(6, 1) + Vector3.up * 1.5f, 55f); Empty();
            g = Glowback.Spawn(At(4, 6), 1f); var small = Glowback.Spawn(At(7, 7), 0f); yield return new WaitForSeconds(1.5f);
            Shoot("glowbacks", At(5, 12) + Vector3.up * 1.8f, At(5.5f, 6) + Vector3.up * .7f, 50f);
            Shoot("glowback-side", g.transform.position + g.transform.right * 4f + Vector3.up * 1.4f, g.transform.position + Vector3.up * .9f, 50f);
            var jaw = Rotjaw.Spawn(At(5, 8)); yield return new WaitForSeconds(.4f);
            Shoot("rotjaw", jaw.transform.position + jaw.transform.right * 1.8f + jaw.transform.forward * 1.6f + Vector3.up * 1.1f, jaw.transform.position + Vector3.up * .4f, 50f); Empty(); DeepMob.Still = false;

            // The jungle.
            var plan = world.Generator.Jungles.Nearest(X, Z); gm.GetComponent<JungleLife>().enabled = true;
            var spot = plan.Stand(plan.X, plan.Z - 16) ?? new Vector3Int(plan.X, plan.Y + 3, plan.Z - 10);
            gm.Player.Teleport(new Vector3(spot.x + .5f, spot.y + .1f, spot.z + .5f)); Look(new Vector3(plan.X, plan.Y + 6, plan.Z));
            yield return Until(() => DeepMob.All.Count(m => m is Glowback) >= 5, 40f); yield return new WaitForSeconds(4f);
            ShootEyes("jungle-eyes"); int n = 0;
            foreach (var m in DeepMob.All.OfType<Glowback>().ToArray())
            {
                if (n >= 4) break;
                for (int k = 0; k < 8; k++)
                {
                    var from = m.transform.position + Quaternion.Euler(0, k * 45, 0) * new Vector3(0, 3f, 11f);
                    if (world.GetBlock(Mathf.FloorToInt(from.x), Mathf.FloorToInt(from.y), Mathf.FloorToInt(from.z)) != BlockType.Air || !GolemSpot.Sees(world, from, m.transform.position + Vector3.up)) continue;
                    Shoot("jungle-" + ++n, from, m.transform.position + Vector3.up * 2f, 70f); break;
                }
            }
            Shoot("jungle-ruin", new Vector3(plan.X - 2, plan.Y + 6, plan.Z - 15), new Vector3(plan.X, plan.Y + 3, plan.Z), 65f);

            // The moon.
            Empty(); gm.GetComponent<JungleLife>().enabled = false; var danger = gm.GetComponent<MoonDanger>(); danger.enabled = true; danger.Wait = 9999f;
            var camp = MoonOres.CampsNear(world.Generator.Seed, new Vector3(9440, 0, 9440), 300f).First();
            gm.Player.Teleport(MoonGround(camp.x + 40, camp.z)); yield return Until(() => world.IsLoaded(camp.x / Chunk.S, camp.z / Chunk.S), 30f); yield return new WaitForSeconds(4f);
            Shoot("moon-camp", MoonGround(camp.x + 13, camp.z + 6) + Vector3.up * 3f, new Vector3(camp.x, camp.y + 2f, camp.z));
            var hit = MoonGround(camp.x + 40, camp.z + 16); MoonDanger.Drop(world, hit); yield return new WaitForSeconds(1.2f);
            var rock = FindAnyObjectByType<Meteor>(); if (rock != null) Shoot("moon-meteor", hit + new Vector3(4f, 3f, -16f), rock.transform.position, 70f);
            yield return new WaitForSeconds(5f); Shoot("moon-crater", hit + new Vector3(4f, 5f, -7f), hit + Vector3.down * 1.5f);
        }

        IEnumerator SuitFigure(Vector3 at)
        {
            // This player's own figure, as friends see it.
            var figure = PlayerFigure.Create("Figure", null, gm.Local.Appearance, gm.Local.Class); figure.transform.position = at;
            figure.Wear(gm.Local.Equip.Select(e => e.id).ToArray()); figure.Hold((ushort)ItemId.PowerClaw); figure.SetSky(1f);
            yield return new WaitForSeconds(.3f);
            Shoot("suit-front", at + new Vector3(1.2f, 1.6f, 3f), at + Vector3.up * 1f, 45f); Shoot("suit-back", at + new Vector3(-1.4f, 1.7f, -2.9f), at + Vector3.up * 1f, 45f);
            Destroy(figure.gameObject);
        }

        IEnumerator Panels()
        {
            IEnumerator Shot(string name)
            {
                yield return new WaitForSecondsRealtime(.8f); yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png")); yield return new WaitForSecondsRealtime(.4f);
            }
            Fresh(); Stand(At(0, 0), At(0, 5));
            BlockEntity Put(BlockType t) { world.SetBlock(X, Y, Z + 3, BlockType.Air); world.SetBlock(X, Y, Z + 3, t); return Machines.Instance.Get(new Vector3Int(X, Y, Z + 3)); }
            foreach (var i in new[] { ItemId.LithiumCell, ItemId.GoldCoil, ItemId.SilverCircuit, ItemId.TitaniumPlate, ItemId.TungstenPlate, ItemId.Servo, ItemId.DataCartridge, ItemId.AdvancedCartridge, ItemId.ProcessorBlade, ItemId.SilverProcessor, ItemId.PowerCore, ItemId.StalkerEye }) gm.Inventory.Add(ItemStack.Of(i, 7));
            var e = Put(BlockType.ResearchTable); Research.Pick(0); e.Slots[0] = ItemStack.Of(ItemId.DataCartridge, 3); Research.Work(500f, e.Slots); gm.OpenScreen(UiScreen.Machine, e); yield return Shot("panel-research"); gm.SetInventoryOpen(false);
            e = Put(BlockType.ServerRack); e.Slots[0] = ItemStack.Of(ItemId.ProcessorBlade); e.Slots[1] = ItemStack.Of(ItemId.SilverProcessor); gm.OpenScreen(UiScreen.Machine, e); yield return Shot("panel-rack"); gm.SetInventoryOpen(false);
            e = Put(BlockType.ArmorWorkbench); var chest = ItemStack.Of(ItemId.PowerChestplate); PowerSuit.Buy(ref chest, 0, null, true); PowerSuit.Buy(ref chest, 3, null, true); PowerSuit.Buy(ref chest, 3, null, true); chest.ChargeWh = 120; e.Slots[0] = chest; gm.OpenScreen(UiScreen.Machine, e); yield return Shot("panel-bench-chest"); gm.SetInventoryOpen(false);
            e.Slots[0] = Claw((Upgrade.Wide, 1), (Upgrade.Vein, 2), (Upgrade.Punch, 1), (Upgrade.Damage, 2)); gm.OpenScreen(UiScreen.Machine, e); yield return Shot("panel-bench-claw"); gm.SetInventoryOpen(false);
            foreach (var t in new[] { BlockType.AutoCraftingTable, BlockType.AutoCraftingTable4, BlockType.AutoCraftingTable5 })
            {
                e = Put(t); var r = Recipes.All.First(q => q.Output == (t == BlockType.AutoCraftingTable5 ? (ushort)ItemId.PowerClaw : t == BlockType.AutoCraftingTable4 ? (ushort)BlockType.ResearchTable : (ushort)ItemId.SilverCoil));
                Machines.AutoStart(e, r, gm.Inventory); e.Slots[System.Array.FindIndex(e.Filter, f => f > 0)] = ItemStack.Of((ushort)e.Filter.First(f => f > 0), 4); gm.OpenScreen(UiScreen.Machine, e); yield return Shot("panel-" + t); gm.SetInventoryOpen(false);
            }
            Put(BlockType.HugeCraftingTable); gm.OpenScreen(UiScreen.CraftingTable5, null); yield return Shot("panel-huge"); gm.SetInventoryOpen(false);
            Wear(70, (Upgrade.NightSight, 1), (Upgrade.Oxygen, 1)); gm.SetInventoryOpen(true); yield return Shot("panel-bag"); gm.SetInventoryOpen(false);
            gm.Local.NightSight = true; gm.Local.Air = .4f; yield return Shot("hud"); DeepHud.Scare(); yield return new WaitForSecondsRealtime(.12f); yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshot(Path.Combine(folder, "hud-scare.png")); yield return new WaitForSecondsRealtime(.5f);
            Research.Clear();
        }

        // ---- two games -----------------------------------------------------------------------------------------------------------------------

        static string WorldName => "darkmp-temp" + MultiplayerTest.Slot;
        static string Note(string f) => Path.Combine(folder, f);
        static void Mark(string f) => File.WriteAllText(Note(f), "");
        IEnumerator Marked(string f, float seconds) => Until(() => File.Exists(Note(f)), seconds);

        IEnumerator Host()
        {
            foreach (var old in SaveSystem.List()) if (old.Name == WorldName) SaveSystem.Delete(old);
            var info = SaveSystem.Create(WorldName, 12345);
            gm.OpenWorld(info); yield return new WaitForSeconds(2f);
            world = gm.World; Quiet(); gm.SetDevMode(true);
            gm.Player.Teleport(At(0, 12)); yield return Until(() => world.IsLoaded(X / Chunk.S, Z / Chunk.S), 20f); Hall();
            var table = new Vector3Int(X + 6, Y, Z + 6); var bench = table + new Vector3Int(0, 0, 3);
            world.SetBlock(table.x, table.y, table.z, BlockType.ResearchTable); world.SetBlock(bench.x, bench.y, bench.z, BlockType.ArmorWorkbench); world.SetBlock(table.x + 1, table.y, table.z, BlockType.TitaniumBatteryBox);
            gm.Player.Teleport(At(-12, 22));
            NetSession.Instance.Host(false); yield return Until(() => Net.IsHost, 10f);
            Mark("host-ready");
            yield return Until(() => NetServer.Instance != null && NetServer.Instance.Players.Any(p => p.Welcomed), 90f);
            Check(NetServer.Instance.Players.Any(p => p.Welcomed), "a friend joined");
            yield return Marked("in-place", 60f);
            var friend = NetServer.Instance.Players.First(p => p.Welcomed);
            // The creatures.
            var glow = Glowback.Spawn(At(-8, -8), .9f); Mark("glow"); yield return Marked("saw-glow", 20f);
            glow.Hurt(5, At(-8, -10)); yield return new WaitForSeconds(1f); Empty();
            var s = Stalker.Spawn(At(0, -6)); s.For = friend; s.Begin(StalkMood.Hunt); Mark("stalker");
            yield return Marked("hit", 30f);
            float until = Time.realtimeSinceStartup + 5f; while (s != null && s.Mood != StalkMood.Flee && Time.realtimeSinceStartup < until) { s.Hurt(20, s.transform.position + Vector3.back); yield return null; }
            yield return Until(() => s == null, 12f); Check(s == null, "hurt, it ran from the friend and is gone"); Empty();
            // A friend punches and wears.
            var jaw = Rotjaw.Spawn(At(4, 11)); int whole = jaw.Health; DeepMob.Still = true;
            friend.Inventory.Slots[0] = Claw((Upgrade.Punch, 2)); friend.Inventory.Selected = 0; Mark("jaw");
            yield return Marked("punched", 25f); yield return new WaitForSeconds(.6f);
            Check(jaw == null || jaw.Health < whole, $"the friend's punch landed ({(jaw == null ? 0 : jaw.Health)} of {whole})"); Empty(); DeepMob.Still = false;
            // Research counts for both.
            Machines.Instance.Get(table + Vector3Int.right).Energy = 5000f; var e = Machines.Instance.Get(table);
            e.Slots[0] = ItemStack.Of(ItemId.DataCartridge, 5); Mark("research");
            yield return Marked("picked", 25f); yield return new WaitForSeconds(1f);
            Check(Research.Active == 0, "the friend chose what to research");
            yield return Until(() => Research.WorkOf(0) > 1f, 10f); Check(Research.WorkOf(0) > 1f, "and it runs");
            Research.Work(1e6f, e.Slots); NetServer.Instance.SendResearch(); Mark("done");
            // The workbench.
            Machines.Instance.Get(bench).Slots[0] = ItemStack.Of(ItemId.PowerHelmet);
            foreach (var c in PowerSuit.Upgrades((ushort)ItemId.PowerHelmet)[0].Costs[0]) friend.Inventory.Add(ItemStack.Of((ItemId)c.id, c.n));
            Mark("bench"); yield return Marked("bought", 30f); yield return new WaitForSeconds(.7f);
            var piece = Machines.Instance.Get(bench).Slots[0];
            Check(PowerSuit.Level(piece, 0) == 1 && friend.Inventory.CountOf((ushort)ItemId.LithiumCell) == 0, "the friend bought an upgrade, and paid");
            // An alarm and a meteor cannot reach them here; the claw's vein can.
            yield return Marked("client-done", 60f);
            gm.ExitToTitle(); yield return null; yield return null;
            SaveSystem.Delete(info);
        }

        IEnumerator Client()
        {
            yield return Marked("host-ready", 90f);
            for (int i = 0; i < 6 && !gm.InGame; i++)
            {
                NetSession.Instance.Join("127.0.0.1");
                yield return Until(() => gm.InGame || !NetSession.Instance.Busy, 20f);
                if (!gm.InGame) yield return new WaitForSeconds(1f);
            }
            Check(gm.InGame && Net.IsClient, "joined"); if (!gm.InGame) yield break;
            AudioListener.volume = 0f; world = gm.World; hands = FindAnyObjectByType<BlockInteraction>();
            PlayerController.TestHeld = held; PlayerController.TestDown = down; gm.SetDevMode(true);
            float until = Time.realtimeSinceStartup + 5f; while (Time.realtimeSinceStartup < until) { Stand(At(4, 14), At(4, 0)); yield return null; }
            gm.SetDevMode(false); yield return new WaitForSeconds(1f);
            Check(Block(new Vector3Int(X + 6, Y, Z + 6)) == BlockType.ResearchTable, "sees the hall");
            Mark("in-place");
            yield return Marked("glow", 20f);
            Glowback Glow() => DeepMob.All.OfType<Glowback>().FirstOrDefault();
            yield return Until(() => Glow() != null, 10f); yield return new WaitForSeconds(1f);
            Check(Glow() != null && Glow().Remote && Mathf.Abs(Glow().Grown - .9f) < .03f, "sees the glowback, as big as it is"); Mark("saw-glow");
            yield return Until(() => Glow() == null, 8f); Check(Glow() == null, "and sees it go");
            yield return Marked("stalker", 20f);
            Stalker Dark() => DeepMob.All.OfType<Stalker>().FirstOrDefault();
            bool saw = false, swung = false; until = Time.realtimeSinceStartup + 25f;
            while (Time.realtimeSinceStartup < until && !(saw && swung && Life < 20)) { saw |= Dark() != null; swung |= Dark() != null && Dark().Mood == StalkMood.Windup; yield return null; }
            Check(saw && swung && Life < 20, $"the Stalker hunts the friend: seen {saw}, its blow seen {swung}, {20 - Life} half hearts"); Mark("hit");
            yield return Until(() => Dark() == null, 20f); Check(Dark() == null, "it is gone for the friend too"); gm.Player.Health.Respawn();
            yield return Marked("jaw", 20f); Stand(At(4, 14), At(4, 11)); yield return new WaitForSeconds(1f);
            yield return Until(() => PowerSuit.IsClaw(gm.Inventory.Slots[0].id), 8f); gm.Inventory.Selected = 0;
            var r = DeepMob.All.OfType<Rotjaw>().FirstOrDefault(); Check(r != null && PowerSuit.IsClaw(gm.Inventory.Slots[0].id) && PowerSuit.Level(gm.Inventory.Slots[0], Upgrade.Punch) == 2, "holds a claw with its upgrades, and sees a rotjaw");
            if (r != null) Look(r.transform.position + Vector3.up * .8f); yield return new WaitForSeconds(.5f);
            Check(hands.PunchClickForTest(), "punches"); yield return new WaitForSeconds(.5f); Mark("punched");
            yield return Marked("research", 20f); var table = new Vector3Int(X + 6, Y, Z + 6); Stand(At(6, 3.6f), At(6, 6)); yield return new WaitForSeconds(1f);
            NetClient.SendAct(ActKind.UseOrPlace, table, table + Vector3Int.back, false); yield return Until(() => gm.Screen == UiScreen.Machine, 5f); yield return new WaitForSeconds(.4f);
            Check(gm.Screen == UiScreen.Machine, "opens the research table");
            ContainerOps.Run(new UiOp { Kind = UiOpKind.ResearchPick, Index = 0 }); yield return new WaitForSeconds(.5f); Mark("picked");
            yield return Until(() => Research.Active == 0 && Research.WorkOf(0) > .5f, 12f); Check(Research.WorkOf(0) > .5f || Research.Done(0), $"sees how far it is ({Research.WorkOf(0):0.0})");
            yield return Marked("done", 20f); yield return Until(() => Research.Done(0), 8f); Check(Research.Done(0) && Research.Allows((ushort)ItemId.PowerHelmet), "and that it is found out"); gm.SetInventoryOpen(false);
            yield return Marked("bench", 20f); var bench = table + new Vector3Int(0, 0, 3); Stand(At(6, 11.4f), At(6, 9)); yield return new WaitForSeconds(1f);
            NetClient.SendAct(ActKind.UseOrPlace, bench, bench + new Vector3Int(0, 0, 1), false); yield return Until(() => gm.Screen == UiScreen.Machine, 5f); yield return new WaitForSeconds(.6f);
            ContainerOps.Run(new UiOp { Kind = UiOpKind.ModuleBuy, Index = 0 }); yield return new WaitForSeconds(1.2f);
            var piece = Machines.Instance.Get(bench)?.Slots[0] ?? default; Check(PowerSuit.Level(piece, 0) == 1, "sees the upgrade in the helmet"); Mark("bought"); gm.SetInventoryOpen(false);
            // The jungle's ground is the same in both games: the seed alone.
            Check(world.Generator.Jungles.Nearest(X, Z) != null, "knows where the jungle is");
            Mark("client-done"); yield return new WaitForSeconds(1f);
        }
    }
}
