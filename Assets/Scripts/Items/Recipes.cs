using System.Collections.Generic;

namespace Autonomia
{
    /// <summary>
    /// One crafting recipe. Shaped recipes use a pattern of up to 3 x 3 letters ('.' = empty) with a
    /// key from letter to item; the pattern may sit anywhere in the grid. Shapeless recipes just need
    /// the listed items in any slots. Recipes that fit in 2 x 2 can also be made in the inventory.
    /// </summary>
    public sealed class Recipe
    {
        public int Tier;
        public string[] Pattern;                 // shaped, or null
        public Dictionary<char, ushort> Key;      // shaped
        public ushort[] Ingredients;              // shapeless, or null
        public ushort Output;
        public int Count = 1;

        public int Width => Pattern == null ? 0 : Pattern[0].Length;
        public int Height => Pattern == null ? 0 : Pattern.Length;
        public bool FitsInInventory => Pattern == null ? Ingredients.Length <= 4 : Width <= 2 && Height <= 2;
    }

    public sealed class SmeltRecipe
    {
        public ushort Input, Output;
        public int Count = 1;
        public float Seconds = 10f;     // smelting time at full heat / full power
        public bool ElectricOnly;        // only the electric furnace gets hot enough
    }

    public static class Recipes
    {
        public static readonly List<Recipe> All = new List<Recipe>();
        public static readonly List<SmeltRecipe> Smelting = new List<SmeltRecipe>();

        static ushort I(ItemId id) => (ushort)id;
        static ushort B(BlockType b) => (ushort)b;

        static void Shaped(int tier, ushort output, int count, string[] pattern, params object[] key)
        {
            var k = new Dictionary<char, ushort>();
            for (int i = 0; i < key.Length; i += 2) k[(char)key[i]] = (ushort)key[i + 1];
            All.Add(new Recipe { Tier = tier, Pattern = pattern, Key = k, Output = output, Count = count });
        }

        static void Shapeless(int tier, ushort output, int count, params ushort[] items) =>
            All.Add(new Recipe { Tier = tier, Ingredients = items, Output = output, Count = count });

        static void Smelt(ushort input, ushort output, int count = 1, float seconds = 10f, bool electricOnly = false) =>
            Smelting.Add(new SmeltRecipe { Input = input, Output = output, Count = count, Seconds = seconds, ElectricOnly = electricOnly });

