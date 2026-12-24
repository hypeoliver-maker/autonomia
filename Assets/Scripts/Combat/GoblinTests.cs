using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Automatic check of the four goblin fighters (GoblinBrains.cs) in the running game, used when the built game is
    /// started with "-goblintest" (for example: Autonomia.exe -batchmode -nographics -goblintest -logFile log.txt).
    /// Opens a throwaway world, builds a flat stone arena high in the sky, and puts one goblin at a time against the
    /// player, who stands still, walks away, walks in, or dodges, as each check needs. Every frame is exactly 1/60 s, so
    /// a run gives the same results each time. Logs "[GoblinTest] PASS/FAIL ...", then "GOBLIN RESULTS n passed, m
    /// failed", deletes the world and quits (exit code 1 if anything failed).
    /// </summary>
    public sealed class GoblinTests : MonoBehaviour
    {
        public static bool Requested => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-goblintest") >= 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Requested) new GameObject("Goblin tests").AddComponent<GoblinTests>();
        }

        const float Dt = 1f / 60f;
        int passed, failed;
        GameManager gm;
        VoxelWorld world;
        Vector3 centre;             // the player's feet in the middle of the arena
        int damage;                 // half-hearts the player lost in the current run
        readonly List<(float t, int points)> hits = new List<(float, int)>();

        void Check(bool ok, string what)
        {
            if (ok) passed++; else failed++;
            Debug.Log((ok ? "[GoblinTest] PASS " : "[GoblinTest] FAIL ") + what);
        }

        IEnumerator Start()
        {
            while (GameManager.Instance == null) yield return null;
            yield return null;
            gm = GameManager.Instance;
            var info = SaveSystem.Create("goblintest-temp", 4242);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(2f);
            Time.captureDeltaTime = Dt;
            try { Setup(); }
            catch (System.Exception e) { Debug.LogException(e); failed++; }

            var runs = new System.Func<IEnumerator>[]
            {
                Settings, Spearman, SpearmanWall, SpearmanWounded, Rocks, Bowman, BowmanPressed, BowmanCornered,
                TntCharge, TntEscape, TntHit, TntKeptAway, TntLosesYou, Elite, Remote,
            };
            foreach (var run in runs)
            {
                var e = run();
                while (true)
                {
                    object step;
                    try { if (!e.MoveNext()) break; step = e.Current; }
                    catch (System.Exception ex) { Debug.LogException(ex); failed++; break; }
                    yield return step;
                }
                yield return Clear();
            }

            Debug.Log($"GOBLIN RESULTS {passed} passed, {failed} failed");
            Time.captureDeltaTime = 0f;
            gm.ExitToTitle();
            SaveSystem.Delete(info);
            Application.Quit(failed == 0 ? 0 : 1);
        }

        // ---- the arena ---------------------------------------------------------------------------

        const int ArenaY = 608, Half = 24;

        void Setup()
        {
            world = gm.World;
            foreach (var c in gm.GetComponents<GoblinSpawner>()) c.enabled = false;   // only the goblins put here
            // Wild animals too, once that spawner exists (named, so this compiles with or without it).
            foreach (var c in gm.GetComponents<MonoBehaviour>()) if (c.GetType().Name == "WildlifeSpawner") c.enabled = false;
            gm.SetDevMode(false);
            int cx = 5000, cz = 5000, size = WorldSettings.ChunkSize;
            for (int x = (cx - Half - 2) / size; x <= (cx + Half + 2) / size; x++)
                for (int z = (cz - Half - 2) / size; z <= (cz + Half + 2) / size; z++) world.GetChunk(x, z);
            for (int x = -Half; x <= Half; x++)
                for (int z = -Half; z <= Half; z++)
                {
                    world.SetBlock(cx + x, ArenaY, cz + z, BlockType.Stone);
                    for (int y = 1; y <= 5; y++) world.SetBlock(cx + x, ArenaY + y, cz + z, BlockType.Air);
                }
            centre = new Vector3(cx + 0.5f, ArenaY + 1.001f, cz + 0.5f);
            Hold(centre);
        }

        void Hold(Vector3 feet)
        {
            gm.Player.Teleport(feet);
            gm.Player.Health.SetCurrent(PlayerHealth.Max);
        }

        void Wall(int x0, int z0, int x1, int z1, int height, BlockType type = BlockType.Glass)
        {
            for (int x = x0; x <= x1; x++)
                for (int z = z0; z <= z1; z++)
                    for (int y = 1; y <= height; y++) world.SetBlock(5000 + x, ArenaY + y, 5000 + z, type);
        }

        IEnumerator Clear()
        {
            for (int i = Goblin.All.Count - 1; i >= 0; i--) if (Goblin.All[i] != null) Destroy(Goblin.All[i].gameObject);
            for (int i = Bolt.All.Count - 1; i >= 0; i--) if (Bolt.All[i] != null) Destroy(Bolt.All[i].gameObject);
            for (int x = -Half; x <= Half; x++)
                for (int z = -Half; z <= Half; z++)
                    for (int y = 1; y <= 5; y++)
                        if (world.GetBlock(5000 + x, ArenaY + y, 5000 + z) != BlockType.Air) world.SetBlock(5000 + x, ArenaY + y, 5000 + z, BlockType.Air);
            Hold(centre);
            yield return null;
            yield return null;
        }

        Goblin Put(GoblinKind kind, Vector3 offset, int seed)
        {
            Random.InitState(seed);
            var g = Goblin.Spawn(kind, centre + offset);
            g.transform.rotation = Quaternion.LookRotation(-new Vector3(offset.x, 0f, offset.z));
            damage = 0;
            hits.Clear();
            return g;
        }

        /// <summary>Runs the game for some seconds; each frame the player is put where 'player' says (null: stays) and
        /// 'look' sees the frame. Damage the player took is counted, then healed so nobody dies.</summary>
        IEnumerator Run(float seconds, Goblin g, System.Func<float, Vector3?> player, System.Action<float> look)
        {
            Vector3 feet = gm.Player.transform.position;
            for (float t = 0f; t < seconds; t += Dt)
            {
                var want = player?.Invoke(t);
                if (want.HasValue) feet = want.Value;
                Hold(feet);
                yield return null;
                int lost = PlayerHealth.Max - gm.Player.Health.Current;
                if (lost > 0) { damage += lost; hits.Add((t, lost)); }
                look?.Invoke(t);
                if (g == null) yield break;
            }
        }

        static float Flat(Vector3 a, Vector3 b) { a.y = 0f; b.y = 0f; return Vector3.Distance(a, b); }
        static float Around(Vector3 centre, Vector3 p) => Mathf.Atan2(p.x - centre.x, p.z - centre.z) * Mathf.Rad2Deg;

        bool InsideBlock(Goblin g)
        {
            var p = g.transform.position;
            if (float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsNaN(p.z)) return true;
            for (int y = Mathf.FloorToInt(p.y + 0.05f); y <= Mathf.FloorToInt(p.y + Goblin.Height - 0.05f); y++)
                if (BlockInfo.IsSolid(world.GetBlock(Mathf.FloorToInt(p.x), y, Mathf.FloorToInt(p.z)))) return true;
            return false;
        }

        /// <summary>State changes as (time, state). Flags a glitch: going A, B, back to A within 0.3 s.</summary>
        sealed class States
        {
            public readonly List<(float t, string s)> List = new List<(float, string)>();
            public void See(float t, string s) { if (List.Count == 0 || List[List.Count - 1].s != s) List.Add((t, s)); }
            public int Count(string s) { int n = 0; foreach (var e in List) if (e.s == s) n++; return n; }
            public float First(string s) { foreach (var e in List) if (e.s == s) return e.t; return -1f; }
            public bool Flicker()
            {
                for (int i = 2; i < List.Count; i++)
                    if (List[i].s == List[i - 2].s && List[i].t - List[i - 2].t < 0.3f) return true;
                return false;
            }
            public override string ToString()
            {
                var sb = new System.Text.StringBuilder();
                foreach (var e in List) sb.Append(e.t.ToString("0.00")).Append(' ').Append(e.s).Append(", ");
                return sb.ToString();
            }
        }

        // ---- settings ----------------------------------------------------------------------------

        IEnumerator Settings()
        {
            Check(CombatSettings.SpearHealth > CombatSettings.BowHealth && CombatSettings.BowHealth > CombatSettings.BomberHealth &&
                  CombatSettings.EliteHealth >= 2 * CombatSettings.SpearHealth,
                  "health: elite, spearman, bowman, TNT, from most to least");
            Check(GoblinBrain.For(GoblinKind.Warrior) is SpearmanBrain && GoblinBrain.For(GoblinKind.Crossbowman) is BowmanBrain &&
                  GoblinBrain.For(GoblinKind.Bomber) is TntBrain && GoblinBrain.For(GoblinKind.Elite) is EliteBrain, "each kind gets its own brain");
            Check((int)GoblinKind.Elite == 3, "the elite is added at the end of the kinds (saved and sent numbers unchanged)");
            yield break;
        }

        // ---- 1. spearman ------------------------------------------------------------------------

        IEnumerator Spearman()
        {
            // Notices at 10 blocks, not at 12.
            var g = Put(GoblinKind.Warrior, new Vector3(12f, 0f, 0f), 11);
            bool sawFar = false;
            yield return Run(1f, g, null, t => sawFar |= g.Hunting);
            Check(!sawFar, "spearman: does not notice you 12 blocks away");
            g.transform.position = centre + new Vector3(9f, 0f, 0f);
            bool sawNear = false;
            yield return Run(0.3f, g, null, t => sawNear |= g.Hunting);
            Check(sawNear, "spearman: notices you 9 blocks away");

            // Walks up and swings, on its cooldown.
            var swings = new List<float>();
            int seen = g.Swings;
            float reached = -1f;
            yield return Run(6f, g, null, t =>
            {
                if (reached < 0f && Flat(g.transform.position, centre) < 1.8f) reached = t;
                if (g.Swings != seen) { seen = g.Swings; swings.Add(t); }
            });
            float minGap = 99f;
            for (int i = 1; i < swings.Count; i++) minGap = Mathf.Min(minGap, swings[i] - swings[i - 1]);
            Check(reached >= 0f && reached < 3.5f, $"spearman: walks up to you (in reach after {reached:0.00} s)");
            Check(swings.Count >= 3 && swings.Count <= 7 && minGap >= CombatSettings.Spear.Every - 0.02f, $"spearman: thrusts {swings.Count} times in 6 s, never faster than every {CombatSettings.Spear.Every} s (closest {minGap:0.00} s)");
            Check(damage > 0, $"spearman: its thrusts hurt you ({damage} half-hearts)");

            // Chases you when you walk away (2.5 blocks a second, it walks 3.1).
            yield return Clear();
            g = Put(GoblinKind.Warrior, new Vector3(4f, 0f, 0f), 12);
            yield return Run(4f, g, t => centre + new Vector3(-2.5f * t, 0f, 0f), null);
            float gap = Flat(g.transform.position, gm.Player.transform.position);
            Check(gap < 2.2f && g.Hunting, $"spearman: chases you as you walk away ({gap:0.0} blocks behind after 4 s)");
            Check(!InsideBlock(g), "spearman: never ends up inside a block");
        }

        IEnumerator SpearmanWall()
        {
            // A glass wall (you can see through it, too high to hop) between you: it finds the way round.
            Wall(3, -3, 3, 3, 2);
            var g = Put(GoblinKind.Warrior, new Vector3(6f, 0f, 0.3f), 13);
            float reached = -1f;
            yield return Run(10f, g, null, t => { if (reached < 0f && Flat(g.transform.position, centre) < 2f) reached = t; });
            Check(reached >= 0f && g.Unstucks >= 1, $"spearman: gets round a wall too high to hop (reached you after {reached:0.0} s, sidestepped {g.Unstucks}x)");
            Check(!InsideBlock(g), "spearman: not stuck in the wall");
        }

        IEnumerator SpearmanWounded()
        {
            // At a third of its health it stops coming at you, keeps 6-10 blocks away and throws rocks.
            var g = Put(GoblinKind.Warrior, new Vector3(4f, 0f, 0f), 14);
            g.Hurt(g.MaxHealth - 6, Vector3.zero);
            var brain = (SpearmanBrain)g.Brain;
            var throws = new List<float>();
            int seen = g.Rocks, swingsBefore = g.Swings;
            float sum = 0f; int n = 0;
            var states = new States();
            yield return Run(10f, g, null, t =>
            {
                states.See(t, g.Brain.State);
                if (g.Rocks != seen) { seen = g.Rocks; throws.Add(t); }
                if (t > 3f) { sum += Flat(g.transform.position, centre); n++; }
            });
            float mean = sum / Mathf.Max(1, n);
            float minGap = 99f;
            for (int i = 1; i < throws.Count; i++) minGap = Mathf.Min(minGap, throws[i] - throws[i - 1]);
            Check(g.Health == 6 && g.Brain.State != "chase" && g.Brain.State != "fight", $"spearman: wounded ({g.Health}/{g.MaxHealth}) it stops approaching (state {g.Brain.State})");
            Check(mean >= 5.5f && mean <= 11f, $"spearman: wounded, keeps its distance (on average {mean:0.0} blocks)");
            Check(throws.Count >= 2 && throws.Count <= 4, $"spearman: wounded, throws rocks ({throws.Count} in 10 s)");
            Check(throws.Count > 0 && throws[0] >= 1.3f && minGap >= 3.3f, $"spearman: no rock spam (first after {(throws.Count > 0 ? throws[0] : -1f):0.0} s, then at least {minGap:0.0} s apart)");
            Check(g.Swings == swingsBefore, "spearman: wounded, it doesn't come in to swing");
            Check(!states.Flicker() && states.Count("chase") == 0, $"spearman: wounded, no flickering ({states})");
            Check(!InsideBlock(g), "spearman: wounded, never inside a block");
            yield break;
        }

        IEnumerator Rocks()
        {
            // Standing still, a rock hits you.
            var g = Put(GoblinKind.Warrior, new Vector3(7f, 0f, 0f), 15);
            g.Hurt(g.MaxHealth - 6, Vector3.zero);
            yield return Run(8f, g, null, null);
            int rocks = g.Rocks;
            Check(rocks >= 1 && damage >= 2, $"rocks: hit you if you stand still ({rocks} thrown, {damage} half-hearts)");

            // Step aside when it lets go (walking pace) and they all miss: arm up first, then a slow arc.
            yield return Clear();
            g = Put(GoblinKind.Warrior, new Vector3(7f, 0f, 0f), 16);
            g.Hurt(g.MaxHealth - 6, Vector3.zero);
            int seen = g.Rocks;
            float dodgeUntil = -1f, side = 1f, windup = 0f;
            Vector3 at = centre;
            bool sawWindup = false;
            yield return Run(10f, g, t =>
            {
                if (g.Rocks != seen) { seen = g.Rocks; dodgeUntil = t + 1.2f; side = -side; }
                if (t < dodgeUntil) at += new Vector3(0f, 0f, 4.5f * side * Dt);
                return at;
            }, t => { if (g.Windup >= 0f) { sawWindup = true; windup = Mathf.Max(windup, g.Windup); } });
            Check(sawWindup && windup >= 0.5f, $"rocks: it raises its arm for {windup:0.00} s before each throw");
            Check(g.Rocks >= 2 && damage == 0, $"rocks: dodged by walking aside as it throws ({g.Rocks} thrown, {damage} half-hearts)");
        }

        // ---- 2. bowman ---------------------------------------------------------------------------

        IEnumerator Bowman()
        {
            var g = Put(GoblinKind.Crossbowman, new Vector3(10f, 0f, 0f), 21);
            Vector3 last = g.transform.position;
            int moving = 0, frames = 0, flips = 0;
            float lastSide = 0f, sum = 0f;
            int shotsSeen = g.Shots;
            var shots = new List<float>();
            yield return Run(16f, g, null, t =>
            {
                Vector3 p = g.transform.position;
                Vector3 v = (p - last) / Dt; v.y = 0f;
                last = p;
                if (t < 0.3f) return;
                frames++;
                if (v.magnitude > 0.3f) moving++;
                Vector3 dir = centre - p; dir.y = 0f; dir.Normalize();
                float side = Vector3.Dot(v, new Vector3(dir.z, 0f, -dir.x));
                if (Mathf.Abs(side) > 0.8f)
                {
                    if (lastSide != 0f && Mathf.Sign(side) != Mathf.Sign(lastSide)) flips++;
                    lastSide = side;
                }
                sum += Flat(p, centre);
                if (g.Shots != shotsSeen) { shotsSeen = g.Shots; shots.Add(t); }
            });
            float mean = sum / Mathf.Max(1, frames);
            Check(moving == frames, $"bowman: never stands still in a fight (moving {moving} of {frames} frames)");
            Check(mean >= 7.5f && mean <= 12.5f, $"bowman: keeps its distance (on average {mean:0.0} blocks)");
            Check(flips >= 2, $"bowman: strafes and changes side ({flips} changes in 12 s)");
            float minGap = 99f;
            for (int i = 1; i < shots.Count; i++) minGap = Mathf.Min(minGap, shots[i] - shots[i - 1]);
            Check(shots.Count >= 3 && shots.Count <= 7 && minGap >= CombatSettings.Crossbow.Every - 0.05f, $"bowman: shoots bolts, one per reload ({shots.Count} in 12 s, at least {minGap:0.0} s apart)");
            Check(damage > 0, $"bowman: bolts hit you if you stand still ({damage} half-hearts)");
            Check(!InsideBlock(g), "bowman: never inside a block");
        }

        IEnumerator BowmanPressed()
        {
            // You walk at it: it backs off.
            var g = Put(GoblinKind.Crossbowman, new Vector3(9f, 0f, 0f), 22);
            Vector3 at = centre;
            float closest = 99f;
            var states = new States();
            yield return Run(5f, g, t =>
            {
                Vector3 to = g.transform.position - at; to.y = 0f;
                if (to.magnitude > 1.5f) at += to.normalized * 2f * Dt;
                return at;
            }, t => { states.See(t, g.Brain.State); if (t > 1f) closest = Mathf.Min(closest, Flat(g.transform.position, at)); });
            Check(states.Count("backoff") >= 1 && closest >= 4.5f, $"bowman: backs off when you come close (never nearer than {closest:0.0} blocks)");
            Check(!states.Flicker() && states.List.Count <= 12, $"bowman: no flickering between backing off and strafing ({states})");
        }

        IEnumerator BowmanCornered()
        {
            // Backed against a wall while you walk in: it slides along the wall instead of freezing.
            Wall(12, -8, 12, 8, 3, BlockType.Stone);
            var g = Put(GoblinKind.Crossbowman, new Vector3(10f, 0f, 0f), 23);
            Vector3 at = centre, last = g.transform.position;
            int moving = 0, frames = 0;
            yield return Run(6f, g, t =>
            {
                Vector3 to = g.transform.position - at; to.y = 0f;
                if (to.magnitude > 2.5f) at += to.normalized * 2f * Dt;
                return at;
            }, t =>
            {
                Vector3 v = (g.transform.position - last) / Dt; v.y = 0f; last = g.transform.position;
                if (t < 0.3f) return;
                frames++;
                if (v.magnitude > 0.3f) moving++;
            });
            Check(moving >= frames * 0.8f, $"bowman: against a wall it keeps moving, but for the moment it aims (moving {moving} of {frames} frames, sidestepped {g.Unstucks}x)");
            Check(!InsideBlock(g), "bowman: not pushed into the wall");
        }

        // ---- 3. TNT goblin -----------------------------------------------------------------------

        IEnumerator TntCharge()
        {
            var g = Put(GoblinKind.Bomber, new Vector3(7f, 0f, 0f), 31);
            Vector3 start = g.transform.position;
            var states = new States();
            float movedEarly = 0f, chargeDist = 0f, chargeTime = 0f, litAt = -1f, litDist = 0f, tellTime = 0f;
            Vector3 last = start;
            float exploded = -1f;
            yield return Run(8f, g, null, t =>
            {
                if (g == null) { exploded = t; return; }
                states.See(t, g.Brain.State);
                Vector3 p = g.transform.position;
                if (t < 1.3f) movedEarly = Mathf.Max(movedEarly, Flat(p, start));
                if (g.Brain.State == "charge") { chargeDist += Flat(p, last); chargeTime += Dt; }
                if (g.Tell) tellTime += Dt;
                if (litAt < 0f && g.Fuse >= 0f) { litAt = t; litDist = Flat(p, centre); }
                last = p;
            });
            if (exploded < 0f && g == null) exploded = 0f;
            float charge = states.First("charge");
            Check(states.List.Count > 0 && states.List[0].s == "hesitate" && movedEarly < 0.3f, $"TNT: stops when it sees you (moved {movedEarly:0.00} blocks in the first 1.3 s)");
            Check(tellTime >= 0.85f, $"TNT: crouches and flashes for {tellTime:0.00} s before it runs");
            Check(charge >= 1.35f, $"TNT: the charge starts after a noticeable delay ({charge:0.00} s)");
            Check(chargeTime > 0f && chargeDist / chargeTime >= 4f, $"TNT: then runs at you ({(chargeTime > 0f ? chargeDist / chargeTime : 0f):0.0} blocks a second)");
            Check(litAt >= 0f && litDist <= 2.4f, $"TNT: lights its fuse next to you ({litDist:0.0} blocks)");
            Check(g == null && damage > 0, $"TNT: and blows up as before ({damage} half-hearts; {states})");
            Check(!states.Flicker(), "TNT: no flickering between states");
        }

        IEnumerator TntEscape()
        {
            // Run off once the fuse is lit: no blast from out of reach; it calms down, gets ready and comes again.
            var g = Put(GoblinKind.Bomber, new Vector3(7f, 0f, 0f), 32);
            var states = new States();
            Vector3 at = centre;
            bool escaped = false;
            float escapeAt = -1f;
            yield return Run(3.5f, g, t =>
            {
                if (!escaped && g != null && g.Fuse >= 0f)
                {
                    escaped = true; escapeAt = t;
                    Vector3 away = centre - g.transform.position; away.y = 0f;
                    at = g.transform.position + away.normalized * 8f;
                }
                return at;
            }, t => { if (g != null) states.See(t, g.Brain.State); });
            Check(escaped && g != null && g.Fuse < 0f && damage == 0, $"TNT: no blast once you are out of reach (fuse out, {damage} half-hearts)");
            Check(states.Count("recover") >= 1, "TNT: calms down after you escape");
            int prepares = states.Count("prepare");
            yield return Run(8f, g, null, t => { if (g != null) states.See(3.5f + t, g.Brain.State); });   // times go on from the first run
            Check(states.Count("prepare") > prepares && states.Count("charge") >= 2, "TNT: gets ready and charges again");
            float second = -1f;
            for (int i = 0; i < states.List.Count; i++) if (states.List[i].s == "prepare" && states.List[i].t > escapeAt) { second = states.List[i].t; break; }
            Check(second - escapeAt >= 1.3f, $"TNT: waits {second - escapeAt:0.0} s before getting ready again");
            Check(g == null && damage > 0, "TNT: and blows up when it reaches you the second time");
            Check(!states.Flicker(), $"TNT: no flickering between states ({states})");
        }

        IEnumerator TntHit()
        {
            // Hit it during its fuse: the fuse goes out and it recovers instead of blowing up.
            var g = Put(GoblinKind.Bomber, new Vector3(6f, 0f, 0f), 33);
            bool hit = false;
            float hitAt = -1f;
            var states = new States();
            yield return Run(3.5f, g, null, t =>
            {
                if (g == null) return;
                states.See(t, g.Brain.State);
                if (!hit && g.Fuse >= 0f)
                {
                    hit = true; hitAt = t;
                    Vector3 away = g.transform.position - centre; away.y = 0f;
                    g.Hurt(2, away.normalized * 8f + Vector3.up * 3f);
                }
            });
            Check(hit && g != null && damage == 0 && states.Count("recover") >= 1, $"TNT: hitting it puts its fuse out ({states})");
        }

        IEnumerator TntKeptAway()
        {
            // You always stay 6 blocks ahead: it never lights its fuse or blows up from there, and its
            // charge / recover / prepare cycle runs without glitches.
            var g = Put(GoblinKind.Bomber, new Vector3(6f, 0f, 0f), 34);
            var states = new States();
            bool lit = false;
            Vector3 way = Vector3.left;
            yield return Run(14f, g, t =>
            {
                Vector3 p = g.transform.position; p.y = centre.y;
                Vector3 home = centre - p; home.y = 0f;
                if (home.magnitude > 1f) way = home.normalized;
                return p + way * 6f;
            }, t => { if (g == null) return; states.See(t, g.Brain.State); lit |= g.Fuse >= 0f; });
            Check(g != null && !lit && damage == 0, "TNT: no fuse and no blast while you stay out of reach");
            Check(states.Count("charge") >= 2 && states.Count("charge") <= 3 && states.Count("recover") >= 1,
                  $"TNT: a charge that doesn't reach you ends, it rests, then tries again ({states})");
            Check(!states.Flicker(), "TNT: no flickering between states");
        }

        IEnumerator TntLosesYou()
        {
            // Switch on dev mode mid-charge: after a moment it forgets you and stands down (no fuse, no flashing).
            var g = Put(GoblinKind.Bomber, new Vector3(8f, 0f, 0f), 35);
            yield return Run(1.6f, g, null, null);
            bool charging = g != null && (g.Brain.State == "prepare" || g.Brain.State == "charge");
            gm.SetDevMode(true);
            yield return Run(4.5f, g, null, null);
            gm.SetDevMode(false);
            Check(charging && g != null && g.Brain.State == "idle" && g.Fuse < 0f && !g.Tell, $"TNT: stands down when it loses you (state {(g != null ? g.Brain.State : "gone")})");
        }

        // ---- 4. elite ----------------------------------------------------------------------------

        IEnumerator Elite()
        {
            var sides = new HashSet<float>();
            int runs = 3, straight = 0;
            for (int run = 0; run < runs; run++)
            {
                yield return Clear();
                var g = Put(GoblinKind.Elite, Quaternion.Euler(0f, run * 120f, 0f) * new Vector3(8f, 0f, 0f), 41 + run);
                var brain = (EliteBrain)g.Brain;
                var states = new States();
                var swingAngles = new List<float>();
                var swingTimes = new List<float>();
                int seen = g.Swings;
                float round = 0f, unwrapped = 0f, lastA = Around(centre, g.transform.position);
                float circleSum = 0f, circleTime = 0f;
                int circleFrames = 0;
                yield return Run(16f, g, null, t =>
                {
                    string s = brain.State;
                    if (s == "circle" && (states.List.Count == 0 || states.List[states.List.Count - 1].s != "circle")) sides.Add(brain.Side);
                    states.See(t, s);
                    Vector3 p = g.transform.position;
                    float a = Around(centre, p);
                    float turn = Mathf.DeltaAngle(lastA, a);
                    unwrapped += turn; lastA = a;
                    if (s == "circle") round += Mathf.Abs(turn);   // it picks a new way round each time: those must not cancel out
                    if (s == "circle") { circleSum += Flat(p, centre); circleTime += Dt; circleFrames++; }
                    if (g.Swings != seen) { seen = g.Swings; swingAngles.Add(unwrapped); swingTimes.Add(t); }
                });
                float spread = 0f;
                for (int i = 0; i < swingAngles.Count; i++)
                    for (int j = i + 1; j < swingAngles.Count; j++) spread = Mathf.Max(spread, Mathf.Abs(Mathf.DeltaAngle(swingAngles[i], swingAngles[j])));
                float minGap = 99f;
                for (int i = 1; i < swingTimes.Count; i++) minGap = Mathf.Min(minGap, swingTimes[i] - swingTimes[i - 1]);
                float circleDist = circleSum / Mathf.Max(1, circleFrames);
                if (states.Count("circle") == 0) straight++;
                string tag = $"elite run {run + 1}:";
                Check(states.Count("circle") >= 1 && circleTime >= 1.5f, $"{tag} circles you ({circleTime:0.0} s of circling; {states})");
                Check(circleTime == 0f || (circleDist >= 2.3f && circleDist <= 4.2f), $"{tag} circles within striking range (on average {circleDist:0.0} blocks)");
                Check(round >= 120f, $"{tag} moves round you ({round:0} degrees of circling)");
                Check(swingAngles.Count >= 3 && spread >= 45f, $"{tag} attacks from different directions ({swingAngles.Count} swings, {spread:0} degrees apart at most)");
                Check(minGap >= CombatSettings.Elite.Every - 0.02f, $"{tag} swings no faster than its cooldown (closest {minGap:0.00} s)");
                Check(damage > 0, $"{tag} its swings hurt ({damage} half-hearts)");
                Check(!states.Flicker(), $"{tag} no flickering between states");
                Check(!InsideBlock(g), $"{tag} never inside a block");
            }
            Check(sides.Count == 2, "elite: circles both clockwise and anticlockwise");
            Check(straight < runs, "elite: does not just run straight at you");
        }

        // ---- joined games ------------------------------------------------------------------------

        IEnumerator Remote()
        {
            var g = Goblin.SpawnRemote(GoblinKind.Elite, 777, centre + new Vector3(3f, 0f, 0f));
            g.ApplyRemote(0, centre + new Vector3(3f, 0f, 0f), 0f, true, true, true, 20, -1f);
            Check(g.Remote && g.Kind == GoblinKind.Elite && g.Swinging && g.Health == 20, "a joined game's copy shows the host's swing and health");
            yield return null;
        }
    }
}
