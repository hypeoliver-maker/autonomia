using System.Collections.Generic;

namespace Autonomia
{
    /// <summary>
    /// One crafting recipe. Shaped recipes use a pattern of up to 4 x 4 letters ('.' = empty) with a
    /// key from letter to item; the pattern may sit anywhere in the grid. Shapeless recipes just need
    /// the listed items in any slots. Recipes that fit in 2 x 2 can also be made in the inventory, and a pattern
    /// 4 wide or 4 high needs the 4 x 4 crafting table (Match only fits a pattern in a grid at least as big).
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
        public float Heat = 1f;          // heat units one smelt costs. A coal gives 10, so one coal smelts 10 iron (see ItemInfo.HeatUnits)
    }

    public static class Recipes
    {
        public static readonly List<Recipe> All = new List<Recipe>();
        public static readonly List<SmeltRecipe> Smelting = new List<SmeltRecipe>();

        static ushort I(ItemId id) => (ushort)id;
        static ushort B(BlockType b) => (ushort)b;

        /// <summary>One tier of armor from one material: helmet (5), chestplate (8) and greaves (7), the usual shapes.</summary>
        static void ArmorSet(int recipeTier, int armorTier, ushort material)
        {
            Shaped(recipeTier, I(Armor.Piece(armorTier, EquipSlot.Head)), 1, new[] { "MMM", "M.M" }, 'M', material);
            Shaped(recipeTier, I(Armor.Piece(armorTier, EquipSlot.Torso)), 1, new[] { "M.M", "MMM", "MMM" }, 'M', material);
            Shaped(recipeTier, I(Armor.Piece(armorTier, EquipSlot.Legs)), 1, new[] { "MMM", "M.M", "M.M" }, 'M', material);
        }

        static void Shaped(int tier, ushort output, int count, string[] pattern, params object[] key)
        {
            var k = new Dictionary<char, ushort>();
            for (int i = 0; i < key.Length; i += 2) k[(char)key[i]] = (ushort)key[i + 1];
            All.Add(new Recipe { Tier = tier, Pattern = pattern, Key = k, Output = output, Count = count });
        }

        internal static void AddShaped(int tier, ushort output, int count, string[] pattern, params object[] key) => Shaped(tier, output, count, pattern, key);
        internal static void AddShapeless(int tier, ushort output, int count, params ushort[] items) => Shapeless(tier, output, count, items);
        internal static void AddSmelt(ushort input, ushort output, int count, float heat) => Smelt(input, output, count, 10f, false, heat);

        static void Shapeless(int tier, ushort output, int count, params ushort[] items) =>
            All.Add(new Recipe { Tier = tier, Ingredients = items, Output = output, Count = count });

        static void Smelt(ushort input, ushort output, int count = 1, float seconds = 10f, bool electricOnly = false, float heat = 1f) =>
            Smelting.Add(new SmeltRecipe { Input = input, Output = output, Count = count, Seconds = seconds, ElectricOnly = electricOnly, Heat = heat });

        static Recipes()
        {
            // ---- tier 0: by hand (2 x 2 in the inventory) ----
            // The start: flint and sticks from the ground (and sticks from leaves) make a flint axe for the logs.
            // Flint tools: a knife head is two flint knapped together, or one flint worked with a flint knife.
            // The knife (cuts sticks) and the saw (cuts planks) stay in the grid and wear a little each craft.
            Shaped(0, I(ItemId.FlintAxe), 1, new[] { "FF", "FS" }, 'F', I(ItemId.Flint), 'S', I(ItemId.Stick));
            Shapeless(0, I(ItemId.FlintKnifeHead), 1, I(ItemId.Flint), I(ItemId.Flint));
            // Cooking (Items/Meals.cs): four things at most, so it all fits in the grid of your own inventory.
            Shapeless(0, I(ItemId.Dough), 1, I(ItemId.Wheat), I(ItemId.Wheat), I(ItemId.Wheat));
            Shapeless(0, I(ItemId.GardenSalad), 1, I(ItemId.Kale), I(ItemId.Onion), I(ItemId.Beetroot));
            Shapeless(0, I(ItemId.ChickenSoup), 1, I(ItemId.CookedChicken), I(ItemId.Onion), I(ItemId.Beetroot));
            Shapeless(0, I(ItemId.FishAndGreens), 1, I(ItemId.CookedFish), I(ItemId.Kale), I(ItemId.Beetroot));
            Shapeless(0, I(ItemId.HeartyStew), 1, I(ItemId.CookedMeat), I(ItemId.CookedMeat), I(ItemId.Beans), I(ItemId.Onion));
            Shapeless(0, I(ItemId.HunterSandwich), 1, I(ItemId.Bread), I(ItemId.CookedMeat), I(ItemId.Kale));
            Shapeless(0, I(ItemId.FlintKnifeHead), 1, I(ItemId.FlintKnife), I(ItemId.Flint));
            Shaped(0, I(ItemId.FlintKnife), 1, new[] { "K", "S" }, 'K', I(ItemId.FlintKnifeHead), 'S', I(ItemId.Stick));
            Shaped(0, I(ItemId.FlintSaw), 1, new[] { "KK", "S." }, 'K', I(ItemId.FlintKnifeHead), 'S', I(ItemId.Stick));
            Shapeless(0, B(BlockType.Planks), 4, I(ItemId.FlintSaw), B(BlockType.Log));
            foreach (var saw in new[] { ItemId.IronSaw, ItemId.RubySaw, ItemId.SapphireSaw })   // a better saw wastes less wood
            {
                Shapeless(0, B(BlockType.Planks), HomeBlocks.PlanksPerLog(I(saw)), I(saw), B(BlockType.Log));
                Shapeless(0, HomeBlocks.PlanksOf(1), HomeBlocks.PlanksPerLog(I(saw)), I(saw), B(BlockType.PineLog));
                Shapeless(0, HomeBlocks.PlanksOf(2), HomeBlocks.PlanksPerLog(I(saw)), I(saw), B(BlockType.RubberLog));
            }
            Shapeless(0, I(ItemId.Stick), 2, I(ItemId.FlintKnife), B(BlockType.Planks));
            Shaped(0, B(BlockType.CraftingTable), 1, new[] { "PP", "XP" }, 'P', B(BlockType.Planks), 'X', I(ItemId.FlintSaw));

            // Half blocks: one block cut in two, and two halves back into the block (they also join when you put one on the other).
            foreach (var (tier, whole) in new[] { (0, BlockType.Dirt), (1, BlockType.SoftStone), (2, BlockType.Stone), (3, BlockType.HardStone) })
            {
                Shapeless(tier, B(HalfBlocks.HalfOf(whole)), 2, B(whole));
                Shapeless(tier, B(whole), 1, B(HalfBlocks.HalfOf(whole)), B(HalfBlocks.HalfOf(whole)));
            }

            // Light: torches burn out (15 minutes), lanterns last much longer (see Lighting/LightSystem.cs).
            Shaped(0, B(BlockType.Torch), 4, new[] { "C", "S" }, 'C', I(ItemId.Charcoal), 'S', I(ItemId.Stick));
            Shaped(0, B(BlockType.Torch), 4, new[] { "C", "S" }, 'C', I(ItemId.Coal), 'S', I(ItemId.Stick));

            // ---- tier 0: at the crafting table (3 x 3) ----
            Shaped(1, B(BlockType.Lantern), 1, new[] { "III", "GTG", ".I." }, 'I', I(ItemId.IronIngot), 'G', B(BlockType.Glass), 'T', B(BlockType.Torch));
            Shaped(1, I(ItemId.LanternHelmet), 1, new[] { "III", "ILI" }, 'I', I(ItemId.IronIngot), 'L', B(BlockType.Lantern));
            Shaped(0, B(BlockType.ClayKiln), 1, new[] { "CCC", "C.C", "CCC" }, 'C', B(BlockType.Clay));
            // The tree tap needs iron (spout and blade), so it is a tier 1 item, not a tier 0 one.
            Shaped(1, I(ItemId.TreeTap), 1, new[] { ".S.", "III", "P.." }, 'S', I(ItemId.Stick), 'I', I(ItemId.IronIngot), 'P', B(BlockType.Planks));
            Shaped(0, B(BlockType.Crate), 1, new[] { "PPP", "PXP", "PPP" }, 'P', B(BlockType.Planks), 'X', I(ItemId.FlintSaw));
            // Wooden building pieces, all cut with the flint saw (X).
            Shaped(0, I(ItemId.IronPickaxe), 1, new[] { "III", ".S.", ".S." }, 'I', I(ItemId.IronIngot), 'S', I(ItemId.Stick));
            Shaped(0, I(ItemId.IronSword), 1, new[] { "I", "I", "S" }, 'I', I(ItemId.IronIngot), 'S', I(ItemId.Stick));
            Shaped(0, I(ItemId.IronAxe), 1, new[] { "II", "IS", ".S" }, 'I', I(ItemId.IronIngot), 'S', I(ItemId.Stick));
            // Ruby tools: like iron, a little faster (Mining.RubyPickSpeed), from the gems in ruby ore.
            Shaped(0, I(ItemId.RubyPickaxe), 1, new[] { "RRR", ".S.", ".S." }, 'R', I(ItemId.Ruby), 'S', I(ItemId.Stick));
            Shaped(0, I(ItemId.RubySword), 1, new[] { "R", "R", "S" }, 'R', I(ItemId.Ruby), 'S', I(ItemId.Stick));
            Shaped(0, I(ItemId.RubyAxe), 1, new[] { "RR", "RS", ".S" }, 'R', I(ItemId.Ruby), 'S', I(ItemId.Stick));

            // Block items have no inventory. The only filled crates are placed block entities.
            foreach (var tier in Crates.Upgrades)
            {
                int level = tier.Result == BlockType.TitaniumCrate ? 3 : tier.Result == BlockType.GoldCrate ? 2 : 1;
                Shaped(level, B(tier.Result), 1, new[] { "PPP", "PCP", "PPP" }, 'P', I(tier.Plate), 'C', B(tier.From));
                Shaped(level, I(tier.Kit), 1, new[] { "PPP", "P.P", "PPP" }, 'P', I(tier.Plate));
            }

            // ---- tier 1: metalworking ----
            Shaped(1, I(ItemId.Hammer), 1, new[] { "III", "ISI", ".S." }, 'I', I(ItemId.IronIngot), 'S', I(ItemId.Stick));
            Shaped(1, I(ItemId.Chisel), 1, new[] { "P", "S" }, 'P', I(ItemId.IronPlate), 'S', I(ItemId.Stick));
            Shaped(1, B(BlockType.Anvil), 1, new[] { "III", ".I.", "III" }, 'I', I(ItemId.IronIngot));
            Shaped(1, I(ItemId.MachineCasing), 1, new[] { "PPP", "PSP", "PPP" }, 'P', I(ItemId.IronPlate), 'S', I(ItemId.Stick));

            // Gears are a chain (Oliver, 22 Dec 2026): each is made by fitting the next metal round the one before.
            Shaped(0, I(ItemId.WoodenGear), 1, new[] { ".S.", "S.S", ".S." }, 'S', I(ItemId.Stick));
            Shaped(1, I(ItemId.IronGear), 2, new[] { ".I.", "IWI", ".I." }, 'I', I(ItemId.IronIngot), 'W', I(ItemId.WoodenGear));
            Shaped(1, I(ItemId.BronzeGear), 1, new[] { ".B.", "BGB", ".B." }, 'B', I(ItemId.BronzeIngot), 'G', I(ItemId.IronGear));
            Shaped(2, I(ItemId.GoldGear), 1, new[] { ".G.", "GBG", ".G." }, 'G', I(ItemId.GoldIngot), 'B', I(ItemId.BronzeGear));
            Shaped(3, I(ItemId.SapphireGear), 1, new[] { ".S.", "SGS", ".S." }, 'S', I(ItemId.Sapphire), 'G', I(ItemId.GoldGear));
            Shaped(1, I(ItemId.AdvancedCircuit), 1, new[] { "TWT", ".E.", "TDT" },
                'T', I(ItemId.TinIngot), 'W', B(BlockType.CopperWire), 'E', I(ItemId.ElectronicCircuit), 'D', I(ItemId.DenseCopperCoil));
            Shaped(1, I(ItemId.BasicDrill), 1, new[] { ".P.", "GEG", ".B." },
                'P', I(ItemId.IronPickaxe), 'G', I(ItemId.IronGear), 'E', I(ItemId.ElectronicCircuit), 'B', I(ItemId.BatteryCell));
            Shaped(1, I(ItemId.IndustrialDrill), 1, new[] { "CCC", ".D.", ".A." },
                'C', I(ItemId.Cobaltine), 'D', I(ItemId.BasicDrill), 'A', I(ItemId.AdvancedCircuit));

            // ---- tier 3 (Tier3/, numbers in Tier3/Tier3Settings.cs) ----
            // The Voltite drill is built from Voltite the way the industrial drill is built from cobaltine: 3 Voltite on top.
            // PLACEHOLDER (only the Voltite is decided): the industrial drill in the middle and an industrial electronic circuit below.
            Shaped(3, I(ItemId.VoltiteDrill), 1, new[] { "VVV", ".D.", ".E." },
                'V', I(ItemId.Voltite), 'D', I(ItemId.IndustrialDrill), 'E', I(ItemId.IndustrialCircuit));
            // PLACEHOLDER (only "oil and a casing" is decided): gasoline (the refinery makes it from pumped oil) on a machine casing
            // makes 2 charges, so the tier 2 pump and refinery feed tier 3.
            Shaped(3, I(ItemId.ExplosiveCharge), Tier3Settings.ChargesPerCraft, new[] { "G", "C" },
                'G', I(ItemId.Gasoline), 'C', I(ItemId.MachineCasing));

            // ---- tier 3 machines (Oliver, 24 Dec 2026; numbers in Tier3/Titanium.cs, the recipes are mine and easy to change) ----
            // Parts. A machine takes about 14 titanium besides its own tier 2 machine: two veins, or one once you have the macerator.
            Shaped(3, B(BlockType.TitaniumCable), TitaniumSettings.CableMade, new[] { "TTT", "RRR" }, 'T', I(ItemId.TitaniumIngot), 'R', I(ItemId.Rubber));
            Shaped(3, I(ItemId.TitaniumCoil), 1, new[] { "T", "C", "T" }, 'T', I(ItemId.TitaniumPlate), 'C', I(ItemId.GoldCoil));
            Shaped(3, I(ItemId.TitaniumCasing), 1, new[] { ".T.", "TCT", ".T." }, 'T', I(ItemId.TitaniumPlate), 'C', I(ItemId.CarbonSupportCasing));
            Shaped(3, I(ItemId.TitaniumBatteryCell), 1, new[] { "T", "V", "N" }, 'T', I(ItemId.TitaniumPlate), 'V', I(ItemId.Voltite), 'N', I(ItemId.NickelBatteryCell));
            Shaped(3, I(ItemId.TitaniumCircuit), 1, new[] { "WWW", "CIC", "WWW" },
                'W', B(BlockType.TitaniumCable), 'C', I(ItemId.TitaniumCoil), 'I', I(ItemId.AdvancedIndustrialCircuit));
            Shaped(3, I(ItemId.DiamondCircuit), 1, new[] { ".D.", "DID", ".D." }, 'D', I(ItemId.Diamond), 'I', I(ItemId.TitaniumCircuit));
            // Machines: the tier 2 one in the middle, titanium plates in the corners, a circuit above, a titanium casing below, and what makes it special beside it.
            void Titan(BlockType made, BlockType from, ItemId circuit, ushort beside) => Shaped(3, B(made), 1, new[] { "PEP", "SXS", "PCP" },
                'P', I(ItemId.TitaniumPlate), 'E', I(circuit), 'S', beside, 'X', B(from), 'C', I(ItemId.TitaniumCasing));
            Titan(BlockType.TitaniumFurnace, BlockType.IndustrialElectricFurnace, ItemId.TitaniumCircuit, I(ItemId.TitaniumCoil));
            Titan(BlockType.TitaniumMacerator, BlockType.IndustrialMacerator, ItemId.TitaniumCircuit, I(ItemId.Diamond));
            Titan(BlockType.TitaniumSmasher, BlockType.IngotSmasher, ItemId.TitaniumCircuit, I(ItemId.Motor));
            Titan(BlockType.TitaniumGenerator, BlockType.GasolineGenerator, ItemId.DiamondCircuit, I(ItemId.Motor));
            // Uranium (Oliver, 25 Dec 2026): three ingots make a fuel rod, and the reactor is the titanium turbine with a core in it.
            Shaped(3, I(ItemId.UraniumRod), 1, new[] { ".P.", "UUU", ".P." }, 'P', I(ItemId.TitaniumPlate), 'U', I(ItemId.UraniumIngot));
            Titan(BlockType.UraniumReactor, BlockType.TitaniumGenerator, ItemId.DiamondCircuit, I(ItemId.UraniumIngot));
            Titan(BlockType.TitaniumRefinery, BlockType.Refinery, ItemId.TitaniumCircuit, B(BlockType.FluidTank));
            Titan(BlockType.TitaniumExtractor, BlockType.RubberExtractor, ItemId.TitaniumCircuit, B(BlockType.FluidTank));
            Titan(BlockType.TitaniumBatteryBox, BlockType.AdvancedIndustrialBatteryBox, ItemId.TitaniumCircuit, I(ItemId.TitaniumBatteryCell));
            Shaped(3, B(BlockType.TitaniumSolarPanel), 1, new[] { "WDW", "SCS", "PEP" },   // two panels: TitaniumSettings.SolarPanels
                'W', I(ItemId.SiliconWafer), 'D', I(ItemId.Diamond), 'S', B(BlockType.AdvancedIndustrialSolarPanel), 'C', I(ItemId.TitaniumCasing),
                'P', I(ItemId.TitaniumPlate), 'E', I(ItemId.DiamondCircuit));
            Shaped(3, B(BlockType.TitaniumChargingTable), 1, new[] { "C.C", "CXC", "PPP" },
                'C', I(ItemId.TitaniumCoil), 'X', B(BlockType.TitaniumBatteryBox), 'P', I(ItemId.TitaniumPlate));
            // Diamond tools: the drill is built from the Voltite drill (and keeps its charge).
            Shaped(3, I(ItemId.DiamondDrill), 1, new[] { "DDD", ".V.", ".E." }, 'D', I(ItemId.Diamond), 'V', I(ItemId.VoltiteDrill), 'E', I(ItemId.TitaniumCircuit));
            Shaped(3, I(ItemId.DiamondSword), 1, new[] { "D", "D", "S" }, 'D', I(ItemId.Diamond), 'S', I(ItemId.Stick));

            // Pipes (Machines/ItemTransport.cs, FluidTransport.cs): cheap, so long runs are easy to build.
            Shaped(1, B(BlockType.TransportPipe), 4, new[] { "IGI" }, 'I', I(ItemId.IronIngot), 'G', B(BlockType.Glass));
            // Waterproof pipe (the block is FluidPipe): an item pipe sealed with cactus substance from the desert. Only these carry liquids.
            Shapeless(1, B(BlockType.FluidPipe), 1, B(BlockType.TransportPipe), I(ItemId.CactusSubstance));
            // The tier 2 pipes (Pipes update, Machines/PipeKinds.cs), after the pipes of BuildCraft.
            Shapeless(2, B(BlockType.ValvePipe), 1, B(BlockType.TransportPipe), I(ItemId.IronPlate), I(ItemId.IronGear));   // one way, like the iron pipe
            Shapeless(2, B(BlockType.SortingPipe), 1, B(BlockType.TransportPipe), I(ItemId.Sapphire), I(ItemId.ElectronicCircuit));   // a filter a side, like the diamond pipe
            Shapeless(2, B(BlockType.GoldPipe), 1, B(BlockType.TransportPipe), I(ItemId.GoldIngot));   // fast, like the gold pipe
            // The quantum component (found in crashed ships) and two glass on each side make two teleport pipes: two with the same number are joined.
            Shaped(2, B(BlockType.TeleportPipe), 2, new[] { "GQG", "GTG" }, 'G', B(BlockType.Glass), 'Q', I(ItemId.QuantumCircuit), 'T', B(BlockType.TransportPipe));
            Shaped(2, B(BlockType.TeleportCable), 2, new[] { "GQG", "GWG" }, 'G', B(BlockType.Glass), 'Q', I(ItemId.QuantumCircuit), 'W', B(BlockType.GoldCable));
            Shaped(1, B(BlockType.FluidTank), 1, new[] { "PGP", "G.G", "PGP" }, 'P', I(ItemId.IronPlate), 'G', B(BlockType.Glass));

            Shaped(2, B(BlockType.Quarry), 1, new[] { "PAP", "MDM", "GBG" },
                'P', I(ItemId.BauxitePlate), 'A', I(ItemId.IndustrialCircuit), 'M', I(ItemId.Motor),
                'D', I(ItemId.IndustrialDrill), 'G', I(ItemId.BronzeGear), 'B', I(ItemId.NickelBatteryCell));
            // The advanced quarry: a quarry between gold gears, sapphire gears above, the drill one tier over what it mines below.
            Shaped(3, B(BlockType.AdvancedQuarry), 1, new[] { "SAS", "GQG", "CDC" },
                'S', I(ItemId.SapphireGear), 'A', I(ItemId.AdvancedIndustrialCircuit), 'G', I(ItemId.GoldGear),
                'Q', B(BlockType.Quarry), 'C', I(ItemId.CarbonSupportCasing), 'D', I(ItemId.VoltiteDrill));

            // ---- tier 1.5: wind power (Machines/Windmill.cs): refined iron and bronze ----
            Shaped(1, B(BlockType.Windmill), 1, new[] { "PGP", "PKP", "PCP" },
                'P', I(ItemId.RefinedIronPlate), 'G', I(ItemId.BronzeGear), 'K', I(ItemId.BronzeCasing), 'C', I(ItemId.CopperCoil));
            Shaped(1, I(ItemId.WindTurbine), 1, new[] { ".P.", ".G.", "P.P" }, 'P', I(ItemId.BronzePlate), 'G', I(ItemId.IronGear));
            // Charging tables (Machines/ChargingTable.cs): the battery box of the same tier, 4 coils and 3 plates of the tier.
            Shaped(1, B(BlockType.ChargingTable), 1, new[] { "C.C", "CXC", "PPP" },
                'C', I(ItemId.CopperCoil), 'X', B(BlockType.BatteryBox), 'P', I(ItemId.BronzePlate));
            Shaped(2, B(BlockType.IndustrialChargingTable), 1, new[] { "C.C", "CXC", "PPP" },
                'C', I(ItemId.NickelWireCoil), 'X', B(BlockType.IndustrialBatteryBox), 'P', I(ItemId.BauxitePlate));
            Shaped(2, B(BlockType.AdvancedChargingTable), 1, new[] { "C.C", "CXC", "PPP" },
                'C', I(ItemId.GoldCoil), 'X', B(BlockType.AdvancedIndustrialBatteryBox), 'P', I(ItemId.GoldPlate));

            // Pumps: 2 gears, a circuit, a machine casing and 2 iron plates. The fluid pump is tier 2 (Oliver: desert surface
            // oil must not give oil early): it takes an advanced circuit (like the quarry) and a waterproof pipe.
            Shaped(1, B(BlockType.ItemPump), 1, new[] { "PEP", "GMG" },
                'P', I(ItemId.IronPlate), 'E', I(ItemId.ElectronicCircuit), 'G', I(ItemId.IronGear), 'M', I(ItemId.MachineCasing));
            Shaped(2, B(BlockType.FluidPump), 1, new[] { "PAP", "PMP", ".F." },
                'P', I(ItemId.BauxitePlate), 'A', I(ItemId.IndustrialCircuit), 'M', I(ItemId.Motor), 'F', B(BlockType.FluidPipe));

            // ---- automatic rubber (Machines/RubberLine.cs, numbers in Machines/RubberSettings.cs) ----
            // PLACEHOLDER (not decided yet): the tree tap in a frame of plates and gears, on a waterproof pipe.
            Shaped(1, B(BlockType.AutoTreeTap), 1, new[] { "PGP", "PTP", ".F." },
                'P', I(ItemId.IronPlate), 'G', I(ItemId.IronGear), 'T', I(ItemId.TreeTap), 'F', B(BlockType.FluidPipe));
            // PLACEHOLDER (not decided yet): the rubber extractor, a tank over a casing with gears and a circuit.
            Shaped(1, B(BlockType.RubberExtractor), 1, new[] { "PTP", "GMG", "FEF" },
                'P', I(ItemId.IronPlate), 'T', B(BlockType.FluidTank), 'G', I(ItemId.IronGear), 'M', I(ItemId.MachineCasing),
                'F', B(BlockType.FluidPipe), 'E', I(ItemId.ElectronicCircuit));

            // ---- tier 2: oil (Machines/GroundPump.cs, numbers in Items/Tier2Settings.cs) ----
            // Beacon (Oliver): glass on top, a ruby in the middle, a torch at the bottom. Marks an oil lake with a red line.
            Shaped(1, B(BlockType.Beacon), 1, new[] { "G", "R", "T" }, 'G', B(BlockType.Glass), 'R', I(ItemId.Ruby), 'T', B(BlockType.Torch));
            // PLACEHOLDER (not decided yet): the pump that lays its own pipe down to an oil lake. Like the fluid pump with three
            // waterproof pipes below.
            Shaped(2, B(BlockType.GroundPump), 1, new[] { "PAP", "CMC", "FFF" },
                'P', I(ItemId.BauxitePlate), 'A', I(ItemId.IndustrialCircuit), 'C', I(ItemId.BauxiteCasing), 'M', I(ItemId.Motor),
                'F', B(BlockType.FluidPipe));
            // PLACEHOLDER (not decided yet): the refinery. It takes oil from waterproof pipes and does nothing else yet.
            Shaped(2, B(BlockType.Refinery), 1, new[] { "PTP", "AMA", "PFP" },
                'P', I(ItemId.BauxitePlate), 'T', B(BlockType.FluidTank), 'A', I(ItemId.IndustrialCircuit), 'M', I(ItemId.BauxiteCasing),
                'F', B(BlockType.FluidPipe));
            // Relic of War (Oliver, 20 Dec 2026): 1 ruby, 3 gold plates, 2 refined iron (ingots), at the crafting table.
            Shaped(2, I(ItemId.RelicOfWar), 1, new[] { "GGG", "IRI" },
                'G', I(ItemId.GoldPlate), 'I', I(ItemId.RefinedIronIngot), 'R', I(ItemId.Ruby));
            // PLACEHOLDER (only the relic is decided): the chunk totem, the relic in the middle of iron plates,
            // an electronic circuit on top and a machine casing below.
            Shaped(2, B(BlockType.ChunkTotem), 1, new[] { "PCP", "PRP", "PMP" },
                'P', I(ItemId.BauxitePlate), 'C', I(ItemId.IndustrialCircuit), 'R', I(ItemId.RelicOfWar), 'M', I(ItemId.BauxiteCasing));
            // The other way (Oliver, 25 Dec 2026): a goblin totem from a fortress or a big goblin mine, with much less round it.
            Shaped(2, B(BlockType.ChunkTotem), 1, new[] { ".C.", "PTP", ".P." },
                'P', I(ItemId.BauxitePlate), 'C', I(ItemId.IndustrialCircuit), 'T', B(BlockType.GoblinTotem));

            // ---- tier 1: power ----
            Shaped(1, B(BlockType.CopperWire), 6, new[] { "CCC" }, 'C', I(ItemId.CopperIngot));
            Shapeless(1, B(BlockType.InsulatedCopperWire), 1, B(BlockType.CopperWire), I(ItemId.Rubber));
            Shaped(1, I(ItemId.CopperCoil), 1, new[] { "WWW", "WIW", "WWW" }, 'W', B(BlockType.CopperWire), 'I', I(ItemId.IronIngot));
            Shaped(1, I(ItemId.DenseCopperCoil), 1, new[] { "WCW", "CIC", "WCW" },
                'W', B(BlockType.CopperWire), 'C', I(ItemId.CopperCoil), 'I', I(ItemId.IronIngot));
            Shaped(1, B(BlockType.Generator), 1, new[] { ".M", "GK", ".C" },
                'M', I(ItemId.MachineCasing), 'K', B(BlockType.ClayKiln), 'C', I(ItemId.CopperCoil), 'G', I(ItemId.IronGear));
            Shaped(1, B(BlockType.ElectricFurnace), 1, new[] { ".W.", "MKC" },
                'M', I(ItemId.MachineCasing), 'C', I(ItemId.CopperIngot), 'K', B(BlockType.ClayKiln), 'W', B(BlockType.CopperWire));
            // Solar panels are meant to be a big project: glass, two circuits, a whole generator, and
            // silicon wafers that only a working electric furnace can make.
            // Oliver's power pass: silicon wafers on top, thin carbon plating in the middle, 2 circuits and a generator below.
            Shaped(1, B(BlockType.SolarPanel), 1, new[] { "SSS", "TTT", "EKE" },
                'T', I(ItemId.ThinCarbonPlating), 'E', I(ItemId.ElectronicCircuit), 'K', B(BlockType.Generator), 'S', I(ItemId.SiliconWafer));
            Shaped(1, I(ItemId.TinWire), 6, new[] { "TTT" }, 'T', I(ItemId.TinIngot));
            Shaped(1, I(ItemId.ElectronicCircuit), 1, new[] { "WWW", "TIT", "WWW" },
                'W', B(BlockType.InsulatedCopperWire), 'T', I(ItemId.TinWire), 'I', I(ItemId.IronPlate));   // an iron plate, not an ingot (power pass)
            Shaped(1, I(ItemId.TinWireCoil), 1, new[] { "WWW", "WCW", "WWW" }, 'W', I(ItemId.TinWire), 'C', I(ItemId.CopperIngot));
            Shaped(1, I(ItemId.BatteryCell), 1, new[] { ".I.", "TKT", "TKT" },
                'I', B(BlockType.InsulatedCopperWire), 'T', I(ItemId.TinIngot), 'K', I(ItemId.TinWireCoil));
            Shaped(1, B(BlockType.BatteryBox), 1, new[] { "PIP", "BBB", "PMP" },
                'P', B(BlockType.Planks), 'I', B(BlockType.InsulatedCopperWire), 'B', I(ItemId.BatteryCell), 'M', I(ItemId.MachineCasing));

            // ---- tier 1: Oliver's power pass (amounts in Machines/PowerSettings.cs, machines in Machines/Processing.cs) ----
            // The grinder (no recipe before this pass) is turned by hand with a crank on top: iron plates, a gear and stone.
            Shaped(1, B(BlockType.Grinder), 1, new[] { "PGP", "S.S", "SSS" },
                'P', I(ItemId.IronPlate), 'G', I(ItemId.IronGear), 'S', B(BlockType.SoftStone));
            Shapeless(1, B(BlockType.Crank), PowerSettings.CrankMade, I(ItemId.Stick), I(ItemId.Stick), I(ItemId.IronPlate), I(ItemId.IronPlate));
            // Dust mixes, crafted by hand.
            Shapeless(1, I(ItemId.BronzeDust), PowerSettings.BronzeDustMade, I(ItemId.TinDust), I(ItemId.CopperDust));
            Shapeless(1, I(ItemId.RefinedIronDust), PowerSettings.RefinedIronDustMade, I(ItemId.CoalDust), I(ItemId.IronDust));
            Shapeless(1, I(ItemId.SteelDust), 1, I(ItemId.RefinedIronDust), I(ItemId.CoalDust));   // more carbon: steel
            Shaped(1, I(ItemId.ThinCarbonPlating), PowerSettings.ThinCarbonPlatingMade, new[] { "C", "C" }, 'C', I(ItemId.CoalDust));
            // Bronze casing: 8 bronze plates around a stick, like the machine casing.
            Shaped(1, I(ItemId.BronzeCasing), PowerSettings.BronzeCasingMade, new[] { "PPP", "PSP", "PPP" }, 'P', I(ItemId.BronzePlate), 'S', I(ItemId.Stick));
            // The electronic circuit with a nickel coil instead of tin wire and a refined iron plate instead of the iron plate.
            Shaped(2, I(ItemId.IndustrialCircuit), PowerSettings.IndustrialCircuitMade, new[] { "WWW", "TPT", "WWW" },
                'W', B(BlockType.InsulatedCopperWire), 'T', I(ItemId.NickelWireCoil), 'P', I(ItemId.RefinedIronPlate));
            // Nickel is a tier 2 material; the original tin cell remains available to tier 1.
            Shaped(2, I(ItemId.NickelWire), 6, new[] { "NNN" }, 'N', I(ItemId.NickelIngot));
            Shaped(2, I(ItemId.NickelWireCoil), 1, new[] { "WWW", "WCW", "WWW" }, 'W', I(ItemId.NickelWire), 'C', I(ItemId.CopperIngot));
            Shaped(2, I(ItemId.NickelBatteryCell), 1, new[] { ".W.", "RNR" }, 'W', B(BlockType.CopperWire), 'R', I(ItemId.BauxitePlate), 'N', I(ItemId.NickelWireCoil));
            Shaped(2, I(ItemId.CopperCasing), 1, new[] { "PPP", "PSP", "PPP" }, 'P', I(ItemId.CopperPlate), 'S', I(ItemId.Stick));
            Shaped(2, I(ItemId.CarbonFiber), 1, new[] { "TTT" }, 'T', I(ItemId.ThinCarbonPlating));
            Shaped(2, B(BlockType.IndustrialBatteryBox), 1, new[] { "PCP", "GBG", "NNN" },
                'P', I(ItemId.BauxitePlate), 'C', I(ItemId.CopperCasing), 'G', B(BlockType.GoldCable), 'B', I(ItemId.BauxiteCasing), 'N', I(ItemId.NickelBatteryCell));
            // Industrial solar panel: 3 solar panels on top, 3 below, a bauxite casing in the middle between 2 industrial circuits.
            Shaped(2, B(BlockType.IndustrialSolarPanel), 1, new[] { "SSS", "EBE", "SSS" },
                'S', B(BlockType.SolarPanel), 'E', I(ItemId.IndustrialCircuit), 'B', I(ItemId.BauxiteCasing));
            // Macerator (Oliver, 20 Dec 2026): costs 3 flint, in a row at the crafting table (was plate, industrial circuit, plate over gear, bronze casing, gear).
            Shaped(2, B(BlockType.Macerator), 1, new[] { "FFF" }, 'F', I(ItemId.Flint));
            // The ingot smasher is a powered anvil: the same pattern with an anvil underneath.
            Shaped(1, B(BlockType.IngotSmasher), 1, new[] { "PEP", "GMG", ".A." },
                'P', I(ItemId.IronPlate), 'E', I(ItemId.ElectronicCircuit), 'G', I(ItemId.IronGear), 'M', I(ItemId.MachineCasing), 'A', B(BlockType.Anvil));

            // ---- tier 2: the motor and the chainsaw (22 Dec 2026) ----
            // Motor (Oliver: mainly gears, refined iron and one dense copper coil). It goes into everything of tier 2 that turns.
            Shaped(2, I(ItemId.Motor), 1, new[] { "GRG", "RCR", "GRG" }, 'G', I(ItemId.IronGear), 'R', I(ItemId.RefinedIronIngot), 'C', I(ItemId.DenseCopperCoil));
            // Chainsaw (Oliver: a motor, a battery and bauxite): the bar in bauxite plates, the motor and the battery behind it. New ones are empty.
            Shaped(2, I(ItemId.Chainsaw), 1, new[] { "PPP", "PMP", ".N." }, 'P', I(ItemId.BauxitePlate), 'M', I(ItemId.Motor), 'N', I(ItemId.NickelBatteryCell));

            // ---- tier 2: the grid monitor (Machines/GridMonitor.cs; it only reads its network) ----
            // Bauxite plate casing: 8 bauxite plates around a stick, like the bronze casing.
            Shaped(2, I(ItemId.BauxiteCasing), 1, new[] { "PPP", "PSP", "PPP" }, 'P', I(ItemId.BauxitePlate), 'S', I(ItemId.Stick));
            // Gold coil: 4 gold plates around a copper coil (gold is rare: 2-4 ore a vein).
            Shaped(2, I(ItemId.GoldCoil), 1, new[] { ".G.", "GCG", ".G." }, 'G', I(ItemId.GoldPlate), 'C', I(ItemId.CopperCoil));
            // Oliver: 1 bauxite plate casing, 1 industrial electronic circuit, 1 gold coil and 6 plates (bauxite since the tier 2 pass).
            Shaped(2, B(BlockType.GridMonitor), 1, new[] { "PEP", "PMP", "PGP" },
                'P', I(ItemId.BauxitePlate), 'E', I(ItemId.IndustrialCircuit), 'M', I(ItemId.BauxiteCasing), 'G', I(ItemId.GoldCoil));

            // ---- tier 2: industrial (Oliver, 21 Dec 2026). The recipes for everything he did not decide are mine and easy to change. ----
            // Golden power cable: 3 gold ingots over 3 rubber make 6 (carries PowerSettings.GoldWireW, 4 x the insulated wire).
            Shaped(2, B(BlockType.GoldCable), PowerSettings.GoldCableMade, new[] { "GGG", "RRR" }, 'G', I(ItemId.GoldIngot), 'R', I(ItemId.Rubber));
            // Dense gold cable: 8 golden power cables wound around a gold coil (like the dense copper coil).
            Shaped(2, I(ItemId.DenseGoldCable), 1, new[] { "WWW", "WCW", "WWW" }, 'W', B(BlockType.GoldCable), 'C', I(ItemId.GoldCoil));
            // Advanced industrial electronic circuit: an industrial circuit with golden power cable around it and a gold coil each side.
            Shaped(2, I(ItemId.AdvancedIndustrialCircuit), 1, new[] { "WWW", "CIC", "WWW" },
                'W', B(BlockType.GoldCable), 'C', I(ItemId.GoldCoil), 'I', I(ItemId.IndustrialCircuit));
            // Carbon machine support casing: a bauxite casing wrapped in thin carbon plating.
            Shaped(2, I(ItemId.CarbonSupportCasing), 1, new[] { "TTT", "TMT", "TTT" }, 'T', I(ItemId.ThinCarbonPlating), 'M', I(ItemId.BauxiteCasing));
            // Industrial battery box (above) holds 2.5 x the battery box. The advanced one holds 33% more than that:
            // the industrial battery box under a dense gold cable, between gold plates, on a bauxite casing.
            Shaped(2, B(BlockType.AdvancedIndustrialBatteryBox), 1, new[] { "PDP", ".X.", "PCP" },
                'P', I(ItemId.GoldPlate), 'D', I(ItemId.DenseGoldCable), 'X', B(BlockType.IndustrialBatteryBox), 'C', I(ItemId.BauxiteCasing));
            // Industrial electric furnace, gasoline generator, industrial macerator: the plain machine in the middle,
            // bauxite plates around it, an industrial circuit above and a bauxite casing below (2 x the power cost, 2 x the speed).
            Shaped(2, B(BlockType.IndustrialElectricFurnace), 1, new[] { "PEP", ".X.", "PCP" },
                'P', I(ItemId.BauxitePlate), 'E', I(ItemId.IndustrialCircuit), 'X', B(BlockType.ElectricFurnace), 'C', I(ItemId.BauxiteCasing));
            Shaped(2, B(BlockType.IndustrialMacerator), 1, new[] { "PEP", ".X.", "PCP" },
                'P', I(ItemId.BauxitePlate), 'E', I(ItemId.IndustrialCircuit), 'X', B(BlockType.Macerator), 'C', I(ItemId.BauxiteCasing));
            Shaped(2, B(BlockType.GasolineGenerator), 1, new[] { "PEP", "PXM", "PCP" },
                'P', I(ItemId.BauxitePlate), 'E', I(ItemId.IndustrialCircuit), 'X', B(BlockType.Generator), 'M', I(ItemId.Motor), 'C', I(ItemId.BauxiteCasing));
            // Industrial Solar Panel: eight Advanced Solar Panels and eight supporting components.
            Shaped(2, B(BlockType.AdvancedIndustrialSolarPanel), 1, new[] { "SSSS", "EWEG", "KFBK", "SSSS" },
                'S', B(BlockType.IndustrialSolarPanel), 'E', I(ItemId.IndustrialCircuit), 'W', I(ItemId.SiliconWafer), 'G', B(BlockType.GoldCable),
                'K', B(BlockType.Generator), 'F', I(ItemId.CarbonFiber), 'B', I(ItemId.BauxitePlate));
            // 4x4 crafting table: a crafting table in the middle of planks and bauxite plates. Made at the 3 x 3 table.
            Shaped(2, B(BlockType.LargeCraftingTable), 1, new[] { "PPP", "ITI", "PPP" },
                'P', B(BlockType.Planks), 'I', I(ItemId.BauxitePlate), 'T', B(BlockType.CraftingTable));
            // Automatic crafting table (3 x 3): only a copy of the crafting table for now, the automatic part is not made yet.
            Shaped(2, B(BlockType.AutoCraftingTable), 1, new[] { ".E.", "GTG", ".M." },
                'E', I(ItemId.IndustrialCircuit), 'G', I(ItemId.BauxitePlate), 'T', B(BlockType.CraftingTable), 'M', I(ItemId.Motor));

            // ---- the rocket (Oliver, 22 Dec 2026; late tier 2, no tier 3 parts. The recipes are mine and easy to change) ----
            Shaped(2, B(BlockType.RocketPad), 9, new[] { "BRB", "RCR", "BRB" }, 'B', I(ItemId.BauxitePlate), 'R', I(ItemId.RefinedIronPlate), 'C', I(ItemId.BauxiteCasing));
            // Rocket: bauxite casings and carbon support casings round the circuit, the battery and two fuel tanks, on two motors.
            Shaped(2, B(BlockType.Rocket), 1, new[] { "CKKC", "CAFC", "CNFC", "PMMP" },
                'C', I(ItemId.BauxiteCasing), 'K', I(ItemId.CarbonSupportCasing), 'A', I(ItemId.AdvancedIndustrialCircuit), 'F', B(BlockType.FluidTank),
                'N', I(ItemId.NickelBatteryCell), 'P', I(ItemId.BauxitePlate), 'M', I(ItemId.Motor));

            // ---- farming (Oliver, 21 Dec 2026; the recipes are mine and easy to change. Numbers in Farming/FarmSettings.cs) ----
            // Hoe: two flint on a stick, made by hand like the flint axe.
            Shaped(0, I(ItemId.Hoe), 1, new[] { "FF", ".S" }, 'F', I(ItemId.Flint), 'S', I(ItemId.Stick));
            // The automatic farming blocks, each from the materials of its own tier. Tier 1: a machine casing with a hoe below.
            Shaped(1, B(BlockType.AutoFarm), 1, new[] { "PEP", "GMG", "PHP" },
                'P', I(ItemId.IronPlate), 'E', I(ItemId.ElectronicCircuit), 'G', I(ItemId.IronGear), 'M', I(ItemId.MachineCasing), 'H', I(ItemId.Hoe));
            // Tier 2: the tier 1 block in bauxite, with an industrial circuit and a motor.
            Shaped(2, B(BlockType.IndustrialAutoFarm), 1, new[] { "PEP", "PXM", "PCP" },
                'P', I(ItemId.BauxitePlate), 'E', I(ItemId.IndustrialCircuit), 'M', I(ItemId.Motor), 'X', B(BlockType.AutoFarm), 'C', I(ItemId.BauxiteCasing));
            // Tier 3: the tier 2 block in gold and carbon, with 2 Voltite.
            Shaped(3, B(BlockType.AdvancedAutoFarm), 1, new[] { "GAG", "DXD", "VCV" },
                'G', I(ItemId.GoldPlate), 'A', I(ItemId.AdvancedIndustrialCircuit), 'D', I(ItemId.DenseGoldCable), 'X', B(BlockType.IndustrialAutoFarm),
                'V', I(ItemId.Voltite), 'C', I(ItemId.CarbonSupportCasing));

            // ---- armor (Items/Armor.cs, defence numbers in ArmorSettings; the recipes are mine and easy to change) ----
            // Iron, Ruby, Refined, Sapphire and Kelvar: the usual helmet, chestplate and greaves shapes from that tier's material.
            // Advanced Kelvar and Titanium-platinum are upgrades: the piece of the tier before, with 4 plates of each of two materials.
            ArmorSet(1, 0, I(ItemId.IronIngot));
            ArmorSet(1, 1, I(ItemId.Ruby));
            ArmorSet(1, 2, I(ItemId.RefinedIronPlate));
            ArmorSet(1, 3, I(ItemId.Sapphire));
            ArmorSet(2, 4, I(ItemId.HeavyCompressedCarbon));
            for (int p = 0; p < Armor.PiecesPerTier; p++)
            {
                // Advanced Kelvar: the Kelvar piece in the middle, bauxite plates in the corners, gold plates on the edges.
                Shaped(2, I(Armor.Piece(5, (EquipSlot)p)), 1, new[] { "BGB", "GKG", "BGB" },
                    'B', I(ItemId.BauxitePlate), 'G', I(ItemId.GoldPlate), 'K', I(Armor.Piece(4, (EquipSlot)p)));
                // Titanium-platinum: the Advanced Kelvar piece in the middle with 4 plates around it.
                Shaped(2, I(Armor.Piece(6, (EquipSlot)p)), 1, new[] { ".P.", "PKP", ".P." },
                    'P', I(ItemId.TitaniumPlatinumPlate), 'K', I(Armor.Piece(5, (EquipSlot)p)));
            }
            // Heavy compressed carbon: 4 thin carbon plating pressed together (2 x 2, so it can be made by hand).
            Shaped(2, I(ItemId.HeavyCompressedCarbon), 1, new[] { "TT", "TT" }, 'T', I(ItemId.ThinCarbonPlating));
            // Titanium-infused platinum plate: real titanium since tier 3 has it (there is no platinum, so gold and a sapphire stand in for it).
            Shaped(3, I(ItemId.TitaniumPlatinumPlate), 2, new[] { "GTG", "TST", "GTG" },
                'G', I(ItemId.GoldPlate), 'T', I(ItemId.TitaniumPlate), 'S', I(ItemId.Sapphire));
            // Back slot and wrist slot items (placeholders: they can be worn but do nothing yet).
            Shaped(2, I(ItemId.Jetpack), 1, new[] { "PGP", "PCP", "P.P" }, 'P', I(ItemId.BauxitePlate), 'G', B(BlockType.Generator), 'C', I(ItemId.IndustrialCircuit));
            // Battery pack: a tier 1 battery box in a bauxite frame (it holds what the box holds and recharges your drill while worn).
            Shaped(2, I(ItemId.BatteryPack), 1, new[] { "PPP", "PBP", "P.P" }, 'P', I(ItemId.BauxitePlate), 'B', B(BlockType.BatteryBox));
            Shaped(2, I(ItemId.Hoverpack), 1, new[] { "GEG", "EJE", "GEG" }, 'G', I(ItemId.GoldPlate), 'E', I(ItemId.IndustrialCircuit), 'J', I(ItemId.Jetpack));
            Shaped(2, I(ItemId.Wristwatch), 1, new[] { ".R.", "PCP", ".R." }, 'R', I(ItemId.Rubber), 'P', I(ItemId.GoldPlate), 'C', I(ItemId.IndustrialCircuit));

            // ---- smelting (clay kiln and electric furnace) ----
            // Every dust smelts into its ingot (coal dust has no ingot). Same heat as the ore; refined iron costs more.
            Smelt(I(ItemId.IronDust), I(ItemId.IronIngot), heat: 1f);
            Smelt(I(ItemId.CopperDust), I(ItemId.CopperIngot), heat: 0.8f);
            Smelt(I(ItemId.TinDust), I(ItemId.TinIngot), heat: 0.6f);
            Smelt(I(ItemId.BronzeDust), I(ItemId.BronzeIngot), heat: 0.8f);
            Smelt(I(ItemId.RefinedIronDust), I(ItemId.RefinedIronIngot), heat: 1.5f);
            Smelt(I(ItemId.SteelDust), I(ItemId.SteelIngot), heat: 2f);
            // 'heat' is what each smelt costs in heat units: a tough metal costs more, so one coal (10 units)
            // smelts 10 iron, 12 copper, but only 3 of something rare (cost 3).
            Smelt(B(BlockType.Log), I(ItemId.Charcoal), heat: 1f);
            // A rubber log gives 1 rubber, at the same heat as iron: it is the slow, costly way.
            // The tree tap's raw rubber (below) stays the cheap way: 0.3 heat each, but only a few per day.
            Smelt(B(BlockType.RubberLog), I(ItemId.Rubber), heat: 1f);
            Smelt(B(BlockType.Cactus), I(ItemId.CactusSubstance), heat: 0.6f);   // desert cactus -> waterproofing for pipes
            Smelt(I(ItemId.IronPebble), I(ItemId.IronIngot), heat: 1f);
            Smelt(B(BlockType.GoldOre), I(ItemId.GoldIngot), heat: 1f);
            Smelt(B(BlockType.NickelOre), I(ItemId.NickelIngot), heat: 1f);
            Smelt(B(BlockType.BauxiteOre), I(ItemId.BauxiteIngot), heat: 1f);   // like iron (bauxite behaves like iron)
            Smelt(I(ItemId.IronOreChunk), I(ItemId.IronIngot), heat: 1f);
            Smelt(I(ItemId.CopperOreChunk), I(ItemId.CopperIngot), heat: 0.8f);
            Smelt(I(ItemId.TinOreChunk), I(ItemId.TinIngot), heat: 0.6f);
            // Titanium melts far too hot for a clay kiln: electric furnaces only, and slowly.
            Smelt(I(ItemId.TitaniumOreChunk), I(ItemId.TitaniumIngot), 1, 20f, electricOnly: true, heat: 2f);
            Smelt(I(ItemId.TitaniumDust), I(ItemId.TitaniumIngot), 1, 20f, electricOnly: true, heat: 2f);
            Smelt(I(ItemId.UraniumOreChunk), I(ItemId.UraniumIngot), 1, 20f, electricOnly: true, heat: 2f);
            Smelt(I(ItemId.UraniumDust), I(ItemId.UraniumIngot), 1, 20f, electricOnly: true, heat: 2f);
            Smelt(I(ItemId.RawFish), I(ItemId.CookedFish), heat: 0.3f);
            Smelt(I(ItemId.RawChicken), I(ItemId.CookedChicken), heat: 0.3f);
            Smelt(I(ItemId.RawMeat), I(ItemId.CookedMeat), heat: 0.3f);
            Smelt(I(ItemId.Dough), I(ItemId.Bread), heat: 0.3f);
            Smelt(I(ItemId.CaveMushroom), I(ItemId.RoastedMushroom), heat: 0.3f);
            Smelt(B(BlockType.Sand), B(BlockType.Glass), heat: 0.5f);
            Smelt(I(ItemId.RawRubber), I(ItemId.Rubber), heat: 0.3f);
            Smelt(B(BlockType.Glass), I(ItemId.SiliconWafer), 1, 20f, electricOnly: true, heat: 1.5f);

            HomeBlocks.AddRecipes();   // building pieces, furniture and saws (Home/HomeBlocks.cs)
        }

        public static SmeltRecipe SmeltFor(ushort input)
        {
            foreach (var r in Smelting) if (r.Input == input) return r;
            return null;
        }

        /// <summary>The recipe made by this grid (size x size, row by row), or null.</summary>
        public static Recipe Match(ItemStack[] grid, int size)
        {
            bool swap = false;
            foreach (var st in grid) swap |= HomeBlocks.IsPlanks(st.id) || HomeBlocks.IsSaw(st.id);
            // First exactly what the recipe says, then with any saw for the flint saw, last with any planks for oak planks:
            // pine planks and an iron saw make the pine thing, not the oak one.
            for (int loose = 0; loose < (swap ? 3 : 1); loose++)
                foreach (var r in All)
                {
                    if (size == 2 && !r.FitsInInventory) continue;
                    if (r.Pattern != null ? MatchShaped(r, grid, size, loose) : MatchShapeless(r, grid, loose)) return r;
                }
            return null;
        }

        /// <summary>May 'have' stand in for 'need'? Every saw cuts what the flint saw cuts, and where a recipe asks for oak planks any planks will do.</summary>
        public static bool Suits(ushort need, ushort have) => need == have ||
            need == I(ItemId.FlintSaw) && HomeBlocks.IsSaw(have) || need == B(BlockType.Planks) && HomeBlocks.IsPlanks(have);

        /// <summary>loose 0: only the thing itself, 1: any saw, 2: any planks as well.</summary>
        static bool Loosely(ushort need, ushort have, int loose) => loose > 0 && (loose > 1 || need != B(BlockType.Planks)) && Suits(need, have);

        /// <summary>How many of the bag's items suit this ingredient.</summary>
        public static int CountFor(Inventory bag, ushort need)
        {
            if (need != I(ItemId.FlintSaw) && need != B(BlockType.Planks)) return bag.CountOf(need);
            int n = 0;
            foreach (var st in bag.Slots) if (!st.IsEmpty && Suits(need, st.id)) n += st.count;
            return n;
        }

        /// <summary>Commit one craft only if all ingredients match and the whole output fits.</summary>
        public static bool TryCraft(ItemStack[] grid, int size, ref ItemStack held)
        {
            if (size < 2 || size > 4 || grid.Length != size * size) return false;   // 2 x 2 inventory, 3 x 3 table, 4 x 4 table
            var recipe = Match(grid, size);
            if (recipe == null) return false;
            int max = ItemInfo.MaxStackOf(recipe.Output);
            if (!held.IsEmpty && (held.id != recipe.Output || held.count > max - recipe.Count)) return false;

            float charge = 0f;
            for (int i = 0; i < grid.Length; i++)
            {
                if (grid[i].id == I(ItemId.BasicDrill) || grid[i].id == I(ItemId.VoltiteDrill) || grid[i].id == I(ItemId.IndustrialDrill)) charge = grid[i].ChargeWh;   // a drill built from a drill keeps its charge
                if (grid[i].IsEmpty) continue;
                if (ItemInfo.IsCraftingTool(grid[i].id))   // flint knife and saw: wear instead of being used up
                {
                    if (!Classes.SparesTool() && ++grid[i].wear >= ItemInfo.Durability(grid[i].id)) grid[i] = default;
                }
                else if (--grid[i].count == 0) grid[i] = default;
            }
            if (held.IsEmpty) held = ItemStack.Of(recipe.Output, recipe.Count);
            else held.count += recipe.Count;
            if (held.id == I(ItemId.IndustrialDrill) || held.id == I(ItemId.VoltiteDrill) || held.id == I(ItemId.DiamondDrill)) held.ChargeWh = charge;
            return true;
        }

        // Keep the original recipe locked in case depletion leaves another valid pattern.
        public static int CraftAll(ItemStack[] grid, int size, Inventory inventory)
        {
            var recipe = Match(grid, size);
            if (recipe == null) return 0;
            int crafts = 0;
            do
            {
                int room = 0, max = ItemInfo.MaxStackOf(recipe.Output);
                for (int i = 0; i < Inventory.Size && room < recipe.Count; i++)
                {
                    var st = inventory.Slots[i];
                    if (st.IsEmpty) room += max;
                    else if (st.id == recipe.Output && st.wear == 0) room += max - st.count;
                }
                ItemStack result = default;
                if (room < recipe.Count || !TryCraft(grid, size, ref result)) break;
                inventory.Add(result);
                crafts++;
            } while (Match(grid, size) == recipe);
            return crafts;
        }

        public static ushort Ingredient(Recipe recipe, int index, int size)
        {
            if (recipe.Pattern == null)
                return index < recipe.Ingredients.Length ? recipe.Ingredients[index] : (ushort)0;
            int x = index % size, y = index / size;
            if (x >= recipe.Width || y >= recipe.Height) return 0;
            return recipe.Key.TryGetValue(recipe.Pattern[y][x], out ushort id) ? id : (ushort)0;
        }

        // Assemble one recipe on copies first. Old grid items can supply ingredients or
        // use newly freed inventory slots. No partial changes if the leftovers cannot fit.
        public static bool Fill(Recipe recipe, ItemStack[] grid, int size, Inventory inventory)
        {
            if (grid == null || grid.Length != size * size || (size == 2 && !recipe.FitsInInventory)) return false;
            var bag = new Inventory();
            inventory.Slots.CopyTo(bag.Slots, 0);
            var old = (ItemStack[])grid.Clone();
            var next = new ItemStack[grid.Length];
            for (int i = 0; i < grid.Length; i++)
            {
                ushort id = Ingredient(recipe, i, size);
                if (id == 0) continue;
                if (!Take(old, 0, id, ref next[i]) && !Take(bag.Slots, 0, id, ref next[i])) return false;
            }
            foreach (var st in old) if (bag.Add(st) != 0) return false;
            if (Match(next, size) != recipe) return false;
            next.CopyTo(grid, 0);
            bag.Slots.CopyTo(inventory.Slots, 0);
            return true;

            bool Take(ItemStack[] slots, int start, ushort id, ref ItemStack destination)
            {
                for (int i = start; i < slots.Length; i++)
                    if (slots[i].id == id && Inventory.Move(ref slots[i], ref destination, 1) == 1) return true;
                for (int i = start; i < slots.Length; i++)
                    if (!slots[i].IsEmpty && Suits(id, slots[i].id) && Inventory.Move(ref slots[i], ref destination, 1) == 1) return true;
                return false;
            }
        }

        /// <summary>
        /// Ctrl+click in the recipe book (Oliver, 22 Dec 2026): puts as much of this recipe's material into the grid as
        /// there is, the same number in every slot, to mass produce. Returns the number of sets (0: nothing was changed).
        /// </summary>
        public static int FillMax(Recipe recipe, ItemStack[] grid, int size, Inventory inventory)
        {
            if (!Fill(recipe, grid, size, inventory)) return 0;
            int sets = 1;
            while (true)
            {
                var bag = new Inventory();
                inventory.Slots.CopyTo(bag.Slots, 0);
                var next = (ItemStack[])grid.Clone();
                bool more = false;
                for (int i = 0; i < next.Length; i++)
                {
                    ushort id = Ingredient(recipe, i, size);
                    if (id == 0 || ItemInfo.IsCraftingTool(id)) continue;   // a knife or saw stays one: it wears, it is not used up
                    bool took = false;
                    for (int k = 0; k < Inventory.Size && !took && next[i].count < ItemInfo.MaxStackOf(id); k++)
                        if (bag.Slots[k].id == next[i].id) took = Inventory.Move(ref bag.Slots[k], ref next[i], 1) == 1;
                    if (!took) return sets;
                    more = true;
                }
                if (!more) return sets;
                next.CopyTo(grid, 0);
                bag.Slots.CopyTo(inventory.Slots, 0);
                sets++;
            }
        }

        /// <summary>
        /// Shift+click in the recipe book: one craft straight from the backpack (and the open grid) into the backpack.
        /// All or nothing: false leaves grid and backpack as they were.
        /// </summary>
        public static bool CraftFromInventory(Recipe recipe, ItemStack[] grid, int size, Inventory inventory)
        {
            if (grid == null) return false;
            var bag = new Inventory();
            inventory.Slots.CopyTo(bag.Slots, 0);
            var work = (ItemStack[])grid.Clone();
            if (!Fill(recipe, work, size, bag)) return false;
            ItemStack result = default;
            if (!TryCraft(work, size, ref result)) return false;
            foreach (var st in work) if (!st.IsEmpty && bag.Add(st) != 0) return false;   // the worn tools come back
            if (bag.Add(result) != 0) return false;
            System.Array.Clear(grid, 0, grid.Length);
            bag.Slots.CopyTo(inventory.Slots, 0);
            return true;
        }

        static bool MatchShaped(Recipe r, ItemStack[] grid, int size, int loose)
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
                            else ok = !st.IsEmpty && (st.id == r.Key[ch] || Loosely(r.Key[ch], st.id, loose)) && UsableTool(st);
                        }
                    }
                    if (ok) return true;
                }
            }
            return false;
        }

        static bool MatchShapeless(Recipe r, ItemStack[] grid, int loose)
        {
            var need = new List<ushort>(r.Ingredients);
            foreach (var st in grid)
            {
                if (st.IsEmpty) continue;
                int i = need.IndexOf(st.id);
                if (i < 0 && loose > 0) i = need.FindIndex(n => Loosely(n, st.id, loose));
                if (i < 0) return false;
                if (!UsableTool(st)) return false;
                need.RemoveAt(i);
            }
            return need.Count == 0;
        }

        /// <summary>A crafting tool in the grid must be a single, unbroken one. Anything else is fine.</summary>
        static bool UsableTool(ItemStack st) =>
            !ItemInfo.IsCraftingTool(st.id) || (st.count == 1 && st.wear >= 0 && st.wear < ItemInfo.Durability(st.id));
    }
}
