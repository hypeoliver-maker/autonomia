using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;

namespace Autonomia
{
    public enum NetRole { Offline, Host, Client }

    /// <summary>
    /// Who this game is in a multiplayer session. Offline and Host run the world exactly as single player did;
    /// a Client never changes shared state itself: it sends requests to the host and shows what the host sends back.
    /// </summary>
    public static class Net
    {
        public static NetRole Role = NetRole.Offline;

        /// <summary>True on a joined friend's game: the world here is a copy, the host owns the real one.</summary>
        public static bool IsClient => Role == NetRole.Client;
        /// <summary>True when this game owns the world (single player or hosting).</summary>
        public static bool IsAuthority => Role != NetRole.Client;
        public static bool IsHost => Role == NetRole.Host;
        /// <summary>A session is running (hosting or joined): pausing must not stop the world.</summary>
        public static bool Online => Role != NetRole.Offline;

        public const int MaxPlayers = 4;
        // The automatic two-game check (-mptest) uses its own port, so it never meets a real game open on the same computer.
        public static ushort DefaultPort => MultiplayerTest.Mode != null ? (ushort)(7787 + MultiplayerTest.Slot) : (ushort)7777;
        public const string Version = "mp72";  // host and client must match (change when the protocol changes). mp72: graves. mp71: bears, wolves and fish are sent from up to 220 blocks away, polar bears, howls. mp70: the hunting spider's long leap, the brute's second swing, new oaks and rubber trees (block 250). mp69: hardened goblins, claws that go through armor, new power and combat numbers. mp68: drops of stone and wood fly to whoever broke the block, their own soft pickup sound. mp67: goblin huts and pieces 370-383, two-handed arms, new liquids and plants. mp66: tiers opened for the whole world, silver, tungsten, lithium, research, power armor and claw, the dark hard stone, the uranium jungle, the Stalker, the moon's air and meteors. mp65: zip lines, steel, factory and lab pieces. mp64: the asteroid, slept nights in the clock message. mp63: goblin fortress, dwarf kingdom, brute, beast master and dire wolf, dwarf gold, trading and runes. mp62: uranium and the reactor, the diving lava frog (mp61 is the inventory panel). mp59: tier 3 ores and machines, the blindhorn, thrown flint, stonelands and lakes ; mp57: roof spikes, pillars, half blocks and pebbles in the caves; mp56: windmill, charging tables, advanced quarry, gears. mp55: golems (mp54 is the cave details branch). mp52: breakable spider nests on walls and roofs, hunting spiders (mp50 was never published). mp51: machines tell friends that they are at work, for their moving parts (mp49 is the cave details branch, mp50 spider hunting). mp48: Hearth and Home: building pieces, saws, beds. mp45: looks and classes. mp44: skills, sprinting costs stamina. mp41: the combat update: wind-up attacks, the dash, food instead of hunger. mp33: pipes update (valve, sorting, gold and teleport pipes, item pump without power, wire loss). mp32: shift and ctrl crafting from the recipe book. mp31: the goblin wizard, its ball and shields. mp27: bears and wolves warn, rest, flinch and fall. mp26: rocket and moon. mp25: tier names and recipes, chainsaw, dungeons. mp24: armor, worn gear and back packs. mp23: the wild update = the live game (mp14) with rubber (17), animals (19), goblin groups (20) and farming (22)
    }

    /// <summary>How many messages of each kind arrived and how big they were (debugging, tests).</summary>
    public static class NetStats
    {
        static readonly Dictionary<string, (int n, long bytes)> got = new Dictionary<string, (int, long)>();

        public static void Count(string msg, int bytes)
        {
            got.TryGetValue(msg, out var v);
            got[msg] = (v.n + 1, v.bytes + bytes);
        }

        public static int CountOf(string msg) => got.TryGetValue(msg, out var v) ? v.n : 0;

        public static void Reset() => got.Clear();

        public static string Report()
        {
            var parts = new List<string>();
            foreach (var kv in got) parts.Add($"{kv.Key} {kv.Value.n}x {kv.Value.bytes / 1024f:0.0} KB");
            return parts.Count == 0 ? "nothing" : string.Join(", ", parts);
        }
    }

    /// <summary>Message names. "a." goes from a client to the host, "s." from the host to clients.</summary>
    public static class Msg
    {
        public const string Pose = "a.pose";       // where I am and how I look (20 per second)
        public const string Act = "a.act";         // break, use, place, eat, anvil
        public const string Ui = "a.ui";           // one inventory / crafting / machine panel operation
        public const string Who = "a.who";         // how I look and what my class is (once, on the first visit; the look again when it changes)
        public const string World = "s.world";     // the world on joining, in pieces
        public const string Guards = "s.guards";   // site key and surviving guard slots
        public const string Blocks = "s.blocks";   // blocks that changed
        public const string Ents = "s.ents";       // block entity snapshots (open panels, new machines)
        public const string Inv = "s.inv";         // your inventory, cursor and crafting grids
        public const string Poses = "s.poses";     // where everyone else is
        public const string Toast = "s.toast";     // a message line for you
        public const string Open = "s.open";       // the host opened a panel for you (crafting table, crate, machine)
        public const string Vitals = "s.vitals";   // food eaten, healing, crafting tiredness
        public const string Clock = "s.clock";     // time of day, weather and world time
        public const string Drops = "s.drops";     // items on the ground near you: new, changed, came to rest, gone
        public const string DropMoves = "s.dropmv"; // where the falling ones are now (unreliable, 20 per second)
        public const string Mobs = "s.mobs";       // nearby creatures and their actions (20 per second)
        public const string MobEvent = "s.mobev";  // a goblin or chicken was hurt or died, a bomber blew up, a bolt was fired
        public const string MachineComplete = "s.machinecomplete";
        public const string Hurt = "s.hurt";       // an enemy hit you (the host decides; shown when your game draws that moment)
        public const string Bolts = "s.bolts";     // crossbow bolts near you: flying, and just ended (unreliable, 20 per second)
        public const string Pipes = "s.pipes";     // items in pipes near you: started on a route, ended
        public const string Looks = "s.looks";     // machines near you: their visible state and hum when it changes
        public const string Sound = "s.sound";     // a sound of your own (picked something up, fed an animal, your tool broke)
        public const string Sleep = "s.sleep";     // you lie in this bed, or you are up again (Home/Sleep.cs)
        public const string Skills = "s.skills";   // your skills' experience, when it changed
        public const string Levels = "s.levels";   // how high flowing liquid stands, in the chunks near you
        public const string Research = "s.research";   // what the AI is working on and how far (DeepDark/Research.cs)
        public const string Tier = "s.tier";       // a new tier is open
        public const string Webs = "s.webs";       // spider nests near you: which webs, eggs and threads are broken
        public const string Zips = "s.zips";       // every zip line, and where your next one starts
        public const string Graves = "s.graves";   // where your own graves stand (Player/Graves.cs)
    }

