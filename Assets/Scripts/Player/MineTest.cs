using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// How mining stone and wood feels, checked in the real game: Autonomia.exe -batchmode -nographics -minetest FOLDER, with -minepart shots (and without
    /// -nographics) pictures instead. Two games: -mptest minehost and mineclient, both with -bandrun FOLDER (a new one each time; -netsim 80,2 for a bad line).
    /// </summary>
    public sealed class MineTest : MonoBehaviour
    {
        static string Arg(string name) { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, name); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        static bool Net_ => MultiplayerTest.Mode == "minehost" || MultiplayerTest.Mode == "mineclient";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install() { if (Arg("-minetest") != null || Net_) new GameObject("Mine test").AddComponent<MineTest>(); }

        GameManager gm; VoxelWorld world; BlockInteraction hands;
        int passed, failed;
        string dir;
        void Check(bool ok, string what) { if (ok) passed++; else failed++; Debug.Log("[Mine] " + (ok ? "PASS " : "FAIL ") + what); }
        static IEnumerator Until(System.Func<bool> done, float seconds) { float end = Time.realtimeSinceStartup + seconds; while (!done() && Time.realtimeSinceStartup < end) yield return null; }

        // A stage in the air: you stand at the front, the block to dig is three blocks off, at the height of your eyes.
        static Vector3Int At(int x, int y, int z) => new Vector3Int(5010 + x, 600 + y, 5010 + z);
        static readonly Vector3Int Target = At(0, 1, 3), HostTarget = At(4, 1, 3);
        static Vector3 Feet(int x, int z) => At(x, 0, z) + new Vector3(.5f, .02f, .5f);

        IEnumerator Start()
        {
            dir = Net_ ? Arg("-bandrun") : Arg("-minetest");
            Directory.CreateDirectory(dir);
            while (GameManager.Instance == null) yield return null;
            yield return null;
            AudioListener.volume = 0f;
            gm = GameManager.Instance;
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = 60;
            if (MultiplayerTest.Mode == "minehost") yield return Host();
            else if (MultiplayerTest.Mode == "mineclient") yield return Client();
            else yield return Alone(Arg("-minepart") == "shots");
            BlockInteraction.TestDig = false;
            Debug.Log($"[Mine] FINISHED passed={passed} failures={failed}");
            Application.Quit(failed == 0 ? 0 : 1);
        }

        // Without a picture the game would run at thousands of frames a second, and so far out in the world the tiny steps of a falling drop would be rounded away.
        float longest;
        void Update() { if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) System.Threading.Thread.Sleep(12); longest = Mathf.Max(longest, Time.unscaledDeltaTime); }

        void Set(Vector3Int p, BlockType b) => world.SetBlock(p.x, p.y, p.z, b);
        BlockType Get(Vector3Int p) => world.GetBlock(p.x, p.y, p.z);

        void Stage()
        {
            world.BeginBatch();
            for (int x = -5; x <= 9; x++) for (int z = -12; z <= 7; z++) Set(At(x, -1, z), BlockType.Dirt);
            world.EndBatch();
        }

        void Stand(int x = 0, int z = 0) { gm.Player.Teleport(Feet(x, z)); gm.Player.Yaw = 0f; gm.Player.Pitch = 2f; }
        void Hold(ItemStack st) { var bag = gm.Local.Inventory; bag.Clear(); bag.Slots[0] = st; bag.Selected = 0; }
        static ItemStack Full(ItemId id) { var s = ItemStack.Of(id); s.ChargeWh = 100000f; return s; }

        /// <summary>What happened while the button was held on the target.</summary>
        sealed class Dug
        {
            public float Took = -1f, Seconds, Last;      // until it broke; the last landing of the tool, seconds after (+) or before (-) the break
            public List<float> Landings = new List<float>();
            public List<int> Steps = new List<int>();
            public int Hits, Clinks, Chips, Bursts, Backwards; public float FirstCrack = -1f, Hitch;   // Hitch: the longest of the two frames after the break
            public override string ToString() => $"{Took:0.00} s, {Landings.Count} landings ({string.Join(" ", Landings.Select(l => l.ToString("0.00")))}), last {Last * 1000f:0} ms from the break, steps {string.Join(" ", Steps)} from {FirstCrack:0.00} s, {Hits} hits, {Clinks} clinks, {Chips} chips, {Bursts} bursts, longest frame at the break {Hitch * 1000f:0} ms";
        }

        IEnumerator Dig(ItemStack held, BlockType block, float most, Dug d, bool fromHost = false)
        {
            if (!fromHost) { Hold(held); Set(Target, block); }
            yield return new WaitForSeconds(1.1f);   // the tool comes up
            int hits = Sfx.Hits, clinks = Sfx.Clinks, chips = BreakEffects.Made, bursts = BreakEffects.Bursts, burstsBefore = bursts, step = 0; float landed = MineFeel.Landed, start = Time.time;
            BlockInteraction.TestDig = true;
            while (Time.time - start < most)
            {
                yield return null;
                if (MineFeel.Landed != landed) { landed = MineFeel.Landed; d.Landings.Add(landed - start); }
                int now = BreakEffects.Step;
                if (now != step) { if (now > 0 && now < step) d.Backwards++; if (now > 0) d.Steps.Add(now); step = now; if (d.FirstCrack < 0f && now > 0) d.FirstCrack = Time.time - start; }
                // In a joined game the block goes a moment later: the break is when you see and hear it.
                bool gone = Net.IsClient && !MineFeel.IsTrunk(block) ? BreakEffects.Bursts > burstsBefore : Get(Target) == BlockType.Air;
                if (gone) { d.Took = Time.time - start; break; }
            }
            BlockInteraction.TestDig = false;
            float broke = Time.time;
            longest = 0f; yield return null; yield return null; d.Hitch = longest;
            if (MineFeel.Landed != landed) { landed = MineFeel.Landed; d.Landings.Add(landed - start); }
            d.Last = d.Landings.Count > 0 ? landed - broke : 99f;
            d.Hits = Sfx.Hits - hits; d.Clinks = Sfx.Clinks - clinks; d.Chips = BreakEffects.Made - chips; d.Bursts = BreakEffects.Bursts - bursts;
        }

        IEnumerator Alone(bool shots)
        {
            var info = SaveSystem.Create("minetest-temp" + System.Diagnostics.Process.GetCurrentProcess().Id, 4242);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(2f);
            world = gm.World; gm.SetDevMode(false);
            foreach (var s in FindObjectsByType<GoblinSpawner>(FindObjectsSortMode.None)) s.enabled = false;
            foreach (var w in FindObjectsByType<WildlifeDirector>(FindObjectsSortMode.None)) w.enabled = false;
            hands = gm.Player.GetComponent<BlockInteraction>();
            Stage(); Stand();
            yield return new WaitForSeconds(3f);
            GameSettings.Trial = true; GameSettings.Particles = 1f;
            var icons = Autonomia.ItemIcons.Atlas;   // built once, when the hotbar is first drawn: here there may be no screen
            var mode = DrillModes.Current; DrillModes.Current = DrillMode.Single;   // for this run only: the player's own choice is not saved over
            if (shots) yield return Pictures(); else yield return Checks();
            DrillModes.Current = mode;
            gm.ExitToTitle(); yield return null; SaveSystem.Delete(info);
        }

        IEnumerator Checks()
        {
            var bag = gm.Local.Inventory;
            // Every tool: the block breaks exactly as fast as the tool rules say, and the tool lands as it breaks.
            var jobs = new (string name, ItemStack held, BlockType block, int steps, bool trunk)[]
            {
                ("iron pickaxe on soft stone", ItemStack.Of(ItemId.IronPickaxe), BlockType.SoftStone, 3, false),
                ("ruby pickaxe on coal", ItemStack.Of(ItemId.RubyPickaxe), BlockType.CoalOre, 3, false),
                ("iron axe on planks", ItemStack.Of(ItemId.IronAxe), BlockType.Planks, 0, false),
                ("flint axe on planks", ItemStack.Of(ItemId.FlintAxe), BlockType.Planks, 0, false),
                ("bare hand on planks", default, BlockType.Planks, 5, false),
                ("flint axe on a log", ItemStack.Of(ItemId.FlintAxe), BlockType.Log, 4, true),
                ("Voltite drill on soft stone", Full(ItemId.VoltiteDrill), BlockType.SoftStone, 3, false),
                ("advanced drill on stone", Full(ItemId.IndustrialDrill), BlockType.Stone, 6, false),
            };
            foreach (var j in jobs)
            {
                DroppedItems.ClearAll();
                Mining.BreakTime(j.block, j.held.IsEmpty ? (ushort)0 : j.held.id, out float want, out _); want /= Classes.DigSpeed(j.block);
                var d = new Dug(); yield return Dig(j.held, j.block, 14f, d);
                Debug.Log("[Mine] note: " + j.name + ": " + d);
                Check(d.Took > 0f && Mathf.Abs(d.Took - want) < .06f, $"{j.name}: as fast as ever ({d.Took:0.00} s, the rules say {want:0.00})");
                bool grinds = MineFeel.Grinds(j.held.id);
                if (!grinds) Check(Mathf.Abs(d.Last) < .05f, $"{j.name}: the last blow lands as it breaks ({d.Last * 1000f:0} ms off)");
                Check(d.Backwards == 0 && d.Steps.Distinct().Count() >= j.steps && (d.Steps.Count == 0 || d.FirstCrack >= d.Landings[0] - .02f), $"{j.name}: cracks grow in steps, from the first blow on ({string.Join(" ", d.Steps)})");
                Check(d.Bursts == 1 && d.Chips >= MineFeel.BreakChips && d.Chips <= MineFeel.BreakChips + d.Landings.Count * MineFeel.HitChips, $"{j.name}: a few chips a blow, more at the end ({d.Chips} in {d.Landings.Count} blows)");
                Check(j.trunk ? d.Hits == 0 && Sfx.StruckAs(j.block) == SfxMat.Wood : Sfx.StruckAs(j.block) == (j.block == BlockType.Planks ? SfxMat.Planks : Sfx.MaterialOf(j.block)), $"{j.name}: its own sound ({Sfx.StruckAs(j.block)}{(j.trunk ? ", the chopping sound as before" : "")})");
                Check(d.Clinks == 0, $"{j.name}: no clink");
                float t = Time.time, up = 0f; ushort item = 0; Vector3 from0 = Target + Vector3.one * .5f; bool nearer = false;
                yield return Until(() => { if (DroppedItems.Count == 0) return Time.time - t > .5f; if (DroppedItems.OnTheirWay > 0) return true; var p = DroppedItems.Newest; up = Mathf.Max(up, p.y - from0.y); nearer = p.z < from0.z - .15f; return false; }, 1f);
                Check(up > .2f && up < 1f && nearer, $"{j.name}: the drop pops out ({up:0.00} up{(nearer ? ", towards you" : "")})");
                yield return Until(() => (item = bag.Slots.Skip(1).FirstOrDefault(s => !s.IsEmpty).id) != 0 || j.held.IsEmpty && (item = bag.Slots[0].id) != 0, 3f);
                Check(item != 0 && DroppedItems.Count == 0 && Time.time - t < 1.2f, $"{j.name}: {(item != 0 ? ItemInfo.Name(item) : "nothing")} came to you by itself, {Time.time - t:0.00} s after the break");
            }

            // Faster than an arm can swing: the arm goes on swinging anyway.
            Hold(ItemStack.Of(ItemId.RubyAxe)); Set(Target, BlockType.Planks); yield return new WaitForSeconds(1.1f);
            int lands = 0, broken = 0; float landed = MineFeel.Landed, from = Time.time; BlockInteraction.TestDig = true;
            while (Time.time - from < 4f) { yield return null; if (MineFeel.Landed != landed) { landed = MineFeel.Landed; lands++; } if (Get(Target) == BlockType.Air) { broken++; Set(Target, BlockType.Planks); } }
            BlockInteraction.TestDig = false;
            Check(broken >= 12 && lands >= 6, $"a ruby axe on planks: {broken} blocks in 4 s and {lands} swings");
            yield return new WaitForSeconds(1.5f);
            Check(bag.CountOf((ushort)BlockType.Planks) >= broken - 1, $"all of it came to you ({bag.CountOf((ushort)BlockType.Planks)} of {broken})");

            // The wrong tool.
            foreach (var (name, held, block, tool) in new[] { ("an axe on soft stone", ItemStack.Of(ItemId.IronAxe), BlockType.SoftStone, true), ("a pickaxe on a log", ItemStack.Of(ItemId.IronPickaxe), BlockType.Log, true),
                ("a bare hand on soft stone", default(ItemStack), BlockType.SoftStone, false), ("a weak drill on stone", Full(ItemId.BasicDrill), BlockType.Stone, true) })
            {
                var d = new Dug(); yield return Dig(held, block, 2.5f, d);
                Debug.Log("[Mine] note: " + name + ": " + d);
                Check(d.Took < 0f && Get(Target) == block && d.Clinks >= 3 && d.Hits == 0, $"{name}: {d.Clinks} dull {(tool ? "clinks" : "knocks")}, and it holds");
                Check(d.Steps.Count == 0 && d.Chips == 0, name + ": no cracks, no chips");
            }
            var sword = new Dug(); yield return Dig(ItemStack.Of(ItemId.DiamondSword), BlockType.SoftStone, 1.5f, sword);
            Check(sword.Landings.Count <= 1 && sword.Steps.Count == 0, "a sword does not hammer away at a rock by itself");

            // A full bag, and somebody too far away: it stays on the ground, nothing is lost.
            DroppedItems.ClearAll(); Hold(ItemStack.Of(ItemId.IronPickaxe)); Set(Target, BlockType.SoftStone);
            for (int i = 1; i < Inventory.Size; i++) bag.Slots[i] = ItemStack.Of(ItemId.IronAxe);
            yield return new WaitForSeconds(1.1f); BlockInteraction.TestDig = true; yield return Until(() => Get(Target) == BlockType.Air, 5f); BlockInteraction.TestDig = false;
            yield return new WaitForSeconds(2f);
            Check(DroppedItems.Count == 1 && DroppedItems.OnTheirWay == 0, "with a full bag it stays on the ground");
            bag.Slots[5] = default; yield return Until(() => DroppedItems.Count == 0, 3f);
            Check(bag.CountOf((ushort)BlockType.SoftStone) == 1, "and comes when there is room");
            Hold(ItemStack.Of(ItemId.IronPickaxe)); DroppedItems.SpawnAll(new List<ItemStack> { ItemStack.Of(BlockType.SoftStone) }, At(0, 1, -10) + Vector3.one * .5f, false, gm.Local);
            yield return new WaitForSeconds(2f);
            Check(DroppedItems.Count == 1 && bag.CountOf((ushort)BlockType.SoftStone) == 0, "from ten blocks away it does not come");
            DroppedItems.ClearAll();

            // What is not rock or wood is as it was.
            Hold(default); Set(Target, BlockType.Dirt); yield return new WaitForSeconds(1.1f); BlockInteraction.TestDig = true; int made = BreakEffects.Made;
            yield return Until(() => Get(Target) == BlockType.Air, 4f); BlockInteraction.TestDig = false; yield return new WaitForSeconds(1.2f);
            Check(DroppedItems.Count == 1 && DroppedItems.OnTheirWay == 0 && BreakEffects.Made > made && BreakEffects.Step == 0, "dirt is dug as before: it falls and lies there");
            DroppedItems.ClearAll();

            // A tree: all of it comes, with the falling sound it always had.
            Hold(ItemStack.Of(ItemId.IronAxe)); world.BeginBatch(); for (int y = 1; y < 6; y++) Set(At(0, y, 3), BlockType.Log); for (int x = -1; x <= 1; x++) for (int z = 2; z <= 4; z++) Set(At(x, 6, z), BlockType.Leaves); world.EndBatch();
            yield return new WaitForSeconds(1.1f); BlockInteraction.TestDig = true; yield return Until(() => Get(Target) == BlockType.Air, 8f); BlockInteraction.TestDig = false; yield return new WaitForSeconds(2f);
            Check(bag.CountOf((ushort)BlockType.Log) == 5, $"a felled tree: {bag.CountOf((ushort)BlockType.Log)} of 5 logs came to you");

            // Never more chips than the one mesh holds.
            for (int i = 0; i < 40; i++) BreakEffects.Burst(Target, BlockType.Stone);
            int most = BreakEffects.Flying; yield return new WaitForSeconds(1.2f);
            Check(most <= 170 && BreakEffects.Flying == 0, $"at most {most} chips in the air, all gone after a second");
        }

        // ---- pictures ----

        void Shoot(string name)
        {
            var cam = Camera.main; var rt = new RenderTexture(960, 600, 24, RenderTextureFormat.ARGB32) { antiAliasing = 2 };
            var was = cam.targetTexture; var active = RenderTexture.active; float fov = cam.fieldOfView;
            cam.targetTexture = rt; cam.fieldOfView = 50f; cam.Render(); RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            cam.targetTexture = was; cam.fieldOfView = fov; RenderTexture.active = active;
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG()); Destroy(tex); rt.Release(); Destroy(rt);
        }

        IEnumerator Pictures()
        {
            FindAnyObjectByType<DayNightCycle>().paused = true; FindAnyObjectByType<DayNightCycle>().timeOfDay = .5f; FindAnyObjectByType<WeatherSystem>().Set(WeatherSystem.Kind.Clear);
            GameSettings.ShowDebug = false; Time.captureDeltaTime = 1f / 60f;
            foreach (var (name, held, block) in new[] { ("stone", ItemStack.Of(ItemId.IronPickaxe), BlockType.SoftStone), ("hardstone", Full(ItemId.IndustrialDrill), BlockType.Stone), ("planks", default(ItemStack), BlockType.Planks), ("log", ItemStack.Of(ItemId.FlintAxe), BlockType.Log), ("wrong", ItemStack.Of(ItemId.IronAxe), BlockType.SoftStone) })
            {
                world.BeginBatch(); for (int x = -2; x <= 2; x++) for (int y = 0; y < 4; y++) Set(At(x, y, 4), block); Set(Target, block); world.EndBatch();
                gm.Player.Teleport(Feet(0, 0) + new Vector3(.6f, 0f, .4f)); gm.Player.Yaw = -13f; gm.Player.Pitch = 3f;
                Hold(held); yield return new WaitForSeconds(1.5f);
                BlockInteraction.TestDig = true; int seen = 0; float t = 0f;
                while (Get(Target) != BlockType.Air && t < (name == "wrong" ? 1.5f : 12f))
                {
                    yield return null; t += Time.deltaTime;
                    int step = BreakEffects.Step; if (step != seen && (step == 2 || step == 4 || step == 5 || step == 7)) { seen = step; Shoot($"{name}-step{step}"); }
                }
                BlockInteraction.TestDig = false;
                if (name == "wrong") { Shoot("wrong-tool"); continue; }
                for (int f = 0; f <= 36; f++) { if (f == 2 || f == 10 || f == 22 || f == 28 || f == 34) Shoot($"{name}-after{f:00}"); yield return null; }
            }
            Time.captureDeltaTime = 0f;
            Check(Directory.GetFiles(dir, "*.png").Length >= 12, Directory.GetFiles(dir, "*.png").Length + " pictures");
        }

        // ---- two games ----

        string File_(string f) => Path.Combine(dir, f);
        void Mark(string f, string text = "") { File.WriteAllText(File_(f) + ".part", text); File.Move(File_(f) + ".part", File_(f)); }
        bool Has(string f) => File.Exists(File_(f));
        PlayerState Friend => NetServer.Instance?.Players.FirstOrDefault(p => p.Welcomed);
        static readonly (string name, ItemStack held, BlockType block, bool breaks)[] FriendJobs =
        {
            ("iron pickaxe on soft stone", ItemStack.Of(ItemId.IronPickaxe), BlockType.SoftStone, true), ("iron axe on planks", ItemStack.Of(ItemId.IronAxe), BlockType.Planks, true),
            ("flint axe on a log", ItemStack.Of(ItemId.FlintAxe), BlockType.Log, true), ("axe on soft stone", ItemStack.Of(ItemId.IronAxe), BlockType.SoftStone, false),
        };

        IEnumerator Host()
        {
            string name = "minemp-temp" + Arg("-mpslot");
            foreach (var old in SaveSystem.List()) if (old.Name == name) SaveSystem.Delete(old);
            var info = SaveSystem.Create(name, 4242);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(2f);
            world = gm.World; hands = gm.Player.GetComponent<BlockInteraction>();
            foreach (var s in FindObjectsByType<GoblinSpawner>(FindObjectsSortMode.None)) s.enabled = false;
            foreach (var w in FindObjectsByType<WildlifeDirector>(FindObjectsSortMode.None)) w.enabled = false;
            Stage(); gm.SetDevMode(false); Stand(4);
            NetSession.Instance.Host(false);
            yield return Until(() => Net.IsHost, 10f);
            Mark("host-ready");
            yield return Until(() => Friend != null, 60f);
            Check(Friend != null, "a friend joined");
            if (Friend == null) yield break;
            for (int i = 0; i < FriendJobs.Length; i++)
            {
                var j = FriendJobs[i];
                Friend.Inventory.Clear(); Friend.Inventory.Slots[0] = j.held; Set(Target, j.block);
                int bursts = BreakEffects.Bursts, mine = gm.Local.Inventory.Slots.Count(s => !s.IsEmpty);
                Mark("job" + i);
                yield return Until(() => Has("dug" + i), 40f);
                if (j.breaks)
                {
                    Check(Get(Target) == BlockType.Air && BreakEffects.Bursts > bursts, $"the friend's {j.name}: gone here too, with chips");
                    Check(Friend.Inventory.CountOf((ushort)j.block) == 1 && gm.Local.Inventory.Slots.Count(s => !s.IsEmpty) == mine, "and it went to the friend, not to the host beside them");
                }
                else Check(Get(Target) == j.block, $"the friend's {j.name}: it holds");
            }
            // The host mines, the friend looks on.
            Hold(ItemStack.Of(ItemId.IronPickaxe)); Set(HostTarget, BlockType.SoftStone); Mark("host-digs");
            yield return Until(() => Has("watching"), 20f);
            BlockInteraction.TestDig = true; yield return Until(() => Get(HostTarget) == BlockType.Air, 8f); BlockInteraction.TestDig = false;
            yield return Until(() => gm.Local.Inventory.CountOf((ushort)BlockType.SoftStone) == 1, 3f);
            Check(gm.Local.Inventory.CountOf((ushort)BlockType.SoftStone) == 1, "what the host mines goes to the host");
            yield return Until(() => Has("done"), 30f);
            gm.ExitToTitle(); yield return null; SaveSystem.Delete(info);
        }

        IEnumerator Client()
        {
            yield return Until(() => Has("host-ready"), 60f);
            for (int i = 0; i < 6 && !gm.InGame; i++)
            {
                NetSession.Instance.Join("127.0.0.1");
                yield return Until(() => gm.InGame || !NetSession.Instance.Busy, 20f);
                if (!gm.InGame) yield return new WaitForSeconds(1f);
            }
            Check(gm.InGame && Net.IsClient, "joined");
            if (!gm.InGame) yield break;
            world = gm.World; hands = gm.Player.GetComponent<BlockInteraction>(); var bag = gm.Local.Inventory;
            yield return new WaitForSeconds(3f); Stand();
            GameSettings.Trial = true; GameSettings.Particles = 1f;
            for (int i = 0; i < FriendJobs.Length; i++)
            {
                var j = FriendJobs[i];
                yield return Until(() => Has("job" + i), 40f);
                yield return Until(() => bag.SelectedId == j.held.id && Get(Target) == j.block, 10f);
                bag.Selected = 0;
                var d = new Dug(); yield return Dig(default, j.block, j.breaks ? 8f : 2.2f, d, true);
                Debug.Log("[Mine] note: friend, " + j.name + ": " + d);
                if (!j.breaks) { Check(d.Took < 0f && d.Clinks >= 3 && d.Steps.Count == 0 && d.Chips == 0, $"{j.name}: {d.Clinks} dull clinks, no cracks, no chips"); Mark("dug" + i); continue; }
                Mining.BreakTime(j.block, j.held.id, out float want, out _); want /= Classes.DigSpeed(j.block);
                Check(d.Took > 0f && d.Took - want > -.06f && d.Took - want < (MineFeel.IsTrunk(j.block) ? .6f : .08f), $"{j.name}: as fast as ever ({d.Took:0.00} s, the rules say {want:0.00})");
                if (!MineFeel.IsTrunk(j.block)) Check(Mathf.Abs(d.Last) < .05f && d.Bursts == 1, $"{j.name}: the last blow lands as it breaks, without waiting for the host ({d.Last * 1000f:0} ms off, {d.Bursts} burst)");
                int flew = 0; float t = Time.time;
                yield return Until(() => { flew = Mathf.Max(flew, DroppedItems.OnTheirWay); return bag.CountOf((ushort)j.block) == 1; }, 5f);
                Check(bag.CountOf((ushort)j.block) == 1, $"{j.name}: it came to you by itself, {Time.time - t:0.00} s after the break");
                yield return Until(() => DroppedItems.Count == 0, 2f);
                Check(DroppedItems.Count == 0 && Get(Target) == BlockType.Air && BreakEffects.Bursts >= 1, $"{j.name}: nothing is left lying there");
                Mark("dug" + i);
            }
            yield return Until(() => Has("host-digs"), 20f);
            yield return Until(() => Get(HostTarget) == BlockType.SoftStone, 10f);
            int before = BreakEffects.Bursts; Mark("watching");
            yield return Until(() => Get(HostTarget) == BlockType.Air, 12f); yield return null;
            Check(BreakEffects.Bursts == before + 1, "you see the chips when the host breaks a block");
            yield return Until(() => DroppedItems.Count > 0, 3f); bool saw = DroppedItems.Count > 0; yield return Until(() => DroppedItems.Count == 0, 4f);
            Check(saw && DroppedItems.Count == 0 && bag.CountOf((ushort)BlockType.SoftStone) == 0, "and its drop fly to the host");
            Mark("done");
            yield return new WaitForSeconds(1f);
        }
    }
}
