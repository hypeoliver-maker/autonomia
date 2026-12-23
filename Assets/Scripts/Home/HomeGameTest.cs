using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The Hearth and Home pieces in the running game: Autonomia.exe -batchmode -nographics -hometest -logFile log.txt. In a throwaway world it
    /// walks up stairs, climbs a ladder, runs into a shut door, places and uses pieces, sleeps a night, saves and loads.
    /// </summary>
    public sealed class HomeGameTest : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install() { if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-hometest") >= 0) new GameObject("Home test").AddComponent<HomeGameTest>(); }

        int failed;
        void Check(bool ok, string what) { if (!ok) failed++; Debug.Log((ok ? "[PASS] " : "[FAIL] ") + what); }

        /// <summary>Waits for something to happen, however slow the computer is just now.</summary>
        static IEnumerator Until(System.Func<bool> done, float seconds) { float end = Time.time + seconds; while (!done() && Time.time < end) yield return null; }

        static HashSet<KeyCode> Keys(params KeyCode[] k) => new HashSet<KeyCode>(k);

        IEnumerator Start()
        {
            yield return null; yield return null;
            Application.targetFrameRate = 60;
            var gm = GameManager.Instance;
            var info = SaveSystem.Create("hometest-temp", 12345);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(1f);
            foreach (var s in FindObjectsByType<GoblinSpawner>(FindObjectsSortMode.None)) s.enabled = false;
            var world = gm.World; var me = gm.Player; var bi = me.GetComponent<BlockInteraction>();
            PlayerController.TestHeld = Keys(); PlayerController.TestDown = Keys();
            gm.SetDevMode(false);

            // a stone floor above the trees
            var p0 = Vector3Int.FloorToInt(me.transform.position); int X = p0.x, Z = p0.z, Y = p0.y + 40;
            world.BeginBatch();
            for (int x = -3; x < 30; x++) for (int z = -3; z < 14; z++) { world.SetBlock(X + x, Y - 1, Z + z, BlockType.Stone); }
            world.EndBatch();
            Vector3Int At(int x, int y, int z) => new Vector3Int(X + x, Y + y, Z + z);
            Vector3 Feet(int x, int y, int z) => new Vector3(X + x + 0.5f, Y + y + 0.01f, Z + z + 0.5f);
            void H(int id, int x, int y, int z, int rot = 0, int flag = 0) => world.SetHome(At(x, y, z), HomeBlocks.State(id, rot, flag));

            // stairs, a slab, and back down: no jumping
            for (int i = 0; i < 3; i++) { H(HomeBlocks.StoneOf(0, 1), 0, i, 2 + i); for (int y = 0; y < i; y++) world.SetBlock(X, Y + y, Z + 2 + i, BlockType.Stone); }
            for (int y = 0; y < 3; y++) world.SetBlock(X, Y + y, Z + 5, BlockType.Stone);
            me.Teleport(Feet(0, 0, 0)); me.Yaw = 0; PlayerController.TestHeld = Keys(KeyCode.W);
            yield return Until(() => me.transform.position.y > Y + 2.45f, 5f);
            PlayerController.TestHeld = Keys(); yield return null;
            Check(me.transform.position.y > Y + 2.4f, "walks up three stairs without jumping (rose " + (me.transform.position.y - Y).ToString("0.00") + ")");
            H(HomeBlocks.Wood(0, HomeBlocks.Slab), 2, 0, 2);
            me.Teleport(Feet(2, 0, 0)); PlayerController.TestHeld = Keys(KeyCode.W);
            yield return Until(() => me.transform.position.z > Z + 2.2f, 4f); PlayerController.TestHeld = Keys(); yield return null;
            Check(Mathf.Abs(me.transform.position.y - Y - 0.5f) < 0.02f, "steps onto a slab (" + (me.transform.position.y - Y).ToString("0.00") + ")");

            // a ladder up a five block wall, onto the top, and down again with S
            for (int y = 0; y < 5; y++) { world.SetBlock(X + 4, Y + y, Z + 3, BlockType.Stone); world.SetBlock(X + 4, Y + y, Z + 4, BlockType.Stone); H(HomeBlocks.Wood(1, HomeBlocks.Ladder), 4, y, 2); }
            me.Teleport(Feet(4, 0, 1)); me.Yaw = 0; int health = me.Health.Current;
            PlayerController.TestHeld = Keys(KeyCode.W); yield return Until(() => me.transform.position.y > Y + 4.9f && me.transform.position.z > Z + 3.2f, 8f);
            PlayerController.TestHeld = Keys(); yield return new WaitForSeconds(0.3f);
            Check(me.transform.position.y > Y + 4.9f && me.transform.position.z > Z + 3f, "climbs a ladder and steps off at the top (" + (me.transform.position - Feet(4, 0, 1)) + ")");
            me.Teleport(new Vector3(X + 4.5f, Y + 4f, Z + 2.5f)); yield return new WaitForSeconds(0.5f);
            float hung = me.transform.position.y - Y;
            Check(hung > 2.6f && hung < 3.9f, "slides down a ladder slowly (now at " + hung.ToString("0.00") + ")");
            PlayerController.TestHeld = Keys(KeyCode.LeftControl); float before = 0; yield return null; yield return null; before = me.transform.position.y; yield return new WaitForSeconds(0.4f);
            Check(Mathf.Abs(me.transform.position.y - before) < 0.03f, "crouch holds on to a ladder");
            PlayerController.TestHeld = Keys(KeyCode.S); yield return Until(() => me.transform.position.y < Y + 0.05f, 8f); PlayerController.TestHeld = Keys(); yield return new WaitForSeconds(0.2f);
            Check(me.transform.position.y < Y + 0.1f && me.Health.Current == health, "climbs down with S and is not hurt");

            // a shut door stops you, an open one does not
            for (int x = 6; x <= 8; x++) for (int y = 0; y < 3; y++) if (x != 7 || y == 2) world.SetBlock(X + x, Y + y, Z + 2, BlockType.Stone);
            var inv = gm.Inventory;
            void Hold(ushort id, int n = 1) { inv.Slots[0] = ItemStack.Of(id, n); inv.Selected = 0; }
            me.Teleport(Feet(7, 0, 0)); me.Yaw = 0;
            Hold(HomeBlocks.ItemOf(HomeBlocks.Wood(0, HomeBlocks.Door)));
            bi.TestPlace(At(7, -1, 2), At(7, 0, 2));
            Check(Home.DefAt(At(7, 0, 2))?.Shape == HomeShape.Door && Home.DefAt(At(7, 1, 2))?.Shape == HomeShape.Door && inv.Slots[0].IsEmpty, "a door goes down as two halves and leaves the hand");
            PlayerController.TestHeld = Keys(KeyCode.W); yield return new WaitForSeconds(0.8f);
            Check(me.transform.position.z < Z + 2.2f, "a shut door stops you");
            Check(bi.TestUse(At(7, 1, 2), At(7, 1, 1)) && !BlockInfo.IsSolid(world.GetBlock(X + 7, Y, Z + 2)), "using the top half opens both");
            yield return Until(() => me.transform.position.z > Z + 3.1f, 5f); PlayerController.TestHeld = Keys();
            Check(me.transform.position.z > Z + 3f, "an open door lets you through");
            Check(Broken(world, At(7, 0, 2)) && world.GetBlock(X + 7, Y + 1, Z + 2) == BlockType.Air, "breaking half a door takes the whole door");

            // placing rules
            me.Teleport(Feet(0, 0, 8));
            Hold(HomeBlocks.ItemOf(HomeBlocks.Wood(2, HomeBlocks.Slab)), 4);
            bi.TestPlace(At(10, -1, 2), At(10, 0, 2)); bi.TestPlace(At(10, 0, 2), At(10, 1, 2));
            Check(world.GetBlock(X + 10, Y, Z + 2) == BlockType.HomeCube && inv.Slots[0].count == 2, "a slab on a slab makes a whole block");
            Hold(HomeBlocks.ItemOf(HomeBlocks.Painting), 2);
            bi.TestPlace(At(12, -1, 8), At(12, 0, 8));
            Check(inv.Slots[0].count == 2 && world.GetBlock(X + 12, Y, Z + 8) == BlockType.Air, "a painting needs a wall");
            bi.TestPlace(At(10, 0, 2), At(10, 0, 1));
            Check(Home.DefAt(At(10, 0, 1))?.Id == HomeBlocks.Painting && HomeBlocks.RotOf(Home.Get(At(10, 0, 1))) == 0, "a painting hangs on the wall you click");
            Hold(HomeBlocks.ItemOf(HomeBlocks.Wood(0, HomeBlocks.Ladder)), 3);
            bi.TestPlace(At(4, 0, 2), At(4, 0, 1));
            Check(inv.Slots[0].count == 2 && Home.DefAt(At(4, 5, 2))?.Shape == HomeShape.Ladder, "clicking a ladder with a ladder makes it longer at the top");

            // the ridge lies along the roof whichever way you look
            H(HomeBlocks.RoofOf(0, 0), 9, 0, 1, 1); H(HomeBlocks.RoofOf(0, 0), 11, 0, 1, 3); world.SetBlock(X + 10, Y, Z + 1, BlockType.Stone); Hold(HomeBlocks.ItemOf(HomeBlocks.RoofOf(0, 1)));
            me.Teleport(Feet(10, 0, -1)); me.Yaw = 0; bi.TestPlace(At(10, 0, 1), At(10, 1, 1));
            Check(Home.DefAt(At(10, 1, 1))?.Shape == HomeShape.Ridge && (HomeBlocks.RotOf(Home.Get(At(10, 1, 1))) & 1) == 1, "a roof ridge turns with the roof");

            // using things
            int used = 0;
            foreach (var d in HomeBlocks.All)
            {
                if (d.Shape == HomeShape.Item || d.Shape == HomeShape.Bed) continue;
                H(d.Id, 14, 0, 8); inv.Slots[0] = default;
                if (bi.TestUse(At(14, 0, 8), At(14, 0, 7))) used++;
                world.SetBlock(X + 14, Y, Z + 8, BlockType.Air);
            }
            Check(used >= 25, "pieces that react to a click: " + used);
            H(HomeBlocks.Pot, 14, 0, 8); Hold((ushort)BlockType.Flower, 2); bi.TestUse(At(14, 0, 8), At(14, 0, 7));
            var got = new List<ItemStack>(); Home.Drops(At(14, 0, 8), got);
            Check(inv.Slots[0].count == 1 && got.Count == 2 && got[1].id == (ushort)BlockType.Flower, "a flower goes into the pot and comes out with it");
            H(HomeBlocks.StoneOf(4, 0), 15, 0, 8); Hold((ushort)ItemId.Chisel); bi.TestUse(At(15, 0, 8), At(15, 0, 7));
            Check(Home.DefAt(At(15, 0, 8)).Id == HomeBlocks.StoneOf(2, 0) && inv.Slots[0].wear == 1, "the chisel turns polished stone into brick where it stands");
            H(HomeBlocks.TimberStart, 16, 0, 8); Hold((ushort)ItemId.SapphireSaw); bi.TestUse(At(16, 0, 8), At(16, 0, 7));
            Check(HomeBlocks.FlagOf(Home.Get(At(16, 0, 8))) == 1, "the saw changes the timber pattern");
            H(HomeBlocks.Wood(0, HomeBlocks.Chair), 18, 0, 8); me.Teleport(Feet(18, 0, 6)); me.SitOn(At(18, 0, 8)); yield return null;
            Check(me.Seated, "sits on a chair"); PlayerController.TestHeld = Keys(KeyCode.W); yield return null; yield return null; PlayerController.TestHeld = Keys();
            Check(!me.Seated && me.transform.position.z < Z + 7.5f, "and gets up again");

            // sleeping
            var sky = FindAnyObjectByType<DayNightCycle>();
            me.Teleport(Feet(20, 0, 4)); me.Yaw = 0; Hold(HomeBlocks.ItemOf(HomeBlocks.BedStart + 1));
            bi.TestPlace(At(20, -1, 6), At(20, 0, 6));
            Check(Home.DefAt(At(20, 0, 7))?.Shape == HomeShape.Bed, "a bed takes two blocks");
            sky.timeOfDay = 0.5f; yield return null; bi.TestUse(At(20, 0, 6), At(20, 0, 5));
            Check(!Sleep.Lying && gm.Local.HasBed, "no sleeping at noon, but the bed is yours");
            sky.timeOfDay = 0.9f; yield return null; bi.TestUse(At(20, 0, 6), At(20, 0, 5));
            Check(Sleep.Lying, "lies down at night");
            yield return Until(() => !Sleep.Lying, 15f); yield return null;
            Check(!Sleep.Lying && sky.timeOfDay > 0.25f && sky.timeOfDay < 0.3f, "wakes up in the morning (" + sky.timeOfDay.ToString("0.000") + ")");
            Check(me.transform.position.y < Y + 0.2f && (me.transform.position - Feet(20, 0, 6)).magnitude < 3f, "and stands beside the bed");
            me.Teleport(Feet(0, 0, 8)); gm.Respawn(); yield return null;
            Check((me.transform.position - Feet(20, 0, 6)).magnitude < 3f, "comes back beside the bed after dying");

            // a whole house, and saving
            HomeShowcase.Build(world, At(-60, 20, 0));
            yield return null;
            int count = Home.Count; ushort bed = Home.Get(At(20, 0, 7));
            Check(count > 700, "a house of " + count + " pieces stands");
            gm.SaveNow(false); gm.ExitToTitle(); yield return null; yield return null;
            Check(Home.Count == 0 || !gm.InGame, "back at the title");
            var again = SaveSystem.List().Find(i => i.Folder == info.Folder) ?? info;
            gm.OpenWorld(again); yield return new WaitForSeconds(0.5f);
            Check(Home.Count == count && Home.Get(At(20, 0, 7)) == bed && gm.Local.HasBed && gm.World.GetBlock(X + 20, Y, Z + 7) == BlockType.HomeShape, "everything is there after loading (" + Home.Count + ")");
            PlayerController.TestHeld = null; PlayerController.TestDown = null;
            gm.ExitToTitle(); SaveSystem.Delete(again);
            Debug.Log(failed == 0 ? "[HomeTest] FINISHED, all passed" : "[HomeTest] FINISHED, FAILED " + failed);
            Application.Quit(failed == 0 ? 0 : 1);
        }

        static bool Broken(VoxelWorld w, Vector3Int p) => w.SetBlock(p.x, p.y, p.z, BlockType.Air);
    }
}