    public enum ActKind : byte { Break = 1, UseOrPlace = 2, Place = 3, UseAir = 4, AnvilStrike = 5, AnvilUse = 6, HitMob = 7, FeedMob = 8, RocketLaunch = 9, RocketLanded = 10, WakeUp = 12, Punch = 13, Grave = 14 }

    /// <summary>Something that happened to a goblin or chicken (s.mobev): sounds, flashes and effects on joined games.</summary>
    public enum MobEv : byte { Hurt = 1, Died = 2, Blast = 3 }

    /// <summary>Small binary writer and reader helpers for the messages (payloads travel as byte arrays).</summary>
    public static class NetIO
    {
        public static void Write(this BinaryWriter w, Vector3 v) { w.Write(v.x); w.Write(v.y); w.Write(v.z); }
        public static Vector3 ReadVector3(this BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());

        /// <summary>A turn in four bytes: which of the four numbers is the biggest, and the other three in 10 bits each.</summary>
        public static uint PackTurn(Quaternion q)
        {
            q.Normalize();
            int big = 0;
            for (int i = 1; i < 4; i++) if (Mathf.Abs(q[i]) > Mathf.Abs(q[big])) big = i;
            float sign = q[big] < 0f ? -1f : 1f;
            uint bits = (uint)big;
            for (int i = 0; i < 4; i++)
                if (i != big) bits = bits << 10 | (uint)Mathf.Clamp(Mathf.RoundToInt((q[i] * sign * 1.41421356f * .5f + .5f) * 1023f), 0, 1023);
            return bits;
        }

        public static Quaternion UnpackTurn(uint bits)
        {
            int big = (int)(bits >> 30), shift = 20;
            var q = new Quaternion();
            float sum = 0f;
            for (int i = 0; i < 4; i++)
            {
                if (i == big) continue;
                float v = ((bits >> shift & 1023) / 1023f - .5f) * 1.41421356f;
                q[i] = v;
                sum += v * v;
                shift -= 10;
            }
            q[big] = Mathf.Sqrt(Mathf.Max(0f, 1f - sum));
            return q.normalized;
        }
        public static void Write(this BinaryWriter w, Vector3Int v) { w.Write(v.x); w.Write(v.y); w.Write(v.z); }
        public static Vector3Int ReadVector3Int(this BinaryReader r) => new Vector3Int(r.ReadInt32(), r.ReadInt32(), r.ReadInt32());
        public static void Write(this BinaryWriter w, ItemStack s) { w.Write(s.IsEmpty ? (ushort)0 : s.id); w.Write(s.IsEmpty ? 0 : s.count); w.Write(s.IsEmpty ? 0 : s.wear); if (!s.IsEmpty && PowerSuit.IsPart(s.id)) w.Write(s.mods); }
        public static ItemStack ReadStack(this BinaryReader r) { var s = new ItemStack { id = r.ReadUInt16(), count = r.ReadInt32(), wear = r.ReadInt32() }; if (PowerSuit.IsPart(s.id)) s.mods = r.ReadInt32(); return s; }
        public static void WriteStacks(this BinaryWriter w, ItemStack[] a) { w.Write(a.Length); foreach (var s in a) w.Write(s); }
        public static void ReadStacksInto(this BinaryReader r, ItemStack[] into)
        {
            int n = r.ReadInt32();
            for (int i = 0; i < n; i++) { var s = r.ReadStack(); if (i < into.Length) into[i] = s; }
        }

        public static byte[] Gzip(byte[] raw)
        {
            using (var ms = new MemoryStream())
            {
                using (var gz = new GZipStream(ms, System.IO.Compression.CompressionLevel.Optimal)) gz.Write(raw, 0, raw.Length);
                return ms.ToArray();
            }
        }

        public static byte[] Gunzip(byte[] packed)
        {
            using (var input = new MemoryStream(packed))
            using (var gz = new GZipStream(input, CompressionMode.Decompress))
            using (var output = new MemoryStream())
            {
                gz.CopyTo(output);
                return output.ToArray();
            }
        }
    }

    /// <summary>Block entity snapshots travel as JSON (they carry quarry surveys and the like).</summary>
    [System.Serializable]
    public class EntityBatch
    {
        public List<EntitySave> list = new List<EntitySave>();
        public List<GridReport> grids = new List<GridReport>();   // open power panels: the host's grid numbers (Machines/GridMonitor.cs)
    }

}
