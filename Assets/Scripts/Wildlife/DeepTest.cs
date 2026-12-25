using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// "-deeptest FOLDER": the lava frog and the cave mushrooms in the running game: the tongue and the pull, stepping aside, killing it, where
    /// frogs and mushrooms appear in a real world, picking, roasting and eating. "-deeptest FOLDER -deeppart shots" takes pictures instead (needs a
    /// graphics card, not a window). "-mptest froghost -frogrun FOLDER" and "-mptest frogclient -frogrun FOLDER": a friend is caught and kills it.
    /// </summary>
    public sealed class DeepTest : MonoBehaviour
    {
        static string folder;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var args = System.Environment.GetCommandLineArgs();
            bool net = MultiplayerTest.Mode == "froghost" || MultiplayerTest.Mode == "frogclient";
            int at = System.Array.IndexOf(args, net ? "-frogrun" : "-deeptest");
            if (at < 0 || at + 1 >= args.Length) return;
            folder = args[at + 1];
            Directory.CreateDirectory(folder);
            new GameObject("Deep test").AddComponent<DeepTest>();
        }

        GameManager gm;
        VoxelWorld world;
        int passed, failed;
        readonly HashSet<KeyCode> held = new HashSet<KeyCode>(), down = new HashSet<KeyCode>();

        void Check(bool ok, string label)
        {
            if (ok) passed++; else failed++;
            Debug.Log("[Deep] " + (ok ? "PASS " : "FAIL ") + label);
        }

        static IEnumerator Until(System.Func<bool> done, float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < end) yield return null;
        }

        const int X = WildlifeArena.X, Y = WildlifeArena.Y, Z = WildlifeArena.Z;
        static Vector3 At(float x, float z) => WildlifeArena.At(x, z);
        static Vector3Int Home => new Vector3Int(X, Y - 1, Z);
        Vector3 Me => gm.Player.transform.position;

        /// <summary>A pool of lava 9 x 9 in the meadow, its shore five blocks from the middle; the frog lies two from the shore at z = 3.</summary>
        void Pool()
        {
            WildlifeArena.Build(world, false);
            world.BeginBatch();
            for (int x = -4; x <= 4; x++) for (int z = -4; z <= 4; z++) { world.SetBlock(X + x, Y - 2, Z + z, BlockType.Stone); world.SetBlock(X + x, Y - 1, Z + z, BlockType.Lava); }
            world.EndBatch();
        }

        LavaFrog Frog() => LavaFrog.Spawn(Home + new Vector3Int(0, 0, 3), At(0, 5));

        void Stand(Vector3 at, Vector3 lookAt)
        {
            gm.Player.Teleport(at + Vector3.up * .02f);
            Look(lookAt);
        }

        void Look(Vector3 lookAt)
        {
            var d = lookAt - (Me + Vector3.up * 1.62f);
            gm.Player.Yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            gm.Player.Pitch = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
        }

        void Quiet()
        {
            foreach (var c in new MonoBehaviour[] { gm.GetComponent<GoblinSpawner>(), gm.GetComponent<WildlifeDirector>(), gm.GetComponent<WildlifeSpawner>(), gm.GetComponent<NatureManager>(), gm.GetComponent<AnimalSpawner>(), gm.GetComponent<GolemSpawner>(), gm.GetComponent<LavaFrogs>(), gm.GetComponent<Blindhorns>() })
                if (c != null) c.enabled = false;
        }

        /// <summary>One of these lies on the ground near by.</summary>
        bool Lying(ItemId id)
        {
            var near = new List<(int id, ItemStack stack, Vector3 pos)>();
            DroppedItems.Near(Me, 40f, near);
            return near.Any(d => d.stack.id == (ushort)id);
        }

        void Fresh() { gm.Player.Health.Respawn(); gm.Player.Stamina.Refill(); gm.Player.Food.Clear(); }

        IEnumerator Start()
        {
            while (GameManager.Instance == null) yield return null;
            yield return null;
            gm = GameManager.Instance;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
            bool shots = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "shots") >= 0;
            var run = MultiplayerTest.Mode == "froghost" ? Host() : MultiplayerTest.Mode == "frogclient" ? Client() : Alone(shots);
            while (true)
            {
                bool more;
                try { more = run.MoveNext(); }
                catch (System.Exception e) { Debug.LogException(e); failed++; break; }
                if (!more) break;
                yield return run.Current;
            }
            PlayerController.TestHeld = PlayerController.TestDown = null;
            Debug.Log($"[Deep] FINISHED passed={passed} failures={failed}");
            Application.Quit(failed == 0 ? 0 : 1);
        }

        IEnumerator Alone(bool shots)
        {
            var info = SaveSystem.Create("deeptest-temp" + System.Diagnostics.Process.GetCurrentProcess().Id, 4242);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(2f);
            world = gm.World;
            Quiet();
            gm.SetDevMode(true);
            gm.Player.Teleport(At(0, 12));
            yield return new WaitForSeconds(1.5f);
            Pool();
            gm.SetDevMode(false);
            PlayerController.TestHeld = held; PlayerController.TestDown = down;
            yield return System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "ground") >= 0 ? Ground() : shots ? Pictures() : Rules();
            gm.ExitToTitle();
            yield return null; yield return null;
            Check(LavaFrog.All.Count == 0, "no frog is left behind after leaving");
            SaveSystem.Delete(info);
        }

        IEnumerator Rules()
        {
            // ---- caught ---------------------------------------------------------------------------------------------
            Fresh();
            Stand(At(0, 28), At(0, 0));
            var frog = Frog();
            yield return new WaitForSeconds(2f);
            Check(!frog.Provoke() && frog.Attack < 0f && gm.Player.Health.Current == 20 && (frog.transform.position - new Vector3(X + .5f, Y, Z + 3.5f)).magnitude < .01f, "beyond its reach it just lies there");
            Stand(At(0, 18), At(0, 0));
            yield return null;
            Check(frog.Provoke(), "its tongue reaches 14 blocks and more");
            Destroy(frog.gameObject);
            frog = Frog();
            Fresh();
            Stand(At(0, 7), At(0, 0));
            float sat = Time.time;
            yield return Until(() => frog.Attack >= 0f, 60f);
            Check(frog.Attack >= 0f && Time.time - sat > LavaFrog.ThinkMin - .1f, $"it sits there for a while before it goes for you ({Time.time - sat:0.0} s)");
            var from = Me; bool out_ = false, lava = false; int first = 20; float opened = Time.time;
            while (Time.time - opened < 2.2f)
            {
                out_ |= frog.TongueOut;
                if (first == 20 && gm.Player.Health.Current < 20) { first = gm.Player.Health.Current; Check(Time.time - opened > LavaFrog.Windup - .05f, $"its mouth is open for {Time.time - opened:0.00} s before you are hit"); }
                lava |= world.GetBlock(Mathf.FloorToInt(Me.x), Mathf.FloorToInt(Me.y + .1f), Mathf.FloorToInt(Me.z)) == BlockType.Lava;
                yield return null;
            }
            Check(out_ && first == 20 - LavaFrog.TongueDamage, $"the tongue shoots out and costs {20 - first} half-hearts");
            Check(lava && Me.z < from.z - 2f, $"and pulls you into the lava ({from.z - Me.z:0.0} blocks)");
            int left = gm.Player.Health.Current;
            Check(left < first, $"which burns ({left} half-hearts left)");
            gm.SetDevMode(true);
            Fresh();

            // ---- under, and up somewhere else ------------------------------------------------------------------------
            var was = frog.Cell;
            yield return Until(() => frog.Under, 4f);
            Check(frog.Under, "after one attack it goes under");
            yield return new WaitForSeconds(LavaFrog.SinkTime + .1f);
            frog.Hurt(12);
            Check(frog.Health == LavaFrog.FullHealth && frog.RayHit(frog.transform.position + Vector3.up * 3f, Vector3.down) < 0f, "nothing to hit while it is under");
            float sank = Time.time;
            yield return Until(() => !frog.Under, LavaFrog.UnderMax + 2f);
            float gone = (frog.Cell - was).magnitude;
            Check(!frog.Under && Time.time - sank > LavaFrog.UnderMin - LavaFrog.SinkTime - .5f && gone >= LavaFrog.MoveMin, $"and comes up again after {Time.time - sank:0.0} s, {gone:0.0} blocks away");
            Check(LavaFrogs.Fits(world, frog.Cell) && LavaFrogs.ShoreOf(world, frog.Cell, out _) && (frog.transform.position - new Vector3(frog.Cell.x + .5f, frog.Cell.y + 1f, frog.Cell.z + .5f)).magnitude < .01f, "in open lava near a shore");
            Destroy(frog.gameObject);
            gm.SetDevMode(false);

            // ---- dodging it -----------------------------------------------------------------------------------------
            gm.Inventory.Slots[0] = ItemStack.Of(ItemId.IronSword, 1); gm.Inventory.Selected = 0;
            frog = Frog();
            Fresh();
            Stand(At(0, 7), At(0, 0));
            yield return new WaitForSeconds(.5f);
            Check(frog.Provoke(), "it goes for you again");
            yield return Until(() => frog.Attack > .3f, 2f);
            held.Add(KeyCode.Mouse1); held.Add(KeyCode.A);
            yield return null;
            down.Add(KeyCode.Space); yield return null; down.Clear(); held.Clear();
            yield return Until(() => frog.Attack < 0f, 4f);
            Check(gm.Player.Health.Current == 20 && Me.z > At(0, 5.5f).z, "a dodge while its mouth is open: it misses");
            Destroy(frog.gameObject);

            // ---- dead -------------------------------------------------------------------------------------------------
            var hands = FindAnyObjectByType<BlockInteraction>();
            frog = Frog();
            Fresh();
            Stand(At(0, 5), frog.transform.position + Vector3.up * .2f);
            yield return new WaitForSeconds(.7f);
            int splats = HitSplat.Shown;
            Look(frog.transform.position + Vector3.up * .2f);
            bool struck = hands.StrikeForTest(frog.transform.position + Vector3.up * .2f);
            Check(struck && frog.Health == LavaFrog.FullHealth - 12 && HitSplat.Shown > splats, $"an iron sword hurts it but does not kill it ({frog.Health} health left)");
            yield return Until(() => frog.Under || frog.Attack >= 0f, 3f);
            Check(frog.Under || frog.Attack >= 0f, "being hit gets a rise out of it");
            Destroy(frog.gameObject);
            frog = Frog();
            yield return new WaitForSeconds(.1f);
            for (int i = 0; i < 4; i++) frog.Hurt(12);
            yield return new WaitForSeconds(.5f);
            Check(LavaFrog.All.Count == 0, "four hits with an iron sword and it is gone");
            Check(Lying(ItemId.Coal) || gm.Inventory.CountOf((ushort)ItemId.Coal) > 0, "it leaves coal on the shore");

            // ---- mushrooms ------------------------------------------------------------------------------------------
            var spot = Vector3Int.FloorToInt(At(10, 10));
            world.SetBlock(spot.x, spot.y - 1, spot.z, BlockType.SoftStone);
            world.SetBlock(spot.x, spot.y, spot.z, BlockType.CaveMushroom);
            Check(world.GetBlock(spot.x, spot.y, spot.z) == BlockType.CaveMushroom && !BlockInfo.IsSolid(BlockType.CaveMushroom), "mushrooms stand on the floor and you walk through them");
            var got = new List<ItemStack>();
            Mining.Drops(BlockType.CaveMushroom, spot.x, spot.y, spot.z, got);
            Check(got.Count == 1 && got[0].id == (ushort)ItemId.CaveMushroom && Mining.BreakTime(BlockType.CaveMushroom, 0, out float secs, out _) && secs < .1f, "a touch picks one");
            DroppedItems.ClearAll();
            world.SetBlock(spot.x, spot.y - 1, spot.z, BlockType.Air);
            yield return null;
            Check(world.GetBlock(spot.x, spot.y, spot.z) == BlockType.Air && Lying(ItemId.CaveMushroom), "dig the floor away and it drops");
            Fresh();
            gm.Player.Health.SetCurrent(10);
            Check(gm.Player.Food.Eat((ushort)ItemId.CaveMushroom) && gm.Player.Health.Cap == 22 && gm.Player.Food.Eat((ushort)ItemId.RoastedMushroom), "you can eat them, raw and roasted");
            Check(Recipes.SmeltFor((ushort)ItemId.CaveMushroom).Output == (ushort)ItemId.RoastedMushroom && ItemIcons.TryGet((ushort)ItemId.CaveMushroom, out _) && ItemIcons.TryGet((ushort)ItemId.RoastedMushroom, out _), "they roast in a furnace, and have pictures");

            // ---- where they grow, and where frogs live, in a real world ----------------------------------------------
            var g = world.Generator;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            foreach (bool deep in new[] { false, true })
            {
                int patches = 0, all = 0, clumps = 0, most = 0, tries = 0;
                foreach (var mid in MushroomPatches.Middles(g, 3200, 3200, 1200, deep))
                {
                    if (tries++ >= 40) break;
                    int n = MushroomPatches.Count(g, mid, out _);
                    all++; most = Mathf.Max(most, n);
                    if (n >= 6) { patches++; clumps += n; }
                    if (tries % 4 == 0) yield return null;
                }
                int squares = MushroomPatches.Middles(g, 3200, 3200, 1200, deep).Count();
                float per = patches / (float)all * squares;   // over 1200 x 1200 blocks
                Check(patches > 0 && clumps / Mathf.Max(1, patches) >= 14, $"tier {(deep ? 2 : 1)}: {per:0} patches of mushrooms in 1200 x 1200 blocks (one per {1200f / Mathf.Sqrt(Mathf.Max(.1f, per)):0} x {1200f / Mathf.Sqrt(Mathf.Max(.1f, per)):0}), {clumps / (float)Mathf.Max(1, patches):0} clumps in each, {most} at most");
            }
            // Planning the mazes ahead of a walking player must not be felt: how long one frame's bit of it takes.
            {
                var mazes = world.Sites.Dungeons.Mazes;
                var each = new List<double>();
                var watch = new System.Diagnostics.Stopwatch();
                for (int i = 0; i < 700; i++) { watch.Restart(); mazes.Ahead(120, 330, 10); each.Add(watch.Elapsed.TotalMilliseconds); if (i % 20 == 0) yield return null; }
                each = each.Where(m => m > .05).OrderBy(m => m).ToList();
                double At(float share) => each.Count == 0 ? 0 : each[Mathf.Min(each.Count - 1, (int)(each.Count * share))];
                Debug.Log($"[Deep] maze planning: {each.Count} bits, half under {At(.5f):0.0} ms, nine in ten under {At(.9f):0.0} ms, 99 in 100 under {At(.99f):0.0} ms, worst {At(1f):0.0} ms, all together {each.Sum():0} ms");
            }
            int homes = 0, looked = 0;
            Vector2Int where = default;
            for (int sx = 50; sx < 110 && looked < 16; sx++)
                for (int sz = 50; sz < 110 && looked < 16; sz++)
                {
                    var sq = new Vector2Int(sx, sz);
                    if (!LavaFrogs.Lives(g.Seed, sq)) continue;
                    looked++;
                    for (int x = 0; x < 3; x++) for (int z = 0; z < 3; z++) world.GetChunk(sx * 3 + x, sz * 3 + z);
                    var found = LavaFrogs.Find(world, sq);
                    if (found != null) { homes++; where = sq; }
                    yield return null;
                }
            Check(homes >= 2, $"{homes} of {looked} chosen squares have a lava shore for a frog (a frog per {(homes > 0 ? 60f / Mathf.Sqrt(LavaFrogs.Chance * homes / looked) : 0f):0} x same blocks); worked out in {clock.Elapsed.TotalSeconds:0} s");
            if (homes == 0) yield break;
            // Come near one of them: it is there.
            for (int x = 0; x < 3; x++) for (int z = 0; z < 3; z++) world.GetChunk(where.x * 3 + x, where.y * 3 + z);
            var place = LavaFrogs.Find(world, where).Value;
            gm.SetDevMode(true);
            gm.Player.Teleport(place.shore + Vector3.up * 34f);
            gm.GetComponent<LavaFrogs>().enabled = true;
            yield return Until(() => LavaFrog.All.Any(f => f.Cell == place.cell), 40f);
            var wild = LavaFrog.All.FirstOrDefault(f => f.Cell == place.cell);
            Check(wild != null, "come near and it lies there, by the shore");
            if (wild == null) yield break;
            wild.Hurt(99);
            yield return new WaitForSeconds(4f);
            Check(!LavaFrog.All.Any(f => f.Cell == place.cell), "killed, it stays away");
        }

        // ---- pictures -------------------------------------------------------------------------------------------------

        void Shoot(string name, Vector3 from, Vector3 at, float fov = 60f)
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

        /// <summary>"-deeppart ground": pictures of the stonelands, a lava lake, an oil lake and a water lake.</summary>
        IEnumerator Ground()
        {
            Fresh(); gm.SetDevMode(true);
            var g = world.Generator;
            Vector3Int land = default, lava = default; int best = int.MaxValue;
            for (int x = 200; x < 9800; x += 32)
                for (int z = 200; z < 9800; z += 32)
                {
                    int far = Mathf.Abs(x - 5000) + Mathf.Abs(z - 5000);
                    if (far >= best || !g.Biomes.Mix(x, z).Bare || g.Biomes.Mix(x, z).Stone < .95f) continue;
                    best = far; land = new Vector3Int(x, g.Height(x, z), z);
                }
            for (int x = land.x - 300; x < land.x + 300 && lava.y == 0; x += 4)
                for (int z = land.z - 300; z < land.z + 300; z += 4) { int l = g.Sample(x, z).Lava; if (l > 0) { lava = new Vector3Int(x, l, z); break; } }
            Check(best < int.MaxValue && lava.y > 0, $"stonelands at {land}, lava lake at {lava}");
            foreach (var (at, name) in new[] { (land, "stonelands"), (lava, "lava-lake") })
            {
                var c = new Vector3(at.x, at.y, at.z);
                gm.Player.Teleport(c + new Vector3(0f, 12f, -18f)); yield return new WaitForSeconds(9f);
                Shoot(name, c + new Vector3(0f, 14f, -24f), c + Vector3.forward * 4f, 65f);
                Shoot(name + "-low", c + new Vector3(-14f, 4f, -10f), c + new Vector3(6f, 0f, 8f), 65f);
            }
            // The edge, as in Oliver's picture: from above, looking from the stone to the grass.
            int edge = land.x; while (g.Biomes.Mix(edge, land.z).Bare && edge < 9900) edge += 4;
            var e = new Vector3(edge, g.Height(edge, land.z), land.z);
            gm.Player.Teleport(e + Vector3.up * 14f); yield return new WaitForSeconds(9f);
            Shoot("stonelands-edge", e + new Vector3(-34f, 24f, -16f), e, 65f);
            foreach (bool deep in new[] { false, true })
            {
                OilLake lake = null;
                for (int r = 0; r < 12 && lake == null; r++)
                    for (int a = -r; a <= r && lake == null; a++)
                        for (int b = -r; b <= r && lake == null; b++)
                        {
                            int cell = deep ? Tier2Settings.OilLakeCell : WaterLakes.Cell;
                            lake = deep ? g.Lakes.LakeInCell(5000 / cell + a, 5000 / cell + b) : g.WaterLakes.LakeInCell(5000 / cell + a, 5000 / cell + b);
                        }
                Check(lake != null, "a lake in tier " + (deep ? 2 : 1));
                if (lake == null) continue;
                string name = deep ? "oil-lake" : "water-lake";
                var ledge = new Vector3(lake.Entry.x + .5f, lake.Entry.y, lake.Entry.z + .5f);
                gm.Player.Teleport(ledge + Vector3.up * .02f); yield return new WaitForSeconds(9f);
                world.BeginBatch();
                for (int i = 0; i < 14; i++)
                {
                    var d = Quaternion.Euler(0f, i * 360f / 14f, 0f) * Vector3.forward; float t = 2f;
                    while (t < 70f && lake.Q(Mathf.FloorToInt(lake.X + d.x * t), Mathf.FloorToInt(lake.Z + d.z * t)) < 1.12f) t += .5f;
                    int x = Mathf.FloorToInt(lake.X + d.x * t), z = Mathf.FloorToInt(lake.Z + d.z * t), y = lake.FloorTop(x, z, lake.Q(x, z)) + 1;
                    if (world.GetBlock(x, y, z) == BlockType.Air) world.SetBlock(x, y, z, BlockType.Torch);
                }
                world.EndBatch();
                yield return new WaitForSeconds(3f);
                var mid = new Vector3(lake.X, lake.Top, lake.Z);
                Shoot(name + "-way-in", ledge + Vector3.up * 1.6f, mid + Vector3.up, 75f);
                Shoot(name + "-over", mid + new Vector3(0f, lake.CeilH * .6f, -lake.B * .9f), mid + Vector3.forward * lake.B * .5f, 80f);
            }
        }

        IEnumerator Pictures()
        {
            Fresh();
            Time.captureDeltaTime = 1f / 60f;   // a slow picture must not make it miss the tongue
            Stand(At(0, 8), At(0, 3));
            var frog = Frog();
            yield return new WaitForSeconds(.3f);
            var face = frog.transform.position + Vector3.up * .15f;
            Shoot("frog-rest", face + new Vector3(1.1f, 1.1f, 2.6f), face, 50f);
            Shoot("frog-far", At(0, 9) + Vector3.up * 1.6f, face, 60f);
            yield return Until(() => frog.Attack > LavaFrog.Windup * .85f, 6f);
            Shoot("frog-open", face + new Vector3(1.3f, .9f, 2.4f), face + Vector3.up * .2f, 55f);
            yield return Until(() => frog.TongueOut, 2f);
            yield return null; yield return null; yield return null; yield return null; yield return null;
            Shoot("frog-tongue", face + new Vector3(4f, 1.8f, 3f), face + new Vector3(0f, .3f, 1.8f), 60f);
            Destroy(frog.gameObject);
            Time.captureDeltaTime = 0f;
            Fresh();
            gm.SetDevMode(true);
            foreach (bool deep in new[] { false, true })
            {
                if (!MushroomPatches.Nearest(world.Generator, 5000, 5000, deep, 6, out var at, out int n)) { Check(false, "no mushrooms to photograph"); continue; }
                Check(true, $"tier {(deep ? 2 : 1)} patch of {n} at {at}");
                gm.Player.Teleport(new Vector3(at.x + .5f, at.y + .02f, at.z + .5f));
                yield return new WaitForSeconds(6f);
                // The side with the most room to look from.
                Vector3 mid = new Vector3(at.x + .5f, at.y + .3f, at.z + .5f), best = Vector3.forward; float room = 0f;
                for (int a = 0; a < 16; a++)
                {
                    var d = Quaternion.Euler(0f, a * 22.5f, 0f) * Vector3.forward; float far = 0f;
                    while (far < 5f && !BlockInfo.IsSolid(world.GetBlock(Mathf.FloorToInt(mid.x + d.x * (far + .4f)), at.y + 1, Mathf.FloorToInt(mid.z + d.z * (far + .4f))))) far += .25f;
                    if (far > room) { room = far; best = d; }
                }
                var eye = mid + best * Mathf.Max(.8f, room - .3f) + Vector3.up * 1.2f;
                var torch = Vector3Int.FloorToInt(mid + best * room * .5f);
                world.SetBlock(torch.x, at.y, torch.z, BlockType.Torch);
                yield return new WaitForSeconds(1.5f);
                Shoot("mushrooms-tier" + (deep ? 2 : 1), eye, mid - best * 2f, 65f);
            }
            // Inside a maze of each tier.
            foreach (bool deep in new[] { false, true })
            {
                var m = world.Sites.Dungeons.Mazes.Near(5000, 5000, 3, deep).FirstOrDefault();
                if (m == null) { Check(false, "no maze to photograph"); continue; }
                var inside = m.At(new Vector3Int(0, 1, 2)); var on = m.At(new Vector3Int(0, 1, 9)); var chest = m.At(m.Maze.Treasure);
                gm.Player.Teleport(new Vector3(inside.x + .5f, inside.y + .02f, inside.z + .5f));
                yield return new WaitForSeconds(7f);
                Shoot("maze-tier" + (deep ? 2 : 1) + "-door", new Vector3(inside.x + .5f, inside.y + 1.6f, inside.z + .5f), new Vector3(on.x + .5f, on.y + 1.3f, on.z + .5f), 70f);
                gm.Player.Teleport(new Vector3(chest.x + .5f, chest.y + 1.02f, chest.z + .5f));
                yield return new WaitForSeconds(4f);
                var c = new Vector3(chest.x + .5f, chest.y + .6f, chest.z + .5f);
                for (int i = 0; i < 4; i++) Shoot("maze-tier" + (deep ? 2 : 1) + "-treasure" + i, c + Vector3.up * 1.4f + Quaternion.Euler(0f, i * 90f, 0f) * Vector3.forward * 2.4f, c, 80f);
            }
            // The two archers side by side, and a hit.
            gm.Player.Teleport(At(0, 14));
            yield return new WaitForSeconds(4f);
            Goblin Pose(GoblinKind k, float x) { var g = Goblin.Spawn(k, At(x, 10)); g.enabled = false; g.transform.rotation = Quaternion.Euler(0f, 0f, 0f); return g; }
            var bow = Pose(GoblinKind.Bowman, -.7f); Pose(GoblinKind.Crossbowman, .7f);
            yield return null;
            Shoot("archers", At(0, 12.6f) + Vector3.up * 1.3f, At(0, 10) + Vector3.up * .8f, 50f);
            HitSplat.Show(bow.transform.position + Vector3.up, HitSplat.Red, false);
            HitSplat.Show(At(.7f, 10) + Vector3.up, HitSplat.Green, true);
            for (int i = 0; i < 7; i++) yield return null;
            Shoot("hit-bits", At(0, 12.6f) + Vector3.up * 1.3f, At(0, 10) + Vector3.up * .8f, 50f);
            yield return null;
        }

        // ---- two games ------------------------------------------------------------------------------------------------

        static string WorldName => "frogmp-temp" + MultiplayerTest.Slot;
        static string Note(string f) => Path.Combine(folder, f);
        static void Mark(string f) => File.WriteAllText(Note(f), "");
        IEnumerator Marked(string f, float seconds) => Until(() => File.Exists(Note(f)), seconds);

        IEnumerator Host()
        {
            foreach (var old in SaveSystem.List()) if (old.Name == WorldName) SaveSystem.Delete(old);
            var info = SaveSystem.Create(WorldName, 4242);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(2f);
            world = gm.World;
            Quiet();
            gm.SetDevMode(true);
            gm.Player.Teleport(At(0, 12));
            yield return new WaitForSeconds(1.5f);
            Pool();
            gm.Player.Teleport(At(24, 24));
            NetSession.Instance.Host(false);
            yield return Until(() => Net.IsHost, 10f);
            Mark("host-ready");
            yield return Until(() => NetServer.Instance != null && NetServer.Instance.Players.Any(p => p.Welcomed), 90f);
            Check(NetServer.Instance.Players.Any(p => p.Welcomed), "a friend joined");
            yield return Marked("in-place", 60f);
            var friend = NetServer.Instance.Players.First(p => p.Welcomed);
            friend.Inventory.Slots[0] = ItemStack.Of(ItemId.IronSword, 1);
            var frog = Frog();
            yield return Until(() => { frog.Provoke(); return frog.TongueOut; }, 15f);
            Check(frog.TongueOut, "it shoots its tongue at the friend");
            yield return Marked("was-pulled", 20f);
            yield return Until(() => frog.Health < LavaFrog.FullHealth, 60f);
            Check(frog.Health < LavaFrog.FullHealth, "the friend hurts it");
            yield return Marked("saw-hit", 20f);
            float tries = Time.time;
            while (frog != null && Time.time - tries < 30f) { frog.Hurt(100); yield return null; }   // not while it is under
            Check(LavaFrog.All.Count == 0, "and it dies");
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
            gm.SetDevMode(true);
            float until = Time.realtimeSinceStartup + 5f;
            while (Time.realtimeSinceStartup < until) { Stand(At(0, 7), At(0, 0)); yield return null; }
            gm.SetDevMode(false);
            yield return new WaitForSeconds(.6f);
            Mark("in-place");
            LavaFrog Copy() => LavaFrog.All.FirstOrDefault();
            yield return Until(() => Copy() != null, 10f);
            Check(Copy() != null && Copy().Remote, "sees the frog");
            float gape = 0f; bool tongue = false; float z = Me.z; int life = gm.Player.Health.Current;
            float end = Time.realtimeSinceStartup + 9f;
            while (Time.realtimeSinceStartup < end && Me.z > z - 1.5f) { if (Copy() != null) { gape = Mathf.Max(gape, Copy().Gape); tongue |= Copy().TongueOut; } yield return null; }
            Check(gape > .8f && tongue, $"sees its mouth open and the tongue come ({gape:0.0})");
            Check(Me.z < z - 1.5f && gm.Player.Health.Current < life, $"is pulled {z - Me.z:0.0} blocks and hurt ({life} to {gm.Player.Health.Current})");
            Mark("was-pulled");
            gm.SetDevMode(true);
            yield return Until(() => Copy() != null && Copy().Under, 8f);
            Check(Copy() != null && Copy().Under, "sees it go under");
            Vector3 before = Copy().transform.position;
            yield return Until(() => Copy() != null && !Copy().Under, 12f);
            yield return new WaitForSeconds(1.2f);
            Check(Copy() != null && !Copy().Under && (Copy().transform.position - before).magnitude > 4f, "and come up somewhere else");
            var hands = FindAnyObjectByType<BlockInteraction>();
            gm.Inventory.Selected = 0;
            int splats = HitSplat.Shown;
            for (int i = 0; i < 8 && HitSplat.Shown == splats; i++)
            {
                var cell = Vector3Int.FloorToInt(Copy().transform.position - Vector3.up * .5f);
                if (LavaFrogs.ShoreOf(world, cell, out var shore)) Stand(shore, Copy().transform.position + Vector3.up * .2f);
                yield return new WaitForSeconds(.8f);
                Look(Copy().transform.position + Vector3.up * .2f);
                yield return null;
                hands.StrikeForTest(Copy().transform.position + Vector3.up * .2f);
                yield return new WaitForSeconds(.6f);
            }
            Check(HitSplat.Shown > splats, "hits it: bits fly");
            Mark("saw-hit");
            yield return Until(() => Copy() == null, 40f);
            Check(Copy() == null, "and sees it die");
            Mark("client-done");
            gm.ExitToTitle();
            yield return new WaitForSeconds(.5f);
        }
    }
}
