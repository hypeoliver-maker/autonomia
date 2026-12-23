using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// "-bandtest [-bandpart social|party|camps|caves] [-bandshots FOLDER]": goblins living together, in the built game.
    /// social: shouting, helping, fleeing and joining on a flat arena. party: real search parties in a real forest and on
    /// the plains. camps: real camps in natural caves. caves: how many camps there are and who lives in them.
    /// </summary>
    public sealed class GoblinBandTests : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-bandtest") >= 0) new GameObject("Goblin band tests").AddComponent<GoblinBandTests>();
        }

        const float Dt = 1f / 60f;
        int passed, failed;
        string shots;
        GameManager gm;
        VoxelWorld world;
        GoblinSpawner spawner;

        void Check(bool ok, string what) { if (ok) passed++; else failed++; Debug.Log((ok ? "[Band] PASS " : "[Band] FAIL ") + what); }
        static void Note(string what) => Debug.Log("[Band] " + what);
        static string Arg(string name) { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, name); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }

        IEnumerator Start()
        {
            while (GameManager.Instance == null) yield return null;
            yield return null;
            gm = GameManager.Instance;
            string part = Arg("-bandpart");
            shots = Arg("-bandshots");
            if (shots != null) Directory.CreateDirectory(shots);
            // -bandseed N: other dice, to see how often something goes wrong (runs side by side need different numbers).
            int seed = int.TryParse(Arg("-bandseed"), out int n) ? n : 7;
            var info = SaveSystem.Create("bandtest-" + (part ?? "all") + seed, 12345);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(2f);
            world = gm.World;
            spawner = gm.GetComponent<GoblinSpawner>();
            gm.GetComponent<WildlifeSpawner>().enabled = false;
            gm.GetComponent<AnimalSpawner>().enabled = false;
            Random.InitState(seed);
            Time.captureDeltaTime = Dt;
            var parts = new Dictionary<string, System.Func<IEnumerator>> { ["social"] = Social, ["party"] = Party, ["camps"] = Camps, ["caves"] = Caves };
            foreach (var kv in parts)
            {
                if (part != null && part != kv.Key) continue;
                var e = kv.Value();
                var stack = new Stack<IEnumerator>();
                stack.Push(e);
                while (stack.Count > 0)
                {
                    object step;
                    try { if (!stack.Peek().MoveNext()) { stack.Pop(); continue; } step = stack.Peek().Current; }
                    catch (System.Exception ex) { Debug.LogException(ex); failed++; break; }
                    if (step is IEnumerator inner) stack.Push(inner); else yield return step;
                }
                Clear();
                yield return null;
            }
            Debug.Log($"[Band] FINISHED passed={passed} failures={failed}");
            Time.captureDeltaTime = 0f;
            gm.ExitToTitle();
            yield return null;
            SaveSystem.Delete(info);
            Application.Quit(failed == 0 ? 0 : 1);
        }

        void Clear()
        {
            GoblinBand.CloseAll();
            for (int i = Goblin.All.Count - 1; i >= 0; i--) if (Goblin.All[i] != null) { var g = Goblin.All[i].gameObject; g.SetActive(false); Destroy(g); }
            for (int i = Bolt.All.Count - 1; i >= 0; i--) if (Bolt.All[i] != null) Destroy(Bolt.All[i].gameObject);
        }

        void Shot(string name, Vector3 from, Vector3 at, float fov = 50f) => SpiderTests.Shot(shots, name, from, at, fov);

        bool Buried(Goblin g)
        {
            var p = g.transform.position;
            return BlockInfo.IsSolid(world.GetBlock(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y + .1f), Mathf.FloorToInt(p.z))) ||
                   BlockInfo.IsSolid(world.GetBlock(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y + 1.1f), Mathf.FloorToInt(p.z)));
        }

        // ---- on the arena -------------------------------------------------------------------------------------------------------

        const int Y = 608, C = 5000, Half = 34;
        internal static Vector3 At(float x, float z) => new Vector3(C + .5f + x, Y + 1.001f, C + .5f + z);

        void Arena() { spawner.enabled = false; Arena(world); }

        internal static void Arena(VoxelWorld world)
        {
            int s = Chunk.S;
            for (int x = (C - Half - 2) / s; x <= (C + Half + 2) / s; x++) for (int z = (C - Half - 2) / s; z <= (C + Half + 2) / s; z++) world.GetChunk(x, z);
            for (int x = -Half; x <= Half; x++)
                for (int z = -Half; z <= Half; z++) { world.SetBlock(C + x, Y, C + z, BlockType.Stone); for (int y = 1; y <= 5; y++) world.SetBlock(C + x, Y + y, C + z, BlockType.Air); }
        }

        void Block(int x0, int z0, int x1, int z1, BlockType t) { for (int x = x0; x <= x1; x++) for (int z = z0; z <= z1; z++) for (int y = 1; y <= 4; y++) world.SetBlock(C + x, Y + y, C + z, t); }

        GoblinBand Band(bool roams, Vector3 at, params GoblinKind[] kinds)
        {
            var b = new GoblinBand(roams, at);
            for (int i = 0; i < kinds.Length; i++) { var g = Goblin.Spawn(kinds[i], at + Quaternion.Euler(0, i * 72, 0) * Vector3.forward * 1.6f); g.Shy = false; b.Add(g); }
            return b;
        }

        IEnumerator Run(float seconds, Vector3 player, bool visible, System.Func<bool> until = null, System.Action look = null)
        {
            for (float t = 0; t < seconds; t += Dt)
            {
                gm.Player.DevMode = !visible;
                gm.Player.Teleport(player);
                gm.Player.Health.SetCurrent(PlayerHealth.Max);
                if (!spawner.enabled) GoblinBand.TickAll(world, WorldPlayers.All(), Dt);
                yield return null;
                look?.Invoke();
                if (until != null && until()) yield break;
            }
        }

        IEnumerator Social()
        {
            Arena();
            gm.Player.Teleport(At(0, 0));
            yield return null;

            // A shout: only one can see the player (a wall hides the other two); both come, a moment later.
            Block(-6, 9, 2, 9, BlockType.Stone);
            var b = Band(false, At(-2, 14), GoblinKind.Warrior, GoblinKind.Warrior, GoblinKind.Crossbowman);
            b.Members[0].transform.position = At(6, 9);
            b.Members[0].Social.Until = b.Members[0].Now + 60;
            float told1 = -1, told2 = -1, saw = -1, now = 0;
            bool shout = false; string trail = "";
            var g0 = b.Members[0]; var g1 = b.Members[1]; var g2 = b.Members[2];
            yield return Run(9f, At(4, 0), true, null, () =>
            {
                now += Dt;
                if ((int)now != (int)(now - Dt)) trail += $"\n   {now:0} s: " + string.Join("  ", b.Members.ConvertAll(m => $"({m.transform.position.x - C - .5f:0.0}, {m.transform.position.z - C - .5f:0.0}){(m.Hunting ? "H" : m.HasQuarry ? "q" : "-")}"));
                if (saw < 0 && g0.Hunting) saw = now;
                shout |= g0.Shouting;
                if (told1 < 0 && g1.HasQuarry && !g1.Hunting) told1 = now;
                if (told2 < 0 && g2.HasQuarry && !g2.Hunting) told2 = now;
            });
            Check(saw >= 0 && shout && b.Shouts == 1, $"the one that sees you shouts, once (saw at {saw:0.0} s, {b.Shouts} shouts)");
            Check(told1 > saw && told2 > saw && told1 - saw < 1.5f && told2 - saw < 1.5f, $"its friends behind the wall hear it a moment later ({told1 - saw:0.00} and {told2 - saw:0.00} s)");
            Check(g1.Hunting && Vector3.Distance(g1.transform.position, At(4, 0)) < 4f, $"and find their way round the wall to you ({Vector3.Distance(g1.transform.position, At(4, 0)):0.0} blocks away)" + (g1.Hunting ? "" : " not hunting") + trail);
            // The player is gone: they look for him, then go home.
            // One that only heard about him first walks to the spot (up to 14 s, Goblin.Hear).
            yield return Run(18f, At(-30, -30), false, () => b.Mood == BandMood.Search);
            Check(b.Mood == BandMood.Search, $"when you are gone they search ({b.Mood})");
            yield return Run(40f, At(-30, -30), false, () => b.Mood == BandMood.Calm);
            yield return Run(14f, At(-30, -30), false);
            float far = b.Members.Max(g => Vector3.Distance(g.transform.position, b.Home));
            Check(b.Mood == BandMood.Calm && far < 9f, $"then go back to their camp ({b.Mood}, at most {far:0.0} blocks from it)");
            Block(-6, 9, 2, 9, BlockType.Air);
            Clear(); yield return null;

            // Swordsmen come from more than one side.
            b = Band(false, At(0, 9), GoblinKind.Warrior, GoblinKind.Warrior, GoblinKind.Warrior);
            var angles = new List<float>();
            float spread = 0f, close = 9f;
            yield return Run(8f, At(0, 0), true, null, () =>
            {
                angles.Clear();
                foreach (var g in b.Members) { var d = g.transform.position - At(0, 0); if (d.magnitude < 3f) angles.Add(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg); }
                for (int i = 0; i < angles.Count; i++) for (int j = i + 1; j < angles.Count; j++) spread = Mathf.Max(spread, Mathf.Abs(Mathf.DeltaAngle(angles[i], angles[j])));
                if (angles.Count == 3) for (int i = 0; i < 3; i++) for (int j = i + 1; j < 3; j++) close = Mathf.Min(close, (b.Members[i].transform.position - b.Members[j].transform.position).magnitude);
            });
            Check(spread > 60f, $"three swordsmen spread round you ({spread:0} degrees)");
            Check(close > .35f, $"and don't stand inside each other (closest {close:0.00})");
            Clear(); yield return null;

            // The last one runs to another camp and brings them.
            b = Band(true, At(0, 6), GoblinKind.Warrior, GoblinKind.Warrior);
            var camp = Band(false, At(4, 30), GoblinKind.Warrior, GoblinKind.Crossbowman);
            camp.MakeCamp(world);
            var last = b.Members[0]; last.Shy = true;
            yield return Run(1.2f, At(0, 0), true);
            b.Members[1].Hurt(100, Vector3.zero);
            bool scared = false, away = false; float best = 0;
            yield return Run(14f, At(0, 0), true, () => last.Band == camp && camp.Members.All(g => g.HasQuarry), () =>
            {
                scared |= last.Scared;
                if (last.Scared) { best = Mathf.Max(best, Vector3.Distance(last.transform.position, At(0, 0))); if (shots != null && !away && best > 8f) { away = true; Shot("scared", last.transform.position + new Vector3(2f, 1.8f, 3f), last.transform.position + Vector3.up); } }
            });
            Check(scared && best > 10f, $"the last of a band gets scared and runs ({best:0.0} blocks away)");
            Check(last.Band == camp && camp.Members.Count == 3 && camp.Members.All(g => g.HasQuarry), $"to the next camp, and brings them along ({camp.Members.Count} in the camp, {camp.Members.Count(g => g.HasQuarry)} know)");
            yield return Run(12f, At(0, 0), true, () => camp.Members.Count(g => Vector3.Distance(g.transform.position, At(0, 0)) < 13f) == 3);
            Check(camp.Members.Count(g => Vector3.Distance(g.transform.position, At(0, 0)) < 13f) == 3, "and they come for you together");
            Clear(); yield return null;

            // Nobody to run to: a short panic, then it fights. One that isn't shy fights on.
            foreach (bool shy in new[] { true, false })
            {
                b = Band(true, At(0, 5), GoblinKind.Warrior, GoblinKind.Warrior);
                last = b.Members[0]; last.Shy = shy;
                yield return Run(1f, At(0, 0), true);
                b.Members[1].Hurt(100, Vector3.zero);
                scared = false; int swings = last.Swings;
                yield return Run(16f, At(0, 0), true, () => last.Swings > swings + 1, () => scared |= last.Scared);
                Check(scared == shy && last.Swings > swings, shy ? "with no friends near it panics, then turns and fights" : "one that isn't shy never runs");
                Clear(); yield return null;
            }

            // Alone and calm: looks for company.
            b = Band(true, At(-12, -10), GoblinKind.Crossbowman); b.Members[0].Shy = true;
            camp = Band(false, At(12, 12), GoblinKind.Warrior, GoblinKind.Bomber); camp.MakeCamp(world);
            last = b.Members[0];
            yield return Run(30f, At(-30, 30), false, () => last.Band == camp);
            Check(last.Band == camp && camp.Joined == 1, "a lonely goblin walks to a camp and joins it");
            // Life at the camp.
            int sat = 0, talked = 0; float strayed = 0;
            yield return Run(50f, At(-30, 30), false, null, () =>
            {
                sat = Mathf.Max(sat, camp.Members.Count(g => g.Sitting));
                talked += camp.Members.Any(g => g.Gesturing) ? 1 : 0;
                strayed = Mathf.Max(strayed, camp.Members.Max(g => Vector3.Distance(g.transform.position, camp.Home)));
            });
            // Whether two sit down together early is up to the dice: give a quiet camp a little longer.
            yield return Run(60f, At(-30, 30), false, () => talked > 30, () => { sat = Mathf.Max(sat, camp.Members.Count(g => g.Sitting)); talked += camp.Members.Any(g => g.Gesturing) ? 1 : 0; });
            Check(sat >= 2 && talked > 30 && camp.Fire != null, $"they sit round their fire ({sat} at once) and talk");
            Check(strayed < 10f, $"and stay near it (up to {strayed:0.0} blocks)");
            Clear(); yield return null;

            // How hard they are: standing still with an iron sword and no healing.
            foreach (var kinds in new[] { new[] { GoblinKind.Warrior, GoblinKind.Crossbowman }, new[] { GoblinKind.Warrior, GoblinKind.Crossbowman, GoblinKind.Warrior }, new[] { GoblinKind.Warrior, GoblinKind.Crossbowman, GoblinKind.Bomber, GoblinKind.Warrior, GoblinKind.Elite } })
            {
                b = Band(true, At(0, 9), kinds);
                int left = PlayerHealth.Max; float took = 0, next = 0;
                gm.Player.Health.SetCurrent(PlayerHealth.Max);
                for (; took < 45f && left > 2 && b.Members.Count > 0; took += Dt)
                {
                    gm.Player.DevMode = false; gm.Player.Teleport(At(0, 0));
                    GoblinBand.TickAll(world, WorldPlayers.All(), Dt);
                    yield return null;
                    left = gm.Player.Health.Current;
                    if (took < next) continue;
                    var hit = b.Members.Where(g => (g.transform.position - At(0, 0)).magnitude < Combat.AttackReach).OrderBy(g => (g.transform.position - At(0, 0)).sqrMagnitude).FirstOrDefault();
                    if (hit == null) continue;
                    next = took + Mathf.Max(.45f, Combat.AttackCooldown);
                    hit.Hurt(Combat.WeaponDamage((ushort)ItemId.IronSword), (hit.transform.position - At(0, 0)).normalized * 5f + Vector3.up * 3f);
                }
                Note($"balance: {kinds.Length} goblins against someone standing still with an iron sword: {kinds.Length - b.Members.Count} killed in {took:0.0} s, {left} of {PlayerHealth.Max} half-hearts left");
                Clear(); yield return null;
            }

            // Guards of a structure wake each other, but only in sight.
            Goblin Guard(float x, float z, int id) { var g = Goblin.Spawn(GoblinKind.Warrior, At(x, z)); g.GuardId = id; g.Post = At(x, z); g.Leash = 0.5f; return g; }
            Check(Guard(-30, 0, 0x30000005).SiteGuard && Guard(-30, 2, 5).SiteGuard && !Guard(-30, 4, 0x20000009).SiteGuard, "mine guards count as a structure's guards, camp goblins don't");
            Clear(); yield return null;
            Block(5, 16, 5, 19, BlockType.Stone);
            var near = Guard(0, 9, 1); var second = Guard(2, 17.5f, 2); var hidden = Guard(8, 17.5f, 3);
            bool woke = false, wokeHidden = false;
            yield return Run(2.4f, At(0, 0), true, null, () => { woke |= second.HasQuarry; wokeHidden |= hidden.HasQuarry; });
            Check(near.HasQuarry && woke && !wokeHidden, "a guard wakes the one it can see, not the one behind a wall");
            Block(5, 16, 5, 19, BlockType.Air);
        }

        // ---- search parties in the real world --------------------------------------------------------------------------------------

        IEnumerator Party()
        {
            spawner.enabled = false;
            var gen = world.Generator;
            // Who is in a party.
            var r = new System.Random(3);
            int elites = 0, all = 0, bad = 0; var sizes = new int[6]; var kinds = new int[6];
            for (int i = 0; i < 4000; i++)
            {
                var k = GoblinSpawner.Compose(r, r.Next(2, 6), true);
                sizes[k.Count]++; all += k.Count;
                foreach (var x in k) kinds[(int)x]++;
                if (!k.Contains(GoblinKind.Warrior) || !k.Exists(x => x == GoblinKind.Crossbowman || x == GoblinKind.Bowman) || k.Count < 2 || k.Count > 5 || k.Count(x => x == GoblinKind.Elite) > 1 || k.Count(x => x == GoblinKind.Wizard) > 1 || k.Count(x => x == GoblinKind.Bomber) > 2) bad++;
            }
            elites = kinds[3];
            Check(bad == 0 && sizes.Skip(2).All(n => n > 700), $"parties of 2-5, always a spearman and an archer ({string.Join("/", sizes.Skip(2))} of size 2/3/4/5)");
            Check(elites > 0 && elites < kinds[4] && kinds[4] < kinds[2] && kinds[2] < kinds[5] && kinds[1] * 2 < kinds[5] && elites < all * .05f, $"the elite is the rarest, bows are far more common than crossbows ({kinds[0]} spearmen, {kinds[5]} bows, {kinds[1]} crossbows, {kinds[2]} TNT, {kinds[4]} wizards, {elites} elites)");

            foreach (var want in new[] { Biome.OakForest, Biome.Plains })
            {
                bool Is(int x, int z) => gen.Biomes.At(x, z) == want && gen.Sample(x, z).Water < 0;
                int fx = 0, fz = 0;
                for (int x = 3000; x < 7000 && fx == 0; x += 40) for (int z = 3000; z < 8500; z += 40)
                    if (Is(x, z) && Is(x + 60, z) && Is(x - 60, z) && Is(x, z + 60) && Is(x, z - 60)) { fx = x; fz = z; break; }
                if (fx == 0) { Check(false, "found " + want); continue; }
                var spot = new Vector3(fx + .5f, gen.Height(fx, fz) + 1.01f, fz + .5f);
                gm.Player.DevMode = true;
                gm.Player.Teleport(spot);
                float from = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - from < 12f && !world.IsStreamed((fx + 85) / Chunk.S, (fz + 85) / Chunk.S)) yield return null;
                for (int i = 0; i < 240; i++) yield return null;
                gm.Player.DevMode = false;
                var me = WorldPlayers.All()[0];
                gm.Player.DevMode = true;
                GoblinBand band = null;
                for (int i = 0; i < 20 && band == null; i++) { band = spawner.SpawnParty(world, new List<WorldPlayer> { me }, me); yield return null; }
                Check(band != null, $"{want}: a party finds a place out of sight");
                if (band == null) continue;
                float dist = Vector3.Distance(band.Leader.transform.position, spot);
                Note($"{want}: {string.Join(", ", band.Members.Select(g => g.Kind))}, {dist:0} blocks away");
                Check(dist > 45f, $"{want}: far away ({dist:0} blocks)");
                Clear(); yield return null;

                // Five of them, followed for 2.5 minutes with nobody to see.
                GoblinBand Put()
                {
                    for (int i = 0; i < 60; i++)
                    {
                        var o = Random.insideUnitCircle * 25f;
                        if (!GoblinBand.SurfaceSpot(world, fx + (int)o.x, fz + (int)o.y, out var c)) continue;
                        var p = GoblinSpawner.PlaceParty(world, GoblinPath.Feet(c), new List<GoblinKind> { GoblinKind.Warrior, GoblinKind.Crossbowman, GoblinKind.Bomber, GoblinKind.Elite, GoblinKind.Crossbowman });
                        if (p != null) return p;
                    }
                    return null;
                }
                band = Put();
                Check(band != null && band.Leader.Kind == GoblinKind.Elite, $"{want}: the elite leads");
                if (band == null) continue;
                float walked = 0, apart = 0, longApart = 0, still = 0, longest = 0; int buried = 0, wet = 0, frames = 0, sat = 0, pictures = 0;
                float restShot = -1f, t0 = 0;
                Vector3 last = band.Leader.transform.position, first = last; float reach = 0;
                for (float t = 0; t < 150f; t += Dt)
                {
                    GoblinBand.TickAll(world, WorldPlayers.All(), Dt);
                    yield return null;
                    frames++;
                    if (band.Members.Count == 0) break;
                    var at = band.Leader.transform.position;
                    float step = Vector3.Distance(at, last); walked += step; last = at;
                    reach = Mathf.Max(reach, Vector3.Distance(at, first));
                    float wide = band.Members.Max(g => Vector3.Distance(g.transform.position, at));
                    apart = Mathf.Max(apart, wide);
                    longApart = wide > 11f ? longApart + Dt : 0f; longest = Mathf.Max(longest, longApart);
                    if (!band.Resting && step < .002f) still += Dt;
                    foreach (var g in band.Members)
                    {
                        if (Buried(g)) buried++;
                        var p = g.transform.position;
                        if (BlockInfo.IsLiquid(world.GetBlock(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y + .1f), Mathf.FloorToInt(p.z)))) wet++;
                    }
                    int now = band.Members.Count(g => g.Sitting);
                    sat = Mathf.Max(sat, now);
                    if (shots != null && !band.Resting && t > 6 + pictures * 9 && pictures < 4)
                    {
                        var dir = band.Leader.transform.forward;
                        Shot($"{want}-march{pictures}", at + dir * 5.5f + Vector3.Cross(dir, Vector3.up) * 2.2f + Vector3.up * 2.4f, at - dir * 1.2f + Vector3.up * .9f, 60f);
                        pictures++;
                    }
                    if (now >= 3 && restShot < 0) { restShot = t; t0 = t; }
                    if (shots != null && restShot >= 0 && t - t0 > 3f && band.Resting && restShot < 900)
                    {
                        restShot = 1000;
                        for (int k = 0; k < 3; k++) Shot($"{want}-rest{k}", band.Home + Quaternion.Euler(0, k * 120, 0) * new Vector3(0, 1.9f, 4.4f), band.Home + Vector3.up * .5f, 55f);
                    }
                }
                Check(band.Members.Count == 5, $"{want}: nobody gets lost or hurt on the way ({band.Members.Count} of 5)");
                Check(walked > 60f && reach > 14f, $"{want}: they roam ({walked:0} blocks walked, up to {reach:0} from the start, standing {still:0} s)");
                Check(longest < 12f, $"{want}: they stay together (at most {apart:0.0} apart, never longer than {longest:0.0} s over 11)");
                Check(buried == 0 && wet == 0, $"{want}: never inside a block or in water ({buried}, {wet} of {frames} frames)");
                if (band.Rests == 0)
                {
                    band.TryRest(world, band.Leader.transform.position);
                    for (float t = 0; t < 12f; t += Dt) { GoblinBand.TickAll(world, WorldPlayers.All(), Dt); yield return null; sat = Mathf.Max(sat, band.Members.Count(g => g.Sitting)); }
                    if (shots != null) for (int k = 0; k < 3; k++) Shot($"{want}-rest{k}", band.Home + Quaternion.Euler(0, k * 120, 0) * new Vector3(0, 1.9f, 4.4f), band.Home + Vector3.up * .5f, 55f);
                    Note($"{want}: asked to rest");
                }
                Check(sat >= 3, $"{want}: they take a break and sit round a fire ({sat} at once, {band.Rests} breaks)");
                // They find the player.
                var target = band.Leader.transform.position + band.Leader.transform.forward * 7f;
                if (GoblinPath.Ground(world, target + Vector3.up * 3f, 9, out var tc)) target = GoblinPath.Feet(tc);
                int most = 0, hurt = 0, pic = 0; float clock = 0;
                for (float t = 0; t < 16f; t += Dt)
                {
                    gm.Player.DevMode = false;
                    gm.Player.Teleport(target);
                    GoblinBand.TickAll(world, WorldPlayers.All(), Dt);
                    yield return null;
                    clock += Dt;
                    hurt += PlayerHealth.Max - gm.Player.Health.Current;
                    gm.Player.Health.SetCurrent(PlayerHealth.Max);
                    most = Mathf.Max(most, band.Members.Count(g => g.HasQuarry));
                    if (shots != null && pic < 3 && clock > .7f + pic * 2.5f && band.Members.Count > 0) { var mid = band.Members.Aggregate(Vector3.zero, (s, g) => s + g.transform.position) / band.Members.Count; Shot($"{want}-attack-eye{pic++}", target + Vector3.up * 1.62f, mid + Vector3.up); }
                }
                gm.Player.DevMode = true;
                Check(most >= 4 && hurt > 0, $"{want}: when one sees you they all come ({most} hunting, {hurt} half-hearts in 16 s)");
                Clear(); yield return null;
            }

            // The real clock: how often one turns up by itself.
            spawner.enabled = true;
            gm.Player.DevMode = false;
            float waited = 0, came = -1;
            Time.timeScale = 1f;
            spawner.PartyWait = 0f;
            yield return null; yield return null;
            var home = gm.Player.transform.position;
            for (int i = 0; i < 60 * 3; i++) yield return null;
            float wait = spawner.PartyWait;
            Check(wait > 120f && wait < 331f, $"the first party waits its time ({wait:0} s)");
            spawner.PartyWait = 3f;
            for (; waited < 40f && came < 0; waited += Dt)
            {
                gm.Player.Teleport(home); gm.Player.Health.SetCurrent(PlayerHealth.Max);
                yield return null;
                if (GoblinBand.All.Any(b => b.Roams && b.Members.Count >= 2)) came = waited;
            }
            Check(came >= 0 && spawner.PartyWait > 300f, $"then it comes by itself, and the next one is {spawner.PartyWait:0} s off");
        }

        // ---- caves --------------------------------------------------------------------------------------------------------------

        static readonly Vector3Int[] TierTwo = { new Vector3Int(3000, 222, 3000), new Vector3Int(3197, 301, 3331), new Vector3Int(3985, 289, 4655), new Vector3Int(4576, 282, 5648) };

        /// <summary>Natural cave floors in this height range, spread over the world.</summary>
        IEnumerator Floors(int count, int low, int high, List<Vector3> into)
        {
            var r = new System.Random(low);
            for (int tries = 0; tries < count * 5 && into.Count < count; tries++)
            {
                int x = 1500 + r.Next(7000), z = 1500 + r.Next(7000);
                gm.Player.Teleport(new Vector3(x, 620, z));
                yield return null;
                var here = into.Count;
                for (int k = 0; k < 40 && into.Count == here; k++)
                {
                    int px = x + r.Next(-18, 19), pz = z + r.Next(-18, 19);
                    world.GetChunk(px / Chunk.S, pz / Chunk.S);
                    for (int y = Mathf.Min(high, world.Generator.Height(px, pz) - 14); y > low; y--)
                        if (GoblinPath.Stands(world, new Vector3Int(px, y, pz)) && world.GetBlock(px, y - 1, pz) != BlockType.Planks && world.GetBlock(px, y + 2, pz) == BlockType.Air) { into.Add(GoblinPath.Feet(new Vector3Int(px, y, pz))); break; }
                }
            }
        }

        // The camps as they were before: one roll of 35% for a whole 40 x 40 column.
        int Before(Vector3 feet, HashSet<int> _)
        {
            int n = 0, cx = Mathf.FloorToInt(feet.x) / 40, cz = Mathf.FloorToInt(feet.z) / 40;
            for (int a = cx - 2; a <= cx + 2; a++) for (int b = cz - 2; b <= cz + 2; b++)
            {
                uint h = Noise.Mix(Noise.SubSeed(world.Seed, 140) ^ Noise.Mix((uint)a * 0x8da6b343u ^ (uint)b * 0xd8163841u));
                if ((h & 0xFFFF) / 65536f >= .35f) continue;
                int size = 2 + (int)((h >> 16) % 3u), mx = a * 40 + 8 + (int)((h >> 20) % 24u), mz = b * 40 + 8 + (int)((h >> 26) % 24u);
                var floors = new List<Vector3Int>();
                for (int oz = -4; oz <= 4; oz += 2) for (int ox = -4; ox <= 4; ox += 2)
                    for (int y = Mathf.Min(world.Generator.Height(mx + ox, mz + oz) - 8, Chunk.H - 3); y > 4; y--)
                        if (BlockInfo.IsSolid(world.GetBlock(mx + ox, y - 1, mz + oz)) && world.GetBlock(mx + ox, y, mz + oz) == BlockType.Air && world.GetBlock(mx + ox, y + 1, mz + oz) == BlockType.Air && world.GetBlock(mx + ox, y + 2, mz + oz) == BlockType.Air)
                            floors.Add(new Vector3Int(mx + ox, y, mz + oz));
                if (floors.Count > 0 && Vector3.Distance(GoblinPath.Feet(floors[(int)(Noise.Mix(h) % (uint)floors.Count)]), feet) <= 52f) n += size;
            }
            return n;
        }

        IEnumerator Caves()
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-nowalkways") >= 0) { CaveWalkways.Chance = 0f; }   // to compare (nothing down there is planned yet)
            spawner.enabled = false;
            gm.Player.DevMode = true;
            foreach (var (label, low, high, count) in new[] { ("tier 1", 345, 520, 12), ("tier 2", 170, 320, 40) })
            {
                var floors = new List<Vector3>();
                yield return Floors(count, low, high, floors);
                int camps = 0, goblins = 0, before = 0, with = 0, elites = 0;
                float worst = 0;
                foreach (var f in floors)
                {
                    gm.Player.Teleport(f);
                    for (int x = -4; x <= 4; x++) for (int z = -4; z <= 4; z++) { world.GetChunk(Mathf.FloorToInt(f.x) / Chunk.S + x, Mathf.FloorToInt(f.z) / Chunk.S + z); if (z == 4) yield return null; }
                    float t = Time.realtimeSinceStartup;
                    var found = spawner.CampsNear(world, f);
                    worst = Mathf.Max(worst, Time.realtimeSinceStartup - t);
                    camps += found.Count; if (found.Count > 0) with++;
                    foreach (var c in found) { goblins += c.kinds.Count; elites += c.kinds.Count(k => k == GoblinKind.Elite); }
                    before += Before(f, null);
                }
                float n = Mathf.Max(1, floors.Count);
                Note($"{label}: {floors.Count} caves, {camps / n:0.0} camps and {goblins / n:0.0} goblins within reach (before: {before / n:0.0}), {with} with a camp, {elites} elites, slowest look {worst * 1000:0} ms for 75 cells");
                if (low > 330) Check(floors.Count >= 8 && goblins / n > 4f && goblins > before * 3 && with >= n * .7f, $"tier 1 caves are goblin country: {goblins / n:0.0} goblins within reach, was {before / n:0.0}");
                else Check(floors.Count >= 8 && goblins > 0 && camps / n < 1.6f, $"tier 2 caves have a few: {goblins / n:0.0} goblins within reach, was {before / n:0.0}");
            }
        }

        IEnumerator Camps()
        {
            gm.Player.DevMode = true;
            spawner.enabled = false;
            var floors = new List<Vector3>();
            yield return Floors(5, 380, 500, floors);
            spawner.enabled = true;
            int visited = 0, withFire = 0, popped = 0, fought = 0, came = 0;
            foreach (var f in floors)
            {
                gm.Player.Teleport(f);
                float real = Time.realtimeSinceStartup;
                for (int i = 0; i < 300; i++) yield return null;
                gm.Player.DevMode = false;                               // camps settle only for players who take part
                var known = new HashSet<GoblinBand>();
                for (int i = 0; i < 60 * 12; i++)
                {
                    gm.Player.Teleport(f); gm.Player.Health.SetCurrent(PlayerHealth.Max);
                    yield return null;
                    foreach (var b in GoblinBand.All)
                        if (b.Members.Count > 0 && known.Add(b))
                            foreach (var g in b.Members) if (Vector3.Distance(g.transform.position, f) < 40f && Goblin.Sees(world, f + Vector3.up * 1.62f, g.transform.position + Vector3.up)) { popped++; break; }
                }
                gm.Player.DevMode = true;
                var camp = GoblinBand.All.Where(b => !b.Roams && b.Members.Count > 1 && b.Mood == BandMood.Calm).OrderBy(b => (b.Home - f).sqrMagnitude).FirstOrDefault();
                Note($"cave at {f}: {GoblinBand.All.Count} camps, {Goblin.All.Count} goblins ({Time.realtimeSinceStartup - real:0} s real)");
                if (camp == null) continue;
                visited++;
                // Watch them live for a while (nobody they could see), then walk in.
                int sat = 0, buried = 0; float strayed = 0;
                for (int i = 0; i < 60 * 25; i++)
                {
                    yield return null;
                    sat = Mathf.Max(sat, camp.Members.Count(g => g.Sitting));
                    foreach (var g in camp.Members) { if (Buried(g)) buried++; strayed = Mathf.Max(strayed, Vector3.Distance(g.transform.position, camp.Home)); }
                }
                if (camp.Fire != null && sat >= 1) withFire++;
                if (shots != null)
                    for (int k = 0; k < 6; k++)
                    {
                        var eye = camp.Home + Quaternion.Euler(0, k * 60, 0) * new Vector3(0, 1.7f, 4.6f);
                        if (Goblin.Sees(world, camp.Home + Vector3.up, eye) && world.GetBlock(Mathf.FloorToInt(eye.x), Mathf.FloorToInt(eye.y), Mathf.FloorToInt(eye.z)) == BlockType.Air) { Shot($"camp{visited}-{k}", eye, camp.Home + Vector3.up * .6f, 65f); if (k > 2) break; }
                    }
                int size = camp.Members.Count;
                Note($"  camp of {string.Join(", ", camp.Members.Select(g => g.Kind))}: {sat} sat at once, strayed {strayed:0.0}, {buried} frames inside a block");
                if (buried > 0 || strayed > 14f) Check(false, "camp goblins stay near the fire and out of the walls");
                var route = new List<Vector3Int>();
                var door = camp.Home;
                var around = new List<Vector3>();
                for (int k = 0; k < 24; k++) if (GoblinPath.Ground(world, camp.Home + Quaternion.Euler(0, k * 15, 0) * Vector3.forward * 8f, 4, out var c) && GoblinPath.Find(world, GoblinPath.Feet(c), camp.Home, 900, route)) around.Add(GoblinPath.Feet(c));
                if (around.Count == 0) continue;
                door = around[Random.Range(0, around.Count)];
                fought++;
                int know = 0;
                for (int i = 0; i < 60 * 12; i++)
                {
                    gm.Player.DevMode = false; gm.Player.Teleport(door); gm.Player.Health.SetCurrent(PlayerHealth.Max);
                    yield return null;
                    know = Mathf.Max(know, camp.Members.Count(g => g.HasQuarry));
                    if (shots != null && i == 150) Shot($"camp{visited}-eye", door + Vector3.up * 1.62f, camp.Members.Count > 0 ? camp.Members[0].transform.position + Vector3.up : camp.Home);
                }
                gm.Player.DevMode = true;
                Note($"  walked in from 8 blocks: {know} of {size} came");
                if (know >= Mathf.Min(size, 2)) came++;
                if (visited >= 3) break;
            }
            Check(visited >= 2, $"real caves have living camps ({visited} visited)");
            Check(withFire == visited, $"each with a fire and somebody sitting at it ({withFire})");
            Check(popped == 0, $"none appeared in plain sight ({popped})");
            Check(came == fought && fought > 0, $"walk in and the camp comes for you together ({came} of {fought})");
            // Dead stays dead, also after saving.
            var any = GoblinBand.All.FirstOrDefault(b => !b.Roams && b.Members.Count > 1);
            if (any != null)
            {
                int id = any.Members[0].GuardId;
                any.Members[0].Hurt(1000, Vector3.zero);
                yield return null;
                var saved = gm.CurrentWorld.Data.goblinCamps;
                Check(saved != null && saved.Count >= 3 && saved.Where((_, i) => i % 3 == 0).Contains((id - 0x20000000) / 8), "a killed camp goblin is written into the save");
                for (int i = 0; i < 60 * 8; i++) yield return null;
                Check(!Goblin.All.Any(g => g != null && g.GuardId == id), "and does not come back");
            }
        }
    }
}
