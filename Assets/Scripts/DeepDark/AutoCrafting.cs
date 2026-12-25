using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Automatic crafting tables (Oliver, 25 Dec 2026): 3 x 3 in tier 2, 4 x 4 in tier 3, 5 x 5 on the moon. Lay out a recipe and press
    /// Start (or click it in the item panel): from then on every slot keeps its own item, pipes bring more of them, and with power the
    /// table makes it over and over into the slot at the end, from where pipes take it. Clear lets go of the recipe.
    /// The recipe is BlockEntity.Filter, one item id for each slot. Times and watts: DeepSettings.AutoSeconds and AutoW.
    /// </summary>
    public sealed partial class Machines
    {
        /// <summary>Pipes fill a slot up to this many, so one ingredient cannot take all the room.</summary>
        public const int AutoFill = 16;

        /// <summary>The recipe an automatic table is set to, or null.</summary>
        public static Recipe AutoRecipe(BlockEntity e)
        {
            int size = DeepItems.AutoSize(e.Type);
            if (size == 0 || e.Filter == null || e.Filter.Length != size * size) { e.Recipe = null; e.RecipeFor = null; return null; }
            if (e.RecipeFor == e.Filter) return e.Recipe;
            var grid = new ItemStack[size * size];
            for (int i = 0; i < grid.Length; i++) if (e.Filter[i] > 0) grid[i] = ItemStack.Of((ushort)e.Filter[i], 1);
            e.Recipe = Recipes.Match(grid, size);
            e.RecipeFor = e.Filter;
            return e.Recipe;
        }

        /// <summary>Does this saved or sent setting belong to this block? Sorting pipes have six sides, automatic tables one id for each slot.</summary>
        static bool GoodFilter(BlockType t, int[] filter)
        {
            if (filter == null) return false;
            int size = DeepItems.AutoSize(t);
            return filter.Length == (size > 0 ? size * size : 6 * FilterSlots);
        }

        public static float AutoSeconds(BlockType t) => DeepSettings.AutoSeconds[DeepItems.AutoSize(t) - 3];

        /// <summary>Everything is there, there is room for what it makes, and nothing about it has to be researched first.</summary>
        public static bool CanAutoCraft(BlockEntity e)
        {
            var r = AutoRecipe(e);
            if (r == null || !Research.Allows(r.Output)) return false;
            for (int i = 0; i < e.Filter.Length; i++)
                if (e.Filter[i] > 0 && (e.Slots[i].id != e.Filter[i] || e.Slots[i].count <= 0)) return false;
            var made = e.Slots[e.Slots.Length - 1];
            return made.IsEmpty || made.id == r.Output && made.count + r.Count <= ItemInfo.MaxStackOf(r.Output);
        }

        static void RunAutoTable(BlockEntity e, float dt)
        {
            e.Progress += dt;
            if (e.Progress < AutoSeconds(e.Type)) return;
            e.Progress = 0f;
            int size = DeepItems.AutoSize(e.Type), last = e.Slots.Length - 1;
            var grid = new ItemStack[size * size];
            System.Array.Copy(e.Slots, grid, grid.Length);
            if (!Recipes.TryCraft(grid, size, ref e.Slots[last])) return;
            System.Array.Copy(grid, e.Slots, grid.Length);
            AddBounty(e, ref e.Slots[last], e.Recipe != null ? e.Recipe.Count : 1);
            Sfx.MachineComplete(e.Pos);
        }

        /// <summary>The slot a pipe puts this in: of those that need it, the emptiest. -1: none.</summary>
        internal static int AutoInput(BlockEntity e, ItemStack item)
        {
            if (AutoRecipe(e) == null) return -1;
            int best = -1, least = int.MaxValue;
            for (int i = 0; i < e.Filter.Length; i++)
            {
                if (e.Filter[i] != item.id || e.Slots[i].count > 0 && e.Slots[i].wear != item.wear) continue;
                if (e.Slots[i].count >= Mathf.Min(AutoFill, ItemInfo.MaxStackOf(item.id)) || e.Slots[i].count >= least) continue;
                best = i; least = e.Slots[i].count;
            }
            return best;
        }

        internal static int AutoRoom(BlockEntity e, ItemStack item)
        {
            if (AutoRecipe(e) == null) return 0;
            int room = 0, most = Mathf.Min(AutoFill, ItemInfo.MaxStackOf(item.id));
            for (int i = 0; i < e.Filter.Length; i++)
                if (e.Filter[i] == item.id && (e.Slots[i].count <= 0 || e.Slots[i].wear == item.wear)) room += Mathf.Max(0, most - e.Slots[i].count);
            return room;
        }

        /// <summary>
        /// Sets the table to make this recipe over and over. What lies in it and does not belong goes back to the bag, or to the ground beside it.
        /// Without a recipe it takes what is laid out. False if that makes nothing.
        /// </summary>
        public static bool AutoStart(BlockEntity e, Recipe recipe, Inventory bag)
        {
            int size = DeepItems.AutoSize(e.Type);
            if (size == 0) return false;
            var filter = new int[size * size];
            if (recipe == null)
            {
                for (int i = 0; i < filter.Length; i++) filter[i] = e.Slots[i].IsEmpty ? 0 : e.Slots[i].id;
            }
            else
            {
                if (recipe.Pattern != null && (recipe.Width > size || recipe.Height > size) || recipe.Pattern == null && recipe.Ingredients.Length > filter.Length) return false;
                for (int i = 0; i < filter.Length; i++) filter[i] = Recipes.Ingredient(recipe, i, size);
            }
            var was = e.Filter;
            e.Filter = filter;
            if (AutoRecipe(e) == null) { e.Filter = was; return false; }
            e.Progress = 0f;
            for (int i = 0; i < e.Slots.Length; i++)
            {
                bool output = i == filter.Length;
                if (e.Slots[i].IsEmpty || (output ? e.Slots[i].id == e.Recipe.Output : e.Slots[i].id == filter[i])) continue;
                var out_ = e.Slots[i];
                e.Slots[i] = default;
                out_.count = bag.Add(out_);
                if (out_.count > 0) DroppedItems.Spawn(out_, e.Pos + new Vector3(0.5f, 1.2f, 0.5f));
            }
            return true;
        }

        public static void AutoClear(BlockEntity e) { e.Filter = null; e.Recipe = null; e.RecipeFor = null; e.Progress = 0f; }

        // ---- research: the table and the racks on one power network --------------------------------------------------------------

        /// <summary>Calculations a second the processors in a rack do, and the watts they take.</summary>
        public static float RackWork(BlockEntity rack, out float watts)
        {
            float work = 0f; watts = 0f;
            foreach (var s in rack.Slots)
            {
                if (s.count <= 0) continue;
                if (s.id == (ushort)ItemId.ProcessorBlade) { work += DeepSettings.BladeWork; watts += DeepSettings.BladeW; }
                else if (s.id == (ushort)ItemId.SilverProcessor) { work += DeepSettings.SilverWork; watts += DeepSettings.SilverW; }
            }
            return work;
        }

        readonly List<BlockEntity> gridTables = new List<BlockEntity>(), gridRacks = new List<BlockEntity>(), gridAutos = new List<BlockEntity>();
        float researchTold;

        /// <summary>What the research on this network asks for: nothing without a project and a cartridge.</summary>
        float ResearchDemand()
        {
            float demand = 0f;
            bool on = false;
            foreach (var t in gridTables)
            {
                t.Running = Research.Wants(t.Slots);
                if (!t.Running) continue;
                on = true;
                demand += t.PowerWantW = DeepSettings.TableW;
            }
            foreach (var r in gridRacks)
            {
                r.Running = false;
                if (!on || RackWork(r, out float w) <= 0f) continue;
                r.Running = true;
                demand += r.PowerWantW = w;
            }
            return demand;
        }

        void RunResearch(float dt, float share)
        {
            float work = 0f;
            BlockEntity table = null;
            foreach (var t in gridTables) { if (t.Running) { table ??= t; work += DeepSettings.TableWork; } t.PowerW = t.PowerWantW * share; t.Running &= share > 0f; }
            foreach (var r in gridRacks) { if (r.Running) work += RackWork(r, out _); r.PowerW = r.PowerWantW * share; r.Running &= share > 0f; }
            if (table == null || share <= 0f) return;
            int before = Research.Version;
            foreach (var t in gridTables)   // the first table with a cartridge feeds it; when that one is empty the next does
                if (Research.Wants(t.Slots)) { Research.Work(work * share * dt, t.Slots); break; }
            researchTold -= dt;
            if (NetServer.Instance == null || Research.Version == before && researchTold > 0f) return;
            researchTold = 1f;
            NetServer.Instance.SendResearch();
        }

        /// <summary>Calculations a second the table's network does at full power, and the racks it found (for the panel; 0 on a friend's game until the host tells).</summary>
        public float ResearchSpeed(BlockEntity table, out int racks)
        {
            racks = 0;
            float work = DeepSettings.TableWork;
            if (table.Net == null) return work;
            foreach (var m in table.Net.Members) if (m.Type == BlockType.ServerRack && RackWork(m, out _) is float w && w > 0f) { work += w; racks++; }
            return work;
        }
    }
}