        static Recipes()
        {
            // ---- tier 0: by hand (2 x 2 in the inventory) ----
            Shapeless(0, B(BlockType.Planks), 4, B(BlockType.Log));
            Shapeless(0, B(BlockType.Planks), 4, B(BlockType.RubberLog));
            Shaped(0, I(ItemId.Stick), 4, new[] { "P", "P" }, 'P', B(BlockType.Planks));
            Shaped(0, I(ItemId.FlintAxe), 1, new[] { "FF", "FS" }, 'F', I(ItemId.Flint), 'S', I(ItemId.Stick));
            Shaped(0, B(BlockType.CraftingTable), 1, new[] { "PP", "FP" }, 'P', B(BlockType.Planks), 'F', I(ItemId.Flint));

            // ---- tier 0: at the crafting table (3 x 3) ----
            Shaped(0, B(BlockType.ClayKiln), 1, new[] { "CCC", "C.C", "CCC" }, 'C', B(BlockType.Clay));
            Shaped(0, I(ItemId.TreeTap), 1, new[] { ".S.", "PPP", "P.." }, 'S', I(ItemId.Stick), 'P', B(BlockType.Planks));
            Shaped(0, B(BlockType.Crate), 1, new[] { "PPP", "P.P", "PPP" }, 'P', B(BlockType.Planks));
            Shaped(0, I(ItemId.IronPickaxe), 1, new[] { "III", ".S.", ".S." }, 'I', I(ItemId.IronIngot), 'S', I(ItemId.Stick));
            Shaped(0, I(ItemId.IronAxe), 1, new[] { "II", "IS", ".S" }, 'I', I(ItemId.IronIngot), 'S', I(ItemId.Stick));

            // ---- tier 1: power ----
            Shaped(1, B(BlockType.CopperWire), 6, new[] { "CCC" }, 'C', I(ItemId.CopperIngot));
            Shapeless(1, B(BlockType.InsulatedCopperWire), 1, B(BlockType.CopperWire), I(ItemId.Rubber));
            Shaped(1, I(ItemId.CopperCoil), 1, new[] { "WWW", "WIW", "WWW" }, 'W', B(BlockType.CopperWire), 'I', I(ItemId.IronIngot));
            Shaped(1, I(ItemId.DenseCopperCoil), 1, new[] { "WCW", "CIC", "WCW" },
                'W', B(BlockType.CopperWire), 'C', I(ItemId.CopperCoil), 'I', I(ItemId.IronIngot));
            Shaped(1, B(BlockType.Generator), 1, new[] { "III", "IKI", "ICI" },
                'I', I(ItemId.IronIngot), 'K', B(BlockType.ClayKiln), 'C', I(ItemId.CopperCoil));
            Shaped(1, B(BlockType.ElectricFurnace), 1, new[] { "IWI", "IKI", "ICI" },
                'I', I(ItemId.IronIngot), 'C', I(ItemId.CopperIngot), 'K', B(BlockType.ClayKiln), 'W', B(BlockType.CopperWire));
            // Solar panels are meant to be a big project: glass, two circuits, a whole generator, and
            // silicon wafers that only a working electric furnace can make.
            Shaped(1, B(BlockType.SolarPanel), 1, new[] { "GGG", "EKE", "SSS" },
                'G', B(BlockType.Glass), 'E', I(ItemId.ElectronicCircuit), 'K', B(BlockType.Generator), 'S', I(ItemId.SiliconWafer));
            Shaped(1, I(ItemId.TinWire), 6, new[] { "TTT" }, 'T', I(ItemId.TinIngot));
            Shaped(1, I(ItemId.ElectronicCircuit), 1, new[] { "WWW", "TIT", "WWW" },
                'W', B(BlockType.InsulatedCopperWire), 'T', I(ItemId.TinWire), 'I', I(ItemId.IronIngot));
            Shaped(1, I(ItemId.TinWireCoil), 1, new[] { "WWW", "WCW", "WWW" }, 'W', I(ItemId.TinWire), 'C', I(ItemId.CopperIngot));
            Shaped(1, I(ItemId.BatteryCell), 1, new[] { ".I.", "TKT", "TKT" },
                'I', B(BlockType.InsulatedCopperWire), 'T', I(ItemId.TinIngot), 'K', I(ItemId.TinWireCoil));
            Shaped(1, B(BlockType.BatteryBox), 1, new[] { "PIP", "BBB", "PPP" },
                'P', B(BlockType.Planks), 'I', B(BlockType.InsulatedCopperWire), 'B', I(ItemId.BatteryCell));

            // ---- smelting (clay kiln and electric furnace) ----
            Smelt(B(BlockType.Log), I(ItemId.Charcoal));
            Smelt(B(BlockType.RubberLog), I(ItemId.Charcoal));
            Smelt(I(ItemId.IronPebble), I(ItemId.IronIngot));
            Smelt(I(ItemId.IronOreChunk), I(ItemId.IronIngot));
            Smelt(I(ItemId.CopperOreChunk), I(ItemId.CopperIngot));
            Smelt(I(ItemId.TinOreChunk), I(ItemId.TinIngot));
            Smelt(I(ItemId.RawChicken), I(ItemId.CookedChicken));
            Smelt(B(BlockType.Sand), B(BlockType.Glass));
            Smelt(I(ItemId.RawRubber), I(ItemId.Rubber));
            Smelt(B(BlockType.Glass), I(ItemId.SiliconWafer), 1, 20f, electricOnly: true);
        }

        public static SmeltRecipe SmeltFor(ushort input)
        {
            foreach (var r in Smelting) if (r.Input == input) return r;
            return null;
        }

        /// <summary>The recipe made by this grid (size x size, row by row), or null.</summary>
        public static Recipe Match(ItemStack[] grid, int size)
        {
            foreach (var r in All)
            {
                if (size == 2 && !r.FitsInInventory) continue;
                if (r.Pattern != null ? MatchShaped(r, grid, size) : MatchShapeless(r, grid)) return r;
            }
            return null;
        }

        static bool MatchShaped(Recipe r, ItemStack[] grid, int size)
        {
            for (int oy = 0; oy + r.Height <= size; oy++)
            {
                for (int ox = 0; ox + r.Width <= size; ox++)
                {
                    bool ok = true;
                    for (int y = 0; y < size && ok; y++)
                    {
                        for (int x = 0; x < size && ok; x++)
                        {
                            var st = grid[y * size + x];
                            int px = x - ox, py = y - oy;
                            char ch = px >= 0 && py >= 0 && px < r.Width && py < r.Height ? r.Pattern[py][px] : '.';
                            if (ch == '.') ok = st.IsEmpty;
                            else ok = !st.IsEmpty && st.id == r.Key[ch];
                        }
                    }
                    if (ok) return true;
                }
            }
            return false;
        }

        static bool MatchShapeless(Recipe r, ItemStack[] grid)
        {
            var need = new List<ushort>(r.Ingredients);
            foreach (var st in grid)
            {
                if (st.IsEmpty) continue;
                int i = need.IndexOf(st.id);
                if (i < 0) return false;
                need.RemoveAt(i);
            }
            return need.Count == 0;
        }
    }
}
