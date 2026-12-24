using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// "-horntest FOLDER": the blindhorn in the running game: what it hears and what it does not, the charge, the wall, the plates, thrown flint, goblins
    /// in its way, and where they live in a real world. "-horntest FOLDER -hornpart shots" takes pictures (needs a graphics card, not a window).
    /// "-mptest hornhost -hornrun FOLDER" and "-mptest hornclient -hornrun FOLDER": a friend sees it charge, is hit, and hits it.
    /// </summary>
    public sealed class BlindhornTest : MonoBehaviour
    {
        static string folder;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var args = System.Environment.GetCommandLineArgs();
            bool net = MultiplayerTest.Mode == "hornhost" || MultiplayerTest.Mode == "hornclient";
            int at = System.Array.IndexOf(args, net ? "-hornrun" : "-horntest");
            if (at < 0 || at + 1 >= args.Length) return;
            folder = args[at + 1];
            Directory.CreateDirectory(folder);
            new GameObject("Blindhorn test").AddComponent<BlindhornTest>();
        }

        GameManager gm;
        VoxelWorld world;
        int passed, failed;
        readonly HashSet<KeyCode> held = new HashSet<KeyCode>(), down = new HashSet<KeyCode>();

        void Check(bool ok, string label)
        {
            if (ok) passed++; else failed++;
            Debug.Log("[Horn] " + (ok ? "PASS " : "FAIL ") + label);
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

        /// <summary>A hall of stone in the meadow: 25 wide, 41 long, walls three high.</summary>
        void Hall()
        {
            WildlifeArena.Build(world, false);
            world.BeginBatch();
            for (int x = -13; x <= 13; x++) for (int z = -21; z <= 21; z++)
            {
                world.SetBlock(X + x, Y - 1, Z + z, BlockType.SoftStone);
                if (Mathf.Abs(x) == 13 || Mathf.Abs(z) == 21) for (int y = 0; y < 3; y++) world.SetBlock(X + x, Y + y, Z + z, BlockType.SoftStone);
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
            foreach (var c in new MonoBehaviour[] { gm.GetComponent<GoblinSpawner>(), gm.GetComponent<WildlifeDirector>(), gm.GetComponent<WildlifeSpawner>(), gm.GetComponent<NatureManager>(), gm.GetComponent<AnimalSpawner>(), gm.GetComponent<GolemSpawner>(), gm.GetComponent<LavaFrogs>(), gm.GetComponent<Blindhorns>() })
                if (c != null) c.enabled = false;
        }

        void Fresh() { gm.Player.Health.Respawn(); gm.Player.Stamina.Refill(); gm.Player.Food.Clear(); held.Clear(); down.Clear(); }

        Blindhorn New(float x, float z, Vector3 look)
        {
            foreach (var old in Blindhorn.All.ToArray()) DestroyImmediate(old.gameObject);
            var b = Blindhorn.Spawn(At(x, z));
            var d = look - b.transform.position; d.y = 0f;
            b.transform.rotation = Quaternion.LookRotation(d);
            return b;
        }

        IEnumerator Start()
        {
            while (GameManager.Instance == null) yield return null;
            yield return null;
            gm = GameManager.Instance;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
            bool shots = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "shots") >= 0;
            var run = MultiplayerTest.Mode == "hornhost" ? Host() : MultiplayerTest.Mode == "hornclient" ? Client() : Alone(shots);
            while (true)
            {
                bool more;
                try { more = run.MoveNext(); }
                catch (System.Exception e) { Debug.LogException(e); failed++; break; }
                if (!more) break;
                yield return run.Current;
            }
            PlayerController.TestHeld = PlayerController.TestDown = null;
            Debug.Log($"[Horn] FINISHED passed={passed} failures={failed}");
            Application.Quit(failed == 0 ? 0 : 1);
        }

        IEnumerator Alone(bool shots)
        {
            var info = SaveSystem.Create("horntest-temp" + System.Diagnostics.Process.GetCurrentProcess().Id, 4242);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(2f);
            world = gm.World;
            Quiet();
            gm.SetDevMode(true);
            gm.Player.Teleport(At(0, 12));
            yield return new WaitForSeconds(1.5f);
            Hall();
            gm.SetDevMode(false);
            PlayerController.TestHeld = held; PlayerController.TestDown = down;
            yield return shots ? Pictures() : Rules();
            gm.ExitToTitle();
            yield return null; yield return null;
            Check(Blindhorn.All.Count == 0, "none is left behind after leaving");
            SaveSystem.Delete(info);
        }

        IEnumerator Rules()
        {
            var hands = FindAnyObjectByType<BlockInteraction>();

            // ---- what it hears ----------------------------------------------------------------------------------------
            Fresh(); Stand(At(0, 5), At(0, 0));
            yield return new WaitForSeconds(1f);
            var b = New(0, 0, At(0, 5));
            bool heard = false; float until = Time.time + 5f;
            while (Time.time < until) { heard |= b.Mood != BlindMood.Roam; if ((b.transform.position - At(0, 0)).magnitude > 3f) b.transform.position = At(0, 0); yield return null; }
            Check(!heard && Life == 20, "stand still five blocks in front of it: it does not know you are there");

            b = New(0, 0, At(0, 5)); heard = false; Stand(At(-6, 5), At(6, 5)); held.Add(KeyCode.LeftControl);
            yield return new WaitForSeconds(.6f);
            held.Add(KeyCode.W); until = Time.time + 5f; float sx = Me.x;
            while (Time.time < until) { heard |= b.Mood != BlindMood.Roam; b.transform.position = At(0, 0); yield return null; }
            held.Clear();
            Check(!heard && Me.x - sx > 5f, $"sneak {Me.x - sx:0.0} blocks past it at five blocks: nothing");

            Fresh(); Stand(At(-3, 8), At(6, 8)); yield return new WaitForSeconds(1f);
            b = New(0, 0, At(0, 5)); held.Add(KeyCode.W);
            yield return Until(() => b.Mood == BlindMood.Windup, 3f);
            Check(b.Mood == BlindMood.Windup, "walk by at eight blocks: it hears you");
            Fresh(); Stand(At(-6, 14), At(6, 14)); yield return new WaitForSeconds(1.2f);
            b = New(0, 0, At(0, 5)); held.Add(KeyCode.W); heard = false; until = Time.time + 1.5f;
            while (Time.time < until) { heard |= b.Mood != BlindMood.Roam; yield return null; }
            Check(!heard, "walk at fourteen blocks: too far");
            Fresh(); Stand(At(-9, 14), At(6, 14)); yield return new WaitForSeconds(1.2f);
            b = New(0, 0, At(0, 5)); held.Add(KeyCode.W); held.Add(KeyCode.LeftShift);
            yield return Until(() => b.Mood == BlindMood.Windup, 3f);
            Check(b.Mood == BlindMood.Windup, "sprint at fourteen blocks: it hears that");

            // ---- the charge -------------------------------------------------------------------------------------------
            Fresh(); Stand(At(0, 8), At(0, 0)); yield return new WaitForSeconds(1f);
            b = New(0, 0, At(5, 0));
            Blindhorn.Noise(Me, 20f);
            float t0 = Time.time, hit = -1f; int low = 20;
            while (Time.time - t0 < 3.5f) { if (hit < 0f && Life < 20) { hit = Time.time - t0; low = Life; } yield return null; }
            Check(hit > Blindhorn.Windup && low == 20 - Blindhorn.Damage, $"it scrapes the floor, charges and hits after {hit:0.00} s for {20 - low} half-hearts");
            Check(Life > 0, "one hit does not kill a healthy player without armor");

            Fresh(); Stand(At(0, 8), At(0, 0)); yield return new WaitForSeconds(1f);
            b = New(0, 0, At(0, 8));
            Blindhorn.Noise(Me, 20f);
            yield return Until(() => b.Mood == BlindMood.Charge, 3f);
            yield return new WaitForSeconds(.15f);
            held.Add(KeyCode.Mouse1); held.Add(KeyCode.A); gm.Inventory.Slots[0] = ItemStack.Of(ItemId.IronSword, 1); gm.Inventory.Selected = 0;
            yield return null; down.Add(KeyCode.Space); yield return null; down.Clear(); held.Clear();
            yield return new WaitForSeconds(1.5f);
            Check(Life == 20, "a step dodge as it comes: it misses");

            // ---- the wall ---------------------------------------------------------------------------------------------
            Fresh(); Stand(At(6, 17), At(0, 17)); yield return new WaitForSeconds(1f);
            b = New(0, 8, At(0, 20));
            Blindhorn.Noise(At(0, 19), 20f);
            yield return Until(() => b.Mood == BlindMood.Stunned, 5f);
            Check(b.Mood == BlindMood.Stunned && b.transform.position.z < At(0, 21).z, "it runs into the wall and is stuck");
            gm.SetDevMode(true); Stand(b.transform.position + new Vector3(2f, 0f, 0f), b.transform.position + Vector3.up * .8f); gm.SetDevMode(false);
            int was = b.Health; int splats = HitSplat.Shown;
            yield return null; yield return null;
            Look(b.transform.position + Vector3.up * .8f);
            bool struck = hands.StrikeForTest(b.transform.position + Vector3.up * .8f); yield return null;
            int soft = was - b.Health;
            Check(struck && soft >= 23 && HitSplat.Shown > splats, $"an iron sword on its open back: {soft} half-hearts");
            float stuckFor = Time.time;
            yield return Until(() => b.Mood != BlindMood.Stunned, 6f);
            yield return new WaitForSeconds(.7f);
            was = b.Health; Look(b.transform.position + Vector3.up * .8f); yield return null;
            if ((b.transform.position - Me).magnitude > 3f) Stand(b.transform.position + b.transform.right * 2f, b.transform.position + Vector3.up * .8f);
            yield return null;
            struck = hands.StrikeForTest(b.transform.position + Vector3.up * .8f); yield return null;
            Check(struck && was - b.Health >= 1 && was - b.Health <= 3, $"free again: the plates leave {was - b.Health} of a blow of 12");
            Check(b.Mood == BlindMood.Windup, "and now it knows where you are");

            // ---- how many walls it takes with each weapon ---------------------------------------------------------------
            foreach (var w in new[] { ItemId.FlintAxe, ItemId.IronSword, ItemId.DiamondSword })
            {
                int each = Mathf.RoundToInt(Combat.WeaponDamage((ushort)w) * Blindhorn.Open), blows = Mathf.CeilToInt(Blindhorn.FullHealth / (float)each);
                int perWall = Mathf.FloorToInt((Blindhorn.StunTime - .9f) / Combat.AttackCooldown) + 1;   // it takes you about a second to get there
                Debug.Log($"[Horn] {w}: {blows} blows on the open back, {Mathf.CeilToInt(blows / (float)perWall)} walls ({blows * CombatSettings.AttackStamina((ushort)w):0} stamina)");
            }

            // ---- a thrown flint ---------------------------------------------------------------------------------------
            Fresh(); DroppedItems.ClearAll();
            Stand(At(0, 6), At(9, 6) + Vector3.up * 2.4f); yield return new WaitForSeconds(1f);
            b = New(0, 0, At(0, 6));
            gm.Inventory.Slots[0] = ItemStack.Of(ItemId.Flint, 3); gm.Inventory.Selected = 0;
            Check(hands.UseItemForTest() && gm.Inventory.CountOf((ushort)ItemId.Flint) == 2, "right-click throws a flint");
            yield return Until(() => b.Mood == BlindMood.Charge, 5f);
            var to = b.Target; yield return new WaitForSeconds(2f);
            Check(to.x > Me.x + 5f && Life == 20, $"it charges where the flint fell ({to.x - Me.x:0.0} blocks beside you), not you");
            var near = new List<(int id, ItemStack stack, Vector3 pos)>(); DroppedItems.Near(Me, 40f, near);
            Check(near.Any(d => d.stack.id == (ushort)ItemId.Flint), "the flint lies there and can be picked up again");

            // ---- a goblin in its way ----------------------------------------------------------------------------------
            Fresh(); Stand(At(-10, -15), At(0, 0)); yield return new WaitForSeconds(1f);
            b = New(0, -2, At(0, 8));
            var g = Goblin.Spawn(GoblinKind.Warrior, At(0, 5)); int goblin = g.Health;
            Blindhorn.Noise(At(0, 8), 20f);
            float until2 = Time.time + 5f;
            while (Time.time < until2 && g != null && g.Health == goblin) { g.transform.position = At(0, 5); yield return null; }
            Check(g == null || g.Health == goblin - Blindhorn.Damage, "a goblin in its way is run over");
            if (g != null) Destroy(g.gameObject);

            // ---- lava and death ---------------------------------------------------------------------------------------
            Fresh(); DroppedItems.ClearAll();
            b = New(0, 0, At(0, 8)); b.Hurt(999, Me); yield return null;
            near.Clear(); DroppedItems.Near(At(0, 0), 20f, near);
            Check(Blindhorn.All.Count == 1 || Blindhorn.All.Count == 0, "alive or dead, no more than one");
            while (Blindhorn.All.Count > 0) { Blindhorn.All[0].Hurt(999, Me); yield return null; }
            near.Clear(); DroppedItems.Near(At(0, 0), 20f, near);
            Check(near.Any(d => d.stack.id == (ushort)ItemId.Ruby) && near.Any(d => d.stack.id == (ushort)ItemId.IronOreChunk) && near.Any(d => d.stack.id == (ushort)ItemId.RawMeat), "it leaves meat, ores and a ruby");
            DroppedItems.ClearAll();

            // ---- where they live, in a real world ---------------------------------------------------------------------
            var gen = world.Generator; int homes = 0, looked = 0, wrong = 0; Vector2Int where = default; var bits = new List<double>();
            for (int s = 0; s < 4000 && looked < 14; s++)
            {
                var sq = new Vector2Int(60 + s % 40, 60 + s / 40);
                if (!Blindhorns.Lives(gen.Seed, sq)) continue;
                looked++;
                for (int x = 0; x < 3; x++) for (int z = 0; z < 3; z++) { world.GetChunk(sq.x * 3 + x, sq.y * 3 + z); yield return null; }
                for (int x = 0; x < 3; x++) for (int z = 0; z < 3; z++) world.GetChunk(sq.x * 3 + x, sq.y * 3 + z);   // far away ones may be gone again by now
                int from = 0; Vector3Int? found; bool done;
                do
                {
                    var clock = System.Diagnostics.Stopwatch.StartNew();
                    done = Blindhorns.Find(world, sq, ref from, 1.5f, out found);
                    bits.Add(clock.Elapsed.TotalMilliseconds);
                } while (!done);
                if (found != Blindhorns.Find(world, sq)) wrong++;
                if (found == null) continue;
                homes++; where = sq;
                var c = world.GetChunk(found.Value.x / Chunk.S, found.Value.z / Chunk.S);
                if (found.Value.y <= c.SoftBottom[found.Value.x % Chunk.S + found.Value.z % Chunk.S * Chunk.S]) wrong++;
                yield return null;
            }
            float share = homes / (float)Mathf.Max(1, looked);
            Check(homes > 0 && wrong == 0, $"{homes} of {looked} chosen squares have a cave for one, all in soft stone: one per {60f / Mathf.Sqrt(Blindhorns.Chance * Mathf.Max(.01f, share)):0} x same blocks");
            bits.Sort();
            Check(bits[bits.Count * 19 / 20] < 3, $"looking for a home: {bits.Count} bits, 19 of 20 under {bits[bits.Count * 19 / 20]:0.0} ms, the longest {bits[bits.Count - 1]:0.0} ms");
            if (homes == 0) yield break;
            var place = Blindhorns.Find(world, where).Value;
            gm.SetDevMode(true);
            gm.Player.Teleport(new Vector3(place.x + .5f, place.y + 34f, place.z + .5f));
            gm.GetComponent<Blindhorns>().enabled = true;
            yield return Until(() => Blindhorn.All.Any(h => (h.Home - place).magnitude < 2f), 40f);
            var wild = Blindhorn.All.FirstOrDefault(h => (h.Home - place).magnitude < 2f);
            Check(wild != null, "come near and it is there");
            if (wild == null) yield break;
            yield return new WaitForSeconds(12f);
            Check(wild != null && Mathf.Abs(wild.transform.position.y - place.y) < 5f && (wild.transform.position - wild.Home).magnitude < 16f, "after a while it still walks round its cave");
            if (wild != null) wild.Hurt(9999, Vector3.zero);
            if (wild != null) wild.Hurt(9999, Vector3.zero);
            yield return new WaitForSeconds(4f);
            Check(!Blindhorn.All.Any(h => (h.Home - place).magnitude < 2f), "killed, it stays away");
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
            Fresh();
            Time.captureDeltaTime = 1f / 60f;
            Stand(At(-9, -9), At(0, 0));
            yield return new WaitForSeconds(.5f);
            var b = New(0, 6, At(0, 12));
            yield return new WaitForSeconds(.4f);
            Vector3 C() => b.transform.position + Vector3.up * .8f;
            Vector3 F(float side, float up, float front) => b.transform.position + b.transform.right * side + Vector3.up * up + b.transform.forward * front;
            Shoot("horn-front", F(1.6f, 1.5f, 3.4f), C());
            Shoot("horn-side", F(3.6f, 1.4f, .2f), C());
            Shoot("horn-back", F(-1.8f, 2.3f, -2.9f), C());
            Shoot("horn-eye", F(.6f, 1.6f, 6f), C(), 65f);
            Blindhorn.Noise(At(0, 19), 30f);
            yield return Until(() => b.Mood == BlindMood.Windup && b.Since > .6f, 3f);
            Shoot("horn-windup", F(2.4f, 1.3f, 2.8f), C());
            yield return Until(() => b.Mood == BlindMood.Charge && b.Since > .4f, 3f);
            Shoot("horn-charge", F(2.8f, 1.3f, 2.4f), C());
            yield return Until(() => b.Mood == BlindMood.Stunned && b.Since > .5f, 4f);
            Shoot("horn-stuck", F(2.6f, 1.9f, -2.2f), C());
            Shoot("horn-stuck2", F(-2.4f, 2.6f, .6f), C());
            Destroy(b.gameObject);
            Time.captureDeltaTime = 0f;
        }

        // ---- two games ------------------------------------------------------------------------------------------------

        static string WorldName => "hornmp-temp" + MultiplayerTest.Slot;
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
            Hall();
            gm.Player.Teleport(At(24, 24));
            NetSession.Instance.Host(false);
            yield return Until(() => Net.IsHost, 10f);
            Mark("host-ready");
            yield return Until(() => NetServer.Instance != null && NetServer.Instance.Players.Any(p => p.Welcomed), 90f);
            Check(NetServer.Instance.Players.Any(p => p.Welcomed), "a friend joined");
            yield return Marked("in-place", 60f);
            var friend = NetServer.Instance.Players.First(p => p.Welcomed);
            friend.Inventory.Slots[0] = ItemStack.Of(ItemId.IronSword, 1);
            friend.Inventory.Slots[1] = ItemStack.Of(ItemId.Flint, 5);
            var b = New(0, 0, At(0, 8));
            bool still = true; float until = Time.time + 3f;
            while (Time.time < until) { still &= b.Mood == BlindMood.Roam; yield return null; }
            Check(still, "a friend who stands still is not heard");
            Mark("walk");
            yield return Until(() => b.Mood == BlindMood.Charge, 10f);
            Check(b.Mood == BlindMood.Charge, "the friend walks: it charges them");
            yield return Marked("was-hit", 25f);
            // Now one that is stuck in the wall.
            b = New(0, 14, At(0, 20));
            Blindhorn.Noise(At(0, 20), 20f);
            yield return Until(() => b.Mood == BlindMood.Stunned, 6f);
            Mark("stuck");
            int was = b.Health;
            yield return Until(() => b == null || b.Health < was, 12f);
            Check(b == null || was - b.Health >= 23, "the friend's sword counts double on the open back");
            Mark("struck");
            yield return Marked("client-ready-throw", 20f);
            b = New(0, 0, At(0, 6));
            Mark("throw");
            yield return Until(() => b.Mood == BlindMood.Charge, 10f);
            Check(b.Mood == BlindMood.Charge && b.Target.x > friend.Position.x + 4f, "the friend's flint draws it away");
            yield return new WaitForSeconds(1f);
            Mark("kill");
            while (Blindhorn.All.Count > 0) { Blindhorn.All[0].Hurt(999, Vector3.zero); yield return null; }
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
            Blindhorn Copy() => Blindhorn.All.FirstOrDefault(b => b != null);
            yield return Until(() => Copy() != null, 10f);
            Check(Copy() != null && Copy().Remote && Copy().Health == Blindhorn.FullHealth, "sees it");
            yield return Marked("walk", 20f);
            int life = Life; bool windup = false, charge = false; until = Time.realtimeSinceStartup + 10f;
            held.Add(KeyCode.W);
            while (Time.realtimeSinceStartup < until && Life == life)
            {
                if (Copy() != null) { windup |= Copy().Mood == BlindMood.Windup; charge |= Copy().Mood == BlindMood.Charge; }
                if (windup) held.Clear();
                yield return null;
            }
            held.Clear();
            Check(windup && charge && Life < life, $"sees it scrape the floor and charge, and is hit ({life} to {Life})");
            Mark("was-hit");
            gm.SetDevMode(true);
            yield return Marked("stuck", 20f);
            yield return Until(() => Copy() != null && Copy().Mood == BlindMood.Stunned, 3f);
            Check(Copy() != null && Copy().Mood == BlindMood.Stunned, "sees it stuck in the wall");
            Stand(Copy().transform.position + new Vector3(2f, 0f, 0f), Copy().transform.position + Vector3.up * .8f);
            gm.SetDevMode(false);
            gm.Inventory.Selected = 0;
            yield return new WaitForSeconds(.4f);
            var hands = FindAnyObjectByType<BlockInteraction>();
            int splats = HitSplat.Shown;
            for (int i = 0; i < 6 && Copy() != null && !File.Exists(Note("struck")); i++)
            {
                Look(Copy().transform.position + Vector3.up * .8f);
                yield return null;
                if (Copy() != null) hands.StrikeForTest(Copy().transform.position + Vector3.up * .8f);
                yield return new WaitForSeconds(.5f);
            }
            Check(HitSplat.Shown > splats, "bits fly");
            yield return Marked("struck", 10f);
            gm.SetDevMode(true);
            Stand(At(0, 6), At(9, 6) + Vector3.up * 2.4f);
            yield return new WaitForSeconds(.5f);
            gm.SetDevMode(false);
            yield return new WaitForSeconds(1.2f);
            gm.Inventory.Selected = 1;
            Mark("client-ready-throw");
            yield return Marked("throw", 10f);
            Look(At(9, 6) + Vector3.up * 2.4f);
            yield return new WaitForSeconds(.4f);
            NetClient.SendAct(ActKind.UseAir, Vector3Int.zero, Vector3Int.zero, false);
            yield return Marked("kill", 20f);
            yield return Until(() => Copy() == null, 5f);
            Check(Copy() == null, "and it is gone when it dies");
            Mark("client-done");
            gm.ExitToTitle();
            yield return new WaitForSeconds(.5f);
        }
    }
}
