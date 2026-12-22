using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// -animaltest: in the built game, checks how goats, pigs, chickens, deer and foxes react to the player on a flat
    /// test yard, then that the spawner brings them. Without -nographics it also saves a picture next to the log
    /// (-animalshot path.png). "-animaltest kinds", "yard", "farm" or "spawn" runs one part, so they can run side by side.
    /// </summary>
    public sealed class AnimalTests : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-animaltest") >= 0)
                new GameObject("Animal tests").AddComponent<AnimalTests>();
        }

        const int X = 5000, Y = 600, Z = 5000, Half = 28;
        GameManager gm;
        VoxelWorld world;
        int failed;

        void Check(bool ok, string label)
        {
            if (!ok) failed++;
            Debug.Log("[Animals] " + (ok ? "PASS " : "FAIL ") + label);
        }

        static Vector3 At(float x, float z) => new Vector3(X + x + 0.5f, Y, Z + z + 0.5f);
        void Stand(float x, float z) => gm.Player.Teleport(At(x, z) + Vector3.up * 0.01f);
        void Hold(ItemId id) { gm.Inventory.Slots[gm.Inventory.Selected] = id == ItemId.None ? default : ItemStack.Of(id, 5); }
        float Gap(Component c) { var d = c.transform.position - gm.Player.transform.position; d.y = 0f; return d.magnitude; }
        static void Remove(Component c) { if (c != null) DestroyImmediate(c.gameObject); }

        IEnumerator Start()
        {
            while (GameManager.Instance == null) yield return null;
            yield return null;
            // As fast as a real screen: without graphics it runs thousands of frames a second, and steps that small get
            // lost in the rounding of positions 5000 blocks out.
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 120;
            gm = GameManager.Instance;
            var args = System.Environment.GetCommandLineArgs();
            int at = System.Array.IndexOf(args, "-animaltest");
            string part = at + 1 < args.Length && !args[at + 1].StartsWith("-") ? args[at + 1] : "all";
            var info = SaveSystem.Create("animaltest-temp-" + part, 12345);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(2f);
            world = gm.World;
            foreach (var c in new MonoBehaviour[] { gm.GetComponent<GoblinSpawner>(), gm.GetComponent<WildlifeSpawner>(), gm.GetComponent<NatureManager>(), gm.GetComponent<AnimalSpawner>() }) c.enabled = false;
            foreach (var c in Chicken.All.ToArray()) Remove(c);
            foreach (var a in Animal.All.ToArray()) Remove(a);
            gm.SetDevMode(false);

            world.BeginBatch();
            for (int x = -Half; x <= Half; x++)
                for (int z = -Half; z <= Half; z++)
                {
                    world.SetBlock(X + x, Y - 1, Z + z, BlockType.Grass);
                    for (int y = 0; y < 4; y++) world.SetBlock(X + x, Y + y, Z + z, BlockType.Air);
                }
            world.EndBatch();
            Stand(0, 0);
            yield return new WaitForSeconds(1f);

            if (part == "all" || part == "kinds")
                foreach (AnimalKind kind in System.Enum.GetValues(typeof(AnimalKind))) yield return Behaviour(kind);
            if (part == "all" || part == "yard")
            {
                yield return Chickens();
                yield return Pen();
                yield return Hunt();
                yield return Picture();
            }
            if (part == "all" || part == "farm") yield return Farming(info);
            if (part == "all" || part == "spawn") yield return Spawning();

            gm.ExitToTitle();
            yield return null;
            yield return null;
            Check(Animal.All.Count == 0, "leaving the world removes the animals");
            SaveSystem.Delete(info);
            Debug.Log("[Animals] FINISHED failures=" + failed);
            Application.Quit(failed == 0 ? 0 : 1);
        }

        IEnumerator Behaviour(AnimalKind kind)
        {
            var t = AnimalTraits.Of(kind);
            Hold(ItemId.None);
            Stand(0, 0);
            var a = Animal.Spawn(kind, At(0, t.Scare + 3f));
            yield return new WaitForSeconds(1f);
            Check(a.Mood == AnimalMood.Calm, $"{t.Name}: calm at {Gap(a):0.0} blocks");

            a.transform.position = At(0, t.Scare - 0.8f);
            float before = Gap(a);
            yield return new WaitForSeconds(2f);
            Check(Gap(a) > before + 1.2f, $"{t.Name}: runs away when you come within {t.Scare} blocks ({before:0.0} -> {Gap(a):0.0})");

            Hold(ItemId.Berries);
            a.transform.position = At(0, 7f);
            yield return new WaitForSeconds(5f);
            if (t.Farm) Check(a.Mood == AnimalMood.Follow && Gap(a) < 2.4f, $"{t.Name}: walks up to berries and stays ({Gap(a):0.0} blocks away)");
            else Check(Gap(a) > t.Scare, $"{t.Name}: does not care about berries, still runs ({Gap(a):0.0} blocks away)");
            if (t.Farm)
            {
                Stand(-7, 0);
                yield return new WaitForSeconds(4.5f);
                Check(Gap(a) < 2.6f, $"{t.Name}: follows when you move on ({Gap(a):0.0})");
                Hold(ItemId.None);
                yield return new WaitForSeconds(1.5f);
                Check(Gap(a) > t.Scare, $"{t.Name}: runs off when the berries are put away ({Gap(a):0.0})");
            }
            Remove(a);
        }

        IEnumerator Chickens()
        {
            Hold(ItemId.None);
            Stand(0, 0);
            var c = Chicken.Spawn(At(0, 1.2f), 5);
            yield return new WaitForSeconds(2f);
            Check(Gap(c) > 2.2f, $"Chicken: runs away when you are really close ({Gap(c):0.0})");
            Hold(ItemId.Berries);
            c.transform.position = At(0, 6f);
            yield return new WaitForSeconds(4.5f);
            Check(c.Mood == AnimalMood.Follow && Gap(c) < 2.4f, $"Chicken: comes to berries ({Gap(c):0.0})");
            Remove(c);
        }

        // A fence holds a frightened animal, and an open gate lets one out to the berries.
        IEnumerator Pen()
        {
            Hold(ItemId.None);
            world.BeginBatch();
            for (int i = -3; i <= 3; i++)
            {
                world.SetBlock(X + i, Y, Z + 7, BlockType.WoodFence); world.SetBlock(X + i, Y, Z + 13, BlockType.WoodFence);
                world.SetBlock(X - 3, Y, Z + 10 + i, BlockType.WoodFence); world.SetBlock(X + 3, Y, Z + 10 + i, BlockType.WoodFence);
            }
            world.EndBatch();
            Stand(0, 10);
            var pig = Animal.Spawn(AnimalKind.Pig, At(1, 10));
            var hen = Chicken.Spawn(At(-1, 10), 9);
            bool inside = true;
            for (float end = Time.time + 8f; Time.time < end;)
            {
                foreach (var c in new Component[] { pig, hen })
                {
                    var d = c.transform.position - At(0, 10);
                    if (Mathf.Abs(d.x) > 3f || Mathf.Abs(d.z) > 3f || c.transform.position.y > Y + 0.3f) inside = false;
                }
                yield return null;
            }
            Check(inside, "a fence keeps a frightened pig and chicken in");
            world.SetBlock(X, Y, Z + 7, BlockType.WoodGateOpen);
            pig.transform.position = At(1.4f, 10);   // not lined up with the gate
            Hold(ItemId.Berries);
            Stand(0, 4);
            string trail = "";
            for (int i = 0; i < 16 && pig.transform.position.z >= Z + 7; i++)
            {
                var d = pig.transform.position - new Vector3(X, 0, Z);
                trail += $" ({d.x:0.00}, {d.z:0.00} {pig.Mood})";
                yield return new WaitForSeconds(0.5f);
            }
            Check(pig.transform.position.z < Z + 7, "the pig follows berries out through an open gate:" + trail);
            Remove(pig); Remove(hen);
            world.BeginBatch();
            for (int x = -3; x <= 3; x++) for (int z = 7; z <= 13; z++) world.SetBlock(X + x, Y, Z + z, BlockType.Air);
            world.EndBatch();
        }

        static List<IFarmAnimal> Mine() => AnimalFarm.Living().FindAll(a => a.Farm.Kept);

        // Feeding, a baby for each farm kind, then: put away when far, back when near, and back after leaving the world.
        IEnumerator Farming(WorldInfo info)
        {
            Hold(ItemId.Berries);
            Stand(0, 0);
            foreach (int kind in new[] { (int)AnimalKind.Goat, (int)AnimalKind.Pig, AnimalFarm.ChickenKind })
            {
                IFarmAnimal New(float x) => kind == AnimalFarm.ChickenKind ? Chicken.Spawn(At(x, 3), 4) : (IFarmAnimal)Animal.Spawn((AnimalKind)kind, At(x, 3));
                IFarmAnimal a = New(-1), b = New(1);
                yield return new WaitForSeconds(0.5f);
                int before = AnimalFarm.Living().Count;
                bool first = AnimalFarm.Feed(a, out _), again = AnimalFarm.Feed(a, out _), second = AnimalFarm.Feed(b, out string said);
                yield return new WaitForSeconds(0.3f);
                var baby = AnimalFarm.Living().Find(x => x.FarmKind == kind && x.Farm.Baby);
                Check(first && !again && second && AnimalFarm.Living().Count == before + 1 && baby != null && baby.Body.localScale.x < 0.6f, $"two fed animals have one small baby ({said})");
                Check(!AnimalFarm.Feed(a, out _) && baby != null && !AnimalFarm.Feed(baby, out _), "parents need a rest and a baby can't breed");
            }
            float t = Mine().Find(x => x.Farm.Baby).RayHit(Mine().Find(x => x.Farm.Baby).Body.position + new Vector3(0f, 0.3f, -3f), Vector3.forward);
            Check(t > 2f && t < 3.2f, $"you can aim at a baby ({t:0.00})");
            Check(Mine().Count == 9, $"all nine are yours ({Mine().Count})");
            var led = Animal.Spawn(AnimalKind.Goat, At(0, 6));
            var wild = Animal.Spawn(AnimalKind.Goat, At(20, 20));
            yield return new WaitForSeconds(9.5f);
            Check(led.Farm.Kept && !wild.Farm.Kept, "a goat led by berries for a while becomes yours, one that never met you doesn't");
            Remove(led); Remove(wild);

            // Fed too far apart: nothing yet, until they come together.
            IFarmAnimal p1 = Animal.Spawn(AnimalKind.Pig, At(-6, 4)), p2 = Animal.Spawn(AnimalKind.Pig, At(6, 4));
            int count = AnimalFarm.Living().Count;
            bool fed = AnimalFarm.Feed(p1, out _) && AnimalFarm.Feed(p2, out _);
            yield return new WaitForSeconds(0.7f);
            bool none = AnimalFarm.Living().Count == count;
            yield return new WaitForSeconds(7f);
            var late = AnimalFarm.Living().FindAll(x => x.FarmKind == (int)AnimalKind.Pig && x.Farm.Baby);
            Check(fed && none && late.Count == 2, $"two fed far apart have their baby once they meet ({late.Count})");
            Remove((Component)p1); Remove((Component)p2);
            if (late.Count > 1) Remove((Component)late[1]);

            // Fed much too far apart and then left alone: they look for each other. Without that both berries were wasted.
            Hold(ItemId.None);
            Stand(0, -14);
            foreach (int kind in new[] { (int)AnimalKind.Pig, AnimalFarm.ChickenKind })
            {
                IFarmAnimal New(float x) => kind == AnimalFarm.ChickenKind ? Chicken.Spawn(At(x, 12), 4) : (IFarmAnimal)Animal.Spawn((AnimalKind)kind, At(x, 12));
                IFarmAnimal far1 = New(-10), far2 = New(10);
                yield return new WaitForSeconds(0.3f);
                int babies = AnimalFarm.Living().FindAll(x => x.FarmKind == kind && x.Farm.Baby).Count;
                bool both = AnimalFarm.Feed(far1, out _) && AnimalFarm.Feed(far2, out _);
                float since = Time.time;
                List<IFarmAnimal> young;
                do { yield return new WaitForSeconds(0.25f); young = AnimalFarm.Living().FindAll(x => x.FarmKind == kind && x.Farm.Baby); }
                while (young.Count == babies && Time.time - since < 20f);
                Check(both && young.Count == babies + 1, $"two fed 20 blocks apart find each other and have a baby (kind {kind}, {Time.time - since:0.0} s)");
                if (young.Count > babies) Remove((Component)young[young.Count - 1]);
                Remove((Component)far1); Remove((Component)far2);
            }

            // Far away and back.
            Hold(ItemId.None);
            gm.SetDevMode(true);
            gm.Player.Teleport(At(300, 0));
            yield return new WaitForSeconds(2f);
            Check(Mine().Count == 0, $"far away they are put away ({Mine().Count} left)");
            gm.SaveNow(false);
            Check(info.Data.animals.Count == 9, $"and still saved ({info.Data.animals.Count})");
            Stand(0, -12);
            yield return new WaitForSeconds(2f);
            Check(Mine().Count == 9, $"near again they are back ({Mine().Count})");

            // Leave the world and read it from disk, as after a restart.
            Mine()[0].FarmHealth = 4;
            gm.ExitToTitle();
            yield return null;
            yield return null;
            Check(AnimalFarm.Living().Count == 0, "leaving takes them away");
            gm.OpenWorld(SaveSystem.List().Find(w => w.Folder == info.Folder));
            gm.SaveNow(false);   // saving before the farm has even looked must not lose them
            yield return new WaitForSeconds(3f);
            var back = Mine();
            bool onGround = back.TrueForAll(x => Mathf.Abs(x.Body.position.y - Y) < 0.1f);
            Check(back.Count == 9 && back.FindAll(x => x.Farm.Baby).Count == 3 && onGround, $"after opening the world again all nine are there, three of them babies ({back.Count}, {back.FindAll(x => x.Farm.Baby).Count})");
            Check(back.Exists(x => x.FarmHealth == 4), "a hurt one is still hurt");

            SharedClock.Seconds += AnimalFarm.GrowSeconds + 1;
            yield return new WaitForSeconds(0.5f);
            Check(back.TrueForAll(x => !x.Farm.Baby && x.Body.localScale.x == 1f), "babies grow up");
            var pig = back.Find(x => x.FarmKind == (int)AnimalKind.Pig);
            Check(AnimalFarm.Feed(pig, out _), "and rested ones can be fed again");
            ((Animal)pig).Hurt(100);
            gm.SaveNow(false);
            Check(gm.CurrentWorld.Data.animals.Count == 8, $"a dead one is not saved ({gm.CurrentWorld.Data.animals.Count})");
            foreach (var a in Mine()) Remove((Component)a);
        }

        // Chases a deer at sprint speed across the yard, then looks at the hit box, damage and meat.
        IEnumerator Hunt()
        {
            Hold(ItemId.None);
            Stand(0, -26);
            var deer = Animal.Spawn(AnimalKind.Deer, At(0, -21));
            deer.transform.rotation = Quaternion.identity;
            float z = -26f, start = Time.time;
            while (Gap(deer) > Combat.AttackReach - 0.3f && Time.time - start < 7f) { z += 6.5f * Time.deltaTime; Stand(deer.transform.position.x - X - 0.5f, z); yield return null; }
            Check(Gap(deer) <= Combat.AttackReach, $"a sprinting player catches a deer ({Time.time - start:0.0} s from 5 blocks behind)");
            var eye = deer.transform.position + deer.transform.right * 2f + Vector3.up;
            float t = deer.RayHit(eye, -deer.transform.right);
            Check(t > 1f && t < 2f && deer.RayHit(eye + Vector3.up * 2f, -deer.transform.right) < 0f, "the hit box is where the deer is");
            int hits = 1;
            while (!deer.Hurt(Combat.WeaponDamage((ushort)ItemId.FlintKnife)) && hits < 20) hits++;
            Check(hits == 3, $"a deer takes 3 hits with a flint knife ({hits})");
            var meat = deer.Drop();
            Check(meat.id == (ushort)ItemId.RawMeat && meat.count >= 2 && Recipes.SmeltFor(meat.id)?.Output == (ushort)ItemId.CookedMeat &&
                  ItemInfo.Food((ushort)ItemId.CookedMeat) > ItemInfo.Food(meat.id), "it drops raw meat, which cooks into better food");
            yield return null;
            Check(deer == null, "a dead deer is gone");
        }

        IEnumerator Picture()
        {
            var args = System.Environment.GetCommandLineArgs();
            int at = System.Array.IndexOf(args, "-animalshot");
            if (at < 0 || at + 1 >= args.Length || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) yield break;
            Hold(ItemId.None);
            Stand(0, -25);
            var line = new List<Component>();
            for (int i = 0; i < 5; i++)
            {
                var a = Animal.Spawn((AnimalKind)i, i == 4 ? At(3f, -2f) : At(-3f + i * 2f, 0));   // the rabbit in front, it is small
                a.transform.rotation = Quaternion.Euler(0f, 140f, 0f);
                line.Add(a);
            }
            var hen = Chicken.Spawn(At(5f, 0), 3);
            line.Add(hen);
            yield return null;
            hen.transform.rotation = Quaternion.Euler(0f, 140f, 0f);
            var cam = Camera.main;
            var oldPos = cam.transform.position; var oldRot = cam.transform.rotation;
            cam.transform.position = At(1f, -5.5f) + Vector3.up * 2f;
            cam.transform.rotation = Quaternion.Euler(14f, 0f, 0f);
            float oldView = cam.fieldOfView;
            cam.fieldOfView = 48f;
            var rt = new RenderTexture(1400, 700, 24);
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = null;
            cam.fieldOfView = oldView;
            cam.transform.SetPositionAndRotation(oldPos, oldRot);
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            RenderTexture.active = null;
            File.WriteAllBytes(args[at + 1], tex.EncodeToPNG());
            foreach (var c in line) Remove(c);
        }

        IEnumerator Spawning()
        {
            var gen = world.Generator;
            bool Forest(int x, int z) => gen.Biomes.At(x, z) == Biome.OakForest;
            int fx = 0, fz = 0;
            for (int x = 3000; x < 7000 && fx == 0; x += 40)
                for (int z = 3000; z < 8500; z += 40)
                    if (Forest(x, z) && Forest(x + 40, z) && Forest(x - 40, z) && Forest(x, z + 40) && Forest(x, z - 40) && gen.Sample(x, z).Water < 0) { fx = x; fz = z; break; }
            gm.SetDevMode(true);
            gm.Player.Teleport(new Vector3(fx + .5f, gen.Height(fx, fz) + 1.01f, fz + .5f));
            gm.GetComponent<AnimalSpawner>().enabled = true;
            // Quicker than in the game (Wildlife/WildlifeSettings.cs), where a herd comes every half minute or so.
            WildlifeSettings.SpawnEveryMin = 2f; WildlifeSettings.SpawnEveryMax = 4f; WildlifeSettings.RetryAfter = .3f;
            yield return new WaitForSeconds(3f);
            var seen = new HashSet<AnimalKind>();
            int most = 0, buried = 0;
            float start = Time.time, moved = 0f;
            Time.timeScale = 3f;
            // Walk on every so often: each place only has a few herds.
            while (Time.time - start < 400f && seen.Count < 5)
            {
                foreach (var a in Animal.All)
                {
                    seen.Add(a.Kind);
                    var p = Vector3Int.FloorToInt(a.transform.position + Vector3.up * 0.6f);
                    var b = world.GetBlock(p.x, p.y, p.z);
                    if (BlockInfo.IsSolid(b) || BlockInfo.IsLiquid(b)) buried++;
                }
                most = Mathf.Max(most, Animal.All.Count);
                if (Time.time - start > (moved + 1f) * 40f)
                {
                    moved++;
                    int x = fx + (int)moved * 150;
                    gm.Player.Teleport(new Vector3(x + .5f, gen.Height(x, fz) + 1.01f, fz + .5f));
                }
                yield return null;
            }
            Time.timeScale = 1f;
            Check(seen.Count == 5, $"goats, pigs, deer, foxes and rabbits all turn up ({string.Join(", ", seen)} after {Time.time - start:0} s)");
            Check(most <= 2 * WildlifeSettings.MaxPerPlayer, $"never too many at once ({most})");
            Check(buried == 0, $"none stands inside a block or in water ({buried})");
        }
    }
}
