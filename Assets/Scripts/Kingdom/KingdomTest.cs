using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// "-kingtest FOLDER": the goblin fortress, the dwarf kingdom, the brute, the beast master and its wolf in the running game.
    /// "-kingtest FOLDER -kingpart enemies" or "places" does only that half; "shots" takes pictures (needs a graphics card, not a window);
    /// "panels" takes pictures of the trade and rune panels (needs a window).
    /// "-mptest kinghost -kingrun FOLDER" and "-mptest kingclient -kingrun FOLDER": a friend sees them all and trades.
    /// </summary>
    public sealed class KingdomTest : MonoBehaviour
    {
        static string folder;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var args = System.Environment.GetCommandLineArgs();
            bool net = MultiplayerTest.Mode == "kinghost" || MultiplayerTest.Mode == "kingclient";
            int at = System.Array.IndexOf(args, net ? "-kingrun" : "-kingtest");
            if (at < 0 || at + 1 >= args.Length) return;
            folder = args[at + 1];
            Directory.CreateDirectory(folder);
            new GameObject("Kingdom test").AddComponent<KingdomTest>();
        }

        GameManager gm;
        VoxelWorld world;
        int passed, failed;
        readonly HashSet<KeyCode> held = new HashSet<KeyCode>(), down = new HashSet<KeyCode>();

        void Check(bool ok, string label)
        {
            if (ok) passed++; else failed++;
            Debug.Log("[King] " + (ok ? "PASS " : "FAIL ") + label);
        }

        static IEnumerator Until(System.Func<bool> done, float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < end) yield return null;
        }

        const int X = WildlifeArena.X, Y = WildlifeArena.Y, Z = WildlifeArena.Z;
        static Vector3 At(float x, float z) => WildlifeArena.At(x, z);
        Vector3 Me => gm.Player.transform.position;
        int Life => gm.Player.Health.Current;
        BlockType Block(Vector3Int p) => world.GetBlock(p.x, p.y, p.z);

        void Hall()
        {
            WildlifeArena.Build(world, false);
            world.BeginBatch();
            for (int x = -16; x <= 16; x++) for (int z = -21; z <= 21; z++)
            {
                world.SetBlock(X + x, Y - 1, Z + z, BlockType.SoftStone);
                if (Mathf.Abs(x) == 16 || Mathf.Abs(z) == 21) for (int y = 0; y < 4; y++) world.SetBlock(X + x, Y + y, Z + z, BlockType.SoftStone);
            }
            world.EndBatch();
        }

        void Stand(Vector3 at, Vector3 lookAt) { gm.Player.Teleport(at + Vector3.up * .02f); Look(lookAt); }

        void Look(Vector3 lookAt)
        {
            var d = lookAt - (Me + Vector3.up * 1.62f);
            gm.Player.Yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            gm.Player.Pitch = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
        }

        void Quiet()
        {
            foreach (var c in new MonoBehaviour[] { gm.GetComponent<GoblinSpawner>(), gm.GetComponent<WildlifeDirector>(), gm.GetComponent<NatureManager>() })
                if (c != null) c.enabled = false;
        }

        void Fresh() { gm.Player.Health.Respawn(); gm.Player.Stamina.Refill(); gm.Player.Food.Clear(); held.Clear(); down.Clear(); }

        void Empty()
        {
            foreach (var g in FindObjectsByType<Goblin>(FindObjectsSortMode.None)) DestroyImmediate(g.gameObject);
            foreach (var a in FindObjectsByType<WildAnimal>(FindObjectsSortMode.None)) DestroyImmediate(a.gameObject);
        }

        static List<WildAnimal> Wolves => WildAnimal.All.Where(a => a != null && a.Dire && a.Health > 0).ToList();

        IEnumerator Start()
        {
            while (GameManager.Instance == null) yield return null;
            yield return null;
            gm = GameManager.Instance;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
            var args = System.Environment.GetCommandLineArgs();
            int k = System.Array.IndexOf(args, "-kingpart");
            string part = k >= 0 && k + 1 < args.Length ? args[k + 1] : "";
            var run = MultiplayerTest.Mode == "kinghost" ? Host() : MultiplayerTest.Mode == "kingclient" ? Client() : Alone(part);
            while (true)
            {
                bool more;
                try { more = run.MoveNext(); }
                catch (System.Exception e) { Debug.LogException(e); failed++; break; }
                if (!more) break;
                yield return run.Current;
            }
            PlayerController.TestHeld = PlayerController.TestDown = null;
            Debug.Log($"[King] FINISHED passed={passed} failures={failed}");
            Application.Quit(failed == 0 ? 0 : 1);
        }

        IEnumerator Alone(string part)
        {
            var info = SaveSystem.Create("kingtest-temp" + System.Diagnostics.Process.GetCurrentProcess().Id, 12345);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(2f);
            world = gm.World;
            Quiet();
            gm.SetDevMode(true);
            if (part != "places" && part != "fort" && part != "king")
            {
                gm.Player.Teleport(At(0, 12));
                yield return new WaitForSeconds(1.5f);
                Hall();
                gm.SetDevMode(false);
            }
            PlayerController.TestHeld = held; PlayerController.TestDown = down;
            if (part == "" || part == "enemies") yield return Enemies();
            if (part == "" || part == "places") yield return Places();
            if (part == "shots") yield return Pictures();
            if (part == "fort") yield return SitePictures(BigKind.Fortress);
            if (part == "king") yield return SitePictures(BigKind.Kingdom);
            if (part == "panels") yield return Panels();
            gm.ExitToTitle();
            yield return null; yield return null; yield return null;
            Check(!Goblin.All.Any(g => !g.Remote) && WildAnimal.All.Count == 0 && KingdomLife.Instance.Dwarf == null && KingdomLife.Instance.SpiderCount == 0, $"nothing is left behind after leaving ({Goblin.All.Count} goblins, {WildAnimal.All.Count} animals, dwarf {KingdomLife.Instance.Dwarf != null}, {KingdomLife.Instance.SpiderCount} spiders{(WildAnimal.All.Count > 0 ? ", " + WildAnimal.All[0].name : "")})");
            SaveSystem.Delete(info);
        }

        // ---- the brute, the beast master and the wolf ------------------------------------------------------------------------

        IEnumerator Enemies()
        {
            var hands = FindAnyObjectByType<BlockInteraction>();

            // The brute: slow, then a blow that nearly kills. (Its second swing: further down.)
            float again = CombatSettings.BruteAgain; CombatSettings.BruteAgain = 0f;
            Fresh(); Empty(); Stand(At(0, 9), At(0, 0)); yield return new WaitForSeconds(.5f);
            var g = Goblin.Spawn(GoblinKind.Brute, At(0, 0)); g.transform.rotation = Quaternion.LookRotation(Vector3.forward);
            Check(g.Health == CombatSettings.BruteHealth, "a brute with " + g.Health + " health");
            yield return Until(() => (g.transform.position - Me).magnitude < 8f, 6f);
            float t0 = Time.time; float from = (g.transform.position - Me).magnitude;
            yield return new WaitForSeconds(1.2f);
            float speed = (from - (g.transform.position - Me).magnitude) / (Time.time - t0);
            Check(speed > 1.2f && speed < 2.6f, $"it comes slowly: {speed:0.0} blocks a second");
            float began = -1f, hit = -1f; float until = Time.time + 12f;
            while (Time.time < until && hit < 0f) { if (began < 0f && g.Swinging) began = Time.time; if (Life < 20) hit = Time.time; yield return null; }
            Check(began > 0f && hit - began > 1.2f && 20 - Life == PlayerHealth.Survivable(CombatSettings.Brute.Damage, 20, 20), $"it swings for {hit - began:0.0} s and takes {20 - Life} of 20 half-hearts");
            yield return Until(() => !g.Swinging, 4f);
            Fresh(); Stand(g.transform.position + new Vector3(0f, 0f, 2.4f), g.transform.position);
            yield return Until(() => g.Swinging, 6f);
            yield return new WaitForSeconds(.5f);
            Stand(g.transform.position + new Vector3(0f, 0f, 7f), g.transform.position);
            yield return new WaitForSeconds(1.6f);
            Check(Life == 20, "step back in time and it misses");

            // Its second swing: always one now. Out of the first blow's reach and back in: the second one lands, and soon after.
            // (A new swing: whether there is a second one is decided as the first begins.)
            CombatSettings.BruteAgain = 1f; yield return Until(() => !g.Swinging, 4f);
            Fresh(); Stand(g.transform.position + new Vector3(0f, 0f, 2.4f), g.transform.position);
            int before = g.Backhands; yield return Until(() => g.Swinging && !g.SecondSwing, 6f);
            Stand(g.transform.position + new Vector3(0f, 0f, 6.6f), g.transform.position);
            yield return Until(() => g.Striding, 3f); Vector3 stride = g.transform.position;
            yield return Until(() => !g.Striding, 1f); float far = Vector3.Dot(g.transform.position - stride, g.transform.forward);
            Check(far > 1.1f && far < 2.1f, $"it strides into its first blow: {far:0.0} blocks forward");
            yield return Until(() => g.SecondSwing, 3f); float started = Time.time; bool whole = Life == 20;
            Stand(g.transform.position + g.transform.forward * 2.4f, g.transform.position);
            yield return Until(() => Life < 20, 2f);
            Check(whole && g.Backhands == before + 1 && 20 - Life == CombatSettings.BruteBackhand.Damage && Time.time - started > .5f && Time.time - started < 1.1f, $"now and then it swings again: {Time.time - started:0.0} s later, for {20 - Life}");
            Stand(g.transform.position + new Vector3(0f, 0f, 9f), g.transform.position); float over = Time.time;
            Fresh(); Stand(g.transform.position + new Vector3(0f, 0f, 2f), g.transform.position);
            yield return Until(() => g.Swinging && !g.SecondSwing, 6f);
            Check(g.Backhands == before + 1 && Time.time - over > .8f, $"never a third, and a longer breath after it: {Time.time - over:0.0} s");
            CombatSettings.BruteAgain = again; yield return Until(() => !g.Swinging, 5f);

            // How many blows of an iron sword.
            gm.Inventory.Slots[0] = ItemStack.Of(ItemId.IronSword, 1); gm.Inventory.Selected = 0;
            int was = g.Health; Vector3 place = g.transform.position;
            Fresh(); Stand(place + new Vector3(2f, 0f, 0f), place + Vector3.up); yield return null;
            Look(g.transform.position + Vector3.up * 1.2f); yield return null;
            hands.StrikeForTest(g.transform.position + Vector3.up * 1.2f); yield return new WaitForSeconds(.1f);
            int each = was - g.Health;
            Check(each > 0 && (g.transform.position - place).magnitude < .4f, $"an iron sword takes {each}: {(each > 0 ? Mathf.CeilToInt(CombatSettings.BruteHealth / (float)each) : 0)} blows to kill it, and it hardly moves");
            DroppedItems.ClearAll();
            g.Hurt(9999, Vector3.zero); yield return new WaitForSeconds(.3f);
            var near = new List<(int id, ItemStack stack, Vector3 pos)>(); DroppedItems.Near(place, 20f, near);
            Check(near.Any(d => d.stack.id == (ushort)ItemId.GoldCoin), "it leaves gold coins");

            // The beast master: keeps away, points, shoots, calls a wolf.
            Fresh(); Empty(); DroppedItems.ClearAll(); Stand(At(0, 9), At(0, 0)); yield return new WaitForSeconds(.5f);
            g = Goblin.Spawn(GoblinKind.BeastMaster, At(0, 0)); g.transform.rotation = Quaternion.LookRotation(Vector3.forward);
            var b = (BeastMasterBrain)g.Brain;
            yield return Until(() => g.Summoning, 6f);
            Check(g.Summoning && g.Casting >= 0f, "it raises its staff");
            yield return Until(() => b.Wolf != null, 4f);
            var wolf = b.Wolf;
            Check(wolf != null && wolf.Dire && wolf.Health == CombatSettings.DireWolfHealth && wolf.Full * 2 == CombatSettings.WolfHealth, "and calls a dire wolf with half a wolf's health");
            if (wolf == null) yield break;
            until = Time.time + 12f; float bitten = -1f; int bite = 0;
            while (Time.time < until && bitten < 0f) { int l = Life; yield return null; if (l - Life >= 10) { bitten = Time.time; bite = l - Life; } if (Life < 20 && l - Life < 10 && l - Life > 0) gm.Player.Health.Respawn(); }
            Check(bite == CombatSettings.DireWolf.Damage, $"alone it comes at you and bites for {bite} (a wolf: {CombatSettings.Wolf.Damage})");
            // Only ever one; and the next one some seconds after it fell.
            for (int turn = 0; turn < 2; turn++)
            {
                yield return Until(() => b.Wolf != null, 12f);
                int most = 0; until = Time.time + 4f;
                while (Time.time < until) { most = Mathf.Max(most, Wolves.Count); if (Life < 12) gm.Player.Health.Respawn(); yield return null; }
                if (b.Wolf == null) { Check(false, "the wolf is gone by itself"); break; }
                b.Wolf.Hurt(999); float fell = Time.time;
                yield return Until(() => { if (Life < 12) gm.Player.Health.Respawn(); return b.Wolf != null; }, 14f);
                Check(most == 1 && b.Wolf != null && Time.time - fell > KingdomSettings.WolfBack - .5f && Time.time - fell < KingdomSettings.WolfBack + 5f, $"one wolf at a time, the next {Time.time - fell:0.0} s after it fell");
            }
            // It keeps its distance: walk at it.
            Fresh(); if (b.Wolf != null) b.Wolf.Hurt(999);
            gm.SetDevMode(false);
            Stand(g.transform.position + new Vector3(0f, 0f, 5f), g.transform.position);
            float closest = 99f, start = (g.transform.position - Me).magnitude; yield return new WaitForSeconds(3f);
            closest = (g.transform.position - Me).magnitude;
            Check(closest > start + 1f, $"stand {start:0.0} blocks from it and it backs off to {closest:0.0}");
            // The shot, with the wolf out of the way.
            Fresh(); Stand(g.transform.position + new Vector3(0f, 0f, 8f), g.transform.position); int full = Life, shot = 0; until = Time.time + 14f; bool pointed = false;
            while (Time.time < until && shot == 0) { foreach (var w in Wolves) { w.transform.position = At(14, -19); } int l = Life; pointed |= g.Casting >= 0f && !g.Summoning; yield return null; if (l > Life) shot = l - Life; }
            Check(pointed && shot == BeastMasterBrain.Defaults.ShotDamage, $"it points the staff and shoots, a weak {shot} half-hearts");
            // Dead: the wolf goes too.
            yield return Until(() => b.Wolf != null, 12f);
            g.Hurt(9999, Vector3.zero);
            yield return new WaitForSeconds(1f);
            var gone = Until(() => Wolves.Count == 0, 40f); gm.SetDevMode(true); gm.Player.Teleport(At(30, 30)); yield return gone;
            Check(Wolves.Count == 0, "with its master dead the wolf does not stay for ever");

            // Neither ever comes by itself.
            var rng = new System.Random(5); bool never = true;
            for (int i = 0; i < 20000; i++) { var any = GoblinSpawner.Any(rng); never &= any != GoblinKind.Brute && any != GoblinKind.BeastMaster; }
            for (int i = 0; i < 2000; i++) never &= !GoblinSpawner.Compose(rng, 3 + i % 8, i % 2 == 0).Any(x => x == GoblinKind.Brute || x == GoblinKind.BeastMaster);
            Check(never, "neither of them ever spawns in the wild");
            Empty();
        }

        // ---- the fortress and the kingdom in a real world ----------------------------------------------------------------------

        IEnumerator Go(BigSites.Plan p, Vector3Int local, float seconds)
        {
            gm.Player.Teleport(p.At(local) + new Vector3(.5f, .1f, .5f));
            yield return Until(() => world.IsStreamed((int)Me.x / Chunk.S, (int)Me.z / Chunk.S), 60f);
            yield return new WaitForSeconds(seconds);
        }

        IEnumerator Places()
        {
            var big = world.Sites.Dungeons.Big;
            gm.SetDevMode(true);
            gm.GetComponent<GoblinSpawner>().enabled = true;   // it also brings the guards of every dungeon
            var fort = big.Nearest(BigKind.Fortress, 2931, 3373, 1);
            Check(fort != null, "a fortress at " + fort?.At(fort.V.Entrance));
            if (fort != null)
            {
                yield return Go(fort, fort.V.Entrance + Vector3Int.up * 2, 8f);
                var mid = new Vector3Int(fort.V.W / 2, fort.V.Floor + 1, fort.V.D / 2);
                yield return Go(fort, mid, 8f);
                int posts = fort.V.Markers.Count(m => m.Kind == MarkerKind.GoblinSpawn), there = Goblin.All.Count(g => g != null && fort.Box.Contains(Vector3Int.FloorToInt(g.transform.position)));
                Check(there >= posts * .8f, $"{there} of its {posts} goblins are there, {Goblin.All.Count(g => g.Kind == GoblinKind.Brute)} brutes and {Goblin.All.Count(g => g.Kind == GoblinKind.BeastMaster)} beast masters");
                int stuck = Goblin.All.Count(g => g != null && fort.Box.Contains(Vector3Int.FloorToInt(g.transform.position)) && BlockInfo.IsSolid(Block(Vector3Int.FloorToInt(g.transform.position + Vector3.up * 1.2f))));
                Check(stuck == 0, "none of them in a wall");
                float frames = 0f; int n = 0; float worst = 0f;
                while (n < 240) { yield return null; frames += Time.unscaledDeltaTime; worst = Mathf.Max(worst, Time.unscaledDeltaTime); n++; }
                Check(frames / n < 1f / 45f, $"with all of them there: {n / frames:0} frames a second (limited to 60), the longest {worst * 1000f:0} ms");
            }
            var king = big.Nearest(BigKind.Kingdom, 857, 3879, 1);
            Check(king != null, "a dwarf kingdom at " + king?.At(king.V.Entrance));
            if (king == null) yield break;
            yield return Go(king, king.V.Entrance + Vector3Int.up * 2, 8f);
            var spot = king.V.Markers.First(m => m.Kind == MarkerKind.Craftsman).Pos;
            yield return Go(king, spot + new Vector3Int(0, 0, -3), 3f);
            var dwarf = KingdomLife.Instance.Dwarf;
            Check(dwarf != null && (dwarf.transform.position - king.At(spot)).magnitude < 1.5f, "the last dwarf stands in his workshop");
            Check(!Goblin.All.Any(g => g != null && king.Box.Contains(Vector3Int.FloorToInt(g.transform.position))), "no goblins in the kingdom");

            // Trade: near him, with coins.
            if (dwarf != null)
            {
                gm.SetDevMode(false); Fresh(); gm.Player.Teleport(dwarf.transform.position + dwarf.transform.forward * 2.6f + Vector3.up * .1f); yield return new WaitForSeconds(.3f);
                for (int i = 0; i < gm.Inventory.Slots.Length; i++) if (i != Inventory.BookSlot) gm.Inventory.Slots[i] = default;
                gm.Inventory.Add(ItemStack.Of(ItemId.GoldCoin, 14));
                gm.OpenScreen(UiScreen.Trade, null);
                ContainerOps.Run(new UiOp { Kind = UiOpKind.Trade, Index = 1 }); yield return null;
                Check(gm.Inventory.CountOf((ushort)ItemId.SpeedRune2) == 1 && gm.Inventory.CountOf((ushort)ItemId.GoldCoin) == 14 - KingdomSettings.RunePrice[1], "he sells you a speed rune II");
                gm.Inventory.Add(ItemStack.Of(ItemId.GoldCoin, 30)); gm.SetDevMode(true);
                gm.Player.Teleport(dwarf.transform.position + Vector3.up * 14f); yield return null;
                ContainerOps.Run(new UiOp { Kind = UiOpKind.Trade, Index = 0 }); yield return null;
                Check(gm.Inventory.CountOf((ushort)ItemId.SpeedRune1) == 0, "not from far away");
                gm.SetInventoryOpen(false);
            }
            // Spiders: one to a corner.
            gm.SetDevMode(true);
            yield return Go(king, new Vector3Int(king.V.W / 2, king.V.Floor + 2, king.V.D / 2), 6f);
            int spiders = KingdomLife.Instance.SpiderCount;
            Check(spiders >= 4 && WildAnimal.All.Where(a => a != null && a.Spider != SpiderKind.None).All(a => a.Spider == SpiderKind.Scout), spiders + " lone hunting spiders in the dark round you, none of another kind");
            // One comes for you.
            gm.SetDevMode(false); Fresh();
            var sp = WildAnimal.All.Where(a => a != null && a.Spider == SpiderKind.Scout).OrderBy(a => (a.transform.position - Me).magnitude).FirstOrDefault();
            if (sp != null)
            {
                var c = king.V.Markers.Where(m => m.Kind == MarkerKind.Spider).OrderBy(m => (king.At(m.Pos) - sp.transform.position).magnitude).First();
                gm.Player.Teleport(sp.transform.position + (king.At(new Vector3Int(king.V.W / 2, c.Pos.y, king.V.D / 2)) - sp.transform.position).normalized * 5f + Vector3.up * .3f);
                bool bit = false; float until = Time.time + 25f;
                while (Time.time < until && !bit) { bit = Life < 20; yield return null; }
                Check(bit, "come near and it attacks");
            }
            gm.SetDevMode(true);
        }

        // ---- pictures -------------------------------------------------------------------------------------------------

        void Shoot(string name, Vector3 from, Vector3 at, float fov = 55f)
        {
            const int W = 1100, H = 700;
            var go = new GameObject("Shot");
            var cam = go.AddComponent<Camera>();
            cam.CopyFrom(Camera.main);
            cam.fieldOfView = fov;
            go.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
            var rt = new RenderTexture(W, H, 24) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var pic = new Texture2D(W, H, TextureFormat.RGB24, false);
            pic.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), pic.EncodeToPNG());
            RenderTexture.active = null; cam.targetTexture = null; rt.Release();
            Destroy(rt); DestroyImmediate(go);
        }

        IEnumerator Pictures()
        {
            Fresh(); Empty(); gm.SetDevMode(true);
            Time.captureDeltaTime = 1f / 60f;
            Stand(At(12, -16), At(0, 0));
            yield return new WaitForSeconds(.5f);
            Goblin Still(GoblinKind k, float x, float z) { var g = Goblin.Spawn(k, At(x, z)); g.enabled = false; g.transform.rotation = Quaternion.LookRotation(Vector3.back); g.HoldPose(); return g; }
            Vector3 F(Transform t, float side, float up, float front) => t.position + t.right * side + Vector3.up * up + t.forward * front;
            var w = Still(GoblinKind.Warrior, -3, 0); var brute = Still(GoblinKind.Brute, 0, 0); var master = Still(GoblinKind.BeastMaster, 3, 0);
            yield return new WaitForSeconds(.2f);
            Shoot("orcs", At(0, -6) + Vector3.up * 1.7f, At(0, 0) + Vector3.up * 1.2f);
            var b = brute.transform; var m = master.transform;
            Shoot("brute-front", F(b, .9f, 1.8f, 3.0f), b.position + Vector3.up * 1.3f); Shoot("brute-back", F(b, -1.4f, 1.9f, -3f), b.position + Vector3.up * 1.2f);
            Shoot("brute-face", F(b, .4f, 2.1f, 1.7f), b.position + Vector3.up * 2.0f, 45f);
            Shoot("master-front", F(m, .8f, 1.5f, 2.7f), m.position + Vector3.up * 1.1f); Shoot("master-back", F(m, -1.4f, 1.8f, -2.6f), m.position + Vector3.up * 1.1f);
            Shoot("master-face", F(m, .3f, 1.7f, 1.5f), m.position + Vector3.up * 1.6f, 45f);
            brute.HoldPose(false, true, true); Shoot("brute-swing", F(b, 2.6f, 1.9f, 2.6f), b.position + Vector3.up * 1.4f);
            master.Summoning = true; master.HoldPose(false, true, false, .3f); Shoot("master-call", F(m, 1.9f, 1.6f, 3f), m.position + Vector3.up * 1.4f);
            master.Summoning = false; master.HoldPose(false, true, false, .1f); Shoot("master-shoot", F(m, 1.9f, 1.6f, 3f), m.position + Vector3.up * 1.2f);
            Empty();
            var wolf = WildAnimal.Spawn(new WildlifeGroup(false, false), At(-1.3f, 0)); var dire = WildAnimal.Spawn(new WildlifeGroup(false, false) { Dire = true }, At(1.3f, 0));
            foreach (var a in new[] { wolf, dire }) { a.enabled = false; a.transform.rotation = Quaternion.LookRotation(Vector3.back); }
            yield return new WaitForSeconds(1.5f);
            Shoot("wolves", At(.6f, -4) + Vector3.up * 1.4f, At(0, 0) + Vector3.up * .6f); Shoot("dire-side", F(dire.transform, 2.6f, 1.1f, 1f), dire.transform.position + Vector3.up * .6f);
            Empty();
            // the blocks and the totem
            int bx = X - 6; world.BeginBatch();
            for (var t = BlockType.FortStone; t <= BlockType.GoblinTotem; t++) { world.SetBlock(bx, Y, Z + 4, t); if (t == BlockType.FortBanner) t = BlockType.FortHalf; if (t != BlockType.GoblinTotem && !HalfBlocks.IsHalf(t)) world.SetBlock(bx, Y + 1, Z + 4, t); bx += t == BlockType.DwarfHalf ? 2 : 1; }
            world.EndBatch();
            yield return new WaitForSeconds(.6f);
            Shoot("blocks", new Vector3(X, Y + 2.2f, Z - 2f), new Vector3(X, Y + .9f, Z + 4));
            Shoot("totem", new Vector3(bx - .5f + 1.1f, Y + 1.5f, Z + 2f), new Vector3(bx - .5f, Y + .7f, Z + 4.5f), 45f);
            Time.captureDeltaTime = 0f;
        }

        IEnumerator SitePictures(BigKind kind)
        {
            var big = world.Sites.Dungeons.Big;
            gm.GetComponent<GoblinSpawner>().enabled = true;
            if (big != null)
            {
                var p = kind == BigKind.Fortress ? big.Nearest(kind, 2931, 3373, 1) : big.Nearest(kind, 857, 3879, 1);
                var v = p.V; int f = v.Floor;
                Vector3 L(float x, float y, float z) => p.At(Vector3Int.zero) + new Vector3(.5f, 0f, .5f) + (Vector3)p.Right * x + Vector3.up * y + (Vector3)p.Forward * z;
                yield return Go(p, v.Entrance + Vector3Int.up * 6, 14f);
                yield return Go(p, new Vector3Int(v.W / 2, f + 3, v.D / 2), 12f);
                foreach (var g in Goblin.All.ToArray()) if (g != null) g.enabled = false;
                float mx = v.W / 2f;
                if (kind == BigKind.Fortress)
                {
                    Shoot("fort-front", L(mx + 16, f + 14, -32), L(mx, f + 10, 30), 62f); Shoot("fort-above", L(-22, f + 62, -26), L(mx, f, v.D * .45f), 62f);
                    Shoot("fort-gate", L(mx + 3, f + 4, -12), L(mx, f + 8, 14), 65f);
                    Shoot("fort-mouth", L(mx - 5, f + 3, -5), L(mx, f + 6, 8), 70f); Shoot("fort-flags", L(24, f + 8, -4), L(17, f + 14, 10), 65f); Shoot("fort-roof", L(mx - 26, f + 30, 4), L(mx, f + 30, 48), 65f); Shoot("fort-yard", L(20, f + 6, 16), L(mx + 14, f + 4, 34), 70f);
                    // a look into every kind of room, from beside its first goblin or crate
                    var seen = new HashSet<string>(); int n = 0;
                    foreach (var m in v.Markers)
                    {
                        if (m.Kind != MarkerKind.GoblinSpawn && m.Kind != MarkerKind.LootCrate || m.Tag == null || !seen.Add(m.Tag) || n >= 24) continue;
                        gm.Player.Teleport(p.At(m.Pos) + new Vector3(.5f, 1.2f, .5f)); yield return new WaitForSeconds(.7f);
                        Room(p, m.Pos, "fort-room-" + (n++).ToString("00") + "-" + m.Tag.Replace(' ', '_').Replace("'", ""));
                    }
                }
                else
                {
                    Shoot("king-front", L(mx + 6, f + 14, -34), L(mx, f + 16, 26), 72f); Shoot("king-gate", L(mx - 6, f + 3, -4), L(mx, f + 14, 26), 75f);
                    Shoot("king-hall", L(mx, f + 5, 44), L(mx, f + 1, 90), 75f); Shoot("king-hall-high", L(mx - 12, f + 13, 46), L(mx + 6, f - 12, 78), 75f);
                    Shoot("king-hall-low", L(mx + 13, f - 20, 46), L(mx - 6, f - 6, 78), 75f); Shoot("king-throne", L(mx, f + 5, 98), L(mx, f + 5, 116), 75f);
                    var c = v.Markers.First(m => m.Kind == MarkerKind.Craftsman);
                    gm.Player.Teleport(p.At(c.Pos) + Vector3.up * 9f); yield return new WaitForSeconds(1.5f);
                    var d = KingdomLife.Instance.Dwarf;
                    if (d != null)
                    {
                        var t = d.transform;
                        Shoot("dwarf-shop", t.position + t.forward * 5f + t.right * 2f + Vector3.up * 2.2f, t.position + Vector3.up * 1f, 65f);
                        Shoot("dwarf-front", t.position + t.forward * 1.7f + t.right * .5f + Vector3.up * 1.5f, t.position + Vector3.up * .9f, 50f);
                        Shoot("dwarf-face", t.position + t.forward * 1.1f + t.right * .2f + Vector3.up * 1.35f, t.position + Vector3.up * 1.1f, 45f);
                    }
                    var seen = new HashSet<string>(); int n = 0;
                    foreach (var m in v.Markers)
                        if (m.Kind == MarkerKind.LootCrate && m.Tag != null && seen.Add(m.Tag)) { gm.Player.Teleport(p.At(m.Pos) + new Vector3(.5f, 1.2f, .5f)); yield return new WaitForSeconds(.7f); Room(p, m.Pos, "king-room-" + (n++).ToString("00") + "-" + m.Tag.Replace(' ', '_').Replace("'", "")); }
                }
            }
        }

        /// <summary>From the place in this room (within 9 blocks, in sight) that sees furthest over the marker.</summary>
        void Room(BigSites.Plan p, Vector3Int at, string name)
        {
            var to = p.At(at) + new Vector3(.5f, 1.2f, .5f); Vector3 best = to + Vector3.up; float far = 0f;
            for (int a = 0; a < 32; a++)
            {
                float t = a * Mathf.PI / 16f; var way = new Vector3(Mathf.Sin(t), .12f, Mathf.Cos(t)); float d = 0f;
                while (d < 11f && !BlockInfo.IsSolid(Block(Vector3Int.FloorToInt(to + way * (d + .7f))))) d += .25f;
                if (d > far) { far = d; best = to + way * d; }
            }
            Shoot(name, best + Vector3.up * .5f, to - (best - to).normalized * 2f, 75f);
        }

        IEnumerator Panels()
        {
            IEnumerator Shot(string name)
            {
                yield return new WaitForSecondsRealtime(.8f); yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png")); yield return new WaitForSecondsRealtime(.4f);
            }
            gm.SetDevMode(false); Fresh();
            Stand(At(0, 0), At(0, 5));
            gm.Inventory.Add(ItemStack.Of(ItemId.GoldCoin, 14)); gm.Inventory.Add(ItemStack.Of(ItemId.SpeedRune1, 2)); gm.Inventory.Add(ItemStack.Of(ItemId.ThriftRune2, 1)); gm.Inventory.Add(ItemStack.Of(ItemId.BountyRune3, 1)); gm.Inventory.Add(ItemStack.Of(ItemId.StorageRune, 2)); gm.Inventory.Add(ItemStack.Of((ItemId)BlockType.GoblinTotem, 1));
            gm.OpenScreen(UiScreen.Trade, null); yield return Shot("panel-trade"); gm.SetInventoryOpen(false);
            foreach (var t in new[] { BlockType.ElectricFurnace, BlockType.Macerator, BlockType.BatteryBox })
            {
                world.SetBlock(X, Y, Z + 3, t); yield return null;
                var e = Machines.Instance.Get(new Vector3Int(X, Y, Z + 3)); e.Runes[0] = ItemStack.Of(t == BlockType.BatteryBox ? ItemId.StorageRune : ItemId.SpeedRune1, 1);
                gm.OpenScreen(UiScreen.Machine, e); yield return Shot("panel-" + t); gm.SetInventoryOpen(false);
            }
        }

        // ---- two games ------------------------------------------------------------------------------------------------

        static string WorldName => "kingmp-temp" + MultiplayerTest.Slot;
        static string Note(string f) => Path.Combine(folder, f);
        static void Mark(string f) => File.WriteAllText(Note(f), "");
        IEnumerator Marked(string f, float seconds) => Until(() => File.Exists(Note(f)), seconds);
        const int DwarfX = 857, DwarfZ = 3879;

        IEnumerator Host()
        {
            foreach (var old in SaveSystem.List()) if (old.Name == WorldName) SaveSystem.Delete(old);
            var info = SaveSystem.Create(WorldName, 12345);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(2f);
            world = gm.World;
            Quiet();
            gm.SetDevMode(true);
            gm.Player.Teleport(At(0, 12));
            yield return new WaitForSeconds(1.5f);
            Hall();
            world.SetBlock(X + 6, Y, Z + 6, BlockType.ElectricFurnace);
            gm.Player.Teleport(At(24, 24));
            NetSession.Instance.Host(false);
            yield return Until(() => Net.IsHost, 10f);
            Mark("host-ready");
            yield return Until(() => NetServer.Instance != null && NetServer.Instance.Players.Any(p => p.Welcomed), 90f);
            Check(NetServer.Instance.Players.Any(p => p.Welcomed), "a friend joined");
            yield return Marked("in-place", 60f);
            var friend = NetServer.Instance.Players.First(p => p.Welcomed);
            var brute = Goblin.Spawn(GoblinKind.Brute, At(-4, 0)); var master = Goblin.Spawn(GoblinKind.BeastMaster, At(4, -2));
            foreach (var g in new[] { brute, master }) g.transform.rotation = Quaternion.LookRotation(Vector3.forward);
            Mark("spawned");
            yield return Marked("saw", 60f);
            Check(((BeastMasterBrain)master.Brain).Called > 0, "the beast master called its wolf at the friend");
            Empty();
            // Runes and coins for the friend.
            friend.Inventory.Slots[0] = ItemStack.Of(ItemId.GoldCoin, 20); friend.Inventory.Slots[1] = ItemStack.Of(ItemId.SpeedRune1, 2);
            Mark("runes");
            yield return Marked("rune-in", 25f);
            var oven = Machines.Instance.Get(new Vector3Int(X + 6, Y, Z + 6));
            yield return Until(() => oven.Runes.Count(r => !r.IsEmpty) == 1, 5f);
            Check(oven.Runes.Count(r => r.id == (ushort)ItemId.SpeedRune1) == 1 && friend.Inventory.CountOf((ushort)ItemId.SpeedRune1) == 1, "the friend's rune is in the machine");
            // The dwarf.
            Mark("go-dwarf");
            yield return Marked("traded", 90f);
            yield return new WaitForSeconds(.5f);
            Check(friend.Inventory.CountOf((ushort)ItemId.ThriftRune1) == 1 && friend.Inventory.CountOf((ushort)ItemId.GoldCoin) == 20 - KingdomSettings.RunePrice[0], "the friend bought one rune, and only one, for its price");
            yield return Marked("client-done", 40f);
            gm.ExitToTitle();
            yield return null; yield return null;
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
            Check(gm.InGame && Net.IsClient, "joined");
            if (!gm.InGame) yield break;
            world = gm.World;
            PlayerController.TestHeld = held; PlayerController.TestDown = down;
            gm.SetDevMode(true);
            float until = Time.realtimeSinceStartup + 5f;
            while (Time.realtimeSinceStartup < until) { Stand(At(0, 8), At(0, 0)); yield return null; }
            gm.SetDevMode(false);
            yield return new WaitForSeconds(1f);
            Mark("in-place");
            yield return Marked("spawned", 20f);
            Goblin Copy(GoblinKind k) => Goblin.All.FirstOrDefault(g => g != null && g.Kind == k);
            yield return Until(() => Copy(GoblinKind.Brute) != null && Copy(GoblinKind.BeastMaster) != null, 10f);
            Check(Copy(GoblinKind.Brute) != null && Copy(GoblinKind.BeastMaster) != null, "sees the brute and the beast master");
            bool raised = false, swung = false, wolf = false, hurt = false; until = Time.realtimeSinceStartup + 30f;
            while (Time.realtimeSinceStartup < until && !(raised && swung && wolf && hurt))
            {
                var b = Copy(GoblinKind.Brute); var m = Copy(GoblinKind.BeastMaster);
                raised |= m != null && m.Summoning; swung |= b != null && b.Swinging; wolf |= WildAnimal.All.Any(a => a != null && a.Dire); hurt |= Life < 20;
                if (gm.Dead) gm.Player.Health.Respawn();
                yield return null;
            }
            Check(raised, "sees the staff go up"); Check(wolf, "sees a dire wolf"); Check(swung, "sees the brute swing"); Check(hurt, "and is hit");
            gm.SetDevMode(true); Mark("saw");
            yield return Marked("runes", 20f);
            yield return Until(() => gm.Inventory.CountOf((ushort)ItemId.SpeedRune1) == 2, 8f);
            Stand(At(6, 3.6f), At(6, 6)); yield return new WaitForSeconds(1f);
            var at = new Vector3Int(X + 6, Y, Z + 6);
            Check(Block(at) == BlockType.ElectricFurnace, "sees the furnace");
            NetClient.SendAct(ActKind.UseOrPlace, at, at + Vector3Int.back, false); yield return Until(() => gm.Screen == UiScreen.Machine, 4f); yield return new WaitForSeconds(.4f);
            ContainerOps.Run(new UiOp { Kind = UiOpKind.QuickMove, Area = SlotArea.Bag, Index = 1 }); yield return new WaitForSeconds(1f);
            int inside = Machines.Instance.Get(at)?.Runes.Count(r => !r.IsEmpty) ?? 0;
            Check(inside >= 1, "shift-click puts a rune in the furnace (" + inside + ")");
            if (inside == 2) { ContainerOps.Run(new UiOp { Kind = UiOpKind.QuickMove, Area = SlotArea.Upgrade, Index = 1 }); yield return new WaitForSeconds(1f); }
            Mark("rune-in");
            gm.SetInventoryOpen(false);
            yield return Marked("go-dwarf", 20f);
            // The kingdom, from the seed alone: the friend's game works out where the dwarf is.
            gm.Player.Teleport(new Vector3(DwarfX, 620f, DwarfZ));
            yield return new WaitForSeconds(6f);
            BigSites.Plan king = null;
            yield return Until(() => (king = world.Sites?.Dungeons.Big.Known(BigKind.Kingdom, Me)) != null, 40f);
            Check(king != null, "the friend's game knows the kingdom");
            if (king != null && Craftsman.Spot(king, out var feet, out var way))
            {
                until = Time.realtimeSinceStartup + 14f;
                while (Time.realtimeSinceStartup < until) { gm.Player.Teleport(feet + way * 2.6f + Vector3.up * .2f); yield return null; }
                Check(KingdomLife.Instance.Dwarf != null, "sees the dwarf");
                gm.OpenScreen(UiScreen.Trade, null); yield return new WaitForSeconds(.5f);
                ContainerOps.Run(new UiOp { Kind = UiOpKind.Trade, Index = 3 }); yield return new WaitForSeconds(1.5f);
                Check(gm.Inventory.CountOf((ushort)ItemId.ThriftRune1) == 1, "and buys a thrift rune");
                gm.SetInventoryOpen(false);
            }
            Mark("traded");
            yield return new WaitForSeconds(2f);
            Check(gm.Inventory.CountOf((ushort)ItemId.ThriftRune1) == 1 && gm.Inventory.CountOf((ushort)ItemId.GoldCoin) == 20 - KingdomSettings.RunePrice[0], "and still has it a moment later");
            Mark("client-done");
            gm.ExitToTitle();
            yield return new WaitForSeconds(.5f);
        }
    }
}
