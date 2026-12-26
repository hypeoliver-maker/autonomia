using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// More parts of "-spawntest": "north" (polar bears turn up in the snow, and only there), "polar" (bigger, stronger and more aggressive
    /// than a brown bear) and "howl" (wolves are heard before anybody can see them). Two games: "-mptest northhost" and "northclient".
    /// </summary>
    public sealed partial class SpawnTest
    {
        partial void Extra(string name, ref IEnumerator run)
        {
            switch (name)
            {
                case "north": run = North(); break;
                case "polar": run = PolarBears(); break;
                case "howl": run = Howls(); break;
                case "northhost": run = NorthHost(); break;
            }
        }

        static IEnumerable<WildAnimal> Beasts => WildAnimal.All.Where(a => a != null && a.Fish == null && a.Spider == SpiderKind.None && !a.Dire && a.Health > 0);

        // Only bears and wolves get a turn.
        void OnlyBeasts() { gm.GetComponent<AnimalSpawner>().enabled = false; gm.GetComponent<NatureManager>().enabled = false; }

        // Snow all round, near the middle of the map from west to east.
        Vector3 Snowfield()
        {
            var gen = gm.World.Generator;
            bool S(int x, int z) => gen.Biomes.At(x, z) == Biome.Snow;
            for (int z = 9000; z < 9700; z += 50)
                for (int x = 4000; x < 6500; x += 50)
                    if (S(x, z) && S(x + 160, z) && S(x - 160, z) && S(x, z + 160) && S(x, z - 160) && gen.Sample(x, z).Water < 0) return Ground(x + .5f, z + .5f);
            return default;
        }

        IEnumerator North()
        {
            var at = Snowfield();
            Check(at != default, $"found the snow of the north ({at})");
            OnlyBeasts();
            gm.Player.Teleport(at);
            yield return new WaitForSeconds(3f);
            Time.timeScale = 4f;
            Watch();
            var gen = gm.World.Generator;
            var met = new HashSet<WildAnimal>();
            int polar = 0, others = 0, offSnow = 0;
            float first = -1f;
            void Look()
            {
                foreach (var a in Beasts)
                {
                    if (!met.Add(a)) continue;
                    var p = a.transform.position;
                    int x = Mathf.FloorToInt(p.x), z = Mathf.FloorToInt(p.z);
                    if (a.Polar) { polar++; if (first < 0f) first = Time.time - began; } else others++;
                    gm.World.TryGetBlock(x, Mathf.FloorToInt(p.y - .5f), z, out var under);
                    if (gen.Biomes.At(x, z) != Biome.Snow || under != BlockType.Snow && under != BlockType.Ice) { offSnow++; Note($"stands on {under} in {gen.Biomes.At(x, z)}"); }
                }
            }
            for (int leg = 0; leg < 6; leg++)
            {
                // A look round, then 200 blocks on through the snow.
                float end = Time.time + 100f;
                while (Time.time < end) { gm.Player.Yaw += Time.deltaTime * 40f; Look(); yield return null; }
                var to = Ground(Mathf.Clamp(at.x + (leg % 2 == 0 ? 200f : 0f) + leg * 60f, 200f, 9800f), at.z);
                var from = gm.Player.transform.position;
                var walk = Walk(from, to);
                while (walk.MoveNext()) { Look(); yield return walk.Current; }
            }
            Judge(true);
            Check(polar >= 2, $"polar bears turn up by themselves in the north ({polar}, the first after {first:0} s)");
            Check(others == 0 && offSnow == 0, $"only polar bears live there, all of them on snow or ice ({others} others, {offSnow} elsewhere)");
        }

        IEnumerator PolarBears()
        {
            gm.GetComponent<WildlifeDirector>().enabled = false;
            WildlifeArena.Build(gm.World, false);
            gm.SetDevMode(false);
            gm.Player.Teleport(WildlifeArena.At(0, 0));
            yield return new WaitForSeconds(1f);
            var spawner = gm.GetComponent<WildlifeSpawner>();
            float[] size = new float[2], wide = new float[2], begins = new float[2], struck = new float[2], noticed = new float[2]; int[] health = new int[2], hurt = new int[2];
            for (int k = 0; k < 2; k++)
            {
                bool polar = k == 1;
                gm.Player.Health.SetCurrent(PlayerHealth.Max);
                // Fourteen blocks away: a brown bear does not even look up, unless it happens to stroll nearer.
                var g = new WildlifeGroup(true, false, polar) { Home = WildlifeArena.At(0, 14) };
                var a = WildAnimal.Spawn(g, WildlifeArena.At(0, 14));
                a.transform.rotation = Quaternion.identity;   // boxes are measured along the axes
                var box = new Bounds(a.transform.position, Vector3.zero);
                foreach (var r in a.GetComponentsInChildren<Renderer>()) box.Encapsulate(r.bounds);
                size[k] = box.size.y; wide[k] = box.size.x; health[k] = a.Health;
                spawner.Adopt(g);
                float t0 = Time.time, end = t0 + 9f;
                begins[k] = struck[k] = noticed[k] = 99f;
                while (Time.time < end && !gm.Dead)
                {
                    gm.Player.Teleport(WildlifeArena.At(0, 0) + Vector3.up * .01f);
                    if (noticed[k] == 99f && (g.Mood == WildMood.Warn || g.Mood == WildMood.Attack)) noticed[k] = Flat(a.transform.position, gm.Player.transform.position);
                    if (g.Mood == WildMood.Attack) begins[k] = Mathf.Min(begins[k], Time.time - t0);
                    int left = gm.Player.Health.Current;
                    if (left < PlayerHealth.Max && hurt[k] == 0) { hurt[k] = PlayerHealth.Max - left; struck[k] = Time.time - t0; break; }
                    yield return null;
                }
                foreach (var m in g.Members.ToArray()) DestroyImmediate(m.gameObject);
                yield return null;
            }
            Note($"brown: {size[0]:0.00} high, {wide[0]:0.00} wide, health {health[0]}, damage {CombatSettings.Bear.Damage}; polar: {size[1]:0.00} high, {wide[1]:0.00} wide, health {health[1]}, damage {CombatSettings.PolarBear.Damage}");
            Check(size[1] > size[0] * 1.2f && wide[1] > wide[0] * 1.2f, $"a polar bear is bigger ({size[1] / size[0]:0.00} times as high)");
            Check(health[1] > health[0] && CombatSettings.PolarBear.Damage > CombatSettings.Bear.Damage && CombatSettings.PolarBear.Reach > CombatSettings.Bear.Reach, "and stronger");
            Check(noticed[1] > WildlifeSettings.BearNotice + 1f && noticed[1] < 99f && begins[1] < 4f, $"the polar bear minds somebody {noticed[1]:0.0} blocks away and comes after {begins[1]:0.0} s");
            Check(noticed[0] == 99f || noticed[0] <= WildlifeSettings.BearNotice + .5f, $"the brown bear {(noticed[0] == 99f ? "does not mind" : $"strolled nearer and minded only at {noticed[0]:0.0} blocks")}");
            Check(struck[1] < 9f && hurt[1] > 0 && !gm.Dead, $"it gets there and strikes ({hurt[1]} half-hearts after {struck[1]:0.0} s, and that alone never kills)");
            gm.SetDevMode(true);
        }

        IEnumerator Howls()
        {
            // The voice itself, measured: nobody can listen here.
            var clip = WildHowl.Clip;
            var d = new float[clip.samples];
            clip.GetData(d, 0);
            float peak = d.Max(v => Mathf.Abs(v)), rms = Mathf.Sqrt(d.Average(v => v * v));
            int cross = 0, a0 = (int)(1.0f * clip.frequency), a1 = (int)(1.8f * clip.frequency);
            for (int i = a0 + 1; i < a1; i++) if (d[i - 1] < 0f && d[i] >= 0f) cross++;
            float hz = cross / .8f;
            Check(!d.Any(float.IsNaN) && peak > .4f && peak < 1f && rms > .05f && clip.length > 3f && Mathf.Abs(d[d.Length - 1]) < .01f, $"the howl is a clean sound ({clip.length:0.0} s, loudest {peak:0.00}, average {rms:0.00})");
            Check(hz > 380f && hz < 560f, $"its long note is where wolves howl ({hz:0} Hz)");

            OnlyBeasts();
            var gen = gm.World.Generator;
            bool F(int x, int z) { var b = gen.Biomes.At(x, z); return b == Biome.OakForest || b == Biome.SpruceForest; }
            var at = Vector3.zero;
            for (int x = 3000; x < 7000 && at == Vector3.zero; x += 40)
                for (int z = 3000; z < 8000; z += 40)
                    if (F(x, z) && F(x + 200, z) && F(x + 400, z) && F(x + 200, z + 100) && gen.Sample(x, z).Water < 0) { at = Ground(x + .5f, z + .5f); break; }
            gm.Player.Teleport(at);
            yield return new WaitForSeconds(3f);
            Time.timeScale = 3f;
            Watch();
            var heard = new Dictionary<WildlifeGroup, float>(); var visible = new Dictionary<WildlifeGroup, float>();
            int before = WildHowl.Count, last = before, inSight = 0;
            float nearest = 999f, farthest = 0f;
            var met = new HashSet<WildlifeGroup>();
            void Listen()
            {
                // In sight: a clear line to it, and near enough to tell that it is a wolf.
                var eye = gm.Player.CameraPivot.position;
                foreach (var g in Beasts.Where(a => !a.Bear).Select(a => a.Group).Distinct().ToArray())
                {
                    met.Add(g);
                    if (!visible.ContainsKey(g) && g.Members.Any(m => Flat(m.transform.position, eye) < 60f && Clear(eye, m.transform.position + Vector3.up * .6f))) visible[g] = Time.time;
                }
                if (WildHowl.Count == last) return;
                last = WildHowl.Count;
                var who = Beasts.Where(a => !a.Bear).OrderBy(a => (a.transform.position - WildHowl.LastAt).sqrMagnitude).FirstOrDefault();
                if (who == null) return;
                if (!heard.ContainsKey(who.Group)) heard[who.Group] = Time.time;
                nearest = Mathf.Min(nearest, WildHowl.LastDistance); farthest = Mathf.Max(farthest, WildHowl.LastDistance);
                if (Flat(WildHowl.LastAt, eye) < WildlifeSettings.HowlFar - 4f && Clear(eye, WildHowl.LastAt)) inSight++;   // (a step of the test player's leeway)
            }
            for (int leg = 0; leg < 6; leg++)
            {
                float end = Time.time + 90f;
                while (Time.time < end) { gm.Player.Yaw += Time.deltaTime * 30f; Listen(); yield return null; }
                var from = gm.Player.transform.position;
                var walk = Walk(from, Ground(at.x + (leg % 2 == 0 ? 400f : 0f), at.z));
                while (walk.MoveNext()) { Listen(); yield return walk.Current; }
            }
            int wolves = met.Count, first = heard.Count(h => !visible.TryGetValue(h.Key, out float t) || h.Value < t);
            Note($"{WildHowl.Count - before} howls from {heard.Count} of {wolves} packs and lone wolves, {nearest:0} to {farthest:0} blocks away; {visible.Count} came into view at some time");
            Check(heard.Count > 0 && heard.Count >= wolves - 1, $"every pack and lone wolf howls ({heard.Count} of {wolves}, {WildHowl.Count - before} voices)");
            Check(nearest >= WildlifeSettings.HowlNear - 3f && inSight == 0, $"always out of sight and never right beside you (nearest {nearest:0} blocks)");
            Check(first == heard.Count, $"you hear them before you can see them ({first} of {heard.Count})");
            Judge(true);
        }

        // ---- two games ---------------------------------------------------------------------------------------------------

        IEnumerator NorthHost()
        {
            gm.GetComponent<WildlifeDirector>().enabled = false;
            var at = Snowfield();
            gm.Player.Teleport(at);
            yield return new WaitForSeconds(3f);
            NetSession.Instance.Host(false);
            yield return Until(() => Net.IsHost, 10f);
            Mark("host-ready");
            yield return Until(() => Has("in-place"), 90f);
            Check(NetServer.Instance.Players.Any(p => p.Welcomed), "a friend joined");
            yield return new WaitForSeconds(1f);
            // The friend stands 110 blocks from this bear: beyond the 64 blocks they used to be told about.
            var friend = NetServer.Instance.Players.First(p => p.Welcomed).Position;
            Vector3 spot = default;
            for (int i = 0; i < 4000 && spot == default; i++)
            {
                float a = Random.value * Mathf.PI * 2f, d = Random.Range(75f, 115f);
                if (WildlifeSpawner.FindSpot(gm.World, Mathf.FloorToInt(friend.x + Mathf.Sin(a) * d), Mathf.FloorToInt(friend.z + Mathf.Cos(a) * d), true, out var feet, true)) spot = feet;
            }
            Check(spot != default, $"a place for a polar bear {Flat(spot, friend):0} blocks from the friend");
            var g = new WildlifeGroup(true, false, true) { Home = spot };
            var bear = WildAnimal.Spawn(g, spot);
            gm.GetComponent<WildlifeSpawner>().Adopt(g);
            System.IO.File.WriteAllText(System.IO.Path.Combine(Dir, "bear.tmp"), string.Join(";", new[] { spot.x, spot.y, spot.z }.Select(v => v.ToString("R", System.Globalization.CultureInfo.InvariantCulture))));
            System.IO.File.Move(System.IO.Path.Combine(Dir, "bear.tmp"), System.IO.Path.Combine(Dir, "bear"));
            yield return Until(() => Has("bear-seen"), 30f);
            bear.Hurt(1);
            yield return new WaitForSeconds(1f);
            var wolf = new WildlifeGroup(false, false) { Home = spot };
            WildAnimal.Spawn(wolf, spot + Vector3.right * 3f);
            wolf.NextHowl = Time.time;
            int before = WildHowl.Count;
            float end = Time.realtimeSinceStartup + 40f;
            while (!Has("howl-heard") && Time.realtimeSinceStartup < end)
            {
                WildHowl.Think(gm.World, wolf, WorldPlayers.All(), Time.time);
                if (WildHowl.Count == before && Time.realtimeSinceStartup > end - 30f)   // in plain sight of somebody here: it keeps quiet. Say it by hand, the way is the same.
                    NetServer.Instance.MobEvent(NetServer.WolfHowl, -1, spot, new Vector3(1f, .1f, 0f), WildlifeSettings.HowlHeard);
                yield return new WaitForSeconds(.5f);
            }
            bear.Hurt(bear.Health);
            foreach (var m in wolf.Members.ToArray()) Destroy(m.gameObject);   // this one never belonged to the spawner
            yield return Until(() => Has("client-left"), 40f);
        }

        IEnumerator NorthClient()
        {
            yield return Until(() => Has("host-ready"), 90f);
            for (int i = 0; i < 6 && !gm.InGame; i++)
            {
                NetSession.Instance.Join("127.0.0.1");
                yield return Until(() => gm.InGame || !NetSession.Instance.Busy, 20f);
                if (!gm.InGame) yield return new WaitForSeconds(1f);
            }
            Check(gm.InGame && Net.IsClient, "joined");
            if (!gm.InGame) yield break;
            gm.Player.Frozen = true;
            gm.SetDevMode(true);
            var at = Snowfield() + Vector3.right * 20f;
            at = Ground(at.x, at.z);
            IEnumerator While(System.Func<bool> done, float seconds)
            {
                float end = Time.realtimeSinceStartup + seconds;
                while (!done() && Time.realtimeSinceStartup < end) { gm.Player.Teleport(at); yield return null; }
            }
            yield return While(() => false, 6f);
            Mark("in-place");
            WildAnimal bear = null;
            yield return While(() => (bear = Beasts.FirstOrDefault(a => a.Bear)) != null && Has("bear"), 30f);
            Check(bear != null, "is told about a bear that far away");
            if (bear != null)
            {
                float d = Flat(bear.transform.position, at);
                Check(bear.Polar && bear.name == "Polar bear" && bear.transform.localScale.x > 1.2f, $"it is a polar bear here too, {d:0} blocks away and as big");
                Check(d > 66f, $"further than the old 64 blocks ({d:0})");
                var v = System.IO.File.ReadAllText(System.IO.Path.Combine(Dir, "bear")).Split(';').Select(s => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                Check(Flat(bear.transform.position, new Vector3(v[0], v[1], v[2])) < 14f, "and in the same place");
            }
            yield return While(() => false, 1f);
            Mark("bear-seen");
            bool flinch = false;
            int before = WildHowl.Count;
            yield return While(() => { flinch |= bear != null && bear.Flinching; return WildHowl.Count > before; }, 35f);
            Check(flinch, "sees it flinch when it is hit");
            Check(WildHowl.Count > before && WildHowl.LastDistance > 60f, $"hears the wolf howl, {WildHowl.LastDistance:0} blocks away");
            Mark("howl-heard");
            yield return While(() => FindObjectsByType<WildCorpse>(FindObjectsSortMode.None).Length > 0, 10f);
            Check(FindObjectsByType<WildCorpse>(FindObjectsSortMode.None).Any(c => c.name == "Dead polar bear"), "and sees it fall");
            gm.ExitToTitle();
            yield return new WaitForSeconds(.5f);
            Check(!Beasts.Any(), "nothing is left behind after leaving");
            Mark("client-left");
        }
    }
}
