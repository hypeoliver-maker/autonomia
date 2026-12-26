using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Autonomia
{
    [Serializable]
    public class SaveData
    {
        public string name;
        public int seed;
        public long created, lastPlayed;   // DateTime ticks (UTC)
        public bool hasPlayer;             // false for a world that was created but never entered
        public float x, y, z, yaw;
        public int health, hunger, selected;
        public bool dev;
        public ItemStack[] items;
        public ItemStack[] equip;      // what is worn (head, torso, legs and feet, back pack, wristwatch); null in older saves
        public float[] skills;         // experience per Skill (Skills/Skills.cs); null in older saves
        public int look;               // how you look (Appearance.Pack); 0 in older saves: nobody chose
        public int playerClass;        // PlayerClass; 0 is the Survivor, also for older saves
        public bool choosing;          // only in the copy a friend gets: pick a look and a class first
        public int difficulty;         // Difficulties.Pack; 0 in older saves: Normal. Sets the days until the asteroid hits
        public Meal[] meals;           // eaten food and seconds left (Items/Meals.cs); null in older saves
        public List<int> sites, defeatedGuards;
        public List<int> newHuts;      // those of 'sites' that are one of the three newer huts (Structures/GoblinHuts); null in older saves
        public List<GuardRoster> guardRosters;   // one fixed crew per generated site, including cleared sites
        public List<int> dungeonSites;     // chunks holding a fort, ship crash, mineshaft or hideout (Structures/DungeonSites)
        public List<ItemStack> pendingReturns; // cursor and grid items that did not fit when the panel closed
        public long[] edits;               // mined / placed blocks (see VoxelWorld.ExportEdits)
        public EntitySave[] machines;      // crates, kilns, machines: contents, fuel, charge (see Machines.Export)
        public long[] liquidLevels;        // levels of flowing liquid blocks (see LiquidSystem.ExportLevels)
        public long[] liquidQueue;         // liquid blocks still on the move when saved
        public string mapSeen;             // explored squares of the map, one bit each (see MapSystem.Export)
        public string oreLayout;           // frozen on first load, also included in the multiplayer world snapshot
        public string dungeonLayout;       // where the older, rarer dungeons stay (Structures/DungeonLayout.cs)
        public string detailLayout;        // where the caves stay without spikes, pillars, half blocks and pebbles (World/DetailLayout.cs)
        public string groundLayout;        // where the land keeps its shape from before the flat stonelands and open lakes (World/GroundLayout.cs)
        public string jungleLayout;        // the squares without a jungle in their hard stone, in a world from before there were any (DeepDark/Jungle.cs)
        public string treeLayout;          // where the trees keep their shapes from before 26 Dec 2026 (Nature/TreeLayout.cs)
        public MapWaypoint[] waypoints;
        public bool hasHome;
        public float homeX, homeY, homeZ, homeYaw;
        public List<int> goblinCamps;      // underground goblin camps you have thinned out: key, which goblins are dead (bits), play second of the last kill (Combat/GoblinSpawner)
        public float goblinClock;          // seconds of play, for refilling those camps slowly
        public List<PlayerSave> players;   // multiplayer: each friend's inventory and position, by player id (Net/NetServer)
        public double worldSeconds;        // the shared world clock (Net/SharedClock.cs)
        public double sleptSeconds;        // nights skipped in bed, for counting days (the same file)
        public int tierReached;            // highest tier opened + 1; 0 in older saves (ItemBook/TierProgress.cs)
        public ResearchSave research;      // what the AI has found out (DeepDark/Research.cs); null in older saves
        public List<AnimalSave> animals;   // your goats, pigs and chickens (Animals/AnimalFarm.cs)
        public long[] home;                // which building piece or piece of furniture stands where (Home/Home.cs)
        public int[] zips;                 // zip lines: the two anchors of each cable (ZipLine/ZipLines.cs)
        public List<Grave> graves;         // what each death left behind, until it is picked up (Player/Graves.cs)
        public bool hasBed;                // the bed you wake up in after dying (Home/Sleep.cs)
        public int bedX, bedY, bedZ;
    }

    /// <summary>Old saves contain edits but no terrain snapshots. Freeze the choice
    /// of generator before the player can reveal more of the map or add edits.</summary>
    public sealed class OreLayout
    {
        public const string Current = "2";
        const string Legacy = "1", Mixed = "1+2:";
        const int Side = WorldSettings.ChunksPerSide, S = Chunk.S;
        const int Cell = 8, MapSide = WorldSettings.SizeBlocks / Cell; // original mapSeen format
        readonly byte[] old;
        readonly bool allOld;

        public OreLayout(SaveData save)
        {
            if (save == null || save.oreLayout == Current) return;
            if (string.IsNullOrEmpty(save.oreLayout)) save.oreLayout = Migrate(save);
            if (save.oreLayout.StartsWith(Mixed, StringComparison.Ordinal))
                old = Decode(save.oreLayout.Substring(Mixed.Length), Side * Side);
            allOld = old == null; // absent history or an unreadable mask
        }

        public bool IsLegacy(int cx, int cz) =>
            allOld || (old != null && Seen(old, cx * Side + cz));

        static bool Seen(byte[] bits, int i) => (bits[i >> 3] & (1 << (i & 7))) != 0;

        static byte[] Decode(string text, int count)
        {
            if (string.IsNullOrEmpty(text)) return null;
            try
            {
                var bits = Convert.FromBase64String(text);
                return bits.Length == (count + 7) / 8 ? bits : null;
            }
            catch (FormatException) { return null; }
        }

        static string Migrate(SaveData save)
        {
            // Only the host's map is saved. Friends may have visited any chunk.
            if (save.players != null && save.players.Count > 0) return Legacy;
            var map = Decode(save.mapSeen, MapSide * MapSide);
            if (map == null || !Array.Exists(map, b => b != 0)) return Legacy;
            var mask = new byte[(Side * Side + 7) / 8];
            void Keep(int key) => mask[key >> 3] |= (byte)(1 << (key & 7));
            for (int i = 0; i < MapSide * MapSide; i++)
            {
                if (!Seen(map, i)) continue;
                int x = i % MapSide * Cell, z = i / MapSide * Cell;
                // An eight-block map square can overlap four twenty-block chunks.
                for (int cx = x/S; cx <= (x+Cell-1)/S; cx++)
                for (int cz = z/S; cz <= (z+Cell-1)/S; cz++)
                    Keep(cx * Side + cz);
            }
            if (save.edits != null)
                foreach (long edit in save.edits)
                {
                    long key = edit / 256 / (S * S * Chunk.H);
                    if (edit < 0 || key >= Side * Side) return Legacy;
                    Keep((int)key);
                }
            if (save.hasPlayer && save.x >= 0 && save.z >= 0 &&
                save.x < WorldSettings.SizeBlocks && save.z < WorldSettings.SizeBlocks)
                Keep((int)save.x / S * Side + (int)save.z / S);
            return Mixed + Convert.ToBase64String(mask);
        }
    }

    /// <summary>One world on disk: a folder under worlds/ holding world.json.</summary>
    public sealed class WorldInfo
    {
        public string Folder;
        public SaveData Data;
        public string Name => Data.name;
        public DateTime LastPlayed => new DateTime(Data.lastPlayed, DateTimeKind.Utc).ToLocalTime();
    }

    public static class SaveSystem
    {
        public static string Root => Path.Combine(Application.persistentDataPath, "worlds");

        static string FileOf(string folder) => Path.Combine(Root, folder, "world.json");

        static string SafeFolder(string name)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            name = name.Trim().TrimEnd('.');
            return name.Length == 0 ? "World" : name;
        }

        public static List<WorldInfo> List() => List(Root);

        /// <summary>The same, off the main thread (which alone may ask Unity for Root).</summary>
        public static List<WorldInfo> List(string root)
        {
            var list = new List<WorldInfo>();
            if (!Directory.Exists(root)) return list;
            foreach (var dir in Directory.GetDirectories(root))
            {
                string folder = Path.GetFileName(dir);
                try
                {
                    var data = JsonUtility.FromJson<SaveData>(File.ReadAllText(Path.Combine(dir, "world.json")));
                    if (data == null) continue;
                    if (string.IsNullOrEmpty(data.name)) data.name = folder;
                    list.Add(new WorldInfo { Folder = folder, Data = data });
                }
                catch { /* not a world folder or a damaged file: skip it */ }
            }
            list.Sort((a, b) => b.Data.lastPlayed.CompareTo(a.Data.lastPlayed));
            return list;
        }

        public static WorldInfo Create(string name, int seed, Difficulty difficulty = Difficulty.Normal)
        {
            name = name.Trim();
            if (name.Length == 0) name = "New World";
            string folder = SafeFolder(name), unique = folder;
            for (int i = 2; Directory.Exists(Path.Combine(Root, unique)); i++) unique = folder + " (" + i + ")";
            Directory.CreateDirectory(Path.Combine(Root, unique));
            long now = DateTime.UtcNow.Ticks;
            var info = new WorldInfo { Folder = unique, Data = new SaveData { name = name, seed = seed, created = now, lastPlayed = now, difficulty = Difficulties.Pack(difficulty), oreLayout = OreLayout.Current, dungeonLayout = DungeonLayout.Current, detailLayout = DetailLayout.Current, groundLayout = GroundLayout.Current, jungleLayout = Jungles.Current, treeLayout = TreeLayout.Current } };
            File.WriteAllText(FileOf(unique), JsonUtility.ToJson(info.Data));
            return info;
        }

        public static void Save(WorldInfo info, GameManager gm)
        {
            var p = gm.Player;
            var d = info.Data;
            GraveSystem.Instance?.Check();   // somebody who has just died: the things are in the grave, not on them
            d.graves = GraveSystem.Instance?.Export();
            d.seed = gm.World.Seed;
            d.hasPlayer = true;
            d.lastPlayed = DateTime.UtcNow.Ticks;
            var at = RocketRide.SavePosition ?? p.transform.position;   // in the air: beside the landing place
            d.health = p.Health.Current; d.hunger = 20;   // no longer used; an older version of the game reads it
            d.meals = (Meal[])p.Food.Meals.Clone();
            // Leaving from the death screen: you come back where you would have woken, not on top of your grave.
            if (gm.Dead) { at = Sleep.WakePoint() ?? gm.World.SpawnPoint(); d.health = PlayerHealth.Max; d.meals = null; }
            d.x = at.x; d.y = at.y; d.z = at.z;
            d.yaw = p.Yaw;
            d.selected = gm.Inventory.Selected; d.dev = p.DevMode;
            d.items = (ItemStack[])gm.Inventory.Slots.Clone();
            d.equip = (ItemStack[])gm.Local.Equip.Clone();
            d.skills = gm.Local.Skills.Export();
            d.look = gm.Local.LookPacked;
            d.playerClass = (int)gm.Local.Class;
            d.edits = gm.World.ExportEdits();
            d.home = Home.Export();
            d.zips = ZipLines.Export();
            Sleep.Store(d);
            d.machines = Machines.Instance != null ? Machines.Instance.Export() : null;
            d.liquidLevels = LiquidSystem.Instance != null ? LiquidSystem.Instance.ExportLevels() : null;
            d.liquidQueue = LiquidSystem.Instance != null ? LiquidSystem.Instance.ExportQueue() : null;
            MapSystem.Instance?.Export(d);
            AnimalFarm.Instance?.Export(info);
            NetServer.Instance?.StoreAll(d);   // friends who are connected right now (the ones who left were stored then)
            d.worldSeconds = SharedClock.Seconds; d.sleptSeconds = SharedClock.Slept;
            TierProgress.Store(d);
            Research.Store(d);
            string path = FileOf(info.Folder), tmp = path + ".tmp";
            File.WriteAllText(tmp, JsonUtility.ToJson(d));   // write then swap, so a crash never leaves a half-written save
            // Preserve the last good save if the replacement fails (e.g. a locked file).
            if (File.Exists(path)) File.Replace(tmp, path, null);
            else File.Move(tmp, path);
        }

        public static void Touch(WorldInfo info)
        {
            info.Data.lastPlayed = DateTime.UtcNow.Ticks;
        }

        public static void Delete(WorldInfo info)
        {
            string dir = Path.GetFullPath(Path.Combine(Root, info.Folder));
            string root = Path.GetFullPath(Root);
            if (!dir.StartsWith(root + Path.DirectorySeparatorChar)) return; // never delete outside the worlds folder
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }

        /// <summary>Empty = random seed; a number is used as is; any other text is hashed (same word, same world).</summary>
        public static int ParseSeed(string text)
        {
            text = (text ?? "").Trim();
            if (text.Length == 0) return new System.Random().Next(1, int.MaxValue);
            if (int.TryParse(text, out int n)) return n;
            unchecked
            {
                int h = 17;
                foreach (char ch in text) h = h * 31 + ch;
                return h;
            }
        }
    }
}
