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
        public List<int> sites, defeatedGuards;
        public List<GuardRoster> guardRosters;   // one fixed crew per generated site, including cleared sites
        public List<int> dungeonSites;     // chunks holding a fort, ship crash, mineshaft or hideout (Structures/DungeonSites)
        public List<ItemStack> pendingReturns; // cursor and grid items that did not fit when the panel closed
        public long[] edits;               // mined / placed blocks (see VoxelWorld.ExportEdits)
        public EntitySave[] machines;      // crates, kilns, machines: contents, fuel, charge (see Machines.Export)
        public long[] liquidLevels;        // levels of flowing liquid blocks (see LiquidSystem.ExportLevels)
        public long[] liquidQueue;         // liquid blocks still on the move when saved
        public string mapSeen;             // explored squares of the map, one bit each (see MapSystem.Export)
        public MapWaypoint[] waypoints;
        public bool hasHome;
        public float homeX, homeY, homeZ, homeYaw;
        public List<int> goblinCamps;      // underground goblin camps you have thinned out: key, goblins dead, play second of the last kill (Combat/GoblinSpawner)
        public float goblinClock;          // seconds of play, for refilling those camps slowly
        public List<PlayerSave> players;   // multiplayer: each friend's inventory and position, by player id (Net/NetServer)
        public double worldSeconds;        // the shared world clock (Net/SharedClock.cs)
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

        public static List<WorldInfo> List()
        {
            var list = new List<WorldInfo>();
            if (!Directory.Exists(Root)) return list;
            foreach (var dir in Directory.GetDirectories(Root))
            {
                string folder = Path.GetFileName(dir);
                try
                {
                    var data = JsonUtility.FromJson<SaveData>(File.ReadAllText(FileOf(folder)));
                    if (data == null) continue;
                    if (string.IsNullOrEmpty(data.name)) data.name = folder;
                    list.Add(new WorldInfo { Folder = folder, Data = data });
                }
                catch { /* not a world folder or a damaged file: skip it */ }
            }
            list.Sort((a, b) => b.Data.lastPlayed.CompareTo(a.Data.lastPlayed));
            return list;
        }

        public static WorldInfo Create(string name, int seed)
        {
            name = name.Trim();
            if (name.Length == 0) name = "New World";
            string folder = SafeFolder(name), unique = folder;
            for (int i = 2; Directory.Exists(Path.Combine(Root, unique)); i++) unique = folder + " (" + i + ")";
            Directory.CreateDirectory(Path.Combine(Root, unique));
            long now = DateTime.UtcNow.Ticks;
            var info = new WorldInfo { Folder = unique, Data = new SaveData { name = name, seed = seed, created = now, lastPlayed = now } };
            File.WriteAllText(FileOf(unique), JsonUtility.ToJson(info.Data));
            return info;
        }

        public static void Save(WorldInfo info, GameManager gm)
        {
            var p = gm.Player;
            var d = info.Data;
            d.seed = gm.World.Seed;
            d.hasPlayer = true;
            d.lastPlayed = DateTime.UtcNow.Ticks;
            d.x = p.transform.position.x; d.y = p.transform.position.y; d.z = p.transform.position.z;
            d.yaw = p.Yaw;
            d.health = p.Health.Current; d.hunger = p.Hunger.Current;
            d.selected = gm.Inventory.Selected; d.dev = p.DevMode;
            d.items = (ItemStack[])gm.Inventory.Slots.Clone();
            d.edits = gm.World.ExportEdits();
            d.machines = Machines.Instance != null ? Machines.Instance.Export() : null;
            d.liquidLevels = LiquidSystem.Instance != null ? LiquidSystem.Instance.ExportLevels() : null;
            d.liquidQueue = LiquidSystem.Instance != null ? LiquidSystem.Instance.ExportQueue() : null;
            MapSystem.Instance?.Export(d);
            NetServer.Instance?.StoreAll(d);   // friends who are connected right now (the ones who left were stored then)
            d.worldSeconds = SharedClock.Seconds;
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
