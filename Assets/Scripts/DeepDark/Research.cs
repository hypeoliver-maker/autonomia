using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Autonomia
{
    /// <summary>One thing the AI can find out: what it costs and what everyone can make afterwards.</summary>
    public sealed class ResearchProject
    {
        public string Name, Does;
        public ItemId Cartridge;
        public int Cartridges;
        /// <summary>Calculations one cartridge holds. A rack with four processor blades does four a second (DeepSettings.BladeWork).</summary>
        public float Work;
        public ushort[] Unlocks;
        public ushort Icon => Unlocks[0];
        public float Total => Cartridges * Work;
    }

    /// <summary>
    /// Research (Oliver, 25 Dec 2026): an AI research table wired to server racks works through data cartridges. Only the big things
    /// wait for it, and what is found out counts for everyone in the world. Without power it stands still and forgets nothing.
    /// The host does the work (Machines/ResearchMachines.cs), friends hear how far it is (NetServer.SendResearch). Saved with the world.
    /// </summary>
    public static class Research
    {
        static ushort I(ItemId i) => (ushort)i;
        static ushort B(BlockType b) => (ushort)b;

        // New projects go last: a save remembers them by their place in this list.
        public static readonly ResearchProject[] Projects =
        {
            new ResearchProject { Name = "Power armor", Does = "A powered suit you upgrade piece by piece", Cartridge = ItemId.DataCartridge, Cartridges = 5, Work = 240f,
                Unlocks = new[] { I(ItemId.PowerChestplate), I(ItemId.PowerHelmet), I(ItemId.PowerGreaves) } },
            new ResearchProject { Name = "Uranium reactor", Does = "Splits uranium for a great deal of power", Cartridge = ItemId.AdvancedCartridge, Cartridges = 6, Work = 240f,
                Unlocks = new[] { B(BlockType.UraniumReactor) } },
            new ResearchProject { Name = "Titanium quarry", Does = "A quarry that digs hard stone and every ore of tier 3", Cartridge = ItemId.AdvancedCartridge, Cartridges = 8, Work = 300f,
                Unlocks = new[] { B(BlockType.TitaniumQuarry) } },
            new ResearchProject { Name = "Power claw", Does = "One claw for digging and fighting, with modules", Cartridge = ItemId.AdvancedCartridge, Cartridges = 8, Work = 360f,
                Unlocks = new[] { I(ItemId.PowerClaw) } },
            new ResearchProject { Name = "Rocket", Does = "The way to the moon", Cartridge = ItemId.AdvancedCartridge, Cartridges = 10, Work = 360f,
                Unlocks = new[] { B(BlockType.Rocket) } },
        };

        /// <summary>The project being worked on, -1 for none.</summary>
        public static int Active { get; private set; } = -1;
        /// <summary>Calculations done on each project, and the cartridges each has used up.</summary>
        static readonly float[] work = new float[Projects.Length];
        static readonly int[] loaded = new int[Projects.Length];
        static int done;   // one bit each
        public static int Version { get; private set; }

        public static ResearchProject Current => Active >= 0 ? Projects[Active] : null;
        public static bool Done(int i) => (done >> i & 1) != 0;
        public static float Share(int i) => Done(i) ? 1f : Mathf.Clamp01(work[i] / Projects[i].Total);
        public static int Loaded(int i) => loaded[i];
        public static float WorkOf(int i) => work[i];

        static Dictionary<ushort, ResearchProject> needs;
        /// <summary>The project that has to be finished before anyone can make this, or null.</summary>
        public static ResearchProject Needs(ushort id)
        {
            if (needs == null)
            {
                var all = new Dictionary<ushort, ResearchProject>();
                foreach (var p in Projects) foreach (var u in p.Unlocks) all[u] = p;
                needs = all;
            }
            return needs.TryGetValue(id, out var found) ? found : null;
        }

        public static bool Has(ResearchProject p) => p == null || Done(System.Array.IndexOf(Projects, p));

        /// <summary>May this be crafted now? dev: developer mode does not wait for research.</summary>
        public static bool Allows(ushort output, bool dev = false) => dev || GameManager.Instance == null || Has(Needs(output));

        // ---- the work, on the host ---------------------------------------------------------------------------------------

        public static void Pick(int i)
        {
            if (i < -1 || i >= Projects.Length || i >= 0 && Done(i)) return;
            Active = i;
            Version++;
        }

        /// <summary>Is there something to calculate right now? cartridges: the slots of a table that can feed it.</summary>
        public static bool Wants(ItemStack[] cartridges)
        {
            if (Active < 0) return false;
            var p = Projects[Active];
            if (work[Active] < loaded[Active] * p.Work - 0.001f) return true;
            return Slot(cartridges, p) >= 0;
        }

        static int Slot(ItemStack[] slots, ResearchProject p)
        {
            for (int i = 0; slots != null && i < slots.Length; i++) if (slots[i].id == I(p.Cartridge) && slots[i].count > 0) return i;
            return -1;
        }

        /// <summary>Does this many calculations, taking cartridges out of the table as it needs them.</summary>
        public static void Work(float amount, ItemStack[] cartridges)
        {
            while (amount > 0f && Active >= 0)
            {
                int i = Active;
                var p = Projects[i];
                float room = loaded[i] * p.Work - work[i];
                if (room <= 0.001f)
                {
                    int slot = Slot(cartridges, p);
                    if (slot < 0) return;
                    if (--cartridges[slot].count <= 0) cartridges[slot] = default;
                    loaded[i]++;
                    room = p.Work;
                    Version++;
                }
                float step = Mathf.Min(room, amount);
                work[i] += step;
                amount -= step;
                if (work[i] >= p.Total - 0.001f) { Finish(i); return; }
            }
        }

        static void Finish(int i)
        {
            work[i] = Projects[i].Total;
            done |= 1 << i;
            if (Active == i) Active = -1;
            Version++;
            GameManager.Instance?.ShowToast(Notice(i));
            Sfx.Researched();
        }

        static string Notice(int i) => "Research finished: " + Projects[i].Name;

        /// <summary>Checks and developers: everything found out at once.</summary>
        public static void FinishAll() { for (int i = 0; i < Projects.Length; i++) if (!Done(i)) Finish(i); }

        // ---- saving and friends --------------------------------------------------------------------------------------------

        public static void Load(SaveData d)
        {
            Clear();
            var s = d.research;
            if (s == null || s.work == null) return;
            for (int i = 0; i < Projects.Length && i < s.work.Length; i++)
            {
                work[i] = Mathf.Clamp(s.work[i], 0f, Projects[i].Total);
                loaded[i] = s.loaded != null && i < s.loaded.Length ? Mathf.Clamp(s.loaded[i], 0, Projects[i].Cartridges) : 0;
            }
            done = s.done & (1 << Projects.Length) - 1;
            Active = s.active - 1 >= 0 && s.active - 1 < Projects.Length && !Done(s.active - 1) ? s.active - 1 : -1;
        }

        public static void Store(SaveData d) =>
            d.research = new ResearchSave { active = Active + 1, done = done, work = (float[])work.Clone(), loaded = (int[])loaded.Clone() };

        public static void Clear()
        {
            Active = -1; done = 0;
            System.Array.Clear(work, 0, work.Length);
            System.Array.Clear(loaded, 0, loaded.Length);
            Version++;
        }

        public static void Write(BinaryWriter w)
        {
            w.Write((sbyte)Active); w.Write(done); w.Write((byte)Projects.Length);
            for (int i = 0; i < Projects.Length; i++) { w.Write(work[i]); w.Write((byte)loaded[i]); }
        }

        /// <summary>A joined friend hears from the host how far it is.</summary>
        public static void Hear(BinaryReader r)
        {
            int before = done;
            Active = r.ReadSByte(); done = r.ReadInt32();
            int n = r.ReadByte();
            for (int i = 0; i < n; i++)
            {
                float at = r.ReadSingle(); int used = r.ReadByte();
                if (i < Projects.Length) { work[i] = at; loaded[i] = used; }
            }
            Version++;
            for (int i = 0; i < Projects.Length; i++)
                if ((before >> i & 1) == 0 && Done(i)) { GameManager.Instance?.ShowToast(Notice(i)); Sfx.Researched(); }
        }
    }

    [System.Serializable]
    public class ResearchSave
    {
        public int active, done;   // active: the project + 1, 0 = none
        public float[] work;
        public int[] loaded;
    }
}
